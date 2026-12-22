"""The boots' wear, painted per vertex (round 15, 2026-12-22; boots.md §15): each piece its own shade of brown-black, hides
mottled, turned edges and crease crests rubbed pale, dark dirt at the foot of every edge and in the folds, dried mud and dust
low down, scuffs on the toe and heel, chipped pale edges on the sole. The library's recipes keep their grain, weave and
dust; the base colour is multiplied to `boot_paint` (linear RGB; alpha = the roughness) and a fine crackle is bumped in
where `boot_crackle` asks. The library's own masks could only add dust to one even brown, which is what read as moulded.

apply(built, ff): after every material is assigned. lib.materials.get() rebuilds a tree without this: run it again after.
"""
import numpy as np

import boots_form as BF

ss, vn = BF.smoothstep, BF.value_noise
# linear RGB. `leather` is what the pieces are shades of; the mean over the boot is held to round 14's
C = {"leather": (.0240, .0190, .0149), "worn": (.150, .118, .084), "scuff": (.205, .165, .120), "dirt": (.0060, .0048, .0038),
     "mud": (.128, .098, .066), "dust": (.092, .074, .054), "rubber": (.0310, .0330, .0370), "chip": (.150, .148, .145)}
# each piece's shade: value and how brown (towards red, away from blue)
PIECE = {"Quarter": (1.45, -.14), "Counter": (1.35, -.06), "Overlay": (1.15, .0), "Overlay2": (1.15, .04), "ToeCap": (.86, .06), "Stay": (1.45, .16),
         "Cuff": (1.15, .10), "Binding": (1.5, .05), "Lining": (.22, -.05), "Bumper": (1.0, .0)}
AMT = {"mottle": .46, "edge": .92, "edge_mm": 3.1, "crest": .72, "crease": 1.0, "foot": 1.0, "scuff": .50, "mud": .45, "dust": .45, "crackle_mm": .12}


def mix(A, B, m):
    m = np.clip(m, 0, 1)[:, None]
    return A * (1 - m) + np.asarray(B) * m


def points(ob):
    x = np.empty(3 * len(ob.data.vertices), np.float32)
    ob.data.vertices.foreach_get("co", x)
    return x.reshape(-1, 3).astype(float) * 1000.0


def read(ob, name, default=0.0):
    a = ob.data.attributes.get(name)
    if a is None:
        return np.full(len(ob.data.vertices), float(default))
    x = np.empty(len(ob.data.vertices), np.float32)
    a.data.foreach_get("value", x)
    return x.astype(float)


def put(ob, name, x, kind="FLOAT", field="value"):
    a = ob.data.attributes.get(name)
    if a is not None:
        ob.data.attributes.remove(a)
    ob.data.attributes.new(name, kind, "POINT").data.foreach_set(field, np.asarray(x, np.float32).ravel())


def low(P, ff, seed):
    """(mud, dust) from the ground up: caked over the welt and on the lower toe, splashed in patches higher, a film to the ankle."""
    s, h = ff.s_of(P), ff.h_of(P)
    hz = P[:, 2] - ff.z_top(s)
    n = vn(P, 26.0, seed + 1, 2) + 0.55 * vn(P, 7.0, seed + 2, 2)
    reach = 9.0 + 8.0 * ss(215, 262, s) + 5.0 * ss(45, 10, s)
    mud = ss(0.25, 0.95, 0.62 * np.exp(-np.maximum(hz, 0) / reach) + 0.42 * n + 0.18)* ss(48.0, 10.0, hz)
    splash = ss(0.62, 0.80, vn(P, 5.0, seed + 3) + 0.35 * vn(P, 31.0, seed + 4)) * ss(75.0, 20.0, hz)
    dust = ss(120.0, 20.0, h) * (0.35 + 0.65 * ss(-0.5, 0.6, vn(P, 48.0, seed + 5, 3)))
    return np.maximum(mud, 0.7 * splash), dust


def leather(ob, ff, seed, side_dust):
    P = points(ob)
    s, h = ff.s_of(P), ff.h_of(P)
    d, soil, crease, crest, piece = (read(ob, k, v) for k, v in (("edge_d", 60), ("soil", 0), ("crease", 0), ("crest", 0), ("piece", 0)))
    names = list(PIECE)
    val = np.array([PIECE[k][0] for k in names])[piece.astype(int)]
    red = np.array([PIECE[k][1] for k in names])[piece.astype(int)]
    lining = piece.astype(int) == names.index("Lining")
    val = np.where(lining & (d < 0.01), 2.6, val)                      # the tongue, the lining's share inside the throat
    col = np.repeat(np.array(C["leather"])[None], len(P), 0) * val[:, None] * np.column_stack([1 + red, 1 + 0.25 * red, 1 - red])
    big, mid, fine = vn(P, 34.0, seed, 2), vn(P, 13.0, seed + 6, 2), vn(P, 4.0, seed + 7)
    col = col * np.exp(AMT["mottle"] * (0.75 * big + 0.55 * mid + 0.25 * fine))[:, None]
    rough = 0.47 + 0.10 * big + 0.09 * mid
    patchy = 0.30 + 0.70 * ss(-0.45, 0.45, vn(P, 17.0, seed + 8, 2))
    toe, heel = ss(222.0, 262.0, s), ss(26.0, 2.0, s) * ss(105.0, 80.0, h)
    dust = AMT["dust"] * side_dust
    mud, film = low(P, ff, seed + 20)
    col, rough = mix(col, C["dust"], dust * film * (0.55 + 0.45 * crest)), rough + 0.15 * film * dust
    # folds: the finish cracked pale beside them, dirt in them
    m = AMT["crest"] * crest * patchy * (~lining)
    col, rough = mix(col, C["worn"], 0.62 * m), rough + 0.10 * m
    m = np.maximum(AMT["crease"] * crease, AMT["foot"] * soil * (0.55 + 0.45 * ss(-0.6, 0.2, mid)))
    col, rough = mix(col, C["dirt"], m), rough + 0.25 * m
    # scuffs: patches rubbed through on the toe and the heel, and short scratches across them
    patch = ss(-0.05, 0.85, vn(P, (24.0, 24.0, 13.0), seed + 9, 3) + 0.35 * big) * np.maximum(toe, 0.85 * heel)
    nick = ss(0.66, 0.80, vn(P, (13.0, 13.0, 1.8), seed + 10)) * ss(-0.1, 0.5, vn(P, 40.0, seed + 11)) * np.maximum.reduce([toe, heel, np.full(len(P), 0.35)])
    m = AMT["scuff"] * np.maximum(0.75 * patch, nick) * (~lining)
    col, rough = mix(col, C["scuff"], 0.62 * m), rough + 0.20 * m
    # the turned edges worn to the hide
    m = AMT["edge"] * np.exp(-(np.maximum(d, 0) / AMT["edge_mm"]) ** 2) * (0.45 + 0.55 * patchy) * (~lining) * np.select([piece == names.index("Stay"), piece == names.index("Cuff")], [0.30, 0.50], 1.0)
    col, rough = mix(col, C["worn"], m), rough + (0.42 - rough) * 0.6 * m       # rubbed smooth: the edge takes the light
    m = AMT["mud"] * mud * side_dust
    col, rough = mix(col, np.array(C["mud"]) * (1 + 0.3 * mid)[:, None], m), rough * (1 - m) + 0.92 * m
    pit = read(ob, "pit")
    col, rough = mix(col, (.002, .002, .002), pit), rough + 0.3 * pit
    put(ob, "boot_paint", np.column_stack([np.maximum(col, 0.0015), np.clip(rough, 0.30, 0.95)]), "FLOAT_COLOR", "color")
    put(ob, "boot_crackle", np.clip(0.25 + 0.75 * np.maximum(crest, crease) + 0.35 * toe, 0, 1) * (1 - m) * np.where(lining, 0, 1))
    put(ob, "polish", np.clip(1.1 - 1.6 * (rough - 0.40), 0, 1) * 0.7)
    return col


def rubber(ob, ff, seed, side_dust, edge=None):
    P = points(ob)
    s = ff.s_of(P)
    hz = P[:, 2] - ff.z_top(s)
    col = np.repeat(np.array(C["rubber"])[None], len(P), 0) * np.exp(0.35 * vn(P, 30.0, seed, 2) + 0.25 * vn(P, 6.0, seed + 1))[:, None]
    rough = 0.43 + 0.07 * vn(P, 22.0, seed + 2)
    patchy = 0.45 + 0.55 * ss(-0.4, 0.5, vn(P, 12.0, seed + 3, 2))
    if edge is not None:
        m = np.clip(edge, 0, 1) * (np.maximum(patchy, 0.75) if ob.name.endswith((".Sole", ".Rand")) else patchy)
        col = mix(col, C["chip"], 0.8 * m)
    if ob.name.endswith(".Rand"):                                       # the toe tab: a dark sunk face with one brown scuff low in the middle
        c = P[np.argmax(s)]
        t = ff.t_of(P) - ff.t_of(c)[0]
        col = col * (0.45 + 0.55 * np.clip(edge, 0, 1))[:, None]
        m = 0.45 * ss(17.0, 9.0, np.abs(t - 3.0) + 3.0 * vn(P, 9.0, seed + 9)) * ss(-9.0, -5.0, hz + 1.5 * vn(P, 6.0, seed + 10)) * ss(5.0, 1.0, hz)
        col = mix(col, (.115, .082, .052), m * (1.0 if side_dust > 1 else 0.6))
    nick = ss(0.60, 0.78, vn(P, (15.0, 15.0, 2.6), seed + 4)) * ss(-0.2, 0.5, vn(P, 35.0, seed + 5))
    col = mix(col, C["chip"], 0.55 * nick)
    n = 0.6 * vn(P, 24.0, seed + 6, 2) + 0.5 * vn(P, 6.0, seed + 7, 2)
    toe = ss(235.0, 280.0, s)
    m = AMT["mud"] * (0.6 if ob.name.endswith(".Rand") else 1.0) * side_dust * np.clip(ss(0.12, 0.75, n + 0.20 + 0.25 * toe + 0.30 * ss(-14.0, -26.0, hz)), 0, 1)
    col, rough = mix(col, np.array(C["mud"]) * 0.75, (0.7 + 0.35 * toe) * m), rough * (1 - m) + 0.9 * m
    if edge is not None and "Sole" in ob.name:                         # dirt packed on the welt against the upper, and in the groove
        g = np.maximum(ss(-1.0, 0.9, hz), ss(-6.4, -5.0, hz) * ss(-3.3, -4.2, hz))
        col = mix(col, np.array(C["dirt"]) * 1.4, 0.8 * g * (1 - np.clip(edge, 0, 1)))
    put(ob, "boot_paint", np.column_stack([np.maximum(col, 0.0015), np.clip(rough, 0.32, 0.95)]), "FLOAT_COLOR", "color")
    put(ob, "boot_crackle", np.full(len(P), 0.35))


def shade(mat):
    """The paint spliced into a library material's Principled inputs: after the dust, so what is painted is what shows."""
    from lib import mat_core as K
    nt = mat.node_tree
    if nt.nodes.get("Boot.Paint"):
        return
    nb = K.NodeBuilder(nt)
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    at = nb.node("ShaderNodeAttribute", attribute_type="GEOMETRY", attribute_name="boot_paint")
    obj = nb.coords("Object")
    f = nb.math("MULTIPLY_ADD", nb.noise(obj, 1000.0 / 2.6, detail=4.0, roughness=0.65), 1.5, 0.25)
    f = nb.math("MULTIPLY", f, nb.math("MULTIPLY_ADD", nb.noise(obj, 1000.0 / 9.0, detail=3.0), 1.0, 0.5))
    ao = nb.node("ShaderNodeAmbientOcclusion", samples=6, inputs={"Distance": 0.010})
    f = nb.math("MULTIPLY", f, nb.math("MULTIPLY_ADD", ao.outputs["AO"], 0.70, 0.30))
    sc = nb.node("ShaderNodeVectorMath", operation="SCALE", inputs={"Vector": at.outputs["Color"], "Scale": f})
    nt.links.new(sc.outputs[0], p.inputs["Base Color"])
    r = nb.math("ADD", at.outputs["Alpha"], nb.math("MULTIPLY_ADD", nb.noise(obj, 1000.0 / 4.5, detail=3.0), 0.44, -0.22), clamp=True)
    nt.links.new(r, p.inputs["Roughness"])
    # crackle: fine wrinkles in the finish, closed cells drawn out across the foot
    v = nb.node("ShaderNodeVectorMath", operation="ADD", inputs={"Vector": obj, "Vector_001": nb.vmath("SCALE", nb.node("ShaderNodeTexNoise", inputs={"Vector": obj, "Scale": 1000.0 / 8.0}).outputs["Color"], scale=0.004)})
    c = nb.math("SMOOTH_MIN", nb.voronoi(v.outputs[0], 1000.0 / 5.5, feature="DISTANCE_TO_EDGE"), 0.22, 0.10)
    e = nb.math("MULTIPLY", nb.math("MULTIPLY", c, nb.attr("boot_crackle")), 4.0 * AMT["crackle_mm"] * 0.001)
    e = nb.math("ADD", e, nb.math("MULTIPLY", nb.noise(obj, 1000.0 / 3.2, detail=3.0), 0.00022))
    old = p.inputs["Normal"].links[0].from_socket if p.inputs["Normal"].links else None
    n = nb.bump(e, normal=old)
    nt.links.new(n, p.inputs["Normal"])
    if p.inputs["Coat Normal"].links:
        nt.links.new(n, p.inputs["Coat Normal"])
    nb.node("NodeFrame").name = "Boot.Paint"


def apply(built, ff, side, side_dust, sole_edges):
    """`built` {name: object}; sole_edges {name: how much each vertex of Sole, Lugs, Rand is an outer edge}."""
    sd = 300 if side == "L" else 700
    mats, stats = set(), []
    for k in ("Upper", "Stays"):
        stats.append(leather(built[k], ff, sd, side_dust))
        mats |= {m for m in built[k].data.materials if m}
    for k in ("Sole", "Lugs", "Rand"):
        rubber(built[k], ff, sd + 50, side_dust, sole_edges.get(k))
        mats |= {m for m in built[k].data.materials if m}
    for m in mats:
        shade(m)
    return [round(float(x), 4) for x in np.vstack(stats).mean(0)]
