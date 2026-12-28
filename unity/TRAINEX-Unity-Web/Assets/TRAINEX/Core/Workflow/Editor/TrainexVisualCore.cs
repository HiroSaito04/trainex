using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering;
namespace Trainex.Modular {
 [Serializable] internal sealed class VisualSettings {
 public float sunIntensity=1.2f, shadowStrength=.78f, fillIntensity=2, fillRange=4.5f, exposure=.1f, contrast=2, fogDensity=.0016f, grassWidth=42, grassHeight=.32f;
 public int grassClumps=24000, treeCount=600, seed=1729, particleCount=45;
 }
 internal static class VisualCore {
 internal const string Base="Assets/TRAINEX/", ScenePath=Base+"Scenes/TRAINEX_DriverCab.unity";
 internal static Scene Scene=>SceneManager.GetActiveScene();
 internal static bool Ready()=>!EditorApplication.isPlayingOrWillChangePlaymode && Scene.path==ScenePath && SceneManager.sceneCount==1;
 internal static VisualSettings Settings(){var p=Base+"Core/Configuration/TrainexVisualSettings.json"; var s=JsonUtility.FromJson<VisualSettings>(File.ReadAllText(p)); if(s==null)throw new InvalidOperationException("Invalid visual settings");return s;}
 internal static T[] All<T>() where T:Component => Scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
 internal static GameObject Find(string name){var a=All<Transform>().Where(t=>t.name==name).ToArray();return a.Length==1?a[0].gameObject:null;}
 internal static bool Run(string name,Action action){if(!Ready()){Debug.LogError("TRAINEX: Open only TRAINEX_DriverCab outside Play Mode.");return false;} Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("TRAINEX "+name);try{action();EditorSceneManager.MarkSceneDirty(Scene);Undo.CollapseUndoOperations(group);Debug.Log("TRAINEX "+name+": completed; save explicitly after review.");return true;}catch(Exception ex){Undo.RevertAllDownToGroup(group);Debug.LogError("TRAINEX "+name+": stopped; scene undo attempted. Newly created asset files may remain; inspect before retry.");Debug.LogException(ex);return false;}}
 internal static void Folder(string path){if(AssetDatabase.IsValidFolder(path))return;string parent=Path.GetDirectoryName(path).Replace('\\','/');Folder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));}
 internal static T NewAsset<T>(T asset,string path) where T:UnityEngine.Object {if(global::Trainex.Modular.MaterialLibrary.Exists(path)||global::Trainex.Modular.MaterialLibrary.LoadMain(path))throw new InvalidOperationException("Existing generated asset preserved: "+path);global::Trainex.Modular.MaterialLibrary.Create(asset,path);return asset;}
 internal static GameObject NewRoot(string name,Transform parent=null){if(Find(name)||All<Transform>().Any(t=>t.name==name))throw new InvalidOperationException("Existing object preserved: "+name);var g=new GameObject(name);Undo.RegisterCreatedObjectUndo(g,name);if(parent)Undo.SetTransformParent(g.transform,parent,name);return g;}
 internal static void SetDirty(UnityEngine.Object o){EditorUtility.SetDirty(o);if(o is Component c)PrefabUtility.RecordPrefabInstancePropertyModifications(c);}
 internal static UniversalRenderPipelineAsset[] Pipelines(){var list=new System.Collections.Generic.HashSet<UniversalRenderPipelineAsset>(); foreach(var p in new[]{GraphicsSettings.currentRenderPipeline,GraphicsSettings.defaultRenderPipeline,QualitySettings.renderPipeline})if(p is UniversalRenderPipelineAsset u)list.Add(u);var m=System.Text.RegularExpressions.Regex.Match(File.ReadAllText("ProjectSettings/QualitySettings.asset"),@"(?m)^\s+WebGL:\s*(\d+)\s*$");if(m.Success&&int.TryParse(m.Groups[1].Value,out int i)&&i>=0&&i<QualitySettings.names.Length&&QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset w)list.Add(w);return list.ToArray();}
 internal static void Prop(SerializedObject so,string name,int value){var p=so.FindProperty(name);if(p==null){Debug.LogWarning("TRAINEX: missing URP property "+name);return;}if(p.propertyType==SerializedPropertyType.Integer)p.intValue=value;else if(p.propertyType==SerializedPropertyType.Boolean)p.boolValue=value!=0;else if(p.propertyType==SerializedPropertyType.Enum){for(int i=0;i<p.enumNames.Length;i++)if(p.enumNames[i].TrimStart('_')==value.ToString()){p.enumValueIndex=i;return;} Debug.LogWarning("TRAINEX: unsupported enum value "+name+" "+value);}}
 }
}
