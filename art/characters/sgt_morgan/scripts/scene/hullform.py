"""The dropship's form, traced (numpy only): rings read off the reference in pixels, put in depth by the plane each ring lies in.

The ship is a long body whose nose points to the viewer's left and away: its axis is yawed YAW degrees, tail nearer. Its frames are raked
RAKE degrees (their tops lean toward the nose), which is what the drawn frames show. A traced ring lies in one such plane, so the ray of each
traced pixel meets it at one point: the picture gives the cross-section, and it comes out as a rounded bilge under a flatter upper side.
Only the widest point W of each ring needs a depth of its own, from the ship's plan (half breadth narrowing to a blunt nose).

  $SGT_PYIMG scripts/scene/hullform.py          prints each ring: distance in from the full breadth, height
"""
import math, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import layout as LY
CAM = LY.CAM
YAW, RAKE, HALF = 33.0, 21.0, 2.35
#        top (sky line)  deck edge    shoulder     upper        WATERLINE    lower        bilge        turn         keel        plan inset of W
RINGS = [((975, 376), (975, 381), (975, 388), (976, 405), (979, 424), (991, 447), (1006, 474), (1021, 497), (1040, 515), 2.20),
         ((1002, 351), (1000, 357), (998, 366), (1003, 392), (1011, 418), (1022, 449), (1037, 484), (1050, 507), (1070, 524), 1.86),
         ((1033, 320), (1029, 332), (1023, 349), (1034, 382), (1047, 414), (1061, 452), (1077, 491), (1091, 515), (1108, 533), 1.50),
         ((1060, 306), (1054, 319), (1047, 336), (1053, 378), (1065, 420), (1082, 460), (1101, 496), (1117, 521), (1141, 550), 1.15),
         ((1095, 289), (1089, 303), (1083, 321), (1089, 370), (1102, 420), (1120, 460), (1142, 499), (1163, 528), (1195, 572), .74),
         ((1130, 276), (1126, 292), (1121, 313), (1129, 364), (1143, 421), (1161, 461), (1185, 501), (1207, 531), (1245, 580), .42),
         ((1200, 243), (1200, 267), (1201, 299), (1212, 356), (1228, 421), (1246, 466), (1268, 503), (1292, 527), (1338, 556), .10),
         ((1318, 207), (1322, 234), (1328, 276), (1346, 352), (1372, 446), (1385, 482), (1402, 513), (1424, 531), (1470, 548), 0.0),
         ((1362, 198), (1366, 227), (1373, 270), (1394, 352), (1420, 447), (1431, 482), (1444, 513), (1464, 530), (1508, 545), 0.0),
         ((1462, 187), (1466, 218), (1472, 264), (1494, 352), (1518, 446), (1528, 482), (1540, 512), (1558, 528), (1598, 541), 0.0),
         ((1622, 178), (1625, 209), (1630, 256), (1650, 350), (1676, 445), (1686, 481), (1698, 511), (1714, 526), (1750, 537), 0.0)]
TAIL = ((2.3, .0, 1.0), (4.4, .12, .97), (6.0, .55, .88), (7.0, 1.15, .70))              # beyond the frame: metres aft of the last traced ring, inset, height scale about mid height
W_LEVEL, BAY = 4, (9, 10)                                                             # the open bay lies between these rings
FULL = (6.05, 14.05)                                                                  # the full-breadth line passes here (behind the ramp's head)
_c, _s = math.cos(math.radians(YAW)), math.sin(math.radians(YAW)); AX = np.array([_c, -_s, 0.0]); IN = np.array([_s, _c, 0.0])     # nose to tail; into the ship
_r = math.radians(RAKE); RN = AX * math.cos(_r) + np.array([0, 0, 1.0]) * math.sin(_r)     # normal of the ring planes: up goes toward the nose


def ray(x, y): o, d = CAM.ray([(x, y)]); return o[0], d[0]


def meet(x, y, p, n): o, d = ray(x, y); return o + d * (np.dot(np.asarray(p) - o, n) / np.dot(d, n))


def control():
    """Control points (ring, 11 levels, 3) of the near side, crown and keel centre lines included, the tail continued past the frame."""
    C = []
    for r in RINGS:
        w = meet(*r[W_LEVEL], np.array([*FULL, 0]) + IN * r[-1], IN); q = [meet(x, y, w, RN) for x, y in r[:-1]]
        C.append([p if inset(p) < HALF - .06 else meet(x, y, np.array([*FULL, 0]) + IN * (HALF - .06), IN) for p, (x, y) in zip(q, r[:-1])])
    sec = [np.array([(np.dot(p - c[W_LEVEL], AX), inset(p), p[2]) for p in c]) for c in C]; ref = (sec[-2] + sec[-3]) / 2      # near the frame's edge the rays run along the ring planes: keep the last good section
    w = C[-1][W_LEVEL]; base = np.array([*FULL, 0]); s0 = np.dot(w - base, AX)
    def ring(s, ins, k): h = ref[:, 2]; m = 2.6; return [base + AX * (s + a * k) + IN * min(ins + (HALF - ins) / HALF * i, HALF - .06) + np.array([0, 0, m + (z - m) * k]) for a, i, z in ref]
    C[-1] = ring(s0, 0, 1.0); C += [ring(s0 + d, i, k) for d, i, k in TAIL]
    out = []
    for c in C: t, k = c[0], c[-1]; gt, gk = HALF - inset(t), HALF - inset(k); up = np.array([0, 0, 1.0]); out.append([t + IN * gt + up * .01 * gt, *c, k + IN * gk - up * .02 * gk])
    return np.array(out)


def inset(p): return float(np.dot(np.asarray(p)[:2] - np.array(FULL), IN[:2]))


def spline(P, n):
    """Centripetal Catmull-Rom through P (k, ...) sampled at n parameters; returns samples and the parameter of each control point (0..1)."""
    P = np.asarray(P, float); k = len(P); d = np.sqrt(np.linalg.norm((P[1:] - P[:-1]).reshape(k - 1, -1), axis=1)) + 1e-9; t = np.r_[0, np.cumsum(d)]
    m = np.empty_like(P); m[1:-1] = [(P[i + 1] - P[i]) / d[i] * d[i - 1] / (d[i] + d[i - 1]) + (P[i] - P[i - 1]) / d[i - 1] * d[i] / (d[i] + d[i - 1]) for i in range(1, k - 1)]; m[0], m[-1] = (P[1] - P[0]) / d[0], (P[-1] - P[-2]) / d[-1]
    u = np.asarray(n, float) * t[-1] if hasattr(n, "__len__") else np.linspace(0, t[-1], n); i = np.clip(np.searchsorted(t, u, "right") - 1, 0, k - 2); h = d[i]; s = (u - t[i]) / h; sh = (len(u),) + (1,) * (P.ndim - 1); s, h = s.reshape(sh), h.reshape(sh)
    return (2 * s ** 3 - 3 * s ** 2 + 1) * P[i] + (s ** 3 - 2 * s ** 2 + s) * h * m[i] + (-2 * s ** 3 + 3 * s ** 2) * P[i + 1] + (s ** 3 - s ** 2) * h * m[i + 1], t / t[-1]


def outline():
    """The traced lines for drawing over a picture: name -> pixels."""
    lv = lambda j: [r[j] for r in RINGS]
    return {"top": lv(0), "shoulder": lv(2), "waterline": lv(4), "bilge": lv(6), "belly": lv(8), "nose": [RINGS[0][j] for j in range(9)]}


if __name__ == "__main__":
    np.set_printoptions(precision=2, suppress=True, linewidth=200); C = control()
    print("yaw", YAW, "rake", RAKE); print("inset from full breadth (0 = widest, %.2f = centre line), then height" % HALF)
    for r, c in zip(RINGS + [((), (), (), (), "tail")] * 9, C): print(r[4], np.array([inset(p) for p in c]), c[:, 2], "Y", c[5][1].round(1))
