using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace Trainex.Modular {
 public static class Lighting {
  // TRAINEX_INTERIOR_V27_LIGHTING: use only the existing moving cabin spots. No URP settings or new lights.
  // A conservative circumscribed spot-cone test rejects any beam that could touch non-cabin geometry.
  internal static void CabinV22(Transform root,System.Collections.Generic.List<MeshRenderer> targets){
   var rig=root.Find("TRAINEX_Modular_CabinLightingV4");var desk=targets.FirstOrDefault(r=>r.name=="Center_Table_Desk_Part_02")??targets.FirstOrDefault(r=>r.name=="DeskBody")??targets.FirstOrDefault(r=>r.name=="Mid_Table_Desk_Part");var camera=VisualCore.Find("TRAINEX_Driver_Camera");
   if(!rig||rig.childCount!=2||!desk||!camera){Debug.LogWarning("TRAINEX V27 lighting: existing moving Key/Fill rig or desk/camera missing; preserved.");return;}
   var kt=rig.Find("Key");var ft=rig.Find("Fill");var key=kt?kt.GetComponent<Light>():null;var fill=ft?ft.GetComponent<Light>():null;
   if(!key||!fill||!key.enabled||!fill.enabled||key.type!=LightType.Spot||fill.type!=LightType.Spot||key.range>3.1f||fill.range>3.1f){Debug.LogWarning("TRAINEX V27 lighting: custom/inactive rig preserved.");return;}
   // The active additional-light mode must actually support per-pixel lighting. Never change that mode here.
   var pipes=VisualCore.Pipelines();if(pipes.Length==0){Debug.LogWarning("TRAINEX V27 lighting: no verified URP pipeline.");return;}
   bool localShadows=true;foreach(var p in pipes){var so=new SerializedObject(p);var shadow=so.FindProperty("m_AdditionalLightShadowsSupported");localShadows&=shadow!=null&&shadow.propertyType==SerializedPropertyType.Boolean&&shadow.boolValue;var mode=so.FindProperty("m_AdditionalLightsRenderingMode");if(mode==null||mode.propertyType!=SerializedPropertyType.Enum||mode.enumValueIndex<0||mode.enumValueIndex>=mode.enumNames.Length||mode.enumNames[mode.enumValueIndex]!="PerPixel"){Debug.LogWarning("TRAINEX V27 lighting: existing pipeline does not confirm per-pixel additional lights; existing rig retained. No pipeline settings changed.");return;}}
   var forward=Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.5f)return;var right=Vector3.Cross(Vector3.up,forward).normalized;
   var b=desk.bounds;var top=new Vector3(b.center.x,b.max.y,b.center.z);
   var kp=top+Vector3.up*.84f-right*.28f-forward*.10f;var ka=top+right*.10f+forward*.05f;
   var fp=top+Vector3.up*.57f+right*.36f-forward*.16f;var fa=top-right*.12f+forward*.02f;
   var allowed=new System.Collections.Generic.HashSet<Renderer>(targets.Where(r=>r&&r.name!="Cab_Shell_B"&&r.name!="Cab_Shell_A").Cast<Renderer>());
   // The actual live shell is tested only on its protected exterior slots. Unknown renderers are never assumed interior.
   string obstacle="";bool keySafe=false;float kr=1.12f,kangle=70f;
   // Key and fill no longer fail as a pair. Try progressively tighter local key cones.
   foreach(float range in new[]{1.12f,1.02f,.96f}){foreach(float angle in new[]{70f,60f,50f}){if((ka-kp).magnitude>=range)continue;if(CabinConeClear(kp,ka,range,angle,root,allowed,out obstacle)){kr=range;kangle=angle;keySafe=true;break;}}if(keySafe)break;}
   if(keySafe)CabinDeskSpot(key,kp,ka,kr,kangle,1.9f);
   else{keySafe=CabinConeClear(key.transform.position,key.transform.position+key.transform.forward,key.range,key.spotAngle,root,allowed,out obstacle);if(!keySafe)Debug.LogWarning("TRAINEX V27 key cone intersects protected geometry: "+obstacle+"; original key retained.");}
   bool fillSafe=CabinConeClear(fp,fa,.92f,74f,root,allowed,out obstacle);
   if(keySafe&&fillSafe)CabinDeskSpot(fill,fp,fa,.92f,74f,.16f);
   else if(keySafe&&CabinConeClear(fill.transform.position,fill.transform.position+fill.transform.forward,fill.range,fill.spotAngle,root,allowed,out obstacle)){Undo.RecordObject(fill,"Reduce safe cabin fill");fill.intensity=Mathf.Min(fill.intensity,.20f);VisualCore.SetDirty(fill);}
   bool soft=pipes.All(p=>{var v=new SerializedObject(p).FindProperty("m_SoftShadowsSupported");return v!=null&&v.propertyType==SerializedPropertyType.Boolean&&v.boolValue;});
   if(keySafe&&localShadows){Undo.RecordObject(key,"Desk key shadows");key.shadows=soft?LightShadows.Soft:LightShadows.Hard;key.shadowStrength=.92f;key.shadowBias=.035f;key.shadowNormalBias=.08f;VisualCore.SetDirty(key);}
   if(!localShadows)Debug.LogWarning("TRAINEX V27: one or more active/WebGL URP assets do not support additional-light shadows. Desk material and renderers are shadow-ready; actual local shadows require explicit URP Cast Shadows support. No shared pipeline asset changed.");
   Debug.Log("TRAINEX V27 lighting: safe key="+keySafe+", safe proposed fill="+fillSafe+", local shadow support="+localShadows+", key shadow type="+key.shadows+", key strength="+key.shadowStrength+". Existing moving spots only; no exterior changes.");
  }
  static void CabinDeskSpot(Light l,Vector3 p,Vector3 aim,float range,float angle,float intensity){
   Undo.RecordObject(l.transform,"Cabin directional desk light pose");l.transform.SetPositionAndRotation(p,Quaternion.LookRotation(aim-p,Vector3.up));VisualCore.SetDirty(l.transform);
   Undo.RecordObject(l,"Cabin desk lighting");l.range=range;l.spotAngle=angle;l.innerSpotAngle=angle*.58f;l.intensity=intensity;l.color=new Color(1f,.985f,.96f);VisualCore.SetDirty(l);
  }
  static bool CabinConeClear(Vector3 p,Vector3 aim,float range,float angle,Transform root,System.Collections.Generic.HashSet<Renderer> allowed,out string obstacle){
   obstacle="";var d=(aim-p).normalized;var right=Vector3.Cross(d,Vector3.up).normalized;if(right.sqrMagnitude<.5f){obstacle="invalid spot orientation";return false;}var up=Vector3.Cross(right,d).normalized;float t=Mathf.Tan(angle*.5f*Mathf.Deg2Rad);
   var planes=new[]{new Plane(d,p),new Plane(-d,p+d*range),new Plane((d*t+right).normalized,p),new Plane((d*t-right).normalized,p),new Plane((d*t+up).normalized,p),new Plane((d*t-up).normalized,p)};
   foreach(var r in VisualCore.All<Renderer>()){
    if(!r||!r.enabled||!r.gameObject.activeInHierarchy||r.forceRenderingOff||r.shadowCastingMode==ShadowCastingMode.ShadowsOnly||allowed.Contains(r)||!GeometryUtility.TestPlanesAABB(planes,r.bounds))continue;
    var mf=r.GetComponent<MeshFilter>();var mesh=mf?mf.sharedMesh:null;if(!mesh||!mesh.isReadable){obstacle=r.name+" (unreadable or non-mesh)";return false;}
    bool shell=r.transform.IsChildOf(root)&&(r.name=="Cab_Shell_B"||r.name=="Cab_Shell_A")&&mesh.subMeshCount==3;
    var v=mesh.vertices;var matrix=r.localToWorldMatrix;for(int s=0;s<mesh.subMeshCount;s++){if(shell&&s==2)continue;if(mesh.GetTopology(s)!=MeshTopology.Triangles){obstacle=r.name+" (non-triangle)";return false;}var ids=mesh.GetIndices(s);for(int j=0;j<ids.Length;j+=3){var a=matrix.MultiplyPoint3x4(v[ids[j]]);var b=matrix.MultiplyPoint3x4(v[ids[j+1]]);var c=matrix.MultiplyPoint3x4(v[ids[j+2]]);var tb=new Bounds(a,Vector3.zero);tb.Encapsulate(b);tb.Encapsulate(c);if(GeometryUtility.TestPlanesAABB(planes,tb)){obstacle=r.name+" slot "+s;return false;}}}
   }return true;
  }


  internal static void ApplyCabinContrast(){EditorApplication.delayCall+=()=>{if(!VisualCore.Ready())return;if(!EditorUtility.DisplayDialog("TRAINEX cabin contrast","Tune only the existing moving Key and Fill lights, with the existing cone clearance checks. No sun, station, sky, material or pipeline changes. A beam which could hit protected geometry is retained.","Apply","Cancel"))return;VisualCore.Run("Cabin contrast lighting",()=>{var bridge=VisualCore.Find("TRAINEX_Bridge");var rt=bridge?bridge.GetComponent<global::Trainex.TrainexCabinRuntime>():null;if(!rt||!rt.sourceModelRoot)throw new InvalidOperationException("Missing moving cabin root");CabinV22(rt.sourceModelRoot,CabinInteriorUpgrade.ReferenceCabinSurfaces().ToList());});};}
  static bool queued;
  public static void Apply(){
   if(queued)return; queued=true;
   EditorApplication.delayCall+=()=>{queued=false;if(!VisualCore.Ready())return;
    int shadowChoice=EditorUtility.DisplayDialogComplex("TRAINEX component shadows V34", "Repair desk component shadows using the existing moving Key/Fill rig. Enables per-pixel additional-light shadows in active/default/Web URP assets (global support; existing exterior lights may also cast shadows if enabled). Repairs shadow-only flags on cabin-owned materials; preserves finish, sun, station, scenery and geometry. Inspect Game view before saving.", "Repair component shadows", "Cancel", "Other lighting options");
    if(shadowChoice==0){VisualCore.Run("Component shadows V34",RepairComponentShadows);return;}
    if(shadowChoice!=2)return;
    int choice=EditorUtility.DisplayDialogComplex("TRAINEX cabin sunlight", "Repair window sunlight only: preserve existing cabin lights, daylight color and geometry; replace the old shadow backing with one opaque exterior-shell shadow caster, use full-strength crisp sunlight with narrow shadow filtering and a sharper near cascade. Move pipeline settings to project-owned assets. Exterior sunlight uses the same filter. No automatic save or build.", "Repair window sunlight", "Cancel", "Apply full lighting");
    if(choice==0)VisualCore.Run("Cabin window sunlight",ShadowBudget.RepairCabinSun);
    else if(choice==2)ApplyFull();
   };
  }
  static void ApplyFull(){
   if(!VisualCore.Ready()){Debug.LogWarning("TRAINEX: open TRAINEX_DriverCab outside Play Mode.");return;}
   var cam=VisualCore.Find("TRAINEX_Driver_Camera");if(!cam){Debug.LogError("TRAINEX Lighting: driver camera missing.");return;}
   var old=LocalLights(cam.transform).Where(l=>!Owned(l)).ToArray();
   if(old.Length>0&&!EditorUtility.DisplayDialog("Replace harsh cabin lighting", "Disable these nearby non-directional lights (components only; no objects deleted):\n"+string.Join("\n",old.Select(l=>l.name))+"\n\nReplace with two low-power cabin spots (Key casts shadows when URP supports them). Undo is available.","Replace cabin lights","Cancel"))return;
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
  // TRAINEX_COMPONENT_SHADOWS_V33: explicit, lighting-only repair. No material or mesh changes.
  static void RepairComponentShadows(){
   var cameraObject=VisualCore.Find("TRAINEX_Driver_Camera");
   var bridge=VisualCore.Find("TRAINEX_Bridge");
   var runtime=bridge?bridge.GetComponent<global::Trainex.TrainexCabinRuntime>():null;
   var camera=cameraObject?cameraObject.GetComponent<Camera>():null;
   if(!runtime||!runtime.sourceModelRoot||!camera)throw new InvalidOperationException("Missing moving cabin or driver camera.");
   var root=runtime.sourceModelRoot;
   var rig=root.Find(RigName);
   if(!rig||!rig.gameObject.activeInHierarchy||VisualCore.All<Transform>().Count(t=>t.name==RigName)!=1)throw new InvalidOperationException("Expected one active moving Key/Fill rig. Existing lights preserved.");
   var kt=rig.Find("Key");var ft=rig.Find("Fill");
   var key=kt?kt.GetComponent<Light>():null;var fill=ft?ft.GetComponent<Light>():null;
   if(!key||!fill||!kt.gameObject.activeInHierarchy||!ft.gameObject.activeInHierarchy||key.type!=LightType.Spot||fill.type!=LightType.Spot)throw new InvalidOperationException("Expected existing cabin spotlights Key and Fill. Custom rig preserved.");
   var renderers=root.GetComponentsInChildren<MeshRenderer>(false).Where(r=>r&&r.enabled&&!r.forceRenderingOff&&r.shadowCastingMode!=ShadowCastingMode.ShadowsOnly).ToArray();
   MeshRenderer desk=null;
   foreach(var name in new[]{"Center_Table_Desk_Part_02","DeskBody","Center_Table_Desk_Part_01","Mid_Table_Desk_Part"}){
    var matches=renderers.Where(r=>r.name==name&&InDeskGroup(r.transform,root)).ToArray();
    if(matches.Length>1)throw new InvalidOperationException("Ambiguous desk surface: "+name);
    if(matches.Length==1){desk=matches[0];break;}
   }
   if(!desk)throw new InvalidOperationException("No active central desk found. No lighting changes made.");
   var bounds=desk.bounds;
   if(bounds.size.sqrMagnitude<.01f||bounds.size.magnitude>6f)throw new InvalidOperationException("Unexpected desk bounds; preserved: "+bounds);
   var forward=Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up).normalized;
   if(forward.sqrMagnitude<.5f)throw new InvalidOperationException("Invalid driver forward vector.");
   var right=Vector3.Cross(Vector3.up,forward).normalized;
   var top=new Vector3(bounds.center.x,bounds.max.y,bounds.center.z);
   var kp=top+Vector3.up*.90f-right*.38f-forward*.22f;
   var aim=top+right*.08f+forward*.04f;
   var fp=top+Vector3.up*.68f+right*.35f-forward*.18f;
   if((kp-camera.transform.position).magnitude>3f)throw new InvalidOperationException("Measured desk light is too far from the driver; check model scale.");
   if((key.cullingMask&(1<<desk.gameObject.layer))==0)throw new InvalidOperationException("Key culling mask excludes the desk. Custom mask preserved; inspect the Light Inspector.");
   // Validate required URP fields before changing any asset. Never write into Packages/.
   var pipes=VisualCore.Pipelines();
   if(pipes.Length==0)throw new InvalidOperationException("No active/default/Web URP pipelines found.");
   foreach(var p in pipes)ValidateComponentShadowPipeline(p);
   // Existing V11 helper makes a project-owned copy if a package pipeline is still assigned.
   pipes=ShadowBudget.WritablePipelines();
   foreach(var p in pipes){ValidateComponentShadowPipeline(p);if(!global::Trainex.Modular.MaterialLibrary.Logical(p).StartsWith("Assets/",StringComparison.Ordinal))throw new InvalidOperationException("Non-project URP asset preserved.");}
   foreach(var p in pipes){
    Undo.RecordObject(p,"Enable additional light shadows");
    var so=new SerializedObject(p);
    var mode=so.FindProperty("m_AdditionalLightsRenderingMode");mode.enumValueIndex=Array.IndexOf(mode.enumNames,"PerPixel");
    so.FindProperty("m_AdditionalLightShadowsSupported").boolValue=true;
    so.FindProperty("m_SoftShadowsSupported").boolValue=true;
    var limit=so.FindProperty("m_AdditionalLightsPerObjectLimit");limit.intValue=Mathf.Max(4,limit.intValue);
    var high=so.FindProperty("m_AdditionalLightsShadowResolutionTierHigh");if(high!=null&&high.propertyType==SerializedPropertyType.Integer)high.intValue=Mathf.Max(1024,high.intValue);
    var any=so.FindProperty("m_AnyShadowsSupported");if(any!=null&&any.propertyType==SerializedPropertyType.Boolean)any.boolValue=true;
    so.ApplyModifiedProperties();
    p.additionalLightsShadowmapResolution=Mathf.Max(2048,p.additionalLightsShadowmapResolution);
    VisualCore.SetDirty(p);
    if(!p.supportsAdditionalLightShadows||p.additionalLightsShadowmapResolution<2048)throw new InvalidOperationException("URP shadow settings failed verification: "+p.name);
    Debug.Log("TRAINEX V33 pipeline: "+global::Trainex.Modular.MaterialLibrary.Logical(p)+" additional shadows="+p.supportsAdditionalLightShadows+", mode="+p.additionalLightsRenderingMode+", atlas="+p.additionalLightsShadowmapResolution+", per-object lights="+p.maxAdditionalLightsCount+", shadow distance="+p.shadowDistance+"m. Main light settings unchanged.");
   }
   var cameraData=camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
   if(cameraData&&!cameraData.renderShadows){Undo.RecordObject(cameraData,"Enable driver camera shadow rendering");cameraData.renderShadows=true;VisualCore.SetDirty(cameraData);Debug.Log("TRAINEX V33: enabled driver camera renderShadows; pose and other camera settings unchanged.");}
   // One asymmetric key aimed at the actual top, one weak shadowless fill. Both stay on moving rig.
   SetComponentSpot(key,kp,aim,1.65f,84f,2.20f);
   SetComponentSpot(fill,fp,aim,1.35f,80f,.18f);
   SetComponentKeyShadow(key);
   Undo.RecordObject(fill,"Shadowless fill");fill.shadows=LightShadows.None;VisualCore.SetDirty(fill);
   RepairCabinShadowFlagsV34(root,renderers,key,out int receivers,out int casters,out int enabledCasters,out int unverified);
   var nearby=VisualCore.All<Light>().Where(l=>l&&l!=key&&l!=fill&&l.enabled&&l.gameObject.activeInHierarchy&&l.type!=LightType.Directional&&bounds.SqrDistance(l.transform.position)<=l.range*l.range).ToArray();
   int extraShadowLights=nearby.Count(l=>l.shadows!=LightShadows.None);
   if(nearby.Length>0)Debug.LogWarning("TRAINEX V33: "+nearby.Length+" other light ranges intersect desk bounds (conservative check), "+extraShadowLights+" shadow-enabled. Existing station/manual lights unchanged; may wash out or compete for shadows: "+string.Join(", ",nearby.Select(l=>l.name).Take(12)));
   Debug.Log("TRAINEX V34: target="+desk.name+", center="+top+", key Soft strength=1, custom bias .04/.04, near=.03, High tier; fill shadowless. Verified cabin receivers="+receivers+", verified opaque cabin casters="+casters+", newly enabled="+enabledCasters+", unverified renderer entries="+unverified+". Only shadow flags on owned materials/renderers may change; finish, meshes, sun, station and environment objects unchanged. Inspect actual Game view shadows and additional-light atlas before saving.");
  }
  static void ValidateComponentShadowPipeline(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset p){
   if(!p)throw new InvalidOperationException("Missing URP asset.");
   var so=new SerializedObject(p);var mode=so.FindProperty("m_AdditionalLightsRenderingMode");
   if(mode==null||mode.propertyType!=SerializedPropertyType.Enum||Array.IndexOf(mode.enumNames,"PerPixel")<0)throw new InvalidOperationException("Additional light mode not recognized: "+p.name);
   foreach(var n in new[]{"m_AdditionalLightShadowsSupported","m_SoftShadowsSupported"}){var f=so.FindProperty(n);if(f==null||f.propertyType!=SerializedPropertyType.Boolean)throw new InvalidOperationException("Missing URP shadow field: "+n);}
   var lim=so.FindProperty("m_AdditionalLightsPerObjectLimit");if(lim==null||lim.propertyType!=SerializedPropertyType.Integer)throw new InvalidOperationException("Missing URP light limit.");
  }
  static bool InDeskGroup(Transform t,Transform root){for(var p=t;p&&p!=root;p=p.parent)if(p.name=="Desk_Parts_and_Interior"||p.name=="Desk_Parts_and_Interior.001")return true;return false;}
  static bool InComponentGroup(Transform t,Transform root){for(var p=t;p&&p!=root;p=p.parent)if(p.name=="Front_Components"||p.name=="Left_Components"||p.name=="Right_Components")return true;return false;}
  static bool ProtectedShadowPart(Transform t,Transform root){for(var p=t;p&&p!=root;p=p.parent){string n=p.name.ToLowerInvariant();if(new[]{"display","screen","glass","lens","indicator","label","decal","text","emission","illuminated","led_"}.Any(s=>n.Contains(s)))return true;}return false;}
  static bool VerifiedOpaqueShadowMaterial(Material m){return m&&m.shader&&m.renderQueue<2500&&m.GetTag("RenderType",false,"")=="Opaque"&&(!m.HasProperty("_Surface")||m.GetFloat("_Surface")<.5f)&&m.FindPass("ShadowCaster")>=0&&m.GetShaderPassEnabled("ShadowCaster");}
  static void SetComponentSpot(Light l,Vector3 position,Vector3 target,float range,float angle,float intensity){
   Undo.RecordObject(l.transform,"Aim existing cabin spot");l.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position,Vector3.up));VisualCore.SetDirty(l.transform);
   Undo.RecordObject(l,"Cabin spot settings");l.enabled=true;l.lightmapBakeType=LightmapBakeType.Realtime;l.color=Color.white;l.intensity=intensity;l.range=range;l.spotAngle=angle;l.innerSpotAngle=angle*.60f;VisualCore.SetDirty(l);
  }
  static void SetComponentKeyShadow(Light l){
   Undo.RecordObject(l,"Cabin key real-time shadows");l.shadows=LightShadows.Soft;l.shadowStrength=1f;l.shadowBias=.04f;l.shadowNormalBias=.04f;l.shadowNearPlane=.03f;VisualCore.SetDirty(l);
   var data=l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();if(!data)data=Undo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>(l.gameObject);
   Undo.RecordObject(data,"Cabin key local shadow bias and filter");data.usePipelineSettings=false;data.softShadowQuality=UnityEngine.Rendering.Universal.SoftShadowQuality.Low;
   // The public tier setter can reject edit mode; use the verified serialized integer instead.
   var so=new SerializedObject(data);var tier=so.FindProperty("m_AdditionalLightsShadowResolutionTier");if(tier!=null&&tier.propertyType==SerializedPropertyType.Integer){tier.intValue=2;so.ApplyModifiedProperties();}else Debug.LogWarning("TRAINEX V33: shadow resolution tier unavailable; previous value retained.");
   VisualCore.SetDirty(data);
  }
  // TRAINEX_SHADOW_RECEPTION_V34: correct shadow flags, never replace a finish.
  static void RepairCabinShadowFlagsV34(Transform root,MeshRenderer[] renderers,Light key,out int receivers,out int casters,out int enabledCasters,out int unverified){
   receivers=0;casters=0;enabledCasters=0;unverified=0;
   const string ownedMaterials="Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/";
   var scoped=renderers.Where(r=>V34CabinSurface(r.transform,root)).ToArray();
   var all=VisualCore.All<Renderer>();
   var materials=scoped.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
   int repaired=0;int blocked=0;
   foreach(var m in materials){
    if(!V34Opaque(m))continue;
    bool hasReceive=m.HasProperty("_ReceiveShadows");
    bool receiveOff=m.IsKeywordEnabled("_RECEIVE_SHADOWS_OFF")||(hasReceive&&m.GetFloat("_ReceiveShadows")<.5f);
    bool castOff=m.FindPass("ShadowCaster")>=0&&!m.GetShaderPassEnabled("ShadowCaster");
    if(!receiveOff&&!castOff)continue;
    string path=global::Trainex.Modular.MaterialLibrary.Logical(m);
    // Only repair persistent, cabin-owned opaque URP Lit finishes. Never touch an imported/shared
    // material, a display, or a material referenced outside the verified cabin scope in this scene.
    if(!path.StartsWith(ownedMaterials,StringComparison.Ordinal)||!path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase)||!AssetDatabase.IsMainAsset(m)||m.shader.name!="Universal Render Pipeline/Lit"||
       !hasReceive||all.Any(r=>r&&!V34CabinSurface(r.transform,root)&&r.sharedMaterials.Contains(m))){
     blocked++;Debug.LogWarning("TRAINEX V34: shadow-disabled material outside safe ownership/scope; preserved: "+path+" / "+m.name,m);continue;
    }
    Undo.RecordObject(m,"Restore cabin material shadow flags");
    string before="receive="+m.GetFloat("_ReceiveShadows")+", off keyword="+m.IsKeywordEnabled("_RECEIVE_SHADOWS_OFF")+", caster="+m.GetShaderPassEnabled("ShadowCaster");
    m.SetFloat("_ReceiveShadows",1f);m.DisableKeyword("_RECEIVE_SHADOWS_OFF");
    if(m.FindPass("ShadowCaster")>=0)m.SetShaderPassEnabled("ShadowCaster",true);
    VisualCore.SetDirty(m);
    if(m.GetFloat("_ReceiveShadows")<.5f||m.IsKeywordEnabled("_RECEIVE_SHADOWS_OFF"))throw new InvalidOperationException("Shadow flag verification failed: "+path);
    repaired++;Debug.Log("TRAINEX V34: repaired "+path+" ("+before+") -> receive=1, off keyword=false. Finish unchanged.",m);
   }
   int masks=0;int noPass=0;int propertyBlocks=0;int slotMismatch=0;
   foreach(var r in scoped){
    var mats=r.sharedMaterials;
    if(mats.Length==0||!mats.All(V34Opaque)){unverified++;continue;}
    bool canCast=mats.All(m=>m.FindPass("ShadowCaster")>=0&&m.GetShaderPassEnabled("ShadowCaster"));
    bool castChange=canCast&&r.shadowCastingMode==ShadowCastingMode.Off;
    if(!r.receiveShadows||castChange){Undo.RecordObject(r,"Cabin surface shadow flags");r.receiveShadows=true;if(castChange){r.shadowCastingMode=ShadowCastingMode.On;enabledCasters++;}VisualCore.SetDirty(r);}
    if(mats.All(m=>!m.IsKeywordEnabled("_RECEIVE_SHADOWS_OFF")&&(!m.HasProperty("_ReceiveShadows")||m.GetFloat("_ReceiveShadows")>=.5f)))receivers++;
    else unverified++;
    if(canCast&&r.shadowCastingMode!=ShadowCastingMode.Off)casters++;
    else if(!canCast){noPass++;if(noPass<=12)Debug.LogWarning("TRAINEX V34: missing/disabled named ShadowCaster pass: "+r.name+" / "+string.Join(", ",mats.Select(m=>m.shader.name)),r);}
    if((key.cullingMask&(1<<r.gameObject.layer))==0){masks++;if(masks<=12)Debug.LogWarning("TRAINEX V34: key culling mask excludes "+r.name,r);}
    if(r.HasPropertyBlock())propertyBlocks++;
    var f=r.GetComponent<MeshFilter>();if(f&&f.sharedMesh&&mats.Length!=f.sharedMesh.subMeshCount)slotMismatch++;
   }
   Debug.Log("TRAINEX V34 audit: scoped renderers="+scoped.Length+", material shadow flags repaired="+repaired+", protected/shared materials skipped="+blocked+", missing caster pass="+noPass+", key mask exclusions="+masks+", property blocks retained="+propertyBlocks+", slot mismatches retained="+slotMismatch+". No colors, textures, PBR values, meshes or assignments changed. Inspect actual shadows in Game view.");
  }
  static bool V34Opaque(Material m){
   if(!m||!m.shader||m.renderQueue<0||m.renderQueue>=2500)return false;
   if(m.HasProperty("_Surface")&&m.GetFloat("_Surface")>=.5f)return false;
   if(m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")||m.IsKeywordEnabled("_ALPHATEST_ON")||(m.HasProperty("_AlphaClip")&&m.GetFloat("_AlphaClip")>.5f))return false;
   string tag=m.GetTag("RenderType",false,"");
   return tag=="Opaque"||string.IsNullOrEmpty(tag);
  }
  static bool V34CabinSurface(Transform t,Transform root){
   if(!t||!t.IsChildOf(root))return false;
   // Desk structure can include Front_Display_Board; do not reject it merely for its name.
   // Only its exact structural meshes, not attached controls, are handled by this branch.
   if(InDeskGroup(t,root)){
    string n=t.name;
    if(n=="DeskBody"||n=="DeskBody_Front"||n=="DeskBody_UnderCover"||n=="Front_Display_Board"||n=="Hood"||n=="Hood_Cheek_01"||n=="Hood_Cheek_02"||n=="TRAINEX_Cabinet_Cut_Face"||n=="Steel_Foot_Rest_Plate"||n.StartsWith("Back_Table_Desk_Part_",StringComparison.Ordinal)||n.StartsWith("Center_Table_Desk_Part_",StringComparison.Ordinal)||n.StartsWith("Right_Table_Desk_Part_",StringComparison.Ordinal)||n=="Left_Table_Desk_Part"||n.StartsWith("Left_Table_Desk_Part_02",StringComparison.Ordinal)||n=="Left_Shelf_Table_Desk_Part"||n=="Mid_Table_Desk_Part")return true;
   }
   if(ProtectedShadowPart(t,root))return false;
   if(InComponentGroup(t,root))return true;
   for(var p=t;p&&p!=root;p=p.parent){
    if(p.name=="Cab-Layout"||p.name=="Cab-Layout.001"||p.name=="TRAINEX_CabinPanelCompleteFix_V3")return true;
   }
   return false;
  }
  const string RigName="TRAINEX_Modular_CabinLightingV4";
  static bool InRig(Light l)=>l.transform.parent&&l.transform.parent.name==RigName;
  static bool Owned(Light l)=>InRig(l)||l.name=="TRAINEX_Modular_CabinFill"||l.name=="TRAINEX_CabinSoftFill_V3";
  static Light[] LocalLights(Transform camera)=>VisualCore.All<Light>().Where(l=>l&&l.enabled&&l.gameObject.activeInHierarchy&&l.type!=LightType.Directional&&(Owned(l)||(Vector3.ProjectOnPlane(l.transform.position-camera.position,Vector3.up).magnitude<=2.6f&&Mathf.Abs(l.transform.position.y-camera.position.y)<=1.8f))).ToArray();
  static void Configure(Light l,Vector3 position,Vector3 target,float intensity){Undo.RecordObject(l.transform,"Cabin light pose");l.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position,Vector3.up));VisualCore.SetDirty(l.transform);Undo.RecordObject(l,"Cabin light settings");l.type=LightType.Spot;l.enabled=true;l.color=new Color(1f,.985f,.965f);l.intensity=intensity;l.range=2.8f;l.spotAngle=92f;l.innerSpotAngle=56f;l.shadows=LightShadows.None;l.lightmapBakeType=LightmapBakeType.Realtime;VisualCore.SetDirty(l);if(l.name=="Key"&&VisualCore.Pipelines().Any(p=>p.supportsAdditionalLightShadows))SetComponentKeyShadow(l);}
 }
}
