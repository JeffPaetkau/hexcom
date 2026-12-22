"""The boots' form and construction since round 14 (boots.md §14): the drawn boot built as a boot is, from an authored
form and separate pieces of leather, in place of rounds 3 to 13's one displaced skin over take 1's last (which read as a
moulded galosh however its materials were set). boots.py calls this and keeps the sock, the last, the binding, the reports.

1. `Form`: the outer form as an implicit field (negative inside): sections across the foot (superellipses standing on the
   sole's top: crown line, half widths and squareness per station, CROWN, PLAN, SQUARE) in a smooth union with
   horizontal sections of the heel, ankle and shaft (SHAFT). The last and the skin are checked against it, not wrapped.
2. `Grid`: the form meshed once, about 1.3 mm a cell: rings across the foot from the toe tip back, fanned round the
   ankle's front and level up the shaft; column 0 of the arc runs up the crown, so every point also has L (mm down the
   throat from the rim) and a (mm round the ring from the crown, + lateral). Creases and unevenness are displaced here,
   so every layer above follows them.
3. `panel()`: a piece of leather cut from the grid along a smooth curve (the triangles are split on the curve itself, so
   an edge is never a stair), laid `lift` mm over the form with a rounded, turned edge down to the layer under it, a
   slight fullness inside the seam; `row()` lays a stitch row a given distance inside that edge.
4. `build_sole()`: the welt, the sidewall and its groove, lug blocks cut into the wall with open gaps, a heel block and a
   high arch; `build_bumper` is a panel too (the rubber tab that climbs the toe).
5. `build_laces()`: slack bars over the tongue, one loose cross at the ankle, bars up the cuff, and the bow at the top pair:
   a knot and a fan of long strands (two loops, two ends) hung nearly straight to the facings, clear of the ankle's hollow.

Frame and units as boots.py: mm, the rest body, s from the heel along the foot, t lateral, h above the pose's floor.
"""
import math

import numpy as np

# ---- the form (mm). CROWN: the outer top line (s, rest z) from behind the toe cap to the shaft's front; ahead of
# TOE_S the toe cap's own dome takes over (superellipse in profile TOE_E). The drawn boot's crown over the instep stands
# well over the foot: a thick tongue under a stiff facing.
CROWN = [(20, 40), (60, 66), (100, 96), (118, 118), (136, 113), (148, 101), (160, 88.5), (175, 74), (190, 62.5), (205, 54.5), (222, 50.5), (238, 49.5), (262, 49)]
TOE_S, TOE_E, S_TIP, S_BACK = 258.0, 2.55, 295.0, -4.0
# PLAN: (s, centre t, half width) of the sections at the sole's top; ahead of PLAN_TOE a superellipse to the tip
PLAN = [(20, 0, 34), (40, 0, 36), (60, 0, 38), (75, 0, 40), (100, 2, 43), (120, 4.5, 46), (150, 8.5, 51), (180, 10, 55),
        (205, 9.5, 57), (222, 7, 57), (240, 2.0, 55)]
PLAN_TOE, PLAN_E, TIP_T = 226.0, 2.5, -6.0
SQUARE = [(60, 1.9), (140, 1.85), (165, 1.9), (190, 2.0), (215, 2.2), (240, 2.4), (300, 2.4)]
# SHAFT: rest z: back s, front s, centre t, half width
SHAFT = [(-40, -4, 96, 0, 39), (10, -4, 98, 0, 41), (40, -3, 104, 0, 41.5), (62, -2, 112, 1, 44), (82, 0, 117, 1.5, 45),
         (100, 1.5, 119, 1.5, 45), (118, 1.5, 120, 1.5, 45.5), (135, -0.5, 121, 1, 46), (155, -3.5, 122, 0, 49), (176, -7, 123, -1, 52),
         (190, -9, 124, -1, 53)]
SHAFT_E, K_UNION = 2.6, 13.0
NOTCH = 6.0
PIVOT = (160.0, 142.0)                            # the fan's axis (s, z), in front of the ankle, outside the boot
CELL, N_RING = 1.35, 300
# ---- the throat and the panels
GAP = (35.0, 47.0)                                # between the facings at the lowest eyelets and at the rim
STAY_W, S_SEAM, SEAM_BOW = 25.0, 208.0, 0.0060    # the facing's width; the toe cap's seam at the crown and its sweep back
WELT = 4.6                                        # the sole's edge outside the upper


def smoothstep(e0, e1, x):
    t = np.clip((np.asarray(x, float) - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def gauss1d(x, sigma, wrap=False):
    x = np.asarray(x, float)
    r = int(math.ceil(3 * sigma))
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2)
    k /= k.sum()
    if wrap:
        xp = np.concatenate([x[-r:], x, x[:r]])
    else:                                          # reflected about the end values, so a straight line stays straight
        xp = np.concatenate([2 * x[0] - x[r:0:-1], x, 2 * x[-1] - x[-2:-r - 2:-1]])
    return np.convolve(xp, k, mode="valid")


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


# --------------------------------------------------------------------------- the form


class Form:
    def __init__(self, ff):
        self.ff = ff
        ff.tip = S_TIP
        self.s_tip, self.s_back = S_TIP, S_BACK
        st = np.arange(0.0, S_TIP + 0.5, 1.0)
        self.st = st
        self.zb = ff.z_top(st) - 10.0
        z = gauss1d(np.interp(st, *zip(*CROWN)), 5.0)
        q = np.clip((st - TOE_S) / (S_TIP - TOE_S), 0, 1)
        self.h = np.maximum((z - self.zb) * np.maximum(1 - q ** TOE_E, 0) ** (1 / TOE_E), 1.0)
        c = gauss1d(np.interp(st, [p[0] for p in PLAN] + [S_TIP], [p[1] for p in PLAN] + [TIP_T]), 8.0)
        w = gauss1d(np.interp(st, [p[0] for p in PLAN], [p[2] for p in PLAN]), 6.0)
        q = np.clip((st - PLAN_TOE) / (S_TIP - PLAN_TOE), 0, 1)
        self.tc, self.w = c, np.maximum(w * np.maximum(1 - q ** PLAN_E, 0) ** (1 / PLAN_E), 1.0)
        self.p = np.interp(st, *zip(*SQUARE))
        zs = np.arange(SHAFT[0][0], SHAFT[-1][0] + 0.5, 1.0)
        c = [gauss1d(np.interp(zs, [r[0] for r in SHAFT], [r[k] for r in SHAFT]), 5.0) for k in range(1, 5)]
        self.zs, self.sb, self.sf, self.ct, self.b = zs, *c
        self.cs, self.a = 0.5 * (self.sb + self.sf), 0.5 * (self.sf - self.sb)
        i = int(np.argmin(np.abs(zs - 176.0)))
        self.rim_c = np.array([self.cs[i], self.ct[i]])

    def foot_field(self, s, t, z):
        i = lambda y: np.interp(s, self.st, y)
        zb, W, H, p, tc = i(self.zb), i(self.w), i(self.h), i(self.p), i(self.tc)
        x, y = np.abs(t - tc), np.maximum(z - zb, 0.0)
        rho = np.maximum(((x / W) ** p + (y / H) ** p) ** (1 / p), 1e-3)
        d = np.hypot(x, y) * (1 - 1 / rho)
        return np.maximum(d, np.maximum(s - self.s_tip, 40.0 - s))

    def shaft_field(self, s, t, z):
        i = lambda y: np.interp(z, self.zs, y)
        x, y = np.abs(s - i(self.cs)), np.abs(t - i(self.ct))
        rho = np.maximum(((x / i(self.a)) ** SHAFT_E + (y / i(self.b)) ** SHAFT_E) ** (1 / SHAFT_E), 1e-3)
        return np.hypot(x, y) * (1 - 1 / rho)

    def base(self, P):
        P = np.atleast_2d(P)
        s, t, z = self.ff.s_of(P), self.ff.t_of(P), P[:, 2]
        a, b = self.foot_field(s, t, z), self.shaft_field(s, t, z)
        h = np.clip(0.5 + 0.5 * (b - a) / K_UNION, 0.0, 1.0)
        return b + (a - b) * h - K_UNION * h * (1.0 - h)

    def z_cut(self, P):
        return self.ff.z_top(self.ff.s_of(P)) - 8.0

    def field(self, P):
        P = np.atleast_2d(P)
        return np.maximum(self.base(P), self.z_cut(P) - P[:, 2])

    def cast(self, O, D, f=None, far=260.0, step=1.5):
        """First exit of the rays O + r D from the inside (march, then bisect)."""
        f = f or self.field
        O, D = np.broadcast_arrays(np.atleast_2d(np.asarray(O, float)), np.atleast_2d(np.asarray(D, float)))
        n = len(D)
        lo, hi, done, r = np.zeros(n), np.full(n, far), np.zeros(n, bool), 0.0
        while r < far and not done.all():
            r += step
            idx = np.nonzero(~done)[0]
            hit = idx[f(O[idx] + D[idx] * r) > 0.0]
            hi[hit], lo[hit], done[hit] = r, r - step, True
        for _ in range(14):
            mid = 0.5 * (lo + hi)
            inside = f(O + D * mid[:, None]) < 0.0
            lo, hi = np.where(inside, mid, lo), np.where(inside, hi, mid)
        return O + D * (0.5 * (lo + hi))[:, None], done


# --------------------------------------------------------------------------- the grid


class Grid:
    """P, N (rows, columns, 3), row 0 at the toe tip, the last at the rim; column 0 under the sole, the middle one the
    crown. s, t, h, L, a, U, V per point; `across`, `at` read the surface at (L, a)."""

    def __init__(self, form, rim_z):
        self.form, ff = form, form.ff
        O, E1, E2, C1 = [], [], [], []            # per row: origin, the ring's two axes, its cone's axis share
        lat, up, fwd = ff.t, np.array([0.0, 0.0, 1.0]), ff.u
        mid = lambda s: 0.5 * (np.interp(s, form.st, form.zb + form.h) + ff.z_top(s) - 8.0)
        tc = lambda s: np.interp(s, form.st, form.tc)
        s_c = 246.0
        o = ff.xyz(s_c, tc(s_c), mid(s_c))
        n = int(math.ceil(75.0 / CELL))
        for th in np.linspace(0.03, 0.5 * math.pi, n):
            O.append(o), E1.append(lat * math.sin(th)), E2.append(up * math.sin(th)), C1.append(fwd * math.cos(th))
        for s in np.arange(s_c - CELL, PIVOT[0] + 0.5 * CELL, -CELL):
            O.append(ff.xyz(s, tc(s), mid(s))), E1.append(lat), E2.append(up), C1.append(0 * up)
        n = int(math.ceil(0.5 * math.pi * 158.0 / CELL))
        fan = []
        r = np.arange(4.0, 230.0, 1.0)
        for b in np.linspace(0.0, 0.5 * math.pi, n):
            ds, dz = -math.sin(b), -math.cos(b)
            s, z = PIVOT[0] + ds * r, PIVOT[1] + dz * r
            t = np.interp(s, form.st, form.tc) * math.cos(b) + np.interp(z, form.zs, form.ct) * math.sin(b)
            ins = np.nonzero(form.field(ff.xyz(s, t, z)) < 0)[0]
            end = ins[np.concatenate([np.nonzero(np.diff(ins) > 1)[0], [len(ins) - 1]])[0]]
            m = 0.5 * (r[ins[0]] + r[end])
            fan.append((PIVOT[0] + ds * m, np.interp(m, r, t), PIVOT[1] + dz * m))
        fan = np.array(fan)
        for k in range(3):
            fan[:, k] = gauss1d(fan[:, k], 6.0)
        for b, (s, t, z) in zip(np.linspace(0.0, 0.5 * math.pi, n), fan):
            O.append(ff.xyz(s, t, z)), E1.append(lat), E2.append(fwd * math.sin(b) + up * math.cos(b)), C1.append(0 * up)
        self.r_level = len(O)
        zz = np.arange(PIVOT[1] + CELL, rim_z + 0.5 * CELL, CELL)
        for z in zz:
            O.append(ff.xyz(np.interp(z, form.zs, form.cs), np.interp(z, form.zs, form.ct), z))
            E1.append(lat), E2.append(fwd), C1.append(0 * up)
        O, E1, E2, C1 = (np.array(x) for x in (O, E1, E2, C1))
        nr, nc = len(O), N_RING
        al = np.tile(-math.pi + 2 * math.pi * np.arange(nc) / nc, (nr, 1))
        drop = np.concatenate([np.zeros(nr - len(zz)), smoothstep(PIVOT[1], rim_z, zz)]) * NOTCH
        for it in range(3):
            D = np.sin(al)[..., None] * E1[:, None] + np.cos(al)[..., None] * E2[:, None] + C1[:, None]
            Ot = np.repeat(O[:, None], nc, 1).copy()
            Ot[..., 2] -= drop[:, None] * np.clip(-np.cos(al), 0, 1) ** 6
            P, _ = form.cast(Ot.reshape(-1, 3), unit(D.reshape(-1, 3)))
            P = P.reshape(nr, nc, 3)
            if it == 2:
                break
            # equal arc steps on each half ring (the crown and the sole's middle keep their columns), smooth over the rows
            c = nc // 2
            new = al.copy()
            for i in range(nr):
                Q = np.vstack([P[i], P[i, :1]])
                A = np.append(al[i], math.pi)
                L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))])
                new[i, :c + 1] = np.interp(np.linspace(0, L[c], c + 1), L[:c + 1], A[:c + 1])
                new[i, c:] = np.interp(np.linspace(L[c], L[-1], nc - c + 1)[:-1], L[c:], A[c:])
            for j in range(nc):
                new[:, j] = gauss1d(new[:, j], 5.0)
            al = new
        for _ in range(3):                         # the rays' row pattern out; the form is smooth
            Q = 0.5 * P + 0.25 * (np.roll(P, 1, 1) + np.roll(P, -1, 1))
            Q[1:-1] = 0.5 * Q[1:-1] + 0.25 * (Q[:-2] + Q[2:])
            P = np.where((self._bottom(P) < 1.0)[..., None], P, Q)
        P = np.concatenate([P, P[:, :1]], axis=1)   # the ring's closing column again: a runs from -half to +half round it
        nc += 1                                    # (the two are welded in the finished mesh)
        self.nr, self.nc, self.c = nr, nc, (nc - 1) // 2
        self.P = P
        self.refresh()
        c = self.c
        seg = np.linalg.norm(np.diff(P[:, c], axis=0), axis=1)
        self.Lrow = np.concatenate([np.cumsum(seg[::-1])[::-1], [0.0]])   # from the rim down
        d = np.linalg.norm(np.diff(P, axis=1), axis=2)
        A = np.concatenate([np.zeros((nr, 1)), np.cumsum(d, axis=1)], axis=1)
        self.a = A - A[:, c:c + 1]
        self.L = np.repeat(self.Lrow[:, None], nc, 1)
        dv = np.linalg.norm(np.diff(P, axis=0), axis=2)
        self.V = -np.concatenate([np.zeros((1, nc)), np.cumsum(dv, axis=0)]) * 0.001
        self.U = self.a * 0.001
        sc = np.maximum.accumulate(ff.s_of(P[::-1, c])) + 1e-6 * np.arange(nr)
        self.e1_L = float(np.interp(S_SEAM - 11.0, sc, self.Lrow[::-1]))      # the lowest eyelets
        self.le = self.e1_L + 10.0                # the throat's rounded lower end
        self.out = self.gap_out(self.L, self.a)
        cells = np.arange(nr * nc).reshape(nr, nc)
        i, j = np.meshgrid(np.arange(nr - 1), np.arange(nc - 1), indexing="ij")
        q = np.stack([cells[i, j], cells[i, j + 1], cells[i + 1, j + 1], cells[i + 1, j]], -1).reshape(-1, 4)
        self.T = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
        nrm = np.cross(P.reshape(-1, 3)[self.T[:, 1]] - P.reshape(-1, 3)[self.T[:, 0]],
                       P.reshape(-1, 3)[self.T[:, 2]] - P.reshape(-1, 3)[self.T[:, 0]])
        if np.einsum("ij,ij->", nrm, self.N.reshape(-1, 3)[self.T[:, 0]]) < 0:
            self.T = self.T[:, ::-1]
        self.T = self.T[(self._bottom(P).reshape(-1)[self.T] > 1.5).any(1)]      # the floor of the upper is in the sole

    def _bottom(self, P):
        Q = P.reshape(-1, 3)
        return (Q[:, 2] - self.form.z_cut(Q)).reshape(P.shape[:2])

    def refresh(self):
        """Normals (from the grid, outward) and the foot coordinates after a change of P."""
        P, ff = self.P[:, :-1], self.form.ff
        du = np.roll(P, -1, 1) - np.roll(P, 1, 1)
        dv = np.gradient(P, axis=0)
        N = unit(np.cross(du, dv))
        o = P.mean(1, keepdims=True)
        if np.einsum("ijk,ijk->", N, P - o) < 0:
            N = -N
        self.N = np.concatenate([N, N[:, :1]], axis=1)
        Q = self.P.reshape(-1, 3)
        sh = self.P.shape[:2]
        self.s, self.t, self.h = ff.s_of(Q).reshape(sh), ff.t_of(Q).reshape(sh), ff.h_of(Q).reshape(sh)
        self.hz = self.P[..., 2] - ff.z_top(self.s)

    def clear(self, signed, clear):
        """The form swollen where it comes nearer than `clear` mm to the skin (signed(points) -> distance), the swell spread
        smoothly over its neighbourhood; below the welt the foot stands in the sole. Returns (points short, the largest)."""
        near = self.hz > 3.0
        where = (self.s, self.t, self.h)
        need = np.zeros(self.P.shape[:2])
        need[near] = np.maximum(clear - signed(self.P[near]), 0.0)
        need = np.minimum(need, 9.0)
        u = need.copy()
        for _ in range(8):
            v = u.copy()
            for _ in range(6):
                v[:, :-1] = 0.5 * v[:, :-1] + 0.25 * (np.roll(v[:, :-1], 1, 1) + np.roll(v[:, :-1], -1, 1))
                v[:, -1] = v[:, 0]
                v[1:-1] = 0.5 * v[1:-1] + 0.25 * (v[:-2] + v[2:])
            u = np.maximum(need, v)
        for _ in range(6):
            u[:, :-1] = 0.5 * u[:, :-1] + 0.25 * (np.roll(u[:, :-1], 1, 1) + np.roll(u[:, :-1], -1, 1))
            u[:, -1] = u[:, 0]
            u[1:-1] = 0.5 * u[1:-1] + 0.25 * (u[:-2] + u[2:])
        self.P = self.P + self.N * u[..., None]
        self.refresh()
        i = np.unravel_index(int(need.argmax()), need.shape)
        return int((need > 0.05).sum()), float(need.max()), [round(float(x[i])) for x in where]

    def copy(self):
        import copy
        g = copy.copy(self)
        g.P, g.N = self.P.copy(), self.N.copy()
        return g

    def gap(self, L):
        return GAP[1] + (GAP[0] - GAP[1]) * np.clip(np.asarray(L, float) / self.e1_L, 0, 1)

    def gap_out(self, L, a, r=13.0):
        """Signed distance outside the throat's opening (a slot down the crown, round at its lower end)."""
        qx, qy = np.abs(a) - (0.5 * self.gap(L) - r), L - (self.le - r)
        return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r

    def across(self, L, a, lift=0.0):
        """Points and normals at throat distances L and arcs a, `lift` over the grid."""
        L, a, lift = np.broadcast_arrays(np.atleast_1d(np.asarray(L, float)), np.asarray(a, float), np.asarray(lift, float))
        f = np.interp(L, self.Lrow[::-1], np.arange(self.nr)[::-1].astype(float))
        i = np.clip(f.astype(int), 0, self.nr - 2)
        w = f - i
        out = np.zeros((len(L), 6))
        for k in range(len(L)):
            for r, g in ((i[k], 1 - w[k]), (i[k] + 1, w[k])):
                x = np.interp(a[k], self.a[r], np.arange(self.nc).astype(float))
                j = min(int(x), self.nc - 2)
                y = x - j
                out[k, :3] += g * ((1 - y) * self.P[r, j] + y * self.P[r, j + 1])
                out[k, 3:] += g * ((1 - y) * self.N[r, j] + y * self.N[r, j + 1])
        N = unit(out[:, 3:])
        return out[:, :3] + N * lift[:, None], N


def value_noise(P, wl, seed, octaves=1):
    """Smooth value noise, about -1..1, over a wavelength (mm; one number or one an axis), vectorised; octaves halve it."""
    Q = np.atleast_2d(np.asarray(P, float)) / np.asarray(wl, float) + np.array([31.7, 17.3, 53.9]) * (seed % 97 + 1)
    out, amp, tot = 0.0, 1.0, 0.0
    for o in range(octaves):
        i = np.floor(Q).astype(np.int64)
        f = Q - i
        f = f * f * f * (f * (f * 6 - 15) + 10)
        v = 0.0
        for c in range(8):
            b = np.array([c & 1, (c >> 1) & 1, (c >> 2) & 1])
            k = i + b
            h = (k[:, 0] * 374761393 + k[:, 1] * 668265263 + k[:, 2] * 2147483647 + (seed + o) * 1274126177) & 0xFFFFFFFF
            h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
            h = ((h ^ (h >> 16)) & 0xFFFFFF) / float(0xFFFFFF) * 2 - 1
            v = v + h * np.prod(np.where(b, f, 1 - f), axis=1)
        out, tot = out + amp * v, tot + amp
        Q, amp = Q * 2.03 + 7.7, amp * 0.5
    return 1.6 * out / tot


def crease(x, depth, w=2.3):
    """A fold across x (mm): a valley between rounded shoulders."""
    return depth * (-np.exp(-(x / w) ** 2) + 0.45 * np.exp(-((x + 2.6 * w) / (2.0 * w)) ** 2) + 0.35 * np.exp(-((x - 2.6 * w) / (2.2 * w)) ** 2))


# --------------------------------------------------------------------------- cutting pieces from the grid


def split(M, T, f, level):
    """Triangles T over rows of M (every column linear) split along f = level. Returns (M, T, f)."""
    g = np.where(np.abs(f - level) < 0.04, 0.04, f - level)
    pos = g > 0
    c = pos[T].sum(1)
    mix = T[(c == 1) | (c == 2)]
    if not len(mix):
        return M, T, f
    keep = T[(c == 0) | (c == 3)]
    odd = pos[mix] == (pos[mix].sum(1) == 1)[:, None]
    k = np.argmax(odd, 1)
    r = np.arange(len(mix))
    a, b, d = mix[r, k], mix[r, (k + 1) % 3], mix[r, (k + 2) % 3]
    e = np.sort(np.vstack([np.column_stack([a, b]), np.column_stack([a, d])]), 1)
    ue, inv = np.unique(e, axis=0, return_inverse=True)
    inv = inv.reshape(-1)
    w = g[ue[:, 0]] / (g[ue[:, 0]] - g[ue[:, 1]])
    Mn = M[ue[:, 0]] * (1 - w)[:, None] + M[ue[:, 1]] * w[:, None]
    ab, ad = inv[:len(mix)] + len(M), inv[len(mix):] + len(M)
    T2 = np.vstack([keep, np.column_stack([a, ab, ad]), np.column_stack([ab, b, d]), np.column_stack([ab, d, ad])])
    return np.vstack([M, Mn]), T2, np.concatenate([f, np.full(len(ue), float(level))])


def compact(M, T, *extra):
    used, inv = np.unique(T, return_inverse=True)
    return (M[used], inv.reshape(T.shape)) + tuple(x[used] for x in extra)


def edge_count(T):
    e = np.sort(np.vstack([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), 1)
    return np.unique(e, axis=0, return_counts=True)


def chains(E):
    """Edges (n, 2) as ordered polylines: [index arrays], a closed one repeating its first index."""
    from collections import defaultdict
    nb = defaultdict(list)
    for a, b in E:
        nb[int(a)].append(int(b)), nb[int(b)].append(int(a))
    seen, out = set(), []
    for start in sorted(nb, key=lambda v: len(nb[v])):
        if start in seen:
            continue
        c = [start]
        seen.add(start)
        while True:
            nx = [v for v in nb[c[-1]] if v not in seen]
            if not nx:
                if len(c) > 2 and c[0] in nb[c[-1]]:
                    c.append(c[0])
                break
            c.append(nx[0])
            seen.add(nx[0])
        if len(c) > 3:
            out.append(np.array(c))
    return out


COLS = ("s", "t", "h", "hz", "L", "a", "U", "V", "crease", "soil", "crest")


class Cut:
    """The grid as a table (position, normal, COLS) and what panel() returns pieces of."""

    def __init__(self, g):
        self.g = g
        g.soil = np.zeros(g.P.shape[:2])
        self.M = np.column_stack([g.P.reshape(-1, 3), g.N.reshape(-1, 3)] + [getattr(g, c).reshape(-1) for c in COLS])
        self.T = g.T

    def col(self, M, name):
        return M[:, 6 + COLS.index(name)]


def panel(cut, f, lift, under, turn=0.9, puff=0.5, puff_mm=7.0, rows=(), extra=None, thick=None):
    """A piece where f > 0 (f about the mm inside its edge): its top face `lift` mm over the grid, the edge turned over
    `turn` mm and closed down to `under`; `rows`: distances from the edge at which a stitch row runs. extra(M, d): more
    lift; `thick`: the closing wall that deep instead, so a lifted edge stands free. Returns {"V", "F", "M" (the table row of each vertex), "d", "sharp" (edges), "rows": [(points, normals)]}."""
    f = np.asarray(f, float).reshape(-1)
    T = cut.T[(f[cut.T] > 0).any(1)]
    M, T, f = compact(cut.M, T, f)
    for lv in (0.0, turn, *rows):
        M, T, f = split(M, T, f, lv)
    T = T[f[T].mean(1) > 1e-6]
    M, T, f = compact(M, T, f)
    q = np.clip(f / turn, 0, 1)
    ext = extra(M, f) if extra else 0.0
    up = lift - turn * (1 - np.sqrt(np.maximum(1 - (1 - q) ** 2, 0))) + puff * (1 - np.exp(-f / puff_mm)) + ext
    for r in rows:                                 # the thread pulls the leather down along its row
        up = up - 0.28 * np.exp(-((f - r) / 0.9) ** 2)
    P, N = M[:, :3], M[:, 3:6]
    V = P + N * up[:, None]
    lines = []
    for r in rows:
        E, _ = edge_count(T)
        on = np.abs(f - r) < 1e-9
        for c in chains(E[on[E].all(1)]):
            lines.append((V[c], N[c]))
    E, n = edge_count(T)
    B = E[(n == 1) & (f[E] < 1e-6).all(1)]
    # the closing wall: directed as the triangles' own boundary edges
    d = {}
    for tri in T[(f[T] < 1e-6).sum(1) >= 2]:
        for k in range(3):
            d[(int(tri[k]), int(tri[(k + 1) % 3]))] = True
    bs = np.unique(B)
    idx = {int(v): len(V) + i for i, v in enumerate(bs)}
    Vb = P[bs] + N[bs] * under if thick is None else V[bs] - N[bs] * thick
    F = [tuple(int(x) for x in t) for t in T]
    for a, b in B:
        a, b = int(a), int(b)
        if (a, b) not in d:
            a, b = b, a
        F.append((b, a, idx[a], idx[b]))
    return {"V": np.vstack([V, Vb]), "F": F, "M": np.vstack([M, M[bs]]), "d": np.concatenate([f, np.zeros(len(bs))]),
            "sharp": [tuple(sorted((int(a), int(b)))) for a, b in B], "rows": lines}


def spline(pts, closed=True, n=14):
    P = np.asarray(pts, float)
    k = len(P)
    out = []
    for i in range(k if closed else k - 1):
        p = [P[(i + j) % k] if closed else P[min(max(i + j, 0), k - 1)] for j in (-1, 0, 1, 2)]
        for x in np.linspace(0, 1, n, endpoint=False):
            out.append(0.5 * (2 * p[1] + (p[2] - p[0]) * x + (2 * p[0] - 5 * p[1] + 4 * p[2] - p[3]) * x * x
                              + (3 * p[1] - p[0] - 3 * p[2] + p[3]) * x ** 3))
    return np.array(out if closed else out + [P[-1]])


def below(line, s, h):
    """Signed distance (mm, + on the sole's side) in side view from an open curve running from the heel to the toe."""
    C = spline(line, closed=False)
    s, h = np.asarray(s, float), np.asarray(h, float)
    sh, s, h = s.shape, s.ravel(), h.ravel()
    A, B = C[:-1], C[1:]
    D = B - A
    LL = np.maximum((D ** 2).sum(1), 1e-9)
    best, sign = np.full(len(s), 1e9), np.ones(len(s))
    for k in range(len(A)):
        w = ((s - A[k, 0]) * D[k, 0] + (h - A[k, 1]) * D[k, 1]) / LL[k]
        lo = -1e9 if k == 0 else 0.0               # the end pieces run on
        hi = 1e9 if k == len(A) - 1 else 1.0
        w = np.clip(w, lo, hi)
        x, y = s - A[k, 0] - w * D[k, 0], h - A[k, 1] - w * D[k, 1]
        dd = np.hypot(x, y)
        m = dd < best - 1e-9
        best[m] = dd[m]
        sign[m] = np.where(D[k, 0] * y[m] - D[k, 1] * x[m] <= 0, 1.0, -1.0)
    return (best * sign).reshape(sh)


def corner(a, b, r):
    """The inside distance of two edges meeting in a corner of radius r."""
    return np.where((a < r) & (b < r), r - np.hypot(r - a, r - b), np.minimum(a, b))


# --------------------------------------------------------------------------- the pattern

# side-view curves (s, h). Each runs so that its piece lies on its right-hand side (below())
SCOOP = [(-30, 112), (-5, 113), (10, 110), (24, 99), (40, 87), (54, 82), (70, 86), (86, 98), (104, 115), (124, 128), (170, 138), (300, 150)]
COUNTER = [(8, 130), (16, 116), (27, 101), (40, 82), (51, 60), (58, 42), (64, -20)]
OVERLAY = [(86, -20), (89, 30), (95, 54), (107, 70), (124, 77), (146, 74), (180, 70), (205, 67), (262, 62)]
OVERLAY2 = [(122, -20), (125, 28), (130, 48), (141, 61), (160, 67), (190, 64), (262, 58)]
CUFF_BACK = [(-30, 111), (16, 114), (45, 122), (68, 129)]     # the cuff's lower edge; its front end is set by the lacing
BUMPER = {"half": 33.0, "slope": 0.62, "top": 16.5, "r": 4.5, "low": -15.0}
LIFT = {"quarter": 1.8, "counter": 3.5, "overlay": 3.3, "overlay2": 4.4, "toecap": 5.8, "stay": 5.4, "cuff": 5.2, "binding": 3.2,
        "bumper": 8.8}
FLARE = {"mm": 5.5, "reach": 15.0, "top": (176.0, 158.0)}   # the cuff's free front edges stand off; none under the trousers' hem


def shape(g, side):
    """The wear of the form, displaced in the grid before anything is cut from it: dents and slack, the tongue lying back
    between the facings with its own soft folds, hard flex creases behind and into the toe cap, folds round the ankle and
    behind the heel, the padded cuff sagging over its strap. Each boot its own seed (a pair, not a mirror). Nothing stands
    out under the trousers' hem. Leaves g.crease (how deep in a fold) and g.crest (how far up beside one)."""
    sd = 11 if side == "L" else 29
    rng = np.random.default_rng(sd)
    U = lambda a, b: float(rng.uniform(a, b))
    s, h, a, L = g.s, g.h, g.a, g.L
    aa, sh = np.abs(a), s.shape
    X = g.P.reshape(-1, 3)
    vn = lambda wl, k, o=1: value_noise(X, wl, sd + k, o).reshape(sh)
    sc = s + SEAM_BOW * a ** 2
    toe = smoothstep(S_SEAM - 4, S_SEAM + 16, sc)
    throat = smoothstep(1.0, -3.0, g.out)
    under_hem = smoothstep(182.0, 160.0, h)
    soft = 0.60 * vn(44.0, 0) + 0.42 * vn(21.0, 1) + 0.16 * vn(11.0, 2)
    soft += toe * smoothstep(278.0, 262.0, s) * (1.15 * vn(25.0, 4) + 0.42 * vn(12.0, 5))                       # knocks in the cap
    # the tongue: 2.4 back, padded folds across it
    x = L + 4.0 * np.sin(a / 11.0 + sd)
    soft += throat * (-2.4 + 1.5 * np.sin(2 * np.pi * x / 10.5) + 0.6 * vn(16.0, 6))
    cr = throat * 0.8 * smoothstep(-0.3, -0.9, np.sin(2 * np.pi * x / 10.5))
    for _ in range(2):                             # nothing finer than the grid carries
        soft[1:-1, 1:-1] = 0.5 * soft[1:-1, 1:-1] + 0.125 * (soft[:-2, 1:-1] + soft[2:, 1:-1] + soft[1:-1, :-2] + soft[1:-1, 2:])
    c_all = np.zeros(sh)
    wander = 3.4 * vn(26.0, 7) + 1.2 * vn(9.0, 8)
    slope = np.sqrt(1 + (2 * SEAM_BOW * a) ** 2)
    # flex creases across the vamp, following the toe cap's seam: a hard one where the foot bends, lesser ones round it
    for x0, dep, mid, wid in [(S_SEAM - 9 - U(0, 3), U(4.6, 5.4), 44, 27), (S_SEAM - 20 - U(0, 4), U(5.0, 6.0), 40, 27),
                              (S_SEAM - 32 - U(0, 4), U(3.8, 4.8), 45, 23), (S_SEAM - 43 - U(0, 5), U(2.4, 3.4), 50, 20),
                              (S_SEAM + 9 + U(0, 3), U(2.8, 3.6), 42, 19), (S_SEAM + 18 + U(0, 4), U(2.0, 2.8), 48, 16)]:
        sg = rng.choice([-1, 1])
        band = np.exp(-np.abs((aa - mid) / wid) ** 4) * (0.65 + 0.35 * np.tanh(sg * a / 15.0)) * (0.55 + 0.45 * smoothstep(-0.5, 0.4, vn(23.0, int(x0) % 40 + 40)))
        c_all += crease((sc - x0 - wander - U(1.5, 3.5) * np.sin(a / U(10, 18) + U(0, 6))) / slope, dep, U(1.9, 2.5)) * band * (1 - throat)
    # folds round the ankle: where the shaft bends over the quarter, and stacked behind over the heel
    for k, (h0, dep, c0, w0, tilt) in enumerate([(84 + U(0, 3), U(2.6, 3.4), 78, 28, U(0.10, 0.30)), (94 + U(0, 3), U(4.0, 5.0), 60, 46, U(0.0, 0.15)),
                                                 (103 + U(0, 3), U(4.2, 5.2), 30, 50, U(-0.10, 0.05)), (72 + U(0, 4), U(2.4, 3.2), 5, 26, U(-0.2, 0.0)),
                                                 (114 + U(0, 3), U(3.0, 4.0), 82, 34, U(0.15, 0.35))]):
        x = h - h0 - tilt * (s - c0) - 2.4 * np.sin(s / 13.0 + k) - 0.8 * wander
        c_all += crease(x, dep, U(2.4, 3.2)) * np.exp(-np.abs((s - c0) / w0) ** 3) * (1 - throat)
    # the cuff: it sags on the strap, long slack folds running down from the eyelets to the back
    for k in range(5):
        h0, c0 = 122.0 + 11.0 * k + U(-3, 3), U(25, 80)
        x = h - h0 - U(-0.45, 0.35) * (s - c0) - 3.0 * np.sin(s / 17.0 + U(0, 6)) - wander
        c_all += crease(x, U(2.8, 4.0), U(3.0, 4.4)) * np.exp(-np.abs((s - c0) / U(22, 38)) ** 3) * smoothstep(0.0, 10.0, g.out - 14.0) * smoothstep(112, 120, h) * under_hem
    d = soft * np.where(h > 150, np.maximum(under_hem, 0.35), 1.0) + c_all
    cr = cr + smoothstep(0.6, 3.0, -c_all)
    d = d * smoothstep(-6.0, 4.0, g.hz) - (3.2 + 2.6 * toe) * smoothstep(11.0, 0.5, g.hz)   # the leather turns in over the welt
    g.P = g.P + g.N * d[..., None]
    g.refresh()
    g.crease = np.clip(cr, 0, 1)
    g.crest = np.clip(smoothstep(0.5, 2.0, c_all) + 0.6 * smoothstep(0.6, 1.7, soft) * (1 - throat), 0, 1)


def construct(g):
    """The boot's pieces from the shaped grid: {name: (kind, panel dict)}, kinds leather, textile, tongue, rubber; and the
    height the facing and the cuff stand at the lace pairs."""
    cut = Cut(g)
    s, h, a, L, hz, out = (x.reshape(-1) for x in (g.s, g.h, g.a, g.L, g.hz, g.out))
    scoop = below(SCOOP, s, h)
    cap = s + SEAM_BOW * a ** 2 - S_SEAM
    behind = 5.0 - cap                              # what runs under the toe cap stops 5 mm inside its edge
    P, _ = g.across(np.array([g.e1_L * (1 - 0.41)] * 2), np.array([-34.0, 34.0]))
    ff = g.form.ff
    sf, hf = float(ff.s_of(P).mean()), float(ff.h_of(P).mean())
    cuff_low = CUFF_BACK + [(0.5 * (68 + sf), 0.5 * (129 + hf) + 1.0), (sf, hf), (sf + 40, hf + 14)]
    over_cuff = -below(cuff_low, s, h)
    out_p = {}
    fq = np.minimum(out, scoop)
    f_ov, f_ov2 = (np.minimum(below(x, s, h), np.minimum(behind, out)) for x in (OVERLAY, OVERLAY2))
    f_ct = np.minimum(below(COUNTER, s, h), scoop - 1.6)
    Lp, _ = pair_places(g)                          # the facing's inner edge scalloped between the eyelets
    scal = 1.1 * (0.5 - 0.5 * np.cos(2 * np.pi * (L - Lp[0]) / (Lp[1] - Lp[0])))
    stay = np.minimum(corner(out - scal, STAY_W - out, 3.0), np.minimum(behind, 7.0 - over_cuff))
    # packed dirt: along the foot of every edge, in the creases, over the welt
    soil = np.maximum.reduce([np.where(f < 0, np.exp(-(f / 4.2) ** 2), 0.0) for f in (f_ov, f_ov2, f_ct, cap, stay, scoop - 2.0, over_cuff)])
    soil = np.maximum.reduce([soil, 0.75 * cut.col(cut.M, "crease"), 0.9 * np.exp(-np.maximum(hz, 0) / 4.5)])
    cut.M[:, 6 + COLS.index("soil")] = soil
    out_p["Quarter"] = ("leather", panel(cut, fq, LIFT["quarter"], -0.5, rows=(3.2,)))
    out_p["Binding"] = ("leather", panel(cut, np.minimum(np.minimum(scoop + 0.6, 3.0 - scoop), out), LIFT["binding"], 0.0, turn=1.3, puff=0.0))
    out_p["Counter"] = ("leather", panel(cut, f_ct, LIFT["counter"], 1.0, turn=1.5, rows=(2.4, 5.6)))
    out_p["Overlay"] = ("leather", panel(cut, f_ov, LIFT["overlay"], 1.0, turn=1.5, rows=(2.4, 5.6)))
    out_p["Overlay2"] = ("leather", panel(cut, f_ov2, LIFT["overlay2"], 2.0, turn=1.6, rows=(2.4,)))
    out_p["ToeCap"] = ("leather", panel(cut, cap, LIFT["toecap"], 1.0, turn=1.7, puff=0.9, puff_mm=9.0, rows=(2.4, 5.8)))
    out_p["Stay"] = ("stay", panel(cut, stay, LIFT["stay"], 1.0, turn=1.4, rows=(2.2, 21.5)))
    cuff = corner(out - 1.0, over_cuff, 11.0)
    flare = lambda M: FLARE["mm"] * np.exp(-np.maximum(g.gap_out(cut.col(M, "L"), cut.col(M, "a")) - 1.0, 0) / FLARE["reach"]) * \
        smoothstep(*FLARE["top"], cut.col(M, "h"))
    out_p["Cuff"] = ("stay", panel(cut, cuff, LIFT["cuff"], 0.0, turn=1.1, rows=(2.6,), thick=3.0,
                                   extra=lambda M, d: 1.6 * np.exp(-d / 9.0) + flare(M)))
    out_p["Bumper"] = ("rubber", build_bumper(g.form))
    # what shows between them: the padded shaft and ankle, the tongue
    T = cut.T[(fq[cut.T] < 5.0).any(1)]
    M, T, o = compact(cut.M, T, out)
    tg = o[T].mean(1) < 0.0
    out_p["Lining"] = ("base", {"V": M[:, :3], "F": [tuple(int(x) for x in t) for t in T], "M": M, "d": o, "sharp": [],
                                "rows": [], "tongue": tg})
    hp = g.form.ff.h_of(g.across(Lp, np.zeros(len(Lp)))[0])
    tops = {k: LIFT["stay"] + 0.5 if k < 4 else LIFT["cuff"] + 0.5 + FLARE["mm"] * math.exp(-8.5 / FLARE["reach"]) * float(smoothstep(*FLARE["top"], hp[k]))
            for k in range(len(PAIRS))}
    return out_p, tops, {"cuff_front_s_h": [round(sf, 1), round(hf, 1)]}


class Strip:
    """A small table like Cut's over its own points: P, N (rows, columns, 3) and any of COLS."""

    def __init__(self, P, N, **cols):
        nr, nc = P.shape[:2]
        self.M = np.column_stack([P.reshape(-1, 3), N.reshape(-1, 3)] + [np.asarray(cols.get(c, np.zeros((nr, nc))), float).reshape(-1) for c in COLS])
        q = np.arange(nr * nc).reshape(nr, nc)
        q = np.stack([q[:-1, :-1], q[:-1, 1:], q[1:, 1:], q[1:, :-1]], -1).reshape(-1, 4)
        self.T = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
        X = P.reshape(-1, 3)
        if np.einsum("ij,ij->", np.cross(X[self.T[:, 1]] - X[self.T[:, 0]], X[self.T[:, 2]] - X[self.T[:, 0]]), N.reshape(-1, 3)[self.T[:, 0]]) < 0:
            self.T = self.T[:, ::-1]


def build_bumper(form):
    """The rubber tab at the toe: it rises from the sole's front wall over the welt and up the toe cap, a trapezoid with
    rounded corners, thick."""
    ff, b = form.ff, BUMPER
    Q, N, s, step = outline(form)
    i0 = int(np.argmax(s))
    x = np.arange(-46.0, 46.1, 1.2)
    g = (i0 + x / step)
    pick = lambda Y: np.column_stack([np.interp(np.mod(g, len(Q)), np.arange(len(Q) + 1), np.append(Y[:, k], Y[0, k])) for k in range(Y.shape[1])])
    q, n, sv = pick(Q), unit(pick(N)), pick(s[:, None])[:, 0]
    v = np.arange(b["low"] - 2.0, b["top"] + 4.0, 1.1)
    P = np.zeros((len(v), len(x), 3))
    for r, h in enumerate(v):
        z = ff.z_top(sv) + h
        P[r] = np.column_stack([q, z])
        if h > 0:                                  # up the toe cap: from inside, out along the outline's normal
            o = np.column_stack([q - n * 45.0, z])
            hit, _ = form.cast(o, np.column_stack([n, np.zeros(len(n))]), f=form.base, far=70.0, step=0.75)
            P[r] = hit
    for k in range(3):
        for c in range(len(x)):
            P[:, c, k] = gauss1d(P[:, c, k], 1.6)
    Nn = unit(np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0)))
    if (Nn[0] @ np.append(n[len(n) // 2], 0)).mean() < 0:
        Nn = -Nn
    H = np.repeat(v[:, None], len(x), 1)
    X = np.repeat(x[None], len(v), 0)
    f = corner(b["half"] - b["slope"] * np.maximum(H, 0) - np.abs(X), b["top"] - H, b["r"])
    f = np.minimum(f, H - b["low"])
    return panel(Strip(P, Nn, U=X * 0.001, V=H * 0.001, h=ff.h_of(P.reshape(-1, 3)).reshape(H.shape), s=ff.s_of(P.reshape(-1, 3)).reshape(H.shape)),
                 f, LIFT["bumper"], 1.0, turn=1.6, puff=0.0,
                 extra=lambda M, d: 0.9 * np.exp(-((d - 3.0) / 2.0) ** 2) - 1.0 * smoothstep(5.0, 9.0, d))   # a rim round a sunk face


def stitch_rows(lines, pitch=4.2, gap=1.1, shorter=14.0, keep=None):
    """Running stitches along panel()'s rows: (p0, p1, n)."""
    p0, p1, nn = [], [], []
    for P, N in lines:
        L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])
        if L[-1] < shorter:
            continue
        x = np.arange(0.5 * gap, L[-1] - pitch, pitch)
        f = lambda y, Y: np.column_stack([np.interp(y, L, Y[:, k]) for k in range(3)])
        q0, q1, n = f(x, P), f(x + pitch - gap, P), unit(f(x + 0.5 * pitch, N))
        m = np.ones(len(x), bool) if keep is None else keep(q0)
        p0.append(q0[m]), p1.append(q1[m]), nn.append(n[m])
    return np.vstack(p0), np.vstack(p1), np.vstack(nn)


# --------------------------------------------------------------------------- the sole


def outline(form, off_z=1.0, step=1.6):
    """The upper's plan outline at the sole's top, about every `step` mm: (points xy, outward normals xy, s)."""
    ff = form.ff
    psi = 2 * np.pi * np.arange(900) / 900
    D = np.cos(psi)[:, None] * ff.u + np.sin(psi)[:, None] * ff.t
    s = np.full(900, 150.0)
    for _ in range(4):
        z = ff.z_top(s) + off_z
        P, _ = form.cast(ff.xyz(np.full(900, 150.0), np.full(900, float(np.interp(150, form.st, form.tc))), z), D, f=form.base)
        s = ff.s_of(P)
    Q = np.vstack([P[:, :2], P[:1, :2]])
    L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))])
    n = int(round(L[-1] / step))
    g = np.arange(n) * L[-1] / n
    Q = np.column_stack([gauss1d(np.interp(g, L, Q[:, k]), 3.0, wrap=True) for k in (0, 1)])
    T = np.roll(Q, -1, 0) - np.roll(Q, 1, 0)
    N = unit(np.column_stack([T[:, 1], -T[:, 0]]))
    if ((Q - Q.mean(0)) * N).sum() < 0:
        N = -N
    return Q, N, ff.s_of(np.column_stack([Q, np.zeros(n)])), L[-1] / n


SOLE = {"lug": 7.0, "wall": 12.5, "heel_wall": 17.0, "arch": 15.0, "breast": (66.0, 79.0), "fore": (114.0, 140.0)}


def arch(s):
    """How far the sole's underside is raised at s: the open waist between the heel block and the forefoot."""
    return SOLE["arch"] * smoothstep(*SOLE["breast"], s) * smoothstep(SOLE["fore"][1], SOLE["fore"][0], s)


def build_sole(form):
    """Welt, sidewall and underside as one closed body (V, F, face material: 0 the wall, 1 the outsole), and the lug
    blocks (V, F): open gaps cut into the wall between them, as the drawn sole's."""
    ff = form.ff
    Q, N, s, step = outline(form)
    n = len(Q)
    zt, zf = ff.z_top(s), ff.z_bottom(s)
    ar = arch(s)
    heel = smoothstep(90.0, 60.0, s)
    zn = np.minimum(zf + SOLE["wall"] + (SOLE["heel_wall"] - SOLE["wall"]) * heel + 0.45 * ar, zt - 9.0)   # the gaps' top
    zu = np.minimum(zf + SOLE["lug"] + ar, zn - 1.0)                                                   # the underside
    nz = lambda q, z, wl, k: value_noise(np.column_stack([q, z]), wl, k)
    e = WELT + 0.25 * nz(Q, zt, 40.0, 3) - 0.7 * smoothstep(0.55, 0.95, nz(Q, zt, 9.0, 4))      # nicked and rubbed, not extruded
    zm = lambda k: (zt - 6.2) * (1 - k) + (zn + 0.6) * k
    prof = [(-7.0, zt + 1.0), (e - 1.0, zt + 1.0), (e - 0.1, zt + 0.3), (e, zt - 0.8), (e - 0.2, zt - 3.4), (e - 1.6, zt - 4.3),
            (e - 1.6, zt - 5.3), (e - 0.3, zt - 6.2), *[(e - 0.3 + 0.8 * k - 0.8 * smoothstep(0.5, 0.9, nz(Q, zm(k) * 2.0, 9.0, 5 + int(8 * k))), zm(k)) for k in (0.25, 0.5, 0.75)], (e + 0.5, zn + 0.6), (e - 0.1, zn), (e - 7.5, zn - 0.2), (e - 8.0, zu), ]
    R = [np.column_stack([Q + N * np.broadcast_to(o, (n,))[:, None], z]) for o, z in prof]
    ax = ff.xyz(s, np.interp(s, form.st, form.tc), 0.0)[:, :2]
    for fr in (0.55, 0.15):
        R.append(np.column_stack([ax + (Q + N * (WELT - 8.0) - ax) * fr, ff.z_bottom(ff.s_of(np.column_stack([Q, zu]))) + SOLE["lug"] + ar]))
    V = np.vstack(R)
    F, mat = [], []
    for r in range(len(R) - 1):
        for i in range(n):
            j = (i + 1) % n
            F.append((r * n + i, r * n + j, (r + 1) * n + j, (r + 1) * n + i))
            mat.append(1 if r >= 11 else 0)
    F.append(tuple(range(n - 1, -1, -1))), mat.append(0)
    F.append(tuple(range((len(R) - 1) * n, len(R) * n))), mat.append(1)
    a, b, c = V[F[2 * n][0]], V[F[2 * n][1]], V[F[2 * n][3]]
    if np.cross(b - a, c - a)[:2] @ N[0] < 0:
        F = [tuple(reversed(f)) for f in F]
    # the lug blocks round the edge
    g = np.arange(n + 1) * step
    arc = lambda x, Y: np.column_stack([np.interp(np.mod(x, g[-1]), g, np.append(Y[:, k], Y[0, k])) for k in range(Y.shape[1])])
    i0 = int(np.argmax(s))
    edges, lug_edges = np.zeros((len(R), n)), []
    edges[1:4], edges[4] = 1.0, 0.5
    edges[11:13] = 0.8
    pieces, x0 = [], i0 * step - 27.0              # the first is the long plain one under the toe tab

    def layout(k):
        """Block (start, length) round the edge with every pitch scaled by k; and what is left before the first again."""
        x, out = x0, []
        while x < x0 + g[-1] - 8.0:
            sv = float(arc(np.array([x + 7.0]), s[:, None])[0, 0])
            ln, gp = (17.0, 5.4) if sv > 120 else (18.0, 6.0)
            ln, gp = (54.0 if not out else ln * k), gp * k
            out.append((x, ln, sv))
            x += ln + gp
        return out, x0 + g[-1] - x

    blocks = min((layout(k) for k in np.linspace(0.94, 1.06, 49)), key=lambda q: abs(q[1]))[0]   # a whole number round
    for x, ln, sv in blocks:
        if arch(sv) < 5.0:
            m = 13 if ln < 30 else 43
            jit = value_noise(np.array([[x, 0, 0], [x, 50, 0], [x, 90, 0]]), 7.0, 9)
            xs = np.linspace(x + 0.7 * jit[0], x + ln + 0.7 * jit[1], m)
            q, nn, ss = arc(xs, Q), unit(arc(xs, N)), arc(xs, s[:, None])[:, 0]
            top, bot = arc(xs, zn[:, None])[:, 0] + 0.4, ff.z_bottom(ss)
            en = np.where((np.arange(m) == 0) | (np.arange(m) == m - 1), 1.0, 0.0)      # the ends' outer corners eased
            e0, end = WELT + 0.4 * jit[2] - (5.0 if ln > 30 else 0.0), np.minimum(np.arange(m), np.arange(m)[::-1]) * (xs[1] - xs[0])
            bite = lambda z, k: 2.6 * smoothstep(0.30, 0.85, nz(q, z, 6.5, k) + 0.55 * np.exp(-end / 2.0))        # chunks out of the edges
            c0, c1 = bite(bot + 4, 21), bite(bot, 22)
            sec = [(-13.0, top), (e0 + 0.4 - en, top), *[(e0 + 0.5 - en - 0.5 * c0 * w - 0.6 * smoothstep(0.5, 0.9, nz(q, (top + (bot - top) * w) * 2.0, 6.0, 23)), top + (bot + 4.0 - top) * w) for w in (0.35, 0.7, 1.0)],
                   (e0 - 0.6 - 1.2 * en - c0, bot + 1.4 + 0.5 * c1), (e0 - 2.4 - c1, bot + 0.5 * c1), (e0 - 5.0, bot), (-13.0, bot)]
            v = np.stack([np.column_stack([q + nn * np.broadcast_to(o, (m,))[:, None], z]) for o, z in sec], 1)
            k = len(sec)
            f = [(i * k + j, i * k + (j + 1) % k, (i + 1) * k + (j + 1) % k, (i + 1) * k + j) for i in range(m - 1) for j in range(k)]
            f += [tuple(range(k - 1, -1, -1)), tuple(range((m - 1) * k, m * k))]
            v = v.reshape(-1, 3)
            c = v.mean(0)
            A = v[list(f[1])]
            if np.cross(A[1] - A[0], A[3] - A[0]) @ (A.mean(0) - c) < 0:
                f = [tuple(reversed(p)) for p in f]
            pieces.append((v, f))
            w = np.zeros((m, k))
            w[:, 4:7], w[:, 3] = (0.9, 1.0, 0.8), 0.35
            lug_edges.append(np.maximum(w, 0.7 * np.exp(-end / 1.2)[:, None] * (np.arange(k) < 7)).ravel())
    # the tread inside the edge: chevrons under the forefoot, blocks under the heel (seen only from below)
    def block(poly):
        P2 = np.asarray(poly, float)
        if min(np.interp(P2[:, 0], form.st, form.w) - np.abs(P2[:, 1] - np.interp(P2[:, 0], form.st, form.tc))) < 9.0:
            return
        zb = ff.z_bottom(P2[:, 0])
        c = P2.mean(0)
        B2 = c + (P2 - c) * 0.92
        v = np.vstack([ff.xyz(P2[:, 0], P2[:, 1], zb + SOLE["lug"] + 0.8), ff.xyz(B2[:, 0], B2[:, 1], zb)])
        k = len(P2)
        f = [tuple(range(k)), tuple(range(2 * k - 1, k - 1, -1))] + [(i, k + i, k + (i + 1) % k, (i + 1) % k) for i in range(k)]
        A = v[list(f[0])]
        if np.cross(A[1] - A[0], A[2] - A[0])[2] < 0:
            f = [tuple(reversed(p)) for p in f]
        pieces.append((v, f))
    tc = lambda x: float(np.interp(x, form.st, form.tc))
    for s0 in np.arange(178.0, S_TIP - 22.0, 16.0):
        for sg in (1, -1):
            for arm in (1, -1):
                d = np.array([-0.5, arm * 0.866])
                o = np.array([-d[1], d[0]])
                a0 = np.array([s0 + 4.0, tc(s0) + sg * 20.0])
                block([a0 - o * 4.5, a0 + d * 16 - o * 4.5, a0 + d * 16 + o * 4.5, a0 + o * 4.5])
    for s0 in (16.0, 38.0, 58.0):
        for sg in (1, -1):
            c = tc(s0) + sg * 13.0
            block([(s0 - 8.5, c - 9), (s0 + 8.5, c - 9), (s0 + 8.5, c + 9), (s0 - 8.5, c + 9)])
    lug_edges.append(np.zeros(sum(len(v) for v, _ in pieces[len(lug_edges):])))
    return V, F, mat, joined(pieces), {"edges": {"Sole": edges.ravel(), "Lugs": np.concatenate(lug_edges)}, "outline": Q + N * WELT, "s": s, "normal": N, "z_top": zt}


def joined(pieces):
    V, F, b = [], [], 0
    for v, f in pieces:
        V.append(np.asarray(v, float))
        F += [tuple(int(i) + b for i in q) for q in f]
        b += len(v)
    return np.vstack(V), F


# --------------------------------------------------------------------------- laces


def cord(path, r, sides=8, squash=0.86, normals=None):
    """A round cord along the path, slightly flattened toward the surface, its ends closed."""
    P = np.asarray(path, float)
    T = unit(np.gradient(P, axis=0))
    if normals is None:
        nn = np.cross(T[0], [0.0, 0.0, 1.0] if abs(T[0, 2]) < 0.9 else [1.0, 0.0, 0.0])
        Nn = [nn]
        for k in range(1, len(P)):
            Nn.append(unit(Nn[-1] - T[k] * (Nn[-1] @ T[k])))
        Nn = np.array(Nn)
    else:
        Nn = np.asarray(normals, float)
    Nn = unit(Nn - T * np.einsum("ij,ij->i", Nn, T)[:, None])
    B = np.cross(T, Nn)
    a = 2 * np.pi * np.arange(sides) / sides
    V = (P[:, None] + r * squash * np.sin(a)[None, :, None] * Nn[:, None] + r * np.cos(a)[None, :, None] * B[:, None]).reshape(-1, 3)
    n = len(P)
    F = [(k * sides + j, k * sides + (j + 1) % sides, (k + 1) * sides + (j + 1) % sides, (k + 1) * sides + j)
         for k in range(n - 1) for j in range(sides)]
    F += [tuple(range(sides - 1, -1, -1)), tuple(range((n - 1) * sides, n * sides))]
    return V, F


LACE_R = 1.9
# the eyelet pairs, lowest first: share of the way from the lowest pair (0) to the rim (1), arc outside the opening's edge
PAIRS = [(0.00, 11.0), (0.115, 11.0), (0.23, 11.0), (0.345, 11.0), (0.51, 9.5), (0.665, 9.5), (0.82, 9.5)]   # four on the facing, three on the cuff


def pair_places(g):
    L = np.array([g.e1_L * (1 - f) for f, _ in PAIRS])
    return L, 0.5 * g.gap(L) + np.array([o for _, o in PAIRS])


def build_laces(g, holes, tops, seed):
    """holes {(k, side): the eyelet's middle on the facing}; tops {k: the facing's lift there}."""
    rng = np.random.default_rng(seed)
    L, A = pair_places(g)
    r, pieces = LACE_R, []
    rec = 0.0

    def strand(k0, s0, k1, s1, over, n=30, bow=0.0):
        """From one hole to another over the tongue: `over` mm above the straight chord's rest height mid-way."""
        x = np.linspace(0, 1, n)
        l = L[k0] + (L[k1] - L[k0]) * x + bow * np.sin(np.pi * x)
        a = s0 * A[k0] + (s1 * A[k1] - s0 * A[k0]) * x
        edge = smoothstep(0.5 * g.gap(l) - 5.0, 0.5 * g.gap(l) + 2.0, np.abs(a))
        top = tops[k0] + (tops[k1] - tops[k0]) * x
        lift = rec + (top + r * 0.9) * edge + over * (1 - edge)
        P, N = g.across(l, a, lift)
        for k in range(3):
            P[:, k] = gauss1d(P[:, k], 2.0)
        w = smoothstep(0.0, 0.10, np.minimum(x, 1 - x))[:, None]     # down into the holes at both ends
        q = np.where((x < 0.5)[:, None], holes[(k0, s0)], holes[(k1, s1)])
        return P * w + (q - N * 1.2) * (1 - w), N

    for k in range(4):                             # the bars, each slack in its own way: round over the tongue, no two parallel
        P, N = strand(k, 1.0, k, -1.0, 2.2 + r + float(rng.uniform(0, 2.2)), bow=float(rng.uniform(-3.4, 2.6)))
        pieces.append(cord(P, r * 1.15, normals=N))
    top = len(PAIRS) - 1
    for k in (3,):                                 # a loose cross at the ankle, then bars up the cuff
        for sg in (1.0, -1.0):
            P, N = strand(k, sg, k + 1, -sg, 2.6 + r + (4.6 if (sg > 0) == (k % 2 == 1) else 0.0), bow=float(rng.uniform(-3.5, 3.5)))
            pieces.append(cord(P, r, normals=N))
    for k in (4, 5):
        P, N = strand(k, 1.0, k, -1.0, 3.0 + r, bow=float(rng.uniform(-3.0, 3.0)))
        pieces.append(cord(P, r, normals=N))
    # the bow, tied at the top pair: a knot, and from it a fan of long strands (two loops, two ends) hung nearly straight to
    # the facings, standing off the ankle's hollow so that they throw shadows on the tongue
    Lk, hk = L[top] + 3.0, 8.5
    K, Nk = g.across(np.array([Lk]), np.array([float(rng.uniform(-2.5, 2.5))]), hk)
    K, Nk = K[0], Nk[0]
    for sg in (1.0, -1.0):
        x = np.linspace(0, 1, 16)
        P, N = g.across(L[top] + (Lk - L[top]) * x + 1.5 * np.sin(np.pi * x), sg * A[top] * (1 - x), tops[top] * (1 - x) + r + (hk - r) * x ** 0.7)
        P[0] = holes[(top, sg)]
        pieces.append(cord(P, r, normals=N))
    up = unit(g.across(np.array([Lk - 6.0]), np.array([0.0]))[0][0] - g.across(np.array([Lk + 6.0]), np.array([0.0]))[0][0])
    la = np.cross(up, Nk)
    th = np.linspace(0, 2 * np.pi, 34)
    for k, (ra, rb, tw) in enumerate(((4.8, 3.8, 0.5), (4.0, 4.6, -0.7), (3.2, 3.6, 1.4))):   # the knot: wraps of the cord
        d1, d2 = la * math.cos(tw) + up * math.sin(tw), -la * math.sin(tw) * 0.5 + up * math.cos(tw) * 0.8 + Nk * 0.55
        pieces.append(cord(K + np.cos(th)[:, None] * d1 * ra + np.sin(th)[:, None] * unit(d2) * rb * 0.9, r * 1.05))

    def hang(l1, a1, lift1, wd, tight, n=44, loop=True, r=r * 0.92, turn=0.0):
        """A loop (two legs `wd` apart at the widest) or an end from the knot to (l1, a1), `tight` of the way to the straight line."""
        u = np.linspace(0, 1, n)
        f = 0.5 * (1 - np.cos(2 * np.pi * u)) if loop else u
        l, a = Lk + (l1 - Lk) * f, a1 * f + turn * np.sin(np.pi * f)
        S0, N = g.across(l, a, 0.0)
        E = g.across(np.array([l1]), np.array([a1]), lift1)[0][0]
        edge = smoothstep(0.5 * g.gap(l) - 5.0, 0.5 * g.gap(l) + 2.0, np.abs(a))
        base = (tops[3] + r * 1.6) * edge + (3.0 + r) * (1 - edge)
        P = tight * (K + (E - K) * f[:, None]) + (1 - tight) * (S0 + N * np.maximum(base, hk * (1 - f) ** 3)[:, None])
        side = unit(np.cross(unit(E - K), N))
        if loop:
            P = P + side * (wd * np.sin(2 * np.pi * u) * np.sqrt(np.maximum(f, 0)))[:, None]
        else:
            P = P + side * (wd * np.sin(2.6 * np.pi * u) * u)[:, None]
        up_ = np.einsum("ij,ij->i", P - S0, N)
        P = P + N * np.maximum(base - up_, 0)[:, None] * smoothstep(0.0, 0.12, f)[:, None]
        for k in range(3):
            P[:, k] = gauss1d(P[:, k], 1.6)
        pieces.append(cord(P, r, normals=N))
        return P

    U = lambda a, b: float(rng.uniform(a, b))
    for sg in (1.0, -1.0):
        l1 = L[3] + (L[4] - L[3]) * U(-0.15, 0.45)
        hang(l1, sg * (0.5 * float(g.gap(l1)) + U(-1, 5)), tops[3] + r * 1.4, U(2.6, 4.2), U(0.55, 0.75), turn=sg * U(-1, 3))
        l2 = L[3] + (L[4] - L[3]) * U(-0.5, 0.8)
        P = hang(l2, sg * (0.5 * float(g.gap(l2)) - U(4, 12)), tops[3] + r, U(0.8, 2.0), U(0.45, 0.7), n=30, loop=False, turn=sg * U(2, 6))
        pieces.append(cord(P[-1] + np.outer(np.linspace(-2, 12, 5), unit(P[-1] - P[-3])), r * 0.8))   # its aglet
    return joined(pieces)
