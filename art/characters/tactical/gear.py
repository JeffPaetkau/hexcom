"""What the men wear over their clothes: helmets, caps, goggles, scarves, webbing, pouches, packs. Each is a Piece: a distance field, its paint, the
bones that carry it and how many triangles it may have; a Head is a mesh with a picture.

`kit()` gives every piece by name; WEARS says which man wears which, and what of Morgan's and of the tailor's. Paint says of every point how much of it is dyed in
the army's print (1) or its plain webbing colour (.5), and how much dust it takes: the game mixes those (soldier.gdshader).
"""
import numpy as np

import rig as R
from sdf import *  # noqa: F401,F403
from sdf import V, axes, bands, body, jacketf, teef, box, cap, cut, cyl, edge, outline, ell, fbm, grad, groove, headf, join, loc, meet, noise, norm, skin, sup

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
HOOD, HINGE, EAR = V(0, 1.790, -.040), V(0, 1.806, -.076), V(0, 1.762, -.018)
FACE = [(-.215, 1.790), (-.168, 1.791), (-.092, 1.786), (-.088, 1.716), (-.136, 1.652), (-.166, 1.659), (-.215, 1.664)]             # what the shell leaves open, from the side
OLIVE, PALE = (.375, .345, .262), (.56, .52, .43)


def composite(rgb=OLIVE, dark=None, bolts=None, dust=.42, rough=.70):
    """Painted plates that have been worn for months: rubbed to the pale ground along every edge, scratched, brown in the seams, dusty on top. `dark` is rubber and glass from (p, n), `bolts` steel."""
    def paint(p, n, f):
        out, deep = edge(f, p, .0040), edge(f, p, .0090); g, big, fine = fbm(p, .030), fbm(p, .11), noise(p, .0040); c = np.tile(V(*rgb), (len(p), 1)) * (1 + .10 * big + .06 * g + .04 * fine)[:, None] * (1 + .05 * fbm(p + 3, .07)[:, None] * V(1, .1, -1.2))
        rub = np.clip((out - .085 + .05 * g + .05 * fine) * 7, 0, 1) * np.clip(.55 + .6 * fbm(p, .055), .12, 1); r = lambda k: noise(p @ np.linalg.qr(np.random.default_rng(k).normal(size=(3, 3)))[0] * V(.16, 1, 1), .0052)  # noqa: E731
        line = np.clip((np.maximum(r(1), r(2)) - 1.42) * 2.4, 0, 1) * np.clip(noise(p, .045) * 1.5 + .5, 0, 1); chip = np.clip((noise(p, .0065) - 1.35 + .8 * np.clip(out, 0, .4)) * 4, 0, 1) * np.clip(noise(p, .06) + .4, 0, 1); w = np.clip(.75 * rub + .55 * line + .8 * chip, 0, .92)
        c = c * (1 - w[:, None]) + V(*PALE) * (.92 + .1 * fine)[:, None] * w[:, None]; dirt = np.clip((-deep - .012 + .03 * g) * 7, 0, 1); c = c * (1 - .62 * dirt[:, None]) + V(.15, .115, .080) * .5 * dirt[:, None]; ro = rough + .07 * g + .10 * dirt - .08 * w; me = np.zeros(len(p)); du = np.clip(dust * (.7 + .5 * g) + .35 * np.clip(n[:, 1], 0, 1) + .35 * dirt, 0, 1)
        for m, col, rr, mm in ((bolts, V(.27, .265, .25), .48, .5), (dark, V(.050, .051, .053), .62, 0)):
            if m is None: continue
            a = np.clip(m(p, n), 0, 1); c = c * (1 - a[:, None]) + col * (1 + .9 * np.clip(out, 0, .3) + .10 * fine)[:, None] * a[:, None]; ro = ro * (1 - a) + rr * a; me = me * (1 - a) + mm * a
        return dict(rgb=np.clip(c, 0, 1), rough=np.clip(ro, .15, 1), metal=me, dye=np.zeros(len(p)), dust=du)
    return paint


def bowl(q):
    """The outside of the hood, from its middle: a ball over the skull that is drawn down and forward to the chin."""
    y = q[:, 1]; low = np.clip(-y, 0, None); u = np.stack([q[:, 0], np.where(y > 0, y, y * .640), q[:, 2] + .34 * low - .9 * np.clip(low - .10, 0, None) ** 2], 1); return sup(u, V(.1215, .1260, .1490), 2.28)


def hood():
    """Shell over ears and the hinge of the jaw, with a bar before the chin."""
    lower = [(-.215, 1.664), (-.176, 1.664), (-.186, 1.640), (-.166, 1.618), (-.128, 1.619), (-.058, 1.686), (-.040, 1.692), (.030, 1.693), (.092, 1.695), (.140, 1.700), (.140, 1.95), (-.26, 1.95), (-.26, 1.664)]

    def seams(q):
        x, y, z = np.abs(q[:, 0]), q[:, 1], q[:, 2]; ring = np.hypot(y + .028, z - .022) - .092
        return np.where(z < .112, np.abs(x - .054 - .10 * np.clip(z, -.1, .1)) + 9 * (y < .035), 9), np.where((y > -.028) & (x > .05), np.abs(ring), 9)

    def f(p):
        q = p - HOOD; x, y, z = np.abs(q[:, 0]), q[:, 1], q[:, 2]; d = bowl(q); a, b = seams(q); e = np.stack([x - .122, p[:, 1] - EAR[1], p[:, 2] - EAR[2]], 1); round_ = np.hypot(e[:, 1], e[:, 2])
        d = d - .0030 * step(.054 + .10 * np.clip(z, -.1, .1) - x, .003) * step(y - .035, .004) - .0026 * step(.0245 - np.abs(p[:, 1] - 1.7065 - .02 * z), .003) * step(z - .008, .004) - .0024 * step(.0215 - np.abs(outline(p[:, 1], p[:, 2], FACE)), .003) * (p[:, 1] < 1.80)      # crown, nape and the frame of the opening stand out
        d = d + .0018 * groove(np.minimum(a, b), .0016); d = join(d, np.maximum(cyl(np.stack([e[:, 1], e[:, 2], e[:, 0]], 1), .0455, .0125, .004), -x), .003); d = d - .0022 * step(.0305 - round_, .002) * (x > .10) + .0016 * groove(round_ - .0225, .0014) * (x > .10) + .0014 * groove(round_ - .0325, .0014) * (x > .10)
        d = join(d, np.maximum(cyl(np.stack([p[:, 1] - HINGE[1], p[:, 2] - HINGE[2], x - .124], 1), .0125, .0085, .002), -x), .001)
        d = meet(d, outline(p[:, 1], p[:, 2], lower), .003); return cut(d, outline(p[:, 1], p[:, 2], FACE), .003)

    def inside(p, n): q = p - HOOD; return np.maximum(step(-bowl(q) - .010, .004), 0)
    def bolts(p, n): return step(.0065 - np.hypot(p[:, 1] - HINGE[1], p[:, 2] - HINGE[2])) * (np.abs(p[:, 0]) > .12)
    return Piece(f, HOOD - V(.150, .190, .185), HOOD + V(.150, .150, .165), composite(dark=inside, bolts=bolts), {"Head": 1}, 3000, .0026, field=headf, covers=lambda p: (outline(p[:, 1], p[:, 2], FACE) > .012) & (outline(p[:, 1], p[:, 2], lower) < -.012))


def visor(up):
    """One dark glass in a frame that turns on two bolts by the temples: before his face, or pushed up."""
    turn_ = 1.36; c, s = np.cos(turn_), np.sin(turn_); lift = .0140 if up else .0005

    def back(p):
        if not up: return p
        y, z = p[:, 1] - HINGE[1], p[:, 2] - HINGE[2]; return np.stack([p[:, 0], y * c + z * s * 1 + HINGE[1], z * c - y * s + HINGE[2]], 1)

    glass = [(-.26, 1.803), (-.10, 1.797), (-.0885, 1.790), (-.0850, 1.717), (-.1345, 1.647), (-.166, 1.652), (-.26, 1.657)]; brow = [(-.26, 1.797), (-.175, 1.797), (-.092, 1.792), (-.072, 1.791), (-.060, 1.806), (-.072, 1.821), (-.100, 1.822), (-.140, 1.838), (-.170, 1.858), (-.26, 1.875)]

    def f(p):
        p = back(p); q = p - HOOD; b = bowl(q) - lift; d = meet(skin(b + .0012, .0044), outline(p[:, 1], p[:, 2], glass), .001); return join(d, meet(skin(b - .0040, .0062), outline(p[:, 1], p[:, 2], brow), .0015), .0008)

    def dark(p, n): p = back(p); return step(-outline(p[:, 1], p[:, 2], glass)) * step(1.7965 - p[:, 1])

    def paint(p, n, g):
        k = composite(bolts=lambda p, n: step(.0060 - np.hypot(back(p)[:, 1] - HINGE[1], back(p)[:, 2] - HINGE[2])))(p, n, g); a = dark(p, n); u = np.clip((noise(p @ np.linalg.qr(np.random.default_rng(4).normal(size=(3, 3)))[0] * V(.12, 1, 1), .0040) - 1.5) * 2, 0, 1)
        k["rgb"] = k["rgb"] * (1 - a[:, None]) + (V(.047, .049, .052) + .10 * u[:, None]) * a[:, None]; k["rough"] = k["rough"] * (1 - a) + (.34 + .10 * fbm(p, .04) + .2 * u) * a; k["dust"] = k["dust"] * (1 - .55 * a); return k
    return Piece(f, HOOD - V(.150, .160, .250), HOOD + V(.150, .240, .10), paint, {"Head": 1}, 900, .0026, field=lambda p: np.full(len(p), 9.), layer=4, covers=None if up else lambda p: outline(p[:, 1], p[:, 2], FACE) < .02)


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


def kit():
    """Everything that is not cloth cut and sewn or one of Morgan's own things: both armies' helmets and what hangs on them, webbing, packs and heads."""
    return {"pot": helmet(False, True, mount=False), "pot_bare": helmet(False, False), "straps": straps(), "gaiter": balaclava(True),
            "goggles_up": goggles(True), "glasses": glasses(), "hood": hood(), "visor_down": visor(False), "visor_up": visor(True), "spine": spine(), "field_cap": field_cap(), "knit": knit(), "beret": beret(), "rig": rig_(), "belt": belt(), "ruck": ruck(back=jacketf), "radio": radio(-.13, 1.40),
            "rig_tee": rig_("off"), "belt_tee": belt("off"), "waist": waistband("off"), "tails_b": tails("enemy"), **{f"head_{k}": Head(k) for k in HEADS}}


KIT = ["rig", "belt", "tails_b"]
OURS, THEIRS = ["trousers", "belt", "boots", "gloves", "carrier", "knees", "sewn_shirt", "neckcloth"], ["trousers", "boots", "gloves", "sewn_jacket"]
# what he wears of Morgan's and of the tailor's, and then his kit
WEARS = {
    "a1": (OURS, ["head_a", "hood", "visor_up", "spine"]),
    "a2": (OURS, ["head_b", "hood", "visor_down", "spine"]),
    "a3": (OURS, ["head_c", "hood", "visor_down", "spine"]),
    "a4": (OURS, ["head_g", "hood", "visor_up", "spine"]),
    "a5": (OURS, ["head_h", "hood", "visor_up", "spine"]),
    "b1": (THEIRS, ["head_d", "pot", "straps"] + KIT),
    "b2": (THEIRS + ["neckcloth"], ["head_e", "pot", "straps", "goggles_up"] + KIT + ["ruck"]),
    "b3": (THEIRS + ["neckcloth"], ["head_f", "pot_bare", "straps"] + KIT),
    "b4": (THEIRS, ["head_i", "pot", "straps"] + KIT + ["ruck", "radio"]),
    "b5": (THEIRS, ["head_j", "pot_bare", "straps", "glasses"] + KIT + ["radio"]),
    "b6": (THEIRS, ["head_g", "pot", "straps", "gaiter"] + KIT),
    "officer": (THEIRS, ["head_k", "beret", "belt", "radio"]),
    "off1": (["trousers", "boots", "gloves", "sewn_tee"], ["head_e", "knit", "waist"]),
    "off2": (["trousers", "boots", "gloves", "sewn_tee"], ["head_b", "rig_tee", "waist"]),
    "off3": (["trousers", "boots", "gloves", "sewn_tee"], ["head_d", "belt_tee"]),
}
HEADS = "abcdefghijk"
