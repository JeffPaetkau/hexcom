"""The scarf and the bunched waist of the shirt (2026-12-22, for the still; shirt.md section 15): closed tubes of cloth modelled on
the POSED man from the reference's own camera, then carried back to the rest body through the inverse of the skinning, as
the sleeves are. Edges and folds are typed in as pixels of ref/reference_full.png (1672 x 941); move things here.

A Tube is a grid: columns round an upright axis (phi degrees, 0 the front, + his left), rows along the cloth. folds() raises
ridges (and presses creases, height < 0) along lines drawn in those pixels, on the side the camera sees.
"""
import math

import numpy as np

import carrier_kit as CK
import common as C
import shirt_sleeves as SLV
from shirt_sleeves import ss, smooth_grid


class Shot:
    """The hero camera's frame as plain numbers: project(posed mm) -> pixels of the reference, at(px, py, y) -> the point on that
    pixel's ray at world depth y (mm; the camera looks along +y)."""

    def __init__(self, sc=None):
        import bpy
        from eval import camera
        sc = sc or bpy.context.scene
        keep = sc.camera
        camera.hero_camera(sc, dof=False)
        r = sc.render
        old = (r.resolution_x, r.resolution_y, r.resolution_percentage)
        r.resolution_x, r.resolution_y, r.resolution_percentage = 1672, 941, 100
        bpy.context.view_layer.update()
        cam = sc.camera
        PM = np.array(cam.calc_matrix_camera(bpy.context.evaluated_depsgraph_get(), x=1672, y=941))
        W = np.array(cam.matrix_world)
        self.M = PM @ np.linalg.inv(W)
        self.pos = W[:3, 3] * 1000.0
        self.inv = np.linalg.inv(self.M)
        r.resolution_x, r.resolution_y, r.resolution_percentage = old
        if keep is not None:
            sc.camera = keep

    def project(self, X):
        X = np.asarray(X, float).reshape(-1, 3) / 1000.0
        h = np.column_stack([X, np.ones(len(X))]) @ self.M.T
        return np.column_stack([(h[:, 0] / h[:, 3] * 0.5 + 0.5) * 1672, (0.5 - h[:, 1] / h[:, 3] * 0.5) * 941])

    def at(self, px, py, y):
        q = self.inv @ np.array([px / 1672 * 2 - 1, 1 - py / 941 * 2, 0.5, 1.0])
        p = q[:3] / q[3] * 1000.0
        d = p - self.pos
        return self.pos + d * (y - self.pos[1]) / d[1]


def around(tab, phi):
    """A table [(phi, value), ...] over -180..180 read at phi, smooth and periodic."""
    a, b = (np.array(v, float) for v in zip(*tab))
    a, b = np.concatenate([a - 360, a, a + 360]), np.concatenate([b, b, b])
    k = np.concatenate([[True], np.diff(a) > 1e-6])
    a, b = a[k], b[k]
    f = np.interp(np.arange(-540, 541, 2.0), a, b)
    g = np.exp(-0.5 * (np.arange(-8, 9) / 3.0) ** 2)
    f = np.convolve(np.pad(f, 8, mode="edge"), g / g.sum(), mode="valid")
    return np.interp(phi, np.arange(-540, 541, 2.0), f)


def grid_normals(P):
    n = np.cross(np.roll(P, -1, axis=1) - np.roll(P, 1, axis=1), np.gradient(P, axis=0))
    return n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)


def folds(P, N, shot, lines, seen=None):
    """Height (mm) over the grid P from lines [([(px, py), ...], height mm, half width mm[, lean])]: distance is measured on the
    cloth, from the nearest camera-facing point under each pixel. lean > 0: the lower side steeper."""
    nr, nc = P.shape[:2]
    q = shot.project(P).reshape(nr, nc, 2)
    to = shot.pos - P
    to /= np.linalg.norm(to, axis=2, keepdims=True)
    face = (N * to).sum(2) > 0.05
    if seen is not None:
        face &= seen
    H = np.zeros((nr, nc))
    X = P.reshape(-1, 3)
    for ln in lines:
        pts, h, w = ln[:3]
        lean = ln[3] if len(ln) > 3 else 0.35
        c2 = CK.spline(np.array(pts, float), 1.0)
        c3, dn = [], []
        for u in c2:
            d = np.where(face, np.hypot(q[..., 0] - u[0], q[..., 1] - u[1]), 1e9)
            k = np.argpartition(d.ravel(), 3)[:4]
            wt = 1.0 / (d.ravel()[k] + 0.2)
            c3.append((X[k] * wt[:, None]).sum(0) / wt.sum())
        c3 = CK.smooth(np.array(c3)[:, None, :], 2.0)[:, 0]
        t = np.gradient(c3, axis=0)
        t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
        best, arg = np.full(len(X), 1e9), np.zeros(len(X), int)
        for i in range(0, len(X), 4000):
            d2 = ((X[i:i + 4000, None, :] - c3[None]) ** 2).sum(2)
            arg[i:i + 4000] = d2.argmin(1)
            best[i:i + 4000] = np.sqrt(d2.min(1))
        f = arg / max(len(c3) - 1, 1)
        rel = X - c3[arg]
        low = np.where(rel[:, 2] < 0, 1.0 - lean, 1.0 + 0.5 * lean)
        ends = ss(-0.02, 0.18, f) * (1 - ss(0.82, 1.02, f))
        over = np.abs((rel * t[arg]).sum(1))
        end_cap = np.where((arg == 0) | (arg == len(c3) - 1), np.exp(-(over / (1.2 * w)) ** 2), 1.0)
        x = best / (w * low)
        s = 1.0 if h > 0 else 1.25                                   # creases are sharper than ridges
        H += (h * (np.maximum(ends, 0.25 * end_cap)) * end_cap * np.exp(-1.1 * (x * s) ** (1.7 if h > 0 else 1.2))).reshape(nr, nc)
    return H


def skin_weights(bd, P, prefixes, sigma=24.0, box=None):
    """Smooth weights for grid points at rest or posed-near-rest: a Gaussian mean of the body's skin."""
    V = bd["V"]
    keep = bd["in_body"].copy()
    if box is not None:
        keep &= (V[:, 2] > box[0]) & (V[:, 2] < box[1]) & (np.abs(V[:, 0]) < box[2])
    X = V[keep]
    names = [n for n, w in bd["groups"].items() if n.startswith(prefixes) and np.asarray(w)[keep].max() > 1e-3]
    W0 = np.column_stack([np.asarray(bd["groups"][n])[keep] for n in names])
    Q = P.reshape(-1, 3)
    W = np.zeros((len(Q), len(names)))
    for i in range(0, len(Q), 400):
        d2 = ((Q[i:i + 400, None, :] - X[None]) ** 2).sum(2)
        W[i:i + 400] = np.exp(-(d2 - d2.min(1, keepdims=True)) / (2 * sigma ** 2)) @ W0
    W = W.reshape(P.shape[0], P.shape[1], -1)
    W = smooth_grid(W, 2.0, 3.0)
    return names, W / np.maximum(W.sum(2, keepdims=True), 1e-9)


def to_rest(P, bd, rig, prefixes, box):
    """The posed grid P carried back to rest by smooth weights (found by iterating: weights live at rest). Leaves the rig at rest."""
    C.rest_pose(rig)
    C.apply_hero_pose(rig)
    R = None
    X = P.copy()
    for _ in range(4):
        names, W = skin_weights(bd, X, prefixes, box=box)
        if R is None:
            mats = {}
        for n in names:
            if n not in mats:
                mats[n] = SLV.pose_mats(rig, [n])[0]
        M = np.einsum("abj,jkl->abkl", W, np.array([mats[n] for n in names]))
        Mi = np.linalg.inv(M)
        X = np.einsum("abkl,abl->abk", Mi[..., :3, :3], P) + Mi[..., :3, 3]
        R = X
    # exactly: the last weights with their own inverse
    names, W = skin_weights(bd, R, prefixes, box=box)
    M = np.einsum("abj,jkl->abkl", W, np.array([mats.setdefault(n, SLV.pose_mats(rig, [n])[0]) for n in names]))
    Mi = np.linalg.inv(M)
    R = np.einsum("abkl,abl->abk", Mi[..., :3, :3], P) + Mi[..., :3, 3]
    C.rest_pose(rig)
    return R, names, W.reshape(-1, len(names))


# ---------------------------------------------------------------- the scarf

AXIS = ((1440, -86, 110), (1500, -82, 78), (1560, -79, 45), (1600, -77, 24), (1660, -74, -6))       # z, x, y of the neck's middle, posed
# the rolled top edge: where it runs, from the reference (behind his neck a guess)
RIM_Z = [(-180, 1652), (-150, 1656), (-120, 1650), (-95, 1628), (-70, 1606), (-45, 1585), (-22, 1570), (0, 1565), (22, 1578), (45, 1604),
         (68, 1632), (90, 1650), (120, 1658), (150, 1655)]
RIM_R = [(-180, 74), (-120, 74), (-90, 78), (-60, 86), (-30, 93), (0, 95), (25, 94), (45, 91), (70, 86), (90, 83), (120, 78)]
ROLL_R = [(-180, 100), (-120, 104), (-90, 104), (-60, 112), (-30, 119), (0, 124), (30, 126), (60, 122), (90, 116), (120, 108)]     # the roll's outer reach
LOW_R = [(-180, 104), (-90, 112), (-60, 124), (-30, 138), (0, 146), (30, 142), (60, 130), (90, 120), (120, 110)]
END_R = [(-180, 100), (-120, 112), (-90, 122), (-60, 138), (-30, 160), (0, 170), (30, 162), (60, 140), (90, 124), (120, 110)]
END_Z = [(-180, 1560), (-120, 1572), (-90, 1562), (-60, 1520), (-30, 1474), (0, 1462), (30, 1474), (60, 1524), (90, 1572), (120, 1580)]
SCARF = [   # ridges and creases as drawn, left to right in the picture
    ([(754, 156), (764, 165), (780, 170), (800, 171), (818, 165), (833, 154), (846, 142), (854, 133)], 17, 12, 0.6),
    ([(757, 168), (770, 177), (787, 181), (806, 180), (824, 171), (838, 159), (852, 145)], -27, 6),
    ([(762, 176), (777, 185), (796, 189), (815, 183), (831, 172), (846, 158)], 18, 9, 0.6),
    ([(766, 186), (782, 193), (800, 195), (818, 189), (834, 178), (850, 163)], -23, 5.5),
    ([(772, 194), (790, 201), (808, 199), (824, 191), (840, 179)], 15, 8, 0.55),
    ([(776, 200), (793, 206), (813, 203), (833, 189)], -16, 5), ([(842, 139), (826, 154), (806, 163), (786, 165)], -8, 4),
    ([(756, 150), (760, 163), (766, 178), (773, 193)], -9, 3.6), ([(763, 150), (767, 163), (774, 177)], 7, 5), ([(772, 156), (776, 165), (786, 174)], -5, 3),
    ([(812, 163), (806, 171), (795, 177)], -4.5, 3), ([(837, 145), (828, 156), (817, 163)], -5, 3), ([(790, 162), (785, 168), (776, 171)], 4, 4),
    ([(850, 150), (838, 164), (826, 178), (814, 190)], -7, 3.4), ([(854, 154), (843, 167), (831, 182)], 6, 5),
    ([(771, 171), (780, 178), (792, 183)], 3.5, 3.4), ([(805, 184), (816, 178), (827, 169)], 4, 3.6), ([(786, 186), (798, 189), (810, 185)], -3, 3),
    ([(846, 138), (840, 150), (832, 158)], 3.5, 4), ([(778, 188), (786, 195), (796, 200)], -5, 3),
]


def axis(z):
    a = np.array(AXIS, float)
    return np.interp(z, a[:, 0], a[:, 1]), np.interp(z, a[:, 0], a[:, 2])


def scarf(shot, skin, under, over, nc=176, step=3.2):
    """The posed scarf: (points rows x nc x 3, relief, rim distance mm per row). From inside the neck up over the rolled edge and
    down to where it goes under the carrier. skin, under: BVHs it must stay outside of; over: BVHs it must stay inside of."""
    from mathutils import Vector
    phi = np.linspace(-180, 180, nc, endpoint=False)
    zt, ri, ro, lo, er, ez = (around(t, phi) for t in (RIM_Z, RIM_R, ROLL_R, LOW_R, END_R, END_Z))
    cols, dist = [], None
    n_in, n_out = 14, 58
    for i, p in enumerate(phi):
        h = max(zt[i] - ez[i], 40.0)
        key = np.array([(ri[i] + 1, zt[i] - 42), (ri[i] - 1, zt[i] - 14), (ri[i] + 1, zt[i] - 3), (ri[i] + 7, zt[i] + 2.5), (ri[i] + 14, zt[i] - 1),
                        (0.55 * ro[i] + 0.45 * (ri[i] + 14), zt[i] - 0.10 * h), (ro[i], zt[i] - 0.32 * h), (0.5 * (ro[i] + lo[i]), zt[i] - 0.56 * h), (lo[i], zt[i] - 0.78 * h), (er[i], ez[i])])
        c = CK.spline(key, 1.0)
        L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))])
        k = int(np.argmax(c[:, 1]))
        s = np.concatenate([np.linspace(0, L[k], n_in, endpoint=False), np.linspace(L[k], L[-1], n_out)])
        r, z = np.interp(s, L, c[:, 0]), np.interp(s, L, c[:, 1])
        ax, ay = axis(z)
        a = math.radians(p)
        cols.append(np.column_stack([ax + r * math.sin(a), ay - r * math.cos(a), z]))
    P = np.stack(cols, axis=1)
    P = smooth_grid(P, 0.8, 1.5)
    out = np.arange(len(P)) >= n_in

    def fit(P):
        N = grid_normals(P)
        cen = P.mean(1, keepdims=True)
        if ((N * (P - cen))[n_in + 10:]).sum() < 0:
            N = -N
        return N
    N = fit(P)
    H = 1.3 * folds(P, N, shot, SCARF, seen=np.repeat(out[:, None], nc, 1))
    import softgear as SG
    X = P.reshape(-1, 3)
    H += 2.6 * SG.fbm(X * [1, 1, 1.6], 46.0, 4).reshape(H.shape) + 1.1 * SG.fbm(X, 17.0, 6).reshape(H.shape)
    H += 3.4 * (0.4 - np.minimum(np.abs(SG.fbm(X * [0.7, 0.7, 1.7], 30.0, 12)) * 1.7, 1.2)).reshape(H.shape)      # small sharp creases
    v = np.linspace(0, 1, len(P) - n_in)
    ramp = np.concatenate([np.zeros(n_in), ss(0.03, 0.16, v)])
    H *= ramp[:, None]
    H = smooth_grid(H, 0.6, 0.6)
    Q = P + N * H[..., None]
    # outside the neck and the shirt, inside the carrier: along level rays from the neck's middle, the corrections spread
    # smoothly (pushed vertex by vertex the cloth tore)
    ax, ay = axis(Q[..., 2])
    d = np.stack([Q[..., 0] - ax, Q[..., 1] - ay], axis=2)
    r = np.linalg.norm(d, axis=2)
    d /= np.maximum(r, 1e-6)[..., None]
    lo_, hi_ = np.zeros(r.shape), np.full(r.shape, 1e9)
    for j in range(len(Q)):
        for i in range(nc):
            o, dv = Vector((ax[j, i], ay[j, i], Q[j, i, 2])), Vector((d[j, i, 0], d[j, i, 1], 0))
            for b, clear in [(b, 3.5) for b in skin] + [(b, 3.5) for b in under]:
                h = b.ray_cast(o, dv, 260.0)
                if h[0] is not None and h[3] < r[j, i] + 45:
                    lo_[j, i] = max(lo_[j, i], h[3] + clear)
            for b in over:
                h = b.ray_cast(o, dv, 260.0)
                if h[0] is not None and j > n_in + 6:
                    hi_[j, i] = min(hi_[j, i], h[3] - 5.0)

    def spread(A):
        B = smooth_grid(np.maximum.reduce([np.roll(np.pad(A, ((2, 2), (0, 0)), mode="edge"), (a, b), (0, 1))[2:-2] for a in (-2, 0, 2) for b in (-2, 0, 2)]), 2.0, 2.0)
        return np.maximum(B, smooth_grid(A, 1.0, 1.0))
    r2 = r - spread(np.maximum(r - hi_, 0))
    r2 = r2 + spread(np.maximum(lo_ - r2, 0))
    Q[..., 0], Q[..., 1] = ax + d[..., 0] * r2, ay + d[..., 1] * r2
    rim = np.concatenate([-np.linspace(42, 0, n_in, endpoint=False), np.cumsum(np.concatenate([[0], np.linalg.norm(np.diff(P[n_in:], axis=0), axis=2).mean(1)]))])
    return Q, H - 0.6 * smooth_grid(H, 6.0, 6.0), rim, phi


# ---------------------------------------------------------------- the waist

WAIST = [   # the drawn cloth between the carrier's hem and the belt, right of the rifle
    ([(806, 349), (822, 346), (842, 348), (862, 345), (880, 341)], 7, 9, 0.3), ([(808, 357), (826, 355), (848, 357), (868, 353), (882, 349)], -6, 5),
    ([(812, 364), (832, 361), (854, 364), (872, 361), (884, 357)], 7, 8, 0.4), ([(820, 371), (842, 370), (862, 372), (880, 368)], -6, 5),
    ([(824, 379), (846, 377), (866, 379), (882, 375)], 6, 8, 0.3), ([(872, 338), (868, 352), (874, 366), (870, 380)], 6, 6),
    ([(866, 340), (861, 354), (866, 370)], -4, 4), ([(846, 342), (850, 356), (845, 372)], 3, 5), ([(830, 344), (827, 356), (832, 370)], -3, 3),
    ([(815, 343), (818, 354)], 2.5, 4), ([(858, 358), (848, 366), (838, 370)], 3, 4),
    ([(700, 352), (720, 349), (742, 352), (764, 349)], 6, 8), ([(704, 362), (728, 360), (752, 363)], -5, 5), ([(708, 371), (732, 369), (758, 372)], 6, 8),
]


def waist(shot, shirt, z0, z1, nc=200, step=3.6):
    """The bunched cloth round the waist, posed, just outside the shirt from z0 (in the belt) to z1 (under the carrier)."""
    from mathutils import Vector
    zs = np.arange(z0, z1 + step, step)
    phi = np.linspace(-180, 180, nc, endpoint=False)
    V = np.array([(-60.0, 175.0)])
    R = np.full((len(zs), nc), np.nan)
    cx, cy = V[0]
    for j, z in enumerate(zs):
        for i, p in enumerate(phi):
            a = math.radians(p)
            h = shirt.ray_cast(Vector((cx, cy, z)), Vector((math.sin(a), -math.cos(a), 0)), 260.0)     # from inside: not the arms
            if h[0] is not None:
                R[j, i] = h[3]
    x = np.arange(nc)
    for j in range(len(zs)):
        m = np.isnan(R[j])
        if m.any() and not m.all():
            R[j, m] = np.interp(x[m], np.concatenate([x[~m] - nc, x[~m], x[~m] + nc]), np.tile(R[j, ~m], 3))
    R = smooth_grid(R, 3.0, 3.0)
    v = (zs - z0) / (z1 - z0)
    R = R + (4.0 + 12.0 * np.sin(np.pi * np.clip(v, 0, 1)) ** 0.7)[:, None]
    a = np.radians(phi)
    P = np.stack([cx + R * np.sin(a), cy - R * np.cos(a), np.repeat(zs[:, None], nc, 1)], axis=2)
    N = grid_normals(P)
    if (N * (P - P.mean(1, keepdims=True))).sum() < 0:
        N = -N
    H = folds(P, N, shot, WAIST + [([(x + 4, y + 24) for x, y in q[0]], *q[1:]) for q in WAIST])
    import softgear as SG
    X = P.reshape(-1, 3)
    H += 3.2 * SG.fbm(X * [0.6, 0.6, 1.8], 40.0, 14).reshape(H.shape) + 1.3 * SG.fbm(X * [0.8, 0.8, 1.4], 15.0, 16).reshape(H.shape)
    H *= (ss(0.0, 0.08, v) * (1 - ss(0.94, 1.0, v)))[:, None]
    return P + N * H[..., None], H - 0.5 * smooth_grid(H, 5.0, 5.0), phi, zs


# ---------------------------------------------------------------- built into Part.Shirt

def build(coll, bd, body, rig, shell, mats):
    """Shirt.Gaiter (the scarf) and Shirt.Waist, fitted in the hero pose to the skin, the shell, the head's scan and the carrier
    (their caches, when they are there), carried to rest and skinned. Returns (scarf, waist)."""
    import os
    import bpy
    shot = Shot()

    def load(part):
        return C.load_part(part, rig) if os.path.exists(os.path.join(C.PARTS_DIR, f"{part}.blend")) else None
    car, head = load("carrier"), load("head")
    C.rest_pose(rig)
    C.apply_hero_pose(rig)

    def tree(obs):
        Vs, Fs, n = [], [], 0
        for o in obs:
            V, F = C.evaluated_world_mm(o, disable=())
            Vs.append(V)
            Fs += [tuple(i + n for i in f) for f in F]
            n += len(V)
        return C.bvh_from(np.concatenate(Vs), Fs) if Vs else None
    skins = [tree([body])] + ([tree([bpy.data.objects["Head.Skin"]])] if head and "Head.Skin" in bpy.data.objects else [])
    under = tree([shell])
    over = tree([o for o in (car.all_objects if car else []) if o.type == "MESH" and o.name.startswith(("Carrier.Front", "Carrier.Strap"))])
    Ps, rs, rim, phi = scarf(shot, skins, [under], [over] if over else [])
    Pw, rw, phw, zs = waist(shot, under, 1068.0, 1200.0)
    for c in (car, head):
        for o in list(c.all_objects) if c else []:
            bpy.data.objects.remove(o, do_unlink=True)
        if c:
            bpy.data.collections.remove(c)
    out = []
    for nm, P, rel, fn, pre, box in (("Shirt.Gaiter", Ps, rs, mats.fleece, ("neck", "spine", "clavicle", "shoulder", "head"), (1380.0, 1720.0, 230.0)),
                                     ("Shirt.Waist", Pw, rw, lambda m: mats.sleeve(m, albedo="#56504c", worn="#a39a90", dirt="#0c0b0b"), ("spine", "pelvis", "root", "upperleg", "breast"), (900.0, 1330.0, 260.0))):
        R, names, W = to_rest(P, bd, rig, pre, box)
        nr, nc = P.shape[:2]
        F = SLV.faces(nr, nc)
        f = F[(nr // 2) * nc]
        X = P.reshape(-1, 3)
        if np.cross(X[f[1]] - X[f[0]], X[f[3]] - X[f[0]]) @ (X[f[0]] - P[nr // 2].mean(0)) < 0:
            F = [q[::-1] for q in F]
        mt = bpy.data.materials.get("Shirt.Mat." + nm.split(".")[1]) or bpy.data.materials.new("Shirt.Mat." + nm.split(".")[1])
        fn(mt)
        ob = C.mesh_object(nm, R.reshape(-1, 3), F, coll, mat=mt)
        me = ob.data
        v = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=2).mean(1))])
        far = np.full(nr * nc, 20.0)
        for k, val in (("relief", rel.ravel()), ("seam", far), ("al", np.zeros(nr * nc)), ("rim", np.repeat(rim, nc) if nm.endswith("Gaiter") else far)):
            me.attributes.new(k, "FLOAT", "POINT").data.foreach_set("value", np.asarray(val, np.float32))
        li = np.zeros(len(me.loops), int)
        me.loops.foreach_get("vertex_index", li)
        r = float(np.linalg.norm(P - P.mean(1, keepdims=True), axis=2).mean())
        u = (li % nc) / nc * 2 * math.pi * r / 1000.0
        q = u.reshape(-1, 4)
        big = (q.max(1) - q.min(1)) > math.pi * r / 1000.0
        q[big] = np.where(q[big] < math.pi * r / 1000.0, q[big] + 2 * math.pi * r / 1000.0, q[big])
        me.uv_layers.new(name="UV.Real").data.foreach_set("uv", np.column_stack([q.ravel(), v[li // nc] / 1000.0]).astype(np.float32).ravel())
        import arm_plates as AP
        AP.apply_weights(ob, rig, names, W)
        C.subsurf(ob, 1)
        out.append(ob)
    return out
