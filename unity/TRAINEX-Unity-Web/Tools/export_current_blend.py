"""TRAINEX: export the currently supplied Blender model WITHOUT SAVING IT.

Run with Blender 5.1+ in background, launched by Tools/Refresh-TRAINEX-Unity.ps1.
Cutter meshes remain available to Boolean modifiers in the .blend and are kept
in the export. The Unity editor disables only their MeshRenderer components.

No source .blend is saved, no meshes or modifier stacks are rewritten.
"""
import bpy
import sys
import json
import math
import os
from mathutils import Vector



# Do NOT add cutters, apply new Boolean modifiers or change windshield design.
# Only the modifiers already authored in the opened .blend are evaluated
# into the output copy by export_apply=True. The Blender source is NEVER saved.


def u3(v):
    # Blender Z-up -> glTF (x,z,-y) -> glTFast Unity (flip X, not Z).
    # Hence Blender (x,y,z) -> Unity (-x,z,-y).
    return [-float(v.x), float(v.z), -float(v.y)]


def main():
    sep = sys.argv.index('--') if '--' in sys.argv else -1
    args = sys.argv[sep+1:] if sep >= 0 else []
    if len(args) != 2:
        raise SystemExit('Expected: -- OUTPUT_GLB OUTPUT_CAMERA_JSON')
    output, camera_json = map(os.path.abspath, args)
    source_path = bpy.data.filepath
    if not source_path or not os.path.isfile(source_path):
        raise RuntimeError('Open the source TRAiNEX_Cabin_Final_Design.blend using Blender -b first.')
    if os.path.normcase(os.path.realpath(output)) == os.path.normcase(os.path.realpath(source_path)):
        raise RuntimeError('Refusing to export over the original .blend')

    camera = bpy.data.objects.get('User_Default_POV')
    if not camera or camera.type != 'CAMERA':
        raise RuntimeError('Blender object User_Default_POV must exist and be a CAMERA.')

    # Frame 1 of the authored scene, not the demonstration animation.
    scene = bpy.context.scene
    scene.frame_set(scene.frame_start)
    bpy.context.view_layer.update()
    matrix = camera.matrix_world.copy()
    pos = matrix.translation
    quat = matrix.to_quaternion()
    forward = quat @ Vector((0.0, 0.0, -1.0))
    up = quat @ Vector((0.0, 1.0, 0.0))
    cam = camera.data
    aspect = (scene.render.resolution_x * scene.render.pixel_aspect_x) / max(
        1, scene.render.resolution_y * scene.render.pixel_aspect_y)
    sensor_w = float(cam.sensor_width)
    sensor_h = sensor_w / max(.01, aspect) if cam.sensor_fit in ('AUTO','HORIZONTAL') else float(cam.sensor_height)
    fovy = math.degrees(2 * math.atan(sensor_h/(2 * max(0.01,cam.lens))))
    data = {
        'sourceFile': os.path.basename(source_path),
        'cameraName': camera.name,
        'positionBlender': [float(x) for x in pos],
        'positionUnity': u3(pos),
        'forwardUnity': u3(forward),
        'upUnity': u3(up),
        'lensMillimeters': float(cam.lens),
        'sensorWidthMillimeters': sensor_w,
        'verticalFieldOfView': fovy,
    }

    cutters = [ob for ob in bpy.data.objects if ob.name.startswith('CUT_')]
    print('TRAINEX: source:', source_path)
    print('TRAINEX: User_Default_POV (Blender):', tuple(round(x,4) for x in pos))
    print('TRAINEX: keeping', len(cutters), 'CUT_ objects as Boolean sources in the original .blend')
    print('TRAINEX: All existing meshes, their parents and modifiers are unedited in the source .blend.')
    os.makedirs(os.path.dirname(output),exist_ok=True)
    os.makedirs(os.path.dirname(camera_json),exist_ok=True)

    # Blender 5.x glTF exporter: evaluate EXISTING author-made modifiers in
    # the game-ready GLB. Do not add single-pane cuts or any other geometry.
    # Keep the CUT_ helpers as non-rendered nodes in Unity, never delete source cutters.
    # GLB export evaluates ONLY the existing authored modifiers, without
    # adding any geometry or changing the source .blend.

    # ==========================================
    # Evaluate existing cabin shell Boolean cuts
    # ==========================================

    for side in ("A", "B"):
        shell_name = f"Cab_Shell_{side}"

        cutter_names = {
            f"CUT_Cab_Shell_{side}",
            f"CUT_Cab_Shell_{side}_Cavity",
        }

        shell = bpy.data.objects.get(shell_name)

        if shell is None:
            raise RuntimeError(f"Missing cabin shell: {shell_name}")

        found_cutters = set()

        for modifier in shell.modifiers:
            if modifier.type != "BOOLEAN":
                continue

            operand = modifier.object

            if operand is None:
                continue

            if operand.name not in cutter_names:
                continue

            if modifier.operation != "DIFFERENCE":
                continue

            modifier.show_viewport = True
            modifier.show_render = True

            found_cutters.add(operand.name)

            print(
                f"TRAINEX: {shell_name} | "
                f"Enabled {modifier.name} | "
                f"Cutter: {operand.name}"
            )

        missing = cutter_names - found_cutters

        if missing:
            raise RuntimeError(
                f"{shell_name}: missing expected Boolean modifiers "
                f"for {', '.join(sorted(missing))}"
            )

    bpy.context.view_layer.update()

    # Export existing evaluated geometry.
    # Never save or modify the original Blender file on disk.

    bpy.ops.export_scene.gltf(
        filepath=output,
        export_format='GLB',
        export_cameras=True,
        export_lights=False,
        export_animations=False,
        export_yup=True,
        use_selection=False,
        use_visible=False,
        use_renderable=False,
        export_apply=True,
        export_extras=True,
        export_materials='EXPORT',
        export_texcoords=True,
        export_normals=True,
        export_tangents=False,
    )


    if os.path.getsize(output) < 4096:
        raise RuntimeError('Blender created an unexpectedly small GLB: '+output)
    with open(camera_json, 'w', encoding='utf8') as f:
        json.dump(data,f,indent=2)
        f.write('\n')
    print('TRAINEX_EXPORTED_GLB:',output)
    print('TRAINEX_CAMERA_POSE_JSON:',camera_json)
    print('TRAINEX_SOURCE_BLEND_SAVED: NO')


if __name__ == '__main__':
    main()
