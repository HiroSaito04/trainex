using System;
using UnityEditor;
using UnityEngine;
namespace Trainex.Modular {
 public static class QualityProfiles {
  public static void Low()=>Apply(0);
  public static void Medium()=>Apply(1);
  public static void High()=>Apply(1);
  public static void Ultra()=>Apply(2);
  static void EnumValue(SerializedObject so,string name,string value){var p=so.FindProperty(name);if(p==null||p.propertyType!=SerializedPropertyType.Enum)throw new InvalidOperationException("Missing URP enum "+name);int n=Array.IndexOf(p.enumNames,value);if(n<0)throw new InvalidOperationException("Unsupported URP option "+name+"="+value);p.enumValueIndex=n;}
  static void Bool(SerializedObject so,string name,bool value){var p=so.FindProperty(name);if(p==null||p.propertyType!=SerializedPropertyType.Boolean)throw new InvalidOperationException("Missing URP field "+name);p.boolValue=value;}
  static void Int(SerializedObject so,string name,int value){var p=so.FindProperty(name);if(p==null||p.propertyType!=SerializedPropertyType.Integer)throw new InvalidOperationException("Missing URP field "+name);p.intValue=value;}
  internal static void Apply(int level){level=Mathf.Clamp(level,0,2);VisualCore.Run("Quality profile",()=>{
   var pipes=ShadowBudget.WritablePipelines();if(pipes.Length==0)throw new InvalidOperationException("No URP pipelines");
   foreach(var p in pipes){Undo.RecordObject(p,"Quality profile");p.renderScale=new[]{.85f,1f,1f}[level];p.msaaSampleCount=new[]{2,2,4}[level];p.shadowDistance=new[]{35f,60f,85f}[level];p.mainLightShadowmapResolution=new[]{1024,2048,4096}[level];p.additionalLightsShadowmapResolution=new[]{1024,2048,2048}[level];p.shadowCascadeCount=level==0?2:4;float first=Mathf.Clamp(4.5f/p.shadowDistance,.02f,.36f);if(p.shadowCascadeCount==2)p.cascade2Split=first;else p.cascade4Split=new Vector3(first,.25f,.63f);
    var so=new SerializedObject(p);EnumValue(so,"m_MainLightRenderingMode","PerPixel");EnumValue(so,"m_AdditionalLightsRenderingMode","PerPixel");Bool(so,"m_MainLightShadowsSupported",true);Bool(so,"m_AdditionalLightShadowsSupported",true);Bool(so,"m_SoftShadowsSupported",true);EnumValue(so,"m_SoftShadowQuality",new[]{"Low","Medium","High"}[level]);Int(so,"m_AdditionalLightsPerObjectLimit",4);Int(so,"m_AdditionalLightsShadowResolutionTierHigh",level==0?512:1024);so.ApplyModifiedProperties();VisualCore.SetDirty(p);
    Debug.Log("TRAINEX quality "+new[]{"Mobile","Balanced","Ultra"}[level]+": "+p.name+" scale="+p.renderScale+" MSAA="+p.msaaSampleCount+" main="+p.mainLightShadowmapResolution+" additional="+p.additionalLightsShadowmapResolution);}
   Debug.Log("TRAINEX quality: explicit global Editor/Web profile, not automatic device detection. Use Mobile as initial mixed-device WebGL baseline. No shader renderer feature, texture mip limit, build/cache or camera changes.");});}
 }
}
