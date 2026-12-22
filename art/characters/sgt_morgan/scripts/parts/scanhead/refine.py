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


def lining(D, P, gap=1.3):
    """The nostrils' inner walls stay at least gap mm under the outer skin (the fit let one through)."""
    M = D["mean"].astype(float) * 10
    TF = ict.tris(D["fv"], ict.FACE)
    tip = M[ict.LM68[30]]
    near = np.flatnonzero((np.abs(M[:9409, 0]) < 26) & (np.abs(M[:9409, 1] - tip[1] + 4) < 24) & (M[:9409, 2] > tip[2] - 36))
    # outer skin: what some direction in front, beside or above sees; the lining is seen from none of them
    seen = np.zeros(len(M), bool)
    Nm = G.normals(M, TF)
    for yaw in (-85, -50, -20, 0, 20, 50, 85):
        for pit in (-35, 0):
            c = G.Cam([np.radians(-pit), np.radians(yaw), 0], [0, 0, 1500], 4200, 600, 600, 1200, 1200)
            v, _, _ = visible(M[:9409], TF, c, Nm[:9409], .05)
            seen[:9409] |= v
    inner = near[~seen[near]]
    outer = near[seen[near]]
    P = P.copy()
    moved = 0
    for _ in range(4):
        N = G.normals(P, TF)
        d, j = cKDTree(P[outer]).query(P[inner], k=4)
        o, no = P[outer[j]], N[outer[j]]
        s = ((P[inner][:, None] - o) * no).sum(2).max(1)
        push = np.where(d[:, 0] < 7, np.clip(s + gap, 0, 3), 0)
        P[inner] -= no.mean(1) / np.linalg.norm(no.mean(1), axis=1, keepdims=True) * push[:, None]
        moved = max(moved, float(push.max()))
    print("nostril lining", len(inner), "vertices, pushed in at most", round(moved, 2), "mm")
    return P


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
    trees = {v: cKDTree(edge[v]) for v in edge}
    mean = D["mean"]
    mir = cKDTree(mean[:NV]).query(mean[:NV] * [-1, 1, 1])[1]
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
        for a, b in (("front", "tq"), ("tq", "front"), ("tq", "prof")):
            im, m = resynth(P, T, N, img[a], cams[a], cams[b])
            # skin only: no hair (dark, busy), no backdrop
            fl, ok = flow(im, img[b], m)
            v, f, xy = visible(P[:NV], TS, cams[b], N[:NV], 0.25)
            x, y = np.clip(xy[:, 0].astype(int), 0, 1253), np.clip(xy[:, 1].astype(int), 0, 1253)
            g = v & ok[y, x] & (np.arange(NV) < 11248)
            g &= P[:NV, 1] < P0[:9409, 1].max() - 58          # below the hairline
            i = np.flatnonzero(g)
            d = fl[y[i], x[i]]
            st[a + ">" + b] = (len(i), round(float(np.median(np.linalg.norm(d, axis=1))), 2))
            jx, jy = jac(cams[b], P[i])
            w = (0.09 if b != "front" else 0.05) / (1 + np.linalg.norm(d, axis=1) / 10)
            one = np.ones((len(i), 1))
            for JJ, dd in ((jx, d[:, 0]), (jy, d[:, 1])):
                add(i[:, None], one, JJ, dd, w)
                mi = mir[i]                                          # the same on his right side, which no picture shows
                only = P[i, 0] > 28
                add(mi[only][:, None], one[only], JJ[only] * [-1, 1, 1], dd[only], w[only] * (0.45 if b == "tq" else 1.0))
        for v, w in (("front", 0.35), ("tq", 0.18)):                 # features by landmark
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
        for v, w in (("front", 0.6), ("tq", 0.25)):                   # lids: the edge of the visible eyeball on the pictured lid line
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
            if v != "front":
                add(mir[tt], bb, J3 * [-1, 1, 1], r, np.full(len(r), 0.08))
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
        for a, b_, sk in ((ict.EYE_L, "L", ict.SOCKET_L), (ict.EYE_R, "R", ict.SOCKET_R)):   # eyeballs move with their sockets' mean
            P[a[0]:a[1]] = P0[a[0]:a[1]] + (P[sk[0]:sk[1]] - P0[sk[0]:sk[1]]).mean(0) * [1, 1, 0.5]
        print(it, st, "max move", round(float(np.linalg.norm(P - P0, axis=1).max()), 1), round(time.time() - t0, 1), "s", flush=True)
    P = lining(D, P)
    np.savez(os.path.join(ict.WORK, "shape.npz"), P=P, P0=P0, mir=mir)
    N = G.normals(P, T)
    rows = []
    for v in cams:
        c = cams[v]
        clay = G.shade(P, T, c, F.skincol(len(P)))
        im, m = resynth(P, T, N, img["front"], cams["front"], c)
        im2, m2 = resynth(P, T, N, img["tq"], cams["tq"], c)
        im = np.where(m[..., None], im, np.where(m2[..., None], im2, 60)).astype(np.uint8)
        rows.append(np.concatenate([cv2.resize(x, (620, 620), interpolation=cv2.INTER_AREA) for x in (img[v], clay, im)]))
    cv2.imwrite(os.path.join(F.OUT, "refine.png"), cv2.cvtColor(np.concatenate(rows, 1), cv2.COLOR_RGB2BGR))


if __name__ == "__main__":
    main()
    sys.stdout.flush(); os._exit(0)
