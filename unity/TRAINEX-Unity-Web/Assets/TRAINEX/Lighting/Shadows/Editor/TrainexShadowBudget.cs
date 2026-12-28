using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Trainex.Modular {
 // TRAINEX_WINDOW_SUNLIGHT_V11: the visible cabin meshes are never edited.
 internal static class ShadowBudget {
  const string CasterName="TRAINEX_CabinOpaqueSunCasterV10";
  const string Folder=VisualCore.Base+"Lighting/Shadows/Generated/WindowSunV10";
  const string MeshPath=Folder+"/OpaqueExterior.asset", MaterialPath=Folder+"/OpaqueCaster.mat";
  const string SourcePath=VisualCore.Base+"Models/TRAINEX_Cabin.glb";
  const string V6Folder=VisualCore.Base+"Scene/Cabin/Generated/WallGeometryV6/3fcd7869e2146f3690ab5d230b363956/";
  const string V8Path=VisualCore.Base+"Scene/Cabin/Generated/WallGeometryV8/aeba8567f49884a5d4ab2ea62779205e/Shell.asset";
  // Only explicit write commands call this method; read-only audits keep VisualCore.Pipelines().
  internal static UniversalRenderPipelineAsset[] WritablePipelines(){
   var original=VisualCore.Pipelines();
   if(original.Length==0)throw new InvalidOperationException("No URP pipeline assigned.");
   if(!original.Any(p=>global::Trainex.Modular.MaterialLibrary.Logical(p).StartsWith("Packages/",StringComparison.Ordinal)))return original;
   var graphics=global::Trainex.Modular.MaterialLibrary.LoadAll("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
   var quality=global::Trainex.Modular.MaterialLibrary.LoadAll("ProjectSettings/QualitySettings.asset").FirstOrDefault();
   if(!graphics||!quality)throw new InvalidOperationException("Cannot access project graphics/quality settings. Package assets will not be edited.");
   var gs=new SerializedObject(graphics);var qs=new SerializedObject(quality);
   var gp=gs.FindProperty("m_CustomRenderPipeline");var levels=qs.FindProperty("m_QualitySettings");
   if(gp==null||gp.propertyType!=SerializedPropertyType.ObjectReference||levels==null||!levels.isArray||levels.arraySize!=QualitySettings.names.Length)throw new InvalidOperationException("Unexpected graphics/quality settings layout; package assets preserved.");
   var refs=new List<SerializedProperty>{gp};
   for(int i=0;i<levels.arraySize;i++){
    var q=levels.GetArrayElementAtIndex(i).FindPropertyRelative("customRenderPipeline");
    if(q==null||q.propertyType!=SerializedPropertyType.ObjectReference)throw new InvalidOperationException("Unexpected quality pipeline slot; package assets preserved.");
    refs.Add(q);
   }
   var map=new Dictionary<UniversalRenderPipelineAsset,UniversalRenderPipelineAsset>();
   foreach(var slot in refs){
    var source=slot.objectReferenceValue as UniversalRenderPipelineAsset;
    if(!source||!global::Trainex.Modular.MaterialLibrary.Logical(source).StartsWith("Packages/",StringComparison.Ordinal)||map.ContainsKey(source))continue;
    string guid=global::Trainex.Modular.MaterialLibrary.GuidAt(global::Trainex.Modular.MaterialLibrary.Logical(source));
    if(string.IsNullOrEmpty(guid))throw new InvalidOperationException("Package pipeline GUID missing.");
    string path=VisualCore.Base+"Lighting/Shadows/Generated/ProjectURP/URP_"+guid+".asset";
    var local=global::Trainex.Modular.MaterialLibrary.Load<UniversalRenderPipelineAsset>(path);
    if(!local){local=UnityEngine.Object.Instantiate(source);local.name="TRAINEX project URP "+guid.Substring(0,8);VisualCore.NewAsset(local,path);}
    if(global::Trainex.Modular.MaterialLibrary.Logical(local)!=path)throw new InvalidOperationException("Local pipeline asset not verified.");
    map.Add(source,local);
   }
   foreach(var source in original)if(global::Trainex.Modular.MaterialLibrary.Logical(source).StartsWith("Packages/",StringComparison.Ordinal)&&!map.ContainsKey(source))throw new InvalidOperationException("Unmapped active package pipeline; no package edits permitted.");
   Undo.RecordObjects(new UnityEngine.Object[]{graphics,quality},"Use project-owned URP assets");
   foreach(var slot in refs)if(slot.objectReferenceValue is UniversalRenderPipelineAsset u&&map.TryGetValue(u,out var local))slot.objectReferenceValue=local;
   gs.ApplyModifiedProperties();qs.ApplyModifiedProperties();EditorUtility.SetDirty(graphics);EditorUtility.SetDirty(quality);
   var result=original.Select(u=>map.TryGetValue(u,out var local)?local:u).Distinct().ToArray();
   foreach(var u in result)RequireWritable(u);
   Debug.Log("TRAINEX Window Sun V11: project-owned URP assigned in Graphics and Quality settings; package source left untouched. Existing renderer data references retained.");
   return result;
  }
  static void RequireWritable(UniversalRenderPipelineAsset pipeline){if(!pipeline||!global::Trainex.Modular.MaterialLibrary.Logical(pipeline).StartsWith("Assets/",StringComparison.Ordinal))throw new InvalidOperationException("Refusing to change a non-project pipeline asset.");}
  internal static void Configure(UniversalRenderPipelineAsset pipeline,int level){
   RequireWritable(pipeline);
   pipeline.shadowDistance=new[]{35f,70f,105f,145f}[level];
   pipeline.mainLightShadowmapResolution=new[]{1024,2048,2048,4096}[level];
   pipeline.shadowCascadeCount=new[]{2,2,4,4}[level];
   if(VisualCore.Find(CasterName))ConfigureNear(pipeline);
  }
  // Narrow PCF penumbra; keep the shadow strength at 1. Higher resolution reduces both texel steps and filter width in world space.
  static void ConfigureNear(UniversalRenderPipelineAsset pipeline){
   RequireWritable(pipeline);Undo.RecordObject(pipeline,"Crisp filtered cabin sunlight shadows");
   bool mobile=pipeline.renderScale<=.85f;
   pipeline.mainLightShadowmapResolution=Mathf.Max(1024,pipeline.mainLightShadowmapResolution);
   pipeline.shadowDistance=Mathf.Max(15f,pipeline.shadowDistance);
   int c=mobile?2:4;pipeline.shadowCascadeCount=c;
   float first=Mathf.Clamp(4.5f/pipeline.shadowDistance,.02f,.36f);
   if(c==2)pipeline.cascade2Split=first;
   else pipeline.cascade4Split=new Vector3(first,Mathf.Max(first+.08f,.25f),.63f);
   var so=new SerializedObject(pipeline);
   var supported=so.FindProperty("m_MainLightShadowsSupported");var soft=so.FindProperty("m_SoftShadowsSupported");var filter=so.FindProperty("m_SoftShadowQuality");
   if(supported==null||supported.propertyType!=SerializedPropertyType.Boolean||soft==null||soft.propertyType!=SerializedPropertyType.Boolean||filter==null||filter.propertyType!=SerializedPropertyType.Enum)throw new InvalidOperationException("URP shadow properties unavailable.");
   supported.boolValue=true;soft.boolValue=true;
   string name=mobile?"Low":pipeline.mainLightShadowmapResolution>=4096?"High":"Medium";int index=Array.IndexOf(filter.enumNames,name);if(index<0)throw new InvalidOperationException("URP shadow filter quality unavailable: "+name);filter.enumValueIndex=index;
   var mode=so.FindProperty("m_MainLightRenderingMode");if(mode!=null&&mode.propertyType==SerializedPropertyType.Enum){int i=Array.IndexOf(mode.enumNames,"PerPixel");if(i>=0)mode.enumValueIndex=i;}
   so.ApplyModifiedProperties();VisualCore.SetDirty(pipeline);
   Debug.Log("TRAINEX Window Sun V11: "+pipeline.name+" atlas="+pipeline.mainLightShadowmapResolution+", first cascade="+(first*pipeline.shadowDistance).ToString("F2")+"m, cascades="+c+", narrow PCF="+name+". Outdoor distance retained.");
  }
  static Transform Node(Transform root,string name){var matches=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name==name).ToArray();if(matches.Length>1)throw new InvalidOperationException("Duplicate cabin object: "+name);return matches.Length==1?matches[0]:null;}
  static bool Identity(Transform t)=>t.localPosition.sqrMagnitude<1e-10f&&Quaternion.Angle(t.localRotation,Quaternion.identity)<.001f&&(t.localScale-Vector3.one).sqrMagnitude<1e-10f;
  static bool OpaqueMeshSlots(Mesh m){return m&&m.isReadable&&m.subMeshCount==3&&m.GetTopology(0)==MeshTopology.Triangles&&m.GetTopology(1)==MeshTopology.Triangles&&m.GetIndexCount(0)==134781u&&m.GetIndexCount(1)==11193u;}
  static void VerifyExterior(Mesh current,Mesh baseline){
   if(!OpaqueMeshSlots(current)||!OpaqueMeshSlots(baseline))throw new InvalidOperationException("Unexpected cabin shell exterior mesh; preserved.");
   var a=current.vertices;var b=baseline.vertices;
   for(int s=0;s<2;s++){var ai=current.GetIndices(s);var bi=baseline.GetIndices(s);for(int i=0;i<ai.Length;i++)if((a[ai[i]]-b[bi[i]]).sqrMagnitude>1e-10f)throw new InvalidOperationException("Current shell exterior differs from measured V6 surface; no caster installed.");}
  }
  // Keep precisely the two verified opaque exterior slots. No glass, no cavity cutter,
  // no visible interior triangles and no solid boxes across the window openings.
  static Mesh MakeCaster(Mesh source){
   var sv=source.vertices;var sn=source.normals;if(sn.Length!=sv.Length)throw new InvalidOperationException("Exterior normals unavailable");
   var v=new List<Vector3>();var n=new List<Vector3>();var tris=new List<int>();var remap=new Dictionary<int,int>();
   for(int s=0;s<2;s++)foreach(int old in source.GetIndices(s)){if(!remap.TryGetValue(old,out int index)){index=v.Count;remap.Add(old,index);v.Add(sv[old]);n.Add(sn[old]);}tris.Add(index);}
   var mesh=new Mesh{name="TRAINEX opaque exterior sunlight caster",indexFormat=v.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetTriangles(tris,0);mesh.RecalculateBounds();return mesh;
  }
  static Mesh CasterMesh(Mesh source){
   var expected=MakeCaster(source);var saved=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(MeshPath);
   if(saved){bool same=saved.isReadable&&saved.subMeshCount==1&&saved.vertexCount==expected.vertexCount&&saved.GetIndices(0).SequenceEqual(expected.GetIndices(0));if(same){var a=saved.vertices;var b=expected.vertices;var an=saved.normals;var bn=expected.normals;same=an.Length==bn.Length;for(int i=0;i<a.Length&&same;i++)same=(a[i]-b[i]).sqrMagnitude<1e-12f&&(an[i]-bn[i]).sqrMagnitude<1e-10f;}UnityEngine.Object.DestroyImmediate(expected);if(!same)throw new InvalidOperationException("Existing generated sun caster modified; preserved.");return saved;}
   return VisualCore.NewAsset(expected,MeshPath);
  }
  static Material CasterMaterial(){
   var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader||!shader.isSupported)throw new InvalidOperationException("URP Lit unavailable for opaque caster");
   var m=global::Trainex.Modular.MaterialLibrary.Load<Material>(MaterialPath);
   if(!m){m=new Material(shader){name="TRAINEX opaque sunlight caster"};m.SetColor("_BaseColor",Color.white);m.SetFloat("_Cull",0);m.SetFloat("_Surface",0);m.SetFloat("_AlphaClip",0);m.SetFloat("_ZWrite",1);m.SetOverrideTag("RenderType","Opaque");m.renderQueue=(int)RenderQueue.Geometry;m.SetShaderPassEnabled("ShadowCaster",true);return VisualCore.NewAsset(m,MaterialPath);}
   if(m.shader!=shader||m.GetFloat("_Cull")!=0||m.GetFloat("_Surface")!=0||m.GetFloat("_AlphaClip")!=0||m.IsKeywordEnabled("_ALPHATEST_ON")||m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")||!m.GetShaderPassEnabled("ShadowCaster"))throw new InvalidOperationException("Generated caster material modified; preserved.");return m;
  }
  static void CheckOwned(Transform node,Transform parent,string meshPath,string matPath){
   if(!node)return;var f=node.GetComponent<MeshFilter>();var r=node.GetComponent<MeshRenderer>();
   if(node.parent!=parent||!Identity(node)||node.childCount!=0||!f||!r||!f.sharedMesh||global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh)!=meshPath||r.sharedMaterials.Length!=1||!r.sharedMaterial||global::Trainex.Modular.MaterialLibrary.Logical(r.sharedMaterial)!=matPath||node.GetComponents<Component>().Any(c=>!c||(!(c is Transform)&&!(c is MeshFilter)&&!(c is MeshRenderer))))throw new InvalidOperationException("Unexpected content in generated shadow object; preserved: "+node.name);
  }
  static void Receive(Transform root,string name,int slot){
   var t=Node(root,name);var r=t?t.GetComponent<MeshRenderer>():null;if(!r)return;var mats=r.sharedMaterials;if(slot>=mats.Length||!mats[slot])return;var source=mats[slot];
   // Restore only explicit prior V4 shadow-disabled materials. Do not convert glTF or custom shaders.
   bool off=source.IsKeywordEnabled("_RECEIVE_SHADOWS_OFF")||(source.HasProperty("_ReceiveShadows")&&source.GetFloat("_ReceiveShadows")<.5f);
   if(off){string path=global::Trainex.Modular.MaterialLibrary.Logical(source);if(!path.StartsWith(VisualCore.Base+"Scene/Cabin/Generated/WallShadowRepairV4/",StringComparison.Ordinal)||source.shader.name!="Universal Render Pipeline/Lit"){Debug.LogWarning("TRAINEX Window Sun V10: custom shadow-disabled surface preserved: "+name+" slot "+slot);return;}
    string dest=Folder+"/Receive_"+name+"_"+global::Trainex.Modular.MaterialLibrary.DependencyHash(path)+".mat";var copy=global::Trainex.Modular.MaterialLibrary.Load<Material>(dest);
    if(!copy){copy=new Material(source);copy.SetFloat("_ReceiveShadows",1);copy.DisableKeyword("_RECEIVE_SHADOWS_OFF");VisualCore.NewAsset(copy,dest);}if(copy.IsKeywordEnabled("_RECEIVE_SHADOWS_OFF")||copy.GetFloat("_ReceiveShadows")<.5f)throw new InvalidOperationException("Generated receiving material modified: "+dest);
    Undo.RecordObject(r,"Restore opaque wall shadow reception");mats[slot]=copy;r.sharedMaterials=mats;VisualCore.SetDirty(r);
   }
   if(!r.receiveShadows){Undo.RecordObject(r,"Receive sunlight shadows");r.receiveShadows=true;VisualCore.SetDirty(r);}
  }
  internal static void RepairCabinSun(){
   var root=VisualCore.Find("TRAINEX_Cabin_Source_GLTF");var sunGo=VisualCore.Find("TRAINEX_Sun");var sun=sunGo?sunGo.GetComponent<Light>():null;var pipes=VisualCore.Pipelines();
   if(!root||!sun||sun.type!=LightType.Directional||pipes.Length==0)throw new InvalidOperationException("Unique cabin, directional sun and URP pipeline required");
   var shell=Node(root.transform,"Cab_Shell_B");var f=shell?shell.GetComponent<MeshFilter>():null;var r=shell?shell.GetComponent<MeshRenderer>():null;
   if(!f||!r||!f.sharedMesh||r.sharedMaterials.Length!=3||!shell.gameObject.activeInHierarchy||!r.enabled)throw new InvalidOperationException("Active three-slot cabin shell required.");
   var baseline=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(V6Folder+"Shell.asset");string current=global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh);
   if(current!=V6Folder+"Shell.asset"&&current!=V8Path&&current!=SourcePath&&!current.StartsWith(CabinInteriorUpgrade.Owner+"/Meshes/Shell_",StringComparison.Ordinal))throw new InvalidOperationException("Custom shell mesh preserved: "+current);
   if(!baseline||baseline.vertexCount!=111385)throw new InvalidOperationException("Measured V6 shell unavailable");VerifyExterior(f.sharedMesh,baseline);
   var existing=Node(root.transform,CasterName);var old=Node(root.transform,"TRAINEX_WallShadowBackingV6");
   CheckOwned(existing,shell,MeshPath,MaterialPath);CheckOwned(old,shell,V6Folder+"Backing.asset",V6Folder+"Backing.mat");
   var mesh=CasterMesh(baseline);var mat=CasterMaterial();
   // Explicitly opt out of the pipeline's potentially much larger inherited bias.
   Undo.RecordObject(sun,"Full-strength window sunlight");if(!sunGo.activeSelf){Undo.RecordObject(sunGo,"Restore sun");sunGo.SetActive(true);}sun.enabled=true;sun.shadows=LightShadows.Soft;sun.shadowStrength=1f;sun.shadowBias=.04f;sun.shadowNormalBias=.03f;sun.shadowNearPlane=.05f;VisualCore.SetDirty(sun);
   var data=sun.GetComponent<UniversalAdditionalLightData>();if(!data)data=Undo.AddComponent<UniversalAdditionalLightData>(sunGo);Undo.RecordObject(data,"Custom sunlight shadow bias");data.usePipelineSettings=false;data.softShadowQuality=SoftShadowQuality.UsePipelineSettings;VisualCore.SetDirty(data);RenderSettings.sun=sun;
   foreach(var p in WritablePipelines())ConfigureNear(p);
   if(!existing){var g=VisualCore.NewRoot(CasterName,shell);g.transform.localPosition=Vector3.zero;g.transform.localRotation=Quaternion.identity;g.transform.localScale=Vector3.one;existing=g.transform;Undo.AddComponent<MeshFilter>(g);Undo.AddComponent<MeshRenderer>(g);}
   var cf=existing.GetComponent<MeshFilter>();var cr=existing.GetComponent<MeshRenderer>();Undo.RecordObject(existing.gameObject,"Enable opaque caster");existing.gameObject.SetActive(true);existing.gameObject.layer=shell.gameObject.layer;
   Undo.RecordObject(cf,"Assign opaque exterior caster");cf.sharedMesh=mesh;VisualCore.SetDirty(cf);
   Undo.RecordObject(cr,"Shadow-only exterior caster");cr.sharedMaterial=mat;cr.enabled=true;cr.forceRenderingOff=false;cr.shadowCastingMode=ShadowCastingMode.ShadowsOnly;cr.receiveShadows=false;cr.allowOcclusionWhenDynamic=false;cr.lightProbeUsage=LightProbeUsage.Off;cr.reflectionProbeUsage=ReflectionProbeUsage.Off;cr.renderingLayerMask=r.renderingLayerMask;VisualCore.SetDirty(cr);
   // Remove redundant old backing only after the validated replacement is ready.
   bool removedOld=old!=null;if(old)Undo.DestroyObjectImmediate(old.gameObject);
   Undo.RecordObject(r,"Use dedicated opaque caster");r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;VisualCore.SetDirty(r);
   int hidden=0;foreach(string name in new[]{"CUT_Cab_Shell_B","CUT_Cab_Shell_B_Cavity"}){var t=Node(root.transform,name);var mf=t?t.GetComponent<MeshFilter>():null;var mr=t?t.GetComponent<MeshRenderer>():null;uint count=name.EndsWith("_Cavity",StringComparison.Ordinal)?78828u:7284u;if(mf&&mr&&mf.sharedMesh&&global::Trainex.Modular.MaterialLibrary.Logical(mf.sharedMesh)==SourcePath&&mf.sharedMesh.subMeshCount==1&&mf.sharedMesh.GetIndexCount(0)==count&&mr.enabled){Undo.RecordObject(mr,"Hide verified cutter");mr.enabled=false;VisualCore.SetDirty(mr);hidden++;}}
   // Transparent panes should not block the sun. Frames remain in the opaque shell.
   var glazing=Node(root.transform,"Cab_B_Glazing");var gr=glazing?glazing.GetComponent<MeshRenderer>():null;var gf=glazing?glazing.GetComponent<MeshFilter>():null;
   if(gr&&gf&&gf.sharedMesh&&global::Trainex.Modular.MaterialLibrary.Logical(gf.sharedMesh)==SourcePath&&gf.sharedMesh.subMeshCount==2&&gf.sharedMesh.GetIndexCount(0)==1596u&&gf.sharedMesh.GetIndexCount(1)==180u&&gr.sharedMaterials.Length==2&&gr.sharedMaterials[0]){var pane=gr.sharedMaterials[0];if(pane.GetTag("RenderType",false,"")=="Transparent"||(pane.HasProperty("_Surface")&&pane.GetFloat("_Surface")>.5f)){Undo.RecordObject(gr,"Allow sunlight through transparent panes");gr.shadowCastingMode=ShadowCastingMode.Off;VisualCore.SetDirty(gr);}else Debug.LogWarning("TRAINEX Window Sun V10: pane not verified transparent; existing glazing retained. Check glazing setup.");}
   Receive(root.transform,"Cab_Shell_B",2);Receive(root.transform,"DoorFittings",0);Receive(root.transform,"WallField",0);
   Debug.Log("TRAINEX Window Sun V11: one shadow-only opaque exterior, triangles="+(mesh.GetIndexCount(0)/3)+", original window apertures retained, old backing removed="+(removedOld?1:0)+", hidden cutters="+hidden+". Full-strength narrowly filtered sun; custom depth/normal bias 0.04/0.03. Visible geometry, cabin lights, colors, camera and outdoor sun intensity unchanged. Inspect Game view before saving.");
  }
 }
}
