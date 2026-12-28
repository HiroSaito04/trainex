using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace Trainex.Modular {
 public static class Foliage {
  // TRAINEX_FOLIAGE_COVERAGE_V4. Regenerates owned foliage roots cleanly and fills both sides more aggressively.
  const string Name="TRAINEX_Modular_GroundCover",Legacy="TRAINEX_FidelityGroundCover",Folder=VisualCore.Base+"Environment/Foliage/Generated/CoverageV4";
  const string OldFolder=VisualCore.Base+"Environment/Foliage/Generated/",OldV2=VisualCore.Base+"GeneratedFidelity/";
  const string PreviousFolder=VisualCore.Base+"Environment/Foliage/Generated/CoverageV3";
  static bool OwnedGeneration(string path)=>path.StartsWith(Folder+"/",StringComparison.Ordinal)||path.StartsWith(PreviousFolder+"/",StringComparison.Ordinal);
  const float Tile=56f;
  public static void Apply()=>VisualCore.Run("Foliage",ApplyCore);
  sealed class TilePlan {public int x,z,n;public float x0,x1,z0,z1,near,weight;}
  static float R(System.Random r)=>(float)r.NextDouble();
  static bool Identity(Transform t)=>t.localPosition.sqrMagnitude<.000001f&&Quaternion.Angle(t.localRotation,Quaternion.identity)<.01f&&(t.localScale-Vector3.one).sqrMagnitude<.000001f;
  static bool Indexed(string name,string prefix)=>name.StartsWith(prefix,StringComparison.Ordinal)&&int.TryParse(name.Substring(prefix.Length),out int i)&&i>=0;
  static GameObject[] Existing(Transform land){var roots=VisualCore.All<Transform>().Where(t=>t.name==Name||t.name==Legacy).ToArray();foreach(var root in roots){
    if(root.parent!=land||!Identity(root)||root.GetComponents<Component>().Any(c=>!c||!(c is Transform)))throw new InvalidOperationException("Generated root has an unexpected parent, transform or component; preserved: "+root.name);
    bool legacy=root.name==Legacy;
    foreach(Transform c in root){var mf=c.GetComponent<MeshFilter>();var mr=c.GetComponent<MeshRenderer>();
     bool v2=legacy&&Indexed(c.name,"FidelityGrass_");bool old=!legacy&&Indexed(c.name,"GrassStrip_");bool current=!legacy&&System.Text.RegularExpressions.Regex.IsMatch(c.name,@"^CoverTile_\d+_\d+$");
     if(!Identity(c)||c.childCount!=0||!mf||!mf.sharedMesh||!mr||!(v2||old||current)||c.GetComponents<Component>().Any(a=>!a||(!(a is Transform)&&!(a is MeshFilter)&&!(a is MeshRenderer)&&!(current&&a is LODGroup))))throw new InvalidOperationException("Possible manual addition in ground cover; preserved: "+c.name);
     string mesh=global::Trainex.Modular.MaterialLibrary.Logical(mf.sharedMesh);bool valid=v2?mesh.StartsWith(OldV2+"Cover_",StringComparison.Ordinal):old?mesh.StartsWith(OldFolder+"Strip_",StringComparison.Ordinal):OwnedGeneration(mesh)&&mesh.EndsWith(".asset",StringComparison.Ordinal);
     if(!valid||mr.sharedMaterials.Length==0||mr.sharedMaterials.Any(m=>!m||!MaterialOwned(global::Trainex.Modular.MaterialLibrary.Logical(m),v2,old)))throw new InvalidOperationException("Custom or unknown ground-cover asset; preserved: "+c.name);
    }
   }return roots.Select(t=>t.gameObject).ToArray();}
  static bool MaterialOwned(string p,bool legacy,bool old)=>legacy?p==OldV2+"Grass.mat":old?p.StartsWith(OldFolder+"Grass_",StringComparison.Ordinal)&&p.EndsWith(".mat",StringComparison.Ordinal):OwnedGeneration(p)&&p.EndsWith("/GroundCover.mat",StringComparison.Ordinal);
  internal static void ApplyCore(){
   var ground=Ground.Surface();var land=ground.transform.parent;var old=Existing(land);var cfg=VisualCore.Settings();var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new InvalidOperationException("URP Lit missing");
   using(var sampler=new GroundSampler()){
    var b=sampler.Terrain;int nx=Mathf.CeilToInt(b.size.x/Tile),nz=Mathf.CeilToInt(b.size.z/Tile);if(nx<1||nz<1||nx*nz>3600)throw new InvalidOperationException("Terrain exceeds the bounded foliage tile budget.");
    int target=Mathf.Clamp(cfg.grassClumps,12000,52000)*4; // denser than V3, but still batched and tiled
    float nearRadius=Mathf.Clamp(cfg.grassWidth*3.2f,92,180);var plans=new List<TilePlan>();float sum=0;
    for(int z=0;z<nz;z++)for(int x=0;x<nx;x++){
     float x0=b.min.x+x*Tile,x1=Mathf.Min(b.max.x,x0+Tile),z0=b.min.z+z*Tile,z1=Mathf.Min(b.max.z,z0+Tile),cx=(x0+x1)*.5f,cz=(z0+z1)*.5f;
     float dist=sampler.RouteDistance(cx,cz);float near=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(nearRadius*.35f,nearRadius+65,dist));
     float biome=(Ground.CoverWeight(cx,cz)+Ground.CoverWeight(x0,z0)+Ground.CoverWeight(x1,z1)+Ground.CoverWeight(x0,z1)+Ground.CoverWeight(x1,z0))/5f;
     float weight=(x1-x0)*(z1-z0)*(.72f+biome*.78f)*(1+near*15f);sum+=weight;plans.Add(new TilePlan{x=x,z=z,x0=x0,x1=x1,z0=z0,z1=z1,near=near,weight=weight});
    }
    int assigned=0;foreach(var t in plans){t.n=Mathf.FloorToInt(target*t.weight/sum);assigned+=t.n;}foreach(var t in plans.OrderByDescending(t=>target*t.weight/sum-t.n).Take(target-assigned))t.n++;
    string groundPath=global::Trainex.Modular.MaterialLibrary.Logical(ground.sharedMesh);string signature=Ground.Key("foliage-v4.0",groundPath,global::Trainex.Modular.MaterialLibrary.DependencyHash(groundPath).ToString(),Ground.Matrix(ground.transform),Ground.Matrix(land),sampler.RailKey(),sampler.GuideKey(),cfg.seed.ToString(),target.ToString(),Ground.Number(nearRadius),Ground.Number(cfg.grassHeight));string generation=Folder+"/"+signature;
    var mat=MaterialFor(shader,generation);var chunks=new List<KeyValuePair<TilePlan,Mesh>>();int total=0,nearCount=0,farCount=0,left=0,right=0,attempted=0;float axisMid=sampler.Track.center.x;bool alongZ=sampler.Track.size.z>=sampler.Track.size.x;if(!alongZ)axisMid=sampler.Track.center.z;
    foreach(var t in plans){if(t.n==0)continue;var rng=new System.Random(unchecked(cfg.seed+t.x*73856093+t.z*19349663));var v=new List<Vector3>();var uv=new List<Vector2>();var normals=new List<Vector3>();var indices=new List<int>();int accepted=0;
     int cells=Mathf.Max(1,Mathf.CeilToInt(Mathf.Sqrt(t.n*1.7f)));var order=Enumerable.Range(0,cells*cells).ToArray();for(int i=order.Length-1;i>0;i--){int j=rng.Next(i+1);int temp=order[i];order[i]=order[j];order[j]=temp;}
     foreach(int cell in order){if(accepted>=t.n)break;attempted++;float x=Mathf.Lerp(t.x0,t.x1,(cell%cells+R(rng))/cells),z=Mathf.Lerp(t.z0,t.z1,(cell/cells+R(rng))/cells);float cover=Ground.CoverWeight(x,z);
      if(R(rng)>.22f+.78f*cover||!sampler.SampleCover(x,z,out var p,out var slope))continue;
      float h=Mathf.Clamp(cfg.grassHeight*2.5f,.52f,1.08f)*Mathf.Lerp(.68f,1.45f,R(rng));float width=Mathf.Lerp(1.30f,2.55f,R(rng))*Mathf.Lerp(1.20f,1f,t.near);bool leafy=R(rng)<.22f;if(leafy){h*=1.26f;width*=1.16f;}
      float theta=R(rng)*Mathf.PI;for(int q=0;q<2;q++){
       float a=theta+q*Mathf.PI*.5f;var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var n=land.InverseTransformDirection((Vector3.up+Vector3.Cross(d,Vector3.up)*.18f).normalized);var baseP=p-Vector3.up*.075f;int k=v.Count;
       var delta=d*width*.5f;delta.y=-(slope.x*delta.x+slope.z*delta.z)/Mathf.Max(.55f,slope.y);
       v.Add(land.InverseTransformPoint(baseP-delta));v.Add(land.InverseTransformPoint(baseP+delta));v.Add(land.InverseTransformPoint(baseP+delta+Vector3.up*h));v.Add(land.InverseTransformPoint(baseP-delta+Vector3.up*h));for(int j=0;j<4;j++)normals.Add(n);
       float u0=leafy?.516f:.016f,u1=leafy?.984f:.484f;uv.Add(new Vector2(u0,.015f));uv.Add(new Vector2(u1,.015f));uv.Add(new Vector2(u1,.985f));uv.Add(new Vector2(u0,.985f));indices.Add(k);indices.Add(k+1);indices.Add(k+2);indices.Add(k);indices.Add(k+2);indices.Add(k+3);
      }
      accepted++;total++;if(t.near>.25f)nearCount++;else farCount++;if((alongZ?x:z)<axisMid)left++;else right++;
     }
     if(accepted==0)continue;string path=generation+"/Tile_"+t.x+"_"+t.z+".asset";var mesh=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(path);
     if(mesh){if(mesh.vertexCount!=v.Count||mesh.GetIndexCount(0)!=(uint)indices.Count)throw new InvalidOperationException("Existing generated mesh does not match deterministic budget: "+path);} 
     else{mesh=new Mesh{name="Ground cover tile "+t.x+"_"+t.z,indexFormat=v.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};mesh.SetVertices(v);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();VisualCore.NewAsset(mesh,path);}chunks.Add(new KeyValuePair<TilePlan,Mesh>(t,mesh));
    }
    if(total<Mathf.Max(2000,target/4)||left==0||right==0)throw new InvalidOperationException("Insufficient valid foliage coverage ("+total+", across route-axis halves "+left+"/"+right+"). Existing cover kept. Inspect terrain and railway exclusion bounds.");
    foreach(var root in old)Undo.DestroyObjectImmediate(root);var holder=VisualCore.NewRoot(Name,land);holder.transform.localPosition=Vector3.zero;holder.transform.localRotation=Quaternion.identity;holder.transform.localScale=Vector3.one;
    foreach(var chunk in chunks){var t=chunk.Key;var go=new GameObject("CoverTile_"+t.x+"_"+t.z);Undo.RegisterCreatedObjectUndo(go,"Ground cover tile");go.transform.SetParent(holder.transform,false);go.AddComponent<MeshFilter>().sharedMesh=chunk.Value;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;var lod=go.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(t.near>.25f?.075f:.10f,new Renderer[]{renderer})});lod.RecalculateBounds();}
    Debug.Log("TRAINEX Foliage V4: clean replace of legacy/owned cover; clumps="+total+"/"+target+", near="+nearCount+", field="+farCount+", route-axis halves="+left+"/"+right+", tiles="+chunks.Count+", triangles="+(total*4)+", attempted samples="+attempted+". Original trees/manual objects untouched.");
   }
  }
  static Material MaterialFor(Shader shader,string folder){string path=folder+"/GroundCover.mat";var old=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);if(old)return old;var pixels=TuftAtlas();var tex=LandscapeMap.Get(folder,"TuftAtlas",512,256,true,false,false,(x,y)=>pixels[y*512+x],true);var m=new Material(shader){name="TRAINEX grass and weeds V4"};m.SetTexture("_BaseMap",tex);m.SetColor("_BaseColor",Color.white);m.SetFloat("_Metallic",0);m.SetFloat("_Smoothness",.02f);m.SetFloat("_Cull",0);m.SetFloat("_Surface",0);m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.4f);m.EnableKeyword("_ALPHATEST_ON");m.SetOverrideTag("RenderType","TransparentCutout");m.renderQueue=(int)RenderQueue.AlphaTest;m.enableInstancing=true;return VisualCore.NewAsset(m,path);}  
  static Color[] TuftAtlas(){var pixels=new Color[512*256];for(int i=0;i<pixels.Length;i++)pixels[i]=new Color(.28f,.39f,.15f,0);var rng=new System.Random(93215);
   for(int variant=0;variant<2;variant++){int offset=variant*256;for(int blade=0;blade<42;blade++){float root=Mathf.Lerp(40,216,R(rng)),height=Mathf.Lerp(84,236,R(rng)),bend=Mathf.Lerp(-76,76,R(rng)),width=Mathf.Lerp(3.5f,10.5f,R(rng));if(variant==1&&blade%4==0)width*=2.9f;
     var dark=Color.Lerp(new Color(.18f,.32f,.10f),new Color(.37f,.44f,.19f),R(rng));var tip=Color.Lerp(new Color(.35f,.48f,.16f),new Color(.58f,.60f,.30f),R(rng));
     for(int y=7;y<Mathf.Min(249,7+height);y++){float t=(y-7)/height;float cx=root+bend*t*t;float half=width*(1-t)*(.65f+.35f*Mathf.Sin(t*Mathf.PI));if(variant==1&&blade%4==0)half=width*Mathf.Sin(Mathf.PI*(.08f+.92f*t));var color=Color.Lerp(dark,tip,t*.82f);
      int min=Mathf.Max(8,Mathf.FloorToInt(cx-half)),max=Mathf.Min(247,Mathf.CeilToInt(cx+half));for(int x=min;x<=max;x++){float edge=Mathf.Clamp01(half-Mathf.Abs(x-cx)+.5f);if(edge<.05f)continue;var c=color;c.a=edge;int idx=y*512+offset+x;if(c.a>=pixels[idx].a)pixels[idx]=c;}
     }
   }}return pixels;
  }
 }
}
