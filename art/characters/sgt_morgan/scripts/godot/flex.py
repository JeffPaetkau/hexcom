"""Does the game mesh survive movement? Poses it on top of the hero pose and measures and photographs it.

  blender -b --python scripts/godot/flex.py -- [--glb cache/godot/game/morgan.glb] [--out renders/godot/flex] [--poses all|name,name] [--no-pictures]

For each pose: edges that stretch or shrink most (against the hero pose), per mesh, and Workbench pictures front, side and back with one
colour per part, so a layer coming through another is seen at once. Poses are what a standing man does, and a bit past it.
"""
import math, os, sys, time
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector
HERE = os.path.dirname(os.path.abspath(__file__)); PROJECT = os.path.dirname(os.path.dirname(HERE))
a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
opt = lambda k, d: a[a.index(k) + 1] if k in a else d
glb, out = opt("--glb", os.path.join(PROJECT, "cache/godot/game/morgan.glb")), os.path.join(PROJECT, opt("--out", "renders/godot/flex"))
os.makedirs(out, exist_ok=True)
# bone: (axis in the rig's space, degrees). X = his left, -Y = forward, Z = up. +X turns the top of a bone forward... read the pictures.
S = lambda **k: k
POSES = {
    "hero": {},
    "breathe": {"spine03": ("X", -2), "spine02": ("X", -3), "clavicle.L": ("Y", -4), "clavicle.R": ("Y", 4), "neck01": ("X", 3)},
    "lean_l": {"root": ("Y", 3), "spine05": ("Y", 4), "spine03": ("Y", -5), "upperleg01.L": ("Y", -3), "upperleg01.R": ("Y", -3)},
    "twist_l": {"spine04": ("Z", 6), "spine03": ("Z", 7), "spine02": ("Z", 7), "neck01": ("Z", 8)},
    "head_l": {"neck01": ("Z", 12), "neck02": ("Z", 12), "neck03": ("Z", 10), "head": ("Z", 16)},
    "head_r": {"neck01": ("Z", -12), "neck02": ("Z", -12), "neck03": ("Z", -10), "head": ("Z", -16)},
    "head_down": {"neck01": ("X", 8), "neck02": ("X", 8), "head": ("X", 14)},
    "knees": {"upperleg01.L": ("X", -25), "lowerleg01.L": ("X", 45), "foot.L": ("X", -20), "upperleg01.R": ("X", -12), "lowerleg01.R": ("X", 24), "foot.R": ("X", -12)},
    "arms": {"upperarm01.L": ("X", -25), "lowerarm01.L": ("X", -20), "upperarm01.R": ("X", -18), "lowerarm01.R": ("X", 18), "clavicle.L": ("Y", -8), "clavicle.R": ("Y", 8)},
}
COL = {"Trousers": (.20, .26, .16), "Shirt": (.55, .20, .20), "Boots": (.10, .10, .12), "Gloves": (.85, .55, .10), "Carrier": (.55, .47, .30), "Armour": (.35, .55, .75), "Belt": (.55, .25, .65),
       "Head": (.85, .62, .50), "Hair": (.25, .14, .08)}
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
meshes = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("Morgan.")]
rig.animation_data.action = None if rig.animation_data else None
for t in list(rig.animation_data.nla_tracks):
    rig.animation_data.nla_tracks.remove(t)
hero = next(x for x in bpy.data.actions if x.name.startswith("Hero"))
rig.animation_data.action = hero
if hasattr(rig.animation_data, "action_slot") and hero.slots:
    rig.animation_data.action_slot = hero.slots[0]
sc = bpy.context.scene; sc.frame_set(0); bpy.context.view_layer.update()
base = {pb.name: pb.matrix_basis.copy() for pb in rig.pose.bones}
rig.animation_data.action = None
depth = lambda pb: 0 if pb.parent is None else 1 + depth(pb.parent)


def pose(p):
    for pb in rig.pose.bones:
        pb.matrix_basis = base[pb.name]
    bpy.context.view_layer.update()
    for n in sorted(p, key=lambda n: depth(rig.pose.bones[n])):
        ax, deg = p[n]; pb = rig.pose.bones[n]
        M = pb.matrix.copy(); R = Matrix.Rotation(math.radians(deg), 4, ax)
        pb.matrix = Matrix.Translation(M.translation) @ R @ Matrix.Translation(-M.translation) @ M
        bpy.context.view_layer.update()


def shape():
    dg = bpy.context.evaluated_depsgraph_get(); r = {}
    for o in meshes:
        e = o.evaluated_get(dg); me = e.to_mesh(); co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); r[o.name] = co.reshape(-1, 3); e.to_mesh_clear()
    return r


edges = {}
for o in meshes:
    e = np.empty(len(o.data.edges) * 2, np.int32); o.data.edges.foreach_get("vertices", e); edges[o.name] = e.reshape(-1, 2)
sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading
sh.light = "STUDIO"; sh.color_type = "OBJECT"; sh.show_cavity = True; sh.show_shadows = False
sc.render.resolution_x, sc.render.resolution_y = 620, 1000; sc.render.film_transparent = False
sc.world = bpy.data.worlds.new("w"); sc.world.color = (.35, .35, .35)
for o in meshes:
    o.color = (*COL.get(o.name.split(".")[1].split("_")[0], (.6, .6, .6)), 1)
cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 85
wanted = POSES if opt("--poses", "all") == "all" else {k: POSES[k] for k in ["hero"] + opt("--poses", "").split(",")}
ref = None
for name, p in wanted.items():
    pose(p); s = shape()
    if ref is None:
        ref = s
    else:
        row = []
        for n, E in edges.items():
            d0 = np.linalg.norm(ref[n][E[:, 0]] - ref[n][E[:, 1]], axis=1); d1 = np.linalg.norm(s[n][E[:, 0]] - s[n][E[:, 1]], axis=1)
            k = d0 > .002; r = (d1[k] / d0[k]); worst = np.flatnonzero(k)[np.argmax(r)]
            row.append(f"{n[7:]} {np.percentile(r, 99):.2f}/{r.max():.2f} at {np.round(s[n][E[worst, 0]], 2).tolist()}")
        print("[flex]", name, "stretch p99/max:", "; ".join(row), flush=True)
    if "--no-pictures" in a:
        continue
    for v, az in (("front", 0), ("left", 75), ("back", 180), ("right", -75)):
        r = math.radians(az); c = Vector((-.02, .05, .95)); eye = c + Vector((math.sin(r), -math.cos(r), .06)) * 5.2
        cam.location = eye; cam.rotation_euler = (c - eye).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(out, f"{name}_{v}.png"); bpy.ops.render.render(write_still=True)
sys.stdout.flush(); os._exit(0)
