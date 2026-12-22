"""The gloves' own finishes (2026-12-22; gloves.md section 14): worn black leather, stretch knit, moulded rubber, a neoprene
cuff. Noise and grain live on the rest mesh (`rest_pos`), so they stay on the hand in any pose. gloves.py writes the
distances the seams, creases and stitches are drawn from, in mm, as point attributes on the shell and the plates:
  seam (to the nearest seam line)  along (mm along it)  crease (signed, along the finger from the nearest joint)
  flex (0..1, how much that joint creases)  ed (from a plate's own rim; 99 on the shell)  hi (0..1, what stands proud)
Rubbed-pale high spots come from `hi` and the inside occlusion (convexity), broken by noise: never an outline.
"""
from lib import mat_core as K, mat_catalogue as C


def lin(h):
    return C.hex_to_linear(h)


def hide(mat, base, worn="#77695c", dirt="#0c0a09", rough=0.56, rough_worn=0.40, spec=0.42, grain=1.0, grain_mm=0.9, wear=1.0,
         knit=0.0, seam=1.0, crease=1.0, rib=0.0, rim=1.0, grime=0.9, dust=0.08, warm=0.18, mottle=0.5):
    nb = K.new_tree(mat)
    P = nb.vmath("SCALE", nb.attr("rest_pos", out="Vector"), scale=1000.0)
    nA = nb.noise_signed(P, 1 / 26.0, 3.0, 0.6)
    nB = nb.noise_signed(P, 1 / 6.0, 4.0, 0.65)
    nC = nb.noise_signed(P, 1 / 1.3, 3.0, 0.65)
    ed, sm, al = nb.attr("ed"), nb.attr("seam"), nb.attr("along")
    cr, fx, hi = nb.attr("crease"), nb.attr("flex"), nb.attr("hi")
    ao_i = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=True, only_local=True, inputs={"Distance": 0.0045}).outputs["AO"]
    conv = nb.smoothstep(nb.math("SUBTRACT", 1.0, ao_i), 0.10, 0.55)
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=False, only_local=False, inputs={"Distance": 0.007}).outputs["AO"]
    occ = nb.smoothstep(nb.math("SUBTRACT", 1.0, ao), 0.25, 0.85)
    # grain: leather's pebble (cells) or a knit's rows
    cell = nb.voronoi(nb.vmath("ADD", P, nb.vmath("SCALE", nb.combine(nB, nC, nA), scale=0.35)), 1.0 / grain_mm, feature="DISTANCE_TO_EDGE")
    peb = nb.smoothstep(cell, 0.0, 0.22)
    h = nb.math("MULTIPLY", peb, 0.000045 * grain)
    if knit:
        x, y, z = nb.separate(P)
        k = nb.math("MULTIPLY", nb.math("SINE", nb.math("MULTIPLY", nb.math("ADD", x, z), 4.6)), nb.math("SINE", nb.math("MULTIPLY", nb.math("SUBTRACT", y, z), 4.6)))
        h = nb.math("ADD", h, nb.math("MULTIPLY", k, 0.00010 * knit))
        peb = nb.math("ADD", 0.75, nb.math("MULTIPLY", k, 0.25 * knit))
    # value
    f = nb.math("ADD", 1.0, nb.math("MULTIPLY", nb.math("ADD", nA, nb.math("ADD", nb.math("MULTIPLY", nB, 0.5), nb.math("MULTIPLY", nC, 0.25))), 0.5 * mottle))
    col = nb.vmath("SCALE", lin(base), scale=nb.math("MULTIPLY", nb.math("MAXIMUM", f, 0.3), nb.math("ADD", 0.78, nb.math("MULTIPLY", peb, 0.22))))
    # creases: three folds across the bend and finer ones between, wandering
    if crease:
        cw = nb.math("ADD", cr, nb.math("ADD", nb.math("MULTIPLY", nB, 0.9), nb.math("MULTIPLY", nA, 0.8)))
        fold = 0.0
        for c0, w, a in ((-4.6, 0.75, 0.7), (-0.3, 0.95, 1.0), (4.2, 0.75, 0.75), (-2.3, 0.4, 0.4), (2.1, 0.4, 0.4)):
            d = nb.math("DIVIDE", nb.math("SUBTRACT", cw, c0), w)
            g = nb.math("MULTIPLY", nb.math("EXPONENT", nb.math("MULTIPLY", nb.math("MULTIPLY", d, d), -1.0)), a)
            fold = g if isinstance(fold, float) else nb.math("MAXIMUM", fold, g)
        fold = nb.math("MULTIPLY", nb.math("MULTIPLY", fold, fx), nb.smoothstep(nB, -1.2, 0.2))
        h = nb.math("SUBTRACT", h, nb.math("MULTIPLY", fold, 0.00055 * crease))
        col = nb.mix(nb.math("MULTIPLY", fold, 0.6 * crease), col, lin(dirt))
    # rubbed high spots
    w = nb.math("ADD", nb.math("MULTIPLY", hi, 0.75), nb.math("ADD", nb.math("MULTIPLY", conv, 0.5), nb.math("ADD", nb.math("MULTIPLY", nA, 0.22), nb.math("ADD", nb.math("MULTIPLY", nB, 0.24), nb.math("MULTIPLY", nC, 0.14)))))
    w = nb.math("SUBTRACT", w, nb.math("MULTIPLY", occ, 0.8))
    w1 = nb.math("MULTIPLY", nb.smoothstep(w, 0.40, 1.15), 0.80 * wear, clamp=True)
    w2 = nb.math("MULTIPLY", nb.smoothstep(w, 0.90, 1.40), 0.85 * wear, clamp=True)
    wc = nb.vmath("SCALE", lin(worn), scale=nb.math("ADD", 0.62, nb.math("MULTIPLY", peb, 0.38)))
    col = nb.mix(w1, col, nb.vmath("SCALE", wc, scale=0.55))
    col = nb.mix(w2, col, wc)
    if warm:                                 # brown showing where the black has rubbed off
        col = nb.mix(nb.math("MULTIPLY", nb.math("MULTIPLY", w1, nb.smoothstep(nA, -0.3, 0.7)), warm), col, nb.vmath("MULTIPLY", col, (1.32, 0.98, 0.76)))
    # a plate's rim: a dark moulded groove 2.4 mm in, and ribs across
    if rim:
        g = nb.math("SUBTRACT", 1.0, nb.smoothstep(nb.math("ABSOLUTE", nb.math("SUBTRACT", ed, 2.5)), 0.25, 0.75))
        h = nb.math("SUBTRACT", h, nb.math("MULTIPLY", g, 0.00045 * rim))
        col = nb.mix(nb.math("MULTIPLY", g, 0.65 * rim), col, lin(dirt))
    if rib:
        t = nb.math("SINE", nb.math("MULTIPLY", al, 2 * 3.14159 / 2.6))
        rr = nb.math("MULTIPLY", nb.smoothstep(t, -0.5, 0.6), nb.smoothstep(ed, 3.2, 4.0))
        h = nb.math("ADD", h, nb.math("MULTIPLY", rr, 0.00035 * rib))
        col = nb.vmath("SCALE", col, scale=nb.math("ADD", 1.0 - 0.25 * rib, nb.math("MULTIPLY", rr, 0.35 * rib)))
    # seams: a pressed groove, a row of thread each side
    if seam:
        g = nb.math("SUBTRACT", 1.0, nb.smoothstep(sm, 0.25, 0.95))
        h = nb.math("SUBTRACT", h, nb.math("MULTIPLY", g, 0.0008 * seam))
        col = nb.mix(nb.math("MULTIPLY", g, 0.85 * seam, clamp=True), col, lin(dirt))
        lnn = nb.math("SUBTRACT", 1.0, nb.smoothstep(nb.math("ABSOLUTE", nb.math("SUBTRACT", sm, 1.9)), 0.20, 0.45))
        dash = nb.smoothstep(nb.math("ABSOLUTE", nb.math("SUBTRACT", nb.math("FRACT", nb.math("DIVIDE", al, 2.6)), 0.5)), 0.12, 0.2)
        th = nb.math("MULTIPLY", lnn, dash)
        h = nb.math("ADD", h, nb.math("SUBTRACT", nb.math("MULTIPLY", th, 0.00022), nb.math("MULTIPLY", lnn, 0.00018)))
        col = nb.mix(nb.math("MULTIPLY", th, 0.45 * seam), col, lin("#6a6056"))
    g = nb.math("MULTIPLY", occ, nb.math("ADD", 0.85, nb.math("MULTIPLY", nB, 0.3)), clamp=True)
    col = nb.mix(nb.math("MULTIPLY", g, grime), col, lin(dirt))
    du = nb.math("MULTIPLY", nb.smoothstep(nb.math("ADD", nb.math("MULTIPLY", nA, 0.8), nb.math("MULTIPLY", nB, 0.5)), -0.1, 1.0), dust, clamp=True)
    col = nb.mix(du, col, lin("#5f5548"))
    r = nb.math("ADD", nb.mix(w1, rough, rough_worn, kind="FLOAT"), nb.math("ADD", nb.math("MULTIPLY", nB, 0.05), nb.math("MULTIPLY", g, 0.15)), clamp=True)
    p = K.principled(nb, base=col, rough=r, spec=spec, normal=nb.bump(h))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(lin(base)) + (1.0,)
    return mat


TABLE = {
    # the back: supple black leather gone brown-grey; the palm: the same hide, greasier; no knit left in the picture's glove
    "Glove.Mat.Knit": dict(base="#1f1e1d", worn="#84796e", rough=0.50, grain_mm=0.9, grain=1.0, rim=0.0),
    "Glove.Mat.Palm": dict(base="#201e1d", worn="#80746a", rough=0.46, grain_mm=0.8, grain=0.8, rim=0.0, wear=1.0),
    "Glove.Mat.Cuff": dict(base="#24262a", worn="#6a655f", rough=0.72, grain=0.0, knit=1.0, rim=0.0, crease=0.0, wear=0.5, warm=0.2, spec=0.3),
    # the moulded guard: harder, a shade lighter, satin
    "Glove.Mat.Guard": dict(base="#262524", worn="#c2b4a6", rough=0.44, rough_worn=0.30, spec=0.5, grain_mm=0.7, grain=0.6, seam=0.0, crease=0.0, wear=1.15, rim=1.0),
    "Glove.Mat.Panel": dict(base="#2a2826", worn="#94867a", rough=0.54, rough_worn=0.42, spec=0.45, grain_mm=0.7, grain=0.8, seam=0.0, crease=0.0, wear=0.9, rim=1.2, rib=0.8),
    "Glove.Mat.Pad": dict(base="#272524", worn="#94857a", rough=0.50, rough_worn=0.36, spec=0.48, grain_mm=0.7, grain=0.7, seam=0.0, crease=0.0, wear=1.1, rim=0.8, rib=0.9),
}


def apply(coll):
    """Swap gloves.py's flat colours for these, in place (the materials keep their names)."""
    import bpy
    done = []
    for ob in coll.all_objects:
        if ob.type == "MESH":
            for m in ob.data.materials:
                if m is not None and m.name in TABLE and m.name not in done:
                    hide(m, **TABLE[m.name])
                    done.append(m.name)
    return done
