using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace Trainex.Modular {
 public static class Reflections {
  // TRAINEX_INTERIOR_V22_REFLECTIONS: preserve exterior probe influence and never capture the world each frame.
  internal static void CabinV22(System.Collections.Generic.List<MeshRenderer> targets){
   var root=VisualCore.Find("TRAINEX_Cabin_Source_GLTF");if(!root)return;int count=0;
   var probes=root.GetComponentsInChildren<ReflectionProbe>(true).Where(p=>p.enabled&&p.gameObject.activeInHierarchy&&p.mode!=UnityEngine.Rendering.ReflectionProbeMode.Realtime&&p.texture&&p.bounds.size.magnitude<12f).ToArray();
   foreach(var r in targets){if(r.probeAnchor||!probes.Any(p=>p.bounds.Contains(r.bounds.center)))continue;if(r.reflectionProbeUsage!=UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes){Undo.RecordObject(r,"Use existing localized reflection");r.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;VisualCore.SetDirty(r);count++;}}
   Debug.Log("TRAINEX V22: existing cabin reflection probes="+probes.Length+", interior receivers adjusted="+count+". No new world-influencing probe or realtime capture. Standard URP roughness-dependent Fresnel/sky reflections remain available.");
  }


  const string DeskProbeName="TRAINEX_CabinDeskReflection";
  const string NeutralCubePath=MaterialLibrary.Root+"Cabin/Lighting/Maps/NeutralDeskReflection.asset";
  internal static bool HasCabinDeskProbe(){var g=VisualCore.Find(DeskProbeName);var p=g?g.GetComponent<ReflectionProbe>():null;return p&&p.enabled&&p.gameObject.activeInHierarchy&&p.mode==ReflectionProbeMode.Custom&&p.customBakedTexture&&AssetDatabase.GetAssetPath(p.customBakedTexture)==NeutralCubePath;}
  internal static void ApplyCabinDesk(){EditorApplication.delayCall+=()=>{if(!VisualCore.Ready())return;if(!EditorUtility.DisplayDialog("TRAINEX local desk reflections","Use the existing studio cubemap as a neutral grayscale reflection approximation. One small custom probe moves with the cabin. No per-frame capture or global grade/sky changes. Nearby cabin surfaces may also sample this probe. Apply the reference shared desk finish first.","Apply","Cancel"))return;VisualCore.Run("Cabin desk reflections",CabinDeskCore);};}
  static void CabinDeskCore(){
   var root=VisualCore.Find("TRAINEX_Cabin_Source_GLTF");var bridge=VisualCore.Find("TRAINEX_Bridge");var runtime=bridge?bridge.GetComponent<global::Trainex.TrainexCabinRuntime>():null;
   if(!root||!runtime||!runtime.sourceModelRoot||!(root.transform==runtime.sourceModelRoot||root.transform.IsChildOf(runtime.sourceModelRoot)))throw new InvalidOperationException("Moving cabin root not verified.");
   var targets=CabinInteriorUpgrade.ReferenceDeskPanels();var mat=CabinInteriorUpgrade.ReferenceDeskFinish();if(targets.Length==0||!mat||targets.Any(r=>r.sharedMaterials.Any(m=>m!=mat)))throw new InvalidOperationException("Apply shared desk finish before reflections.");
   var desk=targets.FirstOrDefault(r=>r.name=="Center_Table_Desk_Part_02")??targets.FirstOrDefault(r=>r.name=="DeskBody")??targets.FirstOrDefault(r=>r.name=="Center_Table_Desk_Part_01");if(!desk)throw new InvalidOperationException("Central desk not verified.");
   var center=desk.bounds.center+Vector3.up*.18f;var area=new Bounds(center,new Vector3(.55f,.55f,.55f));
   if(VisualCore.All<Renderer>().Any(r=>r.enabled&&r.gameObject.activeInHierarchy&&!r.transform.IsChildOf(root.transform)&&r.bounds.Intersects(area)))throw new InvalidOperationException("Probe overlaps an external renderer; no reflection changes made.");
   var existing=VisualCore.Find(DeskProbeName);if(VisualCore.All<Transform>().Count(t=>t.name==DeskProbeName)>1||existing&&(existing.transform.parent!=runtime.sourceModelRoot||!existing.GetComponent<ReflectionProbe>()))throw new InvalidOperationException("Unknown desk reflection object preserved.");
   var cube=AssetDatabase.LoadAssetAtPath<Cubemap>(NeutralCubePath);
   if(!cube){var src=AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/TRAINEX/Settings/TRAINEX_Neutral_Studio_Reflection.asset");if(!src||!src.isReadable)throw new InvalidOperationException("Existing studio cubemap unavailable/readability disabled.");
    cube=new Cubemap(128,TextureFormat.RGBA32,true){name="NeutralDeskReflection",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
    try{for(int face=0;face<6;face++)for(int mip=0;mip<cube.mipmapCount;mip++){int sm=Mathf.Min(mip,src.mipmapCount-1),sw=Mathf.Max(1,src.width>>sm),dw=Mathf.Max(1,128>>mip);var old=src.GetPixels((CubemapFace)face,sm);if(old.Length!=sw*sw)throw new InvalidOperationException("Unexpected studio cubemap dimensions.");var px=new Color[dw*dw];for(int y=0;y<dw;y++)for(int x=0;x<dw;x++){var c=old[Mathf.Min(sw-1,y*sw/dw)*sw+Mathf.Min(sw-1,x*sw/dw)];float g=.2126f*c.r+.7152f*c.g+.0722f*c.b;px[y*dw+x]=new Color(g,g,g,1);}cube.SetPixels(px,(CubemapFace)face,mip);}cube.Apply(false,false);VisualCore.NewAsset(cube,NeutralCubePath);}catch{if(cube&&!AssetDatabase.Contains(cube))UnityEngine.Object.DestroyImmediate(cube);throw;}}
   var gobj=existing?existing:VisualCore.NewRoot(DeskProbeName,runtime.sourceModelRoot);Undo.RecordObject(gobj.transform,"Local desk reflection position");gobj.transform.position=center;gobj.transform.rotation=Quaternion.identity;VisualCore.SetDirty(gobj.transform);
   var probe=gobj.GetComponent<ReflectionProbe>();if(!probe)probe=Undo.AddComponent<ReflectionProbe>(gobj);Undo.RecordObject(probe,"Neutral local desk reflection");probe.mode=ReflectionProbeMode.Custom;probe.customBakedTexture=cube;probe.size=new Vector3(.55f,.55f,.55f);probe.center=Vector3.zero;probe.intensity=.38f;probe.importance=2;probe.boxProjection=false;probe.blendDistance=.1f;probe.enabled=true;VisualCore.SetDirty(probe);
   foreach(var r in targets){Undo.RecordObject(r,"Desk reflection anchor");r.probeAnchor=gobj.transform;r.reflectionProbeUsage=ReflectionProbeUsage.Simple;VisualCore.SetDirty(r);}
   Undo.RecordObject(mat,"Enable neutral desk reflection");mat.SetFloat("_EnvironmentReflections",1);mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");VisualCore.SetDirty(mat);
   Debug.Log("TRAINEX desk reflections: 128px grayscale custom cube, no realtime capture. This is a neutral studio approximation, not a baked cabin photograph. Inspect exterior train shell as well as desk; nearby surfaces can sample the probe.");
  }

 public static void Apply()=>VisualCore.Run("Reflections",ApplyCore);
 internal static void ApplyCore(){RenderSettings.defaultReflectionMode=DefaultReflectionMode.Skybox;RenderSettings.reflectionIntensity=.85f;RenderSettings.defaultReflectionResolution=128;DynamicGI.UpdateEnvironment();Debug.Log("TRAINEX reflections: sky environment; existing reflection probes untouched.");}
 }
}
