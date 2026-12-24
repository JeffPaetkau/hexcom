"""Fit the scanned-face model to the man: one identity, six pictures (R010's front, both three-quarters, both
profiles; the reference itself), by MediaPipe landmarks and outlines. R010 is the reference's own face carried round by
the image model (gen/R010); R001, used until 2026-12-23, was a different, squarer man (Jeff saw it).

  "$SGT_PYIMG" -I scripts/parts/scanhead/fit.py            -> cache/scanhead/fit.npz, fit.json, renders/scanhead/fit.png
"""
import json, os, sys, time
import numpy as np, cv2
from scipy.optimize import least_squares
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ict, geom as G

P_ = ict.PROJECT
OUT = os.path.join(P_, "renders", "scanhead")
F_HERO = 46.0 / 36.0 * 1672
VIEWS = {"front": ("gen/R010/b_front.png", 0.0), "tq": ("gen/R010/e_other_threequarter.png", -38.0),
         "prof": ("gen/R010/c_left_profile.png", -88.0), "rtq": ("gen/R010/a_threequarter.png", 18.0),
         "rprof": ("gen/R010/d_right_profile.png", 88.0), "hero": ("ref/crop_head_face.png", 25.0)}
PLAIN = [v for v in VIEWS if v != "hero"]
# the outline pieces that are skin against the backdrop: (side, y0, y1) in the picture's pixels
EDGES = {"front": [("L", 495, 650), ("R", 495, 655), ("L", 690, 880), ("R", 690, 880)],
         "tq": [("L", 325, 820), ("L", 840, 930), ("R", 725, 870)],
         "prof": [("L", 300, 1050), ("R", 750, 880)],
         "rtq": [("L", 500, 650), ("R", 510, 650), ("L", 690, 920), ("R", 690, 880)],
         "rprof": [("R", 280, 1060), ("L", 790, 910)]}
FACELINE = {"prof": (300, 1050, 0, 530), "rprof": (280, 1060, 700, 1254)}      # the profile's own contour: y0, y1, x0, x1
SHELL = [ict.FACE, ict.NECK, ict.SOCKET_L, ict.SOCKET_R, ict.EYE_L, ict.EYE_R]
EXPR = ["browDown_L", "browDown_R", "browInnerUp_L", "browInnerUp_R", "browOuterUp_L", "browOuterUp_R",
        "eyeSquint_L", "eyeSquint_R", "eyeBlink_L", "eyeBlink_R", "eyeWide_L", "eyeWide_R", "noseSneer_L", "noseSneer_R",
        "mouthPress_L", "mouthPress_R", "mouthFrown_L", "mouthFrown_R", "mouthShrugLower", "mouthShrugUpper",
        "mouthRollLower", "mouthRollUpper", "jawOpen", "jawForward"]
TOP = {10, 338, 297, 332, 284, 251, 109, 67, 103, 54, 21, 151, 108, 69, 104, 68, 71, 337, 299, 333, 298, 301}
OVAL = {389, 356, 454, 323, 361, 288, 397, 365, 379, 378, 400, 377, 152, 148, 176, 149, 150, 136, 172, 58, 132, 93, 234, 127, 162}


def picture(v):
    return cv2.cvtColor(cv2.imread(os.path.join(P_, VIEWS[v][0])), cv2.COLOR_BGR2RGB)


def cam0(v):
    yaw = np.radians(VIEWS[v][1])
    if v == "hero":                # a 5 x crop of the 1672 x 941 frame from (715, 30)
        return G.Cam([-0.15, yaw, 0], [-150, -290, 4500], F_HERO * 5, (836 - 715) * 5, (470.5 - 30) * 5, 850, 850)
    return G.Cam([0, yaw, 0], [0, -20, 1500], 1254 * 100 / 36.0, 627, 627, 1254, 1254)


def mask_of(img):
    """The man against the plain backdrop."""
    lab = cv2.cvtColor(img, cv2.COLOR_RGB2LAB).astype(np.float32)
    bg = np.median(np.concatenate([lab[:200, :150].reshape(-1, 3), lab[:200, -150:].reshape(-1, 3)]), 0)
    m = (np.abs(lab - bg) * [1, 2.2, 2.2]).sum(2) > 26
    m = cv2.morphologyEx(m.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((9, 9)))
    n, l, st, _ = cv2.connectedComponentsWithStats(m)
    m = (l == 1 + st[1:, 4].argmax()).astype(np.uint8)
    inv = cv2.connectedComponentsWithStats(1 - m)
    return np.where((inv[1] > 0) & (inv[2][inv[1], 4] < 20000), 1, m).astype(np.uint8)


def edge_points(v, img):
    m = mask_of(img)
    pts = []
    for side, y0, y1 in EDGES[v]:
        for y in range(y0, y1, 3):
            xs = np.flatnonzero(m[y])
            if len(xs):
                pts.append((xs[0] if side == "L" else xs[-1] + 1, y + 0.5))
    # the underside of the chin and jaw, where the outline runs flat: the contour itself in the same boxes
    p = np.array(pts, float)
    cs = max(cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)[0], key=len)[:, 0].astype(float) + 0.5
    if v in FACELINE:
        y0, y1, x0, x1 = FACELINE[v]
        cs = cs[(cs[:, 1] > y0) & (cs[:, 1] < y1) & (cs[:, 0] > x0) & (cs[:, 0] < x1)][::3]
        p = np.concatenate([p[(p[:, 0] < x0) | (p[:, 0] > x1)], cs])
    return p


def skincol(n):
    col = np.tile([.75, .55, .47], (n, 1))
    for a, b in (ict.EYE_L, ict.EYE_R):
        col[a:a + 770] = .9
        col[a + 770:b] = [.25, .2, .15]
    return col


def correspond(P, T):
    """MediaPipe on renders of the model itself: (triangle, barycentric) per landmark, from the view that sees it best."""
    best = {}
    N = G.normals(P, T)
    for yaw in (0, -35, 35):
        c = G.Cam([0, np.radians(yaw), 0], [0, 10, 1500], 5200, 500, 500, 1000, 1000)
        lm = G.landmarks(G.shade(P, T, c, skincol(len(P))))
        if lm is None:
            continue
        tid, bc, _ = G.render(P, T, c)
        for i in range(468):
            x, y = int(lm[i, 0]), int(lm[i, 1])
            if not (0 <= x < 1000 and 0 <= y < 1000) or tid[y, x] < 0:
                continue
            t = T[tid[y, x]]
            if t[0] >= ict.SOCKET_L[0]:
                continue
            n = bc[y, x] @ N[t]
            p = bc[y, x] @ P[t]
            q = c.eye - p
            f = float(n @ q / np.linalg.norm(q)) + (0.25 if yaw == 0 else 0)
            if f > best.get(i, (0.3,))[0]:
                best[i] = (f, t, bc[y, x].copy())
    ids = np.array(sorted(best))
    return ids, np.array([best[i][1] for i in ids]), np.array([best[i][2] for i in ids])


def main():
    t0 = time.time()
    os.makedirs(OUT, exist_ok=True)
    D = ict.load()
    M, I = D["mean"].astype(float) * 10, D["ident"].astype(float) * 10
    names = list(D["expr_names"])
    E = D["expr"].astype(float)[[names.index(n) for n in EXPR]] * 10
    T = np.concatenate([ict.tris(D["fv"], k) for k in SHELL])
    TS = np.concatenate([ict.tris(D["fv"], k) for k in SHELL[:2]])
    B = np.concatenate([I, E])                                     # (124, V, 3)
    nI, nE = len(I), len(E)
    img = {v: picture(v) for v in VIEWS}
    lm = {v: G.landmarks(img[v]) for v in VIEWS}
    edge = {v: edge_points(v, img[v]) for v in EDGES}
    trees = {v: cKDTree(edge[v]) for v in edge}
    vs = list(VIEWS)
    cams = {v: cam0(v) for v in vs}
    w, e1, e2 = np.zeros(nI), np.zeros(nE), np.zeros(nE)           # identity, the pictures' expression, the drawing's

    def shape(w, e):
        return M + np.tensordot(np.concatenate([w, e]), B, 1)

    def pack(w, e1, e2, cams):
        return np.concatenate([w, e1, e2] + [np.concatenate([cams[v].r, cams[v].t / 100, [np.log(cams[v].f / f0[v])]]) for v in vs])

    f0 = {v: cams[v].f for v in vs}

    def unpack(x):
        w, e1, e2 = x[:nI], x[nI:nI + nE], x[nI + nE:nI + 2 * nE]
        cs = {}
        for k, v in enumerate(vs):
            q = x[nI + 2 * nE + 7 * k:][:7]
            c = cams[v]
            cs[v] = G.Cam(q[:3], q[3:6] * 100, f0[v] * np.exp(q[6]), c.cx, c.cy, c.w, c.h)
        return w, e1, e2, cs

    sig = {"front": 5.0, "tq": 6.0, "prof": 14.0, "rtq": 5.0, "rprof": 14.0, "hero": 5.0}
    corr = None
    for it in range(7):
        P1, P2 = shape(w, e1), shape(w, e2)
        if it in (0, 2, 4):
            corr = correspond(P1, T)
        ids, ct, cb = corr
        N1 = {"r": G.normals(P1, TS), "h": G.normals(P2, TS)}
        use, con = {}, {}
        for v in vs:
            P = P2 if v == "hero" else P1
            N = N1["h" if v == "hero" else "r"]
            q = np.einsum("nk,nkj->nj", cb, P[ct])
            n = np.einsum("nk,nkj->nj", cb, N[ct])
            d = cams[v].eye - q
            f = np.einsum("nj,nj->n", n, d) / np.linalg.norm(d, axis=1)
            ok = f > (0.05 if it else -9 if v in ("front", "hero") else 0.0)
            wt = np.array([0.15 if i in TOP else 0.5 if i in OVAL else 1.0 for i in ids])
            use[v] = (np.flatnonzero(ok), wt[ok])
            if v in edge and it >= 1:                              # the model's outline points against the picture's
                k = 0.5
                c = cams[v].scaled(k)
                tid, bc, _ = G.render(P, TS, c)
                m = (tid >= 0).astype(np.uint8)
                cs = max(cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)[0], key=len)[:, 0]
                xy = (cs + 0.5) / k
                dist, j = trees[v].query(xy)
                ok = dist < (45 if it < 3 else 25)
                cs, j = cs[ok], j[ok]
                tan = edge[v][np.clip(j + 1, 0, len(edge[v]) - 1)] - edge[v][np.clip(j - 1, 0, len(edge[v]) - 1)]
                L = np.linalg.norm(tan, axis=1)
                g = (L > 1e-6) & (L < 40)
                nn = np.stack([tan[:, 1], -tan[:, 0]], 1)[g] / L[g, None]
                con[v] = (TS[tid[cs[g, 1], cs[g, 0]]], bc[cs[g, 1], cs[g, 0]], edge[v][j[g]], nn)
        # bases at the points in use
        pre = {}
        for v in vs:
            o = np.flatnonzero(np.ones(1))
            i, wt = use[v]
            Mi = np.einsum("nk,nkj->nj", cb[i], M[ct[i]])
            Bi = np.einsum("nk,mnkj->mnj", cb[i], B[:, ct[i]])
            r = [Mi, Bi, lm[v][ids[i]], wt, None]
            if v in con:
                tt, bb, q, nn = con[v]
                r[4] = (np.einsum("nk,nkj->nj", bb, M[tt]), np.einsum("nk,mnkj->mnj", bb, B[:, tt]), q, nn)
            pre[v] = r
        lamI, lamE = 1.6, 3.0

        def res(x):
            w, e1, e2, cs = unpack(x)
            out = [lamI * w, lamE * e1, lamE * e2, 30 * np.minimum(e1, 0), 30 * np.minimum(e2, 0),
                   30 * np.maximum(e1 - 1, 0), 30 * np.maximum(e2 - 1, 0)]
            for v in vs:
                Mi, Bi, tgt, wt, cn = pre[v]
                co = np.concatenate([w, e2 if v == "hero" else e1])
                p, _ = cs[v].project(Mi + np.tensordot(co, Bi, 1))
                r = (p - tgt) / sig[v] * wt[:, None]
                r = r / np.sqrt(1 + (r ** 2).sum(1, keepdims=True) / 9)
                out.append(r.ravel())
                if cn is not None:
                    p, _ = cs[v].project(cn[0] + np.tensordot(co, cn[1], 1))
                    d = ((p - cn[2]) * cn[3]).sum(1) / (4.0 if it < 4 else 2.5)
                    out.append(d / np.sqrt(1 + d ** 2 / 9))
                q = cs[v]
                out.append([np.log(q.f / f0[v]) / (1e-3 if v == "hero" else 0.15)])
            return np.concatenate(out)

        def jac(x):
            """res()'s slopes: exact in the shape, by small steps in each camera's own seven numbers."""
            w, e1, e2, cs = unpack(x)
            nx = len(x)
            rows = [np.zeros((nI, nx)), np.zeros((nE, nx)), np.zeros((nE, nx))] + [np.zeros((nE, nx)) for _ in range(4)]
            i1, i2 = nI + np.arange(nE), nI + nE + np.arange(nE)
            rows[0][np.arange(nI), np.arange(nI)] = lamI
            rows[1][np.arange(nE), i1] = lamE; rows[2][np.arange(nE), i2] = lamE
            rows[3][np.arange(nE), i1] = 30 * (e1 < 0); rows[4][np.arange(nE), i2] = 30 * (e2 < 0)
            rows[5][np.arange(nE), i1] = 30 * (e1 > 1); rows[6][np.arange(nE), i2] = 30 * (e2 > 1)
            for k, v in enumerate(vs):
                Mi, Bi, tgt, wt, cn = pre[v]
                ie = i2 if v == "hero" else i1
                co = np.concatenate([w, x[ie]])
                cols = np.r_[np.arange(nI), ie]
                ic = nI + 2 * nE + 7 * k + np.arange(7)

                def slopes(M_, B_):
                    X = M_ + np.tensordot(co, B_, 1)
                    q = cs[v].cam(X); z = q[:, 2]
                    dq = B_ @ cs[v].R.T                                     # (modes, n, 3)
                    f = cs[v].f
                    J = np.stack([f * (dq[..., 0] / z - q[:, 0] * dq[..., 2] / z ** 2), f * (dq[..., 1] / z - q[:, 1] * dq[..., 2] / z ** 2)], -1)
                    p0 = cs[v].project(X)[0]
                    C = []
                    for j in range(7):
                        x2 = x.copy(); h = 1e-6; x2[ic[j]] += h
                        C.append((unpack(x2)[3][v].project(X)[0] - p0) / h)
                    return p0, np.concatenate([J, np.stack(C)])              # (modes + 7, n, 2)

                p, J = slopes(Mi, Bi)
                r = (p - tgt) / sig[v] * wt[:, None]
                J = J / sig[v] * wt[None, :, None]
                u = 1 + (r ** 2).sum(1) / 9
                J = J / np.sqrt(u)[None, :, None] - r[None] * ((J * r[None]).sum(2) / 9 / u ** 1.5)[..., None]
                R_ = np.zeros((2 * len(p), nx)); R_[:, np.r_[cols, ic]] = J.reshape(len(J), -1).T
                rows.append(R_)
                if cn is not None:
                    p, J = slopes(cn[0], cn[1])
                    sc = 4.0 if it < 4 else 2.5
                    d = ((p - cn[2]) * cn[3]).sum(1) / sc
                    Jd = (J * cn[3][None]).sum(2) / sc / (1 + d ** 2 / 9) ** 1.5
                    R_ = np.zeros((len(p), nx)); R_[:, np.r_[cols, ic]] = Jd.T
                    rows.append(R_)
                R_ = np.zeros((1, nx)); R_[0, ic[6]] = 1 / (1e-3 if v == "hero" else 0.15)
                rows.append(R_)
            return np.concatenate(rows)

        x0 = pack(w, e1, e2, cams)
        if it == 1 and "--check" in sys.argv:
            from scipy.optimize._numdiff import approx_derivative
            x1 = x0 + 1e-3
            A_, B_ = jac(x1), approx_derivative(res, x1)
            print("slopes agree to", float(np.abs(A_ - B_).max() / np.abs(B_).max()), flush=True)
        s = least_squares(res, x0, jac=jac, method="trf", x_scale="jac", max_nfev=25 if it else 60)
        w, e1, e2, cams = unpack(s.x)
        st = {}
        for v in vs:
            Mi, Bi, tgt, wt, cn = pre[v]
            co = np.concatenate([w, e2 if v == "hero" else e1])
            p, _ = cams[v].project(Mi + np.tensordot(co, Bi, 1))
            st[v] = [round(float(np.median(np.linalg.norm(p - tgt, axis=1))), 2)]
            if cn is not None:
                p, _ = cams[v].project(cn[0] + np.tensordot(co, cn[1], 1))
                st[v].append(round(float(np.sqrt(np.median(((p - cn[2]) * cn[3]).sum(1) ** 2))), 2))
        print(it, round(s.cost, 1), "|w|", round(float(np.linalg.norm(w)), 2), st, round(time.time() - t0, 1), "s", flush=True)
    P1, P2 = shape(w, e1), shape(w, e2)
    np.savez(os.path.join(ict.WORK, "fit.npz"), P=P1, Phero=P2, w=w, e1=e1, e2=e2, corr_ids=corr[0], corr_t=corr[1], corr_b=corr[2])
    json.dump({"cams": {v: cams[v].dump() for v in vs}, "stats_px_landmark_outline": st,
               "expr_pictures": dict(zip(EXPR, e1.round(3))), "expr_drawing": dict(zip(EXPR, e2.round(3)))},
              open(os.path.join(ict.WORK, "fit.json"), "w"), indent=1, default=float)
    rows = [[], [], []]
    for v in vs:
        P = P2 if v == "hero" else P1
        r = G.shade(P, T, cams[v], skincol(len(P)))
        rows[0].append(img[v]); rows[1].append(r)
        o = cv2.addWeighted(img[v], 0.5, r, 0.5, 0)
        rows[2].append(o)
    S = np.concatenate([np.concatenate([cv2.resize(a, (600, 600), interpolation=cv2.INTER_AREA) for a in r], 1) for r in rows])
    cv2.imwrite(os.path.join(OUT, "fit.png"), cv2.cvtColor(S, cv2.COLOR_RGB2BGR))
    print({k: round(float(x), 2) for k, x in zip(EXPR, e1) if abs(x) > .05}, {k: round(float(x), 2) for k, x in zip(EXPR, e2) if abs(x) > .05})


if __name__ == "__main__":
    main()
    sys.stdout.flush(); os._exit(0)
