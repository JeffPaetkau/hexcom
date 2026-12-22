"""Reusable pieces of the hangar set: a small mesh builder, the materials, and the props (cases, helmet, vest, bench...).

Everything is a real mesh with UVs in metres (divided by the material's tile), a few hundred to a few thousand triangles,
one mesh per prop type instanced by objects, so the set exports. Bevels carry their own material (`<paint>.edge`, worn
bare metal), which is what makes the edges catch light.
"""
import math, os
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); PROJECT = os.path.dirname(os.path.dirname(HERE))
TEX = os.path.join(PROJECT, "cache", "scene", "tex")
ASSET = os.path.join(PROJECT, "assets", "textures")
# the photographic sets are 2K; the set never needs more than this many pixels of them (6 GB card shared with other jobs)
FLOOR_PX = 2048


def rotz(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.0]])


def frame(x, z=(0, 0, 1)):
    """Rotation whose local X runs along x and whose local Z is as near z as it can be."""
    x = np.asarray(x, float); x = x / np.linalg.norm(x)
    z = np.asarray(z, float); y = np.cross(z, x); y /= np.linalg.norm(y)
    return np.stack([x, y, np.cross(x, y)], 1)


# ------------------------------------------------------------------ materials
# name: (linear albedo, roughness, metallic, grime 0..1, wear 0..1, tile m)
PAINT = {
    "caseblue":  ((.046, .058, .070), .48, 0, .55, .50, 1.3),
    "casedark":  ((.022, .025, .029), .50, 0, .45, .40, 1.3),
    "casegrey":  ((.115, .115, .105), .55, 0, .55, .45, 1.3),
    "caseolive": ((.060, .058, .046), .55, 0, .55, .45, 1.3),
    "red":       ((.110, .018, .016), .45, 0, .55, .60, .9),
    "yellow":    ((.230, .145, .045), .50, 0, .50, .50, .9),
    "white":     ((.420, .430, .430), .60, 0, .60, .40, 1.3),
    "steel":     ((.110, .120, .135), .42, .5, .60, .50, 1.5),
    "steeldark": ((.030, .034, .040), .45, .3, .60, .35, 2.0),
    "beam":      ((.055, .062, .072), .50, .2, .65, .35, 2.6),
    "wall":      ((.085, .090, .095), .72, 0, .70, .10, 4.5),
    "wallwarm":  ((.200, .185, .165), .75, 0, .65, .10, 4.5),
    "walldark":  ((.018, .021, .025), .65, 0, .60, .15, 4.0),
    "hull":      ((.105, .108, .112), .50, .15, .75, .45, 3.2),
    "hulldark":  ((.036, .040, .046), .48, .15, .70, .40, 3.0),
    "nose":      ((.020, .023, .028), .42, .15, .60, .35, 3.0),
    "hullblack": ((.010, .011, .013), .45, 0, .40, .30, 2.0),
    "grip":      ((.110, .118, .160), .40, .35, .55, .30, .8),
    "bare":      ((.300, .310, .330), .38, .9, .55, .20, 1.2),
    "rubber":    ((.012, .012, .013), .70, 0, .30, .00, 1.0),
    "cloth":     ((.050, .046, .038), .90, 0, .35, .00, .7),
    "clothgrey": ((.055, .060, .066), .90, 0, .35, .00, .7),
    "gold":      ((.135, .098, .052), .28, .1, .45, .35, .8),
    "helm":      ((.028, .028, .027), .30, .1, .45, .45, .8),
    "gunmetal":  ((.018, .018, .020), .40, .4, .40, .50, .6),
}
LAMP = {   # emission colour (linear), strength: scene-linear radiance
    "L.cool":  ((.74, .90, 1.00), 14.0),
    "L.cool2": ((.60, .82, 1.00), 7.0),
    "L.white": ((1.00, .98, .95), 15.0),
    "L.warm":  ((1.00, .62, .30), 16.0),
    "L.warmw": ((1.00, .80, .58), 5.5),
    "L.dim":   ((1.00, .74, .46), .75),
    "L.teal":  ((.10, .55, .80), .4),
    "L.strip": ((.62, .82, 1.00), .55),
    "L.roof":  ((.60, .82, 1.00), 1.6),
    "L.bay":   ((.58, .78, .98), .30),
    "L.win":   ((.60, .78, .95), .13),
    "L.haze":  ((.60, .78, .95), .42),
}
EDGED = {k for k, v in PAINT.items() if v[4] > 0}


def make_textures():
    """cache/scene/tex/grunge.png: three tiling grey maps from CC0 sets packed in RGB (blotches, scuffs, drips), 1024 px."""
    os.makedirs(TEX, exist_ok=True)
    out = os.path.join(TEX, "grunge.png")
    src = [("Metal046B", "Metal046B_2K-JPG_Displacement.jpg"), ("Metal027", "Metal027_2K-JPG_Displacement.jpg"),
           ("SurfaceImperfections017", "SurfaceImperfections017_2K-JPG_Roughness.jpg")]
    if os.path.exists(out):
        return out
    ch = []
    for d, f in src:
        im = bpy.data.images.load(os.path.join(ASSET, d, f)); im.colorspace_settings.name = "Non-Color"
        im.scale(1024, 1024)
        a = np.empty(1024 * 1024 * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(1024, 1024, 4)[..., 0]
        lo, hi = np.percentile(a, (2, 98)); ch.append(np.clip((a - lo) / (hi - lo), 0, 1)); bpy.data.images.remove(im)
    o = np.ones((1024, 1024, 4), np.float32); o[..., :3] = np.stack(ch, -1)
    im = bpy.data.images.new("grunge", 1024, 1024, alpha=False); im.colorspace_settings.name = "Non-Color"
    im.pixels.foreach_set(o.ravel()); im.filepath_raw = out; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)
    return out


def _img(path, data=True, name=None, px=None):
    im = bpy.data.images.load(path, check_existing=True)
    im.colorspace_settings.name = "Non-Color" if data else "sRGB"
    im.name = name or "Set." + os.path.basename(path)
    return im


class Nodes:
    def __init__(self, mat):
        mat.use_nodes = True; self.t = mat.node_tree; self.t.nodes.clear()
        self.out = self.t.nodes.new("ShaderNodeOutputMaterial")

    def n(self, kind, **inp):
        nd = self.t.nodes.new(kind)
        for k, v in inp.items():
            if hasattr(nd, k):
                setattr(nd, k, v)
        return nd

    def link(self, a, b):
        self.t.links.new(a, b)

    def val(self, v, s):
        """Set or link v onto socket s."""
        if hasattr(v, "is_output"):
            self.link(v, s)
        else:
            s.default_value = v

    def math(self, op, a, b=0.0, c=0.0, clamp=False):
        nd = self.n("ShaderNodeMath"); nd.operation = op; nd.use_clamp = clamp
        for v, s in zip((a, b, c), nd.inputs):
            self.val(v, s)
        return nd.outputs[0]

    def ramp(self, x, a, b, c=0.0, d=1.0):
        nd = self.n("ShaderNodeMapRange"); nd.clamp = True; nd.interpolation_type = "SMOOTHSTEP"
        for v, s in zip((x, a, b, c, d), nd.inputs):
            self.val(v, s)
        return nd.outputs[0]

    def mix(self, f, a, b, mode="MIX"):
        nd = self.n("ShaderNodeMix"); nd.data_type = "RGBA"; nd.blend_type = mode
        self.val(f, nd.inputs[0])
        self.val((*a, 1) if isinstance(a, tuple) and len(a) == 3 else a, nd.inputs[6])
        self.val((*b, 1) if isinstance(b, tuple) and len(b) == 3 else b, nd.inputs[7])
        return nd.outputs[2]

    def tex(self, im, scale=1.0, rot=0.0, off=(0, 0), box=False):
        uv = self.n("ShaderNodeUVMap"); uv.uv_map = "UVMap"
        mp = self.n("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (scale,) * 3
        mp.inputs["Rotation"].default_value = (0, 0, rot); mp.inputs["Location"].default_value = (*off, 0)
        self.link(uv.outputs[0], mp.inputs[0])
        nd = self.n("ShaderNodeTexImage"); nd.image = im; self.link(mp.outputs[0], nd.inputs[0])
        return nd


def paint_material(name):
    base = name.replace(".edge", ""); edge = name.endswith(".edge")
    col, rough, metal, grime, wear, tile = PAINT[base]
    m = bpy.data.materials.new("Set." + name); N = Nodes(m)
    g = _img(make_textures(), name="Set.grunge")
    a, b = N.tex(g, 1.0), N.tex(g, 2.7, rot=.6, off=(.31, .77))
    A = N.n("ShaderNodeSeparateColor"); N.link(a.outputs[0], A.inputs[0])
    B = N.n("ShaderNodeSeparateColor"); N.link(b.outputs[0], B.inputs[0])
    blot = N.math("MULTIPLY_ADD", A.outputs[0], .6, N.math("MULTIPLY", B.outputs[1], .4))
    dark = tuple(c * (1 - .72 * grime) for c in col); light = tuple(min(1, c * (1 + .45 * grime)) for c in col)
    c = N.mix(N.ramp(blot, .22, .78), dark, light)
    dust = N.ramp(A.outputs[2], .45, .95, 0, .35 * grime)                     # drips and dust, greyish brown
    c = N.mix(dust, c, tuple(.5 * x + .5 * y for x, y in zip(light, (.13, .115, .095))))
    chip = N.ramp(B.outputs[1], .80 - .25 * wear, .97 - .2 * wear, 0, 1) if wear else 0.0
    steel = (.24, .24, .245)
    if edge:
        chip = N.ramp(N.math("ADD", N.math("MULTIPLY", B.outputs[1], .6), N.math("MULTIPLY", A.outputs[0], .4)), .62 - .4 * wear, .85 - .3 * wear, .1, .95)
    elif wear:
        chip = N.math("MULTIPLY", chip, .35 * wear)
    c = N.mix(chip, c, steel)
    p = N.n("ShaderNodeBsdfPrincipled")
    N.val(c, p.inputs["Base Color"])
    r = N.math("ADD", rough - .16, N.math("MULTIPLY", N.math("ADD", B.outputs[0], A.outputs[1]), .17))
    N.val(r, p.inputs["Roughness"])
    N.val(N.math("MAXIMUM", metal, N.math("MULTIPLY", chip, .75)) if wear else metal, p.inputs["Metallic"])
    N.link(p.outputs[0], N.out.inputs[0])
    m["tile"] = tile
    return m


def lamp_material(name):
    col, s = LAMP[name]
    m = bpy.data.materials.new("Set." + name); N = Nodes(m)
    e = N.n("ShaderNodeEmission"); e.inputs[0].default_value = (*col, 1); e.inputs[1].default_value = s
    N.link(e.outputs[0], N.out.inputs[0]); m["tile"] = 1.0
    m.diffuse_color = (*col, 1)
    return m


def glass_material(name, col=(.012, .016, .020), rough=.12):
    m = bpy.data.materials.new("Set." + name); N = Nodes(m)
    p = N.n("ShaderNodeBsdfPrincipled"); p.inputs["Base Color"].default_value = (*col, 1); p.inputs["Roughness"].default_value = rough
    p.inputs["Coat Weight"].default_value = .5; N.link(p.outputs[0], N.out.inputs[0]); m["tile"] = 1.0
    return m


def label_material():
    """White stickers and stencils from one small atlas (textures.py draws it)."""
    m = bpy.data.materials.new("Set.label"); N = Nodes(m)
    t = N.tex(_img(os.path.join(TEX, "labels.png"), data=False, name="Set.labels")); t.extension = "CLIP"
    p = N.n("ShaderNodeBsdfPrincipled"); N.link(t.outputs[0], p.inputs["Base Color"]); N.link(t.outputs[1], p.inputs["Alpha"])
    p.inputs["Roughness"].default_value = .6; N.link(p.outputs[0], N.out.inputs[0]); m["tile"] = 1.0
    return m


def floor_material():
    """Sealed concrete: fine scratched grain (2.4 m tile), mottling (5.3 m), damp and polish (11 m); darker where damp."""
    m = bpy.data.materials.new("Set.floor"); N = Nodes(m)
    w = os.path.join(ASSET, "concrete_floor_worn_001"); q = os.path.join(ASSET, "cgbookcase_PolishedConcrete01")
    d = N.tex(_img(os.path.join(w, "concrete_floor_worn_001_diff_2k.jpg"), False), 1 / 2.4)
    r = N.tex(_img(os.path.join(w, "concrete_floor_worn_001_rough_2k.jpg")), 1 / 2.4)
    nm = N.tex(_img(os.path.join(w, "concrete_floor_worn_001_nor_gl_2k.jpg")), 1 / 2.4)
    mo = N.tex(_img(os.path.join(q, "PolishedConcrete01_2K_BaseColor.png")), 1 / 5.3, rot=.5)
    g = N.tex(_img(make_textures(), name="Set.grunge"), 1 / 11.0, rot=.3, off=(.2, .6)); g2 = N.tex(_img(make_textures(), name="Set.grunge"), 1 / 3.1, rot=1.1)
    G = N.n("ShaderNodeSeparateColor"); N.link(g.outputs[0], G.inputs[0]); H = N.n("ShaderNodeSeparateColor"); N.link(g2.outputs[0], H.inputs[0])
    bw = N.n("ShaderNodeRGBToBW"); N.link(mo.outputs[0], bw.inputs[0])
    c = N.mix(1.0, d.outputs[0], (.80, .84, .90), "MULTIPLY")
    k = N.ramp(bw.outputs[0], .25, .62, .50, 1.35)
    comb = N.n("ShaderNodeCombineColor")
    for i in range(3):
        N.link(k, comb.inputs[i])
    c = N.mix(1.0, c, comb.outputs[0], "MULTIPLY")
    damp = N.ramp(N.math("ADD", N.math("MULTIPLY", G.outputs[0], .7), N.math("MULTIPLY", H.outputs[1], .3)), .50, 1.0)
    m["damp"] = 1
    c = N.mix(N.math("MULTIPLY", damp, .45), c, (.010, .011, .012))
    p = N.n("ShaderNodeBsdfPrincipled"); N.val(c, p.inputs["Base Color"])
    rr = N.math("ADD", N.math("MULTIPLY", r.outputs[0], .26), N.math("MULTIPLY", N.math("ADD", H.outputs[1], bw.outputs[0]), .22))
    sw = N.tex(_img(make_textures(), name="Set.grunge"), 1.0, off=(.1, .3)); sw.inputs[0].links[0].from_node.inputs["Scale"].default_value = (1 / 7.0, 1 / 1.6, 1)
    SW = N.n("ShaderNodeSeparateColor"); N.link(sw.outputs[0], SW.inputs[0])                      # sweeping and traffic along the bay: long bands of more and less polish
    rr = N.math("ADD", rr, N.math("MULTIPLY", N.math("ADD", SW.outputs[0], -.5), .17)); c = N.mix(N.ramp(SW.outputs[0], .35, .75, 0, .35), c, (.016, .017, .019))
    N.val(c, p.inputs["Base Color"])
    rr = N.math("ADD", rr, -.085)
    rr = N.math("SUBTRACT", rr, N.math("MULTIPLY", damp, .10), clamp=True)
    N.val(rr, p.inputs["Roughness"]); p.inputs["IOR"].default_value = 1.5
    b = N.n("ShaderNodeNormalMap"); b.inputs[0].default_value = .32; N.link(nm.outputs[0], b.inputs[1]); wv = N.n("ShaderNodeBump"); wv.inputs["Strength"].default_value = .07; wv.inputs["Distance"].default_value = .02
    N.link(N.math("ADD", H.outputs[0], bw.outputs[0]), wv.inputs["Height"]); N.link(b.outputs[0], wv.inputs["Normal"]); N.link(wv.outputs[0], p.inputs["Normal"])   # slight waviness: it breaks the lamps' streaks
    N.link(p.outputs[0], N.out.inputs[0]); m["tile"] = 1.0
    return m


_mats = {}


def mat(name):
    m = _mats.get(name)
    if m is not None:
        return m
    if name in LAMP:
        m = lamp_material(name)
    elif name == "glass":
        m = glass_material(name)
    elif name == "visor":
        m = glass_material(name, (.010, .018, .026), .07)
    elif name == "label":
        m = label_material()
    elif name == "floor":
        m = floor_material()
    else:
        m = paint_material(name)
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
            t = t / np.linalg.norm(t); u = np.cross(t, ref); u /= np.linalg.norm(u); v = np.cross(t, u); ref = np.cross(u, t) if len(P) > 2 else ref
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

    def mesh(self, name, smooth=False):
        me = bpy.data.meshes.new("Set." + name)
        V = np.concatenate(self.V); me.from_pydata(V.tolist(), [], self.F)
        for n in self.names:
            me.materials.append(mat(n))
        me.polygons.foreach_set("material_index", np.array(self.M, np.int32))
        tile = np.array([me.materials[i].get("tile", 1.0) for i in range(len(self.names))])
        jit = self.rng.uniform(0, 1, 2)
        uv = me.uv_layers.new(name="UVMap"); buf = np.zeros((len(me.loops), 2), np.float32); L = 0
        for f, mi, u in zip(self.F, self.M, self.UV):
            k = len(f)
            if u is not None:
                buf[L:L + k] = u
            else:
                p = V[f]; nr = np.cross(p[1] - p[0], p[2] - p[1]); a = int(np.argmax(np.abs(nr)))
                i, j = {0: (1, 2), 1: (0, 2), 2: (0, 1)}[a]
                buf[L:L + k] = p[:, (i, j)] / tile[mi] + (jit if tile[mi] != 1.0 else 0) + .37 * a
            L += k
        uv.data.foreach_set("uv", buf.ravel())
        me.update()
        if smooth:
            me.shade_smooth()
            me.set_sharp_from_angle(angle=math.radians(32))
        return me


# ------------------------------------------------------------------ props. Origin: middle of the footprint on the floor; front faces local -Y
def case_a(w=.60, d=.50, h=.68, col="caseblue", seed=1):
    """Moulded transport case (the big dark one under the bench): corner castings, lid line, latches, handle recess, lower panel."""
    b = MB(seed)
    b.box((0, 0, h / 2 + .01), (w - .035, d - .035, h - .03), col, .010)
    cw = .085
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box((sx * (w / 2 - cw / 2), sy * (d / 2 - cw / 2), h * .40), (cw, cw, h * .78), col, .012)
            b.box((sx * (w / 2 - cw / 2), sy * (d / 2 - cw / 2), h - .075), (cw + .012, cw + .012, .15), col, .016)
            b.box((sx * (w / 2 - cw / 2), sy * (d / 2 - cw / 2), .05), (cw + .012, cw + .012, .10), col, .014)
    for s, L, R in ((-1, w, None), (1, w, rotz(math.pi)), (0, d, rotz(-math.pi / 2)), (2, d, rotz(math.pi / 2))):
        R = np.eye(3) if R is None else R
        dep = (d if s in (-1, 1) else w) / 2
        f = lambda c, sz, m, bev=.006: b.box(R @ np.array([c[0], -dep + c[1], c[2]]), sz, m, bev, R)
        f((0, .008, h - .17), (L - .15, .03, .022), col)                                   # lid rim
        f((0, .006, h * .50), (L - .16, .024, .018), col)                                  # mid rib
        f((0, .004, h * .30), (L * .46, .03, h * .26), col, .01)                           # raised lower panel
        f((0, .010, .085), (L - .16, .026, .05), col)
        for k in (-1, 1):
            f((k * L * .30, .014, h * .62), (.085, .024, h * .42), "hullblack")            # the strap channels
            f((k * L * .30, .000, h * .60), (.036, .034, h * .30), "casedark"); f((k * L * .30, .012, h * .13), (.10, .028, h * .17), "hullblack")
            f((k * L * .30, -.010, h - .165), (.055, .03, .085), "steel")                   # latch
            f((k * L * .30, -.004, .14), (.045, .03, .10), "steel")
        f((0, .012, h * .64), (.20, .02, .10), "hullblack"); f((0, -.006, h * .675), (.21, .022, .022), col)
        f((0, .003, h * .30), (.07, .034, .035), "hullblack")
    b.label((-w / 2 + .043, -d / 2 - .002, h * .62), .05, .10, (2, 0)); b.label((-w / 2 + .043, -d / 2 - .009, h - .09), .055, .04, (0, 1))
    b.label((w / 2 - .043, -d / 2 - .009, h - .09), .055, .04, (0, 1)); b.label((-w / 2 + .043, -d / 2 - .002, h * .28), .05, .09, (2, 0))
    return b.mesh("case.a." + str(seed))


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
    return b.mesh("case.b")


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
    return b.mesh("case.c")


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
    return b.mesh(f"crate.{seed}")


def cabinet(w=.75, d=.6, h=1.45, col="hulldark", seed=5):
    b = MB(seed)
    b.box((0, 0, h / 2), (w, d, h), col, .015)
    for k in range(4):
        b.box((0, -d / 2 - .004, h * (.14 + .235 * k)), (w - .10, .03, h * .20), col, .008)
        b.box((0, -d / 2 - .024, h * (.19 + .235 * k)), (.22, .02, .025), "steel")
    b.box((0, 0, h + .02), (w + .03, d + .03, .05), "steel", .01)
    return b.mesh(f"cabinet.{seed}")


def helmet(shell="helm", mask=True, seed=6):
    """Closed helmet: a high round dome, a brow over a wide visor, cheek plates, a jaw guard with filters. About 0.25 x 0.29 x 0.31 m, face along local -Y."""
    b = MB(seed)

    def sh(p):
        x, y, z = p; w = 1.0 - .16 * max(0, -z) ** 1.5; f = 1.0 - (.10 * max(0, -z) if y > 0 else 0)
        return np.array([x * w, y * f, z])
    b.ellipsoid((0, .01, .165), (.125, .145, .145), shell, 32, 20, -.92, 1.0, sh)
    a = np.linspace(math.pi * 1.20, math.pi * 1.80, 17)                              # the visor: a curved band set proud of the shell
    for z0, z1, k0, k1, m, o in ((.135, .188, 1.06, 1.03, "visor", 0), (.184, .212, 1.10, 1.00, shell, 0), (.120, .137, 1.04, 1.09, shell, 0)):
        V = [(.125 * k * math.cos(t) * (1 if abs(math.cos(t)) < .9 else .99), .01 + .145 * k * math.sin(t), z) for z, k in ((z0, k0), (z1, k1)) for t in a]; n = len(a)
        b.add(V, [[i, i + 1, n + i + 1, n + i] for i in range(n - 1)], m)
    for s in (-1, 1):
        b.cyl((s * .108, .025, .135), (s * .140, .025, .135), .046, "gunmetal", 16); b.cyl((s * .138, .025, .135), (s * .150, .025, .135), .028, shell, 12)
        b.box((s * .122, -.055, .160), (.014, .05, .085), shell, .005, rotz(-s * .3))
        if mask:
            b.box((s * .072, -.100, .070), (.085, .055, .080), shell, .016, rotz(s * .62)); b.cyl((s * .052, -.130, .060), (s * .066, -.158, .048), .021, "gunmetal", 14); b.cyl((s * .064, -.154, .050), (s * .068, -.163, .046), .014, "steel", 12)
    if mask:
        b.box((0, -.128, .072), (.075, .050, .088), "gunmetal", .016); b.box((0, -.156, .075), (.036, .012, .040), "steel", .006)
    b.box((0, -.118, .262), (.036, .022, .030), "gunmetal", .006, frame((1, 0, 0), (0, -.7, .7)))
    b.tube([(.128 * math.cos(t), .015 + .148 * math.sin(t), .055) for t in np.linspace(.0, math.pi, 13)], .010, "gunmetal", 8)
    return b.mesh("helmet." + shell + str(seed), smooth=True)


def vest(col="cloth", seed=7):
    """A plate carrier on a hanger; hangs from the local origin (the hook) down."""
    b = MB(seed)
    b.tube([(0, 0, 0), (0, 0, -.05), (-.02, 0, -.08), (-.17, 0, -.15)], .005, "steel", 6); b.tube([(0, 0, -.08), (.17, 0, -.15)], .005, "steel", 6)
    for sy in (-1, 1):
        y = sy * .07
        P = [(-.17, -.62), (.17, -.62), (.19, -.36), (.15, -.26), (.14, -.13), (.075, -.12), (.06, -.22), (-.06, -.22), (-.075, -.12), (-.14, -.13), (-.15, -.26), (-.19, -.36)]
        b.prism(P, .045, col, o=(0, y - .022, 0))
        for i in range(3):
            b.box((-.105 + .105 * i, y + sy * .045, -.52), (.085, .05, .17), col, .014)
        b.box((0, y + sy * .03, -.33), (.22, .02, .10), col, .008)
        for z in (-.40, -.36, -.29):
            b.box((0, y + sy * .034, z), (.26, .008, .022), "rubber", .002)
    for sx in (-1, 1):
        b.box((sx * .108, 0, -.115), (.065, .15, .022), col, .008); b.box((sx * .175, 0, -.52), (.02, .16, .15), col, .008)
    return b.mesh("vest." + col, smooth=True)


def coat(col="clothgrey", seed=8):
    """A long padded garment or rifle bag hanging from a rail."""
    b = MB(seed)
    b.tube([(0, 0, 0), (0, 0, -.07)], .006, "steel", 6)
    P = []
    for z, w, d in ((-.07, .03, .03), (-.10, .10, .06), (-.15, .15, .08), (-.45, .16, .085), (-.80, .165, .09), (-1.0, .15, .08), (-1.03, .10, .05)):
        P.append((z, w, d))
    n, V, F = 16, [], []
    for i, (z, w, d) in enumerate(P):
        for k in range(n):
            a = 2 * math.pi * k / n; r = 1 + .08 * math.sin(4 * a + i) ; V.append((w * math.cos(a) * r, d * math.sin(a) * r, z))
    F = [[i * n + k, (i + 1) * n + k, (i + 1) * n + (k + 1) % n, i * n + (k + 1) % n] for i in range(len(P) - 1) for k in range(n)]
    F.append([(len(P) - 1) * n + k for k in range(n)][::-1]); F.append(list(range(n)))
    b.add(V, F, col)
    for z in (-.30, -.72):
        b.box((0, 0, z), (.345, .20, .035), "rubber", .004)
    b.box((0, -.09, -.50), (.18, .05, .26), col, .015)
    return b.mesh("coat." + col, smooth=True)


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
    return b.mesh("chest")


def strip_light(L=1.2, w=.16, lamp="L.warmw", seed=13):
    """A batten fitting: housing with a glowing tube panel facing local -Z and -Y."""
    b = MB(seed)
    b.box((0, 0, .05), (L + .08, w + .05, .07), "steeldark", .01)
    b.box((0, 0, 0), (L, w, .05), lamp, .012, e=lamp)
    for s in (-1, 1):
        b.box((s * (L / 2 + .02), 0, .02), (.03, w + .04, .09), "steel", .006)
    return b.mesh(f"strip.{lamp}.{L:.2f}")
