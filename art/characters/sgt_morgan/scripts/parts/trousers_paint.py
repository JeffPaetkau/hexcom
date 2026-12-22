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
PAINT = {"black": (.0112, .0102, .0093), "brown": (.0250, .0218, .0180), "grey": (.043, .0385, .0325),
         "tan": (.120, .1055, .0885), "band": (.183, .151, .121), "worn": (.074, .065, .053), "bind": (.142, .117, .091),
         "mud": (.054, .046, .037), "patch_mm": 118.0, "grey_from": 0.30, "crease": 0.52, "crest": 0.56, "panel": 0.90,
         "band_mix": 0.96, "dirt": 0.60, "left": 0.86, "gain": 1.0,
         # the cloth between two seams is its own piece, cut and faded apart: (inner, front, outer, back) gain and tint (r, b)
         "pieces": {"R": ((2.0, 0.92, 1.06), (1.0, 1.0, 1.0), (1.35, 1.03, 0.97), (0.9, 1.0, 1.0)),
                    "L": ((0.68, 0.93, 1.10), (1.0, 1.0, 1.0), (2.5, 0.80, 1.32), (0.9, 1.0, 1.0))},
         "rough": 0.96, "rough_worn": 0.88, "spec": 0.16, "slub": 0.22, "fray": 0.45, "bump": 1.9}


def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def colours(ob, frame):
    """(n, 4) linear RGB + wear for the object's vertices (rest pose, mm)."""
    P = PAINT
    V = np.array([tuple(v.co) for v in ob.data.vertices]) * 1000.0
    z = V[:, 2]
    th, leg = frame(V)
    vn = TF.value_noise
    c = {k: np.array(P[k]) for k in ("black", "brown", "grey", "tan", "band", "worn", "bind", "mud")}
    mix = lambda A, B, m: A * (1 - m[:, None]) + B * m[:, None]   # noqa: E731
    # the print: broad patches with torn edges, leaning, brown on black, a few tan-grey ones over both
    q = V + 24.0 * np.column_stack([vn(V, 70.0, 51), vn(V, 70.0, 52), vn(V, 70.0, 53)])
    q = q * np.array([1.0, 1.0, 1.5]) + np.array([0.35, 0.0, 0.0]) * z[:, None]
    e = 0.30 * vn(V, 17.0, 54)
    a = vn(q, P["patch_mm"], 55) + 0.45 * vn(q, P["patch_mm"] / 2.4, 56) + e
    b = vn(q + 300.0, P["patch_mm"] * 0.8, 57) + 0.4 * vn(q, P["patch_mm"] / 3.0, 58) + e
    col = np.repeat(c["black"][None], len(V), 0)
    col = mix(col, c["brown"], ss(-0.10, 0.04, a))
    col = mix(col, c["grey"], 0.85 * ss(P["grey_from"], P["grey_from"] + 0.12, b))
    # the pieces between the seams, each a shade of its own
    below = 1 - ss(396.0, 470.0, z)
    for lg, sg in (("L", 1.0), ("R", -1.0)):
        inn, fro, out, bac = P["pieces"][lg]
        for (g, r_, b_), m in ((inn, (th > -101) & (th <= -15)), (out, (th > 37) & (th <= 115)), (bac, (th > 115) | (th <= -101))):
            k = m * (leg == sg) * (0.35 + 0.65 * below)
            col = col * (1 + (np.array([g * r_, g, g * b_]) - 1)[None] * k[:, None])
    # the worn tan cloth: the shin's front panel, and the band of the thigh above the pad
    dirt = 1.0 - P["dirt"] * ss(-0.05, 0.55, vn(V, 38.0, 61) + 0.5 * vn(V, 13.0, 62))
    spots = 1.0 - 0.55 * ss(0.45, 0.62, vn(V, 9.0, 63))
    panel = ss(-19.0, -14.0, th) * (1 - ss(34.0, 39.0, th)) * (1 - ss(392.0, 402.0, z))
    band = ss(590.0, 608.0, z) * (1 - ss(700.0, 716.0, z)) * ss(-112.0, -78.0, th) * (1 - ss(80.0, 112.0, th))
    col = mix(col, c["tan"] * (dirt * spots)[:, None], P["panel"] * panel * (0.7 + 0.3 * ss(-0.4, 0.3, a)))
    col = mix(col, c["band"] * (dirt * spots)[:, None], P["band_mix"] * band * (0.75 + 0.25 * ss(-0.4, 0.2, a)))
    shine = np.zeros(len(V))
    if ob.name.endswith((".Seams", ".Tab")):
        # seams sit a little paler than the cloth; the knee sleeve's binding and the tab are worn tan
        side = "L" if ".L." in ob.name else "R"
        col = mix(col, c["worn"], 0.10 + 0.22 * ss(-0.2, 0.5, vn(V, 21.0, 64)))
        if ob.name.endswith(".Seams"):
            col = mix(col, c["bind"] * dirt[:, None], 0.8 * ((np.abs(TF.in_sleeve(side, th, z)) < 7.0) & (z < 480.0)))
        else:
            col = mix(col, c["tan"] * (dirt ** 1.3 * spots)[:, None], np.full(len(V), 0.7))
    if not ob.name.endswith(".Seams"):
        E = np.array([tuple(q_.vertices) for q_ in ob.data.edges], int)
        F = [tuple(p.vertices) for p in ob.data.polygons]
        N = C.vertex_normals(V, F)
        lift = lambda it: ((V - C.smooth_field(V, E, iters=it, lam=0.5)) * N).sum(1)   # noqa: E731
        big, fine = C.smooth_field(lift(40)[:, None], E, iters=2, lam=0.5)[:, 0], lift(6)
        col = col * (1.0 - P["crease"] * (1 - ss(-1.6, 0.4, big)))[:, None]
        wear = 0.35 + 0.65 * ss(-0.35, 0.45, vn(V, 31.0, 35))
        crest = ss(0.7, 2.4, big) * wear
        thin = ss(0.10, 0.34, fine) * wear
        col = mix(col, np.maximum(c["worn"], col * 1.35), np.clip(P["crest"] * np.maximum(crest, thin), 0, 1))
        shine = np.clip(thin * 0.8 + crest * 0.45, 0, 1)
    # dirt: dried mud toward the hems, thrown up in splashes, and the dark line that gathers along each seam
    low = (1 - ss(165.0, 330.0, z)) * ss(-0.35, 0.35, vn(V, 44.0, 71) + 0.6 * vn(V, 12.0, 72) + 0.5 * (1 - ss(165.0, 230.0, z)))
    col = mix(col, c["mud"] * (0.7 + 0.5 * ss(-0.3, 0.4, vn(V, 17.0, 73)))[:, None], 0.62 * low)
    if ob.name.endswith(".Shell"):
        near = np.zeros(len(V))
        for sl, pts, w_, _h, _r in TF.SEAMS:
            if sl == "F":
                continue
            q_ = np.array(sorted(pts, key=lambda a_: a_[1]), float)
            t_ = np.interp(z, q_[:, 1], q_[:, 0])
            on = (leg == (1.0 if sl == "L" else -1.0)) & (z > q_[0, 1]) & (z < q_[-1, 1])
            d_ = np.abs((th - t_ + 180.0) % 360.0 - 180.0) * 1.3
            near = np.maximum(near, on * np.exp(-((d_ - w_ * 0.5) / 5.0) ** 2))
        col = col * (1 - 0.55 * near * (0.6 + 0.4 * ss(-0.4, 0.4, vn(V, 26.0, 74))))[:, None]
        # the black slot round the hem's front tab: over it, beside it and under its lower edge
        for lg, sg in (("L", 1.0), ("R", -1.0)):
            t = TF.TABS[lg]
            du = np.abs(th - t["theta"]) - t["half"]
            hole = (leg == sg) * (1 - ss(2.0, 9.0, du)) * (1 - ss(t["top"] + 11.0, t["top"] + 17.0, z))
            col = col * (1 - 0.9 * hole)[:, None]
    if ob.name.endswith(".Tab"):
        lg = "L" if ".L." in ob.name else "R"
        t = TF.TABS[lg]
        rim = np.maximum(ss(t["top"] - 7.0, t["top"] - 1.0, z), ss(t["half"] - 5.0, t["half"] - 1.0, np.abs(th - t["theta"])))
        col = mix(col, c["bind"], 0.6 * rim)
        shine = np.maximum(shine, rim)
    if ob.name.endswith(".Seams"):
        shine = np.maximum(shine, 0.55)
    col = col * np.where(leg > 0, P["left"], 1.0)[:, None] * P["gain"]
    return np.column_stack([col, shine])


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
    # slubs: thick threads running down and across the leg, long enough to show at two millimetres a pixel
    warp, weft = noise("Warp", 4.6, (1.0, 1.0, 0.10), 1.0), noise("Weft", 5.2, (0.16, 0.16, 1.0), 1.0)
    grain = noise("Grain", 1.5, detail=1.0)
    slub = math("ADD", math("ADD", warp, weft, "SlubA"), math("MULTIPLY", grain, 0.8, "GrainK"), "Slub")        # mean about 1.4
    f1 = math("MULTIPLY_ADD", math("ADD", slub, -1.4, "Slub0"), 2.4 * P["slub"], "SlubF", 1.0)
    stain = math("MULTIPLY_ADD", noise("Stain", 15.0, detail=4.0), 1.5, "StainF", 0.25)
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
    # creases: broken ridges at two sizes over the modelled folds, then the slubs themselves
    ridge = math("MULTIPLY_ADD", noise("Crease", 34.0, (1.0, 1.0, 1.5), 2.0, dist=0.5), 2.0, "Cr0", -1.0)
    ridge = math("SUBTRACT", 1.0, math("POWER", math("ABSOLUTE", ridge, 0.0, "Cr1"), 0.55, "Cr2"), "Cr3")
    small = math("MULTIPLY_ADD", noise("Crease2", 15.0, (1.0, 1.0, 1.4), 1.0, dist=0.4), 2.0, "Cs0", -1.0)
    small = math("SUBTRACT", 1.0, math("POWER", math("ABSOLUTE", small, 0.0, "Cs1"), 0.6, "Cs2"), "Cs3")
    gate = ramp(noise("CreaseG", 60.0), 0.42, 0.58, "CrG")
    h = math("ADD", math("MULTIPLY", math("MULTIPLY", ridge, gate, "Cr4"), 1.5, "Cr5"), math("MULTIPLY", small, 0.45, "Cs4"), "H0")
    h = math("ADD", h, math("MULTIPLY", slub, 0.22, "SlubH"), "H1")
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
