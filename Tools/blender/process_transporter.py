"""Bereitet das Sketchfab-Transportermodell für Unity auf.
Aufruf: blender -b --disable-autoexec <VW_Bus24.blend> --python Tools/blender/process_transporter.py -- <ziel.fbx>
- löscht alles außer dem Fahrzeug, entfernt Marken-Logos
- trennt die Räder ab (4 Objekte, Drehpunkt in Radmitte)
- richtet das Fahrzeug aus: Front zeigt nach -Y (Blender), Boden auf z=0, Mitte auf x=y=0
"""
import sys
import bpy
import bmesh
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
LOGO_MATS = {"Autozeichen", "Autozeichen_Ramen", "Mercedes_Logo"}
WHEEL_MATS = {"Rad_Gummi", "Wheel_Felge"}

body = bpy.data.objects["Cube.038"]
for o in list(bpy.data.objects):
    if o != body:
        bpy.data.objects.remove(o, do_unlink=True)
body.name = "Body"
bpy.context.view_layer.objects.active = body
body.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

def mat_indices(names):
    return {i for i, s in enumerate(body.material_slots) if s.material and s.material.name in names}

def face_center(names):
    idx = mat_indices(names)
    pts = [body.data.polygons[p].center for p in range(len(body.data.polygons)) if body.data.polygons[p].material_index in idx]
    return sum(pts, Vector()) / len(pts) if pts else None

# Front bestimmen: Lenkrad liegt vorne
steer = face_center({"Lenkrad", "Lenkrad_2"})
print("STEER", steer)

# Logos löschen, Radflächen auswählen
bm = bmesh.new()
bm.from_mesh(body.data)
logo, wheel = mat_indices(LOGO_MATS), mat_indices(WHEEL_MATS)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in logo], context="FACES")
for f in bm.faces:
    f.select = f.material_index in wheel
bm.to_mesh(body.data)
bm.free()

bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_mode(type="FACE")
bpy.ops.mesh.separate(type="SELECTED")
bpy.ops.object.mode_set(mode="OBJECT")
wheels_obj = [o for o in bpy.context.selected_objects if o != body][0]

# Radteile nach Quadrant gruppieren
bpy.ops.object.select_all(action="DESELECT")
wheels_obj.select_set(True)
bpy.context.view_layer.objects.active = wheels_obj
bpy.ops.mesh.separate(type="LOOSE")
parts = list(bpy.context.selected_objects)
groups = {}
for p in parts:
    c = sum((p.matrix_world @ Vector(v) for v in p.bound_box), Vector()) / 8
    groups.setdefault((c.x > 0, c.y > 0), []).append(p)
print("WHEEL GROUPS", {k: len(v) for k, v in groups.items()})

front_is_pos_y = steer.y > 0
wheels = []
for (xpos, ypos), objs in groups.items():
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    w = bpy.context.view_layer.objects.active
    front = ypos == front_is_pos_y
    # Front -Y: +X ist links. Front +Y: +X ist rechts.
    w.name = "Wheel_" + ("F" if front else "R") + ("R" if xpos == front_is_pos_y else "L")
    bpy.ops.object.origin_set(type="ORIGIN_GEOMETRY", center="BOUNDS")
    wheels.append(w)

# Gesamtausrichtung: Front nach -Y, Boden z=0, Mitte x=y=0
everything = [body] + wheels
pts = [o.matrix_world @ Vector(c) for o in everything for c in o.bound_box]
mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
shift = Vector((-(mn.x + mx.x) / 2, -(mn.y + mx.y) / 2, -mn.z))
root = bpy.data.objects.new("Transporter", None)
bpy.context.scene.collection.objects.link(root)
for o in everything:
    o.location += shift
    o.parent = root
if front_is_pos_y:
    root.rotation_euler.z = 3.14159265
bpy.context.view_layer.update()
bpy.ops.object.select_all(action="DESELECT")
for o in everything:
    o.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)  # nur Kinder-Rotation, Wurzel bleibt

for w in wheels:
    c = w.matrix_world.translation
    d = [max(w.matrix_world @ Vector(v) for v in w.bound_box)[i] for i in range(3)]
    print(f"WHEEL {w.name} center=({c.x:.3f},{c.y:.3f},{c.z:.3f})")
print("SIZE", tuple(round(v, 3) for v in (mx - mn)))
print("MATS", sorted({s.material.name for o in everything for s in o.material_slots if s.material}))

bpy.ops.export_scene.fbx(filepath=out, use_selection=False, object_types={"EMPTY", "MESH"},
                         apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                         axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                         use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False,
                         path_mode="STRIP")
print("EXPORTED", out)
