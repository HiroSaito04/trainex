using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainex {
    /// <summary>
    /// VISUAL-ONLY driver. Never reparents, deletes, remeshes, modifies imported prefab
    /// assets, or moves the railway. All train movement is additive from captured
    /// original local poses; the physics authority remains the website.
    /// </summary>
    public class TrainexCabinRuntime : MonoBehaviour {
        public Transform sourceModelRoot;
        public Transform masterReference;
        public Transform[] masterParts;
        public Camera driverCamera;
        public TrainexBridge bridge;
        public TrainexTmsDisplay screen1;
        public TrainexTmsDisplay screen2;
        [Tooltip("Direction of travel in Unity world coordinates. Scene geometry is unchanged on import.")]
        public Vector3 trainDirection = Vector3.left;
        [Tooltip("Master-handle rotation axis in world coordinates.")]
        public Vector3 masterRotationAxis = Vector3.forward;
        public float degreesPerNotch = 5.5f;
        public float visualSmoothing = 10f;
        public float movementScale = 1f;

        struct Pose {
            public Transform node;
            public Vector3 originalLocalPosition;
            public Quaternion originalLocalRotation;
        }
        readonly List<Pose> movingRoots = new List<Pose>();
        readonly List<Pose> masterPoses = new List<Pose>();
        Transform masterReferenceParent;
        Vector3 masterReferenceOriginalLocalPosition;
        bool initialized;
        float currentTravel;
        float targetTravel;
        float currentMasterAngle;
        float targetMasterAngle;

        static bool IsStaticEnvironment(string name) {
            return name == "Elevated_Railroad" || name == "Ground" ||
                   name.StartsWith("ENV_", StringComparison.Ordinal);
        }

        void Awake() { Initialize(); }
        void Initialize() {
            if (initialized || sourceModelRoot == null) return;
            initialized = true;
            // NOTE: this transform is the COMMON PARENT of the original GLB scene
            // roots (Cab_Shell_A, Cab_Shell_B, Elevated_Railroad, Ground, etc.).
            foreach (Transform child in sourceModelRoot) {
                if (!IsStaticEnvironment(child.name)) {
                    movingRoots.Add(new Pose {
                        node = child,
                        originalLocalPosition = child.localPosition,
                        originalLocalRotation = child.localRotation
                    });
                }
            }
            if (masterReference != null) {
                masterReferenceParent = masterReference.parent;
                masterReferenceOriginalLocalPosition = masterReference.localPosition;
            }
            if (masterParts != null) foreach (Transform part in masterParts) {
                if (part == null) continue;
                masterPoses.Add(new Pose {
                    node = part,
                    originalLocalPosition = part.localPosition,
                    originalLocalRotation = part.localRotation
                });
            }
        }
        static int Notch(string s) {
            if (string.IsNullOrEmpty(s) || s == "N") return 0;
            if (s == "EB") return -8;
            if (s.Length > 1 && int.TryParse(s.Substring(1), out int number)) {
                if (s[0] == 'P') return Mathf.Clamp(number, 1, 4);
                if (s[0] == 'B') return -Mathf.Clamp(number, 1, 7);
            }
            return 0;
        }
        public void ApplyState(TrainexState state) {
            Initialize();
            if (state == null) return;
            targetTravel = Mathf.Clamp(state.distanceMeters, 0f, 10000f) * Mathf.Max(0f, movementScale);
            targetMasterAngle = Notch(state.masterHandle) * degreesPerNotch;
            if (screen1 != null) screen1.DrawState(state);
            if (screen2 != null) screen2.DrawState(state);
        }
        void LateUpdate() {
            if (!initialized) Initialize();
            if (!initialized) return;
            float smooth = 1f - Mathf.Exp(-Mathf.Max(.1f, visualSmoothing) * Time.deltaTime);
            float newTravel = Mathf.Lerp(currentTravel, targetTravel, smooth);
            float movementDelta = newTravel - currentTravel;
            currentTravel = newTravel;
            Vector3 axis = trainDirection.sqrMagnitude > .01f ? trainDirection.normalized : Vector3.left;
            Vector3 travelWorld = axis * currentTravel;
            foreach (Pose p in movingRoots) {
                if (p.node == null || p.node.parent == null) continue;
                // Leave the authored rotations and all environment meshes untouched.
                p.node.localPosition = p.originalLocalPosition + p.node.parent.InverseTransformVector(travelWorld);
            }
            // Camera follows relative train travel without undoing free-camera input.
            if (driverCamera != null && Mathf.Abs(movementDelta) > .000001f)
                driverCamera.transform.position += axis * movementDelta;

            currentMasterAngle = Mathf.Lerp(currentMasterAngle, targetMasterAngle, smooth);
            if (masterReferenceParent == null || masterPoses.Count == 0) return;
            Vector3 pivotWorld = masterReferenceParent.TransformPoint(masterReferenceOriginalLocalPosition);
            Vector3 rotationAxis = masterRotationAxis.sqrMagnitude > .01f ? masterRotationAxis.normalized : Vector3.forward;
            Quaternion turn = Quaternion.AngleAxis(currentMasterAngle, rotationAxis);
            // Rotate ONLY the nine original handle meshes IN PLACE at runtime.
            // Mesh assets and original parent/child hierarchy are never changed.
            foreach (Pose p in masterPoses) {
                if (p.node == null || p.node.parent == null) continue;
                Vector3 baseWorldPosition = p.node.parent.TransformPoint(p.originalLocalPosition);
                Quaternion baseWorldRotation = p.node.parent.rotation * p.originalLocalRotation;
                p.node.position = pivotWorld + turn * (baseWorldPosition - pivotWorld);
                p.node.rotation = turn * baseWorldRotation;
            }
        }
    }
}
