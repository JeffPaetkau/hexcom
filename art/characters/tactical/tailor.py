"""Hangs a garment on the man as he stands with his rifle half way to the ready, and lets it fall into its folds.  Blender:

  bash blend.sh tailor.py -- jacket [ready.txt] [frames]     cut_<garment>.npz -> <cache>/hung_<garment>.npz: v in that pose

He moves from the rest pose to that one while the cloth is on him. ready.txt is a row a bone out of the game (axes and origin); half way
there the elbow has its folds and neither a hanging nor a raised arm is far off. hang.py carries them back to the rest pose.
"""
import os
import sys
import time

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import apart  # noqa: E402,F401
import rig as R  # noqa: E402

a = sys.argv[sys.argv.index("--") + 1:]; name = a[0]; pose = a[1] if len(a) > 1 else "ready.txt"; MOVE, STAY = 40, int(a[2]) if len(a) > 2 else 32; STEPS = 8


def posed(v, w, t): return R.posed(v, w, *R.pose(pose, t))


def thing(name, d):
    me = bpy.data.meshes.new(name); me.from_pydata(d["v"].tolist(), [], d["tri"].tolist()); ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob); ob.shape_key_add(name="Basis")
    for i in range(1, STEPS + 1):
        k = ob.shape_key_add(name=f"p{i}"); k.data.foreach_set("co", posed(d["v"], d["w"], i / STEPS).ravel())
        for j in (i - 1, i, i + 1):
            if j <= STEPS: k.value = float(i == j); k.keyframe_insert("value", frame=1 + MOVE * j / STEPS)
    for c in curves(me.shape_keys):
        for p in c.keyframe_points: p.interpolation = "LINEAR"
    return ob


def curves(keys):
    act = keys.animation_data.action
    try: return list(act.fcurves)
    except AttributeError: return [c for l in act.layers for s in l.strips for b in s.channelbags for c in b.fcurves]


bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.gravity = (0, -9.81, 0); sc.frame_start, sc.frame_end = 1, 1 + MOVE + STAY
body = thing("body", np.load(f"{R.CACHE}/cut_body.npz")); c = body.modifiers.new("c", "COLLISION"); body.collision.thickness_outer, body.collision.thickness_inner, body.collision.cloth_friction, body.collision.damping = .003, .02, 12, .3
d = np.load(f"{R.CACHE}/cut_{name}.npz"); ob = thing("cloth", d); k = ob.shape_key_add(name="cut"); k.data.foreach_set("co", d["rest"].astype(np.float64).ravel()); k.value = 0
g = ob.vertex_groups.new(name="pin")
for x in np.unique(np.round(d["pin"], 2)):
    if x > 0: g.add(np.flatnonzero(np.round(d["pin"], 2) == x).tolist(), float(x), "REPLACE")
m = ob.modifiers.new("cloth", "CLOTH"); s = m.settings; s.quality = 8; s.mass = .25; s.air_damping = 1.5; s.bending_model = "ANGULAR"
s.tension_stiffness = s.compression_stiffness = 60; s.shear_stiffness = 25; s.bending_stiffness = .8 if name != "tee" else .30; s.tension_damping = s.compression_damping = 12; s.shear_damping = 8; s.bending_damping = .6
s.vertex_group_mass = "pin"; s.pin_stiffness = 6; s.rest_shape_key = k
z = m.collision_settings; z.use_collision = True; z.distance_min = .003; z.collision_quality = 3; z.use_self_collision = True; z.self_distance_min = .003; z.self_friction = 6
m.point_cache.frame_start, m.point_cache.frame_end = sc.frame_start, sc.frame_end; t0 = time.time()
for f in range(1, sc.frame_end + 1):
    sc.frame_set(f)
    if f % 8 == 0 or f == sc.frame_end:
        e = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()); v = np.zeros(len(d["v"]) * 3); e.data.vertices.foreach_get("co", v); v = v.reshape(-1, 3); was = posed(d["v"], d["w"], min(1, (f - 1) / MOVE)) if f > MOVE else v
        print(f"[tailor] {name} frame {f} {time.time() - t0:.0f} s, moved {1000 * np.median(np.linalg.norm(v - was, axis=1)):.1f} mm, at most {1000 * np.linalg.norm(v - was, axis=1).max():.0f}", flush=True)
np.savez(f"{R.CACHE}/hung_{name}.npz", v=v.astype(np.float32), pose=pose, half=R.HALF); print("[tailor] done", name)
