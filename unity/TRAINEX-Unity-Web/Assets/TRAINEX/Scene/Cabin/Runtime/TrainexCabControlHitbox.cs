using System;
using System.Linq;
using UnityEngine;

namespace Trainex {
    // Editor-authored, one-shot correction after the original control Start.
    // No Update, no physics polling, no new meshes or materials.
    [DefaultExecutionOrder(10000)]
    [DisallowMultipleComponent]
    public sealed class TrainexCabControlHitbox : MonoBehaviour {
        static bool Visible(MeshFilter f) {
            var r=f ? f.GetComponent<MeshRenderer>() : null;
            return f && f.sharedMesh && r && r.enabled && !r.forceRenderingOff && f.gameObject.activeInHierarchy;
        }
        public static MeshFilter Actuator(Transform root) {
            if (!root) return null;
            var control=root.GetComponent<TrainexClickableControl>();
            if (root.name.StartsWith("Vigilance_Button",StringComparison.Ordinal)) {
                // The imported side mesh/terminal assembly may have enormous bounds.
                // Use the actual rectangular green face, not the side or its wiring.
                var faces=root.Cast<Transform>().Where(t=>t.name.StartsWith("04_GREEN_BUTTON_FACE",StringComparison.Ordinal) ||
                    t.name.StartsWith("04_GREEN_LENS_ILLUMINATED_FACE",StringComparison.Ordinal))
                    .Select(t=>t.GetComponent<MeshFilter>()).Where(Visible).ToArray();
                return faces.Length==1 ? faces[0] : null;
            }
            if (root.name=="Horn_Button" && control && control.movingCap) {
                var cap=control.movingCap.Find("TRAINEX_Horn_Mushroom_R1");
                if (cap) {
                    var f=cap.GetComponent<MeshFilter>();
                    if (Visible(f)) return f;
                }
            }
            if (control && control.movingCap && control.movingCap.IsChildOf(root)) {
                var f=control.movingCap.GetComponent<MeshFilter>();
                if (Visible(f)) return f;
            }
            // ATO has no command binding in the supplied scene. Geometry only.
            if (root.name=="ATO_Button") {
                var a=root.Cast<Transform>().Where(t=>t.name.StartsWith("01 |",StringComparison.Ordinal))
                    .Select(t=>t.GetComponent<MeshFilter>()).Where(Visible).ToArray();
                return a.Length==1 ? a[0] : null;
            }
            return null;
        }
        public static bool TryBounds(Transform root, out Bounds bounds) {
            bounds=new Bounds();
            var f=Actuator(root);
            if (!f) return false;
            var b=f.sharedMesh.bounds;
            var map=root.worldToLocalMatrix*f.transform.localToWorldMatrix;
            bounds=new Bounds(map.MultiplyPoint3x4(b.center),Vector3.zero);
            for(int x=-1;x<=1;x+=2) for(int y=-1;y<=1;y+=2) for(int z=-1;z<=1;z+=2)
                bounds.Encapsulate(map.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));
            var size=bounds.size;
            var scale=new Vector3(root.TransformVector(Vector3.right).magnitude,
                root.TransformVector(Vector3.up).magnitude,root.TransformVector(Vector3.forward).magnitude);
            var physical=Vector3.Scale(size,scale);
            // Guard against malformed imported bounds, e.g. the multi-metre box in the screenshot.
            if(float.IsNaN(physical.sqrMagnitude) || float.IsInfinity(physical.sqrMagnitude) ||
               scale.x<.00001f || scale.y<.00001f || scale.z<.00001f ||
               physical.x>.18f || physical.y>.18f || physical.z>.12f ||
               physical.x<.008f || physical.y<.008f) return false;
            // 2 mm on each lateral edge; 4 mm axial coverage includes the press travel.
            size.x+=.004f/scale.x; size.y+=.004f/scale.y;
            size.z=Mathf.Max(size.z+.008f/scale.z,.008f/scale.z);
            bounds.size=size;
            return true;
        }
        public static bool Fit(Transform root) {
            var box=root.GetComponent<BoxCollider>();
            Bounds b;
            if (!box || !TryBounds(root,out b)) return false;
            box.center=b.center;box.size=b.size;
            return true;
        }
        void Start() {
            if(!Fit(transform)) Debug.LogWarning("TRAINEX hitbox: verified actuator unavailable for "+name+"; existing collider retained.",this);
            // No per-frame processing. The box follows the existing transform.
            enabled=false;
        }
    }
}
