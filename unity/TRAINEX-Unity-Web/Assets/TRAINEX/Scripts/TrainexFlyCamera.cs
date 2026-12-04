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

        Vector3 homePosition;
        Quaternion homeRotation;
        float yaw;
        float pitch;
        bool homeCaptured;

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
        public void RestoreHomePose() {
            if (!homeCaptured) CaptureHomePose();
            transform.SetPositionAndRotation(homePosition, homeRotation);
            ReadAnglesFromTransform();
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
            if (move.sqrMagnitude > 1f) move.Normalize();
            float shift = Input.GetKey(KeyCode.LeftShift) ? 2.5f : 1f;
            if (move.sqrMagnitude > 0f)
                transform.position += transform.TransformDirection(move)
                    * (moveSpeed * shift * Time.deltaTime);
        }
    }
}
