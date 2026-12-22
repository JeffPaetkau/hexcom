"""The trousers' cloth, painted per vertex (round 16, 2026-12-22; trousers.md section 13): the print (near-black and dark brown
patches, a few tan-grey), the worn tan panels over and under the knee pads, grime in the creases, wear on the crests. The
library's recipe (NYCO.Ripstop.Camo) keeps its weave, ripstop and roughness; its base colour is replaced by the attribute
`cloth_paint` (linear RGB; alpha = how rubbed the crest is, which lowers the roughness into a small glint), broken up by fine
noise and darkened in cavities. A dust mask could only add tan to one flat colour, which left the print and grime out.

apply(objects, frame): frame(V) -> (theta, leg +1/-1) as trousers.leg_angles. materials.get() rebuilds the tree without this:
call shade() after it.
"""
import numpy as np

import common as C
import trousers_folds as TF

# The levels come from the hangar still: the cloth rendered in one grey under each lamp, the drawing's luminance divided by it
# (trousers.md section 13). `left` is the one difference between the legs, for a Key that favours the left one.
PAINT = {"black": (.0058, .0052, .0048), "brown": (.0225, .0170, .0122), "grey": (.058, .047, .035),
         "tan": (.122, .094, .064), "band": (.185, .142, .094), "worn": (.145, .115, .081), "bind": (.145, .113, .078),
         "patch_mm": 118.0, "grey_from": 0.30, "crease": 0.80, "crest": 0.68, "glint": 0.65, "panel": 0.85, "band_mix": 0.95,
         "dirt": 0.6, "left": 0.86, "gain": 1.0}


def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def colours(ob, frame):
    """(n, 4) linear RGB + shine for the object's vertices (rest pose, mm)."""
    P = PAINT
    V = np.array([tuple(v.co) for v in ob.data.vertices]) * 1000.0
    z = V[:, 2]
    th, leg = frame(V)
    vn = TF.value_noise
    c = {k: np.array(P[k]) for k in ("black", "brown", "grey", "tan", "band", "worn", "bind")}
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
        col = mix(col, np.maximum(c["worn"], col * 1.5), np.clip(P["crest"] * np.maximum(crest, thin), 0, 1))
        shine = P["glint"] * np.clip(thin * 0.8 + crest * 0.45, 0, 1)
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
    """The recipe's base colour and roughness taken over by the painted attribute (idempotent)."""
    t = mat.node_tree
    N, L = t.nodes, t.links
    for n in [n for n in N if n.name.startswith("Paint.")]:
        N.remove(n)
    p = next(n for n in N if n.type == "BSDF_PRINCIPLED")

    def node(kind, name, **kw):
        n = N.new(kind)
        n.name = "Paint." + name
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def math(op, a, b, name):
        n = node("ShaderNodeMath", name, operation=op)
        for s, v in zip(n.inputs, (a, b)):
            if hasattr(v, "is_output"):
                L.new(v, s)
            else:
                s.default_value = v
        return n.outputs[0]
    at = node("ShaderNodeAttribute", "Attr", attribute_name="cloth_paint")
    tc = node("ShaderNodeAttribute", "Rest", attribute_name="rest_pos").outputs["Vector"]
    f = 1.0
    for i, (mm, amt) in enumerate(((11.0, 0.55), (3.2, 0.40))):
        n = node("ShaderNodeTexNoise", f"Noise{i}")
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = 1000.0 / mm, 3.0
        L.new(tc, n.inputs["Vector"])
        m = math("MULTIPLY_ADD", n.outputs[0], 2.0 * amt, f"Mot{i}")
        m.node.inputs[2].default_value = 1.0 - amt
        f = m if i == 0 else math("MULTIPLY", f, m, f"Mul{i}")
    ao = node("ShaderNodeAmbientOcclusion", "AO", samples=8)
    ao.inputs["Distance"].default_value = 0.014
    k = math("MULTIPLY_ADD", ao.outputs["AO"], 0.75, "Cav")
    k.node.inputs[2].default_value = 0.25
    sc = node("ShaderNodeVectorMath", "Scale", operation="SCALE")
    L.new(at.outputs["Color"], sc.inputs[0])
    L.new(math("MULTIPLY", f, k, "Fine"), sc.inputs["Scale"])
    for s in ("Base Color", "Roughness"):
        for l in list(p.inputs[s].links):
            L.remove(l)
    L.new(sc.outputs[0], p.inputs["Base Color"])
    r = math("MULTIPLY_ADD", at.outputs["Alpha"], -0.36, "Rough")
    r.node.inputs[2].default_value = 0.80
    L.new(r, p.inputs["Roughness"])


def apply(objs, frame):
    mats = set()
    for ob in objs:
        if ob.name.endswith(".Stitches"):
            continue
        write(ob, frame)
        mats |= {m for m in ob.data.materials if m is not None and m.name == "Trousers.Mat.Camo"}
    for m in mats:
        shade(m)
