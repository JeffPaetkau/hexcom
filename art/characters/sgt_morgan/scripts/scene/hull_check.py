"""The hull in clay from the hero camera with the traced outline over it, beside the reference with the same outline:
  "$SGT_BLENDER" -b --python scripts/scene/hull_check.py -- [--plates]     then     $SGT_PYIMG scripts/scene/hull_check.py
-> renders/scene/hull_clay_outline.png   (--plates: with everything that lies on the hull)"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE); PROJECT = os.path.dirname(SCR); sys.path[:0] = [HERE, SCR]
TMP, OUT = os.path.join(PROJECT, "cache", "scene", "hull_clay.png"), os.path.join(PROJECT, "renders", "scene")
try:
    import bpy
except ImportError:
    bpy = None
if bpy:
    import build_hangar as B, ship as SH
    from eval import camera, render as R
    bpy.ops.wm.read_factory_settings(use_empty=True); B.root = bpy.data.collections.new("Set"); sc = bpy.context.scene; sc.collection.children.link(B.root)
    SH.build(B, clay="--plates" not in sys.argv); camera.hero_camera(sc); sc.render.resolution_percentage = 100; R._set_tier(sc, "form"); sc.render.film_transparent = False
    sh = sc.display.shading; sh.light = "STUDIO"; sh.color_type = "SINGLE"; sh.single_color = (.62, .62, .62); sh.show_shadows = False; sh.studio_light = "Default"
    bpy.ops.render.render(); s = sc.render.image_settings; s.file_format, s.color_mode = "PNG", "RGB"; bpy.data.images["Render Result"].save_render(TMP, scene=sc); print("[clay]", TMP, flush=True); os._exit(0)
else:
    from PIL import Image, ImageDraw, ImageFilter
    import numpy as np
    import hullform as HF
    box = (940, 130, 1672, 640); a = Image.open(TMP).convert("RGB"); r = Image.open(os.path.join(PROJECT, "ref", "reference_full.png")).convert("RGB").point(lambda v: int(255 * (v / 255) ** .5)); k = 2; ims = []
    for im in (r, a):
        im = im.crop(box).resize(((box[2] - box[0]) * k, (box[3] - box[1]) * k), Image.LANCZOS); d = ImageDraw.Draw(im)
        for n, c in (("top", (255, 80, 60)), ("nose", (255, 80, 60)), ("belly", (255, 80, 60)), ("shoulder", (90, 200, 255)), ("waterline", (255, 230, 60)), ("bilge", (120, 230, 120))):
            p = [np.array(q, float) for q in HF.outline()[n]]; p, _ = HF.spline(np.array(p), 80); d.line([((x - box[0]) * k, (y - box[1]) * k) for x, y in p], fill=c, width=2)
        ims.append(im)
    o = Image.new("RGB", (ims[0].width, ims[0].height * 2 + 6)); o.paste(ims[0], (0, 0)); o.paste(ims[1], (0, ims[0].height + 6)); f = os.path.join(OUT, sys.argv[1] if len(sys.argv) > 1 else "hull_clay_outline.png"); o.save(f); print(f)
