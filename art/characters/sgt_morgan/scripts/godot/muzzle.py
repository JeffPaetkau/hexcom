"""How near the rifle comes to his left thigh, over time: from muzzle.gd's record and the game's own .glb files. Plain Python.

  "$SGT_PYIMG" -I scripts/godot/muzzle.py <record.json> <folder with morgan.glb, rifle.glb> [part ...]     (belt trousers armour)

Distance in millimetres from the rifle's last 0.35 m to the nearest triangle; negative: that deep inside a pouch (depth along the surface's normal).
"""
import json, struct, sys
import numpy as np
from scipy.spatial import cKDTree


def glb(path):
    b = open(path, "rb").read(); n = struct.unpack("<I", b[12:16])[0]
    return json.loads(b[20:20 + n]), b[28 + n:]


def acc(g, i):
    d, raw = g; a = d["accessors"][i]; v = d["bufferViews"][a["bufferView"]]
    t = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}[a["componentType"]]; w = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
    s = np.dtype(t).itemsize * w; o = v.get("byteOffset", 0) + a.get("byteOffset", 0); st = v.get("byteStride", s)
    x = np.frombuffer(raw[o:o + st * (a["count"] - 1) + s], np.uint8)
    x = np.lib.stride_tricks.as_strided(x, (a["count"], s), (st, 1)).copy().view(t)
    return x.astype(np.float32) / (255 if t == np.uint8 else 65535) if a.get("normalized") else x


def mesh(g, name):
    d = g[0]; nd = next(n for n in d["nodes"] if n.get("name") == name and "mesh" in n); p = d["meshes"][nd["mesh"]]["primitives"][0]
    return nd, {k: acc(g, i) for k, i in p["attributes"].items()}, acc(g, p["indices"]).reshape(-1, 3)


rec = json.load(open(sys.argv[1])); G = glb(sys.argv[2] + "/morgan.glb"); R = glb(sys.argv[2] + "/rifle.glb")
at = {n: i for i, n in enumerate(rec["bones"])}; mat = lambda f: np.vstack([np.array(f).reshape(-1, 3, 4)[0], [0, 0, 0, 1]])
_, ra, rt = mesh(R, "Rifle.Mesh"); rv = ra["POSITION"]
muz = next(n for n in R[0]["nodes"] if n.get("name") == "muzzle")["translation"]; tip = rv[np.linalg.norm(rv - muz, axis=1) < .35]
tip = np.unique(np.round(tip, 3), axis=0)                          # a millimetre is as fine as this gets
parts = {}
for p in sys.argv[3:] or ["belt", "trousers", "armour"]:
    nd, a, t = mesh(G, "Morgan." + p.capitalize()); sk = G[0]["skins"][nd["skin"]]; ibm = acc(G, sk["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
    names = [G[0]["nodes"][j]["name"] for j in sk["joints"]]
    # only what is on the left thigh at rest
    v = a["POSITION"]; k = (v[:, 0] > .02) & (v[:, 1] > .30) & (v[:, 1] < 1.0)
    keep = k[t].all(1); u, inv = np.unique(t[keep], return_inverse=True)
    parts[p] = (v[u], a["JOINTS_0"][u].astype(int), a["WEIGHTS_0"][u], ibm, [at[n] for n in names], inv.reshape(-1, 3))


def posed(p, f):
    v, j, w, ibm, b, t = parts[p]
    M = np.array([mat(rec["poses"][f][i]) for i in b]) @ ibm
    return np.einsum("nk,nkij,nj->ni", w, M[j], np.c_[v, np.ones(len(v))])[:, :3], t


def closest(P, A, B, C):
    """Nearest points on triangles (one each) to points P: projection inside, else the nearest edge."""
    best = None
    n = np.cross(B - A, C - A); nn = np.maximum((n * n).sum(1), 1e-18); q = P - n * (((P - A) * n).sum(1) / nn)[:, None]
    s = lambda a, b: (np.cross(b - a, q - a) * n).sum(1) >= 0
    ins = s(A, B) & s(B, C) & s(C, A); d = np.where(ins, np.linalg.norm(P - q, axis=1), 9.); out = q
    for a, b in ((A, B), (B, C), (C, A)):
        e = b - a; t = np.clip(((P - a) * e).sum(1) / np.maximum((e * e).sum(1), 1e-18), 0, 1); r = a + e * t[:, None]; dd = np.linalg.norm(P - r, axis=1)
        out = np.where((dd < d)[:, None], r, out); d = np.minimum(d, dd)
    side = ((P - out) * n).sum(1)
    return np.where((side < 0) & ins, -d, d), out


res = {p: [] for p in parts}
frames = range(0, len(rec["t"]), 5)
for f in frames:
    X = mat(rec["rifle"][f]); q = (np.c_[tip, np.ones(len(tip))] @ X.T)[:, :3]
    for p in parts:
        V, t = posed(p, f); c = V[t].mean(1); dist, near = cKDTree(c).query(q, k=12); close = dist[:, 0] < dist[:, 0].min() + .03; Q, near = q[close], near[close]
        k = np.repeat(np.arange(len(Q)), 12); T = t[near.ravel()]; d, _ = closest(Q[k], V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]); d = d.reshape(-1, 12)
        b = np.take_along_axis(d, np.abs(d).argmin(1)[:, None], 1)[:, 0]
        b = b[np.abs(b) < .06] if (np.abs(b) < .06).any() else np.abs(b)
        res[p].append(b.min() * 1000)
t = np.array(rec["t"])[list(frames)]
for p, d in res.items():
    d = np.array(d); print(f"[muzzle] {p}: least {d.min():.1f} mm at {t[d.argmin()]:.1f} s; under 3 mm {100 * (d < 3).mean():.0f} % of the time; "
                           + ", ".join(f"{s:g} s {d[np.abs(t - s).argmin()]:.1f}" for s in (4, 8, 12, 16, 20, 24, 30, 40, 50)))
