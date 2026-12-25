"""One closed skin round several of Morgan's parts, and the smooth distance field of his body that armour is fitted to.

  $SGT_PYIMG -I shell.py     (30 s)  -> cache/tactical/shell_squad.npz (everything he wears), shell_enemy.npz (clothes only): v, tri, w
                                        body.npz: field, lo, step

His parts are open surfaces lying inside one another. A 5 mm grid closed from the outside gives the one skin anybody can see.
"""
import os
import sys

import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree
from skimage import measure

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E402

STEP, WALL = .005, .0045
LO, HI = np.array([-.76, -.04, -.50]), np.array([.76, 2.0, .36])


def load(name):
    return dict(np.load(f"{R.CACHE}/hi_{name}.npz"))


def samples(h, step, seed=0, keep=None):
    """Points spread over the surface: position, normal, uv, weights and triangle."""
    rng = np.random.default_rng(seed); T = h["tri"] if keep is None else h["tri"][keep]
    p = h["v"][T]; area = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1) / 2
    n = rng.poisson(area / step ** 2 + .35); t = np.repeat(np.arange(len(T)), n)
    a, b = rng.random((2, len(t))); f = a + b > 1; a[f], b[f] = 1 - a[f], 1 - b[f]
    c = np.stack([1 - a - b, a, b], 1)[:, :, None]
    mix = lambda k: (h[k][T[t]] * c).sum(1)  # noqa: E731
    return mix("v").astype(np.float32), mix("n").astype(np.float32), mix("uv").astype(np.float32), mix("w").astype(np.float32), t


def grid(parts, extra=None):
    pts = np.concatenate([samples(load(p), .0025)[0] for p in parts]); dims = np.ceil((HI - LO) / STEP).astype(int) + 1
    near = np.zeros(dims, bool); ij = np.round((pts - LO) / STEP).astype(int); near[tuple(ij.T)] = True
    near = ndimage.binary_dilation(near, iterations=4); at = np.argwhere(near)
    d, _ = cKDTree(pts).query(LO + at * STEP, workers=4)
    D = np.full(dims, .03, np.float32); D[near] = d
    lab, _ = ndimage.label(D > WALL); out = lab == lab[0, 0, 0]
    f = np.where(out, D, np.minimum(D, WALL * .5) - WALL * 2).astype(np.float32) - WALL * 0
    f = np.where(out, D - WALL, np.where(D <= WALL, D - WALL, -.01))
    return f.astype(np.float32), out


def skin(parts, name, weights_from):
    f, out = grid(parts); v, t, n, _ = measure.marching_cubes(f, 0, spacing=(STEP,) * 3); v = v + LO
    lab = np.arange(len(v))
    while True:                                                                   # only pieces bigger than a coin
        m = lab[t].min(1); new = lab.copy()
        for k in range(3): np.minimum.at(new, t[:, k], m)
        new = new[new]
        if (new == lab).all(): break
        lab = new
    size = np.bincount(lab, minlength=len(v)); t = t[size[lab[t[:, 0]]] > 400]
    used = np.unique(t); to = np.full(len(v), -1); to[used] = np.arange(len(used)); v, t = v[used], to[t]
    S = [samples(load(p), .003) for p in weights_from]; P = np.concatenate([s[0] for s in S]); W = np.concatenate([s[3] for s in S])
    d, i = cKDTree(P).query(v, k=12, workers=4); w = (W[i] * (1 / (d + .002))[..., None]).sum(1); w /= w.sum(1, keepdims=True)
    q = P[i[:, :4]].mean(1); v = v + (q - v) * .85                                # back onto the cloth itself
    np.savez(f"{R.CACHE}/shell_{name}.npz", v=v.astype(np.float32), tri=t.astype(np.int32), w=w.astype(np.float32))
    print("[shell]", name, len(v), len(t), v.min(0).round(3), v.max(0).round(3), flush=True)
    return f, out


UNDER = ["trousers", "shirt", "boots", "gloves", "head"]
GEAR = ["carrier", "belt", "armour"]
if __name__ == "__main__":
    _, out = skin(UNDER, "enemy", UNDER)
    sd = (ndimage.distance_transform_edt(out) - ndimage.distance_transform_edt(~out)) * STEP
    np.savez(f"{R.CACHE}/body.npz", field=ndimage.gaussian_filter(np.clip(sd, -.09, .16), 3.2).astype(np.float32), lo=LO, step=STEP)
    skin(UNDER + GEAR, "squad", UNDER + GEAR)
