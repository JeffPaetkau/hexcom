"""Fewer triangles and one UV sheet a faction. Blender.

  blender -b --python lowpoly.py -- [squad enemy]     -> cache/tactical/low_<faction>.npz: v, tri, uv (per corner), piece (per triangle), island, names
"""
import os
import sys

import bmesh
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E402

BODY = {"squad": 9000, "enemy": 5600}   # the weapons have none
SIZE = {"squad": .82, "enemy": 1.0, "weapons": 1.0}     # the gear's share of the sheet's resolution against the body's


def mesh(name, v, t):
    me = bpy.data.meshes.new(name); me.from_pydata([], [], []); me.vertices.add(len(v)); me.vertices.foreach_set("co", v.astype(np.float32).ravel())
    me.loops.add(len(t) * 3); me.loops.foreach_set("vertex_index", t.astype(np.int32).ravel()); me.polygons.add(len(t))
    me.polygons.foreach_set("loop_start", np.arange(0, len(t) * 3, 3, dtype=np.int32)); me.update(calc_edges=True); me.validate()
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob); return ob


def reduce(ob, tris, keep=None):
    m = ob.modifiers.new("d", "DECIMATE"); m.ratio = min(1, tris / len(ob.data.polygons)); m.use_collapse_triangulate = True
    if keep is not None:
        g = ob.vertex_groups.new(name="k")
        for w in np.unique(keep): g.add(np.flatnonzero(keep == w).tolist(), float(w), "REPLACE")
        m.vertex_group = "k"; m.vertex_group_factor = 1.0; m.invert_vertex_group = False
    bpy.context.view_layer.objects.active = ob; bpy.ops.object.modifier_apply(modifier="d"); ob.vertex_groups.clear()


args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["squad", "enemy", "weapons"]
for faction in args:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    g = np.load(f"{R.CACHE}/gear_{faction}.npz"); names = ["body"] + sorted({n[:-2] for n in g.files if n.endswith(".v")}); obs = []
    if faction in BODY:
        s = np.load(f"{R.CACHE}/shell_{faction}.npz"); s = {k: s[k] for k in s.files}; ob = mesh("body", s["v"], s["tri"]); W = s["w"]
        # face and hands keep more than their share: the weight is how gladly a vertex goes
        fine = W[:, [R.B["Head"], R.B["HandL"], R.B["HandR"], R.B["FingersL"], R.B["FingersR"]]].sum(1) > .5
        reduce(ob, 60000); print("[low] first pass", len(ob.data.polygons), flush=True)
        from mathutils.kdtree import KDTree
        k = KDTree(len(W) // 8 + 1); [k.insert(s["v"][i], i) for i in range(0, len(W), 8)]; k.balance()
        keep = np.array([.35 if fine[k.find(v.co)[1]] else 1. for v in ob.data.vertices]); reduce(ob, BODY[faction], keep); obs.append(ob)
    for n in names[1:]:
        o = mesh(n, g[n + ".v"], g[n + ".t"]); want = int(g[n + ".n"]); reduce(o, max(want * 6, 4000)) if len(o.data.polygons) > want * 9 else None; reduce(o, want); obs.append(o)
    for i, o in enumerate(obs, start=0 if faction in BODY else 1):
        a = o.data.attributes.new("piece", "INT", "FACE"); a.data.foreach_set("value", np.full(len(o.data.polygons), i, np.int32)); o.select_set(True)
        print("[low]", faction, names[i], len(o.data.polygons), flush=True)
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.join(); me = obs[0].data
    me.uv_layers.new(name="uv"); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=np.radians(62), island_margin=0, area_weight=.3, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT"); n = len(me.polygons); piece = np.empty(n, np.int32); me.attributes["piece"].data.foreach_get("value", piece)
    uv = np.empty(n * 6, np.float32); me.uv_layers["uv"].data.foreach_get("uv", uv); uv = uv.reshape(n, 3, 2); uv[piece > 0] *= SIZE[faction]; me.uv_layers["uv"].data.foreach_set("uv", uv.ravel())
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.uv.pack_islands(margin=.0016, margin_method="FRACTION", rotate=True, shape_method="AABB")
    bpy.ops.object.mode_set(mode="OBJECT"); me.uv_layers["uv"].data.foreach_get("uv", ravel := np.empty(n * 6, np.float32)); uv = ravel.reshape(n, 3, 2)
    v = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", v); t = np.empty(n * 3, np.int32); me.loops.foreach_get("vertex_index", t)
    a = uv[:, 1] - uv[:, 0]; b = uv[:, 2] - uv[:, 0]; print("[low]", faction, "sheet used", round(float(np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum() / 2), 3), "lo", uv.min(), "hi", uv.max(), flush=True)
    np.savez(f"{R.CACHE}/low_{faction}.npz", v=v.reshape(-1, 3), tri=t.reshape(-1, 3), uv=uv, piece=piece, names=np.array(names))
