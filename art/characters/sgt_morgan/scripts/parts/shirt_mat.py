"""The combat shirt's sleeve cloth (2026-12-22; shirt.md section 14): a dark worn ripstop, driven by what shirt_sleeves writes
on every vertex: relief (mm above the smooth sleeve: crests rubbed pale, valleys dark), seam (mm from the nearest seam, signed)
and al (mm along it, for the stitches). Node tree through lib.mat_core, as carrier_mat."""
from lib import mat_core as K, mat_catalogue as C

R000_LUM = 0.0620


def lin(h):
    return C.hex_to_linear(h)


def sleeve(mat, albedo="#2b2a2a", worn="#746c62", dirt="#0f0d0b", rough=0.80, crest=0.36, tile=0.11, sheen=0.10):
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
    var = M("MULTIPLY", var, M("ADD", 1.0, M("ADD", M("MULTIPLY", n1, 0.18), M("ADD", M("MULTIPLY", n2, 0.14), M("MULTIPLY", slub, 0.16)))))
    col = nb.vmath("SCALE", lin(albedo), scale=M("MAXIMUM", var, 0.1))
    x, y, _z = nb.separate(uv)
    # ripstop: a heavier yarn every 5.5 mm both ways
    def yarn(c):
        f = M("ABSOLUTE", M("SUBTRACT", M("FRACT", M("DIVIDE", c, 0.0055)), 0.5))
        return M("SUBTRACT", 1.0, S(f, 0.05, 0.12))
    grid = M("MAXIMUM", yarn(x), yarn(y))
    col = nb.vmath("SCALE", col, scale=M("ADD", 1.0, M("MULTIPLY", grid, 0.05)))
    # crests rubbed pale, valleys dark with dirt
    w = M("MULTIPLY", S(M("ADD", rel, M("ADD", M("MULTIPLY", n2, 1.0), M("MULTIPLY", n3, 0.5))), 0.6, 4.2), M("ADD", 0.65, M("MULTIPLY", n1, 0.4)), clamp=True)
    scuff = M("MULTIPLY", S(M("ADD", M("MULTIPLY", n2, 0.6), M("MULTIPLY", n3, 0.55)), 0.7, 1.1), 0.22)
    col = nb.mix(M("MULTIPLY", M("MAXIMUM", w, scuff), crest), col, lin(worn))
    v = S(M("MULTIPLY", rel, -1.0), 0.2, 3.0)
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=False, only_local=False, inputs={"Distance": 0.018}).outputs["AO"]
    v = M("ADD", M("MULTIPLY", v, 0.5), M("MULTIPLY", S(M("SUBTRACT", 1.0, ao), 0.25, 0.85), 0.7), clamp=True)
    col = nb.mix(M("MULTIPLY", v, 0.8), col, lin(dirt))
    # seams: a pressed groove, the lap's pale rubbed lip on one side, two rows of stitches
    d = M("ABSOLUTE", seam)
    groove = M("SUBTRACT", 1.0, S(d, 0.3, 1.3))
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
    p = K.principled(nb, base=col, rough=M("SUBTRACT", rough, M("MULTIPLY", w, 0.05)), spec=0.30, sheen=sheen, sheen_rough=0.45, normal=nb.bump(h))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(lin(albedo)) + (1.0,)
    return mat
