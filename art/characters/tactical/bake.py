"""Textures and the men themselves. Every texel looks up the point of Morgan it came from, or asks the gear's own field and paint.

  $SGT_PYIMG -I bake.py [squad enemy] [--size 2048] [--meshes]   (--meshes: only the meshes)
    -> game/assets/soldiers/<faction>_{base,normal,orm}.png     base alpha: how much of the accent light; orm alpha: how much accent paint
       cache/tactical/man_<role>.bin                            for tools/make_soldiers.gd
"""
import json
import os
import sys
import time

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gear as G  # noqa: E402
import rig as R  # noqa: E402
import weapons as WP  # noqa: E402
from sdf import body, fbm, grad, noise  # noqa: E402
from shell import load, samples  # noqa: E402

Image.MAX_IMAGE_PIXELS = None
T0 = time.time(); say = lambda *a: print("[bake]", f"{time.time() - T0:5.0f}", *a, flush=True)  # noqa: E731
SIZE = int(sys.argv[sys.argv.index("--size") + 1]) if "--size" in sys.argv else 2048
# What each of Morgan's cloths becomes: the colour it averages, and how much of its own contrast it keeps.
DYE = {
    "squad": {"trousers": ((.55, .535, .49), .45), "shirt": ((.44, .45, .46), .5), "carrier": ((.52, .505, .455), .7), "belt": ((.42, .405, .36), .75), "armour": ((.80, .81, .81), .5),
              "boots": ((.25, .21, .17), .9), "gloves": ((.21, .21, .22), .8), "head": (None, 1)},
    "enemy": {"trousers": ((.085, .083, .088), .6), "shirt": ((.085, .083, .088), .6), "boots": ((.085, .085, .09), .8), "gloves": ((.10, .10, .105), .8), "head": (None, 1)},
}


def texture(path): return np.asarray(Image.open(path).convert("RGB"), np.uint8)


def look(tex, uv):
    h, w = tex.shape[:2]; x = np.clip((uv[:, 0] % 1) * w, 0, w - 1).astype(int); y = np.clip((1 - uv[:, 1] % 1) * h, 0, h - 1).astype(int); return tex[y, x].astype(np.float32) / 255


def surface(faction):
    path = f"{R.CACHE}/surface_{faction}.npz"; mark = repr(DYE[faction]) + ("roused 4" if faction == "enemy" else "")
    if os.path.exists(path):
        s = np.load(path)
        if str(s["mark"]) == mark: return [s[k] for k in "pnco"]
    s = spread(faction); np.savez(path, mark=mark, **dict(zip("pnco", s))); return s


def roused(part, p, c):
    """What only the man without armour shows, for the others wear plates over it: his own skin above the collar and a red undershirt."""
    if part == "head": return np.where(p[:, 1:2] > np.where(p[:, 2:3] < -.09, 1.632, 1.683), np.clip(c * np.array([1.12, 1.06, 1.04], np.float32), 0, 1), np.array([.05, .05, .053], np.float32))
    if part != "shirt": return c
    m = np.clip((.190 - np.abs(p[:, 0])) / .004, 0, 1) * np.clip((p[:, 1] - 1.09) / .004, 0, 1) * np.clip((1.538 - p[:, 1]) / .004, 0, 1); return c * (1 + m[:, None] * (np.array([6.2, 1.15, .62], np.float32) - 1))


def spread(faction):
    """Points a millimetre apart over everything Morgan wears for this faction: place, normal with its relief, colour, occlusion, roughness, metal."""
    out = []
    for part, (dye, keep) in DYE[faction].items():
        h = load(part); sets = [(part, None)]
        if part == "head":
            names = [str(m) for m in h["mats"]]; sets = [(x, np.flatnonzero(h["mat"] == i)) for i, m in enumerate(names) for x in ["face" if "Face" in m else "neck" if "Neck" in m else None] if x]
        for name, tri in sets:
            p, n, uv, w, t = samples(h, .00105, keep=tri); T = h["tri"] if tri is None else h["tri"][tri]
            v, u = h["v"][T], h["uv"][T]; e1, e2 = v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]; d1, d2 = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]; det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)[:, None]
            tan, bit = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det, (e2 * d1[:, :1] - e1 * d2[:, :1]) / det
            tan /= np.maximum(np.linalg.norm(tan, axis=1, keepdims=True), 1e-9); bit /= np.maximum(np.linalg.norm(bit, axis=1, keepdims=True), 1e-9)
            stem = f"{R.MORGAN}/head/{name}_" if part == "head" else f"{R.MORGAN}/morgan_{name}_"
            nm = look(texture(stem + "normal.png"), uv) * 2 - 1; nw = tan[t] * nm[:, :1] + bit[t] * nm[:, 1:2] + n * nm[:, 2:]; nw /= np.maximum(np.linalg.norm(nw, axis=1, keepdims=True), 1e-9)
            c = look(texture(stem + "base.png"), uv)
            o = look(texture(stem + "orm.png"), uv) if part != "head" else np.tile(np.array([1, .55, 0], np.float32), (len(p), 1))
            if dye is not None:
                l = c.mean(1, keepdims=True); m = np.median(l); own = c / np.maximum(l, .02); own = own / np.median(own, 0)
                c = np.array(dye, np.float32) * np.clip(l / m, .12, 2.6) ** (.75 * keep) * own ** .45
            if faction == "enemy": c = roused(part, p, c)
            out.append((p, nw.astype(np.float32), np.clip(c, 0, 1).astype(np.float32), o)); say(faction, part, name, len(p))
    return [np.concatenate([o[i] for o in out]) for i in range(4)]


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


def frames(low):
    """Normal and tangent for every corner: smooth over the body, smooth inside a sheet island on hard parts, so hard edges fall on the seams."""
    v, t, uv, piece = low["v"], low["tri"], low["uv"], low["piece"]; p = v[t]; fn = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    key = np.concatenate([t.reshape(-1, 1), np.where(np.repeat(piece, 3)[:, None] == 0, 0, np.round(uv.reshape(-1, 2) * 16384)).astype(np.int64)], 1)
    _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.reshape(-1); N = np.zeros((inv.max() + 1, 3)); np.add.at(N, inv, np.repeat(fn, 3, 0)); n = N[inv]; n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]; s = np.sign(det)[:, None]
    tan = ((p[:, 1] - p[:, 0]) * d2[:, 1:] - (p[:, 2] - p[:, 0]) * d1[:, 1:]) * s
    key = np.concatenate([t.reshape(-1, 1), np.round(uv.reshape(-1, 2) * 16384).astype(np.int64)], 1); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.reshape(-1)
    X = np.zeros((inv.max() + 1, 3)); np.add.at(X, inv, np.repeat(tan, 3, 0)); x = X[inv]; x = x - n * (x * n).sum(1, keepdims=True); x /= np.maximum(np.linalg.norm(x, axis=1, keepdims=True), 1e-12)
    return n.reshape(-1, 3, 3).astype(np.float32), x.reshape(-1, 3, 3).astype(np.float32), np.repeat(s, 3, 1).astype(np.float32)


def shade(f, p, n):
    """How open the sky is above a point: what the field has grown to a little way out along the normal."""
    return np.clip(sum(np.clip(f(p + n * h) / h, 0, 1) * k for h, k in ((.012, .25), (.035, .35), (.09, .40))), 0, 1)


def cloth(faction, p, n, i, C, W, O):
    P, NN, CC, OO = surface(faction); tree = cKDTree(P); say("tree", len(P))
    un = n[i] / np.linalg.norm(n[i], axis=1, keepdims=True)
    for c in np.array_split(np.arange(len(i)), 12):
        d, k = tree.query(p[i[c]] + un[c] * .004, k=8, workers=4); w = np.exp(-(d - d[:, :1]) / .0009) * np.clip((NN[k] * un[c][:, None]).sum(2) + .1, .001, 1); w /= w.sum(1, keepdims=True); w = w[..., None]
        C[i[c]] = (CC[k] * w).sum(1); W[i[c]] = (NN[k] * w).sum(1); O[i[c]] = (OO[k] * w).sum(1)
    O[i, 0] *= .35 + .65 * shade(body, p[i], un); say("body done")


def bake(faction, low, pieces, fr):
    owner, bary = raster(low["uv"].copy(), SIZE); at = np.argwhere(owner >= 0); tri = owner[at[:, 0], at[:, 1]]; bc = bary[at[:, 0], at[:, 1]][..., None]; say("texels", len(at), "used", round(len(at) / SIZE ** 2, 3))
    p = (low["v"][low["tri"][tri]] * bc).sum(1); n, x, s = fr; n = (n[tri] * bc).sum(1); x = (x[tri] * bc).sum(1); sg = s[tri, :1]; b = np.cross(n, x) * sg
    m = len(at); C, W, O = np.zeros((m, 3), np.float32), n.copy(), np.zeros((m, 3), np.float32); L, A = np.zeros(m, np.float32), np.zeros(m, np.float32); piece = low["piece"][tri]
    i = np.flatnonzero(piece == 0)
    if len(i): cloth(faction, p, n, i, C, W, O)
    for j, name in enumerate(low["names"]):
        if j == 0: continue
        i = np.flatnonzero(piece == j)
        if not len(i): continue
        g = pieces[str(name)]; q = p[i].astype(float)
        for _ in range(3):
            f = g.f(q); gr = grad(g.f, q); far = np.clip(f, -.006, .006); q = q - gr * far[:, None]
        q = np.where(np.linalg.norm(q - p[i], axis=1, keepdims=True) > .012, p[i], q); gn = grad(g.f, q, .0016); bad = (gn * n[i]).sum(1) < .2; gn[bad] = n[i][bad]
        r = g.paint(q, gn, g.f); both = g.f if faction == 'weapons' else lambda z, g=g: np.minimum(g.f(z), body(z) + .004)
        C[i], W[i], L[i], A[i] = r["rgb"], gn, r["light"], r["accent"]; ao = shade(both, q, gn); O[i] = np.stack([.3 + .7 * ao, r["rough"], r["metal"]], 1)
        C[i] *= (.72 + .28 * np.clip(ao * 1.25, 0, 1))[:, None]
    say("gear done"); W /= np.maximum(np.linalg.norm(W, axis=1, keepdims=True), 1e-9)
    tn = np.stack([(W * x).sum(1), (W * b).sum(1), (W * n).sum(1)], 1); tn[:, 2] = np.maximum(tn[:, 2], .08); tn /= np.linalg.norm(tn, axis=1, keepdims=True)

    def sheet(vals, empty):
        im = np.zeros((SIZE, SIZE, vals.shape[1]), np.float32) + empty; im[at[:, 0], at[:, 1]] = vals; idx = ndimage.distance_transform_edt(owner < 0, return_distances=False, return_indices=True); return np.clip(im[idx[0], idx[1]] * 255 + .5, 0, 255).astype(np.uint8)
    os.makedirs(R.GAME, exist_ok=True)
    for kind, vals in (("base", np.c_[C, L]), ("orm", np.c_[O, A]), ("normal", tn * .5 + .5)): Image.fromarray(sheet(vals.astype(np.float32), 0)).save(f"{R.GAME}/{faction}_{kind}.png", optimize=True)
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


def men(faction, low, pieces, fr):
    names = [str(x) for x in low["names"]]; v, t = low["v"], low["tri"]; s = np.load(f"{R.CACHE}/shell_{faction}.npz"); used = np.unique(t[low["piece"] == 0])
    W = np.zeros((len(v), 23), np.float32); d, k = cKDTree(s["v"]).query(v[used], k=4); W[used] = s["w"][k].mean(1)
    for j, n in enumerate(names):
        if j: u = np.unique(t[low["piece"] == j]); W[u] = pieces[n].weights(v[u].astype(float))
    for role, wears in G.WEARS[faction].items():
        keep = low["piece"] == 0; hid = np.zeros(len(v), bool)
        for w in wears:
            g = pieces[w]
            if not g.cloth: near = used[((v[used] > g.lo) & (v[used] < g.hi)).all(1)]; hid[near] |= g.f(v[near].astype(float)) < -.0035
        if "skirt" in wears:                                                       # his hips and the backs of his thighs never leave the coat, but would come through it when he crouches
            q = v[used]; hid[used] |= (q[:, 1] > .64) & (q[:, 1] < 1.05) & ((np.abs(np.arctan2(q[:, 0], -q[:, 2])) > .42) | (np.abs(q[:, 0]) > .15)) & (np.abs(q[:, 0]) < .30)
        keep &= ~hid[t].all(1); body_n = int(keep.sum())
        for w in wears: keep |= low["piece"] == names.index(w)
        T = np.flatnonzero(keep); n = write(f"{R.CACHE}/man_{role}.bin", dict(role=role, faction=faction), low, T, fr, W)
        say(role, "triangles", len(T), "of them body", body_n, "vertices", n)


if __name__ == "__main__":
    for faction in [a for a in sys.argv[1:] if a in (*DYE, 'weapons')] or [*DYE, 'weapons']:
        low = dict(np.load(f"{R.CACHE}/low_{faction}.npz")); pieces = dict(squad=G.squad, enemy=G.enemy, weapons=WP.weapons)[faction](); fr = frames(low)
        guns(low, fr) if faction == "weapons" else men(faction, low, pieces, fr)
        if "--meshes" not in sys.argv: bake(faction, low, pieces, fr)
