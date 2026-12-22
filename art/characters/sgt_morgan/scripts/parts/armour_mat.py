"""The arms' and knees' own materials (2026-12-22; armour.md section 15): dark gunmetal paint worn through a tan undercoat to
steel, driven by what plate_kit writes on every vertex (ed: mm from an edge, crease or slot / 20; al: mm along the edge; cav:
depth under the neighbours, 1 in a slot) and by each object's own random offset, so no two plates wear alike. Node trees
through lib.mat_core, as carrier_mat; the cloth comes from carrier_mat.fabric.
"""
from lib import mat_core as K, mat_catalogue as C
import carrier_mat as CM


def lin(h):
    return C.hex_to_linear(h)


def plate(mat, albedo="#444547", dusty="#57524a", under="#b49b74", steel="#75787b", pale="#a7a39a", dirt="#15120e", rough=0.50,
          chips=1.0, chip_edge=1.0, edge_w=1.0, edge_mm=2.6, scratch=1.0, grime=1.0, dust=0.25, mottle=0.20, spec=0.45, warm=0.35,
          img=None, paint=0.0):
    nb = K.new_tree(mat)
    M, S = nb.math, nb.smoothstep
    rnd = nb.node("ShaderNodeObjectInfo").outputs["Random"]
    uv0 = nb.uv("UV.Real")
    off = nb.combine(M("MULTIPLY", rnd, 3.7), M("MULTIPLY", rnd, 9.1), M("MULTIPLY", rnd, 5.3))
    uv = nb.vmath("ADD", uv0, off)
    ed = M("MULTIPLY", nb.attr("ed"), 20.0)
    cav = nb.attr("cav")
    n0 = nb.noise_signed(uv, 9.0, 3.0, 0.55)            # 110 mm
    n1 = nb.noise_signed(uv, 26.0, 4.0, 0.62)           # 38 mm
    n2 = nb.noise_signed(uv, 95.0, 4.0, 0.65)           # 10 mm
    n3 = nb.noise_signed(uv, 380.0, 3.0, 0.62)          # 2.6 mm
    # the paint: gunmetal, dusted warm in patches, streaked along the plate
    streak = nb.noise_signed(nb.vmath("MULTIPLY", uv, (150.0, 14.0, 1.0)), 1.0, 3.0, 0.6)
    col = nb.mix(M("MULTIPLY", S(M("ADD", n0, M("ADD", M("MULTIPLY", n1, 0.7), M("MULTIPLY", streak, 0.35))), -0.45, 0.8), warm), lin(albedo), lin(dusty))
    tone = M("ADD", 1.0, M("MULTIPLY", M("ADD", M("MULTIPLY", n1, 0.7), M("ADD", M("MULTIPLY", n2, 0.45), M("MULTIPLY", streak, 0.5))), mottle))
    col = nb.vmath("SCALE", col, scale=M("MAXIMUM", tone, 0.25))
    if img is not None and paint > 0:
        pt = K.image_node(nb, img, nb.uv("UV.Paint"), interpolation="Cubic")
        pt.extension = "EXTEND"
        col = nb.mix(paint, col, nb.vmath("MULTIPLY", col, nb.vmath("SCALE", pt.outputs["Color"], scale=2.0)))
    # hairline scratches in three directions, in patches; a few long gouges
    def rot(a):
        return nb.node("ShaderNodeVectorRotate", rotation_type="Z_AXIS", inputs={"Vector": uv, "Angle": M("ADD", a, M("MULTIPLY", rnd, 1.1))}).outputs[0]
    fine = None
    for k, (a, sx, sy, lo) in enumerate(((0.35, 700.0, 30.0, 0.62), (-0.75, 620.0, 36.0, 0.70), (1.35, 760.0, 26.0, 0.72))):
        q = nb.vmath("ADD", nb.vmath("MULTIPLY", rot(a), (sx, sy, 1.0)), (13.0 * k, 7.0 * k, 0.0))
        f = S(nb.noise_signed(q, 1.0, 2.0, 0.5), lo, lo + 0.22)
        fine = f if fine is None else M("MAXIMUM", fine, f)
    fine = M("MULTIPLY", fine, S(M("ADD", n1, M("MULTIPLY", n2, 0.6)), -0.35, 0.55))
    gouge = S(nb.noise_signed(nb.vmath("MULTIPLY", rot(0.9), (230.0, 15.0, 1.0)), 1.0, 1.0, 0.4), 0.80, 0.90)
    gouge = M("MULTIPLY", gouge, S(n2, -0.1, 0.35))
    open_ = M("SUBTRACT", 1.0, M("MULTIPLY", cav, 0.9), clamp=True)
    col = nb.mix(M("MULTIPLY", M("MULTIPLY", fine, open_), 0.20 * scratch), col, lin(pale))
    # chips: thick along the edges, sparse on the faces, to the undercoat and in their middle to steel
    near = M("SUBTRACT", 1.0, S(ed, 0.5, 7.0))
    grain = M("ADD", M("MULTIPLY", n2, 0.75), M("ADD", M("MULTIPLY", n3, 0.55), M("MULTIPLY", n1, 0.35)))
    c = M("ADD", grain, M("ADD", M("MULTIPLY", near, 0.48 * chip_edge), M("MULTIPLY", gouge, 0.55)))
    chip = M("MULTIPLY", S(c, 1.24 - 0.12 * chips, 1.31 - 0.12 * chips), open_)
    bare = M("MULTIPLY", S(c, 1.54 - 0.12 * chips, 1.60 - 0.12 * chips), open_)
    # the edge itself rubbed through, a broken band as wide as the chamfer
    e = M("SUBTRACT", 1.0, S(ed, 0.45 * edge_mm, 1.25 * edge_mm))
    e = M("MULTIPLY", M("MULTIPLY", e, S(M("ADD", n2, M("ADD", M("MULTIPLY", n3, 0.7), M("MULTIPLY", n1, 0.6))), -2.1, -0.7)), M("MULTIPLY", open_, 0.85 * edge_w), clamp=True)
    tan = nb.vmath("SCALE", lin(under), scale=M("ADD", 0.92, M("MULTIPLY", n3, 0.28)))
    # steel shows at the very lip
    lip = M("MULTIPLY", M("SUBTRACT", 1.0, S(ed, 0.25, 1.0)), S(M("ADD", n1, M("MULTIPLY", n2, 0.8)), 0.0, 0.7))
    bare = M("MAXIMUM", bare, M("MULTIPLY", M("MULTIPLY", lip, open_), 0.8 * edge_w))
    col = nb.mix(e, col, tan)
    col = nb.mix(chip, col, tan)
    col = nb.mix(M("MULTIPLY", bare, 0.7), col, lin(steel))
    # grime: recesses, under neighbours, runs below them, pooled in the low noise
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=False, only_local=False, inputs={"Distance": 0.014}).outputs["AO"]
    g = M("ADD", M("MULTIPLY", cav, 0.85), M("MULTIPLY", S(M("SUBTRACT", 1.0, ao), 0.18, 0.75), 0.85))
    pool = M("MULTIPLY", S(M("SUBTRACT", M("MULTIPLY", n1, -0.8), M("MULTIPLY", streak, 0.5)), 0.12, 0.85), 0.42)
    g = M("MULTIPLY", M("ADD", g, M("MULTIPLY", pool, M("SUBTRACT", 1.0, e))), grime, clamp=True)
    col = nb.mix(M("MULTIPLY", g, 0.88), col, lin(dirt))
    nz = nb.separate(nb.geometry("Normal"))[2]
    du = M("MULTIPLY", M("MULTIPLY", S(nz, 0.1, 0.95), M("ADD", 0.6, M("MULTIPLY", n2, 0.5))), dust, clamp=True)
    col = nb.mix(du, col, lin("#85765c"))
    clean = M("SUBTRACT", 1.0, M("MAXIMUM", g, du), clamp=True)
    metal = M("MULTIPLY", bare, clean, clamp=True)
    r = M("ADD", rough, M("ADD", M("MULTIPLY", n2, 0.08), M("ADD", M("MULTIPLY", g, 0.22), M("ADD", M("MULTIPLY", e, 0.05), M("MULTIPLY", metal, -0.14)))), clamp=True)
    h = M("ADD", M("MULTIPLY", n3, 0.000022), M("ADD", M("MULTIPLY", chip, -0.00012), M("MULTIPLY", M("ADD", fine, M("MULTIPLY", gouge, 2.0)), -0.00004)))
    p = K.principled(nb, base=col, rough=r, metal=metal, spec=spec, normal=nb.bump(h))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(lin(albedo)) + (1.0,)
    return mat


TABLE = {
    "plate": ("plate", {}),
    "tan": ("plate", dict(albedo="#64584a", dusty="#7d6c55", under="#b59a72", warm=0.6, chips=1.1, edge_w=1.0, mottle=0.22, rough=0.56)),
    "guard": ("plate", dict(albedo="#5a4e3f", dusty="#6f5f49", dust=0.14, under="#b89d78", warm=0.6, chips=1.0, mottle=0.20, scratch=0.8, rough=0.55)),
    "plate_r": ("plate", dict(albedo="#6c675f", dusty="#857967", under="#c0a884", warm=0.5)),
    "tan_r": ("plate", dict(albedo="#7d6f5e", dusty="#988469", under="#c9ae88", warm=0.6, chips=1.1, mottle=0.22, rough=0.56)),
    "guard_r": ("plate", dict(albedo="#857665", dusty="#97856c", under="#cbb18c", warm=0.6, chips=1.0, mottle=0.18, scratch=0.8, rough=0.55)),
    "knee": ("plate", dict(albedo="#4f4a43", dusty="#6a5f50", under="#a48a62", chips=1.1, scratch=0.6)),
    "dark": ("plate", dict(albedo="#262523", dusty="#3a352d", under="#6e604b", steel="#6c6e70", chips=0.6, edge_w=0.6)),
    "emblem": ("plate", dict(albedo="#2f3a45", dusty="#3c454c", under="#8a8f92", pale="#8e9aa4", warm=0.3, chips=0.7, edge_w=0.7, rough=0.42)),
    "mark": ("plate", dict(albedo="#a4adb4", dusty="#8f9aa2", under="#5c666e", pale="#c8ced2", warm=0.2, chips=1.2, edge_w=0.3, rough=0.5)),
    "steel": ("hard", dict(albedo="#7d7f81", edge="#c2c4c6", under="#5c5d5e", rough=0.36, metal=0.8, grime=1.0)),
    "liner": ("fabric", dict(albedo="#232120", edge="#5c564d", stitch=0.4, edge_w=0.4, patch=0.5)),
    "wrap": ("fabric", dict(albedo="#4f4839", edge="#948567", stitch=0.55, patch=0.7, mottle=0.45, edge_w=0.7, dust=0.12)),
    "wrap_r": ("fabric", dict(albedo="#5c503d", edge="#a69373", stitch=0.55, patch=0.7, mottle=0.45, edge_w=0.7, dust=0.12)),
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
        out[k] = {"plate": plate, "hard": CM.hard, "fabric": CM.fabric}[kind](m, **a)
    return out
