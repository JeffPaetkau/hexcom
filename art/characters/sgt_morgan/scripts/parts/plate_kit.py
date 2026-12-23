"""Hard armour plates authored from the drawing (2026-12-22; armour.md section 15).

A View turns what is read off a reference crop (pixels of the crop scaled to 1500 high, and a depth in mm toward the hero
camera from the limb's joint) into the limb bone's rest space, so a plate's corners are typed in as they are drawn and stay
rigid on the bone in every pose. cage_field() lofts a small cage of such corners into a carrier_kit.Field (straight, creased
facets where a row or column is crisp, a spline elsewhere). PlateField.plate() lays one solid piece on it: a real wall, a
chamfered edge, mesh lines along the creases, slots cut in, a closed back, and the per-vertex attributes the material wears
by: ed (mm from an edge, a crease or a slot's lip / 20), al (mm along the edge), cav (depth under neighbours, 1 in a slot).
"""
import math

import numpy as np

import common as C
import gear_common as G
import carrier_kit as K


class View:
    """Pixels of a reference crop (1500 high) + depth toward the camera <-> the rest space (mm) of one bone, in the CURRENT hero
    pose. rows: image right, image up and toward the camera as directions in the bone's rest space. limb: ((x, y, z) of the
    limb's two ends as they lay when the piece was authored, the same now): a corner keeps its place along the limb and its
    offsets from it, so the layout follows a new pose and still faces the camera as drawn."""

    def __init__(self, J, p0, ex, ey, dist, rows, shift=(0.0, 0.0, 0.0), limb=None, turn=0.0, axis=None):
        self.J, self.p0, self.dist, self.R = np.asarray(J, float), np.asarray(p0, float), dist, np.asarray(rows, float)
        self.A = np.array([ex, ey], float).T
        self.Ai = np.linalg.inv(self.A)
        self.shift = np.asarray(shift, float)
        self.limb = None if limb is None else [np.asarray(q, float) for q in limb]
        self.T = np.eye(3)                                   # the whole layout turned round the limb (deg)
        if turn:
            a = G.unit(np.asarray(axis, float))
            X = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
            f = math.radians(turn)
            self.T = np.eye(3) + math.sin(f) * X + (1 - math.cos(f)) * X @ X

    def rest(self, q):
        q = np.asarray(q, float)
        sh = q.shape
        q = q.reshape(-1, 3) + self.shift
        if self.limb is not None:
            a0, a1, b0, b1 = self.limb
            t = ((q[:, 1] - a0[1]) / (a1[1] - a0[1]))[:, None]
            q = q - (a0 + (a1 - a0) * t) + (b0 + (b1 - b0) * t)
        k = (self.dist - q[:, 2]) / self.dist
        ab = ((q[:, :2] - self.p0) * k[:, None]) @ self.Ai.T
        return (self.J + np.column_stack([ab, q[:, 2]]) @ self.R @ self.T.T).reshape(sh)

    def px(self, P):
        P = np.asarray(P, float)
        sh = P.shape
        L = (P.reshape(-1, 3) - self.J) @ self.T @ self.R.T
        k = self.dist / (self.dist - L[:, 2])
        q = np.column_stack([self.p0 + (L[:, :2] @ self.A.T) * k[:, None], L[:, 2]])
        if self.limb is not None:
            a0, a1, b0, b1 = self.limb
            t = ((q[:, 1] - b0[1]) / (b1[1] - b0[1]))[:, None]
            q = q - (b0 + (b1 - b0) * t) + (a0 + (a1 - a0) * t)
        return (q - self.shift).reshape(sh)


def bone_mats(rig, names):
    """{bone: 4 x 4 in mm, rest world -> posed world} in the rig's current pose."""
    out = {}
    for n in names:
        pb = rig.pose.bones[n]
        m = np.array(rig.matrix_world @ pb.matrix @ pb.bone.matrix_local.inverted() @ rig.matrix_world.inverted())
        m[:3, 3] *= 1000.0
        out[n] = m
    return out


def hero_views(rig):
    """What every View needs, read from the hero camera and the hero pose: {(side, bone): dict} with the crop's scale, the
    camera's axes in the bone's rest space and the limb's ends. Leaves the rig at rest."""
    import bpy
    from eval import camera
    sc = bpy.context.scene
    reg = camera.load_registry()
    C.rest_pose(rig)
    C.apply_hero_pose(rig)
    out = {}
    for s in ("L", "R"):
        camera.apply(reg.get(f"ref.arm_{s}"), sc, percent=100)
        bpy.context.view_layer.update()
        cam = sc.camera
        dg = bpy.context.evaluated_depsgraph_get()
        W, H = sc.render.resolution_x, sc.render.resolution_y
        Cw = np.array(cam.matrix_world)
        PM = np.array(cam.calc_matrix_camera(dg, x=W, y=H)) @ np.linalg.inv(Cw)
        cpos, k = Cw[:3, 3] * 1000.0, 1500.0 / H

        def proj(X):
            h = PM @ np.append(np.asarray(X, float) / 1000.0, 1.0)
            return np.array([(h[0] / h[3] * 0.5 + 0.5) * W * k, (0.5 - h[1] / h[3] * 0.5) * H * k])
        bones = ("upperarm01", "lowerarm01", "wrist")
        B = bone_mats(rig, [f"{b}.{s}" for b in bones])
        jr = {b: C.bone_mm(f"{b}.{s}") for b in bones}
        jp = {b: B[f"{b}.{s}"][:3, :3] @ jr[b] + B[f"{b}.{s}"][:3, 3] for b in bones}
        for b, nxt in (("upperarm01", "lowerarm01"), ("lowerarm01", "wrist")):
            J = jp[b]
            n = cpos - J
            dist = float(np.linalg.norm(n))
            n /= dist
            up = G.unit(Cw[:3, 1] - n * (Cw[:3, 1] @ n))
            rt = np.cross(up, n)
            p0 = proj(J)
            R = np.array([rt, up, n]) @ B[f"{b}.{s}"][:3, :3]
            e = jp[nxt]
            out[s, b] = dict(J=jr[b], p0=p0, ex=proj(J + rt) - p0, ey=proj(J + up) - p0, dist=dist, rows=R,
                             ends=(np.append(p0, 0.0), np.append(proj(e), (e - J) @ n)))
    C.rest_pose(rig)
    return out


def hermite(t, X, crisp, tt):
    """Interpolate X (n, ..) at nodes t with a cubic Hermite spline; crisp (n,) 1 = a corner at that node, 0 = smooth."""
    n = len(t)
    X = np.asarray(X, float)
    sec = [(X[i + 1] - X[i]) / (t[i + 1] - t[i]) for i in range(n - 1)]
    m = [sec[0]]
    for i in range(1, n - 1):
        h0, h1 = t[i] - t[i - 1], t[i + 1] - t[i]
        m.append((sec[i - 1] * h1 + sec[i] * h0) / (h0 + h1))
    m.append(sec[-1])
    out = np.zeros((len(tt),) + X.shape[1:])
    i = np.clip(np.searchsorted(t, tt, side="right") - 1, 0, n - 2)
    for k in range(n - 1):
        s = i == k
        if not s.any():
            continue
        h = t[k + 1] - t[k]
        x = ((tt[s] - t[k]) / h).reshape((-1,) + (1,) * (X.ndim - 1))
        a = (1 - crisp[k]) * m[k] + crisp[k] * sec[k]
        b = (1 - crisp[k + 1]) * m[k + 1] + crisp[k + 1] * sec[k]
        out[s] = ((1 + 2 * x) * (1 - x) ** 2 * X[k] + x * (1 - x) ** 2 * h * a + x * x * (3 - 2 * x) * X[k + 1] -
                  x * x * (1 - x) * h * b)
    return out


def fitted(rows, coll, name, centre, trees, gap=5.0, view=None, pull=None, **kw):
    """cage_field, its corners first moved out where the drawn depth would put the plate inside the real arm: each corner by
    the worst shortfall in the cells round it, so facets and creases stay straight. Returns (field, {"max": mm, "mean": mm})."""
    from mathutils import Vector
    P = np.asarray(rows, float)
    P = view.rest(P) if view is not None else P.copy()
    P0 = P.copy()
    for _ in range(7):
        F = cage_field(P, coll, name, centre, g=3.0, **kw)
        st = 2
        need = np.zeros(F.S.shape[:2])
        for j in range(0, F.S.shape[0], st):
            for i in range(0, F.S.shape[1], st):
                n = F.N[j, i]
                p = F.S[j, i] + n * 70.0
                for tr in trees:
                    h = tr.ray_cast(Vector(p), Vector(-n), 100.0)
                    if h[0] is not None:
                        need[j, i] = max(need[j, i], 70.0 - h[3] + gap)
        if need.max() < 0.5:
            break
        move = np.zeros(P.shape)
        for r in range(P.shape[0]):
            for k in range(P.shape[1]):
                u, v = F.un[k], F.vn[r]
                du = max(F.un[min(k + 1, P.shape[1] - 1)] - u, u - F.un[max(k - 1, 0)], 1.0)
                dv = max(F.vn[min(r + 1, P.shape[0] - 1)] - v, v - F.vn[max(r - 1, 0)], 1.0)
                A, B = np.meshgrid(F.us, F.vs)
                w = np.clip(1 - np.abs(A - u) / du, 0, 1) * np.clip(1 - np.abs(B - v) / dv, 0, 1)
                move[r, k] = F.normal(u, v) * float((need * w).max()) * 1.05
        P = P + move
    for k, (g_, share) in (pull or {}).items():                # and columns brought in to touch: {column: (stand-off mm, share)}
        F = cage_field(P, coll, name, centre, g=3.0, **kw)
        for r in range(P.shape[0]):
            n = F.normal(F.un[k], F.vn[r])
            p = P[r, k] + n * 70.0
            hit = [h[3] for h in (tr.ray_cast(Vector(p), Vector(-n), 130.0) for tr in trees[1:2]) if h[0] is not None]
            if hit and min(hit) - 70.0 > g_:
                P[r, k] -= n * (min(hit) - 70.0 - g_) * share
    F = cage_field(P, coll, name, centre, **kw)
    F.view = view
    d = np.linalg.norm(P - P0, axis=2)
    return F, {"max": round(float(d.max()), 1), "mean": round(float(d.mean()), 1)}


def cage_field(rows, coll, name, centre, crisp_u=(), crisp_v=(), g=1.5, view=None, fillet=1.0):
    """rows: R x K x 3 (rest mm, or view pixels and depth when `view` is given). crisp_u / crisp_v: {column or row index:
    sharpness 0-1 or an array along it}. centre: a rest point inside the limb (which side is out)."""
    P = np.asarray(rows, float)
    if view is not None:
        P = view.rest(P)
    nr, nk = P.shape[:2]
    lu = np.linalg.norm(np.diff(P, axis=1), axis=2).mean(0)
    lv = np.linalg.norm(np.diff(P, axis=0), axis=2).mean(1)
    un = np.concatenate([[0], np.cumsum(np.maximum(np.round(lu / g), 2))]) * g
    vn = np.concatenate([[0], np.cumsum(np.maximum(np.round(lv / g), 2))]) * g
    cu, cv = np.zeros((nr, nk)), np.zeros((nk, nr))
    for k, w in dict(crisp_u).items():
        cu[:, k] = w
    for r, w in dict(crisp_v).items():
        cv[:, r] = w
    us, vs = np.arange(0, un[-1] + g / 2, g), np.arange(0, vn[-1] + g / 2, g)
    A = np.stack([hermite(un, P[r], cu[r], us) for r in range(nr)])              # nr x nu x 3
    # crispness along v at each u, from the columns
    cvu = np.stack([np.interp(us, un, cv[:, r]) for r in range(nr)])
    S = np.zeros((len(vs), len(us), 3))
    for i in range(len(us)):
        S[:, i] = hermite(vn, A[:, i], cvu[:, i], vs)
    if fillet > 0:
        S[1:-1, 1:-1] = K.smooth(S, 0.45 * fillet)[1:-1, 1:-1]
    N = np.cross(np.gradient(S, axis=1), np.gradient(S, axis=0))
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    if float(((S - np.asarray(centre, float)) * N).sum()) < 0:
        N = -N
    N = K.smooth(N, 1.2)
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    F = PlateField(us, vs, S, N, coll, name)
    F.un, F.vn, F.view = un, vn, view
    F.creases = []
    for k in range(1, nk - 1):
        v = [vn[r] for r in range(nr) if cu[r, k] > 0.5]
        if len(v) > 1:
            F.creases.append(np.array([(un[k], min(v)), (un[k], max(v))]))
    for r in range(1, nr - 1):
        u = [un[k] for k in range(nk) if cv[k, r] > 0.5]
        if len(u) > 1:
            F.creases.append(np.array([(min(u), vn[r]), (max(u), vn[r])]))
    return F


class PlateField(K.Field):
    creases = ()
    view = None

    def uv(self, pts):
        """Field coordinates of points read off the drawing (pixels of the view), on what is laid so far."""
        V = self.view.px(self.S)
        n = self.view.R[2] @ self.view.T.T
        face = (self.N @ n) > 0.02
        out = []
        for p in np.atleast_2d(np.asarray(pts, float)):
            d = np.where(face, np.hypot(V[..., 0] - p[0], V[..., 1] - p[1]), 1e9)
            j, i = np.unravel_index(np.argmin(d), d.shape)
            u, v = self.us[i], self.vs[j]
            for _ in range(6):                               # refine on the bilinear surface
                q = self.view.px(self.base([u], [v]))[0, :2]
                qu = self.view.px(self.base([u + 1.0], [v]))[0, :2] - self.view.px(self.base([u - 1.0], [v]))[0, :2]
                qv = self.view.px(self.base([u], [v + 1.0]))[0, :2] - self.view.px(self.base([u], [v - 1.0]))[0, :2]
                M = np.array([qu, qv]).T / 2.0
                if abs(np.linalg.det(M)) < 0.05:
                    break
                du, dv = np.linalg.solve(M, p - q)
                u = float(np.clip(u + np.clip(du, -3, 3), self.us[0], self.us[-1]))
                v = float(np.clip(v + np.clip(dv, -3, 3), self.vs[0], self.vs[-1]))
            out.append((u, v))
        return np.array(out)

    def plate(self, name, outline, thick, mat, chamfer=(2.5, 1.8), rim=None, cuts=(), under=None, gap=0.0, drape=0.0,
              spacing=5.0, step=2.4, corner=0.0, hfun=None, flat=False, sink=0.6, raster=True, crease=True, cav=0.0,
              crease_r=1.2, lip=0.45, smooth_outline=False, sharp=32.0, crease_wear=2.0, bow=0.0, on_top=True, mitre=False, corners=None):
        """A solid plate. outline: (u, v) mm; chamfer: (width, drop) of the edge's bevel; rim: (width, height) of a raised
        border; cuts: [(polygon, depth)] slots and recesses (depth < 0: a raised land); under: the closed back this many mm
        below the face (None: walls run down to what lies below); lip: how far the back is chamfered; bow: a crown (mm)
        toward the middle; crease_wear: mm added to a crease's distance in `ed` (0 wears as an edge), or a function of the crease; mitre: mesh lines up the
        corners of a wide chamfer, for a faceted boss; corners: points that wear as corners
        beside the outline's own (attribute cor, mm from the nearest / 60)."""
        from mathutils import Vector
        from mathutils.geometry import delaunay_2d_cdt
        P = np.asarray(outline, float)
        if np.any(np.asarray(corner) > 0):
            P = K.round_poly(P, corner, n=4)
        if K.area(P) < 0:
            P = P[::-1]
        P0 = P.copy()
        P = K.spline(P, step, closed=True) if smooth_outline else edge_resample(P, step)
        n = len(P)
        cw, cd = chamfer
        ring_at = [cw, cw + 0.9]
        if cw > 1.2:
            ring_at = [0.25 * cw] + ring_at
        if rim:
            ring_at += [rim[0], rim[0] + 0.9]
        ring_at += [ring_at[-1] + 2.5]
        T = np.roll(P, -1, axis=0) - np.roll(P, 1, axis=0)
        T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9)
        Nin = np.column_stack([-T[:, 1], T[:, 0]])
        L = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])
        feats, edges, al = [P], [(i, (i + 1) % n) for i in range(n)], [L[:n]]
        cnt = n
        cutp = []
        for poly, depth in cuts:
            q = np.asarray(poly, float)
            q = q if K.area(q) > 0 else q[::-1]
            q = edge_resample(q, 1.8)
            cutp.append((q, depth))
            t = np.roll(q, -1, axis=0) - np.roll(q, 1, axis=0)
            t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
            nin = np.column_stack([-t[:, 1], t[:, 0]])
            for off in (0.0, 0.6):
                r = q + nin * off
                if off and (K.poly_dist(r, q) < off * 0.5).any():
                    continue
                feats.append(r)
                al.append(np.zeros(len(r)))
                edges += [(cnt + i, cnt + (i + 1) % len(r)) for i in range(len(r))]
                cnt += len(r)
        lines = [np.asarray(c, float) for c in (self.creases if crease else ())]
        if mitre:
            for i in range(len(P0)):
                a, b, c = P0[i - 1], P0[i], P0[(i + 1) % len(P0)]
                d1, d2 = G.unit(b - a), G.unit(c - b)
                if abs(d1[0] * d2[1] - d1[1] * d2[0]) < 0.12:
                    continue
                m = np.array([-d1[1] - d2[1], d1[0] + d2[0]])
                m /= np.linalg.norm(m)
                k = m @ np.array([-d1[1], d1[0]])
                lines.append(np.array([b + m * 0.8 / k, b + m * chamfer[0] / k]))
        for ln in lines:
            m = max(int(np.linalg.norm(ln[-1] - ln[0]) / 2.6), 1)
            c = K.resample(ln, max(np.linalg.norm(ln[-1] - ln[0]) / m, 0.5))
            d = (c[-1] - c[0]) / max(np.linalg.norm(c[-1] - c[0]), 1e-9)
            nn = np.array([-d[1], d[0]])
            for o in (0.0, -crease_r, crease_r):
                r = c + nn * o
                r = r[K.poly_dist(r, P) > 0.6]
                if len(r) < 2:
                    continue
                feats.append(r)
                al.append(np.zeros(len(r)))
                edges += [(cnt + i, cnt + i + 1) for i in range(len(r) - 1) if np.linalg.norm(r[i + 1] - r[i]) < 4.0]
                cnt += len(r)
        hard = np.concatenate(feats)
        pts, als = [hard], list(al)
        inner = np.concatenate(feats[1:]) if len(feats) > 1 else np.zeros((0, 2))

        def far(Q, d):
            if not len(inner) or not len(Q):
                return np.ones(len(Q), bool)
            return np.array([np.min((inner[:, 0] - q[0]) ** 2 + (inner[:, 1] - q[1]) ** 2) > d * d for q in Q])
        for r in ring_at:
            Q = P + Nin * r
            d = K.poly_dist(Q, P)
            ok = (d > r * 0.94) & far(Q, 0.55)
            pts.append(Q[ok])
            als.append(L[:n][ok])
        lo, hi = P.min(0), P.max(0)
        rows = np.arange(lo[1], hi[1] + spacing, spacing * 0.866)
        gr = np.array([(a + (spacing / 2 if j % 2 else 0), b) for j, b in enumerate(rows)
                       for a in np.arange(lo[0], hi[0] + spacing, spacing)])
        d = K.poly_dist(gr, P)
        gr = gr[d > ring_at[-1] + 0.45 * spacing]
        gr = gr[far(gr, 0.42 * spacing)]
        pts.append(gr)
        als.append(np.zeros(len(gr)))
        A0, al0 = np.concatenate(pts), np.concatenate(als)
        res = delaunay_2d_cdt([Vector(p) for p in A0], edges, [tuple(range(n))], 1, 1e-4, True)
        A = np.array([tuple(v) for v in res[0]])
        F = [tuple(f) for f in res[2]]
        ov = res[3]
        al = np.array([al0[o[0]] if len(o) and o[0] < len(al0) else 0.0 for o in ov])
        ed = np.maximum(K.poly_dist(A, P), 0.0)
        ed[ed < 0.02] = 0.0
        tri = np.array([f[:3] for f in F])
        ar = (A[tri[:, 1], 0] - A[tri[:, 0], 0]) * (A[tri[:, 2], 1] - A[tri[:, 0], 1]) - (A[tri[:, 2], 0] - A[tri[:, 0], 0]) * (A[tri[:, 1], 1] - A[tri[:, 0], 1])
        F = [f if q > 0 else f[::-1] for f, q in zip(F, ar)]
        self.k += 1
        seed = 100 + self.k
        env = K.smooth(K.dilate(self.H, int(math.ceil(drape))), drape) if drape > 0 else self.H
        env = np.maximum(env, self.H) if on_top else np.zeros_like(self.H)
        half = max(float(ed.max()), 1.0)

        def top(a, b, e):
            q = np.column_stack([a, b])
            h = thick - cd * (1 - np.clip(e / max(cw, 1e-6), 0, 1))
            if rim:
                h = h + rim[1] * (np.clip(e / max(cw, 1e-6), 0, 1) - np.clip((e - rim[0]) / 0.9, 0, 1))
            if bow:
                h = h + bow * (1 - (1 - np.clip(e / half, 0, 1)) ** 2)
            if hfun is not None:
                h = h + hfun(a, b)
            for poly, depth in cutp:
                h = h - depth * np.clip(K.poly_dist(q, poly) / 0.6, 0, 1)
            return h
        u, v = A[:, 0], A[:, 1]
        lift = self._bil(env, u, v) + gap
        level = None
        if flat:
            q = np.column_stack([u, v])
            level = float(np.max(self._bil(self.H, u, v))) + gap
            lift = np.full(len(u), level)
        ht = lift + top(u, v, ed)
        Bp, Bn = self.base(u, v), self.normal(u, v)
        verts, faces = list(Bp + Bn * ht[:, None]), list(F)
        wear = ed.copy()
        incut = np.zeros(len(A))
        for poly, depth in cutp:
            dd = K.poly_dist(A, poly)
            wear = np.minimum(wear, np.where(dd < 0, -dd + 3.2, 6.0))          # a slot keeps a clean dark edge
            if depth > 0:
                incut = np.maximum(incut, np.clip(dd / 0.6, 0, 1))
        if mitre:                                            # the boss's face has an edge of its own
            wear = np.minimum(wear, np.abs(ed - cw) + (2.0 if callable(crease_wear) else crease_wear))
        for ln in lines:
            c = K.resample(ln, 1.5)
            dd = np.sqrt(np.min(((A[:, None, :] - c[None]) ** 2).sum(2), axis=1))
            wear = np.minimum(wear, dd + (crease_wear(ln) if callable(crease_wear) else crease_wear))
        hs, eda, ala, uv2, anc, cv_ = list(ht), list(wear), list(al), [tuple(q) for q in A], list(Bp), list(np.maximum(incut, cav))
        nb = {}
        for f in F:
            for i in range(len(f)):
                nb[(f[i], f[(i + 1) % len(f)])] = 1
        bnd = [e_ for e_ in nb if (e_[1], e_[0]) not in nb]
        low = {}
        for i in sorted({i for e_ in bnd for i in e_}):
            if under is None:
                hb = float(self._bil(self.H, u[i], v[i])) - sink
                hb = max(min(hb, ht[i] - 0.3), ht[i] - self.max_wall)
            else:
                hb = float(ht[i]) - (under - cd) * (1 - lip * 0.3)
            low[i] = len(verts)
            verts.append(Bp[i] + Bn[i] * hb)
            hs.append(hb)
            eda.append(min(1.0 + ht[i] - hb, 6.0))
            ala.append(al[i])
            uv2.append((A[i][0] + 0.7 * (ht[i] - hb), A[i][1] + 0.7 * (ht[i] - hb)))
            anc.append(Bp[i])
            cv_.append(max(0.75, cav))
        for i, j in bnd:
            faces.append((j, i, low[i], low[j]))
        if under is not None:
            off = {}
            for i in range(len(A)):
                if i in low:
                    off[i] = low[i]
                    continue
                off[i] = len(verts)
                hb = float(lift[i]) + thick - under + (hfun(np.array([u[i]]), np.array([v[i]]))[0] if hfun is not None else 0.0)
                verts.append(Bp[i] + Bn[i] * hb)
                hs.append(hb)
                eda.append(6.0)
                ala.append(0.0)
                uv2.append(tuple(A[i]))
                anc.append(Bp[i])
                cv_.append(1.0)
            faces += [tuple(off[i] for i in f[::-1]) for f in F]
        verts = np.array(verts)
        f0 = np.array([verts[list(f)][:3] for f in F])
        nn = np.cross(f0[:, 1] - f0[:, 0], f0[:, 2] - f0[:, 0])
        if float((nn * np.array([Bn[f[0]] for f in F])).sum()) < 0:
            faces = [f[::-1] for f in faces]
        ob = C.mesh_object(name, verts, faces, self.coll, mat=mat, smooth=True)
        ob.data.set_sharp_from_angle(angle=math.radians(sharp))
        rnd = np.random.default_rng(seed + (hash_name(name) % 997)).uniform(0, 1, 2)
        self._attrs(ob.data, np.array(eda), np.array(ala), np.array(uv2), rnd, None, lo, hi)
        ob.data.attributes["cav"].data.foreach_set("value", np.array(cv_, np.float32))
        cor = [P0[i] for i in range(len(P0)) if abs(np.cross(G.unit(P0[i] - P0[i - 1]), G.unit(P0[(i + 1) % len(P0)] - P0[i]))) > 0.35]
        cor = np.array(cor + list(np.asarray(corners, float) if corners is not None else [])) if (cor or corners is not None) else P0[:1]
        q2 = np.array(uv2)
        ob.data.attributes.new("down", "FLOAT", "POINT").data.foreach_set("value", np.clip(q2[:, 1] / self.vs[-1], 0, 1).astype(np.float32))
        cd_ = np.sqrt(((q2[:, None, :] - cor[None]) ** 2).sum(2).min(1))
        ob.data.attributes.new("cor", "FLOAT", "POINT").data.foreach_set("value", np.clip(cd_ / 60.0, 0, 1).astype(np.float32))
        self.made.append((ob, np.array(anc), np.array(uv2)[:, 0], np.array(uv2)[:, 1], np.array(hs)))
        ob["plate_cav"] = 1
        if raster:
            self._raster(P, lambda a, b: (a, b), lambda a, b, e, uu, vv: top(a, b, e), env if not flat else np.full_like(env, level - gap), gap)
        return ob

    def cavity(self, reach=7.0, depth=7.0):
        """As carrier_kit's, but the slots' own cavity stays."""
        Hs = K.smooth(K.dilate(self.H, int(round(reach / self.gu * 0.6))), reach / self.gu * 0.6)
        for ob, _a, u, v, h in self.made:
            c = np.clip((self._bil(Hs, u, v) - h - 0.6) / depth, 0, 1)
            at = ob.data.attributes["cav"]
            old = np.zeros(len(h), np.float32)
            at.data.foreach_get("value", old)
            at.data.foreach_set("value", np.maximum(old, c).astype(np.float32))


def hash_name(s):
    h = 7
    for ch in s:
        h = (h * 31 + ord(ch)) % 1000003
    return h


def edge_resample(P, step):
    """A closed polygon resampled edge by edge, every corner kept."""
    out = []
    for i in range(len(P)):
        a, b = P[i], P[(i + 1) % len(P)]
        m = max(int(round(np.linalg.norm(b - a) / step)), 1)
        out += [a + (b - a) * k / m for k in range(m)]
    return np.array(out)


def slot(c, L, w, deg=0.0, n=4):
    """A slot (rounded rectangle) L long along v, w wide, centred at c, turned deg."""
    r = 0.5 * w
    q = []
    for s, a0 in ((1, 0.0), (-1, math.pi)):
        for k in range(n + 1):
            t = a0 + math.pi * k / n
            q.append((r * math.cos(t), s * (0.5 * L - r) + r * math.sin(t)))
    q = np.array(q)
    a = math.radians(deg)
    return np.asarray(c, float) + q @ np.array([[math.cos(a), math.sin(a)], [-math.sin(a), math.cos(a)]])


def disc(c, r, n=10):
    t = np.linspace(0, 2 * math.pi, n, endpoint=False)
    return np.asarray(c, float) + r * np.column_stack([np.cos(t), np.sin(t)])


def lathe(name, coll, prof, M, mat, sides=16, ed=None, socket=None):
    """A turned part (screw head, stud, washer): prof [(radius, height)] from the outside bottom to the centre top; M: frame
    with y out (K.Field.frame). socket: (radius, depth) of a hexagonal key hole."""
    V, F, E, Cv = [], [], [], []
    prof = list(prof)
    n = sides
    rows = [(r, h, n) for r, h in prof]
    if socket:
        rows += [(socket[0] + 0.25, prof[-1][1], n), (socket[0], prof[-1][1] - 0.2, n), (socket[0] * 0.95, prof[-1][1] - socket[1], n)]
    for k, (r, h, _n) in enumerate(rows):
        hexy = socket and k >= len(rows) - 2
        for i in range(n):
            t = 2 * math.pi * i / n
            rr = r / max(math.cos((t % (math.pi / 3)) - math.pi / 6), 0.5) * 0.93 if hexy else r
            V.append((rr * math.cos(t), h, rr * math.sin(t)))
            E.append(0.4 if 0 < k < len(prof) else 2.0)
            Cv.append(1.0 if hexy else (0.5 if k == 0 else 0.0))
    for k in range(len(rows) - 1):
        for i in range(n):
            j = (i + 1) % n
            F.append((k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i))
    F.append(tuple((len(rows) - 1) * n + i for i in range(n)))
    V = np.array(V)
    W = V @ M[:3, :3].T + M[:3, 3]
    f = F[0]
    nn = np.cross(W[f[1]] - W[f[0]], W[f[3]] - W[f[0]])
    if nn @ (W[f[0]] - M[:3, 3] - M[:3, 1] * ((W[f[0]] - M[:3, 3]) @ M[:3, 1])) < 0:
        F = [q[::-1] for q in F]
    ob = C.mesh_object(name, W, F, coll, mat=mat, smooth=True)
    ob.data.set_sharp_from_angle(angle=math.radians(35))
    K.plain_attrs(ob)
    ob.data.attributes["ed"].data.foreach_set("value", np.array(E, np.float32) / 20.0)
    ob.data.attributes["cav"].data.foreach_set("value", np.array(Cv, np.float32))
    return ob
