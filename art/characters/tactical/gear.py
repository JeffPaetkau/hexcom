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


def side(s): return "R" if s > 0 else "L"


def pauldron(s, rad, thick, down, stripes, paint, tris, tiers=1, back=0., weight=.55):
    J, A = arm(s)

    def f(p):
        q = loc(p, J, A); u = q - V(.004, 0, down); d = sup(u, rad, 2.5)
        shell = skin(d, thick); keep = -(q[:, 0] + .012 + .25 * np.maximum(q[:, 2] - down, 0)); shell = meet(shell, keep, .006)
        shell = meet(shell, q[:, 2] - (down + rad[2] * .80), .006)
        shell = shell + .003 * groove(q[:, 2] - down + .012, .003) * (d > 0)
        if tiers > 1:
            u2 = q - V(-.012, 0, down + rad[2] * .62); d2 = sup(u2, np.asarray(rad) * V(.90, .90, .80), 2.6)
            low = meet(skin(d2, thick), -(q[:, 0] + .005), .006); low = meet(low, q[:, 2] - (down + rad[2] * 1.32), .006); shell = join(shell, meet(low, -(q[:, 2] - down - rad[2] * .45), .004))
        return shell

    def mask(p, n):
        q = loc(p, J, A); return stripes(q) * step((n @ A[0]) + .2, .1)
    c = J + A[2] * down; r = max(rad) * 1.7
    return Piece(f, c - r, c + r, paint(mask), {"UpperArm" + side(s): weight, "Clavicle" + side(s): 1 - weight}, tris)


def plate(centre, half, off, thick, bones, paint, tris, A=None, r=.02, extra=None, step=.004, pad=.05):
    """A plate that follows his body at `off` metres outside it, inside a rounded box."""
    def f(p):
        q = loc(p, centre, A); d = meet(skin(body(p) - off, thick), box(q, half, r), .007)
        return extra(p, q, d) if extra else d
    h = np.linalg.norm(half) if A is not None else np.asarray(half)
    return Piece(f, V(*centre) - h - pad * 0 - .01, V(*centre) + h + .01, paint, bones, tris, step)


HEAD = V(0, 1.795, -.052)
GREY, SAND, DARK = (.50, .49, .45), (.40, .345, .255), (.075, .078, .085)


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
        q = p - HEAD; return within(np.abs(q[:, 0]), .0, .0125) * step(q[:, 1] - .05) * within(q[:, 2], -.10, .10)
    return Piece(f, HEAD - .22, HEAD + .20, coat(GREY if kind != "marksman" else (.38, .35, .27), light=light, dark=dark, accent=accent), {"Head": 1}, 1500, .0035)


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
        d = ell(q - V(0, .002, .012), (.134, .146, .172)); d = join(d, ell(q - V(0, -.17, .052), (.175, .105, .150)), .06)
        d = d + .005 * noise(p * V(1, .5, 1), .05)
        face = ell(q - V(0, -.030, -.165), (.100, .118, .130)); d = cut(skin(d, .011), face, .008); return meet(d, -(y + .235 - .25 * np.abs(x) * 0), .004)
    base = weave((.20, .185, .125))

    def w(p):
        o = np.zeros((len(p), 23), np.float32); t = np.clip((p[:, 1] - 1.60) / .08, 0, 1); o[:, B["Head"]] = t; o[:, B["Chest"]] = 1 - t; return o
    return Piece(f, HEAD - V(.25, .30, .30), HEAD + V(.25, .20, .30), base, w, 1000, .005, cloth=True)


def our_plate_paint(mask): return coat(GREY, accent=mask)


def pack(kind):
    if kind == "leader": c, h = V(0, 1.375, .245), V(.125, .145, .062)
    elif kind == "scout": c, h = V(0, 1.40, .222), V(.095, .105, .034)
    elif kind == "gunner": c, h = V(0, 1.355, .290), V(.175, .205, .100)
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
            for s in (1, -1): d = join(d, cyl(loc(p, c + V(s * .105, .01, h[2] + .012), axes((0, 1, 0), (0, 0, 1))), .050, .165, .012), .004)
            d = join(d, box(q - V(.185, -.095, -.03), (.045, .085, .075), .012), .006)
            d = join(d, box(q - V(0, h[1] + .012, .0), (.10, .020, .055), .010), .005)
        if kind == "marksman":
            d = join(d, cyl(loc(p, c + V(0, -h[1] - .045, .005), axes((1, 0, 0))), .058, .185, .015) + .0025 * bands(x, .055, .006), .004)
            d = join(d, box(q - V(0, .06, h[2]), (.060, .070, .016), .008), .003)
        return d

    def light(p, n):
        q = p - c; x, y, z = q.T; b = z > h[2] - .002
        if kind == "leader": return b * within(np.abs(x), .014, .024) * within(y, -.03, .09)
        if kind == "scout": return b * within(np.abs(x), -.01, .010) * within(y, -.052, .052)
        if kind == "gunner":
            m = 0
            for s in (1, -1): m = np.maximum(m, (np.hypot(x - s * .105, z - h[2] - .012) < .056) * (np.maximum(groove(y - .10, .009), groove(y + .08, .009)) > .3) * (z > h[2]))
            return m * 1.
        return b * within(np.abs(x - .035), -.01, .007) * within(y, .01, .11)

    def accent(p, n):
        q = p - c; return within(q[:, 1], h[1] * .55, h[1] * .80) * (n[:, 2] > .3) * (kind in ("leader", "gunner"))
    col = {"leader": GREY, "scout": (.33, .30, .23), "gunner": (.36, .335, .27), "marksman": (.27, .245, .175)}[kind]
    m = .06 if kind == "gunner" else .03
    return Piece(f, c - h - V(.09, .12, .05), c + h + V(.09, .46 if kind == "leader" else .05, .09 + m), coat(col, rough=.62, light=light, accent=accent), {"Chest": 1}, {"gunner": 1500, "leader": 900}.get(kind, 750), .004)


def lines(*spans):
    return lambda q: np.clip(sum(within(q[:, 2], a, b) for a, b in spans), 0, 1)


def squad():
    out = {}
    for s in (1, -1):
        out["cap" + side(s)] = pauldron(s, (.098, .098, .108), .013, .030, lines((.052, .076)), our_plate_paint, 520)
        out["bigcap" + side(s)] = pauldron(s, (.122, .122, .118), .017, .030, lines((.040, .052), (.060, .086)), our_plate_paint, 800, tiers=2)
        out["smallcap" + side(s)] = pauldron(s, (.086, .086, .080), .011, .018, lines((.030, .048)), our_plate_paint, 380)
    for k in ("scout", "gunner", "marksman"): out["helmet_" + k] = our_helmet(k)
    out["helmet_leader"] = headset(); out["hair"] = hair(); out["hood"] = hood()
    for k in ("leader", "scout", "gunner", "marksman"): out["pack_" + k] = pack(k)
    return out


# ---- theirs ----------------------------------------------------------------------------------------------------------
COAL, IRON, RUST = (.115, .118, .128), (.165, .165, .172), (.50, .17, .05)


def their_helmet(kind):
    heavy = kind == "heavy"; k = 1.10 if heavy else 1.; rad = V(.119, .134, .150) * k

    def f(p):
        q = (p - HEAD) ; x = np.abs(q[:, 0]); y, z = q[:, 1], q[:, 2]
        d = sup(q, rad, 2.35); jaw = box(loc(p, HEAD + V(0, -.100, -.068), axes((0, .20, 1))), V(.082, .066, .092) * k, .034); d = join(d, jaw, .035)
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
        m = (np.abs(y + .012 + .16 * x) < (.0185 if kind != "watch" else .029)) * (z < -.037) * (x < .115 * k) * (s < -.0045)
        if kind == "watch": m = np.maximum(m, (np.hypot(q[:, 0] - .066, y - .052) < .014) * (z < -.176))
        return m * 1.

    def accent(p, n):
        q = p - HEAD; x = np.abs(q[:, 0]); y, z = q[:, 1], q[:, 2]
        m = within(x, 0, .0145) * step(y - .06) if kind != "heavy" else within(x, .018, .052) * step(y - .045)
        if kind == "officer": m = np.maximum(m, within(x, 0, .054) * step(y - .045))
        return m
    top = .24 if kind == "officer" else .28 if kind == "watch" else .19
    return Piece(f, HEAD - V(.17, .20, .22), HEAD + V(.17, top, .22), coat(IRON, rough=.42, metal=.25, light=light, accent=accent, wear=(.36, .35, .34)), {"Head": 1}, 1700, .0035)


def dark_paint(mask): return coat(COAL, rough=.45, metal=.25, accent=mask, wear=(.34, .33, .32))


def their_cuirass(heavy):
    off = .034 if heavy else .024; t = .020

    def extra(p, q, d):
        x = np.abs(p[:, 0]); y, z = p[:, 1], p[:, 2]; fr = z < 0
        d = d + .006 * groove(x - .012 - .55 * np.clip(1.42 - y, 0, .2) * 0, .004) * fr * (y < 1.50) - .010 * np.clip(1 - x / .10, 0, 1) * fr * np.clip((y - 1.22) / .1, 0, 1)
        d = d + .005 * groove(y - 1.355 + .35 * x, .004) * fr + .005 * groove(y - 1.40, .004) * (~fr)
        hole = cap(p, V(-.30, 1.50, -.01), V(.30, 1.50, -.01), .001) * 0 + np.hypot(y - 1.49, z + .005) - .085
        return cut(d, np.maximum(hole, .165 - x), .012)

    def accent(p, n):
        x, y, z = p.T; return (within(x, .055, .135) * within(y, 1.445, 1.468) + within(np.abs(x), .02, .15) * within(y, 1.475, 1.500) * (z > 0)) * 1.

    def light(p, n):
        x, y, z = p.T; return within(-x, .070, .115) * within(y, 1.452, 1.462) * (z < -.05)
    c = (0, 1.375, -.005); h = (.235, .165, .26)
    return plate(c, h, off, t, {"Chest": 1}, coat(COAL, rough=.42, metal=.25, accent=accent, light=light, wear=(.34, .33, .32)), 1500, r=.045, extra=extra)


def belly():
    def extra(p, q, d): return d + .012 * np.clip(bands(p[:, 1] - 1.115, .052, .012), 0, 1)

    def w(p):
        o = np.zeros((len(p), 23), np.float32); t = np.clip((p[:, 1] - 1.05) / .10, 0, 1); u = np.clip((p[:, 1] - 1.15) / .08, 0, 1)
        o[:, B["Pelvis"]] = 1 - t; o[:, B["Spine"]] = t * (1 - u); o[:, B["Chest"]] = t * u; return o
    return plate((0, 1.135, 0), (.20, .095, .22), .013, .016, w, coat(DARK, rough=.6, metal=.1, wear=(.2, .2, .2)), 650, r=.03, extra=extra)


def tassets():
    def extra(p, q, d):
        a = np.arctan2(p[:, 0], -p[:, 2]); return d + .02 * np.clip(bands(a, .80, .055), 0, 1)

    def w(p):
        o = np.zeros((len(p), 23), np.float32); t = np.clip((1.00 - p[:, 1]) / .12, 0, 1) * .55; r = p[:, 0] > 0
        o[:, B["Pelvis"]] = 1 - t; o[r, B["ThighR"]] = t[r]; o[~r, B["ThighL"]] = t[~r]; return o
    return plate((0, .975, .01), (.25, .070, .24), .022, .014, w, coat(COAL, rough=.45, metal=.2, accent=lambda p, n: within(p[:, 1], .918, .930), wear=(.34, .33, .32)), 700, r=.03, extra=extra)


def gorget(big):
    def f(p):
        q = p - V(0, 1.612, -.008); r = np.hypot(q[:, 0] / 1.05, q[:, 2] / 1.0); h = .048 if big else .036
        d = np.maximum(np.abs(r - (.112 if big else .098) - .10 * np.abs(q[:, 1] - .02) * 0 + .25 * q[:, 1]) - .009, np.abs(q[:, 1] + .30 * q[:, 2] * -1) - h) - .003; return d
    return Piece(f, (-.18, 1.50, -.18), (.18, 1.72, .18), coat(IRON, rough=.45, metal=.25, wear=(.34, .33, .32)), {"Chest": 1}, 420)


def guard(top, bottom, s, a, b, off, thick, front, bones, tris, mark=None, knee=False):
    """A plate round a limb from a to b (shares of its length), covering the `front` part of it."""
    o, A, L = limb(top, bottom, s)

    def extra(p, q, d):
        u = loc(p, o, A); ang = np.arctan2(u[:, 0], u[:, 1]); d = meet(d, (np.abs(ang) - front) * .06, .006)
        d = d + .004 * groove(u[:, 2] - L * (a + .28 * (b - a)), .003)
        return d
    c = o + A[2] * L * (a + b) / 2; h = V(.13, .15, L * (b - a) / 2)

    def m(p, n):
        u = loc(p, o, A)[:, 2] / L; return within(u, *mark) if mark else np.zeros(len(p))
    return plate(c, h, off, thick, bones, dark_paint(m), tris, A=A, r=.025, extra=extra)


def forearm(s):
    o, A, L = limb("LowerArmR", "HandR", s)

    def extra(p, q, d):
        u = loc(p, o, A); return d + .004 * groove(u[:, 2] - L * .42, .003)
    c = o + A[2] * L * .52

    def m(p, n): return within(loc(p, o, A)[:, 2] / L, .74, .82)
    return plate(c, (.085, .085, L * .36), .010, .014, {"LowerArm" + side(s): 1}, dark_paint(m), 380, A=A, r=.02, extra=extra)


def knee(s, big):
    K = R.REST[B["ShinR"]] * V(s, 1, 1); c = K + V(0, .005, -.050)

    def f(p):
        q = p - c; d = sup(q, V(.072, .088, .050) * (1.12 if big else 1), 2.8); d = meet(d, -(-.050 - q[:, 2]) - .055, .004); r = box(q - V(0, .01, -.050), (.016, .055, .012), .006); return join(d, r, .006)
    return Piece(f, c - .13, c + .13, coat(IRON, rough=.45, metal=.25, wear=(.36, .35, .34)), {"Shin" + side(s): .5, "Thigh" + side(s): .5}, 300)


def their_pack(kind):
    if kind == "heavy": c, h = V(0, 1.375, .235), V(.185, .205, .085)
    elif kind == "trooper": c, h = V(0, 1.37, .195), V(.135, .155, .060)
    else: c, h = V(0, 1.42, .165), V(.080, .085, .035)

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
    return Piece(f, c - h - V(.09, .06, .05), c + h + V(.09, .16 if kind == "heavy" else .05, .12), coat(COAL, rough=.5, metal=.2, light=light, accent=lambda p, n: within(p[:, 1] - c[1], h[1] * .62, h[1] * .80) * (n[:, 2] > .3), wear=(.34, .33, .32)), {"Chest": 1}, 1300 if kind == "heavy" else 600)


def cape():
    """The officer's half cape: from the left shoulder down the back to the hip."""
    def f(p):
        x, y, z = p.T; t = np.clip((1.56 - y) / .52, 0, 1); back = .125 + .085 * t + .016 * np.sin(x * 46 + 1.2) * t + .05 * np.clip(1 - y / 1.5, 0, 1)
        side_ = np.clip((-x - .20) / .06, 0, 1); d = z - back + .30 * side_ * .3; d = np.abs(d) - .006
        d = np.maximum(d, np.abs(x + .075 + .03 * t) - (.150 + .055 * t)); d = np.maximum(d, y - 1.575 - .1 * np.minimum(x + .1, 0)); return np.maximum(d, 1.02 + .10 * (x + .1) - y) * .8

    def w(p):
        o = np.zeros((len(p), 23), np.float32); t = np.clip((1.30 - p[:, 1]) / .30, 0, 1) * .75; o[:, B["Chest"]] = 1 - t; o[:, B["Pelvis"]] = t; return o
    base = weave((.36, .105, .035))
    return Piece(f, (-.36, .98, .05), (.20, 1.62, .34), base, w, 500, .005, cloth=True)


def enemy():
    out = {}
    for s in (1, -1):
        k = side(s)
        out["cap" + k] = pauldron(s, (.118, .122, .112), .018, .022, lines((.050, .074)), dark_paint, 700, tiers=2)
        out["bigcap" + k] = pauldron(s, (.158, .158, .138), .024, .020, lines((.045, .060), (.070, .104)), dark_paint, 950, tiers=2)
        out["forearm" + k] = forearm(s)
        out["thigh" + k] = guard("ThighR", "ShinR", s, .20, .72, .014, .015, 1.75, {"Thigh" + k: 1}, 420, mark=(.60, .64))
        out["shin" + k] = guard("ShinR", "FootR", s, .16, .80, .013, .015, 1.9, {"Shin" + k: 1}, 420)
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
        "marksman": ["helmet_marksman", "hood", "pack_marksman", "capR", "smallcapL"],
    },
    "enemy": {
        "guard": LIMBS + ["helmet_guard", "cuirass", "gorget", "capR", "capL", "pack_guard"],
        "watchman": LIMBS + ["helmet_watch", "cuirass", "gorget", "capR", "capL", "pack_guard"],
        "trooper": LIMBS + ["helmet_guard", "cuirass", "gorget", "capR", "bigcapL", "pack_trooper"],
        "officer": LIMBS + ["helmet_officer", "cuirass", "biggorget", "capR", "capL", "cape"],
        "heavy": LIMBS + ["helmet_heavy", "bigcuirass", "biggorget", "bigcapR", "bigcapL", "pack_heavy"],
    },
}
