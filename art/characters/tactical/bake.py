"""Colour, relief and roughness of what is sewn or built. Every texel looks up the point of the cloth it came from, or asks the gear's own field and paint.

  $SGT_PYIMG -I bake.py [kit weapons] [--size 4096]   (wear.py calls it for the garments)
    -> game/assets/soldiers/<sheet>_{base,normal,orm}.webp
         base alpha: what gives it its colour: 0 its own, .12 his skin, .5 plain webbing, 1 the army's print (grey .5 = as printed)
         orm: how open to the sky, roughness, metal; alpha: how readily dust settles there
       <cache>/gun_<weapon>.bin   for make_soldiers.gd
"""
import hashlib
import json
import os
import sys
import time
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gear as G  # noqa: E402
import rig as R  # noqa: E402
import weapons as WP  # noqa: E402
from sdf import body, fbm, grad, headf, jacketf, noise, teef  # noqa: E402
from shell import load, samples  # noqa: E402

Image.MAX_IMAGE_PIXELS = None
T0 = time.time(); say = lambda *a: print("[bake]", f"{time.time() - T0:5.0f}", *a, flush=True)  # noqa: E731
SIZE = int(sys.argv[sys.argv.index("--size") + 1]) if "--size" in sys.argv else 4096
# What each of Morgan's things becomes. dyed: (print or webbing, how light it is against that, how much of its own contrast it keeps); or a colour of its own.
DYE = {"jacket": {"sewn_jacket": (1, .84, 0)}, "shirt": {"sewn_shirt": (1, .78, 0)}, "tee": {"sewn_tee": (.5, .95, 0), "arms": ((.62, .50, .42), 1)}}
EXT = ".webp"
JOBS = int(os.environ.get("SGT_JOBS", 6))                                    # fewer while somebody measures on this machine
SKIN = .12                                                                  # base alpha for what is his own skin: the game makes it as dark as he is


def texture(path): return np.asarray(Image.open(path).convert("RGB"), np.uint8)


def look(tex, uv):
    h, w = tex.shape[:2]; x = np.clip((uv[:, 0] % 1) * w, 0, w - 1).astype(int); y = np.clip((1 - uv[:, 1] % 1) * h, 0, h - 1).astype(int); return tex[y, x].astype(np.float32) / 255


def surface(faction):
    path = f"{R.CACHE}/surface_{faction}.npz"; mark = repr(DYE[faction]) + "11"
    if os.path.exists(path):
        s = np.load(path)
        if str(s["mark"]) == mark: return [s[k] for k in "pndco"]
    s = spread(faction); np.savez(path, mark=mark, **dict(zip("pndco", s))); return s


def pictured(h, t, uv, nm):
    """The relief of a picture as directions in space, at points of these triangles."""
    v, u = h["v"][h["tri"]], h["uv"][h["tri"]]; e1, e2 = v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]; d1, d2 = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]; det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)[:, None]
    tan, bit = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det, (e2 * d1[:, :1] - e1 * d2[:, :1]) / det
    tan /= np.maximum(np.linalg.norm(tan, axis=1, keepdims=True), 1e-9); bit /= np.maximum(np.linalg.norm(bit, axis=1, keepdims=True), 1e-9); return tan[t] * nm[:, :1] + bit[t] * nm[:, 1:2]


def tailoring(p, n, kind):
    """What is sewn on: seams, hems and cuffs, and on a field jacket the flap over its buttons, breast and sleeve pockets, elbow patches and a drawcord. How far it stands out, and
    how that bends the surface. Everything is found where it was on the cut, before the cloth fell."""
    from cut import arm
    s = lambda x, w=.0030: np.clip(.5 + x / w, 0, 1)  # noqa: E731
    line = lambda x, w: s(w - np.abs(x))  # noqa: E731
    out = np.abs(p) * [1, 0, 0] + p * [0, 1, 1]; e1 = R.REST[R.B["UpperArmR"]]; e2 = R.REST[R.B["LowerArmR"]]; ax = (e2 - e1) / np.linalg.norm(e2 - e1); outer = np.cross(ax, [0, 0, -1.]); outer *= np.sign(outer[1]) / np.linalg.norm(outer); fore = R.REST[R.B["HandR"]] - e2; fore /= np.linalg.norm(fore); elbow = np.array([0, 0, 1.]) - .5 * ax; elbow /= np.linalg.norm(elbow)

    def high(q):
        x, y = q[:, 0], q[:, 1]; a = np.abs(x); u, rad = arm(q); sleeve = (u > .12) & (rad < .13); o = np.abs(q) * [1, 0, 0] + q * [0, 1, 1]; h = np.zeros(len(q)); trunk = ~sleeve
        h += -.0016 * line(u - .06, .0022) * (rad < .14) * (y > 1.36) - .0013 * line((q[:, 2] + .012) * 1. + .02 * (y - 1.3), .0018) * trunk * (a > .10) * (y < 1.42) * (kind != "shirt")      # armhole and side seams
        h += -.0012 * line((o - e1) @ np.cross(ax, outer) + .012, .0016) * sleeve * ((o - e1) @ outer < 0) * (u < 1) * (kind != "tee")
        if kind == "tee": return h + .0012 * s(u - .575) * sleeve - .0010 * line(u - .575, .004) * sleeve + .0014 * s(.972 - y) * trunk
        h += .0016 * s(u - 1.80, .01) * sleeve - .0012 * line(u - 1.80, .006) * sleeve
        if kind == "jacket":
            front = (n[:, 2] < -.10) * trunk; pocket = s(.066 - np.abs(a - .096 + .02 * (y - 1.36))) * s(1.462 - y) * s(y - 1.312); flap = s(.069 - np.abs(a - .096 + .02 * (y - 1.36))) * s(1.468 - y) * s(y - 1.415 - .014 * np.abs(a - .096) / .066)
            low = s(.080 - np.abs(a - .120)) * s(1.000 - y) * s(y - .885); lflap = s(.083 - np.abs(a - .120)) * s(1.004 - y) * s(y - .958)
            h += front * (.0026 * s(.024 - np.abs(x - .004)) + .0022 * pocket + .0024 * flap + .0022 * low + .0024 * lflap - .0010 * line(np.abs(x - .004) - .019, .0010))
            z = (o - e1) @ np.cross(ax, outer); along = (o - e1) @ ax; top = ((o - e1) @ outer) > .012; h += top * sleeve * (.0020 * s(.055 - np.abs(z)) * s(along - .085) * s(.225 - along) + .0022 * s(.058 - np.abs(z)) * s(along - .080) * s(.122 - along))
            d = q - 0; back = ((o - e2) @ elbow) > .010; h += .0014 * sleeve * back * s(1 - np.hypot(((o - e2) @ fore) / .105, ((o - e2) @ np.cross(fore, elbow)) / .055), .05)
            h += .0014 * line(y - 1.118, .0045) * trunk + .0012 * s(.885 - y) * trunk + .0012 * s(1.600 + .5 * np.minimum(q[:, 2] + .03, 0) - y, .006) * 0
        return h
    e = .0010; g = np.stack([(high(p + d) - high(p - d)) / (2 * e) for d in np.eye(3) * e], 1); return high(p), g


def crumple(p):
    """Small creases a cloth of eight-millimetre squares is too coarse for."""
    q = p + .012 * np.stack([noise(p + j, .05) for j in (.1, .3, .5)], 1); return .0013 * (1 - 1.6 * np.abs(noise(q * [1, 1.35, 1], .030))) + .0006 * (1 - 1.6 * np.abs(noise(q + .7, .015)))


def spread(faction):
    """Points a millimetre apart over a garment: place, normal, what the relief adds to it, colour and dye, roughness and metal."""
    out = []
    for part, (dye, *more) in DYE[faction].items():
        h = load(part); p, n, uv, w, t = samples(h, .00095)
        if part.startswith("sewn_"):
            *_, at, dip = samples(h, .00095, more=("at", "dip")); high, g = tailoring(at, n, part[5:]); e = .0012; c = np.stack([(crumple(p + d) - crumple(p - d)) / (2 * e) for d in np.eye(3) * e], 1); b = g + c * (1.35 + .9 * np.clip(np.abs(dip) / .006, 0, 1))[:, None]; b = b - (b * n).sum(1, keepdims=True) * n
            b = -b / np.maximum(1, np.linalg.norm(b, axis=1, keepdims=True) / .9) + .045 * np.stack([noise(p + j, .0014) for j in (.1, .2, .3)], 1); k = np.clip(dip / .007, -1, 1.3); edge_ = np.clip(np.linalg.norm(g, axis=1), 0, 1)
            grey = .5 * more[0] * (1 + .035 * fbm(p, .05)) * (1 - .30 * np.maximum(k, 0) + .13 * np.maximum(-k, 0)) * (1 - .22 * edge_) * (1 + 30 * np.clip(high, -.002, .002))
            ax = np.abs(p) * [1, 0, 0] + p * [0, 1, 1]; wet = np.exp(-(((ax - [.185, 1.395, .005]) / [.06, .085, .075]) ** 2).sum(1)) + np.exp(-(p[:, 0] / .055) ** 2 - ((p[:, 1] - 1.36) / .13) ** 2) * (n[:, 2] > 0) + .7 * np.clip((p[:, 1] - 1.50) / .06, 0, 1) * (ax[:, 0] < .11); wet = np.clip(1.5 * wet + .5 * fbm(p, .035) - .35, 0, 1) * dict(tee=.30, jacket=.16, shirt=.18)[part[5:]]; grey = grey * (1 - wet)       # sweat
            out.append((p, n, b.astype(np.float32), np.concatenate([np.repeat(grey[:, None], 3, 1), np.full((len(p), 1), dye)], 1).astype(np.float32), np.stack([np.clip(1 - .38 * np.maximum(k, 0) - .25 * edge_, .3, 1), np.full(len(p), .90), 0 * k], 1).astype(np.float32))); say(faction, part, len(p)); continue
        c = look(h["base"], uv); c = np.array(dye, np.float32) * np.clip(c / np.median(c, 0), .75, 1.2); g = fbm(p, .012)[:, None]; c = np.concatenate([np.clip(c * (1 + .03 * g), 0, 1), np.full((len(p), 1), SKIN)], 1)      # his bare arms
        out.append((p, n, np.zeros_like(n), c.astype(np.float32), np.tile(np.array([1, .55, 0], np.float32), (len(p), 1)))); say(faction, part, len(p))
    return [np.concatenate([o[i] for o in out]) for i in range(5)]


def dust(p, n):
    """Where a man in the field is dusty: boots and shins, knees, seat, elbows and forearms, and whatever faces up."""
    y = p[:, 1]; g = fbm(p, .07) * .5 + fbm(p, .02) * .22; x = np.abs(p[:, 0]); d = .95 * np.clip((.42 - y) / .42, 0, 1) ** 1.3; d = np.maximum(d, .85 * np.exp(-((y - .555) / .085) ** 2) * np.clip(.35 - n[:, 2], 0, 1))
    d = np.maximum(d, .5 * np.exp(-((y - .93) / .09) ** 2) * np.clip(n[:, 2], 0, 1)); e = R.REST[R.B["LowerArmR"]]; d = np.maximum(d, .65 * np.exp(-(((p * [0, 1, 1] + x[:, None] * [1, 0, 0]) - e) ** 2).sum(1) / .09 ** 2)); return np.clip(d * (1 + g) + .14 + .16 * np.clip(n[:, 1], 0, 1) + .10 * g, 0, 1)


def raster(uv, size):
    """Texel -> triangle and barycentric place, with every texel whose centre lies in a triangle."""
    owner = np.full((size, size), -1, np.int32); bary = np.zeros((size, size, 3), np.float32); q = uv * size; q[..., 1] = size - q[..., 1]
    for i, t in enumerate(q):
        lo = np.maximum(np.floor(t.min(0) - 1.0), 0).astype(int); hi = np.minimum(np.ceil(t.max(0) + 1.0), size).astype(int)
        if (hi <= lo).any(): continue
        x, y = np.meshgrid(np.arange(lo[0], hi[0]) + .5, np.arange(lo[1], hi[1]) + .5); (ax, ay), (bx, by), (cx, cy) = t
        d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(d) < 1e-9: continue
        a = ((by - cy) * (x - cx) + (cx - bx) * (y - cy)) / d; b = ((cy - ay) * (x - cx) + (ax - cx) * (y - cy)) / d; c = 1 - a - b
        m = (a >= -1e-6) & (b >= -1e-6) & (c >= -1e-6)
        owner[lo[1]:hi[1], lo[0]:hi[0]][m] = i; bary[lo[1]:hi[1], lo[0]:hi[0]][m] = np.stack([a, b, c], -1)[m]
    return owner, bary


def frames(low, hard):
    """Normal and tangent for every corner: smooth over cloth, smooth inside a sheet island on `hard` things, so that hard edges fall on the seams."""
    v, t, uv, piece = low["v"], low["tri"], low["uv"], low["piece"]; p = v[t]; fn = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    key = np.concatenate([t.reshape(-1, 1), np.where(not hard, 0, np.round(uv.reshape(-1, 2) * 16384)).astype(np.int64)], 1)
    _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.reshape(-1); N = np.zeros((inv.max() + 1, 3)); np.add.at(N, inv, np.repeat(fn, 3, 0)); n = N[inv]; n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]; s = np.sign(det)[:, None]
    tan = ((p[:, 1] - p[:, 0]) * d2[:, 1:] - (p[:, 2] - p[:, 0]) * d1[:, 1:]) * s
    key = np.concatenate([t.reshape(-1, 1), np.round(uv.reshape(-1, 2) * 16384).astype(np.int64)], 1); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.reshape(-1)
    X = np.zeros((inv.max() + 1, 3)); np.add.at(X, inv, np.repeat(tan, 3, 0)); x = X[inv]; x = x - n * (x * n).sum(1, keepdims=True); x /= np.maximum(np.linalg.norm(x, axis=1, keepdims=True), 1e-12)
    return n.reshape(-1, 3, 3).astype(np.float32), x.reshape(-1, 3, 3).astype(np.float32), np.repeat(s, 3, 1).astype(np.float32)


def shade(f, p, n):
    """How open the sky is above a point: what the field has grown to a little way out along the normal."""
    return np.clip(sum(np.clip(f(p + n * h) / h, 0, 1) * k for h, k in ((.012, .25), (.035, .35), (.09, .40))), 0, 1)


def nearest(tree, NN, vals, q, un, k=8, soft=.0009):
    """What the k nearest points that face the same way say, the nearest loudest."""
    out = [np.zeros((len(q), v.shape[1]), np.float32) for v in vals]
    for c in np.array_split(np.arange(len(q)), max(1, len(q) // 700000)):
        d, i = tree.query(q[c], k=k, workers=JOBS); w = np.exp(-(d - d[:, :1]) / soft) * np.clip((NN[i] * un[c][:, None]).sum(2) + .1, .001, 1); w /= w.sum(1, keepdims=True)
        for o, v in zip(out, vals): o[c] = (v[i] * w[..., None]).sum(1)
    return out


def cloth(faction, p, n, i, C, W, O):
    P, NN, DD, CC, OO = surface(faction); tree = cKDTree(P); say("tree", len(P)); un = n[i] / np.linalg.norm(n[i], axis=1, keepdims=True)
    # once from the light mesh, and again from the place that found, or a fold is smeared along the ray
    at = nearest(tree, NN, [P], p[i] + un * .003, un)[0]; q = p[i] + un * np.clip(((at - p[i]) * un).sum(1), -.026, .012)[:, None]
    C[i], d, fine, o = nearest(tree, NN, [CC, DD, NN, OO], q, un)
    W[i] = fine + d
    O[i, :3] = o; O[i, 0] = np.clip(O[i, 0] * (.6 + .4 * shade(dict(jacket=jacketf, tee=teef).get(faction, body), p[i], un)), .3, 1); O[i, 3] = dust(p[i], un); O[i, 1] = np.where(C[i, 3] > .2, np.maximum(O[i, 1], .86), O[i, 1]); say("body done")


# cropped hair, stubble, dirt and sweat of each head, and whose hair is black
HAIR = dict(a=.45, b=.40, c=.80, d=.60, e=.85, f=.40, g=.75, h=.65, i=.45, j=.85, k=.40)
BEARD = dict(a=.25, b=.30, c=.45, d=.55, e=.30, f=.20, g=.55, h=.75, i=.35, j=.15, k=.60)
GRIME = dict(a=.5, b=.3, c=.8, d=.4, e=.7, f=.5, g=.9, h=.6, i=.7, j=.6, k=.15)
BLACK = "bfi"


def face(name, p, n, i, C, W, O):
    """A head from its own picture, the brows laid on it, and the eyes."""
    h = dict(np.load(f"{R.CACHE}/head_{name}.npz")); P, N, uv, _, t = samples(h, .0008); c = look(h["base"], uv); nw = N
    if h["relief"].size: nm = look(h["relief"], uv) * 2 - 1; nw = N + pictured(h, t, uv, nm) * .8
    else:                                                                       # pores and creases from the picture itself: what is darker than round about lies deeper
        l = h["base"].astype(np.float32).mean(2) / 255; l = ndimage.gaussian_filter(l, .8) - ndimage.gaussian_filter(l, 7); gy, gx = np.gradient(l); nm = np.stack([-gx, gy, 0 * gx], 2) * 9; s = len(l); x, y = np.clip(uv[:, 0] * s, 0, s - 1).astype(int), np.clip((1 - uv[:, 1]) * s, 0, s - 1).astype(int); nw = N + pictured(h, t, uv, nm[y, x])
    un = n[i] / np.linalg.norm(n[i], axis=1, keepdims=True); q = p[i]; tree = cKDTree(P); col, nor, on = nearest(tree, N, [c, nw, P], q, un, 6, .0005); b = h["brow"]; d, k = cKDTree(b[:, :3]).query(q, k=6, workers=JOBS, distance_upper_bound=.004); a = (np.where(d < .0035, np.append(b[:, 3], 0)[k], 0) * np.exp(-d / .0012)).sum(1) / np.maximum(np.exp(-d / .0012).sum(1), 1e-9); hair = np.array([.10, .075, .055], np.float32) * (.6 if name in BLACK else 1)
    # cropped hair, where the picture has next to none
    u = q - [0, 1.803, -.052]; x, y, z = u.T; m = np.clip((np.minimum(z - np.interp(y + .3 * np.minimum(np.abs(x) - .05, 0), [-.045, -.005, .020, .036, .056], [.004, .000, -.022, -.037, -.20]), y - np.interp(z, [-.01, .012, .03], [-.032, -.012, -.050])) + .004 * noise(q, .008)) / .011, 0, 1) * HAIR[name]; m = m * np.clip(.90 + .25 * noise(q * [1, .6, 1], .0012), 0, 1); col = col * (1 - m[:, None]) + np.array([.115, .095, .080], np.float32) * (.65 if name in BLACK else 1) * m[:, None]; nor = nor + .22 * m[:, None] * np.stack([noise(q + j, .0018) for j in (.1, .2, .3)], 1)
    a = np.clip(a * 1.25, 0, .92)[:, None]; col = col * (1 - a) + hair * a; m = col.mean(1, keepdims=True); g = fbm(q, .035)[:, None]; col = (m + (col - m) * .74) * (.90 + .05 * g) * (1 - .10 * np.clip(g, 0, 1) * [.6, .9, 1.1]); flush = np.exp(-((np.abs(x) - .038) / .018) ** 2 - ((q[:, 1] - 1.722) / .020) ** 2) * (z < 0) + 1.2 * np.exp(-(x / .013) ** 2 - ((q[:, 1] - 1.728) / .014) ** 2) * (z < -.06) + .9 * np.exp(-((np.abs(x) - .078) / .010) ** 2 - ((q[:, 1] - 1.750) / .030) ** 2)
    col = col * (1 + (np.clip(flush, 0, 1.2) * (.7 + .2 * noise(q, .012)))[:, None] * [.05, -.045, -.04]) * (1 + .014 * noise(q, .0045) + .014 * noise(q, .0017))[:, None]; nor = nor + .020 * np.stack([noise(q + j, .0015) for j in (.1, .2, .3)], 1); ro = np.full(len(i), .60, np.float32) + .03 * noise(q, .006) - .10 * np.exp(-((q[:, 1] - 1.735) / .03) ** 2) * (np.abs(q[:, 0]) < .02); ro = np.where(col.mean(1) < .2, .75, ro); r = float(h["ball"].mean())
    # stubble: a shadow under the skin with dots in it; dirt where he wiped his face; sweat on brow, nose and lip
    y = q[:, 1]; jaw = np.clip((1.722 - .10 * np.clip((np.abs(x) - .03) / .04, 0, 1) * np.clip((-z - .03) / .04, 0, 1) - y + .02 * np.clip((np.abs(x) - .05) / .02, 0, 1)) / .012, 0, 1) * np.clip((y - 1.625) / .022, 0, 1) * np.clip((.012 - z) / .02, 0, 1); lip = np.exp(-(x / .024) ** 4 - ((y - 1.6955) / .0085) ** 2) * (z < -.05); beard = jaw * (1 - lip) * BEARD[name] * (.85 + .3 * fbm(q, .012)); dot = np.clip(noise(q, .0011) * 1.6 + .2, 0, 1)
    ink = np.array([.075, .066, .062], np.float32) * (.6 if name in BLACK else 1); a = np.clip(beard * (.34 + .48 * dot), 0, .85)[:, None]; col = col * (1 - a) + ink * a; nor = nor + .13 * beard[:, None] * np.stack([noise(q + j, .0011) for j in (.4, .5, .6)], 1); ro = ro + .10 * beard
    smear = np.clip(fbm(q * [1, .55, 1], .022) * 1.5 + .6 * np.exp(-((np.abs(x) - .045) / .02) ** 2) - .35, 0, 1) * GRIME[name]; a = (.42 * smear * (z < .03))[:, None]; col = col * (1 - a) + np.array([.20, .160, .118], np.float32) * (.5 if name in BLACK else 1) * a; pore = np.clip(noise(q, .010) + .35, 0, 1); wet = np.clip(np.exp(-((y - 1.812) / .022) ** 2) * (np.abs(x) < .05) + np.exp(-(x / .009) ** 2 - ((y - 1.745) / .025) ** 2) + .8 * np.exp(-((np.abs(x) - .030) / .014) ** 2 - ((y - 1.742) / .008) ** 2) + .5 * lip, 0, 1) * (z < 0) * pore; ro = ro - .20 * wet + .16 * smear
    # what makes a face from ten metres: the sockets, the brow under its rim, below the nose and lip, the throat under the jaw
    eye_y = np.mean([e[1] for e in h["eyes"]]); mouth = eye_y - .062; hollow = .30 * np.clip((y - eye_y - .018) / .030, 0, 1) * (z < .02) + .42 * np.clip((mouth - .046 - y + .35 * np.clip(-z - .07, 0, .1)) / .018, 0, 1) + .26 * np.exp(-((y - mouth - .024) / .006) ** 2 - (x / .015) ** 2) * (z < -.08) + .20 * np.exp(-((y - mouth + .017) / .005) ** 2 - (x / .018) ** 2) * (z < -.07)
    for e in h["eyes"]: hollow = hollow + .42 * np.exp(-(((q - e - [0, .004, 0]) / [.021, .013, .03]) ** 2).sum(1))
    cheek = np.exp(-((np.abs(x) - .047) / .013) ** 2 - ((y - mouth - .012 - .5 * (np.abs(x) - .047)) / .016) ** 2) * (z < .01); nape = np.clip((z - .01) / .02, 0, 1) * np.clip((mouth + .01 - y) / .03, 0, 1); side = np.exp(-((np.abs(x) - .014) / .005) ** 2 - ((y - mouth - .032) / .018) ** 2) * (z < -.07)
    if name in BLACK: hollow, cheek, side, nape = [.55 * a for a in (hollow, cheek, side, nape)]
    col = col * ((.97 if name in BLACK else .80) * (1 - np.clip(hollow + .26 * cheek + .20 * side + .30 * nape, 0, .65)))[:, None]                # and weather: skin is darker outdoors than in a studio's picture
    for e in h["eyes"]:
        deep = np.exp(-(((q - e) / [.017, .011, .02]) ** 2).sum(1)); col = col * (1 - .12 * deep)[:, None]
        u = q - e; far = np.linalg.norm(u, axis=1); lid = np.exp(-np.abs(far - r) / .0011) * (np.abs(u[:, 1]) < .012) * (np.abs(u[:, 0]) < .017); col = col * (1 - .62 * lid * np.where(u[:, 1] > 0, 1, .6))[:, None]; m = (far < r * 1.006) & (np.linalg.norm(on - q, axis=1) > .0004) | (far < r * .999)
        s = np.hypot(u[:, 0], u[:, 1] + .0006) / r; white = np.array([.43, .385, .355]) * (1 - .45 * np.clip(np.abs(u[:, 0]) / r - .3, 0, 1))[:, None] * np.where(u[:, 1] > .001, .55, 1)[:, None]; ir = h["iris"] * (.75 + .5 * np.clip(noise(u / np.maximum(s, .1)[:, None] ** .5, .0016), -1, 1)[:, None] * .5) * np.where(s > .43, .45, 1)[:, None]
        eye = np.where((s < .48)[:, None], ir, white); eye = np.where((s < .17)[:, None], .012, eye); col = np.where(m[:, None], eye, col); ro = np.where(m, .10, ro); nor = np.where(m[:, None], u / np.maximum(far, 1e-6)[:, None], nor)
    C[i, :3] = col; C[i, 3] = 0; W[i] = nor; O[i] = np.stack([.25 + .75 * shade(headf, q, un), ro, 0 * ro, .10 + 0 * ro], 1)


def gear(job):
    """What a piece of gear says of texels at these places."""
    faction, name, p, n, k = job; g = MAKE[faction]()[name]; q = p
    for _ in range(2): f = g.f(q); gr = grad(g.f, q); q = q - gr * np.clip(f, -.006, .006)[:, None]
    q = np.where(np.linalg.norm(q - p, axis=1, keepdims=True) > .012, p, q); gn = grad(g.f, q, .0016); bad = (gn * n).sum(1) < .2; gn[bad] = n[bad]
    r = g.paint(q, gn, g.f); ao = shade(g.f if faction != "kit" else lambda z: np.minimum(g.f(z), g.under(z) + .004), q, gn)
    return k, np.c_[r["rgb"] * (.72 + .28 * np.clip(ao * 1.25, 0, 1))[:, None], r["dye"]], gn, np.stack([.3 + .7 * ao, r["rough"], r["metal"], r["dust"]], 1)


def bake(faction, low, pieces, fr):
    owner, bary = raster(low["uv"].copy(), SIZE); at = np.argwhere(owner >= 0); tri = owner[at[:, 0], at[:, 1]]; bc = bary[at[:, 0], at[:, 1]][..., None]; say("texels", len(at), "used", round(len(at) / SIZE ** 2, 3))
    p = (low["v"][low["tri"][tri]] * bc).sum(1); n, x, s = fr; n = (n[tri] * bc).sum(1); x = (x[tri] * bc).sum(1); sg = s[tri, :1]; b = np.cross(n, x) * sg
    kept = f"{R.CACHE}/pieces"; os.makedirs(kept, exist_ok=True); again = os.environ.get("SGT_AGAIN", "").split(","); held = {}
    def known(name, i):
        """What a piece said the last time of the very same places: heads and gear take a quarter of an hour. SGT_AGAIN=hood,legs asks those anew."""
        path = f"{kept}/{faction}_{name}_{hashlib.md5(p[i].tobytes() + n[i].tobytes()).hexdigest()[:12]}.npy"; held[name] = path, i
        if name in again or not os.path.exists(path): return False
        C[i], W[i], O[i] = np.split(np.load(path), [4, 7], 1); held.pop(name); return True

    m = len(at); C, W, O = np.zeros((m, 4), np.float32), n.copy(), np.zeros((m, 4), np.float32); piece = low["piece"][tri]
    i = np.flatnonzero(piece == 0)
    if len(i): cloth(faction, p, n, i, C, W, O)
    jobs = []
    for j, name in enumerate(low["names"]):
        i = np.flatnonzero(piece == j)
        if not j or not len(i) or known(str(name), i): continue
        if isinstance(pieces[str(name)], G.Head): face(pieces[str(name)].name, p, n, i, C, W, O); say(name)
        else: jobs += [(faction, str(name), p[k].astype(float), n[k], k) for k in np.array_split(i, 1 + len(i) // 250000)]
    with ProcessPoolExecutor(min(3, JOBS)) as pool:
        for k, c, w, o in pool.map(gear, jobs): C[k], W[k], O[k] = c, w, o
    for path, i in held.values(): np.save(path, np.c_[C[i], W[i], O[i]])
    for j, name in enumerate(low["names"]):
        if isinstance(pieces.get(str(name)), G.Head): C[piece == j, 3] = .13                  # skin, says the shader
    say("gear done", len(held), "anew"); W /= np.maximum(np.linalg.norm(W, axis=1, keepdims=True), 1e-9)
    tn = np.stack([(W * x).sum(1), (W * b).sum(1), (W * n).sum(1)], 1); tn[:, 2] = np.maximum(tn[:, 2], .08); tn /= np.linalg.norm(tn, axis=1, keepdims=True)

    def sheet(vals, empty):
        im = np.zeros((SIZE, SIZE, vals.shape[1]), np.float32) + empty; im[at[:, 0], at[:, 1]] = vals; idx = ndimage.distance_transform_edt(owner < 0, return_distances=False, return_indices=True); return np.clip(im[idx[0], idx[1]] * 255 + .5, 0, 255).astype(np.uint8)
    os.makedirs(R.GAME, exist_ok=True)
    for kind, vals in (("base", C), ("orm", O), ("normal", tn * .5 + .5)): Image.fromarray(sheet(vals.astype(np.float32), 0)).save(f"{R.GAME}/{faction}_{kind}{EXT}", **{} if EXT == ".png" else dict(quality=92 if kind != "normal" else 94, alpha_quality=90, exact=True, method=4))
    # how much cloth the whole width of the sheet would hold, for the print's size
    u = low["uv"]; v = low["v"][low["tri"]]; a, b = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]; say("the sheet is", round(float(np.sqrt(np.linalg.norm(np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]), axis=1).sum() / np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum())), 3), "m wide")
    say("written", faction)


def write(path, head, low, T, fr, W=None):
    """One mesh: a line of JSON, then a row per vertex (place, normal, tangent, sheet place), bones and weights, and the triangles."""
    n, x, sg = fr; vi = low["tri"][T].reshape(-1); row = np.concatenate([low["v"][vi], n[T].reshape(-1, 3), x[T].reshape(-1, 3), sg[T].reshape(-1, 1), low["uv"][T].reshape(-1, 2) * [1, -1] + [0, 1]], 1).astype(np.float32)
    _, first, inv = np.unique(np.round(row, 5), axis=0, return_index=True, return_inverse=True); row, vi = row[first], vi[first]
    idx = inv.reshape(-1, 3)[:, ::-1]                                           # the engine's front faces run clockwise
    with open(path, "wb") as f:
        h = json.dumps(dict(head, vertices=len(row), triangles=len(T))).encode(); f.write(len(h).to_bytes(4, "little") + h); f.write(row.astype("<f4").tobytes())
        if W is not None:
            w = W[vi]; b = np.argsort(-w, axis=1)[:, :4]; w = np.take_along_axis(w, b, 1); w /= w.sum(1, keepdims=True); f.write(b.astype("<i4").tobytes()); f.write(w.astype("<f4").tobytes())
        f.write(idx.astype("<i4").tobytes())
    return len(row)


def guns(low, fr):
    for j, n in enumerate(str(x) for x in low["names"]):
        T = np.flatnonzero(low["piece"] == j)
        if j and len(T): say(n, "triangles", len(T), "vertices", write(f"{R.CACHE}/gun_{n}.bin", dict(gun=n), low, T, fr))


def built(v, t, W, own, seed, sleeves=True):
    """The same clothes on another man: limbs and trunk a few per cent thicker or thinner about their bones, and folds of his own in sleeves and trousers.
    What he carries goes with it. His head, hands and boots stay."""
    r = np.random.default_rng(seed); d = np.zeros_like(v, dtype=np.float64); big = r.normal(0, .5); x = dict(UpperArm="LowerArm", LowerArm="Hand", Thigh="Shin", Shin="Foot")
    for a, b in x.items():
        s = np.clip(.045 * big + r.normal(0, .025), -.055, .075) + (.02 if a == "Shin" else 0)
        if not sleeves and "Arm" in a: continue                                 # a bare arm in a short sleeve
        for side_ in "LR": p, q = R.REST[R.B[a + side_]], R.REST[R.B[b + side_]]; k = np.clip((v - p) @ (q - p) / ((q - p) @ (q - p)), 0, 1)[:, None]; away = v - p - k * (q - p); d += W[:, R.B[a + side_]][:, None] * s * away
    y = v[:, 1]; trunk = W[:, [R.B[n] for n in ("Pelvis", "Spine", "Chest")]].sum(1); belly = np.exp(-((y - 1.10) / .11) ** 2); d += (trunk * (np.clip(.03 * big + r.normal(0, .015), -.03, .05) + belly * np.clip(.05 * big + r.normal(.01, .025), -.03, .09)) * np.clip((1.52 - y) / .12, 0, 1))[:, None] * (v - [0, 0, -.02]) * [1, 0, 1]
    n = np.zeros_like(d); f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); one = np.unique(np.round(v, 5), axis=0, return_inverse=True)[1].reshape(-1); [np.add.at(n, one[t[:, j]], f) for j in range(3)]; n = n[one]; n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)      # where the picture has a seam, points lie double: they must move together
    limb = W[:, [R.B[a + e] for a in x for e in "LR" if sleeves or "Arm" not in a]].sum(1) * own * np.clip((y - .20) / .10, 0, 1); q = v + r.uniform(-9, 9, 3); hands = np.linalg.norm(np.abs(v) * [1, 1, 0] + v * [0, 0, 1] - R.REST[R.B["HandR"]], axis=1)
    return (v + d + n * (limb * np.clip(hands / .08 - .8, 0, 1) * (.0058 * fbm(q * [1, 1.5, 1], .115) + .0036 * fbm(q * [1, 1.9, 1], .055)))[:, None]).astype(np.float32)


MAKE = dict(kit=G.kit, weapons=WP.weapons, rifles=WP.rifles)
if __name__ == "__main__":
    for faction in [a for a in sys.argv[1:] if a in MAKE] or [*MAKE]:
        low = dict(np.load(f"{R.CACHE}/low_{faction}.npz")); pieces = MAKE[faction](); fr = frames(low, faction != "kit")
        if faction != "kit": guns(low, fr)
        bake(faction, low, pieces, fr)
