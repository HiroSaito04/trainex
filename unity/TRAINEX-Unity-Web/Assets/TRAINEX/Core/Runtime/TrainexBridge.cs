using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Trainex {
    /// <summary>Browser/TypeScript owns the state. Unity only visualizes it and emits input commands.</summary>
    public class TrainexBridge : MonoBehaviour {
        public TrainexCabinRuntime cabin;
        [SerializeField] private TrainexState state = new TrainexState();
        public TrainexState CurrentState => state;
        public event Action<TrainexState> StateReceived;
        // TRAINEX direct cabin input: one explicit WebGL receiver.
        TrainexCabinClicker clicker;
        TrainexCabinClicker EnsureClicker() {
            if(cabin==null)cabin=GetComponent<TrainexCabinRuntime>();
            if(clicker==null)clicker=GetComponent<TrainexCabinClicker>();
            if(clicker==null)clicker=gameObject.AddComponent<TrainexCabinClicker>();
            clicker.Configure(cabin);
            return clicker;
        }
        public void QueueCabPointer(string json) { EnsureClicker().EnqueuePointer(json); }
        public void CancelInput() { if(clicker!=null)clicker.CancelPointer(); }


#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void TrainexEmitCommand(string commandJson);
        [DllImport("__Internal")] private static extern void TrainexSignalReady();
#endif
        private void Start() {
            if (cabin == null) cabin = GetComponent<TrainexCabinRuntime>();
            EnsureClicker();
#if UNITY_WEBGL && !UNITY_EDITOR
            StartCoroutine(SignalAfterSplash());
#endif
            cabin?.ApplyState(state);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        System.Collections.IEnumerator SignalAfterSplash() {
            // Do not signal while Unity is still drawing its built-in splash logos.
            while(!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
            yield return new WaitForEndOfFrame();
            TrainexSignalReady();
        }
#endif

        /// <summary>Called from React: unityInstance.SendMessage("TRAINEX_Bridge", "ApplyTrainStateJson", json).</summary>
        public void ApplyTrainStateJson(string json) {
            if (string.IsNullOrWhiteSpace(json) || json.Length > 32768) return;
            try {
                TrainexState parsed = JsonUtility.FromJson<TrainexState>(json);
                if (parsed == null) return;
                if (float.IsNaN(parsed.speed) || float.IsInfinity(parsed.speed) ||
                    float.IsNaN(parsed.distanceMeters) || float.IsInfinity(parsed.distanceMeters)) return;
                state = parsed;
                cabin?.ApplyState(state);
                StateReceived?.Invoke(state);
            } catch (Exception error) { Debug.LogWarning("TRAINEX invalid simulation state: " + error.Message); }
        }


        [Serializable] private class CameraInput {
            public float x;
            public float y;
            public float z;
        }
        private TrainexFlyCamera DriverView() {
            if (cabin == null) cabin = GetComponent<TrainexCabinRuntime>();
            return cabin != null && cabin.driverCamera != null
                ? cabin.driverCamera.GetComponent<TrainexFlyCamera>() : null;
        }
        private static bool TryCameraInput(string json, out CameraInput input) {
            input = null;
            if (string.IsNullOrEmpty(json) || json.Length > 256) return false;
            try { input = JsonUtility.FromJson<CameraInput>(json); }
            catch (Exception) { return false; }
            return input != null &&
                !float.IsNaN(input.x) && !float.IsInfinity(input.x) &&
                !float.IsNaN(input.y) && !float.IsInfinity(input.y) &&
                !float.IsNaN(input.z) && !float.IsInfinity(input.z);
        }
        // The browser selects this mode before cabin interaction begins.
        public void SetCameraInputMode(string mode) {
            if (mode != "pads" && mode != "desktop") return;
            DriverView()?.SetPadsOnly(mode == "pads");
        }
        public void SetCameraMotion(string json) {
            if (TryCameraInput(json, out var input))
                DriverView()?.SetTouchMotion(new Vector3(
                    Mathf.Clamp(input.x,-1f,1f), Mathf.Clamp(input.y,-1f,1f),
                    Mathf.Clamp(input.z,-1f,1f)));
        }
        public void LookCamera(string json) {
            if (TryCameraInput(json, out var input))
                DriverView()?.LookByPixels(input.x,input.y);
        }
        public void ResetCameraView(string ignored) {
            var camera = DriverView();
            if (camera == null) return;
            camera.SetTouchMotion(Vector3.zero);
            camera.RestoreHomePose();
        }

        public void Submit(string type, string value = null) {
            var command = new TrainexCommand { type = type, value = value ?? "" };
            string json = JsonUtility.ToJson(command);
#if UNITY_WEBGL && !UNITY_EDITOR
            TrainexEmitCommand(json);
#else
            Debug.Log("[TRAINEX C# -> TypeScript command] " + json + " (accepted/rejected by website simulation)");
#endif
        }
    }
}
