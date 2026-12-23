"""The carrier's front and shoulder straps (2026-12-22, rebuilt from scratch; scripts/parts/carrier.md section 14): a soft
vest shell over the plate with a bound neckline and armholes, and everything sewn on it laid piece by piece on that shell
(carrier_kit.Field), positions read off the reference through the hero camera (tools/carrier_look_loop.py --map).
carrier.py calls build_front() and build_straps(); u is mm across the chest (0 the middle, + his left), v is rest height mm.
"""
import math

import numpy as np

import gear_common as G
import carrier_kit as K

NECK = 1512.0              # the shell's neckline at the middle (the notch is 1505; the gaiter tucks in behind it)
PLATE_TOP = 1476.0
HEM = 1160.0
PLATE_T = 30.0             # plate and its pocket in front of the inner face
PIVOT_Y, FAN_U, FAN_R = -10.0, 110.0, 130.0    # the shell's (u, v): straight ahead to |u| 110, then a fan round the side

SHELL = [(0, 1158), (125, 1158), (152, 1166), (200, 1192), (214, 1250), (214, 1322), (204, 1360), (186, 1394), (169, 1432),
         (161, 1470), (165, 1512), (172, 1549), (92, 1549), (87, 1532), (78, 1519), (62, 1513), (0, NECK)]
POUCH_TOP = 1363.0


def smax(a, b, k):
    return 0.5 * (a + b + np.sqrt((a - b) ** 2 + k * k))


def ray_dir(u):
    f = np.sign(u) * np.maximum(np.abs(u) - FAN_U, 0.0) / FAN_R
    return np.column_stack([np.sin(f), -np.cos(f), np.zeros(len(f))]), np.column_stack([np.clip(u, -FAN_U, FAN_U), np.full(len(u), PIVOT_Y)])


def front_field(under, plate, coll, clear=5.5):
    """The shell's outer surface: the shirt + clear, and the plate in its pocket, blended as cloth over both."""
    cu, cv = np.arange(-228, 229, 6.0), np.arange(1140, 1562, 6.0)
    D, C0 = ray_dir(cu)
    R = np.full((len(cv), len(cu)), np.nan)
    for j, z in enumerate(cv):
        for i in range(len(cu)):
            o = np.array([C0[i, 0], C0[i, 1], z])
            p, _n = under.hit(o + D[i] * 600.0, -D[i], 760.0)
            if p is not None:
                R[j, i] = float(np.dot(p - o, D[i]))
    R = G.fill_nan(R)
    # cloth bridges hollows: an upper envelope, then smoothed, never under the shirt
    E = np.maximum(K.smooth(K.dilate(R, 2), 2.5), R)
    E = np.maximum(K.smooth(E, 1.5), R)
    U, Vv = np.meshgrid(cu, cv)
    w = np.array([[plate.w_in(u, z) for u in cu] for z in cv]) + PIVOT_Y + PLATE_T
    hw = 120.5
    ex, ez = np.maximum(np.abs(U) - hw, 0), np.maximum(np.maximum(Vv - PLATE_TOP, PLATE_TOP - 318 - Vv), 0)
    ec = np.maximum((np.abs(U) + (Vv - PLATE_TOP)) - (hw - 46.0), 0) / math.sqrt(2)
    e = np.maximum(np.hypot(ex, ez), ec)
    drop = np.where(e < 38, 46.0 * (e / 38.0) ** 1.6, 46.0 + (e - 38) * 3)
    Rs = smax(E + clear, w - drop, 14.0)
    # the sides filled out toward the arms (drawn: no torso shows between the vest and the sleeves); not under the carbine's butt
    side = np.clip((np.abs(U) - 106.0) / 46.0, 0, 1)
    side = side * side * (3 - 2 * side) * np.clip((1505.0 - Vv) / 90.0, 0, 1)
    side = np.where(U < 0, side * (1 - np.exp(-((U + 150) ** 2 + (Vv - 1388) ** 2) / (2 * 60.0 ** 2))), side)
    Rs = Rs + np.where(U > 0, 21.0, 14.0) * side
    # pressed in where the carbine's butt rests on his right side
    Rs = np.maximum(Rs - 7.0 * np.exp(-((U + 150) ** 2 + (Vv - 1388) ** 2) / (2 * 30.0 ** 2)), R + 1.5)
    # his left side panel is flat, as drawn: across each height the surface from the strap to the armhole becomes the straight
    # line that just clears it (it was one rounded swelling)
    D3 = np.stack([D[:, 0], D[:, 1]], 1)
    for j, z in enumerate(cv):
        fv = float(np.clip((z - 1330) / 26, 0, 1) * np.clip((1476 - z) / 34, 0, 1))
        if fv <= 0:
            continue
        P2 = C0 + D3 * Rs[j][:, None]
        i0, i1 = int(np.argmin(np.abs(cu - 98))), int(np.argmin(np.abs(cu - 204)))
        a, b = P2[i0], P2[i1]
        nn = np.array([b[1] - a[1], a[0] - b[0]])
        nn = nn / np.linalg.norm(nn)
        nn = nn if nn[1] < 0 else -nn
        hgt = (P2 - a) @ nn
        off = 0.72 * float(hgt[i0:i1 + 1].max())
        for i in range(i0 - 2, len(cu)):
            t = float(np.clip((cu[i] - 92) / 20, 0, 1)) * float(np.clip((216 - cu[i]) / 12, 0, 1)) * fv
            den = float(D3[i] @ nn)
            if t > 0 and den > 0.15:
                r = float(((a - C0[i]) @ nn + off) / den)
                Rs[j, i] += t * np.clip(r - Rs[j, i], -4.0, 16.0)
    g = 1.5
    us, vs = np.arange(-224, 225, g), np.arange(1144, 1559, g)
    fu, fv = (us - cu[0]) / 6.0, (vs - cv[0]) / 6.0
    i, j = np.minimum(fu.astype(int), len(cu) - 2), np.minimum(fv.astype(int), len(cv) - 2)
    a, b = (fu - i)[None], (fv - j)[:, None]
    Rf = Rs[j][:, i] * (1 - a) * (1 - b) + Rs[j][:, i + 1] * a * (1 - b) + Rs[j + 1][:, i] * (1 - a) * b + Rs[j + 1][:, i + 1] * a * b
    Rf = K.smooth(Rf, 3.0)
    Df, Cf = ray_dir(us)
    S = np.zeros((len(vs), len(us), 3))
    S[..., 0] = Cf[None, :, 0] + Df[None, :, 0] * Rf
    S[..., 1] = Cf[None, :, 1] + Df[None, :, 1] * Rf
    S[..., 2] = vs[:, None]
    N = np.cross(np.gradient(S, axis=1), np.gradient(S, axis=0))
    N /= np.linalg.norm(N, axis=2, keepdims=True)
    if N[len(vs) // 2, len(us) // 2, 1] > 0:
        N = -N
    return K.Field(us, vs, S, K.smooth(N, 2.0), coll, "Front"), {"shirt_to_shell_mid": round(float((Rs - R)[len(cv) // 2, len(cu) // 2]), 1)}


def mirror(P, s):
    P = np.array(P, float)
    P[:, 0] *= s
    return P


def adjuster(lay, b0, b1, h, n=5, a0=0.0, tan=True):
    """A framed metal adjuster (drawn): stacked grey plates with dark slots between them, each lower lip lifted, between two
    slim bright rails; a tan bar at its foot. b runs from b0 to b1 along the strap, h is the half width, a0 its middle."""
    lay("Adj.Well", K.rect(a0 - h + 1, a0 + h - 1, b0, b1), 1.6, "void", roll=0.6, drape=1.5)
    foot = 8.0 if tan else 0.0
    st = (b1 - foot - b0 - 2) / n
    for k in range(n):
        p0 = b0 + 1.5 + k * st
        lay(f"Adj.Plate{k}", K.rect(a0 - h + 2.6, a0 + h - 2.6, p0, p0 + st - 2.8), 2.2, "plate_metal", roll=0.7, edge0=0.6, corner=0.8, drape=0.5, spacing=3.2,
            hfun=lambda a, b, p0=p0, st=st: 2.2 * np.clip((b - p0) / (st - 2.8), 0, 1) ** 1.6)
    for s in (-1, 1):
        lay("Adj.RailL" if s < 0 else "Adj.RailR", K.rect(*sorted((a0 + s * (h + 0.2), a0 + s * (h - 2.4))), b0 - 1, b1), 4.6 if tan else 2.8, "rail" if tan else "plate_metal", roll=1.0, edge0=0.5, corner=1.0,
            spacing=2.8, drape=0.8)
    if tan:
        lay("Adj.Bar", K.rect(a0 - h - 0.6, a0 + h + 0.6, b1 - foot, b1), 5.6, "tan_metal", roll=1.5, edge0=0.4, corner=1.6, spacing=3.0)


def ladder(F, tag, pts, w0, w1, M, seed=0):
    """The drawn strap run from the pad down to the pouches: the adjuster, broader than the webbing, then dark webbing folded
    in shingles, each lip standing off the next, a thin continuous metal glint along a lip and down one side."""
    xf, L = K.path_xf(pts)
    sf = K.strip_field(F, xf, L, 0.6 * max(w0, w1) + 1.5, F.coll, f"Ladder.{tag}")

    def lay(nm, o, t, m, **kw):
        kw.setdefault("drape", 1.5)
        return sf.layer(f"Carrier.Front.Ladder.{tag}.{nm}", o, t, M[m], **kw)
    hw = lambda b: 0.5 * (w0 + (w1 - w0) * b / L)          # noqa: E731
    f0, f1 = 2.0, 84.0
    ha = 1.2 * hw(40)
    lay("Base", [(-ha, 0), (ha, 0), (ha, f1), (hw(f1), f1 + 3), (hw(L) - 1, L), (-hw(L) + 1, L), (-hw(f1), f1 + 3), (-ha, f1)], 2.2, "web_dark", roll=0.8)
    adjuster(lay, f0, f1, ha)
    b, k = f1 - 1, 0
    rng = np.random.default_rng(7 + seed)
    while b < L - 8:
        ln = 21.0 + 5.0 * rng.uniform(-0.6, 1)
        e = min(b + ln, L)
        h = hw(b) + rng.uniform(-0.4, 0.8)
        sk = rng.uniform(-1.6, 1.6)
        lay(f"Fold{k}", [(-h, b), (h, b), (h, e + sk), (-h, e - sk)], 2.4, "web_dark", roll=1.0,
            hfun=lambda a, bb, b0=b, b1=e: 4.4 * np.clip((bb - b0) / (b1 - b0), 0, 1) ** 1.6 - 0.8 * np.cos(a / 9.0), corner=1.0,
            spacing=3.2, drape=1.5)
        if k % 2 == 0:
            lay(f"Lip{k}", [(-h + 1.5, e - sk - 2.2), (h - 1.5, e + sk - 2.2), (h - 1.5, e + sk - 1.1), (-h + 1.5, e - sk - 1.1)], 0.6, "glint", roll=0.4, corner=None, drape=0, spacing=2.5)
        s = 1 if tag == "L" else -1            # the side toward the light's edge in the drawing: his left strap's outer side
        lay(f"Side{k}", K.rect(*sorted((s * (h - 0.4), s * (h - 1.7))), b + 7, e - 2.5), 0.9, "glint", roll=0.5, corner=0.4, drape=0, spacing=2.5)
        b = e - 1.0
        k += 1
    K.stamp(sf)
    return sf


def build_front(under, plate, coll, M):
    F, info = front_field(under, plate, coll)

    def lay(nm, o, t, m, **kw):
        return F.layer(f"Carrier.Front.{nm}", o, t, M[m], **kw)
    side = [(x, z) for x, z in SHELL]
    outline = side + [(-x, z) for x, z in side[::-1] if x > 0]
    butt = lambda a, b: -4.2 * np.exp(-((a + 150) ** 2 + (b - 1388) ** 2) / (2 * 30.0 ** 2))      # noqa: E731 (pressed under the carbine's butt)
    F.layer("Carrier.Front.Bag", outline, 7.0, M["shell"], hfun=butt, roll=4.0, tape=6.0, tape_h=1.3, noise=1.6, noise_mm=55, spacing=5.5,
            corner=9.0, under=9.0, drape=0, paint=None, sink=0)
    F.H[F.H > 0] = np.maximum(F.H[F.H > 0], 0.0)
    # ---- webbing rows behind the pouches, each sewn down every 38 mm
    for k, z in enumerate((1354.0, 1303.0, 1252.0, 1201.0)):
        lay(f"PALS.{k + 1}", K.rect(-118, 122, z - 12.7, z + 12.7), 1.5, "web_dark", roll=0.7, spacing=4.5, drape=1.5,
            hfun=lambda a, b: 2.4 * np.abs(np.sin((a + 4.0) * math.pi / 38.1)) ** 0.7)
    lay("Backing", K.rect(-104, 92, 1170, 1372), 0.7, "void", roll=0.5, corner=3, spacing=6, drape=1)
    # ---- the side wings: an overlay from the strap to the armhole
    for s, t in ((1, "L"), (-1, "R")):
        if s > 0:           # his left: two flat panels with a dark seam between them, top-stitched, the lower one the root
            lay("Wing.L", [(97, 1358), (150, 1376), (188, 1386), (202, 1360), (210, 1326), (209, 1205), (150, 1180), (97, 1180)], 3.2, "shell3", roll=1.0, noise=0.5,
                corner=3.0, spacing=5.0, tape=4.0, tape_h=0.4)
            lay("Wing.Upper", [(97, 1364), (150, 1382), (185, 1392), (170, 1424), (150, 1428), (122, 1412), (97, 1400)], 3.2, "shell3", roll=1.0, noise=0.5, corner=3.0,
                spacing=5.0, tape=4.0, tape_h=0.4)
            lay("Wing.Seam", [(98, 1359.5), (150, 1377.5), (187, 1387.5), (186.5, 1390.5), (150, 1380.5), (98, 1362.5)], 0.9, "web_dark", roll=0.5, corner=0.5, drape=0, spacing=3.5)
        else:
            lay("Wing.R", mirror([(96, 1396), (122, 1405), (146, 1420), (167, 1418), (184, 1393), (201, 1361), (210, 1326), (209, 1205),
                                  (150, 1178), (96, 1178)], s), 1.0, "shell2", noise=0.0, corner=4.0, spacing=5.0, tape=5.0, tape_h=0.15)
        lay(f"Yokepanel.{t}", mirror([(98, 1552), (164, 1552), (160, 1512), (156, 1470), (160, 1433), (146, 1424), (118, 1412), (97, 1404),
                                      (99, 1440), (104, 1490)], s), 1.8, "shell", crown=1.6, noise=0.8, corner=4.0, spacing=5.0)
    lay("Backing.L", K.rect(86, 158, 1186, 1350), 0.8, "void", roll=0.5, corner=3, spacing=6, drape=1)
    # the wing's own furniture (drawn: a slanted seam, dark loop tape, a label, a tab): it was one bare swelling
    lay("Wing.Label", [(166, 1372), (184, 1352), (178, 1346), (160, 1366)], 1.0, "patch_grey", roll=0.6, corner=1.2, spacing=3)
    lay("Yoke.Rib", [(118, 1424), (124, 1500), (130, 1500), (125, 1424)], 1.4, "web_dark", roll=0.7, corner=1.0, spacing=3.5)
    xf = K.strap_xf((158, 1370), (138, 1398))
    lay("Wing.Tab", K.rect(-6.5, 6.5, 0, 34), 2.6, "web_dark", xf=xf, corner=1.5, spacing=3)
    lay("Wing.TabEdge", K.rect(5.5, 7.5, 1, 33), 3.0, "metal", xf=xf, spacing=2.5, roll=0.8)
    # ---- the middle pocket
    lay("Pocket", [(-66, 1340), (52, 1340), (54, 1432), (-66, 1430)], 7.5, "shell2", crown=4.0, crown_w=16, noise=1.2, corner=5.0,
        tape=5.0, tape_h=0.9)
    lay("Pocket.Left", [(-62, 1366), (-31, 1366), (-31, 1430), (-62, 1430)], 1.6, "shell2", crown=1.2, corner=2.0)
    lay("Pocket.Right", [(1, 1364), (45, 1362), (47, 1430), (1, 1430)], 1.6, "shell2", crown=1.2, corner=2.0)
    lay("Pocket.Web1", K.rect(-29, -1, 1399, 1410), 2.4, "web_tan", roll=1.0, hfun=lambda a, b: 1.6 * np.cos(a / 14.0 * 1.2 + 1.2))
    lay("Pocket.Web2", K.rect(-29.5, -0.5, 1412, 1420), 1.8, "web_dark", roll=0.8)
    # ---- the hard admin panel, standing off the cloth on its own edge
    def lean(z, u):
        return z + 0.052 * (u - 5)
    TL, TR, BR, BL = (-81, 1488), (84, 1503), (61, 1430), (-70, 1421)
    lay("Panel", [BL, BR, (68, 1437), (85, 1491), (82, 1501.5), (-72, 1494), (-82, 1485), (-78, 1430)], 13.0, "panel", roll=2.8, edge0=0.72,
        corner=[6, 6, 6, 6, 5, 6, 6, 8], flat=True, gap=1.0, under=12.0, spacing=5, noise=0.25, paint="panel")
    lay("Panel.A", [(-68, 1425.5), (-33, 1427.5), (-31, 1494), (-69, 1491), (-78, 1484), (-75, 1433)], 1.6, "panel", roll=1.0, corner=3.0,
        drape=0, paint="panelA")
    lay("Panel.C", [(24, 1431), (59, 1433.5), (65, 1440), (81, 1491), (79, 1497.5), (26, 1496.5)], 1.6, "panel", roll=1.0,
        corner=3.0, drape=0, paint="panelC")
    lay("Panel.B", [(-29.5, 1442), (21, 1444.5), (22, 1479), (-27.5, 1476.5)], 1.1, "panel", roll=0.8, corner=1.5, drape=0, paint="panelB")
    lay("Panel.Web", [(-31, 1420.5), (22, 1423.5), (22, 1441), (-30, 1438.5)], 2.6, "web_dark", roll=1.6, corner=1.5, drape=0.5,
        hfun=lambda a, b: 0.5 * np.sin(b * 1.9))
    for q, (u, v, w_, h_) in enumerate(((-69, 1481, 13, 9), (-60, 1484, 7, 5), (-67, 1446, 13, 12), (-58, 1449, 5, 4), (50, 1441, 6, 4), (72, 1486, 7, 5), (-40, 1431, 8, 3))):
        r_ = np.random.default_rng(400 + q).uniform(0.5, 1.2, 15)          # the paint scuffed to blue-grey primer at the corners (drawn)
        t_ = np.linspace(0, 2 * math.pi, 15, endpoint=False)
        lay(f"Panel.Scuff{q}", np.column_stack([u + 0.5 * w_ * r_ * np.cos(t_), v + 0.5 * h_ * r_ * np.sin(t_)]), 0.12, "scuff", roll=0.1, corner=0.3, drape=0, spacing=2.5,
            raster=False)
    lay("Panel.NameFrame", [(-28, 1482.5), (22, 1485), (22.5, 1495), (-26.5, 1493)], 1.8, "black", roll=0.6, corner=1.2, drape=0)
    lay("Panel.Name", [(-25.5, 1484.6), (19.5, 1486.9), (20, 1492.8), (-24.3, 1490.8)], 1.0, "label", roll=0.5, corner=0.8, drape=0)
    lay("Panel.Slot", [(-24, 1454), (-15, 1457.4), (15, 1459), (15.5, 1462), (-15, 1460.8), (-25, 1457)], 1.7, "black", roll=1.2, corner=1.2,
        drape=0, spacing=2.5)
    ex = []

    def stud(u, v, r=3.6, m="steel", h=1.2, dome=1.2):
        p, n = F.at(u, v, -0.3)
        ex.append((G.cyl(f"Carrier.Front.Stud.{len(ex) + 1}", coll, p[0], n[0], r, h, M[m], n=14, bevel_mm=0.4, dome=dome), p))
    stud(-66, 1481, 4.4)
    stud(-64.5, 1444, 4.4)
    stud(47, 1446, 3.0)
    stud(71, 1491, 3.4, "black", 0.8, 0.4)
    stud(73.5, 1482, 2.2, "black", 0.8, 0.4)
    for u in (-58, -34, -8, 20, 46):
        stud(u, 1505.6 + 0.02 * u, 2.0, "black" if u != -8 else "steel", 0.8, 0.6)
    # ---- mends, tabs and hook-and-loop patches: the drawn vest is patched all over

    def blob(u, v, w, h, k=0):
        """A torn patch's ragged outline."""
        r = np.random.default_rng(300 + k).uniform(0.62, 1.15, 17)
        t = np.linspace(0, 2 * math.pi, 17, endpoint=False)
        return np.column_stack([u + 0.5 * w * r * np.cos(t), v + 0.5 * h * r * np.sin(t)])
    lay("Patch.1", blob(28, 1406, 27, 19, 1), 0.7, "patch_grey", roll=0.6, drape=1, smooth_outline=True, corner=None, spacing=3)
    lay("Patch.2", blob(131, 1438, 13, 25, 2), 0.7, "patch_grey", roll=0.6, drape=1, smooth_outline=True, corner=None, spacing=3)
    lay("Patch.3", blob(-47, 1378, 15, 9, 3), 0.7, "patch_grey", roll=0.6, drape=1, smooth_outline=True, corner=None, spacing=3)
    lay("Tab.1", K.rect(103, 150, 1462, 1477), 2.2, "web_olive", roll=0.9, corner=1.2, spacing=3.5, drape=2)
    lay("Tab.2", K.rect(-150, -118, 1440, 1456), 2.2, "web_olive", roll=0.9, corner=1.2, spacing=3.5, drape=2)
    lay("Tab.3", K.rect(-150, -118, 1404, 1412), 1.8, "web_dark", roll=0.9, corner=1.2, spacing=3.5, drape=2)
    for u, v in ((146, 1469.5), (-146, 1448), (128, 1415), (-128, 1398), (47, 1370), (-60, 1424), (48, 1424)):
        stud(u, v, 2.4, "steel", 0.8, 0.9)
    # ---- the strap runs
    subs = [ladder(F, "L", [(127, 1541), (112, 1482), (97, 1440), (76, 1366)], 37.0, 35.0, M, seed=1)]
    subs.append(ladder(F, "R", [(-128, 1541), (-108, 1482), (-103, 1440), (-103, 1364)], 37.0, 35.0, M, seed=2))
    # a black cable down the inside of his right strap, a hook, the side-release buckle and its hanging strap
    def cable(nm, pts, r, m, lift=0.6):
        q = K.spline(pts, 3.0)
        p, n = F.at(q[:, 0], q[:, 1], r + lift - 0.4)
        for _ in range(3):
            p[1:-1] = 0.25 * p[:-2] + 0.5 * p[1:-1] + 0.25 * p[2:]
        ob = G.tube(f"Carrier.Front.{nm}", coll, p, r, M[m], sides=8, step=3.0)
        ex.append((ob, None))
        return ob
    cable("Cable", [(-88, 1512), (-85, 1498), (-84, 1470), (-83, 1430), (-81, 1392), (-78, 1356)], 2.6, "black")
    lay("Buckle.Strap", [(-27, 1352), (-3, 1352), (-3, 1402), (-27, 1402)], 2.2, "web_dark", roll=0.8, drape=2)
    lay("Buckle.Body", [(-29, 1372), (-1, 1371), (0, 1384), (-2, 1397), (-28, 1398), (-30, 1384)], 6.0, "black", roll=2.0, edge0=0.4,
        corner=2.5, flat=True, spacing=3)
    lay("Buckle.Bar", K.rect(-26, -4, 1391, 1395), 3.0, "black", roll=1.2, corner=1.0, spacing=2.5, drape=0)
    lay("Buckle.Lip", K.rect(-27, -3, 1373, 1380), 3.2, "black", roll=1.4, corner=1.2, spacing=2.5, drape=0)
    lay("Hook.Plate", [(-68, 1368), (-49, 1366), (-46, 1378), (-55, 1386), (-69, 1382)], 4.0, "metal", roll=2.0, edge0=0.3, corner=2.5,
        flat=True, spacing=2.5)
    lay("Hook.Gate", [(-66, 1371), (-52, 1369), (-50, 1376), (-64, 1379)], 2.2, "metal", roll=1.2, corner=1.6, spacing=2.2, drape=0.5)
    lay("Hook.Pin", K.rect(-60, -56, 1380, 1384), 2.0, "metal", roll=1.2, corner=1.2, spacing=2.0, drape=0.5)
    # a marker light standing in the gap between the second and third pouch
    fr = F.frame(92, 1338, 9.0, rot=2)
    ex.append((G.cyl("Carrier.Front.Marker", coll, fr[:3, 3] - fr[:3, 2] * 50, fr[:3, 2], 9.0, 84.0, M["black"], n=20, bevel_mm=2.0, dome=3.0), fr[:3, 3]))
    ex.append((G.cyl("Carrier.Front.Marker.Band", coll, fr[:3, 3] + fr[:3, 2] * 18, fr[:3, 2], 9.6, 5.0, M["metal"], n=20, bevel_mm=0.6), fr[:3, 3]))
    F.subs = subs
    return F, ex, info


def seat_on(F, u, v, size, rot=0.0, gap=0.0):
    """A pouch frame whose back lies on the highest point of what is under it."""
    w, d, h = size
    Mx = F.frame(u, v, 0.0, rot)
    best = -1e9
    for a in np.linspace(-0.4, 0.4, 7):
        for b in np.linspace(-0.46, 0.46, 13):
            p, _ = F.at(u + a * w, v + b * h, 0.0)
            best = max(best, float(np.dot(p[0] - Mx[:3, 3], Mx[:3, 1])))
    Mx[:3, 3] += Mx[:3, 1] * (best + gap + d / 2)
    return Mx


HEMS = {"plain": [(-1, 0), (1, 0)],                                    # a flap's hem, (across -1..1, mm up)
        "torn": [(-1, 1), (-0.62, -1), (-0.30, 2), (-0.22, 7), (-0.05, 1), (0.30, -2), (0.52, 2), (0.62, 9), (0.80, 5), (1, 8)],
        "cut": [(-1, 9), (-0.70, 0), (0.50, -1), (1, 11)],
        "round": [(-1, 7), (-0.86, 2), (-0.6, 0), (0.6, 0), (0.86, 2), (1, 7)]}


def pouch(coll, name, size, Mx, M, seed=0, flap=0.45, lay_mat="pouch", tab="square", paint=None, hem="plain", flap_mat=None, sag=3.0,
          low="panel", noise=1.0, tilt=0.0):
    """A flapped magazine pouch: the loaded, sagging body with its seams, the flap over its top (its edge standing off the
    body), a fastening. hem: the flap's lower edge (HEMS); tab: square (a tab with its keeper and tail), clip (a buckle),
    strap (a long strap and a slide), none; low: what the lower front carries (panel, band, pocket); tilt: the hem's slope."""
    w, d, h = size
    fm = flap_mat or lay_mat
    body = K.pouch_body(coll, name, size, Mx, M[lay_mat], seed=seed + 1, r=2.6, rb=2.6, bulge=0.8, noise=noise, nscale=22.0, sag=sag)
    F = K.pouch_field(coll, name, size, Mx, r=1.4, bulge=0.8)
    vh, e = h * (1 - flap), w / 2

    def lay(nm, o, t, m, **kw):
        kw.setdefault("spacing", 4.0)
        return F.layer(f"{name}.{nm}", o, t, M[m], **kw)
    # the magazine inside shows: two soft ridges down the front, creases across them where the cloth has set
    rng = np.random.default_rng(50 + seed)
    cr = [(rng.uniform(0.12, 0.5) * h, rng.uniform(-0.5, 0.5), rng.uniform(2.6, 3.4)) for _ in range(2)]

    def relief(a, b):
        z = 1.1 * np.exp(-((np.abs(a) - 0.30 * w) / 6.0) ** 2)
        for v0, sl, am in cr:
            t = b - v0 - sl * a
            z = z - am * np.exp(-(t / 3.0) ** 2) + 0.55 * am * np.exp(-((t - 6.0) / 3.6) ** 2)
        return z
    lay("Front", [(-e + 1, 3), (e - 1, 3), (e - 1, vh + 8), (-e + 1, vh + 8)], 1.0, lay_mat, roll=0.8, corner=2, hfun=relief, drape=0, spacing=3.2)
    if low == "panel":
        lay("Lower", [(-e + 2, 6), (e - 2, 5), (e - 2, 0.25 * h), (-e + 2, 0.27 * h)], 1.8, lay_mat, crown=1.4, corner=3.0, noise=0.9, noise_mm=18,
            paint=paint and paint + "Low")
    elif low == "band":
        lay("Band", [(-e - 1, 0.20 * h), (e + 1, 0.18 * h), (e + 1, 0.18 * h + 17), (-e - 1, 0.20 * h + 17)], 2.0, "web_dark", roll=0.8, noise=0.6, noise_mm=16)
        lay("Lower", [(-e + 2, 5), (e - 2, 5), (e - 2, 0.15 * h), (-e + 2, 0.16 * h)], 1.4, lay_mat, crown=1.6, corner=3.0, noise=0.8)
    else:
        lay("Lower", [(-e + 3, 7), (e - 3, 8), (e - 3, 0.36 * h), (e - 14, 0.42 * h), (-e + 3, 0.40 * h)], 2.4, lay_mat, crown=2.2, corner=[4, 4, 5, 4, 3],
            noise=1.0, noise_mm=18, tape=3.0, tape_h=0.5)
    if tab in ("square", "strap"):
        ln = 34 if tab == "square" else 62
        lay("TabEnd", K.rect(-9.5, 9.5, vh - ln, vh + 8), 2.4, "web_olive", corner=1.0, roll=0.8, noise=0.5)
        lay("TabTack", K.rect(-9.5, 9.5, vh - ln + 1, vh - ln + 5), 0.8, "web_dark", roll=0.5, drape=0)
    hemp = [(a * (e + 2.0), vh + dz + tilt * a * e) for a, dz in HEMS[hem]]

    def fold(a, b):
        z = 1.6 * np.clip(1 - (b - vh) / 16, 0, 1) ** 2
        t = b - vh - (0.42 + 0.07 * (seed % 3)) * (h - vh) - (0.45 if seed % 2 else -0.55) * a
        z = z - 2.9 * np.exp(-(t / 3.0) ** 2) + 1.5 * np.exp(-((t - 6.0) / 3.6) ** 2)
        t = b - vh - 0.80 * (h - vh) - (-0.25 if seed % 2 else 0.35) * a
        return z - 2.0 * np.exp(-(t / 2.6) ** 2) * np.clip(0.5 + a / w, 0, 1)
    nc = len(hemp)
    lay("Flap", hemp + [(e + 2.5, h + d - 12), (-e - 2.5, h + d - 12)], 3.4, fm, roll=0.8, edge0=0.65,
        crown=0.2, crown_w=10, noise=1.0, noise_mm=17, corner=[1.2] * nc + [1, 1], tape=0.0, gap=1.0, under=3.2,
        paint=paint and paint + "Flap", hfun=fold, spacing=3.4, efun=lambda a, b: np.abs(b - (h - 0.6)) + 0.35)
    if hem == "torn":                 # the liner showing at the tear, loose threads
        lay("Liner", [(0.42 * e, vh - 3), (e - 1, vh - 2), (e - 1, vh + 12), (0.42 * e, vh + 10)], 1.0, "web_dark", roll=0.5, drape=0, raster=False)
    if tab == "square":
        lay("Tab", K.rect(-10.5, 10.5, vh - 13, vh + 14), 2.6, "web_olive", roll=1.0, corner=1.4, drape=2.5, tape=2.0, tape_h=0.4)
    elif tab == "strap":
        lay("Tab", K.rect(-9, 9, vh - 6, vh + 26), 2.4, "web_olive", roll=0.9, corner=1.2, drape=2.5)
        for q in (-14, -7):
            lay(f"Slide{q}", K.rect(-12.5, 12.5, vh + q - 1.4, vh + q + 1.4), 3.0, "metal", roll=1.3, corner=1, drape=1, spacing=3)
        for s in (-1, 1):
            lay(f"SlideS{s}", K.rect(*sorted((s * 12.8, s * 9.8)), vh - 15.4, vh - 5.6), 3.0, "metal", roll=1.3, corner=1, drape=1, spacing=3)
    elif tab == "clip":
        lay("Tab", K.rect(-9, 9, vh - 24, vh + 13), 2.4, "web_olive", roll=1.0, corner=1.4, drape=2.5)
        lay("Clip", [(-11, vh - 9), (11, vh - 9), (11, vh + 6), (6, vh + 10), (-6, vh + 10), (-11, vh + 6)], 4.6, "black", roll=1.6,
            edge0=0.4, corner=2.0, spacing=3, drape=0.5)
        lay("ClipIn", K.rect(-6.5, 6.5, vh - 5, vh + 3), 1.6, "metal", roll=0.8, spacing=3, drape=0)
        lay("Bar", K.rect(-7, 8, vh - 36, vh - 31), 1.6, "web_dark", roll=0.8, corner=1, drape=1, spacing=3)
    st = []
    for (a, b, m) in ((e - 6, vh + 9, "steel"), (-e + 7, 11, "steel")) if seed % 2 else ((-e + 6, vh + 8, "steel"), (e - 9, 9, "steel")):
        p, n = F.at(a, b, -0.3)
        st.append(G.cyl(f"{name}.Stud{len(st)}", coll, p[0], n[0], 1.7, 0.7, M[m], n=10, bevel_mm=0.3, dome=0.6))
    F.cavity(5.0, 5.0)
    return body, F, st


def build_pouches(F, coll, M):
    out = []

    def one(nm, u, top, size, rot, **kw):
        w, d, h = size
        vz = top - h / 2
        Mx = seat_on(F, u, vz, size, rot, gap=0.3)
        body, Fp, st = pouch(coll, nm, size, Mx, M, **kw)
        out.append((body, Fp, st, Mx))
        return Fp, (u, vz, w, h)
    # a flat dark pouch where the carbine's stock lies (drawn half hidden behind it)
    one("Carrier.Pouch.4", -70.0, POUCH_TOP - 6, (54.0, 13.0, 124.0), 2.5, seed=8, flap=0.36, hem="round", tab="none", low="band", lay_mat="pouch_grey", sag=1.0)
    occ = []
    # the first: grey flap torn at a corner under the hanging strap, a brown pocket below it
    F1, q = one("Carrier.Pouch.1", -9.0, POUCH_TOP - 3, (52.0, 34.0, 158.0), 1.5, seed=0, flap=0.55, hem="torn", tab="none", low="pocket", flap_mat="pouch_grey",
                sag=4.5, noise=1.3)
    occ.append(q)
    h = 158.0
    F1.layer("Carrier.Pouch.1.Hang", [(-19, 0.50 * h), (2, 0.48 * h), (4, h + 12), (-18, h + 12)], 2.4, M["web_dark"], roll=0.8, corner=1.0, spacing=3.5, drape=3, noise=1.2, noise_mm=26)
    F1.layer("Carrier.Pouch.1.HangHem", [(-19.5, 0.50 * h - 1), (2.5, 0.48 * h - 1), (2.8, 0.48 * h + 7), (-19.3, 0.50 * h + 7)], 1.8, M["web_dark"], roll=0.8, corner=1.0,
             spacing=3.5, drape=1)
    # the second: the tallest and squarest, a tab with a long tail
    occ.append(one("Carrier.Pouch.2", 54.5, POUCH_TOP + 1, (51.0, 38.0, 168.0), -0.8, seed=1, flap=0.44, hem="plain", tab="square", low="panel", paint="pouchA", tilt=0.02)[1])
    # the third: shorter, hanging askew, its flap cut at the corners, a buckle
    occ.append(one("Carrier.Pouch.3", 122.0, POUCH_TOP - 9, (47.0, 35.0, 152.0), -4.5, seed=2, flap=0.50, hem="cut", tab="clip", low="band", lay_mat="pouch_grey", paint="pouchB",
                   sag=3.5, tilt=-0.05)[1])
    uu, vv = np.meshgrid(F.us, F.vs)        # what the gaps show: the raster keeps the pouches as occluders for the cavity pass
    for u, vz, w, h in occ:
        m = (np.abs(uu - u) < w / 2) & (np.abs(vv - vz) < h / 2)
        F.H[m] = np.maximum(F.H[m], 30.0)
    return out


def strap_field(under, coll, name, x, sgn, c, phis, shift, halfw=48.0):
    """The surface over the shoulder under a strap as a Field: a across (+ outward from the neck), s along from the front."""
    da = np.arange(-halfw - 6, halfw + 6.1, 6.0)
    R = np.full((len(phis), len(da)), np.nan)
    for k, ph in enumerate(phis):
        dv = np.array([0.0, math.sin(ph), math.cos(ph)])
        for j, a in enumerate(da):
            cc = c + np.array([sgn * a + shift(ph), 0, 0])
            p, _n = under.hit(cc + dv * 350.0, -dv, 350.0)
            if p is not None:
                R[k, j] = float(np.dot(p - cc, dv))
    R = G.fill_nan(R)
    E = K.stiff_rows(R, da, 3.5)
    P = np.zeros((len(phis), len(da), 3))
    for k, ph in enumerate(phis):
        dv = np.array([0.0, math.sin(ph), math.cos(ph)])
        P[k] = c + np.outer(E[k], dv)
        P[k, :, 0] += sgn * da + shift(ph)
    mid = P[:, len(da) // 2]
    L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(mid, axis=0), axis=1))])
    ss, aa = np.arange(0, L[-1], 1.5), np.arange(-halfw - 3, halfw + 3.1, 1.5)
    Q = np.zeros((len(ss), len(da), 3))
    for j in range(len(da)):
        for q in range(3):
            Q[:, j, q] = np.interp(ss, L, P[:, j, q])
    S = np.zeros((len(ss), len(aa), 3))
    for k in range(len(ss)):
        for q in range(3):
            S[k, :, q] = np.interp(aa, da, Q[k, :, q])
    S = K.smooth(S, 2.0)
    N = np.cross(np.gradient(S, axis=1), np.gradient(S, axis=0))
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    if N[len(ss) // 2, len(aa) // 2, 2] < 0:
        N = -N
    return K.Field(aa, ss, S, K.smooth(N, 2.0), coll, name)


def build_straps(under, coll, M, notch_z, strap_x, rear_in, rear_top, conform=None):
    """Over each shoulder: the wide bound yoke lying on the shirt from the shell's shoulder to the rear bag, the padded
    strap on it, webbing down its middle with cross tabs, and the buckle at its top."""
    out = {}
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        x = sgn * strap_x
        c = np.array([x, 0.0, notch_z - 60.0])
        phis = np.radians(np.linspace(-100, 112, 107))

        def shift(ph, sgn=sgn):
            d = math.degrees(ph)
            return -sgn * rear_in * G.smoothstep(d, 15.0, 75.0) - sgn * 9.0 * (1 - G.smoothstep(d, -62.0, -20.0))
        F = strap_field(under, coll, f"Strap.{side}", x, sgn, c, phis, shift)
        mid = F.S[:, len(F.us) // 2]
        front = int(np.argmin(np.abs(mid[:, 2] - 1529.0) + 1e3 * (mid[:, 1] > 0)))
        pad0 = int(np.argmin(np.abs(mid[:, 2] - 1524.0) + 1e3 * (mid[:, 1] > 0)))
        rear = int(np.argmin(np.abs(mid[:, 2] - (rear_top - 34.0)) + 1e3 * (mid[:, 1] < 0)))
        s0, sp, s1 = F.vs[front], F.vs[pad0], F.vs[rear]

        gaps = None
        if conform is not None:
            W, rig, objs = conform
            try:
                gaps = K.posed_conform(F, W, rig, objs)
            except (OSError, KeyError) as e:        # no solved pose yet: the rest fit stands
                gaps = str(e)

        def lay(nm, o, t, m, **kw):
            return F.layer(f"Carrier.Strap.{side}.{nm}", o, t, M[m], **kw)
        lay("Yoke", [(-36, s0 + 2), (37, s0 - 2), (39, s0 + 40), (38, s1 - 40), (35, s1), (-35, s1), (-38, s1 - 40), (-38, s0 + 40)], 3.4,
            "shell2", roll=2.2, tape=5.0, tape_h=0.5, crown=0.8, noise=0.8, corner=8.0, spacing=5.0, drape=0, under=6.0)
        B = K.relaxed(F, coll, f"Pad.{side}")

        def lay(nm, o, t, m, **kw):            # noqa: F811
            return B.layer(f"Carrier.Strap.{side}.{nm}", o, t, M[m], **kw)
        lay("Pad", [(-31, sp), (24, sp - 2), (27, sp + 30), (27, s1 - 34), (24, s1 - 14), (-27, s1 - 14), (-32, s1 - 34), (-33, sp + 30)], 7.0,
            "pad", roll=2.6, edge0=0.2, crown=1.5, tape=5.0, tape_h=0.8, noise=1.0, corner=7.0, spacing=5.0, drape=2.0)
        lay("Web", K.rect(-21, 17, sp + 1, s1 - 6), 2.0, "web_olive", roll=0.8, spacing=5.0, drape=2.5)
        Lp = s1 - sp
        for k, (f, ln) in enumerate(((0.045, 10), (0.15, 26), (0.58, 14), (0.80, 14))):
            b = sp + f * Lp
            lay(f"Tab{k}", K.rect(-25 if k != 1 else -19, 21 if k != 1 else 16, b, b + ln), 2.6, "web_dark", roll=1.0, corner=1.0, spacing=3.5, drape=4.0,
                hfun=lambda a, bb, b=b, ln=ln: 1.4 * np.clip(1 - (bb - b) / ln, 0, 1))
        # the buckle on the crest of the shoulder: the same stacked metal, its first lip toward the front (drawn)
        b = sp + 0.29 * Lp
        adjuster(lay, b, b + 0.24 * Lp, 24.0, n=5, a0=-2.0, tan=False)
        F.cavity()
        B.cavity()
        out[side] = {"field": F, "bed": B, "posed_gap_before": gaps, "pad_top_z": round(float(F.S[..., 2].max())), "len": round(float(Lp))}
    return out


def join_groups(coll):
    """Merge the many sewn pieces into whole items (their weights, attributes and UV maps go with them)."""
    import bpy
    pre = ["Carrier.Pouch.1", "Carrier.Pouch.4", "Carrier.Pouch.2", "Carrier.Pouch.3", "Carrier.UtilPouch.L", "Carrier.Strap.L.Pad", "Carrier.Strap.R.Pad",
           "Carrier.Front.Ladder.L.Base", "Carrier.Front.Ladder.R.Base", "Carrier.Front.Panel", "Carrier.Front.Pocket", "Carrier.Front.PALS.1",
           "Carrier.Front.Buckle.Body", "Carrier.Front.Hook.Plate", "Carrier.Front.Cable"]
    fam = {"Carrier.Front.Ladder.L.Base": "Carrier.Front.Ladder.L.", "Carrier.Front.Ladder.R.Base": "Carrier.Front.Ladder.R.",
           "Carrier.Front.PALS.1": "Carrier.Front.PALS.", "Carrier.Front.Buckle.Body": "Carrier.Front.Buckle.",
           "Carrier.Front.Hook.Plate": "Carrier.Front.Hook.", "Carrier.Front.Cable": "Carrier.Front.Cable",
           "Carrier.Front.Panel": ("Carrier.Front.Panel.", "Carrier.Front.Stud."),
           "Carrier.Strap.L.Pad": "Carrier.Strap.L.", "Carrier.Strap.R.Pad": "Carrier.Strap.R."}
    for p in pre:
        root = bpy.data.objects.get(p)
        if root is None:
            continue
        f = fam.get(p, p + ".")
        kids = [o for o in coll.all_objects if o.name.startswith(f) and o is not root and not o.name.endswith(".Yoke")]
        if not kids:
            continue
        for o in [root] + kids:               # a bevel that only one of them has would spread to all: apply it first
            for m in list(o.modifiers):
                if m.type == "BEVEL":
                    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]):
                        bpy.ops.object.modifier_apply(modifier=m.name)
        with bpy.context.temp_override(active_object=root, object=root, selected_objects=[root] + kids, selected_editable_objects=[root] + kids):
            bpy.ops.object.join()
