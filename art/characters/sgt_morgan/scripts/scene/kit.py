"""Reusable pieces of the hangar set: a small mesh builder, the materials, and the props (cases, helmet, vest, bench...).

Everything is a real mesh with UVs in metres (divided by the material's tile), a few hundred to a few thousand triangles,
one mesh per prop type instanced by objects, so the set exports. Bevels carry their own material (`<paint>.edge`, worn
bare metal), which is what makes the edges catch light.
"""
import math, os
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); PROJECT = os.path.dirname(os.path.dirname(HERE))
import layout as LY
EDGED = LY.EDGED
TEX = os.path.join(PROJECT, "cache", "scene", "tex")


def rotz(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.0]])


def frame(x, z=(0, 0, 1)):
    """Rotation whose local X runs along x and whose local Z is as near z as it can be."""
    x = np.asarray(x, float); x = x / np.linalg.norm(x)
    z = np.asarray(z, float); y = np.cross(z, x); y /= np.linalg.norm(y)
    return np.stack([x, y, np.cross(x, y)], 1)


# ------------------------------------------------------------------ materials: plain PBR maps painted by textures.py, so they export as they are
LAMP = {   # emission colour (linear), strength: scene-linear radiance
    "L.cool":  ((.74, .90, 1.00), 14.0),
    "L.white": ((1.00, .98, .95), 15.0),
    "L.warm":  ((1.00, .62, .30), 16.0),
    "L.warmw": ((1.00, .80, .58), 5.5),
    "L.dim":   ((1.00, .74, .46), .75),
    "L.slit":  ((1.00, .76, .50), .22),
    "L.teal":  ((.10, .55, .80), .4),
    "L.visor": ((.10, .42, .95), .10),
    "L.strip": ((.62, .82, 1.00), .55),
    "L.rampb": ((.60, .82, 1.00), .55),
    "L.rampd": ((.64, .78, 1.00), .10),
    "L.rampw2": ((1.00, .84, .68), .40),
    "L.ramp":  ((.66, .82, 1.00), .22),
    "L.rampw": ((1.00, .86, .74), .10),
    "L.warmd": ((1.00, .74, .46), 1.6),
    "L.roof":  ((.60, .82, 1.00), 1.6),
    "L.bay":   ((.46, .70, .98), .17),
    "L.win":   ((.60, .78, .95), .13),
    "L.haze":  ((.60, .78, .95), .42),
}


def _img(name, data):
    p = os.path.join(TEX, name + ".png"); im = bpy.data.images.load(p, check_existing=True)
    im.colorspace_settings.name = "Non-Color" if data else "sRGB"; im.name = "Set." + name
    return im


class Nodes:
    def __init__(self, mat):
        mat.use_nodes = True; self.t = mat.node_tree; self.t.nodes.clear()
        self.out = self.t.nodes.new("ShaderNodeOutputMaterial")

    def n(self, kind, **inp):
        nd = self.t.nodes.new(kind)
        for k, v in inp.items():
            setattr(nd, k, v)
        return nd

    def link(self, a, b):
        self.t.links.new(a, b)

    def math(self, op, a, b=0.0):
        nd = self.n("ShaderNodeMath"); nd.operation = op
        for v, s in zip((a, b), nd.inputs):
            if hasattr(v, "is_output"): self.link(v, s)
            else: s.default_value = v
        return nd.outputs[0]

    def mul(self, a, b):
        nd = self.n("ShaderNodeMix"); nd.data_type = "RGBA"; nd.blend_type = "MULTIPLY"; nd.inputs[0].default_value = 1.0; self.link(a, nd.inputs[6])
        if hasattr(b, "is_output"): self.link(b, nd.inputs[7])
        else: nd.inputs[7].default_value = (*b, 1)
        return nd.outputs[2]

    def tex(self, im):
        uv = self.n("ShaderNodeUVMap"); uv.uv_map = "UVMap"; nd = self.n("ShaderNodeTexImage"); nd.image = im; self.link(uv.outputs[0], nd.inputs[0]); return nd


def map_material(name):
    """<name>_base/_orm/_nor.png on a Principled BSDF, times the vertex colour (contact dirt) and, for the hull's tones, a factor."""
    base = name.replace(".edge", ""); edge = name.endswith(".edge"); f = LY.HULL.get(base); src = ("hull" if f else base) + (".edge" if edge else "")
    m = bpy.data.materials.new("Set." + name); N = Nodes(m); p = N.n("ShaderNodeBsdfPrincipled"); c = N.tex(_img(src + "_base", False)).outputs[0]
    if f and base != "hull": c = N.mul(c, f if not edge else tuple(min(1, 1.5 * x) for x in f))
    vc = N.n("ShaderNodeVertexColor", layer_name="Col"); N.link(N.mul(c, vc.outputs[0]), p.inputs["Base Color"])
    s = N.n("ShaderNodeSeparateColor"); N.link(N.tex(_img(src + "_orm", True)).outputs[0], s.inputs[0]); N.link(s.outputs[1], p.inputs["Roughness"]); N.link(s.outputs[2], p.inputs["Metallic"])
    if os.path.exists(os.path.join(TEX, src + "_nor.png")):
        b = N.n("ShaderNodeNormalMap"); N.link(N.tex(_img(src + "_nor", True)).outputs[0], b.inputs[1]); N.link(b.outputs[0], p.inputs["Normal"])
    N.link(p.outputs[0], N.out.inputs[0])
    tl = LY.HULL_TILE if f else LY.PAINT[base][5] if base in LY.PAINT else {"floor.out": 6.0}.get(base, 1.0)
    if edge: tl = .5 if not f else .8
    m["tile"] = tl if isinstance(tl, tuple) else (tl, tl)
    return m


def lamp_material(name):
    col, s = LAMP[name]
    m = bpy.data.materials.new("Set." + name); N = Nodes(m)
    p = N.n("ShaderNodeBsdfPrincipled"); p.inputs["Base Color"].default_value = (.01, .01, .01, 1); p.inputs["Emission Color"].default_value = (*col, 1); p.inputs["Emission Strength"].default_value = s
    N.link(p.outputs[0], N.out.inputs[0]); m["tile"] = (1.0, 1.0)
    return m


def glass_material(name, col=(.012, .016, .020), rough=.12, glow=None):
    m = bpy.data.materials.new("Set." + name); N = Nodes(m)
    p = N.n("ShaderNodeBsdfPrincipled"); p.inputs["Base Color"].default_value = (*col, 1); p.inputs["Roughness"].default_value = rough
    if glow: p.inputs["Emission Color"].default_value = (*glow[0], 1); p.inputs["Emission Strength"].default_value = glow[1]
    N.link(p.outputs[0], N.out.inputs[0]); m["tile"] = (1.0, 1.0)
    return m


def label_material():
    """White stickers and stencils from one small atlas (labels.py draws it)."""
    m = bpy.data.materials.new("Set.label"); N = Nodes(m)
    t = N.tex(_img("labels", False)); t.extension = "CLIP"
    p = N.n("ShaderNodeBsdfPrincipled"); N.link(t.outputs[0], p.inputs["Base Color"]); N.link(t.outputs[1], p.inputs["Alpha"])
    p.inputs["Roughness"].default_value = .6; N.link(p.outputs[0], N.out.inputs[0]); m["tile"] = (1.0, 1.0)
    return m


_mats = {}


def mat(name):
    m = _mats.get(name)
    if m is None:
        if name in LAMP: m = lamp_material(name)
        elif name == "glass": m = glass_material(name)
        elif name == "visor": m = glass_material(name, (.006, .012, .020), .06)
        elif name == "visor.lit": m = glass_material(name, (.006, .012, .020), .08, LAMP["L.visor"])
        elif name == "label": m = label_material()
        else: m = map_material(name)
        _mats[name] = m
    return m


# ------------------------------------------------------------------ mesh builder
class MB:
    def __init__(self, seed=0):
        self.V, self.F, self.M, self.UV, self.names, self.n = [], [], [], [], [], 0
        self.R, self.o = np.eye(3), np.zeros(3)
        self.rng = np.random.default_rng(seed)

    def at(self, o=(0, 0, 0), R=None):
        self.o, self.R = np.asarray(o, float), (np.eye(3) if R is None else R)
        return self

    def slot(self, name):
        if name not in self.names:
            self.names.append(name)
        return self.names.index(name)

    def add(self, V, F, m, uv=None):
        """V (n,3), F list of index lists, m a material name or a list of them; uv: one list of (u, v) per face, else box-projected."""
        V = np.asarray(V, float) @ self.R.T + self.o
        self.V.append(V)
        for i, f in enumerate(F):
            self.F.append([j + self.n for j in f]); self.M.append(self.slot(m if isinstance(m, str) else m[i]))
            self.UV.append(uv[i] if uv else None)
        self.n += len(V)

    def box(self, c, s, m, bev=.006, R=None, e=None):
        """Chamfered box centred at c, size s; the chamfers take the paint's worn-edge material."""
        h = np.asarray(s, float) / 2; b = min(bev, h.min() * .45)
        e = e or (m + ".edge" if m in EDGED else m)
        S = [(x, y, z) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
        V, ix = [], {}
        for q in S:
            for a in range(3):
                p = [q[i] * (h[i] if i == a else h[i] - b) for i in range(3)]
                ix[q, a] = len(V); V.append(p)
        F, M = [], []
        for a in range(3):
            u, v = (a + 1) % 3, (a + 2) % 3
            for sgn in (-1, 1):
                f = []
                for su, sv in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    q = [0, 0, 0]; q[a], q[u], q[v] = sgn, su, sv; f.append(ix[tuple(q), a])
                F.append(f if sgn > 0 else f[::-1]); M.append(m)
            for su in (-1, 1):                                   # the edge between faces u and v, running along a
                for sv in (-1, 1):
                    q0, q1 = [0] * 3, [0] * 3
                    q0[a], q1[a] = -1, 1; q0[u] = q1[u] = su; q0[v] = q1[v] = sv
                    f = [ix[tuple(q0), u], ix[tuple(q1), u], ix[tuple(q1), v], ix[tuple(q0), v]]
                    F.append(f if su * sv < 0 else f[::-1]); M.append(e)
        for q in S:
            f = [ix[q, 0], ix[q, 1], ix[q, 2]]
            F.append(f if q[0] * q[1] * q[2] > 0 else f[::-1]); M.append(e)
        V = np.array(V)
        if R is not None:
            V = V @ np.asarray(R).T
        self.add(V + np.asarray(c, float), F, M)

    def beam(self, a, b, w, h, m, up=(0, 0, 1), bev=.008):
        """A box from a to b, w wide and h high."""
        a, b = np.asarray(a, float), np.asarray(b, float); d = b - a; L = np.linalg.norm(d)
        if abs(np.dot(d / L, up)) > .98:
            up = (0, 1, 0)
        self.box((a + b) / 2, (L, w, h), m, bev, frame(d, up))

    def ibeam(self, a, b, w, h, m, t=.03, up=(0, 0, 1)):
        a, b = np.asarray(a, float), np.asarray(b, float); d = b - a; L = np.linalg.norm(d)
        if abs(np.dot(d / L, up)) > .98:
            up = (0, 1, 0)
        R = frame(d, up); c = (a + b) / 2
        self.box(c, (L, t * .7, h), m, .004, R)
        for s in (-1, 1):
            self.box(c + R @ np.array([0, 0, s * (h / 2 - t / 2)]), (L, w, t), m, .006, R)

    def tube(self, path, r, m, n=10, caps=True):
        P = np.asarray(path, float); V, F = [], []
        T = np.gradient(P, axis=0) if len(P) > 2 else np.tile(P[1] - P[0], (len(P), 1))
        ref = np.array([0, 0, 1.0]) if abs(T[0][2]) < .9 * np.linalg.norm(T[0]) else np.array([1.0, 0, 0])
        rr = np.broadcast_to(r, len(P))
        for p, t, rad in zip(P, T, rr):
            t = t / max(np.linalg.norm(t), 1e-9); u = np.cross(t, ref)
            if np.linalg.norm(u) < 1e-3: u = np.cross(t, (0, 1, 0) if abs(t[1]) < .9 else (1, 0, 0))      # a bend that turns onto the reference axis
            u /= np.linalg.norm(u); v = np.cross(t, u); ref = np.cross(u, t) if len(P) > 2 else ref
            for k in range(n):
                a = 2 * math.pi * k / n; V.append(p + rad * (math.cos(a) * u + math.sin(a) * v))
        for i in range(len(P) - 1):
            for k in range(n):
                j = (k + 1) % n; F.append([i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k])
        if caps:
            F.append(list(range(n))[::-1]); F.append([(len(P) - 1) * n + k for k in range(n)])
        self.add(V, F, m)

    def cyl(self, a, b, r, m, n=16, bev=.12):
        a, b = np.asarray(a, float), np.asarray(b, float); d = (b - a); L = np.linalg.norm(d); d = d / L; k = min(r * bev, L * .3)
        self.tube([a, a + d * 1e-4, a + d * k, b - d * k, b - d * 1e-4, b], [1e-4, r - k, r, r, r - k, 1e-4], m, n, caps=False)

    def prism(self, poly, d, m, R=None, o=(0, 0, 0), e=None):
        """Polygon (n, 2) in the local XZ plane, extruded d along local +Y."""
        P = np.asarray(poly, float); n = len(P)
        V = np.concatenate([np.c_[P[:, 0], np.zeros(n), P[:, 1]], np.c_[P[:, 0], np.full(n, d), P[:, 1]]])
        F = [list(range(n)), [n + i for i in range(n)][::-1]] + [[i, n + i, n + (i + 1) % n, (i + 1) % n] for i in range(n)]
        if R is not None:
            V = V @ R.T
        self.add(V + np.asarray(o, float), F, [m, m] + [e or m] * n)

    def quad(self, p, m, uv=None):
        self.add(p, [[0, 1, 2, 3]], m, [uv] if uv else None)

    def label(self, c, w, h, cell, R=None):
        """Sticker or stencil: a quad facing local -Y, cell = (col, row) of the 4 x 4 atlas."""
        u, v = cell[0] / 4, 1 - (cell[1] + 1) / 4
        p = np.array([[-w / 2, 0, -h / 2], [w / 2, 0, -h / 2], [w / 2, 0, h / 2], [-w / 2, 0, h / 2]])
        if R is not None:
            p = p @ np.asarray(R).T
        self.quad(p + np.asarray(c, float), "label", [(u, v), (u + .25, v), (u + .25, v + .25), (u, v + .25)])

    def ellipsoid(self, c, r, m, nu=24, nv=14, z0=-1.0, z1=1.0, shape=None):
        V, F = [], []
        for j in range(nv + 1):
            z = z0 + (z1 - z0) * (1 - math.cos(math.pi * j / nv)) / 2
            q = math.sqrt(max(0, 1 - z * z)) + 1e-5
            for i in range(nu):
                a = 2 * math.pi * i / nu; p = np.array([q * math.cos(a), q * math.sin(a), z])
                V.append(shape(p) if shape else p)
        V = np.array(V) * np.asarray(r, float) + np.asarray(c, float)
        F = [[j * nu + i, j * nu + (i + 1) % nu, (j + 1) * nu + (i + 1) % nu, (j + 1) * nu + i] for j in range(nv) for i in range(nu)]
        self.add(V, F, m)

    def mesh(self, name, smooth=False, dirt=0.0, jitter=True, angle=32):
        """dirt: how far the colour falls toward the floor (contact grime, in the vertex colour)."""
        me = bpy.data.meshes.new("Set." + name)
        V = np.concatenate(self.V); bad = ~np.isfinite(V).all(1)
        if bad.any(): raise ValueError(f"{name}: {bad.sum()} vertices are not numbers")
        me.from_pydata(V.tolist(), [], self.F)
        for n in self.names:
            me.materials.append(mat(n))
        me.polygons.foreach_set("material_index", np.array(self.M, np.int32))
        tile = np.array([tuple(me.materials[i]["tile"]) for i in range(len(self.names))])
        jit = self.rng.uniform(0, 1, 2) if jitter else np.zeros(2)
        uv = me.uv_layers.new(name="UVMap"); buf = np.zeros((len(me.loops), 2), np.float32); L = 0; li = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", li)
        for f, mi, u in zip(self.F, self.M, self.UV):
            k = len(f)
            if u is not None:
                buf[L:L + k] = u
            else:
                p = V[f]; nr = np.cross(p[1] - p[0], p[2] - p[1]); a = int(np.argmax(np.abs(nr)))
                i, j = {0: (1, 2), 1: (0, 2), 2: (0, 1)}[a]
                buf[L:L + k] = p[:, (i, j)] / tile[mi] + jit + (.37 * a if jitter else 0)
            L += k
        uv.data.foreach_set("uv", buf.ravel())
        z = V[:, 2]; g = np.ones(len(V)) if not dirt else 1 - dirt * (1 - np.clip(z / .30, 0, 1)) ** 1.5 - .25 * dirt * (1 - np.clip(z / max(z.max(), .01), 0, 1))
        c = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER"); q = np.ones((len(li), 4), np.float32); q[:, :3] = g[li][:, None]; c.data.foreach_set("color", q.ravel())
        me.update()
        if smooth:
            me.shade_smooth()
            me.set_sharp_from_angle(angle=math.radians(angle))
        return me


# ------------------------------------------------------------------ props. Origin: middle of the footprint on the floor; front faces local -Y
def case_a(w=.60, d=.50, h=.68, col="caseblue", seed=1):
    """Moulded transport case as drawn: a black core that shows through deep gaps, corner castings with fork slots, a lid, a handle well,
    a middle panel between two rods, a lower panel over a slotted sill, latches bridging the gaps."""
    b = MB(seed); rn = np.random.default_rng(seed); s = min(1.0, h / .60, w / .5)
    b.box((0, 0, h / 2), (w - .075, d - .075, h - .04), "hullblack", .004)
    p = .088 * s; hz = lambda a, c: ((a + c) / 2 * h, (c - a) * h)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * (w / 2 - p / 2), sy * (d / 2 - p / 2)
            for a, c, g in ((.0, .13, .012), (.145, .765, 0), (.78, 1.0, .014)):
                z, zz = hz(a, c); b.box((x, y, z), (p + g, p + g, zz), col, .012 * s + .002)
            for z in (.44, .62, .27):
                b.box((x, y - sy * -(p / 2 - .004), z * h), (p * .38, .012, h * .075), "hullblack", .001); b.box((x + sx * (p / 2 - .004), y, z * h), (.012, p * .38, h * .075), "hullblack", .001)
            for z in (.05, .90): b.box((x + sx * (p / 2 + .006), y, z * h), (.006, .014, .014), "bare", .002)
    for q, L, dep in ((0, w, d), (2, w, d), (3, d, w), (1, d, w)):
        R = rotz(q * math.pi / 2); dep = dep / 2
        f = lambda c, sz, m, bev=.005: b.box(R @ np.array([c[0], -dep + c[1], c[2]]), sz, m, bev, R)
        g = .052 * s; Lc = L - 2 * p - 2 * g - .01
        z, zz = hz(.80, .985); f((0, .020, z), (Lc, .05, zz), col, .012); f((0, .000, h * .815), (Lc * .96, .02, .014), col); f((0, .004, h * .93), (Lc * .22, .03, .020), "hullblack")
        z, zz = hz(.565, .775); f((0, .034, z), (Lc, .04, zz), col, .006); f((0, .012, h * .735), (Lc * .74, .036, h * .040), col, .008); f((0, .013, h * .640), (Lc * .22, .010, h * .065), "hullblack", .001); f((0, .014, h * .585), (Lc * .98, .022, .012), col)
        z, zz = hz(.295, .545); f((0, .016, z), (Lc + g * .7, .05, zz), col, .010); f((0, -.008, h * .425), (Lc * .20, .006, h * .055), "hullblack", .001); f((0, -.006, h * .390), (Lc * .24, .020, .010), col, .003)
        for k in (-1, 1):
            x = k * (Lc / 2 + g * .15); c0, c1 = (R @ np.array([x, -dep - .012, h * a]) for a in (.31, .53)); b.tube([c0, c1], .0055 * s, "bare", 6)
            for a in (.31, .53): f((x, -.006, h * a), (.018, .022, .022), "steel", .004)
        z, zz = hz(.12, .275); f((0, .030, z), (Lc, .05, zz), col, .008); f((0, .006, h * .20), (Lc * .14, .010, h * .04), "steel", .003); f((Lc * .22, .0055, h * .235), (.012, .006, .012), "bare", .002)
        z, zz = hz(.02, .105); f((0, .018, z), (Lc + g, .05, zz), col, .008); f((Lc * .08, -.007, h * .052), (Lc * .30, .006, h * .055), "hullblack", .001)
        for k in (-1, 1):
            x = k * (Lc / 2 + g / 2 + .002); f((x, .016, h * .66), (g * .52, .03, h * .24), "gunmetal", .004); f((x, .002, h * .80), (g * .9, .028, h * .085), "steel", .006); f((x, -.012, h * .775), (g * .55, .010, h * .035), "bare", .003)
            f((x, .018, h * .17), (g * .5, .03, h * .13), "gunmetal", .004); f((x, .004, h * .115), (g * .85, .022, h * .045), "steel", .005)
    for y in (-.28, 0, .28): b.box((0, y * d, h - .010), (w * .62, .03, .022), col, .005)
    e = -d / 2 - .009
    for x, z, a, c, cell in ((-1, .905, .052, .030, (0, 1)), (1, .905, .052, .030, (0, 1)), (-1, .865, .052, .026, (0, 1)), (-1, .705, .034, .085, (2, 0)), (1, .70, .034, .070, (2, 0)), (-1, .20, .034, .085, (2, 0))):
        b.label((x * (w / 2 - p / 2), e + (.0085 if z < .78 else .0015), z * h), a * s, c * s, cell)
    b.label((w * .11, -d / 2 - .0105, h * .48), .11 * s, .05 * s, (int(rn.integers(0, 3)), 2)); b.label((-w * .10, -d / 2 + .0045, h * .905), .10 * s, .05 * s, (0, 3))
    return b.mesh("case.a." + str(seed), dirt=.45)


def case_b(w=.30, d=.50, h=.73, col="casegrey", seed=2):
    """The tall narrow case with the two white labels: edge frame, piano hinge, side latches."""
    b = MB(seed)
    b.box((0, 0, h / 2), (w - .02, d - .02, h - .02), col, .008)
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box((sx * (w / 2 - .018), sy * (d / 2 - .018), h / 2), (.042, .042, h), col, .012)
        b.box((sx * (w / 2 - .02), 0, h - .02), (.045, d, .042), col, .012); b.box((sx * (w / 2 - .02), 0, .02), (.045, d, .042), col, .012)
    for sy in (-1, 1):
        for z in (h - .02, h - .11, .02):
            b.box((0, sy * (d / 2 - .018), z), (w, .042, .036), col, .010)
    for z in (.25, .55):
        b.box((-w / 2 - .004, -.12, h * z), (.03, .09, .06), "steel")
        b.box((-w / 2 - .004, .12, h * z), (.03, .09, .06), "steel")
        b.box((w / 2 + .004, -.12, h * z), (.03, .09, .06), "steel")
    b.label((.0, -d / 2 + .007, h * .775), .085, .085, (0, 0)); b.label((.0, -d / 2 + .007, h * .635), .085, .12, (1, 0))
    b.label((-.03, -d / 2 + .009, h * .22), .14, .07, (0, 3))
    return b.mesh("case.b", dirt=.45)


def case_c(w=1.05, d=.60, h=.62, col="caseolive", seed=3):
    """Long low case with two vent slots (the near one at the viewer's far left)."""
    b = MB(seed)
    b.box((0, 0, h / 2 + .02), (w - .02, d - .02, h - .06), col, .02)
    b.box((0, 0, h - .06), (w + .01, d + .01, .10), col, .018); b.box((0, 0, h - .14), (w + .006, d + .006, .02), "casedark")
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box((sx * (w / 2 - .05), sy * (d / 2 - .05), .04), (.13, .13, .08), col, .012)
        b.box((sx * w * .30, -d / 2 - .012, h - .13), (.07, .035, .13), "steel"); b.box((sx * w * .30, d / 2 + .012, h - .13), (.07, .035, .13), "steel")
    for z in (.42, .32):
        for sx in (-1, 1):
            b.box((sx * w * .22, -d / 2 + .008, h * z), (w * .24, .012, .028), "hullblack")
            b.box((sx * w * .22, -d / 2 + .003, h * z + .022), (w * .26, .02, .01), col)
    b.label((0, -d / 2 - .0005 + .009, h * .60), .22, .09, (0, 2))
    return b.mesh("case.c", dirt=.45)


def crate(w=.9, d=.7, h=.8, col="casedark", seed=4, ribs=3):
    """Plain equipment crate for the middle and far distance."""
    b = MB(seed)
    b.box((0, 0, h / 2 + .02), (w - .04, d - .04, h - .04), col, .012)
    b.box((0, 0, h - .05), (w, d, .10), col, .014); b.box((0, 0, .06), (w, d, .09), col, .014)
    for i in range(ribs):
        x = (i / (ribs - 1) - .5) * (w - .07) if ribs > 1 else 0
        for sy in (-1, 1):
            b.box((x, sy * (d / 2 - .012), h / 2), (.06, .03, h - .10), col, .008)
    for sx in (-1, 1):
        for y in (-.5, .5):
            b.box((sx * (w / 2 - .012), y * (d - .07), h / 2), (.03, .06, h - .10), col, .008)
    for k in (-1, 1):
        b.box((k * w * .22, -d / 2 - .012, h - .10), (.06, .03, .10), "steel")
    b.label((w * .18, -d / 2 + .018, h * .55), .22, .11, ((seed % 3), 2))
    return b.mesh(f"crate.{seed}", dirt=.45)


def cabinet(w=.75, d=.6, h=1.45, col="hulldark", seed=5):
    b = MB(seed)
    b.box((0, 0, h / 2), (w, d, h), col, .015)
    for k in range(4):
        b.box((0, -d / 2 - .004, h * (.14 + .235 * k)), (w - .10, .03, h * .20), col, .008)
        b.box((0, -d / 2 - .024, h * (.19 + .235 * k)), (.22, .02, .025), "steel")
    b.box((0, 0, h + .02), (w + .03, d + .03, .05), "steel", .01)
    return b.mesh(f"cabinet.{seed}", dirt=.45)


def helmet(shell="helm", mask=True, seed=6, lit=False):
    """Closed helmet, sculpted as one surface: high round dome, brow over a wide wrapped visor, cheeks running into a narrow jaw with a breather.
    About 0.25 wide, 0.31 deep, 0.30 high; the face looks along local -Y."""
    b = MB(seed); nu, nv = 72, 44; st = lambda x, a, c: (lambda q: q * q * (3 - 2 * q))(min(1.0, max(0.0, (x - a) / (c - a))))
    V, F, M = [], [], []; vm = "visor.lit" if lit else "visor"
    def band(a, z):                                                                   # 1 inside the visor opening: wide, dipping at the nose
        lo, hi = -.20 - .10 * math.exp(-(a / .30) ** 2) + .16 * (abs(a) / 1.15) ** 2, .30 - .06 * (abs(a) / 1.15) ** 2
        return min(st(z, lo - .02, lo + .03), 1 - st(z, hi - .03, hi + .02)) * (1 - st(abs(a), 1.05, 1.18))
    for jv in range(nv + 1):
        z = -math.cos(math.pi * (.10 + .90 * jv / nv)) if jv else -.96
        for iu in range(nu):
            t = 2 * math.pi * iu / nu; q = math.sqrt(max(0.0, 1 - z * z)); zz = z
            if z < 0: q = (1 - abs(z) ** 3.2) ** .40                                     # fuller below the equator than a ball
            x, y = q * math.cos(t), q * math.sin(t); a = math.atan2(x, -y); fr = max(0.0, math.cos(a))
            low = st(-z, .12, .95); X = x * (1 - .34 * low * fr ** .6 - .10 * low); Y = y * (1 - .06 * low) - .16 * low * fr ** 3 + (.10 * low if y > 0 else 0)
            rad = 1.0 + .035 * math.exp(-((z - .36) / .05) ** 2) * (1 - st(abs(a), 1.2, 1.5)) + .025 * math.exp(-((abs(a) - 1.24) / .07) ** 2) * (1 - st(abs(z), .3, .6)) - .030 * band(a, z)
            rad += .020 * math.exp(-(a / .10) ** 2) * st(z, .45, .7) + .030 * math.exp(-((abs(a) - .55) / .16) ** 2) * low * (1 - st(-z, .7, .95))
            V.append((X * .122 * rad, Y * .148 * rad + .01, .158 + zz * (.142 if z > 0 else .150)))
    for jv in range(nv):
        for iu in range(nu):
            f = [jv * nu + iu, jv * nu + (iu + 1) % nu, (jv + 1) * nu + (iu + 1) % nu, (jv + 1) * nu + iu]; p = np.mean([V[i] for i in f], 0); a = math.atan2(p[0] / .122, -(p[1] - .01) / .148); z = (p[2] - .158) / (.142 if p[2] > .158 else .150)
            F.append(f); w = band(a, z); M.append(vm if w > .55 else "rubber" if w > .08 else "gunmetal" if z < -.80 or (abs(a) < .34 and z < -.34 and mask) else shell)
    b.add(V, F, M); b.add([V[i] for i in range(nu)], [list(range(nu))[::-1]], "hullblack")
    for s in (-1, 1):
        b.cyl((s * .108, .030, .135), (s * .134, .032, .135), .040, "gunmetal", 20, .25); b.cyl((s * .130, .031, .135), (s * .141, .032, .135), .023, shell, 16, .2); b.box((s * .127, -.010, .182), (.010, .052, .016), "gunmetal", .004, rotz(-s * .12))
        if mask: b.cyl((s * .040, -.128, .056), (s * .060, -.156, .046), .020, "gunmetal", 16, .25); b.cyl((s * .058, -.153, .047), (s * .062, -.160, .045), .013, "steel", 12, .2)
    if mask: b.box((0, -.158, .060), (.030, .014, .034), "gunmetal", .006); [b.box((0, -.166, .050 + .010 * i), (.022, .004, .0035), "hullblack", .001) for i in range(3)]
    return b.mesh("helmet." + shell + str(seed) + (".lit" if lit else ""), smooth=True, angle=50)


def _cloth(b, rings, col, nu=36, folds=7, depth=.10, seed=0, cap=True):
    """Loft of soft rings (centre, half width, half depth): folds that deepen toward the hem and wander, so it reads as hanging cloth."""
    r = np.random.default_rng(seed); ph = r.uniform(0, 6.3, 4); V, F = [], []; n = len(rings)
    for i, (c, w, d) in enumerate(rings):
        k = i / max(1, n - 1); am = depth * k ** 1.2
        for u in range(nu):
            a = 2 * math.pi * u / nu; g = 1 + am * (.62 * math.sin(folds * a + ph[0] + .9 * k) + .38 * math.sin((2 * folds - 3) * a + ph[1] - 1.7 * k)) + .035 * math.sin(3 * a + 9 * k + ph[2])
            V.append((c[0] + w * math.cos(a) * g, c[1] + d * math.sin(a) * g, c[2] + .012 * k * math.sin(4 * a + ph[3])))
    F = [[i * nu + u, (i + 1) * nu + u, (i + 1) * nu + (u + 1) % nu, i * nu + (u + 1) % nu] for i in range(n - 1) for u in range(nu)]
    if cap: F += [list(range(nu)), [(n - 1) * nu + u for u in range(nu)][::-1]]
    b.add(V, F, col)


def garment(col="cloth", L=.78, sleeves=True, seed=8, belt=False):
    """A field jacket or coat on a hanger; local origin at the hook, faces local -Y, about 0.44 across the shoulders."""
    b = MB(seed); r = np.random.default_rng(seed); b.tube([(0, 0, .0), (.012, 0, .02), (0, 0, .035), (-.012, 0, .02), (0, 0, -.04)], .004, "bare", 6)
    P = [(.0, .045, .040), (.02, .06, .050), (.045, .13, .060), (.075, .190, .070), (.12, .205, .080), (.20, .195, .088), (.32, .185, .085), (.45, .182, .080), (.60, .195, .082), (.75, .210, .088), (.90, .222, .094), (1.0, .228, .096)]
    _cloth(b, [((r.normal(0, .006) * k, r.normal(0, .008) * k, -.05 - k * L * (1 if k > .15 else 1)), w, d) for k, w, d in P], col, folds=6, depth=.13, seed=seed)
    if sleeves:
        for s in (-1, 1):
            q = [(0, .070, .062), (.12, .072, .066), (.3, .062, .058), (.5, .056, .054), (.7, .054, .052), (.88, .050, .048), (1.0, .046, .044)]
            _cloth(b, [((s * (.185 + .055 * k ** .7), .012 * math.sin(5 * k + s), -.115 - k * .56), w * (1 + .10 * math.sin(26 * k + s)), d * (1 + .12 * math.sin(23 * k + 1))) for k, w, d in [(t_, *[np.interp(t_, [x[0] for x in q], [x[j] for x in q]) for j in (1, 2)]) for t_ in np.linspace(0, 1, 15)]], col, nu=18, folds=3, depth=.05, seed=seed + s)
    b.tube([(.055 * math.cos(a), .046 * math.sin(a), -.045 + .012 * math.sin(a)) for a in np.linspace(.6, 5.7, 14)], .012, col, 7)
    for s in (-1, 1): b.box((s * .095, -.082, -.05 - .30 * L), (.105, .022, .12), col, .008); b.box((s * .095, -.094, -.05 - .235 * L), (.108, .008, .035), col, .003)
    if belt: b.tube([(.20 * math.cos(a), .088 * math.sin(a), -.05 - .52 * L) for a in np.linspace(0, 6.283, 25)], .014, "rubber", 6, caps=False)
    return b.mesh(f"garment.{col}.{seed}", smooth=True, angle=60)


def vest(col="cloth", seed=7):
    """A plate carrier on a hanger: soft shell sagging from the shoulder straps, rounded pouches; origin at the hook."""
    b = MB(seed); r = np.random.default_rng(seed); b.tube([(0, 0, .03), (0, 0, -.05), (-.02, 0, -.08), (-.17, 0, -.14)], .005, "bare", 6); b.tube([(0, 0, -.08), (.17, 0, -.14)], .005, "bare", 6)
    for sy in (-1, 1):
        _cloth(b, [((0, sy * (.055 + .010 * k), -.22 - .42 * k), .150 + .035 * math.sin(2.6 * k), .034 + .006 * k) for k in np.linspace(0, 1, 9)], col, nu=30, folds=5, depth=.07, seed=seed + sy)
        for i in range(3):
            x = -.108 + .108 * i; q = r.normal(0, .006); b.box((x, sy * .112 + q, -.53), (.090, .062, .165), col, .022); b.box((x, sy * .130 + q, -.462), (.094, .040, .050), col, .014); b.box((x, sy * .150 + q, -.50), (.022, .010, .070), "rubber", .003)
        b.box((0, sy * .096, -.34), (.215, .022, .115), col, .010); b.box((.02, sy * .108, -.34), (.10, .006, .045), "rubber", .002)
    for sx in (-1, 1):
        P = [(sx * .105, .062 * math.cos(a), -.21 + .085 * math.sin(a)) for a in np.linspace(0, math.pi, 9)]
        for p, q in zip(P[:-1], P[1:]): b.beam(p, q, .062, .020, col, up=(1, 0, 0), bev=.005)
        b.box((sx * .178, 0, -.53), (.020, .12, .13), col, .008)
    return b.mesh("vest." + col + str(seed), smooth=True, angle=50)


def coat(col="clothgrey", seed=8):
    """A long padded garment or rifle bag hanging from a rail."""
    b = MB(seed); b.tube([(0, 0, .03), (0, 0, -.07)], .005, "bare", 6)
    _cloth(b, [((0, 0, z), w, d) for z, w, d in ((-.06, .03, .03), (-.09, .09, .055), (-.14, .14, .075), (-.30, .155, .085), (-.50, .160, .090), (-.70, .165, .092), (-.90, .160, .088), (-1.0, .15, .08), (-1.03, .10, .05))], col, nu=30, folds=5, depth=.06, seed=seed)
    for z in (-.30, -.72): b.tube([(.168 * math.cos(a), .100 * math.sin(a), z) for a in np.linspace(0, 6.283, 21)], .012, "rubber", 6, caps=False)
    b.box((0, -.095, -.50), (.17, .045, .25), col, .018)
    return b.mesh(f"coat.{col}.{seed}", smooth=True, angle=60)


def coil(R=.17, r=.013, turns=5, seed=14, m="rubber"):
    """A coil of cable or hose hanging from a hook at the local origin."""
    b = MB(seed); q = np.random.default_rng(seed)
    for i in range(turns): k = R * (1 + q.normal(0, .06)); y = (i - turns / 2) * r * 1.5; b.tube([(k * .82 * math.sin(a), y + .008 * math.sin(3 * a + i), -k * 1.12 + k * 1.10 * math.cos(a)) for a in np.linspace(0, 6.283, 26)], r, m, 7, caps=False)
    b.box((0, 0, -.05), (.035, turns * r * 1.9, .05), "cloth", .006)
    return b.mesh(f"coil.{seed}", smooth=True)


def jerrycan(col="caseolive", seed=15):
    b = MB(seed); b.box((0, 0, .215), (.345, .165, .43), col, .035); b.box((0, 0, .215), (.25, .172, .30), col, .012)
    for s in (-1, 1):
        for a, c in (((-.10, .14), (.10, .30)), ((-.10, .30), (.10, .14))): b.beam((a[0], s * .086, a[1]), (c[0], s * .086, c[1]), .02, .012, col, up=(0, s, 0))
        b.tube([(-.10, s * .045, .43), (-.09, s * .045, .468), (.05, s * .045, .468), (.06, s * .045, .43)], .009, col, 7)
    b.cyl((.13, 0, .42), (.145, 0, .475), .028, "steel", 12)
    return b.mesh("jerrycan." + col, dirt=.4)


def ammo_can(col="caseolive", seed=16):
    b = MB(seed); b.box((0, 0, .085), (.29, .145, .165), col, .008); b.box((0, 0, .176), (.305, .158, .028), col, .008); b.beam((-.06, 0, .200), (.06, 0, .200), .02, .012, "steel"); b.box((.155, 0, .13), (.014, .05, .085), "steel", .003); b.label((0, -.0735, .095), .16, .08, (seed % 3, 2))
    return b.mesh(f"ammo.{col}.{seed}", dirt=.4)


def bench(w=1.55, d=.62, h=1.02, seed=9, shelf=True):
    """Welded steel work bench with an apron, straps hanging from it, a low shelf and feet."""
    b = MB(seed)
    b.box((0, 0, h - .018), (w, d, .036), "steel", .006)
    for sy in (-1, 1):
        b.box((0, sy * (d / 2 - .015), h - .075), (w - .02, .03, .085), "caseblue", .006)
        b.box((0, sy * (d / 2 - .008), h - .034), (w + .01, .024, .03), "steel", .006)
        for sx in (-1, 1):
            b.box((sx * (w / 2 - .035), sy * (d / 2 - .035), (h - .04) / 2), (.065, .065, h - .04), "caseblue", .008)
            b.box((sx * (w / 2 - .035), sy * (d / 2 - .035), .01), (.11, .11, .02), "steel", .004)
            b.box((sx * (w / 2 - .035), sy * (d / 2 - .035), h - .06), (.085, .085, .12), "steel", .01)
    for sx in (-1, 1):
        b.box((sx * (w / 2 - .02), 0, h - .075), (.03, d - .06, .085), "caseblue", .006)
        b.box((sx * (w / 2 - .035), 0, .16), (.04, d - .1, .04), "caseblue", .006)
    if shelf: b.box((0, d * .1, h * .40), (w - .1, d * .7, .03), "steeldark", .005)
    for x in (-.30, .08, .36):
        b.box((x * w, -d / 2 - .006, h - .075), (.075, .035, .125), "gunmetal", .010); b.box((x * w, -d / 2 - .026, h - .06), (.045, .02, .05), "steel", .006); b.box((x * w, -d / 2 - .012, h - .21), (.036, .014, .18), "rubber", .003)
        b.box((x * w, -d / 2 - .012, h - .30), (.045, .02, .05), "gunmetal", .006)
    return b.mesh(f"bench.{seed}")


def rail(w=1.6, h=2.0, d=.45, seed=10):
    """Clothes and weapon rail: two end frames, a top tube and a hanging tube."""
    b = MB(seed)
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box((sx * w / 2, sy * d / 2, h / 2), (.045, .045, h), "steel", .006)
        for z in (h - .02, h * .5, .12):
            b.box((sx * w / 2, 0, z), (.04, d, .04), "steel", .006)
    for sy in (-1, 1):
        b.tube([(-w / 2, sy * d / 2, h - .02), (w / 2, sy * d / 2, h - .02)], .026, "steel", 10)
    b.tube([(-w / 2, 0, h - .16), (w / 2, 0, h - .16)], .024, "bare", 10)
    return b.mesh(f"rail.{seed}", smooth=True)


def radio(seed=11):
    """The instrument box with a carrying frame that stands behind the helmets."""
    b = MB(seed)
    b.box((0, 0, .11), (.42, .28, .18), "caseblue", .02); b.box((0, 0, .215), (.36, .22, .04), "casedark", .012)
    for s in (-1, 1):
        b.tube([(s * .17, -.10, .22), (s * .17, -.10, .275), (s * .17, .10, .275), (s * .17, .10, .22)], .010, "steel", 8)
        b.cyl((s * .12, -.14, .11), (s * .12, -.165, .11), .028, "steel", 12)
    b.tube([(-.17, -.10, .27), (.17, -.10, .27)], .010, "steel", 8); b.box((0, -.145, .12), (.12, .012, .07), "glass", .004)
    return b.mesh("radio", smooth=True)


def chest(w=.62, d=.45, h=.56, seed=12):
    """Red tool chest: drawers, pressed corner straps, a grey lid."""
    b = MB(seed)
    b.box((0, 0, h / 2 + .02), (w - .02, d - .02, h - .04), "red", .012)
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box((sx * (w / 2 - .03), sy * (d / 2 - .03), h / 2), (.07, .07, h), "red", .014)
            for z in (.10, .26, .42):
                b.box((sx * (w / 2 - .002), sy * (d / 2 - .05), z), (.016, .035, .05), "steel", .004)
    b.box((0, 0, h - .02), (w, d, .05), "red", .016)
    for k, z in enumerate((.11, .22, .33, .43)):
        b.box((0, -d / 2 - .002, z), (w - .16, .03, .09), "red", .008); b.box((0, -d / 2 - .022, z + .02), (w - .30, .016, .018), "bare", .004)
        b.box((-w / 2 - .002, 0, z), (.03, d - .16, .085), "red", .008)
    b.tube([(-w / 2 - .01, -.08, h * .62), (-w / 2 - .05, -.08, h * .62), (-w / 2 - .05, .08, h * .62), (-w / 2 - .01, .08, h * .62)], .010, "steel", 8)
    return b.mesh("chest", dirt=.45)


def strip_light(L=1.2, w=.16, lamp="L.warmw", seed=13):
    """A batten fitting: housing with a glowing tube panel facing local -Z and -Y."""
    b = MB(seed)
    b.box((0, 0, .05), (L + .08, w + .05, .07), "steeldark", .01)
    b.box((0, 0, 0), (L, w, .05), lamp, .012, e=lamp)
    for s in (-1, 1):
        b.box((s * (L / 2 + .02), 0, .02), (.03, w + .04, .09), "steel", .006)
    return b.mesh(f"strip.{lamp}.{L:.2f}")
