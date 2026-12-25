using UnityEditor;
namespace Trainex.Modular {
 public static class ModelValidation {
  public static void Apply(){if(VisualCore.Ready())global::TrainexSceneInstaller.VerifyMeshes();}
 }
}
