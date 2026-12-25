using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace Trainex {
    // TRAINEX_MODULAR_V1: no implicit render-quality or TMS reimport on Play/build.
    public sealed class TrainexWebCacheBuildSettings : IPreprocessBuildWithReport {
        public int callbackOrder => int.MaxValue - 100;
        public void OnPreprocessBuild(BuildReport report) {
            if (report.summary.platform != BuildTarget.WebGL) return;
            if (!PlayerSettings.WebGL.dataCaching) throw new BuildFailedException("TRAINEX: enable WebGL Data Caching explicitly before building.");
            if (PlayerSettings.colorSpace != ColorSpace.Linear) throw new BuildFailedException("TRAINEX: Linear color space required; configure Player settings explicitly.");
        }
        static void ApplyEditorAndWeb() { Trainex.Modular.QualityProfiles.Medium(); }
    }
}