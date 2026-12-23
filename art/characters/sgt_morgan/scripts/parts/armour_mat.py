"""The arms' and knees' own materials (2026-12-22; armour.md section 15): dark gunmetal paint worn through a tan undercoat to
steel, driven by what plate_kit writes on every vertex (ed: mm from an edge, crease or slot / 20; al: mm along the edge; cav:
depth under the neighbours, 1 in a slot) and by each object's own random offset, so no two plates wear alike. Node trees
through lib.mat_core, as carrier_mat; the cloth comes from carrier_mat.fabric.
"""
from lib import mat_core as K, mat_catalogue as C
import carrier_mat as CM


def lin(h):
    return C.hex_to_linear(h)


def plate(mat, albedo="#4a4748", under="#a88a64", steel="#8d8c8a", bright="#dccdb0", dirt="#0a0807", rough=0.47, value=1.0, edge_w=1.0,
          edge_mm=2.4, scratch=1.0, chips=1.0, grime=1.0, spec=0.50, img=None, paint=0.0, metal=0.06, cont=0.0, low=None, rub=None, pit=0.0, scuff=0.0,
          expose=0.0, mottle=0.0, hair=0.10, soot=0.0, gloss=0.0, cloud=1.0, nicks=0.0):
    """One worn dark metal: a single grey-brown (never two hues side by side: that read as mottling), broad soft dirt that only
    darkens it, a fine tight grain, and sharp narrow wear on edges and corners. paint: the light and dark of the wear read off
    the reference (armour_paint), its hue left out."""
    nb = K.new_tree(mat)
    M, S = nb.math, nb.smoothstep
    rnd = nb.node("ShaderNodeObjectInfo").outputs["Random"]
    off = nb.combine(M("MULTIPLY", rnd, 3.7), M("MULTIPLY", rnd, 9.1), M("MULTIPLY", rnd, 5.3))
    uv = nb.vmath("ADD", nb.uv("UV.Real"), off)
    ed = M("MULTIPLY", nb.attr("ed"), 20.0)
    cav = nb.attr("cav")
    corner = M("SUBTRACT", 1.0, S(M("MULTIPLY", nb.attr("cor"), 60.0), 5.0, 26.0))          # 1 at a corner, 0 beyond 26 mm
    n0 = nb.noise_signed(uv, 9.0, 3.0, 0.55)             # 110 mm
    n1 = nb.noise_signed(uv, 30.0, 4.0, 0.62)            # 33 mm
    n2 = nb.noise_signed(uv, 120.0, 4.0, 0.66)           # 8 mm
    n3 = nb.noise_signed(uv, 520.0, 3.0, 0.62)           # 2 mm
    streak = nb.noise_signed(nb.vmath("MULTIPLY", uv, (210.0, 12.0, 1.0)), 1.0, 3.0, 0.6)
    tone = M("ADD", 1.0, M("MULTIPLY", M("ADD", M("MULTIPLY", n2, 0.10), M("ADD", M("MULTIPLY", streak, 0.12), M("MULTIPLY", n3, 0.08))), value))
    col = nb.vmath("SCALE", lin(albedo), scale=tone)
    if img is not None and paint > 0:
        pt = K.image_node(nb, img, nb.uv("UV.Paint"), interpolation="Cubic")
        pt.extension = "EXTEND"
        bw = M("MULTIPLY", nb.node("ShaderNodeRGBToBW", inputs={"Color": pt.outputs["Color"]}).outputs[0], 2.0)
        col = nb.vmath("SCALE", col, scale=M("ADD", 1.0 - paint, M("MULTIPLY", bw, paint)))
    def rot(a):
        return nb.node("ShaderNodeVectorRotate", rotation_type="Z_AXIS", inputs={"Vector": uv, "Angle": M("ADD", a, M("MULTIPLY", rnd, 1.1))}).outputs[0]

    # dirt: broad and soft, darker toward the plate's middle distances, never lighter than the metal
    broad = S(M("ADD", M("MULTIPLY", n0, 0.8), M("ADD", M("MULTIPLY", n1, 0.55), M("MULTIPLY", streak, 0.25))), -0.55, 1.0)
    col = nb.mix(M("MULTIPLY", broad, 0.50 * grime * cloud), col, lin(dirt))
    if low is not None:                                                     # the lower end rubbed pale: (from, to, share), in parts of its length
        v = nb.attr("down")
        w = S(M("ADD", v, M("ADD", M("MULTIPLY", n2, 0.03), M("MULTIPLY", n3, 0.02))), low[0], low[1])
        col = nb.mix(M("MULTIPLY", w, low[2]), col, lin(under))
    if mottle > 0:                                                          # an uneven skin: small dark patches of worn-in dirt, no paler than the metal
        w = S(M("ADD", M("MULTIPLY", nb.noise_signed(uv, 85.0, 5.0, 0.70), 0.9), M("ADD", M("MULTIPLY", n1, 0.20), M("MULTIPLY", n3, 0.40))), -0.40, 0.65)
        col = nb.mix(M("MULTIPLY", w, 0.50 * mottle), col, lin(dirt))
    if rub is not None:                                                     # handled edges: a warm brown worn in broad and soft from the rim
        w = M("MULTIPLY", M("SUBTRACT", 1.0, S(M("ADD", ed, M("MULTIPLY", n2, 3.0)), 1.5, 15.0)), S(M("ADD", n1, M("MULTIPLY", n2, 0.6)), -0.7, 0.5))
        w = M("MAXIMUM", w, M("MULTIPLY", S(M("ADD", n0, M("ADD", M("MULTIPLY", n1, 0.7), M("MULTIPLY", n2, 0.4))), 0.1, 1.0), 0.6 * cloud))
        col = nb.mix(M("MULTIPLY", w, rub[1]), col, lin(rub[0]))
    if scuff > 0:                                                           # broad drags along the plate, dark, with a paler one beside
        q = nb.vmath("MULTIPLY", rot(0.12), (85.0, 15.0, 1.0))
        a = M("ADD", nb.noise_signed(q, 1.0, 3.0, 0.62), M("ADD", M("MULTIPLY", n2, 0.45), M("MULTIPLY", streak, 0.3)))
        b = M("ADD", nb.noise_signed(nb.vmath("ADD", q, (7.3, 1.9, 0.0)), 1.0, 3.0, 0.62), M("MULTIPLY", n2, 0.45))
        col = nb.mix(M("MULTIPLY", S(b, 0.30, 0.75), 0.30 * scuff), col, lin(under))
        col = nb.mix(M("MULTIPLY", S(a, 0.22, 0.62), 0.55 * scuff), col, lin(dirt))
    ph = 0.0
    if pit > 0:                                                             # pits and scars: dark, close, low in contrast; a few flaked patches
        a = M("ADD", M("MULTIPLY", nb.noise_signed(uv, 68.0, 5.0, 0.68), 0.85), M("MULTIPLY", n3, 0.35))
        ph = M("MULTIPLY", S(a, 0.30, 0.62), S(M("ADD", n1, M("MULTIPLY", n0, 0.5)), -0.6, 0.3))
        flake = S(M("ADD", nb.noise_signed(uv, 17.0, 3.0, 0.5), M("MULTIPLY", n2, 0.12)), 0.42, 0.56)
        col = nb.mix(M("MULTIPLY", flake, 0.08 * pit), col, lin(under))
        col = nb.mix(M("MULTIPLY", ph, 0.66 * pit), col, lin(dirt))
        ph = M("MULTIPLY", ph, pit)
    # scratches: few, straight, thin
    fine = None
    for k, (a, sx, sy, lo) in enumerate(((0.35, 760.0, 24.0, 0.80), (-0.75, 680.0, 30.0, 0.84))):
        q = nb.vmath("ADD", nb.vmath("MULTIPLY", rot(a), (sx, sy, 1.0)), (13.0 * k, 7.0 * k, 0.0))
        f = S(nb.noise_signed(q, 1.0, 1.0, 0.4), lo, lo + 0.10)
        fine = f if fine is None else M("MAXIMUM", fine, f)
    open_ = M("SUBTRACT", 1.0, M("MULTIPLY", cav, 0.95), clamp=True)
    fine = M("MULTIPLY", fine, S(M("ADD", n1, M("MULTIPLY", n2, 0.5)), 0.15, 0.7))          # in a few places only
    fine = M("MULTIPLY", fine, M("ADD", hair, M("MULTIPLY", corner, 1.0 - hair)))
    col = nb.mix(M("MULTIPLY", M("MULTIPLY", fine, open_), 0.30 * scratch), col, lin(under))
    if nicks > 0:                                                           # small sharp chips on the open face, a few together
        q = M("ADD", nb.noise_signed(uv, 260.0, 2.0, 0.5), M("MULTIPLY", n3, 0.25))
        w = M("MULTIPLY", M("MULTIPLY", S(q, 1.02, 1.08), S(M("ADD", nb.noise_signed(uv, 24.0, 2.0, 0.5), M("MULTIPLY", corner, 0.45)), 0.12, 0.40)), open_)
        col = nb.mix(M("MULTIPLY", w, 0.45 * nicks), col, lin(under))
        ph = M("MAXIMUM", ph, M("MULTIPLY", w, 0.8)) if pit > 0 else M("MULTIPLY", w, 0.8)
    # wear: only at edges and corners. A nick is where the noise and the edge meet; the lip itself polished in runs
    near = M("SUBTRACT", 1.0, S(ed, 0.3, 5.0))
    c = M("ADD", M("MULTIPLY", n2, 0.60), M("ADD", M("MULTIPLY", n3, 0.55), M("ADD", M("MULTIPLY", n1, 0.40), M("ADD", M("MULTIPLY", near, 0.42), M("MULTIPLY", corner, 0.42)))))
    chip = M("MULTIPLY", M("MULTIPLY", S(c, 1.30 - 0.12 * chips, 1.36 - 0.12 * chips), S(near, 0.02, 0.25)), open_)
    run = S(M("ADD", n1, M("ADD", M("MULTIPLY", n0, 0.6), M("MULTIPLY", n2, 0.35))), -0.45 - cont, 0.15 - cont)
    e = M("MULTIPLY", M("MULTIPLY", M("SUBTRACT", 1.0, S(ed, 0.55 * edge_mm, 0.80 * edge_mm)), run), open_)
    lip = M("MULTIPLY", M("MULTIPLY", M("SUBTRACT", 1.0, S(ed, 0.4, 1.0)), S(M("ADD", n1, M("ADD", M("MULTIPLY", n2, 0.7), M("MULTIPLY", corner, 0.5))), -0.15 - cont, 0.45 - cont)), open_)
    if expose > 0:                                                          # bare only where it is knocked: the corners, and a few short runs between
        bare = M("MAXIMUM", M("SUBTRACT", 1.0, S(M("ADD", M("MULTIPLY", nb.attr("cor"), 60.0), M("MULTIPLY", n2, 6.0)), 3.0, 17.0)),
                 M("MULTIPLY", S(M("ADD", n1, M("MULTIPLY", n2, 0.6)), 0.35, 0.60), 0.8))
        bare = M("ADD", 1.0 - expose, M("MULTIPLY", bare, expose))
        e, lip = M("MULTIPLY", e, bare), M("MULTIPLY", lip, bare)
    col = nb.mix(M("MULTIPLY", e, 0.55 * edge_w), col, lin(under))
    col = nb.mix(M("MULTIPLY", chip, 0.85), col, lin(under))
    col = nb.mix(M("MULTIPLY", lip, 0.90 * edge_w), col, lin(bright))
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=False, only_local=False, inputs={"Distance": 0.016}).outputs["AO"]
    g = M("MULTIPLY", M("ADD", cav, S(M("SUBTRACT", 1.0, ao), 0.16 - 0.10 * soot, 0.6 - 0.22 * soot)), grime, clamp=True)
    col = nb.mix(M("MULTIPLY", g, 0.94), col, lin(dirt))
    worn = M("MULTIPLY", M("MAXIMUM", lip, M("MULTIPLY", e, 0.5)), M("SUBTRACT", 1.0, g))
    rough = M("ADD", rough, M("MULTIPLY", S(M("ADD", M("MULTIPLY", n1, 0.6), M("ADD", M("MULTIPLY", n2, 0.5), M("MULTIPLY", streak, 0.4))), -0.7, 0.7), 0.24 * gloss)) if gloss else rough      # polished and dull side by side
    r = M("ADD", rough, M("ADD", M("MULTIPLY", n2, 0.05), M("ADD", M("MULTIPLY", broad, 0.14), M("ADD", M("MULTIPLY", g, 0.30), M("MULTIPLY", worn, -0.08)))), clamp=True)
    h = M("ADD", M("MULTIPLY", n3, 0.000016), M("ADD", M("MULTIPLY", chip, -0.00016), M("ADD", M("MULTIPLY", fine, -0.00006), M("MULTIPLY", ph, -0.00022))))
    p = K.principled(nb, base=col, rough=r, metal=M("ADD", M("MULTIPLY", M("SUBTRACT", 1.0, g), metal), M("MULTIPLY", worn, 0.4), clamp=True), spec=spec, normal=nb.bump(h))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(lin(albedo)) + (1.0,)
    return mat


TABLE = {
    "plate": ("plate", dict(albedo="#57534f", under="#b39c7e", bright="#eadcc0", rough=0.36, spec=0.50, metal=0.20, paint=0.30, rub=("#5f4935", 0.40), pit=0.3, chips=1.8, cont=0.35, edge_mm=3.6, edge_w=1.1, expose=0.75, nicks=1.0, mottle=0.30, hair=0.5, soot=0.8, gloss=0.45, cloud=0.35)),
    "frame": ("plate", dict(albedo="#77694f", under="#b9a585", bright="#e4d9c2", paint=0.0, edge_w=0.6, chips=-1.5, scratch=0.0, grime=0.5, cont=0.8, expose=0.5, mottle=0.1, hair=0.1, soot=0.8, gloss=0.45, cloud=0.35)),
    "tan": ("plate", dict(albedo="#5d5042", under="#c2a67e", bright="#eadbbb", rough=0.38, metal=0.12, paint=0.30, rub=("#5f4a35", 0.30), pit=0.3, chips=1.6, cont=0.3, edge_w=1.1, expose=0.75, nicks=1.0, mottle=0.30, hair=0.5, soot=0.8, gloss=0.45, cloud=0.35)),
    "guard": ("plate", dict(albedo="#675848", under="#c2a67e", bright="#eadbbb", rough=0.40, metal=0.12, paint=0.22, scuff=0.12, pit=0.2, chips=1.6, expose=0.75, nicks=1.0, mottle=0.08, hair=0.5, soot=0.8, gloss=0.45, cloud=0.25)),
    "plate_r": ("plate", dict(albedo="#34302d", under="#bfae92", bright="#fbf2e0", paint=0.30, edge_mm=3.8, edge_w=1.1, cont=0.5, rough=0.42, low=(0.795, 0.825, 0.32), pit=0.4)),
    "plate2_r": ("plate", dict(albedo="#292522", under="#b8a688", bright="#f2e6cf", paint=0.30, edge_mm=3.8, edge_w=1.1, cont=0.6, rough=0.50, pit=0.5)),
    "tan_r": ("plate", dict(albedo="#726250", under="#d2be9e", bright="#f4e6ca", rough=0.38, metal=0.12, paint=0.30, scuff=0.2, pit=0.2, chips=1.6, expose=0.75, nicks=1.0, mottle=0.10, hair=0.5, soot=0.8, gloss=0.45, cloud=0.35)),
    "guard_r": ("plate", dict(albedo="#9a8973", under="#d8c5a8", bright="#f6ead2", rough=0.40, metal=0.10, paint=0.45, scuff=0.6, pit=0.2, chips=1.6, expose=0.75, nicks=1.0, mottle=0.10, hair=0.5, soot=0.8, gloss=0.45, cloud=0.35)),
    "knee": ("plate", dict(albedo="#59524a", under="#b3a28a", bright="#e2d6c0", rough=0.34, metal=0.2, paint=0.40, grime=0.8, edge_w=0.8, chips=0.2, cont=0.3, edge_mm=3.8, pit=0.4, scratch=0.5, expose=0.55, nicks=0.6, mottle=0.22, hair=0.5, soot=0.8, gloss=0.45, cloud=0.30)),
    "knee_face": ("plate", dict(albedo="#443f3a", under="#9a8b76", bright="#cbbfab", rough=0.38, metal=0.2, paint=0.45, grime=0.9, edge_w=0.6, chips=0.2, cont=0.3, edge_mm=3.8, value=1.5, pit=0.8, scratch=0.5, expose=0.55, nicks=0.6, mottle=0.22, hair=0.5, soot=0.8, gloss=0.45, cloud=0.30)),
    "knee_rim": ("plate", dict(albedo="#6b5d4a", under="#b8a585", bright="#efdfc0", rough=0.36, metal=0.15, paint=0.25, pit=0.25, cont=0.6, grime=0.6, edge_w=1.0, edge_mm=4.2, chips=0.6, expose=0.35, nicks=0.7, mottle=0.10, hair=0.5, soot=0.8, gloss=0.45, cloud=0.30)),
    "knee_step": ("plate", dict(albedo="#3a332b", under="#8a7558", bright="#b5a482", rough=0.5, paint=0.3, pit=0.6, cont=0.2, edge_w=0.7, chips=-0.5)),
    "dark": ("plate", dict(albedo="#1d1b19", under="#6b5a44", edge_w=0.6, rough=0.5)),
    "line": ("hard", dict(albedo="#080706", edge="#0c0a08", under="#080706", rough=0.9, edge_w=0.0, chips=0.0, scratch=0.0)),
    "emblem": ("plate", dict(albedo="#1a242e", under="#4b555c", bright="#7f8a93", rough=0.60, spec=0.25, metal=0.0, edge_w=0.5, scratch=0.5)),
    "mark": ("plate", dict(albedo="#ebe8de", under="#c4c1b7", bright="#f6f3ea", rough=0.60, spec=0.30, metal=0.0, edge_w=0.0, grime=0.05, scratch=0.0, chips=-3.0, cloud=0.0)),
    "steel": ("hard", dict(albedo="#7d7f81", edge="#c2c4c6", under="#5c5d5e", rough=0.36, metal=0.8, grime=1.0)),
    "liner": ("fabric", dict(albedo="#232120", edge="#5c564d", stitch=0.4, edge_w=0.4, patch=0.5)),
    "wrap": ("fabric", dict(albedo="#2d2820", edge="#857459", stitch=0.55, patch=1.0, mottle=0.75, edge_w=0.6, dust=0.05, contrast=1.5)),
    "wrap_r": ("fabric", dict(albedo="#4a3d2c", edge="#a68a64", stitch=0.55, patch=1.0, mottle=0.75, edge_w=0.6, dust=0.05, contrast=1.5)),
    "knee_lip": ("fabric", dict(albedo="#141313", edge="#34302b", rib=0.0, weave=0.3, stitch=0.0, edge_w=0.3)),
    "strap": ("fabric", dict(albedo="#2f2c28", edge="#8f8574", rib=1.0, weave=0.3, stitch=0.0, edge_w=0.55)),
}


def name(key):
    return "Armour.Mat.Arms" + key.title()          # not Armour.Mat.<Key>: armour.py's older kit has some of those names


def build(only=None, img=None):
    import bpy
    out = {}
    for k, (kind, a) in TABLE.items():
        if only and k not in only:
            continue
        m = bpy.data.materials.get(name(k)) or bpy.data.materials.new(name(k))
        if kind == "plate":
            a = dict(a, img=img)
        out[k] = {"plate": plate, "hard": CM.hard, "fabric": CM.fabric}[kind](m, **a)
    return out
