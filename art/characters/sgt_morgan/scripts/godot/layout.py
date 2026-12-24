"""Where every texel of a part lies on the man: the game mesh's corners as arrays, for finish.py. Seconds; run by scripts/export_godot.py.

  blender -b --python scripts/godot/layout.py -- <part> [part ...]      cache/godot/parts/<part>_low.blend -> <part>_layout.npz

uv, rest, hero (positions, Blender's axes: he faces -Y, his left is +X, metres), normal_rest, normal_hero: (triangles, 3 corners, 2 or 3).
fold: 0 where the rest normal, posed, is the hero normal; .23 at 40 degrees out, where the cloth passes through itself in the rest pose.
"""
import os, sys
import bpy
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE)
for p in (HERE, SCR, os.path.join(SCR, "parts"), os.path.join(SCR, "stages")):
    sys.path.insert(0, p)
import common as C  # noqa: E402
import folds as FO  # noqa: E402
import part as PT  # noqa: E402
from table import OUT  # noqa: E402

rc = 0
try:
    body, rig = C.open_base(); C.apply_hero_pose(rig); bpy.context.view_layer.update()
    bones = [b.name for b in rig.data.bones]; H = np.array([rig.pose.bones[n].matrix @ rig.data.bones[n].matrix_local.inverted() for n in bones])
    for part in sys.argv[sys.argv.index("--") + 1:]:
        ob = PT.fetch(part, "low"); me = ob.data
        T = PT.tri_array(me); uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv)
        rest = PT.coords(me).copy(); hero = PT.posed(ob, bones, H) if part != "carbine" else rest

        nr, nh = FO.normals(rest, T), FO.normals(hero, T); turn = nr
        if part != "carbine":                                               # the rest normals as the bones turn them
            me.vertices.foreach_set("co", (rest + nr * .001).astype(np.float32).ravel()); turn = PT.posed(ob, bones, H) - hero
        fold = 1 - (turn / np.maximum(np.linalg.norm(turn, axis=1, keepdims=True), 1e-12) * nh).sum(1)
        lv = np.empty(len(me.vertices), np.float32); me.attributes["gx_level"].data.foreach_get("value", lv)
        np.savez(os.path.join(OUT, part + "_layout.npz"), uv=uv.reshape(-1, 3, 2), rest=rest[T].astype(np.float32), hero=hero[T].astype(np.float32),
                 normal_rest=nr[T].astype(np.float32), normal_hero=nh[T].astype(np.float32), fold=fold[T].astype(np.float32), level=np.round(lv[T[:, 0]]).astype(np.int16))
        print("[layout]", part, len(T), flush=True)
except Exception:
    import traceback; traceback.print_exc(); rc = 1
sys.stdout.flush(); os._exit(rc)
