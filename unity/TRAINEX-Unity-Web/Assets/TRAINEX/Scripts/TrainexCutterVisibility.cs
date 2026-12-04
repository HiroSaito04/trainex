using System;
using UnityEngine;

namespace Trainex {
    /// <summary>
    /// Cutter helpers stay in the imported hierarchy with their MeshFilters,
    /// transforms and prefab assets untouched. Only MeshRenderer.enabled=false.
    /// Boolean operations belong to Blender; these are not display geometry.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrainexCutterVisibility : MonoBehaviour {
        public Transform sourceModelRoot;
        void Awake() { HideCutters(); }
        public void HideCutters() {
            if (sourceModelRoot == null) return;
            int found = 0;
            foreach (Transform t in sourceModelRoot.GetComponentsInChildren<Transform>(true)) {
                if (!t.name.StartsWith("CUT_", StringComparison.OrdinalIgnoreCase)) continue;
                found++;
                foreach (Renderer renderer in t.GetComponents<Renderer>()) {
                    renderer.enabled = false; // never Destroy, no mesh edits
                }
            }
            Debug.Log("TRAINEX: " + found + " cutter helper objects retained and visually hidden.");
        }
    }
}
