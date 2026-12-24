"""Contact sheet of the whole hangar from the player's camera, by Cycles on the processor: 8 directions round him at eye height.

  "$SGT_BLENDER" -b --python scripts/scene/rear_sheet.py -- [--lit] [--distance 6] [--pitch 0] [--views 0,45,90] [--size 640x360] [--samples 24] [--out name] [--device CPU|OPTIX]
View n looks at him from n degrees round (0 = the hero camera's side, 90 = his left side, 180 = behind him). Without --lit: clay, one tone for everything."""
import argparse, math, os, sys, time
import bpy
import numpy as np
from mathutils import Matrix, Vector
HERE = os.path.dirname(os.path.abspath(__file__)); PROJECT = os.path.dirname(os.path.dirname(HERE))


sys.path.insert(0, HERE)
from rear_sheet_load import load


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--lit", action="store_true"); ap.add_argument("--distance", type=float, default=6); ap.add_argument("--pitch", type=float, default=0); ap.add_argument("--views", default="0,45,90,135,180,225,270,315"); ap.add_argument("--size", default="640x360"); ap.add_argument("--samples", type=int, default=24); ap.add_argument("--out", default="clay"); ap.add_argument("--device", default="CPU"); ap.add_argument("--exposure", type=float, default=0)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:]); t0 = time.time(); C = os.path.join(PROJECT, "cache"); out = os.path.join(PROJECT, "renders", "hangar2"); os.makedirs(out, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=os.path.join(C, "hangar2", "rear.blend")); sc = bpy.context.scene; S = load(os.path.join(C, "scene", "hangar.blend"), "Set"); load(os.path.join(C, "scene", "standin.blend"), "Standin")
    for o in list(bpy.data.objects):
        if o.name.startswith("Set.glow") or o.name.startswith(("Rear.floor.light", "Set.shell")) or (not a.lit and (o.type == "LIGHT" or o.name.startswith("Rear.floor.paint"))): bpy.data.objects.remove(o)
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"
    if a.device != "CPU":
        p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = a.device; p.get_devices(); [setattr(d, "use", d.type == a.device) for d in p.devices]; sc.cycles.device = "GPU"
    sc.cycles.samples = a.samples; sc.cycles.use_denoising = True; sc.cycles.denoiser = "OPENIMAGEDENOISE"; sc.cycles.max_bounces = 3; sc.render.use_persistent_data = True; sc.render.threads_mode = "FIXED"; sc.render.threads = 6
    w, h = map(int, a.size.split("x")); sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100; sc.view_settings.view_transform = "AgX"; sc.view_settings.exposure = a.exposure
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.sensor_fit = "VERTICAL"; cam.data.angle = math.radians(50); cam.data.clip_start = .05; cam.data.clip_end = 200
    sc.world = sc.world or bpy.data.worlds.new("W"); sc.world.use_nodes = True; bg = sc.world.node_tree.nodes.get("Background") or sc.world.node_tree.nodes.new("ShaderNodeBackground"); bg.inputs[0].default_value = (.0020, .0028, .0038, 1)
    if a.lit: sc.view_settings.look = "AgX - Medium High Contrast"
    else:
        m = bpy.data.materials.new("clay"); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.45, .45, .45, 1); m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .9; bpy.context.view_layer.material_override = m
        for x, y in ((-7, -6), (4, -6), (14, -6), (-8, 6), (4, 6), (15, 6), (4, 19), (18, 19)):
            L = bpy.data.lights.new("c", "POINT"); L.energy = 420; L.shadow_soft_size = 1.2; o = bpy.data.objects.new("c", L); o.location = (x, y, 7.2); sc.collection.objects.link(o)
        head = bpy.data.objects.new("h", bpy.data.lights.new("h", "POINT")); head.data.energy = 110; head.data.shadow_soft_size = .5; sc.collection.objects.link(head)
    T = Vector((0, 0, 1.58))
    for v in a.views.split(","):
        t = math.radians(float(v)); p = math.radians(a.pitch); e = T + a.distance * Vector((math.sin(t) * math.cos(p), -math.cos(t) * math.cos(p), math.sin(p))); cam.matrix_world = Matrix.LocRotScale(e, (T - e).to_track_quat("-Z", "Y"), (1, 1, 1))
        if not a.lit: head.location = e + Vector((0, 0, .6))
        sc.render.filepath = os.path.join(out, f"{a.out}_{int(float(v)):03d}.png"); bpy.ops.render.render(write_still=True); print(f"[sheet] {v} {time.time() - t0:.0f} s", flush=True)


main(); sys.stdout.flush(); os._exit(0)
