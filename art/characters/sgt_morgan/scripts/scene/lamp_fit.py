"""His lamps from one render: every lamp on him (and a few candidates) recorded as its own light group over his part of the
hero frame, so their strengths can be solved against the reference instead of tried one by one.

  "$SGT_BLENDER" -b --python scripts/scene/lamp_fit.py -- --samples 32     -> cache/scene/lamps.npz
  "$SGT_PYIMG" -I scripts/scene/lamp_solve.py                              -> the strengths, and a before/after picture
"""
import os, sys
import bpy, numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import render_scene as RS
BOX = (600, 0, 1000, 941)                                    # his part of the 1672 x 941 frame, y down
# candidates beside the lamps build_hangar.py has: name -> position, target, size, watts, colour, spread
TRY = {"ShinCool": ((1.70, -1.10, .75), (.22, 0, .38), .5, 30, (.62, .81, 1.0), 70),                 # the cold edge down his left shin
       "SleeveWarm": ((-2.30, -2.70, 1.90), (-.30, 0, 1.38), .4, 30, (1.0, .90, .78), 40),            # his right upper sleeve, in his own shade
       "KneeWarm": ((-1.20, -3.00, .70), (-.15, 0, .55), .5, 30, (1.0, .90, .78), 50)}
OURS = ("Key", "KeyHigh", "KeyLow", "Cool", "CheekCool", "Fill", "RimCool", "RimWarm", "FloorBounce")


def record(sc):
    vl = sc.view_layers[0]
    for n in [n for n in TRY if "Set." + n in bpy.data.objects]:         # a candidate that has since become a lamp of the set
        TRY.pop(n)
    for n, (p, t, s, e, c, sp) in TRY.items():
        d = bpy.data.lights.new("Set." + n, "AREA"); d.shape = "SQUARE"; d.size, d.energy, d.color, d.spread = s, e, c, np.radians(sp)
        o = bpy.data.objects.new("Set." + n, d); sc.collection.objects.link(o); o.location = p; o.rotation_euler = (Vector(t) - Vector(p)).to_track_quat("-Z", "Y").to_euler()
        o.visible_camera = o.visible_glossy = True; o.visible_camera = False
    names = OURS + tuple(TRY)
    for n in names:
        vl.lightgroups.add(name=n); bpy.data.objects["Set." + n].lightgroup = n
    r = sc.render; r.use_border = True; r.use_crop_to_border = True
    r.border_min_x, r.border_max_x, r.border_min_y, r.border_max_y = BOX[0] / 1672, BOX[2] / 1672, 1 - BOX[3] / 941, 1 - BOX[1] / 941
    sc.cycles.samples = int(sys.argv[-1]) if sys.argv[-1].isdigit() else 32; sc.cycles.use_denoising = False; sc.cycles.use_adaptive_sampling = False
    sc.use_nodes = True; t = sc.node_tree; t.nodes.clear(); rl = t.nodes.new("CompositorNodeRLayers"); f = t.nodes.new("CompositorNodeOutputFile")
    tmp = os.path.join(RS.CACHE, "lamps"); os.makedirs(tmp, exist_ok=True); f.base_path = tmp; f.format.file_format = "OPEN_EXR"; f.format.color_depth = "32"; f.file_slots.clear()
    for n in ("All",) + names:
        f.file_slots.new(n); t.links.new(rl.outputs["Image" if n == "All" else "Combined_" + n], f.inputs[n])
    t.links.new(rl.outputs["Image"], t.nodes.new("CompositorNodeComposite").inputs[0])
    bpy.ops.render.render(); out = {}
    for n in ("All",) + names:
        i = bpy.data.images.load(os.path.join(tmp, f"{n}{sc.frame_current:04d}.exr")); a = np.empty(len(i.pixels), np.float32); i.pixels.foreach_get(a)
        out[n] = a.reshape(i.size[1], i.size[0], -1)[::-1, :, :3]
    np.savez(os.path.join(RS.CACHE, "lamps.npz"), box=np.array(BOX), **out); print("LAMPS", {k: (v.shape, round(float(v.mean()), 4)) for k, v in out.items()}, flush=True); os._exit(0)


if __name__ == "__main__":
    n = sys.argv[-1]; sys.argv = sys.argv[:sys.argv.index("--") + 1] + ["--samples", n]; RS.compositor = record; RS.main()
