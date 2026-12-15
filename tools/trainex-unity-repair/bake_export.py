"""Run in Blender background mode. Never save or overwrite the source .blend."""
import bpy, sys, pathlib, math, json, struct, traceback

args=sys.argv[sys.argv.index("--")+1:]
if len(args)!=1: raise RuntimeError("Expected output directory after --")
out=pathlib.Path(args[0]); out.mkdir(parents=True,exist_ok=True)
scene=bpy.context.scene
report={"source":bpy.data.filepath,"paint":[],"warnings":[]}
def log(msg):
    print("TRAINEX: "+msg,flush=True)
def warn(msg):
    log("WARNING: "+msg); report["warnings"].append(msg)
def save_report():
    (out/"export-report.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
def activate(obj):
    if bpy.context.object and bpy.context.object.mode!="OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    obj.hide_set(False); obj.hide_viewport=False
    obj.select_set(True); bpy.context.view_layer.objects.active=obj

def surface(mat):
    tree=mat.node_tree
    outputs=[n for n in tree.nodes if n.type=="OUTPUT_MATERIAL" and n.is_active_output]
    if len(outputs)!=1: raise RuntimeError("Cannot identify output on "+mat.name)
    dest=outputs[0].inputs["Surface"]
    if not dest.is_linked or dest.links[0].from_node.type!="BSDF_PRINCIPLED":
        raise RuntimeError("Expected direct Principled surface on "+mat.name)
    return tree,dest,dest.links[0].from_node

def bake_channel(obj, mat, uvname, channel, res, noncolor, dummy):
    tree,dest,bsdf=surface(mat)
    inp=bsdf.inputs[channel]
    original=dest.links[0].from_socket
    img=bpy.data.images.new(obj.name+"_"+channel.replace(" ","_"),width=res,height=res,alpha=False)
    img.colorspace_settings.name="Non-Color" if noncolor else "sRGB"
    node=tree.nodes.new("ShaderNodeTexImage"); node.image=img
    uv=tree.nodes.new("ShaderNodeUVMap"); uv.uv_map=uvname
    tree.links.new(uv.outputs["UV"],node.inputs["Vector"])
    em=tree.nodes.new("ShaderNodeEmission")
    if inp.is_linked: tree.links.new(inp.links[0].from_socket,em.inputs["Color"])
    else:
        value=inp.default_value
        em.inputs["Color"].default_value=(float(value),float(value),float(value),1) if noncolor else value
    tree.links.new(em.outputs[0],dest)
    for n in tree.nodes: n.select=False
    node.select=True; tree.nodes.active=node
    dummy.node_tree.nodes.active.image=img
    try:
        result=bpy.ops.object.bake(type="EMIT",margin=16,use_clear=True,
                                  use_selected_to_active=False,uv_layer=uvname)
        if "FINISHED" not in result: raise RuntimeError("Bake failed: "+obj.name+" "+channel)
    finally:
        tree.links.new(original,dest); tree.nodes.remove(em)
    # PNG stores sRGB for base color; roughness stays linear Non-Color.
    img.filepath_raw=str(out/(img.name+".png")); img.file_format="PNG"
    img.save(); img.pack()
    tree.links.new(node.outputs["Color"],inp)
    return img

def prepare_shells():
    # Preserve the actual source cutter relationships and transfer their
    # material slots into the evaluated Boolean result, not visible cutter meshes.
    for obj in list(scene.objects):
        if obj.type!="MESH" or obj.name not in {"Cab_Shell_A","Cab_Shell_B"}: continue
        def configure_existing():
            for mod in obj.modifiers:
                if mod.type=="BOOLEAN":
                    mod.show_viewport=True
                    if hasattr(mod,"material_mode"): mod.material_mode="TRANSFER"
                    if hasattr(mod,"solver"): mod.solver="EXACT"
        def face_materials():
            bpy.context.view_layer.update()
            ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
            return {ev.data.materials[p.material_index].name for p in ev.data.polygons
                    if p.material_index<len(ev.data.materials) and ev.data.materials[p.material_index]}
        configure_existing()
        names=face_materials()
        # If a prior export-only conversion removed the Boolean stack and the
        # result does not have the cavity materials, use the original named
        # cutters again. Do not add duplicate modifiers or change a good shell.
        if not any(n.startswith("Cab_Interior_Wall") for n in names) or not any(n.startswith("Interior_Dark") for n in names):
            expected=(("Cavity","CUT_"+obj.name+"_Cavity"),("Cuts","CUT_"+obj.name))
            existing={m.object.name for m in obj.modifiers if m.type=="BOOLEAN" and m.object}
            activate(obj)
            for index,(label,name) in enumerate(expected):
                cutter=bpy.data.objects.get(name)
                if not cutter: raise RuntimeError("Missing source cutter: "+name)
                if name not in existing:
                    mod=obj.modifiers.new("TRAINEX_Export_"+label,"BOOLEAN")
                    mod.operation="DIFFERENCE"; mod.object=cutter
                    mod.solver="EXACT"; mod.material_mode="TRANSFER"
                    obj.modifiers.move(len(obj.modifiers)-1,min(index,len(obj.modifiers)-1))
                    warn("Restored missing "+label+" modifier on in-memory "+obj.name)
            configure_existing()
            names=face_materials()
        log(obj.name+" evaluated face materials: "+", ".join(sorted(names)))
        if not any(n.startswith("Cab_Interior_Wall") for n in names) or not any(n.startswith("Interior_Dark") for n in names):
            raise RuntimeError(obj.name+" evaluated geometry lacks wall/dark cavity faces. "
                "Check Cavity/Cuts Boolean stack and cutter material assignments in the native source. "
                "The original GLB must not be overwritten with this incomplete shell.")

def bake_paint():
    scene.render.engine="CYCLES"
    scene.cycles.device="CPU" # portable default; emission baking is independent of scene lights
    scene.cycles.samples=16
    scene.render.bake.target="IMAGE_TEXTURES"
    targets=[o for o in scene.objects if o.type=="MESH" and not o.name.startswith("CUT_")
             and any(s.material and s.material.name.startswith("Body_Paint") for s in o.material_slots)]
    if not targets: raise RuntimeError("No Body_Paint objects found")
    for obj in targets:
        activate(obj)
        # Only the disposable in-memory export scene is changed.
        bpy.context.view_layer.update()
        dg=bpy.context.evaluated_depsgraph_get()
        mesh=bpy.data.meshes.new_from_object(obj.evaluated_get(dg),preserve_all_data_layers=True,depsgraph=dg)
        obj.modifiers.clear(); obj.data=mesh
        original=list(mesh.materials)
        slots=[i for i,m in enumerate(original) if m and m.name.startswith("Body_Paint")]
        if len(slots)!=1: raise RuntimeError(obj.name+" needs exactly one Body_Paint slot")
        idx=slots[0]; mat=original[idx].copy(); mat.name="Body_Paint_Baked_"+obj.name
        mesh.materials[idx]=mat
        # Preserve other slots and all existing UVs; baking uses a dedicated UV layer.
        original_render_uv=next((u.name for u in mesh.uv_layers if u.active_render),None)
        uv=mesh.uv_layers.new(name="TRAINEX_PaintBake",do_init=False)
        uvname=uv.name; mesh.uv_layers.active=uv; uv.active_render=True
        bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.005)
        bpy.ops.object.mode_set(mode="OBJECT")
        # Every other material gets a temporary black emission target, so Cycles
        # cannot overwrite a shared source material's existing image nodes.
        dummy=bpy.data.materials.new("TRAINEX_TEMP_BAKE"); dummy.use_nodes=True
        dt=dummy.node_tree; dt.nodes.clear()
        de=dt.nodes.new("ShaderNodeEmission"); de.inputs["Color"].default_value=(0,0,0,1)
        do=dt.nodes.new("ShaderNodeOutputMaterial"); dt.links.new(de.outputs[0],do.inputs["Surface"])
        dn=dt.nodes.new("ShaderNodeTexImage"); dt.nodes.active=dn
        for i in range(len(original)):
            if i!=idx: mesh.materials[i]=dummy
        try:
            bake_channel(obj,mat,uvname,"Base Color",4096,False,dummy)
            bake_channel(obj,mat,uvname,"Roughness",2048,True,dummy)
        finally:
            for i,old in enumerate(original):
                if i!=idx: mesh.materials[i]=old
        if original_render_uv and original_render_uv in mesh.uv_layers:
            mesh.uv_layers[original_render_uv].active_render=True
            mesh.uv_layers.active=mesh.uv_layers[original_render_uv]
        report["paint"].append({"object":obj.name,"material":mat.name,"polygons":len(mesh.polygons)})
        log("Baked "+obj.name)

def validate_glb(path):
    with path.open("rb") as f:
        magic,version,total=struct.unpack("<4sII",f.read(12))
        size,kind=struct.unpack("<II",f.read(8)); d=json.loads(f.read(size))
    if magic!=b"glTF" or total!=path.stat().st_size: raise RuntimeError("Invalid GLB")
    byname={n.get("name"):n for n in d["nodes"]}
    for name in ("Cab_Shell_B","CUT_Cab_Shell_B_Cavity","DeskBody","TMS_PANEL_Screen_01",
                 "TMS_PANEL_Screen_02","Bogie_1","Bogie_2","Elevated_Railroad","Ground",
                 "02_Moving_Master_Handle__Tapered_Grip_Neck",
                 "02_Moving_Master_Handle__Lower_Pivot_Housing",
                 "Left_Door_Closed_Button","Right_Door_Closed_Button",
                 "Left_Door_Enable_Button","Right_Door_Enable_Button",
                 "Left_Door_Open_Button","Right_Door_Open_Button","Horn_Button",
                 "Vigilance_Button","Vigilance_Button.001"):
        if name not in byname: raise RuntimeError("Missing Unity binding: "+name)
    for name in ("Cab_Shell_A","Cab_Shell_B"):
        if name not in byname: continue
        mats=[d["materials"][q["material"]] for q in d["meshes"][byname[name]["mesh"]]["primitives"] if "material" in q]
        names=[m.get("name","") for m in mats]
        if not any(n.startswith("Cab_Interior_Wall") for n in names) or not any(n.startswith("Interior_Dark") for n in names):
            raise RuntimeError("Export lost cavity face materials on "+name)
        if not any(m.get("name","").startswith("Body_Paint_Baked_") and
                   "baseColorTexture" in m.get("pbrMetallicRoughness",{}) and
                   "metallicRoughnessTexture" in m.get("pbrMetallicRoughness",{}) for m in mats):
            raise RuntimeError("Export lost baked paint textures on "+name)
    # Collision grid was derived from this uploaded cavity's local bounds.
    # Reject incompatible dimensions before installing the newly exported model.
    cutter=byname["CUT_Cab_Shell_B_Cavity"]
    prim=d["meshes"][cutter["mesh"]]["primitives"]
    mins=[d["accessors"][q["attributes"]["POSITION"]]["min"] for q in prim]
    maxs=[d["accessors"][q["attributes"]["POSITION"]]["max"] for q in prim]
    lo=[min(a[k] for a in mins) for k in range(3)]
    hi=[max(a[k] for a in maxs) for k in range(3)]
    if max(abs(a-b) for a,b in zip(lo,[-9.088175,1.6,-1.4]))>.025 or max(abs(a-b) for a,b in zip(hi,[-6.1,3.78,1.4]))>.025:
        raise RuntimeError("Cab B cavity bounds changed; movement grid needs recalibration before installing.")
    report["glb"]={"nodes":len(d["nodes"]),"meshes":len(d["meshes"]),"materials":len(d["materials"])}
    for name in ("Body_Shell_Machine",):
        if name not in byname: continue
        mats=[d["materials"][q["material"]] for q in d["meshes"][byname[name]["mesh"]]["primitives"] if "material" in q]
        if not any(m.get("name","").startswith("Body_Paint_Baked_") and "baseColorTexture" in m.get("pbrMetallicRoughness",{}) for m in mats):
            raise RuntimeError("Export lost paint on "+name)

def sky():
    # World-only panorama. No source scene objects visible, no view transform
    # baked into the linear EXR. Unity applies its own color management.
    if not scene.world: raise RuntimeError("No Blender world")
    for o in scene.objects: o.hide_render=True
    data=bpy.data.cameras.new("TRAINEX_Panorama")
    cam=bpy.data.objects.new("TRAINEX_Panorama",data); scene.collection.objects.link(cam)
    data.type="PANO"; data.panorama_type="EQUIRECTANGULAR"
    cam.rotation_euler=(math.pi/2,0,0); scene.camera=cam
    scene.render.resolution_x=2048; scene.render.resolution_y=1024
    scene.render.resolution_percentage=100; scene.render.film_transparent=False
    scene.render.use_compositing=False; scene.render.use_sequencer=False
    scene.render.image_settings.file_format="OPEN_EXR"
    scene.render.image_settings.color_mode="RGB"; scene.render.image_settings.color_depth="16"
    scene.view_settings.exposure=0; scene.view_settings.gamma=1
    scene.render.filepath=str(out/"TRAINEX_BlenderWorld.exr")
    scene.cycles.samples=32
    bpy.ops.render.render(write_still=True)
    if not (out/"TRAINEX_BlenderWorld.exr").exists(): raise RuntimeError("EXR missing")
    report["sky"]="TRAINEX_BlenderWorld.exr"

try:
    prepare_shells()
    bake_paint()
    tmp=out/"TRAINEX_Cabin_candidate.glb"
    result=bpy.ops.export_scene.gltf(filepath=str(tmp),export_format="GLB",
        export_apply=True,export_texcoords=True,export_normals=True,
        export_tangents=True,export_materials="EXPORT",export_cameras=False,
        export_lights=False,export_extras=True,use_selection=False,use_visible=False,
        use_renderable=False,export_yup=True,export_draco_mesh_compression_enable=False,
        export_animations=False)
    if "FINISHED" not in result: raise RuntimeError("glTF export failed")
    validate_glb(tmp)
    tmp.replace(out/"TRAINEX_Cabin.glb")
    try: sky()
    except Exception as e: warn("Sky export failed; GLB is still valid: "+str(e))
    report["status"]="validated"; save_report()
    log("Validated GLB staged at "+str(out/"TRAINEX_Cabin.glb"))
except Exception as e:
    report["status"]="failed"; report["error"]=str(e); save_report()
    traceback.print_exc(); raise
