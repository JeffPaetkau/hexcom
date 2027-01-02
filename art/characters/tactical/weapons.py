"""The specialists' six weapons, which nobody carries for now (rifle.py makes the one everybody has), as fields and paint like the gear. Origin at the middle of the pistol grip, barrel along -z, up +y, the bore at 0.075.
The points hands and shots use are in game/scripts/soldiers/WeaponSpec.cs."""
import numpy as np

from gear import Piece, coat, step, within  # noqa: F401
from sdf import V, axes, bands, box, cap, cut, cyl, fbm, groove, join, loc, meet, noise, outline, slab, stroke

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
    """Ours: a closed-in bullpup, 75 cm. A dark metal upper housing lies on a moulded lower one, with a gap all round; the barrel shows through the vents of its shroud, the sight has its own housing and glass, the magazine sits between grip and butt."""
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; right = p[:, 0] > 0; wide = np.interp(z, [-.43, -.17, -.02, .10, .12, .28], [.0190, .0275, .0275, .0265, .0240, .0230])
    d = slab(p, [(-.372, .054), (-.372, .076), (.256, .076), (.246, -.040), (.238, -.046), (.200, -.050), (.186, -.034), (.172, .006), (.156, .018), (.092, .030), (.030, .040), (-.062, .043), (-.092, .036), (-.128, .012), (-.150, .009), (-.350, .040)], wide, .006)
    d = meet(d, (x * .86 - (y - .058) * .51) - np.interp(z, [-.43, -.17, .28], [.0240, .0440, .0700]), .001)
    u = slab(p, [(-.400, .0785), (-.400, .098), (-.388, .108), (-.190, .1225), (.232, .119), (.250, .104), (.250, .0785)], wide - .0020, .004); u = meet(u, (x * .80 + (y - .080) * .60) - np.interp(z, [-.43, -.17, .28], [.0270, .0385, .0350]), .001)
    core = slab(p, [(-.360, .060), (-.392, .098), (.262, .098), (.252, -.038), (.226, -.036), (.215, .060)], wide - .0050, .002)
    # the shroud's vents, along its sides and on top, and the barrel in it
    for k in range(5): c = -.366 + k * .034; h = slab(p, [(c - .011, .0865), (c - .006, .0985), (c + .013, .0985), (c + .008, .0865)], .05, 0); u = cut(u, np.maximum(h, .0125 - x), .0008); core = cut(core, np.maximum(h, .0125 - x))
    for k in range(4): h = np.maximum(np.hypot(x, np.maximum(np.abs(z + .358 - k * .040) - .010, 0)) - .0050, .0985 - y); u = cut(u, h, .0008); core = cut(core, h)
    d = join(join(d, u), core); barrel = np.hypot(x, y - .085); d = join(d, np.maximum(barrel - .0100, np.abs(z + .37) - .075)); d = join(d, np.maximum(barrel - .0135, np.abs(z + .404) - .006), .0004)
    m = np.maximum(barrel - .0148, np.abs(z + .4525) - .0235); m = meet(m, (barrel - .0148 + np.abs(z + .4525) - .0235 + .003) * .7071, .0006); m = m + .0014 * groove(z + .432, .0014)
    for c in (-.446, -.457): m = cut(m, np.maximum(np.maximum(np.abs(z - c) - .0032, np.abs(y - .085) - .0055), .0085 - x), .0005)
    d = join(d, cut(m, np.maximum(barrel - .0062, z + .458), .0006), .0003)
    # the sight: a clamp with two bolts, a housing, a hood round either glass, a knob on each side
    d = join(d, slab(p, [(-.178, .116), (-.178, .1275), (-.034, .1275), (-.034, .116)], .0175, .0025), .0005); h = slab(p, [(-.182, .1300), (-.182, .1610), (-.174, .1690), (-.066, .1690), (-.036, .1560), (-.032, .1300)], .0195 - .12 * np.clip(y - .134, 0, .05), .0040); d = join(d, h, .0003); d = join(d, slab(p, [(-.177, .124), (-.177, .134), (-.037, .134), (-.037, .124)], .0150, .001))
    d = cut(d, bx(p, (0, .1490, -.182), (.0118, .0118, .0080), .0025), .0004); d = cut(d, bx(p, (0, .1450, -.032), (.0098, .0088, .0075), .0025), .0004); d = d + .0014 * groove(z + .150, .0012) * (y > .131) * (y < .172) * (h < .004) + .0014 * groove(z + .078, .0012) * (y > .131) * (h < .004)
    for r, a, e in ((.0085, .0245, .0015), (.0060, .0262, .001)): d = join(d, np.maximum(cyl(np.stack([y - .147, z + .114, x - a + .004], 1), r, .004, e), .012 - x), .0004)
    for c in (-.156, -.056): d = join(d, np.maximum(np.hypot(y - .1215, z - c) - .0042, np.abs(x - .0165) - .0030), .0004)
    d = handle(p, d); d = join(d, slab(p, [(-.014, -.018), (-.058, -.019), (-.064, -.017), (-.126, .018), (-.118, .026), (-.060, -.010), (-.014, -.009)], .0080, .0025), .0015)
    # the magazine, ribbed, with a foot, and the lip of its well
    g = slab(p, [(.057, .040), (.092, -.054), (.176, -.046), (.166, .010), (.148, .040)], .0150, .0030)
    for a, b in ((.080, .115), (.104, .139), (.128, .163)): g = g + .0018 * groove(stroke(z, y, [(a, .024), (b, -.046)]), .0022) * (x > .010)
    d = join(d, g, .0004); d = join(d, slab(p, [(.0885, -.0535), (.0935, -.0650), (.1800, -.0570), (.1795, -.0455)], .0172, .0030), .0004); d = join(d, slab(p, [(.052, .034), (.056, .022), (.160, .010), (.166, .024), (.120, .034)], .0190, .0025), .0008)
    # behind: a rubber pad with ribs across it, and another for his cheek
    d = join(d, slab(p, [(.2525, .108), (.2620, .112), (.2760, .100), (.2620, -.044), (.2500, -.050), (.2430, -.046)], .0215, .0040), .0002) + .0016 * bands(y - .02, .0115, .0026) * (z > .259 + .11 * (y - .05)) * (x < .0160); d = join(d, slab(p, [(.092, .117), (.100, .1235), (.216, .1225), (.226, .116)], .0170 , .0030), .0003) + .0010 * bands(z, .0080, .0020) * within(z, .104, .212) * (y > .1205) * (x < .013)
    # where cases come out, on the right, the bolt in it and a lump that throws them clear; on the left the handle that charges it
    d = cut(d, np.maximum(slab(p, [(.050, .0865), (.044, .1040), (.112, .1040), (.112, .0865)], .05, 0), np.where(right, .0175 - x, 1)), .0006); d = join(d, np.where(right, slab(p, [(.116, .084), (.116, .107), (.136, .100), (.140, .084)], .0295, .0040), 1), .001)
    d = cut(d, np.maximum(np.maximum(np.abs(y - .1000) - .0030, np.abs(z + .050) - .055), np.where(right, 1, .0180 - x)), .0005); d = join(d, np.where(right, 1, box(np.stack([x - .0270, y - .1000, z + .082], 1), (.0090, .0045, .0085), .0020)), .0004)
    # the lower housing: a panel for the hand that holds it, ribs in it, the lever over the grip, seams, bolts
    e = outline(y, z, [(-.352, .0560), (-.330, .0690), (-.172, .0700), (-.186, .0400), (-.236, .0320)]); d = d + .0020 * step(-e, .0016) * (x > .008) * (y < .075) + .0022 * bands(z + .5 * y, .0125, .0036) * step(-e - .004, .002) * (x > .010) * -1. * (y < .075)
    line = lambda pts, w=.0014, k=.0016: k * groove(stroke(z, y, pts), w) * (x > .008)  # noqa: E731
    d = d + line([(-.146, .074), (-.146, .052), (-.090, .040)]) + line([(.030, .042), (.046, .060), (.180, .058), (.212, .030), (.230, -.046)]) + line([(-.196, .080), (-.196, .122)]) + line([(.022, .080), (.036, .096), (.036, .121)]); d = join(d, np.maximum(np.hypot(y - .0565, z - .012) - .0078, x - np.interp(z, [-.05, .05], [.0305, .0305])), .0003); d = join(d, np.maximum(stroke(z, y, [(.012, .0565), (-.012, .0600)]) - .0036, x - .0312), .0003)
    d = d + .0020 * step(-outline(y, z, [(.186, .048), (.196, .016), (.236, .014), (.240, .048)]), .0014) * (x > .010)
    for a, b in ((-.318, .0635), (-.120, .062), (.070, .066), (.226, .066), (.214, .100), (-.205, .098), (.010, .100)): d = d + .0014 * groove(np.hypot(y - b, z - a) - .0038, .0011) * (x > .010)
    for a, b in ((-.342, .058), (.238, .054)): r = np.hypot(np.hypot(y - b + .006, z - a) - .0085, x - .0285) - .0021; d = join(d, np.where(right, 1, r), .0004); d = join(d, np.where(right, 1, np.maximum(np.hypot(y - b - .003, z - a) - .0050, np.abs(x - .025) - .0055)), .0004)
    return d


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


def shell(*parts, scratches=.35):
    """What a weapon is made of: (colour, roughness, metal, how much of it is worn, to what, dust, where it is); each lies over the one before."""
    coats = [(coat(rgb, rough=ro, metal=me, wear=wear, wearing=worn, dirt=.8, dust=du), where) for rgb, ro, me, worn, wear, du, where in parts]

    def f(p, n, g):
        out = None
        for a, where in coats:
            x = a(p, n, g)
            if out is None: out = x; continue
            m = np.clip(where(p), 0, 1); out = {q: out[q] * (1 - (m[:, None] if x[q].ndim > 1 else m)) + x[q] * (m[:, None] if x[q].ndim > 1 else m) for q in x}
        s = np.clip((noise(p * [1, 7, 1.6], .011) - 1.35) * 2.5, 0, 1) * np.clip(fbm(p, .06) + .6, 0, 1) * (out["rough"] > .3); out["rgb"] = np.clip(out["rgb"] + scratches * .22 * s[:, None] * (.6 + out["metal"][:, None]), 0, 1); out["rgb"] = out["rgb"] * (1 + .07 * fbm(p, .05) - .10 * np.clip(fbm(p + 1, .025), 0, 1))[:, None]; return out
    return f


BARE, GREY = (.50, .49, .47), (.27, .265, .25)


def rifles():
    """What everybody carries: ours and theirs."""
    none = {"Pelvis": 1}; X = lambda p: np.abs(p[:, 0]); T = lambda p, a, b, c, d: within(p[:, 2], a, b) * within(p[:, 1], c, d)  # noqa: E731
    ours = shell(((.205, .190, .145), .84, 0, 1.0, (.36, .34, .28), .20, None),
                 ((.048, .049, .052), .46, .55, 1.5, BARE, .10, lambda p: step(p[:, 1] - .0775) * step(.2515 - p[:, 2])),
                 ((.040, .040, .041), .66, .20, 1.3, BARE, .12, lambda p: step(p[:, 1] - .1290) * within(p[:, 2], -.19, -.02)),
                 ((.085, .080, .074), .36, .85, 1.4, BARE, .05, lambda p: np.maximum.reduce([step(.0152 - np.hypot(X(p), p[:, 1] - .085)) * step(-p[:, 2] - .4005), step(.0112 - np.hypot(X(p), p[:, 1] - .085)) * step(-p[:, 2] - .2), T(p, -.070, -.046, .001, .036) * (X(p) < .0045), T(p, .042, .1135, .085, .105) * (p[:, 0] > .012) * (p[:, 0] < .0190),
                                                                                                T(p, -.170, -.042, .1165, .1262) * (X(p) > .0172), T(p, .000, .022, .047, .066) * (X(p) > .0282), 1. * (p[:, 0] < -.0258) * (np.maximum(T(p, -.354, -.330, .040, .068), T(p, .226, .250, .036, .064))), T(p, -.092, -.072, .094, .106) * (p[:, 0] < -.0262)])),
                 ((.066, .067, .066), .58, .10, 1.5, GREY, .12, lambda p: step(.036 - p[:, 1]) * within(p[:, 2] + .37 * p[:, 1], .062, .168) * (X(p) < .0176) * (p[:, 1] < .024)),
                 ((.052, .052, .053), .86, 0, .3, (.11, .11, .10), .22, lambda p: np.maximum.reduce([step(p[:, 2] - .2445 - .11 * (p[:, 1] - .05)) * step(p[:, 2] - .2432), T(p, .090, .228, .1200, .14), T(p, -.132, -.096, .136, .158) * (X(p) > .0208), step(.012 - p[:, 1]) * within(p[:, 2], -.03, .05) * (X(p) > .0125) * (p[:, 1] > -.050)])),
                 ((.018, .030, .036), .10, 0, 0, GREY, .05, lambda p: np.maximum(T(p, -.1752, -.172, .1365, .1615) * (X(p) < .0122), T(p, -.0412, -.038, .1355, .1545) * (X(p) < .0102))))
    theirs = shell(((.138, .152, .108), .82, 0, 1.0, (.33, .325, .27), .20, None),
                   ((.050, .050, .051), .47, .55, 1.4, BARE, .10, lambda p: np.maximum(step(p[:, 1] - .074) * step(.10 - .4 * (p[:, 1] - .07) - p[:, 2]), step(-p[:, 2] - .36))),
                   ((.085, .080, .074), .36, .85, 1.4, BARE, .05, lambda p: np.maximum.reduce([step(-p[:, 2] - .608), step(.0112 - np.hypot(p[:, 0], p[:, 1] - .09)) * (p[:, 2] < -.39), T(p, -.067, -.003, .083, .102) * (p[:, 0] > .015), T(p, -.062, -.042, -.012, .030) * (X(p) < .0042)])),
                   ((.070, .068, .064), .50, .45, 1.4, BARE, .10, lambda p: step(.026 - p[:, 1]) * within(p[:, 2], -.19, -.092)),
                   ((.052, .052, .053), .86, 0, .3, (.11, .11, .10), .22, lambda p: np.maximum(step(p[:, 2] - .255), step(.022 - np.hypot(p[:, 0], p[:, 2] - .02)) * (p[:, 1] < .012) * (X(p) > .0125) * (p[:, 1] > -.050))),
                   ((.018, .030, .036), .10, 0, 0, GREY, .05, lambda p: 1. * (X(p) < .0124) * within(p[:, 1], .137, .160) * (np.abs(p[:, 2] + .040) > .058) * (np.abs(p[:, 2] + .040) < .071)))
    return {"squad_rifle": Piece(compact, (-.040, -.085, -.490), (.040, .185, .292), ours, none, 3800, .0014), "guard_rifle": Piece(angular, (-.036, -.145, -.695), (.036, .185, .285), theirs, none, 2900, .0016)}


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
