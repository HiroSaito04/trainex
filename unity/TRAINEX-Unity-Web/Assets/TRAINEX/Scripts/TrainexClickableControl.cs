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
        void Awake() {
            bool red = name == "Emergency_Brake_Button";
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
                   (vigilance && (n.StartsWith("04_GREEN_LENS_ILLUMINATED_FACE") ||
                    n.StartsWith("05_GREEN_LENS_TOP_REFLECTION") || n.StartsWith("06_GREEN_LENS_LEFT_REFLECTION"))))
                    AddCap(child,offset);
            }
            // The old collider included every terminal and housing; malformed hidden meshes
            // could enlarge it across adjacent buttons. Bound it to the actual moving cap.
            var box=GetComponent<BoxCollider>();
            var mesh=movingCap!=null && movingCap!=transform ? movingCap.GetComponent<MeshFilter>() : null;
            if(box!=null && mesh!=null && mesh.sharedMesh!=null){
                Bounds b=mesh.sharedMesh.bounds;
                var local=new Bounds(transform.InverseTransformPoint(movingCap.TransformPoint(b.center)),Vector3.zero);
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){
                    Vector3 p=b.center+Vector3.Scale(b.extents,new Vector3(x,y,z));
                    local.Encapsulate(transform.InverseTransformPoint(movingCap.TransformPoint(p)));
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
            if(name=="Emergency_Brake_Button" || commandType=="EMERGENCY_BRAKE_RELEASE" || commandType=="EMERGENCY_BRAKE_RESET")return;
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
    /// <summary>Raycast only against controls configured in TRAINEX setup; never alters train physics.</summary>
    public class TrainexCabinClicker : MonoBehaviour {
        public Camera driverCamera;
        TrainexClickableControl held;
        TrainexMasterHandleDrag heldHandle;
        // TRAINEX queued browser pointer input; down/up never coalesced.
        [System.Serializable] class CabPointer {
            public string phase;
            public float x,y,cssY,cssWidth,cssHeight;
            public bool touch;
        }
        readonly System.Collections.Generic.List<CabPointer> pending = new System.Collections.Generic.List<CabPointer>();
        bool active;
        public void QueueCabPointer(string json) {
            if (string.IsNullOrEmpty(json) || json.Length>1024) return;
            CabPointer p;
            try { p=JsonUtility.FromJson<CabPointer>(json); } catch { return; }
            if (p==null || (p.phase!="down" && p.phase!="move" && p.phase!="up")) return;
            if (p.phase=="move" && pending.Count>0 && pending[pending.Count-1].phase=="move") pending[pending.Count-1]=p;
            else pending.Add(p);
        }
        Component FindControl(Vector2 viewport) {
            if(viewport.x<0 || viewport.x>1 || viewport.y<0 || viewport.y>1)return null;
            Ray ray=driverCamera.ViewportPointToRay(new Vector3(viewport.x,viewport.y,0));
            if (!Physics.Raycast(ray,out var hit,7f)) return null;
            var handle=hit.collider.GetComponentInParent<TrainexMasterHandleDrag>();
            if(handle!=null)return handle;
            return hit.collider.GetComponentInParent<TrainexClickableControl>();
        }
        Vector2 PointerPixels(CabPointer p) => new Vector2(p.x*p.cssWidth,p.y*p.cssHeight);
        void PressControl(Component control,CabPointer p){
            if(control is TrainexMasterHandleDrag handle){heldHandle=handle;handle.Begin(PointerPixels(p),driverCamera,new Vector2(p.cssWidth,p.cssHeight));}
            else if(control is TrainexClickableControl button){held=button;button.Press();}
        }
        void Begin(CabPointer p) {
            ReleaseHeld();active=true;
            if(driverCamera==null)return;
            Physics.SyncTransforms();
            var uv=new Vector2(p.x,p.y);
            var exact=FindControl(uv);
            if(exact!=null){PressControl(exact,p);return;}
            if(!p.touch)return;
            // Small touch-only tolerance; ambiguous nearby controls are not activated.
            float dx=7f/Mathf.Max(1,p.cssWidth),dy=7f/Mathf.Max(1,p.cssHeight);
            Component candidate=null;
            for(int i=0;i<4;i++){
                var offset=i==0?new Vector2(dx,0):i==1?new Vector2(-dx,0):i==2?new Vector2(0,dy):new Vector2(0,-dy);
                var hit=FindControl(uv+offset);
                if(hit==null)continue;
                if(candidate!=null && candidate!=hit)return;
                candidate=hit;
            }
            if(candidate!=null)PressControl(candidate,p);
        }
        void ReleaseHeld(){
            if(held!=null)held.Release();
            if(heldHandle!=null)heldHandle.End();
            held=null;heldHandle=null;active=false;
        }
        public void CancelInput(){pending.Clear();ReleaseHeld();}
        void OnDisable(){CancelInput();}
        void OnApplicationFocus(bool focused){if(!focused)CancelInput();}
        void OnApplicationPause(bool paused){if(paused)CancelInput();}
        void Update(){
            if(driverCamera==null){CancelInput();return;}
#if UNITY_WEBGL && !UNITY_EDITOR
            // Browser events retain a quick press/release even if no frame occurs between them.
            for(int i=0;i<pending.Count;i++){
                var p=pending[i];
                if(p.phase=="down")Begin(p);
                else if(active && p.phase=="move" && heldHandle!=null)heldHandle.Drag(PointerPixels(p));
                else if(p.phase=="up"){
                    if(active && heldHandle!=null)heldHandle.Drag(PointerPixels(p));
                    ReleaseHeld();
                }
            }
            pending.Clear();
#else
            // Editor/standalone mouse testing stays available.
            if(Input.GetMouseButtonDown(0)){
                Vector3 uv=driverCamera.ScreenToViewportPoint(Input.mousePosition);
                Begin(new CabPointer{x=uv.x,y=uv.y,cssY=Input.mousePosition.y,cssWidth=Screen.width,cssHeight=Screen.height});
            }
            if(active && Input.GetMouseButton(0) && heldHandle!=null)heldHandle.Drag(new Vector2(Input.mousePosition.x,Input.mousePosition.y));
            if(active && (Input.GetMouseButtonUp(0)||!Input.GetMouseButton(0)))ReleaseHeld();
#endif
        }
    }
}
