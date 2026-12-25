using UnityEditor;
using UnityEngine;
namespace Trainex.Modular {
 public static class QualityProfiles {
 public static void Low()=>Apply(0);
 public static void Medium()=>Apply(1);
 public static void High()=>Apply(2);
 public static void Ultra()=>Apply(3);
 internal static void Apply(int level)=>VisualCore.Run("Quality profile",()=>{var pipes=ShadowBudget.WritablePipelines();if(pipes.Length==0)throw new System.InvalidOperationException("No URP pipelines");foreach(var p in pipes){Undo.RecordObject(p,"Quality profile");p.renderScale=new[]{.72f,.90f,1f,1.1f}[level];p.msaaSampleCount=new[]{1,2,2,4}[level];ShadowBudget.Configure(p,level);VisualCore.SetDirty(p);Debug.Log("TRAINEX Quality: "+p.name+" scale="+p.renderScale+" MSAA="+p.msaaSampleCount+" shadow distance="+p.shadowDistance);}Debug.Log("TRAINEX Quality: explicit global Editor/Web profile; not automatic device detection. Choose Low for mobile WebGL builds.");});
 }
}
