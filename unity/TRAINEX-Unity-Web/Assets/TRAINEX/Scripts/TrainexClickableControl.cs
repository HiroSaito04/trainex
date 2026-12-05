using UnityEngine;
namespace Trainex {
    public class TrainexClickableControl : MonoBehaviour {
        public string commandType;
        public string commandValue;
        public Transform movingCap;
        public Vector3 localPressOffset = new Vector3(0, -0.004f, 0);
        public TrainexBridge bridge;
        Vector3 initialPosition;
        float pressedUntil;
        public bool holdCommand;
        bool holding;
        void Awake() { if(movingCap != null) initialPosition = movingCap.localPosition; }
        public void Press() {
            if (bridge == null || string.IsNullOrEmpty(commandType)) return;
            pressedUntil = Time.unscaledTime + .14f;
            if (movingCap != null) movingCap.localPosition = initialPosition + localPressOffset;
            bridge.Submit(commandType, commandValue);
            holding = holdCommand;
        }
        public void Release() {
            if (holding && bridge != null) bridge.Submit(commandType, "false");
            holding = false;
        }
        void LateUpdate() {
            if(movingCap == null) return;
            Vector3 end = initialPosition + (Time.unscaledTime < pressedUntil || holding ? localPressOffset : Vector3.zero);
            movingCap.localPosition = Vector3.Lerp(movingCap.localPosition, end, 1f - Mathf.Exp(-18f*Time.deltaTime));
        }
    }
    /// <summary>Raycast only against controls configured in TRAINEX setup; never alters train physics.</summary>
    public class TrainexCabinClicker : MonoBehaviour {
        public Camera driverCamera;
        TrainexClickableControl held;
        TrainexMasterHandleDrag heldHandle;
        int activeFinger = -1;
        bool mouseActive;
        // TRAINEX direct touch and moving-collider synchronization.
        void Begin(Vector2 position) {
            CancelHeld();
            if (driverCamera == null) return;
            // The rail-guided train moves transforms in LateUpdate. Query their current poses.
            Physics.SyncTransforms();
            Ray ray = driverCamera.ScreenPointToRay(position);
            if (!Physics.Raycast(ray, out var hit, 7f)) return;
            var handle = hit.collider.GetComponentInParent<TrainexMasterHandleDrag>();
            if (handle != null) { heldHandle = handle; handle.Begin(position.y); return; }
            var button = hit.collider.GetComponentInParent<TrainexClickableControl>();
            if (button != null) { held = button; button.Press(); }
        }
        void Drag(Vector2 position) { if (heldHandle != null) heldHandle.Drag(position.y); }
        void CancelHeld() {
            if (held != null) held.Release();
            if (heldHandle != null) heldHandle.End();
            held = null; heldHandle = null;
        }
        // Browser can send this message to TRAINEX_Bridge (same GameObject).
        public void CancelInput() { CancelHeld(); activeFinger = -1; mouseActive = false; }
        void OnDisable() { CancelInput(); }
        void OnApplicationFocus(bool focused) { if (!focused) CancelInput(); }
        void OnApplicationPause(bool paused) { if (paused) CancelInput(); }
        void Update() {
            if (driverCamera == null) { CancelInput(); return; }
            if (Input.touchCount > 0 || activeFinger >= 0) {
                // Explicit touches take precedence over Unity's synthesized mouse events.
                if (mouseActive) { CancelHeld(); mouseActive = false; }
                bool found = false;
                for (int i = 0; i < Input.touchCount; i++) {
                    Touch touch = Input.GetTouch(i);
                    if (activeFinger < 0 && touch.phase == TouchPhase.Began) {
                        activeFinger = touch.fingerId;
                        Begin(touch.position);
                    }
                    if (touch.fingerId != activeFinger) continue;
                    found = true;
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) {
                        CancelHeld(); activeFinger = -1;
                    } else if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary) {
                        Drag(touch.position);
                    }
                    break;
                }
                if (!found && activeFinger >= 0) { CancelHeld(); activeFinger = -1; }
                return;
            }
            if (Input.GetMouseButtonDown(0)) { mouseActive = true; Begin(Input.mousePosition); }
            if (mouseActive && Input.GetMouseButton(0)) Drag(Input.mousePosition);
            if (mouseActive && (Input.GetMouseButtonUp(0) || !Input.GetMouseButton(0))) {
                CancelHeld(); mouseActive = false;
            }
        }
    }
}
