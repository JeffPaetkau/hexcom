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
PAINT = {"cloth": (.0345, .0313, .0277), "tan": (.130, .1105, .0890), "band": (.262, .215, .165), "worn": (.088, .076, .061),
         "bind": (.120, .098, .074), "mud": (.052, .044, .035), "stud": (.17, .145, .115), "patch_mm": 105.0, "print_dark": 0.74,
         "print_pale": 1.32, "dirt_dark": 0.48, "crease": 0.62, "crest": 0.55, "panel": 0.95, "band_mix": 0.97, "left": 0.92,
         "gain": 1.0, "thigh": {"R": 1.65, "L": 1.75}, "strap": {"R": 712.0, "L": 662.0},
         # the cloth between two seams is its own piece, cut and faded apart: (inner, front, outer, back) gain and tint (r, b)
         "pieces": {"R": ((2.00, 1.01, 0.98), (1.0, 1.0, 1.0), (1.55, 1.02, 0.97), (0.9, 1.0, 1.0)),
                    "L": ((2.25, 0.96, 1.05), (1.0, 1.0, 1.0), (1.90, 0.90, 1.20), (0.9, 1.0, 1.0))},
         "bands": {"R": 1.06, "L": 1.0},          # the right one stands in the leg rig's shadow; no leg is painted over 15 % apart
         "rough": 1.0, "rough_worn": 0.95, "spec": 0.05, "slub": 0.16, "fray": 0.5, "bump": 1.0}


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
    c = {k: np.array(P[k]) for k in ("cloth", "tan", "band", "worn", "bind", "mud", "stud")}
    mix = lambda A, B, m: A * (1 - np.asarray(m)[:, None]) + B * np.asarray(m)[:, None]   # noqa: E731
    side = np.where(leg > 0, "L", "R")
    if ob.name.endswith(".Studs"):
        return np.column_stack([np.repeat(c["stud"][None], len(V), 0) * (0.8 + 0.5 * ss(-0.5, 0.5, vn(V, 5.0, 81)))[:, None], np.full(len(V), 0.9)]), np.zeros(len(V))
    # the plain cloth; its print and its dirt are drawn in the shader, where their edges can be sharp (round 19)
    col = np.repeat(c["cloth"][None], len(V), 0)
    zone = np.zeros(len(V))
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
    panel = ss(-17.0, -14.5, th) * (1 - ss(35.0, 37.5, th)) * (1 - ss(376.0, 384.0, z))
    top = np.where(leg > 0, P["strap"]["L"], P["strap"]["R"])
    band = (z > 540.0) * (1 - ss(-4.0, 4.0, z - top)) * ss(-86.0, -46.0, th + 9.0 * vn(V, 17.0, 68)) * (1 - ss(88.0, 114.0, th))      # the drawn inside of the knee is charcoal
    edge = np.where(leg > 0, TF.in_sleeve("L", th, z), TF.in_sleeve("R", th, z))
    soot = 1.0 - 0.40 * np.exp(-np.maximum(-edge - 4.0, 0.0) / 9.0) - 0.22 * ss(-35.0, -80.0, th)
    col = mix(col, c["tan"][None] * np.ones((len(V), 1)), P["panel"] * panel)
    col = mix(col, c["band"] * (np.where(leg > 0, P["bands"]["L"], P["bands"]["R"]) * soot)[:, None], P["band_mix"] * band)
    zone = np.maximum(panel, band)
    wear = np.zeros(len(V))
    if ob.name.endswith((".Seams", ".Tab")):
        lg = "L" if ".L." in ob.name else "R"
        near = np.abs(TF.in_sleeve(lg, th, z)) < 8.0
        cap = np.abs(z - (P["strap"][lg] - 22.0)) < 6.0
        bound = near | (cap & (np.abs(th) < 90.0))
        if ob.name.endswith(".Seams"):
            # dark, and rubbed pale only in places
            rub = ss(0.02, 0.30, vn(V, 24.0, 64) + 0.5 * vn(V, 7.0, 67))
            col = mix(col * (0.85 + 0.35 * rub)[:, None], c["bind"][None] * np.ones((len(V), 1)), bound * (0.34 + 0.50 * rub))
            wear = 0.15 + 0.75 * rub * np.where(bound, 1.0, 0.6)
        else:
            col = np.repeat(c["tan"][None] * 0.72, len(V), 0)
            zone = np.ones(len(V))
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
    return np.column_stack([col, np.clip(wear, 0, 1)]), zone


def write(ob, frame):
    me = ob.data
    col, zone = colours(ob, frame)
    for nm, kind, field, val in (("cloth_paint", "FLOAT_COLOR", "color", col), ("cloth_zone", "FLOAT", "value", zone)):
        a = me.attributes.get(nm)
        if a is not None:
            me.attributes.remove(a)
        me.attributes.new(nm, kind, "POINT").data.foreach_set(field, np.asarray(val, np.float32).ravel())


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
    stain = math("MULTIPLY_ADD", noise("Stain", 7.0, detail=3.0), 0.5, "StainF", 0.75)
    # the print: torn-edged patches of near-black and grey-brown, low in contrast; on the tan cloth and over it the dirt, in the
    # same torn shapes but smaller, near-black at the seams' side of each patch
    zone = node("ShaderNodeAttribute", "Zone", attribute_name="cloth_zone").outputs["Fac"]
    pr = noise("Print", P["patch_mm"], (1.0, 1.0, 1.35), 7.0, dist=0.35)
    pr2 = noise("Print2", P["patch_mm"] * 0.62, (1.2, 1.0, 1.2), 7.0, dist=0.35)
    dark, pale = ramp(pr, 0.505, 0.485, "PrD"), ramp(pr2, 0.565, 0.580, "PrP")
    f_print = math("MULTIPLY", math("MULTIPLY_ADD", dark, P["print_dark"] - 1.0, "PrF1", 1.0), math("MULTIPLY_ADD", pale, P["print_pale"] - 1.0, "PrF2", 1.0), "PrF")
    dirt = ramp(noise("Dirt", 52.0, (1.0, 1.0, 1.2), 9.0, dist=0.5), 0.545, 0.566, "DirtR")
    spots = ramp(noise("Spots", 10.0, detail=5.0, dist=0.3), 0.62, 0.64, "SpotR")
    grub = math("MAXIMUM", dirt, math("MULTIPLY", spots, 0.8, "Sp1"), "Grub")
    f_dirt = math("MULTIPLY_ADD", math("MULTIPLY", grub, zone, "GrubZ"), P["dirt_dark"] - 1.0, "DirtF", 1.0)
    f_print = math("MULTIPLY", f_print, f_dirt, "PrDF")
    ao = node("ShaderNodeAmbientOcclusion", "AO", samples=8)
    ao.inputs["Distance"].default_value = 0.014
    cav = math("MULTIPLY_ADD", ao.outputs["AO"], 0.8, "Cav", 0.2)
    sc = node("ShaderNodeVectorMath", "Scale", operation="SCALE")
    L.new(at.outputs["Color"], sc.inputs[0])
    L.new(math("MULTIPLY", math("MULTIPLY", math("MULTIPLY", f1, stain, "Fine0"), cav, "Fine1"), f_print, "Fine"), sc.inputs["Scale"])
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
    h = math("ADD", h, math("MULTIPLY", slub, 0.34, "SlubH"), "H1")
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
    if "Diffuse Roughness" in p.inputs:                    # rough cloth scatters back: no satin roll-off on the folds
        p.inputs["Diffuse Roughness"].default_value = 1.0


def apply(objs, frame):
    mats = set()
    for ob in objs:
        if ob.name.endswith(".Stitches"):
            continue
        write(ob, frame)
        mats |= {m for m in ob.data.materials if m is not None and m.name == "Trousers.Mat.Camo"}
    for m in mats:
        shade(m)
