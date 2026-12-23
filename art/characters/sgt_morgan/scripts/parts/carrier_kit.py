"""The carrier's layered kit (2026-12-22): sewn pieces stacked on a base surface, for a front that reads as cloth, tape and
buckles lying on each other instead of one plane.

A Field is a base surface S(u, v) with normals and a height raster H (what is already sewn on, mm above S). Field.layer()
adds a piece given by its outline in (u, v): its underside follows a smoothed envelope of H (so it drapes over what lies
under it and touches it), its edge rolls over in a few mm and drops a wall to whatever is below, and H then holds its top.
So overlaps, thickness and contact come from the order the pieces are laid in, never from hand-set offsets, and nothing
floats or intersects. Each vertex carries what the shader needs:
  ed   mm from the piece's own edge (0-20, stored /20), al  mm along that edge (stitches), cav  0-1 how deep the point lies
  under its neighbours (grime), UV.Real metres on the piece, UV.Paint the painted-wear atlas (carrier_paint).
Weights are one smooth function of position (Weights: a Gaussian mean of the body's skin weights), read at the point of the
base surface under each vertex, so pieces stacked on one spot move as one and never tear or shear apart in the pose.
"""
import math

import numpy as np

import common as C
import gear_common as G
import softgear as SG


SLOTS = {}          # paint slot name -> (u0, v0, u1, v1[, mirror]) in the UV.Paint atlas (carrier_paint fills it)


def smooth(A, s):
    """Gaussian blur (s in cells) of a 2-D or 3-D (last axis channels) grid, edge-padded."""
    if s <= 0:
        return A
    r = int(math.ceil(3 * s))
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / s) ** 2)
    k /= k.sum()
    for ax in (0, 1):
        pad = [(0, 0)] * A.ndim
        pad[ax] = (r, r)
        B = np.pad(A, pad, mode="edge")
        A = np.apply_along_axis(lambda m: np.convolve(m, k, mode="valid"), ax, B)
    return A


def dilate(A, n):
    B = A.copy()
    for _ in range(n):
        P = np.pad(B, 1, mode="edge")
        B = np.max([P[1:-1, 1:-1], P[:-2, 1:-1], P[2:, 1:-1], P[1:-1, :-2], P[1:-1, 2:]], axis=0)
    return B


def round_poly(P, r, n=5):
    """Round a closed polygon's corners (r: one radius or one per vertex)."""
    P = np.asarray(P, float)
    m = len(P)
    rs = np.full(m, float(r)) if np.isscalar(r) else np.asarray(r, float)
    out = []
    for i in range(m):
        a, b, c = P[i - 1], P[i], P[(i + 1) % m]
        d1, d2 = a - b, c - b
        l1, l2 = np.linalg.norm(d1), np.linalg.norm(d2)
        if l1 < 1e-6 or l2 < 1e-6:
            continue
        d1, d2 = d1 / l1, d2 / l2
        ang = math.acos(np.clip(np.dot(d1, d2), -1, 1))
        if rs[i] <= 0 or ang > math.radians(172):
            out.append(b)
            continue
        t = min(rs[i] / math.tan(ang / 2), 0.45 * l1, 0.45 * l2)
        for k in range(n + 1):
            s = k / n
            out.append((1 - s) ** 2 * (b + d1 * t) + 2 * s * (1 - s) * b + s * s * (b + d2 * t))
    return np.array(out)


def spline(P, step=3.0, closed=False):
    """Catmull-Rom through points, resampled at `step`."""
    P = np.asarray(P, float)
    n = len(P)
    Q = []
    rng = range(n) if closed else range(n - 1)
    for i in rng:
        p0 = P[(i - 1) % n] if closed or i > 0 else 2 * P[0] - P[1]
        p1, p2 = P[i], P[(i + 1) % n]
        p3 = P[(i + 2) % n] if closed or i + 2 < n else 2 * P[-1] - P[-2]
        for s in np.linspace(0, 1, 12, endpoint=False):
            Q.append(0.5 * (2 * p1 + (p2 - p0) * s + (2 * p0 - 5 * p1 + 4 * p2 - p3) * s * s +
                            (3 * p1 - p0 - 3 * p2 + p3) * s ** 3))
    if not closed:
        Q.append(P[-1])
    return resample(np.array(Q), step, closed)


def resample(P, step, closed=False):
    P = np.asarray(P, float)
    if closed:
        P = np.vstack([P, P[:1]])
    L = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])
    n = max(int(round(L[-1] / step)), 3)
    t = np.linspace(0, L[-1], n + 1)
    Q = np.column_stack([np.interp(t, L, P[:, k]) for k in range(P.shape[1])])
    return Q[:-1] if closed else Q


def area(P):
    x, y = P[:, 0], P[:, 1]
    return 0.5 * float(np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y))


def poly_dist(Q, P):
    """Distance of points Q (n, 2) to the closed polygon P's boundary (positive inside, negative outside)."""
    d0, d1 = P - np.roll(P, 1, axis=0), np.roll(P, -1, axis=0) - P           # straight runs count as one segment
    bend = np.abs(d0[:, 0] * d1[:, 1] - d0[:, 1] * d1[:, 0]) > 1e-7 * np.maximum((d0 ** 2).sum(1), 1e-9)
    if bend.sum() >= 3:
        P = P[bend]
    A, B = P, np.roll(P, -1, axis=0)
    D = B - A
    L2 = np.maximum((D ** 2).sum(1), 1e-12)
    best = np.full(len(Q), 1e18)
    inside = np.zeros(len(Q), bool)
    for s in range(0, len(P), 64):
        a, d, l2, b = A[s:s + 64], D[s:s + 64], L2[s:s + 64], B[s:s + 64]
        w = Q[:, None, :] - a[None]
        t = np.clip((w * d[None]).sum(2) / l2[None], 0, 1)
        e = w - t[..., None] * d[None]
        best = np.minimum(best, (e ** 2).sum(2).min(1))
        cond = (a[None, :, 1] > Q[:, None, 1]) != (b[None, :, 1] > Q[:, None, 1])
        xi = d[None, :, 0] * (Q[:, None, 1] - a[None, :, 1]) / np.where(np.abs(d[:, 1]) < 1e-12, 1e-12, d[:, 1])[None] + a[None, :, 0]
        inside ^= ((cond & (Q[:, None, 0] < xi)).sum(1) % 2).astype(bool)
    r = np.sqrt(best)
    return np.where(inside, r, -r)


class Weights:
    """Skin weights as a smooth function of rest position: a Gaussian mean (sigma mm) of the body's weights over its
    torso and shoulder skin, arm bones collapsed (gear_common.arms_to_clavicle)."""

    def __init__(self, bd, rig, collapse, sigma=24.0, limb=0.6, keep=None):
        if keep is None:
            keep = bd["in_body"] & (bd["V"][:, 2] > 850.0) & (np.abs(bd["V"][:, 0]) < 330.0)
            mk = G.masks(bd)
            keep &= (mk["limb"] < limb) & (mk["head"] < 0.5)
        else:                                   # another region's skin (the belt: the hips and one thigh)
            keep = bd["in_body"] & keep
        idx = np.nonzero(keep)[0]
        self.P = bd["V"][idx]
        deform = {b.name for b in rig.data.bones if b.use_deform}
        cols = {}
        for nm, w in bd["groups"].items():
            if nm not in deform:
                continue
            w = np.asarray(w)[idx]
            if not (w > 1e-4).any():
                continue
            t = nm
            for src, dst in collapse.items():
                if nm == src or (src.endswith("*") and nm.startswith(src[:-1])):
                    t = dst
            cols[t] = cols.get(t, 0.0) + w
        self.names = list(cols)
        self.W = np.column_stack([cols[n] for n in self.names])
        self.s = sigma

    def at(self, Q):
        out = np.zeros((len(Q), len(self.names)), np.float32)
        for i in range(0, len(Q), 512):
            d2 = ((Q[i:i + 512, None, :] - self.P[None]) ** 2).sum(2)
            k = np.exp(-(d2 - d2.min(1, keepdims=True)) / (2 * self.s ** 2))
            w = k @ self.W
            out[i:i + 512] = w / np.maximum(w.sum(1, keepdims=True), 1e-9)
        return out

    def bind(self, ob, rig, anchors=None, rigid=False):
        """Weights at anchors (n x 3 mm; default the vertices), or one set for the whole object (rigid), and the rig's
        Armature modifier, as gear_common.rigid_bind lays it."""
        import bpy
        n = len(ob.data.vertices)
        if anchors is None:
            a = np.zeros(n * 3)
            ob.data.vertices.foreach_get("co", a)
            anchors = a.reshape(-1, 3) * 1000.0
        anchors = np.atleast_2d(np.asarray(anchors, float))
        if rigid:
            anchors = anchors.mean(0, keepdims=True)
        if len(anchors) != n:
            anchors = np.repeat(anchors[:1], n, axis=0) if len(anchors) == 1 else anchors
        q, inv = np.unique(np.round(anchors / 2.0).astype(int), axis=0, return_inverse=True)
        W = self.at(q * 2.0)[np.asarray(inv).ravel()]
        for g in list(ob.vertex_groups):
            ob.vertex_groups.remove(g)
        for m in [m for m in ob.modifiers if m.type == "ARMATURE"]:       # bound before: once is enough
            ob.modifiers.remove(m)
        for j, nm in enumerate(self.names):
            col = np.round(W[:, j], 3)
            if not (col > 0.002).any():
                continue
            g = ob.vertex_groups.new(name=nm)
            for val in np.unique(col[col > 0.002]):
                g.add(np.nonzero(col == val)[0].tolist(), float(val), "REPLACE")
        arm = ob.modifiers.new("Armature", "ARMATURE")
        arm.object, arm.use_vertex_groups, arm.use_bone_envelopes = rig, True, False
        with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob], selected_editable_objects=[ob]):
            bpy.ops.object.modifier_move_to_index(modifier=arm.name, index=0)
        ob.parent = rig
        ob.matrix_parent_inverse = rig.matrix_world.inverted()
        ob["sgt_bind"] = "carrier_kit.Weights"


class Field:
    def __init__(self, us, vs, S, N, coll, name="Field"):
        self.us, self.vs, self.S, self.N, self.coll, self.name = us, vs, S, N, coll, name
        self.gu, self.gv = us[1] - us[0], vs[1] - vs[0]
        self.H = np.zeros(S.shape[:2])
        self.max_wall = 16.0
        self.G = None         # a strip_field's distance down to what it lies on
        self.made = []        # (object, anchors on the base surface, uv, h) for the weights and the cavity pass
        self.k = 0

    # ---- sampling
    def _bil(self, A, u, v):
        x = np.clip((np.asarray(u, float) - self.us[0]) / self.gu, 0, len(self.us) - 1.001)
        y = np.clip((np.asarray(v, float) - self.vs[0]) / self.gv, 0, len(self.vs) - 1.001)
        i, j = x.astype(int), y.astype(int)
        fx, fy = x - i, y - j
        if A.ndim == 3:
            fx, fy = fx[..., None], fy[..., None]
        return (A[j, i] * (1 - fx) * (1 - fy) + A[j, i + 1] * fx * (1 - fy) + A[j + 1, i] * (1 - fx) * fy +
                A[j + 1, i + 1] * fx * fy)

    def base(self, u, v):
        return self._bil(self.S, u, v)

    def normal(self, u, v):
        n = self._bil(self.N, u, v)
        return n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)

    def at(self, u, v, h=0.0, on_top=True):
        """Point on what is laid so far (+ h mm) and the base normal."""
        u, v = np.atleast_1d(np.asarray(u, float)), np.atleast_1d(np.asarray(v, float))
        hh = (self._bil(self.H, u, v) if on_top else 0.0) + h
        n = self.normal(u, v)
        return self.base(u, v) + n * np.reshape(hh * np.ones(len(u)), (-1, 1)), n

    def frame(self, u, v, h=0.0, rot=0.0, on_top=True):
        """4 x 4 (mm): x along +u, y out, z along +v (turned rot deg in the surface), at (u, v) h above the stack."""
        p, n = self.at(u, v, h, on_top)
        du = self.base(np.array([u + 2.0]), np.array([v]))[0] - self.base(np.array([u - 2.0]), np.array([v]))[0]
        n = n[0]
        x = G.unit(du - n * np.dot(du, n))
        z = np.cross(x, n)
        if z[2] < 0:
            z = -z
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        M = np.eye(4)
        M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3] = x * c + z * s, n, z * c - x * s, p[0]
        return M

    # ---- the sewn piece
    def layer(self, name, outline, thick, mat, roll=None, edge0=0.0, crown=0.0, crown_w=14.0, tape=0.0, tape_h=0.8,
              noise=0.0, noise_mm=35.0, drape=3.0, gap=0.0, spacing=4.0, corner=0.0, hfun=None, under=None, xf=None,
              paint=None, step=2.4, smooth_outline=False, raster=True, sink=0.7, flat=False, stitch=(True,), sharp=48.0, efun=None):
        """Lay a piece. outline: polygon in the piece's own (a, b) mm; xf(a, b) -> (u, v) places it on the field
        (default: they are u, v). thick: its thickness; the edge rolls over in `roll` mm from edge0 x thick; crown: extra
        puff toward the middle over crown_w mm; tape: a binding tape that wide along the edge, tape_h proud; hfun(a, b):
        extra height; drape: cells of smoothing of the envelope under it; flat: a stiff piece (its underside is one level:
        the highest thing under it, falling with nothing); under: also build the underside this many mm below the top
        (free edges); paint: (atlas slot) for UV.Paint."""
        import bpy
        from mathutils import Vector
        from mathutils.geometry import delaunay_2d_cdt
        P = np.asarray(outline, float)
        cnr = sharp_corners(P)
        if corner is not None and np.any(np.asarray(corner) > 0):
            P = round_poly(P, corner)
        if area(P) < 0:
            P = P[::-1]
        P = resample(P, step, closed=True) if not smooth_outline else spline(P, step, closed=True)
        # keep it inside the raster
        xf = xf or (lambda a, b: (a, b))
        roll = min(max(thick, 0.8), 4.0) if roll is None else roll
        n = len(P)
        L = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(np.vstack([P, P[:1]]), axis=0), axis=1))])[:-1]
        T = np.roll(P, -1, axis=0) - np.roll(P, 1, axis=0)
        T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9)
        Nin = np.column_stack([-T[:, 1], T[:, 0]])
        rings = [0.35 * roll, 0.75 * roll, 1.15 * roll]
        if tape > 0:
            rings += [tape - 0.35, tape + 0.35]
        rings += [max(roll, tape) + 2.2, max(roll, tape) + 5.0]
        rings = sorted({round(r, 2) for r in rings if r > 0.15})
        pts, eds, als = [P], [np.zeros(n)], [L]
        edges = [(i, (i + 1) % n) for i in range(n)]
        for r in rings:
            Q = P + Nin * r
            d = poly_dist(Q, P)
            ok = d > r * 0.93
            pts.append(Q[ok])
            eds.append(d[ok])
            als.append(L[ok])
        lo, hi = P.min(0), P.max(0)
        gy = spacing * 0.8660254
        rows = np.arange(lo[1], hi[1] + gy, gy)
        g = np.array([(a + (spacing / 2 if j % 2 else 0), b) for j, b in enumerate(rows)
                      for a in np.arange(lo[0], hi[0] + spacing, spacing)])
        d = poly_dist(g, P)
        ok = d > rings[-1] + spacing * 0.45
        pts.append(g[ok])
        eds.append(d[ok])
        als.append(np.zeros(int(ok.sum())))
        A = np.concatenate(pts)
        ed, al = np.concatenate(eds), np.concatenate(als)
        res = delaunay_2d_cdt([Vector(p) for p in A], edges, [], 1, 1e-4, True)
        V2, F, ov = res[0], res[2], res[3]
        A = np.array([tuple(v) for v in V2])
        keep = [o[0] if len(o) else -1 for o in ov]
        ed = np.array([ed[k] if k >= 0 else max(poly_dist(A[i:i + 1], P)[0], 0.0) for i, k in enumerate(keep)])
        al = np.array([al[k] if k >= 0 else 0.0 for k in keep])
        F = [tuple(f) for f in F]
        # orientation: CCW in (a, b); mirrored placements flip
        for i, f in enumerate(F):
            if area(A[list(f)]) < 0:
                F[i] = f[::-1]
        self.k += 1
        seed = 100 + self.k
        env = smooth(dilate(self.H, int(math.ceil(drape))), drape) if drape > 0 else self.H
        env = np.maximum(env, self.H)

        def top(a, b, e, u, v):
            r = np.clip(e / max(roll, 1e-6), 0, 1)
            f = edge0 + (1 - edge0) * np.sqrt(np.clip(1 - (1 - r) ** 2, 0, 1))
            h = thick * f
            if crown:
                h = h + crown * (1 - np.exp(-np.maximum(e, 0) / crown_w))
            if tape > 0:
                h = h + tape_h * np.where(e < tape, 1.0, 0.0) * np.clip(e / 0.8, 0, 1)
            if noise:
                h = h + noise * np.clip(e / 8.0, 0, 1) * SG.fbm(np.column_stack([a, b, np.full(len(a), 13.0 * seed)]), noise_mm, seed)
            if hfun is not None:
                h = h + hfun(a, b)
            return h
        u, v = (np.asarray(t, float) for t in xf(A[:, 0], A[:, 1]))
        lift = self._bil(env, u, v) + gap
        if flat:
            lift = np.full(len(u), float(np.max(self._bil(self.H, u, v))) + gap)
        ht = lift + top(A[:, 0], A[:, 1], ed, u, v)
        Bp, Bn = self.base(u, v), self.normal(u, v)
        Vt = Bp + Bn * ht[:, None]
        verts, faces = list(Vt), list(F)
        hs, eda, ala, uv2, anc = list(ht), list(ed), list(al), [tuple(q) for q in A], list(Bp)
        # the walls: boundary loop down to what lies below
        nb = {}
        for f in F:
            for i in range(len(f)):
                e_ = (f[i], f[(i + 1) % len(f)])
                nb[e_] = 1
        bnd = [e_ for e_ in nb if (e_[1], e_[0]) not in nb]
        low = {}
        for i in {i for e_ in bnd for i in e_}:
            hb = float(self._bil(self.H, u[i], v[i]))
            if self.G is not None and hb < 0.05:
                hb = float(self._bil(self.G, u[i], v[i]))
            hb = hb - sink if under is None else float(ht[i]) - max(0.6 * under, 1.0)
            hb = max(min(hb, ht[i] - 0.3), ht[i] - self.max_wall)
            low[i] = len(verts)
            verts.append(Bp[i] + Bn[i] * hb)
            hs.append(hb)
            eda.append(min(ht[i] - hb, 6.0))       # the wear stays on the edge, not down the wall
            ala.append(al[i])
            uv2.append(tuple(A[i]))
            anc.append(Bp[i])
        for i, j in bnd:
            faces.append((j, i, low[i], low[j]))
        if under is not None:
            off = {}
            for i in range(len(A)):
                if i in low:
                    off[i] = low[i]
                else:
                    off[i] = len(verts)
                    hb = float(max(ht[i] - under - (thick * 0.0), -0.5))
                    verts.append(Bp[i] + Bn[i] * hb)
                    hs.append(hb)
                    eda.append(ed[i])
                    ala.append(0.0)
                    uv2.append(tuple(A[i]))
                    anc.append(Bp[i])
            for f in F:
                faces.append(tuple(off[i] for i in f[::-1]))
        if efun is not None:          # a fold rubs like an edge: efun(a, b) mm from it
            q_ = np.array(uv2)
            eda = list(np.minimum(np.array(eda), np.maximum(efun(q_[:, 0], q_[:, 1]), 0)))
        verts = np.array(verts)
        # face orientation: outward
        f0 = np.array([verts[list(f)][:3] for f in F[:200]])
        nn = np.cross(f0[:, 1] - f0[:, 0], f0[:, 2] - f0[:, 0])
        nb_ = np.array([Bn[f[0]] for f in F[:200]])
        if float((nn * nb_).sum()) < 0:
            faces = [f[::-1] for f in faces]
        ob = C.mesh_object(name, verts, faces, self.coll, mat=mat, smooth=True)
        me = ob.data
        try:
            me.set_sharp_from_angle(angle=math.radians(sharp))
        except AttributeError:
            pass
        rnd = np.random.default_rng(seed).uniform(0, 1, 2)
        self._attrs(me, np.array(eda), np.array(ala), np.array(uv2), rnd, paint, lo, hi, crn=corner_near(np.array(uv2), cnr))
        cat_u, cat_v = np.concatenate([u, np.zeros(len(verts) - len(u))]), np.concatenate([v, np.zeros(len(verts) - len(v))])
        A2 = np.array(uv2)
        cat_u, cat_v = (np.asarray(t, float) for t in xf(A2[:, 0], A2[:, 1]))
        self.made.append((ob, np.array(anc), cat_u, cat_v, np.array(hs)))
        if raster:
            self._raster(P, xf, top, env if not flat else np.full_like(env, lift[0] - gap), gap)
        return ob

    def _attrs(self, me, ed, al, uv, rnd, paint, lo, hi, crn=None):
        for nm, val in (("ed", np.clip(ed / 20.0, 0, 1)), ("al", al), ("cav", np.zeros(len(ed))),
                        ("crn", np.zeros(len(ed)) if crn is None else crn)):
            at = me.attributes.get(nm) or me.attributes.new(nm, "FLOAT", "POINT")
            at.data.foreach_set("value", np.asarray(val, np.float32))
        li = np.zeros(len(me.loops), int)
        me.loops.foreach_get("vertex_index", li)
        L = me.uv_layers.new(name="UV.Real")
        L.data.foreach_set("uv", ((uv[li] / 1000.0) + rnd * 0.7).astype(np.float32).ravel())
        L2 = me.uv_layers.new(name="UV.Paint")
        t = (uv - lo) / np.maximum(hi - lo, 1e-6)
        if isinstance(paint, str):
            paint = SLOTS.get(paint)
        if paint is None:
            q = np.full((len(uv), 2), 0.004)
        else:
            x0, y0, x1, y1 = paint[:4]
            tt = t.copy()
            if len(paint) > 4 and paint[4]:
                tt[:, 0] = 1 - tt[:, 0]
            q = np.column_stack([x0 + (x1 - x0) * tt[:, 0], y0 + (y1 - y0) * tt[:, 1]])
        L2.data.foreach_set("uv", q[li].astype(np.float32).ravel())

    def _raster(self, P, xf, top, env, gap):
        """Raise H under the piece: its outline and top sampled over the raster (the inverse of xf by dense sampling)."""
        lo, hi = P.min(0), P.max(0)
        st = min(self.gu, self.gv) * 0.55
        a, b = np.meshgrid(np.arange(lo[0], hi[0] + st, st), np.arange(lo[1], hi[1] + st, st))
        q = np.column_stack([a.ravel(), b.ravel()])
        d = poly_dist(q, P)
        ok = d > 0
        q, d = q[ok], d[ok]
        if not len(q):
            return
        u, v = (np.asarray(t, float) for t in xf(q[:, 0], q[:, 1]))
        h = self._bil(env, u, v) + gap + top(q[:, 0], q[:, 1], d, u, v)
        i = np.round((u - self.us[0]) / self.gu).astype(int)
        j = np.round((v - self.vs[0]) / self.gv).astype(int)
        m = (i >= 0) & (i < len(self.us)) & (j >= 0) & (j < len(self.vs))
        np.maximum.at(self.H, (j[m], i[m]), h[m])

    def cavity(self, reach=7.0, depth=7.0):
        """After the last piece: how deep each vertex lies below the stack around it (0 open, 1 in a recess)."""
        Hs = smooth(dilate(self.H, int(round(reach / self.gu * 0.6))), reach / self.gu * 0.6)
        for ob, _a, u, v, h in self.made:
            c = np.clip((self._bil(Hs, u, v) - h - 0.6) / depth, 0, 1)
            ob.data.attributes["cav"].data.foreach_set("value", c.astype(np.float32))

    def bind(self, W, rig, rigid_at=None):
        for ob, anc, *_ in self.made:
            W.bind(ob, rig, anchors=anc if rigid_at is None else np.asarray(rigid_at, float)[None])


def strap_xf(p0, p1):
    """Placement of a strap's own frame: a across, b along from p0 to p1 (field coordinates)."""
    p0, p1 = np.asarray(p0, float), np.asarray(p1, float)
    d = (p1 - p0) / np.linalg.norm(p1 - p0)
    c = np.array([-d[1], d[0]])
    if c[0] < 0:
        c = -c
    return lambda a, b: (p0[0] + c[0] * a + d[0] * b, p0[1] + c[1] * a + d[1] * b)


def path_xf(pts):
    """As strap_xf along a smooth centre line through (u, v) points: b is its arc length. Returns (xf, length)."""
    Q = spline(pts, 1.0)
    L = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))])
    T = np.gradient(smooth(Q[:, None, :], 6.0)[:, 0], axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True)
    Cc = np.column_stack([-T[:, 1], T[:, 0]])
    if Cc[:, 0].mean() < 0:
        Cc = -Cc

    def xf(a, b):
        b = np.asarray(b, float)
        q = [np.interp(b, L, Q[:, k]) for k in (0, 1)]
        c = [np.interp(b, L, Cc[:, k]) for k in (0, 1)]
        return q[0] + c[0] * a, q[1] + c[1] * a
    return xf, float(L[-1])


def limb_field(under, a, d, e0, e1, th, z, r0, coll, name, zref=None, sm=(3.0, 1.5), rmax=220.0, lift=0.0, g=1.5, env=2,
               step=(6.0, 7.0)):
    """The surface round a limb as a Field: u = arc mm at radius r0 from e0 toward e1 (angle u / r0), v = height mm of the
    station on the limb's axis (a, d). th, z: the ranges. A cloth-over-everything envelope of what `under` has, smoothed
    sm (cells across, along), lift mm off it."""
    cu = np.arange(th[0] * r0, th[1] * r0 + step[0], step[0])
    cv = np.arange(z[0], z[1] + step[1], step[1])
    R = np.full((len(cv), len(cu)), np.nan)
    for j, zz in enumerate(cv):
        for i, uu in enumerate(cu):
            r, _n = G.limb_radius(under, a, d, e0, e1, (a[2] - zz) / (-d[2]), uu / r0, rmax)
            if r > 20.0:
                R[j, i] = r
    R = G.fill_nan(R)
    E = np.maximum(smooth(dilate(R, env), sm[0]), R) if env else smooth(R, sm[1])
    E = smooth(np.maximum(smooth(E, sm[1]), R), 0.8) + lift
    us, vs = np.arange(cu[0], cu[-1], g), np.arange(cv[0], cv[-1], g)
    T = Field(cu, cv, np.zeros((*E.shape, 3)), np.ones((*E.shape, 3)), coll, name)
    A, B = np.meshgrid(us, vs)
    rr = smooth(T._bil(E, A, B), 2.0)
    S = np.zeros((*A.shape, 3))
    th_ = A / r0
    for k in range(3):
        S[..., k] = a[k] + d[k] * (a[2] - B) / (-d[2]) + (np.cos(th_) * e0[k] + np.sin(th_) * e1[k]) * rr
    N = np.cross(np.gradient(S, axis=1), np.gradient(S, axis=0))
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    if float((N[..., 0] * (np.cos(th_) * e0[0] + np.sin(th_) * e1[0]) + N[..., 1] * (np.cos(th_) * e0[1] + np.sin(th_) * e1[1])).sum()) < 0:
        N = -N
    return Field(us, vs, S, smooth(N, 2.0), coll, name)


def sharp_corners(P, deg=28.0):
    """An outline's corner points (where kit rubs first): the vertices that turn by more than deg."""
    d0, d1 = P - np.roll(P, 1, axis=0), np.roll(P, -1, axis=0) - P
    n0, n1 = np.maximum(np.linalg.norm(d0, axis=1), 1e-9), np.maximum(np.linalg.norm(d1, axis=1), 1e-9)
    c = np.clip((d0 * d1).sum(1) / (n0 * n1), -1, 1)
    return P[np.degrees(np.arccos(c)) > deg]


def corner_near(Q, cnr, reach=11.0):
    """1 at a corner falling to 0 at `reach` mm: carried as the vertex attribute crn (carrier_mat's `broken` wear)."""
    if not len(cnr):
        return np.zeros(len(Q))
    d = np.sqrt(((Q[:, None, :] - cnr[None]) ** 2).sum(2)).min(1)
    return np.clip(1 - d / reach, 0, 1) ** 1.3


def rect(a0, a1, b0, b1):
    return np.array([(a0, b0), (a1, b0), (a1, b1), (a0, b1)], float)


def pouch_field(coll, name, size, M, r=8.0, bulge=2.0, over=None, g=1.0):
    """The front, front corners and top of a pouch body as a Field: u across (0 the middle), v up the front from the
    bottom (0) over the top edge (h) and back along the top. M: the pouch frame (x across, y out, z up; origin the body's
    centre)."""
    w, d, h = size
    ue = w / 2 - r + r * math.pi / 2
    us = np.arange(-ue - g, ue + 2 * g, g)
    top = d - 2.0 if over is None else over
    vs = np.arange(-2.0, h - r + r * math.pi / 2 + top - r + g, g)
    x = np.where(np.abs(us) <= w / 2 - r, us, np.sign(us) * (w / 2 - r + r * np.sin(np.clip((np.abs(us) - w / 2 + r) / r, 0, math.pi / 2))))
    sb = np.where(np.abs(us) <= w / 2 - r, 0.0, r - r * np.cos(np.clip((np.abs(us) - w / 2 + r) / r, 0, math.pi / 2)))
    sb = sb - bulge * np.clip(1 - (us / (w / 2)) ** 2, 0, 1)
    al = np.clip((vs - (h - r)) / r, 0, math.pi / 2)
    zz = np.where(vs <= h - r, vs, h - r + r * np.sin(al)) - h / 2
    yy = np.where(vs <= h - r, d / 2, d / 2 - r + r * np.cos(al))
    yy = np.where(vs > h - r + r * math.pi / 2, d / 2 - r - (vs - (h - r + r * math.pi / 2)), yy)
    ny, nz = np.cos(al), np.sin(al)
    vb = np.clip(np.sin(np.clip(vs / h, 0, 1) * math.pi), 0, 1) ** 0.6      # the bulge dies out at the ends
    S = np.zeros((len(vs), len(us), 3))
    s = np.where(sb < 0, sb[None] * vb[:, None], sb[None])
    S[..., 0] = x[None]
    S[..., 1] = yy[:, None] - ny[:, None] * s
    S[..., 2] = zz[:, None] - nz[:, None] * s
    R, O = M[:3, :3], M[:3, 3]
    S = S @ R.T + O
    du, dv = np.gradient(S, axis=1), np.gradient(S, axis=0)
    N = np.cross(du, dv)
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    if float((N.mean((0, 1)) * M[:3, 1]).sum()) < 0:
        N = -N
    return Field(us, vs, S, N, coll, name)


def pouch_body(coll, name, size, M, mat, r=8.0, bulge=2.0, noise=0.6, seed=1, rb=7.0, sag=0.0, nscale=32.0):
    """The pouch's body: a soft rounded box (front bulged by its magazine, corners r, bottom and top edges rolled)."""
    w, d, h = size
    sec = round_poly([(-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2)], [2.0, 2.0, r, r], n=6)
    sec = resample(sec, 3.2, closed=True)
    c = sec.mean(0)
    zs = [(0.0, rb), (0.15 * rb, 0.5 * rb), (0.5 * rb, 0.14 * rb), (rb, 0.0)]
    zs += [(z, 0.0) for z in np.arange(rb + 4.0, h - rb, 4.0)] + [(h - rb, 0.0), (h - 0.5 * rb, 0.14 * rb), (h - 0.15 * rb, 0.5 * rb), (h, rb)]
    V, al, uv = [], [], []
    m = len(sec)
    Ls = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(sec, axis=0), axis=1))])
    for z, e in zs:
        dirs = sec - c
        q = sec - np.sign(dirs) * np.minimum(e, np.abs(dirs) - 0.5) * 1.0
        fr = np.clip((q[:, 1]) / (d / 2), 0, 1)
        q = q.copy()
        q[:, 1] += bulge * np.clip(1 - (q[:, 0] / (w / 2)) ** 2, 0, 1) * (fr > 0.9) * math.sin(math.pi * np.clip(z / h, 0, 1)) ** 0.6
        V.append(np.column_stack([q, np.full(m, z - h / 2)]))
        uv.append(np.column_stack([Ls, np.full(m, z)]))
    V, uv = np.array(V), np.array(uv)
    fl = V.reshape(-1, 3)
    if noise:
        dn = noise * SG.fbm(fl + 40 * seed, nscale, seed)
        dd = np.column_stack([fl[:, 0] / (w / 2), np.maximum(fl[:, 1], 0) / (d / 2), np.zeros(len(fl))])
        fl = fl + dd * dn[:, None]
    if sag:                       # a loaded pouch: its bottom hangs and swells
        zb = fl[:, 2] + h / 2
        k = np.exp(-zb / 20.0)
        cx = np.clip(1 - (fl[:, 0] / (w / 2)) ** 2, 0, 1)
        fl = fl + np.column_stack([np.sign(fl[:, 0]) * 0.25 * sag * np.exp(-((zb - 16) / 16.0) ** 2), np.where(fl[:, 1] > 0, 0.7, 0.0) * sag * np.exp(-((zb - 14) / 16.0) ** 2) * (0.4 + cx),
                                   -sag * k * (0.35 + 0.65 * cx)])
    F = []
    for k in range(len(zs) - 1):
        for i in range(m):
            j = (i + 1) % m
            F.append((k * m + i, k * m + j, (k + 1) * m + j, (k + 1) * m + i))
    F.append(tuple(range(m))[::-1])
    b = (len(zs) - 1) * m
    F.append(tuple(b + i for i in range(m)))
    ob = G.new_mesh(name, fl @ M[:3, :3].T + M[:3, 3], F, coll, mat, bevel_mm=0.0, angle=60.0)
    me = ob.data
    n = len(me.vertices)
    co = np.zeros(n * 3)
    me.vertices.foreach_get("co", co)
    L = (co.reshape(-1, 3) * 1000.0 - M[:3, 3]) @ M[:3, :3]
    zz = L[:, 2] + h / 2
    ed = np.minimum(np.minimum(zz, h - zz), np.hypot(np.abs(L[:, 0]) - w / 2 + 1.5, np.maximum(d / 2 - L[:, 1], 0)))
    for nm, val in (("ed", np.clip(np.maximum(ed, 0) / 20.0, 0, 1)), ("al", zz), ("cav", np.clip((d / 2 - L[:, 1]) / d, 0, 1) * 0.7),
                    ("crn", np.clip(1 - np.sqrt((np.abs(L[:, 0]) - w / 2) ** 2 + (d / 2 - L[:, 1]) ** 2 + np.minimum(np.abs(zz), np.abs(h - zz)) ** 2) / 13.0, 0, 1))):
        at = me.attributes.new(nm, "FLOAT", "POINT")
        at.data.foreach_set("value", np.asarray(val, np.float32))
    li = np.zeros(len(me.loops), int)
    me.loops.foreach_get("vertex_index", li)
    q = np.column_stack([np.where(L[:, 1] > d / 2 - 1.5 * r, L[:, 0], L[:, 0] + np.sign(L[:, 0]) * (d / 2 - L[:, 1])), zz]) / 1000.0
    me.uv_layers.new(name="UV.Real").data.foreach_set("uv", (q[li] + 0.137 * seed).astype(np.float32).ravel())
    me.uv_layers.new(name="UV.Paint").data.foreach_set("uv", np.full(len(li) * 2, 0.004, np.float32))
    return ob


def plain_attrs(ob, ed=1.0):
    """The shader attributes on a piece made elsewhere (a strip, a tube, a box): far from every edge unless ed says so."""
    me = ob.data
    n = len(me.vertices)
    co = np.zeros(n * 3)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    for nm, val in (("ed", np.full(n, ed)), ("al", np.zeros(n)), ("cav", np.zeros(n)), ("crn", np.zeros(n))):
        if me.attributes.get(nm) is None:
            me.attributes.new(nm, "FLOAT", "POINT").data.foreach_set("value", np.asarray(val, np.float32))
    li = np.zeros(len(me.loops), int)
    me.loops.foreach_get("vertex_index", li)
    if me.uv_layers.get("UV.Real") is None:
        me.uv_layers.new(name="UV.Real").data.foreach_set("uv", (co[li][:, (0, 2)] + co[li][:, (1, 1)] * 0.7).astype(np.float32).ravel())
    if me.uv_layers.get("UV.Paint") is None:
        me.uv_layers.new(name="UV.Paint").data.foreach_set("uv", np.full(len(li) * 2, 0.004, np.float32))
    return ob


def strip_field(F, xf, L, halfw, coll, name, sm=6.0, g=1.0, lift=0.0, b0=0.0):
    """A strap's own Field: a ruled strip lying on what F has so far. Across its width it is flat (webbing does not follow
    every ridge under it); along its length it bridges hollows and passes over the highest thing under its width."""
    bs = np.arange(b0, L + g * 0.5, g)
    as_ = np.linspace(-halfw * 0.9, halfw * 0.9, 9)
    mid, acr, nrm = np.zeros((len(bs), 3)), np.zeros((len(bs), 3)), np.zeros((len(bs), 3))
    P = np.zeros((len(bs), len(as_), 3))
    for j, a in enumerate(as_):
        u, v = xf(np.full(len(bs), a), bs)
        P[:, j], n = F.at(u, v, 0.0)
        nrm += n / len(as_)
    B = np.zeros((len(bs), 3))
    for j in range(len(as_)):
        q, _ = F.at(*xf(np.full(len(bs), as_[j]), bs), 0.0, on_top=False)
        B += q * (as_[j] - as_.mean())
        mid += q / len(as_)
    acr = B / np.linalg.norm(B, axis=1, keepdims=True)
    acr = smooth(acr[:, None, :], 10.0 / g)[:, 0]
    nrm = smooth(nrm[:, None, :], 8.0 / g)[:, 0]
    acr /= np.linalg.norm(acr, axis=1, keepdims=True)
    nrm = nrm - acr * (nrm * acr).sum(1, keepdims=True)
    nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
    mid = smooth(mid[:, None, :], 5.0 / g)[:, 0]
    off = np.max(((P - mid[:, None, :]) * nrm[:, None, :]).sum(2), axis=1)
    # taut: along its length the strap is the convex hull of what it crosses (in the plane of its run and its mean normal)
    nb = nrm.mean(0) / np.linalg.norm(nrm.mean(0))
    tb = mid[-1] - mid[0]
    tb = tb - nb * np.dot(tb, nb)
    tb /= np.linalg.norm(tb)
    Q = mid + nrm * off[:, None]
    x, y = (Q - Q[0]) @ tb, (Q - Q[0]) @ nb
    hull = []
    for q in sorted(zip(x, y)):
        while len(hull) >= 2 and (hull[-1][0] - hull[-2][0]) * (q[1] - hull[-2][1]) - (hull[-1][1] - hull[-2][1]) * (q[0] - hull[-2][0]) >= 0:
            hull.pop()
        hull.append(q)
    hx, hy = np.array(hull).T
    yy = smooth(np.interp(x, hx, hy)[:, None], sm / g)[:, 0]
    yy = np.maximum(yy, y - 0.8)
    env = off + (yy - y) / np.maximum(nrm @ nb, 0.35)
    us = np.arange(-halfw - 3, halfw + 3 + g, g)
    S = mid[:, None, :] + nrm[:, None, :] * (env + lift)[:, None, None] + acr[:, None, :] * us[None, :, None]
    N = np.repeat(nrm[:, None, :], len(us), axis=1)
    sf = Field(us, bs, S, N, coll, name)
    # how far the strip's underside stands over what is below it, so that walls reach down to it
    A, Bb = np.meshgrid(us, bs)
    u, v = xf(A.ravel(), Bb.ravel())
    q, _ = F.at(u, v, 0.0)
    sf.G = ((q.reshape(S.shape) - S) * N).sum(2)
    sf.parent, sf.xf, sf.max_wall = F, xf, 4.5
    return sf


def stamp(sf, extra=0.0):
    """Raise the parent field's H to a finished strip_field's top (for the pieces laid after it and the cavity pass)."""
    F = sf.parent
    A, B = np.meshgrid(sf.us, sf.vs)
    m = sf.H > 0
    u, v = sf.xf(A[m], B[m])
    top = sf.S[m] + sf.N[m] * (sf.H[m] + extra)[:, None]
    h = ((top - F.base(u, v)) * F.normal(u, v)).sum(1)
    i, j = np.round((u - F.us[0]) / F.gu).astype(int), np.round((v - F.vs[0]) / F.gv).astype(int)
    ok = (i >= 0) & (i < len(F.us)) & (j >= 0) & (j < len(F.vs))
    np.maximum.at(F.H, (j[ok], i[ok]), h[ok])
    F.H = np.maximum(F.H, smooth(F.H, 0.6) * (F.H > 0) * 0.98)


def stiff_rows(R, x, sm, lift=0.7, clear=0.0):
    """Fit each station's profile across a padded strap by a parabola (a strap is stiff across: it tilts and bows, it does
    not follow folds), raised by `lift` of the worst point still above it, then smoothed along the strap (sm stations)."""
    X = np.column_stack([np.ones(len(x)), x / 40.0, (x / 40.0) ** 2])
    K_ = np.zeros((len(R), 3))
    for k in range(len(R)):
        w = np.ones(len(x))
        for _ in range(3):                      # robust: points far off the fit count little
            c = np.linalg.lstsq(X * w[:, None], R[k] * w, rcond=None)[0]
            r = R[k] - X @ c
            w = 1.0 / (1.0 + (r / 4.0) ** 2)
        c[2] = np.clip(c[2], -16.0, 2.0)
        r = R[k] - X @ c
        c[0] += lift * max(float(np.percentile(r, 90)), 0.0) + clear
        K_[k] = c
    r = int(3 * sm)
    g = np.exp(-0.5 * (np.arange(-r, r + 1) / sm) ** 2)
    g /= g.sum()
    P = np.pad(K_, ((r, r), (0, 0)), mode="reflect", reflect_type="odd")
    K_ = np.apply_along_axis(lambda m: np.convolve(m, g, mode="valid"), 0, P)
    return K_ @ X.T


def posed_conform(F, W, rig, objs, clear=0.6, lo=-45.0, hi=26.0, mask=None, stiff=True, st=4):
    """Fit a strap Field to the hero pose: its base surface is skinned with W to the solved pose, its gap to the posed
    clothing measured along the normal, and the surface moved by the smoothed gap (never left inside), so the strap lies on
    the raised shoulder instead of bridging or cutting it. Returns the gaps before (mm)."""
    import bpy
    keep = rig.data.pose_position
    C.rest_pose(rig)
    C.apply_hero_pose(rig)
    bpy.context.view_layer.update()
    trees = []
    for o in objs:
        V, Fc = C.evaluated_world_mm(o, disable=())
        trees.append(C.bvh_from(V, Fc))
    from mathutils import Vector
    mats = []
    rw = np.array(rig.matrix_world)
    for nm in W.names:
        pb = rig.pose.bones[nm]
        mats.append(rw @ np.array(pb.matrix) @ np.linalg.inv(np.array(pb.bone.matrix_local)) @ np.linalg.inv(rw))
    mats = np.array(mats)
    mats[:, :3, 3] *= 1000.0
    C.rest_pose(rig)
    rig.data.pose_position = keep
    jj, ii = np.arange(0, F.S.shape[0], st), np.arange(0, F.S.shape[1], st)
    P, N = F.S[np.ix_(jj, ii)].reshape(-1, 3), F.N[np.ix_(jj, ii)].reshape(-1, 3)
    w = W.at(P)
    M = np.einsum("ij,jkl->ikl", w, mats)
    Pp = np.einsum("ikl,il->ik", M[:, :3, :3], P) + M[:, :3, 3]
    Np = np.einsum("ikl,il->ik", M[:, :3, :3], N)
    Np /= np.linalg.norm(Np, axis=1, keepdims=True)
    d = np.full(len(P), np.nan)
    for k in range(len(P)):
        best = None
        for t in trees:
            h = t.ray_cast(Vector(Pp[k] + Np[k] * 45.0), Vector(-Np[k]), 110.0)
            if h[0] is not None and (best is None or h[3] < best):
                best = h[3]
        if best is not None:
            d[k] = 45.0 - best                  # how far the clothing's surface stands above the strap's base
    D = G.fill_nan(d.reshape(len(jj), len(ii)))
    if stiff:
        S1 = np.clip(stiff_rows(D, F.us[ii], 4.0, lift=0.95, clear=clear), lo, hi)
    else:                                       # a band round a limb or the waist: it follows the section along itself,
        E = np.clip(D + clear, lo, hi)          # flat across its width, an upper envelope over the cloth's folds
        E = np.repeat((0.7 * E.max(0) + 0.3 * E.mean(0))[None], len(E), axis=0) if stiff is None else E
        w = 3.5 if stiff is None else 2.0
        S1 = smooth(np.maximum(smooth(dilate(E, 1 if stiff is not None else 2), w), E - (2.5 if stiff is None else 1.5)), 0.6 * w)
    if mask is not None:
        S1 = S1 * mask(F.vs[jj])[:, None]
    full = Field(F.us[ii], F.vs[jj], np.zeros((len(jj), len(ii), 3)), np.ones((len(jj), len(ii), 3)), None)
    A, B = np.meshgrid(F.us, F.vs)
    add = smooth(full._bil(S1, A, B), 3.0)
    F.S = F.S + F.N * add[..., None]
    n = np.cross(np.gradient(F.S, axis=1), np.gradient(F.S, axis=0))
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    if float((n * F.N).sum()) < 0:
        n = -n
    F.N = smooth(n, 2.5)
    return {"p5": round(float(np.percentile(-D, 5)), 1), "p50": round(float(np.median(-D)), 1), "p95": round(float(np.percentile(-D, 95)), 1)}


def relaxed(F, coll, name, s=5.0):
    """A new Field on top of what F has, smoothed: the bed a padded strap lies on."""
    S = F.S + F.N * smooth(np.maximum(smooth(dilate(F.H, 2), 2.0), F.H), 2.0)[..., None]
    S2 = smooth(S, s)
    d = np.maximum(((S - S2) * F.N).sum(2), 0)
    S2 = S2 + F.N * smooth(dilate(d, 3), 3.0)[..., None]
    N = np.cross(np.gradient(S2, axis=1), np.gradient(S2, axis=0))
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    if float((N * F.N).sum()) < 0:
        N = -N
    f = Field(F.us, F.vs, S2, smooth(N, 3.0), coll, name)
    f.G = ((S - S2) * f.N).sum(2)
    return f


def join_families(coll, fams):
    """Merge sewn pieces into whole items: fams = [(root object, name prefix(es) of its pieces)]. Bevels are applied first (one
    left on the root would spread over all its pieces)."""
    import bpy
    for r, f in fams:
        root = bpy.data.objects.get(r)
        if root is None:
            continue
        kids = [o for o in coll.all_objects if o.name.startswith(f) and o is not root]
        for o in [root] + kids:
            for m in list(o.modifiers):
                if m.type == "BEVEL":
                    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]):
                        bpy.ops.object.modifier_apply(modifier=m.name)
        if kids:
            with bpy.context.temp_override(active_object=root, object=root, selected_objects=[root] + kids, selected_editable_objects=[root] + kids):
                bpy.ops.object.join()
