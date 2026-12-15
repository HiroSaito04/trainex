using UnityEngine;

namespace Trainex {
    /// <summary>
    /// Free movement is opt-in via mouse and keys. A refresh of a generated scene
    /// preserves the editor camera pose (in TrainexSceneInstaller); this component
    /// never changes the authored pose on Start, and Home returns to that pose.
    /// No GLB meshes, imported objects or Blender assets are modified.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class TrainexFlyCamera : MonoBehaviour {
        public float moveSpeed = 1.1f;
        public float sensitivity = 2.1f;
        public float verticalLimit = 86f;
        public bool requireRightMouseToLook = true;
        public bool allowFreeMovement = true;

        // Camera clearance uses a conservative cavity grid built from the latest
        // watertight CUT_Cab_Shell_B_Cavity mesh, plus live desk local bounds.
        // No Physics colliders are added: existing button raycasts are unaffected.
        const float Clearance = .18f;
        const float Cell = .04f;
        const int NX = 76, NY = 55, NZ = 71;
        static readonly Vector3 GridOrigin = new Vector3(-9.08f, 1.60f, -1.40f);
        Transform cavityFrame;
        byte[] movementGrid;
        float xSign;
        bool limitsChecked, limitsValid, warned;
        readonly System.Collections.Generic.List<MeshFilter> obstacles =
            new System.Collections.Generic.List<MeshFilter>();

        Vector3 homePosition;
        Quaternion homeRotation;
        float yaw;
        float pitch;
        bool homeCaptured;


        // Browser touch movement is a visual-only input, never a train command.
        Vector3 touchMotion;
        float touchDeadline;

        public void SetTouchMotion(Vector3 move) {
            touchMotion = Vector3.ClampMagnitude(move, 1f);
            touchDeadline = Time.unscaledTime + .35f;
        }
        public void LookByPixels(float dx, float dy) {
            if (!allowFreeMovement) return;
            yaw += Mathf.Clamp(dx, -120f, 120f) * .16f;
            pitch = Mathf.Clamp(pitch + Mathf.Clamp(dy, -120f, 120f) * .16f,
                                -verticalLimit, verticalLimit);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
        }
        public void TranslateWithCabin(Vector3 delta) {
            if (!homeCaptured) CaptureHomePose();
            homePosition += delta;
            transform.position += delta;
        }
        void OnDisable() { touchMotion = Vector3.zero; }
        void OnApplicationFocus(bool focused) {
            if (!focused) touchMotion = Vector3.zero;
        }

        void Awake() { CaptureHomePose(); }

        public void CaptureHomePose() {
            homePosition = transform.position;
            homeRotation = transform.rotation;
            homeCaptured = true;
            ReadAnglesFromTransform();
        }
        void ReadAnglesFromTransform() {
            Vector3 e = transform.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        public void FollowTrackPose(Vector3 oldPivot, Vector3 newPivot, Quaternion delta, bool cameraAlreadyMoved) {
            if (!homeCaptured) CaptureHomePose();
            homePosition = newPivot + delta * (homePosition - oldPivot);
            homeRotation = delta * homeRotation;
            if (!cameraAlreadyMoved)
                transform.SetPositionAndRotation(
                    newPivot + delta * (transform.position - oldPivot),
                    delta * transform.rotation);
            ReadAnglesFromTransform();
        }

        public void RestoreHomePose() {
            if (!homeCaptured) CaptureHomePose();
            transform.SetPositionAndRotation(homePosition, homeRotation);
            ReadAnglesFromTransform();
        }
        bool PrepareLimits() {
            if (limitsChecked) return limitsValid;
            limitsChecked = true;
            var cabin = FindFirstObjectByType<TrainexCabinRuntime>();
            var grid = Resources.Load<TextAsset>("TrainexCabBMovementGrid");
            if (cabin == null || cabin.sourceModelRoot == null || grid == null ||
                grid.bytes.Length != NX * NY * NZ) {
                Debug.LogError("TRAINEX movement locked: missing cabin root or movement grid.");
                return false;
            }
            movementGrid = grid.bytes;
            foreach (var mf in cabin.sourceModelRoot.GetComponentsInChildren<MeshFilter>(true)) {
                if (!mf.sharedMesh) continue;
                string n = mf.name;
                if (n == "CUT_Cab_Shell_B_Cavity") {
                    var b = mf.sharedMesh.bounds;
                    xSign = b.center.x > 0f ? -1f : 1f;
                    var center = b.center; center.x *= xSign;
                    if (Vector3.Distance(center, new Vector3(-7.594087f,2.69f,0f)) > .04f ||
                        Vector3.Distance(b.size,new Vector3(2.988175f,2.18f,2.8f)) > .06f) {
                        Debug.LogError("TRAINEX movement locked: cavity mesh differs from calibrated grid.");
                        return false;
                    }
                    Vector3 scale = mf.transform.lossyScale;
                    if (Mathf.Abs(Mathf.Abs(scale.x)-1f)>.03f ||
                        Mathf.Abs(Mathf.Abs(scale.y)-1f)>.03f ||
                        Mathf.Abs(Mathf.Abs(scale.z)-1f)>.03f) {
                        Debug.LogError("TRAINEX movement locked: unexpected cavity scale.");
                        return false;
                    }
                    cavityFrame = mf.transform;
                }
                if (n.StartsWith("DeskBody", System.StringComparison.Ordinal) ||
                    n.Contains("Table_Desk_Part") ||
                    n == "Floor" || n == "RearDoor" || n == "WallField")
                    obstacles.Add(mf);
            }
            limitsValid = cavityFrame != null && obstacles.Count > 0;
            if (!limitsValid) Debug.LogError("TRAINEX movement locked: cavity or desk geometry not found.");
            return limitsValid;
        }

        bool IsSafe(Vector3 world) {
            if (!cavityFrame || movementGrid == null) return false;
            Vector3 p = cavityFrame.InverseTransformPoint(world);
            p.x *= xSign;
            Vector3 g = (p - GridOrigin) / Cell;
            int x = Mathf.RoundToInt(g.x), y = Mathf.RoundToInt(g.y), z = Mathf.RoundToInt(g.z);
            if (x < 0 || x >= NX || y < 0 || y >= NY || z < 0 || z >= NZ ||
                movementGrid[(x * NY + y) * NZ + z] == 0) return false;
            foreach (var mf in obstacles) {
                if (!mf || !mf.sharedMesh) continue;
                var t = mf.transform;
                var b = mf.sharedMesh.bounds;
                // Expand each oriented box by a world-space camera clearance.
                // Conservative around angled/nonuniformly scaled desk meshes.
                Vector3 local = t.InverseTransformPoint(world);
                var s = t.worldToLocalMatrix;
                Vector3 r = new Vector3(
                    new Vector3(s.m00,s.m01,s.m02).magnitude,
                    new Vector3(s.m10,s.m11,s.m12).magnitude,
                    new Vector3(s.m20,s.m21,s.m22).magnitude) * Clearance;
                Vector3 d = local - b.center, e = b.extents + r;
                if (Mathf.Abs(d.x) <= e.x && Mathf.Abs(d.y) <= e.y &&
                    Mathf.Abs(d.z) <= e.z) return false;
            }
            return true;
        }

        void MoveInsideCabin(Vector3 delta) {
            if (!PrepareLimits()) return;
            Vector3 p = transform.position;
            if (!IsSafe(p)) {
                if (!warned) {
                    warned = true;
                    Debug.LogWarning("TRAINEX camera outside safe cabin volume; press Home or correct the authored driver camera pose.");
                }
                return;
            }
            // Sweep in small increments, including diagonal and Shift movement;
            // axis fallback slides along desk/wall rather than crossing it.
            int steps = Mathf.Clamp(Mathf.CeilToInt(delta.magnitude / .015f), 1, 128);
            delta = Vector3.ClampMagnitude(delta, steps * .015f) / steps;
            for (int i = 0; i < steps; i++) {
                Vector3 next = p + delta;
                if (IsSafe(next)) { p = next; continue; }
                next = p + Vector3.right * delta.x;
                if (IsSafe(next)) p = next;
                next = p + Vector3.up * delta.y;
                if (IsSafe(next)) p = next;
                next = p + Vector3.forward * delta.z;
                if (IsSafe(next)) p = next;
            }
            transform.position = p;
        }

        void Update() {
            if (Input.GetKeyDown(KeyCode.Home)) RestoreHomePose();
            if (!allowFreeMovement) return;
            if (Input.GetMouseButton(requireRightMouseToLook ? 1 : 0)) {
                yaw += Input.GetAxis("Mouse X") * sensitivity;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * sensitivity,
                                    -verticalLimit, verticalLimit);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            }
            Vector3 move = new Vector3(Input.GetAxisRaw("Horizontal"), 0,
                                       Input.GetAxisRaw("Vertical"));
            if (Input.GetKey(KeyCode.E)) move.y += 1;
            if (Input.GetKey(KeyCode.Q)) move.y -= 1;
            if (Time.unscaledTime < touchDeadline) move += touchMotion;
            if (move.sqrMagnitude > 1f) move.Normalize();
            float shift = Input.GetKey(KeyCode.LeftShift) ? 2.5f : 1f;
            if (move.sqrMagnitude > 0f)
                transform.position += transform.TransformDirection(move)
                    * (moveSpeed * shift * Time.deltaTime);
        }
    }
}
