"""Hair and lashes for the scan head, strand by strand, read off the pictures.

  "$SGT_PYIMG" -I scripts/parts/scanhead/hair.py       placed.npz, tex/, R010 -> cache/scanhead/hair.npz
  build(coll, head, info)                              in Blender: the Curves objects from hair.npz

Where the hair grows is the skin map's own dark scalp; how long it is, which way each tuft runs and what colour it
is come from the picture that sees that spot best.
"""
import json, os, sys, time
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import ict
NPZ = os.path.join(ict.WORK, "hair.npz")
SEED = 7
TIPS = 10                               # which tufts stand up: chosen by the outline against the drawing
HP = dict(top_per_cm2=230, side_per_cm2=125, tuft_mm=13.0, len_top=(27, 40), len_side=(1.6, 9.0), lift=.67, curl=(4, 24),
          clump=.66, peak=(10.0,), r_mm=.034, flyaway=.07)
# the line on each profile picture between the clipped sides and the long top (picture pixels)
LINE = {"prof": [(480, 262), (540, 290), (620, 300), (760, 310), (860, 330), (940, 380), (990, 440), (1010, 500)],
        "rprof": [(255, 410), (280, 365), (330, 332), (400, 312), (500, 308), (600, 308), (700, 302), (790, 285)]}


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def rot(v, k, a):
    """Rodrigues: v about unit k by a (arrays)."""
    c, s = np.cos(a)[..., None], np.sin(a)[..., None]
    return v * c + np.cross(k, v) * s + k * (k * v).sum(-1, keepdims=True) * (1 - c)


def orientation(gray, s=7.0):
    """Dominant hair direction per pixel (angle of the strokes) and how sure it is."""
    import cv2
    g = cv2.GaussianBlur(gray, (0, 0), 1.4)
    gx, gy = cv2.Sobel(g, cv2.CV_32F, 1, 0), cv2.Sobel(g, cv2.CV_32F, 0, 1)
    a, b, c = (cv2.GaussianBlur(x, (0, 0), s) for x in (gx * gx, gy * gy, gx * gy))
    th = .5 * np.arctan2(2 * c, a - b) + np.pi / 2
    coh = np.sqrt((a - b) ** 2 + 4 * c * c) / (a + b + 1e-3)
    return th, coh


# the drawing's hair outline from the hero camera: reference_full.png, column -> row (pixels)
OUTLINE = dict(x=(766, 842, 3), y=[36, 32, 29, 28, 26, 24, 22, 20, 20, 18, 18, 15, 16, 14, 16, 13, 12, 16, 17, 16, 15, 22, 23, 21, 28, 30])


def press(q, P, N, to, A, use, rounds=4, soft=1.3):
    """The top raised or pressed to the drawn outline: in each column of the hero picture by the gap found there, in proportion to how high a hair stands off
    the skull. Which tuft stands where is chance; the outline is not."""
    import place as PL
    from scipy.ndimage import gaussian_filter1d
    from scipy.spatial import cKDTree
    c, s = np.cos(PL.PITCH), np.sin(PL.PITCH); R = np.array([[1, 0, 0], [0, c, -s], [0, s, c]]); f = 46 / 36 * 1672
    xs = np.arange(*OUTLINE["x"]); goal = np.array(OUTLINE["y"], float); up = np.linalg.solve(A[:3].T, [0, 0, 1.0])          # a world mm up, in the model
    d, j = cKDTree(P).query(q.reshape(-1, 3), workers=4); h = np.maximum(((q.reshape(-1, 3) - P[j]) * N[j]).sum(1), 0).reshape(q.shape[:2]); hw = np.clip(h / 15, 0, 1) ** .8; front_ = ss(-50, 5, q[..., 2]).ravel(); q = q.copy()
    for k in range(rounds):
        w = (to(q.reshape(-1, 3)) - PL.LOC) @ R; u = 836 + f * w[:, 0] / -w[:, 2]; v = 470.5 - f * w[:, 1] / -w[:, 2]
        keep = np.repeat(use, q.shape[1]); gap = []
        for x, g in zip(xs, goal):
            a = np.sort(v[keep & (np.abs(u - x) < 1)]); gap.append(a[min(36, len(a) - 1)] - g if len(a) else 0)
        gap = np.array(gap); print("outline off by", round(float(np.sqrt((gap ** 2).mean())), 2), "px", end="; ")
        if k == rounds - 1:
            break
        move = np.interp(u, xs, gaussian_filter1d(gap, soft, mode="nearest"), left=0, right=0) * (-w[:, 2] / f)
        move = np.where(move > 0, move * front_, move)                    # raised in front only, or the crown grows a lid
        q += (np.clip(move, -14, 14)[:, None] * up).reshape(q.shape) * hw[..., None]
    print()
    return q


def make():
    import cv2, geom as G, fit as F, bake as B
    t0 = time.time()
    rng = np.random.default_rng(SEED)
    D = ict.load()
    Z = np.load(os.path.join(ict.WORK, "placed.npz"))
    P, W = Z["P"], Z["W"]
    S = np.load(os.path.join(ict.WORK, "shape.npz"))["P"]
    J = json.load(open(os.path.join(ict.WORK, "fit.json")))
    info = json.load(open(os.path.join(ict.WORK, "placed.json")))
    # model space -> world (similarity)
    A = np.linalg.lstsq(np.c_[P[:11248], np.ones(11248)], W[:11248], rcond=None)[0]
    scale = np.cbrt(abs(np.linalg.det(A[:3])))
    cams = {v: G.Cam(**J["cams"][v]) for v in F.PLAIN}
    img = {v: F.picture(v) for v in cams}
    man = {v: cv2.erode(F.mask_of(img[v]), np.ones((21, 21))) for v in cams}
    ori = {v: orientation(cv2.cvtColor(img[v], cv2.COLOR_RGB2GRAY).astype(np.float32)) for v in cams}
    soft = {v: B.lin(cv2.GaussianBlur(img[v], (0, 0), 2.2)) for v in cams}
    fv, ft, uv = D["fv"], D["ft"], D["uv"]
    T = np.concatenate([ict.tris(fv, ict.FACE), ict.tris(fv, ict.NECK)])
    TT = []
    for r in (ict.FACE, ict.NECK):
        k = (fv[:, 0] >= r[0]) & (fv[:, 0] < r[1])
        q = fv[k][:, 3] >= 0
        TT.append(np.concatenate([ft[k][:, [0, 1, 2]], ft[k][q][:, [0, 2, 3]]]))
    TT = np.concatenate(TT)
    N = G.normals(S, T)
    ey = (info["ball_R"][1] + info["ball_L"][1]) / 2
    # candidate roots all over, then kept by the picture's own scalp
    a, b, c = S[T[:, 0]], S[T[:, 1]], S[T[:, 2]]
    area = np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2 * scale ** 2 / 100          # cm2
    ctr = (a + b + c) / 3
    area = np.where(ctr[:, 1] > ey - 95, area, 0)
    n = int(area.sum() * max(HP["top_per_cm2"], HP["side_per_cm2"]))
    ti = rng.choice(len(T), n, p=area / area.sum())
    u = rng.random((n, 2)); f = u.sum(1) > 1; u[f] = 1 - u[f]
    bc = np.c_[1 - u.sum(1), u]
    p = np.einsum("nk,nkj->nj", bc, S[T[ti]]); nn = unit(np.einsum("nk,nkj->nj", bc, N[T[ti]]))
    q = np.einsum("nk,nkj->nj", bc, uv[TT[ti]])
    tile = np.floor(q[:, 0]).astype(int)
    lum = np.zeros(n)
    for t, name in ((0, "face"), (1, "neck")):
        im = B.lin(cv2.cvtColor(cv2.imread(os.path.join(B.TEX, name + "_roots.png")), cv2.COLOR_BGR2RGB)) @ np.float32([.2126, .7152, .0722])
        im = cv2.GaussianBlur(im, (0, 0), im.shape[0] / 4096 * 16)
        k = tile == t
        lum[k] = 1.08 * G.sample(im, (q[k] - [t, 0]) * [im.shape[1], -im.shape[0]] + [0, im.shape[0]])
    side = np.where(p[:, 0] >= 0, 1.0, -1.0)
    pm, nm = p, nn
    over, onear = np.zeros(n), np.zeros(n, bool)
    import refine as RF
    for q_ in RF.SIDES.values():                                     # each side against its own profile picture
        g_ = side == q_["s"]
        pp = cams[q_["view"]].project(p[g_])[0]
        lx, ly = np.array(LINE[q_["view"]], float).T
        over[g_] = np.interp(pp[:, 0], lx, ly) - pp[:, 1]            # px above the clipper line (+ = long)
        onear[g_] = (np.linalg.norm((pp - q_["mid"]) / [78, 100], axis=1) < 1) & (np.abs(p[g_, 0]) > 50)
    over = np.where(np.abs(p[:, 0]) < 38, np.maximum(over, 125 * ss(38, 20, np.abs(p[:, 0])) - 200 * (p[:, 2] < S[ict.LM68[0], 2] - 15) * (p[:, 1] < ey + 34)), over)
    top = ss(-26, 128, over)                                         # 0 clipped, 1 the full top: a grade of about 45 mm, no step
    y, z = p[:, 1] - ey, p[:, 2]
    zear = S[ict.LM68[0], 2]                                        # the ear's front
    blind = (z < zear - 60) & (y > -78)
    farT = ss(50, 56, p[:, 0]) * ss(8, 18, y) * ss(62, 52, y) * ss(zear + 46, zear + 36, z) * (z > zear - 6)      # seen from the front, a strip of hair stands beside his left temple
    temple = (np.abs(p[:, 0]) > 56) & (y > 34) & (z < zear + 34)
    brow_ = ss(62, 48, np.abs(p[:, 0])) * ss(26, 36, y) * (z > S[:9409, 2].max() - 75)      # the front hairline: single hairs thin out over 8 mm of skin, not an edge
    lum = np.where((brow_ > .5) & (lum < .19), lum * np.exp(rng.normal(0, .30, n)), lum)
    farT = farT * ss(.17, .11, lum)                                    # only where hair is painted: on bare skin it read as pale worms when he looks to his right
    ok = ((lum < .115) | ((brow_ > .5) & (lum < .15)) | blind | temple | (farT > .3)) & ((y > 34 + 10 * ss(20, 50, np.abs(p[:, 0]))) | ((z < zear + 26) & (y > -12)) | (farT > .3) | (z < zear - 38))
    behind = onear & (z < zear - 17) & (z > zear - 62) & (np.abs(p[:, 0]) < 76.5) & (y > -14) & (y < 40) & (nn[:, 0] * side > .72)     # the scalp behind the ear: the profile picture shows the ear there
    ok = (ok & ~onear) | behind
    print("roots behind the ears", int(behind.sum()))
    ok &= y > -92
    dens = np.where(top > .3, HP["top_per_cm2"], HP["side_per_cm2"]) / max(HP["top_per_cm2"], HP["side_per_cm2"])
    dens = dens * np.where(blind | behind, 1, np.where(temple | (farT > .3), .8, ss(.115, .06, lum) ** .6))
    ok &= rng.random(n) < dens
    edge = np.zeros(n)
    fr_ = np.flatnonzero(ok & (brow_ > .5))
    if len(fr_):                                                     # how near the outer edge of the front hairline a root stands: few neighbours below it
        from scipy.spatial import cKDTree as KD_
        q_ = p[fr_] - [0, 0, 0]; m_ = KD_(q_).query_ball_point(q_ + np.array([0, -4.5, 1.5]), 3.2, return_length=True); edge[fr_] = 1 - ss(0, np.percentile(m_, 55), m_)
    i = np.flatnonzero(ok)
    p, nn, pm, nm, side, top, y, z, over, edge, farT = (x[i] for x in (p, nn, pm, nm, side, top, y, z, over, edge, farT))
    n = len(i)
    print("roots", n, "long", int((top > .5).sum()), "scalp cm2", round(float(area.sum())), round(time.time() - t0, 1), "s")

    def read(P_, N_, sd):
        """Direction (3D tangent, undirected) and colour of the hair at points, from the picture that faces them."""
        m = len(P_)
        best, dirn, col, coh = np.full(m, -1.0), np.zeros((m, 3)), np.zeros((m, 3)), np.zeros(m)
        for v in cams:
            c_ = cams[v]
            xy, _ = c_.project(P_ + N_ * 5)
            d = unit(c_.eye - P_)
            f_ = (N_ * d).sum(1) + (.1 if v.endswith("prof") else .05 if v.endswith("tq") else 0)
            xi = np.clip(xy.astype(int), 0, 1253)
            f_ = np.where((man[v][xi[:, 1], xi[:, 0]] > 0) & (f_ > .3), f_, -1)
            lum_ = soft[v][xi[:, 1], xi[:, 0]] @ np.float32([.2126, .7152, .0722])
            f_ = np.where(lum_ < .13, f_, -1)                         # backdrop or skin, not hair
            g = f_ > best
            th, ch = ori[v][0][xi[:, 1], xi[:, 0]], ori[v][1][xi[:, 1], xi[:, 0]]
            e1 = unit(np.cross(N_, d)); e2 = np.cross(N_, e1)
            x0 = c_.project(P_)[0]; j1 = c_.project(P_ + e1)[0] - x0; j2 = c_.project(P_ + e2)[0] - x0
            det = j1[:, 0] * j2[:, 1] - j1[:, 1] * j2[:, 0]
            det = np.where(np.abs(det) < 1e-3, 1e-3, det)
            wx, wy = np.cos(th), np.sin(th)
            al, be = (wx * j2[:, 1] - wy * j2[:, 0]) / det, (j1[:, 0] * wy - j1[:, 1] * wx) / det
            t3 = unit(e1 * al[:, None] + e2 * be[:, None])
            dirn[g], col[g], coh[g], best[g] = t3[g], soft[v][xi[:, 1], xi[:, 0]][g], ch[g], f_[g]
        return dirn, col, coh, best

    # the way hair lies: forward and down off a crown whorl behind the top
    crown = np.array([6.0, ey + 88, S[:11248, 2].min() + 48])
    def flow(P_, N_, t):
        fwd = unit(P_ - crown)
        base = fwd * np.array([.7, .55, 1.0]) + np.array([0, .12, .25])
        down = np.array([0, -1.0, 0.0]) + np.c_[np.zeros(len(P_)), np.zeros(len(P_)), np.where(P_[:, 2] > zear - 20, .35, -.25)]
        sweep = np.array([1.0, .10, .38]) + np.array([-.55, .35, 0]) * ss(8, 34, P_[:, 0])[:, None] - np.array([0, .75, 0]) * ss(40, 72, P_[:, 0])[:, None]      # the drawing: from his right over to his left, and down there
        base = base * .30 + sweep * .85
        t = ss(.18, .80, t)
        d = base * t[:, None] + down * (1 - t[:, None])
        return unit(d - N_ * (d * N_).sum(1, keepdims=True))

    fl = flow(p, nn, top)
    dr, col, coh, seen = read(pm, nm, side)
    dr *= np.where((dr * fl).sum(1) < 0, -1, 1)[:, None]
    K = 9
    s_ = np.linspace(0, 1, K)
    # ---- the clipped sides: short, straight, following the picture
    L = HP["len_side"][0] + (HP["len_side"][1] - HP["len_side"][0]) * ss(-90, 40, over) ** 1.5
    L = L * (.8 + .4 * rng.random(n)) * (.55 + .45 * ss(-88, -50, y))
    L = L + 5.0 * farT * (.6 + .6 * rng.random(n))
    d0 = unit(fl * .55 + dr * (.75 * coh * (seen > .15))[:, None] + rng.normal(0, .11, (n, 3)))
    d0 = unit(d0 - nn * (d0 * nn).sum(1, keepdims=True))
    li = (.10 + .22 * top + .24 * farT)[:, None]
    dirs = unit(d0[:, None] * (1 - li[:, None] + .35 * s_[None, :, None]) + nn[:, None] * (li[:, None] * (1.25 - .75 * s_[None, :, None])))
    short = p[:, None] + np.concatenate([np.zeros((n, 1, 3)), np.cumsum((dirs[:, 1:] + dirs[:, :-1]) / 2, 1)], 1) / (K - 1) * L[:, None, None]
    # ---- the long top: tufts
    from scipy.spatial import cKDTree
    J_ = np.flatnonzero(top > .02)
    seeds, tr = [], rng.permutation(J_)
    tree = None
    r = HP["tuft_mm"]
    grid = {}
    for k in tr:                                                   # Poisson discs
        key = tuple((p[k] // r).astype(int))
        near = [m for dx in (-1, 0, 1) for dy in (-1, 0, 1) for dz in (-1, 0, 1) for m in grid.get((key[0] + dx, key[1] + dy, key[2] + dz), ())]
        if all(((p[m] - p[k]) ** 2).sum() > r * r for m in near):
            grid.setdefault(key, []).append(k); seeds.append(k)
    seeds = np.array(seeds); M = len(seeds)
    gp, gn, gt = p[seeds], nn[seeds], top[seeds]
    # neighbours lean together: a slow drift over the head, only a little of each tuft's own
    fq = rng.normal(0, 1, (6, 3)) / 26; ph = rng.uniform(0, 6.28, 6); am = rng.normal(0, .16, (6, 3)); drift = sum(np.sin(gp @ fq[k_] + ph[k_])[:, None] * am[k_] for k_ in range(6))
    gd = unit(flow(gp, gn, gt) * .8 + dr[seeds] * (1.0 * coh[seeds] * (seen[seeds] > .1))[:, None] + rng.normal(0, .09, (M, 3)) + drift + np.array([.10, 0, .05]))
    front = ss(-18, 30, gp[:, 2] - (S[:9409, 2].max() - 62)) * gt      # the fringe over the forehead
    back_ = np.array([.42, .80, -.22]) + rng.normal(0, .15, (M, 3)) + drift      # the drawn fringe rises and sweeps to his left
    gd = unit(gd * (1 - .8 * front[:, None]) + back_ * (.8 * front[:, None]))
    lift = HP["lift"] * (.65 + .7 * rng.random(M)) * (1 + .5 * ss(6, 34, gp[:, 0])) * (.04 + .96 * ss(.35, 1.0, gt)) * (1 + 1.1 * front)
    ahead = ss(-50, 12, gp[:, 2])      # 1 over the front half of the head, 0 behind: what the drawing shows is fitted to it, the back is a plain barber's grade
    GL = (.58 + .42 * ahead) * (HP["len_top"][0] + (HP["len_top"][1] - HP["len_top"][0]) * rng.random(M) ** 1.2) / scale
    GL = GL * (1 + front * rng.normal(.04, .34, M)).clip(.45, 1.7)      # an uneven fringe: a few locks long, some short
    GL = GL * np.exp(rng.normal(0, .20, M)) * (.24 + .76 * ss(.10, .95, gt)) * (1 + .10 * front) * (1 - .34 * ahead * ss(12, 36, gp[:, 0])) * (1 - .30 * ahead * ss(-10, -36, gp[:, 0])) * (1 - .62 * (1 - ahead) * ss(1.0, .25, gt))      # shorter down both sides
    up_ = np.array([.80, .62, -.62]) + rng.normal(0, .10, (M, 3)) + drift * .7       # at the hairline the skin faces forward: there "off the skin" is up, not out, and his roots show
    fr = (.92 * ss(.02, .45, front))[:, None]
    tr_ = np.random.default_rng(int(os.environ.get('HAIR_TIPS', TIPS))); tipt = (tr_.random(M) < .34 * ss(-8, 2, gp[:, 0]) * ss(.55, .9, gt) * ss(-70, -20, gp[:, 2] - (S[:9409, 2].max() - 75)))      # the drawing's broken outline: some tufts from the middle to his left stand up in a point
    up_ = np.where(tipt[:, None], np.array([.38, .95, -.25]) + tr_.normal(0, .14, (M, 3)), up_); fr = np.where(tipt[:, None], .95, fr); GL = np.where(tipt, np.maximum(GL, 21 / scale), GL)
    print('tips', int(tipt.sum()))
    e0 = unit(unit(gd + gn * lift[:, None]) * (1 - fr) + unit(up_ + gn * .15) * fr)
    print("fringe tufts", int((fr > .4).sum()), "of", M)
    # each tuft curls over: about the axis across its run, tilted at random
    ax = unit(np.cross(gn, gd) + rng.normal(0, .20, (M, 3)))
    curl = np.radians(HP["curl"][0] + (HP["curl"][1] - HP["curl"][0]) * rng.random(M)) * (.55 + .45 * gt) * (1 - .35 * front)
    wave = rng.normal(0, .05, M)
    Kt = 14
    st = np.linspace(0, 1, Kt)
    g = np.zeros((M, Kt, 3)); g[:, 0] = gp
    d = e0.copy()
    for k in range(1, Kt):
        d = unit(rot(d, ax, curl / (Kt - 1) * (.5 + 1.0 * st[k])) + np.cross(gn, gd) * (wave * np.cos(st[k] * 5) / Kt * 1.6)[:, None])
        g[:, k] = g[:, k - 1] + d * (GL / (Kt - 1))[:, None]
    # keep tufts off the skull
    sk = cKDTree(S[:11248]); Nn = N[:11248]
    for _ in range(3):
        dist, j = sk.query(g.reshape(-1, 3))
        h = ((g.reshape(-1, 3) - S[j]) * Nn[j]).sum(1)
        need = np.tile(np.minimum(1.2 + 7 * st, 5.0), M)
        g += (Nn[j] * np.clip(need - h, 0, 6)[:, None]).reshape(M, Kt, 3) * np.minimum(st * 4, 1)[None, :, None]
    # low on the sides nothing stands off the head: a stray tuft there breaks the clipped outline
    dist, j = sk.query(g.reshape(-1, 3))
    h = ((g.reshape(-1, 3) - S[j]) * Nn[j]).sum(1).reshape(M, Kt)
    # how high the hair stands, against the drawing's outline: low on his right, highest over the bridge of the nose, tips to his left
    gx = gp[:, 0]; fwd_ = ss(-55, -8, gp[:, 2] - (S[:9409, 2].max() - 75))
    lim = 2.2 + (.42 * (1 - ahead) * ss(.2, 1.0, gt) + ahead) * (19 - 13.0 * ss(2, -34, gx) + (11.0 * np.exp(-((gx - HP["peak"][0]) / 13) ** 2) + 3.5 * ss(16, 34, gx)) * fwd_) * ss(.30, 1.0, gt) + 6.0 * tipt
    peak = h.max(1); nb = cKDTree(gp).query(gp, k=7)[1][:, 1:]                       # none stands alone
    lim = np.minimum(lim, np.maximum(np.median(np.minimum(peak, lim)[nb], 1) + (5.0 + 6.0 * tipt) / scale, 2.6))
    hp_ = np.maximum(h, 0); soft_h = hp_ / (1 + (hp_ / lim[:, None]) ** 4) ** .25      # pressed down, not cut off flat
    g -= (Nn[j].reshape(M, Kt, 3) * (hp_ - soft_h)[..., None])
    # strands of the top join their nearest tufts
    dist, jn = cKDTree(gp).query(p[J_], k=3)
    pick = np.where(rng.random(len(J_)) < .82, 0, np.where(rng.random(len(J_)) < .7, 1, 2))
    gi = jn[np.arange(len(J_)), pick]
    ln = np.clip(rng.normal(.95, .13, len(J_)), .55, 1.2)
    hl = edge[J_]
    fly = rng.random(len(J_)) < HP["flyaway"]
    cl = np.where(fly, .25, np.clip(rng.normal(HP["clump"], .12, len(J_)), .3, .97))
    # two scales: strands gather in locks 2.4 mm apart, locks lean into their tuft
    lock = np.unique((p[J_] // (4.6 / scale)).astype(int), axis=0, return_inverse=True)[1].ravel()
    nl = lock.max() + 1
    cnt = np.bincount(lock, minlength=nl)[:, None]
    lc = np.stack([np.bincount(lock, p[J_][:, k], nl) for k in range(3)], 1) / cnt
    ld = np.stack([np.bincount(lock, gi * 1.0, nl)], 1)
    first = np.zeros(nl, int); first[lock[::-1]] = np.arange(len(J_))[::-1]
    same = rng.random(len(J_)) < .9
    gi = np.where(same, gi[first[lock]], gi)                        # a lock belongs to one tuft
    llen = np.clip(rng.normal(.86, .19, nl), .4, 1.15)[lock]
    ln = np.where(same, llen * rng.normal(1, .10, len(J_)), ln)
    off_l = lc[lock] - gp[gi]                                       # tuft -> lock
    off_s = p[J_] - lc[lock]                                        # lock -> strand
    ln = ln * (1 - .62 * hl * rng.random(len(J_)) ** .5)              # the outermost hairs are short
    kf = np.clip(st[None] * ln[:, None], 0, 1.25) * (Kt - 1)
    k0 = np.minimum(kf.astype(int), Kt - 2); w = (kf - k0)[..., None]
    gg = g[gi]
    path = np.take_along_axis(gg, k0[..., None], 1) * (1 - w) + np.take_along_axis(gg, k0[..., None] + 1, 1) * w
    ct_ = np.clip(rng.normal(HP["clump"], .16, nl), .25, .95)[lock]
    ct_ = np.where(fly, .2, ct_)
    keep_l = 1 - ct_[:, None] * ss(.05, 1.05, st)[None]
    keep_s = 1 - np.where(fly, .1, np.clip(rng.normal(.62, .15, nl), .2, .92)[lock])[:, None] * ss(0, .8, st)[None]
    def wave_(m_, amp):
        z_ = rng.normal(0, 1, (m_, 3, 3))
        return amp * sum(z_[:, h_][:, None] * np.sin(st[None, :, None] * (2.5 + 2.5 * h_) + z_[:, h_, :1][:, None] * 9) / (h_ + 1) for h_ in range(3))
    wl = wave_(nl, 1.0)[lock] * (.25 + .75 * ss(.35, .85, gt[gi]))[:, None, None]      # straight where the grade begins
    ws = wave_(len(J_), 1.0)
    grow = st[None, :, None] ** 1.2
    long_ = path + off_l[:, None] * keep_l[..., None] + off_s[:, None] * keep_s[..., None] + wl * grow * .40 + ws * grow * np.where(fly, 1.8, .30)[:, None, None]
    dist, j = sk.query(long_.reshape(-1, 3))                         # nothing under the skin
    h = ((long_.reshape(-1, 3) - S[j]) * Nn[j]).sum(1)
    long_ += (Nn[j] * np.clip(np.tile(np.minimum(.3 + 4 * st, 1.6), len(J_)) - h, 0, 8)[:, None]).reshape(long_.shape) * np.minimum(st * 5, 1)[None, :, None]
    # ---- blend by the clipper line
    b_ = top[J_]
    isl = rng.random(len(J_)) < ss(.02 + .18 * (ah_ := ss(-50, 12, p[J_, 2])), .45 + .13 * ah_, b_)      # below that a tuft is as short as it is wide and reads as a curl: clipped hair instead
    A_sh = np.ones(n, bool); A_sh[J_[isl]] = False
    # the loose lock on his forehead, his right side: a few thin strands of the fringe hang down over the skin
    lk = []
    fc = cams["front"]
    tid_, bc_, _ = G.render(S, T, fc)
    for (x0, y0), (x1, y1), m_, sag in (((506, 222), (456, 368), 150, 11), ((516, 222), (489, 338), 90, 7)):
        s14 = np.linspace(0, 1, Kt)
        px_ = np.c_[x0 + (x1 - x0) * s14 + sag * np.sin(np.pi * s14), y0 + (y1 - y0) * s14]
        q_ = px_.astype(int); t_ = tid_[q_[:, 1], q_[:, 0]]
        on = np.einsum("nk,nkj->nj", bc_[q_[:, 1], q_[:, 0]].astype(float), S[T[t_]]); no = unit(np.einsum("nk,nkj->nj", bc_[q_[:, 1], q_[:, 0]].astype(float), N[T[t_]]))
        mid_ = on + no * (1.0 + 5.5 * np.sin(np.pi * np.minimum(s14 * .85 + .15, 1)) * (1 - .6 * s14))[:, None]
        for _ in range(m_):
            u_ = rng.normal(0, 1, 3) * [1.1, .5, .5]
            e_ = rng.uniform(.72, 1.0)
            lk.append(np.stack([np.interp(s14 * e_, s14, mid_[:, c_]) for c_ in range(3)], 1) + u_ * (1 - .75 * s14[:, None]) + rng.normal(0, .22, 3) * s14[:, None])
    lk = np.array(lk)
    # colour: the picture's, evened towards its mean so tufts keep their light and dark without baked light
    mean = np.median(col[(seen > .3)], 0)
    cc = np.where((seen > .15)[:, None], col, mean)
    tc = cc[seeds]
    def tint(c_, k_):
        c_ = c_ * (1 - k_) + mean * k_
        return np.clip(c_ * np.exp(rng.normal(0, .22, len(c_)))[:, None], .003, .4)
    # the drawing's clipped sides are darker than the pictures' flat light says (finish.py darkens the scalp under them too)
    ah_ = ss(-50, 12, p[A_sh, 2])[:, None]; csh = (np.array([.56, .53, .50]) * (1 - ah_) + np.array([.92, .90, .90]) * ah_) * (1 - .34 * ss(18, 40, p[A_sh, 0])[:, None]) * tint(cc[A_sh], .7) * np.exp(rng.normal(0, .42, int(A_sh.sum())) * (1 - .45 * ss(18, 40, p[A_sh, 0])))[:, None]      # uneven, or hairs melt into a painted patch; wider than this the palest read as specks from behind
    clg = tint(cc[J_[isl]] * .5 + tc[gi[isl]] * .5, .35) * np.array([1.80, 1.98, 2.14])      # the drawing's lit brown, measured in the still
    # the drawn front is darkest just above the forehead and catches the light only along its crest
    mid_p = long_[isl][:, 8]; dm_, jm_ = sk.query(mid_p); hm_ = ((mid_p - S[jm_]) * Nn[jm_]).sum(1); zf = S[:9409, 2].max() - 75
    deep_ = ss(-34, -6, mid_p[:, 2] - zf) * ss(17, 6, hm_) * ss(50, 38, np.abs(mid_p[:, 0])); clg = clg * (1 - .52 * deep_[:, None]); print("dark front strands", int((deep_ > .5).sum()))
    to = lambda x: x @ A[:3] + A[3]
    # ---- brows and stubble: short hairs where the skin map is dark, along the pictures' own strokes
    im = B.lin(cv2.cvtColor(cv2.imread(os.path.join(B.TEX, "face_raw.png")), cv2.COLOR_BGR2RGB))
    lm_ = im @ np.float32([.2126, .7152, .0722]); Sz = lm_.shape[0]
    fine = cv2.GaussianBlur(lm_, (0, 0), Sz / 1600)
    nf = 150000
    ar = np.where((np.arange(len(T)) < len(TT)) & (T[:, 0] < 9409), np.linalg.norm(np.cross(b - a, c - a), axis=1), 0)
    ar = np.where((ctr[:, 1] < ey + 32) & (ctr[:, 1] > ey - 118) & (np.abs(ctr[:, 0]) < 82), ar, 0)
    t2 = rng.choice(len(T), nf, p=ar / ar.sum())
    u2 = rng.random((nf, 2)); f2 = u2.sum(1) > 1; u2[f2] = 1 - u2[f2]
    b2_ = np.c_[1 - u2.sum(1), u2]
    pf, nfm = np.einsum("nk,nkj->nj", b2_, S[T[t2]]), unit(np.einsum("nk,nkj->nj", b2_, N[T[t2]]))
    qf = np.einsum("nk,nkj->nj", b2_, uv[TT[t2]])
    lf = G.sample(fine, qf * [Sz, -Sz] + [0, Sz])
    yf, xf_ = pf[:, 1] - ey, np.abs(pf[:, 0])
    is_brow = (yf > 5) & (yf < 28) & (xf_ < 58) & (lf < .115) & (qf[:, 0] < 1)
    is_beard = (yf < -28) & (lf < .20) & (qf[:, 0] < 1) & (np.linalg.norm(pf - S[ict.LM68[62]], axis=1) > 0)
    lips = (np.abs(yf - (S[ict.LM68[62], 1] - ey)) < 9) & (xf_ < 27)
    is_beard &= ~lips
    jaw_ = ss(38, 66, -yf + .30 * (xf_ - 40)) * (1 - ss(104, 122, -yf)) * (yf < -34) * (qf[:, 0] < 1) * ~lips      # and thinly all along the jaw, or moustache and chin patch stand alone
    pk = .11 * jaw_ * (.6 + .4 * ss(62, 88, -yf)) + np.where(is_brow, .40 * ss(.115, .05, lf), 0) + np.where(is_beard, .40 * ss(.21, .07, lf), 0)
    kf_ = np.flatnonzero(rng.random(nf) < pk)
    pf, nfm, yf, lf, br = pf[kf_], nfm[kf_], yf[kf_], lf[kf_], is_brow[kf_]
    sf = np.where(pf[:, 0] >= 0, 1.0, -1.0); mir_ = np.c_[sf, np.ones((len(pf), 2))]
    dfl = np.where(br[:, None], np.c_[sf * 1.0, np.where(np.abs(pf[:, 0]) < 20, .9, .12), -.35 * np.ones(len(pf))], np.c_[sf * .12, -np.ones(len(pf)), -.12 * np.ones(len(pf))])
    dfl = unit(dfl - nfm * (dfl * nfm).sum(1, keepdims=True))
    od = {}
    hold = dict(ori)
    for v in cams:
        ori[v] = orientation(cv2.cvtColor(img[v], cv2.COLOR_RGB2GRAY).astype(np.float32), 3.0)
    drf, cf, chf, sn = read(pf, nfm, sf)
    ori.update(hold)
    drf *= np.where((drf * dfl).sum(1) < 0, -1, 1)[:, None]
    d0 = unit(dfl * .55 + drf * (chf * (sn > .2))[:, None] + rng.normal(0, .22, (len(pf), 3)))
    d0 = unit(d0 - nfm * (d0 * nfm).sum(1, keepdims=True))
    Lf = np.where(br, rng.uniform(4.0, 8.5, len(pf)), rng.uniform(.8, 2.3, len(pf))) / scale
    lf_ = np.where(br, .16, .42)[:, None]
    s6 = np.linspace(0, 1, 5)
    fuzz = pf[:, None] + (d0 * (1 - lf_))[:, None] * (s6[None, :, None] * Lf[:, None, None]) + (nfm * lf_)[:, None] * ((s6 - .45 * s6 ** 2)[None, :, None] * Lf[:, None, None])
    cfz = np.where(br[:, None], np.float32([.030, .020, .014]), np.float32([.046, .030, .020])) * np.exp(rng.normal(0, .35, len(pf)))[:, None]
    grey = (~br) & (rng.random(len(pf)) < .04)
    cfz[grey] = np.float32([.15, .12, .095])                      # paler ones, no white: those glint in the shade under the chin
    print("brow hairs", int(br.sum()), "stubble", int((~br).sum()))
    # ---- lashes: strands drawn inside the model's own lash strips
    from scipy.interpolate import LinearNDInterpolator
    lash = []
    for nm, e in (("lash_L", "L"), ("lash_R", "R")):
        a_, b2 = ict.RANGES[nm]
        ball = np.array(info["ball_" + e])
        k = np.flatnonzero((fv[:, 0] >= a_) & (fv[:, 0] < b2))
        parts = np.split(k, np.flatnonzero(np.diff(fv[k, 0]) > 60) + 1) if False else [k[(fv[k, 0] - a_) // 114 == h_] for h_ in range(6)]
        for q_ in parts:
            v_ = fv[q_].ravel(); t_ = ft[q_].ravel(); g_ = v_ >= 0
            U, X = uv[t_[g_]], P[v_[g_]]
            r_ = np.linalg.norm(X - ball, axis=1)
            cu, cv = np.corrcoef(U[:, 0], r_)[0, 1], np.corrcoef(U[:, 1], r_)[0, 1]
            f_ = LinearNDInterpolator(U, X)
            ax_ = 1 if abs(cv) > abs(cu) else 0
            lo, hi = U.min(0), U.max(0)
            sgn = cv if ax_ else cu
            upper = X[:, 1].mean() > ball[1] - 2
            m_ = 60 if upper else 26
            base = lo[1 - ax_] + (hi - lo)[1 - ax_] * np.sort(rng.random(m_))
            tt = np.linspace(.02, 1, 7)
            for b0 in base:
                q2 = np.zeros((7, 2))
                q2[:, ax_] = (lo[ax_] + (hi - lo)[ax_] * tt * rng.uniform(.6, .95)) if sgn > 0 else (hi[ax_] - (hi - lo)[ax_] * tt * rng.uniform(.6, .95))
                q2[:, 1 - ax_] = b0 + rng.normal(0, .012) * tt
                x_ = f_(q2)
                if np.isfinite(x_).all():
                    lash.append(x_)
    lash = np.array(lash)
    # the pictures' face (S) is not quite the placed one (his expression, the leaner jaw): each strand goes with the skin at its root
    kd_ = cKDTree(S[:11248]); mv = P[:11248] - S[:11248]
    def on(q_):
        d_, j_ = kd_.query(q_[:, 0], k=6); w_ = 1 / np.maximum(d_, .3) ** 2
        return q_ + ((mv[j_] * w_[..., None]).sum(1) / w_.sum(1, keepdims=True))[:, None]
    short, long_, lk, fuzz = on(short), on(long_), on(lk), on(fuzz)
    long_ = press(long_, P[:11248], N[:11248], to, A, isl)
    import neck_line as NL
    np.savez(NPZ, short=NL.strands(to(short[A_sh]).astype(np.float32)), long=to(np.concatenate([long_[isl], lk])).astype(np.float32), col_short=csh.astype(np.float32),
             col_long=np.concatenate([clg, np.tile(np.median(clg, 0) * .8, (len(lk), 1)) * np.exp(rng.normal(0, .2, len(lk)))[:, None]]).astype(np.float32), lash=to(lash).astype(np.float32), fuzz=NL.strands(to(fuzz).astype(np.float32)), col_fuzz=cfz.astype(np.float32), fuzz_brow=br, guides=to(g).astype(np.float32), mean=mean)
    print("short", int(A_sh.sum()), "long", int(isl.sum()), "tufts", M, "lashes", len(lash), "mean colour", mean.round(3), round(time.time() - t0, 1), "s")


# ------------------------------------------------------------------------------------------------ Blender
def curves(name, coll, pts, rad, mat, col=None):
    import bpy
    n, K = pts.shape[:2]
    cu = bpy.data.hair_curves.new(name)
    cu.add_curves([K] * n)
    cu.attributes["position"].data.foreach_set("vector", (pts / 1000).astype(np.float32).ravel())
    ra = cu.attributes.get("radius") or cu.attributes.new("radius", "FLOAT", "POINT")
    ra.data.foreach_set("value", (rad / 1000).astype(np.float32).ravel())
    if col is not None:
        c = cu.attributes.new("tint", "FLOAT_VECTOR", "CURVE")
        c.data.foreach_set("vector", col.astype(np.float32).ravel())
    cu.materials.append(mat)
    ob = bpy.data.objects.new(name, cu)
    coll.objects.link(ob)
    return ob


def material(name, gain=.6, rough=.42):
    import bpy
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree; t.nodes.clear()
    a = t.nodes.new("ShaderNodeAttribute"); a.attribute_name = "tint"
    g = t.nodes.new("ShaderNodeVectorMath"); g.operation = "SCALE"; g.inputs[3].default_value = gain
    i = t.nodes.new("ShaderNodeHairInfo")
    tip = t.nodes.new("ShaderNodeMapRange"); tip.inputs[1].default_value = .3; tip.inputs[3].default_value = .85; tip.inputs[4].default_value = 1.08
    s = t.nodes.new("ShaderNodeVectorMath"); s.operation = "SCALE"
    h = t.nodes.new("ShaderNodeBsdfHairPrincipled"); h.parametrization = "COLOR"
    h.inputs["Roughness"].default_value = rough; h.inputs["Radial Roughness"].default_value = .4
    h.inputs["Random Roughness"].default_value = .2; h.inputs["Coat"].default_value = 0.0; h.inputs["IOR"].default_value = 1.42
    o = t.nodes.new("ShaderNodeOutputMaterial")
    L = t.links.new
    L(a.outputs["Vector"], g.inputs[0]); L(g.outputs[0], s.inputs[0]); L(i.outputs["Intercept"], tip.inputs[0]); L(tip.outputs[0], s.inputs[3])
    L(s.outputs[0], h.inputs["Color"]); L(i.outputs["Random"], h.inputs["Random"]); L(h.outputs[0], o.inputs[0])
    return m


def build(coll, head, info, prefix="ScanHead", xf=lambda p: p):
    Z = np.load(NPZ)
    for k, r0, r1, gain in (("short", 1.1, .5, .8), ("long", 1.05, .45, .60)):
        m = material("Head.Mat.Hair." + k.title(), gain)
        K = Z[k].shape[1]
        rad = np.tile(np.linspace(r0, r1, K) * HP["r_mm"], (len(Z[k]), 1))
        rad[:, -1] *= .3
        curves(prefix + ".Hair." + k.title(), coll, xf(Z[k]), rad, m, Z["col_" + k])
    m = material("Head.Mat.Hair.Fuzz", 1.0)
    r_ = np.where(Z["fuzz_brow"], .029, .028)[:, None] * np.array([[1.0, .95, .8, .55, .15]])
    curves(prefix + ".Fuzz", coll, xf(Z["fuzz"]), r_, m, Z["col_fuzz"])
    import scene as SC
    lm = SC.mat_simple("Lash", SC.lin("#1a120d"), .45)
    rad = np.tile(np.array([.05, .05, .045, .04, .03, .02, .006]), (len(Z["lash"]), 1))
    curves(prefix + ".Lashes", coll, xf(Z["lash"]), rad, lm)


if __name__ == "__main__":
    make()
    sys.stdout.flush(); os._exit(0)
