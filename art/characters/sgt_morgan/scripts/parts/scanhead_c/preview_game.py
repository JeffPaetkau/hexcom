"""Look at the game head as an engine will show it: Head.Game.* alone, posed, in EEVEE-like flat light.
  "$SGT_BLENDER" -b --python scripts/parts/scanhead/preview_game.py -- <out.png>"""
import bpy, sys, os
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(os.path.dirname(HERE))
for p in (HERE, SCR, os.path.join(SCR, "parts"), os.path.join(SCR, "stages")): sys.path.insert(0, p)
import common as C, scene as SC, head_scan as HS, json
from eval import scene as S, render as R, grade as GR
out = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
body, rig = C.open_base()
sh = C.load_part("shirt", rig)
c = C.load_part("head", rig)
HS.on_assemble(body, rig, c)
C.apply_hero_pose(rig)
for l in S.build_lights(bpy.context.scene): l.data.energy *= .3
S.build_world(bpy.context.scene)
for o in list(c.all_objects): o.hide_render = o.get("sgt_game") != "ready"
info = json.load(open(os.path.join(SC.WORK, "placed.json")))
e = np.array(info["ball_world"]).mean(0) / 1000 - [0, 0, .01]
sc = bpy.context.scene
ims = []
KEYS = ({}, {"blink": 1.0}, {"shout": .8})
for (n, az), keys in zip((("tq", -15), ("L", 0), ("back", 0)), KEYS):
    for o in c.all_objects:
        if o.type == "MESH" and o.data.shape_keys:
            for kb in o.data.shape_keys.key_blocks[1:]: kb.value = keys.get(kb.name, 0)
    R._set_tier(sc, "look", samples=32); S.colour_management(sc)
    sc.camera = SC.turn_cam("G" + n, az, target=e, dist=.8)
    sc.render.use_border = False; sc.render.resolution_x = sc.render.resolution_y = 640; sc.render.resolution_percentage = 100
    bpy.ops.render.render()
    f = out[:-4] + "_" + n + "_u.png"; R._save(sc, f, "PNG", "16", "RGBA"); GR.grade_file(f, out[:-4] + "_" + n + ".png"); os.remove(f)
print("[game] ok"); sys.stdout.flush(); os._exit(0)
