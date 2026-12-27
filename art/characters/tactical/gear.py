"""What the men wear over their clothes: helmets, caps, goggles, scarves, webbing, pouches, packs. Each is a Piece: a distance field, its paint, the
bones that carry it and how many triangles it may have; a Head is a mesh with a picture.

`squad()` and `enemy()` give every piece of an army by name; WEARS says which man wears which. Paint says of every point how much of it is dyed in
the army's print (1) or its plain webbing colour (.5), and how much dust it takes: the game mixes those (soldier.gdshader).
"""
import numpy as np

import rig as R
from sdf import *  # noqa: F401,F403
from sdf import V, axes, bands, body, jacketf, box, cap, cut, cyl, edge, ell, fbm, grad, groove, headf, join, loc, meet, noise, norm, skin, sup

B = R.B


class Piece:
    def __init__(self, f, lo, hi, paint, bones, tris, step=.004, cloth=False, field=None, layer=3, covers=None):
        self.f, self.lo, self.hi, self.paint, self.bones, self.tris, self.step, self.cloth = f, V(*lo), V(*hi), paint, bones, tris, step, cloth
        self.under = field or body                                                  # what it is worn on: the side turned to that is never seen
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


def helmet(high, covered, mount=True, rails=False):
    rad = V(.1205, .1310, .1455) + (.003 if covered else 0)

    def f(p):
        q = p - HEAD; y = q[:, 1]; a = turn(q); d = sup(q, rad, 2.12); low = rim(a, high)
        flare = .0065 * np.clip(1 - (y - low) / .030, 0, 1) ** 2; d = d - flare                                       # it opens a little at the edge
        if covered: d = d - .0022 * fbm(p, .045) - .0030 * np.clip(1 - np.abs(y - low - .034) / .010, 0, 1) ** .5 + .0016 * groove(np.abs(q[:, 0]) - .050 - .10 * q[:, 1], .003) * (y > .05)
        d = meet(d, low - y, .004)                                   # filled: its lining is as good as solid from below
        if mount: d = join(d, meet(box(q - V(0, .040, -rad[2] + .010), (.019, .020, .020), .005), sup(q, rad + .008, 2.12), .002), .002)
        if rails:
            x = np.abs(q[:, 0]); d = join(d, meet(box(np.stack([x - rad[0] + .002, y - .022 + .10 * q[:, 2], q[:, 2] - .004], 1), (.012, .0085, .062), .004), sup(q, rad + .0085, 2.12), .002), .002); d = d + .002 * bands(q[:, 2], .016, .004) * (x > rad[0] - .001) * (np.abs(y - .022) < .02)
        return d

    def hard(p, n): q = p - HEAD; x = np.abs(q[:, 0]); return np.maximum((x < .0195) * (np.abs(q[:, 1] - .040) < .0205) * (sup(q, rad, 2.12) > .0016) * mount, rails * (x > .1) * (np.abs(q[:, 1] - .022 + .10 * q[:, 2]) < .009) * (np.abs(q[:, 2] - .004) < .063)) * 1. * (q[:, 2] < .1)
    def lining(p, n): q = p - HEAD; return np.maximum(hard(p, n), step(-.45 - n[:, 1], .1) * (sup(q, rad, 2.12) < -.0035))
    if covered:
        base = stuff(1., dust=.30, seams=lambda p, n: groove(np.abs(p[:, 0]) - .050 - .10 * (p[:, 1] - HEAD[1]), .002) * (p[:, 1] > HEAD[1] + .05), dark=lining)

        def paint(p, n, g):
            c = base(p, n, g); q = p - HEAD; k = np.clip(1 - np.abs(q[:, 1] - rim(turn(q), high) - .034) / .009, 0, 1) > .15; c["dye"] = np.where(k & (c["dye"] > .9), .5, c["dye"]); c["rgb"] = c["rgb"] * np.where(k, .80, 1)[:, None]; return c           # the band that holds the cover
    else: paint = coat((.5, .5, .5), rough=.80, dye=.5, dark=lining, wearing=.8)
    return Piece(f, HEAD - V(.17, .13, .19), HEAD + V(.17, .17, .19), paint, {"Head": 1}, 1500, .0035, field=headf, covers=lambda p: (sup(p - HEAD, rad, 2.12) < 0) & (p[:, 1] - HEAD[1] > rim(turn(p - HEAD), high) + .018))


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


def scarf(high=False):
    """A square of cloth wound twice round his neck and tucked in."""
    def f(p):
        d = 9.
        for i, (y, r, k, tip) in enumerate(((1.572, .088, .030, .20), (1.606, .080, .028, -.16), (1.590, .092, .024, .32))):
            q = p - V(0, y, -.022); q = np.stack([q[:, 0], q[:, 1] + tip * q[:, 2] + .012 * np.sin(2.0 * np.arctan2(q[:, 0], q[:, 2]) + i * 2), q[:, 2]], 1); d = join(d, np.hypot(np.hypot(q[:, 0], q[:, 2] / 1.08) - r, q[:, 1]) - k, .012)
        q = p - V(.012, 1.535, -.118); d = join(d, box(q, (.060, .050, .012), .012), .03)
        if high: d = join(d, meet(skin(headf(p) - .010, .014), np.abs(p[:, 1] - 1.675) - .045, .01), .016)
        t = np.arctan2(p[:, 0], -p[:, 2]); k = noise(np.stack([np.sin(t) * .10, p[:, 1] * 2.6 + .018 * np.sin(2 * t + 1), np.cos(t) * .10], 1), .052); return d - .0050 * (1 - 1.3 * np.abs(k)) - .0020 * fbm(p, .03)
    return Piece(f, (-.155, 1.47, -.19), (.155, 1.735, .13), stuff(.5, shade=.92, dust=.25), lambda p: head_and_neck(p - V(0, .012, 0)), 1500, .0042, cloth=True, field=headf, covers=lambda p: p[:, 1] < (1.600 if not high else 1.665))


def goggles(up=False):
    """Against dust: a soft frame round one curved glass, on a broad band. Over his eyes, or pushed up on the helmet."""
    T = V(0, -.028, -.118) if not up else V(0, .072, -.108); A = axes((0, 0, -1)) if not up else axes((0, .62, -1))
    on = (lambda p: headf(p)) if not up else (lambda p: sup(p - HEAD, V(.1240, .1340, .1490), 2.12))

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
    """The soft peaked cap: a flat crown on an upright band."""
    def f(p):
        q = p - HEAD - V(0, .004, .0); x, y, z = q.T; r = np.hypot(x / .0985, (z + .002) / .1255); d = np.maximum((r - 1 + .05 * np.clip(y - .03, 0, 1) / .05) * .100, np.maximum(-y + .005 + .10 * z, y - .099 - .10 * z + 2.0 * x ** 2)); d = meet(d, y - .105, .012) - .0022 * fbm(p, .04)
        bill = np.abs(y - .010 - .30 * (z + .115) + 2.6 * x ** 2) - .0026; bill = meet(bill, (np.hypot(x / .086, (z + .100) / .100) - 1) * .09, .002); return join(d, np.maximum(bill, z + .088), .004)
    return Piece(f, HEAD - V(.14, .07, .23), HEAD + V(.14, .135, .16), stuff(1., dust=.2, seams=lambda p, n: groove(p[:, 1] - HEAD[1] - .040 - .06 * (p[:, 2] - HEAD[2]), .0022)), {"Head": 1}, 900, .0034, field=headf, covers=lambda p: p[:, 1] - HEAD[1] > .026 + .10 * (p[:, 2] - HEAD[2]))


def beret():
    """Felt, pulled down over his right ear, a band of leather and a small dull badge over the left eye."""
    def f(p):
        q = p - HEAD; x, y, z = q.T; band = meet(skin(headf(p) - .004, .008), np.abs(y - .012 - .10 * z) - .010, .003)
        crown = sup(q - V(.004, .006, .004), (.0985, .108, .1300), 2.1); a = np.array([[np.cos(.62), -np.sin(.62), 0], [np.sin(.62), np.cos(.62), 0], [0, 0, 1]]); flop = ell((q - V(.066, .056, .004)) @ a.T, (.078, .024, .112)); d = join(crown, flop, .045) - .0022 * fbm(p, .05) - .003 * within(np.abs(y - .030 - .10 * z), 0, .010) * (np.abs(x) > 9); d = meet(d, -y + .012 + .10 * z, .005); return join(d, band, .004)

    def paint(p, n, g):
        c = stuff(0, rgb=(.120, .130, .105), rough=.97, dust=.1)(p, n, g); q = p - HEAD; k = (np.abs(q[:, 1] - .012 - .10 * q[:, 2]) < .0095) & (headf(p) < .0095); c["rgb"] = np.where(k[:, None], V(.05, .047, .043), c["rgb"]); c["rough"] = np.where(k, .5, c["rough"])
        b = (np.hypot(q[:, 0] + .035, q[:, 1] - .038) < .013) & (q[:, 2] < -.08); c["rgb"] = np.where(b[:, None], V(.38, .36, .30), c["rgb"]); c["metal"] = np.where(b, .8, c["metal"]); c["rough"] = np.where(b, .45, c["rough"]); return c
    return Piece(f, HEAD - V(.17, .06, .18), HEAD + V(.20, .15, .18), paint, {"Head": 1}, 900, .0036, field=headf)


# ---- on the body: found on his clothes, not guessed --------------------------------------------------------------------
def on(x, y, way, off=0., f=body):
    """The point on his clothes met from outside along `way` (a level direction) at this height, and the way out there."""
    d = norm(V(way[0], 0, way[1])); t = np.linspace(.40, 0, 1201); p = V(x, y, 0) + d * t[:, None]; i = np.argmax(f(p) < off); q = p[i]; n = grad(f, q[None], .012)[0]; n[1] = 0; return q, norm(n)


def pouch(at, out, half, flap=True, r=.008, tilt=0.):
    """A soft box standing on that place, its flap down over the front."""
    A = axes(out); h = V(*half); c = at + out * (h[2] - .004)
    if tilt: k = np.array([[np.cos(tilt), np.sin(tilt), 0], [-np.sin(tilt), np.cos(tilt), 0], [0, 0, 1]]); A = k @ A

    def f(p):
        q = loc(p, c, A); d = box(q, h, r) - .0018 * fbm(p, .03)
        if flap: d = join(d, meet(box(q - V(0, h[1] * .55, .0025), (h[0] + .0015, h[1] * .52, h[2] + .001), r), -(q[:, 2] + h[2] * .3)), .001); d = join(d, box(q - V(0, h[1] * .06, h[2] + .002), (.0095, h[1] * .28, .0028), .002), .001)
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
        if army not in _worn: s = np.load(f"{R.CACHE}/shell_{army}.npz"); k = np.abs(s["v"][:, 0]) < .26; _worn[army] = cKDTree(s["v"][k][::3]), s["w"][k][::3]
        tree, w = _worn[army]; k = tree.query(p, k=60)[1]; o = w[k].mean(1); arm = [B[n + s] for n in ("UpperArm", "LowerArm", "Hand", "Fingers") for s in "LR"]; o[:, B["Chest"]] += o[:, arm].sum(1); o[:, arm] = 0; return o / o.sum(1, keepdims=True)
    return bones


CLOTH = dict(enemy=(jacketf, 0.), off=(body, .004))              # what an army's webbing lies on, and how far that is from what is measured


def rig_(army="enemy"):
    """Chest webbing: four magazine pouches on a broad belt, straps over both shoulders crossing on his back."""
    F, HANGS = CLOTH[army]
    M = [pouch(*on(x, 1.235, w, HANGS, F), (.0365, .070, .0195)) for x, w in ((-.040, (0, -1)), (.040, (0, -1)), (-.112, (-.45, -1)), (.112, (.45, -1)))]; M += [pouch(*on(0, 1.225, (s, -.10), HANGS, F), (.040, .052, .026)) for s in (1, -1)]; bags = several(M)

    def f(p):
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; d = strap(p, np.abs(y - 1.225), .050 - .025 * step(z - .02, .04), .006, HANGS + .003, F); up = (y > 1.20); front = x - .144 + .19 * (1.45 - np.minimum(y, 1.45))
        d = join(d, np.where(up & (z < .02), strap(p, np.abs(front), .021, .008, HANGS + .004, F), .05), .001); cross = x - .012 - .405 * np.maximum(y - 1.275, 0); d = join(d, np.where(up & (z >= -.01), strap(p, np.abs(cross), .021, .008, HANGS + .004, F), .05), .001); d = meet(d, y - 1.655)
        return join(d, bags(p), .002)
    return Piece(f, (-.29, 1.14, -.27), (.29, 1.67, .22), stuff(.5, dust=.35, seams=lambda p, n: np.maximum(groove(np.abs(p[:, 0]) - .076, .003) * (p[:, 2] < -.05), 0)), as_cloth(army), 2500, .0040, field=F)


def belt(army="enemy"):
    """A web belt with a bottle, two pouches and a rolled jacket behind."""
    F, HANGS = CLOTH[army]; y0 = 1.035; M = [pouch(*on(0, y0 - .045, (s * 1., k), HANGS - .004, F), h, r=rr) for s, k, h, rr in ((1, .30, (.048, .078, .038), .030), (-1, .15, (.046, .062, .030), .012), (-1, -.62, (.030, .050, .018), .008), (1, -.62, (.030, .050, .018), .008))]; bags = several(M); q0, n0 = on(0, y0 - .040, (0, 1), HANGS, F)

    def f(p):
        d = strap(p, np.abs(p[:, 1] - y0 - .03 * p[:, 2]), .026, .006, HANGS + .009, F); d = join(d, bags(p), .002); d = join(d, box(p - q0 - V(0, 0, .036), (.105, .050, .038), .030) - .003 * fbm(p, .05), .003); return join(d, box(p - on(0, y0, (0, -1), HANGS, F)[0] - V(0, -.004, -.008), (.024, .020, .006), .003), .001)
    return Piece(f, (-.29, .88, -.26), (.29, 1.09, .25), stuff(.5, shade=.95, dust=.4), as_cloth(army), 1700, .0042, field=F)


def ruck(y=1.345, half=(.135, .190, .070), back=body, gap=0.):
    """A small pack: a lid, one pocket, straps pulled tight round it."""
    h = V(*half); c = V(0, y, on(0, y, (0, 1), 0., back)[0][2] + h[2] - .004 + gap)

    def f(p):
        q = p - c; x, yy, z = q.T; bulge = .012 * (1 - (x / h[0]) ** 2) * (1 - (yy / h[1]) ** 2) * (z > 0); d = box(q, h, .034) - bulge - .0045 * fbm(p, .07); d = join(d, box(q - V(0, h[1] * .72, .006), (h[0] * 1.0, h[1] * .30, h[2] * 1.02), .028) - .003 * fbm(p, .05), .003)
        d = join(d, box(q - V(0, -h[1] * .38, h[2]), (h[0] * .70, h[1] * .46, .026), .018) - .003 * fbm(p, .04), .006); d = join(d, box(q - V(0, h[1] * 1.0, -.035), (.022, .014, .006), .004), .003)
        for s in (1, -1): d = join(d, skin(box(q, h + .002, .034) - bulge - .001, .006) + 0 * z + np.maximum(np.abs(x - s * h[0] * .55) - .0105, 0), .001); d = join(d, box(q - V(s * (h[0] + .010), -h[1] * .45, 0), (.022, h[1] * .42, h[2] * .62), .016), .005)
        return d
    return Piece(f, c - h - V(.05, .03, .035), c + h + V(.05, .05, .06), stuff(.5, shade=.97, dust=.45, seams=lambda p, n: np.maximum(groove(np.abs(p[:, 0] - c[0]) - h[0] * .69, .003), groove(p[:, 1] - c[1] - h[1] * .44, .003)) * (p[:, 2] > c[2])), {"Chest": 1}, 1300, .0050)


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


def squad():
    """Plate carriers over a combat shirt, the helmet cut high for a headset."""
    return {"helmet": helmet(True, False, rails=True), "helmet_covered": helmet(True, True, rails=True), "straps": straps(), "headset": headset(), "balaclava": balaclava(), "gaiter": balaclava(True), "scarf": scarf(), "goggles": goggles(), "goggles_up": goggles(True),
            "glasses": glasses(), "field_cap": field_cap(), "radio": radio(-.150, 1.395, body), "head_a": Head("a"), "head_b": Head("b"), "head_c": Head("c")}


def enemy():
    """Belt and chest webbing over a field jacket, the older helmet that covers the ears, under a cloth cover."""
    return {"helmet": helmet(False, True, mount=False), "helmet_bare": helmet(False, False), "straps": straps(), "balaclava": balaclava(), "gaiter": balaclava(True), "scarf": scarf(), "scarf_high": scarf(True), "goggles": goggles(), "goggles_up": goggles(True),
            "glasses": glasses(), "field_cap": field_cap(), "beret": beret(), "rig": rig_(), "belt": belt(), "ruck": ruck(back=jacketf), "radio": radio(-.13, 1.40), "head_d": Head("d"), "head_e": Head("e"), "head_f": Head("f")}


def off():
    """Theirs, off duty: a T-shirt, and what they had time to pick up."""
    return {"head_d": Head("d"), "head_e": Head("e"), "head_f": Head("f"), "field_cap": field_cap(), "belt": belt("off"), "rig": rig_("off"), "waist": waistband("off")}


KIT = ["rig", "belt"]
WEARS = {
    "squad": {
        "a1": ["head_a", "helmet", "straps", "headset", "glasses"],
        "a2": ["head_b", "helmet_covered", "straps", "headset", "goggles_up"],
        "a3": ["head_c", "helmet_covered", "straps", "headset", "gaiter", "goggles", "radio"],
        "a4": ["head_a", "helmet", "straps", "headset", "scarf", "gaiter", "glasses"],
        "a5": ["head_b", "helmet", "straps", "headset", "scarf", "goggles_up", "radio"],
        "a6": ["head_c", "helmet_covered", "straps", "headset", "scarf"],
    },
    "enemy": {
        "b1": ["head_d", "helmet", "straps", "scarf"] + KIT,
        "b2": ["head_e", "helmet", "straps", "goggles_up", "gaiter"] + KIT + ["ruck"],
        "b3": ["head_f", "helmet_bare", "straps", "scarf_high"] + KIT,
        "b4": ["head_d", "helmet", "straps", "balaclava", "goggles"] + KIT + ["ruck", "radio"],
        "b5": ["head_e", "helmet_bare", "straps", "glasses"] + KIT + ["radio"],
        "b6": ["head_f", "helmet", "straps", "goggles_up", "scarf"] + KIT,
        "officer": ["head_d", "beret", "belt", "radio"],
    },
    "off": {"off1": ["head_e", "waist"], "off2": ["head_f", "rig", "waist"], "off3": ["head_d", "belt"]},
}
