"""What the men wear over their clothes: helmets, caps, goggles, scarves, webbing, pouches, packs. Each is a Piece: a distance field, its paint, the
bones that carry it and how many triangles it may have; a Head is a mesh with a picture.

`kit()` gives every piece by name; WEARS says which man wears which, and what of Morgan's and of the tailor's. Paint says of every point how much of it is dyed in
the army's print (1) or its plain webbing colour (.5), and how much dust it takes: the game mixes those (soldier.gdshader).
"""
import numpy as np

import rig as R
from sdf import *  # noqa: F401,F403
from sdf import V, axes, bands, body, jacketf, shirtf, teef, box, cap, cut, cyl, edge, outline, ell, fbm, grad, groove, headf, join, loc, meet, noise, norm, skin, sup

B = R.B


class Piece:
    def __init__(self, f, lo, hi, paint, bones, tris, step=.004, cloth=False, field=None, layer=3, covers=None, hide=None):
        self.f, self.lo, self.hi, self.paint, self.bones, self.tris, self.step, self.cloth = f, V(*lo), V(*hi), paint, bones, tris, step, cloth
        self.under = field or body                                                  # what it is worn on: the side turned to that is never seen
        self.hide = hide                                                            # which triangles nobody sees, from their middles and normals: for hard plates, in place of that guess
        self.layer, self.covers = layer, covers                                     # what lies in a lower layer is left out where this covers it

    def weights(self, p):
        if callable(self.bones): return self.bones(p)
        w = np.zeros((len(p), 23), np.float32)
        for b, x in self.bones.items(): w[:, B[b]] = x
        return w


class Head:
    """One of heads.py's, with his eyes. Baked from its own picture."""
    cloth, tris, layer, covers = True, 3400, 0, None
    lo, hi = V(9, 9, 9), V(9, 9, 9)

    def __init__(self, name): self.name = name
    def f(self, p): return np.full(len(p), 9.)
    def weights(self, p):
        from heads import weights
        return weights(p)


def step(x, w=.0015): return np.clip(.5 + x / w, 0, 1)          # 1 where x > 0
def within(x, a, b): return step(x - a) * step(b - x)


def coat(rgb, rough=.55, metal=0., wear=(.36, .35, .33), wearing=1., dirt=1., dye=0., dark=None, dust=.35):
    """Paint over a hard part: rubbed at the edges, dirt in the corners; `dark` is a mask from (p, n). With `dye` the colour only shades it."""
    def paint(p, n, f):
        e = edge(f, p); g = fbm(p, .03); fine = noise(p, .006)
        c = np.tile(V(*rgb), (len(p), 1)) * (1 + .07 * fbm(p, .09)[:, None] + .03 * fine[:, None]); ro = np.full(len(p), rough) + .06 * g; me = np.full(len(p), metal); dy = np.full(len(p), float(dye))
        da = np.clip(dark(p, n), 0, 1) if dark else np.zeros(len(p)); c = c * (1 - da[:, None]) + V(.055, .056, .058) * da[:, None]; ro = ro * (1 - da) + .45 * da; dy = dy * (1 - da)
        w = np.clip((e - .13 + .06 * g + .04 * fine) * 8, 0, 1) * wearing * .6; c = c * (1 - w[:, None]) + (V(*wear) if not dye else c * 1.35) * w[:, None]; ro = ro * (1 - w) + .42 * w
        d = np.clip((-e - .02 + .03 * g) * 5, 0, 1) * dirt * .5; c = c * (1 - d[:, None] * .55); ro = ro * (1 - d) + .9 * d
        return dict(rgb=np.clip(c, 0, 1), rough=np.clip(ro, .12, 1), metal=np.clip(me, 0, 1), dye=dy, dust=np.clip(dust * (.6 + .5 * g) + d * .4 + .35 * np.clip(n[:, 1], 0, 1), 0, 1))
    return paint


def stuff(dye=.5, shade=1., rough=.93, dust=.3, seams=None, rgb=None, dark=None):
    """Cloth or webbing: paler where it stands out, darker in its folds and along its seams, a thread now and then."""
    def paint(p, n, f):
        g = fbm(p, .05); e = edge(f, p, .010); fine = noise(p, .004); s = np.clip(seams(p, n), 0, 1) if seams else np.zeros(len(p))
        k = .5 * shade * (1 + .09 * g + .05 * fine + .55 * np.clip(e, -.5, .28)) * (1 - .35 * s); c = np.tile(V(1, 1, 1), (len(p), 1)) * k[:, None]; dy = np.full(len(p), float(dye)); ro = np.full(len(p), rough)
        if rgb is not None: c = V(*rgb) * 2 * k[:, None]; dy[:] = 0
        if dark: d = np.clip(dark(p, n), 0, 1); c = c * (1 - d[:, None]) + V(.06, .06, .062) * d[:, None]; dy = dy * (1 - d); ro = ro * (1 - d) + .5 * d
        return dict(rgb=np.clip(c, 0, 1), rough=ro, metal=np.zeros(len(p)), dye=dy, dust=np.clip(dust * (.7 + .6 * g) + .3 * np.clip(n[:, 1], 0, 1), 0, 1))
    return paint


def webbing(dye=.5, shade=1., dust=.35, lines=None, across=None):
    """Nylon tape and Cordura: every length of it has faded in its own way, is rubbed pale along its edges, dark where one lies on another, and sewn with a row of stitches.
    lines(p, n): how far from the nearest edge of a tape, m, and how far along it; across: more dark, from (p, n)."""
    base = stuff(dye, shade, dust=dust)

    def paint(p, n, f):
        c = base(p, n, f); e, along = lines(p, n) if lines else (np.full(len(p), 9.), np.zeros(len(p))); out = edge(f, p, .0045); sewn = np.clip(1 - np.abs(e - .0034) / .0011, 0, 1) * (np.sin(along * 2 * np.pi / .0056) > -.2)
        k = (1 + .34 * np.clip(out, 0, .5)) * (1 - 1.05 * np.clip(-out - .02, 0, .5)) * (1 + .10 * np.sin(along * 2 * np.pi / .0021) * (e < .03)) * (1 + .16 * np.clip(1 - e / .0022, 0, 1)) * (1 - .34 * np.clip(1 - np.abs(e + .0014) / .0016, 0, 1)) * (1 + .11 * fbm(p, .16)) * (1 + .05 * noise(p, .0022))
        k = k * (1 - .55 * np.clip(across(p, n), 0, 1)) if across else k; c["rgb"] = np.clip(c["rgb"] * (k * (1 + .42 * sewn))[:, None], 0, 1); c["rough"] = np.clip(c["rough"] - .10 * np.clip(1 - e / .03, 0, 1) + .05 * noise(p, .01), .3, 1); return c
    return paint


def stitched(e, along):
    """How a tape's own thickness, its hem and its stitches stand out, m."""
    return .0009 * step(e, .0016) + .0005 * np.clip(1 - np.abs(e - .0034) / .0010, 0, 1) * (np.sin(along * 2 * np.pi / .0056) > -.2) - .0007 * np.clip(1 - np.abs(e - .0034) / .0022, 0, 1)


def side(s): return "R" if s > 0 else "L"
def crease(p, deep=.003, size=.06): return deep * fbm(p * V(1, .55, 1), size)


# ---- on the head ------------------------------------------------------------------------------------------------------
HEAD = V(0, 1.793, -.049)                 # the middle of a helmet; his eyes are 25 mm lower
HAT, CLOTHED, CORDURA = .5, 1., .5


def turn(q): return np.abs(np.arctan2(q[:, 0] / .122, -q[:, 2] / .147))          # 0 in front of him, pi behind


def rim(a, high):
    """The helmet's lower edge: level over the brow, down round the ears (or over them, where a headset sits), low on the nape."""
    front = .004 - .010 * np.clip(a / .7, 0, 1) ** 2
    if high: return front + np.clip((a - 1.9) / .45, 0, 1) * -.082
    s = np.clip((a - .72) / .42, 0, 1); s = s * s * (3 - 2 * s); return front * (1 - s) - s * (.074 + .008 * np.clip((a - 1.7) / 1.2, 0, 1))


SHELL = V(.1140, .1215, .1385)            # half a helmet: 24 cm wide with its edge and 28 long, as they are


def helmet(high, covered, mount=True, rails=False):
    rad = SHELL + (.0025 if covered else 0)

    def flat(p): q = p - HEAD; return sup(q, rad, 2.18) - .0060 * np.clip(1 - (q[:, 1] - rim(turn(q), high)) / .028, 0, 1) ** 2                 # it opens a little at the edge
    def seam(q): return np.minimum(np.abs(np.abs(q[:, 0]) - .046 - .10 * q[:, 1]), np.where(q[:, 1] < .075, np.abs(q[:, 2] - .012 - .15 * q[:, 1]), 9))

    def f(p):
        q = p - HEAD; y = q[:, 1]; a = turn(q); d = flat(p); low = rim(a, high)
        if covered:     # cotton drawn over it: slack between its seams, gathered under the band, with loops for leaves
            slack = np.clip(seam(q) / .02, 0, 1); pull = noise(np.stack([a * .16, y * .35, 0 * a], 1), .020) * np.clip(1 - (y - low - .026) / .05, 0, 1); d = d - slack * (.0030 * fbm(p, .055) + .0022 * (1 - 2 * np.abs(noise(p * V(1, 1.4, 1), .034)))) - .0022 * pull + .0016 * groove(seam(q), .0026)
            d = d - .0030 * within(y - low - .030, -.0085, .0085); d = d - .0022 * within(((a * .125) % .034) - .017, -.0045, .0045) * within(y - low - .030, -.011, .011)
        else:           # paint over Kevlar: hook tape on top and at the sides, a bolt here and there, knocks
            tape = np.maximum(within(np.abs(q[:, 0]), -1, .034) * within(q[:, 2], -.050, .072) * (y > .06), within(np.abs(q[:, 2] - .018), -1, .036) * within(y - .045, -.024, .024)); d = d - .0014 * tape - .0009 * fbm(p, .05) + .0010 * np.clip(noise(p, .014) - .45, 0, 1)
            for b in ((.110, .000, -.060), (.108, .004, .062), (.040, .012, .130)): d = d - .0016 * step(.0058 - np.linalg.norm((q * V(0, 1, 1) + np.abs(q) * V(1, 0, 0) - V(*b)) * V(.4, 1, 1), axis=1))
        d = meet(d, low - y, .003)                                   # filled: its lining is as good as solid from below
        d = join(d, meet(np.abs(y - low - .003) - .0042, np.abs(flat(p)) - .0024, .001), .0008)                                            # the rubber round its edge
        if mount: d = join(d, meet(box(q - V(0, .036, -rad[2] + .008), (.018, .019, .018), .005), sup(q, rad + .007, 2.18), .002), .001); d = d + .003 * within(np.abs(q[:, 0]), -1, .007) * within(y - .036, -.011, .011) * (q[:, 2] < -.1)
        if rails:
            x = np.abs(q[:, 0]); d = join(d, meet(box(np.stack([x - rad[0] + .002, y - .020 + .10 * q[:, 2], q[:, 2] - .004], 1), (.012, .0080, .060), .004), sup(q, rad + .0078, 2.18), .002), .001); d = d + .002 * bands(q[:, 2], .016, .004) * (x > rad[0] - .001) * (np.abs(y - .020) < .02)
        return d

    def hard(p, n): q = p - HEAD; x = np.abs(q[:, 0]); return np.maximum((x < .0185) * (np.abs(q[:, 1] - .036) < .0195) * (sup(q, rad, 2.18) > .0016) * mount, rails * (x > .1) * (np.abs(q[:, 1] - .020 + .10 * q[:, 2]) < .0085) * (np.abs(q[:, 2] - .004) < .061)) * 1. * (q[:, 2] < .1)
    def lining(p, n): q = p - HEAD; return np.maximum.reduce([hard(p, n), step(-.45 - n[:, 1], .1) * (sup(q, rad, 2.18) < -.0035), .85 * (np.abs(q[:, 1] - rim(turn(q), high) - .003) < .0044)])
    if covered:
        base = stuff(1., dust=.30, seams=lambda p, n: groove(seam(p - HEAD), .002), dark=lining)

        def paint(p, n, g):
            c = base(p, n, g); q = p - HEAD; k = (np.abs(q[:, 1] - rim(turn(q), high) - .030) < .0088) & (c["dye"] > .9); c["dye"] = np.where(k, .5, c["dye"]); c["rgb"] = c["rgb"] * (np.where(k, .85, 1) * (1 - .12 * np.clip(fbm(p, .04), 0, 1)))[:, None]; return c           # the band that holds the cover
    else:
        base = coat((.47, .47, .47), rough=.82, dye=.5, dark=lining, wearing=1.)

        def paint(p, n, g):     # scratched where it met door frames, chalky where hands and straps rub
            c = base(p, n, g); q = p - HEAD; u = noise(q @ np.array([[.1, .9, .3], [.05, .1, .9], [1.6, .2, .1]]), .010); v = noise(q @ np.array([[.7, .1, .3], [.6, .05, .5], [.2, 1.7, .1]]), .009); cut_ = np.clip((np.maximum(u, v) - .62) * 6, 0, 1) * np.clip(noise(p, .05) * 2 + .4, 0, 1)
            tape = np.maximum((np.abs(q[:, 0]) < .034) & (q[:, 2] > -.050) & (q[:, 2] < .072) & (q[:, 1] > .06), (np.abs(q[:, 2] - .018) < .036) & (np.abs(q[:, 1] - .045) < .024)) * (c["dye"] > .4); c["rgb"] = c["rgb"] * ((1 + .24 * cut_) * (1 + .13 * fbm(p, .035)) * np.where(tape, .74 + .10 * noise(p, .0025), 1))[:, None]; c["rough"] = np.where(tape, .97, c["rough"] - .1 * cut_); return c
    return Piece(f, HEAD - V(.17, .13, .19), HEAD + V(.17, .17, .19), paint, {"Head": 1}, 2100, .0032, field=headf, covers=lambda p: (sup(p - HEAD, rad, 2.18) < 0) & (p[:, 1] - HEAD[1] > rim(turn(p - HEAD), high) + .018))


def straps():
    """Chin straps: down from the edge before and behind the ear, meeting under the jaw."""
    def slab(q, a, b):
        """A strip 16 mm wide from a to b, seen from the side; how far out it lies is the head's business."""
        ab = (b - np.asarray(a)) * [.3, 1, 1]; t = np.clip(((q - a) * [.3, 1, 1] @ ab) / (ab @ ab), 0, 1); return np.linalg.norm((q - a - t[:, None] * (b - np.asarray(a))) * [.35, 1, 1], axis=1) - .008

    def f(p):
        q = p.copy(); q[:, 0] = np.abs(q[:, 0]); at = [V(*a) for a in ((.086, 1.805, -.092), (.077, 1.705, -.085), (.045, 1.647, -.115), (-.01, 1.632, -.135))]
        d = np.minimum.reduce([slab(q, at[0], at[1]), slab(q, at[1], at[2]), slab(q, at[2], at[3]), slab(q, (.090, 1.765, .030), at[1])]); return meet(d, skin(headf(p) - .0035, .0045), .001)
    return Piece(f, (-.13, 1.60, -.22), (.13, 1.82, .06), stuff(.5, shade=.75, dust=.1), {"Head": 1}, 420, .0030, field=headf)


def headset():
    def f(p):
        q = p - HEAD - V(0, -.046, .046); x = np.abs(q[:, 0]) - .101; d = box(np.stack([x, q[:, 1], q[:, 2]], 1), (.018, .040, .031), .013); d = d + .0025 * groove(np.hypot(q[:, 1] / 1.25, q[:, 2]) - .018, .003) * (x > 0)
        return join(d, meet(cap(p, HEAD + V(-.112, -.070, .015), HEAD + V(-.040, -.128, -.125), .0045), -headf(p) + .002), .002)
    return Piece(f, HEAD + V(-.15, -.15, -.17), HEAD + V(.15, .02, .11), coat((.155, .150, .125), rough=.72, wearing=.4), {"Head": 1}, 620, .0032, field=headf)


def balaclava(up=False):
    """A knitted tube drawn over head and mouth, open at the eyes; or only pulled up over the nose."""
    def f(p):
        q = p - HEAD; d = skin(headf(p) - .0035, .006) - .0016 * fbm(p * V(.8, 1.7, .8), .022)
        d = cut(d, ell(q - V(0, -.026, -.135), (.056, .0185, .075)), .003); d = meet(d, 1.585 - p[:, 1]); return meet(d, q[:, 1] + .050 + .16 * (q[:, 2] + .13), .003) if up else d
    return Piece(f, (-.125, 1.575, -.205), (.125, 1.925, .10), stuff(.0, rgb=(.115, .112, .100), dust=.12), head_and_neck, 1300 if not up else 800, .0033, cloth=True, field=headf, layer=1,
                 covers=(lambda p: p[:, 1] - HEAD[1] < -.062 - .16 * (p[:, 2] - HEAD[2] + .13)) if up else lambda p: ell(p - HEAD - V(0, -.026, -.135), (.062, .0245, .085)) > 0)


def head_and_neck(p):
    from heads import weights
    return weights(p)


def goggles(up=False):
    """Against dust: a soft frame round one curved glass, on a broad band. Over his eyes, or pushed up on the helmet."""
    T = V(0, -.028, -.118) if not up else V(0, .072, -.108); A = axes((0, 0, -1)) if not up else axes((0, .62, -1))
    on = (lambda p: headf(p)) if not up else (lambda p: sup(p - HEAD, SHELL + .0035, 2.18))

    def local(p): q = loc(p, HEAD + T, A); return np.stack([q[:, 0], q[:, 1], q[:, 2] - .030 + 2.1 * q[:, 0] ** 2], 1)
    def f(p):
        q = local(p); d = box(q, (.083, .040, .032), .020); nose = np.hypot(q[:, 0] / .85, q[:, 1] + .050) - .022; d = cut(d, nose, .006); glass = box(q - V(0, .002, .030), (.069, .027, .012), .016); d = cut(d, meet(glass, -(q[:, 2] - .026)), .002)
        d = meet(d, -on(p) + .0005, .002); q = p - HEAD; band = meet(skin(on(p) - .003, .005), np.abs(q[:, 1] - (T[1] if not up else .035) - (0 if not up else .10) * -q[:, 2] - (.42 * np.maximum(-q[:, 2] - .03, 0) if up else 0)) - .015, .001); return join(d, meet(band, -(q[:, 2] + (.075 if not up else .112))), .002)

    def paint(p, n, g):
        c = coat((.080, .080, .076), rough=.75, wearing=.3, dust=.3)(p, n, g); q = local(p); m = ((np.abs(q[:, 0]) < .0675) & (np.abs(q[:, 1] - .002) < .0255) & (q[:, 2] > .020)) * 1.; c["rgb"] = c["rgb"] * (1 - m[:, None]) + V(.045, .047, .046) * m[:, None]; c["rough"] = c["rough"] * (1 - m) + .16 * m; c["dust"] = c["dust"] * (1 - .55 * m); return c
    return Piece(f, HEAD - V(.17, .10, .22), HEAD + V(.17, .17, .19), paint, {"Head": 1}, 900, .0032, field=on)


def glasses():
    def f(p):
        q = p - HEAD - V(0, -.030, 0); x = np.abs(q[:, 0]); front = np.maximum(np.abs(np.hypot(q[:, 0] / 1.02, q[:, 2] - .030) - .148) - .0027, np.maximum(np.abs(q[:, 1] + .002) - .020 + .30 * np.maximum(x - .045, 0), np.maximum(x - .070, q[:, 2] + .05))); front = cut(front, np.hypot(q[:, 0], (q[:, 1] + .028)) - .014)
        return join(front, meet(cap(np.stack([x, q[:, 1], q[:, 2]], 1), (.070, .010, -.095), (.090, .004, .030), .0026), -headf(p) + .0002), .001)
    return Piece(f, HEAD + V(-.12, -.07, -.17), HEAD + V(.12, .01, .06), coat((.050, .048, .044), rough=.18, wearing=0, dirt=.2, dust=.15), {"Head": 1}, 560, .0018, field=lambda p: np.full(len(p), 9.))


def field_cap():
    """The soft peaked cap: a crown with a sag in it on an upright band, washed and sat on."""
    def top(q): return .108 - .10 * q[:, 2] - 2.2 * q[:, 0] ** 2 - .008 * np.exp(-(q[:, 0] / .05) ** 2 - ((q[:, 2] - .01) / .06) ** 2)

    def f(p):
        q = p - HEAD - V(0, .002, .0); x, y, z = q.T; soft = np.clip((y - .035) / .03, 0, 1); a = np.arctan2(x, z); buckle = .0050 * soft * noise(np.stack([a * .11, y * .8, 0 * y], 1), .036) + .0024 * soft * (1 - 2 * np.abs(noise(p, .028)))
        r = np.hypot(x / .0925, (z + .004) / .1190); d = (r - 1 + .06 * np.clip(y - .03, 0, 1) / .05) * .100 - buckle; d = meet(np.maximum(d, -y + .003 + .10 * z), y - top(q), .009) - .0012 * fbm(p, .03) + .0014 * groove(np.abs(y - top(q) + .007), .0022) * (r > .8) + .0012 * groove(y - .036 - .06 * z, .002)
        bill = np.abs(y - .008 - .34 * (z + .115) + 3.4 * x ** 2 + .0012 * noise(p, .03)) - .0022; bill = meet(bill, (np.hypot(x / .080, (z + .098) / .092) - 1) * .085, .002); return join(d, np.maximum(bill, z + .085), .003)

    def seams(p, n): q = p - HEAD; return np.maximum(groove(q[:, 1] - .038 - .06 * q[:, 2], .0018), .8 * groove(((q[:, 2] + .100) % .009) - .0045, .0008) * (q[:, 1] < .012) * (q[:, 2] < -.12))
    return Piece(f, HEAD - V(.14, .07, .23), HEAD + V(.14, .150, .16), stuff(1., dust=.25, seams=seams), {"Head": 1}, 1700, .0030, field=headf, covers=lambda p: p[:, 1] - HEAD[1] > .024 + .10 * (p[:, 2] - HEAD[2]))


def knit():
    """A knitted cap with its edge turned up."""
    line = lambda q: -.004 + .16 * q[:, 2] + .10 * np.maximum(q[:, 2], 0)  # noqa: E731

    def f(p):
        q = p - HEAD; y = q[:, 1] - line(q); a = np.arctan2(q[:, 0], q[:, 2] - .004); rib = np.abs(np.sin(a * 62)); slack = np.clip((y - .055) / .05, 0, 1); d = headf(p) - .0050 - .0075 * slack - slack * .0040 * noise(p * V(1, .7, 1), .042) - .0012 * fbm(p, .03) - .0011 * rib * np.clip((.115 - q[:, 1]) / .03, 0, 1)
        roll = headf(p) - .0100 - .0016 * noise(p, .035) - .0014 * rib + .9 * np.maximum(np.abs(y - .026) - .020, 0); return np.maximum(join(d, roll, .0015), -y)
    return Piece(f, HEAD - V(.14, .07, .17), HEAD + V(.14, .140, .16), stuff(0, rgb=(.085, .088, .080), rough=.98, dust=.15), {"Head": 1}, 1500, .0030, field=headf, covers=lambda p: p[:, 1] - HEAD[1] > .016 + .16 * (p[:, 2] - HEAD[2]))


def beret():
    """Felt, pulled down over his right ear, a band of leather and a small dull badge over the left eye."""
    def f(p):
        q = p - HEAD; x, y, z = q.T; band = meet(skin(headf(p) - .0035, .006), np.abs(y - .010 - .10 * z) - .0085, .002)
        crown = headf(p) - .0065 - .010 * np.clip((y - .03) / .05, 0, 1); a = np.array([[np.cos(.78), -np.sin(.78), 0], [np.sin(.78), np.cos(.78), 0], [0, 0, 1]]); u = (q - V(.056, .054, .010)) @ a.T; flop = ell(u, (.070, .017, .105))
        way = np.arctan2(u[:, 0] + .075, u[:, 2] + .075); fold = noise(np.stack([way * .10, 0 * way, 0 * way], 1), .021) * np.clip(np.hypot(u[:, 0] + .075, u[:, 2] + .075) / .10 - .3, 0, 1)      # drawn towards the badge
        d = join(crown, flop, .030) - .0034 * fold - .0014 * fbm(p, .035); d = meet(d, -y + .012 + .10 * z, .004); return join(d, band, .0025)

    def paint(p, n, g):
        c = stuff(0, rgb=(.120, .130, .105), rough=.97, dust=.1)(p, n, g); q = p - HEAD; k = (np.abs(q[:, 1] - .012 - .10 * q[:, 2]) < .0095) & (headf(p) < .0095); c["rgb"] = np.where(k[:, None], V(.05, .047, .043), c["rgb"]); c["rough"] = np.where(k, .5, c["rough"])
        b = (np.hypot(q[:, 0] + .035, q[:, 1] - .038) < .013) & (q[:, 2] < -.08); c["rgb"] = np.where(b[:, None], V(.38, .36, .30), c["rgb"]); c["metal"] = np.where(b, .8, c["metal"]); c["rough"] = np.where(b, .45, c["rough"]); return c
    return Piece(f, HEAD - V(.17, .06, .18), HEAD + V(.20, .15, .18), paint, {"Head": 1}, 1700, .0030, field=headf, covers=lambda p: p[:, 1] - HEAD[1] > .024 + .10 * (p[:, 2] - HEAD[2]))


# ---- the squad's closed helmet, its visor, and what he has along his spine ----------------------------------------------
HOOD = V(0, 1.793, -.0705)
OLIVE, PALE, IRON_ = (.098, .106, .104), (.44, .41, .33), (.118, .126, .112)


def composite(rgb=OLIVE, dark=None, bolts=None, dust=.24, rough=.70, printed=False, bare=None):
    """Painted plates that have been worn for months: rubbed to the pale ground along every edge, scratched, brown in the seams, dusty on top; `printed`: sprayed in the army's pattern. `dark` is rubber and glass from (p, n), `bolts` steel."""
    def paint(p, n, f):
        out, deep = edge(f, p, .0040), edge(f, p, .0090); g, big, fine = fbm(p, .030), fbm(p, .11), noise(p, .0040); c = np.tile(V(*rgb), (len(p), 1)) * (1 + .10 * big + .06 * g + .04 * fine)[:, None] * (1 + .03 * fbm(p + 3, .07)[:, None] * V(1, .1, -1.2))
        rub = np.clip((out - .085 + .05 * g + .05 * fine) * 7, 0, 1) * np.clip(.55 + .6 * fbm(p, .055), .12, 1); r = lambda k: noise(p @ np.linalg.qr(np.random.default_rng(k).normal(size=(3, 3)))[0] * V(.16, 1, 1), .0052)  # noqa: E731
        line = np.clip((np.maximum(r(1), r(2)) - 1.42) * 2.4, 0, 1) * np.clip(noise(p, .045) * 1.5 + .5, 0, 1); chip = np.clip((noise(p, .0065) + .7 * noise(p, .017) - 2.05 + 2.2 * np.clip(out, 0, .4)) * 3, 0, 1) * np.clip(noise(p, .07) + .2, 0, 1); w = np.clip(.75 * rub + .55 * line + (.45 if printed else .6) * chip, 0, .92)
        c = c * (1 - w[:, None]) + V(*(bare or PALE)) * (.92 + .1 * fine)[:, None] * w[:, None]; dirt = np.clip((-deep - .012 + .012 * g) * 7, 0, 1); c = c * (1 - .62 * dirt[:, None]) + V(.15, .115, .080) * .5 * dirt[:, None]; ro = rough + .07 * g + .10 * dirt - .08 * w; me = np.zeros(len(p)); du = np.clip(dust * (.7 + .5 * g) + .42 * np.clip(n[:, 1], 0, 1) + .35 * dirt, 0, 1)
        dy = step(.42 - w, .25) if printed else np.zeros(len(p))
        for m, col, rr, mm in ((bolts, V(.27, .265, .25), .48, .5), (dark, V(.050, .051, .053), .74, 0)):
            if m is None: continue
            a = np.clip(m(p, n), 0, 1); c = c * (1 - a[:, None]) + col * (1 + .9 * np.clip(out, 0, .3) + .10 * fine)[:, None] * a[:, None]; ro = ro * (1 - a) + rr * a; me = me * (1 - a) + mm * a; dy = dy * (1 - a)
        return dict(rgb=np.clip(c, 0, 1), rough=np.clip(ro, .15, 1), metal=me, dye=dy, dust=du)
    return paint


def bowl(p):
    """The outside of the helmet: two centimetres of padding round his skull, straight down from the temples, its brow drawn out to a brim."""
    q = p - HOOD; y = q[:, 1]; d = sup(np.stack([q[:, 0], np.where(y > 0, y, y * .55), q[:, 2]], 1), V(.1020, .1190, .1130), 2.3); front = np.clip((-p[:, 2] - .105) / .06, 0, 1); front = front * front * (3 - 2 * front)
    return d - .0215 * front * np.clip((1.868 - p[:, 1]) / .050, 0, 1) ** 1.25


def upon(p, off, t, e, soft=.0012):
    """A flat part that lies on the helmet: `off` from it, `t` thick, inside the outline e."""
    g = bowl(p) - off; return meet(meet(skin(g, t), e, soft), (g - t / 2 + e + .0022) * .7071, soft)


def hood():
    """A combat helmet of plates: brim, crown and side plates, a rail each side, ear cups in frames of their own, a battery and its cable behind, a pad on the nape."""
    edge_ = [(-.30, 1.8145), (-.150, 1.8125), (-.106, 1.808), (-.090, 1.790), (-.086, 1.742), (-.066, 1.716), (-.010, 1.700), (.080, 1.694), (.080, 1.96), (-.30, 1.96)]; brow = [(-.30, 1.823), (-.118, 1.820), (-.098, 1.832), (-.118, 1.852), (-.150, 1.868), (-.30, 1.884)]
    side = [(-.092, 1.852), (-.066, 1.876), (-.010, 1.876), (.018, 1.850), (.022, 1.790), (.004, 1.760)]; frame = [(-.083, 1.738), (-.083, 1.780), (-.067, 1.800), (-.023, 1.800), (-.008, 1.783), (-.008, 1.734), (-.024, 1.714), (-.067, 1.714)]; wire = [(.046, 1.803), (.030, 1.788), (.012, 1.772), (-.006, 1.764), (-.020, 1.764)]

    def f(p):
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; e = outline(y, z, edge_); g = bowl(p); front = z < -.09; d = meet(g, e, .0035); rail = np.abs(y - 1.838 - .05 * (z + .05)) - .0078
        d = d - .0030 * step(-outline(y, z, brow), .0025) * step(g + .02) * front                                                    # the plate the brim belongs to
        crown = np.maximum(x - .036 - .06 * np.clip(-z - .07, -.05, .08), 1.872 - y - .5 * np.clip(z, 0, .1)); d = d - .0028 * step(-crown, .0028) + .0016 * groove(crown + .012, .0014) * (y > 1.87)
        d = d + .0022 * groove(stroke(z, y, side), .0017) * (x > .045) - .0022 * step(1.7245 - y - .10 * z, .0025) * (z > -.06)
        d = join(d, meet(np.abs(e + .0012) - .0034, np.abs(g) - .0026, .001), .0006)                                                 # the rubber round its edge
        d = join(d, meet(meet(skin(g - .0035, .0130), np.maximum(rail, np.abs(z + .046) - .043), .0012), (np.abs(g - .0035) + rail - .0025), .001), .0005) + .0030 * bands(z, .0110, .0030) * step(-np.abs(rail + .0078) + .0045, .001) * (np.abs(z + .046) < .036) * (x > .06) * (g > .004)
        d = join(d, meet(upon(p, .0040, .0110, np.maximum(x - .0175, np.abs(y - 1.8480) - .0165)), z + .1, 0), .0006); d = d + .0030 * step(.0055 - x) * within(y, 1.838, 1.858) * front * (g > .006)                # what the night glass hangs on
        a = slab(p, frame, .1165, .0050) ; a = np.maximum(a, .080 - x); c = np.maximum((np.abs((z + .0455) / .0265) ** 3 + np.abs((y - 1.757) / .0315) ** 3) ** (1 / 3) - 1, -9) * .0275; cup = meet(meet(c, x - .1290, .003), (c + x - .1290 + .006) * .7071, .002); d = join(d, a, .0005); d = d + .0016 * groove(c - .0022, .0014) * (x > .112); d = join(d, np.maximum(cup, .09 - x), .0005)
        d = d + .0022 * step(-c - .0085, .002) * (x > .122) - .0030 * step(-c - .0115, .002) * (x > .122) + .0015 * groove(y - 1.757, .0012) * (c < -.012) * (x > .122)
        d = join(d, meet(meet(skin(g - .0035, .0120), np.abs(z + .045) - .0085, .001), np.abs(y - 1.816) - .022), .0008)                    # the arm that holds the cup
        b = p - V(0, 1.808, .0440); ab = np.abs(b); k = meet(meet(np.maximum(ab[:, 0] - .040, ab[:, 1] - .0265), ab[:, 2] - .0150, .0008), np.maximum(ab[:, 0] + ab[:, 1] - .0565, np.maximum(ab[:, 0] - .040, ab[:, 1] - .0265) + b[:, 2] - .0150 + .006) * .7071, .001)
        k = k + .0018 * groove(ab[:, 0] - .0255, .0013) * (b[:, 2] > 0) + .0022 * np.clip(bands(b[:, 1], .0080, .0022), 0, 1) * (ab[:, 0] < .018) * (ab[:, 1] < .0165) * (b[:, 2] > .01); d = join(d, k, .0006); d = join(d, box(np.stack([ab[:, 0] - .0405, b[:, 1], b[:, 2] - .002], 1), (.0045, .0110, .0075), .002), .0006)
        d = join(d, np.where(x > .02, np.hypot(g - .0030, stroke(z, y, wire)) - .0036, .05), .001); d = join(d, np.where(x > .02, upon(p, .0030, .0085, np.hypot(z - .012, y - 1.772) - .0075), .05), .0005)       # the cable and a clip over it
        pad = meet(meet(skin(g + .0115, .0190), np.maximum(y - 1.7030, 1.6600 - y), .005), -.012 - z, .004) - .0016 * np.clip(np.abs(np.sin(p[:, 0] * np.pi / .034)), 0, .6); d = join(d, pad, .0008)
        for bz, by in ((-.076, 1.824), (-.010, 1.824), (.026, 1.832), (-.030, 1.888)): d = d + .0012 * groove(np.hypot(z - bz, y - by) - .0042, .0012) * (x > .04)
        return d

    def pads(p, n): x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = bowl(p); return np.maximum.reduce([step(-g - .0060, .003) * (outline(y, z, frame) > -.001) * (y < 1.83), 1. * (np.abs(outline(y, z, edge_) + .0012) < .0036) * (np.abs(g) < .0034), 1. * (y < 1.7035) * (z > -.013) * (outline(y, z, edge_) > .0028)])

    def dark(p, n):
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = bowl(p); c = (np.abs((z + .0455) / .0265) ** 3 + np.abs((y - 1.757) / .0315) ** 3) ** (1 / 3) * .0275 - .0275
        return np.maximum.reduce([pads(p, n), step(x - .1172) * step(c + .0075), 1. * (np.abs(y - 1.838 - .05 * (z + .05)) < .0082) * (np.abs(z + .046) < .0434) * (g > .0022) * (x > .06), 1. * (stroke(z, y, wire) < .0042) * (g > .0012) * (x > .042) * (z < .040), 1. * (x < .0180) * (np.abs(y - 1.848) < .0170) * (g > .0050) * (z < -.1)])
    def bolts(p, n): x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; return np.max([step(.0043 - np.hypot(z - a, y - b)) for a, b in ((-.010, 1.824), (.026, 1.832), (-.030, 1.888))], 0) * (x > .04)
    base = composite(rgb=(.47, .47, .47), dark=dark, bolts=bolts, printed=True, dust=.30); plain_ = composite(rgb=(.265, .250, .190), bare=(.36, .34, .285), dust=.30)

    def cover(p, n, g, c):
        """The print is on a cover of cloth drawn over the shell: panels sewn together with a pale thread, rubbed pale over every edge and greasy beside it. Nothing flakes off cloth."""
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; out, deep = edge(g, p, .0040), edge(g, p, .0090); big, mid, fine = fbm(p, .060), fbm(p + 5, .018), noise(p, .0030)
        crown = np.maximum(x - .036 - .06 * np.clip(-z - .07, -.05, .08), 1.872 - y - .5 * np.clip(z, 0, .1)) + .012; panel = np.where(x > .045, stroke(z, y, side), 9.); hem = outline(y, z, edge_) + .0085
        seam = np.minimum(np.abs(crown) + 9 * (y < 1.87), panel); run = np.where(np.abs(hem) < .003, z + p[:, 0], y + z * .8 + x * .6); two = np.minimum(np.abs(seam - .0036), np.abs(hem))
        thread = step(.00036 - two, .0003) * (np.mod(run, .0030) < .0021); v = .47 * (1 + .10 * big + .09 * mid + .04 * fine) * (1 + .30 * np.clip(out * 4, 0, 1)) * (1 - .42 * np.clip((-deep - .010) * 8, 0, 1)) * (1 - .38 * np.exp(-(seam / .0016) ** 2)) * (1 - .12 * np.exp(-(seam / .007) ** 2))
        return dict(rgb=np.clip(v * (1 + .30 * thread), 0, 1)[:, None] * np.ones(3), rough=np.full(len(p), .93), metal=np.zeros(len(p)), dye=np.ones(len(p)), dust=c["dust"])

    def paint(p, n, g):     # what is screwed on came in plain olive
        c = base(p, n, g); k = plain_(p, n, g); x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; own = ((x > .1035) & (outline(y, z, frame) < .004) | (z > .043) & (np.abs(y - 1.808) < .028) & (x < .046)) & (c["dye"] > 0)
        hard = np.maximum(dark(p, n), bolts(p, n)) > .3; s = cover(p, n, g, c)
        for q in c: m = own[:, None] if c[q].ndim > 1 else own; h = hard[:, None] if c[q].ndim > 1 else hard; c[q] = np.where(m, k[q], np.where(h, c[q], s[q]))
        lamp = (np.hypot(p[:, 0] - .0310, y - 1.8230) < .0024) & (z > .054); c["rgb"][lamp] = (.55, .86, 1.); c["rough"][lamp] = .9; c["metal"][lamp] = c["dust"][lamp] = 0; c["dye"][lamp] = GLASS        # his set is on
        return c
    return Piece(f, (-.140, 1.645, -.225), (.140, 1.930, .075), paint, {"Head": 1}, 3600, .0021, field=headf, covers=lambda p: (bowl(p) < -.008) & (outline(p[:, 1], p[:, 2], edge_) < -.012))


def face_(p, wide, deep, n): return sup(np.stack([p[:, 0], 0 * p[:, 0], p[:, 2] + .075], 1), V(wide, 1, deep), n)


def mandible():
    """A guard for jaw and mouth, clipped to the frames of the ear cups: only with the visor down."""
    line = [(-.060, 1.744), (-.098, 1.738), (-.140, 1.704), (-.166, 1.6945), (-.250, 1.6945), (-.250, 1.6400), (-.186, 1.6340), (-.140, 1.6480), (-.060, 1.704)]

    def f(p):
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = face_(p, .0930, .1240, 2.4) + .30 * np.clip(1.672 - y, 0, .05); e = outline(y, z, line); lay = lambda off, t, e: meet(meet(skin(g - off, t), e, .0012), (g - off - t / 2 + e + .003) * .7071, .001)  # noqa: E731
        d = lay(0, .0075, e); d = join(d, lay(.0040, .0080, np.maximum(np.maximum(x - .033, e + .004), x + np.abs(y - 1.667) - .049) + 9 * (z > -.12)), .0005)
        for a in (.0085, .0235): d = d + .0065 * step(-np.maximum(np.abs(x - a) - .0034, np.abs(y - 1.668) - .0125), .0014) * (z < -.15)
        d = d + .0016 * groove(e + .0095, .0013) * (z > -.176) * (x > .04); return join(d, lay(.0040, .0070, np.maximum(np.abs(z + .090) - .010, np.abs(y - 1.7205 + .5 * (z + .09)) - .010) + 9 * (x < .06)), .0005)

    def bolts(p, n): return step(.0042 - np.hypot(p[:, 2] + .090, p[:, 1] - 1.7205)) * (np.abs(p[:, 0]) > .06)
    def dark(p, n): x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = face_(p, .0930, .1240, 2.4) + .30 * np.clip(1.672 - y, 0, .05); return np.maximum(step(-g - .0030), np.max([1. * (np.abs(x - a) < .0040) * (np.abs(y - 1.668) < .0130) for a in (.0085, .0235)], 0) * (z < -.15) * (g < .0062))
    return Piece(f, (-.115, 1.620, -.225), (.115, 1.760, -.040), composite(rgb=(.265, .250, .190), dark=dark, bolts=bolts, dust=.24), {"Head": 1}, 900, .0022, field=headf, layer=3, hide=lambda m, n: (face_(m, .0930, .1240, 2.4) < -.0025) & ((n * grad(lambda q: face_(q, .0930, .1240, 2.4), m, .004)).sum(1) < -.7))


def visor(up):
    """One flat dark glass in a rubber frame, on two arms that turn at the rails: under the brim before his face, or pushed up along the shell."""
    pane = [(-.26, 1.8260), (-.110, 1.8200), (-.0930, 1.8060), (-.0900, 1.770), (-.1080, 1.728), (-.150, 1.6945), (-.170, 1.6870), (-.26, 1.6870)] if not up else [(-.0830, 1.8450), (-.128, 1.8640), (-.30, 1.8830), (-.30, 1.97), (-.122, 1.97), (-.0930, 1.890)]
    arm = [(-.1010, 1.806), (-.0830, 1.838)] if not up else [(-.0935, 1.868), (-.0800, 1.838)]
    def lay(p): return bowl(p) + .0 - .0105 if up else np.maximum(sup(np.stack([p[:, 0], (p[:, 1] - 1.752) * .30, p[:, 2] + .075], 1), V(.0955, .10, .1195), 2.9), -9)

    def f(p):
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = lay(p); e = outline(y, z, pane); d = meet(skin(g, .0034), e, .0008); d = join(d, meet(skin(g - .0004, .0070), np.abs(e + .0026) - .0026, .0010), .0006)
        s = stroke(z, y, arm); d = join(d, meet(skin(bowl(p) - .0125, .0050), s - .0062, .001) + 9 * (x < .06), .0008); pivot = np.hypot(z - arm[1][0], y - arm[1][1]); return join(d, meet(skin(bowl(p) - .0135, .0090), pivot - .0098, .0014) + 9 * (x < .06), .0005) + .0014 * groove(pivot - .0050, .0012) * (x > .06)

    def paint(p, n, g):
        k = coat((.070, .070, .068), rough=.74, wear=(.16, .155, .14), dust=.34)(p, n, g); a = step(-outline(p[:, 1], p[:, 2], pane) - .0052) * (np.abs(lay(p)) < .0026)
        u = np.clip((noise(p @ np.linalg.qr(np.random.default_rng(4).normal(size=(3, 3)))[0] * V(.12, 1, 1), .0032) - 1.35) * 2, 0, 1); low = np.clip(-outline(p[:, 1], p[:, 2], pane) / .03, 0, 1); film = np.clip(.40 - .40 * low + .35 * fbm(p, .035), 0, 1)
        k["rgb"] = k["rgb"] * (1 - a[:, None]) + (V(.030, .032, .034) + V(.11, .10, .085) * (.75 * u + .30 * film)[:, None]) * a[:, None]; k["rough"] = k["rough"] * (1 - a) + np.clip(.14 + .24 * film + .2 * u, 0, .36) * a; k["dust"] = k["dust"] * (1 - a) + (.08 + .20 * film) * a; k["dye"] = np.where(a > .5, GLASS, k["dye"]); return k
    return Piece(f, (-.135, 1.670, -.225), (.135, 1.945, -.055), paint, {"Head": 1}, 900, .0021, field=lambda p: np.full(len(p), 9.), layer=3, covers=None if up else lambda p: outline(p[:, 1], p[:, 2], pane) < .02)


def spine(gap=0., back=body):
    """Battery and sensors along his spine: three segments with chamfered edges, a handle, latches, and a short thick aerial over his right shoulder."""
    top, low, w, h = 1.565, 1.180, .074, .034; c = V(0, (top + low) / 2, on(0, 1.40, (0, 1), 0., back)[0][2] + h + gap); H = (top - low) / 2

    def f(p):
        q = p - c; x, y, z = np.abs(q[:, 0]), q[:, 1], q[:, 2]; box_ = lambda a, b, ww, hh, ch: meet(meet(meet(np.maximum(x - ww, np.abs(z) - hh), np.abs(y - (a + b) / 2) - (b - a) / 2, .0006), (x + np.abs(z) - ww - hh + ch) * .7071, .0008), (np.maximum(x - ww, z - hh) + np.abs(y - (a + b) / 2) - (b - a) / 2 + ch) * .7071, .0008)  # noqa: E731
        d = box_(-H + .072, H, w, h, .015); d = join(d, box_(-H, -H + .068, w - .003, h - .003, .017), .0005); d = join(d, box_(H - .062, H, w + .003, h + .003, .020), .0005); d = join(d, box_(-H + .085, H - .075, w - .030, h + .0045, .006), .0005)
        for s in (1, -1): d = join(d, box(np.stack([x - w - .002, y + .055, z + .004], 1), (.0055, .021, .012), .0025), .0005)
        d = d + .0035 * np.clip(bands(y - .092, .0115, .0032) * within(y, .058, .128) * step(.0095 - np.abs(x - w + .021)), 0, 1) * (z > .01) + .0035 * np.clip(bands(x, .0095, .0030) * within(y, -H + .020, -H + .046) * (x < .028), 0, 1) * (z > .01)
        d = join(d, meet(x - w + .012, meet(np.abs(y) - H + .02, np.abs(z + .004) - h + .010)), 0); h0, h1, h2, h3 = [(a, H + b, .002) for a, b in ((-.034, -.004), (-.030, .017), (.016, .017), (.020, -.004))]; d = np.minimum.reduce([d, cap(q, h0, h1, .0036), cap(q, h1, h2, .0042), cap(q, h2, h3, .0036)])
        d = join(d, cyl(np.stack([q[:, 0] - .046, z + .002, y - H - .010], 1), .0125, .014, .002), .001); d = join(d, cap(q, (.046, H + .015, -.002), (.046, H + .125, -.002), .0082), .001) - .0012 * bands(y - H, .006, .0022) * within(y, H + .004, H + .022) * (q[:, 0] > .02)
        d = join(d, cap(q, (-.048, H - .004, -.004), (-.050, H + .030, -.016), .0042), .001); d = join(d, cap(q, (-.050, H + .030, -.016), (-.030, H + .070, -.060), .0042), .001)
        for a, b in ((w - .013, H - .022), (w - .015, -H + .056), (w - .022, -H + .014)): d = d + .0012 * groove(np.hypot(x - a, y - b) - .0042, .0012) * (z > 0)
        return d

    def dark(p, n): q = p - c; return np.maximum(step(q[:, 1] - H - .003), step(np.abs(q[:, 0]) - w - .0022) * step(.022 - np.abs(q[:, 1] + .055)))
    return Piece(f, c - V(w + .02, H + .012, h + .055), c + V(w + .02, H + .150, h + .018), composite(dark=dark), {"Chest": 1}, 1500, .0024, hide=lambda m, n: (n[:, 2] < -.9) & (np.abs(m[:, 2] - c[2] + h) < .004))


# ---- on the body: found on his clothes, not guessed --------------------------------------------------------------------
def on(x, y, way, off=0., f=body):
    """The point on his clothes met from outside along `way` (a level direction) at this height, and the way out there."""
    d = norm(V(way[0], 0, way[1])); t = np.linspace(.40, 0, 1201); p = V(x, y, 0) + d * t[:, None]; i = np.argmax(f(p) < off); q = p[i]; n = grad(f, q[None], .012)[0]; n[1] = 0; return q, norm(n)


def pouch(at, out, half, flap=True, r=.008, tilt=0.):
    """A soft box standing on that place, its flap down over the front."""
    A = axes(out); h = V(*half); c = at + out * (h[2] - .004)
    if tilt: k = np.array([[np.cos(tilt), np.sin(tilt), 0], [-np.sin(tilt), np.cos(tilt), 0], [0, 0, 1]]); A = k @ A

    def f(p):
        q = loc(p, c, A); full = 1 - np.clip(np.abs(q[:, 0]) / h[0], 0, 1) ** 2; d = box(q, h, r) - .0018 * fbm(p, .03) - .0032 * full * np.clip(-q[:, 1] / h[1] + .3, 0, 1) * (q[:, 2] > 0)            # heavy at the bottom
        rib = np.abs(np.abs(q[:, 0]) - h[0] + .004); d = d + .0011 * groove(rib, .0018) * (q[:, 2] > 0) - .0008 * groove(rib - .003, .0015) * (q[:, 2] > 0)                                        # bound along its edges
        if flap: d = join(d, meet(box(q - V(0, h[1] * .55, .0025), (h[0] + .0024, h[1] * .52, h[2] + .0028), r), -(q[:, 2] + h[2] * .3)), .001); d = join(d, box(q - V(0, h[1] * .06, h[2] + .002), (.0095, h[1] * .28, .0028), .002), .001)
        return d
    return f, c, np.linalg.norm(h) + .012


def several(fs):
    def f(p):
        d = np.full(len(p), .05)
        for g, c, r in fs: m = np.linalg.norm(p - c, axis=1) < r * 1.35; d[m] = np.minimum(d[m], g(p[m]))
        return d
    return f


def strap(p, a, wide, thick=.005, off=.004, f=body): return meet(skin(f(p) - off, thick), a - wide, .0012)


_worn = {}


def as_cloth(army):
    """Straps move as the cloth under them does; a pouch as the cloth at its middle, near enough."""
    def bones(p):
        from scipy.spatial import cKDTree
        if army not in _worn: s = np.load(f"{R.CACHE}/sewn_{dict(enemy='jacket', off='tee')[army]}.npz"); k = np.abs(s["v"][:, 0]) < .26; _worn[army] = cKDTree(s["v"][k][::3]), s["w"][k][::3]
        tree, w = _worn[army]; k = tree.query(p, k=60)[1]; o = w[k].mean(1); arm = [B[n + s] for n in ("UpperArm", "LowerArm", "Hand", "Fingers") for s in "LR"]; o[:, B["Chest"]] += o[:, arm].sum(1); o[:, arm] = 0; return o / o.sum(1, keepdims=True)
    return bones


CLOTH = dict(enemy=(jacketf, 0.), off=(teef, 0.))              # what an army's webbing lies on, and how far that is from what is measured


def rig_(army="enemy"):
    """Chest webbing: four magazine pouches on a broad belt, straps over both shoulders crossing on his back."""
    F, HANGS = CLOTH[army]
    M = [pouch(*on(x, 1.235, w, HANGS, F), (.0365, .070, .0195)) for x, w in ((-.040, (0, -1)), (.040, (0, -1)), (-.112, (-.45, -1)), (.112, (.45, -1)))]; M += [pouch(*on(0, 1.225, (s, -.10), HANGS, F), (.040, .052, .026)) for s in (1, -1)]; bags = several(M)

    def f(p):
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; d = strap(p, np.abs(y - 1.225), .050 - .025 * step(z - .02, .04), .006, HANGS + .003, F); up = (y > 1.20); front = x - .144 + .19 * (1.45 - np.minimum(y, 1.45))
        slack = .0022 * noise(p * V(0, 1, 0) + .3 * np.sign(p[:, 0:1]), .055); d = d - stitched(.050 - .025 * step(z - .02, .04) - np.abs(y - 1.225), x) * (np.abs(y - 1.225) < .052)
        d = join(d, np.where(up & (z < .02), strap(p, np.abs(front), .021, .008, HANGS + .004 + slack, F) - stitched(.021 - np.abs(front), y), .05), .0006); cross = x - .012 - .405 * np.maximum(y - 1.275, 0); d = join(d, np.where(up & (z >= -.01), strap(p, np.abs(cross), .021, .008, HANGS + .004 + slack, F) - stitched(.021 - np.abs(cross), y), .05), .0006); d = meet(d, y - 1.655)
        return join(d, bags(p), .002)

    def lines(p, n):
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; up = y > 1.29; e = np.where(z < .02, .021 - np.abs(x - .144 + .19 * (1.45 - np.minimum(y, 1.45))), .021 - np.abs(x - .012 - .405 * np.maximum(y - 1.275, 0))); return np.where(up & (e > -.004), e, 9.), y
    return Piece(f, (-.29, 1.14, -.27), (.29, 1.67, .22), webbing(lines=lines, across=lambda p, n: groove(np.abs(p[:, 0]) - .076, .004) * (p[:, 2] < -.05) * (p[:, 1] < 1.30)), as_cloth(army), 2500, .0040, field=F)


def belt(army="enemy"):
    """A web belt with a bottle, two pouches and a rolled jacket behind."""
    F, HANGS = CLOTH[army]; y0 = 1.035; M = [pouch(*on(0, y0 - .045, (s * 1., k), HANGS - .004, F), h, r=rr) for s, k, h, rr in ((1, .30, (.048, .078, .038), .030), (-1, .15, (.046, .062, .030), .012), (-1, -.62, (.030, .050, .018), .008), (1, -.62, (.030, .050, .018), .008))]; bags = several(M); q0, n0 = on(0, y0 - .040, (0, 1), HANGS, F)

    def f(p):
        d = strap(p, np.abs(p[:, 1] - y0 - .03 * p[:, 2]), .026, .006, HANGS + .009, F); d = join(d, bags(p), .002); d = join(d, box(p - q0 - V(0, 0, .036), (.105, .050, .038), .030) - .003 * fbm(p, .05), .003); return join(d, box(p - on(0, y0, (0, -1), HANGS, F)[0] - V(0, -.004, -.008), (.024, .020, .006), .003), .001)
    return Piece(f, (-.29, .88, -.26), (.29, 1.09, .25), webbing(shade=.95, dust=.4, lines=lambda p, n: (np.where(np.abs(p[:, 1] - y0 - .03 * p[:, 2]) < .030, .026 - np.abs(p[:, 1] - y0 - .03 * p[:, 2]), 9.), np.arctan2(p[:, 0], p[:, 2]) * .16)), as_cloth(army), 1700, .0042, field=F)


def ruck(y=1.345, half=(.135, .190, .070), back=body, gap=0.):
    """A small pack: a lid, one pocket, straps pulled tight round it."""
    h = V(*half); c = V(0, y, on(0, y, (0, 1), 0., back)[0][2] + h[2] - .004 + gap)

    def f(p):
        q = p - c; x, yy, z = q.T; bulge = .012 * (1 - (x / h[0]) ** 2) * (1 - (yy / h[1]) ** 2) * (z > 0); d = box(q, h, .034) - bulge - .0045 * fbm(p, .07); d = join(d, box(q - V(0, h[1] * .72, .006), (h[0] * 1.0, h[1] * .30, h[2] * 1.02), .028) - .003 * fbm(p, .05), .003)
        d = join(d, box(q - V(0, -h[1] * .38, h[2]), (h[0] * .70, h[1] * .46, .026), .018) - .003 * fbm(p, .04), .006); d = join(d, box(q - V(0, h[1] * 1.0, -.035), (.022, .014, .006), .004), .003)
        for s in (1, -1): d = join(d, skin(box(q, h + .002, .034) - bulge - .001, .006) + 0 * z + np.maximum(np.abs(x - s * h[0] * .55) - .0105, 0), .001); d = join(d, box(q - V(s * (h[0] + .010), -h[1] * .45, 0), (.022, h[1] * .42, h[2] * .62), .016), .005)
        return d
    return Piece(f, c - h - V(.05, .03, .035), c + h + V(.05, .05, .06), webbing(shade=.97, dust=.45, lines=lambda p, n: (np.where(np.abs(np.abs(p[:, 0]) - h[0] * .55) < .0135, .0105 - np.abs(np.abs(p[:, 0]) - h[0] * .55), 9.), p[:, 1] + p[:, 2]), across=lambda p, n: np.maximum(groove(np.abs(p[:, 0] - c[0]) - h[0] * .69, .003), groove(p[:, 1] - c[1] - h[1] * .44, .003)) * (p[:, 2] > c[2])), {"Chest": 1}, 1300, .0050)


def tails(army):
    """Loose ends of tape: what is left over behind a buckle hangs down, and no two alike."""
    F, HANGS = (body, .004) if army == "squad" else CLOTH[army]; r = np.random.default_rng(5 if army == "squad" else 6); S = []
    for x, y, way, long, wide in {"squad": [(.165, 1.265, (.7, -1), .105, .0125), (-.150, 1.225, (-.6, -1), .070, .0125), (.075, 1.055, (.3, -1), .115, .0150), (-.215, .985, (-1, -.2), .080, .0125), (.10, 1.30, (.4, 1), .095, .0125)],
                                  "enemy": [(.132, 1.285, (.45, -1), .110, .0125), (-.128, 1.290, (-.45, -1), .075, .0125), (.060, 1.030, (.2, -1), .100, .0150), (-.045, 1.170, (-.2, 1), .085, .0125)]}[army]:
        q, n = on(x, y, way, HANGS + .003, F); s = norm(np.cross([0, 1, 0], n)); at = q + n * .004; lean = r.normal(0, .16); bend = r.uniform(.02, .16)
        for k in range(4):
            down = norm(V(0, -1, 0) + s * lean + n * (bend * (1.6 - k))); to = at + down * long / 4; z = norm(np.cross(np.cross(down, n), down)); S.append(((at + to) / 2, np.stack([np.cross(down, z), down, z]), (wide, long / 8 + .001, .0014))); at = to

    def f(p):
        d = np.full(len(p), .05)
        for c, A, h in S: m = np.linalg.norm(p - c, axis=1) < .045; q = loc(p[m], c, A); d[m] = np.minimum(d[m], box(q, h, .0009) - .0004 * groove(np.abs(q[:, 0]) - h[0] + .003, .001))
        return d

    def bones(p): w = np.zeros((len(p), 23), np.float32); w[:, B["Chest"]] = p[:, 1] > 1.10; w[:, B["Pelvis"]] = p[:, 1] <= 1.10; return w
    return Piece(f, (-.32, .84, -.30), (.32, 1.36, .30), webbing(shade=1.08, dust=.35), bones, 420, .0016, field=lambda p: np.full(len(p), 9.))


# ---- the squad's plates: fitted to his shirt and trousers, each on the bone it is strapped to -----------------------------
S_ = {s: {n: R.REST[B[n + "LR"[s > 0]]] for n in ("UpperArm", "LowerArm", "Thigh", "Shin", "Foot", "Clavicle")} for s in (-1, 1)}
KNEES = -.058
KNEE = {-1: 53, 1: 54}                                                          # joints.JOIN: the bones half way round the knees


def flat(p, pts):
    """How far outside an outline in the front view that is the same on both sides: points (x, y), x from 0 outwards."""
    return outline(p[:, 1], np.abs(p[:, 0]), pts + [(-x, y) for x, y in pts[::-1]])


def along(p, a, b, fwd=(0, 0, -1), out=None):
    """A place against a limb: how far down it (m), how far round it from its front to its outer side (radians), how far from its axis."""
    t = norm(b - a); f = norm(V(*fwd) - t * (V(*fwd) @ t)); o = np.cross(t, f); o = o if o[0] * np.sign(a[0]) > 0 else -o; q = p - a; return q @ t, np.arctan2(q @ o, q @ f), np.hypot(q @ o, q @ f)


def limb(p, a, b, pts, mid, off, thick, f, r=.075, chamfer=.0035, **k):
    """A plate over a limb: an outline of points (metres round it, metres down it) about the direction `mid`, `off` from the cloth."""
    d, w, _ = along(p, a, b, **k); u = np.angle(np.exp(1j * (w - mid))) * r; e = outline(d, u, pts); g = f(p) - off; return meet(meet(skin(g, thick), e, .001), (g - thick / 2 + e + chamfer) * .7071, .001), e


def one(*names):
    """The nearest of these bones carries it whole: a plate does not bend. names: (bone or number, test of p)."""
    def w(p):
        out = np.zeros((len(p), 55), np.float32); left = np.ones(len(p), bool)
        for bones, test in names:
            m = left & test(p)
            for b, x in bones.items(): out[m, b if isinstance(b, int) else B[b]] = x
            left &= ~m
        return out
    return w


def undervest():
    """What the shells are buttoned to: a quilted vest, three straps round it with buckles, and one over each shoulder."""
    F = shirtf; rows = (1.312, 1.258, 1.203)

    def f(p):
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = F(p); neck = np.maximum(np.hypot(p[:, 0] / 1.05, z + .020) - .086, 1.43 - y); cut_ = flat(p, [(0, 1.640), (.128, 1.640), (.140, 1.545), (.136, 1.460), (.152, 1.395), (.182, 1.350), (.240, 1.335), (.240, 1.163), (0, 1.163)])
        d = skin(g - .0045 + .0016 * np.clip(bands(y, .0272, .004), 0, 1) * (y < 1.335), .011); d = meet(d, cut_, .003); d = cut(d, neck, .004); d = np.where(x < .082, np.maximum(d, y - 1.590), d)
        for r in rows: d = join(d, meet(skin(g - .0125, .0045), np.abs(y - r) - .0125, .0008), .0006)
        lead = x - .110 + .10 * np.clip(1.50 - y, 0, .1); d = join(d, np.where(y > 1.42, meet(skin(g - .0140, .0060), np.abs(lead) - .0205, .0008), 9), .0006)
        for r in rows: q = np.stack([x - .135, y - r, np.zeros(len(p))], 1); d = join(d, meet(skin(g - .0190, .0085), box(q, (.0165, .0150, .01), .004), .001) + 9 * (z > 0), .0006)
        return join(d, meet(skin(g - .0200, .0080), np.maximum(np.abs(x - .110) - .0190, np.abs(y - 1.560) - .013), .001) + 9 * (z > .02), .0006)

    def lines(p, n):
        x, y = np.abs(p[:, 0]), p[:, 1]; r = np.min([np.abs(y - a) for a in rows], 0); s = np.abs(x - .110 + .10 * np.clip(1.50 - y, 0, .1)); return np.where(r < .016, .0125 - r, np.where((y > 1.42) & (s < .024), .0205 - s, 9.)), np.where(r < .016, p[:, 0] + p[:, 2], y + p[:, 2])

    def bones(p):
        y = p[:, 1]; w = np.zeros((len(p), 23), np.float32); c = np.clip((y - 1.17) / .10, 0, 1); w[:, B["Chest"]] = c; w[:, B["Spine"]] = 1 - c; return w
    base = webbing(shade=.98, dust=.35, lines=lines)

    def paint(p, n, g):
        c = base(p, n, g); x, y = np.abs(p[:, 0]), p[:, 1]; b = ((np.min([np.abs(y - a) for a in rows], 0) < .0152) | (np.abs(y - 1.560) < .0135)) * ((np.abs(x - .135) < .0172) | (y > 1.4) & (np.abs(x - .110) < .0195)) * (F(p) > .0185); k = composite(rgb=(.17, .165, .145))(p, n, g)
        for q in c: m = b[:, None] if c[q].ndim > 1 else b; c[q] = np.where(m, k[q], c[q])
        return c
    return Piece(f, (-.21, 1.15, -.24), (.21, 1.64, .22), paint, bones, 2000, .0034, field=F)


def wider(pts, k=1.16): return [(x * k, y) for x, y in pts]


def shells():
    """Breast plate, back plate and three narrow ones over the belly. The breast plate is flat before him and creased back at the sides, not moulded to a chest; two rows of webbing are sewn on it."""
    rows = (1.394, 1.364)
    def slab(p): x = np.abs(p[:, 0]); return (-p[:, 2] - .1590 + .42 * np.clip(x - .074, 0, 1) + .40 * np.clip(p[:, 1] - 1.462, 0, 1) + .10 * np.clip(1.40 - p[:, 1], 0, 1)) * .90
    def tape(p): return np.maximum(np.min([np.abs(p[:, 1] - a) for a in rows], 0) - .0120, np.abs(p[:, 0]) - .104)                                                    # inside a row where below 0
    F = shirtf; breast = wider([(0, 1.512), (.046, 1.512), (.070, 1.540), (.104, 1.534), (.116, 1.475), (.140, 1.420), (.142, 1.374), (.114, 1.334), (.056, 1.327), (.046, 1.338), (0, 1.338)]); back = wider([(0, 1.522), (.060, 1.525), (.106, 1.512), (.122, 1.440), (.146, 1.370), (.136, 1.262), (.096, 1.215), (0, 1.215)])

    def f(p):
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = F(p); front = z < 0; plate = lambda e, off, t: meet(meet(skin(g - off, t), e, .0012), (g - off - t / 2 + e + .005) * .7071, .001)  # noqa: E731
        e = np.where(front, flat(p, breast), flat(p, back)); gb = np.where(front, join(g, slab(p), .006), g); bulge = .004 * ~front; d = meet(meet(skin(gb - .0195 - bulge, .0095), e, .0012), (gb - .02425 - bulge + e + .006) * .7071, .001)
        inner = np.where(front, flat(p, wider([(0, 1.494), (.040, 1.494), (.066, 1.520), (.092, 1.515), (.101, 1.468), (.122, 1.418), (.123, 1.386), (.105, 1.354), (.062, 1.347), (.050, 1.357), (0, 1.357)])), flat(p, wider([(0, 1.502), (.056, 1.505), (.094, 1.495), (.106, 1.432), (.126, 1.368), (.119, 1.274), (.088, 1.235), (0, 1.235)])))
        d = d - .0026 * step(-inner, .003) * step(gb - .015, .002) + np.where(front, 0, .0020 * groove(np.abs(x - .040) , .0018) * (e < -.004)) + np.where(front, .0022 * groove(y - 1.4180, .0018) * (e < -.002) + .0018 * groove(x - .074, .0014) * (y > 1.418) * (e < -.002), 0)
        w = tape(p); d = d - np.where(front & (e < -.004), .0022 * step(-w, .0012) + .0010 * np.clip(bands(x, .038, .0024), 0, 1) * (w < -.001), 0)
        for a, b in ((1.322, 1.279), (1.272, 1.229), (1.222, 1.176)): d = join(d, np.where(front, plate(flat(p, [(0, a), (.100, a), (.114, a - .012), (.114, b + .010), (.102, b), (0, b)]), .0205, .0075), .05), .0004)
        for a, b in ((.128, 1.520), (.157, 1.394), (.122, 1.349)): d = d + np.where(front, .0014 * groove(np.hypot(x - a + .012, y - b) - .0042, .0013), 0)
        return d
    def bolts(p, n): x, y = np.abs(p[:, 0]), p[:, 1]; return np.max([step(.0040 - np.hypot(x - a + .012, y - b)) for a, b in ((.128, 1.520), (.157, 1.394), (.122, 1.349))], 0) * (p[:, 2] < 0)
    plain_, sewn = composite(bolts=bolts), webbing(shade=.92, dust=.30, lines=lambda p, n: (.0120 - np.min([np.abs(p[:, 1] - a) for a in rows], 0), p[:, 0]), across=lambda p, n: .6 * np.clip(bands(p[:, 0], .038, .0030), 0, 1))

    def paint(p, n, g):
        c = plain_(p, n, g); w = sewn(p, n, g); b = (tape(p) < .0006) & (p[:, 2] < 0) & (n[:, 2] < -.3)
        for q in c: c[q] = np.where(b[:, None] if c[q].ndim > 1 else b, w[q], c[q])
        return c
    return Piece(f, (-.20, 1.16, -.28), (.20, 1.56, .24), paint, one(({"Chest": 1}, lambda p: (p[:, 1] > 1.325) | (p[:, 2] > 0)), ({"Chest": .7, "Spine": .3}, lambda p: p[:, 1] > 1.275), ({"Chest": .35, "Spine": .65}, lambda p: p[:, 1] > 1.225), ({"Spine": 1}, lambda p: p[:, 1] > 0)), 1900, .0030, field=F,
                 hide=lambda m, n: ((n * grad(F, m, .006)).sum(1) < -.5))


def padding(F):
    """Under every plate a pad of dark foam down to the cloth: a gap would look into it, for its inner side is left out."""
    return lambda p, n: step(.0080 - F(p), .0008)


def arms_():
    """Shoulder caps, and a plate on the outside of each upper arm under them."""
    F = shirtf; cap_ = [(-.058, -.024), (.058, -.024), (.082, -.004), (.086, .046), (.062, .080), (-.062, .080), (-.086, .046), (-.082, -.004)]; low = [(-.052, .070), (.052, .070), (.056, .166), (.040, .184), (-.040, .184), (-.056, .166)]

    def of(p):
        s = np.where(p[:, 0] > 0, 1, -1); q = np.abs(p[:, 0:1]) * [1, 0, 0] + p * [0, 1, 1]; a, b = S_[1]["UpperArm"], S_[1]["LowerArm"]; return q, a, b

    def f(p):
        q, a, b = of(p); G = lambda x: F(np.where(p[:, :1] > 0, 1, -1) * x * [1, 0, 0] + x * [0, 1, 1]); d, w, r = along(q, a, b, fwd=(0, 0, -1)); dome = .007 * np.exp(-((d - .02) / .055) ** 2)  # noqa: E731
        c, e = limb(q, a, b, cap_, np.pi / 2, 0, .0165, lambda x: G(x) - .0085 - dome); i = outline(d, np.angle(np.exp(1j * (w - np.pi / 2))) * .075, [(x * .78, .028 + (y - .028) * .78) for x, y in cap_]); c = c - .0024 * step(-i, .003) * (G(q) - dome > .0125)
        g, e2 = limb(q, a, b, low, np.pi / 2, .0072, .0141, G, r=.060); i2 = outline(d, np.angle(np.exp(1j * (w - np.pi / 2))) * .060, [(x * .74, .124 + (y - .124) * .78) for x, y in low]); g = g - .0018 * step(-i2, .002) * (G(q) > .010); return join(c, g, .0004)

    def bones(p):
        q, a, b = of(p); d, _, _ = along(q, a, b); up = shell_of(p); w = np.zeros((len(p), 55), np.float32); s = p[:, 0] > 0
        for k, n in ((s, "R"), (~s, "L")): w[k, B["UpperArm" + n]] = np.where(up[k], .62, 1); w[k, B["Clavicle" + n]] = np.where(up[k], .38, 0)
        return w

    def shell_of(p): q, a, b = of(p); d, w, r = along(q, a, b); return (d < .066) | (F(p) > .0140) & (d < .082)
    return Piece(f, (-.44, 1.26, -.18), (.44, 1.66, .18), composite(dark=padding(F)), bones, 1700, .0030, field=F, hide=lambda m, n: (n * grad(F, m, .006)).sum(1) < -.5)


def legs():
    """Thigh, knee and shin in one line, and a hard cuff round the top of each boot."""
    F = shirtf; thigh = [(-.074, .108), (.066, .108), (.076, .120), (.080, .270), (.070, .304), (.052, .316), (-.060, .316), (-.074, .300)]; shin = [(-.036, .092), (.036, .092), (.056, .112), (.050, .200), (.040, .318), (.028, .332), (-.028, .332), (-.040, .318), (-.050, .200), (-.056, .112)]
    mir = lambda p: np.abs(p[:, 0:1]) * [1, 0, 0] + p * [0, 1, 1]; back = lambda x, p: np.where(p[:, :1] > 0, 1, -1) * x * [1, 0, 0] + x * [0, 1, 1]; T, K, A = [S_[1][n] for n in ("Thigh", "Shin", "Foot")]  # noqa: E731

    def f(p):
        q = mir(p); G = lambda x: F(back(x, p))  # noqa: E731
        t, _ = limb(q, T, K, thigh, 1.25, .0098, .0188, G, r=.085, chamfer=.005); d, w, r = along(q, T, K); i = outline(d, np.angle(np.exp(1j * (w - 1.25))) * .085, [(x * .78, .212 + (y - .212) * .84) for x, y in thigh]); t = t - .0024 * step(-i, .003) * (G(q) > .012)
        c = K + V(.002, -.006, KNEES); u = q - c; e = ell(u * [1, .92, 1], (.071, .086, .066)); k = meet(meet(np.maximum(e, -(e + .0085)), u[:, 2] + .012, .002), -G(q) + .003, .001); k = k - .0022 * step(.030 - np.hypot(u[:, 0], u[:, 1] * .8 - .004), .003) * (e > -.004) + .0014 * groove(u[:, 1] + .044 + .3 * np.abs(u[:, 0]), .0014)
        s, _ = limb(q, K, A, shin, .10, .0098, .0188, G, r=.062, chamfer=.005); d, w, r = along(q, K, A); v = np.angle(np.exp(1j * (w - .10))) * .062; i = outline(d, v, [(x * .72, .212 + (y - .212) * .84) for x, y in shin]); s = s - .0024 * step(-i, .003) * (G(q) > .012); s = s + .0045 * np.clip(np.abs(v) / .055, 0, 1) - .004; s = meet(s, .0090 - e, .001)                              # clear of the cap, which goes its own way when he kneels
        b = meet(skin(G(q) - .0085, .0075), np.abs(d - .376 - .008 * np.cos(w)) - .025 - .006 * np.cos(w), .001); b = b + .0012 * bands(d - .376, .012, .002); return np.minimum.reduce([t, k, s, b])

    def bones(p):
        q = mir(p); w = np.zeros((len(p), 55), np.float32); d, _, _ = along(q, T, K); e, _, _ = along(q, K, A); u = q - (K + V(.002, -.006, KNEES)); kn = ell(u * [1, .92, 1], (.071, .086, .066)); knee = (kn > -.013) & (kn < .0045) & (u[:, 2] < .020) & (np.abs(u[:, 1]) < .090)
        for s, (a, b, c, m) in ((1, ("ThighR", "ShinR", 54, p[:, 0] > 0)), (-1, ("ThighL", "ShinL", 53, p[:, 0] <= 0))): w[m & (d < .335), B[a]] = 1; o = m & (d >= .335); w[o & knee, c] = 1; w[o & ~knee, B[b]] = 1
        return w
    return Piece(f, (-.36, .12, -.24), (.36, .96, .18), composite(dark=padding(F)), bones, 3300, .0032, field=F, hide=lambda m, n: (n * grad(F, m, .006)).sum(1) < -.6)


def holds():
    """The straps of thigh, knee, shin and upper arm, with their buckles."""
    F = shirtf; mir = lambda p: np.abs(p[:, 0:1]) * [1, 0, 0] + p * [0, 1, 1]; T, K, A = [S_[1][n] for n in ("Thigh", "Shin", "Foot")]; U, L = S_[1]["UpperArm"], S_[1]["LowerArm"]; rows = ((T, K, .205, .0140, 0), (T, K, .285, .0140, 0), (K, A, .040, .0115, 1), (K, A, .148, .0115, 1), (K, A, .292, .0115, 1), (U, L, .142, .0110, 2))  # noqa: E731

    def near(p):
        q = mir(p); e = np.full(len(p), 9.); s = np.zeros(len(p)); w0 = np.zeros(len(p))
        for a, b, at, wide, _ in rows: d, w, r = along(q, a, b); d = d + .010 * np.cos(w - .6); m = np.abs(d - at) - wide; on_ = (r < .15) & (m < e); e = np.where(on_, m, e); s = np.where(on_, w * r, s); w0 = np.where(on_, w, w0)
        return e, s, w0

    def f(p):
        e, s, w = near(p); e = np.maximum(e, (.030 - np.abs(p[:, 0])) * (p[:, 1] > .60) - .5 * (p[:, 1] <= .60)); g = F(p) - .0045 * np.clip((p[:, 1] - .60) / .05, 0, 1) * (p[:, 1] < 1.1); d = meet(skin(g - .0070, .0060), e, .0008) - stitched(-e, s) * .6; return join(d, meet(skin(g - .0125, .0080), np.maximum(e - .0025, np.abs(np.abs(w + .95) * .075 - 0) - .017), .001), .0006)

    def paint(p, n, g):
        c = webbing(shade=.80, dust=.35, lines=lambda p, n: (-near(p)[0], near(p)[1]))(p, n, g); e, s, w = near(p); b = (np.abs(w + .95) * .075 < .0172) & (F(p) > .0112); k = composite(rgb=(.17, .165, .145))(p, n, g)
        for q in c: m = b[:, None] if c[q].ndim > 1 else b; c[q] = np.where(m, k[q], c[q])
        return c

    def bones(p):
        q = mir(p); w = np.zeros((len(p), 55), np.float32); arm = q[:, 1] > 1.15; d, _, _ = along(q, T, K)
        for m, s in ((p[:, 0] > 0, "R"), (p[:, 0] <= 0, "L")): w[m & arm, B["UpperArm" + s]] = 1; w[m & ~arm & (d < .36), B["Thigh" + s]] = 1; w[m & ~arm & (d >= .36), B["Shin" + s]] = 1
        return w
    return Piece(f, (-.42, .24, -.20), (.42, 1.50, .20), paint, bones, 1500, .0036, field=F)


def collar():
    """The stand-up collar of his shirt, closed with a zip, its lining turned over at the top."""
    def f(p):
        y = p[:, 1]; k = np.clip((y - 1.50) / .10, 0, 1); r = np.interp(k, [0, .35, 1], [.106, .080, .0745]); c = np.stack([p[:, 0] / 1.02, (p[:, 2] + .004 + .030 * k) / 1.10], 1); e = np.linalg.norm(c, axis=1) - r + .0016 * fbm(p, .030) * (1 - .5 * k)
        d = meet(skin(e, .0085 + .003 * step(y - 1.583, .003)), np.abs(y - 1.5475 + .10 * (p[:, 2] + .03)) - .0520, .0025); return d + .0035 * groove(p[:, 0], .0042) * (p[:, 2] < 0) + .0010 * groove(y - 1.560, .0014)

    def bones(p): w = np.zeros((len(p), 23), np.float32); k = np.clip((p[:, 1] - 1.53) / .07, 0, 1) * .8; w[:, B["Chest"]] = 1 - k; w[:, B["Neck"]] = k; return w
    return Piece(f, (-.13, 1.47, -.16), (.13, 1.63, .13), stuff(1., shade=.94, dust=.14, seams=lambda p, n: groove(np.abs(p[:, 0]) - .006, .0016) * (p[:, 2] < 0)), bones, 520, .0032, field=lambda p: np.full(len(p), 9.))


def web_belt():
    """A web belt with a buckle, three flat pouches and a small one behind."""
    F = shirtf; y0 = 1.030; M = [pouch(*on(x, y0 - .012, w, .004, F), h, r=.007) for x, w, h in ((-.105, (-.55, -1), (.046, .046, .0190)), (.108, (.55, -1), (.031, .044, .0180)), (0, (1, .35), (.034, .046, .0180)), (0, (-1, .55), (.036, .048, .0190)))]; bags = several(M)
    def lev(p): return p[:, 1] - y0 - .03 * p[:, 2]
    def f(p): e = np.abs(lev(p)) - .0225; g = F(p); d = meet(skin(g - .0070, .0070), e, .001) - .8 * stitched(-e, np.arctan2(p[:, 0], p[:, 2]) * .16); d = join(d, bags(p), .0015); return join(d, meet(skin(g - .0135, .0100), np.maximum(np.abs(p[:, 0]) - .031, np.abs(lev(p)) - .0265), .0015) + 9 * (p[:, 2] > 0), .0006)
    base = webbing(shade=.92, dust=.4, lines=lambda p, n: (np.where(np.abs(lev(p)) < .026, .0225 - np.abs(lev(p)), 9.), np.arctan2(p[:, 0], p[:, 2]) * .16))

    def paint(p, n, g):
        c = base(p, n, g); b = (np.abs(p[:, 0]) < .0315) & (p[:, 2] < 0) & (F(p) > .0115) & (np.abs(lev(p)) < .027); k = composite(rgb=(.15, .148, .135))(p, n, g)
        for q in c: m = b[:, None] if c[q].ndim > 1 else b; c[q] = np.where(m, k[q], c[q])
        return c
    def bones(p): w = np.zeros((len(p), 23), np.float32); w[:, B["Pelvis"]] = 1; return w
    return Piece(f, (-.26, .94, -.24), (.26, 1.10, .22), paint, bones, 1300, .0036, field=F)


# ---- the guards: another army of the same age ---------------------------------------------------------------------------
def drum():
    """Their helmet: a deep shell, a little flat on top, flared over ears and nape, under a cover of their own cloth that an elastic band holds down. Screwed on: a rail and a shell over each
    ear, a mount on the brow, a battery with its cable and the wheel that tightens it behind."""
    C = V(0, 1.793, -.0705); hem = [(-.30, 1.8220), (-.150, 1.8200), (-.120, 1.8130), (-.1010, 1.7880), (-.0940, 1.7480), (-.0720, 1.7140), (-.0120, 1.6990), (.090, 1.6900), (.090, 1.97), (-.30, 1.97)]
    ear = [(-.0860, 1.7300), (-.0860, 1.7740), (-.0720, 1.7900), (-.0120, 1.7900), (.0020, 1.7760), (.0020, 1.7320), (-.0120, 1.7170), (-.0700, 1.7170)]; wire = [(.052, 1.806), (.040, 1.800), (.022, 1.797), (.006, 1.800), (-.004, 1.805)]
    sm = lambda x: np.clip(x, 0, 1) ** 2 * (3 - 2 * np.clip(x, 0, 1))  # noqa: E731

    def hull(p):
        q = p - C; x, y, z = np.abs(q[:, 0]), q[:, 1], q[:, 2]; r = ((x / .1030) ** 2.5 + (np.abs(z) / .1225) ** 2.5) ** .4; s = (r ** 2.75 + np.clip(y / .1150, 0, None) ** 2.75) ** (1 / 2.75)
        return (s - 1) * .107 - .0125 * sm((-y - .012) / .070) * sm((z + .060) / .05) - .0060 * sm((-z - .085) / .03) * sm((.060 - y) / .035)                  # out over the ears and nape, and a short brim
    def seam(p): x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; return np.where(y > 1.852, np.abs(x - .0440 + .10 * (y - 1.87)), 9.), np.where((x > .040) & (y > 1.85), np.abs(z + .030), 9.)
    def line(p): return p[:, 1] - 1.8420 + .03 * (p[:, 2] + .07)                                                               # the middle of the elastic
    def round_(p): return np.arctan2(p[:, 0] / .103, -(p[:, 2] + .0705) / .1225) * .115
    def flat_(p, off, t, e, g, soft=.0010): return meet(meet(skin(g - off, t), e, soft), (g - off - t / 2 + e + .0028) * .7071, soft)
    def brow(p): x, y = np.abs(p[:, 0]), p[:, 1]; return np.maximum(np.maximum(x - .0310, np.abs(y - 1.8420) - .0165), (x + np.abs(y - 1.8420) - .0405) * .7071) + 9 * (p[:, 2] > -.10)
    def rail(p): return np.maximum(np.abs(p[:, 1] - 1.8060 - .04 * (p[:, 2] + .04)) - .0072, np.abs(p[:, 2] + .0440) - .0420) + 9 * (np.abs(p[:, 0]) < .06)
    def box_(p): x = np.abs(p[:, 0]); y = np.abs(p[:, 1] - 1.8000); return np.maximum(np.maximum(x - .0360, y - .0210), (x + y - .0480) * .7071) + 9 * (p[:, 2] < 0)

    def f(p):
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = hull(p); e = outline(y, z, hem); a, b = seam(p); near = g > -.0100; l = line(p); u = round_(p)
        slack = np.clip(np.minimum(a, b) / .020, 0, 1) * np.clip(np.abs(l) / .014, 0, 1) * np.clip(-e / .012, 0, 1); pull = noise(np.stack([u * 1.0, y * .30, 0 * u], 1), .017) * np.exp(-np.abs(l) / .016)
        d = g - near * (slack * (.0022 * fbm(p, .050) + .0020 * (1 - 2 * np.abs(noise(p * V(1, 1.3, 1), .030)))) + .0016 * pull) + near * .0015 * (groove(a, .0020) + groove(b, .0020))
        d = d + near * .0011 * groove(e + .0125, .0016); d = meet(d, e, .0030)                                                  # its hem is turned in and sewn
        d = d - near * (.0020 * within(l, -.0095, .0095) + .0016 * within((u % .0330) - .0165, -.0042, .0042) * within(l, -.0120, .0120) - .0012 * groove(np.abs((u % .0330) - .0165) - .0044, .0010) * within(l, -.0095, .0095))
        d = join(d, meet(np.abs(e + .0014) - .0034, np.abs(g) - .0030, .001), .0006)                                          # rubber round the edge
        m = flat_(p, .0035, .0110, brow(p), g); m = m + .0045 * step(.0062 - x) * within(y, 1.829, 1.853) * (g > .005) + .0014 * groove(np.hypot(x - .0215, y - 1.8420) - .0040, .0012); d = join(d, m, .0005)
        r = flat_(p, .0045, .0110, rail(p), g) + .0030 * bands(z, .0115, .0030) * (g > .0070) * step(-np.abs(rail(p) + .0072) + .0050, .001); d = join(d, r, .0005)
        o = outline(y, z, ear) + 9 * (x < .06); h = flat_(p, .0065, .0150, o, g); h = h + .0020 * step(-o - .0110, .0015) * (g > .0090) - .0016 * step(-o - .0185, .0015) * (g > .0090)
        for bz, by in ((-.0735, 1.7780), (-.0095, 1.7780), (-.0095, 1.7290), (-.0705, 1.7290)): k = np.hypot(z - bz, y - by); h = h - .0012 * step(.0038 - k, .0010) * (x > .06) * (g > .0100) + .0012 * groove(k - .0044, .0010) * (x > .06)
        d = join(d, h, .0005); t = flat_(p, .0080, .0200, box_(p), g); t = t + .0020 * np.clip(bands(y - 1.8000, .0078, .0022), 0, 1) * (x < .0200) * (np.abs(y - 1.8000) < .0150) * (g > .0120) + .0020 * groove(x - .0262, .0014) * (g > .0120); d = join(d, t, .0006)
        w = np.where(z > 0, np.hypot(p[:, 0], y - 1.7440), 9.); w_ = meet(w - .0170, g - .0165, .002); w_ = w_ + .0016 * np.abs(np.sin(np.arctan2(p[:, 0], y - 1.7440) * 9)) * (w > .0135) - .0012 * step(.0080 - w) * (g > .012); d = join(d, np.where(g > -.004, w_, .05), .0006)
        d = join(d, np.where((x > .030) & (z > -.03), np.hypot(g - .0035, stroke(z, y, wire)) - .0036, .05), .001)
        return join(d, meet(meet(skin(g + .0125, .0170), np.maximum(y - 1.7060, 1.6620 - y), .005), -.006 - z, .004) - .0016 * np.clip(np.abs(np.sin(p[:, 0] * np.pi / .030)), 0, .6), .0008)                 # a pad on the nape

    def soft(p): x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = hull(p); return np.maximum.reduce([1. * (np.abs(outline(y, z, hem) + .0014) < .0038) * (np.abs(g) < .0038), step(-g - .0115, .003), 1. * (y < 1.7068) * (z > -.008) * (outline(y, z, hem) > .0030)])
    def screwed(p): x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = hull(p); return ((brow(p) < .0006) & (g > .0006) | (rail(p) < .0006) & (g > .0006) | (outline(y, z, ear) < .0006) & (x > .06) & (g > .0006) | (box_(p) < .0006) & (g > .0006) | (z > 0) & (np.hypot(p[:, 0], y - 1.7440) < .0178) & (g > .0030))
    def dark(p, n): x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; g = hull(p); return np.maximum.reduce([soft(p), 1. * (rail(p) < .0006) * (g > .0012), 1. * (stroke(z, y, wire) < .0044) * (g > .0014) * (x > .030) * (z > -.02) * (z < .060), 1. * (x < .0062) * (np.abs(y - 1.841) < .0120) * (g > .003) * (z < -.1)])
    def bolts(p, n): x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; return np.max([step(.0040 - np.hypot(z - a, y - b)) for a, b in ((-.0735, 1.7780), (-.0095, 1.7780), (-.0095, 1.7290), (-.0705, 1.7290))], 0) * (x > .06)
    base = composite(rgb=IRON_, bare=(.34, .35, .32), dark=dark, bolts=bolts, dust=.22)

    def paint(p, n, h):
        c = base(p, n, h); x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; a, b = seam(p); s = np.minimum(a, b); e = outline(y, z, hem); l = line(p); u = round_(p); out, deep = edge(h, p, .0040), edge(h, p, .0090); big, mid, fine = fbm(p, .060), fbm(p + 5, .018), noise(p, .0030)
        run = np.where(b < a, x + y, z + .6 * y); two = np.minimum(np.abs(s - .0036), np.abs(e + .0160)); thread = step(.00040 - two, .0003) * (np.mod(run, .0032) < .0021); stain = np.clip(fbm(p + 9, .035) - .25, 0, 1)
        v = .56 * (1 + .12 * big + .09 * mid + .04 * fine) * (1 + .42 * np.clip(out * 4, 0, 1)) * (1 - .45 * np.clip((-deep - .008) * 8, 0, 1)) * (1 - .40 * np.exp(-(s / .0016) ** 2)) * (1 - .28 * stain) * (1 - .30 * np.exp(-np.clip(np.abs(l) - .0095, 0, 1) / .0030)) * (1 + .30 * thread)
        band = np.abs(l) < .0098; weave_ = .25 * (1 + .10 * np.sin(u * 2 * np.pi / .0022)) * (1 - .30 * np.clip(1 - np.abs(np.abs(l) - .0070) / .0012, 0, 1)) * (1 + .10 * mid); loop = np.abs((u % .0330) - .0165) < .0044; v = np.where(band, np.where(loop, weave_ * 1.18, weave_), v)
        k = (screwed(p) | (soft(p) > .3) | (dark(p, n) > .3))
        cloth_ = dict(rgb=np.clip(v, 0, 1)[:, None] * np.ones(3), rough=np.full(len(p), .93), metal=np.zeros(len(p)), dye=np.where(band, .5, 1.), dust=np.clip(.26 * (.7 + .6 * mid) + .34 * np.clip(n[:, 1], 0, 1) ** 2 + .15 * big, 0, 1))
        for q in c: c[q] = np.where(k[:, None] if c[q].ndim > 1 else k, c[q], cloth_[q])
        return c
    return Piece(f, C - V(.150, .138, .165), C + V(.150, .135, .160), paint, {"Head": 1}, 3600, .0021, field=headf, covers=lambda p: (hull(p) < -.008) & (outline(p[:, 1], p[:, 2], hem) < -.012))


def _hull(p):
    """The outside of the guards' helmet under its cover, for what is screwed on it: drum()'s own."""
    q = p - V(0, 1.793, -.0705); x, y, z = np.abs(q[:, 0]), q[:, 1], q[:, 2]; r = ((x / .1030) ** 2.5 + (np.abs(z) / .1225) ** 2.5) ** .4; s = (r ** 2.75 + np.clip(y / .1150, 0, None) ** 2.75) ** (1 / 2.75); sm = lambda a: np.clip(a, 0, 1) ** 2 * (3 - 2 * np.clip(a, 0, 1))  # noqa: E731
    return (s - 1) * .107 - .0125 * sm((-y - .012) / .070) * sm((z + .060) / .05) - .0060 * sm((-z - .085) / .03) * sm((.060 - y) / .035)


def _round(p): return np.arctan2(p[:, 0] / .103, -(p[:, 2] + .0705) / .1225) * .115                                        # how far round it from the front, metres
GLASS = .04                                                                 # base.a of glass one sees into (smooth) and of a lamp (rough): soldier.gdshaderinc


def _pod(p, g):
    """At each temple: where the glass is fixed, its battery, and a lamp that says it is on."""
    y, z = p[:, 1], p[:, 2]; e = np.maximum(np.maximum(np.abs(z + .0700) - .0195, np.abs(y - 1.8080) - .0150), (np.abs(z + .0700) + np.abs(y - 1.8080) - .0275) * .7071) + 9 * (np.abs(p[:, 0]) < .05)
    d = meet(meet(skin(g - .0090, .0220), e, .0012), (g - .0200 + e + .0035) * .7071, .0010); return d + .0014 * groove(z + .0620, .0011) * (g > .016) + .0012 * step(.0036 - np.hypot(z + .0775, y - 1.8120), .0008) * (g > .016)


def _lamp(p): return (np.hypot(p[:, 2] + .0775, p[:, 1] - 1.8120) < .0032) & (np.abs(p[:, 0]) > .05)
def _inside(u, v, eyes):
    """What is behind the glass: round lenses on a dark carrier, a strip of contacts. The shader lets it lie a centimetre deep."""
    c = np.tile(V(.0085, .0110, .0135), (len(u), 1)) * (1 + .6 * (np.abs(np.mod(u, .0120) - .006) < .0007) * (np.abs(v) < .010))[:, None]; c[np.abs(v + .0095) < .0011] = (.030, .034, .036)
    for at, r in eyes:
        h = np.hypot(np.abs(u) - at, v); c[h < r * 1.28] = (.040, .044, .047); c[h < r * 1.10] = (.010, .012, .014); k = h < r; c[k] = V(.016, .034, .042) * (.35 + .9 * np.clip(1 - h[k] / r, 0, 1) + .8 * (np.hypot(np.abs(u[k]) - at + r * .3, v[k] - r * .35) < r * .22))[:, None]; c[h < r * .36] = (.003, .004, .005)
    return c


def _glazed(k, a, p, c, film=.10):
    """`a` of it is glass with that picture behind it, and the lamp."""
    n = np.clip(fbm(p, .030), -.5, 1); k["rgb"] = k["rgb"] * (1 - a[:, None]) + c * a[:, None]; k["rough"] = k["rough"] * (1 - a) + np.clip(.085 + .10 * n, .05, .3) * a; k["metal"] = k["metal"] * (1 - a); k["dust"] = k["dust"] * (1 - a) + np.clip(film + .12 * n, 0, 1) * a; k["dye"] = np.where(a > .5, GLASS, k["dye"])
    m = _lamp(p); k["rgb"][m] = (.55, .86, 1.); k["rough"][m] = .9; k["metal"][m] = 0; k["dust"][m] = 0; k["dye"][m] = GLASS; return k


def ridge():
    """Over the crown a broad plate of pale composite, over the cables from the battery to the glass: their own machines know them by it, and so does whoever looks down on them from 20 m."""
    def wide(z): return np.interp(z, [-.205, -.150, -.060, .020, .070], [.0190, .0300, .0340, .0320, .0210])
    def e_(p): q = p - V(0, 1.793, -.0705); return np.maximum(np.abs(p[:, 0]) - wide(p[:, 2]), 1.838 - p[:, 1] + .3 * np.clip(-q[:, 2] - .09, 0, 1))
    def f(p):
        g = _hull(p); e = e_(p); x, z = np.abs(p[:, 0]), p[:, 2]; d = meet(meet(skin(g - .0035, .0140), e, .0012), (g - .0105 + e + .0055) * .7071, .0012); top = g > .004
        d = d + .0016 * groove(x - .0125, .0012) * top * (e < -.006) + .0018 * (groove(z + .1400, .0013) + groove(z + .0300, .0013)) * top + .0022 * step(-np.maximum(np.abs(p[:, 0]) - .0055, np.abs(z + .085) - .026), .0008) * (g > .007)
        return d - .0014 * step(.0040 - np.hypot(x - .0220, np.minimum(np.abs(z + .1480), np.abs(z - .0220))), .0008) * (g > .006)
    return Piece(f, (-.045, 1.815, -.225), (.045, 1.935, .090), composite(rgb=(.42, .425, .395), bare=(.26, .26, .24), dark=lambda p, n: step(-np.maximum(np.abs(p[:, 0]) - .0052, np.abs(p[:, 2] + .085) - .0255), .0008), dust=.28), {"Head": 1}, 620, .0019, field=headf, hide=lambda m, n: _hull(m) < -.001)


def lowvisor():
    """One low glass round the front of his head, from the brim to the cheekbones, hung from both temples. His eyes are behind it."""
    def surf(p): x, z = np.abs(p[:, 0]) / .1010, np.abs(p[:, 2] + .078) / .1290; return ((x ** 2.5 + z ** 2.5) ** .4 - 1) * .110 + .14 * np.clip(1.790 - p[:, 1], -.04, .05)
    def way(p): return np.arctan2(p[:, 0] / .1010, -(p[:, 2] + .078) / .1290) * .114
    pane = [(-.05, 1.8300), (.060, 1.8300), (.1260, 1.8210), (.1480, 1.8150), (.1480, 1.8000), (.1180, 1.7830), (.0760, 1.7560), (.0380, 1.7490), (-.05, 1.7490)]
    def e_(p): return outline(p[:, 1], np.abs(way(p)), pane)
    def f(p):
        g = surf(p); e = e_(p); d = meet(skin(g, .0042), e, .0010); d = join(d, meet(skin(g - .0008, .0080), np.abs(e + .0026) - .0026, .0010), .0006); return join(join(d, meet(skin(g - .0030, .0080), np.maximum(np.abs(np.abs(way(p)) - .1340) - .0120, np.abs(p[:, 1] - 1.8080) - .0075), .0012), .0005), _pod(p, _hull(p)), .0006)
    def paint(p, n, h): g = surf(p); e = e_(p); u = way(p); a = step(-e - .0056, .0006) * (np.abs(g) < .0032) * (np.abs(u) < .121); k = composite(rgb=(.085, .090, .086), bare=(.26, .27, .25), dust=.16)(p, n, h); return _glazed(k, a, p, _inside(u, p[:, 1] - 1.8050, ((.0320, .0085), (.0800, .0055))), .07)
    return Piece(f, (-.150, 1.735, -.230), (.150, 1.840, -.030), paint, {"Head": 1}, 1100, .0017, field=headf, hide=lambda m, n: np.zeros(len(m), bool))


def comms():
    """The radio is part of the collar: a hard half ring that lies on it from behind his jaw round the nape, with what speaks before his throat."""
    ring = collared
    def a_(p): return np.abs(np.arctan2(p[:, 0], -(p[:, 2] + .025)))
    def e_(p): a = a_(p); y = p[:, 1] - 1.5900; h = .0165 + .0045 * np.clip((a - 2.2) / .3, 0, 1); return np.maximum(np.abs(y) - h, (.62 - a) * .092)
    def f(p):
        g = ring(p); e = e_(p); a = a_(p); y = p[:, 1] - 1.5900; d = meet(meet(skin(g - .0085, .0120), e, .0016), (g - .0135 + e + .0045) * .7071, .0014); d = d + .0016 * groove((a - 2.05) * .092, .0013) * (g > .009) + .0016 * groove((a - 1.05) * .092, .0013) * (g > .009)
        d = d + .0022 * np.clip(bands(y, .0062, .0020), 0, 1) * (np.abs(a - 1.50) * .092 < .0190) * (np.abs(y) < .0105) * (g > .009); m = meet(skin(g - .0130, .0150), np.maximum(np.abs(a - .74) * .092 - .0110, np.abs(y - .002) - .0120), .0025) + 9 * (p[:, 0] < 0); return join(join(d, m, .0012), np.where(a > 2.75, meet(skin(g - .0120, .0170), np.maximum((np.pi - a) * .092 - .0270, np.abs(y) - .0165), .0020), .05), .0010)
    def dark(p, n): a = a_(p); y = p[:, 1] - 1.5900; g = ring(p); return np.maximum(1. * (np.abs(a - 1.50) * .092 < .0185) * (np.abs(y) < .0100) * (g > .010) * (g < .0140), 1. * (np.hypot((a - .74) * .092, y - .002) < .0070) * (p[:, 0] > 0) * (g > .019))
    def bones(p): w = np.zeros((len(p), 23), np.float32); n = .55 * np.clip((1.5900 - 1.53) / .09, 0, 1); w[:, B["Neck"]] = n; w[:, B["Chest"]] = 1 - n; return w
    return Piece(f, (-.130, 1.555, -.160), (.130, 1.625, .110), composite(rgb=(.125, .132, .124), bare=(.32, .33, .30), dark=dark, dust=.24), bones, 760, .0019, field=lambda p: np.full(len(p), 9.))


def halfmask():
    """A guard of the same stuff before mouth and chin, for some of them."""
    def surf(p): x, z = p[:, 0] / .080, (p[:, 2] + .082) / .112; return ((np.abs(x) ** 2.5 + np.abs(z) ** 2.5) ** (1 / 2.5) - 1 + .55 * np.clip(1.690 - p[:, 1], 0, .1)) * .090
    def way(p): return np.arctan2(np.abs(p[:, 0]) / .080, -(p[:, 2] + .082) / .112) * .092
    def f(p):
        g, u, y = surf(p), way(p), p[:, 1]; e = outline(y, u, [(-.02, 1.7290), (.020, 1.7290), (.050, 1.7190), (.150, 1.7220), (.150, 1.692), (.100, 1.664), (.044, 1.634), (-.02, 1.634)]); d = meet(meet(skin(g, .0065), e, .001), (g - .00325 + e + .0045) * .7071, .001); d = d - .0020 * step(-outline(y, u, [(-.01, 1.713), (.018, 1.713), (.034, 1.706), (.030, 1.660), (-.01, 1.652)]), .002) * (g > 0)
        return d + .0050 * np.clip(bands(y - 1.684 - .35 * u, .0105, .0030), 0, 1) * step(-np.maximum(np.abs(u - .062) - .014, np.abs(y - 1.688) - .018)) * (g > 0)
    return Piece(f, (-.11, 1.615, -.225), (.11, 1.745, -.030), composite(rgb=IRON_, bare=(.215, .225, .215), dust=.20), {"Head": 1}, 620, .0022, field=headf)


def skirt(p):
    """How far outside the hang of the coat below the belt: over the jacket's hem and both thighs, cut straight."""
    k = np.clip((1.05 - p[:, 1]) / .35, 0, 1); e = np.hypot(p[:, 0] / 1.34, p[:, 2] - .010) - np.interp(k, [0, .25, 1], [.146, .160, .172]); return join(join(e, jacketf(p) - .006, .02), shirtf(p) - .007 - .006 * k, .03) + .012 * np.clip(1 - k / .2, 0, 1)


def hangs(p): return np.arctan2(p[:, 0], -(p[:, 2] - .010))                                                       # where round the coat


def greatcoat():
    """The lower part of their coat, of a cloth that stands by itself: short before his thighs, which come up under it, long behind, and open at his right, at both sides and at the back."""
    y1, front, back = 1.050, .885, .795
    def low(a): k = np.clip((np.abs(a) - 1.) / 1.1, 0, 1); k = k * k * (3 - 2 * k); return front + (back - front) * k - .012 * np.clip(np.abs(a) - 2.4, 0, 1)
    def gap(a, k): return np.minimum.reduce([np.abs(a - .46) * .21, np.abs(np.abs(a) - 1.60) * .21, (np.pi - np.abs(a)) * .21]) - .0030 - .008 * np.clip(k - .35, 0, 1)

    def f(p):
        y = p[:, 1]; a = hangs(p); y0 = low(a); k = np.clip((y1 - y) / (y1 - back), 0, 1); g = skirt(p) - .0035 * k * np.sin(a * 5 + 1.6 * np.sin(a * 2)) - .0030 * fbm(p * V(1, .45, 1), .09) - .0035 * step(a - .46, .004) * step(1.1 - a, .5); d = skin(g, .0075); d = meet(d, np.maximum(y - y1, y0 - y), .002); d = d - .0018 * step(y0 + .024 - y, .002) + .0010 * groove(y - y0 - .025, .0016)
        s = gap(a, k); d = np.where(k > .12, np.maximum(d, -s), d); return d - .0014 * np.where(k > .1, step(.016 - s, .002), 0)
    return Piece(f, (-.34, .76, -.30), (.34, 1.08, .34), stuff(1., shade=.90, dust=.16), {"Pelvis": 1}, 1100, .0042, field=lambda p: np.full(len(p), 9.), cloth=True,                     # how it goes: joints.skirted
                 hide=lambda m, n: (n * (m - V(0, 0, .010)) * V(1, 0, 1)).sum(1) / np.maximum(np.hypot(m[:, 0], m[:, 2] - .010), 1e-6) < -.25)                                                             # without its inner side, which came through at every bend


def collared(p):
    """How far outside their collar: what is within goes without the jacket's own."""
    k = np.clip((p[:, 1] - 1.480) / .13, 0, 1); return np.hypot(p[:, 0] / 1.05, (p[:, 2] + .006 + .026 * k) / 1.10) - np.interp(k, [0, .45, 1], [.128, .094, .0865])


def closure():
    """Its collar, up round the neck and closed at the right, and the flap that runs down from there with a press stud every hand's breadth."""
    def ring(p): return collared(p) - .0020 * fbm(p, .04)
    def lead(p): return p[:, 0] - np.interp(p[:, 1], [1.05, 1.30, 1.50, 1.62], [.098, .092, .060, .046])
    def f(p):
        y, z = p[:, 1], p[:, 2]; g = ring(p); d = meet(skin(g, .0080), np.maximum(y - 1.6260 - .008 * np.clip(z + .05, -.05, .05) * 4, 1.492 - y), .0025); d = d - .0014 * step(y - 1.612, .002) + .0012 * groove(y - 1.548, .0014) * (g > 0); w = np.abs(lead(p)) - .0230; k = np.clip((y - 1.462) / .034, 0, 1); h = (jacketf(p) - .0060) * (1 - k) + (g - .0030) * k                                    # its own collar lies in folds: from there on he follows this one
        s = meet(skin(h, .0065), np.maximum(w, np.maximum(y - 1.6200, 1.046 - y)), .0015); s = s - .0008 * step(.0030 - np.abs(w + .0050), .001); s = np.where(z < .02, s, .05)
        for b in (1.600, 1.515, 1.300, 1.215, 1.130): s = s - np.where((z < 0) & (h > 0), .0022 * step(.0068 - np.hypot(lead(p), y - b), .0014), 0)
        return join(d, s, .001)
    def studs(p, n): return (p[:, 2] < 0) * np.max([step(.0068 - np.hypot(lead(p), p[:, 1] - b)) for b in (1.600, 1.515, 1.300, 1.215, 1.130)], 0) * (n[:, 2] < -.5)
    def bones(p): y = p[:, 1]; w = np.zeros((len(p), 23), np.float32); n = .55 * np.clip((y - 1.53) / .09, 0, 1); c = np.clip((y - 1.17) / .12, 0, 1); b = np.clip((y - 1.03) / .10, 0, 1); w[:, B["Neck"]] = n; w[:, B["Chest"]] = c - n; w[:, B["Spine"]] = (1 - c) * b; w[:, B["Pelvis"]] = (1 - c) * (1 - b); return w
    return Piece(f, (-.16, 1.03, -.26), (.16, 1.650, .15), stuff(1., shade=1.10, dust=.22, dark=studs, seams=lambda p, n: groove(np.abs(lead(p)) - .0245, .0018) * (p[:, 2] < 0)), bones, 1300, .0028, field=lambda p: np.full(len(p), 9.),
                 hide=lambda m, n: np.where(m[:, 1] < 1.478, (n * grad(jacketf, m, .008)).sum(1) < -.2, (m[:, 1] < 1.580) & ((n[:, 0] * m[:, 0] + n[:, 2] * (m[:, 2] + .025)) / np.hypot(m[:, 0], m[:, 2] + .025) < .30 * (m[:, 1] < 1.500) - .1)))


def breast():
    """A thin plate with corners and a keel before his chest, one on each shoulder, narrow guards on knee and shin, and a flat box on his back."""
    F = jacketf; front_ = [(0, 1.492), (.074, 1.492), (.120, 1.448), (.126, 1.392), (.088, 1.318), (0, 1.318)]; inner_ = [(x * .84, 1.405 + (y - 1.405) * .80) for x, y in front_]; bq = on(0, 1.38, (0, 1), .0, F)[0]; bc = V(0, 1.375, bq[2] + .029); U, L, K, A = [S_[1][n] for n in ("UpperArm", "LowerArm", "Shin", "Foot")]
    cap_ = [(-.046, -.026), (.046, -.026), (.062, .000), (.056, .088), (.034, .112), (-.034, .112), (-.056, .088), (-.062, .000)]; shin = [(-.022, .070), (.022, .070), (.034, .094), (.024, .290), (.012, .316), (-.012, .316), (-.024, .290), (-.034, .094)]
    mir = lambda p: np.abs(p[:, 0:1]) * [1, 0, 0] + p * [0, 1, 1]  # noqa: E731

    def parts(p):
        q = mir(p); x, y, z = q.T; g = F(p); front = z < 0; keel = (-z - .1830 + .22 * x + .34 * np.clip(y - 1.440, 0, 1) + .10 * np.clip(1.40 - y, 0, 1)) * .93; h = np.where(front, join(g - .010, keel, .003), g); e = np.where(front, flat(p, front_), .05); i = flat(p, inner_)
        d = meet(meet(skin(h - .0060, .0070), e, .0008), (h - .0095 + e + .0045) * .7071, .0008) - .0018 * step(-i, .002) * (h > .003) + .0020 * groove(y - 1.440, .0015) * (e < -.002)
        st = np.where(y > 1.40, meet(skin(g - .0115, .0060), np.maximum(np.abs(x - .122 + .16 * np.clip(1.50 - y, 0, .12) - .40 * np.clip(y - 1.50, 0, .06)) - .0190, y - 1.622), .001), .05); st = join(st, np.where(np.abs(y - 1.352) < .05, meet(skin(g - .0115, .0060), np.maximum(np.abs(y - 1.352) - .0170, x - .190), .001), .05), .001)
        k = p - bc; ax = np.abs(k); o = np.maximum(np.maximum(ax[:, 0] - .098, ax[:, 1] - .118), (ax[:, 0] + ax[:, 1] - .186) * .7071); b = meet(meet(o, ax[:, 2] - .027, .001), (o + ax[:, 2] - .027 + .009) * .7071, .001) + .0022 * groove(k[:, 1] - .038, .0016) * (k[:, 2] > .02)
        # his set and its battery: ribs under a lid with two latches, a vent, rubber at the corners, and the strap that holds it
        out_ = k[:, 2] > .018; ky, kx = k[:, 1], ax[:, 0]; b = b + .0024 * step(-np.maximum(kx - .074, np.abs(ky + .040) - .056), .0016) * out_ - .0030 * np.clip(bands(ky + .040, .0165, .0052), 0, 1) * (kx < .062) * (np.abs(ky + .040) < .050) * out_
        b = b + .0030 * np.clip(bands(ky - .078, .0085, .0032), 0, 1) * (kx < .030) * (np.abs(ky - .078) < .0190) * out_ + .0014 * groove(np.hypot(kx - .062, ky - .094) - .0048, .0012) * out_
        b = join(b, box(np.stack([kx - .052, ky - .038, k[:, 2] - .0285], 1), (.0100, .0150, .0042), .0015), .0005); b = join(b, box(np.stack([kx - .0880, np.abs(ky) - .0980, k[:, 2] - .004], 1), (.0140, .0180, .0265), .004), .0010)
        b = join(b, meet(np.maximum(np.abs(kx - .0845) - .0105, ax[:, 1] - .1195), np.abs(k[:, 2]) - .0300, .001), .0005); b = join(b, np.maximum(np.hypot(ky - .1230, k[:, 2] - .006) - .0050, kx - .040), .002)
        dd, w, _ = along(q, U, L); v = np.angle(np.exp(1j * (w - np.pi / 2))) * .075; c, _ = limb(q, U, L, cap_, np.pi / 2, 0, .0160, lambda t: g - .0080 - .010 * np.clip(1 - np.abs(v) / .060, 0, 1), chamfer=.0030); c = c - .0016 * step(-outline(dd, v, [(a * .74, .043 + (b_ - .043) * .78) for a, b_ in cap_]), .002) * (g > .014)
        dd, w, _ = along(q, K, A); v = np.angle(np.exp(1j * (w - .08))) * .062; m, _ = limb(q, K, A, shin, .08, .0080, .0160, lambda t: g - .012 * np.clip(1 - np.abs(v) / .036, 0, 1), r=.062, chamfer=.003)
        u = q - K - V(.002, -.002, KNEES); e = np.maximum(ell(u * [1, .92, 1], (.060, .070, .063)), (np.abs(u[:, 0]) + np.abs(u[:, 1]) * .8 - .070) * .75); n = meet(meet(np.maximum(e, -(e + .0075)), u[:, 2] + .016, .002), -g + .003, .001)
        return d, st, b, c, meet(m, .0090 - e, .001), n

    def f(p): return np.minimum.reduce(parts(p))

    def paint(p, n, g):
        k = np.argmin(parts(p), 0); r = p - bc; rx = np.abs(r[:, 0]); belt_ = (k == 2) & (np.abs(rx - .0845) < .0112) & (np.abs(r[:, 1]) < .0780); rubber = lambda p, n: 1. * ((k == 3) | (k == 4)) * (F(p) < .0075) + 1. * (k == 2) * ((np.abs(np.abs(r[:, 1]) - .0980) < .0190) & (rx > .0735) | (rx < .032) & (np.abs(r[:, 1] - .078) < .0195) & (r[:, 2] > .018) | (r[:, 1] > .1205))
        c = composite(rgb=IRON_, bare=(.215, .225, .215), dark=rubber, dust=.20)(p, n, g); w = webbing(shade=.46, dust=.35)(p, n, g)
        for q in c: m = ((k == 1) | belt_)[:, None] if c[q].ndim > 1 else (k == 1) | belt_; c[q] = np.where(m, w[q], c[q])
        return c

    def bones(p):
        k = np.argmin(parts(p), 0); w = np.zeros((len(p), 55), np.float32); w[(k == 0) | (k == 2), B["Chest"]] = 1                                     # the straps: as the cloth under them, wear.men()
        for m, s in ((p[:, 0] > 0, "R"), (p[:, 0] <= 0, "L")): w[(k == 3) & m, B["UpperArm" + s]] = .60; w[(k == 3) & m, B["Clavicle" + s]] = .40; w[(k == 4) & m, B["Shin" + s]] = 1; w[(k == 5) & m, 54 if s == "R" else 53] = 1
        return w
    return Piece(f, (-.44, .14, -.28), (.44, 1.70, .30), paint, bones, 4000, .0034, field=F, hide=lambda m, n: ((n * grad(F, m, .006)).sum(1) < -.55))


def garrison():
    """What holds it all: a broad belt with a square buckle, and two straps round each shin."""
    F = jacketf; K, A = S_[1]["Shin"], S_[1]["Foot"]; mir = lambda p: np.abs(p[:, 0:1]) * [1, 0, 0] + p * [0, 1, 1]; y0 = 1.045  # noqa: E731
    def ring(p): k = np.clip((1.05 - p[:, 1]) / .35, 0, 1); a = np.arctan2(np.abs(p[:, 0]), -(p[:, 2] - .010)); return np.minimum(F(p), skirt(p)) - .004

    def f(p):
        y = p[:, 1]; g = ring(p); e = np.abs(y - y0) - .0270; d = np.where(y > .8, meet(skin(g - .0050, .0075), e, .001) - .8 * stitched(-e, np.arctan2(p[:, 0], p[:, 2]) * .16), .05); d = join(d, np.where(p[:, 2] < 0, meet(skin(g - .0125, .0100), np.maximum(np.abs(p[:, 0]) - .036, np.abs(y - y0) - .0300), .0015), .05), .0006); d = join(d, np.where(y > .8, meet(skin(g - .0105, .0060), np.maximum(np.abs(np.abs(p[:, 0]) - .098) - .017, np.abs(y - y0) - .031), .001), .05), .0006)
        dd, w, r = along(mir(p), K, A); s = np.minimum(np.abs(dd - .118), np.abs(dd - .292)) - .0135; t = np.where((y < .60) & (r < .15), meet(skin(F(p) - .0065, .0060), s, .0008), .05); return np.minimum(d, join(t, np.where((y < .60) & (r < .15), meet(skin(F(p) - .0120, .0085), np.maximum(s - .003, np.abs(np.abs(w) - 1.25) * .075 - .016), .001), .05), .0006))

    def metal(p): y = p[:, 1]; dd, w, _ = along(mir(p), K, A); return np.where(y > .8, (np.abs(p[:, 0]) < .0365) & (p[:, 2] < 0) & (ring(p) > .0085), (np.abs(np.abs(w) - 1.25) * .075 < .0165) & (F(p) > .0110))

    def paint(p, n, g):
        c = webbing(shade=.46, dust=.26)(p, n, g); b = metal(p); k = composite(rgb=(.11, .112, .108))(p, n, g)
        for q in c: m = b[:, None] if c[q].ndim > 1 else b; c[q] = np.where(m, k[q], c[q])
        return c

    def bones(p): w = np.zeros((len(p), 23), np.float32); u = p[:, 1] > .8; w[u, B["Pelvis"]] = 1; w[~u & (p[:, 0] > 0), B["ShinR"]] = 1; w[~u & (p[:, 0] <= 0), B["ShinL"]] = 1; return w
    return Piece(f, (-.36, .20, -.26), (.36, 1.09, .26), paint, bones, 1300, .0036, field=F)


def waistband(army):
    """A trouser belt over the hem of a T-shirt."""
    F, HANGS = CLOTH[army]; y0 = 1.040
    def f(p): return join(strap(p, np.abs(p[:, 1] - y0 - .03 * p[:, 2]), .021, .007, HANGS + .006, F), box(p - on(0, y0, (0, -1), HANGS, F)[0] - V(0, -.003, -.010), (.022, .017, .004), .003), .001)
    return Piece(f, (-.22, .98, -.22), (.22, 1.12, .20), stuff(.5, shade=.62, dust=.2), as_cloth(army), 420, .0036, field=F)


def radio(x=-.135, y=1.36, f_=jacketf):
    """A hand-set in its pouch with a short aerial."""
    q, n = on(x, y, (x * 2.2, -1), 0., f_); g, c, r = pouch(q, n, (.027, .062, .019), flap=False)
    def f(p): return join(join(g(p), box(loc(p, c + V(0, .072, 0), axes(n)), (.022, .020, .014), .004), .001), cap(p, c + V(.012, .085, 0), c + V(.020, .245, .015), .0042), .002)
    return Piece(f, c - .11, c + V(.11, .27, .11), stuff(.5, dark=lambda p, n: step(p[:, 1] - c[1] - .055)), {"Chest": 1}, 420, .0034)


# ---- what tells one of ours from another, from behind most of all -------------------------------------------------------------
STROKES = {"1": [[(-.3, .6), (.05, 1), (.05, -1)]], "2": [[(-.6, .6), (-.2, 1), (.4, .85), (.5, .35), (-.6, -.95), (.65, -.9)]], "3": [[(-.55, .85), (.3, 1), (.5, .5), (-.1, .1), (.55, -.35), (.2, -1), (-.6, -.8)]], "4": [[(.15, 1), (-.65, -.3), (.65, -.25)], [(.3, .3), (.25, -1)]],
           "5": [[(.55, .95), (-.45, 1), (-.5, .15), (.3, .2), (.5, -.45), (.05, -1), (-.6, -.8)]], "6": [[(.45, .95), (-.3, .4), (-.55, -.5), (0, -1), (.5, -.55), (.1, -.05), (-.5, -.3)]]}


def written(sign, u, v, high):
    """How far from the strokes of a number written with a broad pen, `high` tall."""
    d = np.full(len(u), 9.); q = np.stack([u, v], 1) / (high / 2)
    for line in STROKES[sign]:
        for a, b in zip(line, line[1:]): a, b = np.array(a) * [.62, 1], np.array(b) * [.62, 1]; e = b - a; k = np.clip((q - a) @ e / (e @ e), 0, 1); d = np.minimum(d, np.linalg.norm(q - a - k[:, None] * e, axis=1))
    return d * high / 2


def tag(sign, tilt):
    """A strip of cloth tape across his pack and a bit of it behind on his helmet, with his number in marker. Not a colour, not a badge."""
    pack, shell = spine(.023, shirtf).f, hood().f; ca, sa = np.cos(tilt), np.sin(tilt)
    def place(p): top = p[:, 1] > 1.63; x, y = p[:, 0], p[:, 1] - np.where(top, 1.7330, 1.4350); return top, x * ca + y * sa, y * ca - x * sa

    def f(p): top, u, v = place(p); g = np.where(p[:, 2] > np.where(top, .024, .160), np.where(top, shell(p), pack(p)), .05); h = np.where(top, .72, 1.); return meet(skin(g - .0004, .0022), np.maximum(np.abs(u) - .0480 * h + .0012 * noise(p, .004), np.abs(v) - .0215 * h), .0004)

    def paint(p, n, g):
        top, u, v = place(p); h = np.where(top, .72, 1.); c = stuff(0., rgb=(.43, .395, .31), dust=.26)(p, n, g); d = np.minimum(written(sign, u / h, v / h, .034), np.maximum(np.abs(v / h + .0165) - .0008, np.abs(u / h) - .030)) * h; k = step(.0019 * h - d + .0006 * noise(p, .003), .0010) * np.clip(.80 + .30 * noise(p, .008), 0, 1); dirt = np.clip(.5 + .7 * fbm(p, .03), 0, 1) * .35
        c["rgb"] = (c["rgb"] * (1 - .5 * dirt[:, None])) * (1 - k[:, None]) + V(.030, .030, .032) * k[:, None]; return c
    return Piece(f, (-.056, 1.400, .02), (.056, 1.765, .215), paint, one(({"Head": 1}, lambda p: p[:, 1] > 1.63), ({"Chest": 1}, lambda p: p[:, 1] > 0)), 220, .0020, field=lambda p: np.full(len(p), 9.), hide=lambda m, n: n[:, 2] < -.3)


def key_():
    """The key of his radio on the breast plate, its cable up over the shoulder."""
    A = V(-.082, 1.476, -.1815)
    def f(p):
        q = p - A; q = np.stack([q[:, 0], q[:, 1] * .93 - q[:, 2] * .37, q[:, 2] * .93 + q[:, 1] * .37], 1); d = box(q, (.0175, .0270, .0090), .0035); d = join(d, cyl(np.stack([q[:, 0], q[:, 1] - .006, q[:, 2] + .010], 1), .0095, .0030, .001), .0008); d = d + .0012 * bands(q[:, 1], .0042, .0012) * (q[:, 1] < -.010) * (q[:, 2] < -.006); d = join(d, box(q - V(0, .004, .010), (.0075, .034, .004), .0015), .001)
        for a, b in (((-.082, 1.500, -.170), (-.092, 1.535, -.152)), ((-.092, 1.535, -.152), (-.107, 1.575, -.118)), ((-.107, 1.575, -.118), (-.112, 1.602, -.060)), ((-.112, 1.602, -.060), (-.100, 1.600, .000))): d = join(d, cap(p, a, b, .0036), .001)
        return d
    return Piece(f, (-.135, 1.43, -.215), (-.055, 1.62, .012), composite(rgb=(.105, .105, .095), bare=(.30, .30, .28), dust=.28), {"Chest": 1}, 420, .0017, field=lambda p: np.full(len(p), 9.))


def torch():
    """A torch clipped upright to the other side, its head turned forwards."""
    def f(p):
        x = p[:, 0] - .092; y = p[:, 1] - 1.470; z = p[:, 2] + .1865 - .38 * np.clip(y + .02, 0, .1); d = cyl(np.stack([x, z, y], 1), .0120, .0330, .002) + .0010 * bands(y, .0060, .0018) * (y < .008); d = join(d, cyl(np.stack([x, y - .032, z + .006], 1), .0150, .0170, .002), .002); d = np.maximum(d, -cyl(np.stack([x, y - .032, z + .024], 1), .0118, .0040, .0005)); return join(d, box(np.stack([x, y + .004, z - .014], 1), (.0080, .0180, .0050), .001), .001)
    def dark(p, n): return step(.0116 - np.hypot(p[:, 0] - .092, p[:, 1] - 1.502)) * (n[:, 2] < -.6)
    return Piece(f, (.065, 1.42, -.235), (.120, 1.54, -.135), composite(rgb=(.125, .120, .100), bare=(.30, .30, .28), dark=dark, dust=.28), {"Chest": 1}, 380, .0016, field=lambda p: np.full(len(p), 9.))


def roll():
    """A poncho rolled up and strapped upright to the left of his pack."""
    C = V(-.122, 1.375, .124)
    def f(p): q = p - C; y = np.abs(q[:, 1]); a = np.arctan2(q[:, 0], q[:, 2]); r = np.hypot(q[:, 0], q[:, 2]); own = .0400 + .0022 * fbm(p * V(.4, 1, .4), .05) - .0045 * np.exp(-((y - .085) / .012) ** 2) + .0016 * np.sin(a + r * 700) * (y > .148); d = meet(r - own, y - .152 - .004 * np.sin(a * 2), .010); return join(d, meet(skin(r - .0370, .0060), np.abs(y - .085) - .0125, .0008), .0006)
    return Piece(f, C - V(.056, .175, .056), C + V(.056, .175, .056), stuff(1., shade=.80, dust=.40, seams=lambda p, n: groove(np.abs(np.abs(p[:, 1] - C[1]) - .085) - .0135, .0016)), {"Chest": 1}, 520, .0034, field=lambda p: np.full(len(p), 9.))


def flask(s):
    """A bottle in a cloth sleeve on the side of his pack, right (1) or left (-1)."""
    C = V(s * .108, 1.330, .128)
    def f(p): q = p - C; y = q[:, 1]; r = np.hypot(q[:, 0] / 1.0, q[:, 2] / 1.12); d = meet(r - .0330 - .0012 * fbm(p, .03) * (y < .045), np.abs(y) - .078, .010); d = join(d, cyl(np.stack([q[:, 0], q[:, 2], y - .088], 1), .0165, .0140, .003), .003) + .0010 * bands(np.arctan2(q[:, 0], q[:, 2]) * .0165, .0046, .0012) * (y > .080); d = d - .0022 * step(.040 - y, .002); return join(d, meet(skin(r - .0365, .0040), np.abs(y - .012) - .0105, .0008), .0006)
    def dark(p, n): return step(p[:, 1] - C[1] - .0405)
    return Piece(f, C - V(.050, .092, .052), C + V(.050, .116, .052), stuff(.5, shade=.92, dust=.38, dark=dark), {"Chest": 1}, 460, .0026, field=lambda p: np.full(len(p), 9.))


def kit():
    """Everything that is not cloth cut and sewn or one of Morgan's own things: both armies' helmets and what hangs on them, webbing, packs and heads."""
    worn = {n for _, parts in WEARS.values() for n in parts}
    every = {"pot": helmet(False, True, mount=False), "pot_bare": helmet(False, False), "straps": straps(), "gaiter": balaclava(True),
            "goggles_up": goggles(True), "glasses": glasses(), "hood": hood(), "visor_down": visor(False), "visor_up": visor(True), "mandible": mandible(), "spine": spine(.023, shirtf), "undervest": undervest(), "shells": shells(), "arms_": arms_(), "legs": legs(), "holds": holds(), "web_belt": web_belt(), "drum": drum(), "ridge": ridge(), "lowvisor": lowvisor(), "comms": comms(), "greatcoat": greatcoat(), "closure": closure(), "halfmask": halfmask(), "breast": breast(), "garrison": garrison(), "collar": collar(), "key": key_(), "torch": torch(), "roll": roll(), "flask_r": flask(1), "flask_l": flask(-1), **{f"tag{k}": tag(str(k), t) for k, t in zip(range(1, 7), (.05, -.07, .11, -.03, .08, -.12))}, "field_cap": field_cap(), "knit": knit(), "beret": beret(), "rig": rig_(), "belt": belt(), "ruck": ruck(back=jacketf), "radio": radio(-.13, 1.40),
            "rig_tee": rig_("off"), "belt_tee": belt("off"), "waist": waistband("off"), "tails_b": tails("enemy"), **{f"head_{k}": Head(k) for k in HEADS}}
    return {n: p for n, p in every.items() if n in worn}


COAT = ["greatcoat", "closure", "breast", "garrison"]
PLATES = ["undervest", "collar", "key", "shells", "arms_", "legs", "holds", "web_belt", "spine"]
RIGID = ["shells", "arms_", "legs", "holds", "spine", "hood", "visor_up", "visor_down", "mandible", "drum", "ridge", "lowvisor", "halfmask", "breast", "key", "torch", "roll", "flask_r", "flask_l"] + [f"tag{k}" for k in range(1, 7)]                                                          # what does not swing
OURS, THEIRS = ["trousers", "boots", "gloves", "sewn_shirt"], ["trousers", "boots", "gloves", "sewn_jacket"]
# what he wears of Morgan's and of the tailor's, and then his kit
WEARS = {
    "a0": (OURS, ["hood", "visor_up", "straps", "tag1", "torch"] + PLATES),                     # Sgt. Morgan, who brings his own head
    "a1": (OURS, ["head_a", "hood", "visor_up", "straps", "tag2", "roll"] + PLATES),
    "a2": (OURS, ["head_b", "hood", "visor_down", "mandible", "tag3", "flask_r", "torch"] + PLATES),
    "a3": (OURS + ["neckcloth"], ["head_c", "hood", "visor_down", "mandible", "tag4"] + PLATES),
    "a4": (OURS, ["head_i", "hood", "visor_up", "straps", "tag5", "flask_l", "torch"] + PLATES),
    "a5": (OURS + ["neckcloth"], ["head_h", "hood", "visor_up", "straps", "tag6", "roll"] + PLATES),
    "b1": (THEIRS, ["head_d", "drum", "ridge", "lowvisor", "comms", "straps"] + COAT),
    "b2": (THEIRS, ["head_e", "drum", "ridge", "lowvisor", "comms", "halfmask"] + COAT),
    "b3": (THEIRS, ["head_f", "drum", "ridge", "lowvisor", "comms", "straps"] + COAT),
    "b4": (THEIRS, ["head_g", "drum", "ridge", "lowvisor", "comms", "halfmask"] + COAT),                                      # soot round one eye: the helmet hides it
    "b5": (THEIRS, ["head_j", "drum", "ridge", "lowvisor", "comms", "straps"] + COAT),
    "b6": (THEIRS, ["head_g", "drum", "ridge", "lowvisor", "comms", "gaiter"] + COAT),
    "officer": (THEIRS, ["head_k", "beret", "greatcoat", "closure", "garrison"]),
    "off1": (["trousers", "boots", "gloves", "sewn_tee"], ["head_e", "knit", "waist"]),
    "off2": (["trousers", "boots", "gloves", "sewn_tee"], ["head_b", "rig_tee", "waist"]),
    "off3": (["trousers", "boots", "gloves", "sewn_tee"], ["head_d", "belt_tee"]),
    "p2": (OURS, ["head_b", "hood", "visor_up", "straps", "torch"] + PLATES),                  # a2 and a3 for their portraits: with the visor up, or nobody would know them
    "p3": (OURS + ["neckcloth"], ["head_c", "hood", "visor_up", "straps"] + PLATES),
}
HEADS = "abcdefghijk"
