"""engine_rest.py as it is, but the scarf stands round the neck when it is worked out what the skin sees (the neck only: the face keeps round 3's light)."""
import os, sys, runpy
import numpy as np
P = r"E:\hexcom\art\characters\sgt_morgan"
sys.path.insert(0, os.path.join(P, "scripts", "parts", "scanhead_c"))
import bpy
from mathutils import Vector
import mathutils.bvhtree as BT
with bpy.data.libraries.load(os.path.join(P, "cache", "parts", "shirt_c.blend"), link=False) as (s, d):
    d.objects = ["Shirt.Gaiter"]
me = d.objects[0].data
a = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", a); a = a.reshape(-1, 3).astype(float) * 1000
SC = BT.BVHTree.FromPolygons([Vector((x, z, -y)) for x, y, z in a], [tuple(f.vertices) for f in me.polygons])
SHARE = .40                                       # of the directions the scarf shuts; all of them turned the skin's shaded edge red
TOP, FULL = 1662.0, 1622.0                       # rest height (mm): above the first the scarf is not counted, below the second wholly
Old = BT.BVHTree


class Both:
    def __init__(s, t): s.t = t
    def ray_cast(s, o, d, reach):
        h = s.t.ray_cast(o, d, reach)
        if h[0] is not None or o[1] > TOP:
            return h
        k = 1 - SHARE * min(1, max(0, (o[2] - 5) / 35)) * min(1, max(0, (TOP - o[1]) / (TOP - FULL)))
        if k > 0 and (hash((round(d[0], 4), round(d[1], 4))) % 997) / 997 < k:
            return h
        q = SC.ray_cast(o, d, reach)
        return q if q[0] is not None else h


class Make:
    @staticmethod
    def FromPolygons(v, f): return Both(Old.FromPolygons(v, f))


BT.BVHTree = Make
f = os.path.join(P, "scripts", "parts", "scanhead_c", "engine_rest.py"); sys.argv[0] = f
runpy.run_path(f, run_name="__main__")
