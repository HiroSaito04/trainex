using UnityEditor;
using UnityEngine;
namespace Trainex.Modular {
 public static class Workflow {
 public static void ApplyAll(){if(!VisualCore.Ready())return;/* TRAINEX_COVERAGE_V3: Foliage owns validation and replacement of legacy generated cover. */if(!EditorUtility.DisplayDialog("TRAINEX modular enhancements","Apply sky, ground, railroad, foliage, supplemental trees, lighting, reflections, haze and post-processing independently. Existing manual assets are retained; recognized generated ground cover is replaced only after successful foliage generation. No auto-save/build. Select cabin material finishes and quality separately.","Apply","Cancel"))return;
 // Stop after a failed dependency; prior completed modules remain available for review.
 if(!VisualCore.Run("Sky",Sky.ApplyCore))return;if(!VisualCore.Run("Ground",Ground.ApplyCore))return;if(!VisualCore.Run("Railroad",Railroad.ApplyCore))return;if(!VisualCore.Run("Foliage",Foliage.ApplyCore))return;if(!VisualCore.Run("Trees",Trees.ApplyCore))return;if(!VisualCore.Run("Lighting",Lighting.ApplyCore))return;if(!VisualCore.Run("Reflections",Reflections.ApplyCore))return;if(!VisualCore.Run("Atmosphere",Atmosphere.ApplyCore))return;if(!VisualCore.Run("Post Processing",PostProcessing.ApplyCore))return;Audit.Run();}
 // TRAINEX_CONTROL_PANEL_ONLY_V1: editor UI only; subsystem methods stay separate.
 static bool cabin=true, railroad=true, environment=true, rendering=true, lighting=true, camera=false, quality=false;
 static void Button(string label,System.Action action){if(GUILayout.Button(label))action();}
 public static void Draw(){
   EditorGUILayout.Space();
   EditorGUILayout.LabelField("Visual workflow",EditorStyles.boldLabel);
   Button("Apply All Visual Enhancements",ApplyAll);
   EditorGUILayout.HelpBox("Individual commands change only their own subsystem. Apply All uses the existing workflow order; it does not save or build.",MessageType.None);
   cabin=EditorGUILayout.Foldout(cabin,"Cabin materials",true);
   if(cabin){
     EditorGUILayout.HelpBox("Select only the opaque cabin surfaces you want to change.",MessageType.None);
     Button("Apply selected matte surfaces",CabinInteriorUpgrade.Matte);
     Button("Apply selected metal surfaces",CabinInteriorUpgrade.Metal);
     Button("Reduce cabin glare",CabinInteriorUpgrade.Glare);
     Button("Repair cabin wall seams",CabinInteriorUpgrade.Repair);
     Button("Apply full cabin interior upgrade",CabinInteriorUpgrade.Apply);
     Button("Apply door and MCRB button design",global::Trainex.EditorTools.TrainexCabButtonStyleUpgrade.ApplyFromMenu);
     Button("Apply master handle joint and green horn",global::Trainex.EditorTools.TrainexMasterHornRefinement.Queue);
     
     Button("Audit cabin interior (read-only)",CabinInteriorUpgrade.AuditOnly);
   }
   railroad=EditorGUILayout.Foldout(railroad,"Railroad",true);
   if(railroad)Button("Apply Railroad",Railroad.Apply);
   environment=EditorGUILayout.Foldout(environment,"Environment enhancements",true);
   if(environment){
     Button("Apply Sky",Sky.Apply);Button("Apply Ground",Ground.Apply);
     Button("Apply Foliage",Foliage.Apply);Button("Apply Trees",Trees.Apply);
     Button("Apply Atmosphere",Atmosphere.Apply);Button("Apply Particles (local)",Particles.Apply);
     Button("Apply billboard",RailwayBillboard.Apply);Button("Apply station",RailwayStation.Apply);Button("Apply PHILIPPINES sign",RailwayPhilippinesSign.Apply);
   }
   rendering=EditorGUILayout.Foldout(rendering,"Rendering",true);
   if(rendering){Button("Apply Reflections",Reflections.Apply);Button("Apply cabin desk reflections",Reflections.ApplyCabinDesk);Button("Apply Post Processing",PostProcessing.Apply);}
   EditorGUILayout.LabelField("Material library",EditorStyles.boldLabel);
   Button("Audit materials and texture dependencies (read-only)",MaterialLibrary.Audit);
   Button("Archive verified unused legacy materials",MaterialLibrary.Archive);
   EditorGUILayout.LabelField("Project maintenance",EditorStyles.boldLabel);
   Button("Audit Unity project clutter (read-only)",ProjectMaintenance.Audit);
   Button("Archive verified Unity project clutter",ProjectMaintenance.Archive);
   lighting=EditorGUILayout.Foldout(lighting,"Lighting",true);
   if(lighting){Button("Apply Lighting",Lighting.Apply);Button("Apply cabin contrast lighting",Lighting.ApplyCabinContrast);}
   camera=EditorGUILayout.Foldout(camera,"Camera",true);
   if(camera){Button("Sync Camera from Model",CameraCommands.Sync);Button("Restore saved camera",global::TrainexCameraPoseTools.RestoreFromSavedPose);}
   quality=EditorGUILayout.Foldout(quality,"Optimization / quality profiles",true);
   if(quality){
     EditorGUILayout.HelpBox("Explicit Editor/WebGL settings. Mobile is the recommended initial mixed-device profile. Profiles are global, not automatic detection.",MessageType.None);
     Button("Mobile - WebGL",QualityProfiles.Low);Button("Balanced - WebGL",QualityProfiles.Medium);
     Button("Ultra - capable devices",QualityProfiles.Ultra);
   }
 }
 }
}
