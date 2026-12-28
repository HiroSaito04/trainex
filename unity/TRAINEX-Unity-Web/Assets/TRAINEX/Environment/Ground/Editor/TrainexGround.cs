using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
namespace Trainex.Modular {
 public static class Ground {
  // TRAINEX_GROUND_COVERAGE_V4: derived assets only. Original Terrain.asset and imported materials remain intact.
  internal const string SourceMesh=VisualCore.Base+"Landscape3D/Terrain.asset";
  const string OriginalMaterial=VisualCore.Base+"Landscape3D/Landscape.mat";
  internal const string Generated=VisualCore.Base+"Environment/Ground/Generated/CoverageV4";
  internal static MeshFilter Surface(){var land=VisualCore.Find("TRAINEX_Landscape3D");var t=land?land.transform.Find("Terrain"):null;var f=t?t.GetComponent<MeshFilter>():null;if(!f||!f.sharedMesh||!land.activeInHierarchy)throw new InvalidOperationException("Active tropical mesh terrain required. No other landscape changed.");return f;}
  public static void Apply()=>VisualCore.Run("Ground",ApplyCore);
  internal static string Key(params string[] parts){return Hash128.Compute(string.Join("|",parts)).ToString();}
  internal static float Noise(float x,float z,float scale,float shift){return Mathf.PerlinNoise(x/scale+shift,z/scale+shift*.671f);}
  internal static string Number(float x)=>x.ToString("R",CultureInfo.InvariantCulture);
  internal static string Vector(Vector3 v)=>Number(v.x)+","+Number(v.y)+","+Number(v.z);
  const string PreviousGenerated=VisualCore.Base+"Environment/Ground/Generated/CoverageV3";
  static bool OwnedGeneration(string path)=>path.StartsWith(Generated+"/",StringComparison.Ordinal)||path.StartsWith(PreviousGenerated+"/",StringComparison.Ordinal);
  internal static string Matrix(Transform t){var m=t.localToWorldMatrix;var s=new StringBuilder();for(int i=0;i<16;i++)s.Append(Number(m[i])).Append(';');return s.ToString();}
  // Biome weights: grass, moss, soil, rock. Continuous so there are no obvious texture parcel seams.
  internal static Vector4 Biome(float x,float z){
   float warp=(Noise(x,z,170,48)-.5f)*52f;
   float warp2=(Noise(x,z,105,91)-.5f)*44f;
   float broad=.56f*Noise(x+warp,z+warp2,96,14)+.44f*Noise(x,z,31,37);
   float damp=.55f*Noise(x-warp2,z+warp,118,77)+.45f*Noise(x,z,22,11);
   float hard=.58f*Noise(x,z,53,119)+.42f*Noise(x,z,15,68);
   float detail=.50f*Noise(x,z,11,7)+.50f*Noise(x,z,4.8f,53);
   float soil=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,.70f,broad));
   float rock=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.50f,.74f,hard))*Mathf.Lerp(.62f,1f,detail);
   soil*=1-rock*.82f;
   float moss=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.40f,.69f,damp))*(1-soil-rock);
   float grass=Mathf.Max(0,1-soil-rock-moss);
   float sum=grass+moss+soil+rock;
   return new Vector4(grass,moss,soil,rock)/Mathf.Max(.001f,sum);
  }
  internal static float CoverWeight(float x,float z){var b=Biome(x,z);return Mathf.Clamp01(b.x+b.y*.78f+b.z*.26f+b.w*.18f);}
  internal static void ApplyCore(){
   var f=Surface();var r=f.GetComponent<MeshRenderer>();if(!r||r.sharedMaterials.Length!=1)throw new InvalidOperationException("Unexpected terrain material slots");
   string meshPath=global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh),matPath=global::Trainex.Modular.MaterialLibrary.Logical(r.sharedMaterial);
   if(meshPath!=SourceMesh&&!OwnedGeneration(meshPath))throw new InvalidOperationException("Custom ground mesh preserved: "+meshPath);
   if(matPath!=OriginalMaterial&&matPath!=VisualCore.Base+"GeneratedFidelity/Landscape_Surface.mat"&&matPath!=VisualCore.Base+"Environment/Ground/Generated/Landscape.mat"&&!OwnedGeneration(matPath))throw new InvalidOperationException("Custom ground material preserved: "+matPath);
   var original=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(SourceMesh);var originalMat=global::Trainex.Modular.MaterialLibrary.Load<Material>(OriginalMaterial);var shader=Shader.Find("Universal Render Pipeline/Lit");
   if(!original||!original.isReadable||!originalMat||!shader)throw new InvalidOperationException("Original readable terrain or URP Lit missing.");
   if(f.GetComponents<Collider>().Length!=0)throw new InvalidOperationException("Ground has an authored collider; review before changing visual elevation.");
   var rails=GroundSampler.RailRenderers();var protection=new RailProtection(rails);
   var world=original.vertices.Select(v=>f.transform.TransformPoint(v)).ToArray();if(world.Length==0)throw new InvalidOperationException("Empty terrain mesh");
   var b=new Bounds(world[0],Vector3.zero);foreach(var p in world)b.Encapsulate(p);if(b.size.x<1||b.size.z<1)throw new InvalidOperationException("Invalid terrain bounds");
   string signature=Key("ground-v4.0",global::Trainex.Modular.MaterialLibrary.DependencyHash(SourceMesh).ToString(),Matrix(f.transform),GroundSampler.GeometryKey(rails));
   string folder=Generated+"/"+signature;
   string derivedPath=folder+"/TerrainRelief.asset",dest=folder+"/Landscape.mat";
   var derived=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(derivedPath);float maxRaise=0;
   if(!derived){
    var verts=new Vector3[world.Length];var uv=new Vector2[world.Length];
    for(int i=0;i<world.Length;i++){
     var p=world[i];float keep=protection.RaiseFactor(p);
     float macro=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.34f,.74f,Noise(p.x,p.z,58,23)));
     float ridge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.51f,.76f,Noise(p.x,p.z,18,69)))*.72f;
     float hummock=Mathf.Max(0,Noise(p.x,p.z,9,151)-.48f)*.72f;
     float h=keep*(macro*1.65f+ridge*.68f+hummock*.34f);
     maxRaise=Mathf.Max(maxRaise,h);uv[i]=new Vector2((p.x-b.min.x)/b.size.x,(p.z-b.min.z)/b.size.z);p.y+=h;verts[i]=f.transform.InverseTransformPoint(p);
    }
    derived=UnityEngine.Object.Instantiate(original);derived.name="TRAINEX ground relief V4";derived.vertices=verts;derived.uv=uv;derived.RecalculateNormals();derived.RecalculateTangents();derived.RecalculateBounds();VisualCore.NewAsset(derived,derivedPath);
   }
   var material=global::Trainex.Modular.MaterialLibrary.Load<Material>(dest);
   if(!material){
    var macro=LandscapeMap.Get(folder,"BiomeColor",2048,2048,true,false,false,(x,y)=>GroundColor(Mathf.Lerp(b.min.x,b.max.x,(x+.5f)/2048),Mathf.Lerp(b.min.z,b.max.z,(y+.5f)/2048)));
    var detail=LandscapeMap.Get(folder,"SeamlessGrain",256,256,false,false,true,(x,y)=>{float h=Micro(x,y);return new Color(h,h,h,1);});
    var normal=LandscapeMap.Get(folder,"SeamlessNormal",256,256,false,true,true,(x,y)=>{var n=new Vector3((Micro(x-1,y)-Micro(x+1,y))*3.2f,(Micro(x,y-1)-Micro(x,y+1))*3.2f,1).normalized;return new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);});
    material=new Material(shader){name="TRAINEX varied ground V4"};material.SetColor("_BaseColor",Color.white);material.SetTexture("_BaseMap",macro);material.SetFloat("_Metallic",0);material.SetFloat("_Smoothness",.08f);
    if(material.HasProperty("_DetailAlbedoMap")&&material.HasProperty("_DetailNormalMap")){
     material.SetTexture("_DetailAlbedoMap",detail);material.SetTexture("_DetailNormalMap",normal);material.SetTexture("_DetailMask",Texture2D.whiteTexture);material.SetFloat("_DetailAlbedoMapScale",.86f);material.SetFloat("_DetailNormalMapScale",.64f);material.SetTextureScale("_DetailAlbedoMap",new Vector2(b.size.x/5f,b.size.z/5f));material.EnableKeyword("_DETAIL_SCALED");
    }else Debug.LogWarning("TRAINEX Ground: detail properties unavailable; macro variety retained.");
    VisualCore.NewAsset(material,dest);
   }
   Undo.RecordObject(f,"Ground derived mesh");Undo.RecordObject(r,"Ground derived material");f.sharedMesh=derived;r.sharedMaterial=material;VisualCore.SetDirty(f);VisualCore.SetDirty(r);
   Debug.Log("TRAINEX Ground V4: regenerated terrain relief with higher undulation, blended grass/moss/soil/rock color, and seamless detail. Max relief raise="+maxRaise.ToString("F2")+"m. Apply Foliage next to resample the updated ground.");
  }
  static Color GroundColor(float x,float z){
   var w=Biome(x,z);float a=Noise(x,z,9,7),b=Noise(x,z,2.3f,53),c=Noise(x,z,17,88),d=Noise(x,z,4.7f,103);
   var grass=Color.Lerp(new Color(.22f,.33f,.12f),new Color(.44f,.51f,.25f),a);
   var moss=Color.Lerp(new Color(.18f,.26f,.12f),new Color(.34f,.38f,.18f),b);
   var soil=Color.Lerp(new Color(.28f,.22f,.14f),new Color(.50f,.41f,.27f),c);
   var rock=Color.Lerp(new Color(.34f,.33f,.29f),new Color(.57f,.55f,.49f),d);
   var color=grass*w.x+moss*w.y+soil*w.z+rock*w.w;color*=.88f+.22f*b;color.a=1;return color;
  }
  static float Micro(int x,int y){float u=2*Mathf.PI*x/256f,v=2*Mathf.PI*y/256f;return Mathf.Clamp01(.5f+.06f*Mathf.Sin(7*u+2*Mathf.Sin(3*v))+.055f*Mathf.Sin(11*v+2*Mathf.Sin(5*u))+.045f*Mathf.Sin(29*u+23*v)+.035f*Mathf.Sin(43*u-37*v)+.025f*Mathf.Sin(61*u+53*v));}
 }
 internal static class LandscapeMap {
  internal static Texture2D Get(string folder,string name,int width,int height,bool srgb,bool normal,bool repeat,Func<int,int,Color> pixel,bool alpha=false){
   string path=folder+"/"+name+".png";var old=global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(path);if(old)return old;if(global::Trainex.Modular.MaterialLibrary.Exists(path))throw new InvalidOperationException("Unimported texture preserved: "+path);
   VisualCore.Folder(folder);var t=new Texture2D(width,height,TextureFormat.RGBA32,false,true);
   try{var data=new Color32[width*height];for(int y=0;y<height;y++)for(int x=0;x<width;x++)data[y*width+x]=pixel(x,y);t.SetPixels32(data);t.Apply();global::Trainex.Modular.MaterialLibrary.WriteBytes(path,t.EncodeToPNG());}finally{UnityEngine.Object.DestroyImmediate(t);}   
   global::Trainex.Modular.MaterialLibrary.Import(path,ImportAssetOptions.ForceSynchronousImport);var imp=global::Trainex.Modular.MaterialLibrary.Importer(path) as TextureImporter;if(!imp)throw new InvalidOperationException("Texture import failed: "+path);
   imp.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;imp.sRGBTexture=srgb;imp.wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp;imp.mipmapEnabled=true;imp.isReadable=false;imp.maxTextureSize=Mathf.Max(width,height);imp.textureCompression=TextureImporterCompression.Compressed;imp.anisoLevel=4;imp.alphaSource=alpha?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;imp.alphaIsTransparency=alpha;if(alpha){imp.mipMapsPreserveCoverage=true;imp.alphaTestReferenceValue=.4f;}imp.SaveAndReimport();return global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(path);
  }
 }
}
