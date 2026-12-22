"""The whole soldier from the part caches in the current hero_pose.json, without a round: a fast look.

  "$SGT_BLENDER" -b --python scripts/parts/scanhead/quick_figure.py -- --out renders/quick/x [--views hands_rifle,arm_L,soldier_full]
        [--clay] [--samples 32] [--turn=-40,40] [--save x.blend]          (views are the hero camera's ref.* crops; --turn: azimuths, full figure)
"""
import argparse, json, os, sys, time
import bpy
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(os.path.dirname(HERE)); PROJECT = os.path.dirname(SCR)
for p in (HERE, SCR, os.path.join(SCR, "parts"), os.path.join(SCR, "stages")):
    sys.path.insert(0, p)
import common as C, scene as SC, head_scan as HS, assemble as A
from eval import scene as S, render as R, grade as GR, camera
ap = argparse.ArgumentParser(); ap.add_argument("--out", required=True); ap.add_argument("--views", default="hands_rifle")
ap.add_argument("--clay", action="store_true"); ap.add_argument("--samples", type=int, default=32); ap.add_argument("--turn", default="")
ap.add_argument("--target", default="0,0,0.95"); ap.add_argument("--dist", type=float, default=4.2)
ap.add_argument("--save", default="", help="also save the assembled soldier here (for export_godot.py --src)")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
out = os.path.abspath(a.out); os.makedirs(out, exist_ok=True)
t0 = time.time()
hero = json.load(open(A.HERO_JSON, encoding="utf-8"))
body, rig = C.open_base()
for p in A.PARTS:
    if p == "carbine":
        continue
    c = C.load_part(p, rig)
    if p == "head" and c:
        HS.on_assemble(body, rig, c)
C.apply_hero_pose(rig)
A.place_carbine(rig, hero)
if a.save:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a.save), copy=True, compress=False)
    print("[quick] saved", a.save)
sc = bpy.context.scene
S.build_floor(sc)
for l in S.build_lights(sc):
    l.data.energy *= A.LIGHT_SCALE
S.build_world(sc)
reg = camera.load_registry()
camera.apply({"camera": {"type": "hero"}, "render": {"border_px": [0, 0, 1672, 941], "scale": 1}}, sc, percent=100)
herocam = sc.camera
jobs = [(v, None) for v in a.views.split(",") if v] + [("turn%+d" % float(x), float(x)) for x in a.turn.split(",") if x]
for v, az in jobs:
    sc.camera = herocam
    if az is None:
        camera.apply(reg.get("ref." + v), sc, percent=100)
    R._set_tier(sc, "form" if a.clay else "look", samples=a.samples)
    if az is not None:
        sc.camera = SC.turn_cam("Q" + v, az, target=[float(x) for x in a.target.split(",")], dist=a.dist, lens=50)
        sc.render.use_border = False
        sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 700, 1000, 100
    if not a.clay:
        S.colour_management(sc)
    sc.render.film_transparent = True
    bpy.ops.render.render()
    f = os.path.join(out, v + ".png")
    if a.clay:
        R._save(sc, f, "PNG", "8", "RGBA")
    else:
        u = f[:-4] + "_u.png"; R._save(sc, u, "PNG", "16", "RGBA"); GR.grade_file(u, f); os.remove(u)
print("[quick]", [j[0] for j in jobs], round(time.time() - t0, 1), "s"); sys.stdout.flush(); os._exit(0)
