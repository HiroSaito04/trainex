"""TRAINEX: read User_Default_POV from the OPEN .blend; don't render, edit or save it.

Blender command:
    blender --background source.blend --python sync_camera_pose.py -- output.json

glTF from Blender uses (x,z,-y), and modern Unity glTFast 6.x flips the X
axis when importing (NOT the Z axis). So Blender (x,y,z) -> Unity (-x,z,-y).
This is camera metadata only, not geometry export.
"""
import bpy
import json
import math
import os
import sys
from mathutils import Vector


def unity_vector(v):
    return [-float(v.x), float(v.z), -float(v.y)]


def main():
    if '--' not in sys.argv or len(sys.argv[sys.argv.index('--')+1:]) != 1:
        raise RuntimeError('Expected: -- OUTPUT_CAMERA_JSON')
    destination = os.path.abspath(sys.argv[sys.argv.index('--')+1])
    source = os.path.abspath(bpy.data.filepath)
    if not os.path.isfile(source):
        raise RuntimeError('No saved .blend was opened')
    obj = bpy.data.objects.get('User_Default_POV')
    if obj is None or obj.type != 'CAMERA':
        raise RuntimeError('Cannot find camera named User_Default_POV in ' + source)
    scene = bpy.context.scene
    # Inspect the stored scene frame, not an arbitrary animation frame.
    bpy.context.view_layer.update()
    matrix = obj.matrix_world.copy()
    forward = matrix.to_quaternion() @ Vector((0.0, 0.0, -1.0))
    up = matrix.to_quaternion() @ Vector((0.0, 1.0, 0.0))
    camera = obj.data
    aspect = (scene.render.resolution_x * scene.render.pixel_aspect_x) / max(
        1.0, scene.render.resolution_y * scene.render.pixel_aspect_y)
    sensor_h = (float(camera.sensor_height) if camera.sensor_fit == 'VERTICAL'
                else float(camera.sensor_width) / max(0.01, aspect))
    field_of_view = math.degrees(2.0 * math.atan(sensor_h / (2.0 * max(0.001, camera.lens))))
    payload = {
        'sourceFile': os.path.basename(source),
        'cameraName': obj.name,
        'sourceFrame': scene.frame_current,
        'positionBlender': [float(v) for v in matrix.translation],
        'positionUnity': unity_vector(matrix.translation),
        'forwardUnity': unity_vector(forward),
        'upUnity': unity_vector(up),
        'lensMillimeters': float(camera.lens),
        'verticalFieldOfView': field_of_view,
    }
    os.makedirs(os.path.dirname(destination), exist_ok=True)
    if os.path.normcase(os.path.realpath(source)) == os.path.normcase(os.path.realpath(destination)):
        raise RuntimeError('Refusing to write to the Blender source')
    # The JSON can safely be regenerated independently of re-exporting the model.
    with open(destination, 'w', encoding='utf8') as out:
        json.dump(payload, out, indent=2)
        out.write('\n')
    print('TRAINEX_CAMERA_SYNC_OK:', destination)
    print('Blender camera position:', payload['positionBlender'])
    print('Unity camera position:', payload['positionUnity'])
    print('SOURCE_BLEND_NOT_SAVED')

if __name__ == '__main__':
    main()
