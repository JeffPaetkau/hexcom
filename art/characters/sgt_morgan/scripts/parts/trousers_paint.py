"""The trousers' cloth, painted per vertex (round 16, 2026-12-22; trousers.md section 13): the print (near-black and dark brown
patches, a few tan-grey), the worn tan panels over and under the knee pads, grime in the creases, wear on the crests. The
library's recipe (NYCO.Ripstop.Camo) keeps its weave, ripstop and roughness; its base colour is replaced by the attribute
`cloth_paint` (linear RGB; alpha = how worn the place is: crests, seams, edges), broken up by slubs and grain, frayed pale where worn,
and darkened in cavities. The cloth is dry: rough, hardly specular, no sheen; its creases are sharpened in the bump. A dust mask could only add tan to one flat colour, which left the print and grime out.

apply(objects, frame): frame(V) -> (theta, leg +1/-1) as trousers.leg_angles. materials.get() rebuilds the tree without this:
call shade() after it.
"""
import numpy as np

import common as C
import trousers_folds as TF

# Levels and hues are measured on patches of the hangar still against the drawing (trousers.md sections 13 and 14): under the
# warm lamps the cloth must be painted all but neutral to read as the drawing's charcoal-brown, and the tan only just warm.
# `left` is the one difference between the legs.
PAINT = {"black": (.0125, .0118, .0112), "brown": (.0215, .0196, .0174), "grey": (.040, .0368, .0325),
         "tan": (.092, .0785, .064), "band": (.255, .203, .148), "worn": (.092, .082, .068), "bind": (.150, .122, .090),
         "mud": (.052, .045, .037), "stud": (.19, .165, .13), "patch_mm": 118.0, "grey_from": 0.29, "crease": 0.62, "crest": 0.62,
         "panel": 0.92, "band_mix": 0.96, "left": 0.92, "gain": 1.0, "thigh": {"R": 1.75, "L": 1.55}, "strap": {"R": 712.0, "L": 662.0},
         # the cloth between two seams is its own piece, cut and faded apart: (inner, front, outer, back) gain and tint (r, b)
         "pieces": {"R": ((2.00, 0.97, 1.02), (1.0, 1.0, 1.0), (1.55, 1.02, 0.97), (0.9, 1.0, 1.0)),
                    "L": ((1.90, 0.97, 1.03), (1.0, 1.0, 1.0), (1.75, 0.92, 1.10), (0.9, 1.0, 1.0))},
         "bands": {"R": 1.15, "L": 1.0},          # the right one stands in the leg rig's shadow; no leg is painted over 15 % apart
         "rough": 0.94, "rough_worn": 0.80, "spec": 0.20, "slub": 0.16, "fray": 0.5, "bump": 1.0}


def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def colours(ob, frame):
    """(n, 4) linear RGB + wear for the object's vertices (rest pose, mm)."""
    P = PAINT
    V = np.array([tuple(v.co) for v in ob.data.vertices]) * 1000.0
    z = V[:, 2]
    th, leg = frame(V)
    A3 = np.array([[0.36, 0.48, -0.80], [-0.80, 0.60, 0.0], [0.48, 0.64, 0.60]])       # off the axes: the lattice drew square patches

    def vn(X, w, seed):
        Y = X @ A3
        return 0.72 * TF.value_noise(Y, w, seed) + 0.40 * TF.value_noise(Y[:, [1, 2, 0]] + 31.0, w * 0.53, seed + 500)
    c = {k: np.array(P[k]) for k in ("black", "brown", "grey", "tan", "band", "worn", "bind", "mud", "stud")}
    mix = lambda A, B, m: A * (1 - np.asarray(m)[:, None]) + B * np.asarray(m)[:, None]   # noqa: E731
    side = np.where(leg > 0, "L", "R")
    if ob.name.endswith(".Studs"):
        return np.column_stack([np.repeat(c["stud"][None], len(V), 0) * (0.8 + 0.5 * ss(-0.5, 0.5, vn(V, 5.0, 81)))[:, None], np.full(len(V), 0.9)])
    # the print: broad patches with fairly hard edges and little between them in value: no clouds
    q = V + 24.0 * np.column_stack([vn(V, 70.0, 51), vn(V, 70.0, 52), vn(V, 70.0, 53)])
    q = q * np.array([1.0, 1.0, 1.5]) + np.array([0.35, 0.0, 0.0]) * z[:, None]
    e = 0.10 * vn(V, 6.0, 54)
    a = vn(q, P["patch_mm"], 55) + 0.45 * vn(q, P["patch_mm"] / 2.4, 56) + e
    b = vn(q + 300.0, P["patch_mm"] * 0.8, 57) + 0.4 * vn(q, P["patch_mm"] / 3.0, 58) + e
    col = np.repeat(c["black"][None], len(V), 0)
    col = mix(col, c["brown"], ss(-0.05, 0.02, a))
    col = mix(col, c["grey"], 0.8 * ss(P["grey_from"], P["grey_from"] + 0.06, b))
    # the thighs' lamps are dimmer than the shins'; the pieces between the seams are each a shade of their own
    up = ss(690.0, 740.0, z)
    for lg, sg in (("L", 1.0), ("R", -1.0)):
        col = col * np.where(leg == sg, 1.0 + (P["thigh"][lg] - 1.0) * up, 1.0)[:, None]
    below = 1 - ss(396.0, 470.0, z)
    for lg, sg in (("L", 1.0), ("R", -1.0)):
        inn, fro, out, bac = P["pieces"][lg]
        for (g, r_, b_), m in ((inn, (th > -101) & (th <= -15)), (out, (th > 37) & (th <= 115)), (bac, (th > 115) | (th <= -101))):
            k = m * (leg == sg) * below
            col = col * (1 + (np.array([g * r_, g, g * b_]) - 1)[None] * k[:, None])
    # the worn tan cloth: the shin's front panel, and the band between the lowest strap and the knee sleeve
    flecks = (1.0 - 0.45 * ss(0.40, 0.52, vn(V, 6.5, 63) + 0.45 * vn(V, 34.0, 62))) * (1.0 - 0.22 * ss(-0.05, 0.4, vn(V, 52.0, 65)))
    panel = ss(-17.0, -14.5, th) * (1 - ss(35.0, 37.5, th)) * (1 - ss(388.0, 396.0, z))
    top = np.where(leg > 0, P["strap"]["L"], P["strap"]["R"])
    band = (z > 540.0) * (1 - ss(-4.0, 4.0, z - top)) * ss(-112.0, -66.0, th) * (1 - ss(84.0, 112.0, th))
    col = mix(col, c["tan"] * (flecks * (0.82 + 0.34 * ss(-0.35, 0.35, a)))[:, None], P["panel"] * panel)
    edge = np.where(leg > 0, TF.in_sleeve("L", th, z), TF.in_sleeve("R", th, z))
    soot = 1.0 - 0.45 * np.exp(-np.maximum(-edge - 5.0, 0.0) / 13.0) - 0.25 * ss(-30.0, -75.0, th)
    col = mix(col, c["band"] * (np.where(leg > 0, P["bands"]["L"], P["bands"]["R"]) * soot * flecks * (0.68 + 0.50 * ss(-0.30, 0.30, a)))[:, None], P["band_mix"] * band)
    wear = np.zeros(len(V))
    if ob.name.endswith((".Seams", ".Tab")):
        lg = "L" if ".L." in ob.name else "R"
        near = np.abs(TF.in_sleeve(lg, th, z)) < 8.0
        cap = np.abs(z - (P["strap"][lg] - 22.0)) < 6.0
        bound = near | (cap & (np.abs(th) < 90.0))
        if ob.name.endswith(".Seams"):
            col = mix(col * 1.25, c["bind"] * (0.75 + 0.5 * ss(-0.3, 0.3, vn(V, 14.0, 64)))[:, None], 0.62 * bound)
            wear = np.where(bound, 0.8, 0.4)
        else:
            col = c["tan"][None] * (0.62 * flecks * (0.75 + 0.35 * ss(-0.4, 0.4, vn(V, 19.0, 66))))[:, None]
    if not ob.name.endswith(".Seams"):
        E = np.array([tuple(q_.vertices) for q_ in ob.data.edges], int)
        F = [tuple(p.vertices) for p in ob.data.polygons]
        N = C.vertex_normals(V, F)
        lift = lambda it: ((V - C.smooth_field(V, E, iters=it, lam=0.5)) * N).sum(1)   # noqa: E731
        big, fine = C.smooth_field(lift(40)[:, None], E, iters=1, lam=0.5)[:, 0], lift(5)
        # dark in the hollows, pale on the thin crests only: a line, not a cloud
        col = col * (1.0 - P["crease"] * (1 - ss(-1.7, -0.2, big)))[:, None] * (1.0 - 0.45 * (1 - ss(-0.42, -0.10, fine)))[:, None]
        thin = ss(0.16, 0.42, fine) * (0.4 + 0.6 * ss(-0.3, 0.2, vn(V, 26.0, 35)))
        col = mix(col, np.maximum(c["worn"], col * 1.45), np.clip(P["crest"] * thin, 0, 1))
        wear = np.maximum(wear, thin)
    # dirt where dirt gathers: along the seams, under the bindings, and as dried mud at the hem
    low = (1 - ss(150.0, 235.0, z)) * ss(-0.15, 0.10, vn(V, 21.0, 71) + 0.5 * vn(V, 8.0, 72) + 0.45 * (1 - ss(150.0, 205.0, z)))
    col = mix(col, c["mud"], 0.55 * low)
    if ob.name.endswith(".Shell"):
        near = np.zeros(len(V))
        for sl, pts, w_, _h, _r in TF.SEAMS:
            if sl == "F":
                continue
            q_ = np.array(sorted(pts, key=lambda a_: a_[1]), float)
            t_ = np.interp(z, q_[:, 1], q_[:, 0])
            on = (leg == (1.0 if sl == "L" else -1.0)) & (z > q_[0, 1]) & (z < q_[-1, 1])
            d_ = np.abs((th - t_ + 180.0) % 360.0 - 180.0) * 1.3
            near = np.maximum(near, on * np.exp(-(np.maximum(d_ - w_ * 0.5, 0.0) / 6.0) ** 2))
        for lg, sg in (("L", 1.0), ("R", -1.0)):
            m = (leg == sg) & (z > 340.0) & (z < 640.0)
            d_ = np.where(m, -TF.in_sleeve(lg, th, z), 99.0)
            near = np.maximum(near, np.exp(-(np.maximum(d_ - 4.0, 0.0) / 8.0) ** 2) * m * (d_ > -2.0))
            near = np.maximum(near, 0.8 * np.exp(-(np.maximum(P["strap"][lg] - 26.0 - z, 0.0) / 5.0) ** 2) * (leg == sg) * (z < P["strap"][lg] - 20.0) * (z > 560.0))
        col = col * (1 - 0.62 * near * (0.65 + 0.35 * ss(-0.3, 0.3, vn(V, 15.0, 74))))[:, None]
        # the black slot over the hem's front tab and beside it
        for lg, sg in (("L", 1.0), ("R", -1.0)):
            t = TF.TABS[lg]
            du = np.abs(th - t["theta"]) - t["half"]
            hole = (leg == sg) * (1 - ss(2.0, 7.0, du)) * (1 - ss(t["top"] + 5.0, t["top"] + 10.0, z))
            col = col * (1 - 0.9 * hole)[:, None]
    if ob.name.endswith(".Tab"):
        lg = "L" if ".L." in ob.name else "R"
        t = TF.TABS[lg]
        rim = ss(t["top"] - 5.0, t["top"] - 1.0, z)
        col = mix(col, c["bind"], 0.7 * rim)
        wear = np.maximum(wear, rim)
    col = col * np.where(leg > 0, P["left"], 1.0)[:, None] * P["gain"]
    return np.column_stack([col, np.clip(wear, 0, 1)])


def write(ob, frame):
    me = ob.data
    a = me.attributes.get("cloth_paint")
    if a is not None:
        me.attributes.remove(a)
    a = me.attributes.new("cloth_paint", "FLOAT_COLOR", "POINT")
    a.data.foreach_set("color", colours(ob, frame).astype(np.float32).ravel())


def shade(mat):
    """The recipe's colour, gloss and sheen taken over by the painted attribute, and its normal sharpened (idempotent)."""
    P = PAINT
    t = mat.node_tree
    N, L = t.nodes, t.links
    p = next(n for n in N if n.type == "BSDF_PRINCIPLED")
    old = N.get("Paint.Bump")
    under = old.inputs["Normal"].links[0].from_socket if old and old.inputs["Normal"].links else \
        (p.inputs["Normal"].links[0].from_socket if p.inputs["Normal"].links and not old else None)
    keep = (under.node.name, under.name) if under else None
    for n in [n for n in N if n.name.startswith("Paint.")]:
        N.remove(n)

    def node(kind, name, **kw):
        n = N.new(kind)
        n.name = "Paint." + name
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def math(op, a, b, name, c=None, clamp=False):
        n = node("ShaderNodeMath", name, operation=op, use_clamp=clamp)
        for s, v in zip(n.inputs, (a, b) if c is None else (a, b, c)):
            if hasattr(v, "is_output"):
                L.new(v, s)
            else:
                s.default_value = v
        return n.outputs[0]

    def noise(name, mm, stretch=(1.0, 1.0, 1.0), detail=2.0, kind="FBM", dist=0.0):
        m = node("ShaderNodeVectorMath", name + ".S", operation="MULTIPLY")
        L.new(rest, m.inputs[0])
        m.inputs[1].default_value = tuple(1000.0 / mm * k for k in stretch)
        n = node("ShaderNodeTexNoise", name, noise_type=kind)
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value, n.inputs["Distortion"].default_value = 1.0, detail, dist
        L.new(m.outputs[0], n.inputs["Vector"])
        return n.outputs[0]

    def ramp(v, a, b, name):
        n = node("ShaderNodeMapRange", name, interpolation_type="SMOOTHSTEP")
        L.new(v, n.inputs["Value"])
        n.inputs["From Min"].default_value, n.inputs["From Max"].default_value = a, b
        return n.outputs[0]
    at = node("ShaderNodeAttribute", "Attr", attribute_name="cloth_paint")
    rest = node("ShaderNodeAttribute", "Rest", attribute_name="rest_pos").outputs["Vector"]
    # slubs: short thick threads both ways, a grain at twice the picture's pixels, never long enough to smear
    warp, weft = noise("Warp", 2.4, (1.0, 1.0, 0.22), 1.0), noise("Weft", 2.6, (0.26, 0.26, 1.0), 1.0)
    grain = noise("Grain", 1.5, detail=1.0)
    slub = math("ADD", math("ADD", warp, weft, "SlubA"), math("MULTIPLY", grain, 0.8, "GrainK"), "Slub")        # mean about 1.4
    f1 = math("MULTIPLY_ADD", math("ADD", slub, -1.4, "Slub0"), 2.4 * P["slub"], "SlubF", 1.0)
    stain = math("MULTIPLY_ADD", noise("Stain", 9.0, detail=3.0), 0.5, "StainF", 0.75)
    ao = node("ShaderNodeAmbientOcclusion", "AO", samples=8)
    ao.inputs["Distance"].default_value = 0.014
    cav = math("MULTIPLY_ADD", ao.outputs["AO"], 0.8, "Cav", 0.2)
    sc = node("ShaderNodeVectorMath", "Scale", operation="SCALE")
    L.new(at.outputs["Color"], sc.inputs[0])
    L.new(math("MULTIPLY", math("MULTIPLY", f1, stain, "Fine0"), cav, "Fine"), sc.inputs["Scale"])
    # frays and rubbed specks: small pale flecks, thick on the worn places, a few anywhere
    fleck = ramp(noise("Fleck", 3.4, (1.0, 1.0, 0.55), 2.0), 0.63, 0.72, "FleckR")
    where = math("MULTIPLY_ADD", at.outputs["Alpha"], 0.9, "FleckW", 0.02)
    fl = math("MULTIPLY", math("MULTIPLY", fleck, where, "Fleck1"), P["fray"], "Fleck2", clamp=True)
    mx = node("ShaderNodeMix", "Fray", data_type="RGBA")
    L.new(fl, mx.inputs[0])
    L.new(sc.outputs[0], mx.inputs[6])
    mx.inputs[7].default_value = (.175, .150, .115, 1.0)
    # creases: a few hard broken lines over the modelled folds, then the slubs
    ridge = math("MULTIPLY_ADD", noise("Crease", 46.0, (1.0, 1.0, 1.7), 1.0, dist=0.6), 2.0, "Cr0", -1.0)
    ridge = math("SUBTRACT", 1.0, math("MINIMUM", math("MULTIPLY", math("ABSOLUTE", ridge, 0.0, "Cr1"), 7.0, "Cr2"), 1.0, "Cr2b"), "Cr3")
    gate = ramp(noise("CreaseG", 70.0), 0.48, 0.56, "CrG")
    h = math("MULTIPLY", math("MULTIPLY", ridge, gate, "Cr4"), 0.25, "Cr5")
    h = math("ADD", h, math("MULTIPLY", slub, 0.16, "SlubH"), "H1")
    bp = node("ShaderNodeBump", "Bump")
    bp.inputs["Strength"].default_value, bp.inputs["Distance"].default_value = 1.0, 0.001 * P["bump"]
    L.new(h, bp.inputs["Height"])
    if keep:
        L.new(N[keep[0]].outputs[keep[1]], bp.inputs["Normal"])
    for s in ("Base Color", "Roughness", "Specular IOR Level", "Sheen Weight", "Coat Weight", "Normal"):
        for l in list(p.inputs[s].links):
            L.remove(l)
    L.new(mx.outputs[2], p.inputs["Base Color"])
    L.new(math("MULTIPLY_ADD", at.outputs["Alpha"], P["rough_worn"] - P["rough"], "Rough", P["rough"]), p.inputs["Roughness"])
    p.inputs["Specular IOR Level"].default_value = P["spec"]
    p.inputs["Sheen Weight"].default_value = p.inputs["Coat Weight"].default_value = 0.0
    L.new(bp.outputs[0], p.inputs["Normal"])


def apply(objs, frame):
    mats = set()
    for ob in objs:
        if ob.name.endswith(".Stitches"):
            continue
        write(ob, frame)
        mats |= {m for m in ob.data.materials if m is not None and m.name == "Trousers.Mat.Camo"}
    for m in mats:
        shade(m)
