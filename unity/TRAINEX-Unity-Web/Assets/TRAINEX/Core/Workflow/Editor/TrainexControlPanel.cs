using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Linq;

public class TrainexControlPanel : EditorWindow {
    Vector2 scroll;
    bool advanced, diagnostics;
    bool cleanWebBuild=true;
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
            ActionButton("Save scene",Trainex.Modular.SaveScene.Apply);
            cleanWebBuild=EditorGUILayout.ToggleLeft("Clean desktop build (full rebuild)",cleanWebBuild);
            EditorGUILayout.HelpBox("Desktop and mobile builds are independent. The clean toggle applies only to desktop; mobile always performs a clean build. Installed optimization callbacks run automatically.",MessageType.None);
            ActionButton("Build Desktop Website",()=>{
                string message=cleanWebBuild?"Clean and rebuild the current WebGL simulator?":"Build the current WebGL simulator incrementally?";
                if(EditorUtility.DisplayDialog("TRAiNEX",message,"Build","Cancel"))TrainexSceneInstaller.BuildWebWithOptions(cleanWebBuild);
            });
            // TRAINEX_MOBILE_BUILD_CONTROL_PANEL_R1
            ActionButton("Build Mobile Website (Clean)",()=>{
                if(EditorUtility.DisplayDialog("TRAiNEX","Clean and rebuild the mobile WebGL simulator? Existing desktop build files are not targeted.","Build","Cancel"))
                    TrainexSceneInstaller.BuildMobileWebsite();
            });
            EditorGUILayout.Space();
            // TRAINEX_CENTRAL_ACTIONS_V1
            EditorGUILayout.LabelField("Cabin design",EditorStyles.boldLabel);
            ActionButton("Apply complete cabin panel fix (legacy regeneration)",()=>{if(EditorUtility.DisplayDialog("TRAINEX Cabin","This legacy command may replace its generated cabin parts. Preserve manual edits and create a backup first. Continue?","Apply","Cancel")&&Backup())Trainex.EditorTools.TrainexCabPanelCompleteFix.Apply();});
            if(typeof(TrainexControlPanel).Assembly.GetType("Trainex.TrainexDistantSceneryBuild")==null)
                EditorGUILayout.HelpBox("Optional distant-scenery optimization is not installed.",MessageType.Warning);

            Trainex.Modular.Workflow.Draw();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Landscape selection and backups",EditorStyles.boldLabel);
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
            advanced=EditorGUILayout.Foldout(advanced,"Recovery / first-time initialization (legacy; explicit only)");
            if(advanced){
                ActionButton("Legacy cabin repair (may change scene/settings)",()=>{if(Backup())TrainexWebRepairTools.RepairCurrentScene();});
                ActionButton("Legacy material restore (changes materials)",TrainexBakedMaterialTools.Apply);
                // Lighting is exposed by the isolated modular command above.
                ActionButton("Legacy railway and sky upgrade (combined)",TrainexEnvironmentUpgrade.Apply);
                using(new EditorGUI.DisabledScope(Roots().Any(g=>g.name==Tropical)))ActionButton("Build tropical landscape (only if absent)",()=>{if(Backup())TrainexLandscape.Build();});
                ActionButton("Custom asset countryside",()=>{if(Backup())TrainexNaturalLandscape.Open();});
                ActionButton("Recreate cabin scene (destructive)",()=>{if(EditorUtility.DisplayDialog("TRAiNEX","Recreate the cabin? Existing scene objects may be replaced.","Recreate","Cancel")&&Backup())TrainexSceneInstaller.CreateCabin();});
                // Camera synchronization is exposed once in Workflow.Draw().
                // Camera restore is exposed once in Workflow.Draw().
            }
            diagnostics=EditorGUILayout.Foldout(diagnostics,"Audit and diagnostics");
            if(diagnostics){
                ActionButton("Run All Audits (read-only)",Trainex.Modular.Audit.Run);
                ActionButton("Check URP pipeline",TrainexSceneInstaller.ReportUrp);
                ActionButton("Validate original model (mesh references)",Trainex.Modular.ModelValidation.Apply);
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
