"""The last touch on the baked textures, for what the game shows and the still never did: his back, close views, another renderer's shine.

  "$SGT_PYIMG" -I scripts/godot/finish.py [part ...]        cache/godot/parts/<part>_{base,orm,normal}.png -> cache/godot/parts/finished/ (a minute and a half in all)

The bakes stay as they are; materials.py installs a finished map where there is one. <part>_layout.npz (layout.py) says where on him each texel
lies, so an effect is placed in metres on the man (Blender's axes, rest pose: he faces -Y, his left is +X), not in the sheet.
"""
import os, sys, time
from concurrent.futures import ThreadPoolExecutor
import cv2
import numpy as np
from scipy.ndimage import map_coordinates
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from table import OUT  # noqa: E402

DONE = os.path.join(OUT, "finished")
lin = lambda c: np.where(c <= .04045, c / 12.92, ((np.maximum(c, 0) + .055) / 1.055) ** 2.4)
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 0) ** (1 / 2.4) - .055)
VOL = np.random.default_rng(7).random((64, 64, 64), np.float32)


POOL = ThreadPoolExecutor(6)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def noise(P, size, seed=0, octaves=3, stretch=(1, 1, 1)):
    """Smooth noise 0..1 (mean .5) at points P, its largest lumps `size` metres."""
    if len(P) > 400000:
        return np.concatenate(list(POOL.map(lambda p: noise(p, size, seed, octaves, stretch), np.array_split(P, len(P) // 200000))))
    out, amp, tot = 0, 1.0, 0
    for o in range(octaves):
        q = (P / (np.array(stretch, np.float32) * size / 2 ** o) + seed * 7.31 + o * 13.7).T
        i = np.floor(q); f = q - i; q = (i + f * f * (3 - 2 * f)) % 64
        out = out + amp * map_coordinates(VOL, q, order=1, mode="grid-wrap", output=np.float32); tot += amp; amp *= .5
    return out / tot


OUTSIDE = {"shirt": ((-.42, -.10, 1.34), (-.20, .14, 1.60), (-.87, -.50, 0))}      # part: a box in the hero pose, and which way is out (his right armpit)


class Sheet:
    """One part's textures with the place of every texel on him. Work on self.i, the texels in use; `at` picks some of those."""

    def __init__(self, part):
        self.part = part
        im = {c: cv2.imread(os.path.join(OUT, f"{part}_{c}.png"))[..., ::-1] for c in ("base", "orm", "normal")}
        self.n = n = im["base"].shape[0]; self.im = im
        d = np.load(os.path.join(OUT, part + "_layout.npz"))
        px = d["uv"] * [n, -n] + [0, n]                                     # columns, rows
        who = np.full((n, n), -1, np.int32)
        tri = np.round(px * 16).astype(np.int32); order = np.arange(len(tri))
        if part in OUTSIDE:                                                  # folded cloth lies double in the texture there: the outermost face wins
            lo, hi, way = (np.array(v) for v in OUTSIDE[part]); c = d["hero"].mean(1); near = ((c > lo) & (c < hi)).all(1)
            order = np.argsort(np.where(near, 1 + c @ way, -9), kind="stable")
        for k in order:
            cv2.fillConvexPoly(who, tri[k], int(k), lineType=8, shift=4)
        # sixteen texels of margin belong to the nearest triangle, as in the bake
        near, lab = cv2.distanceTransformWithLabels((who < 0).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
        of = np.zeros(lab.max() + 1, np.int32); of[lab[who >= 0]] = who[who >= 0]
        who = np.where(near <= 12, of[lab], -1)
        self.i = np.flatnonzero(who.ravel() >= 0); k = who.ravel()[self.i]
        r, c = np.divmod(self.i, n); q = np.stack([c + .5, r + .5], 1)
        a, b, e = px[k, 0], px[k, 1], px[k, 2]; v0, v1, v2 = b - a, e - a, q - a
        den = v0[:, 0] * v1[:, 1] - v1[:, 0] * v0[:, 1]; den = np.where(np.abs(den) < 1e-9, 1e-9, den)
        w1 = np.clip((v2[:, 0] * v1[:, 1] - v1[:, 0] * v2[:, 1]) / den, -.5, 1.5); w2 = np.clip((v0[:, 0] * v2[:, 1] - v2[:, 0] * v0[:, 1]) / den, -.5, 1.5)
        W = np.stack([1 - w1 - w2, w1, w2], 1).astype(np.float32)
        mix = lambda X: np.einsum("nk,nkj->nj", W, X[k])
        self.P, self.H = mix(d["rest"]), mix(d["hero"]); self.level = d["level"][k]
        self.N = mix(d["normal_rest"]); self.N /= np.maximum(np.linalg.norm(self.N, axis=1, keepdims=True), 1e-9)
        self.HN = mix(d["normal_hero"]); self.HN /= np.maximum(np.linalg.norm(self.HN, axis=1, keepdims=True), 1e-9)
        self.fold = np.einsum("nk,nk->n", W, d["fold"][k]) if "fold" in d else np.zeros(len(self.i), np.float32)
        # the texture's own directions on the cloth: along u and along v, metres
        E1, E2 = d["rest"][:, 1] - d["rest"][:, 0], d["rest"][:, 2] - d["rest"][:, 0]; U1, U2 = d["uv"][:, 1] - d["uv"][:, 0], d["uv"][:, 2] - d["uv"][:, 0]
        D = U1[:, 0] * U2[:, 1] - U2[:, 0] * U1[:, 1]; D = np.where(np.abs(D) < 1e-12, 1e-12, D)[:, None]
        T = (E1 * U2[:, 1:] - E2 * U1[:, 1:]) / D; B = (E2 * U1[:, :1] - E1 * U2[:, :1]) / D
        unit = lambda x: x / np.maximum(np.linalg.norm(x, axis=1, keepdims=True), 1e-12)
        self.T, self.B = unit(T)[k].astype(np.float32), unit(B)[k].astype(np.float32)
        self.base = lin(im["base"].reshape(-1, 3)[self.i].astype(np.float32) / 255).astype(np.float32)
        self.orm = im["orm"].reshape(-1, 3)[self.i].astype(np.float32) / 255
        nm = im["normal"].reshape(-1, 3)[self.i].astype(np.float32) / 127.5 - 1
        self.tilt = nm[:, :2] / np.maximum(nm[:, 2:], .15)                  # slopes: they add up

    def bump(self, at, h, eps=.0004):
        """Adds a relief to the normal map: h(points) -> height in metres."""
        P = self.P[at]; h0 = h(P)
        self.tilt[at, 0] -= (h(P + self.T[at] * eps) - h0) / eps
        self.tilt[at, 1] -= (h(P + self.B[at] * eps) - h0) / eps

    def flat(self, x, fill=0.0):
        """A per-texel value as an image, for filters over neighbours."""
        f = np.full(self.n * self.n, fill, np.float32); f[self.i] = x
        return f.reshape(self.n, self.n)

    def pick(self, f):
        return f.ravel()[self.i]

    def save(self):
        os.makedirs(DONE, exist_ok=True)
        nm = np.c_[self.tilt, np.ones(len(self.tilt))]; nm /= np.linalg.norm(nm, axis=1, keepdims=True)
        rng = np.random.default_rng(1)
        for c, v in (("base", srgb(self.base) * 255), ("orm", self.orm * 255), ("normal", (nm + 1) * 127.5)):
            o = self.im[c].reshape(-1, 3).copy()
            o[self.i] = np.clip(v + rng.random((len(v), 1)), 0, 255).astype(np.uint8)       # dithered: a slow gradient in eight bits bands
            f = os.path.join(DONE, f"{self.part}_{c}.png")
            cv2.imwrite(f + ".tmp.png", o.reshape(self.n, self.n, 3)[..., ::-1], [cv2.IMWRITE_PNG_COMPRESSION, 2]); os.replace(f + ".tmp.png", f)


MUD, TAN = np.array((.050, .042, .033)), np.array((.125, .102, .077))


def grade(s, at, w, gain):
    s.base[at] *= 1 - w[:, None] * (1 - np.array(gain, np.float32))


def lay(s, at, w, colour):
    s.base[at] += w[:, None] * (np.array(colour, np.float32) - s.base[at])


def metal(s, amount=1.0):
    """Buckles, snaps, slides: the still's soft lamps spread their shine, the game's make mirrors of them. Phosphated steel, dulled by handling."""
    m = step(.12, .6, s.orm[:, 2]) * amount
    grain = noise(s.P, .004, 3, 2)
    s.base *= 1 - (m * (.52 + .2 * grain))[:, None]
    s.orm[:, 1] += m * (np.maximum(s.orm[:, 1], .52 + .22 * grain) - s.orm[:, 1])
    s.orm[:, 2] *= 1 - .6 * m


def crease(P, size, seed, stretch, depth):
    """Folds of worn cloth: soft ridges that wander, `size` metres apart, `depth` high."""
    q = P + (np.stack([noise(P, size * 1.6, seed + k, 2) for k in (1, 2, 3)], 1) - .5) * size * 1.3
    r = 1 - np.abs(noise(q.astype(np.float32), size, seed, 2, stretch) * 2 - 1) * 1.6
    return depth * np.maximum(r, 0) ** 2


def seam(d, width=.0011, depth=.0011):
    """A felled seam d metres away: a groove, and the lip of the overlapping cloth beside it."""
    return -depth * np.exp(-(d / width) ** 2) + depth * .55 * step(-.010, -.002, d) * (1 - step(-.0005, .001, d))


def mend(s, at_mask, steep=.75):
    """Where the cloth passes through itself in the rest pose (s.fold), the bake's rays land on the wrong side: black flecks and torn patches in the
    game. Shade and relief there are filled in from round them; figure.py gives the mesh the hero pose's normals in the same places."""
    X = [s.flat(s.tilt[:, j]) for j in (0, 1)]; inside = s.flat(np.ones(len(s.i)))
    mean = lambda f, w, r: cv2.GaussianBlur(f * w, (0, 0), r) / np.maximum(cv2.GaussianBlur(w, (0, 0), r), 1e-3)
    lean = np.hypot(*(mean(np.clip(f, -4, 4), inside, 2.5) for f in X))
    bad = cv2.dilate(((((lean > steep) & (s.flat(s.level == 1) > 0)) | (s.flat(s.fold) > .15)) & (s.flat(at_mask) > 0)).astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (13, 13))).astype(np.float32)
    soft = s.pick(cv2.GaussianBlur(bad, (0, 0), 2.0)) * at_mask; good = inside * (1 - bad)
    for j, f in enumerate(X):
        s.tilt[:, j] += soft * (s.pick(mean(f, good, 14.0)) - s.tilt[:, j])
    ao = s.flat(s.orm[:, 0]); s.orm[:, 0] += soft * (s.pick(mean(ao, good, 14.0)) - s.orm[:, 0])
    print("[finish]   mended", round(100 * float(soft.sum() / max(at_mask.sum(), 1)), 2), "% of the texels")


def calm(s, w, r, out, ragged=None, one=False):
    """Light falls on the texels under w (0 to 1) as on a smooth surface: where a steep fold came out of the decimation as a sawtooth, or a flap of the
    armpit lies over the next. The normals of the hero pose are averaged over r metres and the difference goes into the normal map; colour and
    shade are averaged with them. The mesh stays. out: which way the cloth faces there, a row per texel or one for all; one: that alone is the
    normal, for cloth seen from both sides (the game turns the normal of a back face round, but not the map's two directions)."""
    from scipy.spatial import cKDTree
    at = np.flatnonzero(w > .004); w = w[at]; H = s.H[at]; out = np.broadcast_to(np.asarray(out, np.float32), s.H.shape)[at]
    front = np.ones(len(at)) if one else np.maximum(step(-.1, .3, (s.HN[at] * out).sum(1)), 1e-3)
    cell, inv = np.unique(np.floor(H / (r * .22)).astype(np.int32), axis=0, return_inverse=True); inv = inv.ravel()
    bring = lambda X: np.stack([np.bincount(inv, X[:, k] * front) for k in range(X.shape[1])], 1)
    n = np.bincount(inv, front); mid = bring(H) / n[:, None]; V = np.c_[bring(s.HN[at]), bring(s.base[at]), bring(s.orm[at, :2])]; tree = cKDTree(mid)
    d, j = tree.query(mid, k=160, distance_upper_bound=r * 2.2, workers=-1); ok = np.isfinite(d); j = np.where(ok, j, 0)
    g = np.where(ok, np.exp(-.5 * (d / r) ** 2), 0); tot = (g * n[j]).sum(1); V = np.einsum("nk,nkc->nc", g, V[j]) / tot[:, None]
    # from the cells back to the texels, without steps
    d, j = tree.query(H, k=6, workers=-1); g = 1 / (d + r * .03) ** 2; g /= g.sum(1, keepdims=True); V = np.einsum("nk,nkc->nc", g, V[j]).astype(np.float32)
    if ragged:                                                               # only where neighbouring faces disagree
        w = w * step(*ragged, 1 - np.linalg.norm(V[:, :3], axis=1))
    print("[finish]   calmed", int((w > .5).sum()), "texels")
    unit = lambda x: x / np.maximum(np.linalg.norm(x, axis=1, keepdims=True), 1e-6)
    want = unit(out if one else V[:, :3]); w = w * front
    # the texture's directions in the hero pose: those at rest, turned as the normal was, square to it as the game has them
    a, b = s.N[at], s.HN[at]; c = np.cross(a, b); k = 1 / np.maximum(1 + (a * b).sum(1, keepdims=True), .05)
    turn = lambda x: x + np.cross(c, x) + np.cross(c, np.cross(c, x)) * k
    T = turn(s.T[at]); T = unit(T - b * (T * b).sum(1, keepdims=True)); B = np.cross(b, T); B *= np.where((B * turn(s.B[at])).sum(1, keepdims=True) < 0, -1, 1)
    up = (want * b).sum(1); up = np.maximum(np.abs(up) if one else up, .2)
    for q, D in enumerate((T, B)):
        s.tilt[at, q] = s.tilt[at, q] * (1 - .8 * w) + w * np.clip((want * D).sum(1) / up, -4, 4)
    s.base[at] += w[:, None] * .85 * (V[:, 3:6] - s.base[at]); s.orm[at, 0] += w * (V[:, 6] - s.orm[at, 0]); s.orm[at, 1] += w * .8 * (V[:, 7] - s.orm[at, 1])


def trousers(s):
    x, y, z = s.P.T
    behind = step(-.05, .45, s.N[:, 1]) * step(.12, .22, z)
    seat = behind * step(.74, .86, z)
    at = np.flatnonzero(behind > .003); P = s.P[at]; b, q = behind[at], seat[at]; X, Z = P[:, 0], P[:, 2]
    # as dark and as warm as the front: 0.62 of it on the seat, less down the legs
    grade(s, at, q, (.68, .65, .61)); grade(s, at, b * (1 - q), (.86, .84, .80))
    n1, n2 = noise(P, .085, 11, 5), noise(P, .034, 12, 4)
    patch = step(.535, .565, n1) * (.55 + .45 * q)                          # torn-edged stains, as on the front
    grade(s, at, b * patch, (.58, .56, .53))
    lay(s, at, b * step(.60, .64, n2) * .40, MUD)
    sat = q * np.exp(-((np.abs(X) - .085) / .060) ** 2 - ((Z - .865) / .065) ** 2)
    lay(s, at, sat * step(.38, .66, noise(P, .05, 14, 5)) * .42, TAN)       # dust where he sat down
    # seams: down the middle, a yoke dipping to it, a double-stitched seat panel
    yoke = Z - (.985 - .028 * np.exp(-(X / .07) ** 2)); panel = np.abs(X) - (.128 + .22 * (Z - .83)); low = Z - .800
    lines = lambda p: (p[:, 0] + .0006, p[:, 2] - (.985 - .028 * np.exp(-(p[:, 0] / .07) ** 2)), np.abs(p[:, 0]) - (.128 + .22 * (p[:, 2] - .83)))
    inside = q * step(-.004, .0, -yoke) * step(-.002, .002, low)
    up = q
    wm, wy, wp = up, up * step(.10, .3, up), inside
    d = [X + .0006, yoke, panel]
    dark = np.zeros(len(at), np.float32); thread = np.zeros(len(at), np.float32)
    run = [Z, X, Z]
    for k, (dd, w) in enumerate(zip(d, (wm, wy, wp))):
        dark = np.maximum(dark, w * (.60 * np.exp(-(dd / .0014) ** 2) + .30 * np.exp(-(dd / .007) ** 2)))
        for off in ((-.0035, -.0085) if k != 1 else (.0035, .0085)):
            thread = np.maximum(thread, w * np.exp(-((dd - off) / .0006) ** 2) * step(-.25, .15, np.sin(run[k] * 2 * np.pi / .0034)))
    grade(s, at, dark, (.25, .25, .25)); lay(s, at, thread * .5, (.085, .074, .058)); s.orm[at, 0] *= 1 - .6 * dark

    def relief(p):
        zz = p[:, 2]; ll = lines(p)
        pull = crease(p @ np.array(((.90, 0, .42), (0, 1, 0), (-.42, 0, .90)), np.float32), .045, 21, (2.6, 1.4, .75), .0021)
        across = crease(p, .030, 31, (3.4, 1.6, .62), .0017)
        cloth = (noise(p, .0065, 41, 2) - .5) * .00055
        h = q * pull * .9 + b * across * (.55 + .45 * step(.90, .78, zz)) + b * cloth
        return h + wm * seam(ll[0]) + wy * seam(-ll[1]) + wp * seam(ll[2])
    s.bump(at, relief)
    # shade in the folds and light on their backs, as the painted front has
    h = crease(P @ np.array(((.90, 0, .42), (0, 1, 0), (-.42, 0, .90)), np.float32), .045, 21, (2.6, 1.4, .75), 1.0) * q + crease(P, .030, 31, (3.4, 1.6, .62), 1.0) * b
    s.base[at] *= (1 + b * (np.clip(h, 0, 1.2) - .45) * .42)[:, None]


def shirt(s):
    x, y, z = s.P.T
    waist = (s.level == 1) & (z < 1.18)
    back = step(-.15, .35, s.N[:, 1])
    at = np.flatnonzero(waist); P = s.P[at]
    # the waist: jersey, not crumpled leather. Its fine crackle out, soft folds and a rib in, and as dark and dusty as the rest of him
    s.tilt[at] *= .30
    grade(s, at, (.35 + .65 * back[at]), (.50, .475, .44))
    grade(s, at, step(.52, .57, noise(P, .07, 51, 5)), (.62, .60, .56)); lay(s, at, step(.60, .65, noise(P, .03, 52, 4)) * .35, MUD)
    fold = lambda p: crease(p, .034, 53, (3.0, 3.0, .60), .0030)
    angle = lambda p: np.arctan2(p[:, 0], p[:, 1])
    rib = lambda p: .00022 * np.sin(angle(p) * .15 / .0042 * 2 * np.pi)
    s.bump(at, lambda p: fold(p) + rib(p) + (noise(p, .006, 54, 2) - .5) * .0004)
    s.base[at] *= (.78 + .42 * np.clip(crease(P, .034, 53, (3.0, 3.0, .60), 1.0), 0, 1))[:, None]
    s.orm[at, 1] = np.maximum(s.orm[at, 1], .92)
    scarf = (s.level == 1) & ~waist                                          # its folds are real: left as baked, but for the flecks
    mend(s, ~waist); s.base[scarf] *= 1.08
    # its front then lies on the drawing in the game's light; its sides had a third of it, now .35 to .45: rubbed paler, his left one greyer
    at = np.flatnonzero(scarf); side = s.HN[at, 0]
    grade(s, at, step(.42, .85, -side), (1.80, 1.77, 1.74)); grade(s, at, step(.42, .85, side), (1.60, 1.76, 2.00))
    # his right sleeve: a sawtooth down the fold behind the seam, and the lip of the flap in the armpit
    hx, hy, hz = s.H.T; sleeve = s.level == 0; away = np.c_[hx + .30, hy - .10, 0 * hz]; away /= np.maximum(np.linalg.norm(away, axis=1, keepdims=True), 1e-6)
    calm(s, sleeve * step(-.27, -.31, hx) * step(1.36, 1.39, hz) * step(.14, .10, hy), .009, away, (.05, .16))
    pit = sleeve * step(.056, .036, np.linalg.norm(s.H - (-.246, .045, 1.443), axis=1)) * step(-.29, -.275, hx)
    calm(s, pit, .014, (-.84, -.36, .40), one=True)
    at = np.flatnonzero(pit > .004); P = s.H[at]                             # and the cloth's weave and wear again
    weave = noise(P, .0016, 91, 2, (1, 1, 4)) + noise(P, .0016, 92, 2, (4, 4, 1)) + 1.4 * noise(P, .012, 93, 4) - 1.7
    s.base[at] *= (1 + pit[at] * np.clip(weave * .55, -.35, .35))[:, None]
    # the back and the backs of the sleeves: the same crackle halved, the cloth dry
    at = np.flatnonzero(~waist & ~scarf & (back > .003) & (z > 1.05)); w = back[at]; P = s.P[at]
    s.tilt[at] *= (1 - .42 * w)[:, None]
    s.orm[at, 1] += w * (np.maximum(s.orm[at, 1], .88) - s.orm[at, 1])
    s.bump(at, lambda p: w * ((noise(p, .006, 55, 2) - .5) * .0005 + crease(p, .040, 56, (1.6, 1.6, 1.0), .0013)))
    grade(s, at, w * step(.53, .57, noise(P, .08, 57, 5)), (.70, .68, .64)); lay(s, at, w * step(.60, .66, noise(P, .04, 58, 5)) * .28, TAN * .8)


def gloves(s):
    # synthetic leather, not moulded rubber: dry, uneven, a fine grain; polished only where it grips
    lum = s.base.mean(1)
    big, fine = noise(s.P, .030, 61, 4), noise(s.P, .0045, 62, 3)
    r = .70 + (s.orm[:, 1] - .50) * .75 + (big - .5) * .55 + (fine - .5) * .28
    worn = step(.045, .11, lum)                                             # finger ends and pads, where the coat is through to the tan
    s.orm[:, 1] = np.clip(r - .10 * worn, .50, .97)
    grey = s.base.mean(1, keepdims=True); keep = .85 * worn[:, None]         # the bare tan read as an orange thumb: duller, darker
    s.base += keep * (grey * np.array((.62, .56, .49)) - s.base)
    s.base *= np.array((1.30, 1.30, 1.31))
    s.base *= (1 + (fine - .5) * .35 + (big - .5) * .30)[:, None]
    every = np.arange(len(s.i))
    s.bump(every, lambda p: (noise(p, .0032, 63, 2) - .5) * .00055)


def crisp(s, at_mask, amount=1.0):
    """Edges of plate and frame: the normal map sharpened, the ridge rubbed bright in a broken line, the corner beside it dark."""
    k = at_mask.astype(np.float32); inside = s.flat(np.ones(len(s.i)))
    soft = lambda f, r: cv2.GaussianBlur(f * inside, (0, 0), r) / np.maximum(cv2.GaussianBlur(inside, (0, 0), r), 1e-3)
    X, Y = s.flat(s.tilt[:, 0]), s.flat(s.tilt[:, 1])
    for j, f in enumerate((X, Y)):
        s.tilt[:, j] += k * amount * 1.1 * s.pick(f - soft(f, 2.6))
    lum = s.base.mean(1); plate = k * step(.022, .045, lum)                 # not the webbing and the liner: a pale outline round those is a sticker's
    sharp = np.clip(lum / np.maximum(s.pick(soft(s.flat(lum), 5.0)), 1e-3), .6, 1.7); s.base *= (1 + plate * .8 * (sharp - 1))[:, None]
    x, y = soft(X, 1.4), soft(Y, 1.4)
    bend = s.pick((np.gradient(x, axis=1) - np.gradient(y, axis=0)) * cv2.erode(inside, np.ones((5, 5))))      # + a ridge, - a corner; slope a texel
    n = noise(s.P, .010, 71, 4)
    ridge = plate * step(.035, .12, bend) * step(.40, .56, n); corner = k * step(.03, .14, -bend)
    s.base += (ridge * .55)[:, None] * (np.array((.30, .265, .215)) - s.base)
    s.orm[:, 1] += ridge * (.44 - s.orm[:, 1]) * .8
    s.base *= (1 - .62 * corner)[:, None]; s.orm[:, 0] *= 1 - .6 * corner; s.orm[:, 1] += corner * (.9 - s.orm[:, 1])
    print("[finish]   ridges", round(100 * float(ridge.sum() / k.sum()), 1), "% corners", round(100 * float(corner.sum() / k.sum()), 1), "% of the pads")


def repaint(s, at):
    """His left shoulder: its neutral grey, half polished, was bare steel in the cool light from his left. Matt olive-grey paint, bare metal along
    the worn edges and in the scratches only (there the bake is paler than what lies round it)."""
    b = s.base[at]; lum = b.mean(1); emblem = np.maximum(step(1.10, 1.35, b[:, 2] / np.maximum(b[:, 0], 1e-4)), step(.34, .45, lum))
    ones = s.flat(np.ones(len(s.i))); wide = lambda r: s.pick(cv2.GaussianBlur(s.flat(s.base.mean(1)), (0, 0), r) / np.maximum(cv2.GaussianBlur(ones, (0, 0), r), 1e-3))[at]
    hard = step(.84, .78, s.orm[at, 1])                                      # the cloth wrap under the plates keeps its look
    bare = hard * step(1.35, 1.9, lum / np.maximum(wide(14.0), 1e-3)) * (1 - emblem); paint = hard * (1 - bare) * (1 - emblem)
    P = s.P[at]; n = noise(P, .060, 81, 5); f = noise(P, .006, 82, 3)
    olive = lum[:, None] * np.array((1.00, .92, .63)) * (.70 + .60 * n)[:, None]
    dirt = step(.54, .62, noise(P, .045, 83, 5))[:, None] * .35; olive += dirt * (MUD * 1.2 - olive)
    s.base[at] += (paint * .9)[:, None] * (olive - b)
    s.base[at] += (bare * .5)[:, None] * (np.array((.17, .155, .13)) - s.base[at])
    s.orm[at, 1] += paint * (np.clip(.67 + (n - .5) * .40 + (f - .5) * .2, .54, .92) - s.orm[at, 1]) + bare * .8 * (.46 - s.orm[at, 1])
    s.orm[at, 2] += bare * .45 * (1 - s.orm[at, 2]) - paint * s.orm[at, 2]


def armour(s):
    metal(s, .35)
    repaint(s, np.flatnonzero((s.H[:, 0] > .10) & (s.H[:, 2] > 1.17)))
    crisp(s, (s.P[:, 2] < .62))


FINISH = {"gloves": gloves, "trousers": trousers, "shirt": shirt, "armour": armour, "belt": lambda s: metal(s, .5), "carrier": lambda s: metal(s, .5)}   # all of it took the life out of the vest


def main(parts):
    """Those of `parts` that have a finish; the bakes and layouts must be there."""
    for p in [p for p in parts if p in FINISH]:
        t = time.time(); s = Sheet(p); FINISH[p](s); s.save()
        print("[finish]", p, s.n, "px,", round(time.time() - t, 1), "s", flush=True)


if __name__ == "__main__":
    main(sys.argv[1:] or list(FINISH))
