"""One closed skin round several of Morgan's parts, and the smooth distance field of his body that armour is fitted to.

  $SGT_PYIMG -I shell.py     (1 min)  -> shell_squad.npz (clothes, plate carrier, belt and knee pads), shell_enemy.npz (clothes only), shell_off.npz (in a T-shirt): v, tri, w
                                        body.npz: field, lo, step, and head: the same, finer, for what is worn on the head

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

STEP, WALL = .004, .0040
LO, HI = np.array([-.76, -.04, -.50]), np.array([.76, 2.0, .36])


def load(name):
    if name == "neck": return neck()
    h = dict(np.load(f"{R.CACHE}/{name}.npz" if name.startswith("head_") or name == "arms" else f"{R.HI}/hi_{dict(tee='shirt').get(name, name)}.npz"))
    if name == "tee":                                                                         # his shirt with the sleeves and the collar cut off
        q = h["v"][h["tri"]].mean(1); q[:, 0] = np.abs(q[:, 0]); a, b = R.REST[R.B["UpperArmR"]], R.REST[R.B["LowerArmR"]]; h["tri"] = h["tri"][((q - a) @ (b - a) / ((b - a) @ (b - a)) < .58) & (q[:, 1] < 1.552 + .10 * np.abs(q[:, 2] + .02))]
    if name == "armour": h["tri"] = h["tri"][h["v"][h["tri"]][..., 1].max(1) < .70]          # his knee pads, and not the plates on his arms
    return h


def neck():
    """What closes the collar: a head's neck, a little thinner, with a lid. Nobody sees it."""
    h = dict(np.load(f"{R.CACHE}/head_a.npz")); v = h["v"]; low = v[:, 1] < 1.672; h["tri"] = h["tri"][low[h["tri"]].all(1)]; c = np.array([0, 0, -.045])
    h["v"] = np.where(np.abs(v - c) * [1, 0, 1] > 0, c + (v - c) * [.86, 1, .86], v).astype(np.float32); n = len(v); r = np.linspace(0, 2 * np.pi, 25)[:-1]
    lid = np.stack([.062 * np.cos(r), 0 * r + 1.666, -.045 + .062 * np.sin(r)], 1); h["v"] = np.concatenate([h["v"], [[0, 1.672, -.045]], lid]).astype(np.float32); m = len(lid) + 1
    h["n"] = np.concatenate([h["n"], np.tile([[0, 1, 0]], (m, 1))]).astype(np.float32); h["uv"] = np.concatenate([h["uv"], np.full((m, 2), .5)]).astype(np.float32); w = np.zeros((m, 23), np.float32); w[:, R.B["Neck"]] = 1; h["w"] = np.concatenate([h["w"], w])
    h["tri"] = np.concatenate([h["tri"], [[n, n + 1 + i, n + 1 + (i + 1) % len(lid)] for i in range(len(lid))]]).astype(np.int32); return h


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
    # What air can reach: first as a ball of 14 mm radius could, then into every fold from there. So it never gets in at the collar and fills him.
    lab, _ = ndimage.label(D > .014); wide = ndimage.distance_transform_edt(lab != lab[0, 0, 0]) * STEP < .013
    lab, _ = ndimage.label((D > WALL) & wide); out = lab == lab[0, 0, 0]
    f = np.where(out, D, np.minimum(D, WALL * .5) - WALL * 2).astype(np.float32) - WALL * 0
    f = np.where(out, D - WALL, np.where(D <= WALL, D - WALL, -.01))
    return f.astype(np.float32), out


def loose(v, t, w, arms):
    """His shirt was cut to lie under a plate carrier. A field jacket hangs a centimetre off him and has folds of its own."""
    from sdf_noise import fbm
    n = np.zeros_like(v); f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); [np.add.at(n, t[:, k], f) for k in range(3)]; n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); B = R.B
    if n[np.argmax(v[:, 1])][1] < 0: n = -n
    body = w[:, [B["Spine"], B["Chest"], B["ClavicleL"], B["ClavicleR"]]].sum(1) + .75 * w[:, B["Pelvis"]] * np.clip((v[:, 1] - 1.02) / .06, 0, 1); limbs = w[:, [B["UpperArmL"], B["UpperArmR"]]].sum(1) + .8 * w[:, [B["LowerArmL"], B["LowerArmR"]]].sum(1) * arms
    k = np.clip(body + limbs, 0, 1) * np.clip((1.565 - v[:, 1]) / .05, 0, 1); cuff = np.clip(np.linalg.norm(np.abs(v) * [1, 1, 0] + v * [0, 0, 1] - R.REST[B["HandR"]], axis=1) / .10 - .55, 0, 1); q = v * [1, 1.9, 1]
    return v + n * (k * cuff * (.0085 + .0085 * np.clip(fbm(q, .085), -1.1, 1.6) + .0035 * fbm(q, .034, 1)))[:, None]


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
    if name in ("enemy", "off"): v = loose(v, t, w, name == "enemy")
    np.savez(f"{R.CACHE}/shell_{name}.npz", v=v.astype(np.float32), tri=t.astype(np.int32), w=w.astype(np.float32))
    print("[shell]", name, len(v), len(t), v.min(0).round(3), v.max(0).round(3), flush=True)
    return f, out


UNDER = ["trousers", "shirt", "boots", "gloves", "neck"]
GEAR = ["carrier", "belt", "armour"]
BARE = ["trousers", "tee", "arms", "boots", "gloves", "neck"]


def distance(out): return (ndimage.distance_transform_edt(out) - ndimage.distance_transform_edt(~out)) * STEP


if __name__ == "__main__":
    want = sys.argv[1:] or ["enemy", "off", "squad", "body"]
    for name, parts in (("enemy", UNDER), ("off", BARE), ("squad", UNDER + GEAR)):
        if name in want: skin(parts, name, parts)
    if "body" not in want: raise SystemExit
    whole = distance(grid(UNDER + ["head_a"])[1]); a = np.round((np.array([-.2, 1.5, -.3]) - LO) / STEP).astype(int); b = np.round((np.array([.2, 2.0, .2]) - LO) / STEP).astype(int)
    fine = np.clip(whole[a[0]:b[0], a[1]:b[1], a[2]:b[2]], -.09, .16)
    np.savez(f"{R.CACHE}/body.npz", field=ndimage.gaussian_filter(np.clip(whole, -.09, .16), 4.0)[::2, ::2, ::2].astype(np.float32), lo=LO, step=2 * STEP, head_step=STEP, head=ndimage.gaussian_filter(fine, 1.1).astype(np.float32), head_lo=LO + a * STEP)
