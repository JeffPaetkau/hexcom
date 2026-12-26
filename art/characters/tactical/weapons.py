"""The six weapons, as fields and paint like the gear. Origin at the middle of the pistol grip, barrel along -z, up +y, the bore at 0.075.
The points hands and shots use are in game/scripts/soldiers/WeaponSpec.cs."""
import numpy as np

from gear import Piece, coat, step, within
from sdf import V, axes, bands, box, cap, cut, cyl, groove, join, loc, meet

BORE = .075
STEEL, POLY, TAN, IRON = (.13, .135, .145), (.095, .097, .102), (.40, .36, .285), (.115, .115, .122)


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


def carbine_light(p, n):
    y, z = p[:, 1], p[:, 2]; ax = np.abs(p[:, 0]); cell = (np.hypot(p[:, 0], y - .018) > .0235) * within(z, -.205, -.095) * (bands(z + .150, .024, .0085) > .15) * (y < .036)
    lens = within(z, -.099, -.0945) * (np.abs(y - .138) < .015) * (ax < .014); vents = (bands(z + .285, .034, .0055) > .1) * (ax > .0215) * (np.abs(z + .285) < .085) * (np.abs(y - .080) < .016); return np.maximum.reduce([cell, lens, vents]) * 1.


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


def lance_light(p, n):
    y, z = p[:, 1], p[:, 2]; ax = np.abs(p[:, 0]); slot = (np.abs(y - .078) < .008) * within(z, -.413, -.167) * (ax < .0235) * (ax > .018); cell = (np.hypot(p[:, 0], y - .015) > .027) * within(z, -.222, -.088) * (bands(z + .155, .032, .011) > .15) * (y < .03)
    return np.maximum.reduce([slot, cell, (np.hypot(p[:, 0], y - .080) < .0115) * within(z, -.55, -.47)]) * 1.


def paint(main, second, where, light=None, accent=None, metal=.35):
    a = coat(main, rough=.45, metal=metal, light=light, accent=accent, wear=(.34, .34, .35), wearing=.7, dirt=.6); b = coat(second, rough=.62, metal=.05, light=light, accent=accent, wear=(.5, .47, .4), wearing=.7, dirt=.8)

    def f(p, n, g):
        x, y, m = a(p, n, g), b(p, n, g), np.clip(where(p), 0, 1); return {k: x[k] * (1 - (m[:, None] if x[k].ndim > 1 else m)) + y[k] * (m[:, None] if x[k].ndim > 1 else m) for k in x}
    return f


def stripe(a, b, low=.02): return lambda p, n: within(p[:, 2], a, b) * step(p[:, 1] - low)


def furniture(*boxes): return lambda p: np.max([within(p[:, 2], a, b) * within(p[:, 1], c, d) for a, b, c, d in boxes], 0)


def lens(z, y, r): return lambda p, n: (np.hypot(p[:, 0], p[:, 1] - y) < r) * within(p[:, 2], z - .004, z + .004) * .6


def weapons():
    none = {"Pelvis": 1}; P = lambda f, z0, z1, paint_, tris: Piece(f, (-.075, -.19, z0), (.075, .19, z1), paint_, none, tris, .0026)  # noqa: E731
    return {
        "energy_carbine": P(carbine, -.49, .25, paint(STEEL, TAN, furniture((-.40, -.175, .0, .12), (.155, .25, -.1, .2)), carbine_light, stripe(-.395, -.383)), 1700),
        "smg": P(smg, -.36, .22, paint(STEEL, TAN, furniture((-.28, -.15, .03, .10)), None, stripe(-.162, -.150)), 1400),
        "auto_rifle": P(auto, -.70, .25, paint(STEEL, TAN, furniture((-.19, -.07, -.12, .018), (.15, .25, -.1, .2)), None, stripe(-.238, -.222, -.03)), 1900),
        "marksman_rifle": P(marksman, -.92, .27, paint(STEEL, TAN, furniture((-.51, -.20, .03, .095), (.07, .27, -.1, .10)), lens(-.275, .146, .019), stripe(-.225, -.212, .1)), 1900),
        "kinetic_rifle": P(kinetic, -.58, .26, paint(IRON, (.075, .075, .08), furniture((-.44, -.22, .0, .1)), None, stripe(-.222, -.200)), 1500),
        "energy_rifle": P(lance, -.64, .26, paint(IRON, (.075, .075, .08), furniture((-.46, -.24, .0, .055)), lance_light, stripe(-.258, -.243)), 1700),
    }
