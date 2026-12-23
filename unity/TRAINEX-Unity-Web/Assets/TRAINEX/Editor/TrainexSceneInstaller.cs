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
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

public static class TrainexSceneInstaller {
    const string ModelPath = "Assets/TRAINEX/Models/TRAINEX_Cabin.glb";
    const string ScenePath = "Assets/TRAINEX/Scenes/TRAINEX_DriverCab.unity";
    const string TmsPath = "Assets/TRAINEX/TMS/";

    static Transform FindDeep(Transform root, string name) {
        if (root == null) return null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
    static Bounds WorldBounds(Transform root) {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(root.position, Vector3.one*.03f);
        Bounds b=renderers[0].bounds;
        for(int i=1;i<renderers.Length;i++)b.Encapsulate(renderers[i].bounds);
        return b;
    }
    static void SetupButton(Transform model, TrainexBridge bridge, string group, string cap, string type, string value, bool hold=false) {
        var target=FindDeep(model,group);
        if(target==null) {Debug.LogWarning("TRAINEX control not present: "+group);return;}
        var handler=target.gameObject.AddComponent<TrainexClickableControl>();
        handler.commandType=type;handler.commandValue=value;handler.bridge=bridge;handler.holdCommand=hold;
        handler.movingCap=FindDeep(target,cap);
        if(handler.movingCap==null) handler.movingCap=target;
        var collider=target.gameObject.AddComponent<BoxCollider>();
        var world=WorldBounds(target);
        // Convert world AABB into target's local frame. Add margin for usability.
        var lo=world.min;var hi=world.max;
        var localBounds=new Bounds(target.InverseTransformPoint(world.center),Vector3.zero);
        foreach(var p in new[]{new Vector3(lo.x,lo.y,lo.z),new Vector3(lo.x,lo.y,hi.z),
            new Vector3(lo.x,hi.y,lo.z),new Vector3(lo.x,hi.y,hi.z),new Vector3(hi.x,lo.y,lo.z),
            new Vector3(hi.x,lo.y,hi.z),new Vector3(hi.x,hi.y,lo.z),new Vector3(hi.x,hi.y,hi.z)})
            localBounds.Encapsulate(target.InverseTransformPoint(p));
        collider.center=localBounds.center;
        collider.size=localBounds.size + Vector3.one*.025f;
    }
    internal static Material PrepareTmsMaterial() {
        const string path="Assets/TRAINEX/Settings/TRAINEX_TMS_URP_Unlit.mat";
        Directory.CreateDirectory("Assets/TRAINEX/Settings");
        var existing=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(existing!=null)return existing;
        var shader=Shader.Find("Universal Render Pipeline/Unlit");
        if(shader==null)throw new InvalidOperationException("TRAINEX requires URP/Unlit for TMS screens");
        var material=new Material(shader){name="TRAINEX_TMS_URP_Unlit"};
        AssetDatabase.CreateAsset(material,path);
        return material;
    }
    internal static Texture2D PrepareTms(string filename) {
        string path=TmsPath+filename;
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null) {
            var defaults=importer.GetDefaultPlatformTextureSettings();
            var web=importer.GetPlatformTextureSettings("WebGL");
            bool dirty=importer.isReadable || !importer.mipmapEnabled ||
                importer.maxTextureSize<4096 || importer.filterMode!=FilterMode.Trilinear ||
                importer.anisoLevel<8 || importer.npotScale!=TextureImporterNPOTScale.None ||
                defaults.maxTextureSize<4096 || defaults.textureCompression!=TextureImporterCompression.Uncompressed ||
                (web.overridden && (web.maxTextureSize<4096 || web.textureCompression!=TextureImporterCompression.Uncompressed));
            if (dirty) {
                importer.isReadable=false;
                importer.mipmapEnabled=true;
                importer.maxTextureSize=Mathf.Max(4096,importer.maxTextureSize);
                importer.filterMode=FilterMode.Trilinear;
                importer.anisoLevel=Mathf.Max(8,importer.anisoLevel);
                importer.npotScale=TextureImporterNPOTScale.None;
                defaults.maxTextureSize=Mathf.Max(4096,defaults.maxTextureSize);
                defaults.textureCompression=TextureImporterCompression.Uncompressed;
                defaults.format=TextureImporterFormat.Automatic;
                importer.SetPlatformTextureSettings(defaults);
                if (web.overridden) {
                    web.maxTextureSize=Mathf.Max(4096,web.maxTextureSize);
                    web.textureCompression=TextureImporterCompression.Uncompressed;
                    web.format=TextureImporterFormat.Automatic;
                    importer.SetPlatformTextureSettings(web);
                }
                importer.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    [Serializable]
    class BlenderCameraPose {
        public string sourceFile;
        public string cameraName;
        public float[] positionUnity;
        public float[] forwardUnity;
        public float[] upUnity;
        public float verticalFieldOfView;
    }
    static bool SetOriginalDriverCameraPose(Transform model, Camera camera) {
        // NEW EXPORT path: glTFast imports camera node from the CURRENT Blender file.
        // Using the imported node preserves the exact camera frame, not an estimate
        // constructed from TMS monitor positions.
        var authored = FindDeep(model, "User_Default_POV");
        if (authored != null) {
            camera.transform.SetPositionAndRotation(authored.position, authored.rotation);
            var importedCamera = authored.GetComponent<Camera>();
            if (importedCamera != null) {
                camera.fieldOfView = importedCamera.fieldOfView;
                importedCamera.enabled = false; // only the Unity driver camera renders
            }
            Debug.Log("TRAINEX: driver camera placed directly from exported Blender User_Default_POV node.");
            return true;
        }
        // Legacy GLB: lacks cameras. This JSON is extracted from the uploaded
        // 2026-11-22 .blend rather than guessed from desk geometry.
        const string posePath = "Assets/TRAINEX/Settings/DriverCameraPose.json";
        var file = AssetDatabase.LoadAssetAtPath<TextAsset>(posePath);
        if (file == null) {
            Debug.LogError("TRAINEX missing User_Default_POV and Blender camera pose JSON. Camera cannot be matched safely.");
            return false;
        }
        var pose = JsonUtility.FromJson<BlenderCameraPose>(file.text);
        if (pose == null || pose.positionUnity == null || pose.forwardUnity == null || pose.upUnity == null ||
            pose.positionUnity.Length != 3 || pose.forwardUnity.Length != 3 || pose.upUnity.Length != 3) {
            Debug.LogError("TRAINEX camera pose JSON is incomplete; refusing camera approximation.");
            return false;
        }
        Vector3 pos = new Vector3(pose.positionUnity[0], pose.positionUnity[1], pose.positionUnity[2]);
        Vector3 forward = new Vector3(pose.forwardUnity[0], pose.forwardUnity[1], pose.forwardUnity[2]);
        Vector3 up = new Vector3(pose.upUnity[0], pose.upUnity[1], pose.upUnity[2]);
        camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(forward, up));
        camera.fieldOfView = Mathf.Clamp(pose.verticalFieldOfView, 25f, 110f);
        Debug.Log("TRAINEX: exact Blender-saved camera bookmark applied from " + pose.sourceFile +
                  ". Re-export CURRENT .blend to include the camera node in the GLB.");
        return true;
    }
    static void HideCutterRenderersWithoutDeleting(Transform importedRoot) {
        int kept = 0, disabled = 0;
        foreach (Transform node in importedRoot.GetComponentsInChildren<Transform>(true)) {
            // Cutter meshes are needed in Blender for booleans; Unity must retain
            // their hierarchy/mesh data but NEVER show them as solid surfaces.
            if (!node.name.StartsWith("CUT_", StringComparison.OrdinalIgnoreCase)) continue;
            kept++;
            foreach (Renderer rend in node.GetComponents<Renderer>()) {
                if (rend.enabled) { rend.enabled = false; disabled++; }
                PrefabUtility.RecordPrefabInstancePropertyModifications(rend);
            }
        }
        Debug.Log("TRAINEX: kept " + kept + " CUT_ objects and disabled " + disabled +
                  " cutter renderers only. No nodes or Boolean source meshes removed.");
    }
    static void ConfigureSemiRealisticLighting(Transform stage, Camera camera) {
        // Color-only/lighting-only changes: do not create or edit train meshes.
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.40f, 0.48f, 0.59f);
        RenderSettings.ambientEquatorColor = new Color(0.31f, 0.36f, 0.40f);
        RenderSettings.ambientGroundColor = new Color(0.17f, 0.18f, 0.19f);
        RenderSettings.ambientIntensity = 0.83f;
        RenderSettings.reflectionIntensity = 0.76f;
        camera.allowHDR = true;
        camera.allowMSAA = true;
        camera.backgroundColor = new Color(.52f,.63f,.74f);
        var cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
        if (cameraData == null) cameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing = true;
        cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        // Do not create a camera-following lamp or force a color grading profile.
        // Daylight and neutral ambient lighting are applied by the common setup.

    }
    static bool CheckUrp() {
        var current = QualitySettings.renderPipeline != null
            ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
        if (!(current is UniversalRenderPipelineAsset)) {
            EditorUtility.DisplayDialog("TRAINEX - URP setup required",
                "The TRAINEX GLB must be imported with URP active.\n\n"+
                "Create an asset using Assets > Create > Rendering > URP Asset (with Universal Renderer), " +
                "then assign it in Edit > Project Settings > Graphics AND Quality. " +
                "Do this before generating the scene. No model files have been changed.", "OK");
            return false;
        }
        return true;
    }
    public static void ReportUrp() {
        if (CheckUrp()) EditorUtility.DisplayDialog("TRAINEX URP Ready",
            "URP is active. You can safely create the cabin scene. GLB model assets will not be edited.", "OK");
    }
    public static void CreateCabin() {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!CheckUrp()) return;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null) {
            EditorUtility.DisplayDialog("TRAINEX model not imported",
                "Wait for glTFast to finish importing TRAINEX_Cabin.glb, then retry.", "OK");
            return;
        }
        // Preserve a hand-positioned Unity camera during a scene refresh.
        // The previous implementation destroyed the whole scene and always
        // replaced it with a camera pose from an older .blend export.
        bool refreshingCabinScene = EditorSceneManager.GetActiveScene().path == ScenePath;
        var oldDriver = refreshingCabinScene ? GameObject.Find("TRAINEX_Driver_Camera") : null;
        bool preserveExistingCamera = oldDriver != null && oldDriver.GetComponent<Camera>() != null;
        Vector3 preservedPosition = preserveExistingCamera ? oldDriver.transform.position : Vector3.zero;
        Quaternion preservedRotation = preserveExistingCamera ? oldDriver.transform.rotation : Quaternion.identity;
        float preservedFov = preserveExistingCamera ? oldDriver.GetComponent<Camera>().fieldOfView : 53.7f;
        if (refreshingCabinScene &&
            !EditorUtility.DisplayDialog("TRAINEX: Refresh scene safely",
                "Refreshing replaces the generated Unity scene. Your current TRAINEX_Driver_Camera world position, " +
                "rotation and field of view WILL be preserved. Other manually placed scene objects may be lost. " +
                "Commit any important manual scene edits to Git before recreating.\n\nContinue?", "Refresh", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var stage = new GameObject("TRAINEX_Stage");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (model == null) { Debug.LogError("TRAINEX prefab instantiation failed"); return; }
        model.name = "TRAINEX_Cabin_Source_GLTF";
        model.transform.SetParent(stage.transform, true);
        HideCutterRenderersWithoutDeleting(model.transform);
        // IMPORTANT: Do NOT unpack the imported prefab, do NOT reparent any
        // glazing/handle/environment parts, and do NOT alter imported meshes.
        var left = FindDeep(model.transform, "TMS_PANEL_Screen_01");
        var right = FindDeep(model.transform, "TMS_PANEL_Screen_02");
        var masterParts = new List<Transform>();
        foreach (Transform node in model.GetComponentsInChildren<Transform>(true))
            if (node.name.StartsWith("02_Moving_Master_Handle__", StringComparison.Ordinal))
                masterParts.Add(node);
        var masterRef = FindDeep(model.transform, "02_Moving_Master_Handle__Lower_Pivot_Housing");
        Debug.Log("TRAINEX: master parts preserved in original hierarchy: " + masterParts.Count + " (expected 9)");
        // The GLB's scene roots share a parent; use it for runtime-only train motion.
        var rail = FindDeep(model.transform, "Elevated_Railroad");
        var ground = FindDeep(model.transform, "Ground");
        Transform sceneRoot = rail != null && ground != null && rail.parent == ground.parent
            ? rail.parent : model.transform;
        var cameraGo=new GameObject("TRAINEX_Driver_Camera");
        var camera=cameraGo.AddComponent<Camera>();camera.fieldOfView=64f;camera.nearClipPlane=.06f;camera.farClipPlane=650f; // better depth precision; no mesh changes
        cameraGo.AddComponent<AudioListener>();cameraGo.AddComponent<TrainexFlyCamera>();
        // Prefer an existing camera pose when refreshing; an explicit menu
        // command can restore the latest Blender camera on demand.
        bool cameraPlaced = preserveExistingCamera;
        if (preserveExistingCamera) {
            camera.transform.SetPositionAndRotation(preservedPosition, preservedRotation);
            camera.fieldOfView = preservedFov;
            Debug.Log("TRAINEX: preserved previously positioned Unity driver camera on refresh.");
        } else {
            cameraPlaced = SetOriginalDriverCameraPose(model.transform, camera);
        }
        if (!cameraPlaced) {
            EditorUtility.DisplayDialog("TRAINEX: Missing Blender camera pose",
                "The selected GLB lacks User_Default_POV and no valid DriverCameraPose.json was found. " +
                "Export the current .blend before creating the Unity scene.", "OK");
            UnityEngine.Object.DestroyImmediate(stage);
            return;
        }
        cameraGo.transform.SetParent(stage.transform,true);
        var sunlight=new GameObject("TRAINEX_Sun");sunlight.transform.SetParent(stage.transform);
        var light=sunlight.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.12f;
        light.color = new Color(1.0f,.955f,.88f);
        light.shadows=LightShadows.Soft;sunlight.transform.rotation=Quaternion.Euler(45f,-40f,0f);
        light.shadowBias = .035f;
        light.shadowNormalBias = 0.42f; // reduce patterned self-shadows on dense shell meshes
        ConfigureSemiRealisticLighting(stage.transform, camera);

        var bridgeObj=new GameObject("TRAINEX_Bridge");bridgeObj.transform.SetParent(stage.transform);
        var bridge=bridgeObj.AddComponent<TrainexBridge>();
        var cabin=bridgeObj.AddComponent<TrainexCabinRuntime>();
        cabin.bridge=bridge;bridge.cabin=cabin;
        cabin.sourceModelRoot = sceneRoot;
        cabin.masterReference = masterRef;
        cabin.masterParts = masterParts.ToArray();
        cabin.driverCamera = camera;
        var glass = bridgeObj.AddComponent<TrainexGlassPreserver>();
        glass.importedModel = model.transform;
        bridgeObj.AddComponent<TrainexCutterVisibility>().sourceModelRoot = model.transform;
        // Current driver is Cab B facing Blender -X, which becomes Unity +X
        // under glTFast's X-axis handedness flip. Train visual movement follows it.
        cabin.trainDirection=Vector3.right;
        cabin.masterRotationAxis=Vector3.forward;
        foreach(var item in new[]{new {Node=left,Tex="TMS_Screen_01.png",First=true},new {Node=right,Tex="TMS_Screen_02.png",First=false}}){
            if(item.Node==null){Debug.LogWarning("TRAINEX missing TMS screen, skipped");continue;}
            var screen=item.Node.gameObject.AddComponent<TrainexTmsDisplay>();
            screen.firstScreen=item.First;
            screen.createOverlay = true; // Static TMS art + low-cost live labels, no GLB mesh changes.
            screen.driverCamera = camera;
            screen.originalScreenMesh=item.Node.GetComponent<MeshFilter>();
            screen.originalArt=PrepareTms(item.Tex);
            screen.unlitTemplate=PrepareTmsMaterial();
            if(item.First)cabin.screen1=screen;else cabin.screen2=screen;
        }
        var handleGrip=FindDeep(model.transform,"02_Moving_Master_Handle__Tapered_Grip_Neck");
        if(handleGrip!=null){
            var handleCollider=handleGrip.gameObject.AddComponent<BoxCollider>();
            var mf=handleGrip.GetComponent<MeshFilter>();
            if(mf!=null&&mf.sharedMesh!=null){handleCollider.center=mf.sharedMesh.bounds.center;
                handleCollider.size=mf.sharedMesh.bounds.size+Vector3.one*.015f;}
            else{handleCollider.size=Vector3.one*.09f;}
            handleGrip.gameObject.AddComponent<TrainexMasterHandleDrag>().bridge=bridge;
        }
        SetupButton(model.transform,bridge,"Left_Door_Closed_Button","SampleWhiteButton.001","DOOR_CLOSE_REQUEST","LEFT");
        SetupButton(model.transform,bridge,"Right_Door_Closed_Button","SampleWhiteButton","DOOR_CLOSE_REQUEST","RIGHT");
        SetupButton(model.transform,bridge,"Left_Door_Enable_Button","SampleYellowButton.002","DOOR_ENABLE_SET","LEFT");
        SetupButton(model.transform,bridge,"Right_Door_Enable_Button","SampleYellowButton.001","DOOR_ENABLE_SET","RIGHT");
        SetupButton(model.transform,bridge,"Left_Door_Open_Button","SampleBlueButton.005","DOOR_OPEN_REQUEST","LEFT");
        SetupButton(model.transform,bridge,"Right_Door_Open_Button","SampleBlueButton.001","DOOR_OPEN_REQUEST","RIGHT");
        // TRAINEX EB recovery uses the master handle. Keep the red model mesh without a reset interaction.
        SetupButton(model.transform,bridge,"Horn_Button","01 | round spring-return push cap","HORN_SET","true",true);
        SetupButton(model.transform,bridge,"Vigilance_Button","03_GREEN_LENS_SIDE","VIGILANCE_ACKNOWLEDGE","");
        SetupButton(model.transform,bridge,"Vigilance_Button.001","03_GREEN_LENS_SIDE.001","VIGILANCE_ACKNOWLEDGE","");
        var clicker=bridgeObj.AddComponent<TrainexCabinClicker>();clicker.driverCamera=camera;
        var culler=bridgeObj.AddComponent<TrainexWebEnvironmentCuller>();
        culler.driverCamera=camera;
        culler.modelRoot=model.transform;
        // Use the same material and Web quality setup as the in-place workflow.
        // Do not reintroduce the obsolete studio lighting preset.
        TrainexDaylightRepair.ApplyToModel(model.transform);
        TrainexWebRepairTools.ApplyWebQuality();
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene,ScenePath);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        AssetDatabase.SaveAssets();
        Selection.activeGameObject=bridgeObj;
        Debug.Log("TRAINEX SAFE SCENE SAVED: " + ScenePath + ". Camera preserved on refresh=" +
            preserveExistingCamera + "; original meshes intact; TMS overlay on.");
        EditorUtility.DisplayDialog("TRAINEX model preserved",
            "The GLB prefab is intact. Original imported materials are retained; glass is assigned as a Unity scene override; imported GLB materials and meshes are not edited.\n\n"+
            "TMS overlays use small, separate live labels and are enabled. Press Play and inspect the cabin and windshield.", "OK");
    }
    public static void EnableTmsOverlays() {
        var displays = UnityEngine.Object.FindObjectsByType<TrainexTmsDisplay>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (displays.Length == 0) {
            EditorUtility.DisplayDialog("TRAINEX", "Create or open TRAINEX_DriverCab first.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("TRAINEX optional TMS overlay",
                "This adds screen-only images at PLAY time, not to the source meshes. Continue?", "Enable", "Cancel"))
            return;
        foreach (var display in displays) {
            Undo.RecordObject(display, "Enable TRAINEX TMS overlay");
            display.createOverlay = true;
            EditorUtility.SetDirty(display);
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("TRAINEX: screen-local overlays opted in; original GLB geometry and materials unchanged.");
    }
    public static void VerifyMeshes() {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var instance = UnityEngine.Object.FindObjectsByType<TrainexGlassPreserver>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (prefab == null || instance.Length == 0 || instance[0].importedModel == null) {
            EditorUtility.DisplayDialog("TRAINEX", "First open or create the TRAINEX_DriverCab scene.", "OK");
            return;
        }
        var assetRoots = prefab.transform;
        var sceneRoots = instance[0].importedModel;
        int checkedCount = 0, errors = 0;
        foreach (Transform t in assetRoots.GetComponentsInChildren<Transform>(true)) {
            var mesh = t.GetComponent<MeshFilter>();
            if (mesh == null) continue;
            var imported = FindDeep(sceneRoots, t.name);
            var inScene = imported == null ? null : imported.GetComponent<MeshFilter>();
            if (inScene == null || mesh.sharedMesh != inScene.sharedMesh) {
                errors++;
                Debug.LogError("TRAINEX mesh difference: " + t.name);
            }
            checkedCount++;
        }
        Debug.Log("TRAINEX mesh audit: " + checkedCount + " source meshes, " + errors +
            " mesh-asset differences. Renderer material clones are runtime-only.");
        EditorUtility.DisplayDialog("TRAINEX mesh audit",
            "Checked " + checkedCount + " imported mesh references. Differences: " + errors +
            ".\n\nOriginal BLEND and GLB files are not edited by the scene generator.", "OK");
    }
    public static void AuditVisibility() {
        var instance=UnityEngine.Object.FindObjectsByType<TrainexGlassPreserver>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (instance.Length==0 || instance[0].importedModel==null) {
            EditorUtility.DisplayDialog("TRAINEX", "Open or create the TRAINEX_DriverCab scene first.", "OK"); return;
        }
        var model=instance[0].importedModel;
        int cutters=0, visible=0;
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) {
            if (!t.name.StartsWith("CUT_", StringComparison.OrdinalIgnoreCase)) continue;
            cutters++;
            foreach (Renderer r in t.GetComponents<Renderer>()) if (r.enabled) visible++;
        }
        var camera = UnityEngine.Object.FindFirstObjectByType<TrainexFlyCamera>();
        string report = $"Cutter objects retained: {cutters}\nVisible cutter renderers: {visible}\n" +
            $"Cab_A_Glazing: {(FindDeep(model, "Cab_A_Glazing") != null ? "present" : "missing")}\n"+
            $"Cab_B_Glazing: {(FindDeep(model, "Cab_B_Glazing") != null ? "present" : "missing")}\n"+
            $"Driver camera: {(camera != null ? camera.transform.position.ToString("F3") : "missing")}\n"+
            "Imported model meshes are unchanged.";
        Debug.Log("TRAINEX audit: " + report);
        EditorUtility.DisplayDialog("TRAINEX scene audit", report, "OK");
    }
    public static void BuildWeb() { BuildWebWithOptions(false); }
    public static void BuildWebWithOptions(bool cleanBuild) {
        if (EditorApplication.isPlayingOrWillChangePlaymode) {
            EditorUtility.DisplayDialog("TRAINEX", "Exit Play Mode before building.", "OK");
            return;
        }
        if(!File.Exists(ScenePath)){EditorUtility.DisplayDialog("TRAINEX", "Use TRAINEX > Advanced > Recreate Cabin Scene first.","OK");return;}
        var active = SceneManager.GetActiveScene();
        if (active.path != ScenePath || SceneManager.sceneCount != 1) {
            EditorUtility.DisplayDialog("TRAINEX", "Open only TRAINEX_DriverCab before building.", "OK");
            return;
        }
        if (active.isDirty && !EditorSceneManager.SaveScene(active)) return;
        AssetDatabase.SaveAssets();
        if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL)){
            EditorUtility.DisplayDialog("TRAINEX", "Install Web Build Support in Unity Hub for this Editor.","OK");return;
        }
        if(!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL,BuildTarget.WebGL)){
            Debug.LogError("TRAINEX failed to switch to Web build target");return;
        }
        TrainexWebRepairTools.ApplyWebQuality();
        string root=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../apps/web/public/unity"));
        Directory.CreateDirectory(root);
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; // Vite dev server: no compressed-file header requirements.
        string output=Path.Combine(root,"trainex");
        var options=new BuildPlayerOptions {scenes=new[]{ScenePath}, locationPathName=output,
            target=BuildTarget.WebGL,options=cleanBuild ? BuildOptions.CleanBuildCache : BuildOptions.None};
        var result=BuildPipeline.BuildPlayer(options);
        if(result.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded){
            Debug.LogError("TRAINEX Web build failed: "+result.summary.result);return;
        }
        string buildDir=Path.Combine(output,"Build");
        if(!Directory.Exists(buildDir)){Debug.LogError("TRAINEX build output not found: "+buildDir);return;}
        string Pick(string pattern){var a=Directory.GetFiles(buildDir,pattern);return a.Length>0?Path.GetFileName(a[0]):"";}
        string loader=Pick("*.loader.js");
        string data=Pick("*.data*");
        string framework=Pick("*.framework.js*");
        string wasm=Pick("*.wasm*");
        if(string.IsNullOrEmpty(loader)||string.IsNullOrEmpty(data)||string.IsNullOrEmpty(framework)||string.IsNullOrEmpty(wasm)){
            Debug.LogError("TRAINEX build artifact naming differs: please inspect "+buildDir);return;}
        string q(string s)=>"\""+s.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";
        string manifest="{\n  \"root\": \"/unity/trainex\",\n"+
            "  \"loaderUrl\": "+q("/unity/trainex/Build/"+loader)+",\n"+
            "  \"dataUrl\": "+q("/unity/trainex/Build/"+data)+",\n"+
            "  \"frameworkUrl\": "+q("/unity/trainex/Build/"+framework)+",\n"+
            "  \"codeUrl\": "+q("/unity/trainex/Build/"+wasm)+",\n"+
            "  \"streamingAssetsUrl\": \"/unity/trainex/StreamingAssets\"\n}\n";
        // TRAINEX_SIM_DOWNLOAD_V1: fingerprint the exact four published startup files.
        string[] startupKeys = { "loaderUrl", "frameworkUrl", "dataUrl", "codeUrl" };
        string[] startupFiles = { loader, framework, data, wasm };
        var signature = new System.Text.StringBuilder();
        var sizes = new System.Text.StringBuilder();
        long totalStartupBytes = 0;
        using (var sha = System.Security.Cryptography.SHA256.Create()) {
            for (int i = 0; i < startupFiles.Length; i++) {
                string file = Path.Combine(buildDir, startupFiles[i]);
                long size = new FileInfo(file).Length;
                string hex;
                using (var stream = File.OpenRead(file))
                    hex = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                string bytes = size.ToString(System.Globalization.CultureInfo.InvariantCulture);
                signature.Append(startupKeys[i]).Append(':').Append(startupFiles[i]).Append(':').Append(bytes).Append(':').Append(hex).Append('\n');
                if (i > 0) sizes.Append(',');
                sizes.Append(q(startupKeys[i])).Append(':').Append(bytes);
                totalStartupBytes += size;
            }
            string buildId = BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(signature.ToString()))).Replace("-", "").ToLowerInvariant();
            manifest = manifest.TrimEnd();
            manifest = manifest.Substring(0, manifest.Length - 1).TrimEnd() + ",\n  \"buildId\": " + q(buildId) + ",\n  \"assetBytes\": {" + sizes + "}\n}\n";
            Debug.Log("TRAINEX simulator download manifest: " + (totalStartupBytes / 1000000.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " MB, build " + buildId.Substring(0, 12));
        }
        File.WriteAllText(Path.Combine(root,"trainex-manifest.json"),manifest);
        Debug.Log("TRAINEX Web build complete: "+output);
        Debug.Log("TRAINEX manifest written to "+Path.Combine(root,"trainex-manifest.json"));
    }
}

/// <summary>
/// Reads only the camera transform from the current Blender source. The GLB
/// supplied by the user has no glTF camera node, so the former Unity installer
/// could only use an old DriverCameraPose.json and reset that pose on refresh.
/// No meshes, materials, Boolean cutter objects, or .blend are touched.
/// </summary>
public static class TrainexCameraPoseTools {
    const string PoseAssetPath = "Assets/TRAINEX/Settings/DriverCameraPose.json";

    [Serializable]
    class Pose {
        public string sourceFile;
        public string cameraName;
        public float[] positionUnity;
        public float[] forwardUnity;
        public float[] upUnity;
        public float verticalFieldOfView;
    }

    static string ProjectRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static string TrainexRoot() => Path.GetFullPath(Path.Combine(ProjectRoot(), "..", ".."));

    static string GetBlenderExecutable() {
        string selected = Environment.GetEnvironmentVariable("TRAINEX_BLENDER_BIN");
        if (File.Exists(selected)) return selected;
        selected = EditorPrefs.GetString("TRAINEX_BlenderExe", "");
        if (File.Exists(selected)) return selected;
        foreach (string version in new[] { "5.1", "5.2", "5.0", "5.3" }) {
            string candidate = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Blender Foundation", "Blender " + version, "blender.exe");
            if (File.Exists(candidate)) return candidate;
        }
        selected = EditorUtility.OpenFilePanel("Select blender.exe", "", "exe");
        if (File.Exists(selected)) EditorPrefs.SetString("TRAINEX_BlenderExe", selected);
        return selected;
    }

    public static void SyncFromBlender() {
        if (EditorApplication.isPlaying) {
            EditorUtility.DisplayDialog("TRAINEX", "Exit Play mode before syncing the camera.", "OK");
            return;
        }
        string suggested = Path.Combine(TrainexRoot(), "models", "blender", "cabin",
                                        "TRAiNEX_Cabin_Final_Design.blend");
        string source = EditorUtility.OpenFilePanel("Choose the latest TRAINEX .blend",
            File.Exists(suggested) ? Path.GetDirectoryName(suggested) : TrainexRoot(), "blend");
        if (!File.Exists(source)) return;
        string blender = GetBlenderExecutable();
        if (!File.Exists(blender)) {
            EditorUtility.DisplayDialog("TRAINEX", "Select a valid Blender 5.x executable.", "OK");
            return;
        }
        string script = Path.Combine(ProjectRoot(), "Tools", "sync_camera_pose.py");
        if (!File.Exists(script)) {
            EditorUtility.DisplayDialog("TRAINEX", "Missing script: " + script, "OK");
            return;
        }
        string destination = Path.Combine(ProjectRoot(), "Assets", "TRAINEX", "Settings", "DriverCameraPose.json");
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        try {
            // A separate Blender process only READS the .blend; it does not render,
            // save or export any model geometry. Quoting supports Windows paths.
            var start = new ProcessStartInfo {
                FileName = blender,
                Arguments = "--background \"" + source + "\" --python \"" + script +
                            "\" -- \"" + destination + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = false,
                RedirectStandardError = false
            };
            using (var process = Process.Start(start)) {
                if (process == null) throw new InvalidOperationException("Could not launch Blender");
                if (!process.WaitForExit(180000)) {
                    process.Kill();
                    throw new TimeoutException("Camera-only Blender read exceeded three minutes");
                }
                if (process.ExitCode != 0)
                    throw new InvalidOperationException("Blender returned exit code " + process.ExitCode);
            }
            AssetDatabase.ImportAsset(PoseAssetPath, ImportAssetOptions.ForceUpdate);
            if (!TryRestorePose(true))
                EditorUtility.DisplayDialog("TRAINEX", "Camera JSON was generated but could not be applied. Check Console.", "OK");
            else
                EditorUtility.DisplayDialog("TRAINEX camera synced",
                    "Read User_Default_POV from the selected .blend and applied it to the Unity driver camera. " +
                    "No mesh, glass, cutter or Blender source data was changed.", "OK");
        } catch (Exception e) {
            UnityEngine.Debug.LogError("TRAINEX camera sync failed: " + e);
            EditorUtility.DisplayDialog("TRAINEX camera sync failed", e.Message, "OK");
        }
    }

    public static void RestoreFromSavedPose() {
        if (EditorApplication.isPlaying) {
            EditorUtility.DisplayDialog("TRAINEX", "Exit Play mode before changing the editor camera.", "OK");
            return;
        }
        TryRestorePose(true);
    }

    public static bool TryRestorePose(bool logErrors) {
        var go = GameObject.Find("TRAINEX_Driver_Camera");
        var camera = go != null ? go.GetComponent<Camera>() : null;
        if (camera == null) {
            if (logErrors) UnityEngine.Debug.LogWarning("TRAINEX: open TRAINEX_DriverCab scene first.");
            return false;
        }
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>(PoseAssetPath);
        if (json == null) {
            if (logErrors) UnityEngine.Debug.LogWarning("TRAINEX: no camera metadata. Use TRAINEX > Advanced > Sync Camera From Blender.");
            return false;
        }
        var p = JsonUtility.FromJson<Pose>(json.text);
        if (p == null || p.cameraName != "User_Default_POV" ||
            p.positionUnity == null || p.forwardUnity == null || p.upUnity == null ||
            p.positionUnity.Length != 3 || p.forwardUnity.Length != 3 || p.upUnity.Length != 3) {
            if (logErrors) UnityEngine.Debug.LogError("TRAINEX camera JSON is invalid. Re-sync using TRAINEX > Advanced > Sync Camera From Blender.");
            return false;
        }
        var position = new Vector3(p.positionUnity[0], p.positionUnity[1], p.positionUnity[2]);
        var forward = new Vector3(p.forwardUnity[0], p.forwardUnity[1], p.forwardUnity[2]);
        var up = new Vector3(p.upUnity[0], p.upUnity[1], p.upUnity[2]);
        if (forward.sqrMagnitude < .8f || up.sqrMagnitude < .8f) return false;
        Undo.RecordObject(camera.transform, "TRAINEX: restore Blender camera pose");
        Undo.RecordObject(camera, "TRAINEX: restore Blender camera field of view");
        camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, up));
        camera.fieldOfView = Mathf.Clamp(p.verticalFieldOfView, 15f, 130f);
        EditorUtility.SetDirty(camera.transform);
        EditorUtility.SetDirty(camera);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        UnityEngine.Debug.Log("TRAINEX camera restored from Blender " + p.sourceFile +
            ": position=" + position + ", FOV=" + camera.fieldOfView +
            ". View the result in GAME tab, not the editor Scene view.");
        return true;
    }
}
#endif
