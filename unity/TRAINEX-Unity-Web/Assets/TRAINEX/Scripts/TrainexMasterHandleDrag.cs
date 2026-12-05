using UnityEngine;
namespace Trainex {
    /// <summary>Drags the handle detent by sending commands; does NOT directly override sim state.</summary>
    public class TrainexMasterHandleDrag : MonoBehaviour {
        public TrainexBridge bridge;
        public float pixelsPerNotch = 28f;
        float mouseDownY;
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
        public void Begin(float screenY) {
            mouseDownY=screenY;
            startingNotch=Decode(bridge?.CurrentState?.masterHandle);
            lastSentNotch=startingNotch;
            dragging=true;
        }
        public void Drag(float screenY) {
            if(!dragging||bridge==null)return;
            // TRAINEX CSS-pixel drag: shorter throw, independent of render resolution.
            int n=Mathf.Clamp(startingNotch+Mathf.RoundToInt((screenY-mouseDownY)/Mathf.Max(8,pixelsPerNotch*.65f)),-8,4);
            if(n==lastSentNotch)return;
            lastSentNotch=n;
            bridge.Submit("MASTER_HANDLE_SET",Encode(n));
        }
        public void End(){dragging=false;}
    }
}
