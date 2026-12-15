#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Trainex;

public static class TrainexBakedMaterialTools {
    [MenuItem("TRAINEX/Rendering/Restore Baked Materials and Audit", false, 1)]
    static void Apply() {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            scene.path != "Assets/TRAINEX/Scenes/TRAINEX_DriverCab.unity") {
            Debug.LogWarning("Open TRAINEX_DriverCab outside Play Mode."); return;
        }
        var glass = UnityEngine.Object.FindFirstObjectByType<TrainexGlassPreserver>();
        if (!glass || !glass.importedModel) { Debug.LogError("TRAINEX: imported model missing"); return; }
        var model = glass.importedModel;
        if (!EditorUtility.DisplayDialog("TRAINEX baked materials",
            "Restore source material slots on shell and railway/ground meshes only, hide cutter renderers, and audit the current scene. Control materials and camera pose are preserved.",
            "Apply", "Cancel")) return;
        int changed=0, bad=0, baked=0, cavity=0, cutters=0, bindings=0;
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true)) {
            string n=r.name;
            if (n.StartsWith("CUT_", StringComparison.Ordinal)) {
                if (r.enabled) {
                    Undo.RecordObject(r,"Hide cutter"); r.enabled=false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
                cutters++; continue;
            }
            bool shell=n=="Cab_Shell_B" || n=="Cab_Shell_A" || n=="Body_Shell_Machine" ||
                n=="Cab_Seam_A" || n=="Cab_Seam_B";
            bool environment=n.StartsWith("ENV_",StringComparison.Ordinal)||n=="Ground";
            if (!environment) {
                for (var t=r.transform.parent; t && t!=model; t=t.parent)
                    if (t.name=="Elevated_Railroad") { environment=true; break; }
            }
            if (!shell&&!environment) continue;
            var src=PrefabUtility.GetCorrespondingObjectFromSource(r);
            var mf=r.GetComponent<MeshFilter>();
            var sf=src?src.GetComponent<MeshFilter>():null;
            if (!src||!mf||!sf||mf.sharedMesh!=sf.sharedMesh) {
                bad++; Debug.LogWarning("TRAINEX stale/missing prefab mesh: "+n); continue;
            }
            var mats=src.sharedMaterials;
            if (mats.Length!=mf.sharedMesh.subMeshCount) {
                bad++; Debug.LogWarning("TRAINEX unexpected material slot count: "+n); continue;
            }
            Undo.RecordObject(r,"Restore baked source material slots");
            r.sharedMaterials=mats;
            if (shell) { r.shadowCastingMode=ShadowCastingMode.TwoSided; r.receiveShadows=true; }
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            EditorUtility.SetDirty(r); changed++;
            bool wall=false,dark=false;
            foreach (var mat in mats) {
                if (!mat) {bad++;continue;}
                if (mat.name.StartsWith("Body_Paint_Baked_",StringComparison.Ordinal) &&
                    ((mat.HasProperty("_BaseColorTexture") && mat.GetTexture("_BaseColorTexture")) ||
                     (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap")) ||
                     (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex")))) baked++;
                if (mat.name.StartsWith("Cab_Interior_Wall",StringComparison.Ordinal)) wall=true;
                if (mat.name.StartsWith("Interior_Dark",StringComparison.Ordinal)) dark=true;
            }
            if ((n=="Cab_Shell_B"||n=="Cab_Shell_A") && wall&&dark) cavity++;
        }
        var cabin=UnityEngine.Object.FindFirstObjectByType<TrainexCabinRuntime>();
        if (!cabin || !cabin.driverCamera || !cabin.screen1 || !cabin.screen2 ||
            !cabin.masterReference || cabin.masterParts==null || cabin.masterParts.Length==0) bindings++;
        var driver=UnityEngine.Object.FindFirstObjectByType<TrainexFlyCamera>();
        if (!driver) bindings++;
        EditorSceneManager.MarkSceneDirty(scene);
        string report=$"Restored renderers: {changed}\nBaked paint slots: {baked}\nShells with cavity materials: {cavity}\nHidden cutter helpers: {cutters}\nStale/missing material or mesh slots: {bad}\nMissing critical control bindings: {bindings}";
        if (baked==0 || cavity==0 || bad>0 || bindings>0)
            Debug.LogWarning("TRAINEX material audit incomplete:\n"+report);
        else Debug.Log("TRAINEX material audit:\n"+report);
        EditorUtility.DisplayDialog("TRAINEX audit",report+"\nInspect Game view before saving or building.","OK");
    }
}
#endif
