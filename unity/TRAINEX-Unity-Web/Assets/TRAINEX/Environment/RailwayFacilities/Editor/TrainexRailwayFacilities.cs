using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainex.Modular {
    // Shared ownership, route, mesh and terrain helpers only. Never changes vegetation.
    internal static class RailwayFacilitiesShared {
        internal const string RootName="TRAINEX_Modular_RailwayFacilities";
        internal const string Base=VisualCore.Base+"Environment/RailwayFacilities/";
        internal const string Generated=Base+"Generated/V17/";
        internal const string BillboardTexPath=Base+"Textures/Billboard.png";
        [Serializable] sealed class RouteData { public Vector3[] points; }
        internal static Vector3 Flat(Vector3 p)=>new Vector3(p.x,0,p.z);
        internal static Vector3 Right(Vector3 f)=>Vector3.Cross(Vector3.up,f).normalized;
        internal static float DistanceToRoute(Vector3 p,Vector3[] route){
            p=Flat(p);float best=float.PositiveInfinity;
            for(int i=0;i<route.Length;i++){var a=Flat(route[i]);var d=Flat(route[(i+1)%route.Length])-a;float t=d.sqrMagnitude>0?Mathf.Clamp01(Vector3.Dot(p-a,d)/d.sqrMagnitude):0;best=Mathf.Min(best,(p-a-d*t).sqrMagnitude);}return Mathf.Sqrt(best);
        }
        internal static Vector3[] LoadRoute(){
            var rail=VisualCore.Find("Elevated_Railroad");var asset=Resources.Load<TextAsset>("TrainexTrack1Route");
            if(!rail||!asset)throw new InvalidOperationException("Railroad or route missing.");
            var data=JsonUtility.FromJson<RouteData>(asset.text);
            if(data==null||data.points==null||data.points.Length<4)throw new InvalidOperationException("Invalid route data.");
            return data.points.Select(p=>rail.transform.TransformPoint(p)).ToArray();
        }
        internal static GameObject Landscape(){var land=VisualCore.Find("TRAINEX_Landscape3D");if(!land||!land.activeInHierarchy)throw new InvalidOperationException("Active TRAINEX_Landscape3D required.");return land;}
        internal static Camera Driver(){var go=VisualCore.Find("TRAINEX_Driver_Camera");var c=go?go.GetComponent<Camera>():null;if(!c)throw new InvalidOperationException("Driver camera missing.");return c;}
        internal static GameObject ExistingRoot(Transform land){
            var roots=VisualCore.All<Transform>().Where(t=>t.name==RootName).ToArray();
            if(roots.Length>1)throw new InvalidOperationException("Duplicate facility containers; preserve them for manual review.");
            if(roots.Length==0)return null;
            var r=roots[0];if(r.parent!=land||r.GetComponents<Component>().Any(c=>!(c is Transform))||(r.lossyScale-Vector3.one).sqrMagnitude>1e-6f)throw new InvalidOperationException("Customized facility container preserved.");return r.gameObject;
        }
        internal static GameObject EnsureRoot(Transform land){return ExistingRoot(land)??VisualCore.NewRoot(RootName,land);}
        static bool OwnedAsset(UnityEngine.Object asset)=>asset&&global::Trainex.Modular.MaterialLibrary.Logical(asset).StartsWith(Base+"Generated/",StringComparison.Ordinal);
        internal static GameObject[] Legacy(Transform land,params string[] names){
            var root=ExistingRoot(land);var found=new List<GameObject>();
            foreach(var t in VisualCore.All<Transform>().Where(t=>names.Contains(t.name,StringComparer.Ordinal))){
                // The user moved some V15/V16 outputs to scene root. Accept those, not arbitrary custom descendants.
                if(t.parent!=null&&t.parent!=land&&(!root||t.parent!=root.transform))throw new InvalidOperationException("Unrecognized facility parent: "+t.name);
                var f=t.GetComponent<MeshFilter>();var r=t.GetComponent<MeshRenderer>();
                if(!f||!r||!OwnedAsset(f.sharedMesh)||r.sharedMaterials.Any(m=>!OwnedAsset(m))||t.GetComponents<Component>().Any(c=>!(c is Transform)&&!(c is MeshFilter)&&!(c is MeshRenderer)))throw new InvalidOperationException("Custom facility preserved: "+t.name);
                foreach(Transform child in t){
                    if(t.name!="TRAINEX_Station"||!(child.name.StartsWith("TXStationLight_V17_",StringComparison.Ordinal)||child.name.StartsWith("TXStationLight_V18_",StringComparison.Ordinal)||child.name.StartsWith("TXStationLight_V19_",StringComparison.Ordinal))||child.childCount!=0||!child.GetComponent<Light>()||child.GetComponents<Component>().Any(c=>!c||(!(c is Transform)&&!(c is Light)&&c.GetType().FullName!="UnityEngine.Rendering.Universal.UniversalAdditionalLightData")))throw new InvalidOperationException("Custom facility child preserved: "+child.name);
                }
                found.Add(t.gameObject);
            }
            return found.ToArray();
        }
        internal static void RemoveLegacy(GameObject[] old){foreach(var g in old)if(g)Undo.DestroyObjectImmediate(g);}
        internal sealed class TerrainProbe:IDisposable{
            readonly GameObject temporary;readonly MeshCollider collider;readonly Bounds bounds;
            internal TerrainProbe(){var f=Ground.Surface();bounds=f.GetComponent<Renderer>().bounds;temporary=new GameObject("TRAINEX temporary facility terrain probe"){hideFlags=HideFlags.HideAndDontSave};try{temporary.transform.SetParent(f.transform,false);collider=temporary.AddComponent<MeshCollider>();collider.sharedMesh=f.sharedMesh;Physics.SyncTransforms();}catch{UnityEngine.Object.DestroyImmediate(temporary);throw;}}
            internal float Height(Vector3 p){if(!collider.Raycast(new Ray(new Vector3(p.x,bounds.max.y+20,p.z),Vector3.down),out var h,bounds.size.y+40))throw new InvalidOperationException("Terrain sample missed at "+p.ToString("F2"));return h.point.y;}
            public void Dispose(){if(temporary)UnityEngine.Object.DestroyImmediate(temporary);}
        }
        internal static Material MaterialAt(string folder,string name,Action<Material> setup){
            string path=folder+name+".mat";var existing=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);if(existing)return existing;
            var sh=Shader.Find("Universal Render Pipeline/Lit");if(!sh)throw new InvalidOperationException("URP/Lit missing.");var m=new Material(sh){name=name};setup(m);return VisualCore.NewAsset(m,path);
        }
        internal static Material Finish(string folder,string name,Color color,float metallic=0,float smoothness=.15f,Texture texture=null){return MaterialAt(folder,name,m=>{m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",smoothness);if(texture)m.SetTexture("_BaseMap",texture);});}
        internal static Mesh SaveMesh(string folder,Mesh mesh){VisualCore.Folder(folder.TrimEnd('/'));return VisualCore.NewAsset(mesh,global::Trainex.Modular.MaterialLibrary.Unique(folder+mesh.name+".asset"));}
        internal static GameObject Place(GameObject root,string name,Vector3 pos,Quaternion rotation,Mesh mesh,Material[] materials){
            if(mesh.subMeshCount!=materials.Length)throw new InvalidOperationException("Material/submesh count mismatch.");
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(root.transform,false);go.transform.SetPositionAndRotation(pos,rotation);go.transform.localScale=Vector3.one;
            go.GetComponent<MeshFilter>().sharedMesh=mesh;var r=go.GetComponent<MeshRenderer>();r.sharedMaterials=materials;r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;r.lightProbeUsage=LightProbeUsage.BlendProbes;r.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            Undo.RegisterCreatedObjectUndo(go,"Create "+name);return go;
        }
        internal sealed class Geometry{
            readonly List<Vector3> vertices=new List<Vector3>(),normals=new List<Vector3>();readonly List<Vector2> uv=new List<Vector2>();readonly List<int>[] triangles;
            internal Geometry(int count){triangles=Enumerable.Range(0,count).Select(_=>new List<int>()).ToArray();}
            internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 na,Vector3 nb,Vector3 nc,Vector3 nd,int mat,float u,float v){
                int k=vertices.Count;vertices.AddRange(new[]{a,b,c,d});normals.AddRange(new[]{na,nb,nc,nd});uv.AddRange(new[]{Vector2.zero,new Vector2(u,0),new Vector2(u,v),new Vector2(0,v)});
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),na+nb+nc+nd)>0)triangles[mat].AddRange(new[]{k,k+1,k+2,k,k+2,k+3});else triangles[mat].AddRange(new[]{k,k+2,k+1,k,k+3,k+2});
            }
            internal void Face(Vector3 c,Vector3 x,Vector3 y,Vector3 n,int mat,bool singleUV=false){Quad(c-x-y,c+x-y,c+x+y,c-x+y,n,n,n,n,mat,singleUV?1:2*x.magnitude/2.5f,singleUV?1:2*y.magnitude/2.5f);}
            internal void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 n,int mat){int k=vertices.Count;vertices.AddRange(new[]{a,b,c});normals.AddRange(new[]{n,n,n});uv.AddRange(new[]{new Vector2(a.x,a.y),new Vector2(b.x,b.y),new Vector2(c.x,c.y)});if(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0)triangles[mat].AddRange(new[]{k,k+1,k+2});else triangles[mat].AddRange(new[]{k,k+2,k+1});}
            internal void Box(Vector3 c,Vector3 size,int mat){if(size.x<=0||size.y<=0||size.z<=0)throw new InvalidOperationException("Invalid facility box dimensions.");var x=Vector3.right*size.x*.5f;var y=Vector3.up*size.y*.5f;var z=Vector3.forward*size.z*.5f;Face(c+x,z,y,Vector3.right,mat);Face(c-x,z,y,Vector3.left,mat);Face(c+y,x,z,Vector3.up,mat);Face(c-y,x,z,Vector3.down,mat);Face(c+z,x,y,Vector3.forward,mat);Face(c-z,x,y,Vector3.back,mat);}
            internal void Beam(Vector3 a,Vector3 b,float w,int mat){var f=(b-a).normalized;if((b-a).sqrMagnitude<1e-6f)return;var r=Vector3.Cross(f,Mathf.Abs(f.y)>.95f?Vector3.forward:Vector3.up).normalized;var u=Vector3.Cross(f,r).normalized;var c=(a+b)*.5f;var x=r*w*.5f;var y=u*w*.5f;var z=(b-a)*.5f;Face(c+x,z,y,r,mat);Face(c-x,z,y,-r,mat);Face(c+y,x,z,u,mat);Face(c-y,x,z,-u,mat);Face(c+z,x,y,f,mat);Face(c-z,x,y,-f,mat);}
            internal Mesh Bake(string name){var m=new Mesh{name=name,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};m.SetVertices(vertices);m.SetNormals(normals);m.SetUVs(0,uv);m.subMeshCount=triangles.Length;for(int i=0;i<triangles.Length;i++)m.SetTriangles(triangles[i],i,false);m.RecalculateBounds();m.RecalculateTangents();return m;}
        }
    }
}
