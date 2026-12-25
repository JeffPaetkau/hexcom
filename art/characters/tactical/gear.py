"""The helmets, plates and packs. Each is a Piece: a distance field, its paint, the bones that carry it and how many triangles it may have.

`squad()` and `enemy()` give every piece of a faction by name; WEARS says which man wears which. Accent paint and light are kept as masks, so
the game can choose their colour.
"""
import numpy as np

import rig as R
from sdf import *  # noqa: F401,F403
from sdf import V, axes, bands, body, box, cap, cut, cyl, edge, ell, fbm, groove, join, loc, meet, noise, norm, skin, sup

B = R.B


class Piece:
    def __init__(self, f, lo, hi, paint, bones, tris, step=.004, cloth=False):
        self.f, self.lo, self.hi, self.paint, self.bones, self.tris, self.step, self.cloth = f, V(*lo), V(*hi), paint, bones, tris, step, cloth

    def weights(self, p):
        if callable(self.bones): return self.bones(p)
        w = np.zeros((len(p), 23), np.float32)
        for b, x in self.bones.items(): w[:, B[b]] = x
        return w


def coat(rgb, rough=.55, metal=0., wear=(.45, .44, .42), wearing=1., dirt=1., lines=None, accent=None, light=None, dark=None):
    """Paint over a hard part: worn to a lighter base at the edges, dirt in the corners, `accent`, `light` and `dark` are masks from (p, n)."""
    def paint(p, n, f):
        e = edge(f, p); g = fbm(p, .03); fine = noise(p, .006)
        c = np.tile(V(*rgb), (len(p), 1)) * (1 + .06 * fbm(p, .09)[:, None] + .025 * fine[:, None])
        ro = np.full(len(p), rough) + .05 * g; me = np.full(len(p), metal)
        ac = np.clip(accent(p, n), 0, 1) if accent else np.zeros(len(p)); li = np.clip(light(p, n), 0, 1) if light else np.zeros(len(p))
        da = np.clip(dark(p, n), 0, 1) if dark else np.zeros(len(p))
        c = c * (1 - da[:, None]) + V(.035, .037, .042) * da[:, None]; ro = ro * (1 - da) + .42 * da
        w = np.clip((e - .10 + .055 * g + .03 * fine) * 9, 0, 1) * wearing * (1 - li) * .75
        c = c * (1 - w[:, None]) + V(*wear) * w[:, None]; ro = ro * (1 - w) + .38 * w; me = me * (1 - w) + .55 * w; ac = ac * (1 - w * .9)
        d = np.clip((-e - .03 + .03 * g) * 5, 0, 1) * dirt * .55 + np.clip(g * .5 - .45, 0, 1) * .22 * dirt
        c = c * (1 - d[:, None]) + V(.06, .052, .042) * d[:, None]; ro = ro * (1 - d) + .85 * d; ac = ac * (1 - d)
        return dict(rgb=np.clip(c, 0, 1), rough=np.clip(ro, .15, 1), metal=np.clip(me, 0, 1), accent=ac, light=li)
    return paint


def weave(rgb, rough=.9):
    def paint(p, n, f):
        g = fbm(p, .05); e = edge(f, p, .012); w = np.sin(p[:, 1] * 2100) * np.sin((p[:, 0] + p[:, 2]) * 2100)
        c = np.tile(V(*rgb), (len(p), 1)) * (1 + .13 * g + .5 * np.clip(e, -.45, .35) + .05 * w)[:, None]
        return dict(rgb=np.clip(c, 0, 1), rough=np.full(len(p), rough), metal=np.zeros(len(p)), accent=np.zeros(len(p)), light=np.zeros(len(p)))
    return paint


def step(x, w=.0015): return np.clip(.5 + x / w, 0, 1)          # 1 where x > 0
def within(x, a, b): return step(x - a) * step(b - x)


# ---- shared places ---------------------------------------------------------------------------------------------------
def arm(s):
    """Shoulder joint and the plate's axes at rest: outward, ahead, down the arm."""
    J = R.REST[B["UpperArmR"]] * V(s, 1, 1); a = norm((R.REST[B["LowerArmR"]] - R.REST[B["UpperArmR"]]) * V(s, 1, 1)); f = V(0, 0, -1)
    f = norm(f - a * (f @ a)); o = norm(np.cross(f, a)) * (1 if s > 0 else -1); o = o if o[1] > 0 else -o
    return J, np.stack([o, f, a])


def limb(top, bottom, s):
    a, b = R.REST[B[top]] * V(s, 1, 1), R.REST[B[bottom]] * V(s, 1, 1); d = norm(b - a); f = V(0, 0, -1); f = norm(f - d * (f @ d)); o = np.cross(f, d); o = o * np.sign(o[0]) * s
    return a, np.stack([o, f, d]), np.linalg.norm(b - a)


_skin = np.load(f"{R.CACHE}/shell_enemy.npz")["v"].astype(float)[::3]


def hull(p, planes, k=.010):
    """Inside of a set of (normal, distance) planes, their edges rounded."""
    d = np.stack([p @ n - h for n, h in planes]); m = d.max(0); return m + k * np.log(np.exp((d - m) / k).sum(0)) * .5


def fit(pick, normals, clear, share=99.6):
    """Planes with these normals pushed out until they clear the picked part of his clothes."""
    q = _skin[pick(_skin)]; return [(norm(V(*n)), np.percentile(q @ norm(V(*n)), share) + clear) for n in normals]


def side(s): return "R" if s > 0 else "L"


def pauldron(s, size, thick, down, stripes, paint, tris, tiers=1, weight=.55, lamp=False):
    """A faceted cap: `size` is how far it stands out from the joint outward, ahead and behind, and down the arm."""
    J, A = arm(s); O, F, D = size
    P = [((1, 0, 0), O), ((.80, .60, 0), .93 * np.hypot(.80 * O, .60 * F)), ((.80, -.60, 0), .93 * np.hypot(.80 * O, .60 * F)), ((0, 1, 0), F), ((0, -1, 0), F), ((.74, 0, -.67), .86 * np.hypot(.74 * O, .67 * D)), ((.30, .40, -.86), .95 * D), ((.30, -.40, -.86), .95 * D), ((.93, 0, .37), .96 * np.hypot(.93 * O, .37 * D))]
    P = [(norm(V(*n)), h) for n, h in P]

    def f(p):
        q = loc(p, J, A); u = q - V(0, 0, down); d = hull(u, P); a = u[:, 2]
        d = d - .004 * step(F * .52 - np.abs(u[:, 1]), .004) * within(a, -D * .55, D * .62) - .003 * within(a, D * .74, D * 2)         # a raised middle and a rolled lower edge
        def shell(d, t): return np.maximum(d, -(d + t))
        keep = -(q[:, 0] + .006 + .20 * np.maximum(a, 0)); up = meet(meet(shell(d, thick), keep, .004), a - D, .004)
        if tiers > 1:
            d2 = hull(u, [(n, h - .012) for n, h in P]); low = meet(meet(shell(d2, thick), keep - .006, .004), a - D * 1.42, .004); up = join(up, meet(low, D * .7 - a, .003))
        return up

    def mask(p, n):
        q = loc(p, J, A); return stripes(q) * step((n @ A[0]) + .1, .1)
    def lit(p, n):
        # a bar on the upper slope, seen from above
        q = loc(p, J, A); u = q - V(0, 0, down); return within(u[:, 2], -D * .52, -D * .36) * (np.abs(u[:, 1]) < F * .36) * step(n @ A[0] - .2, .1)
    c = J + A[2] * down; r = max(size) * 1.85
    return Piece(f, c - r, c + r, paint(mask, lit) if lamp else paint(mask), {"UpperArm" + side(s): weight, "Clavicle" + side(s): 1 - weight}, tris)


def plate(centre, half, off, thick, bones, paint, tris, A=None, r=.02, extra=None, step=.004, pad=.05):
    """A plate that follows his body at `off` metres outside it, inside a rounded box."""
    def f(p):
        q = loc(p, centre, A); d = meet(skin(body(p) - off, thick), box(q, half, r), .007)
        return extra(p, q, d) if extra else d
    h = np.linalg.norm(half) if A is not None else np.asarray(half)
    return Piece(f, V(*centre) - h - pad * 0 - .01, V(*centre) + h + .01, paint, bones, tris, step)


HEAD = V(0, 1.795, -.052)
GREY, SAND, DARK = (.84, .85, .855), (.58, .56, .51), (.075, .078, .085)      # ours: pale plates over grey-tan cloth, seen from 40 m


# ---- ours ------------------------------------------------------------------------------------------------------------
def our_helmet(kind):
    big = kind == "gunner"; rad = V(.121, .130, .149) if big else V(.114, .124, .143)

    def f(p):
        q = p - HEAD; x = np.abs(q[:, 0]); y, z = q[:, 1], q[:, 2]
        d = sup(q, rad, 2.25)
        # open at the face, down over the ears and the neck
        low = np.where(z < -.03, -.012 - .0 * z, -.012 - np.clip((z + .03) / .05, 0, 1) * (.085 if big else .070))
        d = meet(d, low - y, .008)
        d = d + .0035 * groove(x - .046, .0028) * (y > .02) + .003 * groove(z + .015, .0028) * (y > .02)
        ridge = box(q - V(0, rad[1] * .60, .012), (.019, rad[1] * .47, rad[2] * .80), .008); d = join(d, ridge, .006)
        brow = box(q - V(0, .018, -rad[2] + .012), (.088, .013, .020), .008); d = join(d, meet(brow, sup(q, rad + .009, 2.25)), .006)
        # visor
        vis = meet(meet(skin(sup(q - V(0, -.012, -.004), (.108, .124, .150), 2.5), .006), box(q - V(0, -.026, -.115), (.110, .036 if kind != "scout" else .044, .085), .016), .004), z + .050); d = join(d, vis)
        cup = cyl(loc(p, HEAD + V(0, -.030, .008), np.eye(3)[[2, 1, 0]]) * V(1, 1, 0) + np.stack([0 * x, 0 * x, x - .106], 1), .040 if big else .034, .018); d = join(d, cup, .005)
        if kind == "scout": d = join(d, box(np.stack([x - .092, y - .040, z + .062], 1), (.012, .015, .034), .005), .004)
        if big: d = join(d, box(np.stack([x - .062, y + .070, z + .118], 1), (.030, .024, .030), .012), .010)
        if kind == "marksman": d = join(d, cyl(loc(p, HEAD + V(.052, .000, -.170)), .021, .036), .004)
        return d

    def light(p, n):
        q = p - HEAD; x = np.abs(q[:, 0]); m = within(q[:, 1], -.0640, -.0565) * step(-q[:, 2] - .075) * (kind != "scout")
        m = np.maximum(m, within(x, .1215 if not big else .1215, .130) * (np.hypot(q[:, 1] + .030, q[:, 2] - .008) < .012))
        if kind == "marksman": m = np.maximum(m, (np.hypot(q[:, 0] - .052, q[:, 1]) < .015) * (q[:, 2] < -.200))
        if kind == "scout": m = np.maximum(m, (np.hypot(x - .092, q[:, 1] - .040) < .010) * (q[:, 2] < -.090))
        return m * 1.

    def dark(p, n):
        q = p - HEAD; return step(-q[:, 2] - .052) * within(q[:, 1], -.080, .012) * step(.118 - np.abs(q[:, 0])) * 1.

    def accent(p, n):
        q = p - HEAD
        if kind == "scout": return step(q[:, 1] - .050) * 1.                      # his whole crown: seen from above it is what tells him from the others
        return within(np.abs(q[:, 0]), -.01, .030) * step(q[:, 1] - .045) * within(q[:, 2], -.2, .2)
    return Piece(f, HEAD - .22, HEAD + .20, coat(GREY, light=light, dark=dark, accent=accent, **OURS), {"Head": 1}, 1500, .0035)


def hair():
    """The leader goes bareheaded: short hair and a headset."""
    def f(p):
        q = p - V(0, 1.803, -.052); x, y, z = q.T; d = ell(q, (.0865, .101, .124)) + .004 * noise(p * V(1, .6, 1), .012) + .003 * noise(p, .025, 1)
        line = np.where(z < -.03, .052 - .10 * (np.abs(x) / .08) ** 2 * .35, np.where(z < .03, .052 - (z + .03) * 1.6, -.044 - (z - .03) * .4))
        return meet(d, line - y, .004)

    def paint(p, n, f):
        g = noise(p * V(1, .35, 1), .006); c = np.tile(V(.085, .055, .036), (len(p), 1)) * (1 + .35 * g[:, None]); o = np.zeros(len(p))
        return dict(rgb=np.clip(c, 0, 1), rough=np.full(len(p), .62), metal=o, accent=o, light=o)
    return Piece(f, (-.13, 1.72, -.20), (.13, 1.93, .11), paint, {"Head": 1}, 700, .0035)


def headset():
    def f(p):
        q = p - HEAD; x = np.abs(q[:, 0]); d = 9.
        for s in (1, -1): d = join(d, cyl(np.stack([q[:, 2] - .012, q[:, 1] + .022, q[:, 0] - s * .098], 1), .034, .017), 0)
        band = meet(skin(ell(q - V(0, .004, 0), (.103, .116, .13)), .009), np.abs(q[:, 2] - .012) - .012); d = join(d, meet(band, -q[:, 1] - .02), .003)
        return join(d, cap(p, HEAD + V(-.098, -.040, -.005), HEAD + V(-.045, -.088, -.110), .0055), .004)

    def light(p, n):
        q = p - HEAD; return (np.hypot(q[:, 1] + .022, q[:, 2] - .012) < .013) * (np.abs(q[:, 0]) > .112) * 1.
    return Piece(f, HEAD - .16, HEAD + .16, coat(DARK, light=light, wear=(.25, .25, .26)), {"Head": 1}, 500, .0035)


def hood():
    """The marksman's: cloth over the helmet and a short shawl on the shoulders."""
    def f(p):
        q = p - HEAD; x, y, z = q.T
        d = ell(q - V(0, .000, .014), (.127, .136, .162)); d = join(d, ell(q - V(0, .045, .085), (.055, .070, .075)), .05); d = join(d, ell(q - V(0, -.185, .045), (.165, .075, .135)), .05)
        d = d + .005 * noise(p * V(1, .5, 1), .05)
        face = ell(q - V(0, -.040, -.165), (.112, .125, .150)); d = cut(skin(d, .011), face, .008); return meet(d, -(y + .235 - .25 * np.abs(x) * 0), .004)
    base = weave((.47, .455, .41))

    def w(p):
        o = np.zeros((len(p), 23), np.float32); t = np.clip((p[:, 1] - 1.60) / .08, 0, 1); o[:, B["Head"]] = t; o[:, B["Chest"]] = 1 - t; return o
    return Piece(f, HEAD - V(.25, .30, .30), HEAD + V(.25, .20, .30), base, w, 1000, .005, cloth=True)


OURS = dict(rough=.60, wear=(.50, .49, .47), wearing=.7, dirt=.7)
def our_plate_paint(mask): return coat(GREY, accent=mask, **OURS)


def pack(kind):
    if kind == "leader": c, h = V(0, 1.375, .245), V(.125, .145, .062)
    elif kind == "scout": c, h = V(0, 1.43, .200), V(.070, .080, .030)
    elif kind == "gunner": c, h = V(0, 1.370, .290), V(.205, .225, .110)
    else: c, h = V(0, 1.36, .240), V(.105, .185, .058)

    def f(p):
        q = p - c; x, y, z = q.T; ax = np.abs(x); d = box(q, h, .022)
        d = d + .004 * groove(ax - h[0] * .62, .003) * (z > 0) + .004 * groove(y - h[1] * .45, .003) * (z > 0)
        d = join(d, box(q - V(0, -.01, -h[2]), (h[0] * .8, h[1] * .85, .035), .012), .008)
        if kind == "leader":
            d = join(d, box(q - V(0, .03, h[2]), (.052, .080, .014), .006), .003)
            d = join(d, cyl(loc(p, c + V(.098, h[1] + .02, .01), axes((0, 1, 0), (0, 0, 1))), .013, .05), .003); d = join(d, cap(p, c + V(.098, h[1], .01), c + V(.112, h[1] + .42, .035), .0045), .003)
        if kind == "scout": d = join(d, box(q - V(0, 0, h[2]), (.028, .070, .010), .005), .003)
        if kind == "gunner":
            for s in (1, -1): d = join(d, cyl(loc(p, c + V(s * .118, .02, h[2] + .012), axes((0, 1, 0), (0, 0, 1))), .062, .185, .014), .004)
            d = join(d, cyl(loc(p, c + V(.235, -.135, -.09), axes((1, 0, 0))), .098, .050, .014), .006)
            d = join(d, box(q - V(0, h[1] + .012, .0), (.10, .020, .055), .010), .005)
        if kind == "marksman":
            d = join(d, cyl(loc(p, c + V(0, -h[1] - .045, .005), axes((1, 0, 0))), .058, .185, .015) + .0025 * bands(x, .055, .006), .004)
            d = join(d, box(q - V(0, .06, h[2]), (.060, .070, .016), .008), .003)
        return d

    def light(p, n):
        q = p - c; x, y, z = q.T; b = z > h[2] - .002
        if kind == "leader": return b * within(np.abs(x), -.01, .034) * within(y, -.045, .095) * (1 - .0 * x)
        if kind == "scout": return b * within(np.abs(x), -.01, .016) * within(y, -.052, .052)
        if kind == "gunner":
            m = 0
            for s in (1, -1): m = np.maximum(m, (np.hypot(x - s * .118, z - h[2] - .012) < .070) * (np.maximum(groove(y - .12, .016), groove(y + .07, .016)) > .2) * (z > h[2]))
            return m * 1.
        return b * within(np.abs(x), -.01, .040) * within(y, .035, .065)

    def accent(p, n):
        q = p - c; return within(q[:, 1], h[1] * .60, h[1] * .98) * (kind != "marksman") * ((n[:, 2] > .3) | (np.abs(n[:, 0]) > .5))
    col = {"marksman": SAND}.get(kind, GREY)
    m = .08 if kind == "gunner" else .03
    return Piece(f, c - h - V(.10, .12, .08), c + h + V(.10, .46 if kind == "leader" else .05, .09 + m), coat(col, light=light, accent=accent, **OURS), {"Chest": 1}, {"gunner": 1500, "leader": 900}.get(kind, 750), .004)


def lines(*spans):
    return lambda q: np.clip(sum(within(q[:, 2], a, b) for a, b in spans), 0, 1)


def squad():
    out = {}
    for s in (1, -1):
        out["cap" + side(s)] = pauldron(s, (.104, .094, .078), .014, .018, lines((.018, .068)), our_plate_paint, 520)
        out["bigcap" + side(s)] = pauldron(s, (.134, .128, .094), .020, .012, lines((.012, .070)), our_plate_paint, 800, tiers=2)
        out["smallcap" + side(s)] = pauldron(s, (.090, .074, .054), .012, .012, lines((.006, .048)), our_plate_paint, 380)
    for k in ("scout", "gunner", "marksman"): out["helmet_" + k] = our_helmet(k)
    out["helmet_leader"] = headset(); out["hair"] = hair(); out["hood"] = hood(); out["cape_marksman"] = cape(True)
    for k in ("leader", "scout", "gunner", "marksman"): out["pack_" + k] = pack(k)
    return out


# ---- theirs ----------------------------------------------------------------------------------------------------------
COAL, IRON, RUST = (.092, .092, .098), (.125, .124, .13), (.50, .17, .05)


def FLAT(rad): return [(norm(V(*n)), np.sqrt((norm(V(*n)) ** 2 * rad ** 2).sum()) - .004) for n in ((1, 0, 0), (-1, 0, 0), (.7, .75, 0), (-.7, .75, 0), (0, .8, -.6), (0, .7, .7), (.75, 0, -.66), (-.75, 0, -.66), (0, 0, 1))]


def their_helmet(kind):
    heavy = kind == "heavy"; k = 1.10 if heavy else 1.; rad = V(.119, .134, .150) * k

    def f(p):
        q = (p - HEAD) ; x = np.abs(q[:, 0]); y, z = q[:, 1], q[:, 2]
        d = sup(q, rad, 2.35); d = meet(d, hull(q, FLAT(rad), .006), .004); jaw = box(loc(p, HEAD + V(0, -.100, -.068), axes((0, .20, 1))), V(.082, .066, .092) * k, .034); d = join(d, jaw, .035)
        # cheeks run to an edge
        d = join(d, box(np.stack([x - .080 * k, y + .070, z + .070], 1) @ np.array([[.94, 0, .34], [0, 1, 0], [-.34, 0, .94]]).T, (.020, .050, .062), .010), .012)
        slot = np.abs(y + .012 + .16 * x) - (.0205 if kind != "watch" else .031); slot = np.maximum(slot, z + .035); d = cut(d, np.maximum(slot, -(d + .010)), .003)
        ridge = box(q - V(0, rad[1] * .62, .02), (.013, rad[1] * .50, rad[2] * .88), .005); d = join(d, ridge, .004)
        d = d + .0035 * groove(x - .058, .003) * (y > .035) + .003 * groove(y - .040 - .25 * z * 0, .003)
        for i in range(3): d = d + .006 * groove(y + .100 + i * .017, .0045) * (x < .036) * (z < -.10)
        d = join(d, cyl(np.stack([z - .015, y + .030, x - .118 * k], 1), .036, .014), .004)
        if kind == "officer":
            d = join(d, box(q - V(0, .128, .035), (.007, .062, .125), .004), .004)
            d = join(d, cap(p, HEAD + V(.128, -.01, .03), HEAD + V(.135, .235, .07), .0045), .002)
        if kind == "watch":
            d = join(d, cap(p, HEAD + V(-.128, -.01, .03), HEAD + V(-.132, .27, .06), .0045), .002); d = join(d, box(q - V(.066, .052, -.140), (.026, .022, .040), .007), .004)
        return d

    def light(p, n):
        q = p - HEAD; x = np.abs(q[:, 0]); y, z = q[:, 1], q[:, 2]; s = sup(q, rad, 2.35)
        m = (np.abs(y + .012 + .16 * x) < (.0195 if kind != "watch" else .030)) * (z < -.037) * (x < .115 * k) * (s < -.0045)
        if kind == "watch": m = np.maximum(m, (np.hypot(q[:, 0] - .066, y - .052) < .014) * (z < -.176))
        return m * 1.

    def accent(p, n):
        q = p - HEAD; x = np.abs(q[:, 0]); y, z = q[:, 1], q[:, 2]
        m = within(x, -.01, .040) * step(y - .042)
        if kind == "officer": m = step(y - .042) * 1.
        if kind == "watch": m = np.maximum(m, within(z, -.022, .040) * step(y - .042))
        return m
    top = .24 if kind == "officer" else .28 if kind == "watch" else .19
    return Piece(f, HEAD - V(.17, .20, .22), HEAD + V(.17, top, .22), coat(IRON, rough=.52, metal=.18, light=light, accent=accent, wear=(.29, .285, .28)), {"Head": 1}, 1700, .0035)


def dark_paint(mask, light=None): return coat(COAL, rough=.62, metal=.10, accent=mask, light=light, wear=(.27, .265, .26), wearing=.8)


def their_cuirass(heavy):
    clear = .020 if heavy else .010
    P = fit(lambda q: (np.abs(q[:, 0]) < .19) & (q[:, 1] > 1.22) & (q[:, 1] < 1.52), [(0, .10, -1), (.42, .10, -.90), (-.42, .10, -.90), (0, .62, -.78), (.45, .55, -.70), (-.45, .55, -.70), (0, -.28, -.96), (0, 0, 1), (.5, 0, .86), (-.5, 0, .86), (0, .5, .86), (1, 0, 0), (-1, 0, 0), (.80, .60, 0), (-.80, .60, 0), (.9, -.43, 0), (-.9, -.43, 0)], clear, 99)

    def f(p):
        x = np.abs(p[:, 0]); y, z = p[:, 1], p[:, 2]; d = hull(p, P, .012); fr = z < 0
        d = d - .010 * step(.105 - .28 * (1.50 - y) - x, .006) * within(y, 1.27, 1.485) * fr - .008 * step(.10 - x, .006) * within(y, 1.30, 1.50) * ~fr      # breastplate and spine stand proud
        d = d + .006 * groove(y - 1.335 + .30 * x, .004) * (x > .10) + .006 * groove(x - .012 * 0, .003) * fr * (y < 1.44)
        for i in range(3): d = d + .006 * groove(y - 1.290 - .018 * i, .005) * within(x, .030, .066) * fr
        d = meet(d, y - 1.545, .008); d = meet(d, 1.215 + .10 * x * fr - y, .008); hole = np.hypot(y - 1.49, (z + .005) * .9) - .092; return cut(d, np.maximum(hole, .150 - x), .010)

    def accent(p, n):
        x, y, z = p.T; return np.maximum(within(np.abs(x), .045, .150) * within(y, 1.446, 1.482) * (z < 0), within(np.abs(x), .03, .20) * within(y, 1.450, 1.505) * (z > 0)) * 1.

    def light(p, n):
        x, y, z = p.T; return (np.maximum(within(np.abs(x), .050, .105) * within(y, 1.418, 1.434) * (z < -.05), within(np.abs(x), -.01, .016) * within(y, 1.33, 1.44) * (z > .05))) * 1.
    return Piece(f, (-.27, 1.20, -.30), (.27, 1.57, .25), coat(COAL, rough=.62, metal=.10, accent=accent, light=light, wear=(.27, .265, .26), wearing=.8), {"Chest": 1}, 1500)


def belly():
    def extra(p, q, d): return d + .012 * np.clip(bands(p[:, 1] - 1.115, .052, .012), 0, 1)

    def w(p):
        o = np.zeros((len(p), 23), np.float32); t = np.clip((p[:, 1] - 1.05) / .10, 0, 1); u = np.clip((p[:, 1] - 1.15) / .08, 0, 1)
        o[:, B["Pelvis"]] = 1 - t; o[:, B["Spine"]] = t * (1 - u); o[:, B["Chest"]] = t * u; return o
    return plate((0, 1.135, 0), (.20, .095, .22), .013, .016, w, coat(DARK, rough=.6, metal=.1, wear=(.2, .2, .2)), 1000, r=.03, extra=extra)


def tassets():
    def extra(p, q, d):
        a = np.arctan2(p[:, 0], -p[:, 2]); return d + .02 * np.clip(bands(a, .80, .055), 0, 1)

    def w(p):
        o = np.zeros((len(p), 23), np.float32); t = np.clip((1.00 - p[:, 1]) / .12, 0, 1) * .55; r = p[:, 0] > 0
        o[:, B["Pelvis"]] = 1 - t; o[r, B["ThighR"]] = t[r]; o[~r, B["ThighL"]] = t[~r]; return o
    return plate((0, .975, .01), (.25, .070, .24), .022, .014, w, coat(COAL, rough=.62, metal=.1, accent=lambda p, n: within(p[:, 1], .914, .934), wear=(.27, .265, .26)), 700, r=.03, extra=extra)


def gorget(big):
    def f(p):
        q = p - V(0, 1.612, -.008); r = np.hypot(q[:, 0] / 1.05, q[:, 2] / 1.0); h = .048 if big else .036
        d = np.maximum(np.abs(r - (.112 if big else .098) - .10 * np.abs(q[:, 1] - .02) * 0 + .25 * q[:, 1]) - .009, np.abs(q[:, 1] + .30 * q[:, 2] * -1) - h) - .003; return d
    return Piece(f, (-.18, 1.50, -.18), (.18, 1.72, .18), coat(IRON, rough=.6, metal=.1, wear=(.27, .265, .26)), {"Chest": 1}, 420)


def guard(top, bottom, s, a, b, clear, front, bones, tris, mark=None):
    """A faceted plate round a limb from a to b (shares of its length), covering `front` radians each side of its face."""
    o, A, L = limb(top, bottom, s); T = A.T
    def pick(q):
        u = loc(q, o, A); return (u[:, 2] > L * a) & (u[:, 2] < L * b) & (np.hypot(u[:, 0], u[:, 1]) < .15) & (q[:, 0] * s > .02)
    N = [(np.sin(t), np.cos(t), k) for t in (0, .75, -.75, 1.5, -1.5, 2.4, -2.4) for k in (.16, -.16)]; P = fit(pick, [T @ norm(V(*n)) for n in N], clear, 99)

    def f(p):
        u = loc(p, o, A); t = u[:, 2] / L; ang = np.abs(np.arctan2(u[:, 0], u[:, 1] + .0)); d = hull(p, P, .008)
        d = d - .006 * step(.62 - ang, .06) * within(t, a + .05, b - .04) + .005 * groove(u[:, 2] - L * (a + .30 * (b - a)), .003)
        d = meet(d, (a + .035 * np.cos(2 * ang) - t) * L, .006); d = meet(d, (t - b - .03 * np.cos(2 * ang)) * L, .006); return meet(d, (ang - front) * .07, .006)
    c = o + A[2] * L * (a + b) / 2; r = np.abs(A[2]) * L * (b - a) / 2 + .16

    def m(p, n):
        u = loc(p, o, A)[:, 2] / L; return within(u, *mark) if mark else np.zeros(len(p))
    return Piece(f, c - r, c + r, dark_paint(m), bones, tris)


def forearm(s): return guard("LowerArmR", "HandR", s, .18, .84, .006, 3.2, {"LowerArm" + side(s): 1}, 380, mark=(.62, .80))


def knee(s, big):
    K = R.REST[B["ShinR"]] * V(s, 1, 1); c = K + V(0, .005, -.050)

    def f(p):
        q = p - c; d = sup(q, V(.072, .088, .050) * (1.12 if big else 1), 2.8); d = meet(d, -(-.050 - q[:, 2]) - .055, .004); r = box(q - V(0, .01, -.050), (.016, .055, .012), .006); return join(d, r, .006)
    return Piece(f, c - .13, c + .13, coat(IRON, rough=.55, metal=.15, wear=(.29, .285, .28)), {"Shin" + side(s): .5, "Thigh" + side(s): .5}, 300)


def their_pack(kind):
    if kind == "heavy": c, h = V(0, 1.375, .235), V(.185, .205, .085)
    elif kind == "trooper": c, h = V(0, 1.37, .195), V(.135, .155, .060)
    else: c, h = V(0, 1.41, .165), V(.095, .105, .038)

    def f(p):
        q = p - c; x, y, z = q.T; ax = np.abs(x); d = box(q, h, .018); d = meet(d, (ax + .55 * y - h[0] - h[1] * .30) * .87, .006); d = d + .005 * groove(y + h[1] * .35, .004) * (z > 0)
        if kind == "heavy":
            for s in (1, -1): d = join(d, cyl(loc(p, c + V(s * .092, .06, h[2] + .02), axes((0, 1, 0), (0, 0, 1))), .058, .20, .014), .005); d = join(d, cyl(loc(p, c + V(s * .150, .20, .01), axes((s * .35, 1, .35), (0, 0, 1))), .026, .085, .006), .004)
        else: d = join(d, cyl(loc(p, c + V(0, .01, h[2] + .004), axes((0, 1, 0), (0, 0, 1))), .036 if kind == "trooper" else .024, h[1] * .72, .008), .004)
        return d

    def light(p, n):
        q = p - c; x, y, z = q.T
        if kind == "heavy": return (np.abs(np.abs(x) - .092) < .052) * within(np.abs(y - .06), -.01, .070) * (z > h[2] + .045) * (bands(y, .022, .008) > .25) * 1.
        return (np.abs(x) < .030) * within(np.abs(y), -.01, h[1] * .42) * (z > h[2] + .018) * (bands(y, .020, .007) > .25) * 1.
    return Piece(f, c - h - V(.09, .06, .05), c + h + V(.09, .16 if kind == "heavy" else .05, .12), coat(COAL, rough=.62, metal=.1, light=light, accent=lambda p, n: within(p[:, 1] - c[1], h[1] * .58, h[1] * .98), wear=(.27, .265, .26), wearing=.8), {"Chest": 1}, 1300 if kind == "heavy" else 600)


def cape(ours=False):
    """From the shoulders down the back: the officer's half cape in rust, the marksman's in the cloth of his hood with a pale hem."""
    def f(p):
        x, y, z = p.T; t = np.clip((1.56 - y) / .52, 0, 1); back = (.222 if ours else .125) + (.045 if ours else .085) * t + .016 * np.sin(x * 46 + 1.2) * t + .05 * np.clip(1 - y / 1.5, 0, 1)
        side_ = np.clip((-x - .20) / .06, 0, 1); d = z - back + .30 * side_ * .3; d = np.abs(d) - .006
        
        if ours: d = np.abs(z - np.where(y > 1.47, back - (y - 1.47) * 1.5, back) + 2.2 * np.maximum(np.abs(x) - .07, 0) ** 1.6) - .006; d = np.maximum(d, np.abs(x) - (.165 + .075 * t)); d = np.maximum(d, y - 1.590); return np.maximum(d, .93 + .12 * np.abs(x) + .02 * np.sin(x * 60) - y) * .5
        d = np.maximum(d, np.abs(x + .055 + .03 * t) - (.170 + .060 * t)); d = np.maximum(d, y - 1.575 - .1 * np.minimum(x + .1, 0)); return np.maximum(d, .96 + .10 * (x + .1) - y) * .8

    def w(p):
        o = np.zeros((len(p), 23), np.float32); t = np.clip((1.30 - p[:, 1]) / .30, 0, 1) * .75; o[:, B["Chest"]] = 1 - t; o[:, B["Pelvis"]] = t; return o
    rust = weave((.50, .10, .03)); cloth = weave((.47, .455, .41))

    def base(p, n, f):
        if not ours: return rust(p, n, f)
        c = cloth(p, n, f); m = within(p[:, 1] - .12 * np.abs(p[:, 0]), .955, 1.005); c["accent"] = m; return c
    return Piece(f, (-.36, .90, .0 if ours else .05), (.32, 1.64, .42), base, w, 700 if ours else 500, .005, cloth=True)


def enemy():
    out = {}
    for s in (1, -1):
        k = side(s)
        out["cap" + k] = pauldron(s, (.118, .114, .086), .018, .014, lines((.030, .082)), dark_paint, 700, tiers=2, lamp=True)
        out["bigcap" + k] = pauldron(s, (.160, .156, .110), .026, .006, lines((-.3, .034), (.050, .100)), dark_paint, 950, tiers=2, lamp=True)
        out["forearm" + k] = forearm(s)
        out["thigh" + k] = guard("ThighR", "ShinR", s, .24, .72, .008, 1.70, {"Thigh" + k: 1}, 420, mark=(.52, .64))
        out["shin" + k] = guard("ShinR", "FootR", s, .20, .78, .007, 1.75, {"Shin" + k: 1}, 420)
        out["knee" + k] = knee(s, False)
    for k in ("guard", "watch", "officer", "heavy"): out["helmet_" + k] = their_helmet(k)
    out["cuirass"] = their_cuirass(False); out["bigcuirass"] = their_cuirass(True)
    out["gorget"] = gorget(False); out["biggorget"] = gorget(True); out["belly"] = belly(); out["tassets"] = tassets()
    for k in ("guard", "trooper", "heavy"): out["pack_" + k] = their_pack(k)
    out["cape"] = cape()
    return out


LIMBS = ["forearmR", "forearmL", "thighR", "thighL", "shinR", "shinL", "kneeR", "kneeL", "belly", "tassets"]
WEARS = {
    "squad": {
        "leader": ["helmet_leader", "hair", "pack_leader", "capR", "bigcapL"],
        "scout": ["helmet_scout", "pack_scout", "smallcapR", "smallcapL"],
        "gunner": ["helmet_gunner", "pack_gunner", "bigcapR", "bigcapL"],
        "marksman": ["helmet_marksman", "hood", "cape_marksman", "capR", "smallcapL"],
    },
    "enemy": {
        "guard": LIMBS + ["helmet_guard", "cuirass", "gorget", "capR", "capL", "pack_guard"],
        "watchman": LIMBS + ["helmet_watch", "cuirass", "gorget", "capR", "capL", "pack_guard"],
        "trooper": LIMBS + ["helmet_guard", "cuirass", "gorget", "capR", "bigcapL", "pack_trooper"],
        "officer": LIMBS + ["helmet_officer", "cuirass", "biggorget", "capR", "capL", "cape"],
        "heavy": LIMBS + ["helmet_heavy", "bigcuirass", "biggorget", "bigcapR", "bigcapL", "pack_heavy"],
    },
}
