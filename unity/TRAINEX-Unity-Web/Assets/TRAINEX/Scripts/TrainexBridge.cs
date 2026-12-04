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

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void TrainexEmitCommand(string commandJson);
        [DllImport("__Internal")] private static extern void TrainexSignalReady();
#endif
        private void Start() {
            if (cabin == null) cabin = GetComponent<TrainexCabinRuntime>();
#if UNITY_WEBGL && !UNITY_EDITOR
            TrainexSignalReady();
#endif
            cabin?.ApplyState(state);
        }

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
