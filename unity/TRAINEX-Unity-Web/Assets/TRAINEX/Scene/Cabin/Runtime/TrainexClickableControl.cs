using UnityEngine;
using System.Collections.Generic;
namespace Trainex {
    public class TrainexClickableControl : MonoBehaviour {
        public string commandType;
        public string commandValue;
        public Transform movingCap;
        // Retained for scene serialization; physical stroke is now calculated in world metres.
        public Vector3 localPressOffset = new Vector3(0, -0.004f, 0);
        public TrainexBridge bridge;
        public bool holdCommand;
        struct CapPose { public Transform node; public Vector3 rest, offset; }
        readonly List<CapPose> caps = new List<CapPose>();
        float pressedUntil, stroke;
        bool pressed, holding;
        void AddCap(Transform cap, Vector3 worldOffset) {
            if(cap == null || cap == transform || cap.parent == null) return;
            foreach(var pose in caps) if(pose.node == cap) return;
            caps.Add(new CapPose{node=cap,rest=cap.localPosition,offset=cap.parent.InverseTransformVector(worldOffset)});
        }
        void Start() {
            bool red = name == "Emergency_Brake_Button" || name == "EMERGENCY_Brake_SButton";
            bool horn = name == "Horn_Button";
            bool vigilance = name.StartsWith("Vigilance_Button", System.StringComparison.Ordinal);
            // Audited GLB: group +Z is the outward panel normal, except red (+Y).
            Vector3 outward = transform.TransformVector(red ? Vector3.up : Vector3.forward).normalized;
            if(Vector3.Dot(outward,Vector3.up)<0f) outward=-outward;
            Vector3 offset = -outward * (red ? .004f : horn ? .003f : vigilance ? .0015f : .002f);
            AddCap(movingCap,offset);
            // These are separate sibling meshes in the exported GLB, not children of the cap.
            foreach(Transform child in transform) {
                string n=child.name;
                if((red && (n.StartsWith("16_Red_Switch_Retaining_Neck") || n.StartsWith("17_Red_Inner_Collar_Rim") ||
                    n.StartsWith("19_Red_Upper_Crown") || n.StartsWith("20_Cap_Upper_Molded_Seam"))) ||
                   (horn && n.StartsWith("02 | Pale actuator skirt")) ||
                   (vigilance && ((n.StartsWith("04_GREEN_LENS_ILLUMINATED_FACE") || n.StartsWith("04_GREEN_BUTTON_FACE")) ||
                    n.StartsWith("05_GREEN_LENS_TOP_REFLECTION") || n.StartsWith("06_GREEN_LENS_LEFT_REFLECTION"))))
                    AddCap(child,offset);
            }
            // The old collider included every terminal and housing; malformed hidden meshes
            // could enlarge it across adjacent buttons. Bound it to the actual moving cap.
            var box=GetComponent<BoxCollider>();
            var mesh=movingCap!=null && movingCap!=transform ? movingCap.GetComponent<MeshFilter>() : null;
            // The mushroom visual is a child of the original animated cap. Keep
            // the original command binding, but fit the hit target to the visible cap.
            if(horn && movingCap!=null){
                var mushroom=movingCap.Find("TRAINEX_Horn_Mushroom_R1");
                if(mushroom!=null && mushroom.TryGetComponent<MeshFilter>(out var visible) && visible.sharedMesh!=null)
                    mesh=visible;
            }
            if(box!=null && mesh!=null && mesh.sharedMesh!=null){
                Bounds b=mesh.sharedMesh.bounds;
                var local=new Bounds(transform.InverseTransformPoint(mesh.transform.TransformPoint(b.center)),Vector3.zero);
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){
                    Vector3 p=b.center+Vector3.Scale(b.extents,new Vector3(x,y,z));
                    local.Encapsulate(transform.InverseTransformPoint(mesh.transform.TransformPoint(p)));
                }
                Vector3 margin=new Vector3(
                    transform.InverseTransformVector(transform.right*.003f).magnitude,
                    transform.InverseTransformVector(transform.up*.003f).magnitude,
                    transform.InverseTransformVector(transform.forward*.003f).magnitude);
                box.center=local.center;box.size=local.size+margin*2f;
            }
        }
        public void Press() {
            if(pressed || bridge==null || string.IsNullOrEmpty(commandType))return;
            // Legacy red reset control is inactive; the shared engine owns EB recovery.
            if(commandType=="EMERGENCY_BRAKE_RELEASE" || commandType=="EMERGENCY_BRAKE_RESET")return;
            pressed=true;holding=holdCommand;pressedUntil=Time.unscaledTime+.11f;
            stroke=1f;ApplyStroke();
            bridge.Submit(commandType,commandValue);
        }
        public void Release() {
            if(holding && bridge!=null)bridge.Submit(commandType,"false");
            holding=false;pressed=false;
        }
        void ApplyStroke(){
            foreach(var pose in caps)if(pose.node!=null)pose.node.localPosition=pose.rest+pose.offset*stroke;
        }
        void LateUpdate(){
            float target=pressed || Time.unscaledTime<pressedUntil ? 1f : 0f;
            stroke=Mathf.MoveTowards(stroke,target,Time.unscaledDeltaTime*20f);
            ApplyStroke();
        }
        void OnDisable(){Release();pressedUntil=0f;stroke=0f;ApplyStroke();}
    }
}
