using UnityEngine;
namespace Trainex {
    /// <summary>Drags the handle detent by sending commands; does NOT directly override sim state.</summary>
    public class TrainexMasterHandleDrag : MonoBehaviour {
        public TrainexBridge bridge;
        public float pixelsPerNotch = 28f;
        Vector2 pointerStart;
        Vector2 powerDirection = Vector2.up;
        int startingNotch;
        int lastSentNotch;
        bool dragging;
        static int Decode(string s) {
            if(string.IsNullOrEmpty(s)||s=="N")return 0;
            if(s=="EB")return -8;
            if(s.Length>1 && int.TryParse(s.Substring(1),out int n)){
                if(s[0]=='P')return Mathf.Clamp(n,1,4);
                if(s[0]=='B')return -Mathf.Clamp(n,1,7);
            }
            return 0;
        }
        static string Encode(int n)=> n==0?"N":n==-8?"EB":n<0?"B"+(-n):"P"+n;
        public void Begin(Vector2 pointer, Camera camera, Vector2 viewportPixels) {
            pointerStart=pointer;
            startingNotch=Decode(bridge?.CurrentState?.masterHandle);
            lastSentNotch=startingNotch;
            powerDirection=Vector2.up;
            if(camera!=null && bridge!=null && bridge.cabin!=null) {
                Vector3 a=camera.WorldToViewportPoint(transform.position);
                Vector3 b=camera.WorldToViewportPoint(transform.position+bridge.cabin.CabinForward*.25f);
                Vector2 axis=Vector2.Scale(new Vector2(b.x-a.x,b.y-a.y),viewportPixels);
                if(a.z>0f && b.z>0f && axis.sqrMagnitude>16f) powerDirection=axis.normalized;
            }
            dragging=true;
        }
        public void Drag(Vector2 pointer) {
            if(!dragging||bridge==null)return;
            float travel=Vector2.Dot(pointer-pointerStart,powerDirection);
            int n=Mathf.Clamp(startingNotch+Mathf.RoundToInt(travel/Mathf.Max(8,pixelsPerNotch*.65f)),-8,4);
            if(n==lastSentNotch)return;
            lastSentNotch=n;
            bridge.Submit("MASTER_HANDLE_SET",Encode(n));
        }
        public void End(){dragging=false;}
    }
}
