"""The combat shirt's sleeve cloth (2026-12-22; shirt.md section 14): a dark worn ripstop, driven by what shirt_sleeves writes
on every vertex: relief (mm above the smooth sleeve: crests rubbed pale, valleys dark), seam (mm from the nearest seam, signed)
and al (mm along it, for the stitches). Node tree through lib.mat_core, as carrier_mat."""
from lib import mat_core as K, mat_catalogue as C

R000_LUM = 0.0620


def lin(h):
    return C.hex_to_linear(h)


def crumple(nb, uv, depth=1.0):
    """(dark crease 0-1, lit lip 0-1, height m): the zero lines of two stretched noises, the way creases cross in worn cloth."""
    M, S = nb.math, nb.smoothstep
    dark = lip = height = None
    for k, (sx, sy, d) in enumerate(((26.0, 13.0, 1.0), (15.0, 44.0, 0.7), (62.0, 40.0, 0.4))):
        q = nb.vmath("ADD", nb.vmath("MULTIPLY", uv, (sx, sy, 1.0)), (3.1 * k, 7.7 * k, 0.0))
        n = nb.noise_signed(q, 1.0, 2.5, 0.55)
        a = M("ABSOLUTE", n)
        gate = S(nb.noise_signed(nb.vmath("ADD", nb.vmath("MULTIPLY", uv, (11.0, 11.0, 1.0)), (5.0 * k, 0.0, 0.0)), 1.0, 2.0, 0.5), -0.25, 0.45)
        c = M("MULTIPLY", M("SUBTRACT", 1.0, S(a, 0.0, 0.10)), gate)
        l_ = M("MULTIPLY", M("MULTIPLY", S(n, 0.06, 0.14), M("SUBTRACT", 1.0, S(n, 0.16, 0.34))), gate)
        h = M("MULTIPLY", M("SUBTRACT", M("MULTIPLY", S(a, 0.0, 0.42), 0.0016), 0.0008), M("MULTIPLY", gate, d * depth))
        dark = M("MULTIPLY", c, d) if dark is None else M("MAXIMUM", dark, M("MULTIPLY", c, d))
        lip = M("MULTIPLY", l_, d) if lip is None else M("MAXIMUM", lip, M("MULTIPLY", l_, d))
        height = h if height is None else M("ADD", height, h)
    return dark, lip, height


def sleeve(mat, albedo="#201f20", worn="#645e58", dirt="#060506", rough=0.78, crest=0.55, tile=0.11, sheen=0.04, at=(2.4, 6.4), crum=1.0):
    nb = K.new_tree(mat)
    M, S = nb.math, nb.smoothstep
    uv = nb.uv("UV.Real")
    rel, seam, al = nb.attr("relief"), nb.attr("seam"), nb.attr("al")
    tex = K.image_node(nb, K.texture("R000.cordura", "color"), nb.vmath("SCALE", uv, scale=1.0 / tile))
    lum = M("DIVIDE", nb.node("ShaderNodeRGBToBW", inputs={"Color": tex.outputs["Color"]}).outputs[0], R000_LUM)
    n1 = nb.noise_signed(uv, 11.0, 4.0, 0.6)
    n2 = nb.noise_signed(uv, 52.0, 4.0, 0.62)
    n3 = nb.noise_signed(uv, 240.0, 3.0, 0.65)
    # yarn slubs along the sleeve: the drawn denim-like grain
    slub = nb.noise_signed(nb.vmath("MULTIPLY", uv, (900.0, 60.0, 1.0)), 1.0, 2.0, 0.6)
    var = M("POWER", M("MAXIMUM", lum, 0.05), 0.9)
    var = M("MULTIPLY", var, M("ADD", 1.0, M("ADD", M("MULTIPLY", n1, 0.05), M("ADD", M("MULTIPLY", n2, 0.07), M("MULTIPLY", slub, 0.24)))))
    col = nb.vmath("SCALE", lin(albedo), scale=M("MAXIMUM", var, 0.1))
    x, y, _z = nb.separate(uv)
    # ripstop: a heavier yarn every 5.5 mm both ways
    def yarn(c):
        f = M("ABSOLUTE", M("SUBTRACT", M("FRACT", M("DIVIDE", c, 0.0055)), 0.5))
        return M("SUBTRACT", 1.0, S(f, 0.05, 0.12))
    grid = M("MAXIMUM", yarn(x), yarn(y))
    col = nb.vmath("SCALE", col, scale=M("ADD", 1.0, M("MULTIPLY", grid, 0.12)))
    # crests rubbed pale, valleys dark with dirt
    w = M("MULTIPLY", S(M("ADD", rel, M("ADD", M("MULTIPLY", n2, 0.35), M("MULTIPLY", n3, 0.6))), at[0], at[1]), M("ADD", 0.75, M("MULTIPLY", n1, 0.4)), clamp=True)
    scuff = M("MULTIPLY", S(M("ADD", M("MULTIPLY", n2, 0.6), M("MULTIPLY", n3, 0.55)), 0.7, 1.1), 0.05)
    col = nb.mix(M("MULTIPLY", M("MAXIMUM", w, scuff), crest), col, lin(worn))
    v = S(M("MULTIPLY", rel, -1.0), 0.15, 1.5)
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=False, only_local=False, inputs={"Distance": 0.010}).outputs["AO"]
    v = M("ADD", M("MULTIPLY", v, 0.85), M("MULTIPLY", S(M("SUBTRACT", 1.0, ao), 0.18, 0.7), 0.8), clamp=True)
    col = nb.mix(M("MULTIPLY", v, 0.72), col, lin(dirt))
    # a net of fine creases, sharp, the way worn cloth holds them: a dark line and a lit lip
    cr = crumple(nb, uv, crum)
    col = nb.mix(M("MULTIPLY", cr[0], 0.55 * crum), col, lin(dirt))
    col = nb.mix(M("MULTIPLY", cr[1], 0.30 * crest * crum), col, lin(worn))
    # seams: a pressed groove, the lap's pale rubbed lip on one side, two rows of stitches
    d = M("ABSOLUTE", seam)
    groove = M("SUBTRACT", 1.0, S(d, 0.3, 1.3))
    # the dirt he carries lies along the seams, brown, nowhere else
    near = M("MULTIPLY", M("SUBTRACT", 1.0, S(d, 1.5, 13.0)), S(M("ADD", n2, M("MULTIPLY", n3, 0.7)), -0.3, 0.7))
    col = nb.mix(M("MULTIPLY", near, 0.30), col, lin("#4a3c2e"))
    lip = M("MULTIPLY", S(seam, 0.4, 1.2), M("SUBTRACT", 1.0, S(seam, 1.6, 3.2)))
    lip = M("MULTIPLY", lip, S(M("ADD", n2, M("MULTIPLY", n3, 0.6)), -0.9, 0.4))
    dash = S(M("ABSOLUTE", M("SUBTRACT", M("FRACT", M("DIVIDE", al, 3.6)), 0.5)), 0.12, 0.2)
    row = M("MAXIMUM", M("SUBTRACT", 1.0, S(M("ABSOLUTE", M("SUBTRACT", seam, 2.4)), 0.35, 0.6)),
            M("SUBTRACT", 1.0, S(M("ABSOLUTE", M("SUBTRACT", seam, 7.6)), 0.35, 0.6)))
    th = M("MULTIPLY", row, dash)
    col = nb.mix(M("MULTIPLY", lip, 0.55), col, lin(worn))
    col = nb.mix(M("MULTIPLY", groove, 0.85), col, lin(dirt))
    col = nb.mix(M("MULTIPLY", th, 0.30), col, lin("#8f826f"))
    h = M("ADD", M("MULTIPLY", M("SUBTRACT", lum, 1.0), 0.00006), M("ADD", M("MULTIPLY", grid, 0.00005), M("MULTIPLY", n3, 0.00012)))
    h = M("ADD", h, M("ADD", M("MULTIPLY", groove, -0.0011), M("ADD", M("MULTIPLY", M("SUBTRACT", 1.0, S(seam, 7.0, 10.0)), M("MULTIPLY", S(seam, 0.0, 1.0), 0.0006)), M("MULTIPLY", th, 0.00025))))
    h = M("ADD", h, cr[2])
    p = K.principled(nb, base=col, rough=M("SUBTRACT", rough, M("MULTIPLY", w, 0.05)), spec=0.22, sheen=sheen, sheen_rough=0.45, normal=nb.bump(h))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(lin(albedo)) + (1.0,)
    return mat


def fleece(mat, albedo="#403930", pale="#6d6457", dirt="#070605", rough=0.92):
    """The scarf: a soft washed knit, olive-grey, dark in the creases, brushed pale on the folds; a hem stitched along the rim
    (`rim`, mm from the rolled edge)."""
    nb = K.new_tree(mat)
    M, S = nb.math, nb.smoothstep
    uv = nb.uv("UV.Real")
    rel, rim = nb.attr("relief"), nb.attr("rim")
    n1 = nb.noise_signed(uv, 14.0, 4.0, 0.6)
    n2 = nb.noise_signed(uv, 60.0, 4.0, 0.65)
    n3 = nb.noise_signed(uv, 420.0, 3.0, 0.7)
    twill = M("SINE", M("MULTIPLY", M("ADD", nb.separate(uv)[0], M("MULTIPLY", nb.separate(uv)[1], 0.7)), 2 * 3.14159 / 0.0021))
    var = M("ADD", 1.0, M("ADD", M("MULTIPLY", n1, 0.22), M("ADD", M("MULTIPLY", n2, 0.18), M("ADD", M("MULTIPLY", n3, 0.16), M("MULTIPLY", twill, 0.10)))))
    col = nb.vmath("SCALE", lin(albedo), scale=M("MAXIMUM", var, 0.2))
    w = M("MULTIPLY", S(M("ADD", rel, M("MULTIPLY", n2, 1.6)), 0.5, 6.5), 0.55)
    col = nb.mix(w, col, lin(pale))
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=False, only_local=False, inputs={"Distance": 0.030}).outputs["AO"]
    v = M("ADD", M("MULTIPLY", S(M("MULTIPLY", rel, -1.0), 0.0, 3.4), 0.95), M("MULTIPLY", S(M("SUBTRACT", 1.0, ao), 0.18, 0.7), 0.8), clamp=True)
    col = nb.mix(M("MULTIPLY", v, 0.90), col, lin(dirt))
    d = M("ABSOLUTE", M("SUBTRACT", rim, 11.0))
    groove = M("SUBTRACT", 1.0, S(d, 0.6, 2.0))
    col = nb.mix(M("MULTIPLY", groove, 0.55), col, lin(dirt))
    h = M("ADD", M("MULTIPLY", n3, 0.00022), M("ADD", M("MULTIPLY", twill, 0.00005), M("MULTIPLY", groove, -0.0010)))
    cr = crumple(nb, uv, 0.8)
    col = nb.mix(M("MULTIPLY", cr[0], 0.40), col, lin(dirt))
    h = M("ADD", h, cr[2])
    p = K.principled(nb, base=col, rough=rough, spec=0.2, sheen=0.12, sheen_rough=0.5, normal=nb.bump(h))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(lin(albedo)) + (1.0,)
    return mat


LIP = [(0, .85), (5, .97), (10, .93), (15, .43), (19, .43), (28, .52), (39, .52)]      # the scarf by mm from its edge, over the last: the roll rubbed paler, its underside dark


def knit(mat, albedo="#2c261f", worn="#5b5346", dark="#070605", rough=0.93, wale=0.0026, course=0.0021):
    """The scarf since 2026-12-24: a heavy jersey knit, dark olive-brown, its stitches big enough to see close up (columns of V, `wale` m
    apart, `course` m a row) but washed uneven: they wander, swell and felt over in patches. `hollow` (from the mesh, shirt_scarf.hollows)
    goes near black, softly; the ridges (`relief`) are rubbed a little paler; LIP sets off the rolled edge (`rim`: mm from it)."""
    nb = K.new_tree(mat)
    M, S = nb.math, nb.smoothstep
    uv = nb.uv("UV.Real")
    rel, rim, hol = nb.attr("relief"), nb.attr("rim"), nb.attr("hollow")
    n0 = nb.noise_signed(uv, 34.0, 2.0, 0.5)
    n1 = nb.noise_signed(uv, 13.0, 4.0, 0.6)
    n2 = nb.noise_signed(uv, 85.0, 4.0, 0.65)
    n3 = nb.noise_signed(uv, 900.0, 3.0, 0.7)
    n4 = nb.noise_signed(uv, 260.0, 3.0, 0.6)
    sep = nb.separate(uv)
    x = M("ADD", M("MULTIPLY", sep[0], 1 / wale), M("ADD", M("MULTIPLY", n0, 0.7), M("MULTIPLY", n4, 0.05)))      # the columns wander
    fx = M("ABSOLUTE", M("SUBTRACT", M("FRACT", x), 0.5))                                  # 0 in the middle of a column, .5 between two
    y = M("ADD", M("ADD", M("MULTIPLY", sep[1], 1 / course), M("MULTIPLY", fx, 1.5)), M("ADD", M("MULTIPLY", n1, 1.3), M("MULTIPLY", n4, 0.06)))
    leg = M("ADD", 0.5, M("MULTIPLY", M("SINE", M("MULTIPLY", y, 2 * 3.14159)), 0.5))      # the slanting legs of the stitches
    gap = S(M("ADD", fx, M("MULTIPLY", n4, 0.07)), 0.28, 0.50)
    st = M("MULTIPLY", M("ADD", 0.35, M("MULTIPLY", leg, 0.65)), M("SUBTRACT", 1.0, M("MULTIPLY", gap, 0.85)))      # 0 in the holes, 1 on the yarn
    felt = S(M("ADD", n2, M("MULTIPLY", n1, 0.7)), -0.10, 0.55)                            # patches where the stitches are fulled together
    st = M("ADD", M("MULTIPLY", st, M("SUBTRACT", 1.0, M("MULTIPLY", felt, 0.45))), M("MULTIPLY", felt, 0.26))
    var = M("ADD", M("ADD", 0.70, M("MULTIPLY", st, 0.55)), M("ADD", M("MULTIPLY", n1, 0.24), M("ADD", M("MULTIPLY", n2, 0.12), M("MULTIPLY", n3, 0.16))))
    col = nb.vmath("SCALE", lin(albedo), scale=M("MAXIMUM", var, 0.2))
    crest = S(M("ADD", rel, M("ADD", M("MULTIPLY", n2, 0.9), M("MULTIPLY", n4, 0.3))), 0.4, 8.0)
    wear = M("MULTIPLY", M("MULTIPLY", crest, S(M("ADD", n1, M("MULTIPLY", n2, 0.3)), -0.9, 0.6)), M("ADD", 0.25, M("MULTIPLY", st, 0.75)))
    col = nb.mix(M("MULTIPLY", wear, 0.95), col, lin(worn))
    deep = M("ADD", hol, M("MULTIPLY", S(M("MULTIPLY", rel, -1.0), 1.0, 7.0), 0.35), clamp=True)
    col = nb.mix(M("MULTIPLY", deep, 0.92), col, lin(dark))
    nt = mat.node_tree
    lip = nt.nodes.new("ShaderNodeValToRGB")
    lip.color_ramp.interpolation = "B_SPLINE"
    e = lip.color_ramp.elements
    for mm, _ in LIP[1:-1]:
        e.new(mm / 40)
    for k, (mm, v) in zip(e, LIP):
        k.position, k.color = mm / 40, (v, v, v, 1)
    nt.links.new(M("DIVIDE", rim, 40.0), lip.inputs[0])
    col = nb.vmath("SCALE", nb.vmath("MULTIPLY", col, lip.outputs[0]), scale=1 / LIP[-1][1])
    h = M("ADD", M("MULTIPLY", st, 0.00040), M("ADD", M("MULTIPLY", n3, 0.00014), M("MULTIPLY", n2, 0.00015)))
    p = K.principled(nb, base=col, rough=rough, spec=0.18, sheen=0.10, sheen_rough=0.5, normal=nb.bump(h))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(lin(albedo)) + (1.0,)
    return mat
