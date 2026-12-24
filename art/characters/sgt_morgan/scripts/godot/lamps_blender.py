"""His lamps one by one in Cycles, linear, over his part of the hero frame: the truth lamps.gd's captures are fitted to by lamps_fit.py.

  "$SGT_BLENDER" -b --python scripts/godot/lamps_blender.py -- --samples 48     -> cache/godot/lamps/b_<lamp>.npy  (needs cache/scene/soldier.blend: scripts/scene/soldier.py)
"""
import os, sys
import bpy, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); PROJECT = os.path.dirname(os.path.dirname(HERE)); sys.path.insert(0, os.path.join(PROJECT, "scripts", "scene"))
import render_scene as RS
HIS = ("Key", "KeyHigh", "KeyLow", "Cool", "CheekCool", "Fill", "RimCool", "RimWarm", "SleeveWarm", "ShinCool", "FloorBounce")
BOX = (600, 0, 1000, 941); OUT = os.path.join(PROJECT, "cache", "godot", "lamps")


def record(sc):
    os.makedirs(OUT, exist_ok=True); vl = sc.view_layers[0]
    for n in HIS + ("Rest",):
        vl.lightgroups.add(name=n)
    for o in bpy.data.objects:
        if o.type == "LIGHT":
            o.lightgroup = o.name[4:] if o.name[4:] in HIS else "Rest"
    sc.world.lightgroup = "Rest"
    r = sc.render; r.use_border = r.use_crop_to_border = True
    r.border_min_x, r.border_max_x, r.border_min_y, r.border_max_y = BOX[0] / 1672, BOX[2] / 1672, 1 - BOX[3] / 941, 1 - BOX[1] / 941
    sc.cycles.use_denoising = False; sc.cycles.use_adaptive_sampling = False; sc.camera.data.dof.use_dof = False
    sc.use_nodes = True; t = sc.node_tree; t.nodes.clear(); rl = t.nodes.new("CompositorNodeRLayers"); f = t.nodes.new("CompositorNodeOutputFile")
    f.base_path = OUT; f.format.file_format = "OPEN_EXR"; f.format.color_depth = "32"; f.file_slots.clear(); names = ("All",) + HIS + ("Rest",)
    for n in names:
        f.file_slots.new(n); t.links.new(rl.outputs["Image" if n == "All" else "Combined_" + n], f.inputs[n])
    t.links.new(rl.outputs["Image"], t.nodes.new("CompositorNodeComposite").inputs[0])
    bpy.ops.render.render()
    for n in names:
        p = os.path.join(OUT, f"{n}{sc.frame_current:04d}.exr"); i = bpy.data.images.load(p); a = np.empty(len(i.pixels), np.float32); i.pixels.foreach_get(a)
        np.save(os.path.join(OUT, f"b_{n}.npy"), a.reshape(i.size[1], i.size[0], -1)[::-1, :, :3]); os.remove(p)
    print("[lamps] done", flush=True); os._exit(0)


RS.compositor = record
RS.main()
