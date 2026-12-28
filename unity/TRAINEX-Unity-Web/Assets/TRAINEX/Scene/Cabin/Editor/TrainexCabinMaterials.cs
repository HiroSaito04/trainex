using System;
using UnityEditor;
using UnityEngine;
namespace Trainex.Modular {
 public static class CabinMaterials {
 public static void Matte()=>Apply(false);
 public static void Metal()=>Apply(true);
 static void Apply(bool metal){if(!VisualCore.Ready())return;var selected=Selection.gameObjects;if(selected.Length==0){Debug.LogWarning("TRAINEX: select opaque cabin panel/floor/seat mesh objects only.");return;}if(!EditorUtility.DisplayDialog("Cabin material overrides","Apply "+(metal?"metal":"matte dielectric")+" finish to selected opaque URP Lit slots? Glass, screens, labels and controls must not be selected. Originals will be retained.","Apply","Cancel"))return;VisualCore.Run("Cabin Materials",()=>{var root=VisualCore.Find("TRAINEX_Cabin_Source_GLTF");if(!root)throw new InvalidOperationException("Cabin source root missing");int count=0;foreach(var g in selected){if(g.scene!=VisualCore.Scene||!g.transform.IsChildOf(root.transform))continue;var r=g.GetComponent<MeshRenderer>();if(!r)continue;string name=g.name.ToLowerInvariant();if(name.Contains("glass")||name.Contains("glaz")||name.Contains("tms")||name.Contains("display")||name.Contains("label")||name.Contains("button")||name.Contains("lamp")||name.Contains("rail")||name.Contains("ground"))continue;var mats=r.sharedMaterials;bool changed=false;for(int i=0;i<mats.Length;i++){var m=mats[i];if(!m||m.shader.name!="Universal Render Pipeline/Lit"||m.GetFloat("_Surface")!=0||m.IsKeywordEnabled("_EMISSION")||m.IsKeywordEnabled("_ALPHATEST_ON"))continue;string src=global::Trainex.Modular.MaterialLibrary.Logical(m);if(src.StartsWith(VisualCore.Base+"Scene/Cabin/Generated/"))continue;if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string guid,out long id))continue;string folder=VisualCore.Base+"Scene/Cabin/Generated/"+(metal?"Metal":"Matte"),path=folder+"/"+guid+"_"+id+".mat";var copy=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);if(!copy){copy=new Material(m);copy.SetFloat("_Metallic",metal?.75f:0);copy.SetFloat("_Smoothness",metal?.42f:.25f);if(!metal&&!copy.GetTexture("_BumpMap"))SurfaceMaps.Detail(copy,folder,false,.12f);VisualCore.NewAsset(copy,path);}mats[i]=copy;changed=true;count++;}if(changed){Undo.RecordObject(r,"Cabin material override");r.sharedMaterials=mats;VisualCore.SetDirty(r);}}Debug.Log("TRAINEX Cabin: "+count+" selected material slots updated; originals preserved.");});}

 // TRAINEX_CABIN_GLARE_V4: exact imported screen cover and interior surface names only.
 public static void ReduceGlare(){
   if(!VisualCore.Ready()){Debug.LogWarning("TRAINEX: open TRAINEX_DriverCab outside Play Mode.");return;}
   if(!EditorUtility.DisplayDialog("Cabin anti-glare", "Create isolated low-glare material overrides on recognized opaque interior panels and screen covers. Original model, screen overlays, windows and controls stay intact.","Apply","Cancel"))return;
   VisualCore.Run("Cabin anti-glare",GlareCore);
 }
 static bool GlareTarget(string name,out bool screen){
   if(name.StartsWith("TRAINEX_URP_",StringComparison.Ordinal))name=name.Substring("TRAINEX_URP_".Length);
   screen=name=="VI_Screen_Glass.002"||name=="VI_Screen_Glass.004";
   return screen||name=="CabShell_Matte"||name=="Cab_Interior_Wall"||name=="Cab_Interior_Wall.002"||name=="Interior_Dark"||name=="Panel_Matte_Powdercoat_DarkGraphite"||name=="PowderCoated_Black_Plate"||name.StartsWith("VI_Desk_Blue.",StringComparison.Ordinal)||name=="VI_Seat_Plastic.002"||name=="VI_Seat_Leather.002";
 }
 static void GlareCore(){
   var root=VisualCore.Find("TRAINEX_Cabin_Source_GLTF");if(!root)throw new InvalidOperationException("Cabin source root missing");
   const string folder=VisualCore.Base+"Scene/Cabin/Generated/AntiGlareV4";
   int slots=0,existing=0,skipped=0;
   foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
     var mats=r.sharedMaterials;bool changed=false;
     for(int i=0;i<mats.Length;i++){
       var m=mats[i];if(!m)continue;string src=global::Trainex.Modular.MaterialLibrary.Logical(m);
       if(src.StartsWith(folder+"/",StringComparison.Ordinal)){existing++;continue;}
       if(!GlareTarget(m.name,out bool screen))continue;
       // Only authoritative imported/known authored materials, never generated overrides or runtime textures.
       if(!(src==VisualCore.Base+"Models/TRAINEX_Cabin.glb"||src.StartsWith(VisualCore.Base+"Materials/",StringComparison.Ordinal))||m.renderQueue>=3000||m.IsKeywordEnabled("_EMISSION")||m.IsKeywordEnabled("_EMISSIVE")||m.IsKeywordEnabled("_TRANSMISSION")){skipped++;continue;}
       bool urp=m.shader&&m.shader.name=="Universal Render Pipeline/Lit"&&m.HasProperty("_Smoothness")&&m.HasProperty("_Surface")&&m.GetFloat("_Surface")<.5f;
       bool gltf=m.shader&&m.shader.name.IndexOf("glTF-pbrMetallicRoughness",StringComparison.OrdinalIgnoreCase)>=0&&m.HasProperty("roughnessFactor");
       if(!urp&&!gltf){skipped++;continue;}
       float rough=screen?.83f:.72f;
       if(!screen&&((urp&&m.GetFloat("_Smoothness")<=1-rough)||(gltf&&m.GetFloat("roughnessFactor")>=rough)))continue;
       if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string guid,out long id)){skipped++;continue;}
       string path=folder+"/"+guid+"_"+id+".mat";
       var copy=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);
       if(!copy){copy=new Material(m);copy.name=m.name+"_TRAINEX_AntiGlareV4";
         if(urp){copy.SetFloat("_Smoothness",Mathf.Min(m.GetFloat("_Smoothness"),1-rough));if(screen&&copy.HasProperty("_SpecularHighlights")){copy.SetFloat("_SpecularHighlights",0);copy.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");}if(screen&&copy.HasProperty("_EnvironmentReflections")){copy.SetFloat("_EnvironmentReflections",0);copy.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");}}
         else copy.SetFloat("roughnessFactor",Mathf.Max(m.GetFloat("roughnessFactor"),rough));
         VisualCore.NewAsset(copy,path);
       }
       mats[i]=copy;changed=true;slots++;
     }
     if(changed){Undo.RecordObject(r,"Cabin anti-glare material slots");r.sharedMaterials=mats;VisualCore.SetDirty(r);}
   }
   Debug.Log("TRAINEX Cabin AntiGlare V4: changed slots="+slots+", existing="+existing+", unsupported/protected="+skipped+". Original materials and display overlays preserved.");
   if(slots+existing==0)Debug.LogWarning("TRAINEX Cabin AntiGlare V4: no matching materials; inspect actual screen shader and material names before further changes.");
 }
 // TRAINEX_WALL_OVERLAP_V9: measured cross-mesh overlap, no further speculative shell edits.
 const string WallRepairSource=VisualCore.Base+"Models/TRAINEX_Cabin.glb";
 const string VerifiedV6=VisualCore.Base+"Scene/Cabin/Generated/WallGeometryV6/3fcd7869e2146f3690ab5d230b363956/Shell.asset";
 const string KnownV8=VisualCore.Base+"Scene/Cabin/Generated/WallGeometryV8/aeba8567f49884a5d4ab2ea62779205e/Shell.asset";
 const string DoorOutput=VisualCore.Base+"Scene/Cabin/Generated/WallOverlapV9/DoorFittings.asset";
 const float DoorClearance=.012f;
 static bool wallRepairQueued;
 public static void RepairWallSeams(){
   if(wallRepairQueued)return;
   if(!VisualCore.Ready()){Debug.LogWarning("TRAINEX: open TRAINEX_DriverCab outside Play Mode.");return;}
   wallRepairQueued=true;EditorApplication.delayCall+=RunMeasuredWallRepair;
 }
 static Transform WallNode(Transform root,string name){
   Transform match=null;foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name==name){if(match)throw new InvalidOperationException("Duplicate cabin node: "+name);match=t;}return match;
 }
 static void RunMeasuredWallRepair(){
   wallRepairQueued=false;if(!VisualCore.Ready())return;
   try{
     var root=VisualCore.Find("TRAINEX_Cabin_Source_GLTF");if(!root)throw new InvalidOperationException("Cabin source root missing or duplicated.");
     var shell=WallNode(root.transform,"Cab_Shell_B");if(!shell||!shell.GetComponent<MeshFilter>()||!shell.GetComponent<MeshRenderer>())throw new InvalidOperationException("Cabin shell missing.");
     var visibility=SceneVisibilityManager.instance;
     if(visibility.IsCurrentStageIsolated()){visibility.ExitIsolation();SceneView.RepaintAll();Debug.Log("TRAINEX Wall V9: exited Scene view isolation. No scene objects or assets changed.");return;}
     ReportWallState(root.transform,shell);
     int answer=EditorUtility.DisplayDialogComplex("Measured cabin overlap repair V9","The supplied V6 shell rendered smoothly in an offline mesh-only test. The original cavity helper overlapped 4291/4320 sampled edge triangles. DoorFittings slot 0 had 202 samples within 1 mm.\n\nRepair: retain the verified V6 shell, hide only recognized cutter renderers, and move each verified side door-fitting assembly 12 mm inward (all its slots together). Original assets, lights and materials remain untouched. The rear/ceiling artifact is NOT yet proven to have the same cause.\n\nIsolate: inspect the shell alone in Scene view, without editing the scene. Click this button again to exit isolation.","Repair measured overlaps","Cancel","Isolate shell");
     if(answer==2){visibility.Isolate(shell.gameObject,false);SceneView.RepaintAll();Debug.Log("TRAINEX Wall V9: isolated shell only in Scene view. Compare the corner, then toggle Scene Lighting off/on in the Scene toolbar; click Repair cabin wall seams again to exit. Isolation does not change Game view.");return;}
     if(answer!=0)return;
     VisualCore.Run("Measured wall overlap V9",()=>RepairMeasuredWall(root.transform,shell));
   }catch(Exception ex){Debug.LogException(ex);}
 }
 static void ReportWallState(Transform root,Transform shell){
   var f=shell.GetComponent<MeshFilter>();var r=shell.GetComponent<MeshRenderer>();
   Debug.Log("TRAINEX Wall V9 live: shell="+global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh)+", vertices="+(f.sharedMesh?f.sharedMesh.vertexCount:0)+", cast="+r.shadowCastingMode+", receive="+r.receiveShadows);
   var mats=r.sharedMaterials;for(int i=0;i<mats.Length;i++){var m=mats[i];Debug.Log("TRAINEX Wall V9 live slot "+i+": "+(m?m.name+" / "+(m.shader?m.shader.name:"missing shader")+" / "+global::Trainex.Modular.MaterialLibrary.Logical(m):"null"));}
   foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name=="CUT_Cab_Shell_B"||t.name=="CUT_Cab_Shell_B_Cavity"||t.name=="TRAINEX_WallShadowBackingV6"||t.name=="DoorFittings"||t.name=="WallTrims"){
     var mf=t.GetComponent<MeshFilter>();var mr=t.GetComponent<MeshRenderer>();Debug.Log("TRAINEX Wall V9 live candidate: "+t.name+", active="+t.gameObject.activeInHierarchy+", renderer="+(mr?mr.enabled.ToString():"none")+", forceOff="+(mr?mr.forceRenderingOff.ToString():"n/a")+", shadows="+(mr?mr.shadowCastingMode.ToString():"n/a")+", mesh="+(mf&&mf.sharedMesh?global::Trainex.Modular.MaterialLibrary.Logical(mf.sharedMesh):"none"),t);
   }
   var cam=VisualCore.Find("TRAINEX_Driver_Camera");var c=cam?cam.GetComponent<Camera>():null;if(c)Debug.Log("TRAINEX Wall V9 camera: near="+c.nearClipPlane+", far="+c.farClipPlane+", FOV="+c.fieldOfView+". Active pipeline="+UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline);
 }
 static bool Counts(Mesh mesh,int vertices,int[] counts){if(!mesh||!mesh.isReadable||mesh.vertexCount!=vertices||mesh.subMeshCount!=counts.Length)return false;for(int i=0;i<counts.Length;i++)if(mesh.GetTopology(i)!=MeshTopology.Triangles||mesh.GetIndexCount(i)!=(uint)counts[i])return false;return true;}
 static bool SamePositionsAndIndices(Mesh a,Mesh b){
   if(!a||!b||!a.isReadable||!b.isReadable||a.vertexCount!=b.vertexCount||a.subMeshCount!=b.subMeshCount)return false;
   var av=a.vertices;var bv=b.vertices;for(int i=0;i<av.Length;i++)if((av[i]-bv[i]).sqrMagnitude>1e-12f)return false;
   for(int i=0;i<a.subMeshCount;i++)if(!System.Linq.Enumerable.SequenceEqual(a.GetIndices(i),b.GetIndices(i)))return false;return true;
 }
 static void RepairMeasuredWall(Transform root,Transform shell){
   var f=shell.GetComponent<MeshFilter>();var r=shell.GetComponent<MeshRenderer>();var current=f.sharedMesh;
   var baseline=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(VerifiedV6);
   if(!Counts(baseline,111385,new[]{134781,11193,47667})||!r||r.sharedMaterials.Length!=3)throw new InvalidOperationException("Verified V6 baseline or shell material slots differ. Nothing repaired.");
   string currentPath=global::Trainex.Modular.MaterialLibrary.Logical(current);
   if(current!=baseline&&!(currentPath==KnownV8&&Counts(current,159052,new[]{134781,11193,47667})))throw new InvalidOperationException("Unrecognized current shell mesh preserved: "+currentPath);
   if(current!=baseline){Undo.RecordObject(f,"Restore inspected V6 shell");f.sharedMesh=baseline;VisualCore.SetDirty(f);}
   int disabled=0;foreach(string name in new[]{"CUT_Cab_Shell_B","CUT_Cab_Shell_B_Cavity"}){
     var t=WallNode(root,name);if(!t){Debug.Log("TRAINEX Wall V9: helper absent: "+name);continue;}
     var mf=t.GetComponent<MeshFilter>();int expected=name.EndsWith("_Cavity",StringComparison.Ordinal)?78828:7284;
     if(!mf||!mf.sharedMesh||global::Trainex.Modular.MaterialLibrary.Logical(mf.sharedMesh)!=WallRepairSource||mf.sharedMesh.subMeshCount!=1||mf.sharedMesh.GetIndexCount(0)!=(uint)expected){Debug.LogWarning("TRAINEX Wall V9: custom cutter preserved: "+name);continue;}
     foreach(var renderer in t.GetComponents<MeshRenderer>()){if(!renderer.enabled)continue;Undo.RecordObject(renderer,"Hide verified overlapping cutter");renderer.enabled=false;VisualCore.SetDirty(renderer);disabled++;}
   }
   Debug.Log("TRAINEX Wall V9: verified V6 shell retained; overlapping cutter renderers newly disabled="+disabled+". Shadow-only backing and materials unchanged.");
   bool door=RepairDoorClearance(root,shell);Debug.Log("TRAINEX Wall V9: door clearance "+(door?"applied or already verified":"skipped safely")+". No additional wall mesh or scene root created. Inspect rear/ceiling separately; use the isolation option if artifacts remain.");
 }
 static bool RepairDoorClearance(Transform root,Transform shell){
   var door=WallNode(root,"DoorFittings");if(!door){Debug.LogWarning("TRAINEX Wall V9: DoorFittings missing; preserved.");return false;}
   var f=door.GetComponent<MeshFilter>();var r=door.GetComponent<MeshRenderer>();if(!f||!r||!f.sharedMesh||r.sharedMaterials.Length!=6||door.childCount!=0||door.GetComponents<Collider>().Length!=0||door.GetComponents<MonoBehaviour>().Length!=0){Debug.LogWarning("TRAINEX Wall V9: custom or interactive DoorFittings preserved.");return false;}
   string currentPath=global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh);if(currentPath!=WallRepairSource&&currentPath!=DoorOutput){Debug.LogWarning("TRAINEX Wall V9: custom door mesh preserved: "+currentPath);return false;}
   var sourceFilter=PrefabUtility.GetCorrespondingObjectFromSource(f);var source=sourceFilter?sourceFilter.sharedMesh:null;
   int[] counts={19920,1368,1344,2352,864,7080};
   if(!Counts(source,8692,counts)||global::Trainex.Modular.MaterialLibrary.Logical(source)!=WallRepairSource||source.blendShapeCount!=0||source.bindposes.Length!=0||(currentPath==WallRepairSource&&f.sharedMesh!=source)){Debug.LogWarning("TRAINEX Wall V9: door source signature mismatch; preserved.");return false;}
   var toShell=shell.worldToLocalMatrix*door.localToWorldMatrix;var toDoor=door.worldToLocalMatrix*shell.localToWorldMatrix;
   var vertices=source.vertices;var signs=new int[vertices.Length];var positions=new Vector3[vertices.Length];var bounds=new Bounds(toShell.MultiplyPoint3x4(vertices[0]),Vector3.zero);int left=0,right=0;
   for(int i=0;i<vertices.Length;i++){
     Vector3 p=toShell.MultiplyPoint3x4(vertices[i]);bounds.Encapsulate(p);if(Mathf.Abs(p.z)<1.30f||Mathf.Abs(p.z)>1.48f){Debug.LogWarning("TRAINEX Wall V9: door pose not the measured two-sided assembly; preserved.");return false;}int sign=p.z>0?1:-1;signs[i]=sign;if(sign>0)right++;else left++;
     // A rigid translation of each complete side, including its hardware. No triangle deformation.
     positions[i]=vertices[i]+toDoor.MultiplyVector(new Vector3(0,0,-sign*DoorClearance));
   }
   if(left==0||right==0||Mathf.Abs(bounds.min.x-6.309f)>.02f||Mathf.Abs(bounds.max.x-7.056627f)>.02f||Mathf.Abs(bounds.min.y-1.617f)>.02f||Mathf.Abs(bounds.max.y-3.417f)>.02f||Mathf.Abs(bounds.min.z+1.444098f)>.02f||Mathf.Abs(bounds.max.z-1.444094f)>.02f){Debug.LogWarning("TRAINEX Wall V9: measured door bounds differ; preserved: "+bounds);return false;}
   for(int s=0;s<source.subMeshCount;s++){var ids=source.GetIndices(s);for(int i=0;i<ids.Length;i+=3)if(signs[ids[i]]!=signs[ids[i+1]]||signs[ids[i]]!=signs[ids[i+2]]){Debug.LogWarning("TRAINEX Wall V9: cross-side triangle; door preserved.");return false;}}
   var generated=UnityEngine.Object.Instantiate(source);generated.name="DoorFittings_TRAINEX_ClearanceV9";generated.vertices=positions;generated.RecalculateBounds();
   var saved=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(DoorOutput);
   if(saved){if(!SamePositionsAndIndices(saved,generated)){UnityEngine.Object.DestroyImmediate(generated);Debug.LogWarning("TRAINEX Wall V9: existing derived door was modified; preserved.");return false;}UnityEngine.Object.DestroyImmediate(generated);}
   else{try{saved=VisualCore.NewAsset(generated,DoorOutput);}catch{if(generated&&!AssetDatabase.Contains(generated))UnityEngine.Object.DestroyImmediate(generated);throw;}}
   if(f.sharedMesh!=saved){Undo.RecordObject(f,"Apply measured side door clearance");f.sharedMesh=saved;VisualCore.SetDirty(f);}
   Debug.Log("TRAINEX Wall V9: DoorFittings clearance=12 mm each side; vertices="+vertices.Length+", all 6 material slots, normals, topology and relative fittings alignment retained. Check window/trim depth alignment before saving.");return true;
 }
 }
}
