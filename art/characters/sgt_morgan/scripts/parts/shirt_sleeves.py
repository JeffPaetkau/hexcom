"""The combat shirt's sleeves (2026-12-22, rebuilt; shirt.md section 14): each a tube of its own, set into the shell at the
armhole, cut close to the arm, with the drawing's folds modelled into it ON THE POSED ARM, where the elbow really is bent, and
carried back to the rest body through the inverse of the skinning, so the mesh stays a plain skinned sleeve in every pose.
(The cloth solver was tried first on this mesh: with spare cloth it buckled at the size of the mesh, an old man's skin, at
every stiffness; the big, sharp, slanting folds of the drawing had to be laid in by hand anyway.)

grid (side): rings along the arm (s, mm from the shoulder joint along a centre line rounded at the elbow) x columns round it
(theta, 0 at the back of the elbow, + toward the top and outside, 180 at the crook; the camera sees his left arm at 30..180,
his right at 50..180).
"""
import math

import numpy as np

import carrier_kit as CK
import common as C

NT = 136                      # columns
STEP = 2.8                    # mm between rings
KV, KU = 4.4 / STEP, NT / 80.0   # the blurs below were set in cells of a 4.4 mm x 80 column grid
S0 = -8.0                     # the armhole ring (mm along the arm from the joint)
CUT_T = 0.16                  # the shell keeps this much of the arm (arm parameter), then is cut across at ARMHOLE
ARMHOLE = 20.0                # mm along the arm: the shell's edge, lying over the sleeve's head
PLATES = {"L": 42.0, "R": 62.0}  # theta the arm plates face
FACE = {"L": -46.0, "R": 0.0}    # added to every theta below: how far the solved pose turned each arm from the one they were read in
# 2026-12-23: the turn is shared along the upper arm now (pose_solve.spread_twist), so its top is turned less than its foot: what is added
# to FACE there, by mm along the arm
FACE_BY_S = {"L": ((60.0, 190.0), (52.0, 0.0)), "R": ((0.0, 1.0), (0.0, 0.0))}


def face(side, s):
    return FACE[side] + np.interp(s, *FACE_BY_S[side])


PAD_AT = {"L": -62.0, "R": 0.0}  # theta of the elbow pad's middle (arm_plates.ELBOW_TURN reads it)
CUFF = 6.0                    # past the wrist joint
# ease over the skin (mm) by s (upper arm 339 mm long, wrist at about 600): close, as drawn; the folds are the solver's
EASE = [(-8, 2.5), (14, 5.0), (24, 8.5), (60, 8.0), (110, 7.0), (160, 5.0), (265, 5.0), (285, 8.5), (320, 10.0), (345, 10.0), (390, 9.0), (430, 6.0), (560, 5.0), (620, 5.0)]
# more cloth where the drawing's right upper arm has it (mm on EASE)
FULLER = {"L": [(0, 0.0), (600, 0.0)], "R": [(0, 0.0), (30, 5.0), (120, 7.0), (175, 3.0), (270, 3.0), (300, 0.0)]}
# the folds the drawing shows: ([(s, theta), ...], height mm, half width mm), the crest along the line, steeper on its lower side
FOLDS = {
    "L": [([(312, 172), (290, 118), (281, 62), (286, 20)], 9.0, 8.5), ([(334, 188), (306, 128), (296, 74), (302, 28)], 10.0, 9.0),
          ([(352, 176), (326, 130), (315, 84), (322, 40)], 8.0, 8.0), ([(300, 205), (322, 178), (340, 150)], 7.0, 7.0),
          ([(276, 150), (292, 176), (312, 206)], 6.0, 7.0), ([(366, 178), (346, 146), (338, 112)], 5.0, 6.0),
          ([(12, 176), (50, 158), (104, 152)], 5.5, 7.5), ([(10, 154), (46, 136), (90, 131)], 4.0, 7.0),
          ([(16, 198), (60, 182), (128, 172)], 6.0, 8.0), ([(24, 132), (70, 110), (118, 104)], 2.5, 7.0),
          ([(96, 176), (130, 140), (160, 108)], 4.0, 8.0), ([(120, 184), (150, 150), (170, 126)], 3.5, 7.0)],
    "R": [([(12, 193), (68, 187), (128, 178), (170, 171)], 11.0, 7.0), ([(8, 173), (58, 159), (114, 143), (160, 134)], 12.0, 8.0),      # falling steeply from the armpit and the
          ([(6, 151), (48, 135), (94, 117)], 9.0, 8.5), ([(36, 209), (98, 205), (162, 195)], 8.0, 6.0),                               # strap, fanning a little
          ([(64, 168), (104, 151), (140, 126)], 5.5, 5.0), ([(112, 194), (142, 178), (168, 157)], 6.0, 5.0),
          ([(292, 64), (282, 112), (286, 156), (300, 200)], 8.0, 8.0), ([(312, 74), (300, 118), (302, 160), (314, 204)], 9.0, 8.5),
          ([(334, 96), (322, 130), (322, 166), (330, 210)], 9.0, 8.0), ([(350, 120), (342, 150), (344, 186)], 7.0, 7.0),
          ([(278, 150), (294, 184), (300, 226)], 6.0, 7.0)],
}


def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def tab(T, s):
    a, b = zip(*T)
    return np.interp(s, a, b)


class Arm:
    """The centre line shoulder - elbow - wrist, its corner rounded over 60 mm each way, with a frame carried along it."""

    def __init__(self, side):
        sh, el, wr = (C.bone_mm(f"{b}.{side}") for b in ("upperarm01", "lowerarm01", "wrist"))
        self.sh, self.el, self.wr, self.side = sh, el, wr, side
        L1, L2 = np.linalg.norm(el - sh), np.linalg.norm(wr - el)
        d1, d2 = (el - sh) / L1, (wr - el) / L2
        self.L1, self.L2 = L1, L2
        r = 60.0
        t = np.linspace(0, 1, 60)[:, None]
        a, b = el - d1 * r, el + d2 * r
        P = np.concatenate([sh + d1 * np.linspace(-10, L1 - r - 1, 90)[:, None], (1 - t) ** 2 * a + 2 * t * (1 - t) * el + t * t * b,
                            el + d2 * np.linspace(r + 1, L2 + 30, 70)[:, None]])
        q = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]) - 10.0
        self.q, self.P = q, P
        self.length = float(np.interp(1.0, [0, 1], [0, q[-1]])) - 30.0
        self.bn = np.cross(d1, d2)
        self.bn /= np.linalg.norm(self.bn)                   # the hinge's axis: out of the bend's plane
        lat = np.array([1.0 if side == "L" else -1.0, 0, 0])
        if self.bn @ np.array([0.0, 0, 1]) * 1.0 + self.bn @ lat * 0.3 < 0:
            self.bn = -self.bn                               # toward the top / outside of the arm

    def at(self, s):
        s = np.asarray(s, float)
        c = np.column_stack([np.interp(s, self.q, self.P[:, k]) for k in range(3)])
        t = np.column_stack([np.interp(s + 4, self.q, self.P[:, k]) - np.interp(s - 4, self.q, self.P[:, k]) for k in range(3)])
        t /= np.linalg.norm(t, axis=1, keepdims=True)
        back = np.cross(self.bn, t)
        back /= np.linalg.norm(back, axis=1, keepdims=True)
        mid = 0.5 * (self.sh + self.wr)
        if (back[len(back) // 2] @ (self.el - mid)) < 0:
            back = -back
        return c, t, back, np.repeat(self.bn[None], len(s), 0)

    def coords(self, V):
        """(s, theta deg, radius) of rest points near the arm."""
        d2 = ((V[:, None, :] - self.P[None]) ** 2).sum(2)
        s = self.q[np.argmin(d2, axis=1)]
        c, _t, back, bn = self.at(s)
        r = V - c
        return s, np.degrees(np.arctan2((r * bn).sum(1), (r * back).sum(1))), np.linalg.norm(r, axis=1)


def smooth_grid(A, sv, su):
    """Gaussian blur of a (rows, columns[, k]) grid, columns wrapped; sigmas in cells."""
    def one(A, s, ax, wrap):
        if s <= 0:
            return A
        r = int(math.ceil(3 * s))
        k = np.exp(-0.5 * (np.arange(-r, r + 1) / s) ** 2)
        k /= k.sum()
        pad = [(0, 0)] * A.ndim
        pad[ax] = (r, r)
        B = np.pad(A, pad, mode="wrap" if wrap else "edge")
        return np.apply_along_axis(lambda m: np.convolve(m, k, mode="valid"), ax, B)
    return one(one(A, sv, 0, False), su, 1, True)


def tube(side, bd):
    """The smooth sleeve at rest: (Arm, s of the rings, theta of the columns, points rows x columns x 3)."""
    from mathutils import Vector
    arm = Arm(side)
    limb = C.weight_sum(bd, lambda n: n.startswith(("upperarm", "lowerarm", "wrist", "shoulder", "metacarpal")) and n.endswith(side))
    keep = bd["in_body"] & (limb > 0.35)
    bvh = C.bvh_from(bd["V"], [f for f in bd["F"] if keep[list(f)].all()])
    sv = np.arange(S0, arm.length + CUFF, STEP)
    th = np.linspace(-180, 180, NT, endpoint=False)
    c, t, back, bn = arm.at(sv)
    R = np.full((len(sv), NT), np.nan)
    a = np.radians(th)
    D = np.cos(a)[None, :, None] * back[:, None, :] + np.sin(a)[None, :, None] * bn[:, None, :]
    for j in range(len(sv)):
        for i in range(NT):
            h = bvh.ray_cast(Vector(c[j]), Vector(D[j, i]), 160.0)
            if h[0] is not None:
                R[j, i] = h[3]
    for j in range(len(sv)):                                 # columns that miss (the armpit's open side): from their neighbours
        m = np.isnan(R[j])
        if m.any() and not m.all():
            x = np.arange(NT)
            R[j, m] = np.interp(x[m], np.concatenate([x[~m] - NT, x[~m], x[~m] + NT]), np.tile(R[j, ~m], 3))
    # cloth spans hollows: 85 % of the way to each ring's convex hull
    for j in range(len(sv)):
        Q = np.column_stack([R[j] * np.cos(a), R[j] * np.sin(a)])
        H = C.hull2d(Q)
        E = np.roll(H, -1, axis=0) - H
        rr = []
        for i in range(NT):
            d = np.array([math.cos(a[i]), math.sin(a[i])])
            den = d[0] * E[:, 1] - d[1] * E[:, 0]
            with np.errstate(divide="ignore", invalid="ignore"):
                k = (H[:, 0] * E[:, 1] - H[:, 1] * E[:, 0]) / den
                w = (H[:, 0] * d[1] - H[:, 1] * d[0]) / den
            ok = (k > 0) & (w > -1e-6) & (w < 1 + 1e-6)
            rr.append(k[ok].min() if ok.any() else R[j, i])
        R[j] += 0.85 * (np.array(rr) - R[j])
    R = smooth_grid(R, 1.6 * KV, 1.4 * KU) + (tab(EASE, sv) + tab(FULLER[side], sv))[:, None]
    return arm, sv, th, c[:, None, :] + D * R[..., None]


def weights(bd, P, sigma=17.0, blur=True):
    """Skin weights as a smooth function of position (a Gaussian mean of the arm's skin), then blurred over the grid; the
    crook's cloth is shared by both segments over a longer band than the skin's."""
    side_limb = C.weight_sum(bd, lambda n: n.startswith(("upperarm", "lowerarm", "wrist", "shoulder", "clavicle", "spine")))
    keep = np.nonzero(bd["in_body"] & (side_limb > 0.2))[0]
    X = bd["V"][keep]
    names = [n for n, w in bd["groups"].items() if n.startswith(("upperarm", "lowerarm", "wrist", "shoulder", "clavicle", "spine", "breast"))
             and np.asarray(w)[keep].max() > 1e-3]
    W0 = np.column_stack([np.asarray(bd["groups"][n])[keep] for n in names])
    Q = P.reshape(-1, 3)
    out = np.zeros((len(Q), len(names)))
    for i in range(0, len(Q), 400):
        d2 = ((Q[i:i + 400, None, :] - X[None]) ** 2).sum(2)
        k = np.exp(-(d2 - d2.min(1, keepdims=True)) / (2 * sigma ** 2))
        out[i:i + 400] = k @ W0
    W = out.reshape(P.shape[0], P.shape[1], -1)
    if blur:
        W = smooth_grid(W, 3.0 * KV, 2.0 * KU)
    return names, W / W.sum(2, keepdims=True)


def pose_mats(rig, names):
    rw = np.array(rig.matrix_world)
    M = []
    for n in names:
        pb = rig.pose.bones[n]
        M.append(rw @ np.array(pb.matrix) @ np.linalg.inv(np.array(pb.bone.matrix_local)) @ np.linalg.inv(rw))
    M = np.array(M)
    M[:, :3, 3] *= 1000.0
    return M


def faces(nr, nt):
    return [(j * nt + i, j * nt + (i + 1) % nt, (j + 1) * nt + (i + 1) % nt, (j + 1) * nt + i) for j in range(nr - 1) for i in range(nt)]


def normals(g):
    n = np.cross(np.roll(g, -1, axis=1) - np.roll(g, 1, axis=1), np.gradient(g, axis=0))
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    return -n if float((n * (g - g.mean(1, keepdims=True))).sum()) < 0 else n


SHARP = {"L": (0.80, 0.52), "R": (0.80, 0.66)}     # the drawn folds' height and width against the numbers in FOLDS (read as soft rolls at first)


def authored(side, sv, th, g):
    """Height (mm) of the folds over the grid: the drawn ones, smaller ones between them running the same way, and fine creases."""
    import softgear as SG
    r = np.linalg.norm(g - g.mean(1, keepdims=True), axis=2).mean(1)
    S = sv[:, None] * np.ones(len(th))
    Y0 = np.ones(len(sv))[:, None] * th[None]
    H = np.zeros(S.shape)
    rng = np.random.default_rng(11 if side == "L" else 23)
    todo = [([(s, a + float(face(side, s))) for s, a in q], h * SHARP[side][0], w * SHARP[side][1], 1.0) for q, h, w in FOLDS[side]]
    for _ in range(20 if side == "L" else 7):                                      # the small ones: along the arm above the wrap, round the bend below
        if rng.uniform() < 0.55:
            s0, t0 = rng.uniform(8, 110), rng.uniform(60, 230)
            t0 += float(face(side, s0))
            q = [(s0, t0), (s0 + rng.uniform(20, 50), t0 + rng.uniform(-22, 6)), (s0 + rng.uniform(55, 80), t0 + rng.uniform(-34, 4))]
            todo.append((q, rng.uniform(1.2, 2.6), rng.uniform(2.2, 3.6), 1.0))
        else:
            s0, t0 = rng.uniform(280, 385), rng.uniform(40, 190) + FACE[side]
            sl = rng.uniform(-0.35, 0.10) * (1 if t0 - FACE[side] > 100 else -1)
            ln = rng.uniform(26, 60)
            q = [(s0, t0), (s0 + sl * ln * 0.5 + rng.uniform(-3, 3), t0 + ln * 0.5), (s0 + sl * ln, t0 + ln)]
            todo.append((q, rng.uniform(1.2, 2.6), rng.uniform(2.2, 3.6), 1.0))
    for q, h, w, _k in todo:
        q = np.array(q, float)
        rr = float(np.interp(q[:, 0].mean(), sv, r)) * math.pi / 180
        t0 = q[:, 1].mean()
        c = CK.spline(np.column_stack([q[:, 0], (q[:, 1] - t0) * rr]), 3.0)
        T = ((Y0 - t0 + 180) % 360 - 180) * rr
        d = np.gradient(c, axis=0)
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        dx, dy = S[..., None] - c[:, 0], T[..., None] - c[:, 1]
        k = np.argmin(dx ** 2 + dy ** 2, axis=2)
        j = np.indices(k.shape)
        dx, dy = dx[j[0], j[1], k], dy[j[0], j[1], k]
        f = k / (len(c) - 1)
        over = dx * d[k, 0] + dy * d[k, 1]                   # past an end
        n = -dx * d[k, 1] + dy * d[k, 0]
        lower = np.where((d[k, 1] * -1.0) * np.sign(n) > 0, 1.0, -1.0) if abs(q[-1, 0] - q[0, 0]) < 45 else np.sign(n)
        ends = ss(-0.05, 0.28, f) * (1 - ss(0.72, 1.05, f)) * np.exp(-(over / 8.0) ** 2)
        x = np.abs(n) / (w * np.where(lower > 0, 0.72, 1.2))
        # a pinched crest, and hard under its steep side a narrow dark crease; the far side runs out flat
        H += h * ends * (np.exp(-1.35 * x ** 1.15) - np.where(lower > 0, 0.85, 0.12) * np.exp(-0.5 * ((x - 2.1) / 0.55) ** 2))
    free = (1 - ss(150, 172, sv) * (1 - ss(262, 276, sv))) * (1 - ss(424, 450, sv))
    P = np.column_stack([(S * 0.55).ravel(), (np.cos(np.radians(Y0)) * r[:, None]).ravel(), (np.sin(np.radians(Y0)) * r[:, None]).ravel()])
    # crumpling: ridged noise, sharp on the crests, stretched the way the cloth hangs
    for wl, amp, sd, an in ((52.0, 2.4, 9, (0.8, 1.2)), (40.0, -2.6, 33, (0.6, 1.3)), (18.0, -0.7, 47, (0.8, 1.2))):      # < 0: creases pressed in
        q = SG.fbm(P * [an[0], an[1], an[1]], wl, sd).reshape(S.shape)
        amp *= 1.0 if side == "L" else 0.45
        H += amp * (0.30 - np.minimum(np.abs(q) * 2.6, 1.0) ** 0.8)
    H += 0.6 * SG.fbm(P, 11.0, 5).reshape(S.shape)
    pad = ss(*((0.5, 0.75) if side == "L" else (0.22, 0.5)), np.cos(np.radians(th - PAD_AT[side])))[None] * (ss(282, 298, sv) * (1 - ss(408, 424, sv)))[:, None]
    H *= 1 - 0.92 * pad                                      # flat under the elbow pad (arm_plates.build_elbow)
    H *= (0.12 + 0.88 * free)[:, None] * ss(16, 42, sv)[:, None]
    return H


def build(side, bd, body, rig, folds=True):
    """One sleeve. Returns a dict: V (rest mm), F, W (names, weights), and per vertex s, th, relief (mm above the smooth
    sleeve, + a crest)."""
    arm, sv, th, P = tube(side, bd)
    nr = len(sv)
    names, W = weights(bd, P)
    w = W.reshape(-1, len(names))
    X = P.reshape(-1, 3)
    F = faces(nr, NT)
    s, tt = np.repeat(sv, NT), np.tile(th, nr)
    C.rest_pose(rig)
    C.apply_hero_pose(rig)
    M = np.einsum("ij,jkl->ikl", w, pose_mats(rig, names))
    Xp = np.einsum("ikl,il->ik", M[:, :3, :3], X) + M[:, :3, 3]
    G0 = Xp.reshape(nr, NT, 3)                              # the collapsed crook opened a little
    k = (ss(255, 300, sv) * (1 - ss(390, 430, sv)))[:, None, None]
    G1 = G0 * (1 - k) + smooth_grid(G0, 5.0 * KV, 2.0 * KU) * k
    H = authored(side, sv, th, G1) if folds else np.zeros(G1.shape[:2])
    # under the plates on the outside of the upper arm the cloth lies flat
    flat = ss(0.30, 0.80, np.cos(np.radians(th[None] - PLATES[side] - face(side, sv)[:, None])))
    H *= 1 - 0.75 * flat * (1 - ss(262, 282, sv))[:, None]
    g = G1 + normals(G1) * H[..., None]
    V0, F0 = body_posed(body)
    g = C.push_out(g.reshape(-1, 3), C.bvh_from(V0, F0), 2.2, iters=2)
    Xq = g
    g = Xq.reshape(nr, NT, 3)
    relief = (H - smooth_grid(H, 2.2 * KV, 2.0 * KU)).ravel()      # only what stands out within about 10 mm: a narrow crest, a narrow hollow
    n0 = np.cross(g[2, 1] - g[2, 0], g[3, 0] - g[2, 0])
    if n0 @ (g[2, 0] - g[2].mean(0)) < 0:
        F = [f[::-1] for f in F]
    Mi = np.linalg.inv(M)
    V = np.einsum("ikl,il->ik", Mi[:, :3, :3], Xq) + Mi[:, :3, 3]
    C.rest_pose(rig)
    return {"V": V, "F": F, "names": names, "W": w, "s": s, "th": tt, "relief": relief, "arm": arm, "rest_smooth": X, "posed": Xq}


_posed = {}


def body_posed(body):
    if "b" not in _posed:
        V, F = C.evaluated_world_mm(body, disable=())
        bdm = len(body.data.vertices)
        _posed["b"] = (V, [tuple(f) for f in F])
    return _posed["b"]


# seams (s, theta) per side, read off the drawing, as lines through points
def _turn(s, tilt, at, t0=-180, t1=180):
    return [(s + tilt * math.cos(math.radians(t - at)), t) for t in np.linspace(t0, t1, 25)]


SEAMS = {
    "L": [[(-5, 168), (60, 170), (165, 168), (262, 166), (300, 160), (345, 150), (420, 140), (470, 136)], _turn(350, 9, -30), _turn(372, 9, -30),
          _turn(408, 6, 40), [(10, 112), (40, 102), (110, 100), (170, 100)], _turn(66, 3, 100, 101, 168)],
    "R": [[(-5, 214), (60, 212), (165, 205), (262, 200), (300, 196), (345, 190), (420, 180), (470, 176)], _turn(350, 9, -30), _turn(372, 9, -30),
          _turn(408, 6, 40), [(74, 112), (62, 140), (66, 170), (80, 206)]],
}


def seam_field(side, s, th, r):
    """Signed distance (mm) to the nearest seam and the distance along it, for the shader's groove, lap and stitches."""
    best, along = np.full(len(s), 20.0), np.zeros(len(s))
    for q in SEAMS[side]:
        q = np.array(q, float)
        q[:, 1] += face(side, q[:, 0])
        full = q[-1, 1] - q[0, 1] > 350
        c = CK.resample(q * [1.0, 1.0], 2.0)
        L = np.concatenate([[0], np.cumsum(np.hypot(np.diff(c[:, 0]), np.radians(np.diff(c[:, 1])) * 58.0))])
        d = np.full(len(s), 20.0)
        a = np.zeros(len(s))
        for i in range(0, len(s), 2000):
            j = slice(i, i + 2000)
            dt = np.radians((th[j, None] - c[None, :, 1] + 180) % 360 - 180) * r[j, None]
            ds = s[j, None] - c[None, :, 0]
            e = np.hypot(dt, ds)
            k = np.argmin(e, axis=1)
            m = np.arange(len(k))
            k0, k1 = np.maximum(k - 1, 0), np.minimum(k + 1, len(c) - 1)
            tx, ty = c[k1, 0] - c[k0, 0], np.radians(c[k1, 1] - c[k0, 1]) * r[j]
            ln = np.maximum(np.hypot(tx, ty), 1e-6)
            sg = (ds[m, k] * ty - dt[m, k] * tx) / ln
            al = (ds[m, k] * tx + dt[m, k] * ty) / ln
            past = ((k == 0) & (al < 0)) | ((k == len(c) - 1) & (al > 0))
            d[j] = np.where(past & (not full), np.sign(sg + 1e-9) * e[m, k], sg)
            a[j] = L[k] + al
        near = np.abs(d) < np.abs(best)
        best, along = np.where(near, d, best), np.where(near, a, along)
    return np.clip(best, -20, 20), along


def armpits(shell, body, rig, n0, clear=2.5):
    """The chest's cloth under the arms (rest |x| > 115, z 1290-1480, vertices below n0) moved out of the skin in the hero
    pose, where the raised arm folds the skin through it, and carried back to rest. Call after the weights are final."""
    me = shell.data
    R = np.array([tuple(v.co) for v in me.vertices][:n0]) * 1000.0
    idx = np.nonzero((np.abs(R[:, 0]) > 115) & (R[:, 2] > 1290) & (R[:, 2] < 1480))[0]
    names = [g.name for g in shell.vertex_groups]
    W = np.zeros((len(idx), len(names)))
    for k, i in enumerate(idx):
        for e in me.vertices[int(i)].groups:
            W[k, e.group] = e.weight
    keep = [j for j, n in enumerate(names) if n in rig.pose.bones and W[:, j].any()]
    W = W[:, keep] / np.maximum(W[:, keep].sum(1, keepdims=True), 1e-9)
    C.rest_pose(rig)
    C.apply_hero_pose(rig)
    M = np.einsum("ij,jkl->ikl", W, pose_mats(rig, [names[j] for j in keep]))
    V0, F0 = body_posed(body)
    C.rest_pose(rig)
    P = np.einsum("ikl,il->ik", M[:, :3, :3], R[idx]) + M[:, :3, 3]
    Q = C.push_out(P, C.bvh_from(V0, F0), clear, iters=4)
    mv = np.linalg.norm(Q - P, axis=1)
    Q = P + (Q - P) * np.minimum(1.0, 30.0 / np.maximum(mv, 1e-6))[:, None]
    Mi = np.linalg.inv(M)
    X = np.einsum("ikl,il->ik", Mi[:, :3, :3], Q) + Mi[:, :3, 3]
    for k, i in enumerate(idx):
        if mv[k] > 0.05:
            me.vertices[int(i)].co = X[k] / 1000.0
    me.update()
    return {"moved": int((mv > 0.05).sum()), "max_mm": round(float(mv.max()), 1)}


def finish(shell, sleeves, mats):
    """After common.bind: the sleeves' own smooth weights, their material and the shader's attributes on Shirt.Shell."""
    import bpy
    me = shell.data
    n = len(me.vertices)
    at = {k: np.zeros(n, np.float32) for k in ("relief", "al")}
    at["seam"] = np.full(n, 20.0, np.float32)
    for sl in sleeves:
        i0, m = sl["at"], len(sl["V"])
        idx = np.arange(i0, i0 + m)
        for g in shell.vertex_groups:
            g.remove(idx.tolist())
        W = np.where(sl["W"] < 0.003, 0, sl["W"])
        W = np.round(W / W.sum(1, keepdims=True), 3)
        for j, nm in enumerate(sl["names"]):
            if not (W[:, j] > 0).any():
                continue
            g = shell.vertex_groups.get(nm) or shell.vertex_groups.new(name=nm)
            for val in np.unique(W[W[:, j] > 0, j]):
                g.add(idx[W[:, j] == val].tolist(), float(val), "REPLACE")
        r = np.linalg.norm(sl["rest_smooth"] - sl["arm"].at(sl["s"])[0], axis=1)
        sl["r"] = r
        at["relief"][idx] = sl["relief"] - np.median(sl["relief"])
        at["seam"][idx], at["al"][idx] = seam_field(sl["arm"].side, sl["s"], sl["th"], r)
    for k, v in at.items():
        a = me.attributes.get(k) or me.attributes.new(k, "FLOAT", "POINT")
        a.data.foreach_set("value", v)
    mt = bpy.data.materials.get("Shirt.Mat.Sleeve") or bpy.data.materials.new("Shirt.Mat.Sleeve")
    mats.sleeve(mt, albedo="#232327", worn="#5d5d60", dirt="#050506", crest=0.40, at=(0.9, 2.8))
    me.materials.append(mt)
    z = np.zeros(len(me.polygons) * 3)
    me.polygons.foreach_get("center", z)
    z = z.reshape(-1, 3)
    # his right arm stands in the shade of the still's lamps where the drawing lights it: the same cloth, dustier
    mr = bpy.data.materials.get("Shirt.Mat.SleeveR") or bpy.data.materials.new("Shirt.Mat.SleeveR")
    mats.sleeve(mr, albedo="#2a2928", worn="#625f5b", dirt="#060606", crest=0.40, at=(0.9, 2.8), crum=0.35)
    me.materials.append(mr)
    me.polygons.foreach_set("material_index", np.where((z[:, 2] < 1.20) & (np.abs(z[:, 0]) < 0.24), 0, np.where(z[:, 0] < -0.10, 2, 1)).astype(np.int32))     # the shoulders are the sleeves' cloth
    me.update()


def uv(shell, sleeves):
    """UV.Real (metres) of the sleeves: round the arm x along it, one seam at the back."""
    me = shell.data
    lay = me.uv_layers.get("UV.Real") or me.uv_layers.new(name="UV.Real")
    q = np.zeros(len(me.loops) * 2, np.float32)
    lay.data.foreach_get("uv", q)
    q = q.reshape(-1, 2)
    li = np.zeros(len(me.loops), int)
    me.loops.foreach_get("vertex_index", li)
    lp = np.arange(len(me.loops))
    for k, sl in enumerate(sleeves):
        i0, m = sl["at"], len(sl["V"])
        sel = lp[(li >= i0) & (li < i0 + m)]
        v = li[sel] - i0
        th = sl["th"][v].copy()
        # quads: four loops a face; the closing column goes past 180
        f = th.reshape(-1, 4)
        f[(f.max(1) - f.min(1)) > 180] = np.where(f[(f.max(1) - f.min(1)) > 180] < 0, f[(f.max(1) - f.min(1)) > 180] + 360, f[(f.max(1) - f.min(1)) > 180])
        q[sel, 0] = np.radians(f.ravel()) * 0.060 + 1.3 * k
        q[sel, 1] = sl["s"][v] / 1000.0
    lay.data.foreach_set("uv", q.ravel())
