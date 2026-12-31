using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Trainex.EditorTools {
 public static class TrainexCabButtonStyleUpgrade {
  const string Folder="Assets/TRAINEX/Scene/Cabin/Generated/ButtonStyleR3";
  const string Marker="TRAINEX_ButtonStyle_R3_";
  sealed class Spec {
   internal string group,cap,bezel;
   internal string[] parts;
   internal Spec(string g,string c,string b,string[] p){group=g;cap=c;bezel=b;parts=p;}
  }
  static readonly Spec[] Specs={
   new Spec("MCRB_Button","SampleBlueButton.004","SampleBlueButtonBezel.004",new[]{"BackCollar.004","BaseHingeBarrel_1.002","BaseHingeBarrel_2.002","BaseHingeEar_1.002","BaseHingeEar_2.002","BaseRing.002","HingePin.002","HingePinCap_1.002","HingePinCap_2.002","IndicatorDome_1.002","IndicatorDome_2.002","IndicatorDome_3.002","IndicatorDome_4.002","IndicatorDome_5.002","IndicatorDome_6.002","IndicatorDome_7.002","IndicatorDome_8.002","InnerLip.004","LidBackRim.002","LidDisc.002","LidHingeBarrel.002","LidHingeLeaf.002","LidTabBottom.002","LidTabTop.002","RingScrew_1.002","RingScrew_2.002","RingScrew_3.002","RingScrew_4.002","SampleBlueButton.004","SampleBlueButtonBezel.004"}),
   new Spec("Left_Door_Closed_Button","SampleWhiteButton.001","SampleBlueButtonBezel.003",new[]{"BackCollar.003","BaseHingeBarrel_1.001","BaseHingeBarrel_2.001","BaseHingeEar_1.001","BaseHingeEar_2.001","BaseRing.001","HingePin.001","HingePinCap_1.001","HingePinCap_2.001","IndicatorDome_1.001","IndicatorDome_2.001","IndicatorDome_3.001","IndicatorDome_4.001","IndicatorDome_5.001","IndicatorDome_6.001","IndicatorDome_7.001","IndicatorDome_8.001","InnerLip.003","LidBackRim.001","LidDisc.001","LidHingeBarrel.001","LidHingeLeaf.001","LidTabBottom.001","LidTabTop.001","RingScrew_1.001","RingScrew_2.001","RingScrew_3.001","RingScrew_4.001","SampleBlueButtonBezel.003","SampleWhiteButton.001"}),
   new Spec("Left_Door_Enable_Button","SampleYellowButton.002","SampleYellowButtonBezel.002",new[]{"BackCollar.002","InnerLip.002","SampleYellowButton.002","SampleYellowButtonBezel.002"}),
   new Spec("Left_Door_Open_Button","SampleBlueButton.005","SampleBlueButtonBezel.005",new[]{"BackCollar.005","InnerLip.005","SampleBlueButton.005","SampleBlueButtonBezel.005"}),
   new Spec("Right_Door_Closed_Button","SampleWhiteButton","SampleBlueButtonBezel",new[]{"BackCollar","BaseHingeBarrel_1","BaseHingeBarrel_2","BaseHingeEar_1","BaseHingeEar_2","BaseRing","HingePin","HingePinCap_1","HingePinCap_2","IndicatorDome_1","IndicatorDome_2","IndicatorDome_3","IndicatorDome_4","IndicatorDome_5","IndicatorDome_6","IndicatorDome_7","IndicatorDome_8","InnerLip","LidBackRim","LidDisc","LidHingeBarrel","LidHingeLeaf","LidTabBottom","LidTabTop","RingScrew_1","RingScrew_2","RingScrew_3","RingScrew_4","SampleBlueButtonBezel","SampleWhiteButton"}),
   new Spec("Right_Door_Enable_Button","SampleYellowButton.001","SampleYellowButtonBezel.001",new[]{"BackCollar.006","InnerLip.006","SampleYellowButton.001","SampleYellowButtonBezel.001"}),
   new Spec("Right_Door_Open_Button","SampleBlueButton.001","SampleBlueButtonBezel.001",new[]{"BackCollar.001","InnerLip.001","SampleBlueButton.001","SampleBlueButtonBezel.001"})
  };
  sealed class Plan {
   internal Spec spec;
   internal MeshFilter cap,bezel;
   internal MeshRenderer capRenderer,bezelRenderer;
   internal MeshRenderer[] hide;
   internal Mesh capMesh,bezelMesh;
   internal Material[] bezelMaterials;
  }
  // Control panel only. No standalone MenuItem.
  static bool queued;
  public static void ApplyFromMenu(){
   if(queued)return;
   queued=true;
   EditorApplication.delayCall+=()=>{
    queued=false;
    ApplyDeferred();
   };
  }
  static void ApplyDeferred(){
   if(!global::Trainex.Modular.VisualCore.Ready()){
    Debug.LogWarning("TRAINEX: open TRAINEX_DriverCab outside Play Mode.");return;
   }
   if(SceneManager.GetActiveScene().isDirty){
    EditorUtility.DisplayDialog("TRAINEX","Save your current scene first (Ctrl+S). No changes made.","OK");return;
   }
   if(!EditorUtility.DisplayDialog("TRAINEX button styling","Match the existing HORN pushbutton styling for the seven door/MCRB buttons? Original cap colors, labels, transforms and control bindings are retained. Legacy covers will be visually hidden. Review before saving.","Apply","Cancel"))return;
   global::Trainex.Modular.VisualCore.Run("Door and MCRB buttons R3",ApplyCore);
  }
  static Transform One(IEnumerable<Transform> items,string name){
   var a=items.Where(t=>t.name==name).ToArray();
   if(a.Length!=1)throw new InvalidOperationException("Expected one "+name+", found "+a.Length+".");
   return a[0];
  }
  static Transform Child(Transform parent,string name){return One(parent.Cast<Transform>(),name);}
  static MeshFilter Filter(Transform t){
   var f=t.GetComponent<MeshFilter>();var r=t.GetComponent<MeshRenderer>();
   if(!f||!f.sharedMesh||!f.sharedMesh.isReadable||!r||r.sharedMaterials.Length!=f.sharedMesh.subMeshCount)
    throw new InvalidOperationException("Unverified mesh/material layout: "+t.name);
   return f;
  }
  static bool Done(MeshFilter f){
   return f.sharedMesh.name.StartsWith(Marker,StringComparison.Ordinal) &&
    AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(Folder+"/",StringComparison.Ordinal);
  }
  static Matrix4x4 Mapping(MeshFilter source,MeshFilter target){
   Bounds a=source.sharedMesh.bounds,b=target.sharedMesh.bounds;
   if(Mathf.Min(a.size.x,a.size.y,a.size.z)<=0||Mathf.Min(b.size.x,b.size.y,b.size.z)<=0)
    throw new InvalidOperationException("Invalid push cap bounds.");
   if(a.size.x/a.size.z<2||a.size.y/a.size.z<2||b.size.x/b.size.z<2||b.size.y/b.size.z<2)
    throw new InvalidOperationException("Unexpected push cap axis.");
   var scale=new Vector3(b.size.x/a.size.x,b.size.y/a.size.y,b.size.z/a.size.z);
   return Matrix4x4.Translate(b.center)*Matrix4x4.Scale(scale)*Matrix4x4.Translate(-a.center);
  }
  static Mesh Combine(string name,List<CombineInstance> parts,bool merge){
   var m=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
   try{m.CombineMeshes(parts.ToArray(),merge,true,false);m.RecalculateBounds();return m;}
   catch{UnityEngine.Object.DestroyImmediate(m);throw;}
  }
  static void ApplyCore(){
   var scene=SceneManager.GetActiveScene();
   var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
   if(all.Any(t=>t.name=="TRAINEX_ButtonStyle_R1"))
    throw new InvalidOperationException("R1 was applied to this scene. Undo or restore the pre-R1 scene before R3; R1 may have hidden unrelated renderers.");
   var model=One(all,"TRAINEX_Cabin_Source_GLTF");
   if(model.GetComponentsInChildren<MeshFilter>(true).Any(f=>f.sharedMesh&&
      f.sharedMesh.name.StartsWith("TRAINEX_ButtonStyle_R2_",StringComparison.Ordinal)))
    throw new InvalidOperationException("R2 meshes are already applied. Undo/restore the pre-R2 scene before applying R3.");
   var front=One(model.GetComponentsInChildren<Transform>(true),"Front_Components");
   var horn=Child(front,"Horn_Button");
   var reference=Filter(Child(horn,"01 | round spring-return push cap"));
   if(reference.sharedMesh.subMeshCount!=1)throw new InvalidOperationException("Unexpected HORN cap layout.");
   // The visible chrome bezel is 03–09. Lower mounting hardware 11–13
   // can be absent in a repaired/imported scene; never require it for restyling.
   // Keep the dense knurl and moving skirt out of the static bezel.
   var template=new List<MeshFilter>();
   foreach(string prefix in new[]{"03 |","04 |","05 |","06 |","07 |","08 |","09 |","11 |","12 |","13 |"}){
    bool optional=prefix=="11 |"||prefix=="12 |"||prefix=="13 |";
    var matches=horn.Cast<Transform>().Where(t=>t.name.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
    if(matches.Length==0&&optional){
     Debug.Log("TRAINEX button style R3: optional HORN mounting part absent: "+prefix+" (using visible bezel).");
     continue;
    }
    if(matches.Length!=1)
     throw new InvalidOperationException("HORN reference part missing or ambiguous: "+prefix+
      ". Available children: "+string.Join(", ",horn.Cast<Transform>().Select(t=>t.name)));
    template.Add(Filter(matches[0]));
   }
   var plans=new List<Plan>();var transient=new List<Mesh>();var created=new List<string>();
   try{
    // Validate all seven exact imported groups before touching any scene object.
    foreach(var spec in Specs){
     var group=Child(front,spec.group);
     var cap=Filter(Child(group,spec.cap));var bezel=Filter(Child(group,spec.bezel));
     var expected=new HashSet<string>(spec.parts,StringComparer.Ordinal);
     var actual=group.GetComponentsInChildren<Renderer>(true);
     // A known trim part may already be absent in a repaired scene. Cap and
     // bezel are mandatory above; never hide any unrecognized renderer.
     if(actual.Any(r=>!(r is MeshRenderer)||r.transform.parent!=group||!expected.Contains(r.name))||
        actual.Select(r=>r.name).Distinct().Count()!=actual.Length)
      throw new InvalidOperationException("Unexpected renderer hierarchy in "+spec.group+"; no guessed replacements.");
     var hide=actual.Where(r=>r.transform!=cap.transform&&r.transform!=bezel.transform).Cast<MeshRenderer>().ToArray();
     var cr=cap.GetComponent<MeshRenderer>();var br=bezel.GetComponent<MeshRenderer>();
     if(Done(cap)&&Done(bezel)&&hide.All(r=>!r.enabled)&&cr.enabled&&br.enabled)continue;
     if(Done(cap)||Done(bezel)||!cr.enabled||!br.enabled||!group.gameObject.activeInHierarchy)
      throw new InvalidOperationException("Partial or inactive button upgrade in "+spec.group+". Restore original scene first.");
     if(cap.sharedMesh.subMeshCount!=1||!cr.sharedMaterial)
      throw new InvalidOperationException("Unexpected original cap material in "+spec.group);
     var click=group.GetComponent<global::Trainex.TrainexClickableControl>();
     if(click && click.movingCap!=cap.transform)throw new InvalidOperationException("Unexpected moving cap binding in "+spec.group);
     if(spec.group!="MCRB_Button"&&(!click||!group.GetComponent<BoxCollider>()))
      throw new InvalidOperationException("Original door control binding/collider missing: "+spec.group);
     // The imported push axis is local Z. Keep the exact original cap transform.
     if(Mathf.Abs(Vector3.Dot(cap.transform.forward,group.forward))<.9f||
        Vector3.Dot(cap.transform.forward,group.forward)*Vector3.Dot(reference.transform.forward,horn.forward)<0)
      throw new InvalidOperationException("Unverified push axis in "+spec.group);
     var map=Mapping(reference,cap);
     var cm=Combine(Marker+spec.group+"_Cap",new List<CombineInstance>{
      new CombineInstance{mesh=reference.sharedMesh,subMeshIndex=0,transform=map}},true);
     transient.Add(cm);
     var materialParts=new Dictionary<Material,List<CombineInstance>>();
     var order=new List<Material>();
     foreach(var part in template){
      var matrix=bezel.transform.worldToLocalMatrix*cap.transform.localToWorldMatrix*map*
       reference.transform.worldToLocalMatrix*part.transform.localToWorldMatrix;
      if(matrix.determinant<=0)throw new InvalidOperationException("Unexpected mirrored bezel mapping.");
      var mats=part.GetComponent<MeshRenderer>().sharedMaterials;
      for(int slot=0;slot<mats.Length;slot++){
       var mat=mats[slot];if(!mat)throw new InvalidOperationException("Missing reference bezel material.");
       if(!materialParts.TryGetValue(mat,out var list)){list=new List<CombineInstance>();materialParts.Add(mat,list);order.Add(mat);}
       list.Add(new CombineInstance{mesh=part.sharedMesh,subMeshIndex=slot,transform=matrix});
      }
     }
     var combined=new List<CombineInstance>();
     foreach(var mat in order){
      var mesh=Combine("Temporary",materialParts[mat],true);transient.Add(mesh);
      combined.Add(new CombineInstance{mesh=mesh,subMeshIndex=0,transform=Matrix4x4.identity});
     }
     var bm=Combine(Marker+spec.group+"_Bezel",combined,false);transient.Add(bm);
     // No cap movement or replacement collider; cap bounds match original mesh.
     if((cm.bounds.size-cap.sharedMesh.bounds.size).magnitude>cap.sharedMesh.bounds.size.magnitude*.01f)
      throw new InvalidOperationException("Replacement cap footprint differs: "+spec.group);
     plans.Add(new Plan{spec=spec,cap=cap,bezel=bezel,capRenderer=cr,bezelRenderer=br,hide=hide,
       capMesh=cm,bezelMesh=bm,bezelMaterials=order.ToArray()});
    }
    if(plans.Count==0){Debug.Log("TRAINEX button style R3 already applied.");return;}
    // Saved scene backup outside Assets; original GLB and shared assets are never overwritten.
    string backupDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"TRAINEX Backups","ButtonStyleR3");
    Directory.CreateDirectory(backupDir);
    string backup=Path.Combine(backupDir,"DriverCab_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".unity");
    File.Copy(Path.GetFullPath(scene.path),backup,false);
    global::Trainex.Modular.VisualCore.Folder(Folder);
    foreach(var p in plans){
     foreach(var mesh in new[]{p.capMesh,p.bezelMesh}){
      string asset=AssetDatabase.GenerateUniqueAssetPath(Folder+"/"+mesh.name+".asset");
      AssetDatabase.CreateAsset(mesh,asset);created.Add(asset);transient.Remove(mesh);
     }
    }
    foreach(var p in plans){
     Undo.RecordObject(p.cap,"Restyle existing moving cap");
     p.cap.sharedMesh=p.capMesh;global::Trainex.Modular.VisualCore.SetDirty(p.cap);
     // Keep original cap material exactly (including its color coding).
     Undo.RecordObject(p.bezel,"Replace existing bezel mesh");
     p.bezel.sharedMesh=p.bezelMesh;global::Trainex.Modular.VisualCore.SetDirty(p.bezel);
     Undo.RecordObject(p.bezelRenderer,"Match HORN metallic bezel");
     p.bezelRenderer.sharedMaterials=p.bezelMaterials;global::Trainex.Modular.VisualCore.SetDirty(p.bezelRenderer);
     foreach(var r in p.hide){Undo.RecordObject(r,"Hide old button trim and cover");r.enabled=false;global::Trainex.Modular.VisualCore.SetDirty(r);}
    }
    AssetDatabase.SaveAssets();
    Debug.Log("TRAINEX R3: "+plans.Count+" button assemblies updated. Original colors, controls, transforms, labels and colliders preserved. Scene backup: "+backup);
   }finally{
    foreach(var mesh in transient)if(mesh)UnityEngine.Object.DestroyImmediate(mesh);
   }
  }
 }
}
