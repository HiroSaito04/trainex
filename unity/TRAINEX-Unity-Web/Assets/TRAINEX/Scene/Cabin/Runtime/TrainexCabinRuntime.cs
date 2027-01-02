using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainex {
    /// <summary>
    /// VISUAL-ONLY driver. Never reparents, deletes, remeshes, modifies imported prefab
    /// assets, or moves the railway. All train movement is additive from captured
    /// original local poses; the physics authority remains the website.
    /// </summary>
    public class TrainexCabinRuntime : MonoBehaviour {
        public Transform sourceModelRoot;
        public Transform masterReference;
        public Transform[] masterParts;
        public Camera driverCamera;
        public TrainexBridge bridge;
        public TrainexTmsDisplay screen1;
        public TrainexTmsDisplay screen2;
        [Tooltip("Direction of travel in Unity world coordinates. Scene geometry is unchanged on import.")]
        public Vector3 trainDirection = Vector3.left;
        [Tooltip("Master-handle rotation axis in world coordinates.")]
        public Vector3 masterRotationAxis = Vector3.forward;
        public float degreesPerNotch = 5.5f;
        public float visualSmoothing = 10f;
        public float movementScale = 1f;

        struct Pose {
            public Transform node;
            public Vector3 originalLocalPosition;
            public Quaternion originalLocalRotation;
        }
        readonly List<Pose> movingRoots = new List<Pose>();
        readonly List<Pose> masterPoses = new List<Pose>();
        Transform masterReferenceParent;
        Vector3 masterReferenceOriginalLocalPosition;
        Vector3 masterLocalAxis = Vector3.right;
        float lastAppliedMasterAngle = float.NaN;
        bool initialized;
        float currentTravel;
        float targetTravel;
        float currentMasterAngle;
        float targetMasterAngle;

        // Track 1 path is extracted from the existing two rail-head meshes.
        [Serializable] sealed class TrackRouteData { public Vector3[] points; }
        Vector3[] trackPoints;
        float[] trackDistances;
        float trackLength;
        float routeStart;
        float routeSign = 1f;
        float halfBogieSpan = 4.75f;
        Vector3 initialTrackPivot;
        Quaternion initialTrackHeading = Quaternion.identity;
        Vector3 previousTrackPivot;
        Quaternion previousTrackRotation = Quaternion.identity;
        Quaternion trackRotation = Quaternion.identity;
        bool trackReady;
        // World-space forward follows the cab, including the Track 1 curves.
        public Vector3 CabinForward => trackRotation * (trainDirection.sqrMagnitude>.01f ? trainDirection.normalized : Vector3.right);
        float lastAppliedTravel = float.NaN;


        static bool IsStaticEnvironment(string name) {
            return name == "Elevated_Railroad" || name == "Ground" ||
                   name.StartsWith("ENV_", StringComparison.Ordinal);
        }

        void Awake() { Initialize(); }
        void Initialize() {
            if (initialized || sourceModelRoot == null) return;
            initialized = true;
            ConfigureCabinControls();
            // NOTE: this transform is the COMMON PARENT of the original GLB scene
            // roots (Cab_Shell_A, Cab_Shell_B, Elevated_Railroad, Ground, etc.).
            foreach (Transform child in sourceModelRoot) {
                if (!IsStaticEnvironment(child.name)) {
                    movingRoots.Add(new Pose {
                        node = child,
                        originalLocalPosition = child.localPosition,
                        originalLocalRotation = child.localRotation
                    });
                }
            }
            // TRAINEX_SIM_MOVING_DETAILS_V1: compatibility for already-saved panel roots
            // created as stage siblings by older editor tools. Do not reparent or double-move.
            RegisterLegacyCabinDetails();
            // TRAINEX rigid master joint: the imported cylinder axis is local X.
            // All nine authored moving parts are siblings under Master_Control_Handle.
            // Rotate in that common coordinate system, NOT separate world poses under
            // a non-uniformly scaled parent. Rediscover siblings in old saved scenes.
            if (masterReference != null && masterReference.parent != null &&
                masterReference.parent.name == "Master_Control_Handle" &&
                masterReference.name == "02_Moving_Master_Handle__Lower_Pivot_Housing") {
                masterReferenceParent = masterReference.parent;
                masterReferenceOriginalLocalPosition = masterReference.localPosition;
                masterLocalAxis = (masterReference.localRotation * Vector3.right).normalized;
                Transform neck = masterReferenceParent.Find("02_Moving_Master_Handle__Tapered_Grip_Neck");
                if (neck != null) {
                    Vector3 radial = neck.localPosition - masterReferenceOriginalLocalPosition;
                    Vector3 tangent = masterReferenceParent.TransformVector(Vector3.Cross(masterLocalAxis, radial));
                    Vector3 forward = trainDirection.sqrMagnitude > .01f ? trainDirection.normalized : Vector3.right;
                    if (Vector3.Dot(tangent, forward) < 0f) masterLocalAxis = -masterLocalAxis;
                    foreach (Transform part in masterReferenceParent) {
                        if (!part.name.StartsWith("02_Moving_Master_Handle__", StringComparison.Ordinal)) continue;
                        masterPoses.Add(new Pose {
                            node = part, originalLocalPosition = part.localPosition,
                            originalLocalRotation = part.localRotation
                        });
                    }
                    Debug.Log("TRAINEX: rigid local master joint bound to " + masterPoses.Count + " moving meshes.");
                } else Debug.LogWarning("TRAINEX: master neck missing; visual movement disabled to avoid separation.");
            } else Debug.LogWarning("TRAINEX: master reference hierarchy unverified; visual movement disabled.");
            InitializeTrackRoute();
        }


        void RegisterLegacyCabinDetails() {
            var names = new HashSet<string>(StringComparer.Ordinal) {
                "TRAINEX_CabinPanelCompleteFix_V3", "TRAINEX_CabinPanelCompleteFix",
                "TRAINEX_AudioPanelUpgrade", "TRAINEX_AudioPanelUpgrade_V2",
                "TRAINEX_CabinNoticeSign", "TRAINEX_CabinDesignPatch_RecessFix"
            };
            int attached = 0, alreadyCovered = 0;
            foreach (var sceneRoot in gameObject.scene.GetRootGameObjects()) {
                foreach (var node in sceneRoot.GetComponentsInChildren<Transform>(true)) {
                    if (!names.Contains(node.name) || node == sourceModelRoot || sourceModelRoot.IsChildOf(node)) continue;
                    bool covered = movingRoots.Exists(p => p.node != null && (node == p.node || node.IsChildOf(p.node)));
                    if (covered) { alreadyCovered++; continue; }
                    // A root-level legacy sign has no parent; MoveAlongTrack handles that below.
                    movingRoots.Add(new Pose { node = node, originalLocalPosition = node.localPosition, originalLocalRotation = node.localRotation });
                    attached++;
                }
            }
            Debug.Log("TRAINEX cabin motion: " + movingRoots.Count + " moving roots, " + attached + " legacy design roots registered, " + alreadyCovered + " already covered.");
        }

        Material doorLamp;
        bool lampKnown, lampOn;
        void ConfigureCabinControls() {
            ConfigureEmergency("Emergency_Brake_Button","18_Red_Mushroom_Cap_Diameter_40mm");
            ConfigureEmergency("EMERGENCY_Brake_SButton","E_STOP_Red_Mushroom_Button_Actuator");
            foreach(var t in sourceModelRoot.GetComponentsInChildren<Transform>(true)) {
                if(!t.name.StartsWith("Vigilance_Button",StringComparison.Ordinal)) continue;
                foreach(var r in t.GetComponentsInChildren<Renderer>(true)) {
                    var materials = r.materials;
                    bool greenCap = r.name.StartsWith("03_GREEN_LENS") ||
                        r.name.StartsWith("04_GREEN_") || r.name.StartsWith("05_GREEN_LENS") ||
                        r.name.StartsWith("06_GREEN_LENS");
                    var lit = greenCap ? Shader.Find("Universal Render Pipeline/Lit") : null;
                    for (int i = 0; i < materials.Length; i++) {
                        var m = materials[i];
                        if (m == null) continue;
                        if (lit != null) {
                            // Fresh opaque material: no inherited black texture or emission map.
                            m = new Material(lit);
                            m.SetColor("_BaseColor", new Color(.12f, .52f, .19f, 1f));
                            m.SetFloat("_Metallic", 0f);
                            m.SetFloat("_Smoothness", .28f);
                            materials[i] = m;
                        }
                        if (m.HasProperty("_EmissiveFactor")) m.SetColor("_EmissiveFactor", Color.black);
                        if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", Color.black);
                        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                        m.DisableKeyword("_EMISSION");
                    }
                    r.materials = materials;
                }
            }
            var group=FindModelNode("All_Doors_Closed_Indicator");
            if(group==null)return;
            Transform pane=null, rim=null;
            foreach(var t in group.GetComponentsInChildren<Transform>(true)) {
                if(t.name.IndexOf("muted unlit system status pane",StringComparison.OrdinalIgnoreCase)>=0) pane=t;
                if(t.name.StartsWith("Display | glass edge seal",StringComparison.Ordinal)) rim=t;
            }
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(shader==null)return;
            doorLamp=new Material(shader);
            if(pane!=null && pane.TryGetComponent<Renderer>(out var renderer)) renderer.material=doorLamp;
            else if(rim!=null && rim.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh!=null) {
                // Export omits the actual display pane. Fill only the inset of the measured rim.
                var b=mf.sharedMesh.bounds;
                var obj=new GameObject("TRAINEX_DoorStatusPane");
                obj.transform.SetParent(rim,false);
                float x=b.extents.x*.84f,y=b.extents.y*.78f;
                // Choose the exposed side in the imported coordinate system.
                float side=driverCamera!=null && rim.InverseTransformPoint(driverCamera.transform.position).z<b.center.z ? -1f:1f;
                float z=(side>0?b.max.z:b.min.z)+side*.002f;
                var mesh=new Mesh();
                mesh.vertices=new[]{new Vector3(b.center.x-x,b.center.y-y,z),new Vector3(b.center.x+x,b.center.y-y,z),new Vector3(b.center.x+x,b.center.y+y,z),new Vector3(b.center.x-x,b.center.y+y,z)};
                mesh.triangles=new[]{0,1,2,0,2,3,2,1,0,3,2,0};
                mesh.RecalculateBounds();
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial=doorLamp;
            } else { Destroy(doorLamp);doorLamp=null; }
            if(doorLamp!=null) doorLamp.SetColor("_BaseColor",new Color(.025f,.035f,.03f));
        }
        void ConfigureEmergency(string groupName,string capName) {
            var group=FindModelNode(groupName);var cap=FindModelNode(capName);
            if(group==null || cap==null || !cap.IsChildOf(group))return;
            var handler=group.GetComponent<TrainexClickableControl>();
            if(handler==null)handler=group.gameObject.AddComponent<TrainexClickableControl>();
            handler.bridge=bridge!=null?bridge:GetComponent<TrainexBridge>();
            if(handler.bridge==null) handler.bridge=UnityEngine.Object.FindFirstObjectByType<TrainexBridge>();
            handler.commandType="EMERGENCY_BRAKE_ACTIVATE";handler.commandValue="";handler.holdCommand=false;handler.movingCap=cap;
            if(group.GetComponent<BoxCollider>()==null)group.gameObject.AddComponent<BoxCollider>();
        }
        void UpdateDoorLamp(TrainexState state) {
            if(doorLamp==null)return;
            bool on=state.leftDoorState=="CLOSED" && state.rightDoorState=="CLOSED" && state.allDoorsClosed;
            if(lampKnown && on==lampOn)return;
            lampKnown=true;lampOn=on;
            doorLamp.SetColor("_BaseColor",on?new Color(.04f,.85f,.16f):new Color(.025f,.035f,.03f));
        }

        Transform FindModelNode(string nodeName) {
            foreach (Transform t in sourceModelRoot.GetComponentsInChildren<Transform>(true))
                if (t.name == nodeName) return t;
            return null;
        }

        void InitializeTrackRoute() {
            Transform railroad = FindModelNode("Elevated_Railroad");
            Transform bogie1 = FindModelNode("Bogie_1");
            Transform bogie2 = FindModelNode("Bogie_2");
            TextAsset asset = Resources.Load<TextAsset>("TrainexTrack1Route");
            if (railroad == null || bogie1 == null || bogie2 == null || asset == null) {
                Debug.LogError("TRAINEX: Track 1 route, railroad or bogies missing. Visual travel disabled.");
                return;
            }
            foreach (Pose p in movingRoots) {
                if (railroad == p.node || railroad.IsChildOf(p.node)) {
                    Debug.LogError("TRAINEX: Railroad belongs to moving train roots. Visual travel disabled.");
                    return;
                }
            }
            TrackRouteData data;
            try { data = JsonUtility.FromJson<TrackRouteData>(asset.text); }
            catch (Exception e) { Debug.LogError("TRAINEX: Invalid Track 1 route: " + e.Message); return; }
            if (data == null || data.points == null || data.points.Length < 4) {
                Debug.LogError("TRAINEX: Invalid Track 1 route points.");
                return;
            }
            int n = data.points.Length;
            trackPoints = new Vector3[n];
            trackDistances = new float[n+1];
            for (int i = 0; i < n; i++) trackPoints[i] = railroad.TransformPoint(data.points[i]);
            for (int i = 0; i < n; i++) {
                float d = Vector3.Distance(trackPoints[i], trackPoints[(i+1)%n]);
                if (d < .0001f || float.IsNaN(d) || float.IsInfinity(d)) {
                    Debug.LogError("TRAINEX: Invalid Track 1 segment."); return;
                }
                trackDistances[i+1] = trackDistances[i] + d;
            }
            trackLength = trackDistances[n];
            Vector3 trainCenter = (bogie1.position + bogie2.position) * .5f;
            halfBogieSpan = Vector3.Distance(bogie1.position,bogie2.position) * .5f;
            if (halfBogieSpan < .1f || halfBogieSpan > trackLength * .1f) {
                Debug.LogError("TRAINEX: Invalid bogie span."); return;
            }

            // Project the original train centre onto the nearest segment, not
            // an arbitrary starting waypoint. Preserve the original offset.
            float best = float.PositiveInfinity;
            for (int i = 0; i < n; i++) {
                Vector3 a = trackPoints[i], v = trackPoints[(i+1)%n] - a;
                float t = Mathf.Clamp01(Vector3.Dot(trainCenter-a,v)/v.sqrMagnitude);
                float error = (trainCenter - (a+v*t)).sqrMagnitude;
                if (error < best) {
                    best = error;
                    routeStart = Mathf.Lerp(trackDistances[i],trackDistances[i+1],t);
                }
            }
            // The two rails have a 1.435 m gauge; the train should already
            // be on Track 1. A large offset indicates a mismatched export.
            if (best > 9f) {
                Debug.LogError("TRAINEX: Original train is not on the extracted Track 1 route. Visual travel disabled.");
                return;
            }
            Vector3 preferred = trainDirection.sqrMagnitude > .01f ? trainDirection.normalized : Vector3.left;
            Vector3 increasing = SampleTrack(routeStart+halfBogieSpan)-SampleTrack(routeStart-halfBogieSpan);
            routeSign = Vector3.Dot(increasing,preferred) >= 0f ? 1f : -1f;
            SampleTrainPose(0f,out initialTrackPivot,out initialTrackHeading);
            previousTrackPivot = initialTrackPivot;
            trackReady = true;
            Debug.Log("TRAINEX: Track 1 route ready. " + n + " sections, " +
                      trackLength.ToString("F1") + " m loop; bogie span " +
                      (2f*halfBogieSpan).ToString("F2") + " m.");
        }

        Vector3 SampleTrack(float station) {
            float d = Mathf.Repeat(station,trackLength);
            int lo=0, hi=trackPoints.Length;
            while (hi-lo>1) {
                int mid=(lo+hi)/2;
                if (trackDistances[mid]<=d) lo=mid;
                else hi=mid;
            }
            float t=(d-trackDistances[lo])/(trackDistances[lo+1]-trackDistances[lo]);
            return Vector3.Lerp(trackPoints[lo],trackPoints[(lo+1)%trackPoints.Length],t);
        }

        void SampleTrainPose(float travel,out Vector3 pivot,out Quaternion heading) {
            float station=routeStart + routeSign * Mathf.Repeat(travel,trackLength);
            // A rigid car uses the chord between its two bogie positions.
            // This also smooths heading transitions at the exported rail joints.
            Vector3 front=SampleTrack(station+routeSign*halfBogieSpan);
            Vector3 rear=SampleTrack(station-routeSign*halfBogieSpan);
            pivot=(front+rear)*.5f;
            Vector3 forward=front-rear;
            forward.y=0f; // Follow horizontal curves without inventing banking.
            heading=forward.sqrMagnitude>.0001f ? Quaternion.LookRotation(forward,Vector3.up) : Quaternion.identity;
        }

        void MoveAlongTrack() {
            if (!trackReady || currentTravel == lastAppliedTravel) return;
            lastAppliedTravel = currentTravel;
            SampleTrainPose(currentTravel,out Vector3 pivot,out Quaternion heading);
            trackRotation=heading*Quaternion.Inverse(initialTrackHeading);
            bool cameraAlreadyMoved=false;
            foreach (Pose p in movingRoots) {
                if (p.node == null) continue;
                Vector3 baseWorldPosition=p.node.parent!=null?p.node.parent.TransformPoint(p.originalLocalPosition):p.originalLocalPosition;
                Quaternion baseWorldRotation=p.node.parent!=null?p.node.parent.rotation*p.originalLocalRotation:p.originalLocalRotation;
                if (driverCamera != null &&
                    (driverCamera.transform==p.node || driverCamera.transform.IsChildOf(p.node)))
                    cameraAlreadyMoved=true;
                p.node.SetPositionAndRotation(
                    pivot+trackRotation*(baseWorldPosition-initialTrackPivot),
                    trackRotation*baseWorldRotation);
            }
            // Apply only this frame's rigid transform to free-camera and home
            // poses, preserving desktop/touch input relative to the cabin.
            if (driverCamera != null) {
                Quaternion delta=trackRotation*Quaternion.Inverse(previousTrackRotation);
                var fly=driverCamera.GetComponent<TrainexFlyCamera>();
                if (fly != null)
                    fly.FollowTrackPose(previousTrackPivot,pivot,delta,cameraAlreadyMoved);
                else if (!cameraAlreadyMoved) {
                    Transform cam=driverCamera.transform;
                    cam.SetPositionAndRotation(pivot+delta*(cam.position-previousTrackPivot),delta*cam.rotation);
                }
            }
            previousTrackPivot=pivot;
            previousTrackRotation=trackRotation;
        }

        static int Notch(string s) {
            if (string.IsNullOrEmpty(s) || s == "N") return 0;
            if (s == "EB") return -8;
            if (s.Length > 1 && int.TryParse(s.Substring(1), out int number)) {
                if (s[0] == 'P') return Mathf.Clamp(number, 1, 4);
                if (s[0] == 'B') return -Mathf.Clamp(number, 1, 7);
            }
            return 0;
        }
        public void ApplyState(TrainexState state) {
            Initialize();
            if (state == null) return;
            UpdateDoorLamp(state);
            if (!float.IsNaN(state.distanceMeters) && !float.IsInfinity(state.distanceMeters))
                targetTravel = Mathf.Max(0f,state.distanceMeters)*Mathf.Max(0f,movementScale);
            targetMasterAngle = Notch(state.masterHandle) * degreesPerNotch;
            if (screen1 != null) screen1.DrawState(state);
            if (screen2 != null) screen2.DrawState(state);
        }
        void LateUpdate() {
            if (!initialized) Initialize();
            if (!initialized) return;
            float smooth = 1f - Mathf.Exp(-Mathf.Max(.1f, visualSmoothing) * Time.deltaTime);
            // Reset jumps directly to the authored start rather than moving backward around the route.
            if (targetTravel < .001f && currentTravel > .001f) currentTravel=0f;
            else currentTravel=Mathf.Lerp(currentTravel,targetTravel,smooth);
            if (Mathf.Abs(currentTravel-targetTravel)<.0001f) currentTravel=targetTravel;
            MoveAlongTrack();

            // Faster master feedback, independent of train travel smoothing.
            currentMasterAngle = Mathf.Lerp(currentMasterAngle, targetMasterAngle, 1f - Mathf.Exp(-22f * Time.deltaTime));
            if (masterReferenceParent == null || masterPoses.Count == 0) return;
            if (Mathf.Abs(currentMasterAngle-targetMasterAngle)<.001f) currentMasterAngle=targetMasterAngle;
            if (currentMasterAngle == lastAppliedMasterAngle) return;
            lastAppliedMasterAngle = currentMasterAngle;
            Quaternion turn = Quaternion.AngleAxis(currentMasterAngle, masterLocalAxis);
            // One rigid transform in the shared parent space. The cab parent carries
            // the assembly along the track, so no world-space correction is needed.
            foreach (Pose p in masterPoses) {
                if (p.node == null || p.node.parent != masterReferenceParent) continue;
                p.node.localPosition = masterReferenceOriginalLocalPosition +
                    turn * (p.originalLocalPosition-masterReferenceOriginalLocalPosition);
                p.node.localRotation = turn * p.originalLocalRotation;
            }
        }
    }
}
