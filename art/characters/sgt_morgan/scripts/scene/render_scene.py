"""Puts Sgt. Morgan in the hangar and renders the reference's frame (or another view) to renders/scene/.

  "$SGT_BLENDER" -b --python scripts/scene/render_scene.py -- [--figure soldier|standin|none] [--percent 50] [--samples 64]
        [--view hero|side|high|back] [--clay] [--out name] [--save]
Then compare.py puts it beside the reference. The soldier comes from cache/scene/soldier.blend (soldier.py assembles it fresh
from the part caches; run that first when a part has changed), the set from cache/scene/hangar.blend.
Haze is a depth fog on the mist pass and bloom is a fog glow, both in the compositor before the view transform (a game
engine's own fog and glow stand in for them).
"""
import argparse, math, os, sys, time
import bpy
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE); PROJECT = os.path.dirname(SCR)
for p in (HERE, SCR):
    sys.path.insert(0, p)
from eval import camera, render as R, scene as S
from lib import env
CACHE = os.path.join(PROJECT, "cache", "scene"); OUT = os.path.join(PROJECT, "renders", "scene")
FOG = {"start": 4.0, "depth": 36.0, "density": .026, "clear": 12.0, "colour": (.036, .045, .053)}   # per metre beyond `clear`
FSTOP, EXPOSURE = 1.9, 0.0
WORLD = (.0020, .0028, .0038)
VIEWS = {"hero": None, "side": ((-6.5, -4.2, 2.3), (1.6, 6.5, 1.3), 26), "high": ((9.5, -5.5, 6.8), (.5, 7.5, .8), 24), "bench": ((-.55, 1.3, 1.35), (-1.15, 3.9, 1.0), 50), "ship": ((1.5, 5.5, 1.7), (4.6, 14.5, 1.7), 40), "back": ((6.6, 8.6, 1.9), (-.6, -.4, 1.05), 28)}


def load(path, want):
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        dst.collections = [c for c in src.collections if c == want]
    c = dst.collections[0]; bpy.context.scene.collection.children.link(c)
    return c


def compositor(sc):
    sc.use_nodes = True; t = sc.node_tree; t.nodes.clear(); N = t.nodes.new; L = t.links.new
    rl = N("CompositorNodeRLayers"); out = N("CompositorNodeComposite")
    def m(op, a, b):
        n = N("CompositorNodeMath"); n.operation = op
        for v, s in zip((a, b), n.inputs):
            if hasattr(v, "is_output"): L(v, s)
            else: s.default_value = v
        return n.outputs[0]
    d = m("ADD", m("MULTIPLY", rl.outputs["Mist"], FOG["depth"]), FOG["start"] - FOG["clear"])
    f = m("SUBTRACT", 1.0, m("POWER", math.e, m("MULTIPLY", m("MAXIMUM", d, 0.0), -FOG["density"])))
    mix = N("CompositorNodeMixRGB"); L(f, mix.inputs[0]); L(rl.outputs["Image"], mix.inputs[1]); mix.inputs[2].default_value = (*FOG["colour"], 1)
    g = N("CompositorNodeGlare"); g.glare_type = "BLOOM"
    for k, v in (("Threshold", 2.0), ("Strength", .12), ("Size", .4), ("Smoothness", .3)):
        if k in g.inputs: g.inputs[k].default_value = v
    L(mix.outputs[0], g.inputs[0]); L(g.outputs[0], out.inputs[0])


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--figure", default="soldier"); ap.add_argument("--percent", type=int, default=50); ap.add_argument("--samples", type=int, default=64)
    ap.add_argument("--view", default="hero"); ap.add_argument("--clay", action="store_true"); ap.add_argument("--out", default="test"); ap.add_argument("--crop", default="", help="x0,y0,x1,y1 in reference pixels: render only that box, black outside"); ap.add_argument("--him", default=os.path.join(CACHE, "soldier.blend"), help="another assembly of him"); ap.add_argument("--set", default=os.path.join(CACHE, "hangar.blend"), help="another build of the set"); ap.add_argument("--save", action="store_true"); ap.add_argument("--tex", type=int, default=0, help="limit texture size (0 = full)")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:]); t0 = time.time()
    if a.figure == "soldier":
        bpy.ops.wm.open_mainfile(filepath=os.path.abspath(a.him))
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        if a.figure == "standin":
            load(os.path.join(CACHE, "standin.blend"), "Standin")
    load(os.path.abspath(a.set), "Set")
    sc = bpy.context.scene; camera.hero_camera(sc, dof=not a.clay); sc.camera.data.dof.aperture_fstop = FSTOP
    if VIEWS[a.view]:
        from mathutils import Vector
        pos, tgt, lens = VIEWS[a.view]; ob = bpy.data.objects.new("Set.Cam." + a.view, bpy.data.cameras.new("Set.Cam." + a.view)); sc.collection.objects.link(ob)
        ob.location = pos; ob.rotation_euler = (Vector(tgt) - Vector(pos)).to_track_quat("-Z", "Y").to_euler(); ob.data.lens = lens; sc.camera = ob; sc.render.use_border = False
    w = bpy.data.worlds.new("Set.World"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (*WORLD, 1); sc.world = w
    w.mist_settings.start, w.mist_settings.depth, w.mist_settings.falloff = FOG["start"], FOG["depth"], "LINEAR"
    r = sc.render; r.resolution_x, r.resolution_y, r.resolution_percentage = 1672, 941, a.percent
    if a.crop: x0, y0, x1, y1 = [int(v) for v in a.crop.split(",")]; r.use_border, r.use_crop_to_border = True, False; r.border_min_x, r.border_max_x, r.border_min_y, r.border_max_y = x0 / 1672, x1 / 1672, 1 - y1 / 941, 1 - y0 / 941
    os.makedirs(OUT, exist_ok=True); path = os.path.join(OUT, a.out + ".png")
    if a.clay:
        R._set_tier(sc, "form"); sc.display.shading.color_type = "SINGLE"; r.film_transparent = False
    else:
        R._set_tier(sc, "eval", samples=a.samples); S.colour_management(sc); r.film_transparent = False; sc.view_settings.exposure = EXPOSURE
        c = sc.cycles; c.adaptive_threshold = .03; c.sample_clamp_indirect = 4.0; c.diffuse_bounces, c.glossy_bounces, c.max_bounces = 2, 3, 6
        c.use_auto_tile = True; c.tile_size = 1024; vl = sc.view_layers[0]; vl.use_pass_mist = True; vl.use_pass_z = vl.use_pass_object_index = False; vl.use_pass_cryptomatte_object = vl.use_pass_cryptomatte_material = False
        if a.tex: r.use_simplify = True; c.texture_limit_render = str(a.tex)
        compositor(sc)
    print(f"[scene] loaded {time.time() - t0:.1f} s", flush=True); t1 = time.time()
    if a.save:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(CACHE, "scene_full.blend"), copy=True)
    bpy.ops.render.render(); s = r.image_settings; s.file_format, s.color_mode, s.color_depth = "PNG", "RGB", "8"
    bpy.data.images["Render Result"].save_render(path, scene=sc)
    print(f"[scene] {path} rendered in {time.time() - t1:.1f} s ({r.engine}, {a.percent} %, {a.samples} spp)", flush=True)


if __name__ == "__main__":
    try:
        main(); rc = 0
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
