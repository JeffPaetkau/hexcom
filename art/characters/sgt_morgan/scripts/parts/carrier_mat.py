"""The rebuilt carrier's own materials (2026-12-22; carrier.md section 14): worn coyote-olive nylon, webbing, painted
hard panel and worn metal, driven by what carrier_kit writes on every vertex (ed: mm from the piece's own edge / 20, al: mm
along it, cav: depth under its neighbours) and by the painted-wear atlas read off the reference (UV.Paint, carrier_paint).
Node trees through lib.mat_core; not catalogue recipes, because these masks belong to this part only.
"""
from lib import mat_core as K, mat_catalogue as C

R000_LUM = 0.0620


def lin(h):
    return C.hex_to_linear(h)


def fabric(mat, albedo, edge="#ad9c7e", dirt="#100d09", tile=0.14, contrast=1.1, edge_w=0.65, stitch=0.5, rough=0.86,
           sheen=0.03, weave=0.6, rib=0.0, grime=1.0, paint=0.0, mottle=0.5, spec=0.28, dust=0.25, patch=1.0, rub=1.0, stain=1.0, broken=0.0, calm=0.0, paint_img=None):
    """Nylon: R000's photographed worn Cordura as the variation about the albedo, broad stains, a stitch row 4 mm in from
    the edge, pale abraded edges, dark grime in the recesses; rib > 0: webbing (ribs across its width)."""
    nb = K.new_tree(mat)
    uv = nb.uv("UV.Real")
    base = lin(albedo)
    ed = nb.math("MULTIPLY", nb.attr("ed"), 20.0)
    al = nb.attr("al")
    cav = nb.attr("cav")
    img = K.texture("R000.cordura", "color")
    tex = K.image_node(nb, img, nb.vmath("SCALE", uv, scale=1.0 / tile))
    lum = nb.math("DIVIDE", nb.node("ShaderNodeRGBToBW", inputs={"Color": tex.outputs["Color"]}).outputs[0], R000_LUM)
    var = nb.math("POWER", nb.math("MAXIMUM", lum, 0.05), contrast)
    n1 = nb.noise_signed(uv, 14.0, 4.0, 0.62)          # stains 70 mm
    n2 = nb.noise_signed(uv, 60.0, 3.0, 0.6)           # blotches 16 mm
    var = nb.math("MULTIPLY", var, nb.math("ADD", 1.0, nb.math("MULTIPLY", nb.math("ADD", nb.math("MULTIPLY", n1, 0.65), nb.math("MULTIPLY", n2, 0.45)), mottle)))
    col = nb.vmath("SCALE", base, scale=nb.math("MAXIMUM", var, 0.08))
    warm = nb.mix(nb.math("MULTIPLY", nb.smoothstep(n1, 0.0, 0.9), 0.35), col, nb.vmath("MULTIPLY", col, (1.10, 0.99, 0.86)))
    col = warm
    if paint > 0 and paint_img is not None:
        pt = K.image_node(nb, paint_img, nb.uv("UV.Paint"), interpolation="Cubic")
        pt.extension = "EXTEND"
        pv = nb.vmath("SCALE", pt.outputs["Color"], scale=2.0)
        col = nb.mix(paint, col, nb.vmath("MULTIPLY", col, pv))
    height = nb.math("MULTIPLY", nb.math("SUBTRACT", lum, 1.0), 0.00010 * weave)
    if rib > 0:
        x, y, _z = nb.separate(uv)
        r1 = nb.math("SINE", nb.math("MULTIPLY", y, 2 * 3.14159 / 0.0017))
        r2 = nb.math("SINE", nb.math("MULTIPLY", x, 2 * 3.14159 / 0.0040))
        rr = nb.math("ADD", nb.math("MULTIPLY", r1, 0.6), nb.math("MULTIPLY", r2, 0.4))
        height = nb.math("ADD", height, nb.math("MULTIPLY", rr, 0.00012 * rib))
        col = nb.vmath("SCALE", col, scale=nb.math("ADD", 1.0, nb.math("MULTIPLY", rr, 0.16 * rib)))
    # crisp patches: rubbed pale fibre and dark oily stains
    n4 = nb.noise_signed(uv, 130.0, 5.0, 0.72)
    mixn = nb.math("ADD", nb.math("MULTIPLY", n2, 0.55), nb.math("MULTIPLY", n4, 0.6))
    rubbed = nb.smoothstep(nb.math("ADD", mixn, nb.math("MULTIPLY", n1, 0.35)), 0.42, 0.85)
    if calm:            # few large marks on quiet cloth instead of an all-over mottle: one broad noise, cut hard
        nb1 = nb.noise_signed(uv, 7.5, 3.0, 0.55)
        rubbed = nb.smoothstep(nb.math("ADD", nb1, nb.math("MULTIPLY", n4, 0.16)), 0.42, 0.62)
    col = nb.mix(nb.math("MULTIPLY", rubbed, 0.30 * patch * rub), col, lin(edge))
    st_ = nb.smoothstep(nb.math("SUBTRACT", nb.math("MULTIPLY", n1, -0.7), nb.math("MULTIPLY", n4, 0.45)), 0.25, 0.8)
    if calm:
        st_ = nb.smoothstep(nb.math("SUBTRACT", nb.math("MULTIPLY", nb1, -1.0), nb.math("MULTIPLY", n4, 0.16)), 0.40, 0.66)
    col = nb.mix(nb.math("MULTIPLY", st_, 0.55 * patch * stain, clamp=True), col, lin(dirt))
    # recesses: the kit's cavity and a short-range occlusion, broken by the stains
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=False, only_local=False, inputs={"Distance": 0.016}).outputs["AO"]
    occ = nb.math("SUBTRACT", 1.0, ao)
    g = nb.math("ADD", nb.math("MULTIPLY", cav, 0.75), nb.math("MULTIPLY", nb.smoothstep(occ, 0.26, 0.85), 0.75))
    g = nb.math("MULTIPLY", g, nb.math("ADD", 0.85, nb.math("MULTIPLY", n2, 0.35)), clamp=True)
    col = nb.mix(nb.math("MULTIPLY", g, 0.68 * grime, clamp=True), col, lin(dirt))
    # worn edges: pale fibres where the piece's edge stands out, in patches
    n3 = nb.noise_signed(uv, 220.0, 4.0, 0.7)
    e1 = nb.math("SUBTRACT", 1.0, nb.smoothstep(ed, 0.3, 1.9))
    e2 = nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, nb.smoothstep(ed, 1.5, 9.0)), nb.smoothstep(n1, 0.1, 0.8))
    w = nb.math("MULTIPLY", nb.math("ADD", nb.math("MULTIPLY", e1, nb.smoothstep(nb.math("ADD", n3, nb.math("MULTIPLY", n2, 0.9)), -1.7, 0.2)),
                                    nb.math("MULTIPLY", e2, 0.45)), nb.math("SUBTRACT", 1.0, nb.math("MULTIPLY", cav, 0.8)), clamp=True)
    if broken:      # rubbed at corners and in patches of an edge only, the width wandering: never an even line round a piece
        where = nb.math("ADD", nb.math("MULTIPLY", nb.attr("crn"), 0.95), nb.math("MULTIPLY", nb.smoothstep(
            nb.math("ADD", nb.math("MULTIPLY", n1, 0.55), nb.math("MULTIPLY", n2, 0.75)), 0.42, 0.88), 0.7), clamp=True)
        if broken < 1:          # partly broken: some of the wear all along
            where = nb.math("ADD", where, 0.6 * (1 - broken), clamp=True)
        fine = nb.smoothstep(nb.math("ADD", n3, nb.math("MULTIPLY", n4, 0.7)), -0.45, 0.75)
        reach = nb.math("MULTIPLY_ADD", where, 3.4, 0.5)
        near = nb.math("SUBTRACT", 1.0, nb.smoothstep(nb.math("DIVIDE", ed, reach), 0.25, 1.0))
        w = nb.math("MULTIPLY", nb.math("MULTIPLY", near, where), nb.math("MULTIPLY", fine, nb.math("SUBTRACT", 1.0, nb.math("MULTIPLY", cav, 0.7))), clamp=True)
    col = nb.mix(nb.math("MULTIPLY", w, edge_w), col, lin(edge))
    # scuffs: short pale scratches and nicks on the faces
    sv = nb.vmath("MULTIPLY", uv, (90.0, 320.0, 1.0))
    sc = nb.smoothstep(nb.noise_signed(sv, 1.0, 2.0, 0.5), 0.80, 1.05)
    col = nb.mix(nb.math("MULTIPLY", sc, nb.math("MULTIPLY", nb.smoothstep(n2, 0.1, 0.7), 0.5 * edge_w)), col, lin(edge))
    if stitch > 0:
        d = nb.math("ABSOLUTE", nb.math("SUBTRACT", ed, 4.1))
        line = nb.math("SUBTRACT", 1.0, nb.smoothstep(d, 0.35, 0.65))
        dash = nb.smoothstep(nb.math("ABSOLUTE", nb.math("SUBTRACT", nb.math("FRACT", nb.math("DIVIDE", al, 4.0)), 0.5)), 0.13, 0.20)
        groove = nb.math("SUBTRACT", 1.0, nb.smoothstep(d, 0.5, 1.3))
        th = nb.math("MULTIPLY", line, dash)
        col = nb.mix(nb.math("MULTIPLY", groove, 0.45 * stitch), col, lin(dirt))
        col = nb.mix(nb.math("MULTIPLY", th, (0.60 if not broken else 0.18) * stitch), col, lin(edge))
        height = nb.math("ADD", height, nb.math("SUBTRACT", nb.math("MULTIPLY", th, 0.00035), nb.math("MULTIPLY", groove, 0.00045)))
    # dust on what faces up
    nz = nb.separate(nb.geometry("Normal"))[2]
    du = nb.math("MULTIPLY", nb.smoothstep(nz, 0.15, 0.95), nb.math("MULTIPLY", nb.math("ADD", 0.7, nb.math("MULTIPLY", n2, 0.4)), dust), clamp=True)
    col = nb.mix(du, col, lin("#7d7058"))
    r = nb.math("ADD", rough, nb.math("MULTIPLY", w, 0.05), clamp=True)
    p = K.principled(nb, base=col, rough=r, spec=spec, sheen=sheen, sheen_rough=0.5, normal=nb.bump(height))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(base) + (1.0,)
    return mat


def hard(mat, albedo, edge="#a5987c", under="#5d646b", rough=0.6, metal=0.0, edge_w=0.8, chips=0.5, scratch=0.6, grime=0.9,
         spec=0.4, edge_mm=1.3, metal_edge=0.0, paint=0.0, paint_img=None, mottle=0.25, cont=0.0, bare=0.0, broken=0.0):
    """Moulded, painted or bare metal kit: edges rubbed to `edge`, chips to `under`, fine scratches, grime in recesses."""
    nb = K.new_tree(mat)
    uv = nb.uv("UV.Real")
    base = lin(albedo)
    ed = nb.math("MULTIPLY", nb.attr("ed"), 20.0)
    cav = nb.attr("cav")
    n1 = nb.noise_signed(uv, 22.0, 4.0, 0.62)
    n2 = nb.noise_signed(uv, 90.0, 4.0, 0.65)
    n3 = nb.noise_signed(uv, 420.0, 3.0, 0.6)
    col = nb.vmath("SCALE", base, scale=nb.math("MAXIMUM", nb.math("ADD", 1.0, nb.math("MULTIPLY", nb.math("ADD", n1, nb.math("MULTIPLY", n2, 0.6)), mottle)), 0.1))
    if paint > 0 and paint_img is not None:
        pt = K.image_node(nb, paint_img, nb.uv("UV.Paint"), interpolation="Cubic")
        pt.extension = "EXTEND"
        col = nb.mix(paint, col, nb.vmath("MULTIPLY", col, nb.vmath("SCALE", pt.outputs["Color"], scale=2.0)))
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=False, only_local=False, inputs={"Distance": 0.012}).outputs["AO"]
    g = nb.math("ADD", nb.math("MULTIPLY", cav, 0.7), nb.math("MULTIPLY", nb.smoothstep(nb.math("SUBTRACT", 1.0, ao), 0.2, 0.8), 0.7), clamp=True)
    col = nb.mix(nb.math("MULTIPLY", g, 0.85 * grime), col, lin("#14110d"))
    sv = nb.vmath("MULTIPLY", uv, (30.0, 420.0, 1.0))
    rot = nb.node("ShaderNodeVectorRotate", rotation_type="Z_AXIS", inputs={"Vector": uv, "Angle": 0.5}).outputs[0]
    sc = nb.math("MAXIMUM", nb.smoothstep(nb.noise_signed(sv, 1.0, 2.0, 0.5), 0.86, 1.02),
                 nb.smoothstep(nb.noise_signed(nb.vmath("MULTIPLY", rot, (420.0, 26.0, 1.0)), 1.0, 2.0, 0.5), 0.9, 1.04))
    ch = nb.math("MULTIPLY", nb.smoothstep(nb.math("ADD", n2, nb.math("MULTIPLY", n3, 0.35)), 0.86, 0.95), chips)
    e = nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, nb.smoothstep(ed, 0.3 * edge_mm, edge_mm * 1.6)),
                nb.smoothstep(nb.math("ADD", n2, nb.math("MULTIPLY", n3, 0.6)), -1.0 - cont, 0.35 - 0.6 * cont))
    if broken:
        where = nb.math("ADD", nb.math("MULTIPLY", nb.attr("crn"), 1.0), nb.math("MULTIPLY", nb.smoothstep(
            nb.math("ADD", nb.math("MULTIPLY", n1, 0.6), nb.math("MULTIPLY", n2, 0.7)), 0.40, 0.82), 0.75), clamp=True)
        if broken < 1:
            where = nb.math("ADD", where, 0.6 * (1 - broken), clamp=True)
        fine = nb.smoothstep(nb.math("ADD", n3, nb.math("MULTIPLY", n2, 0.6)), -0.5, 0.6)
        near = nb.math("SUBTRACT", 1.0, nb.smoothstep(nb.math("DIVIDE", ed, nb.math("MULTIPLY_ADD", where, 2.8 * edge_mm, 0.5)), 0.25, 1.0))
        e = nb.math("MULTIPLY", nb.math("MULTIPLY", near, where), fine)
    open_ = nb.math("SUBTRACT", 1.0, nb.math("MULTIPLY", cav, 0.85))
    col = nb.mix(nb.math("MULTIPLY", sc, 0.5 * scratch), col, lin(edge))
    col = nb.mix(ch, col, lin(under))
    if bare:                    # the paint worn through in patches (drawn blue-grey at the panel's end)
        bp = nb.smoothstep(nb.math("ADD", nb.math("MULTIPLY", n1, 0.8), nb.math("MULTIPLY", n3, 0.3)), 0.62, 0.78)
        col = nb.mix(nb.math("MULTIPLY", bp, bare), col, lin(under))
    ew = nb.math("MULTIPLY", nb.math("MULTIPLY", e, open_), edge_w)
    col = nb.mix(ew, col, lin(edge))
    m = nb.math("ADD", metal, nb.math("MULTIPLY", ew, metal_edge), clamp=True)
    r = nb.math("ADD", rough, nb.math("ADD", nb.math("MULTIPLY", n2, 0.07), nb.math("MULTIPLY", g, 0.15)), clamp=True)
    h = nb.math("ADD", nb.math("MULTIPLY", n3, 0.00003), nb.math("MULTIPLY", nb.math("ADD", sc, ch), -0.00006))
    p = K.principled(nb, base=col, rough=r, metal=m, spec=spec, normal=nb.bump(h))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(base) + (1.0,)
    return mat


# key: (kind, arguments); the material is Carrier.Mat.<Key, title case>
TABLE = {
    "shell": ("fabric", dict(albedo="#4a4033", edge="#8f836f", stitch=0.9, calm=1.0, mottle=0.18, contrast=0.8, patch=1.0, stain=0.8, rub=0.8, grime=1.2)),
    "shell2": ("fabric", dict(albedo="#5a4f3e", edge="#968a75", stitch=0.9, calm=1.0, mottle=0.18, contrast=0.8, patch=1.0, paint=0.35, stain=0.8, rub=0.8, grime=1.2)),
    "shell3": ("fabric", dict(albedo="#6d604c", edge="#a3967f", stitch=0.9, calm=1.0, mottle=0.18, contrast=0.8, patch=1.0, stain=0.7, rub=0.8, grime=1.0)),
    "void": ("fabric", dict(albedo="#100f0d", edge="#1c1a17", stitch=0.0, rub=0.0, dust=0.0, mottle=0.2)),
    "pad": ("fabric", dict(albedo="#443b2f", edge="#8f8570", stain=1.4, rub=0.7, grime=1.2, dust=0.1)),
    "pouch": ("fabric", dict(albedo="#574b3c", edge="#a3977f", calm=1.0, mottle=0.22, contrast=0.85, paint=0.45, dust=0.0, patch=1.2, rub=0.7, stain=0.75, grime=1.25)),
    "pouch_grey": ("fabric", dict(albedo="#53493c", edge="#9e937e", calm=1.0, mottle=0.22, contrast=0.85, paint=0.45, dust=0.0, patch=1.2, rub=0.7, stain=0.75, grime=1.25)),
    "web_dark": ("fabric", dict(albedo="#221f1c", edge="#b9ae99", rib=1.0, weave=0.3, mottle=0.25, contrast=0.6, stitch=0.0, edge_w=0.6, calm=1.0, rub=0.15, patch=0.7, dust=0.08)),
    "web_grey": ("fabric", dict(albedo="#5f584d", edge="#c8beab", rib=1.0, weave=0.3, contrast=0.7, stitch=0.0, edge_w=0.6, calm=1.0, mottle=0.25, rough=0.6, spec=0.5)),
    "web_olive": ("fabric", dict(albedo="#4f4839", edge="#948a76", rib=1.0, weave=0.4, contrast=0.9, stitch=0.0)),
    "web_tan": ("fabric", dict(albedo="#947f5f", edge="#b9a27a", rib=0.8, weave=0.3, stitch=0.0)),
    "panel_hard": ("hard", dict(albedo="#554b3b", edge="#a79b81", under="#5c666f", rough=0.58, chips=0.3, scratch=0.2, paint=0.6, bare=0.3, mottle=0.38, grime=1.2, edge_mm=1.2, edge_w=0.7, spec=0.38)),
    "metal_worn": ("hard", dict(albedo="#46433f", edge="#d2c8b8", under="#8f8a80", rough=0.42, metal=0.5, edge_w=0.95, metal_edge=0.3, edge_mm=1.6, broken=0.0, cont=0.3, grime=0.7, chips=0.2)),
    "rail": ("hard", dict(albedo="#b9b3a8", edge="#efeae0", under="#6b665d", rough=0.32, metal=0.5, edge_w=0.8, metal_edge=0.2, edge_mm=1.2, broken=0.0, cont=0.0,
                          grime=0.25, chips=0.3, mottle=0.35)),
    "plate_metal": ("hard", dict(albedo="#777065", edge="#c9c1b3", under="#4a463f", rough=0.36, metal=0.55, edge_w=0.28, metal_edge=0.3, edge_mm=0.7, broken=0.0, cont=1.2,
                                 grime=0.9, chips=0.15, scratch=0.5, mottle=0.35)),
    "glint": ("hard", dict(albedo="#9d968a", edge="#d8d1c4", under="#9d968a", rough=0.34, metal=0.6, edge_w=0.4, broken=0.0, cont=1.2, chips=0.0, scratch=0.0, grime=0.3, mottle=0.3)),
    "scuff": ("hard", dict(albedo="#56616d", edge="#7a8791", under="#4c5057", rough=0.6, chips=0.6, scratch=0.6, mottle=0.6, grime=0.5)),
    "tan_metal": ("hard", dict(albedo="#93795a", edge="#e2cda8", under="#5b4a36", rough=0.45, metal=0.25, edge_mm=2.2, metal_edge=0.2, cont=1.0, grime=0.5, chips=0.2)),
    "stud": ("hard", dict(albedo="#8f9499", edge="#c6cbd0", under="#6b6f73", rough=0.35, metal=0.8)),
    "black_kit": ("hard", dict(albedo="#211f1e", edge="#7a766e", under="#4a4844", rough=0.5, edge_w=0.7, chips=0.25)),
    "antenna_tan": ("hard", dict(albedo="#8b8068", edge="#c9bfa6", under="#4c4a45", rough=0.55, scratch=0.5, mottle=0.5)),
    "antenna_brass": ("hard", dict(albedo="#8a6528", edge="#d9b36a", under="#3a2c14", rough=0.45, metal=0.3, scratch=0.6, mottle=0.6)),
    "patch_grey": ("fabric", dict(albedo="#363a3e", edge="#7c8082", stitch=0.0, weave=0.4, patch=0.7, edge_w=0.4)),
    "label": ("hard", dict(albedo="#3e3a37", edge="#6f695f", under="#38342e", rough=0.8, chips=0.3, mottle=0.5)),
}
ALIAS = {"panel": "panel_hard", "metal": "metal_worn", "steel": "stud", "black": "black_kit"}     # the front's short names


def name(key, part="Carrier"):
    return f"{part}.Mat." + "".join(w.title() for w in key.split("_")) + ("" if key not in ("pad", "pouch") else "Worn")


def build(paint_img=None, only=None, part="Carrier", table=None):
    import bpy
    out = {}
    for k, (kind, a) in (table or TABLE).items():
        if only and k not in only:
            continue
        nm = name(k, part)
        m = bpy.data.materials.get(nm) or bpy.data.materials.new(nm)
        out[k] = (fabric if kind == "fabric" else hard)(m, paint_img=paint_img, **dict({"broken": 1.0}, **a))
    for a, b in ALIAS.items():
        if b in out:
            out[a] = out[b]
    return out
