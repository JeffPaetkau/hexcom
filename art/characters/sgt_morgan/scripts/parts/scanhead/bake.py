"""The pictures as the skin: project R001's three views onto the head, blend them, take their lighting out.

  "$SGT_PYIMG" -I scripts/parts/scanhead/bake.py [--size 4096]
      shape.npz, fit.json -> cache/scanhead/tex/{face,neck}_albedo.png (sRGB), _height.png (16-bit), _hair.png, _beard.png
"""
import json, os, sys, time
import numpy as np, cv2
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ict, geom as G, fit as F, refine as R

TEX = os.path.join(ict.WORK, "tex")


def lin(x):
    x = x.astype(np.float32) / 255
    return np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4).astype(np.float32)


def srgb(x):
    x = np.clip(x, 0, 1)
    return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055)


def sh(n):
    x, y, z = n[..., 0], n[..., 1], n[..., 2]
    return np.stack([np.ones_like(x), x, y, z, x * y, y * z, x * z, x * x - y * y, 3 * z * z - 1], -1)


def texmap(D, P, N, tile, S):
    """Position and normal at every texel of one UV tile, by drawing the UV layout."""
    fv, ft, uv = D["fv"], D["ft"], D["uv"]
    k = fv[:, 0] < 11248 + 0
    k &= np.floor(uv[ft[:, 0], 0]).astype(int) == tile
    q = fv[k], ft[k]
    tv = np.concatenate([q[0][:, [0, 1, 2]], q[0][q[0][:, 3] >= 0][:, [0, 2, 3]]])
    tt = np.concatenate([q[1][:, [0, 1, 2]], q[1][q[0][:, 3] >= 0][:, [0, 2, 3]]])
    xy = (uv - [tile, 0]) * [S, -S] + [0, S]
    tid, bc, _ = G.raster(xy.astype(float), np.full(len(uv), 10.0), tt.astype(np.int64), S, S)
    m = tid >= 0
    pos, nor = np.zeros((S, S, 3), np.float32), np.zeros((S, S, 3), np.float32)
    pos[m] = np.einsum("nk,nkj->nj", bc[m], P[tv[tid[m]]])
    nor[m] = np.einsum("nk,nkj->nj", bc[m], N[tv[tid[m]]])
    nor[m] /= np.linalg.norm(nor[m], axis=1, keepdims=True)
    return m, pos, nor


def pull(img, w, levels=12):
    """Push-pull fill: holes (w = 0) take the colour of what is near."""
    a, b = img * w[..., None], w.copy()
    pyr = []
    while min(b.shape) > 2 and len(pyr) < levels:
        pyr.append((a, b))
        a = cv2.resize(a, (max(a.shape[1] // 2, 1), max(a.shape[0] // 2, 1)), interpolation=cv2.INTER_AREA)
        b = cv2.resize(b, (a.shape[1], a.shape[0]), interpolation=cv2.INTER_AREA)
    c = a / np.maximum(b, 1e-9)[..., None]
    for a, b in reversed(pyr):
        c = cv2.resize(c, (a.shape[1], a.shape[0]), interpolation=cv2.INTER_LINEAR)
        t = np.clip(b, 0, 1)[..., None]
        c = np.where(b[..., None] > 1e-6, a / np.maximum(b, 1e-9)[..., None] * t + c * (1 - t), c)
    return c


def main():
    S = int(sys.argv[sys.argv.index("--size") + 1]) if "--size" in sys.argv else 4096
    t0 = time.time()
    os.makedirs(TEX, exist_ok=True)
    D = ict.load()
    P = np.load(os.path.join(ict.WORK, "shape.npz"))["P"]
    J = json.load(open(os.path.join(ict.WORK, "fit.json")))
    cams = {v: G.Cam(**J["cams"][v]) for v in ("front", "tq", "prof")}
    T = np.concatenate([ict.tris(D["fv"], k) for k in F.SHELL])
    N = G.normals(P, T)
    img = {v: F.picture(v) for v in cams}
    man = {v: cv2.erode(F.mask_of(img[v]), np.ones((7, 7))) for v in cams}
    # bend the side pictures by the leftover flow, so their features land where the front's do
    warp = {"front": img["front"]}
    yy, xx = np.mgrid[0:1254, 0:1254].astype(np.float32)
    src = "front"
    for v in ("tq", "prof"):
        im, m = R.resynth(P, T, N, warp[src], cams[src], cams[v])
        fl, ok = R.flow(im, img[v], m)
        w = cv2.GaussianBlur(ok.astype(np.float32), (0, 0), 14)
        f = cv2.GaussianBlur(fl * ok[..., None], (0, 0), 14) / np.maximum(w, .02)[..., None] * np.clip(w * 2.5, 0, 1)[..., None]
        warp[v] = cv2.remap(img[v], xx + f[..., 0], yy + f[..., 1], cv2.INTER_CUBIC)
        man[v] = cv2.remap(man[v], xx + f[..., 0], yy + f[..., 1], cv2.INTER_NEAREST)
        src = v
    L = {v: lin(warp[v]) for v in cams}
    # the shirt: dark and grey, low in the picture
    for v in cams:
        hsv = cv2.cvtColor(warp[v], cv2.COLOR_RGB2HSV)
        shirt = (yy > 880) & (hsv[..., 1] < 85) & (hsv[..., 2] < 90)
        shirt = cv2.dilate(cv2.morphologyEx(shirt.astype(np.uint8), cv2.MORPH_OPEN, np.ones((9, 9))), np.ones((31, 31)))
        man[v] = man[v] * (1 - shirt)
    zbuf = {v: G.render(P, T, cams[v])[2] for v in cams}
    # lighting: each view's brightness as a smooth function of the surface direction, measured on bare skin
    light = {}
    for v in cams:
        out, m = G.render(P, T, cams[v], np.concatenate([P, N], 1).astype(np.float32))
        n = out[..., 3:] / np.maximum(np.linalg.norm(out[..., 3:], axis=2, keepdims=True), 1e-9)
        p = out[..., :3]
        lum = L[v] @ np.float32([.2126, .7152, .0722])
        hsv = cv2.cvtColor(cv2.GaussianBlur(warp[v], (0, 0), 4), cv2.COLOR_RGB2HSV)
        top = P[:9409, 1].max()
        ey = P[ict.EYE_L[0]:ict.EYE_R[1], 1].mean()
        sk = m & (man[v] > 0) & (hsv[..., 2] > 120) & (hsv[..., 1] > 60) & (p[..., 1] < ey + 62) & (p[..., 1] > ey - 45)
        sk = cv2.erode(sk.astype(np.uint8), np.ones((9, 9))) > 0
        y = np.log(np.maximum(cv2.GaussianBlur(lum, (0, 0), 6)[sk], 1e-3))
        A = sh(n[sk])
        w = np.ones(len(y))
        for _ in range(8):
            c = np.linalg.solve((A * w[:, None]).T @ A + 1e-2 * len(y) * np.diag([0] + [1] * 8) * .05, (A * w[:, None]).T @ y)
            r = y - A @ c
            w = 1 / (1 + (r / .12) ** 2)
        light[v] = c
        print(v, "light", c.round(2), "residual", round(float(np.std(r)), 3), sk.sum())
    out, gain = {}, {}
    for tile, name in ((0, "face"), (1, "neck")):
        SS = S if tile == 0 else S // 2
        m, pos, nor = texmap(D, P, N, tile, SS)
        pm, nm = pos[m].astype(float), nor[m].astype(float)
        layers = {}
        for v in cams:
            c = cams[v]
            xy, z = c.project(pm)
            d = c.eye - pm
            f = (nm * d).sum(1) / np.linalg.norm(d, axis=1)
            xi = np.clip(xy.astype(int), 1, 1252)
            see = (z < zbuf[v][xi[:, 1], xi[:, 0]] + 1.6) & (f > .12)
            if v == "prof":                                      # just behind a nearer edge (the ear's rim over the scalp): the edge's own picture spills there
                near = cv2.erode(np.where(zbuf[v] > 1e8, 1e8, zbuf[v]).astype(np.float32), np.ones((23, 23)))
                see &= z < near[xi[:, 1], xi[:, 0]] + 9.0
            see &= (xy[:, 0] > 2) & (xy[:, 1] > 2) & (xy[:, 0] < 1252) & (xy[:, 1] < 1252)
            col = G.sample(L[v], xy, cv2.INTER_CUBIC).astype(np.float32)
            mn = G.sample(man[v].astype(np.float32), xy)
            shade = np.exp(np.clip((sh(nm)[:, 1:] @ light[v][1:]) - (sh(np.array([[0., 0, 1]]))[:, 1:] @ light[v][1:]), -.9, .35))
            col = np.maximum(col, 0) / (1 + .85 * (shade - 1))[:, None].astype(np.float32)
            wt = np.where(see & (mn > .9), np.clip(f - .12, 0, 1) ** 2.2, 0)
            if v != "prof":                                      # the ear's picture is the profile's alone: the others put it elsewhere
                pl = pm * np.c_[np.sign(pm[:, 0]), np.ones((len(pm), 2))]
                e_ = cams["prof"].project(pl)[0]
                r_ = np.linalg.norm((e_ - [732, 604]) / [92, 128], axis=1)
                wt = wt * np.where(np.abs(pm[:, 0]) > 45, np.clip((r_ - .95) / .25, 0, 1), 1)
            C_, W_ = np.zeros((SS, SS, 3), np.float32), np.zeros((SS, SS), np.float32)
            C_[m] = col
            W_[m] = wt
            soft = cv2.erode((W_ > 0).astype(np.uint8), np.ones((5, 5)), iterations=SS // 512).astype(np.float32)   # keep off the occlusion edges
            W_ *= cv2.GaussianBlur(soft, (0, 0), SS / 340)
            layers[v] = (C_, W_)
        u = np.zeros((SS, SS), np.float32); u[m] = pm[:, 0]
        flip = lambda a: a[:, ::-1].copy()
        for v in ("tq", "prof"):                                  # his right side: the left side's pictures, mirrored
            C_, W_ = layers[v]
            layers[v + "_m"] = (flip(C_), flip(W_) * np.clip((-u - 12) / 18, 0, 1))
            layers[v] = (C_, W_ * np.clip((u + 30) / 18, 0, 1))
        pref = {"front": 1.0, "tq": .75, "tq_m": .7, "prof": .8, "prof_m": .75}
        lay = {k: (c, w * pref[k]) for k, (c, w) in layers.items()}
        ref = lay["front"]
        # colour: each side picture brought to the front's where they overlap (smooth gain)
        for k in lay:
            if k == "front":
                continue
            c, w = lay[k]
            if tile == 0:                                         # the neck tile takes the face's gains
                o = np.minimum(w, ref[1]) * m
                gain[k] = (ref[0] * o[..., None]).sum((0, 1)) / np.maximum((c * o[..., None]).sum((0, 1)), 1e-6)
            g = gain[k]
            print(name, k, "gain", g.round(3))
            lay[k] = (c * g.astype(np.float32), w)
        s = SS / 170
        tot = sum(w for _, w in lay.values())
        lo = hi = 0
        sharp = {k: w ** 5 for k, (_, w) in lay.items()}
        ts = sum(sharp.values()) + 1e-20
        for k, (c, w) in lay.items():
            wb = cv2.GaussianBlur(w, (0, 0), s) + 1e-9
            low = cv2.GaussianBlur(c * w[..., None], (0, 0), s) / wb[..., None]
            low = np.where((wb > 1e-6)[..., None], low, 0)
            sm = cv2.GaussianBlur(w, (0, 0), s * .6) * (w > 0)
            lay[k] = (c, w, low, sm)
        tb = sum(l[3] for l in lay.values()) + 1e-12
        for k, (c, w, low, sm) in lay.items():
            lo = lo + low * (sm / tb)[..., None]
            hi = hi + (c - low) * (sharp[k] / ts)[..., None]
        have = (tot > 1e-5).astype(np.float32)
        tex = np.maximum(lo + hi, .002) * have[..., None]
        out[name] = (tex, have, m, pos, nor)
        print(name, "covered", round(float(have[m].mean()), 3), round(time.time() - t0, 1), "s", flush=True)
        cv2.imwrite(os.path.join(TEX, f"{name}_raw.png"), cv2.cvtColor((srgb(tex) * 255).astype(np.uint8), cv2.COLOR_RGB2BGR))
    np.savez(os.path.join(ict.WORK, "bake.npz"), **{f"{n}_{k}": a for n, t in out.items() for k, a in zip(("tex", "have", "m", "pos", "nor"), t)})
    a = cv2.resize((srgb(out["face"][0]) * 255).astype(np.uint8), (1400, 1400), interpolation=cv2.INTER_AREA)
    b = cv2.resize((srgb(out["neck"][0]) * 255).astype(np.uint8), (1400, 1400), interpolation=cv2.INTER_AREA)
    cv2.imwrite(os.path.join(F.OUT, "bake_raw.png"), cv2.cvtColor(np.concatenate([a, b], 1), cv2.COLOR_RGB2BGR))


if __name__ == "__main__":
    main()
    sys.stdout.flush(); os._exit(0)
