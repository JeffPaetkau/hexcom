"""Morgan's parts as surfaces and as solid bodies, and the smooth distance fields of a dressed man that webbing and helmets are fitted to.

  $SGT_PYIMG -I shell.py     (2 min)  -> body.npz: field (in combat shirt and vest), jacket, tee, each half as fine as the grid; head: finer, for what is worn on it

His parts are open surfaces lying inside one another. A 4 mm grid closed from the outside gives the one body anybody can see.
"""
import os
import sys

import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E402

STEP, WALL = .004, .0040
LO, HI = np.array([-.76, -.04, -.50]), np.array([.76, 2.0, .36])


def load(name):
    """v, n, uv, tri, w of one of Morgan's parts, of something the tailor made, or of MakeHuman's."""
    h = dict(np.load(f"{R.HI}/hi_{name}.npz" if not name.startswith(("head_", "sewn_")) and name not in ("arms", "nude") else f"{R.CACHE}/{name}.npz"))
    if name == "armour": h["tri"] = h["tri"][h["v"][h["tri"]][..., 1].max(1) < .70]          # his knee pads, and not the plates on his arms
    return h


def samples(h, step, seed=0, more=()):
    """Points spread over the surface: position, normal, uv, weights and triangle, and what else is asked for."""
    rng = np.random.default_rng(seed); T = h["tri"]
    p = h["v"][T]; area = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1) / 2
    n = rng.poisson(area / step ** 2 + .35); t = np.repeat(np.arange(len(T)), n)
    a, b = rng.random((2, len(t))); f = a + b > 1; a[f], b[f] = 1 - a[f], 1 - b[f]
    c = np.stack([1 - a - b, a, b], 1)[:, :, None]
    mix = lambda k: (h[k][T[t]] * c).sum(1)  # noqa: E731
    return mix("v").astype(np.float32), mix("n").astype(np.float32), mix("uv").astype(np.float32), mix("w").astype(np.float32), t, *[(h[k][T[t]] * (c if h[k].ndim > 1 else c[..., 0])).sum(1).astype(np.float32) for k in more]


def grid(parts, ball=.030):
    """How far outside them each point of the grid is, and whether air gets there: first as a ball of that radius could, then into every fold from where it got.
    A hole wider than the ball empties him. parts: names, or points."""
    pts = np.concatenate([p if isinstance(p, np.ndarray) else samples(load(p), .0025)[0] for p in parts]); dims = np.ceil((HI - LO) / STEP).astype(int) + 1
    near = np.zeros(dims, bool); ij = np.round((pts - LO) / STEP).astype(int); near[tuple(ij.T)] = True
    near = ndimage.binary_dilation(near, iterations=4); at = np.argwhere(near)
    d, _ = cKDTree(pts).query(LO + at * STEP, workers=4)
    touched = np.ones(dims, bool); touched[tuple(ij.T)] = False; D = np.maximum(ndimage.distance_transform_edt(touched) * STEP, .012).astype(np.float32); D[near] = d
    lab, _ = ndimage.label(D > ball); wide = ndimage.distance_transform_edt(lab != lab[0, 0, 0]) * STEP < ball - .001
    lab, _ = ndimage.label((D > WALL) & wide); out = lab == lab[0, 0, 0]
    f = np.where(out, D - WALL, np.where(D <= WALL, D - WALL, -.01))
    return f.astype(np.float32), out


def outward(v, t):
    """Normals of a surface whose triangles are known to face outwards."""
    n = np.zeros_like(v); f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); [np.add.at(n, t[:, k], f) for k in range(3)]; return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def distance(out): return (ndimage.distance_transform_edt(out) - ndimage.distance_transform_edt(~out)) * STEP


if __name__ == "__main__":
    dressed = {"field": ["trousers", "sewn_shirt", "boots", "gloves", "carrier", "belt"], "jacket": ["trousers", "sewn_jacket", "boots", "gloves"], "shirt": ["trousers", "sewn_shirt", "boots", "gloves"], "tee": ["trousers", "sewn_tee", "arms", "boots", "gloves"]}; out = {}
    for name, parts in dressed.items(): out[name] = ndimage.gaussian_filter(np.clip(distance(grid(parts + ["head_a"])[1]), -.09, .16), 3.5)[::2, ::2, ::2].astype(np.float32); print("[body]", name, flush=True)
    whole = distance(grid(["head_a"])[1]); a = np.round((np.array([-.2, 1.5, -.3]) - LO) / STEP).astype(int); b = np.round((np.array([.2, 2.0, .2]) - LO) / STEP).astype(int); fine = np.clip(whole[a[0]:b[0], a[1]:b[1], a[2]:b[2]], -.09, .16)
    np.savez(f"{R.CACHE}/body.npz", **out, lo=LO, step=2 * STEP, head_step=STEP, head=ndimage.gaussian_filter(fine, 1.1).astype(np.float32), head_lo=LO + a * STEP)
