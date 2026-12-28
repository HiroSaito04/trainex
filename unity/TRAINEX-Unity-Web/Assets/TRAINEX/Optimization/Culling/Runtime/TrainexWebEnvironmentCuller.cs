using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainex {
    /// <summary>
    /// Conservative Web-only culling of distant, individually bounded railroad scenery.
    /// Never touches CUT_, train body, cabin, windows, TMS or track meshes spanning
    /// large sections of the route. Renderer.enabled only; source meshes untouched.
    /// </summary>
    public sealed class TrainexWebEnvironmentCuller : MonoBehaviour {
        public Camera driverCamera;
        public Transform modelRoot;
        public float cullDistance = 115f;
        public float restoreDistance = 100f;
        public float maxObjectDimension = 35f;
        public float refreshSeconds = .25f;
        readonly List<Renderer> candidates = new List<Renderer>();
        readonly List<bool> originalEnabled = new List<bool>();
        float nextCheck;
        bool ready;

        static bool IsEnvironment(Transform node,Transform root) {
            // Avoid changing train / dashboard, door controls, lights and cutters.
            for(Transform current=node; current!=null && current!=root; current=current.parent) {
                if(current.name.StartsWith("CUT_",StringComparison.OrdinalIgnoreCase))return false;
                if(current.name.StartsWith("ENV_",StringComparison.OrdinalIgnoreCase) ||
                   current.name=="Elevated_Railroad")return true;
            }
            return false;
        }
        void Start() {
#if !UNITY_WEBGL || UNITY_EDITOR
            enabled=false;
            return;
#else
            if(modelRoot==null || driverCamera==null){enabled=false;return;}
            var renderers = new HashSet<Renderer>(modelRoot.GetComponentsInChildren<Renderer>(true));
            var landscape = GameObject.Find("TRAINEX_Landscape3D");
            if (landscape != null) foreach (var r in landscape.GetComponentsInChildren<Renderer>(true)) renderers.Add(r);
            foreach(var renderer in renderers){
                // Trees V5 have a dedicated LODGroup; do not toggle their Renderer.enabled state.
                if(renderer.GetComponentInParent<Trainex.Modular.TrainexTreeWind>()!=null)continue;
                bool keepFacility=false;
                for(var p=renderer.transform; p!=null; p=p.parent){
                    if(p.name=="TRAINEX_Modular_RailwayFacilities"){keepFacility=true;break;}
                }
                if(keepFacility)continue;
                if(!renderer.enabled || !(IsEnvironment(renderer.transform,modelRoot) || (landscape != null && renderer.transform.IsChildOf(landscape.transform))))continue;
                var size=renderer.bounds.size;
                if(Mathf.Max(size.x,Mathf.Max(size.y,size.z))>maxObjectDimension)continue;
                candidates.Add(renderer);
                originalEnabled.Add(renderer.enabled);
            }
            ready=true;
            Debug.Log("TRAINEX web scenery culler: "+candidates.Count+" small environment renderers eligible.");
#endif
        }
        void LateUpdate() {
            if(!ready || Time.unscaledTime<nextCheck || driverCamera==null)return;
            nextCheck=Time.unscaledTime+Mathf.Max(.5f,refreshSeconds);
            var position=driverCamera.transform.position;
            float farSquared=Mathf.Max(cullDistance,restoreDistance)*Mathf.Max(cullDistance,restoreDistance);
            float nearSquared=restoreDistance*restoreDistance;
            for(int i=0;i<candidates.Count;i++) {
                var r=candidates[i];if(r==null)continue;
                float d2=r.bounds.SqrDistance(position);
                if(r.enabled && d2>farSquared)r.enabled=false;
                else if(!r.enabled && d2<nearSquared)r.enabled=true;
            }
        }
        void OnDisable() {
            for(int i=0;i<candidates.Count;i++)
                if(candidates[i]!=null)candidates[i].enabled=originalEnabled[i];
            ready=false;
        }
    }
}
