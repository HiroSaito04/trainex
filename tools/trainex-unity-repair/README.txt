TRAiNEX — model / material / rendering repair
================================================

This is an automated export and installation tool, NOT a pre-baked replacement GLB.
It uses your latest saved local .blend, without saving changes back to it.
Blender 5.1 and Unity 6.6 are the target versions. Local runtime test required.

1. Save the intended original Blender source and close Blender. In Unity, save
   the current scene and close the editor. Back up Assets and ProjectSettings
   outside your repo. Extract both patch ZIPs into D:\trainex.
2. In PowerShell from D:\trainex run:
   powershell -ExecutionPolicy Bypass -File ".\tools\trainex-unity-repair\Export-And-Install.ps1"
   If Blender is not discovered, append -Blender "C:\...\blender.exe".
   The tool uses CPU Cycles for portability, creates 4K paint and 2K roughness
   per painted object, exports to a timestamped Downloads directory, checks
   shell material slots, texture maps, cavity bounds and key control names,
   then asks before copying the result into Unity. Original model and .meta
   remain unchanged. If it fails, read export-report.json and blender-export.log.
3. Open Unity, wait for import and compilation, open TRAINEX_DriverCab.
   Run TRAINEX > 1 - Apply Cabin Setup, then TRAINEX > Rendering >
   Restore Baked Materials and Audit. Expect baked paint slots >0, shells with
   cavity materials >0 and stale/missing slots / critical bindings =0.
   Because this update removes old objects, stale references may require
   TRAINEX > Advanced > Recreate Cabin Scene ONCE after backing up the scene.
   It preserves the authored driver camera pose but recreates other objects.
   Then rerun the audit. Do not force a build if the audit reports errors.
4. Run TRAINEX > Rendering > Apply Blender-inspired Lighting LAST.
   If the export generated TRAINEX_BlenderWorld.exr, this command imports
   it as an HDR cubemap and uses it for sky/environment reflections.
   Otherwise the prior procedural sky remains. Adjust the sky material rotation
   and TRAINEX_Sun direction as necessary to match the reference lighting.
5. Ctrl+S. Test Game view, then Play mode. Check windshield transparency,
   cavity wall materials, paint borders, rail surfaces, controls, TMS,
   driver view, WASD/E/Q/Shift/Home, touch movement, and movement while train
   travels/turns. Scene view alone is not proof of Game view grading.
6. TRAINEX > 2 - Build Website, then npm run dev at repo root.
   WebGL/mobile performance and C# compilation are not tested in this patch.
   Do not stage/commit/push unrelated local changes.

Collision patch:
- Replaces only TrainexFlyCamera.cs and adds a binary movement grid + meta.
- Uses current uploaded watertight Cab B cutter as a moving local-space cage.
- Grid derived from 4 cm voxels with conservative interior erosion; live
  expanded desk/floor/rear door/wall bounds are additional obstacles.
- Does not add colliders, change input bindings or modify clickable controls.
- Blocks translation if geometry or initial camera pose fails safety checks;
  Home restores the saved pose. Some walkable space may be conservatively
  blocked. Recalibration required if cavity geometry changes.
- New model has only Cab B; not a general collision grid for Cab A.

Rollback:
- Restore Unity-old.glb from the timestamped Downloads export directory;
  retain original GLB .meta. Restore scene/Assets from your backup.
- Remove new files and restore the two replaced scripts from your backup.
- No Git operation is performed by the tools.
