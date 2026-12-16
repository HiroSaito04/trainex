using UnityEngine;
using System.Collections.Generic;
namespace Trainex {
    /// <summary>Raycast only against controls configured in TRAINEX setup; never alters train physics.</summary>
    [DisallowMultipleComponent]
    public class TrainexCabinClicker : MonoBehaviour {
        public Camera driverCamera;
        TrainexCabinRuntime boundCabin;
        readonly Dictionary<Collider,TrainexMasterHandleDrag> gripTargets = new Dictionary<Collider,TrainexMasterHandleDrag>();
        // Bind from the authoritative cabin reference even when the scene was
        // saved with a missing/unassigned clicker camera.
        public void Configure(TrainexCabinRuntime cabin) {
            if(cabin==null)return;
            if(cabin.driverCamera!=null)driverCamera=cabin.driverCamera;
            if(boundCabin==cabin)return;
            boundCabin=cabin;
            if(cabin.masterParts==null)return;
            TrainexMasterHandleDrag handle=null;
            foreach(var part in cabin.masterParts){
                if(part==null)continue;
                handle=part.GetComponent<TrainexMasterHandleDrag>();
                if(handle!=null)break;
            }
            if(handle!=null)foreach(var part in cabin.masterParts){
                if(part==null || (part.name!="02_Moving_Master_Handle__Palm_Contact_Underside" &&
                    part.name!="02_Moving_Master_Handle__Grip_Neck_Junction_Collar"))continue;
                var mf=part.GetComponent<MeshFilter>();
                if(mf==null || mf.sharedMesh==null)continue;
                var collider=part.GetComponent<Collider>();
                if(collider==null){
                    var box=part.gameObject.AddComponent<BoxCollider>();
                    box.center=mf.sharedMesh.bounds.center;
                    box.size=mf.sharedMesh.bounds.size;
                    box.isTrigger=true;
                    collider=box;
                }
                gripTargets[collider]=handle;
            }
            Debug.Log("TRAINEX direct cabin input: camera="+(driverCamera!=null?driverCamera.name:"MISSING")+
                ", handle="+(handle!=null?"ready":"MISSING")+", extra grip targets="+gripTargets.Count);
        }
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
        public void EnqueuePointer(string json) {
            if (string.IsNullOrEmpty(json) || json.Length>1024) return;
            CabPointer p;
            try { p=JsonUtility.FromJson<CabPointer>(json); } catch { return; }
            if (p==null || (p.phase!="down" && p.phase!="move" && p.phase!="up")) return;
            if(!Finite(p.x)||!Finite(p.y)||!Finite(p.cssWidth)||!Finite(p.cssHeight)||
                p.cssWidth<=0||p.cssHeight<=0||p.cssWidth>32768||p.cssHeight>32768){if(p.phase=="up")CancelPointer();return;}
            if(pending.Count>=128){CancelPointer();if(p.phase!="down")return;}
            if (p.phase=="move" && pending.Count>0 && pending[pending.Count-1].phase=="move") pending[pending.Count-1]=p;
            else pending.Add(p);
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        Component FindControl(Vector2 viewport) {
            if(viewport.x<0 || viewport.x>1 || viewport.y<0 || viewport.y>1)return null;
            Ray ray=driverCamera.ViewportPointToRay(new Vector3(viewport.x,viewport.y,0));
            var hits=Physics.RaycastAll(ray,7f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide);
            System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var hit in hits) {
            if(gripTargets.TryGetValue(hit.collider,out var grip) && grip!=null && grip.isActiveAndEnabled)return grip;
            var handle=hit.collider.GetComponentInParent<TrainexMasterHandleDrag>();
            if(handle!=null && handle.isActiveAndEnabled)return handle;
            var button=hit.collider.GetComponentInParent<TrainexClickableControl>();
                if(button==null || !button.isActiveAndEnabled || button.bridge==null ||
                    string.IsNullOrEmpty(button.commandType)) continue;
                if(button.commandType=="EMERGENCY_BRAKE_RELEASE" ||
                    button.commandType=="EMERGENCY_BRAKE_RESET") return null;
                return button;
            }
            return null;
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
            // CSS-pixel tolerance independent of render resolution. Reject
            // ambiguous nearby controls rather than pressing the wrong button.
            float radius=p.touch?12f:5f;
            float dx=radius/Mathf.Max(1,p.cssWidth),dy=radius/Mathf.Max(1,p.cssHeight);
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
        public void CancelPointer(){pending.Clear();ReleaseHeld();}
        void OnDisable(){CancelPointer();}
        void OnApplicationFocus(bool focused){if(!focused)CancelPointer();}
        void OnApplicationPause(bool paused){if(paused)CancelPointer();}
        void Update(){
            if(driverCamera==null){CancelPointer();return;}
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
