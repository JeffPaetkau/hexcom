"""One closed skin round several of Morgan's parts, and the smooth distance field of his body that armour is fitted to.

  $SGT_PYIMG -I shell.py     (1 min)  -> shell_squad.npz (clothes, plate carrier, belt and knee pads), shell_enemy.npz (clothes only), shell_off.npz (in a T-shirt): v, tri, w
                                        body.npz: field, lo, step; jacket: the same with the jacket on; head: finer, for what is worn on the head

His parts are open surfaces lying inside one another. A 5 mm grid closed from the outside gives the one skin anybody can see.
"""
import os
import sys

import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix, diags
from skimage import measure

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E402

STEP, WALL = .004, .0040
LO, HI = np.array([-.76, -.04, -.50]), np.array([.76, 2.0, .36])


def load(name):
    if name == "neck": return neck()
    if name.startswith("loft"): return loft(.885 if name == "loft" else 1.02)
    h = dict(np.load(f"{R.CACHE}/{name}.npz" if name.startswith("head_") or name == "arms" else f"{R.HI}/hi_{dict(tee='shirt').get(name, name)}.npz"))
    if name == "tee": h["cut"] = tee                                                           # his shirt without sleeves and collar
    if name == "armour": h["tri"] = h["tri"][h["v"][h["tri"]][..., 1].max(1) < .70]          # his knee pads, and not the plates on his arms
    return h


def tee(p):
    """What is left of a shirt when it is a T-shirt: down to the middle of the upper arm, up to the root of the neck."""
    q = p * [0, 1, 1] + np.abs(p) * [1, 0, 0]; a, b = R.REST[R.B["UpperArmR"]], R.REST[R.B["LowerArmR"]]; return ((q - a) @ (b - a) / ((b - a) @ (b - a)) < .56) & (p[:, 1] < np.where(np.hypot(p[:, 0] / 1.12, p[:, 2] + .030) > .080, np.where((np.abs(p[:, 0]) < .088) & (p[:, 2] < -.02), 1.47, np.where(np.abs(p[:, 0]) > .118, 1.70, np.where(np.abs(p[:, 0]) > .088, 1.634, 1.610) + .55 * np.minimum(p[:, 2] + .03, 0))), 1.47))


def loft(hem):
    """The body of a jacket or T-shirt: round him at every height goes a line that lies on whatever stands out furthest there, his waistband or his shirt,
    and dips into nothing. Down to the hem."""
    P, W = [], []
    for part in ("shirt", "trousers"): o = samples(load(part), .004); k = (o[3][:, [i for n, i in R.B.items() if "Arm" in n or "Hand" in n or "Fingers" in n]].sum(1) < .25) & (o[0][:, 1] > .80) & (o[0][:, 1] < 1.52); P.append(o[0][k]); W.append(o[3][k])
    P, W = np.concatenate(P), np.concatenate(W); ys = np.arange(.82, 1.50, .008); na = 120; mid = np.interp(P[:, 1], ys, ndimage.gaussian_filter1d([P[np.abs(P[:, 1] - y) < .02][:, 2].max() / 2 + P[np.abs(P[:, 1] - y) < .02][:, 2].min() / 2 for y in ys], 5))
    zc = ndimage.gaussian_filter1d([(P[np.abs(P[:, 1] - y) < .02][:, 2].max() + P[np.abs(P[:, 1] - y) < .02][:, 2].min()) / 2 for y in ys], 5); an = np.arctan2(P[:, 0], P[:, 2] - mid); ra = np.hypot(P[:, 0], P[:, 2] - mid); I = np.round((P[:, 1] - ys[0]) / .008).astype(int).clip(0, len(ys) - 1); J = np.floor((an / (2 * np.pi) % 1) * na).astype(int) % na
    r = np.zeros((len(ys), na)); np.maximum.at(r, (I, J), ra); r = ndimage.maximum_filter(r, (3, 3), mode=("nearest", "wrap")); full = ndimage.grey_closing(r, (15, 21), mode=("nearest", "wrap")); r = ndimage.gaussian_filter(.65 * full + .35 * r, (4, 3), mode=("nearest", "wrap")) + .002
    r = np.maximum(r, (.95 if hem < 1 else .91) * np.maximum.accumulate(np.where((ys < 1.40)[:, None], r, 0)[::-1])[::-1]); r = ndimage.gaussian_filter(r, (3, 2), mode=("nearest", "wrap"))       # it hangs from his chest, and does not follow his waist
    keep = (ys >= hem) & (ys < 1.492); ys, zc, r = ys[keep], zc[keep], r[keep]; a = (np.arange(na) + .5) / na * 2 * np.pi; v = np.stack([r * np.sin(a), np.repeat(ys[:, None], na, 1), zc[:, None] + r * np.cos(a)], -1)
    k = np.linspace(0, 1, 13)[1:, None]; z = -.030 + .080 * np.cos(a); ring = np.stack([.080 * 1.06 * np.sin(a), 1.572 + .40 * np.minimum(z + .030, 0), z], -1); top = v[-1]        # and over it to the neckline
    v = np.concatenate([v, np.stack([top[:, 0] + (ring[:, 0] - top[:, 0]) * k, top[:, 1] + (ring[:, 1] - top[:, 1]) * np.sin(k * np.pi / 2), top[:, 2] + (ring[:, 2] - top[:, 2]) * k], -1)]); m = len(v); v = v.reshape(-1, 3); zc = np.r_[zc, np.full(12, -.03)]
    q = np.array([[i * na + j, i * na + (j + 1) % na, (i + 1) * na + j, (i + 1) * na + (j + 1) % na] for i in range(m - 1) for j in range(na)]); t = np.concatenate([q[:, [0, 1, 2]], q[:, [1, 3, 2]]]); n = v - np.stack([0 * v[:, 0], v[:, 1], np.repeat(zc, na)], 1); n[-12 * na:, 1] = .12; n /= np.linalg.norm(n, axis=1, keepdims=True); w = W[cKDTree(P).query(v, k=20)[1]].mean(1)
    return dict(v=v.astype(np.float32), n=n.astype(np.float32), uv=np.zeros((len(v), 2), np.float32), tri=t.astype(np.int32), w=w.astype(np.float32))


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
    out = mix("v").astype(np.float32), mix("n").astype(np.float32), mix("uv").astype(np.float32), mix("w").astype(np.float32), t
    if "cut" in h: k = h["cut"](out[0]); return tuple(o[k] for o in out)
    return out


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


def normals(v, t):
    n = np.zeros_like(v); f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); [np.add.at(n, t[:, k], f) for k in range(3)]; n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); return n if n[np.argmax(v[:, 1])][1] > 0 else -n


def loose(v, t, w, jacket):
    """His shirt was cut to lie under a plate carrier and shows every muscle. A field jacket or a T-shirt hangs a centimetre off him, straight from
    shoulders and chest, and has folds of its own. Also how deep each point lies in a fold (m)."""
    from sdf_noise import fbm, noise
    B = R.B; n = len(v); e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]); A = coo_matrix((np.ones(len(e) * 2, np.float32), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (n, n)).tocsr(); A.data[:] = 1; A = diags(1 / np.maximum(np.asarray(A.sum(1)).ravel(), 1)) @ A; A = A.astype(np.float32); v = v.astype(np.float32)
    def calm(v, k, turns):
        for _ in range(turns): v = v + k[:, None] * .6 * (A @ v - v)
        return v
    y = v[:, 1]; trunk = np.clip(w[:, [B[x] for x in ("Spine", "Chest", "ClavicleL", "ClavicleR", "Neck")]].sum(1) + w[:, [B["Pelvis"], B["ThighL"], B["ThighR"]]].sum(1) * np.clip((y - (.885 if jacket else 1.02)) / .02, 0, 1), 0, 1) * np.clip((1.560 - y) / .03, 0, 1); upper = w[:, [B["UpperArmL"], B["UpperArmR"]]].sum(1); lower = w[:, [B["LowerArmL"], B["LowerArmR"]]].sum(1) * jacket
    v = calm(v, trunk, 130); v = calm(v, upper, 45); N = normals(v, t); k = np.clip(trunk + .55 * upper + .45 * lower, 0, 1) * np.clip((1.57 - y) / .04, 0, 1) * np.clip(np.linalg.norm(np.abs(v) * [1, 1, 0] + v * [0, 0, 1] - R.REST[B["HandR"]], axis=1) / .10 - .55, 0, 1)
    ridge = lambda q, size, i=0: 1 - 1.25 * np.abs(noise(q + .02 * fbm(q, .15)[:, None], size, i))  # noqa: E731    broad hollows between narrow crests, as cloth lies
    slant = v @ np.array([[1, .45, 0], [-.45, 1.5, 0], [0, 0, 1]]).T; big = ridge(slant, .115); small = ridge(v * [1, 1.8, 1], .048, 1); belt = np.exp(-((y - 1.085) / .045) ** 2) * np.sin(y * 2 * np.pi / .034 + 2.2 * noise(v * [1, .4, 1], .10)); a = 1 if jacket else .65
    v = v + (N * (k * (.0045 + a * (.0062 * big + .0026 * small + .0042 * belt * (trunk > .5))))[:, None]).astype(np.float32)
    flat = calm(v, np.ones(n, np.float32), 60); return v, ((flat - v) * normals(v, t)).sum(1)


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
    v, dip = loose(v, t, w, name == "enemy") if name in ("enemy", "off") else (v, np.zeros(len(v)))
    np.savez(f"{R.CACHE}/shell_{name}.npz", v=v.astype(np.float32), tri=t.astype(np.int32), w=w.astype(np.float32), n=normals(v, t).astype(np.float32), dip=dip.astype(np.float32))
    print("[shell]", name, len(v), len(t), v.min(0).round(3), v.max(0).round(3), flush=True)
    return f, out


UNDER = ["trousers", "shirt", "boots", "gloves", "neck"]
JACKET = UNDER + ["loft"]
GEAR = ["carrier", "belt", "armour"]
BARE = ["trousers", "loft_tee", "tee", "arms", "boots", "gloves", "neck"]


def distance(out): return (ndimage.distance_transform_edt(out) - ndimage.distance_transform_edt(~out)) * STEP


if __name__ == "__main__":
    want = sys.argv[1:] or ["enemy", "off", "squad", "body"]
    for name, parts in (("enemy", JACKET), ("off", BARE), ("squad", UNDER + GEAR)):
        if name in want: skin(parts, name, parts)
    if "body" not in want: raise SystemExit
    whole = distance(grid(UNDER + ["head_a"])[1]); a = np.round((np.array([-.2, 1.5, -.3]) - LO) / STEP).astype(int); b = np.round((np.array([.2, 2.0, .2]) - LO) / STEP).astype(int)
    coat = ndimage.gaussian_filter(np.clip(distance(grid(JACKET)[1]), -.09, .16), 3.0)[::2, ::2, ::2].astype(np.float32)
    fine = np.clip(whole[a[0]:b[0], a[1]:b[1], a[2]:b[2]], -.09, .16)
    np.savez(f"{R.CACHE}/body.npz", jacket=coat, field=ndimage.gaussian_filter(np.clip(whole, -.09, .16), 4.0)[::2, ::2, ::2].astype(np.float32), lo=LO, step=2 * STEP, head_step=STEP, head=ndimage.gaussian_filter(fine, 1.1).astype(np.float32), head_lo=LO + a * STEP)
