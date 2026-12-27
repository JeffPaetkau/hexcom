"""Heads for everybody but Morgan: MakeHuman's (CC0), each with its own skin and its own mixture of its shapes, brought to the size and place of the
game's head bone. None of it comes from Morgan's face.  $SGT_PYIMG -I heads.py  -> cache/tactical/head_<name>.npz: v, n, uv, tri, w, base, relief, brow
"""
import gzip, io, os, sys, zipfile  # noqa: E401
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E402

FROM = "E:/hexcom/art/characters/sgt_morgan/assets/mpfb/"
MP, SYS, SKINS = zipfile.ZipFile(FROM + "add-on-mpfb-v2.0.17.zip"), zipfile.ZipFile(FROM + "packs/makehuman_system_assets_cc0.zip"), zipfile.ZipFile(FROM + "packs/skins02_cc0.zip")
EYES = np.array([0, 1.768, -.131])
# skin, race, shape, eyebrows, eye colour, and how his colour is moved towards a man who lives outdoors
HEADS = {
    "a": (SKINS, "jartur69_middleage", dict(caucasian=1), "eyebrow006", (.20, .26, .27), (.86, .80, .76), {"nose/nose-scale-horiz-incr": .4, "chin/chin-width-incr": .6, "cheek/l-cheek-bones-incr": .5, "cheek/r-cheek-bones-incr": .5}),
    "b": (SKINS, "african_middleage/skin", dict(african=1), "eyebrow009", (.10, .055, .03), (1.0, .95, .92), {"chin/chin-height-incr": .3, "nose/nose-scale-horiz-incr": .3}),
    "c": (SYS, "young_caucasian_male2/", dict(caucasian=.7, asian=.3), "eyebrow003", (.16, .10, .05), (.80, .72, .66), {"nose/nose-scale-vert-incr": .5, "mouth/mouth-scale-horiz-incr": .4, "forehead/forehead-scale-vert-decr": .4}),
    "d": (SKINS, "old_eurasian_male", dict(caucasian=.5, asian=.3, african=.2), "eyebrow012", (.12, .07, .035), (.78, .70, .66), {"chin/chin-width-incr": .5, "nose/nose-hump-incr": .5, "cheek/l-cheek-volume-decr": .6, "cheek/r-cheek-volume-decr": .6}),
    "e": (SYS, "middleage_asian_male/", dict(asian=1), "eyebrow001", (.09, .05, .03), (.80, .73, .66), {"cheek/l-cheek-bones-incr": .4, "cheek/r-cheek-bones-incr": .4}),
    "g": (SKINS, "aksel_skin", dict(caucasian=1), "eyebrow004", (.17, .22, .24), (.84, .76, .70), {"nose/nose-hump-incr": .4, "chin/chin-width-decr": .4, "cheek/l-cheek-volume-decr": .5, "cheek/r-cheek-volume-decr": .5, "forehead/forehead-scale-vert-incr": .3}),
    "h": (SYS, "middleage_caucasian_male/", dict(caucasian=1), "eyebrow008", (.13, .085, .045), (.80, .72, .66), {"nose/nose-scale-horiz-incr": .6, "chin/chin-width-incr": .8, "mouth/mouth-scale-horiz-incr": .5, "cheek/l-cheek-volume-incr": .4, "cheek/r-cheek-volume-incr": .4}),
    "i": (SYS, "middleage_african_male/", dict(african=1), "eyebrow011", (.09, .05, .03), (1.05, 1.0, .96), {"chin/chin-width-incr": .5, "nose/nose-scale-horiz-incr": .4, "cheek/l-cheek-bones-incr": .5, "cheek/r-cheek-bones-incr": .5}),
    "j": (SYS, "young_asian_male/", dict(asian=.8, caucasian=.2), "eyebrow002", (.09, .05, .03), (.82, .74, .68), {"chin/chin-prominent-incr": .4, "nose/nose-scale-vert-incr": .3}),
    "k": (SYS, "old_caucasian_male/", dict(caucasian=1), "eyebrow012", (.18, .23, .25), (.84, .77, .72), {"chin/chin-height-incr": .4, "nose/nose-scale-vert-incr": .5, "nose/nose-hump-incr": .4}),
    "f": (SYS, "young_african_male/", dict(african=.7, caucasian=.3), "eyebrow010", (.10, .055, .03), (1.05, 1.0, .95), {"nose/nose-scale-vert-incr": .4, "chin/chin-prominent-incr": .3}),
}


def targets(name):
    hit = [n for n in MP.namelist() if n.endswith(f"targets/{name}.target.gz")]
    if not hit: print("[heads] no target", name); return None
    d = np.array([[float(x) for x in l.split()] for l in gzip.decompress(MP.read(hit[0])).decode().splitlines() if l.strip() and not l.startswith("#")]).reshape(-1, 4); return d[:, 0].astype(int), d[:, 1:]


def obj(text):
    v, vt, faces, group, g = [], [], [], [], ""
    for l in text.splitlines():
        p = l.split()
        if not p: continue
        if p[0] == "v": v.append([float(x) for x in p[1:4]])
        elif p[0] == "vt": vt.append([float(x) for x in p[1:3]])
        elif p[0] == "g": g = p[1]
        elif p[0] == "f": faces.append([[int(x or 0) - 1 for x in (c.split("/") + [0])[:2]] for c in p[1:]]); group.append(g)
    return np.array(v), np.array(vt), faces, np.array(group)


def triangles(faces): return np.array([t for f in faces for t in ([f[0], f[1], f[2]], [f[0], f[2], f[3]])[: len(f) - 2]])


def smooth_normals(v, t):
    n = np.zeros_like(v); fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); [np.add.at(n, t[:, k], fn) for k in range(3)]; return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def finer(v, uv, tri):
    """One round of Loop-like smoothing subdivision; tri: (n, 3, 2) of point and picture corner."""
    P, U = tri[..., 0], tri[..., 1]; e = np.sort(np.concatenate([P[:, [0, 1]], P[:, [1, 2]], P[:, [2, 0]]]), 1); u, inv, cnt = np.unique(e, axis=0, return_inverse=True, return_counts=True); inv = inv.reshape(-1); n = len(P)
    opp = np.concatenate([P[:, 2], P[:, 0], P[:, 1]]); far = np.zeros((len(u), 3)); np.add.at(far, inv, v[opp]); mid = (v[u[:, 0]] + v[u[:, 1]]) / 2; inner = cnt == 2
    mid[inner] = .375 * (v[u[inner, 0]] + v[u[inner, 1]]) + .125 * far[inner]
    nb = np.zeros_like(v); deg = np.zeros(len(v)); np.add.at(nb, u[:, 0], v[u[:, 1]]); np.add.at(nb, u[:, 1], v[u[:, 0]]); np.add.at(deg, u.ravel(), 1); edge = np.zeros(len(v), bool); edge[u[~inner].ravel()] = True
    b = .375 / np.maximum(deg, 1); w = v * (1 - deg * b)[:, None] + nb * b[:, None]; w[edge | (deg == 0)] = v[edge | (deg == 0)]
    eu = np.concatenate([U[:, [0, 1]], U[:, [1, 2]], U[:, [2, 0]]]); mu = (uv[eu[:, 0]] + uv[eu[:, 1]]) / 2; m = inv + len(v); mm = np.arange(3 * n) + len(uv)
    a, b_, c = np.arange(n), np.arange(n) + n, np.arange(n) + 2 * n; T = lambda i, j: np.stack([i, j], -1)  # noqa: E731
    A, B, C = tri[:, 0], tri[:, 1], tri[:, 2]; ab, bc, ca = T(m[a], mm[a]), T(m[b_], mm[b_]), T(m[c], mm[c])
    return np.concatenate([w, mid]), np.concatenate([uv, mu]), np.concatenate([np.stack(x, 1) for x in ((A, ab, ca), (ab, B, bc), (ca, bc, C), (ab, bc, ca))])


def picture(z, part, kind):
    n = [n for n in z.namelist() if part in n and n.lower().endswith(".png") and ("NRM" in n) == (kind == "relief") and "SPEC" not in n and "skins/" in n]; return Image.open(io.BytesIO(z.read(n[0]))).convert("RGB") if n else None


def weights(p):
    y = p[:, 1] + .45 * np.maximum(-.045 - p[:, 2], 0); w = np.zeros((len(p), 23), np.float32); h = np.clip((y - 1.635) / .055, 0, 1); c = np.clip((1.605 - y) / .05, 0, 1); w[:, R.B["Head"]] = h; w[:, R.B["Chest"]] = c * (1 - h); w[:, R.B["Neck"]] = (1 - c) * (1 - h); return w


if __name__ == "__main__":
    base, vt, faces, group = obj(MP.read([n for n in MP.namelist() if n.endswith("3dobjs/base.obj")][0]).decode())
    for name, (zf, skin, race, brow, iris, tone, shape) in HEADS.items():
        v = base.copy(); mix = {"macrodetails/universal-male-young-averagemuscle-averageweight": 1, **{f"macrodetails/{r}-male-young": w for r, w in race.items()}, **shape}
        for k, w in mix.items():
            t = targets(k)
            if t: v[t[0]] += w * t[1]
        gi = {g: np.unique([c[0] for f in np.flatnonzero(group == g) for c in faces[f]]) for g in ("body", "helper-l-eye", "helper-r-eye", "joint-l-eye", "joint-r-eye")}
        balls = [v[gi[f"helper-{s}-eye"]] for s in "lr"]; mid = np.mean([b.mean(0) for b in balls], 0); size = .066 / abs(balls[0].mean(0)[0] - balls[1].mean(0)[0])
        put = lambda q: (lambda s: np.stack([s[:, 0] * .965, s[:, 1], s[:, 2] - .075 * np.maximum(s[:, 2] - .02, 0) - .55 * np.maximum(s[:, 2] - .10, 0)], 1))((q - mid) * size * [-1, 1, -1]) + EYES  # noqa: E731    he looks along +z in his file, and his left is at +x
        g = put(v); keep = [f for f, gr in zip(faces, group) if gr == "body" and min(g[c[0], 1] - .40 * min(g[c[0], 2] + .03, 0) for c in f) > 1.548 and np.hypot(*np.mean([g[c[0]] for c in f], 0)[[0, 2]] - [0, -.03]) < .080 + 9 * (np.mean([g[c[0], 1] for c in f]) > 1.60)]
        t = triangles(keep); used = np.unique(t[..., 0]); to = np.full(len(g), -1); to[used] = np.arange(len(used)); t[..., 0] = to[t[..., 0]]; p, uv, t = finer(g[used], vt, t)
        sunk = np.clip((1.574 - p[:, 1] + .40 * np.minimum(p[:, 2] + .03, 0)) / .026, 0, 1); p[:, [0, 2]] = [0, -.03] + (p[:, [0, 2]] - [0, -.03]) * (1 - .16 * sunk[:, None])       # its cut end goes down inside the neck of the shell
        
        n = smooth_normals(p, t[..., 0]); out = n[np.argmax(p[:, 1])][1] > 0; t = t if out else t[:, ::-1]; n = n if out else -n
        key, inv = np.unique(t.reshape(-1, 2), axis=0, return_inverse=True); corner = inv.reshape(-1, 3); P, N, U = p[key[:, 0]], n[key[:, 0]], uv[key[:, 1]]
        colour = np.asarray(picture(zf, skin, "base").resize((2048, 2048)), np.float32) / 255 * np.array(tone, np.float32); relief = picture(zf, skin, "relief")
        # the brows are hairs on a card in front of the skin: kept as points with a colour and how much they cover
        bv, bt, bf, _ = obj(SYS.read(f"eyebrows/{brow}/{brow}.obj").decode()); clo = SYS.read(f"eyebrows/{brow}/{brow}.mhclo").decode().split("verts 0")[1].splitlines(); im = np.asarray(Image.open(io.BytesIO(SYS.read(f"eyebrows/{brow}/{brow}.png"))).convert("RGBA"), np.float32) / 255
        rows = []
        for l in clo:
            q = l.split()
            if len(q) == 9:
                try: rows.append([float(x) for x in q])
                except ValueError: break
            elif len(q) == 1 and q[0].isdigit(): rows.append([float(q[0])] * 3 + [1, 0, 0, 0, 0, 0])
            elif rows: break
        rows = np.array(rows); bp = put((v[rows[:, :3].astype(int)] * rows[:, 3:6, None]).sum(1)); T = triangles(bf); rng = np.random.default_rng(0); r = rng.random((len(T), 900, 2)); f = r.sum(2) > 1; r[f] = 1 - r[f]; bc = np.stack([1 - r.sum(2), r[..., 0], r[..., 1]], -1)
        bx = np.einsum("nkc,ncd->nkd", bc, bp[T[..., 0]]).reshape(-1, 3); bu = np.einsum("nkc,ncd->nkd", bc, bt[T[..., 1]]).reshape(-1, 2); s = im.shape[0]; ba = im[np.clip(((1 - bu[:, 1]) * s).astype(int), 0, s - 1), np.clip((bu[:, 0] * s).astype(int), 0, s - 1)]
        np.savez(f"{R.CACHE}/head_{name}.npz", v=P.astype(np.float32), n=N.astype(np.float32), uv=U.astype(np.float32), tri=corner.astype(np.int32), w=weights(P), mat=np.zeros(len(corner), np.int32), mats=np.array([name]),
                 base=(np.clip(colour, 0, 1) * 255).astype(np.uint8), relief=np.asarray(relief.resize((2048, 2048))) if relief else np.zeros(0), brow=np.concatenate([bx, ba[:, 3:4]], 1).astype(np.float32), iris=np.array(iris), eyes=np.array([put(b.mean(0)[None])[0] for b in balls]), ball=np.array([np.linalg.norm(b - b.mean(0), axis=1).mean() * size for b in balls]))
        print("[heads]", name, len(P), len(corner), P.min(0).round(3), P.max(0).round(3), "scale", round(size, 4), "eyes", [put(b.mean(0)[None])[0].round(4).tolist() for b in balls], "relief", relief is not None, "brow", ba[:, 3].mean().round(2), flush=True)
