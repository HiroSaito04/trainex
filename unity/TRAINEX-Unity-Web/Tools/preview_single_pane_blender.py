"""TRAINEX 1-PIECE FRONT WINDSCREEN — Blender 5.1.x non-destructive preview.

1. Open your original TRAiNEX_Cabin_Final_Design.blend in Blender.
2. Scripting > Text Editor > Open this file > Run Script.
3. A NEW *_SinglePanePreview.blend is saved and opened. Original untouched.
4. Inspect from User_Default_POV, especially A/B front windows.

To export the same opening to Unity, replace the Unity exporter with the
included export_current_blend.py and run Refresh-TRAINEX-Unity.ps1.
"""
import bpy
import os
from pathlib import Path

# ----- BEGIN TRAINEX NON-DESTRUCTIVE SINGLE-PANE WINDSHIELD FIX -----
# The original Boolean cutters and window meshes are never modified. Only a
# temporary Difference is appended to the evaluated cab shells for export.
# The helper has no external imports so headless Blender export is self-contained.
SINGLE_PANE_CENTER_WIDTH_METERS = 0.24
SINGLE_PANE_FRAME_EDGE_MARGIN_METERS = 0.012
SINGLE_PANE_FRONT_DEPTH_METERS = 1.70


def _single_pane_bounds(glazing, side):
    from mathutils import Vector
    if glazing.type != 'MESH' or len(glazing.data.vertices) < 10:
        raise RuntimeError(f'{glazing.name}: expected a mesh windshield')
    points = [glazing.matrix_world @ v.co for v in glazing.data.vertices]
    # TRAINEX A faces +Blender X, B faces -Blender X. Select only frontal
    # glass vertices; exclude the side windows joined to the same mesh.
    front_x = max(p.x for p in points) if side == 'A' else min(p.x for p in points)
    near_front = ([p for p in points if front_x - p.x < 0.72] if side == 'A'
                  else [p for p in points if p.x - front_x < 0.72])
    if len(near_front) < 24:
        raise RuntimeError(f'{glazing.name}: frontal glazing vertices not detected safely')
    width_y = max(p.y for p in near_front) - min(p.y for p in near_front)
    height_z = max(p.z for p in near_front) - min(p.z for p in near_front)
    if not (1.2 < width_y < 5.0 and 0.65 < height_z < 2.2):
        raise RuntimeError(f'{glazing.name}: unexpected frontal glazing dimensions '
                           f'({width_y:.3f} wide x {height_z:.3f} tall); no cut made')
    center_y = (min(p.y for p in near_front) + max(p.y for p in near_front)) * 0.5
    bottom_z = min(p.z for p in near_front) + SINGLE_PANE_FRAME_EDGE_MARGIN_METERS
    top_z = max(p.z for p in near_front) - SINGLE_PANE_FRAME_EDGE_MARGIN_METERS
    # Center the cutter on the cab's exterior face, then extend inward far
    # enough through the solid front panel without reaching the cockpit desk.
    outside_depth = 0.48
    inside_depth = SINGLE_PANE_FRONT_DEPTH_METERS - outside_depth
    x0, x1 = ((front_x - inside_depth, front_x + outside_depth) if side == 'A'
              else (front_x - outside_depth, front_x + inside_depth))
    return x0, x1, center_y, bottom_z, top_z


def _single_pane_box_mesh(name, x0, x1, y0, y1, z0, z1):
    vertices = [(x0,y0,z0), (x1,y0,z0), (x1,y1,z0), (x0,y1,z0),
                (x0,y0,z1), (x1,y0,z1), (x1,y1,z1), (x0,y1,z1)]
    # Outward normals; the Exact solver uses this watertight solid to remove
    # *only* the center post through the glazing's vertical opening.
    faces = [(0,3,2,1),(4,5,6,7),(0,1,5,4),
             (1,2,6,5),(2,3,7,6),(3,0,4,7)]
    mesh = bpy.data.meshes.new(name + '_Mesh')
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    return mesh


def apply_trainex_single_pane():
    """Add reversible center-mullion cuts to A and B; no source file saves."""
    results = []
    for side in ('A','B'):
        shell = bpy.data.objects.get('Cab_Shell_' + side)
        glass = bpy.data.objects.get('Cab_' + side + '_Glazing')
        if shell is None or shell.type != 'MESH' or glass is None:
            raise RuntimeError('Missing Cab_Shell_' + side + ' or Cab_' + side +
                               '_Glazing; refusing to change the source model')
        name = 'CUT_TRAINEX_SINGLE_PANE_CENTER_' + side
        mod_name = 'TRAINEX_SinglePane_CenterPost_Only_' + side
        if shell.modifiers.get(mod_name) is not None:
            print('TRAINEX: single-pane modifier already present:',shell.name)
            results.append(shell.name + ': already present')
            continue
        if bpy.data.objects.get(name) is not None:
            raise RuntimeError('Existing '+name+' without expected Boolean modifier; '
                               'inspect it manually to avoid unintended geometry edits')
        x0, x1, center_y, z0, z1 = _single_pane_bounds(glass,side)
        width = SINGLE_PANE_CENTER_WIDTH_METERS
        mesh = _single_pane_box_mesh(name,x0,x1,center_y-width/2,
                                     center_y+width/2,z0,z1)
        cutter = bpy.data.objects.new(name,mesh)
        bpy.context.scene.collection.objects.link(cutter)
        cutter.display_type = 'WIRE'
        cutter.hide_render = True
        cutter['TRAINEX_PURPOSE'] = 'Non-destructive single windshield center opening'
        cutter['TRAINEX_WIDTH_METERS'] = width
        mod = shell.modifiers.new(mod_name,'BOOLEAN')
        mod.operation = 'DIFFERENCE'
        mod.solver = 'EXACT'
        mod.object = cutter
        # Keep authored Cavity and Cuts Boolean operations intact; place new
        # difference BEFORE the existing SkinNormals modifier.
        normal_idx = next((i for i, m in enumerate(shell.modifiers)
                           if m.name.startswith('SkinNormals')),None)
        if normal_idx is not None:
            shell.modifiers.move(len(shell.modifiers)-1,normal_idx)
        # Don't delete a cutter or touch any glazing material/mesh.
        try:
            cutter.hide_set(True)
        except RuntimeError:
            pass
        results.append(f'{shell.name}: opening center band Y={center_y:.3f}, '
                       f'Z=[{z0:.3f},{z1:.3f}], cut width={width:.3f}m')
        print('TRAINEX SINGLE PANE:',results[-1])
    bpy.context.view_layer.update()
    print('TRAINEX: Original Boolean Cavity/Cuts still present; glass meshes untouched.')
    return results
# ----- END TRAINEX SINGLE-PANE FIX -----


def main():
    original = bpy.data.filepath
    if not original or not Path(original).is_file():
        raise RuntimeError('Please open and save the original TRAINEX .blend first.')
    if Path(original).stem.endswith('_SinglePanePreview'):
        print('TRAINEX: already viewing the preview; no duplicate copy created.')
        return
    changes = apply_trainex_single_pane()
    base = Path(original)
    destination = base.with_name(base.stem + '_SinglePanePreview.blend')
    i=2
    while destination.exists():
        destination=base.with_name(base.stem + f'_SinglePanePreview_v{i:02d}.blend')
        i+=1
    bpy.ops.wm.save_as_mainfile(filepath=str(destination),check_existing=True)
    print('TRAINEX SINGLE WINDOW PREVIEW:',str(destination))
    print('TRAINEX ORIGINAL MODEL FILE WAS NOT OVERWRITTEN:',original)
    print('Changes:',changes)


if __name__=='__main__':
    main()
