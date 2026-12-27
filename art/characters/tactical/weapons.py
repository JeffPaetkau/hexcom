"""The specialists' six weapons, which nobody carries for now (rifle.py makes the one everybody has), as fields and paint like the gear. Origin at the middle of the pistol grip, barrel along -z, up +y, the bore at 0.075.
The points hands and shots use are in game/scripts/soldiers/WeaponSpec.cs."""
import numpy as np

from gear import Piece, coat, step, within  # noqa: F401
from sdf import V, axes, bands, box, cap, cut, cyl, groove, join, loc, meet, outline, slab, stroke

BORE = .075
STEEL, POLY, TAN, IRON = (.21, .213, .218), (.165, .163, .158), (.33, .30, .235), (.20, .20, .205)


def bx(p, c, h, r=.005, tilt=0):
    A = None if not tilt else np.array([[1, 0, 0], [0, np.cos(tilt), np.sin(tilt)], [0, -np.sin(tilt), np.cos(tilt)]]); return box(loc(p, V(*c), A), h, r)


def tube(p, y, z0, z1, r, e=.003, x=0): return cyl(p - V(x, y, (z0 + z1) / 2), r, abs(z1 - z0) / 2, e)


def grip(p, d, tilt=.26): return join(d, bx(p, (0, -.004, .006), (.0145, .060, .022), .010, tilt), .004)


def guard(p, d): return join(d, cut(bx(p, (0, .012, -.052), (.006, .026, .040), .010), bx(p, (0, .016, -.052), (.02, .019, .033), .010)), .002)


def carbine(p):
    y, z = p[:, 1], p[:, 2]; ax = np.abs(p[:, 0])
    d = bx(p, (0, .070, -.045), (.0230, .036, .150), .009); d = grip(p, d); d = guard(p, d)
    d = join(d, bx(p, (0, .073, -.285), (.0285, .036, .105), .012), .003); d = d + .005 * np.clip(bands(z + .285, .034, .007), 0, 1) * (ax > .02) * (np.abs(z + .285) < .085) * (np.abs(y - .080) < .018)
    d = join(d, tube(p, BORE, -.46, -.36, .0125)); d = join(d, tube(p, BORE, -.470, -.425, .0205, .004), .002); d = cut(d, tube(p, BORE, -.50, -.455, .0085))
    d = join(d, tube(p, .018, -.215, -.085, .0265, .006), .003); d = join(d, bx(p, (0, .110, -.075), (.012, .008, .115), .003), .002)
    d = join(d, bx(p, (0, .138, -.060), (.021, .024, .036), .007), .002); d = join(d, tube(p, .060, .10, .175, .013)); d = join(d, bx(p, (0, .054, .205), (.0165, .052, .030), .009), .004); return join(d, bx(p, (0, .020, .150), (.009, .010, .055), .005, -.35), .004)




def smg(p):
    z = p[:, 2]; ax = np.abs(p[:, 0]); d = bx(p, (0, .072, -.040), (.0225, .034, .125), .009); d = grip(p, d); d = guard(p, d)
    d = join(d, bx(p, (0, .070, -.215), (.0215, .030, .060), .010), .003); d = d + .004 * np.clip(bands(z + .215, .024, .006), 0, 1) * (ax > .015) * (np.abs(z + .215) < .05)
    d = join(d, tube(p, BORE, -.340, -.25, .0190, .004)); d = cut(d, tube(p, BORE, -.36, -.325, .008)); d = join(d, bx(p, (0, -.055, -.092), (.0125, .095, .020), .005, -.12), .002)
    d = join(d, bx(p, (0, .110, -.06), (.011, .007, .09), .003), .002); d = join(d, bx(p, (0, .131, -.045), (.017, .017, .022), .006), .002)
    for s in (1, -1): d = join(d, tube(p, .082 if s > 0 else .050, .07, .19, .0055))
    return join(d, bx(p, (0, .058, .192), (.012, .046, .012), .006), .003)


def auto(p):
    y, z = p[:, 1], p[:, 2]; ax = np.abs(p[:, 0]); d = bx(p, (0, .070, -.075), (.0285, .044, .175), .010); d = grip(p, d); d = guard(p, d)
    d = join(d, bx(p, (-.012, -.055, -.130), (.043, .058, .052), .014), .003); d = d + .004 * groove(y + .055, .004) * (y < 0)
    d = join(d, tube(p, BORE, -.500, -.24, .0270, .005), .002); h = np.abs(((z + .37) / .040) % 1 - .5) * .04; a = np.arctan2(p[:, 0], y - BORE); h = np.hypot(h, (np.abs((a / 1.0472) % 1 - .5)) * 1.0472 * .027) - .0085; d = np.where((np.abs(z + .37) < .115), np.maximum(d, np.minimum(-h, .02) - .0), d)
    d = join(d, tube(p, BORE, -.665, -.24, .0125)); d = join(d, tube(p, BORE, -.680, -.610, .0190, .004), .002); d = cut(d, tube(p, BORE, -.70, -.66, .008))
    for s in (1, -1): d = join(d, cap(p, (s * .012, .046, -.47), (s * .017, .040, -.25), .0060))
    d = join(d, cap(p, (0, .150, -.17), (0, .150, -.06), .0085)); d = join(d, cap(p, (0, .150, -.17), (0, .110, -.19), .0075)); d = join(d, cap(p, (0, .150, -.06), (0, .110, -.05), .0075))
    d = join(d, tube(p, .066, .09, .17, .016)); return join(d, bx(p, (0, .052, .195), (.0185, .062, .040), .012), .006)


def marksman(p):
    z = p[:, 2]; ax = np.abs(p[:, 0]); d = bx(p, (0, .070, -.065), (.0215, .034, .165), .009); d = grip(p, d, .20); d = guard(p, d)
    d = join(d, bx(p, (0, .066, -.350), (.0230, .026, .150), .010), .003); d = d + .004 * np.clip(bands(z + .35, .045, .008), 0, 1) * (ax > .016) * (np.abs(z + .35) < .12)
    d = join(d, tube(p, BORE, -.880, -.24, .0115)); d = join(d, tube(p, BORE, -.900, -.815, .0185, .004), .002); d = cut(d, bx(p, (0, BORE, -.860), (.03, .006, .010), .002)); d = cut(d, bx(p, (0, BORE, -.835), (.03, .006, .006), .002)); d = cut(d, tube(p, BORE, -.92, -.88, .008))
    d = join(d, bx(p, (0, -.030, -.125), (.0135, .045, .032), .006), .002); d = join(d, bx(p, (0, .108, -.10), (.011, .007, .15), .003), .002)
    d = join(d, tube(p, .146, -.255, .045, .0165)); d = join(d, tube(p, .146, -.275, -.185, .0250, .005), .004); d = join(d, tube(p, .146, .015, .062, .0215, .004), .003); d = join(d, bx(p, (0, .125, -.15), (.009, .018, .012), .003)); d = join(d, bx(p, (0, .125, -.02), (.009, .018, .012), .003))
    d = join(d, bx(p, (0, .058, .165), (.0165, .030, .090), .010), .008); d = join(d, bx(p, (0, .046, .235), (.0170, .062, .018), .009), .004); return cut(d, bx(p, (0, .036, .155), (.03, .010, .045), .008), .003)


def kinetic(p):
    y, z = p[:, 1], p[:, 2]; ax = np.abs(p[:, 0]); d = bx(p, (0, .066, -.060), (.0260, .046, .175), .006); d = meet(d, (ax * .8 + (y - .066) * .6) - .036, .003); d = grip(p, d, .30); d = guard(p, d)
    d = join(d, bx(p, (0, .062, -.330), (.0240, .034, .105), .005), .003); d = cut(d, bx(p, (0, .050, -.330), (.04, .006, .070), .003)); d = join(d, tube(p, BORE, -.555, -.42, .0125)); d = join(d, bx(p, (0, BORE, -.525), (.0165, .0165, .034), .003)); d = cut(d, tube(p, BORE, -.58, -.54, .008))
    d = join(d, bx(p, (0, -.070, -.105), (.0145, .095, .031), .005, .16), .002); d = join(d, bx(p, (0, .124, -.085), (.014, .014, .080), .004), .003); d = join(d, bx(p, (0, .092, -.42), (.006, .022, .008), .002)); d = join(d, bx(p, (0, .048, .175), (.0200, .055, .070), .006), .005); return cut(d, bx(p, (0, .030, .150), (.04, .014, .030), .004), .003)


def lance(p):
    y, z = p[:, 1], p[:, 2]; ax = np.abs(p[:, 0]); d = bx(p, (0, .068, -.080), (.0300, .050, .195), .006); d = meet(d, (ax * .8 + np.abs(y - .068) * .6) - .040, .003); d = grip(p, d, .30); d = guard(p, d)
    d = join(d, bx(p, (0, .066, -.350), (.0260, .042, .110), .006), .004); d = cut(d, meet(-(ax - .0215), bx(p, (0, .078, -.290), (.05, .009, .125), .003)))
    for s in (1, -1): d = join(d, bx(p, (0, .080 + s * .024, -.520), (.0120, .0085, .100), .003), .003)
    d = join(d, tube(p, .080, -.545, -.42, .0100)); d = join(d, tube(p, .015, -.235, -.075, .0300, .006), .003); d = join(d, bx(p, (0, .130, -.10), (.013, .012, .11), .004), .003); d = join(d, bx(p, (0, .056, .180), (.0215, .058, .062), .007), .005); return cut(d, bx(p, (0, .034, .150), (.04, .013, .026), .004), .003)




def paint(main, second, where, metal=.3):
    a = coat(main, rough=.52, metal=metal, wear=(.40, .395, .38), wearing=.7, dirt=.6); b = coat(second, rough=.70, metal=0, wear=(.30, .29, .27), wearing=.5, dirt=.8)

    def f(p, n, g):
        x, y, m = a(p, n, g), b(p, n, g), np.clip(where(p), 0, 1); return {k: x[k] * (1 - (m[:, None] if x[k].ndim > 1 else m)) + y[k] * (m[:, None] if x[k].ndim > 1 else m) for k in x}
    return f


def furniture(*boxes): return lambda p: np.max([within(p[:, 2], a, b) * within(p[:, 1], c, d) for a, b, c, d in boxes], 0)




def handle(p, d):
    """The pistol grip both rifles have, for a hand in a glove, and the trigger before it."""
    x = np.abs(p[:, 0]); g = slab(p, [(-.026, .046), (-.019, .008), (-.006, -.060), (-.003, -.068), (.036, -.062), (.038, -.054), (.021, -.004), (.027, .046)], .0150 + .0018 * within(p[:, 1], -.09, -.052) - .0012 * np.clip(-p[:, 2] / .02, 0, 1), .0065, .002)
    g = g + .0007 * bands(p[:, 1] - .3 * p[:, 2], .0052, .0017) * (p[:, 1] < .012) * (p[:, 1] > -.050) * (x > .010) + .0012 * groove(p[:, 1] + .052 - .16 * p[:, 2], .0012); d = join(d, g, .004)
    return join(d, meet(stroke_(p, [(-.056, .044), (-.053, .026), (-.058, .010), (-.064, .004)], .0042), x - .0040, .001), .001)


def stroke_(p, pts, r): return stroke(p[:, 2], p[:, 1], pts) - r


def compact(p):
    """Ours: a closed-in bullpup, 75 cm. One shell from the butt to the muzzle, the sight a part of it, the magazine between grip and butt."""
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; wide = np.interp(z, [-.43, -.17, -.02, .10, .12, .28], [.0185, .0275, .0275, .0265, .0235, .0225])
    d = slab(p, [(-.432, .064), (-.432, .100), (-.424, .109), (-.180, .125), (.258, .119), (.276, .102), (.256, -.040), (.248, -.047), (.200, -.050), (.186, -.034), (.172, .006), (.156, .018), (.092, .030), (.030, .040), (-.062, .043), (-.092, .036), (-.128, .012), (-.150, .009), (-.420, .048)], wide, .009)
    d = meet(d, (x * .80 + (y - .080) * .60) - np.interp(z, [-.43, -.17, .28], [.0285, .0405, .0370]), .001); d = meet(d, (x * .86 - (y - .058) * .51) - np.interp(z, [-.43, -.17, .28], [.0240, .0440, .0700]), .001)       # its shoulders and its belly slope
    d = join(d, slab(p, [(-.186, .112), (-.180, .126), (-.156, .166), (-.150, .170), (-.064, .170), (-.058, .166), (-.030, .122), (-.028, .112)], .0190 - .10 * np.clip(y - .124, 0, .05), .004), .0008)                                   # the sight's housing
    d = cut(d, bx(p, (0, .149, -.176), (.0095, .0095, .016), .002)); d = cut(d, bx(p, (0, .149, -.036), (.0085, .0085, .016), .002))
    d = join(d, slab(p, [(-.476, .070), (-.476, .100), (-.420, .100), (-.420, .070)], .0150, .0042), .0006); d = cut(d, bx(p, (0, .085, -.480), (.0082, .0082, .026), .0015)); d = d + .0012 * groove(z + .444, .0012) * (x < .0172) * (z < -.434)
    d = handle(p, d); d = join(d, slab(p, [(-.014, -.018), (-.058, -.019), (-.064, -.017), (-.126, .018), (-.118, .026), (-.060, -.010), (-.014, -.009)], .0085, .003), .002)
    d = join(d, slab(p, [(.056, .036), (.092, -.058), (.098, -.063), (.180, -.053), (.184, -.046), (.168, .010), (.150, .036)], .0155, .004), .0005)                                                                   # the magazine
    for a, b in ((.084, .121), (.140, .172)): d = d + .0014 * groove(stroke(z, y, [(a, .030), (b, -.052)]), .0014) * (x > .010) * (y < .022) * (z > .05)
    plan = lambda pts, w=.0016, deep=.0016: deep * groove(stroke(z, y, pts), w) * (x > .008)  # noqa: E731
    d = d + plan([(-.428, .066), (-.382, .058), (-.352, .080), (-.176, .082), (-.196, .046), (-.376, .056)]) + .0018 * np.clip(-outline(y, z, [(-.382, .060), (-.352, .079), (-.180, .081), (-.198, .048)]) / .002, 0, 1) * (x > .008)
    d = d + plan([(-.424, .104), (-.176, .112), (-.012, .110), (.060, .108), (.052, .078), (-.010, .077), (-.026, .084), (-.10, .084)]) + plan([(.076, .122), (.066, .080), (.044, .062), (-.090, .060), (-.120, .020)]) + plan([(.10, .030), (.124, .044), (.190, .046), (.206, .040), (.228, -.046)])
    d = d + .0024 * np.clip(-outline(y, z, [(-.004, .096), (.046, .096), (.040, .084), (-.010, .084)]) / .0015, 0, 1) * (x > .008) + .0030 * within(y, .088, .100) * bands(z + .30 + .6 * (y - .09), .020, .0050) * within(z, -.345, -.235) * (x > .010)
    d = d + .0016 * groove(z - .254 - .14 * (y - .03), .0015) + .0014 * bands(y - .02, .0125, .0028) * (z > .256 + .14 * (y - .03)) * (x < .015)                                                                          # the rubber he shoulders it by
    for a, b in ((-.402, .078), (.225, .098), (.226, .020), (-.078, .052)): d = d + .0012 * groove(np.hypot(y - b, z - a) - .0040, .0012) * (x > .010)
    return cut(d, bx(p, (0, -.030, .232), (.05, .0045, .010), .002))


def angular(p):
    """Theirs: long, straight and all corners, 95 cm; the barrel in a shroud with holes in it, the magazine before the grip."""
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    d = slab(p, [(.270, .104), (.270, -.052), (.236, -.052), (.140, .012), (.060, .034), (-.076, .036), (-.092, .022), (-.166, .022), (-.186, .040), (-.350, .040), (-.386, .066), (-.386, .116), (.060, .116), (.110, .104)], .0225, .007)
    d = join(d, slab(p, [(-.360, .112), (-.360, .066), (-.590, .070), (-.606, .078), (-.606, .104), (-.590, .110)], .0170, .006), .001)
    for c in (-.420, -.470, -.520, -.570): d = cut(d, slab(p, [(c + .017, .100), (c + .009, .080), (c - .017, .080), (c - .009, .100)], .05, 0), .0008)
    d = join(d, tube(p, .090, -.676, -.36, .0108, .002)); d = join(d, slab(p, [(-.618, .106), (-.618, .074), (-.680, .074), (-.680, .106)], .0155, .006), .001); d = cut(d, tube(p, .090, -.70, -.662, .0075, .001))
    for c in (-.634, -.650): d = cut(d, bx(p, (0, .104, c), (.03, .0065, .0042), .001))
    d = join(d, slab(p, [(.040, .110), (.040, .170), (-.052, .170), (-.066, .160), (-.120, .160), (-.120, .110)], .0190, .0045), .001)                                               # a box for a sight
    d = cut(d, bx(p, (0, .146, -.118), (.0125, .0090, .018), .001)); d = cut(d, bx(p, (0, .150, .038), (.0100, .0090, .010), .001)); d = cut(d, bx(p, (0, .137, -.02), (.05, .0020, .040), .0005), .0005)
    d = handle(p, d); d = join(d, slab(p, [(-.012, -.026), (-.078, -.026), (-.096, .030), (-.088, .034), (-.072, -.017), (-.012, -.017)], .0080, .002), .002)
    d = join(d, slab(p, [(-.100, .030), (-.118, -.128), (-.170, -.122), (-.160, .030)], .0130, .004), .0005); d = d + .0016 * np.clip(bands(y + .06, .022, .003), 0, 1) * (y < .012) * (y > -.115) * (z < -.08)
    seam = np.minimum.reduce([np.where(z > -.38, np.abs(y - .074), 9), np.where((z < .10) & (z > -.38), np.abs(z + .190), 9), np.where(y < .11, np.abs(z - .098 + .4 * (y - .07)), 9)]); d = d + .0014 * groove(seam, .0014) * (x > .009) * (y < .117) * (z > -.384)
    d = d + .0040 * within(x, .012, .1) * within(y, .050, .062) * bands(z + .20, .030, .0080) * within(z, -.345, -.205)
    d = d + .0030 * np.clip(-bx(p, (.03, .092, -.035), (.014, .0095, .032), .002) / .002, 0, 1) + .0022 * np.clip(-slab(p, [(.225, .070), (.235, .000), (.170, .040), (.150, .070)], .05, 0) / .002, 0, 1) * (x > .012)
    d = d + .0016 * groove(z - .254, .0015) + .0016 * bands(y - .02, .0140, .0030) * (z > .262)
    for a, b in ((-.330, .092), (-.215, .092), (.200, .088), (.050, .052)): d = d + .0012 * groove(np.hypot(y - b, z - a) - .0042, .0012) * (x > .012)
    return cut(d, bx(p, (0, -.022, .238), (.05, .012, .0045), .002))


def shell(main, metal_, where, dark=lambda p: 0 * p[:, 0]):
    """A painted or moulded shell and the metal that comes out of it: `where` says what is metal, `dark` what is rubber or glass."""
    a = coat(main, rough=.66, metal=0, wear=(.33, .325, .31), wearing=1.1, dirt=.9, dust=.42); b = coat(metal_, rough=.46, metal=.35, wear=(.47, .46, .44), wearing=1.1, dirt=.7, dust=.25)

    def f(p, n, g):
        from sdf import fbm, noise
        x, y, m, k = a(p, n, g), b(p, n, g), np.clip(where(p), 0, 1), np.clip(dark(p), 0, 1); out = {q: x[q] * (1 - (m[:, None] if x[q].ndim > 1 else m)) + y[q] * (m[:, None] if x[q].ndim > 1 else m) for q in x}
        scratch = np.clip((noise(p * [1, 7, 1.6], .011) - 1.45) * 2.5, 0, 1) * np.clip(fbm(p, .06) + .5, 0, 1) * (1 - k); out["rgb"] = out["rgb"] * (1 + .35 * scratch + .06 * fbm(p, .05))[:, None]; out["rgb"] = out["rgb"] * (1 - k[:, None]) + V(.040, .041, .043) * k[:, None]; return out
    return f


def rifles():
    """What everybody carries: ours and theirs."""
    none = {"Pelvis": 1}
    ours = shell((.215, .213, .205), STEEL, lambda p: np.maximum.reduce([step(-p[:, 2] - .434), within(p[:, 2], -.070, -.045) * within(p[:, 1], .001, .034) * (np.abs(p[:, 0]) < .0045)]),
                 lambda p: np.maximum.reduce([step(p[:, 2] - .254 - .14 * (p[:, 1] - .03)), (np.abs(p[:, 0]) < .0100) * within(p[:, 1], .138, .160) * (np.abs(p[:, 2] + .106) > .040) * (np.abs(p[:, 2] + .106) < .075) * 1.]))
    theirs = shell((.235, .245, .205), STEEL, lambda p: np.maximum.reduce([step(-p[:, 2] - .608), step(.0112 - np.hypot(p[:, 0], p[:, 1] - .09)) * (p[:, 2] < -.39), within(p[:, 2], -.067, -.003) * within(p[:, 1], .083, .102) * (p[:, 0] > .015), step(-.004 - p[:, 1] - .02) * within(p[:, 2], -.19, -.095), within(p[:, 2], -.062, -.042) * within(p[:, 1], -.012, .030) * (np.abs(p[:, 0]) < .0042)]),
                   lambda p: np.maximum.reduce([step(p[:, 2] - .255), (np.abs(p[:, 0]) < .0122) * within(p[:, 1], .138, .160) * (np.abs(p[:, 2] + .040) > .062) * 1., step(.022 - np.hypot(p[:, 0], p[:, 2] - .02)) * (p[:, 1] < .022) * .6]))
    return {"squad_rifle": Piece(compact, (-.036, -.085, -.490), (.036, .185, .292), ours, none, 2600, .0016), "guard_rifle": Piece(angular, (-.036, -.145, -.695), (.036, .185, .285), theirs, none, 2900, .0016)}


def weapons():
    none = {"Pelvis": 1}; P = lambda f, z0, z1, paint_, tris: Piece(f, (-.075, -.19, z0), (.075, .19, z1), paint_, none, tris, .0026)  # noqa: E731
    return {
        "energy_carbine": P(carbine, -.49, .25, paint(STEEL, TAN, furniture((-.40, -.175, .0, .12), (.155, .25, -.1, .2))), 1700),
        "smg": P(smg, -.36, .22, paint(STEEL, TAN, furniture((-.28, -.15, .03, .10))), 1400),
        "auto_rifle": P(auto, -.70, .25, paint(STEEL, TAN, furniture((-.19, -.07, -.12, .018), (.15, .25, -.1, .2))), 1900),
        "marksman_rifle": P(marksman, -.92, .27, paint(STEEL, TAN, furniture((-.51, -.20, .03, .095), (.07, .27, -.1, .10))), 1900),
        "kinetic_rifle": P(kinetic, -.58, .26, paint(IRON, POLY, furniture((-.44, -.22, .0, .1))), 1500),
        "energy_rifle": P(lance, -.64, .26, paint(IRON, POLY, furniture((-.46, -.24, .0, .055))), 1700),
    }
