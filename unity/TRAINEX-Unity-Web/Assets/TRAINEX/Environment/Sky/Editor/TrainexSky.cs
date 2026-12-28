using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace Trainex.Modular {
 public static class Sky {
  // Atmosphere requests sky-owned sun shafts through this narrow interface.
  internal static void ConfigureAtmosphere(){var m=RenderSettings.skybox;if(!m||global::Trainex.Modular.MaterialLibrary.Logical(m)!=MaterialPath||!m.HasProperty("_RayStrength")){Debug.LogWarning("TRAINEX Atmosphere: Apply Sky first to enable horizon sun shafts.");return;}Undo.RecordObject(m,"Sky atmospheric shafts");m.SetFloat("_RayStrength",.18f);EditorUtility.SetDirty(m);}

  // TRAINEX_CLOUD_SKY_V1: existing panel and workflow entry points retained.
  const string ShaderPath=VisualCore.Base+"Environment/Sky/Shaders/TrainexDaylightClouds.shader";
  const string NoisePath=VisualCore.Base+"Environment/Sky/Textures/TrainexCloudDensity.png";
  const string ReliefPath=VisualCore.Base+"Environment/Sky/Textures/MayonReliefV12.png";
  const string MaterialPath=VisualCore.Base+"Environment/Sky/Generated/DaylightCloudsV7.mat";
  public static void Apply()=>VisualCore.Run("Sky",ApplyCore);
  internal static void ApplyCore(){
   var shader=global::Trainex.Modular.MaterialLibrary.Load<Shader>(ShaderPath);
   if(!shader || !shader.isSupported)throw new InvalidOperationException("TRAINEX sky shader missing or unsupported: "+ShaderPath);
   var importer=global::Trainex.Modular.MaterialLibrary.Importer(NoisePath) as TextureImporter;
   if(importer==null)throw new InvalidOperationException("Cloud density texture not imported: "+NoisePath);
   // Only the Sky-owned noise texture is changed; never edit source sky or model textures.
   if(importer.textureType!=TextureImporterType.Default || importer.sRGBTexture || importer.wrapMode!=TextureWrapMode.Repeat || !importer.mipmapEnabled || importer.isReadable || importer.maxTextureSize!=512 || importer.filterMode!=FilterMode.Trilinear || importer.textureCompression!=TextureImporterCompression.Uncompressed || importer.npotScale!=TextureImporterNPOTScale.None){
    importer.textureType=TextureImporterType.Default; importer.sRGBTexture=false; importer.wrapMode=TextureWrapMode.Repeat;
    importer.mipmapEnabled=true; importer.isReadable=false; importer.maxTextureSize=512; importer.filterMode=FilterMode.Trilinear;
    importer.textureCompression=TextureImporterCompression.Uncompressed; importer.npotScale=TextureImporterNPOTScale.None;
    importer.SaveAndReimport();
   }
   var texture=global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(NoisePath);
   if(!texture)throw new InvalidOperationException("Cloud density texture unavailable after import.");
   var reliefImporter=global::Trainex.Modular.MaterialLibrary.Importer(ReliefPath) as TextureImporter;
   if(!reliefImporter)throw new InvalidOperationException("Mayon relief texture missing: "+ReliefPath);
   if(reliefImporter.textureType!=TextureImporterType.Default||!reliefImporter.sRGBTexture||reliefImporter.wrapMode!=TextureWrapMode.Clamp||!reliefImporter.mipmapEnabled||reliefImporter.isReadable||reliefImporter.maxTextureSize!=1024||reliefImporter.filterMode!=FilterMode.Trilinear||reliefImporter.npotScale!=TextureImporterNPOTScale.None||!reliefImporter.alphaIsTransparency||reliefImporter.alphaSource!=TextureImporterAlphaSource.FromInput){
    reliefImporter.textureType=TextureImporterType.Default;reliefImporter.sRGBTexture=true;reliefImporter.wrapMode=TextureWrapMode.Clamp;
    reliefImporter.mipmapEnabled=true;reliefImporter.isReadable=false;reliefImporter.maxTextureSize=1024;reliefImporter.filterMode=FilterMode.Trilinear;
    reliefImporter.npotScale=TextureImporterNPOTScale.None;reliefImporter.alphaSource=TextureImporterAlphaSource.FromInput;reliefImporter.alphaIsTransparency=true;
    reliefImporter.textureCompression=TextureImporterCompression.CompressedHQ;reliefImporter.SaveAndReimport();
   }
   var relief=global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(ReliefPath);if(!relief)throw new InvalidOperationException("Mayon relief import failed.");
   var mat=global::Trainex.Modular.MaterialLibrary.Load<Material>(MaterialPath);
   if(mat && mat.shader!=shader)throw new InvalidOperationException("Existing cloud material uses a different shader; preserved: "+MaterialPath);
   if(!mat){
    mat=new Material(shader){name="TRAINEX Daylight Clouds"};
    mat.SetTexture("_CloudNoise",texture);
    VisualCore.NewAsset(mat,MaterialPath);
   }
   // Reuse the V7-owned material; applying Sky explicitly resets the specified appearance properties only.
   // Read the existing sun direction, never change its light or global ambient settings.
   var sun=RenderSettings.sun;
   if(!sun || sun.type!=LightType.Directional){var go=VisualCore.Find("TRAINEX_Sun");sun=go?go.GetComponent<Light>():null;}
   if(sun && sun.type==LightType.Directional){
    Vector3 dir=-sun.transform.forward;
    Undo.RecordObject(mat,"Sync sky sun direction");
    mat.SetVector("_SunDirection",new Vector4(dir.x,dir.y,dir.z,0));
    EditorUtility.SetDirty(mat);
   }else Debug.LogWarning("TRAINEX Sky: no directional sun found; using material sun direction.");
   // A single mountain is rendered in the sky, never as scene geometry.
   // Validate old cone ownership before removing it. Preserve unknown/manual objects.
   var legacy=LegacyCones();
   var cameraGo=VisualCore.Find("TRAINEX_Driver_Camera");
   if(!cameraGo)throw new InvalidOperationException("Driver camera missing; cannot set volcano bearing.");
   var f=Vector3.ProjectOnPlane(cameraGo.transform.forward,Vector3.up).normalized;
   if(f.sqrMagnitude<.1f)throw new InvalidOperationException("Driver heading invalid.");
   // Reset the bearing to the driver's forward view rather than retain an invisible old bearing.
   f=Quaternion.AngleAxis(8,Vector3.up)*f;
   Undo.RecordObject(mat,"Sky V12 appearance");
   // Remove known old physical cones before assigning the replacement sky; unknown content fails preflight.
   foreach(var g in legacy)Undo.DestroyObjectImmediate(g);
   mat.SetVector("_VolcanoDirection",new Vector4(f.x,0,f.z,0));
   mat.SetTexture("_CloudNoise",texture);mat.SetTexture("_VolcanoRelief",relief);mat.SetFloat("_UseRelief",1);
   mat.SetFloat("_VolcanoHeight",.185f);mat.SetFloat("_VolcanoWidth",.39f);mat.SetFloat("_RayStrength",.18f);
   mat.SetColor("_Zenith",new Color(.19f,.42f,.68f));mat.SetColor("_Horizon",new Color(.60f,.72f,.78f));
   mat.SetColor("_Below",new Color(.60f,.72f,.78f));mat.SetColor("_CloudLight",new Color(1f,.97f,.91f));
   mat.SetColor("_CloudShade",new Color(.58f,.65f,.73f));mat.SetColor("_SunColor",new Color(1f,.82f,.58f));
   mat.SetFloat("_Coverage",.43f);mat.SetFloat("_Cirrus",.16f);mat.SetFloat("_SunGlow",.30f);
   EditorUtility.SetDirty(mat);
   Debug.Log("TRAINEX Sky V12: removed "+legacy.Length+" recognized legacy physical volcano roots; one relief volcano at driver bearing +8 degrees.");
   RenderSettings.skybox=mat;
   var driver=VisualCore.Find("TRAINEX_Driver_Camera");
   var camera=driver?driver.GetComponent<Camera>():null;
   if(camera && camera.clearFlags!=CameraClearFlags.Skybox)Debug.LogWarning("TRAINEX Sky: driver camera does not clear to Skybox. Camera settings preserved; inspect Camera subsystem.");
   Debug.Log("TRAINEX Sky V12: bounded dome cloud projection and elevated shaft fade; single shaded Mayon-inspired relief. Camera and lighting unchanged.");
  }
  static GameObject[] LegacyCones(){
   var land=VisualCore.Find("TRAINEX_Landscape3D");
   var matches=VisualCore.All<Transform>().Where(t=>t.name=="TRAINEX_Modular_VolcanoV6").ToArray();
   foreach(var t in matches){
    if(!land||t.parent!=land.transform||t.childCount!=1||t.GetComponents<Component>().Any(c=>!c||!(c is Transform)))throw new InvalidOperationException("Unexpected volcano root; preserved: "+t.name);
    var cone=t.GetChild(0);if(cone.name!="MayonLike"||cone.childCount!=1||cone.GetComponents<Component>().Any(c=>!c||!(c is Transform)))throw new InvalidOperationException("Manual volcano content preserved.");
    var mesh=cone.GetChild(0);var mf=mesh.GetComponent<MeshFilter>();var mr=mesh.GetComponent<MeshRenderer>();
    const string dir=VisualCore.Base+"Environment/Trees/GeneratedV6/";
    if(mesh.name!="VolcanoMesh"||mesh.childCount!=0||!mf||!mf.sharedMesh||!mr||mr.sharedMaterials.Length!=1||global::Trainex.Modular.MaterialLibrary.Logical(mf.sharedMesh)!=dir+"Volcano.asset"||global::Trainex.Modular.MaterialLibrary.Logical(mr.sharedMaterial)!=dir+"Volcano.mat"||mesh.GetComponents<Component>().Any(c=>!c||(!(c is Transform)&&!(c is MeshFilter)&&!(c is MeshRenderer))))throw new InvalidOperationException("Unrecognized volcano mesh or material; preserved.");
   }
   return matches.Select(t=>t.gameObject).ToArray();
  }
 }
}
