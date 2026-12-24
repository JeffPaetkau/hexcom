"""Builds the hangar around Sgt. Morgan as real meshes and lights: cache/scene/hangar.blend, collection `Set` with `Set.*` children.

  "$SGT_BLENDER" -b --python scripts/scene/build_hangar.py

Positions come from the picture: every mass is placed by casting the reference's pixels through the matched hero camera
(scripts/eval/camproj.py) onto a chosen plane, so the layout is stated below in reference pixels plus a depth. World metres,
+Y away from the camera, +X = viewer's right (his left). See scripts/scene/scene.md.
"""
import math, os, subprocess, sys, time
import bpy
import numpy as np
from mathutils import Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE); PROJECT = os.path.dirname(SCR)
for p in (HERE, SCR):
    sys.path.insert(0, p)
from eval import camproj
import kit, layout as LY
from layout import fl
from kit import MB, mat, rotz, frame
CAM = camproj.HERO; EYE = np.array(camproj.HERO_LOC)
OUT = os.path.join(PROJECT, "cache", "scene", "hangar.blend")
root = None


# ------------------------------------------------------------------ pixels to metres
def on_y(x, y, Y, k=0.0, X0=0.0):
    """The ray of pixel (x, y) meets the vertical plane Y + k (X - X0)."""
    o, d = CAM.ray([(x, y)]); o, d = o[0], d[0]
    return o + d * ((Y + k * (o[0] - X0) - o[1]) / (d[1] - k * d[0]))


def on_plane(x, y, p, n):
    o, d = CAM.ray([(x, y)]); o, d = o[0], d[0]
    return o + d * (np.dot(np.asarray(p) - o, n) / np.dot(d, n))


# ------------------------------------------------------------------ scene plumbing
def coll(name):
    c = bpy.data.collections.get("Set." + name)
    if c is None:
        c = bpy.data.collections.new("Set." + name); root.children.link(c)
    return c


def put(me, group, loc=(0, 0, 0), yaw=0.0, name=None, scale=None, R=None):
    ob = bpy.data.objects.new(name or me.name, me)
    M = Matrix.LocRotScale(tuple(loc), Matrix((rotz(yaw) if R is None else R).tolist()).to_quaternion(), scale or (1, 1, 1))
    ob.matrix_world = M; coll(group).objects.link(ob)
    return ob


def area(name, loc, target, size, energy, color, group="Light", shape="RECTANGLE", spread=180, cam=False, only_set=False):
    """only_set: light linked to the set (or to one group of it, by name), so his exposure cannot move (he still casts its shadow)."""
    L = bpy.data.lights.new("Set." + name, "AREA"); L.shape = shape; L.size = size[0]; L.size_y = size[1]; L.energy = energy / SPREAD_GAIN(spread); L.color = color; L.spread = math.radians(spread)
    ob = bpy.data.objects.new("Set." + name, L); d = np.asarray(target, float) - np.asarray(loc, float)
    ob.matrix_world = Matrix.LocRotScale(tuple(loc), Matrix(np.stack(aim(d), 1).tolist()).to_quaternion(), (1, 1, 1))
    ob.visible_camera = cam; coll(group).objects.link(ob)
    if only_set == "him":                                                          # everything but the set
        c = bpy.data.collections.get("Set.NotSet") or bpy.data.collections.new("Set.NotSet")
        if root.name not in c.children: c.children.link(root); c.collection_children[0].light_linking.link_state = "EXCLUDE"
        ob.light_linking.receiver_collection = c
    elif only_set: ob.light_linking.receiver_collection = root if only_set is True else coll(only_set)
    return ob


def SPREAD_GAIN(deg):
    """Cycles keeps an area light's power when its spread narrows, so the beam brightens; energies here are stated as if at 180."""
    h = math.radians(deg) / 2; return 1.0 if deg >= 179 else math.tan(h) / (math.tan(h) - h)


def aim(d):
    z = -d / np.linalg.norm(d); x = np.cross((0, 0, 1.0), z); x = x / np.linalg.norm(x) if np.linalg.norm(x) > 1e-4 else np.array([1.0, 0, 0])
    return x, np.cross(z, x), z


WARM, COOL, NEUT = (1.0, .74, .48), (.58, .78, 1.0), (1.0, .95, .88)


# ------------------------------------------------------------------ floor
def floor():
    """Two unique sheets where the camera looks (layout.NEAR inside layout.FAR), a tiling one outside, steel lips along the joints."""
    b = MB(20); (nx, ny, nS, _), (fx, fy, fS, _) = LY.NEAR, LY.FAR
    def q(x0, y0, x1, y1, m, uv): P = [(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)]; b.quad(P, m, [uv(a[0], a[1]) for a in P])
    un, uf, uo = (lambda x, y: ((x - nx) / nS, (y - ny) / nS)), (lambda x, y: ((x - fx) / fS, (y - fy) / fS)), (lambda x, y: (x / 6, y / 6))
    ring = lambda X0, Y0, X1, Y1, x0, y0, x1, y1: ((X0, Y0, X1, y0), (X0, y1, X1, Y1), (X0, y0, x0, y1), (x1, y0, X1, y1))
    q(nx, ny, nx + nS, ny + nS, "floor.near", un)
    for c in ring(fx, fy, fx + fS, fy + fS, nx, ny, nx + nS, ny + nS): q(*c, "floor.far", uf)
    for c in ring(-16, -12, 24, 27, fx, fy, fx + fS, fy + fS): q(*c, "floor.out", uo)
    put(b.mesh("floor", jitter=False), "Floor")
    s = MB(21); R = s.rng
    for pts, kind in LY.seams_world():
        if kind == "hair": continue
        pts = np.c_[pts, np.zeros(len(pts))]
        for a, c in zip(pts[:-1], pts[1:]):
            L = np.linalg.norm(c - a); d = (c - a) / L; n = np.array([-d[1], d[0], 0]); far = pts[:, 1].min() > 3.2; w = {"edge": .050 if far else .024, "joint": .024 if far else .013, "grate": .080}[kind]
            s.quad([a - n * w + (0, 0, .0008), c - n * w + (0, 0, .0008), c + n * w + (0, 0, .0008), a + n * w + (0, 0, .0008)], "rubber")
            for q_ in (-1, 1):                                                      # angle iron set in the concrete: bent, bruised, gone in places
                x = 0.0
                while x < L:
                    l = min(L - x, R.uniform(.03, .20) if not far else R.uniform(.05, .55)); miss = R.random() < (.12 if kind != "joint" else .72)
                    if not miss:
                        wd, ht = (R.uniform(.014, .030) * (1.7 if far else 1), R.uniform(.005, .012) * (1.6 if far else 1)) if kind != "joint" else (R.uniform(.006, .012), R.uniform(.002, .005)); o0, o1 = R.normal(0, .0022, 2)
                        p0, p1 = a + d * x + n * q_ * (w + wd / 2 + o0) + (0, 0, R.uniform(0, .002)), a + d * (x + l - .004) + n * q_ * (w + wd / 2 + o1) + (0, 0, R.uniform(0, .002)); tl = R.normal(.10, .16) if far else R.normal(.02, .07)
                        s.beam(p0, p1, wd, ht, ("yellow" if far and R.random() < .45 else "bare", "steel", "steeldark")[int(np.searchsorted((.40, .68) if far else ((.20, .45) if l < .11 else (0, .25)), R.random()))], up=np.array([0, 0, 1.0]) + n * q_ * tl, bev=.003)
                        if R.random() < .30 and kind == "edge": s.box((p0 + p1) / 2 + n * q_ * .004 + (0, 0, ht * .5), (.014, .014, .003), "bare", .001)
                    x += l + (R.uniform(.02, .10) if R.random() < .25 else 0)
            for _ in range(int(L * (5 if kind == "edge" else 2.5))):                       # crumbs and swarf in the gap
                g = a + d * R.uniform(0, L) + n * R.normal(0, w * .8); z = R.uniform(.003, .010); s.box(g + (0, 0, z * .4), (z * 1.6, z, z * .8), ("bare", "hullblack", "steel")[R.integers(3)], .001, rotz(R.uniform(0, 3)))
            if kind == "grate":
                for x in np.arange(.02, L - .02, .034):
                    g = a + d * x; s.beam(g - n * w + (0, 0, .001), g + n * w + (0, 0, .001), .012, .006, "steel" if R.random() < .8 else "bare", bev=.002)
    put(s.mesh("floor.seams"), "Floor")


# ------------------------------------------------------------------ the viewer's left: bench, cases, rails
def left():
    A = kit.case_a(); A2 = kit.case_a(.62, .5, .5, "casedark", 31); B = kit.case_b(); Cc = kit.case_c(); S = kit.case_a(.42, .42, .38, "caseblue", 32)
    H1, H2, H3, HL = kit.helmet("helm"), kit.helmet("gold", True, 61), kit.helmet("helm", False, 62), kit.helmet("helm", True, 63, lit=True)
    bench, V1, V2, coat, radio = kit.bench(), kit.vest("cloth"), kit.vest("clothgrey", 71), kit.coat(), kit.radio()
    G1, G2, G3, G4 = kit.garment("cloth", .80, True, 81), kit.garment("clothgrey", .74, True, 82), kit.garment("clothdark", .95, True, 83, belt=True), kit.garment("cloth", .70, False, 84)
    C1, C2, J, A1, A3 = kit.coil(), kit.coil(.13, .009, 8, 141, "gunmetal"), kit.jerrycan(), kit.ammo_can(), kit.ammo_can("casedark", 17)

    def front(me, xl, yl, w, d, yaw, dz=0, **k):
        """Place a prop by the reference pixel of its front corner on the viewer's right, on the floor."""
        p = fl(xl, yl); R = rotz(yaw); c = p + R @ np.array([-w / 2, d / 2, 0]); c[2] = dz
        return put(me, "Left", c, yaw, **k)
    th = math.radians(47)
    front(A, 648, 769, .60, .50, th)                                    # the big dark case
    front(B, 483, 785, .30, .36, math.radians(38))                      # the tall one with white labels
    front(S, 449, 794, .42, .42, math.radians(30))                      # the small corner case in front of it
    front(kit.case_a(.78, .5, .44, "caseblue", 33), 404, 797, .78, .50, math.radians(12))
    front(Cc, 96, 797, 1.05, .60, math.radians(18))                     # the olive vented one at the frame's edge
    front(kit.case_c(.9, .5, .30, "casedark", 34), 90, 797, .9, .5, math.radians(18), dz=.62)
    # yellow frame against the labelled case
    y = MB(40)
    a, t = fl(495, 784), fl(470, 790)
    y.tube([t, t + (0, 0, .02), a + (0, 0, .02)], .010, "yellow", 8); y.tube([a, a + (0, 0, .30), a + (0, 0, .70), a + (-.02, .02, .76), a + (-.12, .06, .79), a + (-.30, .02, .79)], .009, "yellow", 8)
    p = fl(655, 733); y.beam(p, p + (0, 0, .10), .05, .05, "yellow"); y.beam(on_y(681, 545, 5.2), on_y(681, 480, 5.2), .05, .03, "yellow")
    put(y.mesh("yellow.frame"), "Left")
    # bench 1: its front top edge runs from px (440, 493) to (658, 513)
    h = 1.02
    def bench_at(pl, pr, tag, me=bench):
        l, r = fl(*pl, h), fl(*pr, h); L = np.linalg.norm(r - l); d = (r - l) / L; yaw = math.atan2(d[1], d[0]); n = np.array([-d[1], d[0], 0])
        c = (l + r) / 2 + n * .31; c[2] = 0
        put(me, "Left", c, yaw, "Set.bench." + tag, (L / 1.55, 1, 1)); return l, d, n, yaw, L
    # fl() needs rays going down; the bench top is above the eye, so solve on the plane z = h by hand
    l, d, n, yaw, L = bench_at((440, 498), (658, 516), "1", kit.bench(shelf=False, seed=91))
    def on_bench(x, back, me, turn, s=1.0, z=h):
        o, r = CAM.ray([(x, 500)]); o, r = o[0], r[0]; q = l + n * back                                      # where the pixel column meets the bench line
        k = np.cross(d[:2], (q - o)[:2]) / np.cross(d[:2], r[:2]); p = o + r * k; p[2] = z
        put(me, "Left", p, turn, None, (s, s, s))
    face = math.radians(66)                                                                                   # they look toward the viewer's right
    on_bench(447, .16, H1, face - .1, 0.81); on_bench(489, .20, HL, face - .25, 0.79); on_bench(514, .32, H3, face + .1, 0.76)
    on_bench(556, .16, H2, face, 1.03); on_bench(598, .36, H2, face - .2, 0.88); on_bench(420, .34, H2, face - .2, 0.85); on_bench(515, .46, radio, yaw - .3, 1.1, h + .13); on_bench(512, .46, kit.crate(.46, .3, .13, "casedark", 97, 2), yaw - .3)
    on_bench(622, .20, kit.case_a(.24, .16, .06, "casedark", 35), yaw)
    for i, (x, bk) in enumerate(((590, .50), (628, .5))):                                          # on the low shelf
        on_bench(x, bk, kit.crate(.34, .3, .26, "casedark" if i % 2 else "caseolive", 41 + i), yaw, 1, .02)
    on_bench(628, .16, A3, yaw + .1, .9); on_bench(604, .12, kit.coil(.07, .006, 5, 143), 0.4, 1, h + .09); on_bench(470, .50, A1, yaw)
    for x, bk, me, tn, z in ((575, .42, A1, .2, .02), (610, .38, A3, -.1, .02), (600, .40, A1, .15, .23), (640, .45, J, .1, .02), (520, .50, J, .2, .02), (545, .52, C1, .3, .50), (505, .46, C2, .2, .62)):
        on_bench(x, bk, me, yaw + tn, 1, z + (.30 if me in (C1, C2) else 0))
    # bench 2 and what stands behind the menu
    l, d, n, yaw, L = bench_at((-40, 483), (205, 502), "2")
    for i, x in enumerate((10, 62, 112, 170)):
        on_bench(x, .22 + .12 * (i % 2), (H1, H3, H2, H1)[i], face + .1 * i, .95)
    for i, x in enumerate((20, 90, 150)):
        on_bench(x, .3, kit.crate(.4, .34, .3, ("caseolive", "casedark", "casegrey")[i], 45 + i), yaw, 1, .43)
    front(kit.case_a(.60, .50, .60, "casedark", 36), 205, 790, .6, .5, math.radians(25))
    put(A2, "Left", fl(300, 770) + (0, .3, 0), .4); put(A2, "Left", fl(300, 770) + (0, .3, .5), .45)
    rack(front)
    up = MB(58)                                                                   # pipes, conduits, hoses and hooks between the bench and the portal
    for y, Yd, rr, m in ((244, 8.4, .055, "steel"), (258, 8.4, .035, "steeldark"), (268, 8.5, .022, "bare"), (30, 7.2, .07, "steeldark"), (58, 7.3, .035, "steel"), (118, 9.2, .05, "steeldark")):
        up.tube([on_y(250, y - 10, Yd - .8), on_y(548, y, Yd)], rr, m, 10)
        for x in range(290, 548, 58): q = on_y(x, y - 10 + 10 * (x - 250) / 298, Yd - .8 + .8 * (x - 250) / 298); up.box(q, (.05, rr * 2.6, rr * 2.6), "steel", .006)
    for (x0, y0, Y0_), (x1, y1, Y1_), sag, rr in (((430, -20, 7.0), (505, -30, 7.4), .9, .016), ((436, -20, 7.1), (512, 40, 7.4), .7, .012), ((300, 60, 6.6), (462, 20, 7.6), 1.0, .020), ((455, 214, 7.6), (500, 216, 7.6), .38, .016), ((462, 214, 7.6), (496, 216, 7.6), .55, .012), ((509, 120, 8.0), (530, 262, 7.3), .30, .014), ((515, 40, 8.0), (533, 330, 7.3), .5, .018), ((330, 170, 6.8), (452, 212, 7.6), .55, .014), ((590, -30, 9.2), (640, 60, 8.5), .8, .016), ((602, -30, 9.3), (655, 150, 8.9), .9, .012)):
        p, q = on_y(x0, y0, Y0_), on_y(x1, y1, Y1_); up.tube([p + (q - p) * t - np.array([0, 0, sag * 4 * t * (1 - t)]) for t in np.linspace(0, 1, 15)], rr, "rubber", 7)
    for x, y0, y1, Yd, rr, m in ((444, -80, 214, 7.9, .030, "steel"), (451, -80, 330, 8.0, .018, "bare"), (512, -80, 420, 7.95, .030, "steel"), (524, -80, 470, 8.3, .022, "steeldark"), (583, -80, 700, 10.3, .035, "steel"), (606, 60, 700, 8.9, .028, "bare"), (616, -80, 640, 9.2, .04, "steeldark"), (633, -80, 760, 8.52, .018, "bare"), (662, 190, 760, 9.4, .05, "steel"), (672, 190, 760, 9.4, .025, "steeldark")):
        up.tube([on_y(x, y0, Yd), on_y(x, y1, Yd)], rr, m, 9)
    for x, y, w_, h_, Yd, m in ((444, 120, .16, .26, 7.8, "casedark"), (512, 62, .14, .22, 7.85, "casegrey"), (516, 150, .10, .30, 7.85, "casedark"), (535, 96, .10, .14, 7.25, "yellow"), (606, 118, .18, .24, 8.8, "casedark"), (632, 236, .15, .22, 8.45, "casegrey"), (610, 300, .14, .20, 8.8, "caseblue"), (662, 260, .22, .32, 9.3, "casedark"), (634, 330, .10, .16, 8.45, "red"), (560, 268, .22, .16, 9.1, "casedark"), (538, 420, .12, .18, 7.25, "casegrey")):
        q = on_y(x, y, Yd); up.box(q, (w_, .12, h_), m, .010); up.box(q - (0, .065, -h_ * .2), (w_ * .5, .012, h_ * .16), "hullblack", .002)
    for x in (438, 456, 470, 484, 498): q = on_y(x, 226, 7.62); up.beam(q + (0, 0, .06), q - (0, 0, .03), .018, .014, "bare"); up.beam(q - (0, .0, .03), q - (0, .06, .03), .014, .014, "bare")
    put(up.mesh("services", smooth=True), "Left")
    for x, y, Yd, me, tn, sc in ((470, 230, 7.55, C1, .3, 1.0), (490, 230, 7.55, C2, -.2, 1.2), (440, 230, 7.55, G2, .7, .9), (404, 212, 7.3, G3, .8, 1.0), (375, 205, 7.1, C1, .4, 1.3), (350, 210, 7.0, G1, .6, 1.0), (590, 330, 8.9, G3, .5, .8), (612, 322, 8.75, C2, .2, 1.1), (648, 292, 9.0, G2, .4, .85), (538, 200, 7.2, C2, .5, .9)):
        q = on_y(x, y, Yd); put(me, "Left", q, tn, None, (sc, sc, sc))
    # the rails: posts at px 420 and 540, top bar y 283 -> 305
    a, c = on_y(424, 283, 4.6), on_y(540, 305, 5.9); w = np.linalg.norm((c - a)[:2]); yaw = math.atan2(c[1] - a[1], c[0] - a[0]); hh = 2.06
    r = kit.rail(1.75, hh, .14); m = (a + c) / 2; m[2] = 0; dr = np.array([math.cos(yaw), math.sin(yaw), 0]); put(r, "Left", m, yaw, None, (w / 1.75, 1, 1))
    def hang(me, base, dr, s, z, turn):
        p = base + dr * s; p = np.array([p[0], p[1], z]); put(me, "Left", p, turn)
    for s, me, t in ((-.74, G2, .35), (-.46, V2, .28), (-.22, G1, .42), (.02, V1, .30), (.22, G4, .22), (.44, V2, .36), (.64, G3, .30)):
        hang(me, m, dr, s * w / 1.6, hh - .18, yaw + t)
    for k, (p, q, hr) in enumerate((((-3.35, 2.55), (-2.72, 4.0), 2.0), ((-2.62, 4.15), (-2.12, 5.35), 2.0))):      # two more behind the menu
        p, q = np.array([*p, 0]), np.array([*q, 0]); w = np.linalg.norm(q - p); dr2 = (q - p) / w; yaw2 = math.atan2(dr2[1], dr2[0]); m2 = (p + q) / 2
        put(r, "Left", m2, yaw2, None, (w / 1.75, 1, hr / hh))
        if k == 0:
            for i in range(6):
                hang((G3, coat, G2, V1, G1, coat)[i], m2, dr2, -.66 + .24 * i, hr - .18, yaw2 + 1.75 + .1 * i)
        else:
            rifles(m2, dr2, yaw2)


def rack(front):
    """Tall pallet racking behind the bench and the menu, loaded with stencilled cases and crates."""
    b = MB(55); W, D, H = 2.7, .9, 6.4; lv = (.12, 1.55, 2.75, 3.85, 4.95, 6.0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box((sx * W / 2, sy * D / 2, H / 2), (.09, .08, H), "steeldark", .008)
            for z in np.arange(.2, H, .15):
                b.box((sx * W / 2, sy * (D / 2 + .040), z), (.03, .006, .05), "hullblack", .001)
        for z in np.arange(.4, H - .9, .9):
            b.beam((sx * W / 2, -D / 2, z), (sx * W / 2, D / 2, z + .9), .03, .03, "steeldark"); b.beam((sx * W / 2, -D / 2, z), (sx * W / 2, D / 2, z), .03, .03, "steeldark")
    for z in lv:
        for sy in (-1, 1):
            b.box((0, sy * D / 2, z), (W - .08, .05, .12), "beam", .008)
        b.box((0, 0, z + .05), (W - .1, D - .06, .02), "steeldark", .004)
    me = b.mesh("rack"); rng = np.random.default_rng(11)
    props = [kit.case_a(.62, .5, .5, "casedark", 31), kit.case_a(.80, .55, .55, "caseblue", 37), kit.crate(.9, .7, .62, "caseolive", 51), kit.crate(.7, .6, .45, "casegrey", 52, 2), kit.case_c(1.0, .6, .5, "casedark", 53), kit.crate(1.1, .7, .75, "casedark", 54, 4), kit.crate(.6, .5, .4, "white", 55, 2)]
    size = (.66, .84, .94, .74, 1.04, 1.14, .64)
    for (x, y, yaw) in ((-3.75, 5.9, 1.12), (-4.1, 9.3, 1.15), (-5.1, 3.0, 1.1), (-7.5, 7.5, 1.12)):
        put(me, "Left", (x, y, 0), yaw); R = rotz(yaw)
        for z in lv[:-1]:
            u = -W / 2 + .10
            while True:
                i = rng.choice(7, p=(.2, .2, .16, .12, .14, .12, .06))
                if u + size[i] > W / 2 - .05: break
                if rng.random() < .88:
                    q = R @ np.array([u + size[i] / 2, rng.uniform(-.10, .05), 0]); put(props[i], "Left", (x + q[0], y + q[1], z + .06), yaw + rng.uniform(-.06, .06) + (math.pi if rng.random() < .2 else 0))
                    if size[i] < .8 and z != lv[1] and rng.random() < .4:
                        put(props[3], "Left", (x + q[0], y + q[1], z + .06 + (.5 if i != 6 else .4)), yaw + rng.uniform(-.1, .1), None, (.85, .85, .85))
                u += size[i] + rng.uniform(.02, .16)


def rifles(m, dr, yaw):
    """Six carbines standing muzzle up in the rail (CC0 low-poly M4 from OpenGameArt)."""
    src = os.path.join(PROJECT, "assets", "models", "oga_m4a1_lowpoly_mallninjamax", "M4A1", "M4A1.fbx")
    before = set(bpy.data.objects)
    try:
        bpy.ops.import_scene.fbx(filepath=src)
    except Exception as e:
        print("[set] rifle import failed:", e); return
    new = [o for o in bpy.data.objects if o not in before]; V, F, n = [], [], 0
    for o in new:
        if o.type == "MESH":
            M = np.array(o.matrix_world); v = np.array([x.co[:] for x in o.data.vertices]) @ M[:3, :3].T + M[:3, 3]
            V.append(v); F += [[i + n for i in p.vertices] for p in o.data.polygons]; n += len(v)
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    V = np.concatenate(V); V -= (V.min(0) + V.max(0)) / 2; ax = np.argsort(np.ptp(V, axis=0))[::-1]; V = V[:, ax] * (.86 / np.ptp(V[:, ax[0]]))
    b = MB(50); b.add(np.c_[V[:, 1], V[:, 2], V[:, 0]], F, "gunmetal"); me = b.mesh("rifle", smooth=True)
    for i in range(6):
        p = m + dr * (-.5 + .19 * i); put(me, "Left", (p[0], p[1], 1.38), yaw + 1.35, None)


# ------------------------------------------------------------------ the portal behind him, the walls, the roof
def pbox(b, x0, x1, y0, y1, Y, d, m, bev=.012):
    """A box whose front face fills the reference pixels x0..x1, y0..y1 at world depth Y, d deep behind it; y1 None = down to the floor."""
    p, q = on_y(x0, y0, Y), on_y(x1, y0 if y1 is None else y1, Y); zb = 0 if y1 is None else q[2]
    b.box(((p[0] + q[0]) / 2, Y + d / 2, (p[2] + zb) / 2), (abs(q[0] - p[0]), d, p[2] - zb), m, bev)


def pstrip(b, a, c, Y, w, lamp, name="Set.strip", d=.10):
    p, q = on_y(*a, Y), on_y(*c, Y); L = np.linalg.norm(q - p); R = frame(q - p); m = (p + q) / 2
    b.at(m, R); b.box((0, .02, 0), (L, d, w), lamp, .02, e=lamp); b.box((0, .08, .02), (L + .10, .10, w + .10), "steeldark", .01); b.at()


def portal():
    b = MB(60)
    T = -160                                                                       # above the frame
    pbox(b, 300, 548, T, None, 10.6, .3, "walldark"); pbox(b, 396, 431, T, None, 9.0, .5, "wall"); pbox(b, 330, 397, T, None, 9.6, .3, "walldark")
    pbox(b, 460, 504, T, 206, 7.8, .7, "beam"); pbox(b, 428, 509, 205, 224, 7.7, .8, "steeldark"); pbox(b, 470, 476, 218, 300, 7.9, .05, "steel")
    b.label(on_y(480, 172, 7.79), .20, .16, (3, 1)); b.label(on_y(480, 60, 7.79), .22, .22, (3, 2))
    pbox(b, 506, 517, T, None, 8.1, .12, "steel"); pbox(b, 518, 531, T, None, 8.6, .3, "walldark")
    p0, p1 = on_y(538, 600, 7.4), on_y(538, T, 7.4); p0[2] = 0; b.ibeam(p0, p1, .26, .09, "beam", .022, (1, 0, 0)); pbox(b, 545, 549, T, None, 7.5, .1, "beam")
    # the gap with the warm lamps: a warm wall behind, lamp fittings on it
    pbox(b, 540, 610, T, None, 12.8, .3, "wallwarm")
    pstrip(b, (548, 14), (572, 2), 12.0, .17, "L.warmw"); pstrip(b, (548, 116), (574, 102), 12.0, .15, "L.warmw"); pstrip(b, (560, 91), (574, 88), 12.4, .07, "L.warmw")
    pbox(b, 575, 586, T, None, 10.8, .3, "walldark"); pbox(b, 586, 600, T, None, 11.4, .4, "wallwarm")
    pbox(b, 546, 586, 231, 247, 9.2, .2, "beam"); pbox(b, 548, 602, 305, 318, 9.6, .25, "steeldark"); pbox(b, 577, 592, 199, 216, 10.4, .2, "casedark")
    pbox(b, 598, 611, 278, None, 9.0, .15, "steel"); pbox(b, 548, 556, 330, 470, 9.8, .3, "beam"); pbox(b, 552, 575, 462, None, 9.9, .4, "walldark")
    pbox(b, 600, 625, T, None, 9.4, .5, "walldark"); pbox(b, 623, 643, T, None, 8.6, .35, "steel"); pbox(b, 642, 682, T, None, 9.8, .3, "beam")
    pbox(b, 638, 680, 139, 151, 8.7, .40, "white", .03); pbox(b, 655, 662, 151, 173, 8.8, .1, "steel"); pbox(b, 640, 680, 173, 187, 8.7, .40, "steel", .03); pbox(b, 645, 676, 151.5, 153, 8.72, .30, "L.ramp"); pbox(b, 638, 680, 188, None, 9.2, .3, "beam"); pbox(b, 625, 632, 168, 204, 8.55, .05, "yellow"); pbox(b, 626, 631, 136, 142, 8.55, .05, "yellow")
    for y in range(-20, 440, 24): pbox(b, 639, 641.5, y, y + 5, 8.57, .04, "bare"); pbox(b, 624.5, 626.5, y + 9, y + 13, 8.57, .04, "bare")                  # bolt heads down the lit flange
    pbox(b, 578, 592, 197, 216, 9.6, .15, "hullblack"); pbox(b, 580, 586, 196, 200, 9.5, .1, "white"); pbox(b, 552, 572, 248, 262, 9.1, .12, "caseolive"); pbox(b, 597, 611, 276, 286, 8.95, .2, "white"); pbox(b, 672, 679, 392, 404, 9.1, .1, "yellow")
    pbox(b, 680, 717, T, None, 8.5, .6, "rubber"); pbox(b, 717, 748, T, 470, 10.0, .3, "steeldark"); pbox(b, 748, 800, T, 440, 10.4, .3, "walldark"); pbox(b, 790, 812, T, 440, 9.6, .4, "steeldark")
    pbox(b, 812, 866, T, 440, 11.0, .3, "walldark")
    for x0, x1, y1, Yd in ((517.2, 519.0, 270, 12.4), (571, 574.5, 300, 12.3), (611.6, 614.4, 420, 12.3), (505.6, 506.6, 200, 12.4)): pbox(b, x0, x1, T, y1, Yd, .05, "L.slit")     # light through the gaps from the next bay
    put(b.mesh("portal"), "Back")
    # viewer's right of him: a tall panelled wall with a clerestory and lit strips
    c = MB(61); Y = 22.6
    pbox(c, 862, 1058, T, None, Y + .5, .3, "walldark")
    for x0, x1, m in ((862, 876, "beam"), (905, 926, "steeldark"), (984, 992, "beam"), (1055, 1083, "steeldark")):
        pbox(c, x0, x1, T, None, Y, .4, m)
    for y0, y1 in ((24, 40), (92, 98), (178, 190), (232, 240), (330, 342)):
        pbox(c, 862, 1056, y0, y1, Y + .15, .3, "steeldark")
    for i, (x0, x1) in enumerate(((926, 984), (992, 1055))):
        pbox(c, x0 + 3, x1 - 3, 99, 178, Y + .42, .04, "hullblack"); pbox(c, x0 + 4, x1 - 4, 192, 330, Y + .40, .08, "walldark"); pbox(c, x0 + 8, x1 - 8, 345, None, Y + .40, .08, "wall")
    for x0, x1 in ((947, 966), (968, 996), (1003, 1030)):
        pstrip(c, (x0, 80), (x1, 85), Y - .1, .12, "L.dim")
    pbox(c, 1083, 1131, 84, None, 23.2, .5, "wall"); pbox(c, 1078, 1136, 60, 86, 23.1, .7, "steeldark"); pbox(c, 1131, 1300, T, 480, 25.4, .3, "beam")
    pbox(c, 1118, 1162, 108, 158, 25.2, .1, "L.win"); pbox(c, 1138, 1142, 104, 160, 25.1, .05, "steeldark"); pbox(c, 1110, 1290, 158, 172, 25.0, .3, "steel"); pbox(c, 1110, 1290, 236, 250, 24.8, .4, "steel")
    pstrip(c, (1144, 226), (1207, 205), 22.1, .24, "L.warmw"); pstrip(c, (930, 412), (980, 414), 22.2, .19, "L.dim")
    pbox(c, 930, 1058, 402, 422, 22.4, .2, "beam")
    # the lit bay beyond the nose
    q = [on_y(1086, 690, 24.6), on_y(1200, 690, 24.6), on_y(1200, 480, 24.6), on_y(1086, 480, 24.6)]; c.quad(q, "L.bay")
    pbox(c, 1026, 1068, 505, None, 22.4, .5, "wallwarm"); pbox(c, 1068, 1088, 520, None, 22.8, .3, "steeldark")
    p = on_y(957, 690, 15.0); p[2] = 0; c.cyl(p, on_y(957, 540, 15.0), .13, "beam"); p = on_y(938, 690, 15.4); p[2] = 0; c.cyl(p, on_y(938, 552, 15.4), .12, "wall")
    put(c.mesh("wall.right"), "Back")
    # shell: floor 40 x 42 m, 11 m to the roof; far wall, side walls, trusses
    s = MB(62)
    s.box((4, 26.2, 5.5), (40, .3, 11), "wall"); s.box((-15.8, 9, 5.5), (.3, 42, 11), "walldark"); s.box((23.8, 9, 5.5), (.3, 42, 11), "walldark"); s.box((4, 9, 11.1), (40, 42, .2), "walldark")
    for x in np.arange(-14, 24, 3.0):
        s.box((x, 25.95, 5.5), (.30, .3, 11), "beam")
    for z in (2.6, 5.4, 8.2):
        s.box((4, 25.9, z), (40, .25, .22), "beam")
    for sx, x in ((1, -15.5), (-1, 23.5)):
        for y in np.arange(-10, 27, 4.0):
            s.box((x, y, 5.5), (.4, .35, 11), "beam")
    s.box((4, -12.1, 5.5), (40, .3, 11), "walldark")                                    # the closed main door behind the camera
    for x in np.arange(-14, 24, 1.9): s.box((x, -11.9, 5.0), (.16, .2, 10), "beam")
    for z in (.4, 3.4, 6.6, 9.8): s.box((4, -11.88, z), (39, .22, .3), "steeldark")
    put(s.mesh("shell"), "Back")
    t = MB(63)
    for (z, r) in ((0, .12), (1.3, .12)):
        t.beam((-19.7, 0, z), (19.7, 0, z), r, .14, "beam")
    for i, x in enumerate(np.arange(-19.5, 19, 1.5)):
        t.beam((x, 0, 0 if i % 2 else 1.3), (x + 1.5, 0, 1.3 if i % 2 else 0), .07, .07, "steeldark")
    me = t.mesh("truss")
    for y in np.arange(-8, 26, 4.2):
        put(me, "Back", (4, y, 9.0))
    st = kit.strip_light(2.4, .22, "L.roof")
    for y in np.arange(-6, 25, 5.0):
        for x in (-13, 13.5, 19):
            put(st, "Back", (x, y, 8.8), math.pi / 2)


def overhead():
    """The service gantry over the ship: a boom, its joint and arm, a panelled girder, and the lamps on it."""
    b = MB(70); Y = 12.2
    a, c = on_y(1150, -60, Y), on_y(1268, 150, Y); b.beam(a, c, .8, .34, "steeldark", up=(0, 1, 0)); 
    for t in np.linspace(.1, .9, 6):
        p = a + (c - a) * t; b.box(p, (.10, .95, .46), "beam", .01, frame(c - a, (0, 1, 0)))
    P = [on_y(x, y, Y - .35) for x, y in ((1160, 24), (1222, 4), (1262, 96), (1206, 124), (1172, 88))]
    f = np.array(P); b.add(np.concatenate([f, f + (0, .7, 0)]), [[4, 3, 2, 1, 0], [5, 6, 7, 8, 9]] + [[i, (i + 1) % 5, 5 + (i + 1) % 5, 5 + i] for i in range(5)], "nose")
    b.beam(on_y(1165, 160, Y), on_y(1275, 128, Y), .30, .28, "wall", up=(0, 0, 1)); b.beam(on_y(1165, 160, Y), on_y(1215, 122, Y), .2, .2, "steel")
    j = on_y(1240, 196, Y); b.cyl(j - (0, .22, 0), j + (0, .22, 0), .17, "steeldark", 18); b.cyl(j - (.0, .26, 0), j - (0, .20, 0), .09, "bare", 12); b.beam(j, on_y(1238, 140, Y), .14, .14, "steel"); b.beam(j, on_y(1262, 236, Y), .12, .12, "steel")
    # girder along the top right
    xs = [1176, 1232, 1300, 1352, 1416, 1470, 1530, 1592]
    for i, (x0, x1) in enumerate(zip(xs[:-1], xs[1:])):
        pbox(b, x0 + 2, x1 - 2, -90, 40 + 14 * (i % 2), 13.2 - .15 * (i % 3), .5, ("wall", "hull", "wall", "beam")[i % 4], .02)
        pbox(b, x1 - 4, x1 + 5, -90, 66, 12.9, .25, "steeldark")
    pbox(b, 1176, 1600, 52, 70, 12.95, .4, "steeldark"); pbox(b, 1590, 1760, -90, 150, 15.4, .3, "wall"); pbox(b, 1590, 1760, 92, 104, 15.0, .4, "beam")
    b.beam(on_y(1335, -20, 12.6), on_y(1366, 66, 12.6), .16, .16, "hullblack"); pstrip(b, (1350, 40), (1357, 52), 12.4, .06, "L.dim")
    pstrip(b, (1590, 36), (1760, 5), 12.2, .13, "L.white"); 
    pstrip(b, (1656, 177), (1661, 176), 12.9, .10, "L.cool"); pstrip(b, (1668, 176), (1700, 173), 12.9, .10, "L.cool")
    # a catwalk and pipe runs behind the ship's back, and the cables that hang from the gantry
    Y = 20.5; pbox(b, 1290, 2100, 128, 139, Y, 1.1, "beam"); 
    for y in (84, 105): b.tube([on_y(1290, y, Y), on_y(2100, y, Y)], .03, "steel", 8)
    for x in range(1296, 2100, 62): b.beam(on_y(x, 130, Y), on_y(x, 83, Y), .05, .05, "steel")
    for x in range(1330, 2000, 150): pbox(b, x, x + 9, -160, None, Y + 1.2, .4, "steeldark")
    for y, rr in ((60, .11), (46, .07), (150, .09)): b.tube([on_y(1290, y, Y + .9), on_y(2100, y, Y + .9)], rr, "wall", 12)
    pstrip(b, (1400, 116), (1436, 116), Y + .8, .12, "L.dim"); pstrip(b, (1530, 116), (1566, 116), Y + .8, .12, "L.dim")
    for (x0, y0, Y0_), (x1, y1, Y1_), sag, rr in (((1236, 40, 12.6), (1330, 60, 12.8), 1.0, .022), ((1300, 30, 12.9), (1410, 60, 12.8), .7, .018), ((1190, 118, 12.0), (1238, 200, 12.1), .35, .025), ((690, -40, 9.5), (900, -60, 14), 1.6, .03)):
        p, q = on_y(x0, y0, Y0_), on_y(x1, y1, Y1_); b.tube([p + (q - p) * t - np.array([0, 0, sag * 4 * t * (1 - t)]) for t in np.linspace(0, 1, 13)], rr, "rubber", 8)
    # ducts, trusswork, hoists and cabinets lost in the dark above and behind the ship, with a few small warm lamps
    q = np.random.default_rng(23)
    for y0, y1, Yd, rr in ((8, -14, 15.6, .40), (92, 74, 18.8, .34), (-22, -50, 14.2, .26)):
        a, c = on_y(1186, y0, Yd), on_y(2050, y1, Yd); b.cyl(a, c, rr, "beam", 20, .1); d = c - a
        for t in np.linspace(.02, .98, 9): e = a + d * t; b.cyl(e - d * .006, e + d * .006, rr * 1.12, "steel", 20, .2)
        for t in np.linspace(.1, .9, 5): e = a + d * t; b.tube([e + (0, 0, rr), e + (0, 0, rr + 1.6)], .018, "steeldark", 6)
    for x in range(1190, 1990, 74):                                                    # a lattice girder deep behind
        a, c = on_y(x, 178, 19.6), on_y(x + 74, 178, 19.6); e, g = on_y(x, 150, 19.6), on_y(x + 74, 150, 19.6); b.beam(a, c, .10, .10, "steeldark"); b.beam(e, g, .10, .10, "steeldark"); b.beam(a, g, .06, .06, "steeldark"); b.beam(e, a, .06, .06, "steeldark")
    for i in range(26):                                                               # boxes and housings
        x, y, Yd = q.uniform(1275, 1700), q.uniform(-20, 150), q.uniform(15.8, 19.4); w_, h_ = q.uniform(.2, .9), q.uniform(.15, .8); g = on_y(x, y, Yd); b.box(g, (w_, .4, h_), q.choice(("steeldark", "beam", "hulldark", "casedark")), .02)
        if q.random() < .6: b.box(g - (0, .21, 0), (w_ * .6, .02, h_ * .5), "hullblack", .004)
        if q.random() < .5: b.tube([g + (0, 0, h_ / 2), g + (.02, 0, 2.4)], .02, "steeldark", 6)
    for x, y0, y1, Yd, rr in ((1284, -40, 190, 18.2, .07), (1296, -40, 190, 18.2, .04), (1390, -40, 170, 17.4, .06), (1452, -40, 160, 18.6, .09), (1561, -40, 160, 17.2, .05), (1573, -40, 160, 17.2, .05), (1618, 60, 185, 15.0, .06), (1206, 60, 230, 18.6, .05), (1146, 60, 330, 19.3, .05)): b.tube([on_y(x, y0, Yd), on_y(x, y1, Yd)], rr, q.choice(("steel", "steeldark", "bare")), 9)
    for x, y in ((1312, 138), (1478, 92)):                                               # chain hoists
        g = on_y(x, y, 14.6); b.box(g, (.26, .22, .34), "yellow", .03); b.tube([g, g + (0, 0, 2.0)], .014, "bare", 5); b.tube([g - (0, 0, .15), g - (0, 0, .42)], .012, "bare", 5); b.tube([g - (.0, 0, .42), g - (.05, 0, .50), g - (0, 0, .57), g - (-.05, 0, .50)], .016, "steel", 6)
    for (x0, y0, Y0_), (x1, y1, Y1_), sag, rr in (((1320, 20, 15.0), (1480, 40, 15.0), 1.2, .03), ((1340, 10, 15.2), (1560, 30, 15.0), 1.5, .022), ((1500, 50, 14.8), (1640, 90, 14.4), .9, .026), ((1270, 100, 15.5), (1400, 90, 16.0), .7, .02)):
        g, e = on_y(x0, y0, Y0_), on_y(x1, y1, Y1_); b.tube([g + (e - g) * t - np.array([0, 0, sag * 4 * t * (1 - t)]) for t in np.linspace(0, 1, 13)], rr, "rubber", 8)
    for x, y, Yd in ((1306, 96, 16.6), (1609, 112, 15.6), (1446, 26, 15.0)): g = on_y(x, y, Yd); b.box(g, (.09, .06, .07), "L.dim", .015, e="L.dim"); b.box(g + (0, .06, 0), (.16, .08, .14), "steeldark", .01)
    put(b.mesh("gantry"), "Gantry")


# ------------------------------------------------------------------ the dropship: hullform.py (the traced form) and ship.py (what lies on it)
def ship():
    import ship as SH
    SH.build(sys.modules[__name__]); ramp()


def ramp():
    """Boarding ramp: two box stringers with lit inner strips, two columns of grip panels between bright rungs, foot bar with lamps, handrails."""
    b = MB(85); top = 1.80
    BL, BR, TL, TR = fl(1448, 692), fl(1563, 694), fl(1536, 478, top), fl(1637, 477, top)
    up = np.cross(BR - BL, TL - BL); up /= np.linalg.norm(up); up = up if up[2] > 0 else -up
    P = lambda u, v, z=0.0: (BL + (BR - BL) * u) * (1 - v) + (TL + (TR - TL) * u) * v + up * z
    b.add([P(0, 0, -.05), P(1, 0, -.05), P(1, 1, -.05), P(0, 1, -.05)], [[0, 1, 2, 3]], "hullblack"); 
    for u in (.035, .965):                                                            # open box trusses: two chords, a web of posts and diagonals
        b.beam(P(u, 0, .05), P(u, 1, .05), .09, .10, "beam", up=up); b.beam(P(u, 0, -.24), P(u, 1, -.24), .07, .07, "steeldark", up=up)
        for i in range(8): b.beam(P(u, i / 8, -.24), P(u, (i + .5) / 8, .02), .035, .035, "steeldark", up=up); b.beam(P(u, (i + .5) / 8, .02), P(u, (i + 1) / 8, -.24), .035, .035, "steeldark", up=up)
    n = 11
    for u, w, m in ((.135, .115, "steel"), (.225, .030, "bare"), (.875, .070, "steel")):                    # the inner rails, in bolted lengths
        for i in range(n): b.beam(P(u, i / n + .004, .06), P(u, (i + 1) / n - .010, .06), w, .06, m, up=up); b.box(P(u, i / n, .085), (.035, .035, .04), "L.ramp" if i % 3 == 0 else "bare", .008, e="L.ramp" if i % 3 == 0 else None)
    for v0, v1, l in ((.03, .13, "L.rampb"), (.14, .235, "L.ramp"), (.245, .33, "L.rampb"), (.36, .45, "L.ramp"), (.48, .60, "L.rampd"), (.62, .78, "L.rampd"), (.80, .97, "L.ramp")): b.beam(P(.13, v0, .097), P(.13, v1, .097), .10, .016, l, up=up)
    for v0, v1 in ((.02, .10), (.13, .22), (.30, .40)): b.beam(P(.875, v0, .097), P(.875, v1, .097), .05, .014, "L.rampw", up=up)
    lit = {0: "L.ramp", 1: "L.rampd", 2: "L.rampb", 4: "L.rampw", 6: "L.rampw", 8: "L.rampd", 3: "L.rampd", 5: "L.rampd"}
    for i in range(n):
        v0, v1 = i / n, (i + 1) / n
        for u0, u1 in ((.25, .54), (.565, .835)):
            c = [P(u0, v0 + .012, -.03), P(u1, v0 + .012, -.03), P(u1, v1 - .010, -.03), P(u0, v1 - .010, -.03)]; b.add(c, [[0, 1, 2, 3]], "treads")
            b.beam(P(u0 + .01, v0, .0), P(u1 - .01, v0, .0), .030, .05, "bare" if i % 2 == 0 else "steel", up=up)
            if i in lit: b.beam(P(u0 + .02, v0, .028), P(u1 - .02, v0, .028), .022, .008, lit[i], up=up)
    b.beam(P(-.03, 1.0, .02), P(1.05, 1.0, .02), .14, .16, "steeldark", up=up); b.beam(P(.552, 0, -.01), P(.552, 1, -.01), .02, .03, "steeldark", up=up)
    for u0, u1 in ((.04, .22), (.30, .56), (.60, .86)): b.beam(P(u0, .985, .11), P(u1, .985, .11), .11, .014, "L.ramp", up=up)
    f = (BR - BL) / np.linalg.norm(BR - BL); g = np.array([f[1], -f[0], 0])
    b.beam(BL - f * .22 + g * .10 + (0, 0, .07), BR + f * .10 + g * .10 + (0, 0, .07), .16, .13, "steel"); 
    for x0, x1 in ((1448, 1469), (1508, 1546)):
        p, q = on_y(x0, 678, BL[1] - .14), on_y(x1, 678, BL[1] - .14); b.beam(p, q, .06, .075, "L.cool", bev=.02); b.beam(p - (.05, -.03, 0), q + (.05, .03, 0), .10, .13, "steeldark"); b.beam(on_y(x0 - 2, 690, BL[1] - .16), on_y(x1 + 2, 690, BL[1] - .16), .03, .05, "L.ramp", bev=.01)
    # the brace rail on the viewer's left, the actuator on the right
    r0, r1 = BL - f * .20 + g * .1 + (0, 0, .10), on_y(1508, 512, 13.4); b.tube([r0, r1], .030, "bare", 8); b.tube([r0 + (0, 0, .02), BL + (0, 0, .08) + g * .05], .028, "bare", 8); b.tube([r0 + (r1 - r0) * .42, P(.0, .30, .05)], .022, "steel", 7); b.tube([r0 + (.12, .3, 0), r1 + (.25, .2, -.1)], .022, "steeldark", 8)
    a0, a1 = on_y(1615, 690, 11.6), on_y(1655, 505, 13.2); m = a0 + (a1 - a0) * .36; b.tube([a0, m], .045, "bare", 10); b.beam(m, a1, .16, .22, "steeldark"); b.beam(m + (.17, 0, 0), a1 + (.17, 0, 0), .13, .20, "caseolive"); b.beam(m - (.02, 0, 0), m + (.24, 0, 0), .2, .16, "steeldark")
    for x, w, hh in ((1580, .3, .20), (1600, .25, .28), (1628, .4, .22), (1650, .3, .3)):
        p = fl(x, 697); b.box(p + (0, .2, hh / 2), (w, .4, hh), "steeldark", .02)
    put(b.mesh("ramp"), "Ramp")


# ------------------------------------------------------------------ crates under and beyond the ship, the red chest
def right():
    """The middle distance, piece by piece from the picture: each stands on the floor line of its own pixels."""
    n = [100]
    def cr(x0, x1, y0, y1, col, d=.5, ribs=2, yaw=.0, lift=None, cab=False):
        """A crate (or a drawer cabinet) filling reference pixels x0..x1, y0..y1; lift = the pixel row of the floor it stands above."""
        p = fl((x0 + x1) / 2, lift or y1); k = (p[1] + 4.5) / 2137; w, hh = (x1 - x0) * k, (y1 - y0) * k; n[0] += 1
        put(kit.cabinet(w, d, hh * .97, col, n[0]) if cab else kit.crate(w, d, hh, col, n[0], ribs), "Right", (p[0], p[1] + d / 2, ((lift or y1) - y1) * k), yaw)
    for a in ((972, 990, 590, 684, "caseolive", .4, 2), (968, 991, 632, 688, "casegrey", .5, 2, .08), (1040, 1066, 653, 685, "white", .5, 2, -.05), (1103, 1172, 622, 688, "casedark", .6, 3, .04), (1131, 1150, 607, 622, "steeldark", .3, 2, 0, 688), (1157, 1182, 658, 689, "casegrey", .5, 2, -.1), (1181, 1208, 660, 689, "caseblue", .5, 2, .08),
              (1117, 1157, 661, 690, "yellow", .35, 2, .03), (1275, 1323, 657, 688, "white", .5, 3, .04), (1324, 1354, 668, 689, "caseblue", .5, 2), (1331, 1368, 652, 687, "white", .4, 2, -.04), (1368, 1384, 640, 696, "caseolive", .6, 2), (1384, 1410, 640, 697, "hullblack", .5, 2), (1408, 1436, 640, 697, "caseolive", .6, 2), (1366, 1438, 624, 640, "casedark", .6, 4, 0, 697),
              (1212, 1230, 654, 690, "casedark", .5, 2), (1246, 1274, 664, 689, "casedark", .5, 2, .1), (1062, 1078, 660, 684, "caseblue", .4, 2),
              (914, 936, 640, 684, "casegrey", .5, 2), (900, 916, 655, 682, "caseblue", .5, 2), (838, 862, 640, 681, "casegrey", .5, 2), (816, 838, 612, 680, "caseblue", .5, 3), (796, 814, 606, 679, "wallwarm", .4, 2), (779, 797, 612, 680, "white", .4, 2), (764, 780, 630, 680, "casedark", .5, 2),
              (664, 692, 648, 735, "caseblue", .5, 3, .1), (656, 672, 690, 742, "casedark", .4, 2)): cr(*a)
    cr(1003, 1041, 588, 688, "hulldark", .5, cab=True); cr(1067, 1102, 588, 686, "steel", .5, cab=True)
    b = MB(90)
    def post(x, y0, y1, r, m, dy=.1, yb=688): p = fl(x, yb) + (0, dy, 0); q, t = on_y(x, y1, p[1]), on_y(x, y0, p[1]); q = p if y1 >= yb else q; b.cyl(q, t, r, m, 10); return t
    for a in ((996, 583, 688, .045, "white"), (967, 543, 688, .022, "bare", 1.2), (949, 545, 688, .085, "wall", 1.6), (941, 560, 688, .06, "beam", 1.8), (1186, 567, 688, .022, "bare"), (1178, 600, 688, .014, "bare"), (1250, 587, 688, .10, "steel", .5), (1258, 600, 660, .05, "bare", .4), (1342, 567, 688, .045, "wallwarm", .8), (1352, 575, 688, .03, "steel", .7),
              (1300, 590, 688, .03, "steel", .5), (1312, 575, 688, .05, "casegrey", .7), (1322, 584, 688, .025, "bare", .5), (1433, 575, 690, .05, "steel", .6), (1444, 590, 690, .04, "bare", .5), (1392, 580, 660, .045, "yellow", 1.0), (822, 545, 680, .022, "bare", 2.0), (806, 575, 680, .018, "steel", 1.5), (846, 560, 680, .05, "wall", 2.2), (884, 552, 682, .03, "bare", 2.0), (908, 575, 682, .045, "steel", 1.8), (926, 565, 684, .025, "bare", 1.5)): post(*a)
    t = post(1002, 572, 688, .016, "steel", .3); b.ellipsoid(t + (0, 0, .03), (.045, .045, .04), "L.warmd"); t = fl(1232, 689); q = on_y(1232, 673, t[1]); b.cyl(q - (0, .05, 0), q, .045, "L.warmd", 12); b.box((q[0], q[1] + .15, q[2] / 2 + .02), (.26, .26, q[2] + .12), "hullblack", .02)
    q = on_y(1095, 667, fl(1095, 686)[1]); b.box(q, (.05, .04, .05), "L.haze", .01, e="L.haze"); q = on_y(1022, 628, fl(1022, 688)[1] - .03); b.box(q, (.12, .02, .035), "bare", .006)
    for x0, y0, x1, y1, r_, m in ((1186, 567, 1196, 688, .012, "bare"), (1186, 567, 1176, 688, .012, "bare"), (1268, 560, 1290, 640, .035, "caseolive"), (1284, 556, 1278, 648, .025, "steeldark"), (1296, 556, 1308, 600, .05, "casegrey"), (1262, 575, 1320, 566, .04, "steeldark"), (1326, 560, 1316, 640, .03, "caseolive"), (1270, 600, 1330, 612, .02, "rubber"), (1306, 640, 1322, 610, .06, "caseolive"), (790, 588, 838, 588, .03, "bare"), (780, 604, 862, 603, .02, "steel")):
        Yd = 13.6 if x0 > 1000 else 16.2; b.tube([on_y(x0, y0, Yd), on_y(x1, y1, Yd)], r_, m, 8)
    pbox(b, 1328, 1398, 562, None, 15.4, .1, "wallwarm"); pbox(b, 1240, 1262, 582, None, 15.6, .3, "beam"); pbox(b, 1191, 1229, 600, None, 14.6, .4, "hullblack")
    # the far side of the bay seen between and beside his legs: a hazy wall with ribs, openings and a lit skirting
    pbox(b, 560, 1090, 300, None, 24.2, .2, "wall")
    for x in (752, 770, 812, 830, 868, 898, 930, 958): pbox(b, x, x + 6, 300, None, 24.0, .2, "steel")
    for x0, x1, y0, y1, m in ((786, 808, 556, 600, "casegrey"), (836, 862, 548, 640, "beam"), (872, 894, 540, 650, "wallwarm"), (904, 926, 552, 640, "casegrey"), (700, 748, 540, 650, "beam")): pbox(b, x0, x1, y0, y1, 23.9, .1, m)
    put(b.mesh("under.belly", smooth=True), "Right")
    s = MB(92)                                                                       # the three stacked cool lamps
    for y, a in ((593, 12), (613, 14), (635, 15)):
        p, q = on_y(1235, y - a * .3, 13.2), on_y(1235, y + a * .3, 13.2); s.box((p + q) / 2, (.055, .06, abs(p[2] - q[2])), "L.cool", .02, e="L.cool")
    p = on_y(1235, 690, 13.3); p[2] = 0; s.beam(p, on_y(1235, 583, 13.3), .13, .05, "steeldark"); put(s.mesh("stacklamp"), "Right")
    w = MB(93); p = on_y(1118.5, 538.5, 14.9); w.beam(p + (0, .05, 0), p + (0, .35, .35), .05, .05, "steeldark"); put(w.mesh("walllamp"), "Right")
    # red chest and the grey case beside it, cut by the frame's right edge
    ch = kit.chest(); yaw = math.radians(-24); p = fl(1640, 770); R = rotz(yaw); c = p + R @ np.array([.31, .225, 0]); put(ch, "Right", (c[0], c[1], 0), yaw)
    put(kit.case_b(.5, .45, .62, "casegrey", 95), "Right", (c[0] + .50, c[1] - .30, 0), yaw + .15); put(kit.case_a(.7, .5, .5, "caseblue", 96), "Right", (c[0] + 1.0, c[1] + .7, 0), yaw)
    gl = glow_material()                                                              # haze cards: soft additive billboards where lamps light the air
    for x, y, r, Yd, k in ((1128, 585, 125, 21.0, 0), (1119, 540, 52, 14.7, 1), (1364, 560, 60, 13.9, 2), (560, 70, 80, 11.6, 2), (1113, 413, 34, 15.1, 1), (1010, 610, 330, 21.4, 3), (1120, 330, 330, 21.2, 3), (1110, 640, 170, 12.2, 4), (815, 610, 150, 12.0, 4), (500, 640, 330, 1.9, 5), (1120, 66, 9, 12.3, 6), (1118.5, 538.5, 8.5, 14.8, 6)):
        c = on_y(x, y, Yd); s = r * (Yd + 4.5) / 2137
        me = bpy.data.meshes.new(f"Set.glow.{x:.0f}.{y:.0f}"); me.from_pydata([(-s, 0, -s), (s, 0, -s), (s, 0, s), (-s, 0, s)], [], [(0, 1, 2, 3)]); uv = me.uv_layers.new(name="UVMap")
        for i, q in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))): uv.data[i].uv = q
        me.materials.append(gl[k]); o = put(me, "Glow", c); o.visible_shadow = False; o.visible_diffuse = False; o.visible_glossy = k == 0


def glow_material():
    out = []
    for i, (col, s) in enumerate((((.40, .66, .96), .75), ((.7, .88, 1.0), .14), ((1.0, .72, .45), .10), ((.66, .79, .90), .014), ((.46, .68, .96), .026), ((.60, .72, .90), .024), ((.78, .91, 1.0), 15.0))):
        m = bpy.data.materials.new(f"Set.glow.{i}"); N = kit.Nodes(m)
        uv = N.n("ShaderNodeUVMap"); uv.uv_map = "UVMap"; g = N.n("ShaderNodeTexGradient"); g.gradient_type = "SPHERICAL"; mp = N.n("ShaderNodeMapping"); mp.inputs["Location"].default_value = (-1, -1, 0); mp.inputs["Scale"].default_value = (2, 2, 2)
        N.link(uv.outputs[0], mp.inputs[0]); N.link(mp.outputs[0], g.inputs[0]); f = N.math("MULTIPLY", N.math("POWER", g.outputs[1], 1.8), s)
        e = N.n("ShaderNodeEmission"); e.inputs[0].default_value = (*col, 1); N.link(f, e.inputs[1]); t = N.n("ShaderNodeBsdfTransparent"); a = N.n("ShaderNodeAddShader"); N.link(e.outputs[0], a.inputs[0]); N.link(t.outputs[0], a.inputs[1]); N.link(a.outputs[0], N.out.inputs[0]); out.append(m)
    return out


# ------------------------------------------------------------------ light
def lights():
    # on him, strengths solved from one render of every lamp apart against 17 patches of the reference (lamp_fit.py,
    # lamp_solve.py, 2026-12-22): a small warm key well round to his right, a narrow cool light on his left, next to no
    # broad fill, thin rims from behind. The big frontal key and the 3 m cool panel before it lit his shadow side twice too bright.
    # solved again once every part had its own paint (2026-12-22, 23 patches): the single key from far right left his right leg in
    # his own gear's shade and hit the inside of the left one square on, so it is now three small ones, one of them low
    area("Key", (-2.70, -1.50, 2.75), (0, 0, 1.20), (1.6, 1.6), 98, (1.0, .90, .78), spread=110)
    area("KeyHigh", (-2.20, -1.90, 3.30), (0, 0, 1.20), (1.6, 1.6), 92, (1.0, .90, .78), spread=110)
    area("KeyLow", (-2.10, -2.60, 1.70), (0, 0, .75), (1.4, 1.4), 58, (1.0, .90, .78), spread=100)
    area("Cool", (3.40, -1.05, 3.05), (0, 0, 1.15), (3, 3), 118, (.62, .81, 1.0), spread=130)
    area("CheekCool", (1.75, -2.45, 2.25), (.06, -.10, 1.50), (1.4, 1.4), 58, (.92, .88, .86), spread=50)      # neutral since 2026-12-23: blue here turned his jaw and far cheek grey
    area("Fill", (.70, -3.60, .90), (-.05, -.10, 1.60), (1.75, 1.75), 20, (.86, .93, 1.0), spread=120)
    area("RimCool", (2.6, 1.9, 2.9), (0, 0, 1.2), (1.0, 1.0), 105, (.62, .81, 1.0), spread=110)
    area("RimWarm", (-2.2, 2.2, 2.6), (0, 0, 1.1), (.8, .8), 18, (1.0, .80, .56), spread=110)
    # half way to a third solve (every part landed): two that reach only him, his shaded right sleeve and the cold edge of his left shin
    area("SleeveWarm", (-2.30, -2.70, 1.90), (-.33, 0, 1.24), (.4, .4), 190, (1.0, .90, .78), spread=15, only_set="him")      # narrow: at 40 it reached his face, glared in his eye and cut hard shadows
    area("ShinCool", (1.70, -1.10, .80), (.24, 0, .46), (.5, .5), 36, (.62, .81, 1.0), spread=26, only_set="him")
    # a pair of work lamps on a stand, straight behind him and hidden by him: the broad warm sheen on the floor
    for n, (x, Yd, w, e) in enumerate(((652, 7.6, .20, 29), (742, 9.0, .26, 31), (812, 9.0, .28, 31), (892, 9.0, .20, 20), (1004, 9.0, .20, 12))):      # several narrow heads, so the pool breaks into streaks
        q = on_y(x, 500, Yd); area(f"Sheen{n}", (q[0], Yd, 2.0), (q[0] * .3 - .05, .3, 0), (w, 1.5), e, (1.0, .72, .43), spread=66)
    # the bay: cool light falling over the ship and the back of the hangar
    area("ShipTop", (.2, 11.6, 6.6), (4.0, 16.5, 3.0), (4, 2), 68, (.92, .95, 1.0), spread=110); area("ShipFront", (-.6, 8.8, 1.5), (3.4, 15.0, 2.0), (2.4, 1.2), 7, (1.0, .96, .90), spread=60)
    area("Rack", (-.4, 1.2, 4.6), (-1.6, 4.2, .8), (2.0, 1.0), 48, (.80, .90, 1.0), spread=80); area("RackBack", (-2.9, 6.6, 4.4), (-1.6, 4.6, .9), (.8, .5), 14, WARM, spread=80); area("Helmets", (-1.0, 3.2, 3.4), (-1.2, 3.8, 1.1), (.22, .12), 8, (1.0, .84, .64), spread=90)
    area("Columns", (.9, 4.6, 5.0), (-1.4, 8.4, 3.8), (.5, 2.5), 95, COOL, spread=70); area("RackHigh", (-1.6, 3.0, 6.6), (-3.6, 6.0, 3.2), (1.5, 1.0), 230, (.80, .90, 1.0), spread=80)
    area("NoseBay", (3.4, 23.4, 2.3), (3.4, 24.5, .6), (1.2, .6), 90, COOL, spread=120); area("Belly", (4.0, 14.2, 1.0), (3.9, 15.6, .2), (.6, .3), 15, WARM); area("Gap", (-1.30, 10.6, 4.6), (-1.66, 12.8, 2.9), (.4, .8), 95, (1.0, .82, .60), spread=80)
    area("RampTop", (4.6, 9.4, 4.4), (5.9, 12.8, .9), (1.6, .8), 285, (.80, .87, 1.0), spread=70, only_set="Ramp"); area("RightCase", (4.4, 2.0, 3.4), (3.4, 4.2, .4), (1.2, 1.2), 14, (.80, .90, 1.0), spread=90)
    area("FarFloor", (3.4, 8.6, 7.2), (3.4, 8.8, 0), (5, 3), 215, (.60, .82, 1.0), spread=75)
    for n, (x, w, e, c) in enumerate(((1120, .13, 5.2, (.46, .72, 1.0)), (1206, .10, 2.6, (.46, .72, 1.0)), (1346, .18, 2.8, (1.0, .68, .38)), (1530, .20, 1.9, (.54, .77, 1.0)))):
        q = on_y(x, 600, 12.4); area(f"Streak{n}", (q[0], 12.4, 1.25), (q[0] * .30, -2.0, 0), (w, 1.5), .8 * e, c, spread=60)     # the lamps' long reflections on the floor
    area("WallWash", (.9, 18.0, 3.2), (1.7, 22.6, 1.4), (1.6, 1.2), 16, (.93, .98, 1.0), spread=100)
    # lamps that reach only the set: they give back what his own lamps lost when they were narrowed (measure.py)
    S = dict(only_set=True)
    # the floor was darkened to ground him; this gives him back the light it used to throw up at him, and touches nothing else
    area("FloorBounce", (-1.8, -.1, .05), (0, -.05, 1.7), (2.0, 1.6), 10, (1.0, .92, .82), only_set="him")
    area("BenchFill", (-2.3, .3, 2.3), (-1.45, 3.5, .6), (1.8, 1.2), 84, (.74, .89, 1.0), spread=120, **S)
    area("FloorLeft", (-2.0, -.8, 2.6), (-1.45, .7, 0), (.9, .6), 38, (1.0, .80, .60), spread=66, **S)
    area("FarWall", (-.3, 18.4, 2.8), (-.4, 24.2, 1.2), (2.2, 1.0), 130, (.93, .96, 1.0), spread=130, **S)
    area("MidFill", (.8, 8.6, 3.4), (1.4, 14.6, .6), (2.0, 1.0), 44, (.90, .96, 1.0), spread=90, only_set="Right")
    area("HeadWall", (.5, 19.0, 5.2), on_y(900, 105, 22.6), (1.0, .8), 48, (1.0, .86, .66), spread=50, **S)
    area("WarmCrates", (3.6, 12.6, 1.9), (3.9, 13.2, .2), (.8, .3), 24, (1.0, .80, .56), spread=130, **S)
    area("ShipEdge", (2.9, 14.3, 7.4), (4.0, 17.0, 4.1), (6, .8), 160, (.68, .81, 1.0), spread=110, only_set="Ship")
    area("ShipLow", (-.4, 11.2, 1.3), (2.9, 17.2, 1.9), (2.0, .8), 21, (.86, .93, 1.0), spread=80, only_set="Ship"); area("ShipAft", (7.8, 8.6, 5.4), (7.4, 13.6, 3.2), (2.5, 1.0), 46, (.74, .86, 1.0), spread=90, only_set="Ship")
    area("RackDeep", (-2.0, 4.6, 5.2), (-3.2, 8.2, 3.6), (1.4, .8), 30, (.78, .89, 1.0), spread=130, **S); area("RailFill", (-1.6, 2.4, 2.9), (-2.1, 4.9, 1.6), (1.2, .5), 22, (.86, .93, 1.0), spread=130, **S)
    area("BayIn", (7.6, 14.4, 3.3), (8.0, 15.8, 2.2), (.8, .5), 70, (.78, .96, .94), spread=150, only_set="Ship")
    area("TopPanels", (6.9, 8.4, 4.8), (6.7, 12.9, 6.6), (3.6, 1.0), 215, (.60, .77, 1.0), spread=90, only_set="Gantry")
    area("Bracket", on_y(662, 118, 8.3), on_y(660, 200, 8.9), (.30, .12), .6, (.74, .88, 1.0), spread=140, **S)
    area("ShipRim", (4.6, 20.0, 8.2), (4.6, 16.6, 4.2), (9, .8), 400, (.62, .80, 1.0), spread=130); area("Glint", (.35, 1.9, 2.5), (-1.2, 3.7, .6), (.22, .22), 9, (1.0, .74, .46), spread=90)
    area("BayDown", (6.05, 13.55, 2.75), (5.8, 12.5, .9), (1.3, .4), 12, (.62, .87, 1.0), spread=120, only_set="Ramp"); area("Gantry", (4.0, 9.6, 3.4), (3.6, 12.6, 5.4), (1.6, .8), 50, (.70, .85, 1.0), spread=90)


def build():
    global root
    t0 = time.time(); bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.preferences.addon_enable(module="io_scene_fbx")
    py = os.environ.get("SGT_PYIMG")
    if not os.path.exists(os.path.join(kit.TEX, "labels.png")):
        subprocess.run([py, os.path.join(HERE, "labels.py")], check=True)
    miss = [k for k, f in [*((k, k) for k in LY.PAINT), ("hull", "hull"), ("floor", "floor.out")] if not os.path.exists(os.path.join(kit.TEX, f + "_base.png"))]
    if miss:
        subprocess.run([py, os.path.join(HERE, "textures.py"), "--only", ",".join(miss)], check=True)
    root = bpy.data.collections.new("Set"); bpy.context.scene.collection.children.link(root)
    floor(); left(); portal(); overhead(); ship(); right(); lights()
    tris = sum(len(o.data.loop_triangles) or sum(len(p.vertices) - 2 for p in o.data.polygons) for o in root.all_objects if o.type == "MESH")
    os.makedirs(os.path.dirname(OUT), exist_ok=True); bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
    print(f"[set] {len(root.all_objects)} objects, {tris} triangles, {time.time() - t0:.1f} s -> {OUT}", flush=True)


if __name__ == "__main__":
    try:
        build(); rc = 0
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
