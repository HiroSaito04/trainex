using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Trainex.Modular {
 public static class SaveScene {
 public static void Apply(){if(!VisualCore.Ready()){Debug.LogWarning("TRAINEX: open only the driver scene in Edit Mode.");return;}if(!EditorSceneManager.SaveScene(VisualCore.Scene)){Debug.LogError("TRAINEX: scene save failed.");return;}AssetDatabase.SaveAssets();Debug.Log("TRAINEX: scene and dirty assets saved explicitly. No regeneration or build.");}
 }
}
