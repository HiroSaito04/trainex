using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Trainex.EditorTools {
 public static class TrainexMasterHornRefinement {
  const string Folder="Assets/TRAINEX/Scene/Cabin/Generated/MasterHornR1";
  const string HornName="TRAINEX_Horn_Mushroom_R1";
  const string HornMeshName="TRAINEX_Horn_Mushroom_R3";
  const string NeckName="TRAINEX_Master_Neck_Overlap_R1";
  static bool queued;
  public static void Queue() {
   if(queued)return;
   queued=true;
   EditorApplication.delayCall+=()=>{
    queued=false;
    if(!global::Trainex.Modular.VisualCore.Ready())return;
    if(SceneManager.GetActiveScene().isDirty){
     EditorUtility.DisplayDialog("TRAINEX","Save the current scene first (Ctrl+S), then apply again.","OK");return;
    }
    int choice=EditorUtility.DisplayDialogComplex("TRAINEX cabin controls R4",
     "Apply the refined green horn and master joint, or align the existing desk controls and repair their hitboxes. Save after each operation. The desk itself will not move.",
     "Horn and master joint","Cancel","Control layout and hitboxes");
    if(choice==0)global::Trainex.Modular.VisualCore.Run("Master joint and green horn R3",Apply);
    else if(choice==2){
     int layoutChoice=EditorUtility.DisplayDialogComplex("TRAINEX cabin layout R6",
      "Choose the original control layout and hitbox operation, or align only the existing label plates and handle markings. Save before applying.",
      "Control layout and hitboxes","Cancel","Align labels and markings");
     if(layoutChoice==0)global::Trainex.Modular.VisualCore.Run("Control layout and hitboxes R5",TrainexCabControlLayout.Apply);
     else if(layoutChoice==2)global::Trainex.Modular.VisualCore.Run("Cabin label alignment R6",TrainexCabControlLayout.ApplyLabels);
    }
   };
  }
  static Transform One(IEnumerable<Transform> all,string name){
   var matches=all.Where(t=>t.name==name).ToArray();
   if(matches.Length!=1)throw new InvalidOperationException("Expected one "+name+", found "+matches.Length);
   return matches[0];
  }
  static MeshFilter MeshOf(Transform t){
   var f=t.GetComponent<MeshFilter>();
   if(!f||!f.sharedMesh||!t.GetComponent<MeshRenderer>())
    throw new InvalidOperationException("Missing original mesh: "+t.name);
   return f;
  }
  static string SaveAsset(UnityEngine.Object asset,string name,string ext){
   string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/"+name+ext);
   AssetDatabase.CreateAsset(asset,path);
   return path;
  }
  // Measure the existing collar in the original cap's local frame. Do not
  // replace it: the door/MCRB style tool still uses these original parts.
  struct CollarSpan {
   public float inner,outer,low,high;
  }
  static CollarSpan MeasureCollar(Transform horn,MeshFilter cap,string prefix,float sign,float zScale){
   var matches=horn.Cast<Transform>().Where(t=>t.name.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
   if(matches.Length!=1)throw new InvalidOperationException("Missing or ambiguous HORN collar part "+prefix);
   var part=MeshOf(matches[0]);
   if(!part.sharedMesh.isReadable)throw new InvalidOperationException("Unreadable HORN collar: "+part.name);
   var bounds=cap.sharedMesh.bounds;
   var map=cap.transform.worldToLocalMatrix*part.transform.localToWorldMatrix;
   var span=new CollarSpan{inner=float.PositiveInfinity,outer=0,low=float.PositiveInfinity,high=float.NegativeInfinity};
   foreach(var vertex in part.sharedMesh.vertices){
    var v=map.MultiplyPoint3x4(vertex)-bounds.center;
    float radius=new Vector2(v.x/bounds.extents.x,v.y/bounds.extents.y).magnitude;
    float z=sign*v.z*zScale*1000f;
    span.inner=Mathf.Min(span.inner,radius);span.outer=Mathf.Max(span.outer,radius);
    span.low=Mathf.Min(span.low,z);span.high=Mathf.Max(span.high,z);
   }
   if(float.IsInfinity(span.low)||span.outer<=0||span.high<=span.low)
    throw new InvalidOperationException("Invalid HORN collar mesh: "+part.name);
   return span;
  }
  static Mesh Mushroom(MeshFilter cap,Transform horn){
   Bounds b=cap.sharedMesh.bounds;
   float rx=b.extents.x,ry=b.extents.y;
   float zScale=cap.transform.TransformVector(Vector3.forward).magnitude;
   Vector3 outward=horn.TransformVector(Vector3.forward).normalized;
   if(Vector3.Dot(outward,Vector3.up)<0)outward=-outward;
   float dot=Vector3.Dot(cap.transform.TransformVector(Vector3.forward).normalized,outward);
   if(rx<=0||ry<=0||b.extents.z<=0||zScale<.00001f||Mathf.Abs(dot)<.9f||rx/b.extents.z<2||ry/b.extents.z<2)
    throw new InvalidOperationException("Unverified HORN cap dimensions/axis.");
   float sign=dot>0?1:-1;
   var seal=MeasureCollar(horn,cap,"03 |",sign,zScale);
   var inner=MeasureCollar(horn,cap,"04 |",sign,zScale);
   var trim=MeasureCollar(horn,cap,"05 |",sign,zScale);
   var outer=MeasureCollar(horn,cap,"08 |",sign,zScale);
   var lower=MeasureCollar(horn,cap,"09 |",sign,zScale);
   float seat=Mathf.Max(seal.high,Mathf.Max(inner.high,trim.high));
   float height=seat-Mathf.Min(outer.low,lower.low);
   // Original source: seal opening ~1.005x cap radius; chrome OD ~1.49x.
   // Validate the live scene instead of assuming the source dimensions.
   if(seal.inner<.88f||seal.inner>1.12f||inner.inner<seal.inner+.035f||
      outer.outer<1.25f||outer.outer>1.75f||height<3f||height>35f)
    throw new InvalidOperationException("HORN collar dimensions changed; no guessed fit applied.");
   // Continuous green plunger fills the seal aperture. The tiny overlap with
   // the dark rubber seal is intentional; it removes the visible annular void.
   // It stays inside the chrome opening even during the existing 3 mm stroke.
   float stem=seal.inner*1.008f;
   float rim=Mathf.Clamp(outer.outer*1.10f,1.48f,1.72f);
   float underside=seat+Mathf.Max(4.2f,height*.43f);
   float thickness=Mathf.Max(2.5f,height*.38f);
   float[] radii={stem,stem,stem,rim*.94f,rim,rim,rim*.95f,rim*.66f,rim*.32f};
   float[] mm={seal.low-2f,underside-.35f,underside,underside,
    underside+thickness*.16f,underside+thickness*.70f,
    underside+thickness*.89f,underside+thickness*.98f,underside+thickness};
   const int segments=48;
   var v=new List<Vector3>();var triangles=new List<int>();
   for(int k=0;k<radii.Length;k++)for(int i=0;i<segments;i++){
    float angle=2f*Mathf.PI*i/segments;
    v.Add(new Vector3(b.center.x+Mathf.Cos(angle)*rx*radii[k],
                      b.center.y+Mathf.Sin(angle)*ry*radii[k],
                      b.center.z+sign*mm[k]*.001f/zScale));
   }
   for(int k=0;k<radii.Length-1;k++)for(int i=0;i<segments;i++){
    int a=k*segments+i,b0=k*segments+(i+1)%segments,c=a+segments,d=b0+segments;
    triangles.AddRange(new[]{a,b0,c,b0,d,c});
   }
   int bottom=v.Count;v.Add(new Vector3(b.center.x,b.center.y,b.center.z+sign*mm[0]*.001f/zScale));
   int crown=v.Count;v.Add(new Vector3(b.center.x,b.center.y,b.center.z+sign*(underside+thickness*1.02f)*.001f/zScale));
   int last=(radii.Length-1)*segments;
   for(int i=0;i<segments;i++){
    int next=(i+1)%segments;
    triangles.AddRange(new[]{bottom,next,i,crown,last+i,last+next});
   }
   if(sign<0)for(int i=0;i<triangles.Count;i+=3){int tmp=triangles[i+1];triangles[i+1]=triangles[i+2];triangles[i+2]=tmp;}
   var mesh=new Mesh{name=HornMeshName};
   mesh.SetVertices(v);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
   Debug.Log("TRAINEX horn R3: seal opening="+seal.inner.ToString("F3")+
    ", plunger="+stem.ToString("F3")+", chrome outer="+outer.outer.ToString("F3")+
    ", rest clearance mm="+(underside-seat).ToString("F2")+", triangles="+triangles.Count/3);
   return mesh;
  }
  static Mesh Reinforce(MeshFilter neck,Transform pivot){
   var src=neck.sharedMesh;
   if(!src.isReadable)throw new InvalidOperationException("Master neck mesh is not readable. No changes made.");
   var b=src.bounds;
   Vector3 localPivot=neck.transform.InverseTransformPoint(pivot.position);
   float dir=localPivot.z<b.center.z?-1f:1f;
   float zScale=neck.transform.TransformVector(Vector3.forward).magnitude;
   if(zScale<.00001f||b.size.z*zScale<.03f||b.size.z*zScale>.25f||
      Mathf.Abs(localPivot.z-b.center.z)<b.extents.z)
    throw new InvalidOperationException("Unverified neck-to-pivot geometry; no guessed mesh modification.");
   var mesh=UnityEngine.Object.Instantiate(src);mesh.name=NeckName;
   var vertices=mesh.vertices;
   for(int i=0;i<vertices.Length;i++){
    float toward=dir*(vertices[i].z-b.center.z)/b.extents.z;
    // Extend the innermost quarter of the neck by 12 mm, tapering to zero.
    float w=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,1f,toward));
    vertices[i].z+=dir*.012f/zScale*w;
   }
   mesh.vertices=vertices;mesh.RecalculateBounds();mesh.RecalculateNormals();
   return mesh;
  }
  static void Apply(){
   var scene=SceneManager.GetActiveScene();
   var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
   var model=One(all,"TRAINEX_Cabin_Source_GLTF");
   var nodes=model.GetComponentsInChildren<Transform>(true);
   var master=One(nodes,"Master_Control_Handle");
   var pivot=One(master.Cast<Transform>(),"02_Moving_Master_Handle__Lower_Pivot_Housing");
   var neck=MeshOf(One(master.Cast<Transform>(),"02_Moving_Master_Handle__Tapered_Grip_Neck"));
   var horn=One(nodes,"Horn_Button");
   var cap=MeshOf(One(horn.Cast<Transform>(),"01 | round spring-return push cap"));
   var control=horn.GetComponent<global::Trainex.TrainexClickableControl>();
   if(!control||control.movingCap!=cap.transform||!horn.GetComponent<BoxCollider>())
    throw new InvalidOperationException("Original HORN command or moving cap binding missing.");
   // HORN_SET is the existing press/hold/release bridge command.
   // Validate it without rewriting the command, value, hold flag or bridge.
   bool legacyHorn=string.Equals(control.commandType,"HORN",StringComparison.Ordinal);
   bool heldHorn=string.Equals(control.commandType,"HORN_SET",StringComparison.Ordinal);
   if(!legacyHorn&&!heldHorn)
    throw new InvalidOperationException("Unexpected HORN command: "+control.commandType);
   if(heldHorn&&(!control.holdCommand||
      !string.Equals(control.commandValue,"true",StringComparison.OrdinalIgnoreCase)))
    throw new InvalidOperationException("HORN_SET requires the existing true/hold binding. Inspect the horn control; no changes made.");
   var oldCap=cap.GetComponent<MeshRenderer>();
   var skirt=horn.Cast<Transform>().Where(t=>t.name.StartsWith("02 | Pale actuator skirt",StringComparison.Ordinal)).ToArray();
   if(skirt.Length>1)throw new InvalidOperationException("Ambiguous HORN skirt.");
   var existing=cap.transform.Find(HornName);
   bool neckDone=neck.sharedMesh.name==NeckName&&AssetDatabase.GetAssetPath(neck.sharedMesh).StartsWith(Folder+"/",StringComparison.Ordinal);
   // Upgrade the R1/R2 child in place, so the original animated cap and
   // the existing Control Panel action survive. Never stack a second cap.
   MeshFilter existingFilter=null;MeshRenderer existingRenderer=null;
   if(existing){
    existingFilter=existing.GetComponent<MeshFilter>();existingRenderer=existing.GetComponent<MeshRenderer>();
    if(!existingFilter||!existingFilter.sharedMesh||!existingRenderer||!existingRenderer.enabled||oldCap.enabled||
       existing.childCount!=0||existing.localPosition.sqrMagnitude>1e-10f||
       Quaternion.Angle(existing.localRotation,Quaternion.identity)>.001f||
       (existing.localScale-Vector3.one).sqrMagnitude>1e-10f||
       !AssetDatabase.GetAssetPath(existingFilter.sharedMesh).StartsWith(Folder+"/",StringComparison.Ordinal)||
       (existingFilter.sharedMesh.name!=HornName&&existingFilter.sharedMesh.name!=HornMeshName))
     throw new InvalidOperationException("Partial or custom HORN upgrade; restore the verified cap before applying.");
   }
   bool hornDone=existingFilter&&existingFilter.sharedMesh.name==HornMeshName;
   if(neckDone&&hornDone){Debug.Log("TRAINEX master/horn R3 already applied.");return;}
   var shader=Shader.Find("Universal Render Pipeline/Lit");
   if(!shader)throw new InvalidOperationException("URP Lit shader unavailable.");
   Mesh newNeck=null,newHorn=null;Material green=null;
   var created=new List<string>();
   int group=Undo.GetCurrentGroup();
   Undo.IncrementCurrentGroup();group=Undo.GetCurrentGroup();
   Undo.SetCurrentGroupName("TRAINEX master joint and green horn");
   try{
    // Complete geometry validation before scene changes.
    if(!neckDone)newNeck=Reinforce(neck,pivot);
    if(!hornDone){
     if(!existing&&!oldCap.enabled)throw new InvalidOperationException("Original horn cap hidden by another tool.");
     newHorn=Mushroom(cap,horn);
     green=new Material(shader){name="TRAINEX_Horn_Green_R3"};
     ColorUtility.TryParseHtmlString("#156A43",out var color);
     green.SetColor("_BaseColor",color);green.SetFloat("_Metallic",0f);green.SetFloat("_Smoothness",.46f);
    }
    string backupDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"TRAINEX Backups","MasterHornR3");
    Directory.CreateDirectory(backupDir);
    string backup=Path.Combine(backupDir,"DriverCab_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".unity");
    File.Copy(Path.GetFullPath(scene.path),backup,false);
    global::Trainex.Modular.VisualCore.Folder(Folder);
    if(newNeck){
     created.Add(SaveAsset(newNeck,NeckName,".asset"));
     Undo.RecordObject(neck,"Reinforce master neck");neck.sharedMesh=newNeck;
     EditorUtility.SetDirty(neck);
    }
    if(newHorn){
     created.Add(SaveAsset(newHorn,HornMeshName,".asset"));
     created.Add(SaveAsset(green,green.name,".mat"));
     // Preserve original mesh and material for the existing door/MCRB template.
     // Only its renderer is hidden. The child inherits the original press animation.
     if(existing){
      Undo.RecordObject(existingFilter,"Refit existing green horn mesh");
      Undo.RecordObject(existingRenderer,"Refine existing green horn finish");
      existingFilter.sharedMesh=newHorn;existingRenderer.sharedMaterial=green;
      EditorUtility.SetDirty(existingFilter);EditorUtility.SetDirty(existingRenderer);
     }else{
      var obj=new GameObject(HornName);
      Undo.RegisterCreatedObjectUndo(obj,"Create green horn cap");
      Undo.SetTransformParent(obj.transform,cap.transform,"Attach cap to original actuator");
      obj.transform.localPosition=Vector3.zero;obj.transform.localRotation=Quaternion.identity;obj.transform.localScale=Vector3.one;
      obj.AddComponent<MeshFilter>().sharedMesh=newHorn;
      var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=green;
      renderer.shadowCastingMode=oldCap.shadowCastingMode;renderer.receiveShadows=oldCap.receiveShadows;
     }
     Undo.RecordObject(oldCap,"Hide original horn cap");oldCap.enabled=false;EditorUtility.SetDirty(oldCap);
     foreach(var t in skirt){
      var r=t.GetComponent<MeshRenderer>();
      if(r){Undo.RecordObject(r,"Hide pale skirt");r.enabled=false;EditorUtility.SetDirty(r);}
     }
    }
    AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
    Undo.CollapseUndoOperations(group);
    Debug.Log("TRAINEX master joint and green horn R3 applied. Original controls preserved. Scene backup: "+backup);
   }catch{
    Undo.RevertAllDownToGroup(group);
    foreach(string asset in created)AssetDatabase.DeleteAsset(asset);
    throw;
   }finally{
    foreach(var asset in new UnityEngine.Object[]{newNeck,newHorn,green})
     if(asset&&!AssetDatabase.Contains(asset))UnityEngine.Object.DestroyImmediate(asset);
   }
  }
 }
}
