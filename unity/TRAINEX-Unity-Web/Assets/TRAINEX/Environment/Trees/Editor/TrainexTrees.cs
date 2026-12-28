using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace Trainex.Modular {
 public static class Trees {
  const string Root="TRAINEX_Modular_TreesV5";
  const string Legacy="TRAINEX_TreeSilhouettes";
  const string SilhouetteRoot="TRAINEX_Modular_DistantSilhouettesV6";
  const string RockRoot="TRAINEX_Modular_RocksV6";
  const string Folder=VisualCore.Base+"Environment/Trees/GeneratedV6", Tex=VisualCore.Base+"Environment/Trees/Textures/";
  static float R(System.Random r)=>(float)r.NextDouble();
  static Vector3 Dir(float a)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
  public static void Apply(){EditorApplication.delayCall+=ChooseApply;}
  static void ChooseApply(){if(!VisualCore.Ready())return;int choice=EditorUtility.DisplayDialogComplex("TRAINEX vegetation and rocks","Refresh only the rock generator (preserves existing trees), or rebuild the supplemental trees and rocks. Recognized legacy rock roots are removed before new renderers are assigned.","Refresh rocks only","Cancel","Rebuild trees and rocks");if(choice==0)VisualCore.Run("Rocks",RebuildRocks);else if(choice==2)VisualCore.Run("Trees",ApplyCore);}
  sealed class MeshData {
   readonly List<Vector3> v=new List<Vector3>();readonly List<Vector2> uv=new List<Vector2>();readonly List<int> t=new List<int>();
   internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){int i=v.Count;v.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one});t.AddRange(new[]{i,i+1,i+2,i+2,i+1,i+3});}
   internal void Tube(Vector3 a,Vector3 b,float ra,float rb,int sides){Vector3 axis=(b-a).normalized;Vector3 ref1=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;Vector3 ref2=Vector3.Cross(axis,ref1).normalized;for(int i=0;i<sides;i++){float u0=i*2*Mathf.PI/sides,u1=(i+1)*2*Mathf.PI/sides;Vector3 d=(ref1*Mathf.Cos(u0)+ref2*Mathf.Sin(u0)),e=(ref1*Mathf.Cos(u1)+ref2*Mathf.Sin(u1));Quad(a+d*ra,a+e*ra,b+d*rb,b+e*rb);}}
   internal void Card(Vector3 p,Vector3 axis,Vector3 side,float width,float len){Quad(p-side*width,p+side*width,p+axis*len-side*width,p+axis*len+side*width);}   
   internal Mesh Bake(string n){var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(t,0);m.RecalculateNormals();m.RecalculateBounds();return m;}
  }
  static Mesh Cached(string name,Func<Mesh> factory){var path=Folder+"/"+name+".asset";var m=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(path);return m?m:VisualCore.NewAsset(factory(),path);} 
  static Material Mat(string name,Texture2D tex,Color color,bool leaf,float smooth=.12f){var path=Folder+"/"+name+".mat";var m=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);if(m)return m;var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new InvalidOperationException("URP Lit missing");m=new Material(shader){name=name,enableInstancing=true};m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",0);m.SetFloat("_Smoothness",smooth);if(tex)m.SetTexture("_BaseMap",tex);if(leaf){m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.39f);m.SetFloat("_Cull",0);m.EnableKeyword("_ALPHATEST_ON");m.SetOverrideTag("RenderType","TransparentCutout");m.renderQueue=2450;}return VisualCore.NewAsset(m,path);} 
  static Texture2D Texture(string n,bool leaf){var path=Tex+n;var imp=global::Trainex.Modular.MaterialLibrary.Importer(path) as TextureImporter;if(imp==null)throw new InvalidOperationException("Missing tree texture: "+path);if(imp.alphaIsTransparency!=leaf||imp.wrapMode!=(leaf?TextureWrapMode.Clamp:TextureWrapMode.Repeat)||!imp.mipmapEnabled||imp.maxTextureSize!=512||imp.isReadable||imp.filterMode!=FilterMode.Trilinear||imp.sRGBTexture==false||(leaf&&!imp.mipMapsPreserveCoverage)){imp.alphaIsTransparency=leaf;imp.wrapMode=leaf?TextureWrapMode.Clamp:TextureWrapMode.Repeat;imp.mipmapEnabled=true;imp.maxTextureSize=512;imp.isReadable=false;imp.filterMode=FilterMode.Trilinear;imp.sRGBTexture=true;if(leaf){imp.alphaSource=TextureImporterAlphaSource.FromInput;imp.mipMapsPreserveCoverage=true;imp.alphaTestReferenceValue=.39f;}imp.SaveAndReimport();}return global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(path);} 
  static GameObject Child(string name,Transform parent){var g=new GameObject(name);Undo.RegisterCreatedObjectUndo(g,name);Undo.SetTransformParent(g.transform,parent,name);g.transform.localPosition=Vector3.zero;g.transform.localRotation=Quaternion.identity;g.transform.localScale=Vector3.one;return g;} 
  static MeshRenderer Render(Transform parent,string name,Mesh mesh,Material mat,bool shadow){var g=Child(name,parent);g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;r.receiveShadows=true;return r;}
  static bool LegacyOwned(GameObject g,Transform land){if(g.transform.parent!=land||g.transform.childCount!=0)return false;var f=g.GetComponent<MeshFilter>();return f&&f.sharedMesh&&global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh)==VisualCore.Base+"Environment/Trees/Generated/Canopies.asset";}
  static bool OwnedAuxRoot(GameObject g,Transform land){return g&&g.transform.parent==land&&g.transform.name.StartsWith("TRAINEX_Modular_");}
  static void Shape(int variant,bool low,MeshData wood,MeshData leaves){var r=new System.Random(922+variant*77);float spread=variant==1 ? .30f : .43f;int sides=low?5:8;Vector3 fork=Vector3.up*.48f,top=Vector3.up*.93f+Dir(variant*2)*.035f;wood.Tube(Vector3.zero,fork,.035f,.021f,sides);wood.Tube(fork,top,.021f,.004f,sides);int branches=low?5:11;
   for(int i=0;i<branches;i++){float a=i*2.399963f+R(r)*.5f;Vector3 d=Dir(a);float y=.37f+.47f*i/branches;Vector3 start=Vector3.up*y;float width=spread*(.75f+.3f*R(r))*(1-.28f*i/branches);Vector3 bend=start+d*width*.52f+Vector3.up*.12f;Vector3 tip=start+d*width+Vector3.up*(.18f+R(r)*.08f);wood.Tube(start,bend,.013f,.008f,sides);wood.Tube(bend,tip,.008f,.002f,sides);int twigs=low?2:6;
    for(int j=0;j<twigs;j++){float ang=a+(j-2)*.63f;var p=Vector3.Lerp(bend,tip,.28f+.69f*R(r));var end=p+Dir(ang)*(.075f+.065f*R(r))+Vector3.up*(.035f+.075f*R(r));if(!low)wood.Tube(p,end,.0038f,.0013f,5);int cards=low?2:6;for(int k=0;k<cards;k++){float aa=ang+k*2.39996f+R(r)*.6f;var ax=(Dir(aa)*.74f+Vector3.up*(.25f+.45f*R(r))).normalized;var side=Vector3.Cross(ax,Vector3.up).normalized;var c=end+Dir(aa)*.025f-Vector3.up*.015f;leaves.Card(c,ax,side,(low ? .115f : .070f)*(1+.30f*R(r)),(low ? .30f : .20f)*(1+.25f*R(r)));}}
   }
   for(int j=0;j<(low?7:18);j++){float a=j*2.39996f;var axis=(Dir(a)*.8f+Vector3.up*.45f).normalized;leaves.Card(top-Vector3.up*.08f+Dir(a)*.04f,axis,Vector3.Cross(axis,Vector3.up).normalized,.095f,.24f);} }
  // TRAINEX_ROCKS_V12: closed, weathered meshes in bounded tiles, no colliders or per-rock objects.
  const string RockV12Root="TRAINEX_Modular_RocksV12";
  const string RockV12Folder=VisualCore.Base+"Environment/Trees/GeneratedV12Rocks";
  static bool OnlyComponents(Transform t,params Type[] types){return t.GetComponents<Component>().All(c=>c&&types.Contains(c.GetType()));}
  static bool Identity(Transform t)=>t.localPosition.sqrMagnitude<.000001f&&Quaternion.Angle(t.localRotation,Quaternion.identity)<.01f&&(t.localScale-Vector3.one).sqrMagnitude<.000001f;
  static bool Indexed(string name,string prefix)=>name.StartsWith(prefix,StringComparison.Ordinal)&&int.TryParse(name.Substring(prefix.Length),out int n)&&n>=0;
  static GameObject[] OwnedRocks(Transform land){
   var roots=VisualCore.All<Transform>().Where(t=>t.name==RockRoot||t.name==RockV12Root).ToArray();
   foreach(var root in roots){
    if(root.parent!=land||!Identity(root)||!OnlyComponents(root,typeof(Transform)))throw new InvalidOperationException("Unrecognized rock root preserved: "+root.name);
    foreach(Transform child in root){
     if(root.name==RockRoot){
      if(!Indexed(child.name,"TXRock_")||child.childCount!=1||!OnlyComponents(child,typeof(Transform)))throw new InvalidOperationException("Manual rock content preserved: "+child.name);
      var b=child.GetChild(0);var f=b.GetComponent<MeshFilter>();var r=b.GetComponent<MeshRenderer>();
      if(b.name!="Boulder"||b.childCount!=0||!Identity(b)||!OnlyComponents(b,typeof(Transform),typeof(MeshFilter),typeof(MeshRenderer))||!f||!r||!f.sharedMesh||r.sharedMaterials.Length!=1||global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh)!=Folder+"/Rock.asset"||global::Trainex.Modular.MaterialLibrary.Logical(r.sharedMaterial)!=Folder+"/Rock.mat")throw new InvalidOperationException("Unknown old rock mesh preserved: "+child.name);
     }else{
      var f=child.GetComponent<MeshFilter>();var r=child.GetComponent<MeshRenderer>();
      if(!System.Text.RegularExpressions.Regex.IsMatch(child.name,@"^RockTile_-?\d+_-?\d+$")||child.childCount!=0||!OnlyComponents(child,typeof(Transform),typeof(MeshFilter),typeof(MeshRenderer))||!f||!f.sharedMesh||!r||r.sharedMaterials.Length!=1||!global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh).StartsWith(RockV12Folder+"/",StringComparison.Ordinal)||global::Trainex.Modular.MaterialLibrary.Logical(r.sharedMaterial)!=RockV12Folder+"/WeatheredStone.mat")throw new InvalidOperationException("Unknown V12 rock content preserved: "+child.name);
     }
    }
   }
   return roots.Select(t=>t.gameObject).ToArray();
  }
  // UV sphere with irregular radii and mineral layering. Every face points outward.
  static Mesh Boulder(int variant){
   const int sides=16,rings=9;var v=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
   float seed=variant*13.37f;
   for(int j=0;j<=rings;j++)for(int i=0;i<=sides;i++){
    float phi=Mathf.PI*j/rings,theta=2*Mathf.PI*(i%sides)/sides;var d=new Vector3(Mathf.Sin(phi)*Mathf.Cos(theta),Mathf.Cos(phi),Mathf.Sin(phi)*Mathf.Sin(theta));
    if(j==0)d=Vector3.up;if(j==rings)d=Vector3.down;
    float n=Mathf.PerlinNoise(d.x*1.9f+seed+8,d.z*1.9f+d.y*1.3f+29);float fine=Mathf.PerlinNoise(d.x*4.3f+d.y*1.7f+seed,d.z*4.3f+12);
    float r=.76f+.36f*n+.18f*(fine-.5f)+.065f*Mathf.Sin(d.y*15+d.x*2.1f+seed);
    var q=d*r; q.x*=variant==1 ? .82f : 1.05f;q.z*=variant==2 ? .72f : .95f;q.y*=variant==0 ? .66f : variant==1 ? .95f : .53f;
    q.y=Mathf.Max(q.y,-.43f+.035f*Mathf.Sin(q.x*4+q.z*3));
    v.Add(q);uv.Add(new Vector2(i/(float)sides,j/(float)rings));
   }
   Action<int,int,int> add=(a,b,c)=>{var n=Vector3.Cross(v[b]-v[a],v[c]-v[a]);if(n.sqrMagnitude<1e-12f)return;if(Vector3.Dot(n,(v[a]+v[b]+v[c])/3)<0){int tmp=b;b=c;c=tmp;}tris.Add(a);tris.Add(b);tris.Add(c);};
   for(int j=0;j<rings;j++)for(int i=0;i<sides;i++){int a=j*(sides+1)+i,b=a+1,c=a+sides+1,d=c+1;if(j!=0)add(a,c,b);if(j!=rings-1)add(b,c,d);}
   var mesh=new Mesh{name="TRAINEX weathered boulder "+variant};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
   var normals=mesh.normals;for(int j=1;j<rings;j++){int a=j*(sides+1),b=a+sides;var n=(normals[a]+normals[b]).normalized;normals[a]=normals[b]=n;}
   for(int i=0;i<=sides;i++){normals[i]=Vector3.up;normals[rings*(sides+1)+i]=Vector3.down;}mesh.normals=normals;mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
  }
  // Periodic rock texture, no visible rectangular borders when UV wraps.
  static float Mineral(int x,int y){float u=2*Mathf.PI*x/256f,v=2*Mathf.PI*y/256f;return Mathf.Clamp01(.5f+.13f*Mathf.Sin(3*u+2*v+Mathf.Sin(5*v))+.10f*Mathf.Sin(11*u-7*v+1.5f*Mathf.Sin(4*u))+.07f*Mathf.Sin(27*u+23*v)+.045f*Mathf.Sin(43*u-37*v)+.025f*Mathf.Sin(79*u+83*v));}
  static Material Stone(){string path=RockV12Folder+"/WeatheredStone.mat";var existing=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);if(existing)return existing;var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new InvalidOperationException("URP Lit missing for rocks.");
   var color=LandscapeMap.Get(RockV12Folder,"WeatheredStoneColor",256,256,true,false,true,(x,y)=>{float n=Mineral(x,y);var a=Color.Lerp(new Color(.29f,.29f,.27f),new Color(.63f,.60f,.53f),n);float moss=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.81f,Mineral(x+73,y+39)));a=Color.Lerp(a,new Color(.30f,.36f,.22f),moss*.65f);a.a=1;return a;});
   var normal=LandscapeMap.Get(RockV12Folder,"WeatheredStoneNormal",256,256,false,true,true,(x,y)=>{var n=new Vector3((Mineral(x-1,y)-Mineral(x+1,y))*1.4f,(Mineral(x,y-1)-Mineral(x,y+1))*1.4f,1).normalized;return new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);});
   var m=new Material(shader){name="TRAINEX weathered volcanic stone",enableInstancing=true};m.SetColor("_BaseColor",Color.white);m.SetTexture("_BaseMap",color);m.SetTexture("_BumpMap",normal);m.SetFloat("_BumpScale",.65f);m.EnableKeyword("_NORMALMAP");m.SetFloat("_Metallic",0);m.SetFloat("_Smoothness",.10f);return VisualCore.NewAsset(m,path);
  }
  sealed class RockPlan{internal Vector3 p;internal Quaternion rotation;internal Vector3 scale;internal int variant;}
  static void RebuildRocks(){
   var land=VisualCore.Find("TRAINEX_Landscape3D");var cam=VisualCore.Find("TRAINEX_Driver_Camera");if(!land||!land.activeInHierarchy||!cam)throw new InvalidOperationException("Active landscape and driver camera required.");
   var old=OwnedRocks(land.transform);var rng=new System.Random(VisualCore.Settings().seed+12089);var centers=new List<Vector3>();var plans=new List<RockPlan>();string key;
   var fwd=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up).normalized;if(fwd.sqrMagnitude<.1f)throw new InvalidOperationException("Driver heading invalid.");var right=Vector3.Cross(Vector3.up,fwd).normalized;
   using(var sample=new GroundSampler()){
    if(!sample.HasGuide)throw new InvalidOperationException("Rail guide unavailable; old rocks preserved.");
    var ground=Ground.Surface();var path=global::Trainex.Modular.MaterialLibrary.Logical(ground.sharedMesh);key=Ground.Key("rocks-v12.1",path,global::Trainex.Modular.MaterialLibrary.DependencyHash(path).ToString(),Ground.Matrix(ground.transform),Ground.Matrix(land.transform),Ground.Matrix(cam.transform),sample.GuideKey(),sample.RailKey(),VisualCore.Settings().seed.ToString());
    Action<Vector3> cluster=c=>{
     if(centers.Count>=180)return;float d=sample.RouteDistance(c.x,c.z);if(d<19||d>100||!sample.SampleCover(c.x,c.z,out var hit,out var n)||n.y<.67f||centers.Any(q=>(new Vector2(q.x-hit.x,q.z-hit.z)).sqrMagnitude<100))return;
     centers.Add(hit);int count=rng.Next(2,5);for(int k=0;k<count;k++){
      var offset=k==0?Vector3.zero:Dir(R(rng)*Mathf.PI*2)*(1.7f+R(rng)*4.3f);var pp=hit+offset;
      if(sample.RouteDistance(pp.x,pp.z)<18||!sample.SampleCover(pp.x,pp.z,out var pnt,out var normal)||normal.y<.65f)continue;
      float size=k==0?1.5f+R(rng)*1.8f:.48f+R(rng)*1.35f; // radius, with a partially buried base
      if(k==0&&centers.Count%9==0)size=3.1f+R(rng)*.65f;
      plans.Add(new RockPlan{p=pnt+Vector3.up*(size*.20f),rotation=Quaternion.Euler((R(rng)-.5f)*13,R(rng)*360,(R(rng)-.5f)*13),scale=new Vector3(size*(.8f+R(rng)*.42f),size*(.78f+R(rng)*.35f),size*(.82f+R(rng)*.4f)),variant=rng.Next(3)});
     }
    };
    // Fill both sides of the starting driver's forward window, then distribute along the whole railway.
    for(int i=0;i<32;i++){float forward=14+i*6;foreach(int side in new[]{-1,1})cluster(cam.transform.position+fwd*forward+right*side*(24+R(rng)*38));}
    var cells=new HashSet<Vector2Int>();foreach(var rail in GroundSampler.RailRenderers()){
     if(!rail.name.StartsWith("ENV_TRACK_",StringComparison.Ordinal))continue;var mf=rail.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh||!mf.sharedMesh.isReadable)continue;var vv=mf.sharedMesh.vertices;int step=Mathf.Max(1,vv.Length/20000);for(int i=0;i<vv.Length;i+=step){var pnt=mf.transform.TransformPoint(vv[i]);cells.Add(new Vector2Int(Mathf.FloorToInt(pnt.x/22),Mathf.FloorToInt(pnt.z/22)));}
    }
    if(cells.Count==0)throw new InvalidOperationException("No readable route geometry for rock placement.");
    var order=cells.OrderBy(c=>c.x).ThenBy(c=>c.y).OrderBy(c=>R(rng)).ToArray();
    for(int pass=0;pass<10&&centers.Count<180;pass++)foreach(var c in order){if(centers.Count>=180)break;var pnt=new Vector3((c.x+.5f)*22,0,(c.y+.5f)*22);cluster(pnt+Dir(R(rng)*Mathf.PI*2)*(24+R(rng)*64));}
   }
   if(plans.Count<40)throw new InvalidOperationException("Insufficient safe rock locations; existing rocks retained.");
   var mat=Stone();var variants=new Mesh[3];for(int i=0;i<3;i++){string path=RockV12Folder+"/Boulder_"+i+".asset";variants[i]=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(path);if(!variants[i])variants[i]=VisualCore.NewAsset(Boulder(i),path);}
   var tiles=new List<KeyValuePair<Vector2Int,Mesh>>();int triangleCount=0;const float tileSize=32;
   foreach(var tile in plans.GroupBy(p=>new Vector2Int(Mathf.FloorToInt(p.p.x/tileSize),Mathf.FloorToInt(p.p.z/tileSize))).OrderBy(t=>t.Key.x).ThenBy(t=>t.Key.y)){
    string tilePath=RockV12Folder+"/"+key+"/Tile_"+tile.Key.x+"_"+tile.Key.y+".asset";
    var origin=new Vector3((tile.Key.x+.5f)*tileSize,land.transform.position.y,(tile.Key.y+.5f)*tileSize);
    var matrix=Matrix4x4.Translate(-land.transform.InverseTransformPoint(origin))*land.transform.worldToLocalMatrix;
    var parts=tile.Select(p=>new CombineInstance{mesh=variants[p.variant],subMeshIndex=0,transform=matrix*Matrix4x4.TRS(p.p,p.rotation,p.scale)}).ToArray();
    int expected=parts.Sum(c=>(int)c.mesh.GetIndexCount(0)/3);var mesh=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(tilePath);
    if(!mesh){mesh=new Mesh{name="Rock tile "+tile.Key.x+"_"+tile.Key.y,indexFormat=parts.Sum(c=>c.mesh.vertexCount)>65535?IndexFormat.UInt32:IndexFormat.UInt16};mesh.CombineMeshes(parts,true,true,false);mesh.RecalculateBounds();VisualCore.NewAsset(mesh,tilePath);}else if(mesh.GetIndexCount(0)!=(uint)(expected*3))throw new InvalidOperationException("Existing rock tile mismatch: "+tilePath);
    triangleCount+=expected;tiles.Add(new KeyValuePair<Vector2Int,Mesh>(tile.Key,mesh));
   }
   // All geometry prepared and validated. Remove recognized legacy scene roots before creating new renderers.
   foreach(var g in old)Undo.DestroyObjectImmediate(g);var root=VisualCore.NewRoot(RockV12Root,land.transform);root.transform.localPosition=Vector3.zero;root.transform.localRotation=Quaternion.identity;root.transform.localScale=Vector3.one;
   foreach(var tile in tiles){var go=Child("RockTile_"+tile.Key.x+"_"+tile.Key.y,root.transform);go.transform.localPosition=land.transform.InverseTransformPoint(new Vector3((tile.Key.x+.5f)*tileSize,land.transform.position.y,(tile.Key.y+.5f)*tileSize));go.AddComponent<MeshFilter>().sharedMesh=tile.Value;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;}
   Debug.Log("TRAINEX Rocks V12: removed "+old.Length+" recognized legacy roots; clusters="+centers.Count+", rocks="+plans.Count+", tiles="+tiles.Count+", triangles="+triangleCount+". Existing trees, ground, cabin and lighting untouched by rock pass.");
  }
  internal static void ApplyCore(){
   var land=VisualCore.Find("TRAINEX_Landscape3D");var cam=VisualCore.Find("TRAINEX_Driver_Camera");if(!land||!land.activeInHierarchy||!cam)throw new InvalidOperationException("Active tropical landscape/driver camera required.");
   OwnedRocks(land.transform);
   if(VisualCore.All<Transform>().Count(t=>t.name==Root)>1||VisualCore.All<Transform>().Count(t=>t.name==Legacy)>1)throw new InvalidOperationException("Duplicate tree roots; resolve manually.");
   var prior=VisualCore.Find(Root);if(prior&&prior.transform.parent!=land.transform)throw new InvalidOperationException("Unexpected existing tree root; preserved.");
   var legacy=VisualCore.Find(Legacy);if(legacy&&!LegacyOwned(legacy,land.transform))throw new InvalidOperationException("Legacy tree root has unexpected content; preserved.");
   var bark=Mat("Bark",Texture("BarkV5.png",false),Color.white,false,.18f);var leaf=Mat("Broadleaf",Texture("LeavesV5.png",true),Color.white,true,.10f);var leaf2=Mat("BroadleafWarm",Texture("LeavesV5.png",true),new Color(.90f,1f,.80f),true,.10f);var silhouetteMat=Mat("SilhouetteLeaves",Texture("LeavesV5.png",true),new Color(.25f,.32f,.23f,1f),true,.02f);
   var wood=new Mesh[3,2];var foliage=new Mesh[3,2];for(int k=0;k<3;k++)for(int lod=0;lod<2;lod++){var w=new MeshData();var f=new MeshData();Shape(k,lod==1,w,f);string key=k+"_"+lod;wood[k,lod]=Cached("Wood_"+key,()=>w.Bake("Wood_"+key));foliage[k,lod]=Cached("Leaves_"+key,()=>f.Bake("Leaves_"+key));}
   var occupied=new HashSet<Vector2Int>();foreach(var grove in land.GetComponentsInChildren<MeshFilter>(false)){if(!grove.name.StartsWith("Grove_")||!grove.name.EndsWith("_Wood")||!grove.sharedMesh||!grove.sharedMesh.isReadable)continue;var verts=grove.sharedMesh.vertices;for(int j=0;j<verts.Length;j+=4){var p=grove.transform.TransformPoint(verts[j]);occupied.Add(new Vector2Int(Mathf.FloorToInt(p.x/5),Mathf.FloorToInt(p.z/5)));}}
   var positions=new List<Vector3>();var farPositions=new List<Vector3>();var rng=new System.Random(VisualCore.Settings().seed+501);Bounds terrainBounds;
   using(var sample=new GroundSampler()){
    terrainBounds=sample.Terrain;if(!sample.HasGuide)throw new InvalidOperationException("Railway route guide unavailable. Trees not generated.");
    var cells=new HashSet<Vector2Int>();foreach(var rail in GroundSampler.RailRenderers()){if(!rail.name.StartsWith("ENV_TRACK_"))continue;var mf=rail.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh||!mf.sharedMesh.isReadable)continue;var verts=mf.sharedMesh.vertices;int step=Mathf.Max(1,verts.Length/30000);for(int i=0;i<verts.Length;i+=step){var p=mf.transform.TransformPoint(verts[i]);cells.Add(new Vector2Int(Mathf.FloorToInt(p.x/24),Mathf.FloorToInt(p.z/24)));}}
    if(cells.Count==0)throw new InvalidOperationException("No readable ENV_TRACK route cells; refusing unsafe placement.");var shuffled=cells.OrderBy(c=>c.x).ThenBy(c=>c.y).OrderBy(c=>R(rng)).ToArray();int nearTarget=300, farTarget=150;
    for(int pass=0;pass<9&&(positions.Count<nearTarget||farPositions.Count<farTarget);pass++)foreach(var cell in shuffled){if(positions.Count>=nearTarget&&farPositions.Count>=farTarget)break;var center=new Vector3((cell.x+.5f)*24,0,(cell.y+.5f)*24);
      // near trees
      if(positions.Count<nearTarget){var d=Dir(R(rng)*Mathf.PI*2);float dist=28+R(rng)*90;var p=center+d*dist;float routeDistance=sample.RouteDistance(p.x,p.z);if(routeDistance>=26&&routeDistance<=120&&sample.SampleCover(p.x,p.z,out var hit,out var normal)&&normal.y>=.62f&&!occupied.Contains(new Vector2Int(Mathf.FloorToInt(hit.x/5),Mathf.FloorToInt(hit.z/5)))&&!positions.Any(q=>(new Vector2(q.x-hit.x,q.z-hit.z)).sqrMagnitude<110)){positions.Add(hit);}}
      // far silhouettes
      if(farPositions.Count<farTarget){var d=Dir(R(rng)*Mathf.PI*2);float dist=150+R(rng)*240;var p=center+d*dist;float routeDistance=sample.RouteDistance(p.x,p.z);if(routeDistance>=135&&routeDistance<=360&&sample.Sample(p.x,p.z,out var hit)&&!farPositions.Any(q=>(new Vector2(q.x-hit.x,q.z-hit.z)).sqrMagnitude<900)){farPositions.Add(hit);}}

    }
   }
   if(positions.Count<24)throw new InvalidOperationException("Too few safe tree positions: "+positions.Count+". Old trees preserved.");
   foreach(var n in new[]{Root,Legacy,SilhouetteRoot}){var g=VisualCore.Find(n);if(g&&(n==Root||n==Legacy||OwnedAuxRoot(g,land.transform)))Undo.DestroyObjectImmediate(g);} // clean replace after validation
   var root=VisualCore.NewRoot(Root,land.transform);root.transform.localPosition=Vector3.zero;root.transform.localRotation=Quaternion.identity;root.transform.localScale=Vector3.one;var crowns=new List<Transform>();int index=0;
   foreach(var pos in positions){int k=index%3;var g=Child("TXTree_"+index,root.transform);g.transform.position=pos-Vector3.up*.12f;g.transform.rotation=Quaternion.Euler(0,R(rng)*360,0);float height=index%10==0?16f+R(rng)*8f:(index%4==0?10f+R(rng)*5f:7f+R(rng)*6f);g.transform.localScale=Vector3.one*height;var hiWood=Render(g.transform,"DetailedBranches",wood[k,0],bark,true);var crown=Child("WindCrown",g.transform);var hiLeaf=Render(crown.transform,"LeafSprays",foliage[k,0],index%2==0?leaf:leaf2,true);crowns.Add(crown.transform);var loWood=Render(g.transform,"DistantTrunk",wood[k,1],bark,true);var loLeaf=Render(g.transform,"DistantCrown",foliage[k,1],index%2==0?leaf:leaf2,true);var lod=Undo.AddComponent<LODGroup>(g);lod.SetLODs(new[]{new LOD(.105f,new Renderer[]{hiWood,hiLeaf}),new LOD(.015f,new Renderer[]{loWood,loLeaf})});lod.RecalculateBounds();index++;}
   var silhouettes=VisualCore.NewRoot(SilhouetteRoot,land.transform);int si=0;foreach(var pos in farPositions){int k=si%3;var g=Child("TXSilhouette_"+si,silhouettes.transform);g.transform.position=pos-Vector3.up*.25f;g.transform.rotation=Quaternion.Euler(0,R(rng)*360,0);g.transform.localScale=Vector3.one*(14f+R(rng)*18f);var rw=Render(g.transform,"FarTrunk",wood[k,1],bark,false);var rl=Render(g.transform,"FarLeaves",foliage[k,1],silhouetteMat,false);var lod=Undo.AddComponent<LODGroup>(g);lod.SetLODs(new[]{new LOD(.008f,new Renderer[]{rw,rl})});lod.RecalculateBounds();si++;}
   var wind=Undo.AddComponent<TrainexTreeWind>(root);wind.crowns=crowns.ToArray();wind.driverCamera=cam.GetComponent<Camera>();VisualCore.SetDirty(wind);
   RebuildRocks();
   Debug.Log("TRAINEX Trees V12: clean regeneration; near trees="+index+", distant silhouettes="+si+", volcano belongs to Apply Sky; no physical cone generated. Big and tall trees mixed in, old owned environment roots replaced.");
  }
 }
}
