#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Trainex;

public static class TrainexWebRepairTools {
    const string TmsPath = "Assets/TRAINEX/TMS/";

    [MenuItem("TRAINEX/1 - Apply Cabin Setup", false, 0)]
    public static void RepairCurrentScene() {
        if (EditorApplication.isPlayingOrWillChangePlaymode) {
            EditorUtility.DisplayDialog("TRAINEX", "Exit Play Mode first.", "OK");
            return;
        }
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/TRAINEX/Scenes/TRAINEX_DriverCab.unity" || SceneManager.sceneCount != 1) {
            EditorUtility.DisplayDialog("TRAINEX", "Open only TRAINEX_DriverCab first.", "OK");
            return;
        }
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null || Shader.Find("Universal Render Pipeline/Lit") == null) {
            EditorUtility.DisplayDialog("TRAINEX", "URP and its Lit shader must be available.", "OK");
            return;
        }
        var bridge=UnityEngine.Object.FindFirstObjectByType<TrainexBridge>(FindObjectsInactive.Include);
        var model=GameObject.Find("TRAINEX_Cabin_Source_GLTF");
        var driver=GameObject.Find("TRAINEX_Driver_Camera");
        Camera camera=driver!=null?driver.GetComponent<Camera>():null;
        if(bridge==null || model==null || camera==null) {
            EditorUtility.DisplayDialog("TRAINEX", "The existing cabin, bridge or camera is missing. No changes made.","OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("TRAINEX: Apply Cabin Setup",
            "Restore original imported materials, configure glass, neutral daylight, TMS and Web quality? " +
            "The model geometry, camera pose and existing control bindings will not be changed. " +
            "The scene and affected assets will be saved. Previous generated opaque overrides will be replaced by original GLB materials; other custom materials are retained.",
            "Apply", "Cancel")) return;

        int updated=0;
        var cabin=bridge.GetComponent<TrainexCabinRuntime>();
        foreach(var spec in new[]{ new {Name="TMS_PANEL_Screen_01", Art="TMS_Screen_01.png", First=true},
                                   new {Name="TMS_PANEL_Screen_02", Art="TMS_Screen_02.png", First=false}}) {
            Transform screenNode=null;
            foreach(var node in model.GetComponentsInChildren<Transform>(true))
                if(node.name==spec.Name){screenNode=node;break;}
            if(screenNode==null){Debug.LogWarning("TRAINEX TMS screen not in imported model: "+spec.Name);continue;}
            var screen=screenNode.GetComponent<TrainexTmsDisplay>();
            if(screen==null)screen=Undo.AddComponent<TrainexTmsDisplay>(screenNode.gameObject);
            Undo.RecordObject(screen, "TRAINEX Web TMS repair");
            screen.firstScreen=spec.First;
            screen.createOverlay=true;
            screen.driverCamera=camera;
            screen.originalScreenMesh=screenNode.GetComponent<MeshFilter>();
            screen.originalArt=AssetDatabase.LoadAssetAtPath<Texture2D>(TmsPath+spec.Art);
            screen.unlitTemplate=TrainexSceneInstaller.PrepareTmsMaterial();
            if(screen.originalArt==null)Debug.LogError("TRAINEX TMS image not found: "+TmsPath+spec.Art);
            if(cabin!=null){
                Undo.RecordObject(cabin,"TRAINEX TMS runtime link");
                if(spec.First)cabin.screen1=screen;else cabin.screen2=screen;
                EditorUtility.SetDirty(cabin);
            }
            EditorUtility.SetDirty(screen);
            updated++;
        }
        var culler=bridge.GetComponent<TrainexWebEnvironmentCuller>();
        if(culler==null)culler=Undo.AddComponent<TrainexWebEnvironmentCuller>(bridge.gameObject);
        Undo.RecordObject(culler,"TRAINEX Web scenery culling");
        culler.driverCamera=camera;
        culler.modelRoot=model.transform;
        culler.cullDistance=115f;
        culler.restoreDistance=100f;
        EditorUtility.SetDirty(culler);

        TrainexDaylightRepair.ApplyToModel(model.transform);
        ApplyWebQuality();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) {
            Debug.LogError("TRAINEX: Cabin setup applied but scene could not be saved.");
            return;
        }
        AssetDatabase.SaveAssets();
        SceneView.RepaintAll();
        Debug.Log("TRAINEX cabin setup complete; TMS screens="+updated+
            ". Camera pose, GLB geometry and existing controls preserved.");
        EditorUtility.DisplayDialog("TRAINEX: Cabin Setup",
            "Original GLB materials, glass, daylight and Web settings applied. TMS screens: "+updated+" / 2. " +
            "Inspect the Game view and use TRAINEX > 2 - Build Website when ready.", "OK");
    }

    // The sole automatic Web quality preset. Does not touch lighting or materials.
    internal static void ApplyWebQuality() {
        // Update the current editor pipeline and the actual default WebGL pipeline.
        var pipelines = new HashSet<UniversalRenderPipelineAsset>();
        var current = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (current != null) pipelines.Add(current);
        var settings = File.ReadAllText("ProjectSettings/QualitySettings.asset");
        var web = System.Text.RegularExpressions.Regex.Match(settings, @"(?m)^\s+WebGL:\s*(\d+)\s*$");
        if (web.Success && int.TryParse(web.Groups[1].Value, out int index) &&
            index >= 0 && index < QualitySettings.names.Length) {
            var webPipeline = QualitySettings.GetRenderPipelineAssetAt(index)
                ?? GraphicsSettings.defaultRenderPipeline;
            if (webPipeline is UniversalRenderPipelineAsset urpWeb) pipelines.Add(urpWeb);
        } else {
            Debug.LogWarning("TRAINEX: WebGL default quality index not found; current URP only.");
        }
        foreach (var urp in pipelines) {
            Undo.RecordObject(urp, "TRAINEX Web quality");
            urp.renderScale = 1f;
            urp.msaaSampleCount = 4;
            urp.shadowDistance = 42f;
            // TRAINEX shadow detail
            var shadowSettings = new SerializedObject(urp);
            var shadowResolution = shadowSettings.FindProperty("m_MainLightShadowmapResolution");
            if (shadowResolution != null && shadowResolution.propertyType == SerializedPropertyType.Integer && shadowResolution.intValue < 4096) shadowResolution.intValue = 4096;
            var shadowCascades = shadowSettings.FindProperty("m_ShadowCascadeCount");
            if (shadowCascades != null && shadowCascades.propertyType == SerializedPropertyType.Integer && shadowCascades.intValue != 4) shadowCascades.intValue = 4;
            var splits=shadowSettings.FindProperty("m_Cascade4Split");
            if(splits!=null && splits.propertyType==SerializedPropertyType.Vector3)splits.vector3Value=new Vector3(.10f,.28f,.58f);
            var depthBias=shadowSettings.FindProperty("m_ShadowDepthBias");
            if(depthBias!=null && depthBias.propertyType==SerializedPropertyType.Float)depthBias.floatValue=.025f;
            var normalBias=shadowSettings.FindProperty("m_ShadowNormalBias");
            if(normalBias!=null && normalBias.propertyType==SerializedPropertyType.Float)normalBias.floatValue=.06f;
            shadowSettings.ApplyModifiedProperties();
            EditorUtility.SetDirty(urp);
        }
        // Linear lighting is required for physically based color and reflection calculations.
        if(PlayerSettings.colorSpace!=ColorSpace.Linear)PlayerSettings.colorSpace=ColorSpace.Linear;
        var atlasImporter=AssetImporter.GetAtPath("Assets/TRAINEX/Resources/TrainexTmsAtlas.png") as TextureImporter;
        if(atlasImporter!=null){
            atlasImporter.textureCompression=TextureImporterCompression.Uncompressed;
            atlasImporter.maxTextureSize=2048;
            atlasImporter.npotScale=TextureImporterNPOTScale.None;
            atlasImporter.mipmapEnabled=true;atlasImporter.filterMode=FilterMode.Trilinear;
            atlasImporter.wrapMode=TextureWrapMode.Clamp;atlasImporter.anisoLevel=8;
            var webAtlas=atlasImporter.GetPlatformTextureSettings("WebGL");
            webAtlas.overridden=true;webAtlas.maxTextureSize=2048;
            webAtlas.textureCompression=TextureImporterCompression.Uncompressed;
            webAtlas.format=TextureImporterFormat.RGBA32;
            atlasImporter.SetPlatformTextureSettings(webAtlas);
            atlasImporter.SaveAndReimport();
        }
        TrainexSceneInstaller.PrepareTms("TMS_Screen_01.png");
        TrainexSceneInstaller.PrepareTms("TMS_Screen_02.png");
        AssetDatabase.SaveAssets();
    }
}

// Replacement of the existing editor utility, not a new runtime component.
// Creates ordinary URP materials and saves renderer overrides on the scene.
public static class TrainexDaylightRepair
{
    const string ScenePath = "Assets/TRAINEX/Scenes/TRAINEX_DriverCab.unity";
    const string Folder = "Assets/TRAINEX/Materials";
    const string GlassPath = "Assets/TRAINEX/Settings/TRAINEX_Glass_Visibility_Override.mat";
    const string Prefix = "TRAINEX_URP_";

    // Restore only the old generated opaque overrides from their actual GLB
    // prefab material slots. Do not replace custom materials or TMS artwork.
    static bool IsLegacyOpaque(Material material)
    {
        if (!material || !material.name.StartsWith(Prefix, StringComparison.Ordinal))
            return false;
        return AssetDatabase.GetAssetPath(material).StartsWith(
            Folder + "/", StringComparison.Ordinal);
    }

    static bool IsCabGlass(Material material)
    {
        if (!material) return false;
        return material.name == "Glass_Cab" ||
               material.name.StartsWith("Glass_Cab.", StringComparison.Ordinal);
    }

    static Transform FindModel()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) {
            Debug.LogWarning("TRAINEX: Exit Play Mode before editing materials.");
            return null;
        }
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) {
            Debug.LogWarning("TRAINEX: Open TRAINEX_DriverCab first.");
            return null;
        }
        foreach (var go in scene.GetRootGameObjects())
            foreach (var glass in go.GetComponentsInChildren<TrainexGlassPreserver>(true))
                if (glass.importedModel != null) return glass.importedModel;
        Debug.LogWarning("TRAINEX: Cannot locate the existing imported cabin model.");
        return null;
    }

    public static void ApplyToModel(Transform model)
    {
        if (!model || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = model.gameObject.scene;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader || GraphicsSettings.currentRenderPipeline == null) {
            Debug.LogError("TRAINEX: URP/Lit unavailable. No materials changed.");
            return;
        }
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/TRAINEX", "Materials");

        // Existing native glass asset is reused. No new glass runtime component.
        var glass = AssetDatabase.LoadAssetAtPath<Material>(GlassPath);
        if (glass == null) {
            glass = new Material(shader);
            AssetDatabase.CreateAsset(glass, GlassPath);
        }
        Undo.RecordObject(glass, "TRAINEX window material");
        glass.shader = shader;
        glass.name = "TRAINEX_Glass_Visibility_Override";
        glass.SetColor("_BaseColor", new Color(.90f, .95f, 1f, .07f));
        glass.SetFloat("_Surface", 1);
        glass.SetFloat("_Blend", 0);
        glass.SetFloat("_BlendModePreserveSpecular", 0);
        glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        glass.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        glass.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        glass.SetFloat("_ZWrite", 0);
        glass.SetFloat("_Cull", (float)CullMode.Off);
        glass.SetFloat("_AlphaClip", 0);
        glass.SetFloat("_Metallic", 0);
        glass.SetFloat("_Smoothness", .90f);
        glass.SetFloat("_SpecularHighlights", 0);
        glass.SetFloat("_EnvironmentReflections", 0);
        glass.SetFloat("_ReceiveShadows", 0);
        glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glass.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        glass.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        glass.EnableKeyword("_RECEIVE_SHADOWS_OFF");
        glass.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        glass.DisableKeyword("_ALPHAMODULATE_ON");
        glass.DisableKeyword("_ALPHATEST_ON");
        glass.SetOverrideTag("RenderType", "Transparent");
        glass.renderQueue = (int)RenderQueue.Transparent;
        glass.SetShaderPassEnabled("ShadowCaster", false);
        glass.SetShaderPassEnabled("DepthOnly", false);
        EditorUtility.SetDirty(glass);

        int changed = 0, restored = 0, glassSlots = 0, cutters = 0, unresolved = 0;
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer.name.StartsWith("CUT_", StringComparison.OrdinalIgnoreCase)) {
                if (renderer.enabled) {
                    Undo.RecordObject(renderer, "Hide Boolean cutter renderer");
                    renderer.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    EditorUtility.SetDirty(renderer);
                }
                cutters++;
                continue;
            }

            var materials = renderer.sharedMaterials;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
            var sourceMaterials = source != null ? source.sharedMaterials : null;
            bool aligned = sourceMaterials != null && sourceMaterials.Length == materials.Length;
            bool dirty = false;
            for (int i = 0; i < materials.Length; i++) {
                var current = materials[i];
                if (IsCabGlass(current) || current == glass) {
                    glassSlots++;
                    if (current != glass) { materials[i] = glass; dirty = true; }
                    continue;
                }

                if (!IsLegacyOpaque(current)) continue;
                var original = aligned ? sourceMaterials[i] : null;
                string expected = current.name == Prefix + "CabShell_Matte"
                    ? "Body_Paint" : current.name.Substring(Prefix.Length);

                // A changed GLB or material-slot order must not silently cause
                // an unrelated material to be assigned.
                if (!original || original.name != expected) {
                    unresolved++;
                    Debug.LogWarning("TRAINEX: cannot safely restore material " +
                        current.name + " on " + renderer.name +
                        "; inspect its original GLB slot.", renderer);
                    continue;
                }
                materials[i] = original;
                dirty = true;
                restored++;
            }
            if (!dirty) continue;
            Undo.RecordObject(renderer, "Restore imported GLB materials");
            renderer.sharedMaterials = materials;
            // Glass is a submesh: do not disable shadows on the whole renderer.
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorUtility.SetDirty(renderer);
            changed++;
        }

        RestoreExteriorMaterials(model, shader);
        ApplyCabinOcclusion(model);
        ApplyLighting(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"TRAINEX: {restored} original material slots restored on {changed} renderers, " +
                  $"{glassSlots} glazing slots, {cutters} hidden cutters, {unresolved} unresolved overrides. " +
                  "Geometry, control bindings and Blender source unchanged.");
    }

    // TRAINEX REALISTIC EXTERIOR BEGIN
    static void RestoreExteriorMaterials(Transform model, Shader shader)
    {
        // This map is generated from the installed GLB by the installer.
        var specs = new Dictionary<string, Vector4[]> {
            { "Body_Paint", new[]{new Vector4(1.0000000f, 1.0000000f, 1.0000000f, 1.0000000f), new Vector4(0.0000000f, 0.2350000f, 1.0000000f, 0.0000000f)} },
            { "Interior_Dark", new[]{new Vector4(0.0200000f, 0.0200000f, 0.0200000f, 1.0000000f), new Vector4(0.0000000f, 0.2000000f, 1.0000000f, 0.0000000f)} },
            { "Cab_Interior_Wall", new[]{new Vector4(0.6400000f, 0.6550000f, 0.6650000f, 1.0000000f), new Vector4(0.0000000f, 0.4500000f, 1.0000000f, 0.0000000f)} },
            { "Seal_Black", new[]{new Vector4(0.0120000f, 0.0120000f, 0.0120000f, 1.0000000f), new Vector4(0.0000000f, 0.4500000f, 1.0000000f, 0.0000000f)} },
            { "Material.014", new[]{new Vector4(1.0000000f, 1.0000000f, 1.0000000f, 1.0000000f), new Vector4(0.0000000f, 0.5000000f, 1.0000000f, 0.0000000f)} },
            { "Glass_Frit", new[]{new Vector4(0.0100000f, 0.0100000f, 0.0120000f, 1.0000000f), new Vector4(0.0000000f, 0.9200000f, 1.0000000f, 0.0000000f)} },
            { "Rubber_Black", new[]{new Vector4(0.0120000f, 0.0120000f, 0.0120000f, 1.0000000f), new Vector4(0.0000000f, 0.2500000f, 1.0000000f, 0.0000000f)} },
            { "Wiper_Cover", new[]{new Vector4(0.0550000f, 0.0580000f, 0.0500000f, 1.0000000f), new Vector4(0.0000000f, 0.5000000f, 1.0000000f, 0.0000000f)} },
            { "LED_Red", new[]{new Vector4(0.6000000f, 0.0200000f, 0.0200000f, 1.0000000f), new Vector4(0.0000000f, 0.7000000f, 1.0000000f, 0.0000000f)} },
            { "LED_White", new[]{new Vector4(0.9000000f, 0.9000000f, 0.8800000f, 1.0000000f), new Vector4(0.0000000f, 0.7000000f, 1.0000000f, 0.0000000f)} },
            { "Paint_Grey", new[]{new Vector4(0.2000000f, 0.2150000f, 0.2300000f, 1.0000000f), new Vector4(0.0000000f, 0.7250000f, 1.0000000f, 0.0000000f)} },
            { "Paint_Red", new[]{new Vector4(0.6200000f, 0.0020000f, 0.0100000f, 1.0000000f), new Vector4(0.0000000f, 0.7770000f, 1.0000000f, 0.0000000f)} },
            { "Grille_Mesh", new[]{new Vector4(1.0000000f, 1.0000000f, 1.0000000f, 1.0000000f), new Vector4(0.5000000f, 0.5000000f, 1.0000000f, 0.0000000f)} },
            { "Lamp_Housing", new[]{new Vector4(0.6200000f, 0.6300000f, 0.6400000f, 1.0000000f), new Vector4(0.0000000f, 0.6500000f, 1.0000000f, 0.0000000f)} },
            { "Lamp_Glass", new[]{new Vector4(1.0000000f, 1.0000000f, 1.0000000f, 1.0000000f), new Vector4(1.0000000f, 0.0000000f, 1.0000000f, 0.0000000f)} },
            { "Lamp_Reflector", new[]{new Vector4(0.8600000f, 0.8600000f, 0.8700000f, 1.0000000f), new Vector4(1.0000000f, 0.7000000f, 1.0000000f, 0.0000000f)} },
            { "Chrome", new[]{new Vector4(0.9000000f, 0.9000000f, 0.9000000f, 1.0000000f), new Vector4(1.0000000f, 0.9400000f, 1.0000000f, 0.0000000f)} },
            { "LED_Module", new[]{new Vector4(0.7500000f, 0.7500000f, 0.7700000f, 1.0000000f), new Vector4(1.0000000f, 0.7800000f, 1.0000000f, 0.0000000f)} },
            { "Alu_Satin", new[]{new Vector4(0.6000000f, 0.6000000f, 0.5800000f, 1.0000000f), new Vector4(0.8500000f, 0.6200000f, 1.0000000f, 0.0000000f)} },
            { "Chequer_Plate", new[]{new Vector4(0.6600000f, 0.6700000f, 0.6800000f, 1.0000000f), new Vector4(0.8000000f, 0.5800000f, 1.0000000f, 0.0000000f)} },
            { "Roof_Equipment_Grey", new[]{new Vector4(0.1200000f, 0.1300000f, 0.1400000f, 1.0000000f), new Vector4(0.0000000f, 0.6795000f, 1.0000000f, 0.0000000f)} },
            { "Paint_DarkGrey", new[]{new Vector4(0.1350000f, 0.1300000f, 0.1250000f, 1.0000000f), new Vector4(0.0000000f, 0.6795000f, 1.0000000f, 0.0000000f)} },
            { "Steel_Brushed", new[]{new Vector4(0.6200000f, 0.6200000f, 0.6300000f, 1.0000000f), new Vector4(1.0000000f, 0.6800000f, 1.0000000f, 0.0000000f)} },
            { "Insulator_Silicone", new[]{new Vector4(0.1800000f, 0.1900000f, 0.2000000f, 1.0000000f), new Vector4(0.0000000f, 0.4500000f, 1.0000000f, 0.0000000f)} },
            { "Copper_Busbar", new[]{new Vector4(0.8500000f, 0.5000000f, 0.3200000f, 1.0000000f), new Vector4(1.0000000f, 0.7000000f, 1.0000000f, 0.0000000f)} },
            { "Pan_Aluminium", new[]{new Vector4(0.3100000f, 0.3200000f, 0.3400000f, 1.0000000f), new Vector4(0.9000000f, 0.6500000f, 1.0000000f, 0.0000000f)} },
            { "Carbon_Strip", new[]{new Vector4(0.0100000f, 0.0100000f, 0.0100000f, 1.0000000f), new Vector4(0.0000000f, 0.4500000f, 1.0000000f, 0.0000000f)} },
            { "Pan_Frame_Grey", new[]{new Vector4(0.1600000f, 0.1700000f, 0.1800000f, 1.0000000f), new Vector4(0.2000000f, 0.6990000f, 1.0000000f, 0.0000000f)} },
            { "Brake_Disc", new[]{new Vector4(0.4500000f, 0.4500000f, 0.4600000f, 1.0000000f), new Vector4(1.0000000f, 0.6200000f, 1.0000000f, 0.0000000f)} },
            { "Bogie_Grey", new[]{new Vector4(0.0300000f, 0.0320000f, 0.0320000f, 1.0000000f), new Vector4(0.0000000f, 0.6470000f, 1.0000000f, 0.0000000f)} },
            { "Hose_Rubber", new[]{new Vector4(0.0150000f, 0.0150000f, 0.0150000f, 1.0000000f), new Vector4(0.0000000f, 0.2000000f, 1.0000000f, 0.0000000f)} },
            { "Spring_Pad", new[]{new Vector4(0.5500000f, 0.2500000f, 0.1600000f, 1.0000000f), new Vector4(0.0000000f, 0.3000000f, 1.0000000f, 0.0000000f)} },
            { "Spring_Steel", new[]{new Vector4(0.0350000f, 0.0370000f, 0.0360000f, 1.0000000f), new Vector4(0.3000000f, 0.5500000f, 1.0000000f, 0.0000000f)} },
            { "Wheel_Web", new[]{new Vector4(0.0500000f, 0.0500000f, 0.0500000f, 1.0000000f), new Vector4(0.4000000f, 0.5000000f, 1.0000000f, 0.0000000f)} },
            { "Wheel_Tread", new[]{new Vector4(0.7000000f, 0.7000000f, 0.7000000f, 1.0000000f), new Vector4(1.0000000f, 0.7800000f, 1.0000000f, 0.0000000f)} },
            { "Damper_Black", new[]{new Vector4(0.0200000f, 0.0200000f, 0.0210000f, 1.0000000f), new Vector4(0.0000000f, 0.6500000f, 1.0000000f, 0.0000000f)} },
            { "Damper_Label", new[]{new Vector4(0.5500000f, 0.0500000f, 0.0400000f, 1.0000000f), new Vector4(0.0000000f, 0.6000000f, 1.0000000f, 0.0000000f)} },
            { "Track_Clearer", new[]{new Vector4(0.3000000f, 0.1300000f, 0.0800000f, 1.0000000f), new Vector4(0.0000000f, 0.4000000f, 1.0000000f, 0.0000000f)} },
            { "Underframe_Grey", new[]{new Vector4(0.0300000f, 0.0320000f, 0.0320000f, 1.0000000f), new Vector4(0.0000000f, 0.6145000f, 1.0000000f, 0.0000000f)} },
            { "Warning_Yellow", new[]{new Vector4(0.8000000f, 0.5500000f, 0.0200000f, 1.0000000f), new Vector4(0.0000000f, 0.5500000f, 1.0000000f, 0.0000000f)} },
            { "Steel_Galvanised", new[]{new Vector4(1.0000000f, 1.0000000f, 1.0000000f, 1.0000000f), new Vector4(0.7500000f, 0.5000000f, 1.0000000f, 0.0000000f)} },
            { "Buffer_Face_Steel", new[]{new Vector4(0.0800000f, 0.0770000f, 0.0740000f, 1.0000000f), new Vector4(0.3000000f, 0.4000000f, 1.0000000f, 0.0000000f)} },
            { "Cock_Red", new[]{new Vector4(0.5500000f, 0.0200000f, 0.0200000f, 1.0000000f), new Vector4(0.0000000f, 0.6000000f, 1.0000000f, 0.0000000f)} },
            { "Paint_Black_Satin", new[]{new Vector4(0.0180000f, 0.0180000f, 0.0190000f, 1.0000000f), new Vector4(0.0000000f, 0.5500000f, 1.0000000f, 0.0000000f)} },
        };
        var slotsByNode = new Dictionary<string, string[]> {
            { "Cab_Shell_A", new string[]{"Body_Paint", "Interior_Dark", "Cab_Interior_Wall"} },
            { "Cab_Shell_B", new string[]{"Body_Paint", "Interior_Dark", "Cab_Interior_Wall"} },
            { "Body_Shell_Machine", new string[]{"Body_Paint"} },
            { "Cab_Seam_A", new string[]{"Seal_Black"} },
            { "Cab_Seam_B", new string[]{"Seal_Black"} },
            { "Text_Trainex", new string[]{"Material.014"} },
            { "Cab_A_Glazing", new string[]{"Glass_Cab", "Glass_Frit"} },
            { "Cab_A_Wipers", new string[]{"Rubber_Black", "Wiper_Cover", "LED_Red", "LED_White"} },
            { "Cab_A_LedgeFittings", new string[]{"Paint_Grey", "Rubber_Black"} },
            { "Cab_A_LouvreMesh", new string[]{"Paint_Red", "Grille_Mesh"} },
            { "Cab_A_Lamps", new string[]{"Rubber_Black", "Lamp_Housing", "Lamp_Glass", "Lamp_Reflector", "Chrome", "LED_White", "LED_Module", "Glass_Frit"} },
            { "Cab_A_FrontFittings", new string[]{"Paint_Red", "Rubber_Black"} },
            { "Cab_A_DoorFittings", new string[]{"Alu_Satin", "Rubber_Black", "Chequer_Plate", "Chrome", "LED_White"} },
            { "Cab_B_Glazing", new string[]{"Glass_Cab", "Glass_Frit"} },
            { "Cab_B_Wipers", new string[]{"Rubber_Black", "Wiper_Cover", "LED_Red", "LED_White"} },
            { "Cab_B_LedgeFittings", new string[]{"Paint_Grey", "Rubber_Black"} },
            { "Cab_B_LouvreMesh", new string[]{"Paint_Red", "Grille_Mesh"} },
            { "Cab_B_Lamps", new string[]{"Rubber_Black", "Lamp_Housing", "Lamp_Glass", "Lamp_Reflector", "Chrome", "LED_White", "LED_Module", "Glass_Frit"} },
            { "Cab_B_FrontFittings", new string[]{"Paint_Red", "Rubber_Black"} },
            { "Cab_B_DoorFittings", new string[]{"Alu_Satin", "Rubber_Black", "Chequer_Plate", "Chrome", "LED_White"} },
            { "Roof_Equipment", new string[]{"Grille_Mesh", "Roof_Equipment_Grey", "Paint_DarkGrey", "Steel_Brushed", "Insulator_Silicone", "Copper_Busbar", "Pan_Aluminium"} },
            { "PAN_A1_Head", new string[]{"Pan_Aluminium", "Carbon_Strip"} },
            { "PAN_A1_UpperArm", new string[]{"Pan_Aluminium", "Steel_Brushed"} },
            { "PAN_A1_LowerArm", new string[]{"Pan_Aluminium", "Steel_Brushed"} },
            { "PAN_A1_Base", new string[]{"Insulator_Silicone", "Pan_Frame_Grey", "Steel_Brushed"} },
            { "PAN_A2_Head", new string[]{"Pan_Aluminium", "Carbon_Strip"} },
            { "PAN_A2_UpperArm", new string[]{"Pan_Aluminium", "Steel_Brushed"} },
            { "PAN_A2_LowerArm", new string[]{"Pan_Aluminium", "Steel_Brushed"} },
            { "PAN_A2_Base", new string[]{"Insulator_Silicone", "Pan_Frame_Grey", "Steel_Brushed"} },
            { "PAN_B1_Head", new string[]{"Pan_Aluminium", "Carbon_Strip"} },
            { "PAN_B1_UpperArm", new string[]{"Pan_Aluminium", "Steel_Brushed"} },
            { "PAN_B1_LowerArm", new string[]{"Pan_Aluminium", "Steel_Brushed"} },
            { "PAN_B1_Base", new string[]{"Insulator_Silicone", "Pan_Frame_Grey", "Steel_Brushed"} },
            { "PAN_B2_Head", new string[]{"Pan_Aluminium", "Carbon_Strip"} },
            { "PAN_B2_UpperArm", new string[]{"Pan_Aluminium", "Steel_Brushed"} },
            { "PAN_B2_LowerArm", new string[]{"Pan_Aluminium", "Steel_Brushed"} },
            { "PAN_B2_Base", new string[]{"Insulator_Silicone", "Pan_Frame_Grey", "Steel_Brushed"} },
            { "Bogie_1_Discs", new string[]{"Brake_Disc"} },
            { "Bogie_1", new string[]{"Bogie_Grey", "Hose_Rubber", "Spring_Pad", "Spring_Steel", "Wheel_Web", "Wheel_Tread", "Steel_Brushed", "Damper_Black", "LED_Red", "Damper_Label", "Track_Clearer"} },
            { "Bogie_2_Discs", new string[]{"Brake_Disc"} },
            { "Bogie_2", new string[]{"Bogie_Grey", "Hose_Rubber", "Spring_Pad", "Spring_Steel", "Wheel_Web", "Wheel_Tread", "Steel_Brushed", "Damper_Black", "LED_Red", "Damper_Label", "Track_Clearer"} },
            { "Underframe", new string[]{"Underframe_Grey", "Grille_Mesh", "Steel_Brushed", "Warning_Yellow", "Chequer_Plate", "Steel_Galvanised"} },
            { "FrontEnd_A_Housings", new string[]{"Paint_DarkGrey"} },
            { "FrontEnd_A", new string[]{"Chequer_Plate", "Steel_Galvanised", "Steel_Brushed", "Paint_DarkGrey", "Buffer_Face_Steel", "Cock_Red", "Rubber_Black", "Warning_Yellow", "Paint_Black_Satin"} },
            { "FrontEnd_B_Housings", new string[]{"Paint_DarkGrey"} },
            { "FrontEnd_B", new string[]{"Chequer_Plate", "Steel_Galvanised", "Steel_Brushed", "Paint_DarkGrey", "Buffer_Face_Steel", "Cock_Red", "Rubber_Black", "Warning_Yellow", "Paint_Black_Satin"} },
            { "FrontEnd_A_Skirt", new string[]{"Paint_DarkGrey", "Rubber_Black"} },
            { "FrontEnd_B_Skirt", new string[]{"Paint_DarkGrey", "Rubber_Black"} },
            { "DEC_AL_CabNo", new string[]{"Decal_cab_2d"} },
            { "DEC_AL_Warn", new string[]{"Decal_warn_hv"} },
            { "DEC_AR_CabNo", new string[]{"Decal_cab_2d"} },
            { "DEC_AR_Warn", new string[]{"Decal_warn_hv"} },
            { "DEC_AL_WarnRoof", new string[]{"Decal_warn_hv"} },
            { "DEC_AR_WarnRoof", new string[]{"Decal_warn_hv"} },
            { "DEC_BL_CabNo", new string[]{"Decal_cab_1d"} },
            { "DEC_BL_Warn", new string[]{"Decal_warn_hv"} },
            { "DEC_BR_CabNo", new string[]{"Decal_cab_1d"} },
            { "DEC_BR_Warn", new string[]{"Decal_warn_hv"} },
            { "DEC_BL_WarnRoof", new string[]{"Decal_warn_hv"} },
            { "DEC_BR_WarnRoof", new string[]{"Decal_warn_hv"} },
            { "Band_Apertures", new string[]{"Rubber_Black"} },
            { "DEC_L_Dim1898", new string[]{"Decal_dim1898_t"} },
            { "DEC_L_Dim950", new string[]{"Decal_dim950_t"} },
            { "DEC_L_DK", new string[]{"Decal_dk_panel_b"} },
            { "DEC_L_CMR", new string[]{"Decal_cmr_label"} },
            { "DEC_L_KE", new string[]{"Decal_ke_mark"} },
            { "DEC_L_Brakes", new string[]{"Decal_yellow_panel"} },
            { "DEC_L_BrakeTable", new string[]{"Decal_brake_table"} },
            { "DEC_L_Jack1", new string[]{"Decal_jack_mark"} },
            { "DEC_L_Jack2", new string[]{"Decal_jack_mark"} },
            { "DEC_L_Jack3", new string[]{"Decal_jack_mark"} },
            { "DEC_L_Plate", new string[]{"Decal_siemens_plate_t"} },
            { "DEC_BL_Pic250", new string[]{"Decal_pic_250b"} },
            { "DEC_BL_R80", new string[]{"Decal_r80b"} },
            { "DEC_AL_LblLock", new string[]{"Decal_lbl_lock"} },
            { "DEC_AL_LblRear", new string[]{"Decal_lbl_rear"} },
            { "DEC_BL_LblLock", new string[]{"Decal_lbl_lock"} },
            { "DEC_BL_LblFoot", new string[]{"Decal_lbl_tall"} },
            { "DEC_BL_LblRear", new string[]{"Decal_lbl_small"} },
            { "DEC_R_Dim1898", new string[]{"Decal_dim1898_t"} },
            { "DEC_R_Dim950", new string[]{"Decal_dim950_t"} },
            { "DEC_R_DK", new string[]{"Decal_dk_panel_b"} },
            { "DEC_R_CMR", new string[]{"Decal_cmr_label"} },
            { "DEC_R_KE", new string[]{"Decal_ke_mark"} },
            { "DEC_R_Brakes", new string[]{"Decal_yellow_panel"} },
            { "DEC_R_BrakeTable", new string[]{"Decal_brake_table"} },
            { "DEC_R_Jack1", new string[]{"Decal_jack_mark"} },
            { "DEC_R_Jack2", new string[]{"Decal_jack_mark"} },
            { "DEC_R_Jack3", new string[]{"Decal_jack_mark"} },
            { "DEC_AR_Pic250", new string[]{"Decal_pic_250b"} },
            { "DEC_AR_R80", new string[]{"Decal_r80b"} },
            { "DEC_AR_LblLock", new string[]{"Decal_lbl_lock"} },
            { "DEC_AR_LblFoot", new string[]{"Decal_lbl_tall"} },
            { "DEC_AR_LblRear", new string[]{"Decal_lbl_small"} },
            { "DEC_BR_LblLock", new string[]{"Decal_lbl_lock"} },
            { "DEC_BR_LblRear", new string[]{"Decal_lbl_rear"} },
        };
        // Imported renderer fallback handles scenes whose prefab instance has
        // lost its corresponding-source link, but still references the same mesh.
        const string glbPath="Assets/TRAINEX/Models/TRAINEX_Cabin.glb";
        var imported=AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
        if(!imported){Debug.LogError("TRAINEX: cannot load imported GLB root");return;}
        var sourceByName=new Dictionary<string, MeshRenderer>();
        var duplicates=new HashSet<string>();
        foreach(var r in imported.GetComponentsInChildren<MeshRenderer>(true)){
            if(sourceByName.ContainsKey(r.name))duplicates.Add(r.name);
            else sourceByName.Add(r.name,r);
        }
        var cache=new Dictionary<string, Material>();
        var glass=AssetDatabase.LoadAssetAtPath<Material>(GlassPath);
        int restored=0,skipped=0;
        foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true)){
            if(!slotsByNode.TryGetValue(renderer.name,out var expected))continue;
            var mesh=renderer.GetComponent<MeshFilter>();
            var source=PrefabUtility.GetCorrespondingObjectFromSource(renderer);
            if(!source && !duplicates.Contains(renderer.name))sourceByName.TryGetValue(renderer.name,out source);
            var sm=source?source.GetComponent<MeshFilter>():null;
            if(!mesh||!sm||!mesh.sharedMesh||mesh.sharedMesh!=sm.sharedMesh){
                skipped++;Debug.LogWarning("TRAINEX exterior: source mesh mismatch "+renderer.name,renderer);continue;
            }
            var current=renderer.sharedMaterials;
            var originals=source.sharedMaterials;
            if(originals.Length!=expected.Length||current.Length!=expected.Length||mesh.sharedMesh.subMeshCount!=expected.Length){
                skipped++;Debug.LogWarning("TRAINEX exterior: slot count mismatch "+renderer.name,renderer);continue;
            }
            // glTFast may reorder primitives. Verify the same material multiset;
            // then use the imported renderer's actual submesh order, never raw JSON order.
            var remaining=new List<string>(expected);
            bool aligned=true;
            foreach(var original in originals)
                if(!original||!remaining.Remove(original.name)){aligned=false;break;}
            if(!aligned||remaining.Count!=0){
                skipped++;Debug.LogWarning("TRAINEX exterior: material name mismatch "+renderer.name,renderer);continue;
            }
            for(int i=0;i<originals.Length;i++){
                Material original=originals[i],target=original;
                if(IsCabGlass(original)&&glass)target=glass;
                else if(specs.TryGetValue(original.name,out var spec)){
                    if(!cache.TryGetValue(original.name,out target)){
                        string assetName="TRAINEX_Exterior_"+original.name;
                        string assetPath="Assets/TRAINEX/Settings/"+assetName+".mat";
                        target=AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                        if(!target){target=new Material(shader){name=assetName};AssetDatabase.CreateAsset(target,assetPath);}
                        Undo.RecordObject(target,"TRAINEX PBR material");
                        // Reset shader/keywords to avoid stale transparent or unlit state.
                        target.shader=shader;
                        target.shaderKeywords=new string[0];
                        var c=spec[0];var p=spec[1];
                        target.SetColor("_BaseColor",new Color(c.x,c.y,c.z,c.w).gamma);
                        target.SetTexture("_BaseMap",null);
                        target.SetFloat("_WorkflowMode",1);
                        target.SetFloat("_Metallic",p.x);
                        target.SetFloat("_Smoothness",p.y);
                        target.SetFloat("_Cull",p.z>.5f?(float)CullMode.Off:(float)CullMode.Back);
                        target.SetFloat("_Surface",0);
                        target.SetFloat("_AlphaClip",0);
                        target.SetFloat("_ZWrite",1);
                        target.SetFloat("_SrcBlend",(float)BlendMode.One);
                        target.SetFloat("_DstBlend",(float)BlendMode.Zero);
                        target.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
                        target.SetFloat("_DstBlendAlpha",(float)BlendMode.Zero);
                        target.SetFloat("_ReceiveShadows",1);
                        target.SetFloat("_SpecularHighlights",1);
                        target.SetFloat("_EnvironmentReflections",1);
                        target.SetOverrideTag("RenderType","Opaque");
                        target.renderQueue=(int)RenderQueue.Geometry;
                        target.SetShaderPassEnabled("ShadowCaster",true);
                        target.SetShaderPassEnabled("DepthOnly",true);
                        EditorUtility.SetDirty(target);
                        cache.Add(original.name,target);
                    }
                }
                // Textured/emissive/transmission materials retain the original
                // glTFast material instead of being turned into a flat color.
                current[i]=target;restored++;
            }
            Undo.RecordObject(renderer,"TRAINEX restore verified exterior slots");
            renderer.sharedMaterials=current;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorUtility.SetDirty(renderer);
        }
        Debug.Log($"TRAINEX exterior: {restored} source-verified slots restored; {skipped} renderers skipped. If the main livery is absent from Body_Paint, bake it in Blender and re-export.");
    }

    static void ApplyCabinOcclusion(Transform model)
    {
        // Solid shell geometry already contains the window openings. Two-sided
        // shadow casting prevents back-face culling from opening light leaks.
        var shellNames=new HashSet<string>{"Cab_Shell_A","Cab_Shell_B","Body_Shell_Machine","Cab_Seam_A","Cab_Seam_B"};
        foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true)){
            if(!shellNames.Contains(renderer.name))continue;
            Undo.RecordObject(renderer,"TRAINEX cabin shell shadows");
            renderer.shadowCastingMode=ShadowCastingMode.TwoSided;
            renderer.receiveShadows=true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorUtility.SetDirty(renderer);
        }
        // Window renderer stays active. Its glass material does not cast a shadow;
        // its opaque frame/frit material still can.
        foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true)){
            if(renderer.name!="Cab_A_Glazing"&&renderer.name!="Cab_B_Glazing")continue;
            Undo.RecordObject(renderer,"TRAINEX opaque window-frame shadows");
            renderer.shadowCastingMode=ShadowCastingMode.On;
            renderer.receiveShadows=true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorUtility.SetDirty(renderer);
        }
    }

    static void ApplyLighting(Scene scene)
    {
        // Neutral daylight, not a boosted flat ambient light or a camera lamp.
        var skyShader=Shader.Find("Skybox/Procedural");
        if(skyShader){
            const string skyPath="Assets/TRAINEX/Settings/TRAINEX_Daylight_Sky.mat";
            var sky=AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if(!sky){sky=new Material(skyShader){name="TRAINEX_Daylight_Sky"};AssetDatabase.CreateAsset(sky,skyPath);}
            Undo.RecordObject(sky,"TRAINEX daylight sky");
            sky.SetColor("_SkyTint",new Color(.55f,.61f,.68f));
            sky.SetColor("_GroundColor",new Color(.33f,.32f,.30f));
            sky.SetFloat("_AtmosphereThickness",1.1f);
            sky.SetFloat("_Exposure",.9f);
            RenderSettings.skybox=sky;EditorUtility.SetDirty(sky);
        }
        RenderSettings.defaultReflectionMode=DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity=.65f;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        // Ambient is indirect fill, kept deliberately low inside the opaque cabin.
        RenderSettings.ambientSkyColor=new Color(.32f,.37f,.43f);
        RenderSettings.ambientEquatorColor=new Color(.23f,.25f,.27f);
        RenderSettings.ambientGroundColor=new Color(.15f,.15f,.14f);
        RenderSettings.ambientIntensity=1f;
        foreach(var root in scene.GetRootGameObjects()){
            foreach(var light in root.GetComponentsInChildren<Light>(true)){
                if(light.name=="TRAINEX_Sun"&&light.type==LightType.Directional){
                    Undo.RecordObject(light,"TRAINEX daylight shadows");
                    Undo.RecordObject(light.transform,"TRAINEX sun angle");
                    light.enabled=true;light.transform.rotation=Quaternion.Euler(42f,-35f,0f);
                    light.intensity=1.18f;light.color=new Color(1f,.97f,.94f);
                    light.shadows=LightShadows.Soft;
                    light.shadowStrength=1f; // no sunlight leaking through partly transparent shadows
                    light.shadowBias=.025f;
                    light.shadowNormalBias=.06f; // lower than the former .30
                    light.shadowNearPlane=.05f;
                    var data=light.GetComponent<UniversalAdditionalLightData>();
                    if(data){
                        var settings=new SerializedObject(data);
                        var usePipeline=settings.FindProperty("m_UsePipelineSettings");
                        if(usePipeline!=null&&usePipeline.propertyType==SerializedPropertyType.Boolean)usePipeline.boolValue=false;
                        settings.ApplyModifiedProperties();
                        EditorUtility.SetDirty(data);
                    }
                    RenderSettings.sun=light;EditorUtility.SetDirty(light);
                }
                if(light.name=="TRAINEX_Subtle_Cabin_Fill_Light"||light.GetComponentInParent<Camera>(true)!=null){
                    Undo.RecordObject(light,"TRAINEX remove camera fill");light.enabled=false;EditorUtility.SetDirty(light);
                }
            }
            foreach(var volume in root.GetComponentsInChildren<Volume>(true))
                if(volume.name=="TRAINEX_URP_SemiRealistic_Grade"){
                    Undo.RecordObject(volume,"TRAINEX disable forced grade");volume.enabled=false;EditorUtility.SetDirty(volume);
                }
            foreach(var camera in root.GetComponentsInChildren<Camera>(true)){
                if(camera.name!="TRAINEX_Driver_Camera")continue;
                Undo.RecordObject(camera,"TRAINEX camera sharpness");
                camera.allowMSAA=true;camera.allowHDR=true;camera.allowDynamicResolution=false;
                var data=camera.GetComponent<UniversalAdditionalCameraData>();
                if(data){
                    Undo.RecordObject(data,"TRAINEX disable redundant post-process AA");
                    data.antialiasing=AntialiasingMode.None;data.renderPostProcessing=false;
                    EditorUtility.SetDirty(data);
                }
                EditorUtility.SetDirty(camera);
            }
        }
        DynamicGI.UpdateEnvironment();
        if(!RenderSettings.sun)Debug.LogWarning("TRAINEX: daylight sun not found.");
    }
    // TRAINEX REALISTIC EXTERIOR END

    [MenuItem("TRAINEX/Diagnostics/Inspect Selected Materials", false, 204)]
    static void InspectMaterials()
    {
        foreach (var go in Selection.gameObjects)
            foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var mat in renderer.sharedMaterials)
                    if (mat) Debug.Log($"{renderer.name}: {mat.name} | {mat.shader.name}", renderer);
    }
}

internal static class TrainexMaterialAudit {
    const string SourcePrefab = "Assets/TRAINEX/Models/TRAINEX_Cabin.glb";
    [MenuItem("TRAINEX/Diagnostics/Audit Scene Materials", false, 203)]
    static void Audit() {
        var cameraObj = GameObject.Find("TRAINEX_Driver_Camera");
        var model = GameObject.Find("TRAINEX_Cabin_Source_GLTF");
        if (cameraObj == null || model == null) {
            EditorUtility.DisplayDialog("TRAINEX audit", "Open TRAINEX_DriverCab scene first.", "OK");
            return;
        }
        int missing = 0, body = 0, glass = 0, cuttersVisible = 0;
        foreach (var r in model.GetComponentsInChildren<Renderer>(true)) {
            if (r.name.StartsWith("CUT_", StringComparison.OrdinalIgnoreCase) && r.enabled) cuttersVisible++;
            foreach (var mat in r.sharedMaterials) {
                if (mat == null) { missing++; continue; }
                if (mat.name.StartsWith("Body_Paint", StringComparison.OrdinalIgnoreCase) ||
                    mat.name == "TRAINEX_URP_CabShell_Matte") body++;
                if (mat.name.StartsWith("Glass_Cab", StringComparison.OrdinalIgnoreCase) ||
                    mat.name.StartsWith("TRAINEX_Glass_Visibility", StringComparison.OrdinalIgnoreCase)) glass++;
            }
        }
        var cam = cameraObj.GetComponent<Camera>();
        string report = "Unity camera: " + cameraObj.transform.position.ToString("F3") +
                        "\nClipping: " + cam.nearClipPlane + " to " + cam.farClipPlane +
                        "\nVisible CUT_ renderers: " + cuttersVisible +
                        "\nBody_Paint slots: " + body +
                        "\nGlass_Cab slots: " + glass +
                        "\nMissing material slots: " + missing +
                        "\nNo source material or mesh was modified.";
        UnityEngine.Debug.Log("TRAINEX material/camera audit:\n" + report);
        EditorUtility.DisplayDialog("TRAINEX audit (no changes)", report, "OK");
    }
    [MenuItem("TRAINEX/Diagnostics/Audit Imported GLB Materials", false, 206)]
    public static void AuditMaterials()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefab);
        if (source == null)
        {
            Debug.LogWarning("TRAINEX: missing source GLB prefab at " + SourcePrefab);
            return;
        }
        int foundBody = 0, foundGlass = 0;
        foreach (var renderer in source.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var material in renderer.sharedMaterials)
            {
                if (material == null) continue;
                if (material.name.StartsWith("Body_Paint", StringComparison.OrdinalIgnoreCase))
                {
                    foundBody++;
                    string value = material.HasProperty("_BaseColor") ?
                        material.GetColor("_BaseColor").ToString("F3") : "no _BaseColor property";
                    Debug.Log("TRAINEX BODY PAINT: " + material.name + ", Unity baseColor=" + value +
                              ", shader=" + material.shader.name +
                              ". Compare against the saved native scene material.");
                }
                else if (material.name.StartsWith("Glass_Cab", StringComparison.OrdinalIgnoreCase))
                {
                    foundGlass++;
                    Debug.Log("TRAINEX GLASS: " + material.name + ", shader=" + material.shader.name +
                              ", queue=" + material.renderQueue +
                              ". The older GLB exports as OPAQUE. Verify the scene-only Glass_Cab override.");
                }
            }
        }
        Debug.Log("TRAINEX MATERIAL AUDIT: Body_Paint slots=" + foundBody +
                  "; Glass_Cab slots=" + foundGlass +
                  ". This audit made NO modifications.");
    }
}
#endif
