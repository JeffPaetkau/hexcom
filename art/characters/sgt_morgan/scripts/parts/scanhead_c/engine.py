"""The head for the engine, second way (2026-12-23): thin ribbons from the real strands, two-surface eyes, skin with its own light model.

  "$SGT_BLENDER" -b --python scripts/parts/scanhead/engine_rest.py      where the built head rests (after head_scan.py)
  "$SGT_PYIMG" -I scripts/parts/scanhead/engine.py [hair] [eyes] [skin] -> cache/scanhead/engine/{hair,fuzz,eyes}.bin, *.png
  scripts/godot/materials.py calls install(): files into game/characters/morgan/head/, meshes built there by engine_build.gd

A .bin is a line of JSON (surfaces: arrays with type, shape, offset) and then the raw arrays. See scanhead.md, "In the engine".
"""
import json, os, sys, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import ict
OUT = os.path.join(ict.WORK, "engine")
T0 = time.time()
RNG = np.random.default_rng(11)
# ribbons: how many, points along each, half width in mm at the root as a multiple of the strand's own share
HAIR = dict(long=30000, long_pts=6, short=58613, short_pts=3, cell=2.0, dirs=192, d_mm=.05, sigma=.55)
if os.environ.get("HEAD_FAST"):                                          # a haircut to look at, not to keep: coarser light
    HAIR.update(cell=3.0, dirs=48)


def say(*a):
    print("[engine]", f"{time.time() - T0:6.1f}", *a, flush=True)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def fib(n):
    i = np.arange(n) + .5
    z = 1 - 2 * i / n; a = np.pi * (1 + 5 ** .5) * i; r = np.sqrt(1 - z * z)
    return np.stack([r * np.cos(a), r * np.sin(a), z], 1)


def sh9(d):
    """Real spherical harmonics to degree 2 of directions d; order 1, y, z, x, xy, yz, 3zz-1, xz, xx-yy (the shaders use the same)."""
    x, y, z = d.T
    return np.stack([.282095 + 0 * x, .488603 * y, .488603 * z, .488603 * x, 1.092548 * x * y, 1.092548 * y * z, .315392 * (3 * z * z - 1), 1.092548 * x * z, .546274 * (x * x - y * y)], 1)


def write(name, surfaces):
    head, blobs, off = {"surfaces": []}, [], 0
    for s in surfaces:
        d = {}
        for k, v in s.items():
            if isinstance(v, np.ndarray):
                v = np.ascontiguousarray(v, np.int32 if v.dtype.kind == "i" else np.uint8 if v.dtype == np.uint8 else np.float32); b = v.tobytes()
                d[k] = {"type": v.dtype.name, "shape": list(v.shape), "offset": off, "bytes": len(b)}; blobs.append(b); off += len(b)
            else:
                d[k] = v
        head["surfaces"].append(d)
    j = json.dumps(head).encode(); j += b" " * (-(len(j) + 1) % 16) + b"\n"
    with open(os.path.join(OUT, name + ".bin.new"), "wb") as f:
        f.write(j); [f.write(b) for b in blobs]
    os.replace(os.path.join(OUT, name + ".bin.new"), os.path.join(OUT, name + ".bin"))
    say("wrote", name + ".bin", round(off / 1e6, 1), "MB")


# ------------------------------------------------------------------------------------------------ light inside the hair
class Volume:
    """How much light gets from each direction to a point in the hair: strands as a fog, the skull solid. Kept as spherical harmonics on a grid."""
    def __init__(s, R, strands, dia):
        import torch
        import torch.nn.functional as Fn
        from scipy.spatial import cKDTree
        c = HAIR["cell"]; s.c = c
        V = R["skin_v"] * 1000; F = R["skin_f"]
        top = V[:, 1] > V[:, 1].max() - 270
        allp = np.concatenate([x.reshape(-1, 3) for x in strands])
        s.lo = np.minimum(V[top].min(0), allp.min(0)) - 6; hi = np.maximum(V[top].max(0), allp.max(0)) + 6
        n = np.ceil((hi - s.lo) / c).astype(int); s.n = n
        rho = np.zeros(n[0] * n[1] * n[2], np.float32)
        for x, d, k in zip(strands, dia, (1,) * len(strands)):
            seg = x[:, 1:] - x[:, :-1]; L = np.linalg.norm(seg, axis=2)
            for t in (.17, .5, .83):
                i = np.floor((x[:, :-1] + seg * t - s.lo) / c).astype(int).reshape(-1, 3)
                np.add.at(rho, i[:, 0] * n[1] * n[2] + i[:, 1] * n[2] + i[:, 2], (L * d / 3).ravel())
        rho = rho.reshape(n) / c ** 3 * np.pi / 4 * HAIR["sigma"]           # per mm
        N = np.zeros_like(V); fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
        for k in range(3):
            np.add.at(N, F[:, k], fn)
        N = unit(N)
        ctr = np.stack(np.meshgrid(*[np.arange(k) for k in n], indexing="ij"), -1).reshape(-1, 3) * c + s.lo + c / 2
        dist, j = cKDTree(V).query(ctr, workers=4)
        sd = ((ctr - V[j]) * N[j]).sum(1)
        solid = (sd < -.6 * c).reshape(n)
        s.sd = sd.reshape(n)
        s.solid, s.rho = solid, rho; s.D = fib(HAIR["dirs"])
        s.sig = torch.from_numpy(np.where(solid, 1.5, rho).astype(np.float32))[None, None]
        s.size = torch.tensor(np.array(n * c, np.float32)); s.torch, s.Fn = torch, Fn
        torch.set_num_threads(4)
        say("hair fog", n, "mean depth per mm where hair is", float(rho[rho > 0].mean()), "max", float(rho.max()))
        import hashlib
        key = hashlib.sha1(rho.tobytes() + solid.tobytes() + repr(HAIR["dirs"]).encode()).hexdigest()[:16]; f = os.path.join(OUT, "light.npz")
        if os.path.exists(f):
            z = np.load(f)
            if str(z["key"]) == key:
                s.val, s.w = z["val"], z["w"]; say("light in the hair: as before"); return
        near = (~solid) & (rho > 0) | ((s.sd > -.6 * c) & (s.sd < 7))
        idx = np.flatnonzero(near.ravel()); P = ctr[idx]
        T = np.stack([s.march(P, d, s.sig) for d in s.D], 1)
        co = T @ sh9(s.D) * (4 * np.pi / len(s.D))                         # projection
        s.val = np.zeros((*n, 9), np.float32); s.val.reshape(-1, 9)[idx] = co
        s.w = np.zeros(n, np.float32); s.w.ravel()[idx] = 1
        np.savez(f, key=key, val=s.val, w=s.w)
        say("light in the hair:", len(P), "cells, mean transmission", float(T.mean()), "at the scalp", float(T[(s.sd.ravel()[idx] < 1.5)].mean()))

    STEPS = np.r_[np.arange(1.0, 24, 2.0), np.arange(25.5, 130, 5.0)]

    def march(s, P, d, sig, first=0.0):
        """Share of light from direction d reaching the points P."""
        q = s.torch.from_numpy((P[:, None] + d * (s.STEPS + first)[None, :, None] - s.lo).astype(np.float32)) / s.size * 2 - 1
        v = s.Fn.grid_sample(sig, q[None, :, :, None, [2, 1, 0]], align_corners=False, padding_mode="zeros")[0, 0, :, :, 0]
        return np.exp(-(v.numpy() * np.gradient(s.STEPS)).sum(1))

    def at(s, p):
        q = (p - s.lo) / s.c - .5; i = np.floor(q).astype(int); f = q - i
        out = np.zeros((len(p), 9)); w = np.zeros(len(p))
        for a in range(8):
            o = np.array([a >> 2 & 1, a >> 1 & 1, a & 1]); k = np.clip(i + o, 0, s.n - 1)
            u = np.prod(np.where(o, f, 1 - f), 1) * s.w[k[:, 0], k[:, 1], k[:, 2]] + 1e-9
            out += s.val[k[:, 0], k[:, 1], k[:, 2]] * u[:, None]; w += u
        return out / w[:, None]


# ------------------------------------------------------------------------------------------------ ribbons
def ribbons(P, half, col, sh, out_n, rank, alt=0.0):
    """P (n, K, 3) mm at rest -> one surface. Two vertices a point, one at the tip; the shader spreads them about the line."""
    n, K = P.shape[:2]
    t = unit(np.gradient(P, axis=1))
    m = 2 * K - 1
    pt = np.r_[np.repeat(np.arange(K - 1), 2), K - 1]; side = np.r_[np.tile([-1., 1.], K - 1), 1.]
    v = pt / (K - 1)
    vtx = P[:, pt] / 1000
    tan = np.concatenate([t[:, pt], np.broadcast_to(side[None, :, None], (n, m, 1))], 2)
    uv = np.stack([half[:, None] * side[None], np.broadcast_to(v[None], (n, m))], 2)
    uv2 = np.stack([np.broadcast_to(rank[:, None], (n, m)), np.broadcast_to(RNG.random(n)[:, None], (n, m))], 2)
    c = np.sqrt(np.clip(col, 0, 1))                                       # stored by its root: eight bits are enough so
    color = np.concatenate([np.broadcast_to(c[:, None], (n, m, 3)), np.broadcast_to(sh[:, :, 8:9][:, pt] * .5 + .5, (n, m, 1))], 2)
    f = []
    for j in range(K - 2):
        a = 2 * j; f += [(a, a + 1, a + 3), (a, a + 3, a + 2)]
    a = 2 * (K - 2); f.append((a, a + 1, a + 2))
    order = np.argsort(rank, kind="stable")                                # the ones that stay longest first
    idx = (np.array(f)[None] + (order * m)[:, None, None]).reshape(-1, 3)
    return dict(vertex=vtx.reshape(-1, 3), normal=out_n[:, pt].reshape(-1, 3), tangent=tan.reshape(-1, 4), uv=uv.reshape(-1, 2), uv2=uv2.reshape(-1, 2),
                color=(np.clip(color, 0, 1) * 255 + .5).astype(np.uint8).reshape(-1, 4), custom0=sh[:, pt, :4].reshape(-1, 4).astype(np.float16).view(np.uint8).reshape(-1, 8),
                custom1=sh[:, pt, 4:8].reshape(-1, 4).astype(np.float16).view(np.uint8).reshape(-1, 8), index=idx.astype(np.int32), tris_per=len(f), count=n, **lod(half, rank, len(f)))


def lod(half, rank, per, min_px=.75):
    """hair.gdshader keeps a ribbon while rank < keep + .06, keep = width / (min_px pixels). For each share of the ribbons: the pixel size from which on that share is enough."""
    wide = 2 * np.percentile(half, 99.5) / 1000; r = np.sort(rank); px, cnt = [], []
    for share in (.7, .5, .35, .25, .17, .12, .08):
        k = np.searchsorted(r, share); px.append(float(wide / (min_px * max(share - .06, .01)))); cnt.append(int(k * per * 3))
    return {"lod_px": px, "lod_count": cnt}


def resample(P, K):
    s = np.linspace(0, P.shape[1] - 1, K); i = np.minimum(s.astype(int), P.shape[1] - 2); f = (s - i)[None, :, None]
    return P[:, i] * (1 - f) + P[:, i + 1] * f


def hair():
    R = np.load(os.path.join(OUT, "rest.npz")); Z = np.load(os.path.join(ict.WORK, "hair.npz")); A = R["A"]
    to = lambda p: (p.reshape(-1, 3).astype(float) @ A[:, :3].T + A[:, 3]).reshape(p.shape) * 1000
    long_, short, fuzz, lash = (to(Z[k]) for k in ("long", "short", "fuzz", "lash"))
    vol = Volume(R, [long_, short], [HAIR["d_mm"], HAIR["d_mm"]])
    from scipy.spatial import cKDTree
    V = R["skin_v"] * 1000; F = R["skin_f"]; N = np.zeros_like(V); fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    for k in range(3):
        np.add.at(N, F[:, k], fn)
    N = unit(N); tree = cKDTree(V)

    def pack(P, half, col, rank):
        n, K = P.shape[:2]; q = P.reshape(-1, 3)
        d, j = tree.query(q, k=8, workers=4); w = 1 / np.maximum(d, .5) ** 2
        return ribbons(P, half, col, vol.at(q).reshape(n, K, 9), unit((N[j] * w[..., None]).sum(1)).reshape(n, K, 3), rank)

    n = len(long_); lock = np.arange(n) >= n - 410                          # the loose lock on the forehead: every strand
    keep = np.r_[RNG.choice(n - 410, HAIR["long"], replace=False), np.flatnonzero(lock)]
    share = np.where(lock[keep], .62, (n - 410) / HAIR["long"])
    r = .034 * 1.05
    hl = r * share * np.exp(RNG.normal(0, .18, len(keep)))
    rank = RNG.random(len(keep)); rank[lock[keep]] *= .9
    a = pack(resample(long_[keep], HAIR["long_pts"]), hl, Z["col_long"][keep] * np.where(lock[keep][:, None], [.66, .52, .42], .60), rank); a["name"] = "long"
    ks = RNG.choice(len(short), min(HAIR["short"], len(short)), replace=False)
    hs = .034 * 1.1 * len(short) / len(ks) * np.exp(RNG.normal(0, .15, len(ks)))
    b = pack(resample(short[ks], HAIR["short_pts"]), hs, Z["col_short"][ks] * .8, RNG.random(len(ks))); b["name"] = "short"
    write("hair", [a, b])
    # brows, stubble, lashes: they move with the face keys
    kd, lt = R["skin_d"], cKDTree(R["lash_v"] * 1000)

    def moved(P, t_, D):
        q = P[:, :1] if t_ is tree else P
        d, j = t_.query(q.reshape(-1, 3), k=4); w = 1 / np.maximum(d, .15) ** 2; w /= w.sum(1, keepdims=True)
        m = np.stack([(D[k][j] * w[..., None]).sum(1).reshape(len(P), -1, 3) for k in range(len(D))])
        return np.broadcast_to(m, (len(D), *P.shape)) if t_ is tree else m
    fz, lz = resample(fuzz, 3), resample(lash, 5)
    br = Z["fuzz_brow"]
    c = pack(fz, np.where(br, .029, .028) * np.exp(RNG.normal(0, .15, len(fz))), Z["col_fuzz"], np.where(br, .8 * (r_ := RNG.random(len(fz))), .13 + .87 * r_)); c["name"] = "fuzz"
    ec_ = R["eye_c"][(lz[:, 0, 0] > lz[:, 0, 0].mean()).astype(int)]; low = lz[:, 0, 1] < ec_[:, 1] - 1.0            # the lower lid's are the first to go far off
    say("lower lashes", int(low.sum()), "of", len(low))
    e = pack(lz, np.full(len(lz), .050), np.tile(np.float32([.012, .008, .006]), (len(lz), 1)), np.where(low, .45 + .55 * RNG.random(len(lz)), RNG.random(len(lz)) * .6)); e["name"] = "lash"
    for s, P, t_, D in ((c, fz, tree, kd), (e, lz, lt, R["lash_d"])):
        m = moved(P, t_, D); K = P.shape[1]; pt = np.r_[np.repeat(np.arange(K - 1), 2), K - 1]
        s["keys"] = [str(k) for k in R["keys"]]; s["delta"] = m[:, :, pt].reshape(len(D), -1, 3)
    write("fuzz", [c, e])
    for s in (a, b, c, e):
        say(s["name"], s["count"], "ribbons", len(s["index"]), "triangles", len(s["vertex"]), "vertices")


# ------------------------------------------------------------------------------------------------ eyes
def eyes():
    """One ball for both, turned on a lathe about +Z; and what of the world each point of it sees past lids and brow, as SH in a small picture."""
    import cv2
    R = np.load(os.path.join(OUT, "rest.npz"))
    ang = np.r_[np.linspace(0, 34, 35), np.linspace(37, 112, 20)]; r = np.interp(ang, R["eye_angle"], R["eye_r"])
    r = np.convolve(np.pad(r, 2, "edge"), [.1, .2, .4, .2, .1], "valid"); r[0] = r[1]
    a = np.radians(ang); rho, z = r * np.sin(a), r * np.cos(a); S = 64; ph = np.linspace(0, 2 * np.pi, S, endpoint=False)
    V = np.stack([np.outer(rho, np.cos(ph)), np.outer(rho, np.sin(ph)), np.outer(z, np.ones(S))], 2).reshape(-1, 3)
    dr, dz = np.gradient(rho), np.gradient(z); nr, nz = -dz, dr; l = np.hypot(nr, nz); nr, nz = nr / l, nz / l; nr[0], nz[0] = 0, 1
    N = np.stack([np.outer(nr, np.cos(ph)), np.outer(nr, np.sin(ph)), np.outer(nz, np.ones(S))], 2).reshape(-1, 3)
    f = []
    for i in range(len(ang) - 1):
        for j in range(S):
            p, q, u, v = i * S + j, i * S + (j + 1) % S, (i + 1) * S + j, (i + 1) * S + (j + 1) % S
            f += [(p, v, u), (p, q, v)] if i else [(p, v, u)]
    f = np.array(f); fn = np.cross(V[f[:, 1]] - V[f[:, 0]], V[f[:, 2]] - V[f[:, 0]]); f[(fn * N[f[:, 0]]).sum(1) > 0] = f[(fn * N[f[:, 0]]).sum(1) > 0][:, ::-1]      # the engine's front is clockwise
    write("eye", [dict(name="eye", vertex=V / 1000, normal=N, uv=V[:, :2] / 1000, index=f)])
    Y = sh9(R["dirs"]); E = R["eye_seen"].shape[1]
    for k, s in enumerate("RL"):
        D = R["dirs"] @ R["eye_b"][k]                                     # in the eye node's frame
        c = R["eye_seen"][k].reshape(-1, len(D)).astype(np.float32) @ sh9(D) * (4 * np.pi / len(D))
        c = c.reshape(E, E, 9)
        u = (np.arange(E) + .5) / E * 2 - 1; ok = (u[None] ** 2 + u[:, None] ** 2 < .97).astype(np.float32)[..., None]
        b, w = cv2.GaussianBlur(c * ok, (0, 0), 3), cv2.GaussianBlur(ok, (0, 0), 3)
        c = np.where(ok > 0, cv2.GaussianBlur(c * ok, (0, 0), .6) / np.maximum(cv2.GaussianBlur(ok, (0, 0), .6)[..., None], 1e-3), b / np.maximum(w[..., None], 1e-3))
        np.concatenate([c[..., :3], c[..., 3:6], c[..., 6:]], 1).astype(np.float32).tofile(os.path.join(OUT, f"eye_seen_{s}.f32"))
        say("eye", s, "sees", (c[E // 2 - 8:E // 2 + 9:4, E // 2, 0] * .282 * 2).round(2), "of its half sky from below to above the pupil's middle; radius", R["eye_r"][[0, 10, 30]].round(2))
    json.dump({"R": [R["eye_c"][0].tolist(), R["eye_b"][0].tolist()], "L": [R["eye_c"][1].tolist(), R["eye_b"][1].tolist()], "size": E}, open(os.path.join(OUT, "eyes.json"), "w"))
    tear(); eye_maps()


def tear():
    """The wet line on the lower lid: the scan model's own strip of tear fluid."""
    R = np.load(os.path.join(OUT, "rest.npz")); D = ict.load(); A = R["A"]; W = np.load(os.path.join(ict.WORK, "placed.npz"))["W"].astype(float)
    P = np.load(os.path.join(ict.WORK, "placed.npz"))["P"]
    B = np.linalg.lstsq(np.c_[P[:11248], np.ones(11248)], W[:11248], rcond=None)[0][:3]
    from head_keys import FACE_KEYS
    names = [str(n) for n in D["expr_names"]]; out = []
    r = (ict.RANGES["tear_L"][0], ict.RANGES["tear_R"][1])
    T = ict.tris(D["fv"], r); u, inv = np.unique(T, return_inverse=True); T = inv.reshape(T.shape)
    V = W[u] @ A[:, :3].T + A[:, 3]
    N = np.zeros_like(V); fn = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    for k in range(3):
        np.add.at(N, T[:, k], fn)
    d = np.array([sum(D["expr"][names.index(p)] for p in parts)[u].astype(float) * 10.0 @ B @ A[:, :3].T for parts in FACE_KEYS.values()])
    write("tear", [dict(name="tear", vertex=V, normal=unit(N), uv=np.zeros((len(V), 2)), index=T[:, ::-1], keys=list(FACE_KEYS), delta=d)])


def collar():
    """The skin ends at a ragged edge inside the scarf, which shows when he turns or looks down over a shoulder: go on with it, all round, down under
    the shirt. The foot flares, so the skirt starts over the teeth and passes outside them. The skirt's top hangs on the same bones as the edge it continues, its foot on spine01. (Take the edge of the whole skin: the neck material
    alone also ends at its seam with the face, and a skirt on that seam had no front.)"""
    R = np.load(os.path.join(OUT, "rest.npz")); V = R["skin_v"] * 1000; F = R["skin_f"]; UV = R["skin_uv"][R["skin_fl"]]; mt = R["skin_mat"]; names = [str(x) for x in R["skin_wn"]]
    u, first, inv = np.unique(np.round(V, 2), axis=0, return_index=True, return_inverse=True); inv = inv.ravel(); G = inv[F]
    E = np.concatenate([G[:, [0, 1]], G[:, [1, 2]], G[:, [2, 0]]]); S = np.sort(E, 1); _, i, c = np.unique(S, axis=0, return_index=True, return_counts=True)
    r0 = np.concatenate([UV[:, 0], UV[:, 1], UV[:, 2]]); r1 = np.concatenate([UV[:, 1], UV[:, 2], UV[:, 0]]); me = np.r_[mt, mt, mt]; i = i[c == 1]
    i = i[(u[E[i]][:, :, 1] < 1640).all(1)]; e, q0, q1, me = E[i], r0[i], r1[i], me[i]
    ids = np.unique(e); P = u[ids]; mid = np.array([P[:, 0].mean(), 0, (P[:, 2].min() + P[:, 2].max()) / 2]); up = np.array([0, 1.0, 0]); K = 96
    q_ = (P - mid) * [1, 0, 1]; pa = np.arctan2(q_[:, 0], q_[:, 2]); far = np.linalg.norm(q_, axis=1); own = R["skin_w"][first[ids]]
    an = np.arange(K) * 2 * np.pi / K; out = np.c_[np.sin(an), np.zeros(K), np.cos(an)]                    # an even ring: the edge itself doubles back on its way round
    d = np.abs(np.angle(np.exp(1j * (an[:, None] - pa[None])))); w = np.exp(-(d / .12) ** 2 / 2); w /= w.sum(1, keepdims=True); near = d < .16 + d.min(1, keepdims=True)
    wr = np.exp(-(np.angle(np.exp(1j * (an[:, None] - an[None]))) / .09) ** 2 / 2); wr /= wr.sum(1, keepdims=True); chest = np.zeros((K, own.shape[1])); chest[:, names.index("spine01")] = 1
    top = wr @ np.where(near, P[None, :, 1], -1e9).max(1); low = wr @ np.where(near, P[None, :, 1], 1e9).min(1)
    wide = wr @ np.where(near, far[None], 0).max(1); own_ = w @ own                                       # the edge without its teeth: above them all, below them all, outside them all
    tri = V[F[(V[F][:, :, 1].min(1) < 1640)]]; tf = F[(V[F][:, :, 1].min(1) < 1640)]; ab, ac = tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]

    def on_skin(y):
        """The outermost point of the skin at height y in each vertex's direction, and the bones it hangs on."""
        rad, bw, nn = wide.copy(), own_.copy(), out.copy()
        for k in range(K):
            o = mid * [1, 0, 1] + up * y[k]; h = np.cross(out[k], ac); det = (ab * h).sum(1); det[np.abs(det) < 1e-9] = 1e-9; s = o - tri[:, 0]; a_ = (s * h).sum(1) / det
            q = np.cross(s, ab); b_ = (q @ out[k]) / det; r = (ac * q).sum(1) / det; ok = (a_ > -1e-6) & (b_ > -1e-6) & (a_ + b_ < 1 + 1e-6) & (r > 20) & (r < wide[k] + 15)
            if ok.any():
                m = np.flatnonzero(ok)[r[ok].argmax()]; c_ = np.array([1 - a_[m] - b_[m], a_[m], b_[m]]); rad[k] = r[m]; bw[k] = c_ @ R["skin_w"][tf[m]]; nn[k] = c_ @ R["skin_n"][tf[m]]
        return wr @ rad, wr @ bw, unit(wr @ nn)
    r1_, w1, n1 = on_skin(top + 7); r2_, w2, n2 = on_skin(top + 3); at_ = lambda r, y: mid * [1, 0, 1] + out * r[:, None] + up * y[:, None]
    ring = [at_(r1_ - .4, top + 7), at_(r2_ + .5, top + 3), at_(np.maximum(wide, r2_) + .8, low - 1), at_(wide - 1.5, low - 14), at_(wide - 5, low - 34)]
    bone = [w1, w2, own_, .5 * own_ + .5 * chest, chest]; norm = [n1, n2, unit(n2 + out), out, out]; shade = [1, .85, .42, .15, .06]      # the scarf stands round it: dark further down
    em = u[e].mean(1) - mid; ea = np.arctan2(em[:, 0], em[:, 2]); a0, a1 = (np.arctan2((u[e[:, k]] - mid)[:, 0], (u[e[:, k]] - mid)[:, 2]) for k in (0, 1))
    seg = np.arange(K); nxt = (seg + 1) % K; pick = np.abs(np.angle(np.exp(1j * (an[:, None] + np.pi / K - ea[None])))).argmin(1)          # each step round has the colour of the nearest edge
    turn = np.angle(np.exp(1j * (a1 - a0)))[pick] < 0; u0 = np.where(turn[:, None], q1[pick], q0[pick]); u1 = np.where(turn[:, None], q0[pick], q1[pick]); sm = me[pick]; surf = []
    for m, name in ((1, "collar"), (0, "collar_face")):
        a = seg[sm == m]; b = nxt[sm == m]; n = len(a); X, N, T, Q, B, W_, C_ = [], [], [], [], [], [], []
        for rg, bw, o, sh in zip(ring, bone, norm, shade):
            X += [rg[a], rg[b]]; C_ += [np.full((2 * n, 4), int(255 * sh), np.uint8)]; N += [o[a], o[b]]; Q += [u0[a], u1[a]]; t = unit(np.cross(up, out)); T += [np.c_[t[a], np.ones(n)], np.c_[t[b], np.ones(n)]]
            tb = np.argsort(-bw, 1)[:, :4]; tw = np.take_along_axis(bw, tb, 1); tw = tw / tw.sum(1, keepdims=True); B += [tb[a], tb[b]]; W_ += [tw[a], tw[b]]
        I = []; r = np.arange(n)
        for k in range(len(ring) - 1):
            A, B_, C, D_ = (r + n * j for j in (2 * k, 2 * k + 1, 2 * k + 2, 2 * k + 3)); I += [np.c_[A, B_, C], np.c_[B_, D_, C]]
        q = np.concatenate(Q).astype(float); q[:, 1] = 1 - q[:, 1]
        surf.append(dict(name=name, vertex=np.concatenate(X) / 1000, normal=np.concatenate(N), tangent=np.concatenate(T), uv=q, index=np.concatenate(I), bones=np.concatenate(B).astype(np.int32),
                         weights=np.concatenate(W_), color=np.concatenate(C_), bone_names=names))
    write("collar", surf)


# ------------------------------------------------------------------------------------------------ skin
def raster(uv, tri, S):
    """Which triangle covers each texel (S x S, row 0 at v = 1), and where in it."""
    tid = np.full((S, S), -1, np.int32); bc = np.zeros((S, S, 3), np.float32)
    P = np.stack([uv[..., 0] * S - .5, (1 - uv[..., 1]) * S - .5], 2)
    lo = np.floor(P.min(1)).astype(int); hi = np.ceil(P.max(1)).astype(int)
    for k in tri:
        a, b, c = P[k]; x0, y0 = np.maximum(lo[k], 0); x1, y1 = np.minimum(hi[k], S - 1)
        if x1 < x0 or y1 < y0:
            continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9:
            continue
        v = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; u = 1 - v - w
        m = (u > -.02) & (v > -.02) & (w > -.02)
        tid[Y[m], X[m]] = k; bc[Y[m], X[m]] = np.stack([u[m], v[m], w[m]], 1)
    return tid, bc


def spread(a, ok):
    """Colour carried out past the edge of the islands."""
    from scipy.ndimage import distance_transform_edt
    i = distance_transform_edt(~ok, return_distances=False, return_indices=True)
    return a[i[0], i[1]]


def lattice(p, seed):
    """Smooth value noise in 3D, about 0..1."""
    i = np.floor(p).astype(np.int64); f = (p - i).astype(np.float32); f = f * f * (3 - 2 * f); out = np.zeros(len(p), np.float32)
    for a in range(8):
        o = np.array([a >> 2 & 1, a >> 1 & 1, a & 1]); q = i + o
        h = (q[:, 0] * 73856093 ^ q[:, 1] * 19349663 ^ q[:, 2] * 83492791 ^ seed) & 0x7fffffff; h = (h * 1103515245 + 12345) & 0x7fffffff; h = (h ^ h >> 13) * 1274126177 & 0x7fffffff
        out += (h / 0x7fffffff).astype(np.float32) * np.prod(np.where(o, f, 1 - f), 1)
    return out


def cells(p):
    """Distance to the nearest point of one jittered point a cell (Blender's Voronoi F1)."""
    i = np.floor(p).astype(np.int64); f = (p - i).astype(np.float32); best = np.full(len(p), 9., np.float32)
    for a in range(27):
        o = np.array([a // 9 - 1, a // 3 % 3 - 1, a % 3 - 1]); q = i + o; d = np.zeros(len(p), np.float32)
        for k, m in enumerate((374761393, 668265263, 2147483647)):
            h = (q[:, 0] * 73856093 ^ q[:, 1] * 19349663 ^ q[:, 2] * 83492791 ^ m) & 0x7fffffff; h = (h * 1103515245 + 12345) & 0x7fffffff; h = (h ^ h >> 13) * 1274126177 & 0x7fffffff
            d += (o[k] + (h / 0x7fffffff).astype(np.float32) - f[:, k]) ** 2
        np.minimum(best, d, out=best)
    return np.sqrt(best)


NAPE = [(.352, .560), (.648, .560), (.648, .690), (.352, .690)]         # of the neck's tile, v down


def skin():
    """The Cycles skin (scene.py mat_skin) worked out per texel: colour, relief, gloss; and what each point sees, in tangent space."""
    import cv2, bake as B
    R = np.load(os.path.join(OUT, "rest.npz")); Z = np.load(os.path.join(ict.WORK, "hair.npz")); A = R["A"]
    SKIN = dict(sss=.14, rough=.45, bump_mm=.36, tone=.91)                  # scene.py SKIN
    V, F, D = R["skin_v"] * 1000, R["skin_f"], R["dirs"]
    to = lambda p: (p.reshape(-1, 3).astype(float) @ A[:, :3].T + A[:, 3]).reshape(p.shape) * 1000
    vol = Volume(R, [to(Z["long"]), to(Z["short"])], [HAIR["d_mm"], HAIR["d_mm"]])
    sig = vol.torch.from_numpy(vol.rho.astype(np.float32))[None, None]
    Tr = np.stack([vol.march(V + R["skin_n"] * 1.0, d, sig, .5) for d in D], 1) * R["skin_seen"]
    # the clipped hair lies on the scalp itself: that is paint, not shade
    say("skin sees", (R["skin_seen"].mean() * 2).round(3), "with hair", (Tr.mean() * 2).round(3))
    uv = R["skin_uv"][R["skin_fl"]].astype(float)                           # (tris, 3, 2)
    e1, e2 = V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]; d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)
    tu = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det[:, None]                    # mm per unit u
    area = np.linalg.norm(np.cross(e1, e2), axis=1) / np.abs(det); mm = np.sqrt(area)          # mm across the whole tile
    TV = np.zeros_like(V)
    for k in range(3):
        np.add.at(TV, F[:, k], tu / np.linalg.norm(tu, axis=1, keepdims=True).clip(1e-9) * np.linalg.norm(np.cross(e1, e2), axis=1)[:, None])
    N = R["skin_n"]; TV = unit(TV - N * (TV * N).sum(1, keepdims=True))
    hand = np.sign((np.cross(N[F[:, 0]], TV[F[:, 0]]) * ((e2 * d1[:, :1] - e1 * d2[:, :1]) / det[:, None])).sum(1)); say("handedness", np.unique(hand, return_counts=True))
    BV = np.cross(N, TV) * np.sign(hand.sum())
    SH = np.zeros((len(V), 9), np.float32)
    for a in range(0, len(V), 2000):
        s_ = slice(a, a + 2000); dt = np.stack([D @ TV[s_].T, D @ BV[s_].T, D @ N[s_].T], 2)       # (dirs, verts, 3)
        SH[s_] = np.einsum("vd,dvk->vk", Tr[s_], sh9(dt.reshape(-1, 3)).reshape(len(D), -1, 9)) * (4 * np.pi / len(D))
    eye = np.array(json.load(open(os.path.join(ict.WORK, "placed.json")))["ball_R"]); PM = np.load(os.path.join(ict.WORK, "placed.npz"))["P"].astype(float)
    p = PM[R["skin_ict"]] - [0, (eye[1] + json.load(open(os.path.join(ict.WORK, "placed.json")))["ball_L"][1]) / 2, 0]; z = PM[:9409, 2].max()
    g = lambda c, s: np.exp(-(((p - c) / s) ** 2).sum(1) / 2)
    oil = np.clip(g([0, 32, z - 25], [30, 16, 30]) * .9 + g([0, -22, z - 2], [11, 22, 16]) + .5 * g([33, -16, z - 32], [13, 9, 22]) + .5 * g([-33, -16, z - 32], [13, 9, 22]) + .35 * g([0, -72, z - 18], [12, 9, 14]), 0, 1)
    for name, m, S, K in (("face", 0, 4096, 2048), ("neck", 1, 2048, 1024)):
        tri = np.flatnonzero(R["skin_mat"] == m); q = uv.copy(); q[..., 0] -= np.floor(q[tri][:, :, 0].min() + 1e-6)
        r = K // 2; tid, bc = raster(q, tri, r); ok = tid >= 0; say(name, "covers", ok.mean().round(3), "of its tile;", np.median(mm[tri] / S).round(4), "mm a texel")
        at = lambda X: spread(np.einsum("ijk,ijkc->ijc", bc, X[F[np.maximum(tid, 0)]].astype(np.float32)), ok)
        pos = cv2.resize(at(V - V.mean(0)), (K, K), interpolation=cv2.INTER_LINEAR).reshape(-1, 3)
        mmt = cv2.GaussianBlur(spread(np.where(ok, mm[np.maximum(tid, 0)], 0).astype(np.float32), ok), (0, 0), 3)
        oil_t = cv2.resize(at(oil[:, None]), (K, K))
        blot = sum(lattice(pos * .170 * 2 ** o + 17 * o, 91 + o) * .65 ** o for o in range(5)); blot = (blot - blot.mean()) / blot.std() * .085 + .5
        pore = cells(pos * .85).reshape(K, K); blot = blot.reshape(K, K)
        alb = B.lin(cv2.cvtColor(cv2.imread(os.path.join(B.TEX, name + "_albedo.png")), cv2.COLOR_BGR2RGB)); h = cv2.imread(os.path.join(B.TEX, name + "_height.png"), cv2.IMREAD_UNCHANGED).astype(np.float32) / 65535
        if alb.shape[0] != S:
            alb, h = (cv2.resize(x, (S, S), interpolation=cv2.INTER_CUBIC) for x in (alb, h))
        up = lambda x: cv2.resize(x, (S, S), interpolation=cv2.INTER_CUBIC)
        if name == "neck":
            # bare wedges the photographs left above the hairline at the nape: clipped hair from 6 % higher up
            lum = cv2.GaussianBlur(alb @ np.float32([.2126, .7152, .0722]), (0, 0), S * .0015); box = np.zeros((S, S), np.float32)
            cv2.fillPoly(box, [np.int32(np.array(NAPE) * S)], 1.0)
            for k in (int(S * .062), int(S * .098)):
                hole = cv2.dilate((lum > .085).astype(np.uint8), np.ones((3, 3), np.uint8), iterations=int(S * .003)).astype(np.float32) * box
                hole = cv2.GaussianBlur(hole, (0, 0), S * .002)[..., None]
                alb = alb * (1 - hole) + np.roll(alb, k, 0) * hole; h = h * (1 - hole[..., 0]) + np.roll(h, k, 0) * hole[..., 0]; lum = cv2.GaussianBlur(alb @ np.float32([.2126, .7152, .0722]), (0, 0), S * .0015); say("nape filled", hole.mean().round(4))
            # and the hair's edge under them, which the photographs' seams cut like a saw: hair thins out over 25 mm into skin
            v, x = np.mgrid[0:S, 0:S].astype(np.float32) / S; g = np.random.default_rng(3)
            wave = cv2.GaussianBlur(g.normal(0, 1, (S, S)).astype(np.float32), (0, 0), S * .012); hairs = cv2.GaussianBlur(g.normal(0, 1, (S, S)).astype(np.float32), (0, 0), sigmaX=1.2, sigmaY=5)
            f = np.clip((v + wave / wave.std() * .006 + hairs / hairs.std() * .010 - .672) / .046, 0, 1); f = (f * f * (3 - 2 * f))[..., None]
            wide = cv2.GaussianBlur(np.float32((x > .325) & (x < .675) & (v > .655) & (v < .735)), (0, 0), S * .008)[..., None]
            up_, low = np.roll(alb, int(S * .070), 0), cv2.GaussianBlur(np.roll(alb, -int(S * .055), 0), (0, 0), 2.0); alb = alb * (1 - wide) + (up_ * (1 - f) + low * f) * wide
            h = h * (1 - wide[..., 0]) + (np.roll(h, int(S * .070), 0) * (1 - f[..., 0]) + np.roll(h, -int(S * .055), 0) * f[..., 0]) * wide[..., 0]
        else:
            # the upper lid's fold is grey in the photographs, which shows when he blinks: its hue from the skin about it
            bl = R["skin_d"][list(R["keys"]).index("blink")] * 1000; w = np.clip(np.linalg.norm(bl, axis=1) / 8, 0, 1) * (bl[:, 2] < 0)
            w = np.clip(up(at(w[:, None].astype(np.float32))), 0, 1)[..., None] * .75; lum = (alb @ np.float32([.2126, .7152, .0722]))[..., None]
            hue = np.float32([1.62, .86, .60]); alb = alb * (1 - w) + (lum * 1.12) * hue / (hue @ np.float32([.2126, .7152, .0722])) * w
        val = SKIN["tone"] + (h - .5) * .55 + (up(blot) - .5) * .30
        # blood lies unevenly: patches a centimetre or two across, a little redder or sallower than the mean
        flush = sum(lattice(pos * .055 * 2 ** o + 31 * o, 47 + o) * .6 ** o for o in range(3)); flush = up(((flush - flush.mean()) / flush.std()).reshape(K, K)).clip(-2, 2) * .022
        col = np.clip(alb, 0, 1) * np.clip(np.stack([val - .052 + flush, val, val + .080 - flush * .6], 2), 0, 2)
        put = lambda n, x: cv2.imwrite(os.path.join(OUT, f"{name}_{n}.png"), x, [cv2.IMWRITE_PNG_COMPRESSION, 3])
        put("base", (np.clip(B.srgb(col), 0, 1) * 255 + .5).astype(np.uint8)[..., ::-1])
        H = (h + up(pore) * .32) * SKIN["bump_mm"]; per = cv2.resize(mmt, (S, S)) / S
        gx, gy = cv2.Sobel(H, cv2.CV_32F, 1, 0, scale=.125) / per, cv2.Sobel(H, cv2.CV_32F, 0, 1, scale=.125) / per
        n = np.stack([-gx, gy, np.ones_like(H)], 2); n /= np.linalg.norm(n, axis=2, keepdims=True)
        say(name, "relief slope", np.degrees(np.arctan(np.hypot(gx, gy)))[::7, ::7].mean().round(2), "degrees on average")
        put("normal", ((n[..., ::-1] * .5 + .5) * 255 + .5).astype(np.uint8))
        dn = lambda x: cv2.resize(x, (K, K), interpolation=cv2.INTER_AREA)
        dark = np.clip((.22 - alb @ np.float32([.2126, .7152, .0722])) / .17, 0, 1); hd, dk = dn(h), dn(dark)
        ro = SKIN["rough"] + dk * .16 - oil_t * .10 - (hd - .5) * .35 + (blot - .5) * .45 + (.5 - pore) * .06
        cav = np.clip(1 - np.clip(cv2.GaussianBlur(hd, (0, 0), 6) - hd, 0, 1) * 2.2, .4, 1)
        put("gloss", (np.clip(np.dstack([dk, oil_t, ro, cav]), 0, 1) * 255 + .5).astype(np.uint8))         # b g r a
        q9 = at(SH); q9 = cv2.GaussianBlur(q9, (0, 0), .8); q9 = cv2.resize(q9, (512, 512), interpolation=cv2.INTER_AREA)
        e8 = lambda x: (np.clip(x, 0, 1) * 255 + .5).astype(np.uint8)
        a0 = np.dstack([q9[..., 0] / 3.6, q9[..., 1:4] / 4 + .5]); a1 = q9[..., 4:8] / 4 + .5
        put("vis0", e8(a0)[..., [2, 1, 0, 3]]); put("vis1", e8(a1)[..., [2, 1, 0, 3]])
        say(name, "done")


def eye_maps():
    """The iris (14 mm across, relief in alpha) and the white (26 mm), as scene.py mat_eye paints them."""
    import cv2, bake as B
    rng = np.random.default_rng(5); k_ = 1.17                               # the model's eye to the placed one
    L = lambda h: np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]); lin = lambda h: np.where(L(h) <= .04045, L(h) / 12.92, ((L(h) + .055) / 1.055) ** 2.4)
    E = 1024; yy, xx = np.mgrid[0:E, 0:E]; X, Y = (xx - E / 2 + .5) / E * 14, -(yy - E / 2 + .5) / E * 14; r, th = np.hypot(X, Y) / k_, np.arctan2(Y, X)
    # threads that run from the pupil to the rim, wander and fork: noise stretched along the radius
    def threads(n, stretch, seed):
        g = np.random.default_rng(seed).normal(0, 1, (int(64 * stretch) + 8, n)).astype(np.float32)
        g = cv2.GaussianBlur(np.concatenate([g, g, g], 1), (0, 0), 1.0)[:, n:2 * n]; g = (g - g.mean()) / g.std()
        w = th + .10 * np.sin(r * 2.1 + seed) + .05 * np.sin(5 * th + seed)
        u = ((w / (2 * np.pi)) % 1) * n; v = r / 6.2 * 64 * stretch
        return cv2.remap(np.concatenate([g, g[:, :2]], 1), u.astype(np.float32), v.astype(np.float32), cv2.INTER_CUBIC, borderMode=cv2.BORDER_REFLECT)
    fib = .5 * threads(260, .10, 1) + .35 * threads(130, .16, 2) + .4 * threads(420, .08, 3); fib = fib / fib.std() * .13 + .5
    fib = fib + .08 * np.exp(-((r - 3.0 - .25 * np.sin(9 * th) - .15 * np.sin(17 * th + 1)) / .22) ** 2)
    wob = r + (fib - .5) * 1.1
    stops = np.array([0, .36, .52, .72, .82, .91]) * 6; cols = np.array([lin(h) for h in ("#402a16", "#4e371f", "#463a27", "#393526", "#23211a", "#0e0d0b")])
    c = np.stack([np.interp(wob, stops, cols[:, k]) for k in range(3)], 2)
    f = np.clip((fib - .3) / .4, 0, 1)[..., None]; c = c * (.45 + .55 * (np.array([.20, .19, .175]) * (1 - f) + np.array([.86, .80, .73]) * f))
    pup = np.clip((r - 1.85) / .2, 0, 1)[..., None]; c = c * pup + .001 * (1 - pup)
    cv2.imwrite(os.path.join(OUT, "iris.png"), np.dstack([(np.clip(B.srgb(c.astype(np.float32)), 0, 1) * 255 + .5).astype(np.uint8)[..., ::-1], (np.clip(fib, 0, 1) * 255).astype(np.uint8)]))
    X, Y = X / 14 * 26, Y / 14 * 26; r = np.hypot(X, Y) / k_
    far = np.clip((r - 6.2) / 4.8, 0, 1)[..., None]; c = lin("#877b72") * (1 - far) + lin("#6d5049") * far
    v = np.zeros((E, E), np.float32)
    for _ in range(70):
        t0 = rng.random() * 2 * np.pi; rr = 12.9; p = []; stop = 7.2 + rng.random() * 3.2; dr = rng.normal(0, .02)
        while rr > stop:
            p.append((int((rr * np.cos(t0) / 26 + .5) * E * 8), int((.5 - rr * np.sin(t0) / 26) * E * 8))); rr -= .22; dr = dr * .8 + rng.normal(0, .02); t0 += dr
        cv2.polylines(v, [np.array(p)], False, float(rng.uniform(.25, .8)), 1, cv2.LINE_AA, 3)
    v = cv2.GaussianBlur(v, (0, 0), .8)[..., None] * (.15 + .65 * np.clip((r - 6) / 5, 0, 1))[..., None]
    c = c * (1 - v) + lin("#8e3a30") * v
    cv2.imwrite(os.path.join(OUT, "white.png"), (np.clip(B.srgb(c.astype(np.float32)), 0, 1) * 255 + .5).astype(np.uint8)[..., ::-1])


# ------------------------------------------------------------------------------------------------ into the game
SHADERS = os.environ.get("HEAD_SRC") or os.path.join(HERE, "godot")
LOOK = os.path.join(os.path.dirname(os.path.abspath(SHADERS.rstrip("/"))), "engine_look.json")          # the materials: shader, textures, values. The look loop and the game read the same file
GLB = {"face": "Morgan.Head.Face", "neck": "Morgan.Head.Neck", "mouth": "Morgan.Head.Mouth", "gums": "Morgan.Head.Gums", "teeth": "Morgan.Head.Teeth"}      # these names are in morgan.glb


def shaders():
    """hair_shadowed.gdshader (the stubble and brows, which lie in the jaw's own shadow) is hair.gdshader with shadow maps left on."""
    t = open(os.path.join(SHADERS, "hair.gdshader")).read().replace(", shadows_disabled", "").replace("// Hair, brows", "// WRITTEN BY engine.py FROM hair.gdshader; edit that one.\n// Hair, brows", 1)
    f = os.path.join(SHADERS, "hair_shadowed.gdshader")
    if not os.path.exists(f) or open(f).read() != t:
        open(f, "w", newline="\n").write(t)


def build():
    """.bin -> .res with the engine itself (seconds, no window)."""
    import glob, subprocess
    g = os.environ.get("SGT_GODOT") or glob.glob(os.path.join(os.environ["LOCALAPPDATA"], "Microsoft", "WinGet", "Packages", "GodotEngine.GodotEngine.Mono*", "*", "*_console.exe"))[0]
    d = os.path.join(OUT, "empty"); os.makedirs(d, exist_ok=True); open(os.path.join(d, "project.godot"), "a").close()
    r = subprocess.run([g, "--headless", "--path", d, "-s", os.path.join(HERE, "engine_build.gd"), "--", OUT, os.path.join(OUT, "built")], stdin=subprocess.DEVNULL, capture_output=True, text=True, timeout=300)
    say(*[l for l in (r.stdout + r.stderr).splitlines() if "[build]" in l or "ERROR" in l])


def install(folder=None):
    """Everything of the head into <folder>/head, and the materials morgan.glb names into <folder>/materials. scripts/godot/materials.py calls this."""
    import shutil
    folder = folder or os.path.normpath(os.path.join(ict.PROJECT, "..", "..", "..", "game", "characters", "morgan")); dst = os.path.join(folder, "head"); os.makedirs(dst, exist_ok=True)
    sys.path.insert(0, os.path.join(ict.PROJECT, "scripts", "godot")); import materials as GM
    res = "res://characters/morgan/head/"; new = []
    def take(src, name):
        if GM.copy(src, os.path.join(dst, name)):
            new.append(name)
    shaders()
    for f in os.listdir(SHADERS):
        take(os.path.join(SHADERS, f), f)
    for f in os.listdir(os.path.join(OUT, "built")):
        take(os.path.join(OUT, "built", f), f)
    take(os.path.join(OUT, "eyes.json"), "eyes.json")
    look = json.load(open(LOOK))
    for name, d in look.items():
        ext, body = [f'[ext_resource type="Shader" path="{res}{d["shader"]}" id="s"]'], ['shader = ExtResource("s")']
        for i, (slot, f) in enumerate(d.get("textures", {}).items()):
            if f.endswith(".f32"):
                f = f[:-4] + ".res"
            else:
                take(os.path.join(OUT, f), f)
                kind = "normal" if "normal" in f else "base"
                p = GM.texture(f, kind)
                if "vis" in f:
                    p["compress/mode"] = "0"
                GM.settings(os.path.join(dst, f), "texture", p)
            ext.append(f'[ext_resource type="Texture2D" path="{res}{f}" id="{i}"]'); body.append(f'shader_parameter/{slot} = ExtResource("{i}")')
        for k, v in d.get("params", {}).items():
            body.append(f"shader_parameter/{k} = " + ("Vector3(%s)" % ", ".join(f"{x:g}" for x in v) if isinstance(v, list) else f"{float(v):g}" if "." in f"{float(v):g}" or "e" in f"{float(v):g}" else f"{float(v):.1f}"))
        path = os.path.join(folder, "materials", GLB[name] + ".tres") if name in GLB else os.path.join(dst, name + ".tres")
        GM.write(path, f'[gd_resource type="ShaderMaterial" load_steps={len(ext) + 1} format=3]\n\n' + "\n".join(ext) + f'\n\n[resource]\nresource_name = "{GLB.get(name, "Morgan.Head." + name)}"\nrender_priority = 0\n' + "\n".join(body) + "\n")
    json.dump({"when": time.ctime()}, open(os.path.join(OUT, "installed.json"), "w"))
    say("installed; new:", ", ".join(new) or "nothing")
    return list(GLB.values())


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    todo = sys.argv[1:] or ["hair", "eyes", "collar", "skin", "build"]
    for t in todo:
        globals()[t](*([os.environ["HEAD_DEST"]] if t == "install" and "HEAD_DEST" in os.environ else []))
    sys.stdout.flush(); os._exit(0)
