"""The carbine's own finishes (2026-12-22; carbine.md section 12): a used service gun.

One graph for every hard finish, in the gun's own frame (object space: every Carbine.* mesh keeps its vertices in
Carbine.Root's frame, x along the bore from the trigger, y to the gun's left, z up, metres), so wear can be put where hands,
slings and tables rub (HOT) and paint where it was sprayed (PAINT), whatever part it falls on, and the pose, the export's
re-parenting and the bake leave it alone. Needs no UVs and no painted edges:
  convex edges   = 1 - AO(inside, 1.5 and 4 mm): rays into the solid that leave it at once; real edge distance, true normals,
                   so the weighted normals that hid the library's edge mask (carbine.md section 11) do not matter
  recesses       = 1 - AO(outside, 7 mm)
Wear is never the edge mask alone: it is edge + patches (noise at 30 and 6 mm) + HOT against a threshold, so most edges
stay black and a few are down to grey aluminium.
"""
from lib import mat_core as K, mat_catalogue as C


def lin(h):
    return C.hex_to_linear(h)


# (centre mm, radius mm, strength): what gets rubbed. Magwell lip, charging handle, selector, bolt catch, port, latch, crowns
HOT = [
    ((32, -14, -84), 40, 1.0), ((112, -14, -78), 26, 0.8), ((112, -14, -45), 20, 0.5),         # magwell lip and its front corner
    ((-82, 0, 19), 26, 1.0),                                                                       # charging handle
    ((-28, 17, -30), 24, 0.9), ((32, 15, -30), 20, 0.8), ((48, -15, -38), 14, 0.9),               # selector, bolt catch, mag release
    ((25, -20, -34), 30, 0.55), ((8, -24, 15), 18, 1.0), ((-14, -22, 6), 22, 0.7),                # dust cover's free edge, deflector, forward assist
    ((109, -16, -24), 14, 0.8), ((-61, -16, -24), 14, 0.8),                                      # pivot and takedown pins
    ((459, 0, 10), 34, 0.8), ((455, 0, -18), 30, 0.7), ((300, 0, -19), 60, 0.45),                # handguard mouth, its bottom
    ((-36, 0, 82), 14, 0.5), ((240, -46, 16), 18, 0.8), ((547, 0, 0), 20, 0.9),                   # turret, light bezel, muzzle
    ((-32, 0, -86), 26, 0.8), ((330, 0, 30), 70, 0.45), ((60, 0, 30), 60, 0.35),                  # trigger guard, rail crowns
    ((66, -12, -140), 46, 0.45), ((50, -12, -200), 30, 0.8),                                       # magazine ribs, floorplate
    ((-150, -14, -40), 22, 0.7), ((-280, 0, -108), 30, 0.6), ((-300, 0, 18), 30, 0.5),            # stock latch corner, toe, comb
]

# sprayed tan bands on the right side: (x0, x1, z0, z1 mm, coverage 0..1): the drawn accents at real places
PAINT = [
    (-256, -150, -5.0, 4.8, 0.86),      # along the stock's housing
    (-161, -130, -41, -20, 0.62),        # round the sling socket
    (-74, -26, 0.5, 13.4, 0.82),         # upper, behind the forward assist
    (-12, 40, 13.6, 19.5, 0.58),         # upper, a worn band over the port
    (62, 74, -52, -38, 0.46), (94, 105, -60, -48, 0.46),     # magwell, two dabs
    (106, 119, -31, -19, 0.62),          # pivot-pin ear
    (170, 212, 2.0, 19.0, 0.55),         # handguard, behind the hand, onto the bevel
    (398, 436, 5.0, 17.0, 0.36),         # handguard, ahead of the hand
]


def hot_field(nb, pmm):
    tot = 0.0
    for c, r, s in HOT:
        d = nb.vmath("DISTANCE", pmm, c)
        g = nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, nb.smoothstep(d, 0.35 * r, 1.25 * r)), s)
        tot = g if isinstance(tot, float) else nb.math("MAXIMUM", tot, g)
    return tot




def paint_field(nb, pmm, nrm, warp):
    """0..~1.3: how much paint was put down here (soft brushed limits), right side only."""
    x, y, z = nb.separate(pmm)
    xw = nb.math("ADD", x, nb.math("MULTIPLY", warp, 2.6))
    zw = nb.math("ADD", z, nb.math("MULTIPLY", warp, 1.1))
    tot = None
    for x0, x1, z0, z1, cov in PAINT:
        mx = nb.math("MULTIPLY", nb.smoothstep(xw, x0 - 1.5, x0 + 2.5), nb.math("SUBTRACT", 1.0, nb.smoothstep(xw, x1 - 5.0, x1 + 3.0)))
        mz = nb.math("MULTIPLY", nb.smoothstep(zw, z0 - 0.6, z0 + 0.8), nb.math("SUBTRACT", 1.0, nb.smoothstep(zw, z1 - 0.8, z1 + 0.6)))
        m = nb.math("MULTIPLY", nb.math("MULTIPLY", mx, mz), cov)
        tot = m if tot is None else nb.math("MAXIMUM", tot, m)
    ny = nb.separate(nrm)[1]
    return nb.math("MULTIPLY", tot, nb.math("MULTIPLY", nb.smoothstep(nb.math("MULTIPLY", ny, -1.0), 0.25, 0.6), nb.math("SUBTRACT", 1.0, nb.smoothstep(y, -9.0, -6.0))))


def worn(mat, base, thin, bare, rough=0.48, rough_bare=0.34, metal=0.0, bare_metal=1.0, spec=0.5, wear=1.0, edge=1.0, mottle=0.35,
         polish=0.35, scratch=0.6, grime=0.8, dust=0.35, dust_hex="#665f54", grain=1.0, grain_mm=0.35, paint=False, rail_dark=0.0,
         soot=0.0, smear=0.0, coat=0.0, halo_mm=5.0, occ_lo=0.22):
    """halo_mm must stay under the part's wall thickness (magwell and handguard walls are 2.3 to 2.5 mm), or the rays through
    the wall call the whole face an edge. base: the finish; thin: the finish rubbed thin (a broad grey halo); bare: what is under it."""
    nb = K.new_tree(mat)
    P = nb.vmath("SCALE", nb.coords("Object"), scale=1000.0)            # mm
    N = nb.coords("Normal")
    nA = nb.noise_signed(P, 1 / 46.0, 3.0, 0.6)        # broad patches
    nB = nb.noise_signed(P, 1 / 9.0, 4.0, 0.62)        # blotches
    nC = nb.noise_signed(P, 1 / 1.6, 3.0, 0.65)        # chips
    nD = nb.noise_signed(P, 1.0 / grain_mm, 2.0, 0.6)  # the finish's own grain
    ao_i = [nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=True, only_local=True, inputs={"Distance": d}).outputs["AO"] for d in (min(0.0016, 0.7e-3 * halo_mm), 1e-3 * halo_mm)]
    e1 = nb.smoothstep(nb.math("SUBTRACT", 1.0, ao_i[0]), 0.05, 0.42)
    e2 = nb.smoothstep(nb.math("SUBTRACT", 1.0, ao_i[1]), 0.05, 0.50)
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=8, inside=False, only_local=False, inputs={"Distance": 0.008}).outputs["AO"]
    occ = nb.smoothstep(nb.math("SUBTRACT", 1.0, ao), occ_lo, occ_lo + 0.63)
    hot = hot_field(nb, P)
    patch = nb.math("ADD", nb.math("MULTIPLY", nA, 0.35), nb.math("MULTIPLY", nB, 0.20))
    # drive: where rubbing happens at all
    drive = nb.math("ADD", nb.math("ADD", nb.math("MULTIPLY", hot, 0.75), patch), 0.10)
    drive = nb.math("SUBTRACT", drive, nb.math("MULTIPLY", occ, 0.6))
    # the finish itself: broad value changes, oily darker, handled paler
    f = nb.math("ADD", 1.0, nb.math("MULTIPLY", nb.math("ADD", nb.math("MULTIPLY", nA, 0.6), nb.math("ADD", nb.math("MULTIPLY", nB, 0.26), nb.math("MULTIPLY", nD, 0.14))), mottle))
    col = nb.vmath("SCALE", lin(base), scale=nb.math("MAXIMUM", f, 0.25))
    r = nb.math("ADD", rough, nb.math("ADD", nb.math("MULTIPLY", nB, 0.05), nb.math("MULTIPLY", nD, 0.03)))
    # handled: a grey sheen on open faces where it is rubbed but not through
    calm = nb.math("ADD", nb.math("ADD", nb.math("MULTIPLY", hot, 0.7), 0.15), nb.math("ADD", nb.math("MULTIPLY", nA, 0.42), nb.math("ADD", nb.math("MULTIPLY", nB, 0.10), nb.math("MULTIPLY", nC, 0.04))))
    calm = nb.math("SUBTRACT", calm, nb.math("MULTIPLY", occ, 0.6))      # smoother than the wear itself: a rub, not a stain
    pol = nb.math("MULTIPLY", nb.smoothstep(calm, -0.1, 1.05), polish)
    col = nb.mix(pol, col, lin(thin))
    r = nb.math("SUBTRACT", r, nb.math("MULTIPLY", pol, 0.10))
    if smear:                                              # directional rubbing along the bore: slings, cases, holsters
        sm = nb.smoothstep(nb.math("ADD", nb.noise_signed(nb.vmath("MULTIPLY", P, (0.012, 0.42, 0.42)), 1.0, 4.0, 0.6), nb.math("MULTIPLY", nA, 0.4)), 0.15, 1.1)
        col = nb.mix(nb.math("MULTIPLY", sm, smear), col, lin(thin))
    # thinned halo at the edges, then the bare core
    t1 = nb.math("ADD", nb.math("MULTIPLY", e2, 0.75), nb.math("ADD", nb.math("MULTIPLY", drive, 0.62), nb.math("MULTIPLY", nC, 0.16)))
    halo = nb.math("MULTIPLY", nb.math("MULTIPLY", nb.smoothstep(t1, 0.62, 1.15), nb.smoothstep(e2, 0.02, 0.3)), 0.85 * edge, clamp=True)
    col = nb.mix(halo, col, lin(thin))
    t2 = nb.math("ADD", nb.math("MULTIPLY", e1, 0.80), nb.math("ADD", nb.math("MULTIPLY", drive, 0.72), nb.math("MULTIPLY", nC, 0.26)))
    core = nb.math("MULTIPLY", nb.math("MULTIPLY", nb.smoothstep(t2, 1.02 - 0.12 * wear, 1.20 - 0.12 * wear), nb.smoothstep(e1, 0.1, 0.35)), min(1.0, wear), clamp=True)
    if rail_dark:                                       # 90 teeth all worn alike read as a zebra: most stay black, runs of them go
        keep_r = nb.math("ADD", 0.12, nb.math("MULTIPLY", nb.smoothstep(nA, 0.15, 0.6), 0.55))
        core = nb.math("MULTIPLY", core, nb.mix(nb.smoothstep(nb.separate(P)[2], 21.0, 23.0), 1.0, keep_r, kind="FLOAT"))
    # scratches: long along the bore, short across, a few deep ones; only where it is handled
    def lines(v, lo, hi):
        return nb.smoothstep(nb.noise_signed(v, 1.0, 1.0, 0.5), lo, hi)
    rot = nb.node("ShaderNodeVectorRotate", rotation_type="Y_AXIS", inputs={"Vector": P, "Angle": 0.55}).outputs[0]
    rot2 = nb.node("ShaderNodeVectorRotate", rotation_type="Y_AXIS", inputs={"Vector": P, "Angle": -1.1}).outputs[0]
    s1 = lines(nb.vmath("MULTIPLY", P, (0.035, 1.5, 1.5)), 0.84, 1.02)
    s2 = lines(nb.vmath("MULTIPLY", rot, (0.07, 1.3, 1.3)), 0.90, 1.05)
    s3 = lines(nb.vmath("MULTIPLY", rot2, (0.10, 1.1, 1.1)), 0.94, 1.06)
    sc = nb.math("MULTIPLY", nb.math("MAXIMUM", nb.math("MAXIMUM", s1, s2), s3), nb.math("MULTIPLY", nb.smoothstep(drive, -0.15, 0.7), scratch))
    col = nb.mix(nb.math("MULTIPLY", sc, 0.75), col, lin(thin))
    # tan paint, laid over the finish and rubbed away: gone from edges and scratches first
    pm = None
    if paint:
        pf = paint_field(nb, P, N, nB)
        keep = nb.math("SUBTRACT", nb.math("ADD", pf, nb.math("ADD", nb.math("MULTIPLY", nC, 0.17), nb.math("MULTIPLY", nB, 0.24))),
                       nb.math("ADD", nb.math("MULTIPLY", e2, 0.40), nb.math("MULTIPLY", sc, 0.5)))
        pm = nb.math("MULTIPLY", nb.smoothstep(keep, 0.27, 0.47), nb.smoothstep(pf, 0.05, 0.25))
        pc = nb.vmath("SCALE", lin("#9c7a4c"), scale=nb.math("ADD", 1.0, nb.math("MULTIPLY", nb.math("ADD", nB, nb.math("MULTIPLY", nC, 0.5)), 0.22)))
        ghost = nb.math("MULTIPLY", nb.smoothstep(pf, 0.05, 0.5), 0.10)        # what is left in the finish's pores
        col = nb.mix(ghost, col, lin("#7d6240"))
        col = nb.mix(pm, col, pc)
        r = nb.math("ADD", r, nb.math("MULTIPLY", pm, 0.16))
        core = nb.math("MULTIPLY", core, nb.math("SUBTRACT", 1.0, nb.math("MULTIPLY", pm, 0.7)))
    # grime in recesses, soot at the muzzle, dust on what faces up and round the corners
    x, _y, z = nb.separate(P)
    if rail_dark:
        up = nb.smoothstep(z, 21.0, 23.0)
        col = nb.vmath("SCALE", col, scale=nb.math("SUBTRACT", 1.0, nb.math("MULTIPLY", up, rail_dark)))
        r = nb.math("ADD", r, nb.math("MULTIPLY", up, 0.16))
        spec = nb.math("SUBTRACT", spec, nb.math("MULTIPLY", up, 0.55 * spec))
    g = nb.math("MULTIPLY", occ, nb.math("ADD", 0.85, nb.math("MULTIPLY", nB, 0.3)), clamp=True)
    col = nb.mix(nb.math("MULTIPLY", g, 0.9 * grime), col, lin("#0b0a09"))
    if soot:
        so = nb.math("MULTIPLY", nb.smoothstep(nb.math("ADD", x, nb.math("MULTIPLY", nB, 8.0)), 515.0, 552.0), soot)
        col = nb.mix(so, col, lin("#090808"))
        core = nb.math("MULTIPLY", core, nb.math("SUBTRACT", 1.0, nb.math("MULTIPLY", so, 0.6)))
    ring = nb.math("MULTIPLY", nb.smoothstep(occ, 0.02, 0.35), nb.math("SUBTRACT", 1.0, nb.smoothstep(occ, 0.35, 0.8)))
    nz = nb.separate(nb.geometry("Normal"))[2]
    du = nb.math("MULTIPLY", nb.math("ADD", nb.math("MULTIPLY", ring, 0.7), nb.math("MULTIPLY", nb.smoothstep(nz, 0.1, 0.9), 0.35)),
                 nb.math("MULTIPLY", nb.smoothstep(nb.math("ADD", nb.math("MULTIPLY", nB, 0.6), nA), -0.9, 1.0), dust), clamp=True)
    col = nb.mix(du, col, lin(dust_hex))
    r = nb.math("ADD", r, nb.math("ADD", nb.math("MULTIPLY", g, 0.12), nb.math("MULTIPLY", du, 0.25)))
    # bare metal last
    bc = nb.vmath("SCALE", lin(bare), scale=nb.math("ADD", 0.92, nb.math("MULTIPLY", nC, 0.22)))
    col = nb.mix(core, col, bc)
    m = nb.math("ADD", nb.math("MULTIPLY", core, bare_metal), nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, core), nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, pm), metal) if pm is not None else metal), clamp=True)
    r = nb.mix(core, r, nb.math("ADD", rough_bare, nb.math("MULTIPLY", nC, 0.08)), kind="FLOAT")
    h = nb.math("ADD", nb.math("MULTIPLY", nD, 0.000010 * grain), nb.math("ADD", nb.math("MULTIPLY", sc, -0.000030), nb.math("MULTIPLY", core, -0.000025)))
    if pm is not None:
        h = nb.math("ADD", h, nb.math("MULTIPLY", pm, 0.000060))
    p = K.principled(nb, base=col, rough=nb.math("MAXIMUM", r, 0.12, clamp=True), metal=m, spec=spec, normal=nb.bump(h), coat=coat)
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(lin(base)) + (1.0,)
    return mat


def ink(mat, hexc, keep=0.45, rough=0.7):
    """Stencilled ink on 0.06 mm text: eroded to nothing where it is rubbed."""
    nb = K.new_tree(mat)
    P = nb.vmath("SCALE", nb.coords("Object"), scale=1000.0)
    n = nb.math("ADD", nb.math("MULTIPLY", nb.noise_signed(P, 1 / 5.0, 3.0, 0.6), 0.6), nb.math("MULTIPLY", nb.noise_signed(P, 1 / 0.9, 3.0, 0.65), 0.5))
    a = nb.smoothstep(n, 0.5 - 1.1 * keep - 0.12, 0.5 - 1.1 * keep + 0.12)
    col = nb.vmath("SCALE", lin(hexc), scale=nb.math("ADD", 1.0, nb.math("MULTIPLY", n, 0.25)))
    p = K.principled(nb, base=col, rough=rough, spec=0.35, alpha=nb.math("MULTIPLY", a, 0.92))
    K.output(nb, p.outputs[0])
    mat.diffuse_color = tuple(lin(hexc)) + (1.0,)
    return mat


def glass(mat):
    """Coated objective glass seen from outside: near black, a clear reflection, the anti-reflection coat's violet-green."""
    nb = K.new_tree(mat)
    f = nb.node("ShaderNodeLayerWeight", inputs={"Blend": 0.35}).outputs["Facing"]
    tint = nb.mix(nb.smoothstep(f, 0.05, 0.7), (0.30, 0.62, 0.45, 1.0), (0.55, 0.30, 0.75, 1.0))
    p = K.principled(nb, base=(0.0025, 0.003, 0.0045), rough=0.06, spec=0.75, spec_tint=tint)
    K.output(nb, p.outputs[0])
    mat.diffuse_color = (0.02, 0.025, 0.03, 1.0)
    return mat


ALU, STEEL = "#b3b2ae", "#8d8a86"
TABLE = {
    # type III hardcoat on the forged receivers
    "Anodised": ("worn", dict(base="#2a2a2a", thin="#6a6967", bare=ALU, rough=0.37, spec=0.70, wear=1.0, polish=0.50, smear=0.30, paint=True, rail_dark=0.45, dust=0.3, halo_mm=1.9)),
    # the extruded handguard: another maker's anodise, a shade lighter and greyer, matte
    "Handguard": ("worn", dict(base="#313130", thin="#6d6b68", bare=ALU, rough=0.42, spec=0.68, wear=1.0, polish=0.55, smear=0.40, paint=True, rail_dark=0.60, dust=0.32, halo_mm=1.9)),
    # gloss-black hardcoat: buffer tube, castle nut, light, optic
    "Hardcoat": ("worn", dict(base="#151515", thin="#48484a", bare=ALU, rough=0.34, wear=0.9, polish=0.25, scratch=0.5, dust=0.3, grain=0.4)),
    "Polymer": ("worn", dict(base="#262524", thin="#645f58", bare="#77716a", bare_metal=0.0, rough=0.38, rough_bare=0.45, spec=0.6, wear=0.95, polish=0.38,
                             scratch=0.5, paint=True, grain=1.6, grain_mm=0.7, dust=0.2, smear=0.22)),
    "PolymerDark": ("worn", dict(base="#1c1b1a", thin="#46433f", bare="#5d5852", bare_metal=0.0, rough=0.50, rough_bare=0.5, wear=0.7, polish=0.4,
                                 scratch=0.4, grain=3.0, grain_mm=0.9, dust=0.4)),
    "Magazine": ("worn", dict(base="#343434", thin="#76736e", bare="#9a9489", bare_metal=0.0, rough=0.44, rough_bare=0.45, spec=0.6, wear=1.25, polish=0.30,
                              scratch=0.22, grain=2.2, grain_mm=0.7, dust=0.25, smear=0.18, grime=1.25, mottle=0.22, occ_lo=0.06)),
    "MagBase": ("worn", dict(base="#302f2e", thin="#67625a", bare="#8a847a", bare_metal=0.0, rough=0.60, rough_bare=0.55, wear=1.1, polish=0.6,
                             scratch=0.9, grain=2.6, grain_mm=0.7, dust=0.55)),
    "Rubber": ("worn", dict(base="#161514", thin="#3a3733", bare="#4b4640", bare_metal=0.0, rough=0.80, rough_bare=0.8, spec=0.3, wear=0.7, polish=0.5,
                            scratch=0.2, grain=3.0, grain_mm=0.8, dust=0.6)),
    # manganese phosphate: matte, faintly green-grey, porous; rubbed to dull steel
    "Steel": ("worn", dict(base="#353533", thin="#66645f", bare=STEEL, rough=0.60, rough_bare=0.36, metal=0.35, wear=1.1, polish=0.5, dust=0.25, grain=2.2)),
    "SteelBright": ("worn", dict(base="#8b8a88", thin="#a5a4a0", bare="#c4c3bf", rough=0.34, rough_bare=0.25, metal=1.0, wear=1.0, polish=0.5, dust=0.1)),
    "Barrel": ("worn", dict(base="#3a3a37", thin="#6d6a64", bare=STEEL, rough=0.58, rough_bare=0.36, metal=0.35, wear=1.0, polish=0.6, smear=0.35, dust=0.3,
                            grain=2.4, soot=0.3)),
    "Muzzle": ("worn", dict(base="#2a2928", thin="#6e6a64", bare=STEEL, rough=0.52, rough_bare=0.34, metal=0.3, wear=1.3, polish=0.6, dust=0.1, soot=0.55, grain=1.6)),
    "Lens": ("glass", dict()),
    "Stencil": ("ink", dict(hexc="#a9834f", keep=0.42)),
    "Index": ("ink", dict(hexc="#b9b6ae", keep=0.36)),
}


def build(prefix="Carbine.Mat."):
    import bpy
    out = {}
    for k, (kind, a) in TABLE.items():
        m = bpy.data.materials.get(prefix + k) or bpy.data.materials.new(prefix + k)
        out[k] = {"worn": worn, "ink": ink, "glass": glass}[kind](m, **a)
        m["hex"] = a.get("base") or a.get("hexc")
    return out
