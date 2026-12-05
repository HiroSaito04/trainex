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
        void PressControl(Component control,float dragY){
            if(control is TrainexMasterHandleDrag handle){heldHandle=handle;handle.Begin(dragY);}
            else if(control is TrainexClickableControl button){held=button;button.Press();}
        }
        void Begin(CabPointer p) {
            ReleaseHeld();active=true;
            if(driverCamera==null)return;
            Physics.SyncTransforms();
            var uv=new Vector2(p.x,p.y);
            var exact=FindControl(uv);
            if(exact!=null){PressControl(exact,p.cssY);return;}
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
            if(candidate!=null)PressControl(candidate,p.cssY);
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
                else if(active && p.phase=="move" && heldHandle!=null)heldHandle.Drag(p.cssY);
                else if(p.phase=="up"){
                    if(active && heldHandle!=null)heldHandle.Drag(p.cssY);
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
            if(active && Input.GetMouseButton(0) && heldHandle!=null)heldHandle.Drag(Input.mousePosition.y);
            if(active && (Input.GetMouseButtonUp(0)||!Input.GetMouseButton(0)))ReleaseHeld();
#endif
        }
    }
}
