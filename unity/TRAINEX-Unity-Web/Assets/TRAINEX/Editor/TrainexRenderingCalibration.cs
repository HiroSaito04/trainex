#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Additive editor tool: no mesh, imported material, TMS or camera pose edits.
public static class TrainexRenderingCalibration
{
    const string ScenePath = "Assets/TRAINEX/Scenes/TRAINEX_DriverCab.unity";
    const string Settings = "Assets/TRAINEX/Settings/";
    const string ProfilePath = Settings + "TRAINEX_Rendering_Calibration.asset";
    const string SkyPath = Settings + "TRAINEX_Rendering_Calibration_Sky.mat";
    const string VolumeName = "TRAINEX_Rendering_Calibration";

    [MenuItem("TRAINEX/Rendering/Apply Blender-inspired Lighting", false, 0)]
    static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath ||
            SceneManager.sceneCount != 1)
        {
            EditorUtility.DisplayDialog("TRAINEX Rendering", "Exit Play mode and open only TRAINEX_DriverCab.", "OK");
            return;
        }
        var driver = GameObject.Find("TRAINEX_Driver_Camera");
        var sunGo = GameObject.Find("TRAINEX_Sun");
        var camera = driver ? driver.GetComponent<Camera>() : null;
        var sun = sunGo ? sunGo.GetComponent<Light>() : null;
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        var webPipeline = GetWebPipeline();
        const string hdrPath = Settings + "TRAINEX_BlenderWorld.exr";
        var hdrImporter = AssetImporter.GetAtPath(hdrPath) as TextureImporter;
        if (hdrImporter != null && (hdrImporter.textureShape != TextureImporterShape.TextureCube ||
                hdrImporter.sRGBTexture || !hdrImporter.mipmapEnabled ||
                hdrImporter.textureCompression != TextureImporterCompression.Uncompressed)) {
            hdrImporter.textureShape = TextureImporterShape.TextureCube;
            hdrImporter.sRGBTexture = false;
            hdrImporter.mipmapEnabled = true;
            hdrImporter.textureCompression = TextureImporterCompression.Uncompressed;
            hdrImporter.maxTextureSize = 2048;
            hdrImporter.SaveAndReimport();
        }
        var hdrSky = AssetDatabase.LoadAssetAtPath<Cubemap>(hdrPath);
        var skyShader = Shader.Find(hdrSky ? "Skybox/Cubemap" : "Skybox/Procedural");
        if (!camera || !sun || sun.type != LightType.Directional || !pipeline || !webPipeline || !skyShader)
        {
            EditorUtility.DisplayDialog("TRAINEX Rendering",
                "Missing driver camera, directional TRAINEX_Sun, procedural sky shader, or Editor/Web URP asset. " +
                "Check Edit > Project Settings > Graphics and Quality. No changes made.", "OK");
            return;
        }
        if (PlayerSettings.colorSpace != ColorSpace.Linear)
        {
            EditorUtility.DisplayDialog("TRAINEX Rendering",
                "Set Edit > Project Settings > Player > Color Space to Linear first, then run this command again. No changes made.", "OK");
            return;
        }
        if (!AssetDatabase.IsValidFolder(Settings.TrimEnd('/')))
        {
            EditorUtility.DisplayDialog("TRAINEX Rendering", "TRAINEX Settings folder is missing. No changes made.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("TRAINEX Rendering",
            "Apply an initial lighting and color grade to the current scene, plus Editor/Web URP quality? " +
            "Geometry, imported materials, control bindings and camera pose remain untouched. " +
            "Save the scene with Ctrl+S after checking Game view. Existing project settings assets are edited.", "Apply", "Cancel")) return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("TRAINEX rendering calibration");

        // Use a new sky asset; never modify the previous scene installer's sky.
        var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
        if (!sky)
        {
            sky = new Material(skyShader) { name = "TRAINEX_Rendering_Calibration_Sky" };
            AssetDatabase.CreateAsset(sky, SkyPath);
        }
        Undo.RecordObject(sky, "TRAINEX sky");
        sky.shader = skyShader;
        if (hdrSky) {
            sky.SetTexture("_Tex", hdrSky);
            sky.SetColor("_Tint", new Color(.5f,.5f,.5f,1f));
            sky.SetFloat("_Exposure", 1f);
        } else {
            sky.SetColor("_SkyTint", new Color(.53f, .61f, .72f));
            sky.SetColor("_GroundColor", new Color(.30f, .25f, .20f));
            sky.SetFloat("_AtmosphereThickness", 1.25f);
            sky.SetFloat("_Exposure", .85f);
            Debug.LogWarning("TRAINEX: Blender world EXR missing; procedural sky retained.");
        }
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = hdrSky ? AmbientMode.Skybox : AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.27f, .31f, .38f);
        RenderSettings.ambientEquatorColor = new Color(.21f, .22f, .24f);
        RenderSettings.ambientGroundColor = new Color(.14f, .12f, .10f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.defaultReflectionMode = hdrSky ? DefaultReflectionMode.Custom : DefaultReflectionMode.Skybox;
        RenderSettings.customReflectionTexture = hdrSky;
        RenderSettings.reflectionIntensity = .85f;
        RenderSettings.defaultReflectionResolution = 128;

        // Keep authored light direction and all other scene lights.
        Undo.RecordObject(sun, "TRAINEX sun");
        sun.enabled = true;
        sun.useColorTemperature = false;
        sun.color = new Color(1f, .89f, .76f);
        sun.intensity = 1.35f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 1f;
        sun.shadowBias = .025f;
        sun.shadowNormalBias = .06f;
        EditorUtility.SetDirty(sun);

        ConfigurePipeline(pipeline);
        if (webPipeline != pipeline) ConfigurePipeline(webPipeline);

        // Only disable the obsolete TRAiNEX grade, not unrelated scene volumes.
        foreach (var root in scene.GetRootGameObjects())
            foreach (var volume in root.GetComponentsInChildren<Volume>(true))
                if (volume.name == "TRAINEX_URP_SemiRealistic_Grade")
                {
                    Undo.RecordObject(volume, "Disable old TRAiNEX grade");
                    volume.enabled = false;
                    EditorUtility.SetDirty(volume);
                }

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }
        // Profile is a dedicated asset. Add new components as persistent sub-assets.
        if (!profile.TryGet<ColorAdjustments>(out var color))
        {
            color = profile.Add<ColorAdjustments>(false);
            AssetDatabase.AddObjectToAsset(color, profile);
        }
        if (!profile.TryGet<Tonemapping>(out var tone))
        {
            tone = profile.Add<Tonemapping>(false);
            AssetDatabase.AddObjectToAsset(tone, profile);
        }
        Undo.RecordObject(color, "TRAINEX color grade");
        color.active = true;
        color.postExposure.Override(-.35f);
        color.contrast.Override(8f);
        color.saturation.Override(0f);
        color.colorFilter.Override(Color.white);
        color.hueShift.Override(0f);
        Undo.RecordObject(tone, "TRAINEX neutral tonemapping");
        tone.active = true;
        tone.mode.Override(TonemappingMode.Neutral);
        EditorUtility.SetDirty(color);
        EditorUtility.SetDirty(tone);
        EditorUtility.SetDirty(profile);

        GameObject volumeGo = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == VolumeName) { volumeGo = root; break; }
        if (!volumeGo)
        {
            volumeGo = new GameObject(VolumeName);
            Undo.RegisterCreatedObjectUndo(volumeGo, "Create TRAINEX grade");
        }
        var grade = volumeGo.GetComponent<Volume>();
        if (!grade) grade = Undo.AddComponent<Volume>(volumeGo);
        Undo.RecordObject(grade, "TRAINEX grade");
        grade.enabled = true;
        grade.isGlobal = true;
        grade.priority = 100f;
        grade.weight = 1f;
        grade.sharedProfile = profile;
        EditorUtility.SetDirty(grade);

        Undo.RecordObject(camera, "TRAINEX camera render settings");
        camera.allowHDR = true;
        camera.allowMSAA = true;
        camera.allowDynamicResolution = false;
        var data = camera.GetComponent<UniversalAdditionalCameraData>();
        if (!data) data = Undo.AddComponent<UniversalAdditionalCameraData>(driver);
        Undo.RecordObject(data, "TRAINEX post-processing");
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.None; // use pipeline MSAA
        data.volumeLayerMask = data.volumeLayerMask.value | (1 << volumeGo.layer);
        EditorUtility.SetDirty(camera);
        EditorUtility.SetDirty(data);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        DynamicGI.UpdateEnvironment();
        SceneView.RepaintAll();
        Debug.Log("TRAINEX rendering: Editor=" + pipeline.name + ", Web=" + webPipeline.name +
                  ". Neutral grade enabled; no mesh or imported material edits. Inspect Game view, then save the scene.");
        Selection.activeGameObject = volumeGo;
    }

    static UniversalRenderPipelineAsset GetWebPipeline()
    {
        if (!File.Exists("ProjectSettings/QualitySettings.asset")) return null;
        var text = File.ReadAllText("ProjectSettings/QualitySettings.asset");
        var match = System.Text.RegularExpressions.Regex.Match(text, @"(?m)^\s+WebGL:\s*(\d+)\s*$");
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out int index) ||
            index < 0 || index >= QualitySettings.names.Length) return null;
        return (QualitySettings.GetRenderPipelineAssetAt(index) ??
                GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
    }

    static void ConfigurePipeline(UniversalRenderPipelineAsset urp)
    {
        Undo.RecordObject(urp, "TRAINEX URP quality");
        urp.renderScale = 1f;
        urp.msaaSampleCount = 4;
        urp.shadowDistance = 42f;
        // These are URP serialized settings; check each property instead of
        // assuming every package revision exposes it.
        var so = new SerializedObject(urp);
        SetBool(so, "m_SupportsHDR", true);
        SetBool(so, "m_MainLightShadowsSupported", true);
        SetBool(so, "m_AdditionalLightShadowsSupported", true);
        SetBool(so, "m_SoftShadowsSupported", true);
        SetBool(so, "m_ReflectionProbeBlending", true);
        SetBool(so, "m_ReflectionProbeBoxProjection", true);
        SetInt(so, "m_MainLightShadowmapResolution", 4096);
        SetInt(so, "m_ShadowCascadeCount", 4);
        var split = so.FindProperty("m_Cascade4Split");
        if (split != null && split.propertyType == SerializedPropertyType.Vector3)
            split.vector3Value = new Vector3(.10f, .28f, .58f);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(urp);
    }

    static void SetBool(SerializedObject so, string name, bool value)
    {
        var p = so.FindProperty(name);
        if (p != null && p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value;
        else Debug.LogWarning("TRAINEX URP setting unavailable: " + name);
    }
    static void SetInt(SerializedObject so, string name, int value)
    {
        var p = so.FindProperty(name);
        if (p != null && p.propertyType == SerializedPropertyType.Integer) p.intValue = value;
        else Debug.LogWarning("TRAINEX URP setting unavailable: " + name);
    }
}
#endif
