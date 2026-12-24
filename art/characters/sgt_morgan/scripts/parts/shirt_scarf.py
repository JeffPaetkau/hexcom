"""The scarf (neck gaiter) as simulated cloth, 2026-12-24 (shirt.md section 23): a knitted tube folded over at the top, with more cloth in it
than the place it fills, let go between his neck, his shirt and the carrier's straps. The creases drawn in ref/reference_full.png are
pressed in first (LINES), so that it buckles where the drawing does.

  "$SGT_BLENDER" -b --python scripts/parts/shirt_scarf.py -- [--head head] [--shirt shirt] [--part shirt] [--from grid.npz]
      cache/parts/{shirt,head,carrier}.blend -> the posed grid -> Shirt.Gaiter replaced, cache/parts/<part>.blend

shirt.py calls build() at its end, so a rebuilt shirt always has this scarf. Run this file alone (about a minute) when only the scarf, the
head's neck or the carrier's straps have changed. It may be run on its own result again. SGT_HEAD_PART or --head: another head cache.

Sleeves, body and waist of the shirt are taken over untouched. Millimetres; the hero pose; phi 0 = his front, + his left.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
for _p in (HERE, os.path.dirname(HERE)):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import carrier_kit as CK  # noqa: E402
import common as C  # noqa: E402
import shirt_sleeves as SLV  # noqa: E402
import shirt_wraps as WR  # noqa: E402
from shirt_sleeves import smooth_grid, ss  # noqa: E402

NC, N_IN, N_OUT = 176, 16, 58
BEND = 60.0                               # stiffness of the settling cloth
FINE, SAG = (0.30, 0.62), (0.08, 0.25)    # how much of its movement is taken, front and back: the creases, and the sinking as a whole
AXIS = np.array([(1440, -86, 95), (1500, -83, 55), (1540, -81, 20), (1570, -80, -2), (1600, -78, -6), (1660, -72, -22)], float)   # z, x, y: the neck's middle
# rolled edge: height; gap between cloth and neck (it stands open, as drawn; with less than 23 at phi 45 the jaw comes through at 40 degrees left); how thick the roll is
RIM_Z = [(-180, 1649), (-150, 1649), (-120, 1641), (-95, 1623), (-70, 1601), (-45, 1578), (-25, 1558), (-8, 1552), (8, 1557), (22, 1573), (35, 1588), (45, 1601), (68, 1633), (90, 1646), (120, 1654), (150, 1653)]
GAP = [(-180, 6), (-140, 10), (-90, 19), (-60, 19), (-30, 15), (0, 12), (20, 14), (45, 23), (65, 22), (90, 19), (130, 9)]
ROLL = [(-180, 17), (-90, 21), (-40, 23), (0, 23), (50, 22), (90, 20)]
# the outer cloth: how far its belly stands off the neck, and where it ends on the shirt (distance from the axis)
BELLY = [(-180, 28), (-120, 28), (-90, 29), (-60, 29), (-30, 30), (0, 32), (30, 31), (60, 31), (90, 34), (120, 32)]
END_R = [(-180, 82), (-150, 93), (-120, 97), (-90, 99), (-60, 118), (-30, 142), (0, 152), (30, 148), (60, 130), (90, 108), (120, 98), (150, 93)]
# what is drawn: (pixels of the reference), height mm, half width mm, lean (> 0: steeper below)
LINES = [
    ([(764, 167), (774, 174), (787, 177), (800, 172), (811, 161), (821, 150), (834, 141), (848, 131)], 19, 8.5, 0.6),      # the long diagonal ridge
    ([(767, 168), (778, 172), (790, 171), (802, 165), (811, 156), (817, 150)], -15, 7),                                    # hollow above it
    ([(786, 183), (799, 179), (810, 170), (820, 161), (833, 154), (845, 145), (853, 137)], -21, 5),                         # the crease under it
    ([(792, 189), (806, 181), (816, 172), (827, 164), (840, 157), (851, 148)], 15, 7.5, 0.55),
    ([(806, 189), (817, 178), (829, 169), (840, 162)], -14, 5),
    ([(812, 192), (822, 183), (832, 174)], 6, 6),
    ([(763, 167), (764, 175), (769, 184), (773, 194)], -18, 4),                                                              # the edge that falls from the pinch
    ([(768, 172), (772, 181), (780, 188), (792, 190)], 8, 8),
    # the edge is a roll of its own: a crease follows it 12 mm down, and the roll above the crease stands proud
    ([(766, 160), (775, 165), (786, 167), (798, 164.5), (809, 159), (820, 152), (832, 144), (843, 135)], -9, 3.6), ([(757, 150), (761, 157), (767, 163)], -6, 3.6),
    ([(754, 151), (759, 160), (763, 167)], -11, 4), ([(770, 162), (763, 167)], -10, 3.5), ([(752, 160), (755, 169), (761, 177)], 8, 7),
]
# where the drawing does not look: (phi, share of the way from the edge to the foot), the same numbers after
ROUND = [
    ([(58, .52), (85, .40), (115, .36), (150, .44), (178, .40)], 12, 9, 0.55), ([(75, .62), (105, .56), (140, .64), (170, .60)], -12, 5.5),
    ([(80, .80), (112, .74), (140, .82), (172, .78), (200, .84)], 10, 9, 0.5), ([(100, .24), (130, .22), (158, .27), (185, .20)], -9, 5),
    ([(160, .52), (190, .44), (215, .40), (238, .48), (262, .42), (285, .46)], 12, 9, 0.55), ([(182, .62), (210, .60), (232, .68), (256, .60), (278, .66)], -12, 5.5),
    ([(205, .84), (232, .86), (258, .78), (282, .84)], 10, 9, 0.5), ([(200, .26), (224, .20), (246, .28), (270, .22), (292, .30)], -9, 5),
    ([(140, .30), (152, .46), (170, .54)], -7, 4.5), ([(228, .30), (240, .44), (236, .60)], -7, 4.5), ([(262, .18), (270, .34), (290, .42)], 5, 6),
]


def middle(z):
    return np.interp(z, AXIS[:, 0], AXIS[:, 1]), np.interp(z, AXIS[:, 0], AXIS[:, 2])


class Place:
    """The posed things the cloth lies between, as BVHs and as (points, triangles)."""

    def __init__(self, head, body, shell, carrier):
        self.parts = {"head": head, "body": body, "shell": shell, "carrier": carrier}
        self.t = {k: C.bvh_from(v[0], [tuple(f) for f in v[1]]) for k, v in self.parts.items()}

    def out(self, keys, p, z, reach=300.0, at=None):
        """First hit from the axis outward; the furthest of the parts named (the wall the cloth must stay outside of)."""
        from mathutils import Vector
        x, y = middle(z) if at is None else at
        a = math.radians(p)
        r = [h[3] for h in (self.t[k].ray_cast(Vector((x, y, z)), Vector((math.sin(a), -math.cos(a), 0)), reach) for k in keys) if h[0] is not None]
        return r

    def floor(self, p, r, z0):
        """Height of the shirt (or the skin) under the place at distance r from the axis (taken at z 1540)."""
        from mathutils import Vector
        x, y = middle(1540.0)
        a = math.radians(p)
        hs = [self.t[k].ray_cast(Vector((x + r * math.sin(a), y - r * math.cos(a), z0)), Vector((0, 0, -1)), 400.0) for k in ("shell", "head", "body")]
        return max([h[0][2] for h in hs if h[0] is not None], default=1450.0)


def smooth_ring(v, s):
    return smooth_grid(np.repeat(np.asarray(v, float)[None], 3, 0), 0.01, s)[1]


def placed(pl):
    """The tube as it is put on him, smooth: (P rows x NC x 3, first outer row). Rows: up inside along the neck, over the roll, down outside."""
    phi = np.linspace(-180, 180, NC, endpoint=False)
    zt, gap, roll, belly, er, = (smooth_ring(WR.around(t, phi), 2.0) for t in (RIM_Z, GAP, ROLL, BELLY, END_R))
    neck = np.zeros(NC)
    for i, p in enumerate(phi):
        r = [q for z in np.arange(zt[i] - 16, zt[i] + 3, 3.0) for q in pl.out(("head",), p, z, at=middle(zt[i] - 12)) if q < 112]
        neck[i] = max(r) if r else np.nan
    ok = ~np.isnan(neck)
    neck = np.interp(phi, phi[ok], neck[ok], period=360)
    neck = np.maximum(neck, smooth_ring(neck, 3.0))
    neck = smooth_ring(neck, 2.0)
    ez = np.array([pl.floor(p, er[i], zt[i] - 5) for i, p in enumerate(phi)])
    ez = smooth_ring(ez, 3.0) + 2.5
    ri = neck + gap
    n_in, n_out = N_IN, N_OUT
    cols = []
    for i, p in enumerate(phi):
        ro, zr, a = ri[i] + roll[i], zt[i], math.radians(p)
        h = zr - ez[i]
        rb = max(neck[i] + gap[i] + belly[i], ro + 2)
        key = np.array([(neck[i] + 1, zr - 42), (neck[i] + 0.8 * gap[i], zr - 16), (ri[i] + 0.12 * roll[i], zr - 4), (ri[i] + 0.5 * roll[i], zr), (ri[i] + 0.88 * roll[i], zr - 4),
                        (0.4 * rb + 0.6 * ro, zr - 0.25 * h), (rb, zr - 0.52 * h), (0.5 * (rb + max(er[i], rb)), zr - 0.78 * h), (er[i], ez[i])])
        c = CK.spline(key, 1.0)
        L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))])
        k = int(np.argmax(c[:, 1]))
        s = np.concatenate([np.linspace(0, L[k], n_in, endpoint=False), np.linspace(L[k], L[-1], n_out)])
        r, z = np.interp(s, L, c[:, 0]), np.interp(s, L, c[:, 1])
        # the axis leans: near the rim the ring's own middle, further down the one at the shirt
        ax, ay = middle(zr - 12)
        bx, by = middle(1540.0)
        w = ss(0.15, 1.0, (zr - z) / max(h, 1.0)) * (np.arange(len(z)) >= n_in)
        ax, ay = ax * (1 - w) + bx * w, ay * (1 - w) + by * w
        cols.append(np.column_stack([ax + r * math.sin(a), ay - r * math.cos(a), z]))
    P = smooth_grid(np.stack(cols, axis=1), 0.8, 1.5)
    return P, n_in, phi


def ridge(P, c3, h, w, lean=0.3):
    """Height over the grid P along the curve c3 (mm, on the cloth): a ridge, or a sharper crease for h < 0; its ends run out."""
    c3 = CK.smooth(CK.spline(np.asarray(c3, float), 2.0)[:, None, :], 2.0)[:, 0]
    X = P.reshape(-1, 3)
    best, arg = np.empty(len(X)), np.empty(len(X), int)
    for i in range(0, len(X), 4000):
        d2 = ((X[i:i + 4000, None, :] - c3[None]) ** 2).sum(2)
        arg[i:i + 4000] = d2.argmin(1)
        best[i:i + 4000] = np.sqrt(d2.min(1))
    f = arg / max(len(c3) - 1, 1)
    side = np.where((X - c3[arg])[:, 2] < 0, 1 - lean, 1 + 0.6 * lean)
    run = 0.25 + 0.75 * ss(0.0, 0.22, f) * (1 - ss(0.78, 1.0, f))
    x = best / (w * side * (0.75 + 0.25 * run))
    return (h * run * np.exp(-1.1 * (x * (1.0 if h > 0 else 1.2)) ** (1.8 if h > 0 else 1.25))).reshape(P.shape[:2])


def on_cloth(P, n_in, phi, shot, pts, drawn):
    """A typed line as points on the cloth: from pixels (the side the camera sees) or from (phi, share)."""
    if not drawn:
        i = np.array([((p + 180) % 360) / 360 * P.shape[1] for p, _ in pts]).round().astype(int) % P.shape[1]
        return P[[int(round(n_in + v * (len(P) - 1 - n_in))) for _, v in pts], i]
    N = outward(P, n_in)
    q = shot.project(P).reshape(*P.shape[:2], 2)
    face = ((N * (shot.pos - P)).sum(2) > 0) & (np.arange(len(P)) >= n_in)[:, None]
    out = []
    for u in CK.spline(np.array(pts, float), 2.0):
        d = np.where(face, np.hypot(q[..., 0] - u[0], q[..., 1] - u[1]), 1e9).ravel()
        k = np.argpartition(d, 3)[:4]
        wt = 1 / (d[k] + 0.2)
        out.append((P.reshape(-1, 3)[k] * wt[:, None]).sum(0) / wt.sum())
    return np.array(out)[::4]


def outward(P, n_in):
    N = WR.grid_normals(P)
    return -N if (N * (P - P.mean(1, keepdims=True)))[n_in + 10:].sum() < 0 else N


def authored(pl, shot, seed=3):
    """The scarf with its folds modelled: (Q, n_in, phi). Ridges stand out and hang a little over what is below them."""
    import softgear as SG
    P, n_in, phi = placed(pl)
    N = outward(P, n_in)
    H = np.zeros(P.shape[:2])
    for tab, drawn in ((LINES, True), (ROUND, False)):
        for ln in tab:
            H += ridge(P, on_cloth(P, n_in, phi, shot, ln[0], drawn), *ln[1:])
    X = P.reshape(-1, 3)
    H += 2.4 * SG.fbm(X * [1, 1, 1.5], 48.0, seed).reshape(H.shape) + 0.7 * SG.fbm(X * [1, 1, 1.4], 18.0, seed + 1).reshape(H.shape)
    v = np.concatenate([np.zeros(n_in), np.linspace(0, 1, len(P) - n_in)])
    H = smooth_grid(H * (ss(0.03, 0.18, v) * (1 - ss(0.93, 1.0, v)))[:, None], 0.8, 0.8)
    H = np.where(H > 0, 19 * np.tanh(H / 19), 20 * np.tanh(H / 20))
    # the roll itself is not even: it swells and thins along the edge
    lump = 1.6 * SG.fbm(X, 38.0, seed + 2).reshape(H.shape) * np.exp(-((np.arange(len(P)) - n_in - 2) / 5.0) ** 2)[:, None]
    Q = P + N * (H + lump)[..., None] + np.array([0, 0, -0.48]) * smooth_grid(np.maximum(H, 0), 1, 1)[..., None]
    return between(Q, pl, n_in), n_in, phi


def between(Q, pl, n_in, clear=3.0):
    """Kept outside the neck and the shirt and inside the carrier, along level rays; the corrections spread smoothly."""
    ax, ay = middle(Q[..., 2])
    d = np.stack([Q[..., 0] - ax, Q[..., 1] - ay], axis=2)
    r = np.linalg.norm(d, axis=2)
    d /= np.maximum(r, 1e-6)[..., None]
    phi = np.degrees(np.arctan2(d[..., 0], -d[..., 1]))
    lo, hi = np.zeros(r.shape), np.full(r.shape, 1e9)
    for j in range(len(Q)):
        for i in range(Q.shape[1]):
            a = [q for q in pl.out(("head", "shell") if Q[j, i, 2] > 1570 else ("head", "body", "shell"), phi[j, i], Q[j, i, 2]) if q < r[j, i] + 25]
            lo[j, i] = max(a) + clear if a else 0
            if j > n_in + 4:
                hi[j, i] = min(pl.out(("carrier",), phi[j, i], Q[j, i, 2]), default=1e9) - 4

    def spread(A):
        B = np.maximum.reduce([np.roll(np.pad(A, ((2, 2), (0, 0)), mode="edge"), (a, b), (0, 1))[2:-2] for a in (-1, 0, 1) for b in (-2, 0, 2)])
        return np.maximum(smooth_grid(B, 1.5, 1.5), smooth_grid(A, 0.8, 0.8))
    r2 = r - spread(np.clip(r - hi, 0, 60))
    r2 += spread(np.maximum(lo - r2, 0))
    Q = Q.copy()
    Q[..., 0], Q[..., 1] = ax + d[..., 0] * r2, ay + d[..., 1] * r2
    return Q


def quads(nr, nc):
    return [(j * nc + i, j * nc + (i + 1) % nc, (j + 1) * nc + (i + 1) % nc, (j + 1) * nc + i) for j in range(nr - 1) for i in range(nc)]


def settle(Q, n_in, pl, shot, frames=24, step=(2, 2)):
    """Lets the modelled cloth go for a moment as a thick knit (Blender's cloth on every second row and column) and gives the fine grid the
    same movement: folds sag, close on each other and lie down on the shirt."""
    import bpy
    nr, nc = Q.shape[:2]
    rows = np.unique(np.r_[np.arange(0, nr - 1, step[0]), nr - 1])
    A = Q[rows][:, ::step[1]]
    m, k = A.shape[:2]
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = 1, frames
    me = bpy.data.meshes.new("Scarf.Sim")
    me.from_pydata((A.reshape(-1, 3) / 1000).tolist(), [], quads(m, k))
    ob = bpy.data.objects.new("Scarf.Sim", me)
    sc.collection.objects.link(ob)
    g = ob.vertex_groups.new(name="pin")
    w = np.interp(rows, [0, n_in - 5, n_in - 3, n_in + 4, n_in + 8, nr - 5, nr - 3, nr], [1, 1, .5, .4, 0, 0, 1, 1])
    for j in range(m):
        if w[j] > 0:
            g.add(list(range(j * k, j * k + k)), float(w[j]), "REPLACE")
    for nm, (V, T) in pl.parts.items():
        ok = (V[:, 2] > 1440) & (V[:, 2] < 1700) & (np.hypot(V[:, 0] + 80, V[:, 1] - 20) < 200)
        T2 = T[ok[T].all(1)]
        used, inv = np.unique(T2, return_inverse=True)
        cm = bpy.data.meshes.new("Col." + nm)
        cm.from_pydata((V[used] / 1000).tolist(), [], inv.reshape(-1, 3).tolist())
        co = bpy.data.objects.new("Col." + nm, cm)
        sc.collection.objects.link(co)
        co.modifiers.new("Thin", "DECIMATE").ratio = min(1.0, 4000 / len(T2))
        co.modifiers.new("Collision", "COLLISION")
        c = co.collision
        c.thickness_outer, c.thickness_inner, c.cloth_friction, c.use_culling = 0.002, 0.002, 15.0, False
    md = ob.modifiers.new("Cloth", "CLOTH")
    s = md.settings
    s.quality, s.mass, s.air_damping = 6, 0.4, 2.0
    s.tension_stiffness = s.compression_stiffness = 15.0
    s.shear_stiffness, s.bending_stiffness = 5.0, BEND
    s.tension_damping = s.compression_damping = s.shear_damping = 10.0
    s.bending_damping = 2.0
    s.vertex_group_mass, s.pin_stiffness = "pin", 5.0
    c = md.collision_settings
    c.collision_quality, c.distance_min, c.use_self_collision, c.self_distance_min, c.self_friction = 3, 0.002, True, 0.0035, 10.0
    md.point_cache.frame_start, md.point_cache.frame_end = 1, frames
    for f in range(1, frames + 1):
        sc.frame_set(f)
    e = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
    B = np.zeros(m * k * 3, np.float32)
    e.data.vertices.foreach_get("co", B)
    D = B.reshape(m, k, 3).astype(float) * 1000 - A
    C.say("scarf", f"settled: moved {np.linalg.norm(D, axis=2).mean():.1f} mm in the mean, {np.linalg.norm(D, axis=2).max():.1f} at most")
    E = np.empty((m, nc, 3))
    x = np.arange(0, nc, step[1])
    for a in range(3):
        for j in range(m):
            E[j, :, a] = np.interp(np.arange(nc), x, D[j, :, a], period=nc)
    F = np.empty((nr, nc, 3))
    for a in range(3):
        for i in range(nc):
            F[:, i, a] = np.interp(np.arange(nr), rows, E[:, i, a])
    F = np.stack([smooth_grid(F[..., a], 0.8, 0.8) for a in range(3)], axis=2)
    low = np.stack([smooth_grid(F[..., a], 5.0, 7.0) for a in range(3)], axis=2)
    b = ss(50, 110, np.abs(np.linspace(-180, 180, nc, endpoint=False)))[None, :, None]
    return between(Q + (FINE[0] * (1 - b) + FINE[1] * b) * (F - low) + (SAG[0] * (1 - b) + SAG[1] * b) * low, pl, n_in)


# ---------------------------------------------------------------- on the man

NECK = {"neck01": 0.25, "neck02": 0.60, "neck03": 0.15}      # what the rolled edge follows; the foot follows the chest and the collar bones
FOLLOW = 0.90                                                 # the edge's share of that; it fades to 0 on the way down


def weigh(P, n_in, bd, rig):
    """(rest grid, bone names, weights): the edge turns with the neck as one ring, the foot lies still on the chest."""
    nr, nc = P.shape[:2]
    v = np.concatenate([np.zeros(n_in), np.linspace(0, 1, nr - n_in)])
    f = FOLLOW * (1 - ss(0.06, 0.72, v))
    _, base, W = WR.to_rest(P, bd, rig, ("spine", "clavicle"), (1380.0, 1720.0, 230.0))
    names = list(base) + [n for n in NECK if n not in base]
    A = np.zeros((nr, nc, len(names)))
    A[..., :len(base)] = W.reshape(nr, nc, -1) * (1 - f)[:, None, None]
    for n, k in NECK.items():
        A[..., names.index(n)] += (f * k)[:, None]
    keep = np.argsort(-A, axis=2)[..., 4:]
    np.put_along_axis(A, keep, 0, axis=2)                     # four bones at most, as the game has them
    A /= A.sum(2, keepdims=True)
    C.rest_pose(rig)
    C.apply_hero_pose(rig)
    Mi = np.linalg.inv(np.einsum("abj,jkl->abkl", A, np.array([SLV.pose_mats(rig, [n])[0] for n in names])))
    C.rest_pose(rig)
    return np.einsum("abkl,abl->abk", Mi[..., :3, :3], P) + Mi[..., :3, 3], names, A.reshape(-1, len(names))


def hollows(P, n_in, reach=32.0, rays=72):
    """0 on open cloth .. 1 deep between two folds: the share of the sky that the scarf's own folds take from a point (nothing further than
    `reach` counts), softened so that the paint has no edge."""
    from mathutils import Vector
    nr, nc = P.shape[:2]
    tree = C.bvh_from(P.reshape(-1, 3), quads(nr, nc))
    N = outward(P, n_in)
    k = np.arange(rays) + 0.5
    r, a = np.sqrt(k / rays), k * math.pi * (3 - math.sqrt(5))                  # evenly spread, more of them near the normal
    D = np.column_stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - r ** 2)])
    out = np.zeros((nr, nc))
    for j in range(n_in, nr):
        for i in range(nc):
            n = N[j, i]
            t = np.cross(n, [0.0, 0.0, 1.0] if abs(n[2]) < 0.9 else [1.0, 0.0, 0.0])
            t /= np.linalg.norm(t)
            W = D @ np.array([t, np.cross(n, t), n])
            o = Vector(P[j, i] + 0.8 * n)
            for d in W:
                h = tree.ray_cast(o, Vector(d), reach)
                if h[0] is not None:
                    out[j, i] += 1 - (h[3] / reach) ** 2
    return smooth_grid(ss(0.05, 0.36, out / rays), 1.1, 1.4)


def mesh(P, R, n_in, names, W, coll, rig):
    """Shirt.Gaiter from the posed grid P and its rest shape R, with the attributes the material reads and UV.Real in metres of cloth."""
    import arm_plates as AP
    import bpy
    import shirt_mat
    nr, nc = P.shape[:2]
    F = quads(nr, nc)
    if (WR.grid_normals(P) * (P - P.mean(1, keepdims=True)))[n_in + 10:].sum() > 0:
        F = [f[::-1] for f in F]                              # grid_normals: around x along; the quads run the other way about
    mt = bpy.data.materials.get("Shirt.Mat.Gaiter") or bpy.data.materials.new("Shirt.Mat.Gaiter")
    shirt_mat.knit(mt)
    ob = C.mesh_object("Shirt.Gaiter", R.reshape(-1, 3), F, coll, mat=mt)
    me = ob.data
    N = outward(P, n_in)
    low = np.stack([smooth_grid(P[..., a], 5.0, 5.0) for a in range(3)], axis=2)
    rel = ((P - low) * N).sum(2) * (np.arange(nr) > n_in + 5)[:, None]
    along = np.concatenate([np.zeros((1, nc)), np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=2), axis=0)])
    rim = along - along[n_in]
    for k, val in (("relief", rel), ("hollow", hollows(P, n_in)), ("rim", rim), ("seam", np.full((nr, nc), 20.0)), ("al", np.zeros((nr, nc)))):
        me.attributes.new(k, "FLOAT", "POINT").data.foreach_set("value", np.asarray(val, np.float32).ravel())
    li = np.zeros(len(me.loops), int)
    me.loops.foreach_get("vertex_index", li)
    ring = 0.54                                               # m of cloth once round
    u = (li % nc / nc * ring).reshape(-1, 4)
    big = np.ptp(u, axis=1) > ring / 2
    u[big] = np.where(u[big] < ring / 2, u[big] + ring, u[big])
    me.uv_layers.new(name="UV.Real").data.foreach_set("uv", np.column_stack([u.ravel(), smooth_grid(along, 0.01, 6.0).ravel()[li] / 1000]).astype(np.float32).ravel())
    AP.apply_weights(ob, rig, names, W)
    C.subsurf(ob, 1)
    return ob


def build(src, dst, head_part=None, grid=None):
    """Takes cache/parts/<src>.blend, puts the scarf on, writes cache/parts/<dst>.blend (the same name is fine) and returns the collection, left
    open in the scene. head_part: the head whose neck it is fitted to. Returns None, with nothing written, while there is no head or carrier."""
    import json
    import bpy
    head_part = head_part or os.environ.get("SGT_HEAD_PART", "head")
    missing = [n for n in (head_part, "carrier") if not os.path.exists(os.path.join(C.PARTS_DIR, n + ".blend"))]
    if missing:
        C.say("scarf", "NOT built, the shirt keeps its first scarf: no", ", ".join(missing))
        return None
    body, rig = C.open_base()
    bd = C.body_data(body)
    coll = C.load_part(src, rig)
    head, car = C.load_part(head_part, rig), C.load_part("carrier", rig)
    C.apply_hero_pose(rig)

    def solid(obs, top=None):
        Vs, Ts, n = [], [], 0
        for o in obs:
            V, F = C.evaluated_world_mm(o, disable=())
            T = np.array([(f[0], f[k], f[k + 1]) for f in F for k in range(1, len(f) - 1)])
            Vs.append(V)
            Ts.append(T + n)
            n += len(V)
        V, T = np.concatenate(Vs), np.concatenate(Ts)
        return V, T if top is None else T[(V[T][:, :, 2] < top).all(1)]
    pl = Place(solid([bpy.data.objects["Head.Skin"]]), solid([body], 1600.0), solid([bpy.data.objects["Shirt.Shell"]]),     # his body's own neck and jaw are hidden above 1600
               solid([o for o in car.all_objects if o.type == "MESH" and o.bound_box and o.name.startswith(("Carrier.Front", "Carrier.Strap", "Carrier.Rear.Bag"))]))
    if grid:
        d = np.load(grid)
        P, n_in = d["P"], int(d["n_in"])
    else:
        shot = WR.Shot()
        P, n_in, _ = authored(pl, shot)
        P = settle(P, n_in, pl, shot)
        for o in [o for o in bpy.data.objects if o.name.startswith(("Scarf.Sim", "Col."))]:
            bpy.data.objects.remove(o, do_unlink=True)
    for c in (head, car):
        for o in list(c.all_objects):
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.collections.remove(c)
    old = bpy.data.objects["Shirt.Gaiter"]
    bpy.data.objects.remove(old, do_unlink=True)
    R, names, W = weigh(P, n_in, bd, rig)
    ob = mesh(P, R, n_in, names, W, coll, rig)
    ob["sgt_clay"] = (0.60, 0.60, 0.62)
    C.apply_hero_pose(rig)
    V, _ = C.evaluated_world_mm(ob, disable=("SUBSURF",))
    C.say("scarf", "posed again within", round(float(np.abs(V - P.reshape(-1, 3)).max()), 3), "mm; bones", names)
    C.rest_pose(rig)
    info = {}
    if os.path.exists(os.path.join(C.PARTS_DIR, src + ".json")):
        with open(os.path.join(C.PARTS_DIR, src + ".json")) as f:
            info = json.load(f)
    old_only = ("gaiter_over_shirt",)                         # measured on the first scarf
    info = {k: v for k, v in info.items() if k not in old_only}
    info["scarf"] = {"by": "shirt_scarf.py", "head": head_part, "grid": list(P.shape[:2]), "bones": names, "neck": NECK, "follow": FOLLOW}
    C.save_part(dst, coll, info)
    return coll


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

    def opt(name, default=None):
        return args[args.index(name) + 1] if name in args else default
    if build(opt("--shirt", "shirt"), opt("--part", "shirt"), opt("--head"), opt("--from")) is None:
        sys.exit(1)


if __name__ == "__main__":
    main()
