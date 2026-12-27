"""Solid shapes as distance fields (metres, inside negative), and paint that follows them."""
import numpy as np
from scipy import ndimage

import rig as R
from sdf_noise import fbm, noise  # noqa: F401

V = lambda *a: np.array(a, float)  # noqa: E731
norm = lambda a: a / np.linalg.norm(a)  # noqa: E731
_b = np.load(f"{R.CACHE}/body.npz"); _lo, _st = _b["lo"], float(_b["step"]); _co = ndimage.spline_filter(_b["field"].astype(np.float64), order=3)


def body(p):
    """How far outside his clothes a point is, folds smoothed away."""
    return ndimage.map_coordinates(_co, ((p - _lo) / _st).T, order=3, prefilter=False, mode="nearest")


_co2 = ndimage.spline_filter(_b["jacket"].astype(np.float64), order=3)


def jacketf(p):
    """The same with a field jacket on."""
    return ndimage.map_coordinates(_co2, ((p - _lo) / _st).T, order=3, prefilter=False, mode="nearest")


_co3 = ndimage.spline_filter(_b["tee"].astype(np.float64), order=3)


def teef(p):
    """And with a T-shirt."""
    return ndimage.map_coordinates(_co3, ((p - _lo) / _st).T, order=3, prefilter=False, mode="nearest")


_co4 = ndimage.spline_filter(_b["shirt" if "shirt" in _b.files else "tee"].astype(np.float64), order=3)


def shirtf(p):
    """And with a combat shirt and nothing over it: what the squad's plates are fitted to."""
    return ndimage.map_coordinates(_co4, ((p - _lo) / _st).T, order=3, prefilter=False, mode="nearest")


_hc, _hl, _hs = ndimage.spline_filter(_b["head"].astype(np.float64), order=3), _b["head_lo"], float(_b["head_step"])


def headf(p):
    """The same of his bare head alone, with nose and ears still there. Good to a few centimetres round it."""
    return ndimage.map_coordinates(_hc, ((p - _hl) / _hs).T, order=3, prefilter=False, mode="nearest")


def axes(z, up=(0, 1, 0)):
    """Rows: right, up, and the given direction."""
    z = norm(np.asarray(z, float)); x = norm(np.cross(up, z)); return np.stack([x, np.cross(z, x), z])


def loc(p, c, A=None):
    q = p - np.asarray(c); return q if A is None else q @ np.asarray(A).T


def box(q, half, r=.01):
    d = np.abs(q) - (np.asarray(half) - r); return np.linalg.norm(np.maximum(d, 0), axis=1) + np.minimum(d.max(1), 0) - r


def ell(q, rad):
    rad = np.asarray(rad); a = np.linalg.norm(q / rad, axis=1); b = np.linalg.norm(q / rad ** 2, axis=1); return a * (a - 1) / np.maximum(b, 1e-6)


def sup(q, rad, n=2.6):
    """Between an ellipsoid and a box."""
    rad = np.asarray(rad); a = (np.abs(q / rad) ** n).sum(1) ** (1 / n); g = np.linalg.norm(q / rad, axis=1) / np.maximum(np.linalg.norm(q, axis=1), 1e-6)
    return (a - 1) / np.maximum(g, 1e-6)


def cyl(q, r, h, e=.004):
    """Along the local z."""
    d = np.stack([np.linalg.norm(q[:, :2], axis=1) - r + e, np.abs(q[:, 2]) - h + e], 1); return np.linalg.norm(np.maximum(d, 0), axis=1) + np.minimum(d.max(1), 0) - e


def cap(p, a, b, r):
    a, b = V(*a), V(*b); ab = b - a; t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1); return np.linalg.norm(p - a - t[:, None] * ab, axis=1) - r


def join(a, b, k=0.):
    if not k: return np.minimum(a, b)
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b + (a - b) * h - k * h * (1 - h)


def meet(a, b, k=0.): return -join(-a, -b, k)
def cut(a, b, k=0.): return -join(-a, b, k)
def outline(y, z, pts):
    """How far outside a closed line of points (z, y) in the side view."""
    P = np.asarray(pts, float)[:, ::-1]; Q = np.roll(P, -1, 0); q = np.stack([y, z], 1); d = np.full(len(q), 9.); inside = np.zeros(len(q), bool)
    for a, b in zip(P, Q):
        e = b - a; w = q - a; k = np.clip(w @ e / max(e @ e, 1e-12), 0, 1); d = np.minimum(d, np.linalg.norm(w - k[:, None] * e, axis=1)); c = (a[0] > q[:, 0]) != (b[0] > q[:, 0]); inside ^= c & (q[:, 1] < (b[1] - a[1]) * (q[:, 0] - a[0]) / (e[0] if e[0] else 1e-9) + a[1])
    return np.where(inside, -d, d)


def stroke(u, v, pts):
    """How far from an open line of points (u, v)."""
    P = np.asarray(pts, float); q = np.stack([u, v], 1); d = np.full(len(q), 9.)
    for a, b in zip(P[:-1], P[1:]): e = b - a; w = q - a; d = np.minimum(d, np.linalg.norm(w - np.clip(w @ e / (e @ e), 0, 1)[:, None] * e, axis=1))
    return d


def slab(p, pts, half, chamfer=.004, soft=.0008):
    """A side view of so many points cut out of a plate so thick (half may differ from place to place), its edges chamfered."""
    a, b = outline(p[:, 1], p[:, 2], pts), np.abs(p[:, 0]) - half; return meet(meet(a, b, soft), (a + b + chamfer) * .7071, soft)


def skin(d, t): return np.abs(d) - t / 2


def groove(x, w=.0022):
    """1 in the middle of a line, 0 outside it."""
    return np.clip(1 - np.abs(x) / w, 0, 1)


def bands(x, period, w):
    return groove((x + period / 2) % period - period / 2, w)


def grad(f, p, e=.0012):
    g = np.stack([f(p + V(*(e * (np.arange(3) == i)))) - f(p - V(*(e * (np.arange(3) == i)))) for i in range(3)], 1)
    return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)


_edges = []                                                                   # several coats of paint ask the same of the same points


def edge(f, p, h=.006):
    """Above 0 on outer edges, below 0 in corners."""
    for g, q, k, e in _edges:
        if g is f and q is p and k == h: return e
    e = _edge(f, p, h); _edges.insert(0, (f, p, h, e)); del _edges[3:]; return e


def _edge(f, p, h):
    """Above 0 on outer edges, below 0 in corners."""
    s = 0
    for d in ((1, 0, 0), (0, 1, 0), (0, 0, 1), (.6, .6, .5), (.6, -.6, .5), (-.6, .6, .5)):
        d = V(*d) * h; s = s + f(p + d) + f(p - d)
    return (s / 12 - f(p)) / h
