using UnityEditor;
namespace Trainex.Modular {
 public static class CameraCommands {
 public static void Sync(){if(VisualCore.Ready())global::TrainexCameraPoseTools.SyncFromBlender();}
 }
}
