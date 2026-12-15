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
            foreach (var propertyName in new[]{"m_SupportsHDR","m_MainLightShadowsSupported","m_AdditionalLightShadowsSupported","m_SoftShadowsSupported","m_ReflectionProbeBlending","m_ReflectionProbeBoxProjection"}) {
                var property = shadowSettings.FindProperty(propertyName);
                if (property != null && property.propertyType == SerializedPropertyType.Boolean) property.boolValue = true;
            }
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
        var glass = AssetDatabase.LoadAssetAtPath<Material>(GlassPath);
        int restored = 0;
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true)) {
            if (renderer.name.StartsWith("CUT_", StringComparison.OrdinalIgnoreCase)) continue;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
            if (!source) continue;
            var mesh = renderer.GetComponent<MeshFilter>();
            var sourceMesh = source.GetComponent<MeshFilter>();
            if (!mesh || !sourceMesh || mesh.sharedMesh != sourceMesh.sharedMesh) continue;
            var current = renderer.sharedMaterials;
            var originals = source.sharedMaterials;
            if (current.Length != originals.Length) continue;
            bool dirty = false;
            for (int i = 0; i < current.Length; i++) {
                var original = originals[i];
                if (!original) continue;
                var previous = current[i];
                bool generated = previous && previous.name.StartsWith("TRAINEX_Exterior_", StringComparison.Ordinal)
                    && AssetDatabase.GetAssetPath(previous).StartsWith("Assets/TRAINEX/Settings/", StringComparison.Ordinal);
                if (IsCabGlass(original) && glass) {
                    if (previous != glass) { current[i] = glass; dirty = true; }
                } else if (generated || IsLegacyOpaque(previous) || !previous) {
                    current[i] = original; dirty = true; restored++;
                }
            }
            if (!dirty) continue;
            Undo.RecordObject(renderer, "Restore current GLB material slots");
            renderer.sharedMaterials = current;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorUtility.SetDirty(renderer);
        }
        Debug.Log("TRAINEX: restored " + restored + " generated material overrides from current GLB. Procedural Blender materials require baked textures.");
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
        RenderSettings.reflectionIntensity=.85f;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        // Ambient is indirect fill, kept deliberately low inside the opaque cabin.
        RenderSettings.ambientSkyColor=new Color(.38f,.38f,.38f);
        RenderSettings.ambientEquatorColor=new Color(.30f,.30f,.30f);
        RenderSettings.ambientGroundColor=new Color(.19f,.19f,.19f);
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
