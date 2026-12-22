"""The arms' and knees' own materials (2026-12-22; armour.md section 15): dark gunmetal paint worn through a tan undercoat to
steel, driven by what plate_kit writes on every vertex (ed: mm from an edge, crease or slot / 20; al: mm along the edge; cav:
depth under the neighbours, 1 in a slot) and by each object's own random offset, so no two plates wear alike. Node trees
through lib.mat_core, as carrier_mat; the cloth comes from carrier_mat.fabric.
"""
from lib import mat_core as K, mat_catalogue as C
import carrier_mat as CM


def lin(h):
    return C.hex_to_linear(h)


def plate(mat, albedo="#42454b", brown="#51483f", under="#a8855a", steel="#8b8e92", bright="#d9c6a4", dirt="#070605", rough=0.50,
          chips=1.0, edge_w=1.0, edge_mm=1.5, scratch=1.0, grime=1.0, dust=0.10, value=1.0, spec=0.42, warm=0.35, img=None, paint=0.0, sheen=0.0):
    """Paint broken up the way the drawing is: gunmetal and brown-tan in large uneven areas (value: how far apart), grime pooled
    over them to near black, long scratches, chips in clusters; the edges rubbed bright only in runs, never as a line all round.
    paint: how much of the wear read off the reference (armour_paint) multiplies in."""
    nb = K.new_tree(mat)
    M, S = nb.math, nb.smoothstep
    rnd = nb.node("ShaderNodeObjectInfo").outputs["Random"]
    off = nb.combine(M("MULTIPLY", rnd, 3.7), M("MULTIPLY", rnd, 9.1), M("MULTIPLY", rnd, 5.3))
    uv = nb.vmath("ADD", nb.uv("UV.Real"), off)
    ed = M("MULTIPLY", nb.attr("ed"), 20.0)
    cav = nb.attr("cav")
    n0 = nb.noise_signed(uv, 13.0, 4.0, 0.60)            # 75 mm
    n1 = nb.noise_signed(uv, 34.0, 4.0, 0.64)            # 30 mm
    n2 = nb.noise_signed(uv, 105.0, 4.0, 0.66)           # 10 mm
    n3 = nb.noise_signed(uv, 420.0, 3.0, 0.64)           # 2.4 mm
    streak = nb.noise_signed(nb.vmath("MULTIPLY", uv, (170.0, 13.0, 1.0)), 1.0, 3.0, 0.62)
    mixb = M("ADD", n0, M("ADD", M("MULTIPLY", n1, 0.55), M("ADD", M("MULTIPLY", streak, 0.30), M("MULTIPLY", n2, 0.25))))
    col = nb.mix(S(mixb, 0.0 - warm, 1.3 - warm), lin(albedo), lin(brown))
    tone = M("ADD", 1.0, M("MULTIPLY", M("ADD", M("MULTIPLY", n1, 0.62), M("ADD", M("MULTIPLY", n2, 0.34), M("ADD", M("MULTIPLY", streak, 0.36), M("MULTIPLY", n0, 0.30)))), 0.40 * value))
    col = nb.vmath("SCALE", col, scale=M("MAXIMUM", tone, 0.16))
    # hairlines in three directions and a few long gouges, in patches
    def rot(a):
        return nb.node("ShaderNodeVectorRotate", rotation_type="Z_AXIS", inputs={"Vector": uv, "Angle": M("ADD", a, M("MULTIPLY", rnd, 1.1))}).outputs[0]
    fine = None
    for k, (a, sx, sy, lo) in enumerate(((0.35, 640.0, 26.0, 0.58), (-0.75, 560.0, 30.0, 0.66), (1.35, 700.0, 22.0, 0.70))):
        q = nb.vmath("ADD", nb.vmath("MULTIPLY", rot(a), (sx, sy, 1.0)), (13.0 * k, 7.0 * k, 0.0))
        f = S(nb.noise_signed(q, 1.0, 2.0, 0.5), lo, lo + 0.2)
        fine = f if fine is None else M("MAXIMUM", fine, f)
    fine = M("MULTIPLY", fine, S(M("ADD", n1, M("MULTIPLY", n2, 0.6)), -0.15, 0.7))
    gouge = S(nb.noise_signed(nb.vmath("MULTIPLY", rot(0.9), (200.0, 13.0, 1.0)), 1.0, 1.0, 0.4), 0.78, 0.88)
    gouge = M("MULTIPLY", gouge, S(n2, -0.1, 0.35))
    open_ = M("SUBTRACT", 1.0, M("MULTIPLY", cav, 0.95), clamp=True)
    if img is not None and paint > 0:
        pt = K.image_node(nb, img, nb.uv("UV.Paint"), interpolation="Cubic")
        pt.extension = "EXTEND"
        col = nb.mix(paint, col, nb.vmath("MULTIPLY", col, nb.vmath("SCALE", pt.outputs["Color"], scale=2.0)))
    col = nb.mix(M("MULTIPLY", M("MULTIPLY", fine, open_), 0.26 * scratch), col, lin(bright))
    # chips: clusters, thicker near the edges, to the undercoat and in their middle to steel
    near = M("SUBTRACT", 1.0, S(ed, 0.4, 8.0))
    c = M("ADD", M("MULTIPLY", n2, 0.72), M("ADD", M("MULTIPLY", n3, 0.55), M("ADD", M("MULTIPLY", n1, 0.50), M("ADD", M("MULTIPLY", near, 0.36), M("MULTIPLY", gouge, 0.5)))))
    chip = M("MULTIPLY", S(c, 1.40 - 0.12 * chips, 1.46 - 0.12 * chips), open_)
    bare = M("MULTIPLY", S(c, 1.62 - 0.12 * chips, 1.68 - 0.12 * chips), open_)
    # the edges: rubbed in runs of a few centimetres, thin, and brightest at the very lip
    run = S(M("ADD", n1, M("ADD", M("MULTIPLY", n0, 0.7), M("MULTIPLY", n2, 0.45))), -0.60, 0.15)
    e = M("SUBTRACT", 1.0, S(ed, 0.30 * edge_mm, edge_mm))
    e = M("MULTIPLY", M("MULTIPLY", e, run), M("MULTIPLY", open_, S(M("ADD", n3, M("MULTIPLY", n2, 0.5)), -1.2, 0.1)), clamp=True)
    lip = M("MULTIPLY", M("MULTIPLY", M("SUBTRACT", 1.0, S(ed, 0.15, 0.75)), S(M("ADD", n1, M("MULTIPLY", n2, 0.9)), 0.15, 0.8)), open_)
    tan = nb.vmath("SCALE", lin(under), scale=M("ADD", 0.85, M("MULTIPLY", n3, 0.35)))
    col = nb.mix(M("MULTIPLY", chip, 0.85), col, tan)
    col = nb.mix(M("MULTIPLY", e, 0.70 * edge_w), col, tan)
    col = nb.mix(M("MULTIPLY", lip, 0.85 * edge_w), col, lin(bright))
    col = nb.mix(M("MULTIPLY", bare, 0.8), col, lin(steel))
    # grime: recesses, under neighbours, and pooled over the faces in runs
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=False, only_local=False, inputs={"Distance": 0.020}).outputs["AO"]
    g = M("ADD", M("MULTIPLY", cav, 1.0), M("MULTIPLY", S(M("SUBTRACT", 1.0, ao), 0.14, 0.62), 1.0))
    pool = M("MULTIPLY", S(M("ADD", M("MULTIPLY", n1, -0.75), M("ADD", M("MULTIPLY", streak, -0.55), M("MULTIPLY", n2, -0.35))), 0.30, 1.15), 0.50)
    g = M("MULTIPLY", M("ADD", g, M("MULTIPLY", pool, M("SUBTRACT", 1.0, M("MAXIMUM", e, lip)))), grime, clamp=True)
    col = nb.mix(M("MULTIPLY", g, 0.93), col, lin(dirt))
    nz = nb.separate(nb.geometry("Normal"))[2]
    du = M("MULTIPLY", M("MULTIPLY", S(nz, 0.2, 0.95), M("ADD", 0.5, M("MULTIPLY", n2, 0.6))), dust, clamp=True)
    col = nb.mix(du, col, lin("#6f6354"))
    clean = M("SUBTRACT", 1.0, M("MAXIMUM", g, du), clamp=True)
    metal = M("MULTIPLY", M("MAXIMUM", bare, M("MULTIPLY", lip, 0.4)), clean, clamp=True)
    r = M("ADD", rough, M("ADD", M("MULTIPLY", n2, 0.10), M("ADD", M("MULTIPLY", g, 0.30), M("ADD", M("MULTIPLY", n1, 0.06), M("MULTIPLY", metal, -0.14)))), clamp=True)
    h = M("ADD", M("MULTIPLY", n3, 0.000028), M("ADD", M("MULTIPLY", chip, -0.00014), M("ADD", M("MULTIPLY", n2, 0.00006), M("MULTIPLY", M("ADD", fine, M("MULTIPLY", gouge, 2.2)), -0.00005))))
    p = K.principled(nb, base=col, rough=r, metal=metal, spec=spec, normal=nb.bump(h))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(lin(albedo)) + (1.0,)
    return mat


TABLE = {
    "plate": ("plate", dict(paint=0.75, value=0.75, chips=0.6, scratch=0.8)),
    "tan": ("plate", dict(albedo="#4d443a", brown="#6a5846", under="#b39670", warm=0.65, chips=1.1, rough=0.56, paint=0.75)),
    "guard": ("plate", dict(albedo="#51473d", brown="#6c5c4a", under="#b0966f", warm=0.6, rough=0.56, dust=0.06, paint=0.75, value=0.75, chips=0.7, scratch=0.7)),
    "plate_r": ("plate", dict(albedo="#5f5850", brown="#776756", under="#c4aa84", warm=0.55, paint=0.75, value=0.75, chips=0.8)),
    "tan_r": ("plate", dict(albedo="#695c4d", brown="#857059", under="#c9ae88", warm=0.65, chips=1.1, rough=0.56, paint=0.75)),
    "guard_r": ("plate", dict(albedo="#6d5f50", brown="#87725b", under="#cbb08a", warm=0.65, rough=0.55, paint=0.75, value=0.65, chips=0.8, scratch=0.7)),
    "knee": ("plate", dict(albedo="#4b4845", brown="#5d5245", under="#b59f80", warm=0.30, chips=0.6, scratch=0.28, rough=0.42, paint=0.6, value=0.8)),
    "knee_rim": ("plate", dict(albedo="#5d5143", brown="#776550", under="#bda27c", warm=0.55, chips=0.7, scratch=0.4, rough=0.50, paint=0.7)),
    "dark": ("plate", dict(albedo="#191817", brown="#2b231b", under="#5f4d38", steel="#6c6e70", chips=0.6, edge_w=0.6)),
    "emblem": ("plate", dict(albedo="#141c24", brown="#1f272d", under="#4b555c", bright="#7f8a93", warm=0.2, chips=0.6, edge_w=0.6, rough=0.62, spec=0.25, dust=0.0, value=0.8)),
    "mark": ("plate", dict(albedo="#cfccc2", brown="#b3ab9b", under="#2b3036", bright="#eeeae0", warm=0.25, chips=1.6, edge_w=0.2, rough=0.62, spec=0.25, grime=0.45, value=0.6, dust=0.0)),
    "steel": ("hard", dict(albedo="#7d7f81", edge="#c2c4c6", under="#5c5d5e", rough=0.36, metal=0.8, grime=1.0)),
    "liner": ("fabric", dict(albedo="#232120", edge="#5c564d", stitch=0.4, edge_w=0.4, patch=0.5)),
    "wrap": ("fabric", dict(albedo="#2d2820", edge="#857459", stitch=0.55, patch=1.0, mottle=0.75, edge_w=0.6, dust=0.05, contrast=1.5)),
    "wrap_r": ("fabric", dict(albedo="#4a3d2c", edge="#a68a64", stitch=0.55, patch=1.0, mottle=0.75, edge_w=0.6, dust=0.05, contrast=1.5)),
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
