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

public static partial class TrainexSceneInstaller {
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
        if (active.isDirty) { EditorUtility.DisplayDialog("TRAINEX", "Save Scene explicitly before Build website.", "OK"); return; }
        // Save Scene is an independent operation.
        if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL)){
            EditorUtility.DisplayDialog("TRAINEX", "Install Web Build Support in Unity Hub for this Editor.","OK");return;
        }
        if(!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL,BuildTarget.WebGL)){
            Debug.LogError("TRAINEX failed to switch to Web build target");return;
        }
        // Explicit quality profiles own rendering; build does not reapply enhancements.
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
#endif
