using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Linq;

public class TrainexControlPanel : EditorWindow {
    Vector2 scroll;
    bool advanced, diagnostics;
    const string Tropical="TRAINEX_Landscape3D", Natural="TRAINEX_NaturalCountryside", Packaged="TRAINEX_PackagedCountryside";
    [MenuItem("TRAINEX/Control Panel")]
    public static void Open(){GetWindow<TrainexControlPanel>("TRAiNEX");}
    static bool IsLandscape(GameObject g){return g.name==Tropical||g.name==Natural||g.name==Packaged;}
    static GameObject[] Roots(){return SceneManager.GetActiveScene().GetRootGameObjects().Where(IsLandscape).ToArray();}
    static bool Ready(){return !EditorApplication.isPlayingOrWillChangePlaymode && SceneManager.GetActiveScene().name=="TRAINEX_DriverCab";}
    static bool Backup(){
        var scene=SceneManager.GetActiveScene();
        if(!Ready()||string.IsNullOrEmpty(scene.path))return false;
        if(!AssetDatabase.IsValidFolder("Assets/TRAINEX/SceneBackups"))AssetDatabase.CreateFolder("Assets/TRAINEX","SceneBackups");
        string path=AssetDatabase.GenerateUniqueAssetPath("Assets/TRAINEX/SceneBackups/DriverCab_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".unity");
        if(!EditorSceneManager.SaveScene(scene,path,true)){Debug.LogError("TRAiNEX backup failed.");return false;}
        Debug.Log("TRAiNEX scene backup: "+path);return true;
    }
    static void Switch(GameObject target){
        if(!Ready()||!target)return;
        var grounds=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>r.name=="Ground").ToArray();
        if(grounds.Length!=1){EditorUtility.DisplayDialog("TRAiNEX","Expected one original Ground renderer. No changes made.","OK");return;}
        Undo.IncrementCurrentGroup(); int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Switch TRAiNEX environment");
        foreach(var g in Roots()){Undo.RecordObject(g,"Switch environment");g.SetActive(g==target);}
        Undo.RecordObject(grounds[0],"Hide original ground");grounds[0].enabled=false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(grounds[0]);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());Undo.CollapseUndoOperations(group);
    }
    static void ActionButton(string label,Action action){if(GUILayout.Button(label))action();}
    static void InvokeOptional(Type type,string name){
        var method=type.GetMethod(name,System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic,null,Type.EmptyTypes,null);
        if(method==null){
            EditorUtility.DisplayDialog("TRAiNEX",name+" is unavailable in the installed editor scripts.","OK");
            return;
        }
        try{method.Invoke(null,null);}
        catch(System.Reflection.TargetInvocationException ex){Debug.LogException(ex.InnerException??ex);}
    }
    void OnGUI(){
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("TRAiNEX Control Panel",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Existing scene is not changed when this panel opens. Save after testing. Environment switches retain both landscapes.",MessageType.Info);
        using(new EditorGUI.DisabledScope(!Ready())){
            EditorGUILayout.LabelField("Daily workflow",EditorStyles.boldLabel);
            ActionButton("Save scene",()=>EditorSceneManager.SaveScene(SceneManager.GetActiveScene()));
            ActionButton("Build website",()=>{if(EditorUtility.DisplayDialog("TRAiNEX","Build the current scene for WebGL?","Build","Cancel"))TrainexSceneInstaller.BuildWeb();});
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Environment",EditorStyles.boldLabel);
            foreach(var g in Roots()){
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(g.name+(g.activeSelf?" (active)":" (inactive)"));
                using(new EditorGUI.DisabledScope(g.activeSelf))ActionButton("Activate",()=>Switch(g));
                EditorGUILayout.EndHorizontal();
            }
            ActionButton("Create scene backup",()=>Backup());
            ActionButton("Preview packaged countryside",()=>{
                if(!Roots().Any(g=>g.name==Tropical)){EditorUtility.DisplayDialog("TRAiNEX","No tropical root found. Preview cancelled to protect current scene.","OK");return;}
                if(Backup())TrainexPackagedCountryside.Open();
            });
            EditorGUILayout.HelpBox("After building a preview, activate TRAINEX_Landscape3D above to restore the tropical environment. Backups are scene copies, not copies of shared assets.",MessageType.None);
            advanced=EditorGUILayout.Foldout(advanced,"Advanced setup and rendering");
            if(advanced){
                ActionButton("Apply cabin setup",()=>{if(Backup())TrainexWebRepairTools.RepairCurrentScene();});
                ActionButton("Restore baked materials and audit",TrainexBakedMaterialTools.Apply);
                ActionButton("Apply Blender-inspired lighting",TrainexRenderingCalibration.Apply);
                ActionButton("Upgrade railway environment",TrainexEnvironmentUpgrade.Apply);
                using(new EditorGUI.DisabledScope(Roots().Any(g=>g.name==Tropical)))ActionButton("Build tropical landscape (only if absent)",()=>{if(Backup())TrainexLandscape.Build();});
                ActionButton("Custom asset countryside",()=>{if(Backup())TrainexNaturalLandscape.Open();});
                ActionButton("Recreate cabin scene (destructive)",()=>{if(EditorUtility.DisplayDialog("TRAiNEX","Recreate the cabin? Existing scene objects may be replaced.","Recreate","Cancel")&&Backup())TrainexSceneInstaller.CreateCabin();});
                ActionButton("Sync camera from Blender",()=>InvokeOptional(typeof(TrainexSceneInstaller),"SyncFromBlender"));
                ActionButton("Restore saved camera",()=>InvokeOptional(typeof(TrainexSceneInstaller),"RestoreFromSavedPose"));
            }
            diagnostics=EditorGUILayout.Foldout(diagnostics,"Diagnostics");
            if(diagnostics){
                ActionButton("Check URP pipeline",TrainexSceneInstaller.ReportUrp);
                ActionButton("Verify imported meshes",TrainexSceneInstaller.VerifyMeshes);
                ActionButton("Audit camera, cutters and glass",TrainexSceneInstaller.AuditVisibility);
                ActionButton("Inspect selected materials",()=>InvokeOptional(typeof(TrainexWebRepairTools),"InspectMaterials"));
                ActionButton("Audit scene materials",()=>InvokeOptional(typeof(TrainexWebRepairTools),"Audit"));
                ActionButton("Audit imported GLB materials",()=>InvokeOptional(typeof(TrainexWebRepairTools),"AuditMaterials"));
            }
        }
        if(!Ready())EditorGUILayout.HelpBox("Open TRAINEX_DriverCab outside Play Mode.",MessageType.Warning);
        EditorGUILayout.EndScrollView();
    }
}
