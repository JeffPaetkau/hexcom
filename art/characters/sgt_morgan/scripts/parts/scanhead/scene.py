"""Blender side of the scan head: meshes, materials, and a look loop in the hero scene (never saves the assembled file).

  "$SGT_BLENDER" -b cache/assembled.blend --python scripts/parts/scanhead/scene.py -- --out renders/scanhead/a1
        [--views head,eyes,turn,full] [--samples 64] [--no-hair]
"""
import argparse, json, os, sys, time
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
SCRIPTS = os.path.join(PROJECT, "scripts")
for p in (HERE, SCRIPTS, os.path.join(SCRIPTS, "parts"), os.path.join(SCRIPTS, "stages")):
    if p not in sys.path:
        sys.path.insert(0, p)
import ict
WORK, TEX = ict.WORK, os.path.join(ict.WORK, "tex")
COLL = "Part.ScanHead"
SKIN = dict(sss=.14, sss_scale=.001, sss_rgb=(1.5, 1.05, .85), rough=.45, spec=.55, bump_mm=.36, coat=.18, tone=.91)     # a darker skin that shines: one even mid-tone read as wax in the hangar
CUT_BELOW_EYES = 150.0                       # mm: the neck ends here, inside the gaiter


# ------------------------------------------------------------------------------------------------ nodes
class NT:
    def __init__(s, mat):
        mat.use_nodes = True
        s.t = mat.node_tree
        s.t.nodes.clear()

    def __call__(s, kind, _inputs=None, **kw):
        n = s.t.nodes.new(kind)
        for k, v in kw.items():
            setattr(n, k, v)
        for k, v in (_inputs or {}).items():
            sock = n.inputs[k]
            if hasattr(v, "is_output") or hasattr(v, "links"):
                s.t.links.new(v, sock)
            else:
                sock.default_value = v
        return n

    def math(s, op, a, b=0.0, c=None, clamp=False):
        n = s("ShaderNodeMath", {0: a, 1: b, **({2: c} if c is not None else {})}, operation=op, use_clamp=clamp)
        return n.outputs[0]

    def mix(s, f, a, b, blend="MIX"):
        n = s("ShaderNodeMix", data_type="RGBA", blend_type=blend, clamp_factor=True)
        for k, v in ((0, f), (6, a), (7, b)):
            if hasattr(v, "links"):
                s.t.links.new(v, n.inputs[k])
            else:
                n.inputs[k].default_value = v
        return n.outputs[2]

    def ramp(s, f, stops, interp="LINEAR"):
        n = s("ShaderNodeValToRGB", {0: f})
        cr = n.color_ramp
        cr.interpolation = interp
        while len(cr.elements) < len(stops):
            cr.elements.new(.5)
        for e, (p, c) in zip(cr.elements, stops):
            e.position, e.color = p, c
        return n.outputs[0]


def lin(h, a=1.0):
    v = [int(h.lstrip("#")[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in v) + (a,)


def image(path, space):
    import bpy
    im = bpy.data.images.load(path, check_existing=True)
    im.colorspace_settings.name = space
    return im


def mat_skin(tile):
    import bpy
    m = bpy.data.materials.new(f"Head.Mat.Skin.{tile}")
    n = NT(m)
    uv = n("ShaderNodeUVMap", uv_map="UV").outputs[0]
    col = n("ShaderNodeTexImage", {0: uv}, image=image(os.path.join(TEX, f"{tile}_albedo.png"), "sRGB"), interpolation="Cubic").outputs[0]
    h = n("ShaderNodeTexImage", {0: uv}, image=image(os.path.join(TEX, f"{tile}_height.png"), "Non-Color"), interpolation="Cubic").outputs[0]
    P = SKIN
    # pores and blotches the 2 mm-a-pixel pictures cannot hold: value with the relief, redness in patches a few mm wide
    obj = n("ShaderNodeTexCoord").outputs["Object"]
    pore = n("ShaderNodeTexVoronoi", {"Vector": obj, "Scale": 850.0}, feature="F1").outputs["Distance"]
    blot = n("ShaderNodeTexNoise", {"Vector": obj, "Scale": 170.0, "Detail": 5, "Roughness": .65}, noise_dimensions="3D").outputs[0]
    val = n.math("ADD", P["tone"], n.math("ADD", n.math("MULTIPLY", n.math("SUBTRACT", h, .5), .55), n.math("MULTIPLY", n.math("SUBTRACT", blot, .5), .20)))
    raw = col
    col = n.mix(1.0, col, n("ShaderNodeCombineColor", {0: n.math("SUBTRACT", val, .015), 1: val, 2: n.math("ADD", val, .085)}).outputs[0], "MULTIPLY")
    # hair and beard are rougher than skin and do not scatter
    bw = n("ShaderNodeRGBToBW", {0: raw}).outputs[0]
    dark = n("ShaderNodeMapRange", {0: bw, 1: .05, 2: .22, 3: 1.0, 4: 0.0}, clamp=True).outputs[0]
    oil = n("ShaderNodeAttribute", attribute_name="oil").outputs["Fac"]
    r = n.math("ADD", P["rough"], n.math("MULTIPLY", dark, .16))
    r = n.math("SUBTRACT", r, n.math("MULTIPLY", oil, .10))
    r = n.math("ADD", r, n.math("ADD", n.math("MULTIPLY", n.math("SUBTRACT", h, .5), -.35), n.math("MULTIPLY", n.math("SUBTRACT", blot, .5), .30)))
    bump = n("ShaderNodeBump", {"Height": n.math("ADD", h, n.math("MULTIPLY", pore, .22)), "Distance": P["bump_mm"] / 1000, "Strength": 1.0}).outputs[0]
    b = n("ShaderNodeBsdfPrincipled", {"Base Color": col, "Roughness": r, "Normal": bump, "IOR": 1.42,
                                       "Subsurface Weight": n.math("MULTIPLY", P["sss"], n.math("SUBTRACT", 1.0, dark)),
                                       "Subsurface Radius": P["sss_rgb"], "Subsurface Scale": P["sss_scale"],
                                       "Specular IOR Level": P["spec"], "Coat Weight": n.math("MULTIPLY", oil, P["coat"]), "Coat Roughness": .28})
    n("ShaderNodeOutputMaterial", {0: b.outputs[0]})
    return m


def mat_eye():
    """One material for sclera and iris: by the angle from the eye's own axis (attribute axis_mm), so no picture is
    needed. The outer shell over the iris is a clear wet cornea."""
    import bpy
    out = {}
    m = bpy.data.materials.new("Head.Mat.Sclera"); n = NT(m)
    r = n("ShaderNodeAttribute", attribute_name="axis_mm").outputs["Fac"]
    pos = n("ShaderNodeAttribute", attribute_name="eye_co").outputs["Vector"]
    vein = n("ShaderNodeTexNoise", {"Vector": pos, "Scale": 1.1, "Detail": 6, "Distortion": 2.2}, noise_dimensions="3D").outputs[0]
    vein = n("ShaderNodeMapRange", {0: n.math("ABSOLUTE", n.math("SUBTRACT", vein, .5)), 1: 0, 2: .02, 3: 1, 4: 0}, clamp=True).outputs[0]
    far = n("ShaderNodeMapRange", {0: r, 1: 6.0, 2: 11, 3: .15, 4: .8}, clamp=True).outputs[0]
    base = n.mix(n("ShaderNodeMapRange", {0: r, 1: 6.2, 2: 11, 3: 0, 4: 1}, clamp=True).outputs[0], lin("#877b72"), lin("#6d5049"))
    c = n.mix(n.math("MULTIPLY", vein, far), base, lin("#8e3a30"))
    white = n("ShaderNodeBsdfPrincipled", {"Base Color": c, "Roughness": .18, "Subsurface Weight": .12, "Subsurface Scale": .0012,
                                          "Subsurface Radius": (2, 1, .8), "Coat Weight": .7, "Coat Roughness": .04, "IOR": 1.38})
    tr = n("ShaderNodeBsdfTransparent", {0: (1, 1, 1, 1)})
    gl = n("ShaderNodeBsdfGlossy", {"Color": (1, 1, 1, 1), "Roughness": .02})
    fr = n("ShaderNodeFresnel", {"IOR": 1.376}).outputs[0]
    cornea = n("ShaderNodeMixShader", {0: fr, 1: tr.outputs[0], 2: gl.outputs[0]})
    k = n("ShaderNodeMapRange", {0: r, 1: 4.95, 2: 5.5, 3: 0, 4: 1}, clamp=True, interpolation_type="SMOOTHSTEP").outputs[0]
    s = n("ShaderNodeMixShader", {0: k, 1: cornea.outputs[0], 2: white.outputs[0]})
    n("ShaderNodeOutputMaterial", {0: s.outputs[0]})
    out["sclera"] = m
    m = bpy.data.materials.new("Head.Mat.Iris"); n = NT(m)
    r = n("ShaderNodeAttribute", attribute_name="axis_mm").outputs["Fac"]
    ang = n("ShaderNodeAttribute", attribute_name="eye_ang").outputs["Vector"]
    fib = n("ShaderNodeTexNoise", {"Vector": ang, "Scale": 9, "Detail": 5, "Roughness": .7}, noise_dimensions="3D").outputs[0]
    wob = n.math("ADD", r, n.math("MULTIPLY", n.math("SUBTRACT", fib, .5), 1.1))
    # R010: hazel, brown round the pupil and grey-green outside, a soft dark rim (radii in the model's mm, 1.17 smaller than life)
    c = n.ramp(n.math("DIVIDE", wob, 6.0), [(0.0, lin("#402a16")), (.36, lin("#4e371f")), (.52, lin("#463a27")), (.72, lin("#393526")), (.82, lin("#23211a")), (.91, lin("#0e0d0b"))])
    c = n.mix(.55, c, n.ramp(fib, [(.3, (.20, .19, .175, 1)), (.7, (.86, .80, .73, 1))]), "MULTIPLY")
    pup = n("ShaderNodeMapRange", {0: r, 1: 1.85, 2: 2.05, 3: 1, 4: 0}, clamp=True).outputs[0]
    c = n.mix(pup, c, (.001, .001, .001, 1))
    b = n("ShaderNodeBsdfPrincipled", {"Base Color": c, "Roughness": .55, "Specular IOR Level": .25})
    n("ShaderNodeOutputMaterial", {0: b.outputs[0]})
    out["iris"] = m
    return out


def mat_simple(name, base, rough=.4, **kw):
    import bpy
    m = bpy.data.materials.new("Head.Mat." + name); n = NT(m)
    b = n("ShaderNodeBsdfPrincipled", {"Base Color": base, "Roughness": rough, **kw})
    n("ShaderNodeOutputMaterial", {0: b.outputs[0]})
    return m


def mat_tear():
    import bpy
    m = bpy.data.materials.new("Head.Mat.Tear"); n = NT(m)
    fr = n("ShaderNodeFresnel", {"IOR": 1.336}).outputs[0]
    s = n("ShaderNodeMixShader", {0: fr, 1: n("ShaderNodeBsdfTransparent").outputs[0],
                                  2: n("ShaderNodeBsdfGlossy", {"Roughness": .03, "Color": (1, 1, 1, 1)}).outputs[0]})
    n("ShaderNodeOutputMaterial", {0: s.outputs[0]})
    return m


# ------------------------------------------------------------------------------------------------ geometry
def mesh(name, coll, V, fv, ft, uv, mats, matidx=None, keep=None, smooth=True, tile=None):
    """An object from a face subset, its vertices compacted. Returns (object, original vertex indices)."""
    import bpy
    F = fv[keep]
    used = np.unique(F[F >= 0])
    new = np.full(len(V), -1); new[used] = np.arange(len(used))
    faces = [[int(new[v]) for v in f if v >= 0] for f in F]
    me = bpy.data.meshes.new(name)
    me.from_pydata((V[used] / 1000).tolist(), [], faces)
    lay = me.uv_layers.new(name="UV")
    c = ft[keep]
    u = uv[c[c >= 0]].copy()
    u[:, 0] -= np.floor(np.concatenate([np.full((x >= 0).sum(), uv[x[0], 0]) for x in c])) if len(c) else 0
    lay.data.foreach_set("uv", u.ravel())
    for m in mats:
        me.materials.append(m)
    if matidx is not None:
        me.polygons.foreach_set("material_index", np.asarray(matidx, np.int32))
    me.polygons.foreach_set("use_smooth", np.full(len(me.polygons), smooth))
    me.update()
    a = me.attributes.new("ict", "INT", "POINT")                 # which vertex of the scan model this is
    a.data.foreach_set("value", used.astype(np.int32))
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    return ob, used


def attr(ob, name, arr):
    a = np.asarray(arr, np.float32)
    k = "FLOAT" if a.ndim == 1 else "FLOAT_VECTOR"
    x = ob.data.attributes.new(name, k, "POINT")
    x.data.foreach_set("value" if a.ndim == 1 else "vector", a.ravel())


def build(coll_name=COLL, hair=True, coll=None, prefix="ScanHead"):
    import bpy
    D = ict.load()
    Z = np.load(os.path.join(WORK, "placed.npz"))
    info = json.load(open(os.path.join(WORK, "placed.json")))
    P, W = Z["P"], Z["W"]
    fv, ft, uv = D["fv"], D["ft"], D["uv"]
    if coll is None:
        coll = bpy.data.collections.new(coll_name)
        bpy.context.scene.collection.children.link(coll)
    inr = lambda r: (fv[:, 0] >= r[0]) & (fv[:, 0] < r[1])
    eye_y = (info["ball_R"][1] + info["ball_L"][1]) / 2
    skin = inr(ict.FACE) | inr(ict.NECK) | inr(ict.SOCKET_L) | inr(ict.SOCKET_R)
    low = np.where(fv >= 0, P[np.maximum(fv, 0), 1], 1e9).min(1) < eye_y - CUT_BELOW_EYES
    # the shoulders of the scan model are not wanted: only the neck's own column goes down into the gaiter
    axis = np.array([0.0, P[ict.NECK[0]:ict.NECK[1], 2].mean()])
    c = np.where(fv[..., None] >= 0, P[np.maximum(fv, 0)], 0).sum(1) / (fv >= 0).sum(1)[:, None]
    wide = (c[:, 1] < eye_y - 122) & (np.hypot(c[:, 0], (c[:, 2] - axis[1]) * .8) > np.where(c[:, 1] < eye_y - 132, 58, 66))
    k = np.flatnonzero(skin & ~low & ~wide)
    tile = np.floor(uv[ft[k, 0], 0]).astype(int)
    head, used = mesh(prefix + ".Skin", coll, W, fv, ft, uv, [mat_skin("face"), mat_skin("neck")], np.clip(tile, 0, 1), k)
    p = P[used] - [0, eye_y, 0]
    g = lambda c, s: np.exp(-(((p - c) / s) ** 2).sum(1) / 2)
    z = P[ict.FACE[0]:ict.FACE[1], 2].max()
    oil = np.clip(g([0, 32, z - 25], [30, 16, 30]) * .9 + g([0, -22, z - 2], [11, 22, 16]) + .5 * g([33, -16, z - 32], [13, 9, 22]) +
                  .5 * g([-33, -16, z - 32], [13, 9, 22]) + .35 * g([0, -72, z - 18], [12, 9, 14]), 0, 1)
    attr(head, "oil", oil)
    attr(head, "rest_co", P[used])
    head.modifiers.new("Subdivision", "SUBSURF").levels = 1
    head.modifiers["Subdivision"].render_levels = 2
    me_ = mat_eye()
    for s, r in (("R", ict.EYE_R), ("L", ict.EYE_L)):
        o = np.array(info["ball_" + s])
        for kind, rr in (("Sclera", (r[0], r[0] + 770)), ("Iris", (r[0] + 770, r[1]))):
            ob, us = mesh(f"{prefix}.Eye.{s}.{kind}", coll, W, fv, ft, uv, [me_[kind.lower()]], None, np.flatnonzero(inr(rr)))
            # the ball's own frame, before the gaze turned it
            q = D["mean"][us] * 10.0
            c = D["mean"][r[0]:r[0] + 770] * 10.0
            iris = D["mean"][r[0] + 770:r[1]] * 10.0
            ax = iris[iris[:, 2] > np.percentile(iris[:, 2], 40)].mean(0)
            rad = np.hypot(q[:, 0] - ax[0], q[:, 1] - ax[1])
            back = q[:, 2] < ax[2] - 9
            attr(ob, "axis_mm", np.where(back, 13, rad))
            attr(ob, "eye_co", q - ax)
            th = np.arctan2(q[:, 1] - ax[1], q[:, 0] - ax[0])
            attr(ob, "eye_ang", np.stack([np.cos(th), np.sin(th), rad * .03], 1))
            ob.modifiers.new("Subdivision", "SUBSURF").render_levels = 2
    for nm, r, mt in (("Tear.R", "tear_R", mat_tear()), ("Tear.L", "tear_L", None)):
        rng = ict.RANGES[r]
        mt = mt or bpy.data.materials["Head.Mat.Tear"]
        mesh(prefix + "." + nm, coll, W, fv, ft, uv, [mt], None, np.flatnonzero(inr(rng)))
    return coll, head, info


def replace_old():
    """Hide the old head part and the body's own head."""
    import bpy
    for o in bpy.data.objects:
        if o.name.startswith("Head.") or o.name in ("Body.Eyes", "Body.Eyebrows", "Body.Eyelashes"):
            o.hide_render = True
    body = bpy.data.objects["Body.Mesh"]
    names = {g.index: g.name for g in body.vertex_groups}
    rig = bpy.data.objects["Morgan.Rig"]
    def under(b):
        while b:
            if b.name in ("head", "neck03", "neck02"):
                return True
            b = b.parent
        return False
    hot = {i for i, n in names.items() if n in rig.data.bones and under(rig.data.bones[n])}
    vg = body.vertex_groups.new(name="ScanHead.Hide")
    ids = [v.index for v in body.data.vertices if sum(g.weight for g in v.groups if g.group in hot) > .5]
    vg.add(ids, 1.0, "REPLACE")
    m = body.modifiers.new("ScanHead.Mask", "MASK")
    m.vertex_group, m.invert_vertex_group = vg.name, True
    return len(ids)


# ------------------------------------------------------------------------------------------------ looking
VIEWS = {"head": ([715, 30, 885, 200], 5), "eyes": ([762, 62, 852, 92], 16), "side": ([742, 34, 802, 94], 14), "mouth": ([765, 90, 850, 150], 14), "full": ([560, 20, 1010, 921], 1.6)}


def turn_cam(name, az, el=2, dist=1.15, lens=85, target=None):
    import bpy, math
    from mathutils import Vector
    c = bpy.data.cameras.new(name); c.lens = lens; c.sensor_width = 36; c.clip_start = .02
    o = bpy.data.objects.new(name, c); bpy.context.scene.collection.objects.link(o)
    t = Vector(target)
    d = Vector((math.sin(math.radians(az)) * math.cos(math.radians(el)), -math.cos(math.radians(az)) * math.cos(math.radians(el)), math.sin(math.radians(el))))
    o.location = t + d * dist
    o.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    return o


def add_fill(w):
    """The light the drawing's face has in its shadows: a big, soft, slightly cool panel low in front."""
    import bpy
    from mathutils import Vector
    l = bpy.data.lights.new("Scene.Light.F.Fill", "AREA"); l.energy = w; l.shape = "DISK"; l.size = 1.9
    l.color = (.86, .93, 1.0)
    o = bpy.data.objects.new(l.name, l); bpy.context.scene.collection.objects.link(o)
    o.location = (.7, -3.6, .9)
    o.rotation_euler = (Vector((-.05, -.1, 1.6)) - o.location).to_track_quat("-Z", "Y").to_euler()


def look(argv):
    import bpy
    from eval import camera, grade as GR, render as R, scene as S
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--views", default="head")
    ap.add_argument("--samples", type=int, default=64)
    ap.add_argument("--no-hair", action="store_true")
    ap.add_argument("--fill", type=float, default=0.0, help="watts of a soft low frontal fill, for testing")
    a = ap.parse_args(argv)
    out = os.path.abspath(a.out); os.makedirs(out, exist_ok=True)
    t0 = time.time()
    n = replace_old()
    coll, head, info = build(hair=not a.no_hair)
    if not a.no_hair and os.path.exists(os.path.join(HERE, "hair.py")):
        import hair as HR
        HR.build(coll, head, info)
    print("[scan] built", round(time.time() - t0, 1), "s, body vertices hidden", n, flush=True)
    sc = bpy.context.scene
    if a.fill:
        add_fill(a.fill)
    reg = camera.load_registry()
    hero = sc.camera
    jobs = []
    for v in a.views.split(","):
        if v.startswith("t:"):
            e = np.array(info["ball_world"]).mean(0) / 1000 - [0, 0, .01]
            jobs.append(("turn_" + v[2:], dict(front=17, L=107, R=-73, back=197, tqL=62, tqR=-28)[v[2:]]))
        elif v == "turn":
            e = np.array(info["ball_world"]).mean(0) / 1000 - [0, 0, .03]
            jobs += [(f"turn_{k}", az) for k, az in (("front", 17), ("L", 107), ("R", -73), ("back", 197), ("tqL", 62), ("tqR", -28))]
        else:
            jobs.append((v, None))
    for v, az in jobs:
        sc.camera = hero
        if az is None:
            box, k = VIEWS[v]
            camera.apply({"camera": {"type": "hero"}, "render": {"border_px": box, "scale": k}}, sc, percent=100)
        R._set_tier(sc, "look", samples=a.samples)
        S.colour_management(sc)
        if az is not None:
            sc.camera = turn_cam("T" + v, az, target=e)
            sc.render.use_border = False
            sc.render.resolution_x = sc.render.resolution_y = 700; sc.render.resolution_percentage = 100
        sc.render.film_transparent = True
        t = time.time()
        bpy.ops.render.render()
        ung = os.path.join(out, v + "_ungraded.png")
        R._save(sc, ung, "PNG", "16", "RGBA")
        GR.grade_file(ung, os.path.join(out, v + ".png"))
        print(f"[scan] {v} {time.time() - t:.1f} s", flush=True)


if __name__ == "__main__":
    try:
        look(sys.argv[sys.argv.index("--") + 1:]); rc = 0
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
