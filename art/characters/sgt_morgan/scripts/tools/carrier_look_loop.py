"""The carrier's look loop (2026-12-22): swap cache/parts/carrier.blend into a COPY of the assembled soldier and render the
hero torso crop, without touching any cache or running a round.

  cp cache/assembled.blend cache/look_carrier.blend
  "$SGT_BLENDER" -b cache/look_carrier.blend --python scripts/tools/carrier_look_loop.py -- --out renders/carrier/loop/a1
      [--crops torso_vest] [--samples 48] [--no-cycles] [--no-clay] [--clash] [--keep] [--map] [--percent 100]
  "$SGT_PYIMG" -I scripts/tools/carrier_look_loop.py --sheet renders/carrier/loop/a1 [--before renders/round_13]

The copy's Part.Carrier is removed and the part cache appended (common.load_part); the front fill of eval/scene.py is
added where the copy predates it. --clash writes the carrier's clashes with the carbine, shirt, body, belt and armour
(assemble.clash_report). --map writes map.json: for a grid of hero-crop pixels, the rest-pose (x, y, z) mm of the carrier
or shirt point under each (how the drawn layout is read off the reference onto the vest). --sheet (image Python): the
reference | before | after, and the clay beside the reference.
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


def sheet(argv):
    from PIL import Image
    ap = argparse.ArgumentParser()
    ap.add_argument("--sheet", required=True)
    ap.add_argument("--before", default=os.path.join(PROJECT, "renders", "round_13"))
    ap.add_argument("--crop", default="torso_vest")
    ap.add_argument("--box", default=None, help="x0,y0,x1,y1 fractions of the crop")
    a = ap.parse_args(argv)
    ref = Image.open(os.path.join(PROJECT, "ref", f"crop_{a.crop}.png")).convert("RGB")
    W, H = 1080, round(1080 * ref.height / ref.width)

    def cut(im):
        im = im.convert("RGB").resize((W, H), Image.LANCZOS)
        if a.box:
            b = [float(v) for v in a.box.split(",")]
            im = im.crop((int(b[0] * W), int(b[1] * H), int(b[2] * W), int(b[3] * H)))
            im = im.resize((900, round(900 * im.height / im.width)), Image.LANCZOS)
        return im

    def row(ims, path):
        ims = [cut(i) for i in ims]
        out = Image.new("RGB", (sum(i.width for i in ims) + 8 * (len(ims) - 1), ims[0].height))
        x = 0
        for i in ims:
            out.paste(i, (x, 0))
            x += i.width + 8
        out.save(path)
        print(path)
    tag = "_box" if a.box else ""
    cy = os.path.join(a.sheet, f"{a.crop}_cycles.png")
    cl = os.path.join(a.sheet, f"{a.crop}_clay.png")
    if os.path.exists(cy):
        row([ref, Image.open(os.path.join(a.before, f"{a.crop}_cycles.png")), Image.open(cy)],
            os.path.join(a.sheet, f"sheet_{a.crop}{tag}.png"))
    if os.path.exists(cl):
        row([ref, Image.open(cl)], os.path.join(a.sheet, f"clay_{a.crop}{tag}.png"))


def main(argv):
    import bpy
    import numpy as np
    import common as C
    import assemble as A
    from eval import camera, grade as GR, render as R, scene as S
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--crops", default="torso_vest")
    ap.add_argument("--samples", type=int, default=48)
    ap.add_argument("--percent", type=int, default=100)
    ap.add_argument("--no-cycles", action="store_true")
    ap.add_argument("--no-clay", action="store_true")
    ap.add_argument("--clash", action="store_true")
    ap.add_argument("--keep", action="store_true")
    ap.add_argument("--part", default="carrier", help="the cache to load (carrier_dev: SGT_CARRIER_TAG=carrier_dev carrier.py)")
    ap.add_argument("--map", action="store_true")
    ap.add_argument("--swap", default="", help="part=cache pairs to swap in, e.g. belt=belt_dev (with --keep: the carrier stays)")
    ap.add_argument("--clash-of", default="carrier")
    ap.add_argument("--target", default="-0.05,0,1.36", help="--views: the point looked at, m")
    ap.add_argument("--also", default="", help="other part caches to swap in, e.g. armour,belt")
    ap.add_argument("--repose", action="store_true", help="apply the current hero_pose.json first")
    ap.add_argument("--views", action="store_true")
    ap.add_argument("--hide", default="", help="part names to hide, e.g. carbine,armour")
    a = ap.parse_args(argv)
    out = os.path.abspath(a.out)
    os.makedirs(out, exist_ok=True)
    sc = bpy.context.scene
    rig = bpy.data.objects[C.RIG]
    for q in [q for q in a.swap.split(",") if q]:           # belt=belt_dev: another part, from any cache
        part, cache = q.split("=") if "=" in q else (q, q)
        old = next((c for c in bpy.data.collections if c.name.lower() == f"part.{part}"), None)
        for ob in list(old.all_objects) if old else []:
            bpy.data.objects.remove(ob, do_unlink=True)
        if old:
            bpy.data.collections.remove(old)
        for m in list(bpy.data.materials):
            if m.name.lower().startswith(f"{part}.mat."):
                bpy.data.materials.remove(m)
        C.load_part(cache, rig)
    if not a.keep:
        old = bpy.data.collections.get("Part.Carrier")
        if old:
            for ob in list(old.all_objects):
                bpy.data.objects.remove(ob, do_unlink=True)
            bpy.data.collections.remove(old)
        for m in list(bpy.data.materials):
            if m.name.startswith("Carrier.Mat."):
                bpy.data.materials.remove(m)
        C.load_part(a.part, rig)
        for q in [q for q in a.also.split(",") if q]:       # other parts brought up to date with their caches
            old = next((c for c in bpy.data.collections if c.name.lower() == f"part.{q}"), None)
            for ob in list(old.all_objects) if old else []:
                bpy.data.objects.remove(ob, do_unlink=True)
            if old:
                bpy.data.collections.remove(old)
            C.load_part(q, rig)
    if bpy.data.objects.get("Scene.Floor.C.Slab") is None:      # a soldier saved by quick_figure.py has no scene
        S.build_floor(sc)
        S.build_world(sc)
        camera.apply({"camera": {"type": "hero"}, "render": {"border_px": [0, 0, 1672, 941], "scale": 1}}, sc, percent=100)
        rig.hide_render = True
    if a.repose:                   # the copy may predate the solved pose: pose it again and put the carbine in the hand
        from mathutils import Matrix
        C.apply_hero_pose(rig)
        cf = json.load(open(A.HERO_JSON, encoding="utf-8"))["carbine_frame"]
        root = bpy.data.objects.get("Carbine.Root")
        if root is not None:
            pb = rig.pose.bones[cf["parent_bone"]]
            root.matrix_world = rig.matrix_world @ pb.matrix @ Matrix(cf["matrix_in_parent_bone"])
        bpy.context.view_layer.update()
    if bpy.data.objects.get("Scene.Light.F.Fill") is None:
        for ob in list(bpy.data.objects):
            if ob.name.startswith("Scene.Light."):
                bpy.data.objects.remove(ob, do_unlink=True)
        for L in S.build_lights(sc):
            L.data.energy *= A.LIGHT_SCALE
        print("[loop] lights rebuilt with the front fill", flush=True)
    hidden = [h for h in a.hide.split(",") if h]
    for h in hidden:
        c = next((c for c in bpy.data.collections if c.name.lower() == f"part.{h}"), None)
        for ob in (c.all_objects if c else []):
            ob.hide_render = True
    floor = bpy.data.objects.get("Scene.Floor.C.Slab")
    reg = camera.load_registry()
    for lab in a.crops.split(","):
        camera.apply(reg.get(f"ref.{lab}"), sc, percent=a.percent)
        if not a.no_clay:
            R._set_tier(sc, "form")
            sc.view_settings.view_transform, sc.view_settings.look = "Standard", "None"
            sc.render.film_transparent = True
            floor.hide_render = True
            bpy.ops.render.render()
            R._save(sc, os.path.join(out, f"{lab}_clay.png"), "PNG", "8", "RGBA")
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
            print(f"[loop] {lab} cycles {time.perf_counter() - t:.1f} s", flush=True)
    if a.views:                    # the posed torso from the turnaround's sides, Workbench clay
        from mathutils import Matrix
        from eval import camproj
        R._set_tier(sc, "form")
        sc.view_settings.view_transform, sc.view_settings.look = "Standard", "None"
        floor.hide_render = True
        pc = camera.preset_camera(sc)
        sc.camera = pc
        ce = np.array([float(x) for x in a.target.split(",")])
        for nm, d in (("back", (0.25, 1, 0.15)), ("left", (1, -0.35, 0.15)), ("right", (-1, -0.45, 0.2)), ("top", (0.1, -0.75, 0.75))):
            d = np.array(d) / np.linalg.norm(d)
            Mv = np.eye(4)
            Mv[:3, :3], Mv[:3, 3] = camproj.look_at_matrix(ce + d * 4.0, ce), ce + d * 4.0
            pc.matrix_world = Matrix(Mv.tolist())
            pc.data.type, pc.data.lens, pc.data.sensor_width, pc.data.sensor_fit = "PERSP", 190.0, 36.0, "HORIZONTAL"
            pc.data.shift_x = pc.data.shift_y = 0.0
            pc.data.clip_start, pc.data.clip_end = 0.05, 100.0
            sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 800, 800, 100
            bpy.ops.render.render()
            R._save(sc, os.path.join(out, f"view_{nm}.png"), "PNG", "8", "RGBA")
    if a.map:
        from mathutils import Vector
        camera.apply(reg.get("ref.torso_vest"), sc, percent=100)
        cam = sc.camera
        bpy.context.view_layer.update()
        fr = cam.data.view_frame(scene=sc)
        tr, br, bl, tl = [np.array(v) for v in fr]
        Mw = np.array(cam.matrix_world)
        tgt = []
        for cn in ("Part.Carrier", "Part.Shirt"):
            tgt += [o for o in bpy.data.collections[cn].all_objects if o.type == "MESH"]
        off = ("SOLIDIFY", "SUBSURF", "BEVEL")        # a bevel by angle changes the topology with the pose
        posed = [(o, *C.evaluated_world_mm(o, off)) for o in tgt]
        pp = rig.data.pose_position
        rig.data.pose_position = "REST"
        bpy.context.view_layer.update()
        rest = [C.evaluated_world_mm(o, off)[0] for o in tgt]
        rig.data.pose_position = pp
        bpy.context.view_layer.update()
        from mathutils.bvhtree import BVHTree
        trees = [BVHTree.FromPolygons([tuple(v) for v in V], F) for _, V, F in posed]
        from mathutils.interpolate import poly_3d_calc
        res = {}
        o0 = Mw[:3, 3] * 1000.0
        ortho = cam.data.type == "ORTHO"
        for py in range(20, 1050, 20):
            for px in range(20, 1080, 20):
                u, v = px / 1080.0, py / 1050.0
                q = tl + (tr - tl) * u + (bl - tl) * v
                d = Mw[:3, :3] @ q
                d = d / np.linalg.norm(d)
                best = None
                for k, t in enumerate(trees):
                    h = t.ray_cast(Vector(o0), Vector(d))
                    if h[0] is not None and (best is None or h[3] < best[0]):
                        best = (h[3], k, h[2], h[0])
                if best is None:
                    continue
                _, k, fi, p = best
                f = posed[k][2][fi]
                w = poly_3d_calc([Vector(posed[k][1][i]) for i in f], p)
                r = sum(np.array(rest[k][i]) * wi for i, wi in zip(f, w))
                res[f"{px},{py}"] = [posed[k][0].name] + [round(float(c), 1) for c in r]
        json.dump({"ortho": ortho, "pts": res}, open(os.path.join(out, "map.json"), "w"))
        print("[loop] map", len(res), flush=True)
    if a.clash:
        groups = {}
        for c in bpy.data.collections:
            if c.name.startswith("Part.") and c.name[5:].lower() in ("carrier", "shirt", "carbine", "armour", "belt", "gloves", "trousers"):
                groups[c.name[5:].lower()] = [o for o in c.all_objects if o.type == "MESH" and o.get("sgt_role") != "render"]
        groups["body"] = [bpy.data.objects[C.BODY]]
        rep = A.clash_report(groups)
        json.dump(rep, open(os.path.join(out, "clashes.json"), "w"), indent=1)
        for k, v in rep["pairs"].items():
            if a.clash_of in k:
                print(f"[clash] {k}: {v['count']} verts, {v['max_mm']} mm")
                for dk, t in v["directions"].items():
                    for q in t["pairs"][:6]:
                        print(f"        {q['x']} in {q['y']}: {q['count']} / {q['max_mm']} at {q['at_mm']}")
    return 0


if __name__ == "__main__":
    if "--sheet" in sys.argv:
        sheet(sys.argv[1:])
    else:
        rc = main(sys.argv[sys.argv.index("--") + 1:])
        sys.stdout.flush()
        os._exit(rc)
