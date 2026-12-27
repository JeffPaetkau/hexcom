"""Textures and the men themselves. Every texel looks up the point of Morgan's clothes it came from, or asks the gear's own field and paint.

  $SGT_PYIMG -I bake.py [squad enemy off weapons] [--size 4096] [--meshes]   (--meshes: only the meshes)
    -> game/assets/soldiers/<army>_{base,normal,orm}.webp
         base alpha: how far the colour comes from the army's print: 0 it is its own, .5 it shades plain webbing, 1 it shades the camouflage (grey .5 = as printed)
         orm: how open to the sky, roughness, metal; alpha: how readily dust settles there
       <cache>/man_<outfit>.bin, gun_<weapon>.bin   for make_soldiers.gd;   <army>.json: metres of cloth to the width of the sheet
"""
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
from sdf import body, fbm, grad, headf, noise  # noqa: E402
from shell import load, samples  # noqa: E402

Image.MAX_IMAGE_PIXELS = None
T0 = time.time(); say = lambda *a: print("[bake]", f"{time.time() - T0:5.0f}", *a, flush=True)  # noqa: E731
SIZE = int(sys.argv[sys.argv.index("--size") + 1]) if "--size" in sys.argv else 4096
# What each of Morgan's things becomes. dyed: (print or webbing, how light it is against that, how much of its own contrast it keeps); or a colour of its own.
DYE = {
    "squad": {"trousers": (1, 1.0, .75), "shirt": (1, 1.0, .75), "carrier": (.5, 1.0, .9), "belt": (.5, .92, .9), "armour": (.5, .80, .8), "boots": ((.29, .245, .19), .9), "gloves": ((.27, .245, .20), .8), "neck": ((.30, .24, .20), 1)},
    "enemy": {"trousers": (1, 1.0, .75), "shirt": (1, 1.0, .75), "loft": (1, 1.0, 0), "boots": ((.135, .120, .105), .9), "gloves": ((.17, .165, .125), .8), "neck": ((.30, .24, .20), 1)},
    "off": {"trousers": (1, 1.05, .75), "tee": (.5, 1.10, .85), "loft_tee": (.5, 1.10, 0), "arms": ((.62, .50, .42), 1), "boots": ((.135, .120, .105), .9), "gloves": ((.17, .165, .125), .8), "neck": ((.62, .50, .42), 1)},
}
SKIN = .12                                                                  # base alpha for what is his own skin: the game makes it as dark as he is


def texture(path): return np.asarray(Image.open(path).convert("RGB"), np.uint8)


def look(tex, uv):
    h, w = tex.shape[:2]; x = np.clip((uv[:, 0] % 1) * w, 0, w - 1).astype(int); y = np.clip((1 - uv[:, 1] % 1) * h, 0, h - 1).astype(int); return tex[y, x].astype(np.float32) / 255


def surface(faction):
    path = f"{R.CACHE}/surface_{faction}.npz"; mark = repr(DYE[faction]) + "8"
    if os.path.exists(path):
        s = np.load(path)
        if str(s["mark"]) == mark: return [s[k] for k in "pndco"]
    s = spread(faction); np.savez(path, mark=mark, **dict(zip("pndco", s))); return s


def pictured(h, t, uv, nm):
    """The relief of a picture as directions in space, at points of these triangles."""
    v, u = h["v"][h["tri"]], h["uv"][h["tri"]]; e1, e2 = v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]; d1, d2 = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]; det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)[:, None]
    tan, bit = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det, (e2 * d1[:, :1] - e1 * d2[:, :1]) / det
    tan /= np.maximum(np.linalg.norm(tan, axis=1, keepdims=True), 1e-9); bit /= np.maximum(np.linalg.norm(bit, axis=1, keepdims=True), 1e-9); return tan[t] * nm[:, :1] + bit[t] * nm[:, 1:2]


def tailoring(p, n):
    """What is sewn on a field jacket's front: the flap over its buttons, two breast pockets with flaps, a drawcord at the waist. As a bend of the surface."""
    s = lambda x: np.clip(.5 + x / .0036, 0, 1)  # noqa: E731
    def high(q):
        x, y = q[:, 0], q[:, 1]; a = np.abs(x); front = (n[:, 2] < -.15); pocket = s(.064 - np.abs(a - .098 + .02 * (y - 1.36))) * s(1.462 - y) * s(y - 1.315); flap = s(.066 - np.abs(a - .098 + .02 * (y - 1.36))) * s(1.466 - y) * s(y - 1.418 - .012 * np.abs(a - .098) / .066)
        return front * (.0022 * s(.021 - np.abs(x - .004)) + .0016 * pocket + .0018 * flap) + .0013 * s(.0045 - np.abs(y - 1.125))
    e = .0012; g = np.stack([(high(p + d) - high(p - d)) / (2 * e) for d in np.eye(3) * e], 1); g = g - (g * n).sum(1, keepdims=True) * n; return -np.clip(g, -1, 1) * 2.6


def spread(faction):
    """Points a millimetre apart over all of Morgan's that this army wears: place, normal, what the relief adds to it, colour and dye, roughness and metal."""
    out = []
    for part, (dye, *more) in DYE[faction].items():
        h = load(part); p, n, uv, w, t = samples(h, .00095)
        if part.startswith("loft"):                                              # plain cloth: its folds are the shell's
            g = fbm(p, .03)[:, None]; sewn = tailoring(p, n) if part == "loft" else 0; g = g - 3 * np.clip(np.linalg.norm(sewn, axis=1, keepdims=True) - .2, 0, 1) if part == "loft" else g; out.append((p, n, (np.stack([noise(p + j, .0016) for j in (.1, .2, .3)], 1) * .05 + sewn).astype(np.float32), np.concatenate([np.repeat(.5 * more[0] * (1 + .05 * g), 3, 1), np.full((len(p), 1), dye)], 1).astype(np.float32), np.tile(np.array([1, .92, 0], np.float32), (len(p), 1)))); say(faction, part, len(p)); continue
        if part == "arms":
            c = look(h["base"], uv); c = np.array(dye, np.float32) * (c / np.median(c, 0)) ** 1.2; g = fbm(p, .012)[:, None]; c = np.concatenate([np.clip(c * (1 + .03 * g), 0, 1), np.full((len(p), 1), SKIN)], 1); o, nw = np.tile(np.array([1, .55, 0], np.float32), (len(p), 1)), n
        elif part == "neck": c, o, nw = np.tile(np.array([*dye, SKIN], np.float32), (len(p), 1)), np.tile(np.array([1, .6, 0], np.float32), (len(p), 1)), n
        else:
            stem = f"{R.MORGAN}/morgan_{dict(tee='shirt').get(part, part)}_"; nm = look(texture(stem + "normal.png"), uv) * 2 - 1; nw = pictured(h, t, uv, nm) + n * nm[:, 2:]; nw /= np.maximum(np.linalg.norm(nw, axis=1, keepdims=True), 1e-9)
            c = look(texture(stem + "base.png"), uv); o = look(texture(stem + "orm.png"), uv); l = c.mean(1, keepdims=True); m = np.median(l)
            if isinstance(dye, tuple): own = c / np.maximum(l, .02); own = own / np.median(own, 0); c = np.concatenate([np.array(dye, np.float32) * np.clip(l / m, .15, 2.2) ** (.75 * more[0]) * own ** .45, 0 * l], 1)
            else:
                # shading only: its folds, seams and wear in grey. The pale mud on it goes to the dust instead, which the game can lay on thick or thin.
                shade, keep = more; k = np.clip(l / m, .52, 3) ** (.75 * keep); k = np.where(k > 1, 1 + (k - 1) * .45, k); lev = np.full_like(l, dye); c = np.concatenate([.5 * shade * np.repeat(k, 3, 1), lev], 1)
                if part == "shirt": c[(p[:, 1] > 1.545) & (np.hypot(p[:, 0], p[:, 2] + .02) < .125), 3] = .5                       # the cloth round his neck
        out.append((p, n, (nw - n).astype(np.float32), np.clip(c, 0, 1).astype(np.float32), o.astype(np.float32))); say(faction, part, len(p))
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
        d, i = tree.query(q[c], k=k, workers=6); w = np.exp(-(d - d[:, :1]) / soft) * np.clip((NN[i] * un[c][:, None]).sum(2) + .1, .001, 1); w /= w.sum(1, keepdims=True)
        for o, v in zip(out, vals): o[c] = (v[i] * w[..., None]).sum(1)
    return out


def cloth(faction, p, n, i, C, W, O):
    P, NN, DD, CC, OO = surface(faction); tree = cKDTree(P); say("tree", len(P)); un = n[i] / np.linalg.norm(n[i], axis=1, keepdims=True)
    # once from the light mesh, and again from the place that found, or a fold is smeared along the ray
    at = nearest(tree, NN, [P], p[i] + un * .003, un)[0]; q = p[i] + un * np.clip(((at - p[i]) * un).sum(1), -.026, .012)[:, None]
    C[i], d, fine, o = nearest(tree, NN, [CC, DD, NN, OO], q, un)
    if faction == "squad": W[i] = fine + d
    else:                                                                       # the jacket's folds are the shell's; the shirt under it keeps only its weave and seams
        s = np.load(f"{R.CACHE}/shell_{faction}.npz"); near = cKDTree(s["v"]); trunk = s["w"][:, [R.B[x] for x in ("Spine", "Chest", "ClavicleL", "ClavicleR", "Neck", "Head", "UpperArmL", "UpperArmR")]].sum(1); base, dip, t = nearest(near, s["n"], [s["n"], s["dip"][:, None], trunk[:, None]], p[i], un, 6, .002)
        t = np.clip(t, 0, 1); W[i] = (base / np.maximum(np.linalg.norm(base, axis=1, keepdims=True), 1e-9) + d * .28) * t + (fine + d) * (1 - t); k = np.clip(dip / .0045, -1, 1.2); cloth_ = C[i, 3:4] > .3; C[i, :3] *= np.where(cloth_, 1 - .30 * np.maximum(k, 0) + .10 * np.maximum(-k, 0), 1); o[:, :1] *= 1 - .35 * np.clip(k, 0, 1)
    O[i, :3] = o; O[i, 0] = np.clip((.35 + .65 * O[i, 0] if faction == "squad" else 1) * (.55 + .45 * shade(body, p[i], un)), .3, 1); O[i, 3] = dust(p[i], un); O[i, 1] = np.where(C[i, 3] > .2, np.maximum(O[i, 1], .86), O[i, 1]); say("body done")


HAIR = dict(a=.45, b=.35, c=.80, d=.60, e=.85, f=.35)


def face(name, p, n, i, C, W, O):
    """A head from its own picture, the brows laid on it, and the eyes."""
    h = dict(np.load(f"{R.CACHE}/head_{name}.npz")); P, N, uv, _, t = samples(h, .0008); c = look(h["base"], uv); nw = N
    if h["relief"].size: nm = look(h["relief"], uv) * 2 - 1; nw = N + pictured(h, t, uv, nm) * .8
    else:                                                                       # pores and creases from the picture itself: what is darker than round about lies deeper
        l = h["base"].astype(np.float32).mean(2) / 255; l = ndimage.gaussian_filter(l, .8) - ndimage.gaussian_filter(l, 7); gy, gx = np.gradient(l); nm = np.stack([-gx, gy, 0 * gx], 2) * 9; s = len(l); x, y = np.clip(uv[:, 0] * s, 0, s - 1).astype(int), np.clip((1 - uv[:, 1]) * s, 0, s - 1).astype(int); nw = N + pictured(h, t, uv, nm[y, x])
    un = n[i] / np.linalg.norm(n[i], axis=1, keepdims=True); q = p[i]; tree = cKDTree(P); col, nor, on = nearest(tree, N, [c, nw, P], q, un, 6, .0005); b = h["brow"]; d, k = cKDTree(b[:, :3]).query(q, k=6, workers=6, distance_upper_bound=.004); a = (np.where(d < .0035, np.append(b[:, 3], 0)[k], 0) * np.exp(-d / .0012)).sum(1) / np.maximum(np.exp(-d / .0012).sum(1), 1e-9); hair = np.array([.10, .075, .055], np.float32) * (.6 if name in "bf" else 1)
    # cropped hair, where the picture has next to none
    u = q - [0, 1.803, -.052]; x, y, z = u.T; line = np.where(z < -.03, .050 - .09 * (np.abs(x) / .08) ** 2, np.where(z < .035, .048 - (z + .03) * 1.55, -.050 - (z - .035) * .5)); m = np.clip((y - line + .004 * noise(q, .008)) / .012, 0, 1) * HAIR[name]; m = m * np.clip(.86 + .22 * noise(q * [1, .5, 1], .0022), 0, 1); col = col * (1 - m[:, None]) + np.array([.115, .095, .080], np.float32) * (.65 if name in "bf" else 1) * m[:, None]; nor = nor + .22 * m[:, None] * np.stack([noise(q + j, .0018) for j in (.1, .2, .3)], 1)
    a = np.clip(a * 1.25, 0, .92)[:, None]; col = col * (1 - a) + hair * a; m = col.mean(1, keepdims=True); g = fbm(q, .035)[:, None]; col = (m + (col - m) * .74) * (.90 + .05 * g) * (1 - .10 * np.clip(g, 0, 1) * [.6, .9, 1.1]); flush = np.exp(-((np.abs(x) - .038) / .018) ** 2 - ((q[:, 1] - 1.722) / .020) ** 2) * (z < 0) + 1.2 * np.exp(-(x / .013) ** 2 - ((q[:, 1] - 1.728) / .014) ** 2) * (z < -.06) + .9 * np.exp(-((np.abs(x) - .078) / .010) ** 2 - ((q[:, 1] - 1.750) / .030) ** 2)
    col = col * (1 + (np.clip(flush, 0, 1.2) * (.7 + .2 * noise(q, .012)))[:, None] * [.05, -.045, -.04]) * (1 + .014 * noise(q, .0045) + .014 * noise(q, .0017))[:, None]; nor = nor + .020 * np.stack([noise(q + j, .0015) for j in (.1, .2, .3)], 1); ro = np.full(len(i), .60, np.float32) + .03 * noise(q, .006) - .10 * np.exp(-((q[:, 1] - 1.735) / .03) ** 2) * (np.abs(q[:, 0]) < .02); ro = np.where(col.mean(1) < .2, .75, ro); r = float(h["ball"].mean())
    for e in h["eyes"]:
        u = q - e; far = np.linalg.norm(u, axis=1); lid = np.exp(-np.abs(far - r) / .0011) * (np.abs(u[:, 1]) < .012) * (np.abs(u[:, 0]) < .017); col = col * (1 - .62 * lid * np.where(u[:, 1] > 0, 1, .6))[:, None]; m = (far < r * 1.006) & (np.linalg.norm(on - q, axis=1) > .0004) | (far < r * .999)
        s = np.hypot(u[:, 0], u[:, 1] + .0006) / r; white = np.array([.60, .555, .52]) * (1 - .35 * np.clip(np.abs(u[:, 0]) / r - .3, 0, 1))[:, None] * np.where(u[:, 1] > .002, .72, 1)[:, None]; ir = h["iris"] * (.75 + .5 * np.clip(noise(u / np.maximum(s, .1)[:, None] ** .5, .0016), -1, 1)[:, None] * .5) * np.where(s > .43, .45, 1)[:, None]
        eye = np.where((s < .48)[:, None], ir, white); eye = np.where((s < .17)[:, None], .012, eye); col = np.where(m[:, None], eye, col); ro = np.where(m, .10, ro); nor = np.where(m[:, None], u / np.maximum(far, 1e-6)[:, None], nor)
    C[i, :3] = col; C[i, 3] = 0; W[i] = nor; O[i] = np.stack([.25 + .75 * shade(headf, q, un), ro, 0 * ro, .10 + 0 * ro], 1)


def gear(job):
    """What a piece of gear says of texels at these places."""
    faction, name, p, n, k = job; g = MAKE[faction]()[name]; q = p
    for _ in range(2): f = g.f(q); gr = grad(g.f, q); q = q - gr * np.clip(f, -.006, .006)[:, None]
    q = np.where(np.linalg.norm(q - p, axis=1, keepdims=True) > .012, p, q); gn = grad(g.f, q, .0016); bad = (gn * n).sum(1) < .2; gn[bad] = n[bad]
    r = g.paint(q, gn, g.f); ao = shade(g.f if faction == "weapons" else lambda z: np.minimum(g.f(z), g.under(z) + .004), q, gn)
    return k, np.c_[r["rgb"] * (.72 + .28 * np.clip(ao * 1.25, 0, 1))[:, None], r["dye"]], gn, np.stack([.3 + .7 * ao, r["rough"], r["metal"], r["dust"]], 1)


def bake(faction, low, pieces, fr):
    owner, bary = raster(low["uv"].copy(), SIZE); at = np.argwhere(owner >= 0); tri = owner[at[:, 0], at[:, 1]]; bc = bary[at[:, 0], at[:, 1]][..., None]; say("texels", len(at), "used", round(len(at) / SIZE ** 2, 3))
    p = (low["v"][low["tri"][tri]] * bc).sum(1); n, x, s = fr; n = (n[tri] * bc).sum(1); x = (x[tri] * bc).sum(1); sg = s[tri, :1]; b = np.cross(n, x) * sg
    m = len(at); C, W, O = np.zeros((m, 4), np.float32), n.copy(), np.zeros((m, 4), np.float32); piece = low["piece"][tri]
    i = np.flatnonzero(piece == 0)
    if len(i): cloth(faction, p, n, i, C, W, O)
    jobs = []
    for j, name in enumerate(low["names"]):
        i = np.flatnonzero(piece == j)
        if not j or not len(i): continue
        if isinstance(pieces[str(name)], G.Head): face(pieces[str(name)].name, p, n, i, C, W, O); say(name)
        else: jobs += [(faction, str(name), p[k].astype(float), n[k], k) for k in np.array_split(i, 1 + len(i) // 250000)]
    with ProcessPoolExecutor(3) as pool:
        for k, c, w, o in pool.map(gear, jobs): C[k], W[k], O[k] = c, w, o
    say("gear done"); W /= np.maximum(np.linalg.norm(W, axis=1, keepdims=True), 1e-9)
    tn = np.stack([(W * x).sum(1), (W * b).sum(1), (W * n).sum(1)], 1); tn[:, 2] = np.maximum(tn[:, 2], .08); tn /= np.linalg.norm(tn, axis=1, keepdims=True)

    def sheet(vals, empty):
        im = np.zeros((SIZE, SIZE, vals.shape[1]), np.float32) + empty; im[at[:, 0], at[:, 1]] = vals; idx = ndimage.distance_transform_edt(owner < 0, return_distances=False, return_indices=True); return np.clip(im[idx[0], idx[1]] * 255 + .5, 0, 255).astype(np.uint8)
    os.makedirs(R.GAME, exist_ok=True)
    for kind, vals in (("base", C), ("orm", O), ("normal", tn * .5 + .5)): Image.fromarray(sheet(vals.astype(np.float32), 0)).save(f"{R.GAME}/{faction}_{kind}.webp", quality=92 if kind != "normal" else 94, alpha_quality=90, exact=True, method=4)
    # how much cloth the whole width of the sheet would hold, for the print's size
    u = low["uv"][low["piece"] == (0 if faction != "weapons" else 1)]; v = low["v"][low["tri"][low["piece"] == (0 if faction != "weapons" else 1)]]; a, b = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]; say("the sheet is", round(float(np.sqrt(np.linalg.norm(np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]), axis=1).sum() / np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum())), 3), "m wide")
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
    n = np.zeros_like(d); f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); [np.add.at(n, t[:, j], f) for j in range(3)]; n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    limb = W[:, [R.B[a + e] for a in x for e in "LR" if sleeves or "Arm" not in a]].sum(1) * own * np.clip((y - .20) / .10, 0, 1); q = v + r.uniform(-9, 9, 3); hands = np.linalg.norm(np.abs(v) * [1, 1, 0] + v * [0, 0, 1] - R.REST[R.B["HandR"]], axis=1)
    return (v + d + n * (limb * np.clip(hands / .08 - .8, 0, 1) * (.0058 * fbm(q * [1, 1.5, 1], .115) + .0036 * fbm(q * [1, 1.9, 1], .055)))[:, None]).astype(np.float32)


def men(faction, low, pieces, fr):
    names = [str(x) for x in low["names"]]; v, t = low["v"], low["tri"]; s = np.load(f"{R.CACHE}/shell_{faction}.npz"); used = np.unique(t[low["piece"] == 0])
    W = np.zeros((len(v), 23), np.float32); d, k = cKDTree(s["v"]).query(v[used], k=4); W[used] = s["w"][k].mean(1)
    for j, n in enumerate(names):
        if j: u = np.unique(t[low["piece"] == j]); W[u] = pieces[n].weights(v[u].astype(float))
    own = np.zeros(len(v)); own[used] = 1
    for man, (role, wears) in enumerate(G.WEARS[faction].items()):
        keep = low["piece"] == 0; hid = np.zeros(len(v), bool); covers = [(pieces[w].layer, pieces[w].covers) for w in wears if pieces[w].covers]
        for w in wears:
            g = pieces[w]
            if not g.cloth: near = used[((v[used] > g.lo) & (v[used] < g.hi)).all(1)]; hid[near] |= (g.f(v[near].astype(float)) < -.0065) & ((v[near, 1] > 1.61) | (not w.startswith("head_")))
        keep &= ~hid[t].all(1); body_n = int(keep.sum())
        for w in wears:
            mine = low["piece"] == names.index(w); under = np.zeros(len(v), bool); u = np.unique(t[mine])
            for layer, f in covers:
                if layer > pieces[w].layer: under[u] |= f(v[u].astype(float))
            keep |= mine & ~under[t].all(1)
        T = np.flatnonzero(keep); his = dict(low, v=built(v, t, W, own, 17 * man + len(faction), faction != "off")); n = write(f"{R.CACHE}/man_{role}.bin", dict(role=role, faction=faction), his, T, frames(his, False), W)
        say(role, "triangles", len(T), "of them body", body_n, "vertices", n)


MAKE = dict(squad=G.squad, enemy=G.enemy, off=G.off, weapons=WP.weapons)
if __name__ == "__main__":
    for faction in [a for a in sys.argv[1:] if a in (*DYE, 'weapons')] or [*DYE, 'weapons']:
        low = dict(np.load(f"{R.CACHE}/low_{faction}.npz")); pieces = MAKE[faction](); fr = frames(low, faction == "weapons")
        guns(low, fr) if faction == "weapons" else men(faction, low, pieces, fr)
        if "--meshes" not in sys.argv: bake(faction, low, pieces, fr)
