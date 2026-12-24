"""Cycles' pictures of the head in the hangar from the cameras of engine_views.json: what the engine's head is judged against.

  "$SGT_BLENDER" -b --python scripts/parts/scanhead/engine_ref.py -- [--views head,eyes,front] [--samples 96] [--him soldier.blend] [--out renders/head_engine/ref]
"""
import argparse, json, math, os, sys, time
import bpy
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(os.path.dirname(HERE)); PROJECT = os.path.dirname(SCR)
for p in (HERE, SCR, os.path.join(SCR, "scene")):
    sys.path.insert(0, p)
import render_scene as RS
from eval import camera, render as R, scene as S


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--views", default="head"); ap.add_argument("--samples", type=int, default=96)
    ap.add_argument("--him", default=os.path.join(RS.CACHE, "soldier.blend")); ap.add_argument("--out", default=os.path.join(PROJECT, "renders", "head_engine", "ref"))
    ap.add_argument("--lamps", default="", help="names: the first view once per lamp, that lamp alone, half size -> lamp_<name>.png")
    ap.add_argument("--force", action="store_true")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    J = json.load(open(os.path.join(HERE, "engine_views.json")))
    bpy.ops.wm.open_mainfile(filepath=os.path.abspath(a.him))
    RS.load(os.path.join(RS.CACHE, "hangar.blend"), "Set")
    sc = bpy.context.scene; camera.hero_camera(sc, dof=False); hero = sc.camera
    w = bpy.data.worlds.new("Set.World"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (*RS.WORLD, 1); sc.world = w
    w.mist_settings.start, w.mist_settings.depth, w.mist_settings.falloff = RS.FOG["start"], RS.FOG["depth"], "LINEAR"
    r = sc.render
    R._set_tier(sc, "eval", samples=a.samples); S.colour_management(sc); r.film_transparent = False; sc.view_settings.exposure = RS.EXPOSURE
    c = sc.cycles; c.adaptive_threshold = .02; c.sample_clamp_indirect = 4.0; c.diffuse_bounces, c.glossy_bounces, c.max_bounces = 2, 3, 6
    vl = sc.view_layers[0]; vl.use_pass_mist = True; vl.use_pass_z = vl.use_pass_object_index = False; vl.use_pass_cryptomatte_object = vl.use_pass_cryptomatte_material = False
    r.use_simplify = True; c.texture_limit_render = "2048"             # the card is shared
    for o in bpy.data.objects:
        if o.name.startswith(("Boot", "Trouser", "Carbine", "Rifle", "Belt", "Glove", "Knee")):
            o.hide_render = True
    RS.compositor(sc)
    os.makedirs(a.out, exist_ok=True)
    lamps = [o for o in bpy.data.objects if o.type == "LIGHT"]
    todo = [(v, None) for v in a.views.split(",")] if not a.lamps else [(a.views.split(",")[0], l) for l in a.lamps.split(",")]
    if a.lamps:
        print("[ref] lamps", [o.name for o in lamps], flush=True)
    for v, lamp in todo:
        if lamp:
            for o in lamps:
                o.hide_render = o.name.split(".")[-1] != lamp
            if os.path.exists(os.path.join(a.out, f"lamp_{lamp}.png")) and not a.force:
                continue
        elif os.path.exists(os.path.join(a.out, v + ".png")) and not a.force:
            continue
        d = J["views"][v]; t = time.time(); W, H = d["size"]
        if lamp:
            W, H = W // 2, H // 2
        if "hero" in d:
            x0, y0, x1, y1 = d["hero"]; k = W / (x1 - x0)
            sc.camera = hero; r.resolution_x, r.resolution_y, r.resolution_percentage = round(1672 * k), round(941 * k), 100
            r.use_border, r.use_crop_to_border = True, True
            r.border_min_x, r.border_max_x, r.border_min_y, r.border_max_y = x0 / 1672, x1 / 1672, 1 - y1 / 941, 1 - y0 / 941
        else:
            o = bpy.data.objects.new("T" + v, bpy.data.cameras.new("T" + v)); sc.collection.objects.link(o)
            o.data.lens, o.data.sensor_width, o.data.clip_start = 85, 36, .02
            az, el = math.radians(d["turn"]), math.radians(d["el"])
            n = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el)))
            o.location = Vector(d.get("at", J["eyes_mid"])) + n * d["dist"]; o.rotation_euler = (-n).to_track_quat("-Z", "Y").to_euler()
            sc.camera = o; r.use_border = False; r.resolution_x, r.resolution_y, r.resolution_percentage = W, H, 100
        for k in range(6):                                             # out of memory while another job has the card: wait and try again
            try:
                bpy.ops.render.render(); break
            except RuntimeError as e:
                print("[ref] retry", v, str(e)[:80], flush=True); time.sleep(20)
        s = r.image_settings; s.file_format, s.color_mode, s.color_depth = "PNG", "RGB", "8"
        bpy.data.images["Render Result"].save_render(os.path.join(a.out, (f"lamp_{lamp}" if lamp else v) + ".png"), scene=sc)
        print(f"[ref] {v} {lamp or str()} {time.time() - t:.1f} s", flush=True)


if __name__ == "__main__":
    try:
        main(); rc = 0
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
