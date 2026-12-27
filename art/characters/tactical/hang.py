"""Carries what tailor.py hung back to the rest pose, where the game's bones expect it, and turns its edges in.  $SGT_PYIMG -I hang.py [garment ...]

  hung_<garment>.npz -> sewn_<garment>.npz: v, n, uv, tri, w, at (where on the cut each point was, for pockets and seams), dip (how deep in a fold), inner (the turned edge)
"""
import os
import sys

import numpy as np
from scipy.sparse import coo_matrix, diags

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E402
from sdf_noise import noise  # noqa: E402
from shell import outward as normals  # noqa: E402


def back(v, w, pose):
    """The other way through the skinning: each point by the inverse of its own blend of bones."""
    M, O = R.pose(pose, 1); o = np.argsort(-w, 1)[:, :4]; u = np.zeros_like(w); np.put_along_axis(u, o, np.take_along_axis(w, o, 1), 1); u = u / u.sum(1, keepdims=True)
    A = np.einsum("nb,bij->nij", u, M); T = u @ (O - np.einsum("bij,bj->bi", M, R.REST)); return np.linalg.solve(A, (v - T)[..., None])[..., 0], u


def collar(v, N, w, cut, rim, to, b):
    """A stand and a fall turned over it, sewn to the neck edge, open in front."""
    top = {i: j for i, j in rim if v[i, 1] > 1.45}; loop = [next(iter(top))]
    while top[loop[-1]] != loop[0]: loop.append(top[loop[-1]])
    p = v[loop]; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(np.concatenate([p, p[:1]]), axis=0), axis=1))]; k = 150; at = np.linspace(0, s[-1], k, endpoint=False); ring = lambda q: np.stack([np.interp(at, s, np.r_[q[:, i], q[:1, i]]) for i in range(q.shape[1])], 1)  # noqa: E731
    p, ww = ring(p), ring(w[loop]); mid = p.mean(0); out = (p - mid) * [1, 0, 1]; out /= np.linalg.norm(out, axis=1, keepdims=True); a = np.abs(np.arctan2(p[:, 0] - .006, -(p[:, 2] - mid[2]))); open_ = np.clip((a - .10) / .22, 0, 1); u = np.stack([np.sin(a) * .1, 0 * a, p[:, 0]], 1); wave = noise(u, .045)
    #        out and up from the seam, in millimetres; the last three are the fall
    path = np.array([(0, -3), (-1, 6), (-2, 16), (-2, 26), (1, 33), (6, 35), (11, 31), (15, 22), (20, 10), (25, -3), (28, -13), (27, -14), (22, -4), (15, 10)]) / 1000.; rows = []
    for i, (o, h) in enumerate(path):
        f = np.clip((i - 4) / 5, 0, 1); lift = h * (.55 + .45 * open_) if h > 0 else h; rows.append(p + out * (o + .004 * f * wave + .003 * f * noise(u + .3, .02))[:, None] * 1. + np.array([0, 1, 0]) * (lift + .003 * f * noise(u + .6, .03))[:, None])
    q = np.stack(rows); m = len(path); g = np.arange(k); n = (g + 1) % k; f = []
    shut = open_ < .02                                                          # nothing right in front: there the two halves meet and part
    for i in range(m - 1):
        for x, y in zip(g, n):
            if i > 3 and (shut[x] or shut[y]): continue
            f += [[i * k + x, i * k + y, (i + 1) * k + x], [i * k + y, (i + 1) * k + y, (i + 1) * k + x]]
    V, T = q.reshape(-1, 3), np.array(f); c = V[T].mean(1); face = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); fall = (T[:, 0] // k >= 7) & (T[:, 0] // k <= 9); T = T if (face[fall] * out[T[fall, 0] % k]).sum() > 0 else T[:, ::-1]
    return V, T, np.tile(ww, (m, 1)), np.tile([0, 1.70, .3], (len(V), 1)), np.where(np.arange(len(V)) // k > 10, .012, np.where(np.arange(len(V)) // k < 3, .006, 0))


for name in sys.argv[1:] or ("jacket", "shirt", "tee"):
    d = np.load(f"{R.CACHE}/cut_{name}.npz"); h = np.load(f"{R.CACHE}/hung_{name}.npz"); t = d["tri"].astype(int); n = len(d["v"]); e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]])
    A = coo_matrix((np.ones(len(e) * 2), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (n, n)).tocsr(); A.data[:] = 1; A = diags(1 / np.maximum(np.asarray(A.sum(1)).ravel(), 1)) @ A
    v = h["v"].astype(np.float64); v = v + .5 * (A @ v - v);
    for _ in range(60):     # where it snagged and stands on edge, the knot is combed out
        N = normals(v, t); f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); f /= np.maximum(np.linalg.norm(f, axis=1, keepdims=True), 1e-12); m = N.copy()
        for _ in range(4): m = A @ m
        m /= np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9); bad = np.zeros(n); np.maximum.at(bad, t.ravel(), np.repeat(np.clip(.45 - (f * m[t].mean(1)).sum(1), 0, 1) > 0, 3)); bad = np.clip(2 * (A @ (A @ bad)), 0, 1)
        if bad.sum() == 0: break
        v = v + (.7 * bad)[:, None] * (A @ v - v)
    print("[hang]", name, "knots left", int((bad > .5).sum())); v, w = back(v, d["w"].astype(np.float64), str(h["pose"])); N = normals(v, t); flat = v.copy()
    for _ in range(90): flat = flat + .6 * (A @ flat - flat)
    dip = ((flat - v) * N).sum(1)
    # the edges: a hem turned in, so that nobody looks through the cloth as through paper
    key = np.sort(e, 1); _, inv, cnt = np.unique(key, axis=0, return_inverse=True, return_counts=True); rim = e[cnt[inv.reshape(-1)] == 1]; b = np.unique(rim); on = np.zeros(n, bool); on[b] = True; inn = np.zeros((n, 3))
    E = coo_matrix((np.ones(len(rim) * 2), (np.r_[rim[:, 0], rim[:, 1]], np.r_[rim[:, 1], rim[:, 0]])), (n, n)).tocsr(); L = diags(1 / np.maximum(np.asarray(E.sum(1)).ravel(), 1)) @ E; was = v.copy()
    for _ in range(40): v[b] += .5 * (L @ v - v)[b]                             # the scissors' steps out of the edge, and the cloth behind it follows
    move = v - was
    for _ in range(12): m = A @ move; m[b] = move[b]; move = m
    v = was + move; N = normals(v, t); inn = np.zeros((n, 3))
    for i, j in ((0, 1), (1, 0)): k = on[e[:, i]] & ~on[e[:, j]]; np.add.at(inn, e[k, i], v[e[k, j]] - v[e[k, i]])
    M = np.zeros((n, 3)); M[b] = N[b]
    for _ in range(25): inn, M = .5 * inn + .5 * (L @ inn), .5 * M + .5 * (L @ M)  # turned in evenly, not each point its own way
    M = M[b] / np.maximum(np.linalg.norm(M[b], axis=1, keepdims=True), 1e-9); inn = inn[b] - M * (inn[b] * M).sum(1, keepdims=True); inn = inn / np.maximum(np.linalg.norm(inn, axis=1, keepdims=True), 1e-9); to = np.full(n, -1); to[b] = np.arange(len(b)); r1, r2 = v[b] - M * .0030 + inn * .002, v[b] - M * .0055 + inn * .014; f = []
    for i, j in rim: x, y = to[i], to[j]; p, q = n + x, n + y; p2, q2 = p + len(b), q + len(b); f += [[j, i, p], [j, p, q], [q, p, p2], [q, p2, q2]]
    if name == "jacket": v, t, w, d_at, dip, V_, T_, W_, at_, dip_ = v, t, w, d["v"], dip, *collar(v, N, w, d["v"], rim, to, b)
    V = np.concatenate([v, r1, r2]); T = np.concatenate([t, f]); W = np.concatenate([w, w[b], w[b]]); at = np.concatenate([d["v"], d["v"][b], d["v"][b]]); inner = np.r_[np.zeros(n), np.full(2 * len(b), 1.)]; dip = np.r_[dip, np.full(2 * len(b), .004)]
    if name == "jacket": T = np.concatenate([T, T_ + len(V)]); V, W, at, dip, inner = np.concatenate([V, V_]), np.concatenate([W, W_]), np.concatenate([at, at_]), np.r_[dip, dip_], np.r_[inner, np.zeros(len(V_))]
    np.savez(f"{R.CACHE}/sewn_{name}.npz", v=V.astype(np.float32), n=normals(V, T).astype(np.float32), uv=np.zeros((len(V), 2), np.float32), tri=T.astype(np.int32), w=W.astype(np.float32), at=at.astype(np.float32), dip=dip.astype(np.float32), inner=inner.astype(np.float32))
    print("[hang]", name, len(T), "folds mm", (1000 * np.percentile(dip, [2, 25, 75, 98])).round(1), v.min(0).round(3), v.max(0).round(3), flush=True)
