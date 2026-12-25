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

/// <summary>
/// Reads only the camera transform from the current Blender source. The GLB
/// supplied by the user has no glTF camera node, so the former Unity installer
/// could only use an old DriverCameraPose.json and reset that pose on refresh.
/// No meshes, materials, Boolean cutter objects, or .blend are touched.
/// </summary>
public static class TrainexCameraPoseTools {
    const string PoseAssetPath = "Assets/TRAINEX/Settings/DriverCameraPose.json";

    [Serializable]
    class Pose {
        public string sourceFile;
        public string cameraName;
        public float[] positionUnity;
        public float[] forwardUnity;
        public float[] upUnity;
        public float verticalFieldOfView;
    }

    static string ProjectRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static string TrainexRoot() => Path.GetFullPath(Path.Combine(ProjectRoot(), "..", ".."));

    static string GetBlenderExecutable() {
        string selected = Environment.GetEnvironmentVariable("TRAINEX_BLENDER_BIN");
        if (File.Exists(selected)) return selected;
        selected = EditorPrefs.GetString("TRAINEX_BlenderExe", "");
        if (File.Exists(selected)) return selected;
        foreach (string version in new[] { "5.1", "5.2", "5.0", "5.3" }) {
            string candidate = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Blender Foundation", "Blender " + version, "blender.exe");
            if (File.Exists(candidate)) return candidate;
        }
        selected = EditorUtility.OpenFilePanel("Select blender.exe", "", "exe");
        if (File.Exists(selected)) EditorPrefs.SetString("TRAINEX_BlenderExe", selected);
        return selected;
    }

    public static void SyncFromBlender() {
        if (EditorApplication.isPlaying) {
            EditorUtility.DisplayDialog("TRAINEX", "Exit Play mode before syncing the camera.", "OK");
            return;
        }
        string suggested = Path.Combine(TrainexRoot(), "models", "blender", "cabin",
                                        "TRAiNEX_Cabin_Final_Design.blend");
        string source = EditorUtility.OpenFilePanel("Choose the latest TRAINEX .blend",
            File.Exists(suggested) ? Path.GetDirectoryName(suggested) : TrainexRoot(), "blend");
        if (!File.Exists(source)) return;
        string blender = GetBlenderExecutable();
        if (!File.Exists(blender)) {
            EditorUtility.DisplayDialog("TRAINEX", "Select a valid Blender 5.x executable.", "OK");
            return;
        }
        string script = Path.Combine(ProjectRoot(), "Tools", "sync_camera_pose.py");
        if (!File.Exists(script)) {
            EditorUtility.DisplayDialog("TRAINEX", "Missing script: " + script, "OK");
            return;
        }
        string destination = Path.Combine(ProjectRoot(), "Assets", "TRAINEX", "Settings", "DriverCameraPose.json");
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        try {
            // A separate Blender process only READS the .blend; it does not render,
            // save or export any model geometry. Quoting supports Windows paths.
            var start = new ProcessStartInfo {
                FileName = blender,
                Arguments = "--background \"" + source + "\" --python \"" + script +
                            "\" -- \"" + destination + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = false,
                RedirectStandardError = false
            };
            using (var process = Process.Start(start)) {
                if (process == null) throw new InvalidOperationException("Could not launch Blender");
                if (!process.WaitForExit(180000)) {
                    process.Kill();
                    throw new TimeoutException("Camera-only Blender read exceeded three minutes");
                }
                if (process.ExitCode != 0)
                    throw new InvalidOperationException("Blender returned exit code " + process.ExitCode);
            }
            AssetDatabase.ImportAsset(PoseAssetPath, ImportAssetOptions.ForceUpdate);
            if (!TryRestorePose(true))
                EditorUtility.DisplayDialog("TRAINEX", "Camera JSON was generated but could not be applied. Check Console.", "OK");
            else
                EditorUtility.DisplayDialog("TRAINEX camera synced",
                    "Read User_Default_POV from the selected .blend and applied it to the Unity driver camera. " +
                    "No mesh, glass, cutter or Blender source data was changed.", "OK");
        } catch (Exception e) {
            UnityEngine.Debug.LogError("TRAINEX camera sync failed: " + e);
            EditorUtility.DisplayDialog("TRAINEX camera sync failed", e.Message, "OK");
        }
    }

    public static void RestoreFromSavedPose() {
        if (EditorApplication.isPlaying) {
            EditorUtility.DisplayDialog("TRAINEX", "Exit Play mode before changing the editor camera.", "OK");
            return;
        }
        TryRestorePose(true);
    }

    public static bool TryRestorePose(bool logErrors) {
        var go = GameObject.Find("TRAINEX_Driver_Camera");
        var camera = go != null ? go.GetComponent<Camera>() : null;
        if (camera == null) {
            if (logErrors) UnityEngine.Debug.LogWarning("TRAINEX: open TRAINEX_DriverCab scene first.");
            return false;
        }
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>(PoseAssetPath);
        if (json == null) {
            if (logErrors) UnityEngine.Debug.LogWarning("TRAINEX: no camera metadata. Use TRAINEX > Advanced > Sync Camera From Blender.");
            return false;
        }
        var p = JsonUtility.FromJson<Pose>(json.text);
        if (p == null || p.cameraName != "User_Default_POV" ||
            p.positionUnity == null || p.forwardUnity == null || p.upUnity == null ||
            p.positionUnity.Length != 3 || p.forwardUnity.Length != 3 || p.upUnity.Length != 3) {
            if (logErrors) UnityEngine.Debug.LogError("TRAINEX camera JSON is invalid. Re-sync using TRAINEX > Advanced > Sync Camera From Blender.");
            return false;
        }
        var position = new Vector3(p.positionUnity[0], p.positionUnity[1], p.positionUnity[2]);
        var forward = new Vector3(p.forwardUnity[0], p.forwardUnity[1], p.forwardUnity[2]);
        var up = new Vector3(p.upUnity[0], p.upUnity[1], p.upUnity[2]);
        if (forward.sqrMagnitude < .8f || up.sqrMagnitude < .8f) return false;
        Undo.RecordObject(camera.transform, "TRAINEX: restore Blender camera pose");
        Undo.RecordObject(camera, "TRAINEX: restore Blender camera field of view");
        camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, up));
        camera.fieldOfView = Mathf.Clamp(p.verticalFieldOfView, 15f, 130f);
        EditorUtility.SetDirty(camera.transform);
        EditorUtility.SetDirty(camera);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        UnityEngine.Debug.Log("TRAINEX camera restored from Blender " + p.sourceFile +
            ": position=" + position + ", FOV=" + camera.fieldOfView +
            ". View the result in GAME tab, not the editor Scene view.");
        return true;
    }
}
#endif
