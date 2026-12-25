using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace Trainex.Modular {
 public static class Lighting {
  static bool queued;
  public static void Apply(){
   if(queued)return; queued=true;
   EditorApplication.delayCall+=()=>{queued=false;if(!VisualCore.Ready())return;
    int choice=EditorUtility.DisplayDialogComplex("TRAINEX cabin sunlight", "Repair window sunlight only: preserve existing cabin lights, daylight color and geometry; replace the old shadow backing with one opaque exterior-shell shadow caster, use full-strength crisp sunlight with narrow shadow filtering and a sharper near cascade. Move pipeline settings to project-owned assets. Exterior sunlight uses the same filter. No automatic save or build.", "Repair window sunlight", "Cancel", "Apply full lighting");
    if(choice==0)VisualCore.Run("Cabin window sunlight",ShadowBudget.RepairCabinSun);
    else if(choice==2)ApplyFull();
   };
  }
  static void ApplyFull(){
   if(!VisualCore.Ready()){Debug.LogWarning("TRAINEX: open TRAINEX_DriverCab outside Play Mode.");return;}
   var cam=VisualCore.Find("TRAINEX_Driver_Camera");if(!cam){Debug.LogError("TRAINEX Lighting: driver camera missing.");return;}
   var old=LocalLights(cam.transform).Where(l=>!Owned(l)).ToArray();
   if(old.Length>0&&!EditorUtility.DisplayDialog("Replace harsh cabin lighting", "Disable these nearby non-directional lights (components only; no objects deleted):\n"+string.Join("\n",old.Select(l=>l.name))+"\n\nReplace with two low-power, shadowless cabin spots. Undo is available.","Replace cabin lights","Cancel"))return;
   VisualCore.Run("Lighting",()=>ApplyCore(true));
  }
  internal static void ApplyCore()=>ApplyCore(false);
  static void ApplyCore(bool allowManual){
   var cfg=VisualCore.Settings();var sunGo=VisualCore.Find("TRAINEX_Sun");var cam=VisualCore.Find("TRAINEX_Driver_Camera");var bridge=VisualCore.Find("TRAINEX_Bridge");var runtime=bridge?bridge.GetComponent<global::Trainex.TrainexCabinRuntime>():null;var sun=sunGo?sunGo.GetComponent<Light>():null;var pipes=ShadowBudget.WritablePipelines();if(!sun||sun.type!=LightType.Directional||!cam||!runtime||!runtime.sourceModelRoot||pipes.Length==0)throw new InvalidOperationException("Missing sun, driver, moving root or URP. No light changes made.");
   Undo.RecordObject(sun,"Sun settings");sun.color=new Color(1f,.91f,.80f);sun.intensity=Mathf.Clamp(cfg.sunIntensity*1.02f,.7f,2.1f);sun.shadows=LightShadows.Soft;sun.shadowStrength=Mathf.Clamp(cfg.shadowStrength,.60f,.84f);sun.shadowBias=.035f;sun.shadowNormalBias=.10f;VisualCore.SetDirty(sun);
   RenderSettings.sun=sun;RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.62f,.58f,.52f);RenderSettings.ambientEquatorColor=new Color(.45f,.43f,.39f);RenderSettings.ambientGroundColor=new Color(.28f,.27f,.25f);RenderSettings.ambientIntensity=.95f;
   foreach(var p in pipes){Undo.RecordObject(p,"Lighting settings");var so=new SerializedObject(p);VisualCore.Prop(so,"m_MainLightShadowsSupported",1);VisualCore.Prop(so,"m_SoftShadowsSupported",1);VisualCore.Prop(so,"m_AdditionalLightsPerObjectLimit",4);var mode=so.FindProperty("m_AdditionalLightsRenderingMode");if(mode!=null&&mode.propertyType==SerializedPropertyType.Enum){int n=Array.FindIndex(mode.enumNames,x=>x=="PerPixel");if(n>=0)mode.enumValueIndex=n;}so.ApplyModifiedProperties();VisualCore.SetDirty(p);}   
   ShadowBudget.RepairCabinSun();
   var root=runtime.sourceModelRoot;var local=LocalLights(cam.transform);var manual=local.Where(l=>!Owned(l)).ToArray();if(manual.Length>0&&!allowManual){Debug.LogWarning("TRAINEX Lighting: manual cabin lights retained by Apply All. Use Apply Lighting explicitly to approve replacement: "+string.Join(", ",manual.Select(l=>l.name)));return;}
   var rig=VisualCore.Find(RigName);if(VisualCore.All<Transform>().Count(t=>t.name==RigName)>1)throw new InvalidOperationException("Duplicate cabin lighting rigs; resolve duplicates before applying.");if(rig&&(rig.transform.parent!=root||rig.transform.childCount!=2||!rig.transform.Find("Key")||!rig.transform.Find("Fill")||!rig.transform.Find("Key").GetComponent<Light>()||!rig.transform.Find("Fill").GetComponent<Light>()))throw new InvalidOperationException("Existing cabin rig was changed manually; preserved.");if(!rig){rig=VisualCore.NewRoot(RigName,root);foreach(string n in new[]{"Key","Fill"}){var child=new GameObject(n);Undo.RegisterCreatedObjectUndo(child,"Cabin light");Undo.SetTransformParent(child.transform,rig.transform,"Cabin light");Undo.AddComponent<Light>(child);}}
   foreach(var l in local.Where(l=>!InRig(l))){Undo.RecordObject(l,"Disable old cabin light");l.enabled=false;VisualCore.SetDirty(l);}   
   var c=cam.transform;var forward=Vector3.ProjectOnPlane(c.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.1f)forward=Vector3.ProjectOnPlane(root.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.1f)forward=Vector3.forward;var right=Vector3.Cross(Vector3.up,forward).normalized;var target=c.position+forward*.88f-Vector3.up*.40f;
   Configure(rig.transform.Find("Key").GetComponent<Light>(),c.position+Vector3.up*.26f-right*.42f-forward*.28f,target,.62f);
   Configure(rig.transform.Find("Fill").GetComponent<Light>(),c.position+Vector3.up*.20f+right*.38f-forward*.22f,target,.42f);
   Debug.Log("TRAINEX Lighting V5: warmer daylight, full-strength crisp filtered sunlight shadows, and lower-intensity cabin spots to reduce glare and white wash.");
  }
  const string RigName="TRAINEX_Modular_CabinLightingV4";
  static bool InRig(Light l)=>l.transform.parent&&l.transform.parent.name==RigName;
  static bool Owned(Light l)=>InRig(l)||l.name=="TRAINEX_Modular_CabinFill"||l.name=="TRAINEX_CabinSoftFill_V3";
  static Light[] LocalLights(Transform camera)=>VisualCore.All<Light>().Where(l=>l&&l.enabled&&l.gameObject.activeInHierarchy&&l.type!=LightType.Directional&&(Owned(l)||(Vector3.ProjectOnPlane(l.transform.position-camera.position,Vector3.up).magnitude<=2.6f&&Mathf.Abs(l.transform.position.y-camera.position.y)<=1.8f))).ToArray();
  static void Configure(Light l,Vector3 position,Vector3 target,float intensity){Undo.RecordObject(l.transform,"Cabin light pose");l.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position,Vector3.up));VisualCore.SetDirty(l.transform);Undo.RecordObject(l,"Cabin light settings");l.type=LightType.Spot;l.enabled=true;l.color=new Color(1f,.985f,.965f);l.intensity=intensity;l.range=2.8f;l.spotAngle=92f;l.innerSpotAngle=56f;l.shadows=LightShadows.None;l.lightmapBakeType=LightmapBakeType.Realtime;VisualCore.SetDirty(l);}
 }
}
