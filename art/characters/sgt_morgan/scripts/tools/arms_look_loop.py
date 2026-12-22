"""The arms' look loop (2026-12-22): swap the armour and shirt caches into a COPY of the assembled soldier and render the hero
crops of both arms, without touching any cache or running a round.

  "$SGT_BLENDER" -b <copy of assembled.blend> --python scripts/tools/arms_look_loop.py -- --prep <look_base.blend>
      every part brought up to date with its cache, the current hero pose, the front fill light; saved to <look_base.blend>
  "$SGT_BLENDER" -b <look_base.blend> --python scripts/tools/arms_look_loop.py -- --out DIR [--armour armour_dev]
      [--shirt shirt_dev] [--carrier TAG] [--crops arm_L,arm_R] [--samples 48] [--no-cycles] [--no-clay] [--clash] [--views]
      [--repose] [--hide carbine] [--percent 100] [--pose bends]
  "$SGT_PYIMG" -I scripts/tools/arms_look_loop.py --sheet DIR [--before DIR2] [--crops arm_L,arm_R]

--views: clay from the sides. --bend: clay of the arms in test poses (a walk's swing, a flexed elbow), for tearing and floating.
--clash: assemble.clash_report between armour, shirt, carbine, gloves, carrier and body.
"""
import argparse
import json
import os
import sys
import time

SCRIPTS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PROJECT = os.path.dirname(SCRIPTS)
for p in (SCRIPTS, os.path.join(SCRIPTS, "parts"), os.path.join(SCRIPTS, "stages")):
    if p not in sys.path:
        sys.path.insert(0, p)
REFS = {"arm_L": "crop_arm_left_viewerright", "arm_R": "crop_arm_right_viewerleft", "torso_vest": "crop_torso_vest",
        "legs_knees": "crop_legs_knees"}


def sheet(argv):
    from PIL import Image
    ap = argparse.ArgumentParser()
    ap.add_argument("--sheet", required=True)
    ap.add_argument("--before", default=None)
    ap.add_argument("--crops", default="arm_L,arm_R")
    ap.add_argument("--height", type=int, default=1100)
    ap.add_argument("--box", default=None, help="x0,y0,x1,y1 fractions of the crop")
    ap.add_argument("--name", default="sheet")
    a = ap.parse_args(argv)
    ims = []

    def cut(im, asp):
        im = im.convert("RGB").resize((round(1600 * asp), 1600), Image.LANCZOS)
        if a.box:
            b = [float(v) for v in a.box.split(",")]
            im = im.crop((int(b[0] * im.width), int(b[1] * im.height), int(b[2] * im.width), int(b[3] * im.height)))
        return im.resize((round(a.height * im.width / im.height), a.height), Image.LANCZOS)
    for c in a.crops.split(","):
        ref = Image.open(os.path.join(PROJECT, "ref", REFS[c] + ".png"))
        asp = ref.width / ref.height
        ims.append(cut(ref, asp))
        for d, k in ((a.before, "cycles"), (a.sheet, "cycles"), (a.sheet, "clay")):
            p = os.path.join(d, f"{c}_{k}.png") if d else ""
            if os.path.exists(p):
                im = Image.open(p)
                if im.mode == "RGBA":
                    bg = Image.new("RGBA", im.size, (40, 42, 44, 255))
                    im = Image.alpha_composite(bg, im)
                ims.append(cut(im, asp))
    out = Image.new("RGB", (sum(i.width for i in ims) + 8 * (len(ims) - 1), a.height))
    x = 0
    for i in ims:
        out.paste(i, (x, 0))
        x += i.width + 8
    p = os.path.join(a.sheet, f"{a.name}.png")
    out.save(p)
    print(p, out.size)


def swap(names, rig):
    """names: {part: cache tag}: the part's collection removed and the cache appended."""
    import bpy
    import common as C
    for part, tag in names.items():
        for c in [c for c in bpy.data.collections if c.name.lower().split(".0")[0] == f"part.{part}"]:
            for ob in list(c.all_objects):
                bpy.data.objects.remove(ob, do_unlink=True)
            bpy.data.collections.remove(c)
        for m in list(bpy.data.materials):
            if m.name.lower().startswith(f"{part}.mat.") and m.users == 0:
                bpy.data.materials.remove(m)
        C.load_part(tag, rig)


def repose(rig):
    import bpy
    from mathutils import Matrix
    import common as C
    import assemble as A
    C.apply_hero_pose(rig)
    cf = json.load(open(A.HERO_JSON, encoding="utf-8"))["carbine_frame"]
    root = bpy.data.objects.get("Carbine.Root")
    if root is not None:
        pb = rig.pose.bones[cf["parent_bone"]]
        root.matrix_world = rig.matrix_world @ pb.matrix @ Matrix(cf["matrix_in_parent_bone"])
    bpy.context.view_layer.update()


def main(argv):
    import bpy
    import numpy as np
    import common as C
    import assemble as A
    from eval import camera, camproj, grade as GR, render as R, scene as S
    ap = argparse.ArgumentParser()
    ap.add_argument("--prep", default=None)
    ap.add_argument("--out", default=None)
    ap.add_argument("--armour", default=None)
    ap.add_argument("--shirt", default=None)
    ap.add_argument("--carrier", default=None)
    ap.add_argument("--gloves", default=None)
    ap.add_argument("--trousers", default=None)
    ap.add_argument("--crops", default="arm_L,arm_R")
    ap.add_argument("--samples", type=int, default=48)
    ap.add_argument("--percent", type=int, default=100)
    ap.add_argument("--no-cycles", action="store_true")
    ap.add_argument("--no-clay", action="store_true")
    ap.add_argument("--clash", action="store_true")
    ap.add_argument("--views", action="store_true")
    ap.add_argument("--bend", action="store_true")
    ap.add_argument("--repose", action="store_true")
    ap.add_argument("--hide", default="")
    a = ap.parse_args(argv)
    sc = bpy.context.scene
    rig = bpy.data.objects[C.RIG]
    if a.prep:
        swap({p: p for p in ("trousers", "boots", "belt", "head", "carrier", "armour", "shirt", "gloves")
              if os.path.exists(os.path.join(C.PARTS_DIR, f"{p}.blend"))}, rig)
        repose(rig)
        if bpy.data.objects.get("Scene.Light.F.Fill") is None:
            for ob in list(bpy.data.objects):
                if ob.name.startswith("Scene.Light."):
                    bpy.data.objects.remove(ob, do_unlink=True)
            for L in S.build_lights(sc):
                L.data.energy *= A.LIGHT_SCALE
            print("[arms] lights rebuilt with the front fill", flush=True)
        for o in [o for o in bpy.data.objects if o.type == "LIGHT"]:
            if o.name.startswith("Scene.Light."):
                print("[arms] light", o.name, round(o.data.energy, 2))
        bpy.data.orphans_purge(do_recursive=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a.prep), compress=False, copy=True)
        return
    out = os.path.abspath(a.out)
    os.makedirs(out, exist_ok=True)
    swap({k: getattr(a, k) for k in ("armour", "shirt", "carrier", "gloves", "trousers") if getattr(a, k)}, rig)
    if a.repose:
        repose(rig)
    for h in [h for h in a.hide.split(",") if h]:
        c = next((c for c in bpy.data.collections if c.name.lower() == f"part.{h}"), None)
        for ob in (c.all_objects if c else []):
            ob.hide_render = True
    floor = bpy.data.objects.get("Scene.Floor.C.Slab")
    reg = camera.load_registry()

    def clay(path):
        R._set_tier(sc, "form")
        sc.view_settings.view_transform, sc.view_settings.look = "Standard", "None"
        sc.render.film_transparent = True
        floor.hide_render = True
        bpy.ops.render.render()
        R._save(sc, path, "PNG", "8", "RGBA")
    for lab in [c for c in a.crops.split(",") if c]:
        camera.apply(reg.get(f"ref.{lab}"), sc, percent=a.percent)
        if not a.no_clay:
            clay(os.path.join(out, f"{lab}_clay.png"))
        if not a.no_cycles:
            R._set_tier(sc, "look", samples=a.samples)
            sc.cycles.denoising_quality = "HIGH"
            S.colour_management(sc)
            sc.render.film_transparent = True
            floor.hide_render = False
            t = time.perf_counter()
            bpy.ops.render.render()
            ung = os.path.join(out, f"{lab}_ungraded.png")
            R._save(sc, ung, "PNG", "16", "RGBA")
            GR.grade_file(ung, os.path.join(out, f"{lab}_cycles.png"))
            print(f"[arms] {lab} cycles {time.perf_counter() - t:.1f} s", flush=True)

    if a.clash:
        groups = {}
        for c in bpy.data.collections:
            if c.name.startswith("Part.") and c.name[5:].lower() in ("carrier", "shirt", "carbine", "armour", "gloves", "trousers", "belt"):
                groups[c.name[5:].lower()] = [o for o in c.all_objects if o.type == "MESH" and o.get("sgt_role") != "render"]
        groups["body"] = [bpy.data.objects[C.BODY]]
        rep = A.clash_report(groups)
        json.dump(rep, open(os.path.join(out, "clashes.json"), "w"), indent=1)
        for k, v in rep["pairs"].items():
            if "armour" in k or "shirt" in k:
                print(f"[clash] {k}: {v['count']} verts, {v['max_mm']} mm")
                for dk, t in v["directions"].items():
                    for q in t["pairs"][:8]:
                        print(f"        {q['x']} in {q['y']}: {q['count']} / {q['max_mm']} at {q['at_mm']}")

    def views(tag, which, ce, lens=150.0):
        from mathutils import Matrix
        pc = camera.preset_camera(sc)
        sc.camera = pc
        ce = np.array(ce, float)
        for nm, d in which:
            d = np.array(d, float) / np.linalg.norm(d)
            Mv = np.eye(4)
            Mv[:3, :3], Mv[:3, 3] = camproj.look_at_matrix(ce + d * 4.0, ce), ce + d * 4.0
            pc.matrix_world = Matrix(Mv.tolist())
            pc.data.type, pc.data.lens, pc.data.sensor_width, pc.data.sensor_fit = "PERSP", lens, 36.0, "HORIZONTAL"
            pc.data.shift_x = pc.data.shift_y = 0.0
            pc.data.clip_start, pc.data.clip_end = 0.05, 100.0
            sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 800, 800, 100
            clay(os.path.join(out, f"{tag}_{nm}.png"))
    if a.views:
        views("view", (("left", (1, -0.35, 0.1)), ("right", (-1, -0.45, 0.1)), ("back", (0.2, 1, 0.2)),
                       ("leftback", (1, 0.8, 0.1)), ("rightback", (-1, 0.8, 0.1))), (0.0, 0.0, 1.32), 160.0)
    if a.bend:
        import math
        from mathutils import Quaternion
        rootob = bpy.data.objects.get("Carbine.Root")
        for ob in (bpy.data.collections.get("Part.Carbine").all_objects if bpy.data.collections.get("Part.Carbine") else []):
            ob.hide_render = True
        pb = rig.pose.bones
        for tag, sw, fx in (("swing", 28.0, 20.0), ("flex", 0.0, 75.0), ("rest", 0.0, 0.0)):
            for b in pb:
                b.rotation_mode = "QUATERNION"
                b.rotation_quaternion = (1, 0, 0, 0)
                b.location = (0, 0, 0)
            for s, sg in (("L", 1.0), ("R", -1.0)):
                bpy.context.view_layer.update()
                for bn, ax, ang in ((f"upperarm01.{s}", (1, 0, 0), sw * sg), (f"lowerarm01.{s}", (1, 0, 0), -fx)):
                    M3 = pb[bn].bone.matrix_local.to_3x3()
                    lax = M3.inverted() @ __import__("mathutils").Vector(ax)
                    pb[bn].rotation_quaternion = Quaternion(lax, math.radians(ang))
            bpy.context.view_layer.update()
            views(f"bend_{tag}", (("front", (0.15, -1, 0.05)), ("left", (1, -0.2, 0.05)), ("right", (-1, -0.2, 0.05))),
                  (0.0, 0.0, 1.25), 140.0)


if __name__ == "__main__":
    if "--sheet" in sys.argv:
        sheet(sys.argv[1:])
    else:
        main(sys.argv[sys.argv.index("--") + 1:])
        sys.stdout.flush()
        os._exit(0)
