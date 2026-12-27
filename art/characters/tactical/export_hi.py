"""Morgan's exported parts as plain arrays: rest pose with his fingers closed round a grip. Blender, about 40 s.

  bash blend.sh export_hi.py          -> cache/tactical/hi_<part>.npz: v, n, uv, tri (corner indices into all three), w (23 bones)
"""
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import apart  # noqa: E402,F401
import rig as R  # noqa: E402

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=R.MORGAN + "/morgan.glb")
arm = bpy.data.objects["Morgan.Rig"]
act = bpy.data.actions["Hero"]
arm.animation_data_create(); arm.animation_data.action = act
if hasattr(arm.animation_data, "action_slot") and len(act.slots): arm.animation_data.action_slot = act.slots[0]
bpy.context.scene.frame_set(1); bpy.context.view_layer.update()
curl = {b.name: b.matrix_basis.copy() for b in arm.pose.bones if b.name.startswith(("finger", "metacarpal"))}
arm.animation_data_clear()
for b in arm.pose.bones:
    b.matrix_basis.identity()
for n, m in curl.items():
    # Both hands hold as the right one does; the left's own hold is open and flat.
    arm.pose.bones[n].matrix_basis = m
bpy.context.view_layer.update()
deps = bpy.context.evaluated_depsgraph_get()
for ob in list(bpy.data.objects):
    if ob.type != "MESH" or not ob.name.startswith("Morgan.") or ob.name == "Morgan.Shade": continue
    ev = ob.evaluated_get(deps); me = ev.to_mesh(); me.calc_loop_triangles()
    nl, nv, nt = len(me.loops), len(me.vertices), len(me.loop_triangles)
    co = np.empty(nv * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    vi = np.empty(nl, np.int32); me.loops.foreach_get("vertex_index", vi)
    uv = np.empty(nl * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
    no = np.empty(nl * 3, np.float32); me.corner_normals.foreach_get("vector", no); no = no.reshape(-1, 3)
    tri = np.empty(nt * 3, np.int32); me.loop_triangles.foreach_get("loops", tri); tri = tri.reshape(-1, 3)
    mat = np.empty(nt, np.int32); me.loop_triangles.foreach_get("material_index", mat)
    W = np.zeros((nv, 23), np.float32); to = [R.bone_of(g.name) for g in ob.vertex_groups]
    for v in ob.data.vertices:
        for g in v.groups: W[v.index, to[g.group]] += g.weight
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    # one vertex per corner, welded
    key = np.concatenate([co[vi], uv * 1, no], 1).round(5); _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    out = os.path.join(R.HI, "hi_" + ob.name.split(".")[1].lower() + ".npz")
    np.savez(out, v=R.to_game(co[vi][first]), n=R.turn_to_game(no[first]), uv=uv[first], tri=inv.reshape(-1)[tri], mat=mat, w=W[vi][first],
             mats=np.array([m.name for m in ob.data.materials]))
    print("[hi]", ob.name, len(first), nt, "lo", R.to_game(co).min(0).round(3), "hi", R.to_game(co).max(0).round(3))
