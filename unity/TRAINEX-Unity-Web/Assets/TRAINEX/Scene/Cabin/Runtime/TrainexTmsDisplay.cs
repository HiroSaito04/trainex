using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainex {
    /// <summary>
    /// Displays original TMS art without requiring UVs on the imported GLB meshes.
    /// Live values occupy only tiny editable patches; the full image is never
    /// copied/uploaded on every simulation tick. Does not edit the GLB or original screen.
    /// </summary>
    public sealed class TrainexTmsDisplay : MonoBehaviour {
        public MeshFilter originalScreenMesh;
        public Texture2D originalArt;
        // Serialized URP material keeps the required shader in Unity Web builds.
        public Material unlitTemplate;
        public Camera driverCamera;
        public bool firstScreen;
        public bool createOverlay = true;

        struct ScreenPlane {
            public Bounds bounds;
            public int thin, horizontal, vertical;
            public float front;
            public bool mirrorU, mirrorV;
        }

        // The supplied SVG is flattened; these normalized design regions are
        // registered to its 19066 x 11293 viewport, not the old 1200 x 860 art.
        const float W=1200f, H=711f;
        const string Glyphs="0123456789:+-./ kmh";
        const float AW=2048f, AH=1024f;
        public bool topRowIsLeft=true;
        ScreenPlane plane;
        bool initialized;
        float widthFit=1f, heightFit=1f;
        Mesh liveMesh;
        Material artMaterial, liveMaterial;
        Texture2D atlas;
        GameObject artObject, liveObject;
        Mesh artMesh;
        readonly List<Vector3> vertices=new List<Vector3>(640);
        readonly List<Vector2> uvs=new List<Vector2>(640);
        readonly List<int> indices=new List<int>(960);
        string lastSignature="";
        TrainexState currentState;
        float nextRefresh;
        static readonly float[] TopX={138,243,355,466,575,681,793,905};
        static readonly float[] BottomX={137,244,352,464,574,680,790,903};

        void Awake(){Initialize();}
        public void Initialize(){
            if(initialized || !createOverlay)return;
            if(!originalScreenMesh || !originalScreenMesh.sharedMesh || !originalArt || !unlitTemplate){
                Debug.LogWarning("TRAINEX TMS: missing mesh, art or unlit template on "+name);return;
            }
            atlas=Resources.Load<Texture2D>("TrainexTmsAtlas");
            if(!atlas){Debug.LogError("TRAINEX TMS atlas is missing");return;}
            var b=originalScreenMesh.sharedMesh.bounds;
            float[] size={b.size.x,b.size.y,b.size.z};
            int thin=size[0]<=size[1]&&size[0]<=size[2]?0:size[1]<=size[2]?1:2;
            int horizontal=thin==0?2:0, vertical=thin==1?2:1;
            var tr=originalScreenMesh.transform;
            Vector3 localCamera=tr.InverseTransformPoint(driverCamera?driverCamera.transform.position:tr.position+tr.forward);
            bool positive=Component(localCamera,thin)>=Component(b.center,thin);
            float face=Component(positive?b.max:b.min,thin)+(positive?.0008f:-.0008f);
            plane=new ScreenPlane{bounds=b,thin=thin,horizontal=horizontal,vertical=vertical,front=face,
                mirrorU=driverCamera&&Vector3.Dot(tr.TransformVector(Axis(horizontal)),driverCamera.transform.right)<0,
                mirrorV=driverCamera&&Vector3.Dot(tr.TransformVector(Axis(vertical)),driverCamera.transform.up)<0};
            float actualWidth=tr.TransformVector(Axis(horizontal)*size[horizontal]).magnitude;
            float actualHeight=tr.TransformVector(Axis(vertical)*size[vertical]).magnitude;
            if(actualWidth>0&&actualHeight>0){
                float actual=actualWidth/actualHeight, authored=(float)originalArt.width/originalArt.height;
                widthFit=Mathf.Min(1f,authored/actual);
                heightFit=Mathf.Min(1f,actual/authored);
            }
            // Put the original plate behind an unlit surface; fit the art without stretching it.
            artMesh=new Mesh{name="TRAINEX_TMS_ArtMesh"};
            artMesh.vertices=new[]{Point(0,0,0),Point(W,0,0),Point(W,H,0),Point(0,H,0)};
            artMesh.uv=new[]{new Vector2(0,1),new Vector2(1,1),new Vector2(1,0),new Vector2(0,0)};
            artMesh.triangles=new[]{0,1,2,0,2,3};
            artMesh.RecalculateBounds();
            artMaterial=MakeMaterial(originalArt);
            artObject=AddSurface("TRAINEX_TMS_Art",artMesh,artMaterial);
            liveMesh=new Mesh{name="TRAINEX_TMS_LiveMesh"};liveMesh.MarkDynamic();
            liveMaterial=MakeMaterial(atlas);
            liveObject=AddSurface("TRAINEX_TMS_Live",liveMesh,liveMaterial);
            initialized=true;
            DrawState(currentState??new TrainexState());
        }
        static Vector3 Axis(int n)=>n==0?Vector3.right:n==1?Vector3.up:Vector3.forward;
        static float Component(Vector3 v,int n)=>n==0?v.x:n==1?v.y:v.z;
        static void SetComponent(ref Vector3 v,int n,float value){if(n==0)v.x=value;else if(n==1)v.y=value;else v.z=value;}
        Vector3 Point(float x,float y,float offset){
            var b=plane.bounds;var p=b.center;
            float u=.5f+(x/W-.5f)*widthFit,v=.5f+(.5f-y/H)*heightFit;
            SetComponent(ref p,plane.horizontal,Mathf.Lerp(Component(b.min,plane.horizontal),Component(b.max,plane.horizontal),plane.mirrorU?1-u:u));
            SetComponent(ref p,plane.vertical,Mathf.Lerp(Component(b.min,plane.vertical),Component(b.max,plane.vertical),plane.mirrorV?1-v:v));
            SetComponent(ref p,plane.thin,plane.front+(plane.front>=Component(b.center,plane.thin)?offset:-offset));
            return p;
        }
        Material MakeMaterial(Texture2D tex){
            var m=new Material(unlitTemplate);
            m.name="TRAINEX_TMS_Runtime_"+tex.name;
            m.mainTexture=tex;
            if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",tex);
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",Color.white);
            if(m.HasProperty("_Cull"))m.SetFloat("_Cull",0);
            if(m.HasProperty("_Surface"))m.SetFloat("_Surface",0);
            if(m.HasProperty("_ZWrite"))m.SetFloat("_ZWrite",1);
            m.SetShaderPassEnabled("ShadowCaster",false);
            return m;
        }
        GameObject AddSurface(string label,Mesh mesh,Material mat){
            var surface=new GameObject(label);
            surface.transform.SetParent(originalScreenMesh.transform,false);
            surface.AddComponent<MeshFilter>().sharedMesh=mesh;
            var rend=surface.AddComponent<MeshRenderer>();
            rend.sharedMaterial=mat;rend.shadowCastingMode=ShadowCastingMode.Off;rend.receiveShadows=false;
            return surface;
        }
        Vector2 UV(float x,float y)=>new Vector2(x/AW,1-y/AH);
        void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Vector2 ua,Vector2 ub,Vector2 uc,Vector2 ud){
            int i=vertices.Count;
            vertices.Add(Point(a.x,a.y,.0006f));vertices.Add(Point(b.x,b.y,.0006f));
            vertices.Add(Point(c.x,c.y,.0006f));vertices.Add(Point(d.x,d.y,.0006f));
            uvs.Add(ua);uvs.Add(ub);uvs.Add(uc);uvs.Add(ud);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        void Tile(float x,float y,float w,float h,float ax,float ay,float aw,float ah){
            Quad(new Vector2(x,y),new Vector2(x+w,y),new Vector2(x+w,y+h),new Vector2(x,y+h),
                UV(ax,ay),UV(ax+aw,ay),UV(ax+aw,ay+ah),UV(ax,ay+ah));
        }
        void Text(string value,float centerX,float centerY,float h,float maxWidth){
            if(string.IsNullOrEmpty(value))return;
            float w=Mathf.Min(h*.64f,maxWidth/value.Length);
            // preserve aspect ratio of glyphs even when a three-digit speed needs more width
            h=w/.64f;
            float x=centerX-w*value.Length/2;
            foreach(char ch in value){
                int k=Glyphs.IndexOf(ch);
                if(k>=0)Tile(x,centerY-h/2,w,h,(k%16)*128+20,(k/16)*160+23,88,120);
                x+=w;
            }
        }
        void Badge(int index,float x,float y,float w,float h){
            Tile(x,y,w,h,(index%4)*480+1,352+(index/4)*120+1,478,118);
        }
        void Gauge(float speed){
            float f=Mathf.Clamp01(speed/120f);if(f<=0)return;
            // Retain the standby gray arc in the original art. Draw only the occupied portion.
            int steps=Mathf.CeilToInt(f*120);
            for(int i=0;i<steps;i++){
                float p0=i/120f,p1=Mathf.Min((i+1)/120f,f);
                float t0=(135f+270f*p0)*Mathf.Deg2Rad,t1=(135f+270f*p1)*Mathf.Deg2Rad;
                Vector2 A(float t,float rx,float ry)=>new Vector2(361.5f+rx*Mathf.Cos(t),374.5f+ry*Mathf.Sin(t));
                Vector2 c0 = UV(16 + 1280 * p0, 640); Vector2 c1 = UV(16 + 1280 * p1, 640);
                Quad(A(t0,269,230),A(t1,269,230),A(t1,241,206),A(t0,241,206),c0,c1,c1,c0);
            }
        }
        void Doors(string state,float[] xs,float y){
            bool open=string.Equals(state,"OPEN",StringComparison.OrdinalIgnoreCase);
            bool fault=string.Equals(state,"FAULT",StringComparison.OrdinalIgnoreCase);
            if(!open&&!fault)return;
            float ax=fault?1448:1372;
            foreach(float x in xs){
                // Four panes per original door symbol; leave all white borders intact.
                for(int j=0;j<4;j++)Tile(x+3+j*18.7f,y+3,15.1f,53,ax,647,1,1);
            }
        }
        static int Mode(TrainexState s){
            if(s.emergencyBrake||s.masterHandle=="EB")return 3;
            if(s.speed>.05f)return 2;
            // READY means stopped, session running and doors secured. Honor an explicit authorization flag when present; this is a display mode, not a signal clearance.
            if(s.sessionStatus=="RUNNING"&&s.allDoorsClosed&&(!s.hasDepartureAuthorization||s.departureAuthorized))return 1;
            return 0;
        }
        void Update(){if(currentState!=null&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.125f;RenderState(currentState);}}
        public void DrawState(TrainexState state){
            if(state==null)return;
            currentState=state;
            Initialize();if(initialized)RenderState(state);
        }
        void RenderState(TrainexState s){
            DateTime now=DateTime.Now;
            // Browser supplies user-local date and clock; editor fallback is local system time.
            string clock=string.IsNullOrEmpty(s.clock)?now.ToString("HH:mm:ss"):s.clock;
            string date=string.IsNullOrEmpty(s.date)?now.ToString("MM/dd/yyyy"):s.date;
            int speed=Mathf.Clamp(Mathf.RoundToInt(s.speed),0,999);
            float acc=Mathf.Abs(s.accelerationDemandMps2)<.0005f?0:s.accelerationDemandMps2;
            float actual=Mathf.Abs(s.accelerationMps2)<.0005f?0:s.accelerationMps2;
            if(float.IsNaN(actual)||float.IsInfinity(actual))actual=0;
            string actualAcceleration=actual.ToString("+0.000;-0.000;+0.000",System.Globalization.CultureInfo.InvariantCulture);
            if(float.IsNaN(acc)||float.IsInfinity(acc))acc=0;
            string acceleration=(acc<0f?"-":"+")+Mathf.Abs(acc).ToString("0.000",System.Globalization.CultureInfo.InvariantCulture);
            int mode=Mode(s);
            string signature=firstScreen?date+"/"+clock+"/"+speed+"/"+Mathf.RoundToInt(s.speed*2)+"/"+mode+"/"+acceleration+"/"+actualAcceleration:
                date+"/"+clock+"/"+speed+"/"+s.emergencyBrake+"/"+s.emergencyBrakeReleasing+"/"+s.leftDoorState+"/"+s.rightDoorState+"/"+topRowIsLeft;
            if(lastSignature==signature)return;
            lastSignature=signature;
            vertices.Clear();uvs.Clear();indices.Clear();
            Text(date,848,firstScreen?66:76,42,205);
            Text(clock,1045,firstScreen?66:76,42,158);
            if(firstScreen){
                Gauge(Mathf.Max(0,s.speed));
                Text(speed.ToString("00"),361,374,126,240);
                Badge(mode,934,205,188,47);
                Text(acceleration,865,395,60,205);
                Text(actualAcceleration,965,451,28,126);
            }else{
                Text(speed.ToString("00")+" km/h",367,520,46,234);
                Badge(s.emergencyBrake?6:5,960,473,119,42);
                // ON indicates completed release; keep OFF while EB is latched.
                Badge(!s.emergencyBrake&&!s.emergencyBrakeReleasing?4:5,960,519,119,42);
                Doors(topRowIsLeft?s.leftDoorState:s.rightDoorState,TopX,160);
                Doors(topRowIsLeft?s.rightDoorState:s.leftDoorState,BottomX,375);
            }
            liveMesh.Clear();liveMesh.SetVertices(vertices);liveMesh.SetUVs(0,uvs);liveMesh.SetTriangles(indices,0);liveMesh.RecalculateBounds();
        }
        void OnDestroy(){
            if(artObject)Destroy(artObject);if(liveObject)Destroy(liveObject);
            if(artMesh)Destroy(artMesh);if(liveMesh)Destroy(liveMesh);
            if(artMaterial)Destroy(artMaterial);if(liveMaterial)Destroy(liveMaterial);
        }
    }
}
