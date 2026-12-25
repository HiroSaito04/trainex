using UnityEditor;
namespace Trainex.Modular {
 public static class BuildCommands {
 public static void Build(){if(!VisualCore.Ready())return;int choice=EditorUtility.DisplayDialogComplex("TRAINEX WebGL","Build current saved scene using the existing optimized website build?","Clean build","Cancel","Incremental");if(choice!=1)global::TrainexSceneInstaller.BuildWebWithOptions(choice==0);}
 }
}
