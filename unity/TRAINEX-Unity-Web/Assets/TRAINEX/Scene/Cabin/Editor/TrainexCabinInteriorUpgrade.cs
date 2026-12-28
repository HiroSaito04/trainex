using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainex.Modular {
 // TRAINEX_CABIN_INTERIOR_V32: textured satin-steel desk, normalized desk material slots.
 // TRAINEX_V32_1: desk-only compatibility repair; preserve existing footrest.
 public static class CabinInteriorUpgrade {
  internal const string Owner=VisualCore.Base+"Scene/Cabin/Generated/InteriorUpgradeV22";
  const string Old=VisualCore.Base+"Scene/Cabin/Generated/InteriorUpgradeV21/";
  const string Source=VisualCore.Base+"Models/TRAINEX_Cabin.glb";
  const string Data=VisualCore.Base+"Scene/Cabin/Editor/InteriorV22/";
  const string Lit="Universal Render Pipeline/Lit";
  [Serializable] sealed class Slot {public string name,profile;public bool uv;}
  [Serializable] sealed class Row {public string node,branch;public Slot[] slots;}
  [Serializable] sealed class Manifest {public Row[] rows;}
  [Serializable] sealed class Profile {public string name;public float rough,metal,bump,tile;public float[] color;}
  [Serializable] sealed class Profiles {public Profile[] profiles;}
  sealed class Work {public MeshRenderer r;public MeshFilter f;public Row row;public bool addition;}
  sealed class Counts {public int slots,restored,protectedSlots,skipped,mapped,scalar,meshes,extra,generatedVertices,already,duplicates;}
  static bool queued;
  public static void Apply()=>Queue("Full cabin interior upgrade V32",0);
  internal static void Matte()=>Queue("Selected matte cabin surfaces V27",1);
  internal static void Metal()=>Queue("Selected metal cabin surfaces V27",2);
  internal static void Glare()=>Queue("Cabin anti-glare V27",3);
  internal static void Repair()=>Queue("Cabin wall / sunlight caster audit V27",4);
  internal static void AuditOnly()=>Queue("Cabin read-only audit V27",5);
  static void Queue(string name,int mode){
   if(queued)return;if(!VisualCore.Ready()){Debug.LogWarning("TRAINEX: open only TRAINEX_DriverCab outside Play Mode.");return;}
   var selected=new HashSet<GameObject>(Selection.gameObjects);queued=true;
   EditorApplication.delayCall+=()=>{queued=false;if(!VisualCore.Ready())return;
    if(mode==5){Audit.CabinV22();return;}
    if((mode==1||mode==2)&&selected.Count==0){Debug.LogWarning("Select exact opaque interior mesh objects first.");return;}
    if(mode==0){
     int choice=EditorUtility.DisplayDialogComplex("TRAINEX cabin upgrade","Apply the reference neutral black satin-coated steel finish across verified desk panels. Preserve the silver footrest and all controls. Normalize desk slots and retain one micro-normal map. Local neutral reflections are available separately under Rendering. No automatic saving, building or asset deletion.","Apply shared desk material","Cancel","Full cabin upgrade");
     if(choice==1)return;int selectedMode=choice==0?6:0;VisualCore.Run(choice==0?"Shared desk V32":"Full cabin interior upgrade V32",()=>Run(selectedMode,selected));return;
    }
    if(!EditorUtility.DisplayDialog("TRAINEX "+name,"Apply the selected cabin operation. Structural desk surfaces use the shared desk command only. No automatic save or build.","Apply","Cancel"))return;
    VisualCore.Run(name,()=>Run(mode,selected));
   };
  }
  static T Load<T>(string name) where T:class {var a=global::Trainex.Modular.MaterialLibrary.Load<TextAsset>(Data+name);if(!a)throw new InvalidOperationException("Missing V22 data: "+name);var d=JsonUtility.FromJson<T>(a.text);if(d==null)throw new InvalidOperationException("Invalid V22 data: "+name);return d;}
  static Transform Root(){var g=VisualCore.Find("TRAINEX_Cabin_Source_GLTF");if(!g)throw new InvalidOperationException("Missing or duplicate imported cabin root.");return g.transform;}
  static bool Under(Transform t,Transform root,string branch){for(var p=t;p&&p!=root;p=p.parent)if(p.name==branch)return true;return false;}
  static bool IsOwner(Material m,string folder)=>m&&global::Trainex.Modular.MaterialLibrary.Logical(m).StartsWith(folder,StringComparison.Ordinal);
  static bool Solid(Material m){return m&&m.shader&&m.shader.isSupported&&m.renderQueue<2450&&m.GetTag("RenderType",false,"")!="Transparent"&&(!m.HasProperty("_Surface")||m.GetFloat("_Surface")<.5f)&&(!m.HasProperty("_AlphaClip")||m.GetFloat("_AlphaClip")<.5f)&&!m.IsKeywordEnabled("_ALPHATEST_ON")&&!m.IsKeywordEnabled("_EMISSION")&&!m.IsKeywordEnabled("_EMISSIVE")&&!m.IsKeywordEnabled("_TRANSMISSION");}
  static Material Unwrap(Material m,string folder){
   if(!IsOwner(m,folder))return m;string file=Path.GetFileNameWithoutExtension(global::Trainex.Modular.MaterialLibrary.Logical(m));var match=Regex.Match(file,@"^([0-9a-fA-F]{32})_(-?\d+)$");
   if(!match.Success||!long.TryParse(match.Groups[2].Value,out long id))return null;
   string p=AssetDatabase.GUIDToAssetPath(match.Groups[1].Value);if(string.IsNullOrEmpty(p))return null;
   foreach(var a in global::Trainex.Modular.MaterialLibrary.LoadAll(p).OfType<Material>())if(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(a,out string guid,out long local)&&local==id)return a;
   return null;
  }
  static string CleanName(string name){return name.StartsWith("TRAINEX_URP_",StringComparison.Ordinal)?name.Substring(12):name;}
  static bool Matches(Material m,Slot s,string node,int index){
   if(!m)return false;var identity=Unwrap(m,VisualCore.Base+"Scene/Cabin/Generated/AntiGlareV4/");if(identity&&CleanName(identity.name)==s.name)return true;
   // The measured V4 wall replacements have hashed names, but exact slot and owner are known.
   string p=global::Trainex.Modular.MaterialLibrary.Logical(m);if((node=="Cab_Shell_B"&&index==2||node=="WallField"&&index==0||node=="DoorFittings"&&index==0)&&p.StartsWith(VisualCore.Base+"Scene/Cabin/Generated/WallShadowRepairV4/"+node+"_",StringComparison.Ordinal))return true;
   return false;
  }
  static readonly Dictionary<string,string> Additional=new Dictionary<string,string>{
   {"Cabinet_Graphite","Powder"},{"Cabinet_Dark_Trim","Plastic"},{"Cabinet_Satin_Steel","Brushed"},{"Selector_Black_Handle","Rubber"},{"NameplateEdge","Powder"},{"VoiceFaceSilver","Brushed"},{"SpeakerRim","Powder"},{"SpeakerGraphite","Powder"},{"VoiceSilver_0","Brushed"}};
  static string ExtraProfile(Material m){if(!m)return "";string p=global::Trainex.Modular.MaterialLibrary.Logical(m);if(!p.StartsWith(VisualCore.Base+"CabPanelCompleteV3/",StringComparison.Ordinal)&&!p.StartsWith(VisualCore.Base+"CabAudioPanelUpgrade/",StringComparison.Ordinal))return "";return Additional.TryGetValue(m.name,out string r)?r:"";}
  static bool ExtraRoot(Transform t,Transform root){for(var p=t;p&&p!=root;p=p.parent)if(p.name=="TRAINEX_CabinPanelCompleteFix_V3"||p.name=="TRAINEX_AudioPanelUpgrade"||p.name=="TRAINEX_AudioPanelUpgrade_V2")return true;return false;}
  static List<Work> FindWork(Transform root){
   var rows=Load<Manifest>("CabinManifest.json").rows.ToDictionary(x=>x.node,StringComparer.Ordinal);var dynamicMeshes=new HashSet<MeshFilter>(VisualCore.All<global::Trainex.TrainexTmsDisplay>().Where(d=>d.originalScreenMesh).Select(d=>d.originalScreenMesh));var rs=root.GetComponentsInChildren<MeshRenderer>(true);var unique=rs.GroupBy(r=>r.name).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal);var list=new List<Work>();
   foreach(var r in rs){if(!r||!r.enabled||!r.gameObject.activeInHierarchy||r.forceRenderingOff||r.shadowCastingMode==ShadowCastingMode.ShadowsOnly)continue;var f=r.GetComponent<MeshFilter>();if(!f||!f.sharedMesh||dynamicMeshes.Contains(f))continue;
    if(rows.TryGetValue(r.name,out Row row)&&unique[r.name]==1&&Under(r.transform,root,row.branch)&&r.sharedMaterials.Length==row.slots.Length&&f.sharedMesh.subMeshCount==row.slots.Length)list.Add(new Work{r=r,f=f,row=row});
    else if(ExtraRoot(r.transform,root)&&r.sharedMaterials.Length==f.sharedMesh.subMeshCount)list.Add(new Work{r=r,f=f,addition=true});
   }return list.OrderByDescending(w=>DeskSurface(w)).ThenByDescending(w=>w.r.bounds.size.sqrMagnitude).ToList();
  }
  static bool HasOriginalMaps(Material m){foreach(string n in m.GetTexturePropertyNames())if(ExplicitTexture(m,n))return true;return false;}
  static bool Supported(Material m){if(!Solid(m))return false;return m.shader.name==Lit&&m.HasProperty("_BaseColor")&&m.HasProperty("_Metallic")&&m.HasProperty("_Smoothness")&&(!m.HasProperty("_WorkflowMode")||m.GetFloat("_WorkflowMode")>.5f)||m.shader.name.IndexOf("glTF-pbrMetallicRoughness",StringComparison.OrdinalIgnoreCase)>=0&&m.HasProperty("baseColorFactor")&&m.HasProperty("roughnessFactor")&&m.HasProperty("metallicFactor")&&(!m.HasProperty("transmissionFactor")||m.GetFloat("transmissionFactor")<.001f);}
  static bool Key(UnityEngine.Object o,out string k){k=null;if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string guid,out long id))return false;k=guid+"_"+id.ToString(CultureInfo.InvariantCulture);return true;}
  static Texture2D Map(Profile p,string channel){
   string path=Owner+"/Maps/"+p.name+"_"+channel+".png";return ImportMap(path,channel,256);
  }
  static Texture2D ImportMap(string path,string channel,int resolution){
   var imp=global::Trainex.Modular.MaterialLibrary.Importer(path) as TextureImporter;if(!imp)throw new InvalidOperationException("Missing procedural map: "+path);
   var type=channel=="Normal"?TextureImporterType.NormalMap:TextureImporterType.Default;bool srgb=channel=="Albedo";
   if(imp.textureType!=type||imp.sRGBTexture!=srgb||!imp.mipmapEnabled||imp.wrapMode!=TextureWrapMode.Repeat||imp.filterMode!=FilterMode.Trilinear||imp.anisoLevel!=4||imp.isReadable||imp.maxTextureSize!=resolution||imp.textureCompression!=TextureImporterCompression.Compressed||imp.alphaIsTransparency||imp.alphaSource!=(channel=="Mask"?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None)){imp.textureType=type;imp.sRGBTexture=srgb;imp.mipmapEnabled=true;imp.wrapMode=TextureWrapMode.Repeat;imp.filterMode=FilterMode.Trilinear;imp.anisoLevel=4;imp.isReadable=false;imp.maxTextureSize=resolution;imp.textureCompression=TextureImporterCompression.Compressed;imp.alphaIsTransparency=false;imp.alphaSource=channel=="Mask"?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;imp.SaveAndReimport();}
   var t=global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(path);if(!t)throw new InvalidOperationException("Texture import failed: "+path);return t;
  }
  static Material Finish(Material source,Profile p,float tile,bool mapped,bool restoreReceive){
   if(!Key(source,out string k))return null;string path=Owner+"/Materials/"+p.name+"/"+k+"_"+(mapped?Mathf.RoundToInt(tile*100).ToString(CultureInfo.InvariantCulture):"Scalar")+(restoreReceive?"_Receive":"")+".mat";
   var old=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);if(old)return old;
   bool urp=source.shader.name==Lit;var shader=Shader.Find(Lit);if(!shader||!shader.isSupported)throw new InvalidOperationException("URP Lit unavailable.");
   // Conversion is restricted to manifest-confirmed simple opaque glTF materials without maps or extensions.
   bool newFinish=p.name.StartsWith("V26_",StringComparison.Ordinal);var m=urp&&!newFinish?new Material(source):new Material(shader);
   m.name=source.name; // preserve runtime name-based identifiers
   if(!urp||newFinish){if(source.HasProperty("baseColorFactor"))m.SetColor("_BaseColor",source.GetColor("baseColorFactor"));else if(source.HasProperty("_BaseColor"))m.SetColor("_BaseColor",source.GetColor("_BaseColor"));if(source.HasProperty("_Cull"))m.SetFloat("_Cull",source.GetFloat("_Cull"));m.doubleSidedGI=source.doubleSidedGI;}
   if(p.color!=null&&p.color.Length==3){var c=new Color(p.color[0],p.color[1],p.color[2],1);m.SetColor("_BaseColor",c);if(m.HasProperty("_Color"))m.SetColor("_Color",c);}
   m.SetFloat("_Metallic",p.metal);m.SetFloat("_Smoothness",1-p.rough);m.SetFloat("_WorkflowMode",1);m.DisableKeyword("_SPECULAR_SETUP");
   if(m.HasProperty("_SpecularHighlights")){m.SetFloat("_SpecularHighlights",1);m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");}
   if(m.HasProperty("_EnvironmentReflections")){m.SetFloat("_EnvironmentReflections",Coated(p)?0:1);if(Coated(p))m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");else m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");}
   // Preserve existing shadow-receiver choice unless the separately verified sunlight-caster repair handles it.
   if(!urp&&source.HasProperty("_ReceiveShadows")&&source.GetFloat("_ReceiveShadows")<.5f){m.SetFloat("_ReceiveShadows",0);m.EnableKeyword("_RECEIVE_SHADOWS_OFF");}
   if(restoreReceive||newFinish){m.SetFloat("_ReceiveShadows",1);m.DisableKeyword("_RECEIVE_SHADOWS_OFF");}
   if(mapped){m.SetTexture("_BaseMap",Map(p,"Albedo"));m.SetTextureScale("_BaseMap",new Vector2(tile,tile));m.SetTextureOffset("_BaseMap",Vector2.zero);m.SetTexture("_BumpMap",Map(p,"Normal"));m.SetFloat("_BumpScale",p.bump);m.EnableKeyword("_NORMALMAP");var mask=Map(p,"Mask");m.SetTexture("_MetallicGlossMap",mask);m.SetFloat("_Smoothness",1);m.EnableKeyword("_METALLICSPECGLOSSMAP");m.SetFloat("_SmoothnessTextureChannel",0);m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");m.SetTexture("_OcclusionMap",mask);m.EnableKeyword("_OCCLUSIONMAP");m.SetFloat("_OcclusionStrength",.65f);}
   // No fake emissive tint, no changes to labels, indicators, or dynamic screen materials.
   return VisualCore.NewAsset(m,path);
  }
  static bool UVValid(Mesh mesh,int slot){if(!mesh.isReadable||!mesh.HasVertexAttribute(VertexAttribute.TexCoord0)||mesh.GetTopology(slot)!=MeshTopology.Triangles)return false;var uv=mesh.uv;var ids=mesh.GetIndices(slot);if(uv.Length!=mesh.vertexCount)return false;for(int i=0;i+2<ids.Length;i+=3){var a=uv[ids[i+1]]-uv[ids[i]];var b=uv[ids[i+2]]-uv[ids[i]];if(Mathf.Abs(a.x*b.y-a.y*b.x)>1e-9f)return true;}return false;}
  static float ExistingTile(Mesh mesh,Transform t,int slot,float repeat){var v=mesh.vertices;var uv=mesh.uv;var ids=mesh.GetIndices(slot);double world=0,area=0;for(int i=0;i+2<ids.Length;i+=3){int a=ids[i],b=ids[i+1],c=ids[i+2];var u=uv[b]-uv[a];var q=uv[c]-uv[a];float uvArea=Mathf.Abs(u.x*q.y-u.y*q.x);if(uvArea<1e-9f)continue;world+=Vector3.Cross(t.TransformVector(v[b]-v[a]),t.TransformVector(v[c]-v[a])).magnitude;area+=uvArea;}if(area<1e-9||world<1e-9)return 1;return Mathf.Clamp(Mathf.Round(Mathf.Sqrt((float)(world/area))*repeat*4)/4,.25f,96f);}
  static int Projection(Vector3 n){var a=new Vector3(Mathf.Abs(n.x),Mathf.Abs(n.y),Mathf.Abs(n.z));return a.x>=a.y&&a.x>=a.z?(n.x>=0?0:1):a.y>=a.z?(n.y>=0?2:3):(n.z>=0?4:5);}
  static Vector2 UV(Vector3 p,int axis){switch(axis){case 0:return new Vector2(-p.z,p.y);case 1:return new Vector2(p.z,p.y);case 2:return new Vector2(p.x,-p.z);case 3:return new Vector2(p.x,p.z);case 4:return new Vector2(p.x,p.y);default:return new Vector2(-p.x,p.y);}}
  static bool SamePositions(Mesh a,Mesh b,bool shell){if(!a||!b||!a.isReadable||!b.isReadable||a.subMeshCount!=b.subMeshCount)return false;var av=a.vertices;var bv=b.vertices;var an=a.normals;var bn=b.normals;if(an.Length!=av.Length||bn.Length!=bv.Length)return false;for(int s=0;s<a.subMeshCount;s++){var ai=a.GetIndices(s);var bi=b.GetIndices(s);int j=0;var seen=new HashSet<Vector3Int>();for(int i=0;i<ai.Length;i+=3){if(shell&&s==2){int x=ai[i],y=ai[i+1],z=ai[i+2];var k=x<=y&&x<=z?new Vector3Int(x,y,z):y<=x&&y<=z?new Vector3Int(y,z,x):new Vector3Int(z,x,y);if(!seen.Add(k))continue;}for(int c=0;c<3;c++){if(j>=bi.Length||!av[ai[i+c]].Equals(bv[bi[j]])||!an[ai[i+c]].Equals(bn[bi[j]]))return false;j++;}}if(j!=bi.Length)return false;}return true;}
  static Mesh MakeUV(Mesh source,Transform t,Counts count){
   if(!source.isReadable||source.blendShapeCount!=0||source.vertexCount>120000||!Key(source,out string k))return null;
   // Never discard additional vertex data or skinning. Only position + normal meshes qualify.
   if(source.GetVertexAttributes().Any(a=>a.attribute!=VertexAttribute.Position&&a.attribute!=VertexAttribute.Normal&&a.attribute!=VertexAttribute.Tangent&&a.attribute!=VertexAttribute.TexCoord0)||!source.HasVertexAttribute(VertexAttribute.Normal))return null;
   var s=t.lossyScale;s=new Vector3(Mathf.Abs(s.x),Mathf.Abs(s.y),Mathf.Abs(s.z));if(s.x<.0001f||s.y<.0001f||s.z<.0001f)return null;
   string path=Owner+"/Meshes/"+k+"_"+Mathf.RoundToInt(s.x*10000)+"_"+Mathf.RoundToInt(s.y*10000)+"_"+Mathf.RoundToInt(s.z*10000)+".asset";
   var existing=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(path);if(existing){if(!SamePositions(source,existing,false))throw new InvalidOperationException("Existing derived mesh differs from source; preserved: "+path);return existing;}if(count.meshes>=240||count.extra>=160000||count.generatedVertices>=310000)return null;
   var p=source.vertices;var n=source.normals;if(n.Length!=p.Length)return null;
   var verts=new List<Vector3>();var norms=new List<Vector3>();var uv=new List<Vector2>();var remap=new Dictionary<long,int>();var sub=new List<int[]>();
   for(int slot=0;slot<source.subMeshCount;slot++){if(source.GetTopology(slot)!=MeshTopology.Triangles)return null;var ids=source.GetIndices(slot);var result=new int[ids.Length];for(int i=0;i<ids.Length;i+=3){var cross=Vector3.Cross(Vector3.Scale(p[ids[i+1]]-p[ids[i]],s),Vector3.Scale(p[ids[i+2]]-p[ids[i]],s));int axis=Projection(cross);for(int j=0;j<3;j++){int original=ids[i+j];long key=(long)original*6+axis;if(!remap.TryGetValue(key,out int idx)){idx=verts.Count;remap.Add(key,idx);verts.Add(p[original]);norms.Add(n[original]);uv.Add(UV(Vector3.Scale(p[original]-source.bounds.center,s),axis));}result[i+j]=idx;}}sub.Add(result);}
   int extra=Mathf.Max(0,verts.Count-source.vertexCount);if(count.extra+extra>160000||count.generatedVertices+verts.Count>310000||verts.Count>180000)return null;
   var mesh=new Mesh{name=source.name,indexFormat=verts.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};mesh.SetVertices(verts);mesh.SetNormals(norms);mesh.SetUVs(0,uv);mesh.subMeshCount=sub.Count;for(int i=0;i<sub.Count;i++)mesh.SetIndices(sub[i],MeshTopology.Triangles,i,false);mesh.bounds=source.bounds;mesh.RecalculateTangents();
   // Verify every original triangle position and submesh index count before assigning the derived mesh.
   for(int i=0;i<sub.Count;i++){var a=source.GetIndices(i);var b=mesh.GetIndices(i);if(a.Length!=b.Length)throw new InvalidOperationException("UV topology count mismatch");for(int j=0;j<a.Length;j++)if(!p[a[j]].Equals(verts[b[j]]))throw new InvalidOperationException("UV vertex position mismatch");}
   count.meshes++;count.extra+=extra;count.generatedVertices+=mesh.vertexCount;return VisualCore.NewAsset(mesh,path);
  }
  static Mesh MakeShellUV(Mesh source,Transform t,Counts count){
   if(!source.isReadable||source.subMeshCount!=3||source.GetIndexCount(0)!=134781u||source.GetIndexCount(1)!=11193u||source.blendShapeCount!=0||!Key(source,out string k))return null;
   string src=global::Trainex.Modular.MaterialLibrary.Logical(source);if(src!=Source&&!src.StartsWith(VisualCore.Base+"Scene/Cabin/Generated/WallGeometry",StringComparison.Ordinal))return null;
   if(source.GetVertexAttributes().Any(a=>a.attribute!=VertexAttribute.Position&&a.attribute!=VertexAttribute.Normal&&a.attribute!=VertexAttribute.Tangent&&a.attribute!=VertexAttribute.TexCoord0&&a.attribute!=VertexAttribute.TexCoord1))return null;
   string path=Owner+"/Meshes/Shell_"+k+".asset";var existing=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(path);if(existing){if(!SamePositions(source,existing,true))throw new InvalidOperationException("Existing derived shell differs from source; preserved: "+path);return existing;}
   var p=source.vertices;var n=source.normals;var u=source.uv;var u1=source.uv2;var oldT=source.tangents;if(n.Length!=p.Length||u.Length!=p.Length||(u1.Length!=0&&u1.Length!=p.Length))return null;
   var verts=new List<Vector3>(p);var norms=new List<Vector3>(n);var uv=new List<Vector2>(u);var uv1=new List<Vector2>(u1);var remap=new Dictionary<long,int>();var ids=source.GetIndices(2);var result=new List<int>(ids.Length);var seen=new HashSet<Vector3Int>();var scale=t.lossyScale;scale=new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));
   for(int i=0;i<ids.Length;i+=3){int a=ids[i],b=ids[i+1],c=ids[i+2];var face=a<=b&&a<=c?new Vector3Int(a,b,c):b<=a&&b<=c?new Vector3Int(b,c,a):new Vector3Int(c,a,b);if(!seen.Add(face)){count.duplicates++;continue;}int axis=Projection(Vector3.Cross(Vector3.Scale(p[b]-p[a],scale),Vector3.Scale(p[c]-p[a],scale)));for(int j=0;j<3;j++){int orig=ids[i+j];long key=(long)orig*6+axis;if(!remap.TryGetValue(key,out int idx)){idx=verts.Count;remap.Add(key,idx);verts.Add(p[orig]);norms.Add(n[orig]);uv.Add(UV(Vector3.Scale(p[orig]-source.bounds.center,scale),axis));if(u1.Length>0)uv1.Add(u1[orig]);}result.Add(idx);}}
   int extra=verts.Count-p.Length;if(count.extra+extra>160000||count.generatedVertices+verts.Count>310000)return null;var mesh=new Mesh{name=source.name,indexFormat=IndexFormat.UInt32};mesh.SetVertices(verts);mesh.SetNormals(norms);mesh.SetUVs(0,uv);if(u1.Length>0)mesh.SetUVs(1,uv1);mesh.subMeshCount=3;for(int i=0;i<2;i++)mesh.SetIndices(source.GetIndices(i),MeshTopology.Triangles,i,false);mesh.SetIndices(result,MeshTopology.Triangles,2,false);mesh.bounds=source.bounds;mesh.RecalculateTangents();if(oldT.Length==p.Length){var tangent=mesh.tangents;Array.Copy(oldT,tangent,p.Length);mesh.tangents=tangent;}
   // Validate protected slots by index, position, normal and original UV channels.
   for(int i=0;i<2;i++)if(!source.GetIndices(i).SequenceEqual(mesh.GetIndices(i)))throw new InvalidOperationException("Protected exterior indices changed");
   var check=mesh.vertices;var checkN=mesh.normals;var checkUV=mesh.uv;var checkUV1=mesh.uv2;for(int i=0;i<p.Length;i++)if(!check[i].Equals(p[i])||!checkN[i].Equals(n[i])||!checkUV[i].Equals(u[i])||(u1.Length>0&&!checkUV1[i].Equals(u1[i])))throw new InvalidOperationException("Protected exterior vertex changed");
   count.meshes++;count.extra+=extra;count.generatedVertices+=mesh.vertexCount;return VisualCore.NewAsset(mesh,path);
  }
  static string Ref(UnityEngine.Object o)=>o?o.GetEntityId().ToString():"null";
  static string ScopeState(Transform root,List<Work> work){
   var allowed=new HashSet<Renderer>(work.Select(w=>(Renderer)w.r));var b=new System.Text.StringBuilder();
   foreach(var r in VisualCore.All<Renderer>().OrderBy(r=>Ref(r),StringComparer.Ordinal)){
    if(allowed.Contains(r))continue;
    if(r.transform.IsChildOf(root)&&(r.name=="TRAINEX_CabinOpaqueSunCasterV10"||r.name=="TRAINEX_WallShadowBackingV6"||r.name=="Cab_B_Glazing"||r.name=="Cab_A_Glazing"))continue;
    var f=r.GetComponent<MeshFilter>();b.Append(Ref(r)).Append('|').Append(r.enabled).Append('|').Append(r.gameObject.activeSelf).Append('|').Append(r.shadowCastingMode).Append('|').Append(r.receiveShadows).Append('|').Append(r.renderingLayerMask).Append('|').Append(r.reflectionProbeUsage).Append('|').Append(r.transform.localToWorldMatrix.ToString("F6")).Append('|').Append(f?Ref(f.sharedMesh):"-");foreach(var m in r.sharedMaterials)b.Append('|').Append(Ref(m));b.AppendLine();
   }
   foreach(var c in VisualCore.All<Camera>().OrderBy(c=>Ref(c),StringComparer.Ordinal))b.Append(Ref(c)).Append(c.transform.localToWorldMatrix.ToString("F6")).Append(EditorJsonUtility.ToJson(c));
   foreach(var l in VisualCore.All<Light>().OrderBy(l=>Ref(l),StringComparer.Ordinal)){if(l.transform.IsChildOf(root)&&l.transform.parent&&l.transform.parent.name=="TRAINEX_Modular_CabinLightingV4"&&(l.name=="Key"||l.name=="Fill"))continue;b.Append(Ref(l)).Append(l.transform.localToWorldMatrix.ToString("F6")).Append(EditorJsonUtility.ToJson(l));}
   foreach(var p in VisualCore.Pipelines().OrderBy(x=>Ref(x),StringComparer.Ordinal))b.Append(Ref(p)).Append(EditorJsonUtility.ToJson(p));
   b.Append(Ref(RenderSettings.skybox)).Append(Ref(RenderSettings.sun)).Append(RenderSettings.fog).Append(RenderSettings.fogColor).Append(RenderSettings.fogDensity).Append(RenderSettings.fogStartDistance).Append(RenderSettings.fogEndDistance).Append(RenderSettings.ambientMode).Append(RenderSettings.ambientIntensity).Append(RenderSettings.ambientSkyColor).Append(RenderSettings.ambientEquatorColor).Append(RenderSettings.ambientGroundColor).Append(RenderSettings.reflectionIntensity);
   // Shell's two exterior slots are not allowed to change even though the interior submesh is eligible.
   var shell=work.FirstOrDefault(w=>w.r.name=="Cab_Shell_B");if(shell!=null){var ms=shell.r.sharedMaterials;b.Append(Ref(ms[0])).Append(Ref(ms[1]));}
   return b.ToString();
  }
  static void VerifyScope(string before,Transform root,List<Work> work){if(before!=ScopeState(root,work))throw new InvalidOperationException("Exterior renderer/global/camera scope invariant changed; abort and undo scene operations.");Debug.Log("TRAINEX V22 scope check: non-target renderer references/settings, camera poses, other lights, URP assets and sampled global lighting/fog values unchanged.");}
  static void Run(int mode,HashSet<GameObject> selected){
   var root=Root();
   if(mode==6){var desks=FindDesk(root);var panels=desks.Where(w=>!Footrest(w)).ToList();string deskBefore=ScopeState(root,panels);ApplyDesk(root,desks,true);VerifyScope(deskBefore,root,panels);return;}
   var count=new Counts();var work=FindWork(root);if(work.Count==0)throw new InvalidOperationException("No verified interior meshes matched the archived cabin manifest.");
   var scopeWork=mode==0?work.Concat(FindDesk(root)).GroupBy(w=>w.r).Select(g=>g.First()).ToList():work;
   string before=ScopeState(root,scopeWork);if(mode==0)ApplyDesk(root,FindDesk(root),false);if(mode==4){RepairCasters(root);VerifyScope(before,root,scopeWork);Audit.CabinV22();return;}
   var profiles=Load<Profiles>("ProfilesV26.json").profiles.ToDictionary(p=>p.name,StringComparer.Ordinal);
   var reflectionTargets=new List<MeshRenderer>();bool caster=mode==0&&HasKnownCaster(root);
   foreach(var w in work){if(StructuralDesk(w))continue;if((mode==1||mode==2)&&!selected.Contains(w.r.gameObject))continue;var mats=w.r.sharedMaterials;var src=(Material[])mats.Clone();var chosen=new Profile[mats.Length];bool changed=false,allowUV=true;int eligible=0;
    for(int i=0;i<mats.Length;i++){
     // Never change the exterior shell slots, even when V21 altered them.
     if(w.r.name=="Cab_Shell_B"&&i!=2){allowUV=false;continue;}
     if(IsOwner(mats[i],Owner+"/Materials/V26_")||(!DeskSurface(w)&&IsOwner(mats[i],Owner+"/Materials/V25_")&&!IsOwner(mats[i],Owner+"/Materials/V25_Desk"))){count.already++;allowUV=false;continue;}
     bool fromV21=IsOwner(mats[i],Old);bool fromV22=IsOwner(mats[i],Owner+"/Materials/");
     var m=fromV21?Unwrap(mats[i],Old):fromV22?LegacySource(mats[i]):mats[i];if(!m){if(DeskSurface(w))Debug.LogWarning("TRAINEX V27 desk source could not be resolved: "+w.r.name+" "+global::Trainex.Modular.MaterialLibrary.Logical(mats[i]));count.skipped++;allowUV=false;continue;}src[i]=m;
     string role=ReferenceRole(w,i,w.addition?ExtraProfile(m):w.row.slots[i].profile);
     bool verified=w.addition?(ExtraRoot(w.r.transform,root)&&(global::Trainex.Modular.MaterialLibrary.Logical(m).StartsWith(VisualCore.Base+"CabPanelCompleteV3/",StringComparison.Ordinal)||global::Trainex.Modular.MaterialLibrary.Logical(m).StartsWith(VisualCore.Base+"CabAudioPanelUpgrade/",StringComparison.Ordinal))):(Matches(m,w.row.slots[i],w.r.name,i)||PrefabSlot(w,m,i));
     // Restore exact V21 source on verified protected slots; do not guess an unknown material identity.
     if(fromV21&&verified&&mode==0){mats[i]=m;changed=true;count.restored++;}
     if(!verified||string.IsNullOrEmpty(role)||role.StartsWith("Desk",StringComparison.Ordinal)||!profiles.TryGetValue((BlackRole(role)?"V26_":"V25_")+role,out Profile p)||(!Supported(m)&&!DeskCompatible(m,w,i))||HasOriginalMaps(m)){if(DeskSurface(w))Debug.LogWarning("TRAINEX V27 desk skipped: "+w.r.name+" slot="+i+" source="+m.name+" shader="+(m.shader?m.shader.name:"missing")+" verified="+verified+" actual maps="+HasOriginalMaps(m));count.protectedSlots++;if(!verified||HasOriginalMaps(m)||w.row!=null&&w.row.slots[i].uv)allowUV=false;continue;}
     if(mode==1&&p.metal>.1f||mode==2&&p.metal<.5f||mode==3&&p.rough<.5f)continue;
     chosen[i]=p;eligible++;
    }
    Mesh mesh=w.f.sharedMesh;bool metric=global::Trainex.Modular.MaterialLibrary.Logical(mesh).StartsWith(Owner+"/Meshes/",StringComparison.Ordinal);bool size=w.r.bounds.size.magnitude>=.10f;
    if(eligible>0&&w.r.name=="Cab_Shell_B"&&!metric&&mode!=3&&(!UVValid(mesh,2)||!mesh.HasVertexAttribute(VertexAttribute.Tangent))){var shellUV=MakeShellUV(mesh,w.f.transform,count);if(shellUV){Undo.RecordObject(w.f,"Interior shell UV mapping only");w.f.sharedMesh=shellUV;VisualCore.SetDirty(w.f);mesh=shellUV;metric=true;}}
    if(eligible>0&&size&&allowUV&&!metric&&mode!=3&&((w.r.name=="Steel_Foot_Rest_Plate")||!mesh.HasVertexAttribute(VertexAttribute.TexCoord0)||(w.row!=null&&w.row.slots.All(x=>!x.uv)&&Enumerable.Range(0,mesh.subMeshCount).All(i=>!UVValid(mesh,i))))){var derived=MakeUV(mesh,w.f.transform,count);if(derived){Undo.RecordObject(w.f,"Cabin UV mapping only");w.f.sharedMesh=derived;VisualCore.SetDirty(w.f);mesh=derived;metric=true;}}
    for(int i=0;i<mats.Length;i++){var p=chosen[i];if(p==null)continue;bool mapped=size&&mesh.isReadable&&mesh.HasVertexAttribute(VertexAttribute.Tangent)&&UVValid(mesh,i);float tile=mapped?(metric?p.tile:ExistingTile(mesh,w.f.transform,i,p.tile)):0;bool restore=DeskSurface(w)||caster&&global::Trainex.Modular.MaterialLibrary.Logical(src[i]).StartsWith(VisualCore.Base+"Scene/Cabin/Generated/WallShadowRepairV4/",StringComparison.Ordinal);var m=Finish(src[i],p,tile,mapped,restore);if(!m){count.skipped++;continue;}mats[i]=m;changed=true;count.slots++;if(DeskSurface(w))Debug.Log("TRAINEX V27 desk applied: "+w.r.name+" -> "+p.name+", UV mapped="+mapped+", color="+m.GetColor("_BaseColor"));if(mapped)count.mapped++;else count.scalar++;}
    if(changed){Undo.RecordObject(w.r,"Cabin material slots");w.r.sharedMaterials=mats;if(DeskSurface(w)&&chosen.Any(p=>p!=null)){w.r.receiveShadows=true;if(w.r.shadowCastingMode==ShadowCastingMode.Off)w.r.shadowCastingMode=ShadowCastingMode.On;}VisualCore.SetDirty(w.r);}
    if(w.r.name!="Cab_Shell_B"&&mats.All(m=>IsOwner(m,Owner+"/Materials/")))reflectionTargets.Add(w.r);
   }
   if(mode==0){RepairCasters(root,true);Lighting.CabinV22(root,work.Select(w=>w.r).ToList());Reflections.CabinV22(reflectionTargets);ReportDesk(FindDesk(root));}
   Debug.Log("TRAINEX Cabin V32: updated="+count.slots+", mapped="+count.mapped+", scalar="+count.scalar+", exact V21 sources restored="+count.restored+", previously upgraded="+count.already+", protected="+count.protectedSlots+", skipped="+count.skipped+", exact duplicate interior triangles removed="+count.duplicates+", new UV meshes="+count.meshes+", added vertices="+count.extra+", generated mesh vertices="+count.generatedVertices+". No scene auto-save, no exterior/global settings changed.");
   VerifyScope(before,root,scopeWork);Audit.CabinV22();
  }
  // Exact archived structural desk slots. Never classify the controls, labels or displays by a broad name substring.
  static readonly Dictionary<string,string> DeskRoles=new Dictionary<string,string>(StringComparer.Ordinal){
   {"Right_Table_Desk_Part_01.001","DeskSide"},
   {"Back_Table_Desk_Part_01","DeskBody"},
   {"Back_Table_Desk_Part_02","DeskBody"},
   {"DeskBody","DeskBody"},
   {"DeskBody_Front","DeskBody"},
   {"DeskBody_UnderCover","DeskBody"},
   {"Front_Display_Board","DeskPanel"},
   {"Hood","DeskTrim"},
   {"Hood_Cheek_01","DeskTrim"},
   {"Hood_Cheek_02","DeskTrim"},
   {"Left_Shelf_Table_Desk_Part","DeskTrim"},
   {"Left_Table_Desk_Part_02","DeskSide"},
   {"Left_Table","DeskTrim"},
   {"Mid_Table_Desk_Part","DeskTop"},
   {"Right_Table_Desk_Part_00","DeskSide"},
   {"Right_Table_Desk_Part_01","DeskSide"},
   {"Right_Table_Desk_Part_01.002","DeskSide"},
   {"Steel_Foot_Rest_Plate","Tread"},
   {"Left_Cabinet_Cover","DeskBody"},
   {"Left_Table_Desk_Part_02.002","DeskSide"},
   {"Left_Table_Desk_Part_02.003","DeskSide"}
  };
  static bool BlackRole(string role)=>role=="Tread"||role=="Desk"||role=="DeskTop"||role=="DeskSide"||role=="DeskBody"||role=="DeskTrim"||role=="DeskPanel";
  static bool Coated(Profile p)=>p.name.StartsWith("V26_Desk",StringComparison.Ordinal);
  static bool DeskSurface(Work w)=>w.row!=null&&w.row.slots.Length==1&&DeskRoles.ContainsKey(w.row.node);
  static string ReferenceRole(Work w,int slot,string role){
   if(w.row==null)return role;
   string n=w.row.node;
   if(DeskSurface(w))return DeskRoles[n];
   if(n=="SeatDriver"&&role=="Plastic")return "SeatPlastic";
   if((n=="BlindHousing"||n=="BlindHousing.001")&&role=="Plastic")return "Blind";
   return role;
  }
  // Match known plain GLB slots using actual prefab source identity as well as material names.
  // glTFast may generate hashed names. This fallback is exact, not a substring or color heuristic.
  static bool PrefabSlot(Work w,Material material,int slot){
   if(w.row==null||!material||string.IsNullOrEmpty(w.row.slots[slot].profile)&&!DeskSurface(w))return false;
   var original=PrefabUtility.GetCorrespondingObjectFromOriginalSource(w.r);
   if(!original||global::Trainex.Modular.MaterialLibrary.Logical(original)!=Source||original.name!=w.row.node)return false;
   var f=original.GetComponent<MeshFilter>();if(!f||!f.sharedMesh||global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh)!=Source||f.sharedMesh.subMeshCount!=w.row.slots.Length)return false;
   var live=w.f.sharedMesh;string path=global::Trainex.Modular.MaterialLibrary.Logical(live);
   if(live!=f.sharedMesh&&!path.StartsWith(Owner+"/Meshes/",StringComparison.Ordinal)&&!(w.r.name=="Cab_Shell_B"&&path.StartsWith(VisualCore.Base+"Scene/Cabin/Generated/WallGeometry",StringComparison.Ordinal)))return false;
   if(live!=f.sharedMesh&&w.r.name!="Cab_Shell_B"&&!SamePositions(f.sharedMesh,live,false))return false;
   var materials=original.sharedMaterials;if(slot>=materials.Length)return false;
   var source=Unwrap(material,VisualCore.Base+"Scene/Cabin/Generated/AntiGlareV4/");
   return source&&source==materials[slot]&&global::Trainex.Modular.MaterialLibrary.Logical(source)==Source;
  }
  static bool RealTexture(Texture t){if(!t)return false;string p=global::Trainex.Modular.MaterialLibrary.Logical(t);return !string.IsNullOrEmpty(p)?p!="Resources/unity_builtin_extra"&&p!="Library/unity default resources":t!=Texture2D.whiteTexture&&t!=Texture2D.blackTexture&&t!=Texture2D.grayTexture&&t.name!="Default-Normal";}
  static bool ExplicitTexture(Material m,string name){
   if(!m.HasProperty(name))return false;
   // Read serialized assignments so shader-default white/normal textures are not mistaken for custom maps.
   var a=new SerializedObject(m).FindProperty("m_SavedProperties.m_TexEnvs");
   if(a!=null&&a.isArray){for(int i=0;i<a.arraySize;i++){var e=a.GetArrayElementAtIndex(i);var k=e.FindPropertyRelative("first");var v=e.FindPropertyRelative("second.m_Texture");if(k!=null&&v!=null&&k.stringValue==name)return RealTexture(v.objectReferenceValue as Texture);}return false;}
   return RealTexture(m.GetTexture(name));
  }
  static bool DeskCompatible(Material m,Work w,int i){
   if(!DeskSurface(w)||!m||!Solid(m)||HasOriginalMaps(m))return false;
   var a=Unwrap(m,VisualCore.Base+"Scene/Cabin/Generated/AntiGlareV4/");if(!a)return false;
   string path=global::Trainex.Modular.MaterialLibrary.Logical(a);return (path==Source||path.StartsWith(VisualCore.Base+"Materials/",StringComparison.Ordinal))&&(a.shader.name==Lit||a.shader.name.IndexOf("glTF-pbrMetallicRoughness",StringComparison.OrdinalIgnoreCase)>=0)&&(Matches(m,w.row.slots[i],w.r.name,i)||PrefabSlot(w,m,i));
  }
  static Material LegacySource(Material m){
   // Recover the original GUID/local ID, not a clone of a clone. Never modify old generated assets.
   for(int depth=0;depth<4&&IsOwner(m,Owner+"/Materials/");depth++){
    foreach(string k in m.GetTexturePropertyNames()){
     if(!m.HasProperty(k))continue;var t=m.GetTexture(k);if(ExplicitTexture(m,k)&&!global::Trainex.Modular.MaterialLibrary.Logical(t).StartsWith(Owner+"/Maps/",StringComparison.Ordinal))return null;
    }
    string file=Path.GetFileNameWithoutExtension(global::Trainex.Modular.MaterialLibrary.Logical(m));
    var match=Regex.Match(file,@"(?:^|_)([0-9a-fA-F]{32})_(-?\d+)_(?:Scalar|\d+)(?:_Receive)?$");
    if(!match.Success||!long.TryParse(match.Groups[2].Value,out long id))return null;
    string p=AssetDatabase.GUIDToAssetPath(match.Groups[1].Value);if(string.IsNullOrEmpty(p))return null;
    Material found=null;foreach(var a in global::Trainex.Modular.MaterialLibrary.LoadAll(p).OfType<Material>())if(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(a,out string guid,out long local)&&local==id){found=a;break;}
    if(!found||found==m)return null;m=found;
   }
   return IsOwner(m,Owner+"/Materials/")?null:Unwrap(m,Old);
  }
  static bool HasKnownCaster(Transform root){return root.GetComponentsInChildren<MeshRenderer>(true).Any(r=>r.name=="TRAINEX_CabinOpaqueSunCasterV10"&&r.enabled&&r.gameObject.activeInHierarchy&&!r.forceRenderingOff&&r.transform.parent&&r.transform.parent.name=="Cab_Shell_B"&&r.transform.localPosition.sqrMagnitude<1e-10f&&Quaternion.Angle(r.transform.localRotation,Quaternion.identity)<.001f&&(r.transform.localScale-Vector3.one).sqrMagnitude<1e-10f&&r.GetComponent<MeshFilter>()&&global::Trainex.Modular.MaterialLibrary.Logical(r.GetComponent<MeshFilter>().sharedMesh)==VisualCore.Base+"Lighting/Shadows/Generated/WindowSunV10/OpaqueExterior.asset"&&r.sharedMaterials.Length==1&&global::Trainex.Modular.MaterialLibrary.Logical(Unwrap(r.sharedMaterial,Old))==VisualCore.Base+"Lighting/Shadows/Generated/WindowSunV10/OpaqueCaster.mat");}
  static void RepairCasters(Transform root,bool polishGlass=false){
   var shell=root.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Cab_Shell_B").ToArray();if(shell.Length!=1)return;
   var r=shell[0];int valid=0;var legacyBacking=new List<MeshRenderer>();
   foreach(var child in r.GetComponentsInChildren<MeshRenderer>(true)){
    if(child==r||!child.enabled||!child.gameObject.activeInHierarchy||child.transform.parent!=r.transform||child.transform.localPosition.sqrMagnitude>1e-10f||Quaternion.Angle(child.transform.localRotation,Quaternion.identity)>.001f||(child.transform.localScale-Vector3.one).sqrMagnitude>1e-10f)continue;
    var f=child.GetComponent<MeshFilter>();if(!f||!f.sharedMesh||child.sharedMaterials.Length!=1)continue;
    string mp=global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh),mat=global::Trainex.Modular.MaterialLibrary.Logical(child.sharedMaterial);
    bool v11=child.name=="TRAINEX_CabinOpaqueSunCasterV10"&&mp==VisualCore.Base+"Lighting/Shadows/Generated/WindowSunV10/OpaqueExterior.asset"&&mat==VisualCore.Base+"Lighting/Shadows/Generated/WindowSunV10/OpaqueCaster.mat";
    bool v6=child.name=="TRAINEX_WallShadowBackingV6"&&mp.StartsWith(VisualCore.Base+"Scene/Cabin/Generated/WallGeometryV6/",StringComparison.Ordinal)&&mat.StartsWith(VisualCore.Base+"Scene/Cabin/Generated/WallGeometryV6/",StringComparison.Ordinal);
    // V21 can also have cloned the caster material; restore only exact backed-up source.
    if(!v11&&!v6&&IsOwner(child.sharedMaterial,Old)){var orig=Unwrap(child.sharedMaterial,Old);if(orig){var p=global::Trainex.Modular.MaterialLibrary.Logical(orig);v11=child.name=="TRAINEX_CabinOpaqueSunCasterV10"&&mp==VisualCore.Base+"Lighting/Shadows/Generated/WindowSunV10/OpaqueExterior.asset"&&p==VisualCore.Base+"Lighting/Shadows/Generated/WindowSunV10/OpaqueCaster.mat";v6=child.name=="TRAINEX_WallShadowBackingV6"&&mp.StartsWith(VisualCore.Base+"Scene/Cabin/Generated/WallGeometryV6/",StringComparison.Ordinal)&&p.StartsWith(VisualCore.Base+"Scene/Cabin/Generated/WallGeometryV6/",StringComparison.Ordinal);if(v11||v6){Undo.RecordObject(child,"Restore known caster material");child.sharedMaterial=orig;VisualCore.SetDirty(child);}}}
    if(!v11&&!v6)continue;Undo.RecordObject(child,"Restore invisible cabin caster");child.shadowCastingMode=ShadowCastingMode.ShadowsOnly;child.receiveShadows=false;child.allowOcclusionWhenDynamic=false;child.lightProbeUsage=LightProbeUsage.Off;child.reflectionProbeUsage=ReflectionProbeUsage.Off;VisualCore.SetDirty(child);if(v11&&!child.forceRenderingOff)valid++;if(v6)legacyBacking.Add(child);
   }
   if(valid==1){foreach(var old in legacyBacking){Undo.RecordObject(old,"Retire redundant legacy cabin shadow caster");old.enabled=false;VisualCore.SetDirty(old);}Undo.RecordObject(r,"Restore V11 shell shadow separation");r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;VisualCore.SetDirty(r);Debug.Log("TRAINEX V22: verified V11 opaque shadow caster restored; visible shell no longer double-casts. Global sun untouched.");}else Debug.LogWarning("TRAINEX V22: no unique active V11 caster; shell casting preserved. Inspect sunlight leakage separately.");
   // Glazing is intentionally protected: a transparent windshield must not be forced to cast opaque shadows.
   foreach(var gr in root.GetComponentsInChildren<MeshRenderer>(true).Where(x=>x.name=="Cab_B_Glazing"||x.name=="Cab_A_Glazing")){var ms=gr.sharedMaterials;if(ms.Length!=2)continue;var pane=ms[0];if(IsOwner(pane,Old)){var orig=Unwrap(pane,Old);if(orig&&orig.name.StartsWith("TRAINEX_Glass_Visibility_Override",StringComparison.Ordinal)){Undo.RecordObject(gr,"Restore windshield source");ms[0]=orig;gr.sharedMaterials=ms;pane=orig;VisualCore.SetDirty(gr);}}if(pane&&pane.GetTag("RenderType",false,"")=="Transparent"){
     if(polishGlass&&pane.shader&&pane.shader.name==Lit&&pane.name.StartsWith("TRAINEX_Glass_Visibility_Override",StringComparison.Ordinal)&&!IsOwner(pane,Owner+"/")&&Key(pane,out string glassKey)){
      string dest=Owner+"/Glass/"+glassKey+".mat";var glass=global::Trainex.Modular.MaterialLibrary.Load<Material>(dest);if(!glass){glass=new Material(pane);glass.SetFloat("_Metallic",0);glass.SetFloat("_Smoothness",.86f);glass.SetShaderPassEnabled("ShadowCaster",false);glass=VisualCore.NewAsset(glass,dest);}Undo.RecordObject(gr,"Subtle dielectric windshield finish");ms[0]=glass;gr.sharedMaterials=ms;VisualCore.SetDirty(gr);
     }
     Undo.RecordObject(gr,"Transparent window shadow protection");gr.shadowCastingMode=ShadowCastingMode.Off;gr.receiveShadows=false;VisualCore.SetDirty(gr);}}
  }


  // V28: restore exact archived pre-retexture references, not a guessed recolor.
  const string SharedDeskPath=Owner+"/Materials/V32_SharedDesk/BlackSatinSteel.mat";
  const string V31DeskPath=Owner+"/Materials/V31_SharedDesk/BlackSatinSteel.mat";
  const string V30DeskPath=Owner+"/Materials/V30_SharedDesk/BlackSatinSteel.mat";
  const string DeskNormalPath=Owner+"/Maps/V32_Desk_Surface_Normal.png";
  const string TreadPath=Owner+"/Materials/V31_Footrest/SilverDiamondTread.mat";
  const string TreadNormalPath=Owner+"/Maps/V31_Tread_Normal.png";
  static bool Footrest(Work w)=>w.r.name=="Steel_Foot_Rest_Plate";
  const string V29DeskPath=Owner+"/Materials/V29_SharedDesk/BlackSatinSteel.mat";
  const string PreviousSharedDeskPath=Owner+"/Materials/V27_SharedDesk/BlackCoatedSteel.mat";
  static bool StructuralDesk(Work w)=>w.r.name=="TRAINEX_Cabinet_Cut_Face"||DeskRoles.ContainsKey(w.r.name)||V321NewDeskName(w.r.name);
  static bool V321NewDeskName(string n)=>n=="Center_Table_Desk_Part_01"||n=="Center_Table_Desk_Part_02"||n=="Left_Table_Desk_Part";
  static readonly Dictionary<long,string> OriginalDeskMaterials=new Dictionary<long,string>{
   {-8580863128654468936L,"6153e6492a0ac514bb705fe226f8ee73_2100000"},
   {-8077394387568159329L,"af6602a92e2676c4282200db9dc997fa_2100000"},
   {-6870492669289483467L,"39a05314b2e944f4293f1a76cc9b2c67_2100000"},
   {-6704698050752838439L,"39a05314b2e944f4293f1a76cc9b2c67_2100000"},
   {-5531937250440505443L,"c5afe5621e07f3c4ca1ed23100dc7c65_2100000"},
   {-5444620177830739747L,"c5afe5621e07f3c4ca1ed23100dc7c65_2100000"},
   {-5295927066522083587L,"964fabb59650f3943b6596357ae73bbe_2100000"},
   {-4527610973498563469L,"bd8008a6c8272bf41b4bbe29d8e7cd2b_-5732290778048017649"},
   {-4422736288907663719L,"4a4472773008cf24ea85750c108bdff5_2100000"},
   {-3063299871794190411L,"7fc4d5487c757ef4ab3b158f465a7667_2100000"},
   {-1837343791590735225L,"964fabb59650f3943b6596357ae73bbe_2100000"},
   {-1836553142185681512L,"dcaa1cda4c56cdb459595a7f0e75416e_2100000"},
   {-1647254743843723534L,"39a05314b2e944f4293f1a76cc9b2c67_2100000"},
   {-1628016901099801913L,"73f1619372153584abdf0980c9abd8ce_2100000"},
   {-1563132153497088551L,"964fabb59650f3943b6596357ae73bbe_2100000"},
   {-1332846657662357981L,"4bafc4c406357c64ca08ac5271462b7f_2100000"},
   {-522195015907592657L,"a7b35d5749fa76340a511178e0ef9bd5_2100000"},
   {-353618410579932571L,"dcaa1cda4c56cdb459595a7f0e75416e_2100000"},
   {318560228299515789L,"7fc4d5487c757ef4ab3b158f465a7667_2100000"},
   {389821050803885361L,"964fabb59650f3943b6596357ae73bbe_2100000"},
   {535180081113592655L,"39a05314b2e944f4293f1a76cc9b2c67_2100000"},
   {921377360923237029L,"39a05314b2e944f4293f1a76cc9b2c67_2100000"},
   {1211375995054201099L,"4bafc4c406357c64ca08ac5271462b7f_2100000"},
   {1728729137224878727L,"39a05314b2e944f4293f1a76cc9b2c67_2100000"},
   {2420133227337202619L,"162041935268bd04e84b47b54b4e0765_2100000"},
   {2612984989514140008L,"2fbed938e07560543872d9fe41123d15_2100000"},
   {2939793731481697901L,"38d388cb331319a4c9258f079153146c_2100000"},
   {2997649037659360389L,"909bd57a4616f564abee16928efb553d_2100000"},
   {3071661709116119578L,"235dd2f750ecbde488ee213f6853f9e1_2100000"},
   {3162563611960156690L,"667af2cfaf2dc1d41bcb7419268e37d7_2100000"},
   {3494246796463042911L,"39a05314b2e944f4293f1a76cc9b2c67_2100000"},
   {3658851426445033995L,"7fc4d5487c757ef4ab3b158f465a7667_2100000"},
   {3814778633671825831L,"7ea3598b49f9fc54d9c0ff7af9ffb477_2100000"},
   {4193231482649436967L,"a512e153b5a6bfc4981c0962d5a13673_2100000"},
   {4889469858533953485L,"39a05314b2e944f4293f1a76cc9b2c67_2100000"},
   {4902763059354175923L,"0e8b020b2608e3f45907a80cfc021180_2100000"},
   {5137831275687424826L,"83436003d715440488adb94b9a899959_2100000"},
   {5320143815355782663L,"13138a52a53e6c5419d8969a44d41b5a_2100000"},
   {5641450497509991111L,"4bafc4c406357c64ca08ac5271462b7f_2100000"},
   {6143066769067760503L,"14d54e1f7b0f9764996e30747819ed24_2100000"},
   {6588113213275034942L,"4bafc4c406357c64ca08ac5271462b7f_2100000"},
   {7042204881727784130L,"39a05314b2e944f4293f1a76cc9b2c67_2100000"},
   {7767986441008384202L,"7fc4d5487c757ef4ab3b158f465a7667_2100000"},
   {7956772789053625023L,"df59196e9ea4432408a823727ccbf1f1_2100000"},
   {9140784197230399477L,"38d388cb331319a4c9258f079153146c_2100000"}
  };
  static bool VisibleDesk(MeshRenderer r){
   return r&&r.enabled&&r.gameObject.activeInHierarchy&&!r.forceRenderingOff&&r.shadowCastingMode!=ShadowCastingMode.ShadowsOnly;
  }
  static bool DeskSlot(MeshRenderer r,HashSet<MeshFilter> displays,out MeshFilter f){
   f=r.GetComponent<MeshFilter>();
   if(!f||!f.sharedMesh||f.sharedMesh.subMeshCount!=1||displays.Contains(f))return false;
   var mats=r.sharedMaterials;
   // Extra slots on a one-submesh structural panel redraw that same surface.
   // Only accept opaque non-emissive materials; never flatten functional mixed slots.
   return mats.Length>0&&mats.All(m=>Solid(m));
  }
  static List<Work> FindDesk(Transform root){
   var rows=Load<Manifest>("CabinManifest.json").rows.Where(x=>DeskRoles.ContainsKey(x.node)&&x.slots.Length==1).ToArray();
   var all=root.GetComponentsInChildren<MeshRenderer>(true);
   var displays=new HashSet<MeshFilter>(VisualCore.All<global::Trainex.TrainexTmsDisplay>().Where(d=>d.originalScreenMesh).Select(d=>d.originalScreenMesh));
   var desks=new List<Work>();
   foreach(var row in rows){
    var candidates=all.Where(r=>VisibleDesk(r)&&r.name==row.node&&Under(r.transform,root,row.branch)).ToArray();
    if(candidates.Length!=1){Debug.LogWarning("TRAINEX V32 desk: "+row.node+" visible matches="+candidates.Length+" in "+row.branch+"; missing/hidden/ambiguous preserved.");continue;}
    var r=candidates[0];if(!DeskSlot(r,displays,out MeshFilter f)){Debug.LogWarning("TRAINEX V32 desk: protected or incompatible slot "+r.name);continue;}
    desks.Add(new Work{r=r,f=f,row=row});
   }
   // The three explicitly named, manually renamed panels shown in the latest hierarchy.
   foreach(var group in all.Where(r=>VisibleDesk(r)&&V321NewDeskName(r.name)&&
      (Under(r.transform,root,"Desk_Parts_and_Interior")||Under(r.transform,root,"Desk_Parts_and_Interior.001"))).GroupBy(r=>r.name)){
    if(group.Count()!=1){Debug.LogWarning("TRAINEX V32.1 ambiguous renamed desk panel: "+group.Key);continue;}
    var r=group.First();if(desks.Any(w=>w.r==r))continue;
    if(!DeskSlot(r,displays,out MeshFilter f)){Debug.LogWarning("TRAINEX V32.1 protected renamed panel: "+r.name);continue;}
    desks.Add(new Work{r=r,f=f,addition=true});
   }
   // The recess repair replaces the visible cabinet surface with this exact child. Its
   // parent can be disabled; identify the structural parent independently of visibility.
   foreach(var group in all.Where(r=>VisibleDesk(r)&&r.name=="TRAINEX_Cabinet_Cut_Face"&&r.transform.parent).GroupBy(r=>r.transform.parent)){
    var parent=group.Key;
    var row=rows.SingleOrDefault(x=>x.node==parent.name&&
       (Under(parent,root,x.branch)||
        (parent.name.StartsWith("Right_Table_Desk_Part_",StringComparison.Ordinal)&&
         (Under(parent,root,"Desk_Parts_and_Interior")||Under(parent,root,"Desk_Parts_and_Interior.001")))));
    if(row==null||group.Count()!=1){Debug.LogWarning("TRAINEX V32 unverified cabinet cut face under "+parent.name+"; preserved.");continue;}
    var r=group.First();if(!DeskSlot(r,displays,out MeshFilter f)){Debug.LogWarning("TRAINEX V32 incompatible cabinet cut face under "+parent.name);continue;}
    desks.Add(new Work{r=r,f=f,row=row,addition=true});
   }
   return desks;
  }
  static bool ContactDeskMesh(Mesh mesh){
   if(!mesh)return false;
   string path=global::Trainex.Modular.MaterialLibrary.Logical(mesh);
   return path.StartsWith(Owner+"/Meshes/V25Contact_",StringComparison.Ordinal)||path.StartsWith(Owner+"/Meshes/V26Contact_",StringComparison.Ordinal);
  }
  static Mesh EquivalentOriginalDesk(Work w){
   // V25/V26 contact meshes are actual MeshFilter replacements, not disposable overlays.
   // Revert only an identical ordered triangle stream (including source normals).
   if(w.addition||!ContactDeskMesh(w.f.sharedMesh))return null;
   var original=PrefabUtility.GetCorrespondingObjectFromOriginalSource(w.f);
   if(!original||!original.sharedMesh||global::Trainex.Modular.MaterialLibrary.Logical(original.sharedMesh)!=Source)return null;
   var mesh=original.sharedMesh;
   if(mesh.GetTopology(0)!=MeshTopology.Triangles||w.f.sharedMesh.GetTopology(0)!=MeshTopology.Triangles||!SamePositions(mesh,w.f.sharedMesh,false))return null;
   return mesh;
  }
  static Material V32Finish(string path,string name,Color color,float metal,float smooth,Texture2D normal,float tile,float bumpScale){
   var shader=Shader.Find(Lit);if(!shader||!shader.isSupported)throw new InvalidOperationException("URP Lit unavailable.");
   var existing=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);
   if(existing){
    if(existing.shader!=shader||Vector4.Distance((Vector4)existing.GetColor("_BaseColor"),(Vector4)color)>.001f||
       Mathf.Abs(existing.GetFloat("_Metallic")-metal)>.001f||Mathf.Abs(existing.GetFloat("_Smoothness")-smooth)>.001f||
       existing.GetFloat("_ReceiveShadows")<.5f||existing.GetFloat("_EnvironmentReflections")>.5f||
       !existing.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF")||existing.IsKeywordEnabled("_RECEIVE_SHADOWS_OFF")||
       existing.IsKeywordEnabled("_SPECULARHIGHLIGHTS_OFF")||existing.GetFloat("_SpecularHighlights")<.5f||
       !existing.GetShaderPassEnabled("ShadowCaster")||existing.GetTexturePropertyNames().Any(k=>k!="_BumpMap"&&ExplicitTexture(existing,k))||
       (normal?(existing.GetTexture("_BumpMap")!=normal||!existing.IsKeywordEnabled("_NORMALMAP")||
        Mathf.Abs(existing.GetFloat("_BumpScale")-bumpScale)>.001f||Vector2.Distance(existing.GetTextureScale("_BumpMap"),new Vector2(tile,tile))>.001f):
        (ExplicitTexture(existing,"_BumpMap")||existing.IsKeywordEnabled("_NORMALMAP"))))
     throw new InvalidOperationException("V32 finish differs from the owned configuration; preserved: "+path);
    return existing;
   }
   var m=new Material(shader){name=name,enableInstancing=true};
   m.SetColor("_BaseColor",color);m.SetFloat("_WorkflowMode",1);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);m.SetFloat("_SmoothnessTextureChannel",0);
   m.SetFloat("_Surface",0);m.SetFloat("_AlphaClip",0);m.SetFloat("_Cull",0);m.SetFloat("_ZWrite",1);m.SetFloat("_SrcBlend",1);m.SetFloat("_DstBlend",0);
   m.SetFloat("_ReceiveShadows",1);m.SetShaderPassEnabled("ShadowCaster",true);m.SetFloat("_SpecularHighlights",1);
   m.SetFloat("_EnvironmentReflections",0);
   foreach(var k in new[]{"_NORMALMAP","_METALLICSPECGLOSSMAP","_OCCLUSIONMAP","_EMISSION","_ALPHATEST_ON","_SURFACE_TYPE_TRANSPARENT","_SPECULAR_SETUP","_RECEIVE_SHADOWS_OFF","_SPECULARHIGHLIGHTS_OFF","_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"})m.DisableKeyword(k);
   m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
   if(normal){m.SetTexture("_BumpMap",normal);m.SetFloat("_BumpScale",bumpScale);m.SetTextureScale("_BumpMap",new Vector2(tile,tile));m.SetTextureOffset("_BumpMap",Vector2.zero);m.EnableKeyword("_NORMALMAP");}
   m.SetOverrideTag("RenderType","Opaque");m.renderQueue=2000;
   return VisualCore.NewAsset(m,path);
  }
  internal static MeshRenderer[] ReferenceCabinSurfaces(){var root=Root();return FindWork(root).Select(w=>w.r).Concat(FindDesk(root).Select(w=>w.r)).Distinct().ToArray();}
  internal static MeshRenderer[] ReferenceDeskPanels(){return FindDesk(Root()).Where(w=>!Footrest(w)).Select(w=>w.r).ToArray();}
  internal static Material ReferenceDeskFinish()=>MaterialLibrary.Load<Material>(SharedDeskPath);
  static Material SharedDeskMaterial(){
   var normal=ImportMap(DeskNormalPath,"Normal",256);
   var m=MaterialLibrary.Load<Material>(SharedDeskPath);
   if(!m)m=V32Finish(SharedDeskPath,"BlackSatinSteel",new Color32(37,37,37,255),.25f,.56f,normal,3f,.10f);
   if(!m||!m.shader||m.shader.name!=Lit||MaterialLibrary.Logical(m)!=SharedDeskPath||!AssetDatabase.IsMainAsset(m)||!Solid(m))throw new InvalidOperationException("Shared desk finish is not the verified owned opaque URP Lit material.");
   var targets=new HashSet<MeshRenderer>(ReferenceDeskPanels());
   if(VisualCore.All<Renderer>().Any(r=>r.sharedMaterials.Contains(m)&&(!(r is MeshRenderer mr)||!targets.Contains(mr))&&r.enabled&&r.gameObject.activeInHierarchy))throw new InvalidOperationException("BlackSatinSteel is used on a visible non-desk renderer. No finish edits made.");
   Undo.RecordObject(m,"Reference black satin coated steel");
   m.SetColor("_BaseColor",new Color32(37,37,37,255));if(m.HasProperty("_Color"))m.SetColor("_Color",new Color32(37,37,37,255));
   m.SetFloat("_Metallic",.25f);m.SetFloat("_Smoothness",.56f);m.SetFloat("_WorkflowMode",1f);m.DisableKeyword("_SPECULAR_SETUP");
   m.SetTexture("_BumpMap",normal);m.SetFloat("_BumpScale",.10f);m.SetTextureScale("_BumpMap",new Vector2(3f,3f));m.EnableKeyword("_NORMALMAP");
   m.SetFloat("_ReceiveShadows",1f);m.DisableKeyword("_RECEIVE_SHADOWS_OFF");m.SetShaderPassEnabled("ShadowCaster",true);
   m.SetFloat("_SpecularHighlights",1f);m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
   // Only enable the environment term when a neutral local reflection has explicitly been installed.
   bool refl=Reflections.HasCabinDeskProbe();m.SetFloat("_EnvironmentReflections",refl?1f:0f);if(refl)m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");else m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
   VisualCore.SetDirty(m);return m;
  }
  static Material FootrestMaterial(Work w){
   var mesh=w.f.sharedMesh;
   if(!UVValid(mesh,0)||!mesh.HasVertexAttribute(VertexAttribute.Tangent)){
    var mapped=MakeUV(mesh,w.f.transform,new Counts());
    if(mapped&&SamePositions(mesh,mapped,false)&&UVValid(mapped,0)&&mapped.HasVertexAttribute(VertexAttribute.Tangent)){
     Undo.RecordObject(w.f,"Footrest metric UV only");w.f.sharedMesh=mapped;VisualCore.SetDirty(w.f);mesh=mapped;
    }
   }
   bool valid=UVValid(mesh,0)&&mesh.HasVertexAttribute(VertexAttribute.Tangent);
   Texture2D normal=valid?ImportMap(TreadNormalPath,"Normal",256):null;
   float tile=valid?ExistingTile(mesh,w.f.transform,0,5f):1f;
   if(!valid)Debug.LogWarning("TRAINEX V32: footrest UV/tangent unavailable; using neutral silver scalar finish. Original mesh preserved.");
   string path=valid?TreadPath:Owner+"/Materials/V31_Footrest/SilverSteelScalar.mat";
   return V32Finish(path,valid?"SilverDiamondTread":"SilverSteelScalar",new Color32(160,160,160,255),.48f,.53f,normal,tile,.85f);
  }
  static void ApplyDesk(Transform root,List<Work> desks,bool allowCleanup){
   var panels=desks.Where(w=>!Footrest(w)).ToList();
   if(panels.Count==0)throw new InvalidOperationException("No verified visible desk panels found; no changes made.");
   var shared=SharedDeskMaterial();
   int changed=0,blocks=0,normalized=0;
   int foot=desks.Count(Footrest);
   // Do not revalidate, reimport or replace the existing silver footrest.
   foreach(var w in panels){
    var r=w.r;var mesh=w.f.sharedMesh;var mat=shared;
    int targetSlots=mesh?Mathf.Max(1,mesh.subMeshCount):1;
    var existing=r.sharedMaterials;if(existing==null)existing=new Material[0];
    bool slotMismatch=existing.Length!=targetSlots||existing.Any(m=>m!=mat);
    bool shadowMismatch=!r.receiveShadows||r.shadowCastingMode!=ShadowCastingMode.On;
    if(slotMismatch||shadowMismatch){
     Undo.RecordObject(r,"V32 desk finish and slot normalization");
     var list=Enumerable.Repeat(mat,targetSlots).ToArray();
     r.sharedMaterials=list;r.receiveShadows=true;r.shadowCastingMode=ShadowCastingMode.On;VisualCore.SetDirty(r);changed++;
     if(existing.Length!=targetSlots)normalized++;
    }
    if(r.HasPropertyBlock()){
     r.SetPropertyBlock(null);
     for(int i=0;i<targetSlots;i++)r.SetPropertyBlock(null,i);
     blocks++;
    }
    Debug.Log("TRAINEX V32 bound: "+(r.transform.parent?r.transform.parent.name+"/":"")+r.name+" | mesh="+w.f.sharedMesh.name+" | slots="+targetSlots+" | "+global::Trainex.Modular.MaterialLibrary.Logical(mat));
   }
   Debug.Log("TRAINEX V32.1: existing footrest left untouched (verified visible footrests="+foot+").");
   ReportDesk(desks);
   Debug.Log("TRAINEX V32: changed="+changed+", transient overrides cleared="+blocks+", normalized slot arrays="+normalized+", desk panels="+panels.Count+", footrests="+foot+". The desk uses one shared black satin-steel finish with a subtle microtexture with direct specular and shadow response. Environment reflections are enabled only with the explicitly installed neutral local probe.");
   var lights=VisualCore.All<Light>().Where(l=>l.enabled&&l.gameObject.activeInHierarchy&&l.shadows!=LightShadows.None).ToArray();
   if(lights.Length==0)Debug.LogWarning("TRAINEX V32: no active shadow-casting lights; actual shadows need an active light and URP shadow support.");
   else Debug.Log("TRAINEX V32 shadow-enabled lights: "+string.Join(", ",lights.Select(l=>l.name))+". Visual shadow contrast requires Game view verification.");
   if(allowCleanup)Debug.Log("TRAINEX: review and Save Scene, then use Material library / Audit or Archive unused materials. Automatic legacy deletion disabled.");
  }
  static void ReportDesk(List<Work> desks){
   var shared=global::Trainex.Modular.MaterialLibrary.Load<Material>(SharedDeskPath);var panels=desks.Where(w=>!Footrest(w)).ToList();
   int bound=panels.Count(w=>shared&&w.r.sharedMaterials!=null&&w.r.sharedMaterials.Length>0&&w.r.sharedMaterials.All(m=>m==shared)),shadows=desks.Count(w=>w.r.receiveShadows&&w.r.shadowCastingMode==ShadowCastingMode.On);
   int tread=desks.Count(w=>Footrest(w)&&w.r.sharedMaterial&&global::Trainex.Modular.MaterialLibrary.Logical(w.r.sharedMaterial)==TreadPath);
   int normalized=desks.Count(w=>w.f.sharedMesh&&w.r.sharedMaterials!=null&&w.r.sharedMaterials.Length==Mathf.Max(1,w.f.sharedMesh.subMeshCount));
   Debug.Log("TRAINEX V32 audit: shared textured black desk="+bound+"/"+panels.Count+", patterned silver footrests="+tread+"/"+desks.Count(Footrest)+", cast/receive="+shadows+"/"+desks.Count+", normalized slots="+normalized+"/"+desks.Count+", transient blocks="+desks.Count(w=>w.r.HasPropertyBlock())+". No fixed renderer count.");
  }
  internal static void ReadAudit(){
   if(!VisualCore.Ready())return;var root=Root();var work=FindWork(root);ReportDesk(FindDesk(root));int mats=0,mapped=0,invalid=0,missingUV=0,unknown=0,legacy=0,previousFinish=0,duplicateFaces=0,badNormals=0;long verts=0,triangles=0;var textures=new HashSet<Texture>();var seen=new HashSet<Mesh>();
   foreach(var w in work){var mesh=w.f.sharedMesh;verts+=mesh.vertexCount;for(int s=0;s<mesh.subMeshCount;s++)if(mesh.GetTopology(s)==MeshTopology.Triangles)triangles+=mesh.GetIndexCount(s)/3;
    if(seen.Add(mesh)&&mesh.isReadable){if(!mesh.HasVertexAttribute(VertexAttribute.Normal)||mesh.normals.Any(n=>float.IsNaN(n.x)||float.IsNaN(n.y)||float.IsNaN(n.z)||n.sqrMagnitude<.01f))badNormals++;}
    var ms=w.r.sharedMaterials;for(int i=0;i<ms.Length;i++){var m=ms[i];if(!m||!m.shader||!m.shader.isSupported){invalid++;continue;}if(IsOwner(m,Old))legacy++;if(!IsOwner(m,Owner+"/Materials/"))continue;mats++;if(global::Trainex.Modular.MaterialLibrary.Logical(m)==SharedDeskPath&&m.GetTexture("_BaseMap"))textures.Add(m.GetTexture("_BaseMap"));if(!IsOwner(m,Owner+"/Materials/V25_")&&!IsOwner(m,Owner+"/Materials/V26_")&&!IsOwner(m,Owner+"/Materials/V27_")&&!IsOwner(m,Owner+"/Materials/V29_")&&!IsOwner(m,Owner+"/Materials/V30_")&&!IsOwner(m,Owner+"/Materials/V31_")&&!IsOwner(m,Owner+"/Materials/V32_"))previousFinish++;if(m.IsKeywordEnabled("_NORMALMAP")&&ExplicitTexture(m,"_BumpMap")){mapped++;if(!UVValid(mesh,i)||!mesh.HasVertexAttribute(VertexAttribute.Tangent))missingUV++;foreach(var k in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap"}){var tx=m.GetTexture(k);if(tx)textures.Add(tx);}var ti=global::Trainex.Modular.MaterialLibrary.Importer(global::Trainex.Modular.MaterialLibrary.Logical(m.GetTexture("_BumpMap"))) as TextureImporter;if(!ti||ti.textureType!=TextureImporterType.NormalMap)invalid++;}if(m.GetFloat("_Metallic")<0||m.GetFloat("_Metallic")>1||m.GetFloat("_Smoothness")<0||m.GetFloat("_Smoothness")>1)invalid++;}
    if(!mesh.isReadable){unknown++;continue;}
    if(w.r.name=="Cab_Shell_B"||w.r.name=="DoorFittings"||w.r.name=="WallField"||w.r.name=="RearDoor"){
     // Exact duplicate triangle audit (same indices, cyclic winding). Near-coplanar intersections need live inspection.
     for(int s=0;s<mesh.subMeshCount;s++){if(w.r.name=="Cab_Shell_B"&&s!=2||mesh.GetTopology(s)!=MeshTopology.Triangles)continue;var ids=mesh.GetIndices(s);var keys=new HashSet<Vector3Int>();for(int j=0;j<ids.Length;j+=3){int a=ids[j],b=ids[j+1],c=ids[j+2];var k=a<=b&&a<=c?new Vector3Int(a,b,c):b<=a&&b<=c?new Vector3Int(b,c,a):new Vector3Int(c,a,b);if(!keys.Add(k))duplicateFaces++;}}
    }
   }
   long bytes=0;foreach(var t in textures)bytes+=(long)t.width*t.height*4*4/3;
   var runtime=VisualCore.Find("TRAINEX_Bridge");var control=runtime?runtime.GetComponent<global::Trainex.TrainexCabinRuntime>():null;int tms=VisualCore.All<global::Trainex.TrainexTmsDisplay>().Count(d=>d.originalScreenMesh&&d.originalArt&&d.unlitTemplate);
   Debug.Log("TRAINEX Cabin V32 audit: verified renderers="+work.Count+", owned cabin slots="+mats+", mapped="+mapped+", invalid material/import="+invalid+", missing UV/tangent="+missingUV+", invalid normals meshes="+badNormals+", exact duplicate wall triangles="+duplicateFaces+", unreadable meshes="+unknown+", remaining V21 slots="+legacy+", remaining V22/V23/V24 finishes="+previousFinish+", referenced vertices="+verts+", triangles="+triangles+", unique cabin textures="+textures.Count+", uncompressed mip estimate MiB="+(bytes/1048576.0).ToString("F2")+", runtime root="+(control&&control.sourceModelRoot)+", TMS configured="+tms+". Live light leaks, differently triangulated overlaps, draw calls and WebGL behavior require visual/profiler tests.");
  }
 }
}
