using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace Trainex.Modular {
 public static class Atmosphere {
  const string MistRoot="TRAINEX_Modular_ValleyMistV5", BeamRoot="TRAINEX_Modular_SunbeamsV7";
  const string Folder=VisualCore.Base+"Environment/Atmosphere/GeneratedV7";
  public static void Apply()=>VisualCore.Run("Atmosphere",ApplyCore);
  sealed class Sheets {
   internal readonly List<Vector3> v=new List<Vector3>();readonly List<Vector2> uv=new List<Vector2>();readonly List<int> tris=new List<int>();
   internal void Quad(Transform land,Vector3 a,Vector3 b,Vector3 c,Vector3 d){int n=v.Count;v.AddRange(new[]{land.InverseTransformPoint(a),land.InverseTransformPoint(b),land.InverseTransformPoint(c),land.InverseTransformPoint(d)});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one});tris.AddRange(new[]{n,n+1,n+2,n+2,n+1,n+3});}
   internal Mesh Get(string path){var m=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(path);if(m){if(m.vertexCount!=v.Count)throw new InvalidOperationException("Generated mesh mismatch: "+path);return m;}m=new Mesh{name=System.IO.Path.GetFileNameWithoutExtension(path)};m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(tris,0);m.RecalculateBounds();return VisualCore.NewAsset(m,path);}
  }
  static float R(System.Random r)=>(float)r.NextDouble();
  static GameObject[] OwnedRoots(Transform land){var roots=VisualCore.All<Transform>().Where(t=>t.name==MistRoot||t.name==BeamRoot).ToArray();foreach(var t in roots){
   var mf=t.GetComponent<MeshFilter>();var mr=t.GetComponent<MeshRenderer>();
   if(t.parent!=land||t.childCount!=0||!mf||!mf.sharedMesh||!mr||mr.sharedMaterials.Length!=1||t.GetComponents<Component>().Any(c=>!c||(!(c is Transform)&&!(c is MeshFilter)&&!(c is MeshRenderer))))throw new InvalidOperationException("Unknown atmosphere content preserved: "+t.name);
   var mesh=global::Trainex.Modular.MaterialLibrary.Logical(mf.sharedMesh);var mat=global::Trainex.Modular.MaterialLibrary.Logical(mr.sharedMaterial);
   string prior=VisualCore.Base+"Environment/Atmosphere/Generated";
   bool old=t.name==MistRoot&&((mesh==prior+"V5/MistSheets.asset"&&mat==prior+"V5/Mist.mat")||(mesh==prior+"V6/MistSheets.asset"&&mat==prior+"V6/Mist.mat"));
   bool current=mesh.StartsWith(Folder+"/",StringComparison.Ordinal)&&mat.StartsWith(Folder+"/",StringComparison.Ordinal)&&mesh.EndsWith(t.name==MistRoot?"/MistSheets.asset":"/Sunbeams.asset",StringComparison.Ordinal)&&mat.EndsWith(t.name==MistRoot?"/Mist.mat":"/Beams.mat",StringComparison.Ordinal);
   if(!old&&!current)throw new InvalidOperationException("Unknown atmosphere assets preserved: "+t.name);
  }return roots.Select(t=>t.gameObject).ToArray();}
  static Material Mat(string path,Shader shader,Vector3 sun,bool beam){var m=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);if(m){if(m.shader!=shader)throw new InvalidOperationException("Unexpected atmosphere material: "+path);return m;}m=new Material(shader){name=beam?"TRAINEX warm sun shafts":"TRAINEX light valley mist"};m.SetColor("_Tint",beam?new Color(1,.85f,.62f):new Color(.70f,.73f,.70f));m.SetFloat("_Opacity",beam ? .115f : .042f);m.SetFloat("_BeamMode",beam?1:0);m.SetVector("_SunDirection",new Vector4(sun.x,sun.y,sun.z,0));return VisualCore.NewAsset(m,path);}
  static void Add(string name,Transform land,Mesh mesh,Material mat){var g=VisualCore.NewRoot(name,land);g.transform.localPosition=Vector3.zero;g.transform.localRotation=Quaternion.identity;g.transform.localScale=Vector3.one;g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;}
  internal static void ApplyCore(){
   var land=VisualCore.Find("TRAINEX_Landscape3D");if(!land||!land.activeInHierarchy)throw new InvalidOperationException("Active tropical landscape required");
   var shader=global::Trainex.Modular.MaterialLibrary.Load<Shader>(VisualCore.Base+"Environment/Atmosphere/Shaders/TrainexSoftValleyMist.shader");if(!shader||!shader.isSupported)throw new InvalidOperationException("Mist shader unsupported");
   var sun=RenderSettings.sun;if(!sun||sun.type!=LightType.Directional)throw new InvalidOperationException("Apply Lighting first: directional sun missing.");
   Vector3 dir=-sun.transform.forward;if(dir.y<.10f)throw new InvalidOperationException("Sun is below or too close to horizon; review lighting.");
   var old=OwnedRoots(land.transform);var ground=Ground.Surface();var rng=new System.Random(719);var mist=new Sheets();var beams=new Sheets();int mistCount=0,beamCount=0;
   var centers=new List<Vector3>();string signature;
   using(var sample=new GroundSampler()){
    if(!sample.HasGuide)throw new InvalidOperationException("Route guide missing; atmosphere preserved.");
    string path=global::Trainex.Modular.MaterialLibrary.Logical(ground.sharedMesh);
    signature=Ground.Key("atmosphere-v7.1",path,global::Trainex.Modular.MaterialLibrary.DependencyHash(path).ToString(),Ground.Matrix(ground.transform),Ground.Matrix(land.transform),Ground.Vector(dir),sample.GuideKey(),sample.RailKey());
    var b=sample.Terrain;
    for(int i=0;i<1600&&(mistCount<18||beamCount<12);i++){
     float x=Mathf.Lerp(b.min.x+35,b.max.x-35,R(rng)),z=Mathf.Lerp(b.min.z+35,b.max.z-35,R(rng));float d=sample.RouteDistance(x,z);
     if(d<72||d>210||!sample.Sample(x,z,out var p))continue;
     if(centers.Any(c=>(c-p).sqrMagnitude<35*35))continue;
     centers.Add(p);
     if(mistCount<18){float w=38+R(rng)*24,h=2.5f+R(rng)*3.5f;var start=p+Vector3.up*.35f;for(int k=0;k<2;k++){var side=(k==0?Vector3.right:Vector3.forward)*w*.5f;mist.Quad(land.transform,start-side,start+side,start-side+Vector3.up*h,start+side+Vector3.up*h);}mistCount++;}
     if(beamCount<12&&d>95){var bottom=p+Vector3.up*(1.5f+R(rng)*2);var top=bottom+dir*(34+R(rng)*25);if(top.y-bottom.y<5)continue;var side=Vector3.Cross(dir,Vector3.up).normalized;if(side.sqrMagnitude<.1f)side=Vector3.right;var cross=Vector3.Cross(dir,side).normalized;float width=4+R(rng)*4;foreach(var axis in new[]{side,cross}){beams.Quad(land.transform,bottom-axis*width,bottom+axis*width,top-axis*width*.32f,top+axis*width*.32f);}beamCount++;}
    }
   }
   if(mistCount==0||beamCount==0)throw new InvalidOperationException("No valid mist/shaft locations. Old atmosphere retained.");
   string folder=Folder+"/"+signature;
   var mistMesh=mist.Get(folder+"/MistSheets.asset");var beamMesh=beams.Get(folder+"/Sunbeams.asset");
   var mistMat=Mat(folder+"/Mist.mat",shader,dir,false);var beamMat=Mat(folder+"/Beams.mat",shader,dir,true);
   foreach(var g in old)Undo.DestroyObjectImmediate(g);
   Add(MistRoot,land.transform,mistMesh,mistMat);Add(BeamRoot,land.transform,beamMesh,beamMat);
   RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.69f,.74f,.76f);RenderSettings.fogDensity=.00048f;
   Sky.ConfigureAtmosphere();Debug.Log("TRAINEX Atmosphere V7: replaced "+old.Length+" old roots, mist patches="+mistCount+", sunlight shafts="+beamCount+". Depth-tested soft sheets; no full-screen volumetric pass.");
  }
 }
}
