using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainex {
    // Camera-only visibility budget. Never disables GameObjects, controls, colliders,
    // movement meshes, or transparent windows. No Physics raycasts or runtime mesh copies.
    [DefaultExecutionOrder(11000)]
    public sealed class TrainexCabinVisibilityBudget : MonoBehaviour {
        struct Panel { public MeshRenderer renderer; public Bounds local; }
        struct Face { public Matrix4x4 inverse; public Vector3 eye, lo, hi; public int axis; public float plane; }
        readonly List<Panel> panels = new List<Panel>();
        readonly List<Face> faces = new List<Face>(24);
        readonly List<Renderer> hardware = new List<Renderer>();
        readonly List<Renderer> scenery = new List<Renderer>();
        readonly List<Renderer> hidden = new List<Renderer>();
        readonly Plane[] frustum = new Plane[6];
        Camera driver;

        // Populated only in the temporary build scene by the calibrated source
        // geometry validator. Re-check the live camera and candidate geometry.
        [HideInInspector] public MeshRenderer proofShell;
        [HideInInspector] public Transform proofCavity;
        [HideInInspector] public float proofSign;
        [HideInInspector] public Matrix4x4 proofShellMatrix;
        [HideInInspector] public MeshRenderer[] proofExterior;
        [HideInInspector] public Vector3[] proofMin, proofMax;
        byte[] proofGrid;
        readonly List<MeshRenderer> shadowOnly=new List<MeshRenderer>();
        readonly List<ShadowCastingMode> originalShadow=new List<ShadowCastingMode>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() {
#if UNITY_WEBGL || UNITY_EDITOR
            var cab = FindAnyObjectByType<TrainexCabinRuntime>();
            if (!cab || !cab.driverCamera || !cab.sourceModelRoot) return;
            if (cab.GetComponent<TrainexCabinVisibilityBudget>()) return;
            var budget = cab.gameObject.AddComponent<TrainexCabinVisibilityBudget>();
            budget.Configure(cab);
#endif
        }
        static bool IsHardware(string n) {
            n = n.ToLowerInvariant();
            if (n.Contains("glass") || n.Contains("window") || n.Contains("screen") || n.Contains("label") ||
                n.Contains("lamp") || n.Contains("lens") || n.Contains("indicator") || n.Contains("cap") || n.Contains("handle")) return false;
            return n.Contains("terminal") || n.Contains("connector") || n.Contains("retaining") ||
                   n.Contains("internal") || n.Contains("contact") || n.Contains("mounting") || n.Contains("rear_") || n.Contains("back_");
        }
        static bool Opaque(MeshRenderer r) {
            var mats = r.sharedMaterials;
            if (mats.Length != 1 || !mats[0]) return false;
            var m = mats[0];
            return m.renderQueue <= 2500 && !m.IsKeywordEnabled("_ALPHATEST_ON") &&
                (!m.HasProperty("_AlphaClip") || m.GetFloat("_AlphaClip") < .5f) &&
                (!m.HasProperty("_Surface") || m.GetFloat("_Surface") < .5f) &&
                (!m.HasProperty("_BaseColor") || m.GetColor("_BaseColor").a >= .99f);
        }
        // Archived GLB: all six central face rectangles of these meshes were
        // checked against opaque source triangles. Inset 12% on each edge.
        static bool VerifiedPanel(MeshFilter mf) {
            if (!mf || !mf.sharedMesh || mf.sharedMesh.subMeshCount != 1) return false;
            Vector3 expected; int vertices; uint indices;
            switch (mf.name) {
                case "DeskBody_Front": expected = new Vector3(.1229422f,1.5832635f,.0150344f); vertices=24; indices=36; break;
                case "Front_Display_Board": expected = new Vector3(.1400003f,.5000000f,2.3600003f); vertices=120; indices=564; break;
                case "Right_Table_Desk_Part_01.001":
                case "Left_Table_Desk_Part_02":
                case "Mid_Table_Desk_Part":
                case "Right_Table_Desk_Part_00":
                case "Right_Table_Desk_Part_01":
                case "Right_Table_Desk_Part_01.002":
                    expected = new Vector3(1.4f,.25f,.2f); vertices=120; indices=564; break;
                default: return false;
            }
            var mesh=mf.sharedMesh;
            return mesh.vertexCount == vertices && mesh.GetIndexCount(0) == indices &&
                (mesh.bounds.size-expected).sqrMagnitude < .00000025f;
        }
        static bool Environment(Transform t, Transform root) {
            for (; t && t != root; t=t.parent) {
                if (t.name.StartsWith("CUT_",StringComparison.OrdinalIgnoreCase)) return false;
                if (t.name.StartsWith("ENV_",StringComparison.Ordinal) || t.name=="Elevated_Railroad") return true;
            }
            return false;
        }
        void Configure(TrainexCabinRuntime cab) {
            driver=cab.driverCamera;
            var root=cab.sourceModelRoot;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (Environment(r.transform,root)) {
                    if (r.bounds.size.sqrMagnitude <= 16f && r.shadowCastingMode==ShadowCastingMode.Off) scenery.Add(r);
                    continue;
                }
                if (r.name.StartsWith("CUT_",StringComparison.OrdinalIgnoreCase)) continue;
                var mf=r.GetComponent<MeshFilter>();
                if (VerifiedPanel(mf) && Opaque(r)) panels.Add(new Panel {renderer=r,local=mf.sharedMesh.bounds});
                else if (IsHardware(r.name) && r.bounds.size.sqrMagnitude < .25f) hardware.Add(r);
            }
            // Also consider tiny decorative meshes in the active landscape.
            // Do not touch authored tree LOD groups or large terrain/rock tiles.
            var land=GameObject.Find("TRAINEX_Landscape3D");
            if(land)foreach(var r in land.GetComponentsInChildren<MeshRenderer>(false))
                if(r.enabled && r.bounds.size.sqrMagnitude<=16f && r.shadowCastingMode==ShadowCastingMode.Off &&
                   !r.GetComponentInParent<LODGroup>() && !scenery.Contains(r))scenery.Add(r);
            // Supersedes only the archived distance-only culler (which could
            // hide visible scenery at 115 m). Normal Unity frustum culling stays on.
            foreach (var old in FindObjectsByType<TrainexWebEnvironmentCuller>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)) {
                if (old.driverCamera==driver) old.enabled=false;
            }
            driver.useOcclusionCulling=true;
            Debug.Log($"TRAINEX visibility budget: {panels.Count} verified opaque panels; {hardware.Count} hardware candidates; {scenery.Count} tiny scenery candidates.");
        }
        void OnEnable() {
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }
        void OnDisable() {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            Restore();
        }
        void Restore() {
            foreach (var r in hidden) if (r) r.forceRenderingOff=false;
            hidden.Clear();
        }
        void Hide(Renderer r) {
            if (r.forceRenderingOff) return;
            r.forceRenderingOff=true; hidden.Add(r);
        }
        static int CornerBit(int corner,int axis) => (corner >> axis)&1;
        static Vector3 Corner(Bounds b,int i) => new Vector3(CornerBit(i,0)==0?b.min.x:b.max.x,CornerBit(i,1)==0?b.min.y:b.max.y,CornerBit(i,2)==0?b.min.z:b.max.z);
        void GatherFaces(Camera cam) {
            faces.Clear();
            foreach (var panel in panels) {
                var r=panel.renderer;
                if (!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                var t=r.transform; var inverse=t.worldToLocalMatrix; var eye=inverse.MultiplyPoint3x4(cam.transform.position);
                var b=panel.local; var lo=b.min; var hi=b.max;
                for(int axis=0;axis<3;axis++) {
                    bool lower=eye[axis]<lo[axis]-.0001f, upper=eye[axis]>hi[axis]+.0001f;
                    if(!lower&&!upper) continue;
                    int u=(axis+1)%3,v=(axis+2)%3;
                    var innerLo=lo+b.size*.12f; var innerHi=hi-b.size*.12f;
                    float plane=lower?lo[axis]:hi[axis];
                    // A face cut by the camera near plane must not occlude anything.
                    bool safe=true;
                    for(int i=0;i<4;i++) {
                        Vector3 p=Vector3.zero; p[axis]=plane; p[u]=(i&1)==0?innerLo[u]:innerHi[u]; p[v]=(i&2)==0?innerLo[v]:innerHi[v];
                        if(Vector3.Dot(t.TransformPoint(p)-cam.transform.position,cam.transform.forward)<=cam.nearClipPlane+.005f) {safe=false;break;}
                    }
                    if(safe) faces.Add(new Face{inverse=inverse,eye=eye,lo=innerLo,hi=innerHi,axis=axis,plane=plane});
                }
            }
        }
        static bool BehindFace(Face f,Vector3 world) {
            var p=f.inverse.MultiplyPoint3x4(world); var d=p-f.eye;
            if(Mathf.Abs(d[f.axis])<.000001f) return false;
            float t=(f.plane-f.eye[f.axis])/d[f.axis];
            if(t<=0f || t>=.999f) return false;
            int u=(f.axis+1)%3,v=(f.axis+2)%3;
            float a=f.eye[u]+t*d[u], b=f.eye[v]+t*d[v];
            return a>f.lo[u] && a<f.hi[u] && b>f.lo[v] && b<f.hi[v];
        }
        static bool FullyCovered(Face f,Bounds b) {
            if(!BehindFace(f,b.center)) return false;
            // Project every corner of the entire world AABB onto ONE convex
            // opaque rectangle. The rectangle's sight cone is convex; a
            // partially visible bound or a window gap can never qualify.
            for(int i=0;i<8;i++) if(!BehindFace(f,Corner(b,i))) return false;
            return true;
        }

        bool ProofCamera(Camera cam)
        {
            if(!proofShell || !proofCavity || !proofShell.enabled || proofShell.forceRenderingOff ||
               !proofShell.gameObject.activeInHierarchy || proofShell.shadowCastingMode==ShadowCastingMode.ShadowsOnly ||
               proofGrid==null || proofGrid.Length!=76*55*71 || proofExterior==null ||
               proofMin==null || proofMax==null || proofMin.Length!=proofExterior.Length || proofMax.Length!=proofExterior.Length ||
               cam.nearClipPlane>.061f || cam.fieldOfView>60f || cam.orthographic)return false;
            var matrix=proofCavity.worldToLocalMatrix*proofShell.transform.localToWorldMatrix;
            for(int i=0;i<16;i++)if(Mathf.Abs(matrix[i]-proofShellMatrix[i])>.00018f)return false;
            foreach(var m in proofShell.sharedMaterials)
            {
                if(!m || m.renderQueue>2500 || m.IsKeywordEnabled("_ALPHATEST_ON") ||
                   m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.IsKeywordEnabled("_ALPHABLEND_ON") ||
                   m.GetTag("RenderType",false,"").IndexOf("Transparent",StringComparison.OrdinalIgnoreCase)>=0 ||
                   (m.HasProperty("_Surface") && m.GetFloat("_Surface")>.01f) ||
                   (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip")>.01f) ||
                   (m.HasProperty("_BaseColor") && m.GetColor("_BaseColor").a<.99f) ||
                   (m.HasProperty("_Color") && m.GetColor("_Color").a<.99f) ||
                   (m.HasProperty("_Cull") && Mathf.RoundToInt(m.GetFloat("_Cull"))==(int)CullMode.Front) ||
                   (m.HasProperty("_CullMode") && Mathf.RoundToInt(m.GetFloat("_CullMode"))==(int)CullMode.Front))return false;
            }
            var eye=proofCavity.InverseTransformPoint(cam.transform.position);eye.x*=proofSign;
            var g=(eye-new Vector3(-9.08f,1.60f,-1.40f))/.04f;
            int x=Mathf.RoundToInt(g.x),y=Mathf.RoundToInt(g.y),z=Mathf.RoundToInt(g.z);
            return x>=0 && x<76 && y>=0 && y<55 && z>=0 && z<71 && proofGrid[(x*55+y)*71+z]!=0;
        }
        void CullVerifiedExterior(Camera cam)
        {
            if(!ProofCamera(cam))return;
            for(int i=0;i<proofExterior.Length;i++)
            {
                var r=proofExterior[i];
                if(!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy ||
                   r.shadowCastingMode==ShadowCastingMode.ShadowsOnly)continue;
                var mf=r.GetComponent<MeshFilter>();
                if(!mf || !mf.sharedMesh)continue;
                var matrix=proofCavity.worldToLocalMatrix*r.transform.localToWorldMatrix;
                bool covered=true;
                for(int j=0;j<8;j++)
                {
                    var v=matrix.MultiplyPoint3x4(Corner(mf.sharedMesh.bounds,j));v.x*=proofSign;
                    var lo=proofMin[i];var hi=proofMax[i];
                    if(!(v.x>=lo.x&&v.y>=lo.y&&v.z>=lo.z&&v.x<=hi.x&&v.y<=hi.y&&v.z<=hi.z)){covered=false;break;}
                }
                if(!covered)continue;
                // Native frustum handles off-screen color draws; keep their shadows.
                if(!GeometryUtility.TestPlanesAABB(frustum,r.bounds))continue;
                if(r.shadowCastingMode==ShadowCastingMode.Off)Hide(r);
                else {shadowOnly.Add(r);originalShadow.Add(r.shadowCastingMode);r.shadowCastingMode=ShadowCastingMode.ShadowsOnly;}
            }
        }

        void Begin(ScriptableRenderContext context,Camera cam) {
            if(cam!=driver || !driver || cam.orthographic) return;
            Restore();
            GeometryUtility.CalculateFrustumPlanes(cam,frustum);
            GatherFaces(cam);
            CullVerifiedExterior(cam);
            if(faces.Count>0) foreach(var r in hardware) {
                if(!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                var b=r.bounds;
                if(!GeometryUtility.TestPlanesAABB(frustum,b)) continue; // native culling already handles this
                foreach(var face in faces) if(FullyCovered(face,b)) {Hide(r);break;}
            }
            float focal=cam.pixelHeight/(2f*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f));
            foreach(var r in scenery) {
                if(!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                var b=r.bounds;
                float d=Vector3.Dot(b.center-cam.transform.position,cam.transform.forward)-b.extents.magnitude;
                // Only subpixel decorative meshes. Whole railway/terrain/grove meshes never qualify.
                if(d>120f && (2f*b.extents.magnitude*focal/d)<.65f) Hide(r);
            }
        }
        void End(ScriptableRenderContext context,Camera cam) { if(cam==driver) Restore(); }
    }
}
