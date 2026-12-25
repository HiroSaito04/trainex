using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Trainex.Modular {
 public static class PostProcessing {
  public static void Apply()=>VisualCore.Run("Post Processing",ApplyCore);
 internal static void ApplyCore(){var cfg=VisualCore.Settings();var camGo=VisualCore.Find("TRAINEX_Driver_Camera");var old=VisualCore.Find("TRAINEX_Rendering_Calibration");var volume=old?old.GetComponent<Volume>():null;var camera=camGo?camGo.GetComponent<Camera>():null;if(!camera)throw new InvalidOperationException("Missing camera");
 // Use existing dedicated calibration volume only; do not stack a new global volume over manual grades.
 const string path=VisualCore.Base+"Rendering/PostProcessing/Generated/Grade.asset";if(volume&&volume.sharedProfile&&AssetDatabase.GetAssetPath(volume.sharedProfile)==path){Debug.Log("TRAINEX grade already assigned; existing generated/manual edits preserved.");return;}if(!volume||!volume.sharedProfile||AssetDatabase.GetAssetPath(volume.sharedProfile)!="Assets/TRAINEX/Settings/TRAINEX_Rendering_Calibration.asset")throw new InvalidOperationException("Expected dedicated calibration volume/profile missing or customized; preserved. Inspect manually.");
 var original=volume.sharedProfile;if(!original.TryGet<ColorAdjustments>(out var oldColor)||!original.TryGet<Tonemapping>(out var oldTone))throw new InvalidOperationException("Expected grade components missing. No profile edits.");var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);if(profile)throw new InvalidOperationException("Unassigned generated grade preserved; review before replacing it.");if(!profile){profile=ScriptableObject.CreateInstance<VolumeProfile>();VisualCore.NewAsset(profile,path);foreach(var component in original.components){if(!component)continue;var copy=UnityEngine.Object.Instantiate(component);copy.name=component.name;profile.components.Add(copy);AssetDatabase.AddObjectToAsset(copy,profile);}VisualCore.SetDirty(profile);}if(!profile.TryGet<ColorAdjustments>(out var color)||!profile.TryGet<Tonemapping>(out var tone))throw new InvalidOperationException("Generated profile missing required grade components");Undo.RecordObject(volume,"Dedicated grade override");volume.sharedProfile=profile;VisualCore.SetDirty(volume);
 Undo.RecordObject(color,"Exposure and grade");color.active=true;color.postExposure.Override(Mathf.Clamp(cfg.exposure,-.2f,.35f));color.contrast.Override(Mathf.Clamp(cfg.contrast,-5,5));color.saturation.Override(0);color.colorFilter.Override(Color.white);color.hueShift.Override(0);VisualCore.SetDirty(color);Undo.RecordObject(tone,"Neutral filmic highlights");tone.active=true;tone.mode.Override(TonemappingMode.Neutral);VisualCore.SetDirty(tone);
 var d=camera.GetComponent<UniversalAdditionalCameraData>();if(d){Undo.RecordObject(d,"Post processing camera opt-in");d.renderPostProcessing=true;d.volumeLayerMask=d.volumeLayerMask.value|(1<<volume.gameObject.layer);VisualCore.SetDirty(d);}else Debug.LogWarning("TRAINEX: camera missing URP data; post processing may not display.");
 }
 }
}
