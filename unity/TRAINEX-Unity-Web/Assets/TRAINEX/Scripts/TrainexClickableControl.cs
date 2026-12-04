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
            pressedUntil = Time.time + .14f;
            bridge.Submit(commandType, commandValue);
            holding = holdCommand;
        }
        public void Release() {
            if (holding && bridge != null) bridge.Submit(commandType, "false");
            holding = false;
        }
        void LateUpdate() {
            if(movingCap == null) return;
            Vector3 end = initialPosition + (Time.time < pressedUntil || holding ? localPressOffset : Vector3.zero);
            movingCap.localPosition = Vector3.Lerp(movingCap.localPosition, end, 1f - Mathf.Exp(-18f*Time.deltaTime));
        }
    }
    /// <summary>Raycast only against controls configured in TRAINEX setup; never alters train physics.</summary>
    public class TrainexCabinClicker : MonoBehaviour {
        public Camera driverCamera;
        TrainexClickableControl held;
        TrainexMasterHandleDrag heldHandle;
        void Update() {
            if (driverCamera == null) return;
            if (Input.GetMouseButtonDown(0)) {
                Ray ray = driverCamera.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out var hit, 7f)) {
                    var handle=hit.collider.GetComponentInParent<TrainexMasterHandleDrag>();
                    if(handle!=null){heldHandle=handle;handle.Begin(Input.mousePosition.y);}
                    else {
                        var button = hit.collider.GetComponentInParent<TrainexClickableControl>();
                        if(button != null) {held = button; button.Press();}
                    }
                }
            }
            if (Input.GetMouseButton(0) && heldHandle!=null) heldHandle.Drag(Input.mousePosition.y);
            if (Input.GetMouseButtonUp(0)) {
                if(held!=null){held.Release();held=null;}
                if(heldHandle!=null){heldHandle.End();heldHandle=null;}
            }
        }
    }
}
