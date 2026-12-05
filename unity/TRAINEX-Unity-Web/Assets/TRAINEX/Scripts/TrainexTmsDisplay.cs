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
        sealed class Patch {
            public Texture2D texture;
            public Color32[] pixels;
            public int width, height;
            public string previous = "";
        }
        readonly List<Patch> patches = new List<Patch>();
        readonly List<UnityEngine.Object> disposables = new List<UnityEngine.Object>();
        ScreenPlane plane;
        bool initialized;
        Patch speedPatch, notchPatch, doorPatch, clockPatch;
        float lastUpdate = -100f;
        string lastState = "";
        string lastControlState = "";
        static readonly Color32 White = new Color32(239, 246, 255, 255);
        static readonly Color32 Green = new Color32(37, 224, 100, 255);
        static readonly Color32 Red = new Color32(246, 92, 88, 255);
        static readonly Color32 Dark = new Color32(7, 16, 24, 255);
        static readonly Dictionary<char, string[]> Glyph = new Dictionary<char, string[]> {
            {'0',new[]{"111","101","101","101","111"}}, {'1',new[]{"010","110","010","010","111"}},
            {'2',new[]{"111","001","111","100","111"}}, {'3',new[]{"111","001","111","001","111"}},
            {'4',new[]{"101","101","111","001","001"}}, {'5',new[]{"111","100","111","001","111"}},
            {'6',new[]{"111","100","111","101","111"}}, {'7',new[]{"111","001","001","001","001"}},
            {'8',new[]{"111","101","111","101","111"}}, {'9',new[]{"111","101","111","001","111"}},
            {':',new[]{"000","010","000","010","000"}}, {'-',new[]{"000","000","111","000","000"}},
            {'.',new[]{"000","000","000","000","010"}}, {' ',new[]{"000","000","000","000","000"}},
            {'N',new[]{"101","111","111","111","101"}}, {'P',new[]{"110","101","110","100","100"}},
            {'B',new[]{"110","101","110","101","110"}}, {'E',new[]{"111","100","110","100","111"}},
            {'A',new[]{"010","101","111","101","101"}}, {'C',new[]{"111","100","100","100","111"}},
            {'L',new[]{"100","100","100","100","111"}}, {'R',new[]{"110","101","110","101","101"}},
            {'S',new[]{"111","100","111","001","111"}}, {'D',new[]{"110","101","101","101","110"}},
            {'O',new[]{"111","101","101","101","111"}}, {'F',new[]{"111","100","110","100","100"}},
            {'U',new[]{"101","101","101","101","111"}}, {'T',new[]{"111","010","010","010","010"}}
        };

        void Awake() { Initialize(); }
        public void Initialize() {
            if (initialized || !createOverlay) return;
            if (originalScreenMesh == null || originalScreenMesh.sharedMesh == null || originalArt == null) {
                Debug.LogWarning("TRAINEX TMS missing screen mesh or image on " + name);
                return;
            }
            var b = originalScreenMesh.sharedMesh.bounds;
            float[] size = { b.size.x, b.size.y, b.size.z };
            int thin = size[0] <= size[1] && size[0] <= size[2] ? 0 :
                       size[1] <= size[2] ? 1 : 2;
            int horizontal = thin == 0 ? 2 : (thin == 1 ? 0 : 0);
            int vertical = thin == 0 ? 1 : (thin == 1 ? 2 : 1);
            // Face the side nearer the camera, so the screen is never concealed
            // behind the original solid/black GLB screen plate.
            Vector3 localCamera = originalScreenMesh.transform.InverseTransformPoint(
                driverCamera != null ? driverCamera.transform.position : originalScreenMesh.transform.position + originalScreenMesh.transform.forward);
            bool positive = Component(localCamera, thin) >= Component(b.center, thin);
            float face = Component(positive ? b.max : b.min, thin) + (positive ? .008f : -.008f);
            Vector3 localHorizontal = originalScreenMesh.transform.TransformDirection(Axis(horizontal));
            Vector3 localVertical = originalScreenMesh.transform.TransformDirection(Axis(vertical));
            plane = new ScreenPlane {
                bounds=b, thin=thin, horizontal=horizontal, vertical=vertical, front=face,
                mirrorU=driverCamera != null && Vector3.Dot(localHorizontal, driverCamera.transform.right) < 0,
                mirrorV=driverCamera != null && Vector3.Dot(localVertical, driverCamera.transform.up) < 0
            };
            try {
                // Original TMS art is a STATIC texture on one quad: no costly GetPixels32.
                AddSurface(firstScreen ? "TRAINEX_TMS_01_Art" : "TRAINEX_TMS_02_Art",
                    0f, 0f, 1f, 1f, 0f, originalArt, false);
                int designHeight = firstScreen ? 860 : 866;
                speedPatch = AddPatch("Speed", firstScreen ? 262 : 278, firstScreen ? 382 : 607,
                    firstScreen ? 235 : 200, firstScreen ? 143 : 57, designHeight);
                if(firstScreen) {
                    notchPatch = AddPatch("Master", 945, 256, 177, 47, designHeight);
                } else {
                    notchPatch = AddPatch("EB", 965, 580, 142, 53, designHeight);
                    doorPatch = AddPatch("Doors", 965, 635, 160, 49, designHeight);
                }
                clockPatch = AddPatch("Clock", 975, 65, 180, 43, designHeight);
                initialized = true;
                Debug.Log("TRAINEX TMS visible: " + name + ", front side " + (positive ? "+" : "-") + thin);
            } catch(Exception e) { Debug.LogError("TRAINEX TMS initialization: " + e); }
        }
        static Vector3 Axis(int n) => n == 0 ? Vector3.right : n == 1 ? Vector3.up : Vector3.forward;
        static float Component(Vector3 v, int n) => n == 0 ? v.x : n == 1 ? v.y : v.z;
        static void SetComponent(ref Vector3 v, int n, float value) {
            if(n==0) v.x=value; else if(n==1) v.y=value; else v.z=value;
        }
        Vector3 Point(float u, float v, float offset) {
            Bounds b=plane.bounds;
            Vector3 pt = b.center;
            SetComponent(ref pt,plane.thin,plane.front +
                (Component(b.center,plane.thin) <= plane.front ? offset : -offset));
            SetComponent(ref pt,plane.horizontal,Mathf.Lerp(Component(b.min,plane.horizontal),
                Component(b.max,plane.horizontal),plane.mirrorU ? 1-u : u));
            SetComponent(ref pt,plane.vertical,Mathf.Lerp(Component(b.min,plane.vertical),
                Component(b.max,plane.vertical),plane.mirrorV ? 1-v : v));
            return pt;
        }
        GameObject AddSurface(string objectName,float u0,float v0,float u1,float v1,
                              float offset,Texture2D texture,bool transparent) {
            var mesh = new Mesh { name=objectName + "_RuntimeQuad" };
            mesh.vertices=new[]{Point(u0,v0,offset),Point(u1,v0,offset),Point(u1,v1,offset),Point(u0,v1,offset)};
            mesh.uv=new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)};
            mesh.triangles=new[]{0,1,2,0,2,3, 2,1,0,3,2,0}; // readable from both sides
            mesh.RecalculateNormals();
            var surface=new GameObject(objectName);
            surface.transform.SetParent(originalScreenMesh.transform,false);
            surface.AddComponent<MeshFilter>().sharedMesh=mesh;
            Material material;
            if(unlitTemplate != null)material=new Material(unlitTemplate);
            else {
                var shader=Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
                if(shader==null)throw new InvalidOperationException("Unity unlit shader unavailable; assign a TMS Unlit material template");
                material=new Material(shader);
            }
            material.name=objectName + "_RuntimeMaterial";
            material.mainTexture=texture;
            if(material.HasProperty("_BaseMap"))material.SetTexture("_BaseMap",texture);
            if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",Color.white);
            if(material.HasProperty("_Cull"))material.SetFloat("_Cull",0);
            if(transparent){
                if(material.HasProperty("_Surface"))material.SetFloat("_Surface",1);
                if(material.HasProperty("_SrcBlend"))material.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if(material.HasProperty("_DstBlend"))material.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if(material.HasProperty("_ZWrite"))material.SetFloat("_ZWrite",0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType","Transparent");
                material.renderQueue=(int)RenderQueue.Transparent;
            }
            var renderer=surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            disposables.Add(mesh);disposables.Add(material);
            return surface;
        }
        Patch AddPatch(string name,int x,int y,int w,int h,int designH) {
            int pw=Mathf.Min(256,w),ph=Mathf.Min(144,h);
            Patch patch=new Patch{width=pw,height=ph,pixels=new Color32[pw*ph]};
            patch.texture=new Texture2D(pw,ph,TextureFormat.RGBA32,false,false);
            patch.texture.name="TRAINEX_TMS_" + name + "_TinyLiveTexture";
            patch.texture.filterMode=FilterMode.Point;
            patch.texture.wrapMode=TextureWrapMode.Clamp;
            patches.Add(patch);disposables.Add(patch.texture);
            const float sourceWidth=1200f;
            float u0=x/sourceWidth,u1=(x+w)/sourceWidth;
            float v0=1f-(y+h)/(float)designH,v1=1f-y/(float)designH;
            AddSurface("TRAINEX_TMS_" + name + "_Live",u0,v0,u1,v1,.004f,patch.texture,false);
            Fill(patch,Dark);
            patch.texture.SetPixels32(patch.pixels);
            patch.texture.Apply(false,false);
            return patch;
        }
        static void Fill(Patch p,Color32 color) {
            for(int i=0;i<p.pixels.Length;i++)p.pixels[i]=color;
        }
        static void Rect(Patch p,int x,int y,int w,int h,Color32 color) {
            int xmin=Mathf.Max(0,x),xmax=Mathf.Min(p.width,x+w);
            int ymin=Mathf.Max(0,y),ymax=Mathf.Min(p.height,y+h);
            for(int yy=ymin;yy<ymax;yy++)
                for(int xx=xmin;xx<xmax;xx++)p.pixels[(p.height-1-yy)*p.width+xx]=color;
        }
        static void Draw(Patch p,string value,int x,int y,int scale,Color32 color) {
            foreach(char ch in (value??"").ToUpperInvariant()) {
                if(Glyph.TryGetValue(ch,out var rows))
                    for(int yy=0;yy<5;yy++)for(int xx=0;xx<3;xx++)
                        if(rows[yy][xx]=='1')Rect(p,x+xx*scale,y+yy*scale,scale,scale,color);
                x+=4*scale;
                if(x+3*scale>=p.width)break;
            }
        }
        static void UpdatePatch(Patch p,string value,int scale,Color32 color) {
            if(p==null || p.texture==null || p.previous==value)return;
            p.previous=value;
            Fill(p,Dark);
            Draw(p,value,8,Mathf.Max(2,(p.height-5*scale)/2),scale,color);
            p.texture.SetPixels32(p.pixels);
            p.texture.Apply(false,false);
        }
        public void DrawState(TrainexState state) {
            Initialize();
            if(!initialized || state==null)return;
            string controls=state.masterHandle+"/"+state.emergencyBrake+"/"+state.allDoorsClosed;
            if(controls==lastControlState && Time.unscaledTime-lastUpdate<.20f)return;
            lastControlState=controls;
            int speed=Mathf.RoundToInt(Mathf.Clamp(state.speed,0f,999f));
            string notch=string.IsNullOrEmpty(state.masterHandle)?"N":state.masterHandle;
            string clock=string.IsNullOrEmpty(state.clock)?DateTime.Now.ToString("HH:mm:ss"):state.clock;
            string signature=speed+"/"+notch+"/"+state.emergencyBrake+"/"+state.allDoorsClosed+"/"+clock;
            if(signature==lastState)return;
            lastState=signature;lastUpdate=Time.unscaledTime;
            UpdatePatch(speedPatch,speed.ToString("00"),firstScreen?19:9,White);
            UpdatePatch(notchPatch,firstScreen?(state.emergencyBrake?"EB":notch):
                (state.emergencyBrake?"ON":"OFF"),firstScreen?6:7,
                state.emergencyBrake?Red:Green);
            if(doorPatch!=null)
                UpdatePatch(doorPatch,state.allDoorsClosed?"CLOSED":"OPEN",4,
                            state.allDoorsClosed?Green:White);
            UpdatePatch(clockPatch,clock,4,White);
        }
        void OnDestroy(){foreach(var obj in disposables) if(obj!=null)Destroy(obj);disposables.Clear();}
    }
}
