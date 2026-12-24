"""Bend the fitted scan model onto the pictures, vertex by vertex: optical flow between each picture and the model
textured from its neighbour, the pictured lid lines, landmarks and outlines, held smooth by a Laplacian.

  "$SGT_PYIMG" -I scripts/parts/scanhead/refine.py        fit.npz -> cache/scanhead/shape.npz, renders/scanhead/refine.png
"""
import json, os, sys, time
import numpy as np, cv2
import scipy.sparse as sp
import scipy.sparse.linalg as spl
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ict, geom as G, fit as F

EYE_R = ([33, 246, 161, 160, 159, 158, 157, 173, 133], [133, 155, 154, 153, 145, 144, 163, 7, 33])
EYE_L = ([362, 398, 384, 385, 386, 387, 388, 466, 263], [263, 249, 390, 373, 374, 380, 381, 382, 362])
NV = 14062                                    # face, neck, mouth, sockets deform; the eyeballs follow as rigid bodies


def norm(img):
    g = cv2.cvtColor(img, cv2.COLOR_RGB2GRAY).astype(np.float32)
    m = cv2.GaussianBlur(g, (0, 0), 18)
    s = np.sqrt(cv2.GaussianBlur((g - m) ** 2, (0, 0), 18)) + 8
    return np.clip(128 + 42 * (g - m) / s, 0, 255).astype(np.uint8)


def visible(P, T, cam, N, fmin):
    """Vertices the camera sees, facing it by more than fmin."""
    xy, z = cam.project(P)
    _, _, zb = G.render(P, T, cam)
    x, y = xy[:, 0].astype(int), xy[:, 1].astype(int)
    ok = (x >= 1) & (y >= 1) & (x < cam.w - 1) & (y < cam.h - 1)
    d = cam.eye - P
    f = (N * d).sum(1) / np.linalg.norm(d, axis=1)
    v = np.zeros(len(P), bool)
    v[ok] = z[ok] < zb[y[ok], x[ok]] + 2.5
    return v & (f > fmin), f, xy


def resynth(P, T, N, src, scam, dcam):
    """The picture src seen from dcam, through the model. Returns image, mask."""
    out, m = G.render(P, T, dcam, np.concatenate([P, N], 1).astype(np.float32))
    p = out[m][:, :3].astype(float)
    xy, z = scam.project(p)
    _, _, zb = G.render(P, T, scam)
    d = scam.eye - p
    f = (out[m][:, 3:] * d).sum(1) / np.linalg.norm(d, axis=1) / np.linalg.norm(out[m][:, 3:], axis=1)
    xi = np.clip(xy.astype(int), 0, [scam.w - 1, scam.h - 1])
    ok = (z < zb[xi[:, 1], xi[:, 0]] + 2.5) & (f > 0.22)
    im = np.zeros((dcam.h, dcam.w, 3), np.uint8)
    mm = np.zeros((dcam.h, dcam.w), bool)
    c = G.sample(src, xy)
    im[m] = np.where(ok[:, None], c, 0)
    mm[m] = ok
    return im, mm


def flow(a, b, m):
    """Flow a -> b where m, with a forward-backward check."""
    A, B = norm(np.where(m[..., None], a, b)), norm(b)             # outside the model, the target itself: no false edge
    d = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
    d.setFinestScale(1); d.setPatchSize(12); d.setPatchStride(4); d.setVariationalRefinementIterations(8)
    f, r = d.calc(A, B, None), d.calc(B, A, None)
    h, w = m.shape
    X, Y = np.meshgrid(np.arange(w, dtype=np.float32), np.arange(h, dtype=np.float32))
    back = cv2.remap(r, X + f[..., 0], Y + f[..., 1], cv2.INTER_LINEAR)
    err = np.linalg.norm(f + back, axis=2)
    ok = m & (err < 1.5) & (np.linalg.norm(f, axis=2) < 28) & (cv2.erode(m.astype(np.uint8), np.ones((9, 9))) > 0)
    return cv2.GaussianBlur(f, (0, 0), 2.0), ok


# 23 anatomical points of the ear, the same on the mesh (ear_points.json: triangle and barycentrics, left ear) and on each
# profile picture, read by eye off a grid (a crop enlarged 5 x, the right ear mirrored). Without them the outlines alone
# left the modelled ear 13 mm behind the pictured one, and the projection printed a second ear on it (2026-12-22).
EAR_L = [(862, 290), (735, 118), (630, 88), (815, 200), (876, 370), (858, 500), (780, 675), (640, 840), (480, 930), (320, 1000), (195, 880), (262, 690),
         (320, 735), (333, 590), (370, 502), (600, 160), (790, 330), (430, 360), (455, 250), (545, 440), (615, 560), (560, 695), (410, 705)]
EAR_R = [(868, 290), (745, 115), (620, 83), (822, 195), (880, 390), (862, 500), (770, 690), (640, 840), (470, 940), (310, 1010), (155, 880), (217, 690),
         (265, 745), (295, 590), (330, 522), (600, 162), (805, 330), (400, 360), (440, 250), (540, 440), (600, 580), (540, 700), (380, 712)]
SIDES = {"L": dict(s=1, view="prof", px=np.array(EAR_L, float) / 5 + [590, 430], mid=(697.0, 539.0)),
         "R": dict(s=-1, view="rprof", px=np.array(EAR_R, float) / 5 * [-1, 1] + [650, 460], mid=(546.0, 569.0))}


def ear_marks(mir, side):
    """The mesh's own ear points: (triangle vertices, barycentrics)."""
    J = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "ear_points.json")))
    t = np.array(J["tri"])
    return (t if side == "L" else mir[t]), np.array(J["bary"])


def ear_zone(P, cam, c, s):
    xy, z = cam.project(P[:NV])
    r = np.linalg.norm((xy - np.array(c)) / [140, 150], axis=1)
    side = np.clip((s * P[:NV, 0] - 34) / 24, 0, 1)
    return xy, z, r, side * side * (3 - 2 * side)


SWING = 6.0      # mm at most


def ear_warp(P, side, cam, mir, front, front_edge):
    """Settle an ear last: a thin-plate warp in its profile picture's plane that lays the mesh's own ear points on the
    pictured ones, held still 60 mm away, then the ear swung out or in until the front view's outline agrees."""
    from scipy.interpolate import RBFInterpolator
    tt, bb = ear_marks(mir, side)
    s, dst, mid = SIDES[side]["s"], SIDES[side]["px"], SIDES[side]["mid"]
    P = P.copy(); total = 0.0; far = 0.0
    e = front_edge[(front_edge[:, 1] > 500) & (front_edge[:, 1] < 645) & (s * (front_edge[:, 0] - 627) > 0)]
    for it in range(4):
        src = cam.project(np.einsum("nk,nkj->nj", bb, P[tt]))[0]
        xy, z, r, sd = ear_zone(P, cam, src.mean(0), s)
        th = np.linspace(0, 2 * np.pi, 24, endpoint=False)
        ring = src.mean(0) + np.stack([np.cos(th) * 170, np.sin(th) * 180], 1)
        f = RBFInterpolator(np.r_[src, ring], np.r_[dst - src, np.zeros((24, 2))], kernel="thin_plate_spline", smoothing=1.0)
        k = np.flatnonzero((r < 1.24) & (sd > 0))
        d = f(xy[k]) * (sd[k] * np.clip((1.24 - r[k]) / .2, 0, 1))[:, None]
        D3 = (d[:, :1] * cam.R[0] + d[:, 1:] * cam.R[1]) * (z[k] / cam.f)[:, None]
        P[k] += D3; far = max(far, float(np.linalg.norm(D3, axis=1).max()))
        # how far it stands off the head: the front view's outline between the ear's top and lobe
        xy, z, r, sd = ear_zone(P, cam, mid, s)
        q, zq = front.project(P[:NV])
        ear = (r < .8) & (sd > .5)
        gap = []
        for y in range(505, 640, 8):
            m = ear & (np.abs(q[:, 1] - y) < 6)
            j = np.abs(e[:, 1] - y) < 4
            if m.any() and j.any():
                gap.append(s * np.median(e[j, 0]) - (s * q[m, 0]).max())
        g = float(np.median(gap))
        root = np.percentile(s * P[:NV][ear, 0], 12)               # only what stands proud of the skull swings; its root stays
        w = np.clip((s * P[:NV, 0] - root) / 14, 0, 1) * np.clip((1.05 - r) / .25, 0, 1) * (sd > 0)
        step = float(np.clip(total + g * zq.mean() / front.f, -SWING, SWING) - total); total += step
        P[:NV, 0] += s * w * step
    src = cam.project(np.einsum("nk,nkj->nj", bb, P[tt]))[0]
    print("ear", side, "marks px off", np.linalg.norm(src - dst, axis=1).mean().round(2), "first warp mm", round(far, 1),
          "| front outline px off", round(g, 2), "swung mm", round(total, 1))
    return P


def lining(D, P, P0, width=7.0):
    """The nose's wings and nostrils move as one piece: the refinement's movement smoothed over 7 mm there, the inner walls
    taking the outer skin's. Moved point by point, a wing tore open and its lining came through (2026-12-23)."""
    M = D["mean"].astype(float) * 10
    TF = ict.tris(D["fv"], ict.FACE)
    tip = M[ict.LM68[30]]
    x, y, z = np.abs(M[:9409, 0]), M[:9409, 1] - tip[1] + 6, M[:9409, 2] - tip[2]
    near = np.flatnonzero((x < 34) & (np.abs(y) < 30) & (z > -42))
    seen = np.zeros(len(M), bool)                                   # outer skin: what some direction in front, beside or above sees
    Nm = G.normals(M, TF)
    for yaw in (-85, -50, -20, 0, 20, 50, 85):
        for pit in (-35, 0):
            c = G.Cam([np.radians(-pit), np.radians(yaw), 0], [0, 0, 1500], 4200, 600, 600, 1200, 1200)
            v, _, _ = visible(M, TF, c, Nm, .05)
            seen |= v
    outer = near[seen[near]]
    P = P.copy()
    d, j = cKDTree(P0[outer]).query(P0[near], k=60)
    w = np.exp(-.5 * (d / width) ** 2) + 1e-9
    smooth = ((P - P0)[outer[j]] * w[..., None]).sum(1) / w.sum(1)[:, None]
    f = np.clip((24 - x[near]) / 8, 0, 1) * np.clip((20 - np.abs(y[near])) / 8, 0, 1)
    f = np.where(seen[near], f * f * (3 - 2 * f) * np.clip((9 - y[near]) / 8, 0, 1), 1)[:, None]      # the bridge keeps its detail
    new = P0[near] + (P - P0)[near] * (1 - f) + smooth * f
    print("nose piece", len(near), "points,", int((~seen[near]).sum()), "inside; smoothing moved them at most", round(float(np.linalg.norm(new - P[near], axis=1).max()), 2), "mm")
    P[near] = new
    inner = near[~seen[near]]
    return P, inner


def balls(P):
    """Each eyeball's middle and radius (sphere through its white)."""
    out = []
    for a, b in (ict.EYE_L, ict.EYE_R):
        q = P[a:a + 770]; q = q[q[:, 2] < np.percentile(q[:, 2], 60)]
        x = np.linalg.lstsq(np.c_[2 * q, np.ones(len(q))], (q ** 2).sum(1), rcond=None)[0]
        out.append((x[:3], float(np.sqrt(x[3] + (x[:3] ** 2).sum()))))
    return out


def seat_balls(P, P0):
    """Each eyeball moves, rigid, to where the lids that rest on it still rest on it."""
    out = []
    for (a, b), (o0, r0) in zip((ict.EYE_L, ict.EYE_R), balls(P0)):
        d0 = np.linalg.norm(P0[:NV] - o0, axis=1) - r0
        k = np.flatnonzero((d0 < 2.5) & (P0[:NV, 2] > o0[2] + .35 * r0))
        o = o0 + np.median(P[k] - P0[k], 0)
        for _ in range(30):
            v = P[k] - o; d = np.linalg.norm(v, axis=1)
            e = d - r0 - d0[k]
            w = 1 / (1 + (e / .8) ** 2) * np.where(e < 0, 3.0, 1.0)     # too close counts more than a gap
            A = -v / d[:, None]
            o = o + np.linalg.solve((A * w[:, None]).T @ A + .02 * w.sum() * np.eye(3), -(A * w[:, None]).T @ e)
        P[a:b] = P0[a:b] + o - o0
        out.append((o - o0).round(1).tolist())
    return out


def lids_clear(P, P0, D):
    """Lids lie on the eyeball, never in it: whatever came closer than the scan model itself allows goes back out."""
    worst = 0.0
    for (o, r_), (o0, r0) in zip(balls(P), balls(P0)):
        near = np.flatnonzero((np.linalg.norm(P0[:NV] - o0, axis=1) < r0 + 9) & (P0[:NV, 2] > o0[2]))
        d0 = np.linalg.norm(P0[near] - o0, axis=1) - r0
        v = P[near] - o; d = np.linalg.norm(v, axis=1) - r_
        need = np.minimum(np.maximum(d0, .15), .9) * .9              # the thickness the lid had, up to a millimetre
        push = np.clip(need - d, 0, 6)
        worst = max(worst, float(push.max()))
        P[near] += v / np.linalg.norm(v, axis=1, keepdims=True) * push[:, None]
    return worst


def main():
    t0 = time.time()
    D = ict.load()
    Z = np.load(os.path.join(ict.WORK, "fit.npz"))
    J = json.load(open(os.path.join(ict.WORK, "fit.json")))
    cams = {v: G.Cam(**J["cams"][v]) for v in J["cams"]}
    P0 = Z["P"].copy()
    # one-sided modes cracked the right nostril: average the two halves, mostly at the nose
    full = cKDTree(D["mean"]).query(D["mean"] * [-1, 1, 1])[1]
    nose = np.exp(-((P0[:, 0] / 26) ** 2 + ((P0[:, 1] - P0[ict.LM68[33], 1]) / 24) ** 2) ** 2)
    a = (.45 + .5 * nose)[:, None]
    P0 = P0 * (1 - a / 2) + P0[full] * [-1, 1, 1] * a / 2
    P = P0.copy()
    T = np.concatenate([ict.tris(D["fv"], k) for k in F.SHELL])
    TS = np.concatenate([ict.tris(D["fv"], k) for k in F.SHELL[:4]])
    skin = np.concatenate([ict.tris(D["fv"], k) for k in F.SHELL[:2]])
    img = {v: F.picture(v) for v in cams}
    lm = {v: G.landmarks(img[v]) for v in cams}
    edge = {v: F.edge_points(v, img[v]) for v in F.EDGES}
    for v in ("front", "rtq"):                                     # the ears are settled last
        edge[v] = edge[v][edge[v][:, 1] > 672]
    trees = {v: cKDTree(edge[v]) for v in edge}
    mean = D["mean"]
    mir = cKDTree(mean[:NV]).query(mean[:NV] * [-1, 1, 1])[1]
    P = P0.copy()
    # Laplacian on edges of everything that deforms
    q = D["fv"][D["fv"][:, 0] < NV]
    e = np.concatenate([q[:, [0, 1]], q[:, [1, 2]]] + [np.stack([q[:, 2], np.where(q[:, 3] >= 0, q[:, 3], q[:, 0])], 1)] +
                       [np.stack([q[:, 3], q[:, 0]], 1)[q[:, 3] >= 0]])
    e = np.unique(np.sort(e, 1), axis=0)
    W = sp.coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (NV, NV)); W = (W + W.T).tocsr()
    W.data[:] = 1
    L = sp.eye(NV) - sp.diags(1 / np.maximum(np.asarray(W.sum(1)).ravel(), 1)) @ W
    # stiff where the pictures say nothing about bare skin (under hair): the scan model's own skull stands
    ids, ct, cb = Z["corr_ids"], Z["corr_t"], Z["corr_b"]
    feat = np.isin(ids, [i for i in range(468) if i not in F.TOP and i not in F.OVAL])
    hair = {v: None for v in cams}
    rep = []
    for it in range(4):
        N = G.normals(P, T)
        rows, cols, val, rhs = [], [], [], []
        nr = 0

        def add(vids, wts, J3, r, w):
            """Residual rows: sum_k wts_k * J3 . d[vids_k] = r, weight w. vids (n, k), wts (n, k), J3 (n, 3), r (n,)."""
            nonlocal nr
            n, k = vids.shape
            R = nr + np.arange(n)
            for a in range(k):
                for c in range(3):
                    rows.append(R); cols.append(vids[:, a] * 3 + c); val.append(wts[:, a] * J3[:, c] * w)
            rhs.append(r * w)
            nr += n

        def jac(cam, p):
            c = cam.cam(p)
            z = c[:, 2:]
            jx = cam.f * (cam.R[0][None] / z - c[:, :1] * cam.R[2][None] / z ** 2)
            jy = cam.f * (cam.R[1][None] / z - c[:, 1:2] * cam.R[2][None] / z ** 2)
            return jx, jy

        st = {}
        for a, b in (("front", "tq"), ("tq", "front"), ("tq", "prof"), ("front", "rtq"), ("rtq", "front"), ("rtq", "rprof")):
            im, m = resynth(P, T, N, img[a], cams[a], cams[b])
            # skin only: no hair (dark, busy), no backdrop
            fl, ok = flow(im, img[b], m)
            v, f, xy = visible(P[:NV], TS, cams[b], N[:NV], 0.25)
            x, y = np.clip(xy[:, 0].astype(int), 0, 1253), np.clip(xy[:, 1].astype(int), 0, 1253)
            g = v & ok[y, x] & (np.arange(NV) < 11248)
            g &= P[:NV, 1] < P0[:9409, 1].max() - 58          # below the hairline
            for q_ in SIDES.values():                               # the ears are settled last, by their own marks
                g &= ~((ear_zone(P, cams[q_["view"]], q_["mid"], q_["s"])[2] < 1.0) & (q_["s"] * P[:NV, 0] > 40))
            i = np.flatnonzero(g)
            d = fl[y[i], x[i]]
            st[a + ">" + b] = (len(i), round(float(np.median(np.linalg.norm(d, axis=1))), 2))
            jx, jy = jac(cams[b], P[i])
            w = (0.09 if b != "front" else 0.05) / (1 + np.linalg.norm(d, axis=1) / 10)
            one = np.ones((len(i), 1))
            for JJ, dd in ((jx, d[:, 0]), (jy, d[:, 1])):
                add(i[:, None], one, JJ, dd, w)
        for v, w in (("front", 0.35), ("tq", 0.18), ("rtq", 0.25)):                 # features by landmark
            p = np.einsum("nk,nkj->nj", cb, P[ct])
            n = np.einsum("nk,nkj->nj", cb, N[ct])
            d = cams[v].eye - p
            ok = feat & ((n * d).sum(1) / np.linalg.norm(d, axis=1) > 0.3)
            xy, _ = cams[v].project(p[ok])
            r = lm[v][ids[ok]] - xy
            st["lm " + v] = round(float(np.median(np.linalg.norm(r, axis=1))), 2)
            r = np.clip(r, -12, 12)
            jx, jy = jac(cams[v], p[ok])
            for JJ, dd in ((jx, r[:, 0]), (jy, r[:, 1])):
                add(ct[ok], cb[ok], JJ, dd, np.full(ok.sum(), w))
        for v, w in (("front", 0.6), ("tq", 0.25), ("rtq", 0.35)):                   # lids: the edge of the visible eyeball on the pictured lid line
            k = 3.0
            c = cams[v].scaled(k)
            for E, rng in ((EYE_R, ict.EYE_R), (EYE_L, ict.EYE_L)):
                pts = lm[v][E[0] + E[1][1:-1]]
                x0, y0 = pts.min(0) - 25; x1, y1 = pts.max(0) + 25
                cc = G.Cam(c.r, c.t, c.f, c.cx - x0 * k, c.cy - y0 * k, int((x1 - x0) * k), int((y1 - y0) * k))
                tid, bc, _ = G.render(P, T, cc)
                ball = (tid >= 0) & (T[np.maximum(tid, 0), 0] >= ict.EYE_L[0])
                ring = (cv2.dilate(ball.astype(np.uint8), np.ones((3, 3))) > 0) & ~ball & (tid >= 0)
                yy, xx = np.nonzero(ring)
                if len(yy) < 20:
                    continue
                tt, bb = T[tid[yy, xx]], bc[yy, xx].astype(float)
                poly = np.concatenate([lm[v][E[0]], lm[v][E[1]][1:]])
                s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(poly, axis=0), axis=1))])
                u = np.linspace(0, s[-1], 240)
                cur = np.stack([np.interp(u, s, poly[:, c_]) for c_ in (0, 1)], 1)
                cur = np.stack([np.convolve(np.r_[cur[-6:, c_], cur[:, c_], cur[:6, c_]], np.ones(7) / 7, "same")[6:-6] for c_ in (0, 1)], 1)
                xy = np.stack([(xx + .5) / k + x0, (yy + .5) / k + y0], 1)
                dist, j = cKDTree(cur).query(xy)
                tn = np.roll(cur, -2, 0)[j] - np.roll(cur, 2, 0)[j]
                nn = np.stack([tn[:, 1], -tn[:, 0]], 1) / np.maximum(np.linalg.norm(tn, axis=1, keepdims=True), 1e-9)
                r = ((cur[j] - xy) * nn).sum(1)
                st[f"lid {v} {'R' if E is EYE_R else 'L'}"] = round(float(np.abs(r).mean()), 2)
                p = np.einsum("nk,nkj->nj", bb, P[tt])
                jx, jy = jac(cams[v], p)
                add(tt, bb, jx * nn[:, :1] + jy * nn[:, 1:], np.clip(r, -8, 8), np.full(len(r), w / np.sqrt(len(r) / 60)))
        for v in edge:                                              # outlines
            c = cams[v]
            tid, bc, _ = G.render(P, skin, c)
            cs = max(cv2.findContours((tid >= 0).astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)[0], key=len)[:, 0]
            xy = cs + 0.5
            dist, j = trees[v].query(xy)
            ok = dist < 22
            cs, j, xy = cs[ok], j[ok], xy[ok]
            tan = edge[v][np.clip(j + 2, 0, len(edge[v]) - 1)] - edge[v][np.clip(j - 2, 0, len(edge[v]) - 1)]
            ll = np.linalg.norm(tan, axis=1)
            g = (ll > 1e-6) & (ll < 40)
            nn = np.stack([tan[:, 1], -tan[:, 0]], 1)[g] / ll[g, None]
            r = ((edge[v][j[g]] - xy[g]) * nn).sum(1)
            st["edge " + v] = round(float(np.sqrt((r ** 2).mean())), 2)
            tt, bb = skin[tid[cs[g, 1], cs[g, 0]]], bc[cs[g, 1], cs[g, 0]].astype(float)
            jx, jy = jac(c, np.einsum("nk,nkj->nj", bb, P[tt]))
            J3 = jx * nn[:, :1] + jy * nn[:, 1:]
            add(tt, bb, J3, r, np.full(len(r), 0.16))
        A = sp.coo_matrix((np.concatenate(val), (np.concatenate(rows), np.concatenate(cols))), (nr, NV * 3)).tocsr()
        b = np.concatenate(rhs)
        lam = [14.0, 10.0, 9.0, 8.0][it]
        off = P[:NV] - P0[:NV]
        L3 = sp.kron(L, sp.eye(3)).tocsr()
        small = 0.02
        H = A.T @ A + lam ** 2 * (L3.T @ L3) + small ** 2 * sp.eye(NV * 3)
        gvec = A.T @ b - lam ** 2 * (L3.T @ (L3 @ off.ravel())) - small ** 2 * off.ravel()
        d = spl.spsolve(H.tocsc(), gvec).reshape(-1, 3)
        P[:NV] += np.clip(d, -6, 6)
        st["balls moved mm"] = seat_balls(P, P0)
        st["lids pushed out mm"] = round(lids_clear(P, P0, D), 2)
        print(it, st, "max move", round(float(np.linalg.norm(P - P0, axis=1).max()), 1), round(time.time() - t0, 1), "s", flush=True)
    P, inner = lining(D, P, P0)
    full = F.edge_points("front", img["front"])
    for q_ in "LR":
        P = ear_warp(P, q_, cams[SIDES[q_]["view"]], mir, cams["front"], full)
    # the side pictures wear the ears 5 mm higher than the front and three-quarter ones: meet the views that face the
    # camera, and keep the place each ear has in its own picture (P_side) for the projection
    P_side = P.copy()
    for q_, seen in (("L", {"front": (492, 668)}), ("R", {"front": (483, 662), "rtq": (492, 660)})):
        s_, mid, cam = SIDES[q_]["s"], SIDES[q_]["mid"], cams[SIDES[q_]["view"]]
        xy, z, rr, sd = ear_zone(P_side, cam, mid, s_)
        root = np.percentile(s_ * P[:NV][(rr < .8) & (sd > .5), 0], 12)
        tt, bb = ear_marks(mir, q_)
        ends = np.einsum("nk,nkj->nj", bb, P[tt])[[2, 9]]             # the ear's top and the lobe's foot
        mm = []
        for v, tb in seen.items():
            q, zq = cams[v].project(ends)
            off = float(np.mean(np.array(tb) - q[:, 1]))              # px down
            mm.append(off * zq.mean() / cams[v].f)
        w = np.clip((1.5 - rr) / .75, 0, 1) * (sd > 0) * np.clip((s_ * P[:NV, 0] - root + 12) / 20, 0, 1)
        w = w * w * (3 - 2 * w)
        P[:NV, 1] -= w * .8 * np.mean(mm)
        print("ear", q_, "lower than its profile picture by mm", np.round(mm, 1), "taken .8 of the mean")
    np.savez(os.path.join(ict.WORK, "shape.npz"), P=P, P0=P0, mir=mir, P_side=P_side, inner=inner)
    N = G.normals(P, T)
    rows = []
    for v in cams:
        c = cams[v]
        clay = G.shade(P, T, c, F.skincol(len(P)))
        im, m = resynth(P, T, N, img["front"], cams["front"], c)
        im2, m2 = resynth(P, T, N, img["tq"], cams["tq"], c)
        im3, m3 = resynth(P, T, N, img["rtq"], cams["rtq"], c)
        im = np.where(m[..., None], im, np.where(m2[..., None], im2, np.where(m3[..., None], im3, 60))).astype(np.uint8)
        rows.append(np.concatenate([cv2.resize(x, (620, 620), interpolation=cv2.INTER_AREA) for x in (img[v], clay, im)]))
    cv2.imwrite(os.path.join(F.OUT, "refine.png"), cv2.cvtColor(np.concatenate(rows, 1), cv2.COLOR_RGB2BGR))


if __name__ == "__main__":
    main()
    sys.stdout.flush(); os._exit(0)
