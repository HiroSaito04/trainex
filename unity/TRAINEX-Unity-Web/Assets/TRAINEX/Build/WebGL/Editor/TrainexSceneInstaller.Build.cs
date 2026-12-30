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
    // TRAINEX_MOBILE_WEB_BUILD_R1
    internal static bool IsMobileWebBuild { get; private set; }
    [MenuItem("TRAINEX/Build Mobile Website (Clean)")]
    public static void BuildMobileWebsite() { BuildWebWithOptions(true, true); }
    public static void BuildWebWithOptions(bool cleanBuild) { BuildWebWithOptions(cleanBuild, false); }
    private static void BuildWebWithOptions(bool cleanBuild, bool mobile) {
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
        string variant=mobile?"trainex-mobile":"trainex";
        string urlRoot="/unity/"+variant;
        string manifestName=variant+"-manifest.json";
        // Mobile builds are staged outside public and published only on success.
        string staging=mobile?Path.GetFullPath(Path.Combine(Application.dataPath,"../Temp/TrainexMobile-"+Guid.NewGuid().ToString("N"))):null;
        string output=mobile?Path.Combine(staging,variant):Path.Combine(root,variant);
        if(mobile)Directory.CreateDirectory(staging);
        var previousCompression=PlayerSettings.WebGL.compressionFormat;
        var previousTextureTarget=EditorUserBuildSettings.webGLBuildSubtarget;
        try {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; // Vite dev server: no compressed-file header requirements.
        var options=new BuildPlayerOptions {scenes=new[]{ScenePath}, locationPathName=output,
            target=BuildTarget.WebGL,options=cleanBuild ? BuildOptions.CleanBuildCache : BuildOptions.None};
        if(mobile) {
            options.extraScriptingDefines=new[]{"TRAINEX_MOBILE_WEB_BUILD"};
            options.subtarget=(int)WebGLTextureSubtarget.ASTC;
            EditorUserBuildSettings.webGLBuildSubtarget=WebGLTextureSubtarget.ASTC;
        }
        IsMobileWebBuild=mobile;
        UnityEditor.Build.Reporting.BuildReport result;
        try { result=BuildPipeline.BuildPlayer(options); }
        finally { IsMobileWebBuild=false; }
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
        string manifest="{\n  \"root\": "+q(urlRoot)+",\n"+
            "  \"loaderUrl\": "+q(urlRoot+"/Build/"+loader)+",\n"+
            "  \"dataUrl\": "+q(urlRoot+"/Build/"+data)+",\n"+
            "  \"frameworkUrl\": "+q(urlRoot+"/Build/"+framework)+",\n"+
            "  \"codeUrl\": "+q(urlRoot+"/Build/"+wasm)+",\n"+
            "  \"streamingAssetsUrl\": "+q(urlRoot+"/StreamingAssets")+"\n}\n";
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
        if(mobile)PublishMobileBuild(output,root,variant,manifestName,manifest,staging);
        else File.WriteAllText(Path.Combine(root,manifestName),manifest);
        Debug.Log("TRAINEX Web build complete: "+Path.Combine(root,variant));
        Debug.Log("TRAINEX manifest written to "+Path.Combine(root,manifestName));
        } finally {
            IsMobileWebBuild=false;
            if(mobile) {
                PlayerSettings.WebGL.compressionFormat=previousCompression;
                EditorUserBuildSettings.webGLBuildSubtarget=previousTextureTarget;
                // A failed publish/rollback keeps the staging folder for recovery.
                if(Directory.Exists(staging) && !Directory.Exists(Path.Combine(staging,"previous")))
                    try { Directory.Delete(staging,true); } catch(Exception e) { Debug.LogWarning("TRAINEX temporary mobile output retained: "+e.Message); }
            }
        }
    }
    static void PublishMobileBuild(string output,string root,string variant,string manifestName,string manifest,string staging) {
        string destination=Path.Combine(root,variant), previous=Path.Combine(staging,"previous");
        string meta=Path.Combine(root,manifestName);
        byte[] oldManifest=File.Exists(meta)?File.ReadAllBytes(meta):null;
        bool movedOld=false,movedNew=false;
        try {
            if(Directory.Exists(destination)){Directory.Move(destination,previous);movedOld=true;}
            Directory.Move(output,destination);movedNew=true;
            File.WriteAllText(meta,manifest);
        } catch {
            if(movedNew && Directory.Exists(destination))Directory.Move(destination,output);
            if(movedOld && Directory.Exists(previous))Directory.Move(previous,destination);
            if(oldManifest!=null)File.WriteAllBytes(meta,oldManifest);
            else if(File.Exists(meta))File.Delete(meta);
            throw;
        }
        if(movedOld)try{Directory.Delete(previous,true);}catch(Exception e){Debug.LogWarning("TRAINEX previous mobile build retained at "+previous+": "+e.Message);}
    }
}
#endif
