"""The ICT-FaceKit light model (MIT, USC ICT, https://github.com/ICT-VGL/ICT-FaceKit) as arrays.

  "$SGT_PYIMG" -I scripts/parts/scanhead/ict.py        pack assets/ai/ict_facekit into cache/scanhead/ict.npz

A face model built from light-stage scans: 26 719 vertices (face, head and neck, eye sockets, eyeballs, teeth,
lashes, tear fluid), 100 identity modes, 53 expression shapes. Units: the model's own (cm), +Y up, +Z out of
the face, +X the man's left. mm() converts to this project's millimetres and axes (+Z up, he faces -Y).
"""
import glob, os, sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
SRC = os.path.join(PROJECT, "assets", "ai", "ict_facekit", "FaceXModel")
WORK = os.environ.get("SCANHEAD_WORK") or os.path.join(PROJECT, "cache", "scanhead")     # another folder: a trial head
NPZ = os.path.join(WORK, "ict.npz")

# vertex ranges (README of the model)
FACE, NECK = (0, 9409), (9409, 11248)
SOCKET_L, SOCKET_R = (13294, 13678), (13678, 14062)
EYE_L, EYE_R = (21451, 23021), (23021, 24591)
RANGES = {"face": FACE, "neck": NECK, "mouth": (11248, 13294), "socket_L": SOCKET_L, "socket_R": SOCKET_R,
          "gums": (14062, 17039), "teeth": (17039, 21451), "eye_L": EYE_L, "eye_R": EYE_R,
          "tear_L": (24591, 24795), "tear_R": (24795, 24999), "blend_L": (24999, 25023), "blend_R": (25023, 25047),
          "occl_L": (25047, 25199), "occl_R": (25199, 25351), "lash_L": (25351, 26035), "lash_R": (26035, 26719)}
LM68 = [1225, 1888, 1052, 367, 1719, 1722, 2199, 1447, 966, 3661, 4390, 3927, 3924, 2608, 3272, 4088, 3443, 268, 493,
        1914, 2044, 1401, 3615, 4240, 4114, 2734, 2509, 978, 4527, 4942, 4857, 1140, 2075, 1147, 4269, 3360, 1507,
        1542, 1537, 1528, 1518, 1511, 3742, 3751, 3756, 3721, 3725, 3732, 5708, 5695, 2081, 0, 4275, 6200, 6213,
        6346, 6461, 5518, 5957, 5841, 5702, 5711, 5533, 6216, 6207, 6470, 5517, 5966]


def verts(path):
    with open(path, "rb") as f:
        rows = [l[2:] for l in f if l.startswith(b"v ")]
    return np.array(b" ".join(rows).split(), dtype=np.float32).reshape(len(rows), -1)[:, :3]


def topology(path):
    uv, fv, ft = [], [], []
    for l in open(path, encoding="utf-8", errors="replace"):
        if l.startswith("vt "):
            uv.append([float(x) for x in l.split()[1:3]])
        elif l.startswith("f "):
            c = [t.split("/") for t in l.split()[1:]]
            fv.append([int(t[0]) - 1 for t in c]); ft.append([int(t[1]) - 1 for t in c])
    n = [len(f) for f in fv]
    pad = lambda F: np.array([f + [-1] * (4 - len(f)) for f in F], np.int32)
    return np.array(uv, np.float32), pad(fv), pad(ft), np.array(n)


def load():
    return dict(np.load(NPZ, allow_pickle=False))


def tris(fv, keep=None):
    """Triangles of the quad list; keep: a vertex range or None."""
    F = fv if keep is None else fv[(fv[:, 0] >= keep[0]) & (fv[:, 0] < keep[1])]
    q = F[:, 3] >= 0
    return np.concatenate([F[:, [0, 1, 2]], F[q][:, [0, 2, 3]]])


def main():
    os.makedirs(WORK, exist_ok=True)
    base = os.path.join(SRC, "generic_neutral_mesh.obj")
    ids = sorted(glob.glob(os.path.join(SRC, "identity*.obj")))
    ex = sorted(p for p in glob.glob(os.path.join(SRC, "*.obj")) if p not in ids and p != base)
    with ProcessPoolExecutor(6) as pool:
        V = list(pool.map(verts, [base] + ids + ex, chunksize=8))
    M = V[0]
    I = np.stack(V[1:1 + len(ids)]) - M
    E = np.stack(V[1 + len(ids):]) - M
    uv, fv, ft, n = topology(base)
    names = np.array([os.path.basename(p)[:-4] for p in ex])
    np.savez(NPZ, mean=M, ident=I, expr=E, expr_names=names, uv=uv, fv=fv, ft=ft)
    print("mean", M.shape, M.min(0), M.max(0), "ident", I.shape, "rms per mode", np.sqrt((I ** 2).sum(2).mean(1))[[0, 1, 2, 10, 50, 99]],
          "expr", E.shape, "uv", uv.shape, uv.min(0), uv.max(0), "faces", fv.shape)


if __name__ == "__main__":
    main()
