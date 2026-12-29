"""Every piece of gear as a dense mesh, for the decimator. Uses gear.py. (1 min)"""
import os, sys, time
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from skimage import measure
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R, gear as G, weapons as WP  # noqa: E401,E402
from sdf import grad  # noqa: E402
from shell import load  # noqa: E402


def tidy(v, t):
    """Without the crumbs that culling the hidden side leaves (parts under 1 % of the piece) and the points nobody uses."""
    c, part = connected_components(coo_matrix((np.ones(len(t) * 2), (np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]])), (len(v), len(v))), False)
    t = t[np.bincount(part[t[:, 0]], minlength=c)[part[t[:, 0]]] >= len(t) * .01]
    used = np.unique(t); to = np.full(len(v), -1); to[used] = np.arange(len(used)); return v[used], to[t]


def balls(h):
    """His eyes as two half globes."""
    out = []; n = 0
    for c in h["eyes"]:
        r = float(h["ball"].mean()); a = np.linspace(0, 2 * np.pi, 19)[:-1]; t = np.linspace(.08, 1.35, 7); v = np.array([[np.sin(x) * np.cos(y), np.sin(x) * np.sin(y), -np.cos(x)] for x in t for y in a] + [[0, 0, -1.]]) * r + c; k = len(a)
        f = [[i * k + j, i * k + (j + 1) % k, (i + 1) * k + j] for i in range(6) for j in range(k)] + [[i * k + (j + 1) % k, (i + 1) * k + (j + 1) % k, (i + 1) * k + j] for i in range(6) for j in range(k)] + [[len(v) - 1, (j + 1) % k, j] for j in range(k)]
        f = np.array(f); m = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]); back = (m * (v[f].mean(1) - c)).sum(1) < 0; f[back] = f[back][:, ::-1]; out.append((v, f + n)); n += len(v)
    return np.concatenate([v for v, _ in out]), np.concatenate([f for _, f in out])


def field(p, n, k=4):
    """The distances at every point of a grid: asked at every fourth, and at the others only where the surface can be near."""
    at = lambda g: np.concatenate([p.f(c) for c in np.array_split(g, max(1, len(g) // 400000))])  # noqa: E731
    m = (n + k - 1) // k + 1; g = np.stack(np.meshgrid(*[p.lo[i] + np.arange(m[i]) * p.step * k for i in range(3)], indexing="ij"), -1).reshape(-1, 3); rough = at(g).reshape(m)
    f = ndimage.map_coordinates(rough, np.stack(np.meshgrid(*[np.arange(x) / k for x in n], indexing="ij")), order=1, mode="nearest"); near = np.argwhere(np.abs(f) < p.step * k * 2.5)
    f[tuple(near.T)] = at(p.lo + near * p.step); return f


def one(job):
    faction, name = job; p = PIECES[faction]()[name]; t0 = time.time()
    if isinstance(p, G.Head):
        h = load("head_" + p.name); u, at = np.unique(h["v"], axis=0, return_inverse=True); t = at.reshape(-1)[h["tri"]]; b, bt = balls(h); return faction, name, np.concatenate([u, b]).astype(np.float32), np.concatenate([t, bt + len(u)]).astype(np.int32), p.tris, "head"
    n = np.ceil((p.hi - p.lo) / p.step).astype(int) + 1
    f = np.pad(field(p, n), 1, constant_values=.02)
    if f.min() >= 0: return faction, name, None, None, 0, "EMPTY"
    v, t, _, _ = measure.marching_cubes(f, 0, spacing=(p.step,) * 3); v = v + p.lo - p.step
    touch = (np.abs(v - p.lo).min() < p.step * 1.01) or (np.abs(v - p.hi).min() < p.step * .5)
    m = v[t].mean(1); fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); fn /= np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)
    b = p.under(m); away = (fn * grad(p.under, m, .006)).sum(1); keep = ~((b < .018) & (away < -.45) | (b < -.012) & ((away < .4) | (p.under is not G.headf))) if faction == "kit" else b > -9    # nobody sees the side turned to his body
    if p.hide: keep = ~p.hide(m, fn)
    v, t = tidy(v, t[keep]); return faction, name, v.astype(np.float32), t.astype(np.int32), p.tris, f"{v.min(0).round(2)} {v.max(0).round(2)} {'CLIPPED' if touch else ''} {time.time() - t0:.1f} s"


PIECES = {"kit": G.kit, "weapons": WP.weapons, "rifles": WP.rifles}
if __name__ == "__main__":
    only = [a for a in sys.argv[1:] if a not in PIECES]; which = [a for a in sys.argv[1:] if a in PIECES] or [*PIECES]; jobs = [(f, n) for f in which for n in PIECES[f]() if not only or any(n.startswith(o) for o in only)]
    out = {f: dict(np.load(f"{R.CACHE}/gear_{f}.npz")) if only and os.path.exists(f"{R.CACHE}/gear_{f}.npz") else {} for f in which}
    with ProcessPoolExecutor(int(os.environ.get("SGT_JOBS", 4))) as pool:
        for faction, name, v, t, n, said in pool.map(one, jobs):
            print("[gear]", faction, f"{name:16}", 0 if t is None else len(t), said, flush=True)
            if t is not None: out[faction] |= {name + ".v": v, name + ".t": t, name + ".n": np.array(n)}
    for f in which: np.savez(f"{R.CACHE}/gear_{f}.npz", **out[f])
