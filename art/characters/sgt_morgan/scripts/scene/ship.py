"""The dropship: a lofted body on the traced rings of hullform.py, then plates, struts, hatch and lamps laid onto that surface.

build(B) is called by build_hangar.py with itself, for its helpers. Everything on the hull is placed by reference pixels cast onto the
loft (`hit`), or by loft coordinates (`skin`: u along the ship, v round the section from crown to keel), so it follows the curve.
"""
import math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import hullform as HF
from kit import MB, frame
NU, NV = 150, 72
lerp = lambda a, c, t: a + (c - a) * t


def loft():
    """Dense near-side surface S (NU, NV, 3), normals, and the parameters of the control rings and levels."""
    C = HF.control(); L, tv = HF.spline(np.swapaxes(C, 0, 1), NV); S, tu = HF.spline(np.swapaxes(L, 0, 1), NU)
    n = np.cross(np.gradient(S, axis=0), np.gradient(S, axis=1)); n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-12
    if np.dot(n[NU // 2, NV // 2], HF.IN) > 0: n = -n
    return S, n, tu, tv


def mirror(p): p = np.asarray(p); d = (p[..., :2] - np.array(HF.FULL)) @ HF.IN[:2] - HF.HALF; return p - 2 * d[..., None] * HF.IN


def build(B, clay=False):
    EYE, CAM, on_y, fl, put, pbox = B.EYE, B.CAM, B.on_y, B.fl, B.put, B.pbox
    S, Nn, tu, tv = loft(); h = MB(80); rng = np.random.default_rng(5)
    ub, vb = (tu[HF.BAY[0]], tu[HF.BAY[1]]), (tv[4] - .03, tv[8] + .02)                    # the open bay: between two frames, shoulder to bilge
    ug, vg = np.linspace(0, 1, NU), np.linspace(0, 1, NV); inbay = lambda u, v: ub[0] < u < ub[1] and vb[0] < v < vb[1]
    # the skin: under-colour, dark below the waterline
    ix = lambda i, j: i * NV + j; F, M = [], []
    for i in range(NU - 1):
        for j in range(NV - 1):
            u, v = (ug[i] + ug[i + 1]) / 2, (vg[j] + vg[j + 1]) / 2
            if not inbay(u, v): F.append([ix(i, j), ix(i, j + 1), ix(i + 1, j + 1), ix(i + 1, j)]); M.append("nose" if v > tv[7] or u < tu[2] else "hulldark")
    V = S.reshape(-1, 3); h.add(V, F, M); full = [[ix(i, j), ix(i + 1, j), ix(i + 1, j + 1), ix(i, j + 1)] for i in range(NU - 1) for j in range(NV - 1)]; h.add(mirror(V), full, "hulldark")
    end = [ix(NU - 1, j) for j in range(NV)]; h.add(np.concatenate([V[end], mirror(V[end])]), [list(range(NV)) + list(range(2 * NV - 1, NV - 1, -1))], "nose")
    bv = BVHTree.FromPolygons([tuple(p) for p in V], [t for f in [[ix(i, j), ix(i, j + 1), ix(i + 1, j + 1), ix(i + 1, j)] for i in range(NU - 1) for j in range(NV - 1)] for t in ((f[0], f[1], f[2]), (f[0], f[2], f[3]))])

    def at(u, v):
        a, b = min(max(u, 0), 1) * (NU - 1), min(max(v, 0), 1) * (NV - 1); i, j = min(int(a), NU - 2), min(int(b), NV - 2); s, t = a - i, b - j
        f = lambda A: (A[i, j] * (1 - s) + A[i + 1, j] * s) * (1 - t) + (A[i, j + 1] * (1 - s) + A[i + 1, j + 1] * s) * t; n = f(Nn); return f(S), n / np.linalg.norm(n)

    def grid(P, N, m, t, gap, bev=.012, low=.03):
        """A curved plate over a grid of points P (a, b, 3) with normals N: t proud, chamfered rim in the worn paint."""
        a, b = P.shape[:2]; idx = lambda i, j: i * b + j; rim = [(i, 0) for i in range(a)] + [(a - 1, j) for j in range(1, b)] + [(i, b - 1) for i in range(a - 2, -1, -1)] + [(0, j) for j in range(b - 2, 0, -1)]; k = len(rim); c = P.mean((0, 1))
        top = P + N * t; R = np.array([P[q] for q in rim]); RN = np.array([N[q] for q in rim]); d = c - R; d /= np.linalg.norm(d, axis=1, keepdims=True) + 1e-9
        W = np.concatenate([top.reshape(-1, 3), R - d * bev + RN * (t - bev), R - d * bev - RN * low]); n0 = a * b; f = [[idx(i, j), idx(i, j + 1), idx(i + 1, j + 1), idx(i + 1, j)] for i in range(a - 1) for j in range(b - 1)]; q = len(f)
        r = [idx(*x) for x in rim]; f += [[r[i], r[(i + 1) % k], n0 + (i + 1) % k, n0 + i] for i in range(k)] + [[n0 + i, n0 + (i + 1) % k, n0 + k + (i + 1) % k, n0 + k + i] for i in range(k)]
        e = m.replace("nose", "hulldark") + ".edge"; e = e if m in B.kit.EDGED else m; h.add(W, f, [m] * q + [e] * k + [m] * k)

    def skin(u0, u1, v0, v1, t, m, gap=.012):
        """A plate over loft coordinates, following the curve."""
        (p, _), (q, _), (r, _) = at(u0, v0), at(u1, v0), at(u0, v1); gu, gv = gap * (u1 - u0) / max(np.linalg.norm(q - p), .05), gap * (v1 - v0) / max(np.linalg.norm(r - p), .05)
        a, b = max(3, int(np.linalg.norm(q - p) / .22) + 2), max(3, int(np.linalg.norm(r - p) / .16) + 2); G = [[at(u, v) for v in np.linspace(v0 + gv, v1 - gv, b)] for u in np.linspace(u0 + gu, u1 - gu, a)]
        grid(np.array([[x[0] for x in g] for g in G]), np.array([[x[1] for x in g] for g in G]), m, t, gap)

    def hit(x, y):
        o, d = CAM.ray([(x, y)]); q, n, *_ = bv.ray_cast(Vector(o[0]), Vector(d[0]))
        if q is None: q, n, *_ = bv.find_nearest(Vector(HF.meet(x, y, np.array([*HF.FULL, 0]) + HF.IN * 1.2, HF.IN)))
        n = np.array(n); q = np.array(q); return q + (n if np.dot(n, EYE - q) > 0 else -n) * .030, (n if np.dot(n, EYE - q) > 0 else -n)

    def armour(pts, t, m, e=None, off=.0, bev=.016):
        """A raised plate over an outline in reference pixels, every point of it cast onto the hull."""
        P = np.array(pts, float); k = len(P); c = P.mean(0); per = max(2, int(max(np.linalg.norm(P - np.roll(P, 1, 0), axis=1)) / 14)); O = np.concatenate([[lerp(P[i], P[(i + 1) % k], s / per) for s in range(per)] for i in range(k)]); K = len(O); rows = 4
        shr = min(.12, 1.4 * bev * 115 / max(8, np.linalg.norm(O - c, axis=1).min())); R = [[hit(*(c + (o - c) * f)) for o in O] for f in [1.0, 1.0 - shr] + [(1 - shr) * (1 - i / rows) for i in range(1, rows)]]; cc = hit(*c)
        W = [a[0] + a[1] * (off - .05) for a in R[0]] + [a[0] + a[1] * (off + t - bev) for a in R[0]]; W += [a[0] + a[1] * (off + t) for r_ in R[1:] for a in r_] + [cc[0] + cc[1] * (off + t)]
        ring = lambda a, b: [[a * K + i, a * K + (i + 1) % K, b * K + (i + 1) % K, b * K + i] for i in range(K)]; f = ring(0, 1) + ring(1, 2); n0 = len(f); f += [q for r_ in range(2, rows + 1) for q in ring(r_, r_ + 1)] + [[(rows + 1) * K + i, (rows + 1) * K + (i + 1) % K, (rows + 2) * K] for i in range(K)]
        w0 = np.array(W); nr = np.cross(w0[f[n0][1]] - w0[f[n0][0]], w0[f[n0][2]] - w0[f[n0][1]]); f = f if np.dot(nr, cc[1]) > 0 else [q[::-1] for q in f]
        e = e or (m.replace("nose", "hulldark") + ".edge" if m in B.kit.EDGED else m); h.add(w0, f, [m] * K + [e] * K + [m] * (len(f) - 2 * K))

    def stud(x, y, w, hh, d, m, off=.0, rot=0.0, e=None, bev=.008):
        q, n = hit(x, y)
        for _ in range(2): p = CAM.project([q + n * (off + d / 2)])[0]; dx, dy = x - p[0], y - p[1]; x1, y1 = (x1 + dx, y1 + dy) if _ else (x + dx, y + dy); q, n = hit(x1, y1)      # it stands proud: aim so that its own centre lands on the pixel
        ax_ = HF.AX; R = frame(ax_ - n * np.dot(ax_, n), np.cross(n, ax_)); R = R if np.dot(R[:, 1], n) < 0 else R @ np.diag([-1, -1, 1.0]); R = R @ np.array([[math.cos(rot), 0, -math.sin(rot)], [0, 1, 0], [math.sin(rot), 0, math.cos(rot)]])
        h.box(q + n * (off + d / 2), (w, d, hh), m, bev, R, e)

    def rib(pts, w, d, m, off=.0, seg=5):
        """A strut along a line of reference pixels, bent to the hull."""
        P = [np.array(p, float) for p in pts]; Q = [lerp(a, b, i / seg) for a, b in zip(P[:-1], P[1:]) for i in range(seg)] + [P[-1]]; H = [hit(*q) for q in Q]
        A, Nm = np.array([a[0] for a in H]), np.array([a[1] for a in H]); T = np.gradient(A, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); X = np.cross(Nm, T); X /= np.linalg.norm(X, axis=1, keepdims=True); c = min(.016, d * .35, w * .3)
        prof = ((-w / 2, -.05), (-w / 2, d - c), (-w / 2 + c, d), (w / 2 - c, d), (w / 2, d - c), (w / 2, -.05)); k = 6; W = np.array([[A[i] + X[i] * x + Nm[i] * (off + y) for x, y in prof] for i in range(len(A))]).reshape(-1, 3); e = m.replace("nose", "hulldark") + ".edge"; e = e if m in B.kit.EDGED and e.replace(".edge", "") in B.kit.EDGED else m
        f = [[i * k + j, (i + 1) * k + j, (i + 1) * k + j + 1, i * k + j + 1] for i in range(len(A) - 1) for j in range(k - 1)]; mm = [(m, e, m, e, m)[j] for i in range(len(A) - 1) for j in range(k - 1)]; f += [list(range(k)), [(len(A) - 1) * k + j for j in range(k)][::-1]]; mm += [m, m]; h.add(W, f, mm)

    if clay:
        ob = put(h.mesh("dropship", smooth=True, jitter=False, angle=50), "Ship"); return
    features(B, h, S, tu, tv, ub, vb, at, skin, hit, armour, stud, rib, inbay, rng)
    put(h.mesh("dropship", smooth=True, jitter=False, angle=28), "Ship")


def features(B, h, S, tu, tv, ub, vb, at, skin, hit, armour, stud, rib, inbay, rng):
    on_y, on_plane, EYE = B.on_y, B.on_plane, B.EYE; IN, AX = HF.IN, HF.AX
    sh, wl, bi = tv[3], tv[5], tv[7]                                                      # shoulder, waterline and bilge, as loft coordinates
    # ---- the plating: courses that follow the curve, broken into plates of uneven length and three heights
    def course(v0, v1, u0, u1, lo, hi, mats, p=None, skip=.06, t=(.018, .030, .042)):
        u = u0
        while u < u1 - .004:
            w = min(rng.uniform(lo, hi), u1 - u); w = u1 - u if u1 - u - w < lo * .5 else w; m = rng.choice(mats, p=p); r = rng.random()
            if not any(inbay(a, b) for a in (u + .003, u + w / 2, u + w - .003) for b in (v0 + .004, (v0 + v1) / 2, v1 - .004)) and r > skip:
                if r > .80: k = rng.uniform(.35, .65); skin(u, u + w, v0, lerp(v0, v1, k), rng.choice(t), m); skin(u, u + w, lerp(v0, v1, k), v1, rng.choice(t), m)
                else: skin(u, u + w, v0, v1, rng.choice(t), m)
            u += w
    a = tu[2] + .004
    for v0, v1, m, q in ((.10, tv[1], ("hull", "hulldark"), (.85, .15)), (tv[1] + .004, tv[2], ("hulldark", "nose"), (.5, .5)), (tv[2], lerp(tv[2], sh, .5), ("hull",), None), (lerp(tv[2], sh, .5), sh, ("hull",), None)): course(v0, v1, a, .985, .035, .085, m, q)
    for v0, v1 in zip(np.linspace(sh, wl, 5)[:-1], np.linspace(sh, wl, 5)[1:]): course(v0, v1, tu[4] - .02 if v0 > lerp(sh, wl, .3) else a, tu[7] + .01, .04, .10, ("hull",)); course(v0, v1, tu[7] + .01, .985, .03, .07, ("hulldark", "nose", "hull"), (.55, .25, .20))
    for v0, v1 in zip(np.linspace(wl, bi, 4)[:-1], np.linspace(wl, bi, 4)[1:]): course(v0, v1, tu[4] + .01, tu[7] - .03, .04, .09, ("hull", "hulldark"), (.55, .45)); course(v0, v1, tu[7] - .03, .985, .03, .07, ("hulldark", "nose"), (.6, .4))
    for v0, v1 in zip(np.linspace(bi, tv[9], 4)[:-1], np.linspace(bi, tv[9], 4)[1:]): course(v0, v1, a, .985, .035, .08, ("nose", "hulldark"), (.75, .25), .10, (.02, .04, .06))
    # ---- the blunt nose: dark cap, a panel stepped into it, two worn ribs, the wedge behind the first
    armour([(980, 383), (1000, 364), (1019, 352), (1031, 384), (1042, 414), (1012, 418), (982, 424)], .05, "nose"); armour([(985, 430), (1012, 424), (1045, 420), (1058, 455), (1076, 498), (1058, 512), (1040, 508), (1020, 488), (998, 452)], .05, "nose")
    armour([(1000, 384), (1021, 378), (1036, 412), (1012, 415), (1003, 402)], .035, "nose", off=.05); armour([(1016, 432), (1043, 428), (1066, 492), (1050, 500), (1030, 476)], .035, "nose", off=.05)
    rib([(1024, 351), (1032, 382), (1046, 416), (1062, 458), (1088, 514)], .085, .10, "hulldark"); rib([(1049, 384), (1063, 420), (1082, 464), (1110, 517)], .075, .09, "hulldark"); rib([(977, 380), (1000, 359), (1023, 345)], .06, .05, "hulldark")
    armour([(1032, 353), (1045, 350), (1046, 362), (1037, 366)], .02, "rubber", off=.03); stud(1041, 373, .035, .03, .05, "L.dim", .05, e="L.dim")
    # ---- brow, lamp bay, the bay below it, and the pale strut that wraps the section
    armour([(1040, 338), (1080, 326), (1118, 318), (1124, 344), (1112, 350), (1082, 350), (1060, 356), (1048, 350)], .075, "hull"); armour([(1054, 378), (1080, 372), (1108, 370), (1126, 382), (1139, 406), (1137, 440), (1126, 452), (1096, 450), (1076, 426)], .015, "rubber", off=.01)
    armour([(1074, 392), (1104, 384), (1122, 400), (1126, 432), (1098, 436)], .030, "nose", off=.03); armour([(1088, 456), (1132, 458), (1152, 476), (1174, 510), (1130, 516), (1108, 500)], .035, "nose")
    rib([(1129, 366), (1137, 396), (1145, 424), (1156, 456), (1170, 484), (1187, 510), (1207, 532), (1232, 548), (1262, 562)], .20, .09, "hull", seg=3); rib([(1190, 497), (1206, 518), (1238, 540), (1290, 576)], .12, .07, "hulldark", seg=4); rib([(1216, 512), (1244, 532), (1300, 560)], .08, .06, "nose", seg=4)
    # ---- flank: raised plates forward and aft of the bolted seam, the darker plate under the waterline, the ledge at the bilge
    armour([(1134, 326), (1194, 312), (1204, 352), (1212, 384), (1158, 392), (1144, 372)], .045, "hull"); armour([(1152, 398), (1214, 390), (1220, 412), (1178, 418), (1160, 414)], .035, "hull")
    armour([(1212, 306), (1262, 294), (1318, 283), (1326, 318), (1222, 340)], .06, "hull"); armour([(1226, 346), (1328, 324), (1346, 372), (1362, 438), (1282, 426), (1244, 414), (1236, 386)], .045, "hull")
    armour([(1270, 434), (1366, 448), (1378, 482), (1394, 512), (1300, 510), (1284, 474)], .045, "hulldark"); armour([(1290, 446), (1332, 452), (1348, 502), (1306, 500)], .025, "hulldark", off=.045)
    rib([(1206, 513), (1290, 517), (1400, 520), (1500, 522)], .09, .09, "nose", seg=4)
    # ---- the octagonal hatch: stepped collar, walls sloping in, machinery on a dark floor
    oct_ = [(1187, 421), (1238, 424), (1254, 438), (1272, 490), (1275, 503), (1266, 507), (1211, 503), (1198, 490), (1179, 432)]; c0 = np.mean(oct_, 0); gr = lambda k: [tuple(c0 + (np.array(q) - c0) * k) for q in oct_]; k = len(oct_)
    O = [np.array([hit(*q)[0] for q in gr(f_)]) for f_ in (1.18, 1.10, 1.00, .80)]; n = hit(*c0)[1]; L_ = [O[0], O[0] + n * .05, O[1] + n * .085, O[2] + n * .085, O[3] + n * .010]
    for P, Q, m in zip(L_[:-1], L_[1:], ("hulldark", "hull", "hull.edge", "rubber")): h.add(np.concatenate([P, Q]), [[i, (i + 1) % k, k + (i + 1) % k, k + i] for i in range(k)], m)
    h.add(L_[-1], [list(range(k))], "rubber")
    for x0, y0, x1, y1, w, d, m in ((1200, 444, 1210, 490, .05, .05, "steeldark"), (1240, 442, 1254, 494, .05, .05, "steeldark"), (1196, 446, 1246, 446, .05, .06, "caseolive"), (1206, 488, 1258, 492, .05, .06, "caseolive"), (1206, 456, 1246, 482, .06, .04, "steeldark"), (1240, 454, 1212, 482, .05, .05, "caseolive")): rib([(x0, y0), (x1, y1)], w, d, m, .010, 2)
    stud(1226, 468, .20, .16, .09, "steeldark", .010); stud(1226, 468, .09, .08, .12, "caseolive", .010)
    # ---- seam with its bolts, slots, vents, small lamps
    rib([(1202, 300), (1213, 356), (1230, 418)], .04, .012, "rubber", .055); [stud(x, y, .035, .035, .02, "bare", .055) for x, y in ((1207, 304), (1213, 326), (1218, 352), (1224, 378), (1230, 402))]; rib([(1218, 330), (1322, 306)], .03, .012, "rubber", .06); stud(1212, 289, .24, .07, .05, "rubber", .03)
    stud(1157, 343, .50, .12, .035, "rubber", .045); stud(1157, 337, .54, .025, .045, "hull", .065); stud(1194, 367, .27, .045, .03, "rubber", .04); stud(1194, 371, .28, .015, .035, "bare", .04)
    stud(1268, 399, .24, .19, .035, "rubber", .045); stud(1268, 388.5, .27, .025, .045, "hull", .05); stud(1205, 400, .09, .12, .03, "rubber", .04); stud(1217, 404, .05, .07, .03, "L.teal", .05, e="L.teal"); stud(1241, 400, .05, .09, .03, "L.teal", .06, e="L.teal"); stud(1234, 380, .05, .07, .02, "rubber", .05); stud(1272, 422, .07, .12, .03, "rubber", .045)
    stud(1312, 465, .08, .14, .03, "rubber", .07); stud(1168, 402, .05, .06, .02, "rubber", .04); stud(1128, 324, .10, .10, .03, "hulldark", .03); stud(1160, 316, .22, .05, .03, "hulldark", .045); stud(1250, 312, .30, .05, .03, "hulldark", .06); stud(1300, 352, .12, .20, .02, "hulldark", .045); stud(1262, 362, .22, .10, .02, "hulldark", .045); stud(1310, 392, .16, .045, .03, "rubber", .045); stud(1098, 330, .06, .06, .02, "rubber", .07)
    stud(1113, 413, .19, .065, .05, "L.white", .09, e="L.white"); stud(1113, 413, .29, .14, .06, "steeldark", .04); stud(1076, 365.5, .15, .05, .05, "L.warm", .07, e="L.warm"); stud(1076, 365.5, .22, .10, .05, "steeldark", .03)
    # ---- the vent strip and the raked frames before the bay
    rib([(1352, 374), (1372, 446), (1394, 510)], .09, .08, "hull"); rib([(1390, 374), (1408, 440), (1426, 510)], .08, .10, "hulldark")
    for x, y, w, hh in ((1370, 383, .19, .10), (1375, 402, .18, .05), (1379, 419, .19, .10), (1387, 448, .19, .11), (1392, 472, .17, .06), (1395, 484, .15, .05), (1401, 502, .19, .11)): stud(x, y, w, hh, .03, "rubber", .035)
    for p, w, d, m in ((((1403, 374), (1420, 440), (1440, 512)), .05, .05, "rubber"), (((1420, 372), (1440, 440), (1452, 500)), .12, .12, "nose"), (((1446, 372), (1462, 440), (1482, 512)), .10, .16, "nose"), (((1478, 372), (1492, 430), (1510, 496)), .16, .12, "hulldark"), (((1498, 372), (1512, 430), (1530, 488)), .07, .22, "steel")): rib(p, w, d, m)
    for x, y, w, hh, l in ((1487, 386, .06, .09, "L.cool"), (1510, 468, .05, .07, "L.cool"), (1496, 414, .045, .09, "L.ramp"), (1500, 434, .045, .16, "L.ramp"), (1514, 489, .05, .06, "L.ramp")): stud(x, y, w, hh, .05, l, .14, rot=-.28, e=l)
    # ---- the open bay: walls, a floor at the sill, ribs, a few small lamps
    c = {k_: at(u, v)[0] for k_, u, v in (("A", ub[0], vb[0]), ("B", ub[1], vb[0]), ("C", ub[1], vb[1]), ("D", ub[0], vb[1]))}; back = IN * 3.3; P, Q, R, T = c["A"], c["B"], c["C"], c["D"]; sill = 1.80
    fr = lambda u: [at(u, v)[0] for v in np.linspace(vb[0], vb[1], 14)]
    for u in ub: e = fr(u); h.add(e + [p + back for p in e], [[i, i + 1, 15 + i, 14 + i] for i in range(13)], "hullblack")
    e = [at(u, vb[0])[0] for u in np.linspace(*ub, 8)]; h.add(e + [p + back for p in e], [[i, i + 1, 9 + i, 8 + i] for i in range(7)], "nose"); h.add([P + back, Q + back, R + back, T + back], [[0, 3, 2, 1]], "hullblack")
    f0, f1 = at(ub[0], vb[1] - .06)[0], at(ub[1], vb[1] - .06)[0]; f0, f1 = np.array([*f0[:2], sill]), np.array([*f1[:2], sill]); h.add([f0, f1, f1 + back, f0 + back], [[0, 1, 2, 3]], "steeldark")
    for t in (.10, .34, .60, .88): p, q = lerp(P, Q, t) + back * .9, lerp(T, R, t) + back * .9; h.beam(p, q, .16, .14, "nose"); p = lerp(P, Q, t) + back * .1; h.beam(p, p + back * .8, .12, .12, "steeldark")
    for x, y, m in ((1545, 446, "L.haze"), (1559, 446, "L.dim"), (1612, 412, "L.dim"), (1617, 452, "L.dim")): p = HF.meet(x, y, P + back * .8, IN); h.box(p, (.05, .05, .05), m, .01, e=m)
    for x, y, w, hh in ((1560, 420, .5, .8), (1590, 440, .4, 1.1), (1625, 430, .3, .9)): p = HF.meet(x, y, P + back * .84, IN); h.box(p, (w, .2, hh), "nose", .02, frame(AX))
    for u in ub: H = [at(u + (.004 if u == ub[1] else -.004), v) for v in np.linspace(vb[0], vb[1], 9)]; [h.beam(a_[0] + a_[1] * .05, b_[0] + b_[1] * .05, .10, .12, "hulldark", up=a_[1]) for a_, b_ in zip(H[:-1], H[1:])]
    # aft of the bay: the post with its slot of light, rails along the shoulder, a lit rounded flank
    rib([(1652, 372), (1664, 480)], .16, .18, "steel", .03); q0, q1 = hit(1655, 402), hit(1662, 476); h.beam(q0[0] + q0[1] * .24, q1[0] + q1[1] * .24, .035, .04, "L.rampw2", up=q0[1])
    for y in (296, 310): rib([(1642, y), (1700, y - 3), (1800, y - 6)], .07, .10, "steel" if y > 300 else "bare", .05)
    # ---- the deck: dark glazing and grilles between the sky line and the shoulder, fairings on top
    for p in (((1041, 330), (1063, 318)), ((1096, 300), (1112, 294)), ((1137, 287), (1190, 264), (1206, 258)), ((1176, 272), (1210, 264)), ((1206, 256), (1246, 240)), ((1270, 236), (1330, 222)), ((1350, 226), (1440, 214))): rib(p, .15, .035, "rubber", .045, 4)
    for p in (((1036, 326), (1060, 311)), ((1090, 294), (1130, 280), (1180, 256), (1246, 234)), ((1066, 316), (1096, 306), (1136, 296), (1200, 278), (1262, 262), (1340, 250), (1460, 238))): rib(p, .035, .05, "hull", .04, 4)
    for u, v, w, l, t in ((tu[7], tv[1] * .7, .5, .9, .22), (tu[8] + .03, tv[1] * .75, .4, .6, .30), (tu[9] + .03, tv[1] * .6, .6, .8, .25), (tu[6], tv[1] * .5, .3, .5, .16)): p, n = at(u, v); h.ellipsoid(p, (l, w * .7, t * .8), "hulldark", 20, 8, -.2, 1.0)
    # ---- belly: the slot, the warm lamp and what hangs there
    stud(1306, 536, .55, .16, .04, "rubber", .03)
    bl = on_y(1364, 555.5, 12.9); h.box(bl, (.42, .10, .058), "L.warmw", .03, e="L.warmw"); h.box(bl + (0, .05, .07), (.60, .16, .08), "steeldark")
    for (x0, y0), (x1, y1), r, Yd in (((1262, 556), (1322, 558), .045, 14.6), ((1262, 566), (1330, 566), .03, 14.5), ((1290, 552), (1296, 690), .035, 14.6), ((1303, 555), (1310, 690), .05, 14.9), ((1440, 520), (1470, 590), .05, 12.9), ((1452, 500), (1486, 600), .06, 13.0), ((1385, 590), (1470, 570), .06, 13.6), ((1444, 478), (1462, 520), .07, 12.8), ((1462, 470), (1476, 540), .05, 12.9)): h.tube([on_y(x0, y0, Yd), on_y(x1, y1, Yd)], r, "steeldark", 10)
    for x, y, w, hh, Yd in ((1448, 482, .20, .12, 12.95), (1456, 497, .10, .22, 12.95), (1470, 512, .16, .10, 12.9), (1472, 546, .26, .16, 13.2), (1456, 572, .18, .30, 13.6), (1497, 556, .22, .26, 13.8), (1440, 532, .16, .14, 13.0), (1482, 530, .10, .30, 13.1), (1430, 545, .12, .20, 13.1)): h.box(on_y(x, y, Yd), (w, .5, hh), "steeldark", .03)
    pw = on_y(1424, 583, 13.6); h.box(pw, (.04, .08, .14), "L.warmw", .02, e="L.warmw")
    for x, y0, Yd, k in ((1214, 572, 14.9, 1.0), (1412, 556, 13.4, .8), (1255, 578, 18.0, .9), (1650, 560, 15.4, 1.0), (1800, 560, 11.6, 1.0)):      # landing gear
        t = on_y(x, y0, Yd) + (0, 0, .30); f = np.array([t[0], t[1], 0]); h.cyl(f + (0, 0, .30), t, .15 * k, "steeldark", 16); h.cyl(f + (0, 0, .12), f + (0, 0, .45), .10 * k, "bare", 14)
        h.box(f + (0, 0, .06), (.62 * k, .5, .12), "hullblack", .03); h.beam(f + (.18, 0, .16), t + (.32, 0, -.05), .09, .09, "steel"); h.box(t + (0, 0, -.12), (.42 * k, .45, .22), "steeldark", .03); h.tube([f + (-.16, -.1, .18), f + (-.22, -.12, .5), t + (-.14, -.1, -.1)], .018, "rubber", 6)
