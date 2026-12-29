using UnityEngine;

namespace Trainex {
    /// <summary>
    /// Free movement is opt-in via mouse and keys. A refresh of a generated scene
    /// preserves the editor camera pose (in TrainexSceneInstaller); this component
    /// never changes the authored pose on Start, and Home returns to that pose.
    /// No GLB meshes, imported objects or Blender assets are modified.
    /// </summary>
    [DefaultExecutionOrder(10000)] // Validate after TrainexCabinRuntime moves the train.
    [RequireComponent(typeof(Camera))]
    public sealed class TrainexFlyCamera : MonoBehaviour {
        public float moveSpeed = .48f;
        public float sensitivity = .85f;
        // Existing saved scenes may still serialize the old 1.1 / 2.1 values.
        const float MaxMoveSpeed = .48f;
        const float MaxMouseSensitivity = .85f;
        const float ShiftMultiplier = 1.35f;
        const float VerticalSpeedScale = .65f;
        const float LookResponse = 24f;
        const float MotionAcceleration = 5f;
        const float MotionBraking = 14f;
        Vector2 pendingLook;
        Vector3 smoothedMotion;
        public float verticalLimit = 86f;
        public bool requireRightMouseToLook = true;
        public bool allowFreeMovement = true;

        // Camera clearance uses a conservative cavity grid built from the latest
        // watertight CUT_Cab_Shell_B_Cavity mesh, plus live desk local bounds.
        // No Physics colliders are added: existing button raycasts are unaffected.
        const float Clearance = .18f;
        const float DeskClearance = .12f;
        const float ZoomResponse = 11f;
        Camera viewCamera;
        float homeFieldOfView;
        float targetFieldOfView;
        const float Cell = .04f;
        const int NX = 76, NY = 55, NZ = 71;
        static readonly Vector3 GridOrigin = new Vector3(-9.08f, 1.60f, -1.40f);
        Transform cavityFrame;
        byte[] movementGrid;
        float xSign;
        bool limitsChecked, limitsValid;
        bool hasSafeLocal;
        Vector3 lastSafeLocal;
        bool cameraLocked;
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
        bool padsOnly;

        // Mobile scene touches are cabin interactions, not native camera input.
        // Explicit pad messages remain available regardless of this setting.
        public void SetPadsOnly(bool enabled) {
            if (padsOnly == enabled) return;
            padsOnly = enabled;
            ClearNavigationInput();
            ReadAnglesFromTransform();
        }

        public void SetTouchMotion(Vector3 move) {
            if (float.IsNaN(move.sqrMagnitude) || float.IsInfinity(move.sqrMagnitude)) {
                ClearNavigationInput();
                return;
            }
            touchMotion = Vector3.ClampMagnitude(move, 1f);
            touchDeadline = Time.unscaledTime + .35f;
        }

        float ZoomPrecision() {
            return viewCamera && homeFieldOfView > .01f
                ? Mathf.Clamp(viewCamera.fieldOfView / homeFieldOfView, .28f, 1f) : 1f;
        }

        void QueueLook(float dx, float dy) {
            if (!allowFreeMovement || cameraLocked || !isActiveAndEnabled ||
                float.IsNaN(dx) || float.IsInfinity(dx) ||
                float.IsNaN(dy) || float.IsInfinity(dy)) return;
            // Bound queued input after a browser stall. Keep angle deltas, not
            // world-space targets, so track-follow rotations cannot reset them.
            pendingLook = Vector2.ClampMagnitude(
                pendingLook + new Vector2(dx, dy) * ZoomPrecision(), 12f);
        }

        public void LookByPixels(float dx, float dy) {
            if (float.IsNaN(dx) || float.IsInfinity(dx) ||
                float.IsNaN(dy) || float.IsInfinity(dy)) return;
            QueueLook(Mathf.Clamp(dx, -120f, 120f) * .12f,
                      Mathf.Clamp(dy, -120f, 120f) * .12f);
        }

        void UpdateLook(float dt) {
            if (pendingLook.sqrMagnitude < .0001f) {
                pendingLook = Vector2.zero;
                return;
            }
            Vector2 step = pendingLook * (1f - Mathf.Exp(-LookResponse * dt));
            pendingLook -= step;
            yaw = Mathf.Repeat(yaw + step.x, 360f);
            pitch = Mathf.Clamp(pitch + step.y, -verticalLimit, verticalLimit);
            if ((pitch >= verticalLimit && pendingLook.y > 0f) ||
                (pitch <= -verticalLimit && pendingLook.y < 0f))
                pendingLook.y = 0f;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
        }

        void ClearNavigationInput() {
            touchMotion = Vector3.zero;
            touchDeadline = 0f;
            pendingLook = Vector2.zero;
            smoothedMotion = Vector3.zero;
        }
        public void TranslateWithCabin(Vector3 delta) {
            if (!homeCaptured) CaptureHomePose();
            homePosition += delta;
            transform.position += delta;
        }
        void OnDisable() { ClearNavigationInput(); }
        void OnApplicationFocus(bool focused) {
            ClearNavigationInput();
            if (focused) ReadAnglesFromTransform();
        }
        void OnApplicationPause(bool paused) {
            if (paused) ClearNavigationInput();
        }

        void Awake() {
            viewCamera = GetComponent<Camera>();
            viewCamera.nearClipPlane = Mathf.Min(viewCamera.nearClipPlane, .05f);
            homeFieldOfView = targetFieldOfView = viewCamera.fieldOfView;
            CaptureHomePose();
        }

        // Optical zoom never translates the camera or bypasses collision checks.
        // Limit zoom to a useful close-up of the desk and displays.
        void AdjustZoom(float steps) {
            if (!viewCamera || viewCamera.orthographic) return;
            float minimum = Mathf.Min(homeFieldOfView, 15f);
            targetFieldOfView = Mathf.Clamp(targetFieldOfView - Mathf.Clamp(steps, -2f, 2f) * 2.5f,
                                            minimum, homeFieldOfView);
        }

        void UpdateZoom() {
            if (!viewCamera || viewCamera.orthographic) return;
            float blend = 1f - Mathf.Exp(-ZoomResponse * Mathf.Min(Time.unscaledDeltaTime, .1f));
            viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, targetFieldOfView, blend);
            if (Mathf.Abs(viewCamera.fieldOfView - targetFieldOfView) < .01f)
                viewCamera.fieldOfView = targetFieldOfView;
        }

        // Keep clearance larger than the near-plane corner radius even when
        // the user looks obliquely or the viewport has a wide aspect ratio.
        // Use the widest (home) FOV, so zooming out is safe at the same point.
        float GetDeskClearance() {
            if (!viewCamera) return Clearance;
            float near = viewCamera.nearClipPlane;
            float halfHeight = near * Mathf.Tan(Mathf.Max(homeFieldOfView, viewCamera.fieldOfView)
                                               * .5f * Mathf.Deg2Rad);
            float halfWidth = halfHeight * Mathf.Max(1f, viewCamera.aspect);
            return Mathf.Max(DeskClearance,
                Mathf.Sqrt(near * near + halfHeight * halfHeight + halfWidth * halfWidth) + .025f);
        }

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
            ClearNavigationInput();
            if (!homeCaptured) CaptureHomePose();
            transform.SetPositionAndRotation(homePosition, homeRotation);
            if (viewCamera && !viewCamera.orthographic) {
                targetFieldOfView = homeFieldOfView;
                viewCamera.fieldOfView = homeFieldOfView;
            }
            ReadAnglesFromTransform();
        }

        static bool IsDeskObstacle(string n) {
            return n.StartsWith("DeskBody", System.StringComparison.Ordinal) ||
                   n.Contains("Table_Desk_Part") ||
                   n == "Front_Display_Board" ||
                   n.StartsWith("TMS_PANEL_Frame", System.StringComparison.Ordinal) ||
                   n.StartsWith("TMS_PANEL_Screen", System.StringComparison.Ordinal) ||
                   n.StartsWith("Reverse_Handle_", System.StringComparison.Ordinal) ||
                   n.StartsWith("02_Moving_Master_Handle__", System.StringComparison.Ordinal) ||
                   n.StartsWith("01_Static_Base__Solid", System.StringComparison.Ordinal) ||
                   n == "01_Gloss_Black_Cylindrical_Grip_D38mm" ||
                   n == "02_Left_Rounded_End_Cap" ||
                   n == "02_Right_Rounded_End_Cap" ||
                   n == "10_Main_Tapered_Mounting_Bracket" ||
                   n == "11_Grip_To_Bracket_Upper_Saddle" ||
                   n == "30_Bottom_Mounting_Flange_62x32mm";
        }

        static bool InsideExpandedBox(Vector3 p, Vector3 min, Vector3 max, Vector3 r) {
            return p.x >= min.x - r.x && p.x <= max.x + r.x &&
                   p.y >= min.y - r.y && p.y <= max.y + r.y &&
                   p.z >= min.z - r.z && p.z <= max.z + r.z;
        }

        // The archived WallField mesh contains two disjoint side panels:
        // local z [-1.33561,-1.30864] and [1.30864,1.33560].
        // Its aggregate AABB wrongly spans the entire cabin. Split ONLY the
        // calibrated mesh, preserving the old conservative box if it changes.
        static bool IsCalibratedSideWall(Bounds b) {
            return Vector3.Distance(b.size, new Vector3(.320f, .620f, 2.67121f)) < .01f &&
                   b.center.sqrMagnitude < .0001f;
        }

        bool PrepareLimits() {
            if (limitsChecked) return limitsValid;
            limitsChecked = true;
            var cabin = FindAnyObjectByType<TrainexCabinRuntime>();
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
                if (IsDeskObstacle(n) || n == "Floor" || n == "RearDoor" || n == "WallField")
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
            float deskClearance = GetDeskClearance();
            foreach (var mf in obstacles) {
                if (!mf || !mf.sharedMesh) continue;
                var t = mf.transform;
                var b = mf.sharedMesh.bounds;
                // Expand each oriented box by a world-space camera clearance.
                // Conservative around angled/nonuniformly scaled desk meshes.
                Vector3 local = t.InverseTransformPoint(world);
                var s = t.worldToLocalMatrix;
                float clearance = IsDeskObstacle(mf.name) ? deskClearance : Clearance;
                Vector3 r = new Vector3(
                    new Vector3(s.m00,s.m01,s.m02).magnitude,
                    new Vector3(s.m10,s.m11,s.m12).magnitude,
                    new Vector3(s.m20,s.m21,s.m22).magnitude) * clearance;
                if (mf.name == "WallField" && IsCalibratedSideWall(b)) {
                    Vector3 lo = b.min, hi = b.max;
                    Vector3 leftHi = hi, rightLo = lo;
                    // 35 mm conservative thickness covers both measured panels.
                    leftHi.z = lo.z + .035f;
                    rightLo.z = hi.z - .035f;
                    if (InsideExpandedBox(local, lo, leftHi, r) ||
                        InsideExpandedBox(local, rightLo, hi, r)) return false;
                } else if (InsideExpandedBox(local, b.min, b.max, r)) return false;
            }
            return true;
        }

        void RememberSafePosition() {
            lastSafeLocal = cavityFrame.InverseTransformPoint(transform.position);
            hasSafeLocal = true;
        }

        // Recovery is in the cabin's own coordinate system, not the route/world
        // coordinate system. The saved point follows the train on curves/resets.
        bool RecoverSafePosition() {
            if (hasSafeLocal) {
                Vector3 previous = cavityFrame.TransformPoint(lastSafeLocal);
                if (IsSafe(previous)) {
                    transform.position = previous;
                    return true;
                }
            }
            if (IsSafe(homePosition)) {
                transform.position = homePosition;
                return true;
            }
            // Only on an invalid authored pose or unusual external teleport.
            // Find the nearest verified free grid cell, checking live desk boxes.
            Vector3 query = cavityFrame.InverseTransformPoint(homePosition);
            query.x *= xSign;
            float bestDistance = float.PositiveInfinity;
            Vector3 best = Vector3.zero;
            for (int x = 0; x < NX; x++)
                for (int y = 0; y < NY; y++)
                    for (int z = 0; z < NZ; z++) {
                        if (movementGrid[(x * NY + y) * NZ + z] == 0) continue;
                        Vector3 local = GridOrigin + Cell * new Vector3(x, y, z);
                        float d = (local - query).sqrMagnitude;
                        if (d >= bestDistance) continue;
                        local.x *= xSign;
                        Vector3 candidate = cavityFrame.TransformPoint(local);
                        if (!IsSafe(candidate)) continue;
                        bestDistance = d;
                        best = candidate;
                    }
            if (float.IsPositiveInfinity(bestDistance)) return false;
            transform.position = best;
            return true;
        }

        void EnforceCabinPosition() {
            if (cameraLocked) return;
            if (!PrepareLimits()) {
                // Fail closed if the model or calibration is missing. Do not
                // render a frame from an unverified cabin position.
                transform.position = homePosition;
                cameraLocked = true;
                GetComponent<Camera>().enabled = false;
                return;
            }
            if (!IsSafe(transform.position) && !RecoverSafePosition()) {
                Debug.LogError("TRAINEX: no verified safe cabin camera position; camera locked.");
                cameraLocked = true;
                GetComponent<Camera>().enabled = false;
                return;
            }
            RememberSafePosition();
        }

        // CabinRuntime moves the model and camera together in LateUpdate.
        // The high execution order makes this the final position check,
        // including track-follow, reset and any other direct position change.
        void LateUpdate() { EnforceCabinPosition(); }

        void MoveInsideCabin(Vector3 delta) {
            EnforceCabinPosition();
            if (cameraLocked) return;
            Vector3 p = transform.position;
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
            RememberSafePosition();
        }

        void Update() {
            // Touch input can be mirrored into Unity's legacy mouse axes.
            // Never use those axes or keyboard movement in mobile pad mode.
            bool nativeInput = !padsOnly && !Application.isMobilePlatform &&
                               Input.touchCount == 0;
            if (!allowFreeMovement || cameraLocked || (nativeInput && !Application.isFocused)) {
                ClearNavigationInput();
                return;
            }
            if (nativeInput && Input.GetKeyDown(KeyCode.Home)) {
                RestoreHomePose();
                return;
            }
            float lookDt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            float moveDt = Mathf.Min(Time.deltaTime, .05f);
            Vector3 move = Vector3.zero;
            float shift = 1f;
            if (nativeInput) {
                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > .001f) AdjustZoom(scroll);
                if (Input.GetKeyDown(KeyCode.KeypadPlus) || Input.GetKeyDown(KeyCode.Equals))
                    AdjustZoom(1f);
                if (Input.GetKeyDown(KeyCode.KeypadMinus) || Input.GetKeyDown(KeyCode.Minus))
                    AdjustZoom(-1f);
                if (Input.GetMouseButton(requireRightMouseToLook ? 1 : 0)) {
                    float gain = Mathf.Clamp(sensitivity, 0f, MaxMouseSensitivity);
                    QueueLook(Mathf.Clamp(Input.GetAxisRaw("Mouse X"), -8f, 8f) * gain,
                             -Mathf.Clamp(Input.GetAxisRaw("Mouse Y"), -8f, 8f) * gain);
                }
                move = new Vector3(Input.GetAxisRaw("Horizontal"), 0,
                                   Input.GetAxisRaw("Vertical"));
                if (Input.GetKey(KeyCode.E)) move.y += 1;
                if (Input.GetKey(KeyCode.Q)) move.y -= 1;
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                    shift = ShiftMultiplier;
            }
            UpdateZoom();
            UpdateLook(lookDt);
            // Desktop walking remains level when looking at the desk. Mobile
            // retains pitch-aware movement because its cross pad has no Q/E.
            if (Time.unscaledTime < touchDeadline) move += touchMotion;
            move = Vector3.ClampMagnitude(move, 1f);
            if (moveDt <= 0f) { smoothedMotion = Vector3.zero; return; }
            float ramp = move.sqrMagnitude < smoothedMotion.sqrMagnitude ||
                Vector3.Dot(move, smoothedMotion) < 0f ? MotionBraking : MotionAcceleration;
            smoothedMotion = Vector3.MoveTowards(smoothedMotion, move, ramp * moveDt);
            if (smoothedMotion.sqrMagnitude > .000001f) {
                Quaternion heading = nativeInput
                    ? Quaternion.Euler(0f, yaw, 0f) : transform.rotation;
                Vector3 direction = heading * new Vector3(smoothedMotion.x, 0f, smoothedMotion.z)
                                  + Vector3.up * (smoothedMotion.y * VerticalSpeedScale);
                float speed = Mathf.Clamp(moveSpeed, 0f, MaxMoveSpeed) * shift * ZoomPrecision();
                MoveInsideCabin(Vector3.ClampMagnitude(direction, 1f) * (speed * moveDt));
            }
        }
    }
}
