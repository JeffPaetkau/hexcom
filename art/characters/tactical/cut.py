"""The wearer's body and the garments cut for him, before they are hung on him.  $SGT_PYIMG -I cut.py  -> <cache>/cut_{body,jacket,shirt,tee}.npz

A garment starts as a skin some way off the body (looser at the belly and the elbow, close at shoulder, cuff and collar), open at hem, cuffs and neck.
It is cut longer than he is, so that when tailor.py hangs it on him the cloth has somewhere to go: into folds.
v: where it starts, in the rest pose; rest: the same cloth laid out as it was cut; pin: how firmly it is held (cuffs, collar, belt); w: bones
"""
import os
import sys

import numpy as np
from scipy import ndimage
from scipy.sparse import coo_matrix, diags
from scipy.spatial import cKDTree
from skimage import measure

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E402
import shell as S  # noqa: E402

B, REST = R.B, R.REST


def arm(p):
    """How far along the arm a point lies: 0 at the shoulder, 1 at the elbow, 2 at the wrist; how far it is from the arm's middle; and the way along it."""
    q = np.abs(p) * [1, 0, 0] + p * [0, 1, 1]; a, b, c = REST[B["UpperArmR"]], REST[B["LowerArmR"]], REST[B["HandR"]]
    s = (q - a) @ (b - a) / ((b - a) @ (b - a)); t = (q - b) @ (c - b) / ((c - b) @ (c - b)); u = np.where(t > 0, 1 + t, np.minimum(s, 1))
    mid = np.where((t > 0)[:, None], b + np.clip(t, 0, 1.2)[:, None] * (c - b), a + np.clip(s, -.3, 1)[:, None] * (b - a)); return u, np.linalg.norm(q - mid, axis=1)


def step(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def field():
    """How far a point is outside the man himself: MakeHuman's, bare from the belt up, in Morgan's trousers, gloves and boots."""
    _, out = S.grid(["trousers", "nude", "gloves", "boots"]); d = ((ndimage.distance_transform_edt(out) - ndimage.distance_transform_edt(~out)) * S.STEP + S.WALL).astype(np.float32); return ndimage.gaussian_filter(d, 1.3)


def mesh(f, level=0.):
    v, t, _, _ = measure.marching_cubes(f[::2, ::2, ::2], level, spacing=(2 * S.STEP,) * 3); v = v + S.LO; return whole(v, t)


def whole(v, t):
    """The biggest piece of it, facing outwards."""
    n = len(v); e = np.concatenate([t[:, :2], t[:, 1:]]); from_ = coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (n, n))
    from scipy.sparse.csgraph import connected_components
    lab = connected_components(from_, directed=False)[1]; big = np.argmax(np.bincount(lab)); keep = lab == big; to = np.cumsum(keep) - 1; t = to[t[keep[t[:, 0]]]]; v = v[keep]
    return v, t if S.outward(v, t)[np.argmax(v[:, 1])][1] > 0 and np.sum(v[t[:, 0]] * np.cross(v[t[:, 1]], v[t[:, 2]])) > 0 else t[:, ::-1]


def even(v, t, turns=12):
    """Slides the points along the surface until the triangles are much alike: a spring for every edge wants no slivers. """
    v = v.astype(float).copy(); n = len(v); e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]); _, inv, cnt = np.unique(np.sort(e, 1), axis=0, return_inverse=True, return_counts=True); rim = np.zeros(n, bool); edge = e[cnt[inv.reshape(-1)] == 1]; rim[edge.ravel()] = True; E = coo_matrix((np.ones(2 * len(edge)), (np.r_[edge[:, 0], edge[:, 1]], np.r_[edge[:, 1], edge[:, 0]])), (n, n)).tocsr(); E = diags(1 / np.maximum(np.asarray(E.sum(1)).ravel(), 1)) @ E
    A = coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (n, n)).tocsr(); A = A + A.T; A.data[:] = 1; A = diags(1 / np.maximum(np.asarray(A.sum(1)).ravel(), 1)) @ A
    for _ in range(40): d = E @ v - v; v[rim] += .5 * d[rim]                                                     # the cut edges, which the grid left toothed, run smooth
    for _ in range(turns): N = S.outward(v, t); d = A @ v - v; d -= .85 * (d * N).sum(1, keepdims=True) * N; d[rim] = 0; v = v + .6 * d
    return v


def weights(v, t, wide=.035):
    """Bones for cloth: those of Morgan's own clothes near it, smoothed over a hand's breadth so that no fold is torn when it is carried back."""
    P, W = [], []
    for part in ("trousers", "shirt", "gloves"): o = S.samples(S.load(part), .006); P.append(o[0]); W.append(o[3])
    P, W = np.concatenate(P), np.concatenate(W); d, k = cKDTree(P).query(v, k=160); g = np.exp(-((d - d[:, :1]) / wide) ** 2); w = (W[k] * g[..., None]).sum(1)
    # an arm hanging close to the ribs must not take hold of them, nor they of it
    u, r = arm(v); side = np.where(v[:, 0] > 0, "R", "L"); trunk = step(u, .30, .05); arms = [B[n + s] for n in ("UpperArm", "LowerArm", "Hand", "Fingers") for s in "LR"]
    w[:, arms] *= 1 - (step(r, .085, .135) * (u < .9))[:, None]; w /= np.maximum(w.sum(1, keepdims=True), 1e-9); n = len(v); e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]); A = coo_matrix((np.ones(2 * len(e)), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (n, n)).tocsr(); A = diags(1 / np.asarray(A.sum(1)).ravel()) @ A
    for _ in range(int(wide / .0011)): w = .4 * w + .6 * (A @ w)
    return w.astype(np.float32)


# off: how far from the body at (trunk, shoulder, upper arm, forearm, cuff, neck); ends: hem height, sleeve's end, collar height at the nape; more: how much longer it is cut (sleeve, trunk)
CUTS = {
    "jacket": dict(off=(.030, .012, .021, .021, .012, .017), ends=(.865, 1.90, 1.622), more=(.14, .055), belt=1.035),
    "shirt": dict(off=(.010, .012, .025, .024, .012, .010), ends=(.960, 1.90, 1.590), more=(.14, .0), belt=None),
    "tee": dict(off=(.020, .007, .016, .016, .016, .003), ends=(.955, .60, 1.592), more=(.04, .035), belt=1.030),
}


def cut(f, name):
    c = CUTS[name]; dims = f.shape; g = np.stack(np.meshgrid(*[np.arange(n) * S.STEP + l for n, l in zip(dims, S.LO)], indexing="ij"), -1).reshape(-1, 3); near = np.abs(f.ravel()) < .06; p = g[near]; u, r = arm(p); y = p[:, 1]
    trunk, shoulder, upper, fore, cuff, neck = c["off"]; sleeve = np.interp(u, [.0, .22, .45, .95, 1.15, 1.6, 1.84, 1.95], [shoulder, shoulder, upper, upper + .004, fore + .003, fore, cuff + .003, cuff]); on_arm = step(u, .02, .30) * (r < .115)
    body = trunk + (shoulder - trunk) * step(y, 1.36, 1.52); body = body + (neck - body) * step(y, 1.545, 1.585) * (np.hypot(p[:, 0], p[:, 2] + .03) < .13); off = body * (1 - on_arm) + sleeve * on_arm
    h = np.full(f.size, 1., np.float32); h[near] = f.ravel()[near] - off; h = np.where(f.ravel() < -.05, -1, h).reshape(dims); h = np.clip(h, -.04, .04); soft = np.zeros(f.size, np.float32); soft[near] = on_arm; soft = ndimage.gaussian_filter(soft.reshape(dims), 3); h = ndimage.gaussian_filter(h, 2.2) * soft + ndimage.gaussian_filter(h, 4.5) * (1 - soft); v, t = mesh(h)
    hem, end, top = c["ends"]; u, r = arm(v); neckline = top + .50 * np.minimum(v[:, 2] + .03, 0); keep = (v[:, 1] > hem) & ~((u > end) & (r < .13) & (v[:, 1] < 1.5)) & ~((np.hypot(v[:, 0], v[:, 2] + .03) < (.078 if name == "tee" else .095)) & (v[:, 1] > neckline)); t = t[keep[t].all(1)]
    v, t = whole(v, t); u, r = arm(v); neckline = top + .50 * np.minimum(v[:, 2] + .03, 0); y = v[:, 1]
    v = even(v, t); u, r = arm(v); neckline = top + .50 * np.minimum(v[:, 2] + .03, 0); y = v[:, 1]
    # how it was cut: sleeves longer than the arm, the back and front longer than the trunk
    a, b, w3 = REST[B["UpperArmR"]], REST[B["LowerArmR"]], REST[B["HandR"]]; s = np.sign(v[:, :1]) * [1, 0, 0] + [0, 1, 1]; long, tall = c["more"]; armlike = step(u, .10, .35) * (r < .13); rest = v.astype(np.float64)
    rest += (armlike * long * np.clip(u, 0, 1))[:, None] * (b - a) * s + (armlike * long * np.clip(u - 1, 0, 1.2))[:, None] * (w3 - b) * s; rest[:, 1] -= (1 - armlike) * tall * np.clip(1.50 - y, 0, 1)
    pin = np.maximum.reduce([step(u, end - .10, end - .04) * (r < .13) * (1 if name != "tee" else .25), step(y, neckline - .035, neckline - .01) * (np.hypot(v[:, 0], v[:, 2] + .03) < .14), (np.abs(y - c["belt"]) < .012) * .9 * (r > .1) if c["belt"] else 0 * y, (step(y, 1.10, 1.02) * (r > .1)) if name == "shirt" else 0 * y])
    if name == "shirt": pin = np.maximum(pin, (1 - step(u, -.05, .22)) * .95)                                                        # under the plate carrier it lies still
    np.savez(f"{R.CACHE}/cut_{name}.npz", v=v.astype(np.float32), tri=t.astype(np.int32), rest=rest.astype(np.float32), pin=pin.astype(np.float32), w=weights(v, t)); print("[cut]", name, len(v), len(t), v.min(0).round(3), v.max(0).round(3), flush=True)


if __name__ == "__main__":
    f = field(); v, t = mesh(f + 0.); u, r = arm(v); print("[cut] upper arm radius", np.median(r[(np.abs(u - .5) < .05) & (r < .11)]).round(4), "forearm", np.median(r[(np.abs(u - 1.4) < .05) & (r < .1)]).round(4))
    np.savez(f"{R.CACHE}/cut_body.npz", v=v.astype(np.float32), tri=t.astype(np.int32), w=weights(v, t, .012), f=f); print("[cut] body", len(v), v.min(0).round(3), v.max(0).round(3), flush=True)
    for name in sys.argv[1:] or CUTS: cut(f, name)
