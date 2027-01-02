"""Morgan's own vest, belt, trousers, boots, knee pads and neckcloth as one closed skin each, because thinning hundreds of loose pieces opens holes.

  $SGT_PYIMG -I wrap.py [carrier belt ...]   (4 min)  -> <cache>/gear_<part>.npz for lowpoly.py: only what light reaches on some man; wear.py lays his pictures on the light mesh

A ball is rolled over the part from outside: what it cannot get into is filled, and the picture keeps the dark and the edges that were there.
"""
import os
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree
from skimage import measure

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gear as G  # noqa: E402
import rig as R  # noqa: E402
from mesh_gear import tidy  # noqa: E402
from shell import LO, STEP, grid, load, samples  # noqa: E402

# grid (m), ball (m), triangles
SKINS = {"carrier": (.0025, .007, 7000), "trousers": (.0035, .009, 4200), "belt": (.0025, .007, 3600), "boots": (.0020, .005, 2400), "neckcloth": (.0025, .006, 1000), "knees": (.0020, .006, 1000), "gloves": (.0020, .005, 3400)}   # the gloves' only for far off: the skin joins their fingers


def corners(low, W, n):
    """A part with a vertex to every corner, as samples() wants it."""
    t = low["tri"].reshape(-1); return dict(v=low["v"][t], n=n.reshape(-1, 3), uv=low["uv"].reshape(-1, 2), w=W[t], tri=np.arange(len(t)).reshape(-1, 3))


def roll(p, step, ball):
    """The skin a ball leaves over a cloud of points."""
    wall = 1.2 * step; lo = p.min(0) - ball - 5 * step; n = np.ceil((p.max(0) + ball + 5 * step - lo) / step).astype(int) + 1; near = np.zeros(n, bool); near[tuple(np.round((p - lo) / step).astype(int).T)] = True
    near = ndimage.binary_dilation(near, iterations=int(np.ceil(1.8 * ball / step)) + 2); at = np.argwhere(near); D = np.full(n, 3 * ball, np.float32); D[near] = cKDTree(p).query(lo + at * step, workers=3)[0]
    lab, _ = ndimage.label(D > ball); D[(D > ball) & (lab != lab[0, 0, 0])] = ball * .9; c, *_ = measure.marching_cubes(D, ball); f = np.full(n, wall - ball, np.float32); f[D >= ball] = 0; m = D < ball
    at = np.argwhere(m); f[m] = cKDTree(c * step).query(at * step, workers=3)[0]; f = ndimage.gaussian_filter(np.where(m, ball - wall - f, ball - wall), .7); v, t, nn, _ = measure.marching_cubes(f, 0)
    g = np.stack([ndimage.map_coordinates(np.gradient(f, axis=i), v.T, order=1) for i in range(3)], 1); g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9); return (lo + v * step - g * wall * .85).astype(np.float32), t


def scenes():
    """How deep under the outermost surface each place lies, on each way of dressing."""
    out = []
    for parts in {tuple(p for p in x[0]) for x in G.WEARS.values()}:
        _, air = grid([samples(load("armour" if n == "knees" else "shirt" if n == "neckcloth" else n), .0025)[0] for n in parts if n != "neckcloth"] + ([samples(corners(*neck()), .0025)[0]] if "neckcloth" in parts else []), .010); out.append((parts, ndimage.distance_transform_edt(~air) * STEP))
    return out


def neck():
    import wear as W
    low, fr, w = W.part("neckcloth"); return low, w, fr[0]


def one(name):
    import wear as W
    low, fr, w = W.part(name); step, ball, tris = SKINS[name]; v, t = roll(samples(corners(low, w, fr[0]), .0011)[0], step, ball); m = v[t].mean(1); n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); n *= np.sign((m * n).sum()) / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    at = tuple(np.clip(np.round((m + n * .008 - LO) / STEP), 0, None).astype(int).T); keep = np.zeros(len(t), bool)                                      # what looks at his body, or at something else he wears, goes
    for parts, deep in SCENES:
        if name in parts: d = deep[at]; keep |= d < (.016 if name == "trousers" else .0045)
    if name in ("trousers", "boots"): keep &= ~even(lining(m, n), t)
    n = len(t); keep = even(keep, t); v, t = tidy(v, t[keep]); np.savez(f"{R.CACHE}/gear_{name}.npz", **{name + ".v": v, name + ".t": t.astype(np.int32), name + ".n": np.array(tris)}); print("[wrap]", name, n, "seen", len(t), flush=True)


BONES = [("Pelvis", "ThighL"), ("Pelvis", "ThighR"), ("ThighL", "ShinL"), ("ShinL", "FootL"), ("ThighR", "ShinR"), ("ShinR", "FootR"), ("FootL", "ToesL"), ("FootR", "ToesR")]


def lining(m, n):
    """What faces the bone it lies round: the inside of a trouser leg or a boot. Seven millimetres under the outside it came through the cloth wherever he bent."""
    best, way = np.full(len(m), 9.), np.zeros_like(m)
    for i, j in BONES:
        p, q = R.REST[R.B[i]], R.REST[R.B[j]]; d = m - p - np.clip((m - p) @ (q - p) / ((q - p) @ (q - p)), 0, 1)[:, None] * (q - p); far = np.linalg.norm(d, axis=1); k = far < best; best[k] = far[k]; way[k] = d[k] / far[k, None]
    return (way * n).sum(1) < -.25


def even(keep, t):
    """The edge of what is kept, without its teeth: every point goes with most of its triangles, five times."""
    k = keep.astype(float); n = np.bincount(t.ravel())
    for _ in range(5): k = (np.bincount(t.ravel(), np.repeat(k, 3)) / np.maximum(n, 1))[t].mean(1)
    return k > .35


def start(s): global SCENES; SCENES = s


if __name__ == "__main__":
    with ProcessPoolExecutor(3, initializer=start, initargs=(scenes(),)) as pool: list(pool.map(one, sys.argv[1:] or [*SKINS]))
