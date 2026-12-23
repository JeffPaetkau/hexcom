"""The arms' armour, laid out from the drawing (2026-12-22; armour.md section 15): shoulder caps, upper-arm plates with their
box, cloth wraps, elbow caps and forearm guards, on plate_kit. The upper arms' corners are typed in as read off
ref/crop_arm_left_viewerright.png and crop_arm_right_viewerleft.png scaled to 1500 high, with a depth in mm toward the hero
camera from the shoulder joint; plate_kit.hero_views carries them onto the arm as the hero pose holds it. The elbows and
forearms are laid out in the limb's own coordinates (mm along it, degrees round it from the side the camera sees). Every plate
is rigid on one bone. **They depend on hero_pose.json**: after a new pose rebuild the armour. Move things here.
"""
import math

import numpy as np

import common as C
import gear_common as G
import carrier_kit as K
import plate_kit as PK
import armour_paint as AP

# where the shoulder and elbow joints lay (crop pixels, depth mm) in the pose the corners were read against
AUTHORED = {"L": ((183.1, 214.6, 0.0), (358.8, 818.8, 196.8)), "R": ((520.5, 71.1, 0.0), (202.3, 722.5, 52.1))}
# the drawn plates stand further out on his left and further in on his right than our arms (the drawn shoulders are not our
# body's): each stack is moved onto the arm by this much (crop pixels at 1500 high; 2.2 px = 1 mm)
SHIFT = {"L": (-34.0, 0.0, 0.0), "R": (-60.0, 0.0, 0.0)}


TURN = {"L": 0.0, "R": 16.0}         # deg: each stack turned round the arm, away from the camera, off the drawn place


def view(views, side):
    v = dict(views[side, "upperarm01"])
    ends = v.pop("ends")
    ax = C.bone_mm(f"lowerarm01.{side}") - C.bone_mm(f"upperarm01.{side}")
    n, rt = np.asarray(v["rows"])[2], np.asarray(v["rows"])[0]
    out = rt if side == "L" else -rt                          # the picture's outer side of this arm
    sg = 1.0 if np.cross(ax, n) @ out > 0 else -1.0
    return PK.View(shift=SHIFT[side], limb=AUTHORED[side] + ends, turn=sg * TURN[side], axis=ax, **v)


def lit(M):
    """His right side's paint, dustier and paler, as the drawing has it."""
    return {**M, **{k[:-2]: m for k, m in M.items() if k.endswith("_r")}}


def under(coll, side):
    return [G.objects_bvh([o for o in coll.objects if o.name.startswith(f"Pauldron.{side}.Tier2.") and o.name.endswith((".Plate", ".Rail", ".Over"))])]


def bolt(F, name, uv, r, h, mat, socket=True, on_top=True, lift=0.0):
    M = F.frame(float(uv[0]), float(uv[1]), lift, on_top=on_top)
    prof = [(r, -0.8), (r, 0.55 * h), (0.82 * r, h), (0.6 * r, h)] if socket else [(r, -0.8), (r, 0.3 * h), (0.8 * r, 0.8 * h), (0.45 * r, h)]
    return PK.lathe(name, F.coll, prof, M, mat, socket=(0.45 * r, 0.6 * h) if socket else None)


CAP_L = [   # rows from the neck side down; columns from the front edge over the face to the hidden back edge
    [(221, 100, 34), (233, 69, 15), (250, 43, -8), (274, 35, -36), (291, 44, -63), (297, 64, -86)],
    [(228, 134, 52), (272, 98, 38), (323, 65, 9), (357, 58, -28), (365, 79, -63), (357, 103, -88)],
    [(244, 172, 65), (299, 143, 57), (356, 117, 38), (418, 124, -7), (426, 143, -49), (409, 162, -82)],
    [(264, 229, 85), (320, 210, 79), (376, 195, 61), (461, 198, 7), (466, 212, -40), (443, 225, -74)],
    [(286, 299, 108), (336, 284, 104), (393, 274, 87), (485, 301, 24), (488, 312, -26), (464, 322, -63)],
    [(323, 356, 120), (360, 352, 119), (398, 348, 104), (494, 370, 44), (494, 377, -10), (470, 383, -49)],
    [(354, 426, 125), (376, 430, 125), (403, 431, 114), (484, 446, 57), (483, 451, 3), (460, 453, -34)],
]
CAP_Z = lambda q: np.array([384.0, 206.0]) + (np.array(q, float) - [384.0, 206.0]) * 0.95      # noqa: E731  (what lies on it, scaled with it)
ARM_L = [
    [(286, 430, 140), (323, 402, 132), (412, 418, 106), (486, 444, 48), (480, 454, -8)],
    [(318, 528, 164), (357, 524, 157), (448, 542, 130), (510, 558, 72), (502, 566, 14)],
    [(362, 676, 196), (396, 684, 190), (478, 706, 162), (533, 732, 102), (524, 736, 44)],
]
CAP_R = [
    [(503, 66, 74), (490, 60, 52), (472, 58, 18), (458, 64, -24), (452, 82, -64)],
    [(468, 140, 78), (404, 122, 46), (386, 120, 6), (376, 128, -40), (380, 146, -84)],
    [(424, 206, 82), (345, 188, 50), (324, 188, 6), (320, 198, -44), (328, 216, -90)],
    [(360, 288, 96), (304, 282, 66), (286, 283, 20), (285, 292, -30), (296, 304, -76)],
    [(296, 390, 122), (274, 378, 102), (262, 376, 56), (262, 382, 6), (272, 392, -40)],
]
ARM_R = [
    [(368, 354, 94), (340, 340, 78), (320, 342, 38), (314, 350, -10)],
    [(320, 444, 102), (272, 436, 80), (254, 440, 36), (252, 448, -14)],
    [(245, 556, 114), (200, 552, 92), (182, 566, 48), (184, 574, -2)],
]


def build_left(coll, M, trees, info, views):
    V = view(views, "L")
    sh, el = C.bone_mm("upperarm01.L"), C.bone_mm("lowerarm01.L")
    fields = []
    # ---- the upper-arm plate (first: the cap laps over it)
    F, info["ArmL"] = PK.fitted(ARM_L, coll, "ArmL", (sh + el) / 2, trees, 5.5, view=V, pull={0: (4.0, 1.0)}, crisp_u={1: 1.0, 2: 0.6, 3: 1.0})
    n = "Pauldron.L.Tier2"
    U, W = F.us[-1], F.vs[-1]
    F.plate(f"{n}.Liner", K.rect(7, U - 7, 10, W - 8), 2.6, M["liner"], chamfer=(1, 1), under=2.6, gap=-4.7, crease=False)
    F.H[:] = 0
    u1 = F.un[1]
    F.plate(f"{n}.Plate", [(u1 - 4, 0), (U - 12, 0), (U, 14), (U, W - 12), (U - 10, W), (u1 + 2, W), (u1 - 4, W - 6)], 6.0, M["plate"],
            chamfer=(3.4, 3.0), under=8.0, corner=2.0, crease_wear=lambda ln: 0.6 if abs(ln[0][0] - F.un[3]) < 1 else 5.0)
    strip = [(4, 6), (10, 0), (u1 - 7, 0), (u1 + 3, 8), (u1 + 3, W - 16), (u1 - 9, W + 5), (10, W + 1), (0, W - 22), (0, 12)]
    c = 0.5 * u1 - 2
    cuts = [(K.rect(c - 4.0, c + 4.0, 15 + 9.0 * k, 20 + 9.0 * k), 2.6) for k in range(4)]
    cuts += [(PK.slot((c + 1, 74), 40, 3.6, 0), 1.8), (PK.disc((c + 1, W - 23), 4.8), 3.0)]
    F.plate(f"{n}.Rail", strip, 5.0, M["tan"], chamfer=(2.4, 2.4), corner=2.0, under=9.0, cuts=cuts, rim=(4.2, 0.7), on_top=False, gap=3.4)
    bolt(F, f"{n}.Bolt.1", (c + 5, W - 10), 2.3, 1.4, M["steel"])
    # ---- the box on its back half, on a bracket
    b = F.uv([(456, 474), (474, 566)])
    u0, v0, v1 = b[:, 0].mean() - 2, b[0, 1] + 3, b[1, 1]
    F.plate(f"{n}.Bracket", [(u0 - 17, v0 + 10), (u0 + 4, v0 + 3), (u0 + 4, v1 - 6), (u0 - 9, v1 - 8)], 3.0, M["tan"], chamfer=(1.2, 1.2), corner=1.5)
    bolt(F, f"{n}.Bolt.2", (u0 - 8, v0 + 17), 2.6, 1.6, M["steel"])
    F.plate(f"{n}.BoxBase", K.rect(u0 + 1, u0 + 41, v0 + 1, v1 - 1), 9.0, M["dark"], chamfer=(1, 1), flat=True, crease=False)
    F.plate(f"{n}.Box", K.rect(u0 - 1, u0 + 43, v0 - 2, v1 + 2), 8.0, M["plate"], chamfer=(3.0, 3.0), corner=2.5, flat=True, crease=False)
    fields.append(F)
    # ---- the shoulder cap
    F, info["CapL"] = PK.fitted(CAP_L, coll, "CapL", sh, trees + under(coll, "L"), 5.0, view=V, pull={0: (2.5, 1.0), 1: (9.0, 0.6)}, crisp_u={2: np.array([0, .3, .7, 1, 1, 1, 1.0]), 3: np.array([0, .2, .6, .9, 1, 1, 1.0])},
                      crisp_v={4: np.array([1, 1, 1, .8, .4, .2]), 5: np.array([0, 0, 0, .4, .4, .3])})
    n = "Pauldron.L.Tier1"
    U, W = F.us[-1], F.vs[-1]
    v4 = F.vn[4]
    F.plate(f"{n}.Liner", [(9, 12), (U - 9, 12), (U - 9, W - 10), (F.un[1] - 4, W - 10), (9, v4 - 6)], 2.6, M["liner"], chamfer=(1, 1), under=2.6, gap=-4.7, crease=False)
    F.H[:] = 0
    out = [(0, 8), (6, 0), (U - 14, 0), (U, 16), (U, W - 16), (U - 12, W), (F.un[1] * 0.75, W), (0, v4 + 3)]
    q = F.uv(CAP_Z([(292, 232), (320, 236)]))
    F.plate(f"{n}.Shell", out, 7.0, M["plate"], chamfer=(4.4, 3.8), corner=3.0, under=9.0, crease_wear=lambda ln: 0.6 if abs(ln[0][0] - ln[1][0]) < 1 and abs(ln[0][0] - F.un[3]) < 1 else 5.0,
            cuts=[(PK.slot(q[0] + (7, 0), 9, 4.4, 70), 2.6)])
    # its lower band is a plate of its own, lapped on along the drawn crease and cut round the emblem's foot
    hem = [(9, v4 + 9), (F.un[1] * 0.9, v4 + 1), (F.un[1] * 1.7, v4 + 5), (62, v4 + 21), (68, v4 + 25), (108, v4 + 26), (130, v4 + 20), (U - 5, v4 + 17), (U - 5, W - 19), (U - 16, W - 4.5), (F.un[1] * 0.85, W - 4.5)]
    F.plate(f"{n}.Hem", hem, 3.0, M["plate"], chamfer=(2.8, 2.5), corner=1.5, crease_wear=lambda ln: 0.6 if abs(ln[0][0] - F.un[3]) < 1 else 3.0, cuts=[(PK.disc(F.uv(CAP_Z([(437, 344)]))[0], 2.4), 1.6)])
    # the emblem: a shield-shaped inset (pointed low at the outside) in a thin raised frame with a deep dark line round it, and in it
    # four blades meeting off the middle, tapered to their tips. Corners read off reference_full.png at 24 x: e() takes them there
    e = lambda q: F.uv(CAP_Z(np.array(q, float) * 0.1978 + [290.6, 70.3]))      # noqa: E731
    pn = K.round_poly(e([(345, 345), (400, 250), (600, 300), (725, 400), (795, 560), (884, 1000), (892, 1130), (858, 1184), (700, 1112), (590, 1050), (510, 920), (460, 780), (390, 520)]), 5.0)
    F.plate(f"{n}.Flange", grown(pn, 9.0), 0.9, M["tan"], chamfer=(0.8, 0.7), corner=2.0, crease=False)
    F.plate(f"{n}.Frame", grown(pn, 4.4), 2.4, M["frame"], chamfer=(1.6, 1.4), crease=False, crease_wear=6.0)
    F.plate(f"{n}.Gasket", grown(pn, 2.6), 0.5, M["line"], chamfer=(0.4, 0.4), crease=False)
    F.plate(f"{n}.Panel", pn, 1.6, M["emblem"], chamfer=(1.0, 0.9), crease=False)
    for k, q in enumerate(([(468, 456), (560, 552), (652, 660), (674, 742), (640, 745), (612, 690), (532, 570)],
                           [(636, 498), (662, 478), (698, 480), (714, 504), (704, 590), (688, 664), (668, 676), (650, 620)],
                           [(652, 748), (640, 790), (604, 896), (562, 928), (588, 838), (622, 752)],
                           [(672, 742), (712, 750), (764, 792), (780, 862), (744, 838), (704, 790)],
                           [(664, 802), (704, 852), (746, 878), (776, 896), (770, 960), (754, 1030), (734, 1000), (708, 910)])):
        F.plate(f"{n}.Mark.{k + 1}", grown((e(q) - e([(655, 735)])) * 1.10 + e([(655, 735)]), 0.55), 0.45, M["mark"], chamfer=(0.25, 0.25), step=1.0, spacing=2.2, crease=False, raster=False)
    a = F.uv(CAP_Z([(287, 150), (317, 148)]))
    F.plate(f"{n}.Washer", PK.disc(a[0], 8.0), 1.3, M["tan"], chamfer=(1.0, 0.9), crease=False)
    bolt(F, f"{n}.Bolt.1", a[0], 5.0, 2.0, M["dark"])
    bolt(F, f"{n}.Bolt.3", (a[1][0] - 4, a[1][1] + 11), 2.0, 1.2, M["tan"], socket=False)
    bolt(F, f"{n}.Bolt.4", (F.un[1] * 0.95, v4 + 14), 2.4, 1.4, M["dark"])
    bolt(F, f"{n}.Bolt.5", (F.un[1] * 1.05, W - 13), 2.4, 1.4, M["dark"])
    bolt(F, f"{n}.Bolt.2", a[1], 2.6, 1.6, M["steel"], socket=False)
    fields.append(F)
    return fields


# his right shoulder and upper arm, wrapped on the arm itself: rows down the arm from over the shoulder (mm from the joint along
# the arm, or minus the degrees it tips up over the shoulder's top), columns round it (degrees from the side the camera sees,
# + toward the picture's outside), each with how far the plate stands off the sleeve there (mm)
WRAP_CAP_R = [(-46.0, ((42, 2), (66, 6), (88, 9), (110, 7), (132, 4))), (-24.0, ((44, 2), (69, 8), (90, 12), (112, 10), (135, 4))),
              (2.0, ((46, 2), (71, 10), (92, 14), (114, 11), (137, 4))), (36.0, ((50, 2), (74, 11), (94, 15), (115, 12), (137, 4))),
              (70.0, ((57, 3), (78, 13), (96, 17), (116, 14), (135, 6))), (98.0, ((67, 7), (83, 16), (98, 20), (114, 17), (129, 10)))]
WRAP_ARM_R = [(82.0, ((57, 2), (76, 8), (95, 10), (114, 7), (131, 3))), (140.0, ((58, 2), (77, 10), (96, 12), (114, 8), (131, 3))), (232.0, ((60, 2), (79, 11), (97, 13), (114, 9), (129, 4)))]


def wrapped(tab, trees, side, views, coll, name, centre, **kw):
    """A cage laid on the sleeve: every corner of `tab` at its own stand-off from the outermost cloth on its ray."""
    from mathutils import Vector
    sh, el = C.bone_mm(f"upperarm01.{side}"), C.bone_mm(f"lowerarm01.{side}")
    d = G.unit(el - sh)
    R = np.asarray(views[side, "upperarm01"]["rows"])
    e0 = G.unit(R[2] - d * (R[2] @ d))
    e1 = np.cross(d, e0)
    e1 = e1 if e1 @ (R[0] if side == "L" else -R[0]) > 0 else -e1

    def out(c, dv):
        r = 0.0
        for tr in trees:
            t = 0.0
            for _ in range(8):
                h = tr.ray_cast(Vector(c + dv * (t + 0.05)), Vector(dv), 150.0 - t)
                if h[0] is None:
                    break
                t += 0.05 + h[3]
                r = max(r, t)
        return r
    rows = []
    for s, cols in tab:
        q = []
        for p, h in cols:
            a = math.radians(p)
            rad = math.cos(a) * e0 + math.sin(a) * e1
            c = sh + d * max(s, 0.0)
            dv = rad if s >= 0 else G.unit(math.cos(math.radians(-s)) * rad - math.sin(math.radians(-s)) * d)
            r = np.mean([out(c + rad * 0.0, G.unit(dv + 0.05 * w)) for w in (e0, -e0, e1, -e1, d, -d)])
            q.append(c + dv * (max(r, 40.0) + h))
        rows.append(q)
    return PK.cage_field(np.array(rows), coll, name, centre, **kw)


def build_right(coll, M, trees, info, views, over=()):
    """His right shoulder: a thick bevelled shell that wraps the deltoid from the strap to the upper arm, close to the sleeve, a
    second plate on its outer face, and under its lip the upper-arm plate with its rail (the same thickness, tucked in)."""
    M = lit(M)
    V = view(views, "R")
    sh, el = C.bone_mm("upperarm01.R"), C.bone_mm("lowerarm01.R")
    near = trees[1:]                                             # the cloth as the hero pose holds it
    F = wrapped(WRAP_ARM_R, near, "R", views, coll, "ArmR", (sh + el) / 2, crisp_u={1: 1.0, 2: 0.3, 3: 0.6})
    F.view = V
    n = "Pauldron.R.Tier2"
    U, W = F.us[-1], F.vs[-1]
    u1 = F.un[1]
    F.plate(f"{n}.Shell", [(0, 4), (4, 0), (U - 12, 0), (U, 14), (U, W - 14), (U - 12, W), (5, W), (0, W - 9)], 8.0, M["plate2"], chamfer=(4.4, 4.2), corner=2.0, under=10.0,
            cuts=[(PK.slot((0.52 * u1, W * 0.40), 46, 4.6, 0), 2.6), (PK.slot((0.52 * u1, W * 0.80), 12, 4.6, 0), 2.6)])
    bolt(F, f"{n}.Bolt.1", (0.52 * u1, W * 0.64), 4.0, 2.2, M["steel"])
    bolt(F, f"{n}.Bolt.2", (0.52 * u1, W - 12), 3.4, 2.0, M["steel"])
    seat(F, f"{n}.Seat", [(u1 + 5, 34), (U - 18, 34), (U - 18, W - 20), (u1 + 5, W - 20)], M)
    F.plate(f"{n}.Over", [(u1 + 5, 34), (U - 18, 34), (U - 18, W - 20), (u1 + 5, W - 20)], 5.0, M["plate2"], chamfer=(3.4, 3.4), corner=5.0)
    fields = [F]
    F = wrapped(WRAP_CAP_R, near + list(over), "R", views, coll, "CapR", sh + (el - sh) * 0.08, crisp_u={1: np.array([.3, .8, 1, 1, 1, 1.0]), 2: np.array([0, 0, 0, .2, .6, .8])},
                crisp_v={4: np.array([1, 1, .9, .6, .3])})
    F.view = V
    n = "Pauldron.R.Tier1"
    U, W = F.us[-1], F.vs[-1]
    u1 = F.un[1]
    F.plate(f"{n}.Shell", [(0, 9), (7, 0), (U - 14, 0), (U, 16), (U, W - 18), (U - 14, W), (u1 * 0.55, W), (0, W - 24)], 9.0, M["plate"], chamfer=(5.0, 4.8), corner=2.5, under=11.0,
            cuts=[(PK.slot((0.60 * u1, 0.24 * W), 15, 5.0, 8), 2.8), (PK.disc((0.55 * u1, 0.35 * W), 2.6), 2.8), (PK.slot((0.62 * u1, 0.66 * W), 9, 5.0, 8), 2.8)])
    bolt(F, f"{n}.Bolt.1", (0.60 * u1, 0.57 * W), 5.0, 2.6, M["steel"])
    bolt(F, f"{n}.Bolt.2", (0.52 * u1, 0.45 * W), 2.8, 1.8, M["steel"], socket=False)
    v0, v1 = 0.20 * W, 0.80 * W
    ov = [(u1 + 6, v0 + 6), (u1 + 14, v0), (U - 20, v0), (U - 20, v1), (u1 + 12, v1), (u1 + 6, v1 - 6)]
    seat(F, f"{n}.Seat", ov, M)
    F.plate(f"{n}.Over", ov, 6.0, M["plate"], chamfer=(4.0, 4.0), corner=2.5)
    fields.append(F)
    return fields


def grown(P, mm):
    """A polygon moved outward by mm."""
    P = np.asarray(P, float)
    P = P if K.area(P) > 0 else P[::-1]
    out = []
    for i in range(len(P)):
        a, b, c = P[i - 1], P[i], P[(i + 1) % len(P)]
        n1, n2 = G.unit(np.array([(b - a)[1], -(b - a)[0]])), G.unit(np.array([(c - b)[1], -(c - b)[0]]))
        m = G.unit(n1 + n2)
        out.append(b + m * mm / max(m @ n1, 0.4))
    return np.array(out)


def seat(F, name, outline, M, mm=2.2):
    """The dark line round a plate that lies on another: a thin bed showing past its edge."""
    return F.plate(name, grown(outline, mm), 0.5, M["line"], chamfer=(0.3, 0.3), corner=2.0, crease=False)


def load_clothing(rig):
    """gear_common.load_clothing, with SGT_SHIRT_TAG=shirt_dev reading the shirt in progress."""
    import os
    out = {}
    for p in G.CLOTHING:
        tag = os.environ.get("SGT_SHIRT_TAG", "shirt") if p == "shirt" else p
        if os.path.exists(os.path.join(C.PARTS_DIR, f"{tag}.blend")):
            out[p] = C.load_part(tag, rig)
    return out


def strap_trees(rig):
    """The carrier's right shoulder strap in the hero pose, in the right upper arm's rest space: what the cap must lie over."""
    import os
    import bpy
    if not os.path.exists(os.path.join(C.PARTS_DIR, "carrier.blend")):
        return []
    c = C.load_part("carrier", rig)
    obs = [o for o in c.all_objects if o.type == "MESH" and o.name.startswith("Carrier.Strap.R")]
    out = sleeve_trees(rig, obs, "upperarm01.R")[1:] if obs else []
    for o in list(c.all_objects):
        _seen.pop(o.name, None)
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.collections.remove(c)
    return out


_seen = {}


def both_poses(rig, obs):
    """[(rest vertices, posed vertices, faces as an n x 4 array)] of the clothing, evaluated once per run."""
    new = [o for o in obs if o.name not in _seen]
    if new:
        rest = [C.evaluated_world_mm(o, disable=()) for o in new]
        C.apply_hero_pose(rig)
        for o, (V, F) in zip(new, rest):
            P, F2 = C.evaluated_world_mm(o, disable=())
            _seen[o.name] = (V, P, np.array([tuple(f) if len(f) == 4 else tuple(f) + (f[-1],) for f in F if len(f) in (3, 4)]))
        C.rest_pose(rig)
    return [_seen[o.name] for o in obs]


def sleeve_trees(rig, shirt, weights, side=None, inner=192.0):
    """Clothing at rest and in the hero pose, both in the rest space of a piece bound with one weight set {bone: share}: what
    it must clear. side: only that arm's part of it (rest |x| beyond `inner`)."""
    weights = {weights: 1.0} if isinstance(weights, str) else weights
    obs = [o for o in shirt if o.type == "MESH" and not o.name.endswith("Gaiter")]
    sg = {"L": 1.0, "R": -1.0, None: 0.0}[side]
    data = both_poses(rig, obs)
    C.apply_hero_pose(rig)
    B = PK.bone_mats(rig, list(weights))
    C.rest_pose(rig)
    Bi = np.linalg.inv(sum(w * B[b] for b, w in weights.items()))
    out = []
    for k in (0, 1):
        Vs, Fs, n = [], [], 0
        for d in data:
            V, F = d[k], d[2]
            if sg:
                F = F[(d[0][F, 0] * sg > inner).all(1)]
            Vs.append(V @ Bi[:3, :3].T + Bi[:3, 3] if k else V)
            Fs.append(F + n)
            n += len(V)
        F = np.concatenate(Fs)
        if len(F):
            out.append(C.bvh_from(np.concatenate(Vs), [tuple(f) if f[3] != f[2] else tuple(f[:3]) for f in F.tolist()]))
    return out


def build_upper(coll, M, rig, shirt, views, straps=()):
    """Both upper arms' plates; [(object, bone)] all rigid on upperarm01."""
    out, info = [], {}
    for side, fn in (("L", build_left), ("R", build_right)):
        before = set(coll.objects)
        kw = {} if side == "L" else {"over": straps}
        fs = fn(coll, M, sleeve_trees(rig, shirt, f"upperarm01.{side}", side), info, views, **kw)
        for F in fs:
            F.cavity()
        new = [o for o in coll.objects if o not in before]
        for o in new:                                        # every corner knows its pixel in the drawing
            V = np.array([tuple(v.co) for v in o.data.vertices]) * 1000.0
            AP.set_uv(o, AP.to_uv(side, fs[0].view.px(V)[:, :2]))
        out += [(o, f"upperarm01.{side}") for o in new]
    return out, info


def apply_weights(ob, rig, names, W):
    """Skin weights given per vertex (n x len(names)) and the rig's Armature modifier first."""
    import bpy
    for g in list(ob.vertex_groups):
        ob.vertex_groups.remove(g)
    W = np.round(W / np.maximum(W.sum(1, keepdims=True), 1e-9), 3)
    for j, nm in enumerate(names):
        col = W[:, j]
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
    ob["sgt_bind"] = "smooth"


class Around:
    """A closed carrier_kit.Field round a stretch of the arm, on the clothed surface: u = mm round it (0 at the column where
    the closing seam should NOT be, + toward the front), v = mm down the arm."""

    def __init__(self, under, a, d, e0, e1, s0, s1, coll, name, th_seam, g=1.6, off=0.3, taut=0.6, sm=2.0):
        nth = 96
        ths = np.linspace(-math.pi, math.pi, nth, endpoint=False)
        ss_ = np.arange(s0 - 6, s1 + 6.1, 4.0)
        R = np.array([[G.limb_radius(under, a, d, e0, e1, s, t, 200.0, True)[0] for t in ths] for s in ss_])
        R = G.fill_nan(R)
        for j in range(len(ss_)):                          # taut: most of the way to the section's hull
            Q = np.column_stack([R[j] * np.cos(ths), R[j] * np.sin(ths)])
            H = C.hull2d(Q)
            E = np.roll(H, -1, axis=0) - H
            for i, t in enumerate(ths):
                dd = np.array([math.cos(t), math.sin(t)])
                den = dd[0] * E[:, 1] - dd[1] * E[:, 0]
                with np.errstate(divide="ignore", invalid="ignore"):
                    k = (H[:, 0] * E[:, 1] - H[:, 1] * E[:, 0]) / den
                    w = (H[:, 0] * dd[1] - H[:, 1] * dd[0]) / den
                ok = (k > 0) & (w > -1e-6) & (w < 1 + 1e-6)
                if ok.any():
                    R[j, i] += taut * (k[ok].min() - R[j, i])
        import shirt_sleeves as SS
        R = SS.smooth_grid(R, sm, 1.5)
        self.r = float(R.mean())
        us = np.arange(-math.pi * self.r - g, math.pi * self.r + 2 * g, g)
        vs = np.arange(0, s1 - s0 + g, g)
        th = us / self.r + th_seam + math.pi
        th = (th + math.pi) % (2 * math.pi) - math.pi
        fi = (th + math.pi) / (2 * math.pi) * nth
        fj = (vs + s0 - ss_[0]) / 4.0
        i0, j0 = np.floor(fi).astype(int) % nth, np.clip(np.floor(fj).astype(int), 0, len(ss_) - 2)
        a_, b_ = (fi - np.floor(fi))[None], (fj - j0)[:, None]
        i1 = (i0 + 1) % nth
        Rf = (R[j0][:, i0] * (1 - a_) + R[j0][:, i1] * a_) * (1 - b_) + (R[j0 + 1][:, i0] * (1 - a_) + R[j0 + 1][:, i1] * a_) * b_ + off
        D = np.cos(th)[:, None] * e0 + np.sin(th)[:, None] * e1
        S = np.asarray(a, float) + (vs + s0)[:, None, None] * d + D[None] * Rf[..., None]
        N = np.cross(np.gradient(S, axis=1), np.gradient(S, axis=0))
        N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
        if float((N * D[None]).sum()) < 0:
            N = -N
        self.F = PK.PlateField(us, vs, S, N, coll, name)
        self.half = math.pi * self.r


def folds2(lines):
    """hfun of cloth ridges along lines ((u0, v0), (u1, v1), height, half width)."""
    def f(a, b):
        h = np.zeros(len(a))
        for (u0, v0), (u1, v1), hh, w in lines:
            d = np.array([u1 - u0, v1 - v0])
            L = np.linalg.norm(d)
            q = ((a - u0) * d[0] + (b - v0) * d[1]) / L
            n = (-(a - u0) * d[1] + (b - v0) * d[0]) / L + 2.0 * np.sin(q / 9.0 + u0)
            e = np.clip((q + 0.1 * L) / (0.35 * L), 0, 1) * np.clip((1.1 * L - q) / (0.35 * L), 0, 1)
            k = np.abs(n) / w
            h += hh * e * (np.exp(-1.3 * k ** 1.5) - 0.3 * np.exp(-0.5 * ((k - 2.0) / 0.6) ** 2))
        return h
    return f


WRAP_S = {"L": (174.0, 270.0), "R": (184.0, 268.0)}


def build_wraps(coll, M, under):
    """The olive cloth wrap round each upper arm, under the plates: a wide band, hemmed, its end lapped over itself, creased."""
    out = []
    for side in ("L", "R"):
        gh, el = C.bone_mm(f"upperarm01.{side}"), C.bone_mm(f"lowerarm01.{side}")
        d, f, l = G.limb_frame(gh, el, side)
        s0, s1 = WRAP_S[side]
        A = Around(under, gh, d, l, f, s0, s1, coll, f"Wrap{side}", th_seam=math.radians(-60.0))
        F, h, W = A.F, A.half, s1 - s0
        rng = np.random.default_rng(3 if side == "L" else 8)
        # creases: mostly along the arm and slanting, as drawn, in the visible front half (u = 0 is theta 120 from lateral)
        lines = []
        for k in range(26):
            u0 = -h + 12 + (2 * h - 24) * (k + rng.uniform(0.1, 0.9)) / 26
            v0 = rng.uniform(4, W * 0.45)
            ln = rng.uniform(26, 62)
            sl = rng.uniform(-0.45, 0.45)
            lines.append(((u0, v0), (u0 + sl * ln, min(v0 + ln, W - 5)), rng.uniform(0.9, 2.3), rng.uniform(3.0, 6.0)))
        F.layer(f"Pauldron.{side}.Tier3.Wrap", K.rect(-h, h, 0, W), 2.2, M["wrap"], roll=1.8, tape=9.0, tape_h=0.7, spacing=3.4, drape=0,
                hfun=folds2(lines), noise=0.8, noise_mm=30, under=None, sink=1.2)
        lap = 0.15 * h if side == "L" else 0.05 * h
        F.layer(f"Pauldron.{side}.Tier3.Lap", [(lap, 3), (lap + 62, 1), (lap + 66, W - 4), (lap + 2, W - 2)], 1.8, M["wrap"], roll=1.4, spacing=3.4,
                corner=3.0, noise=0.7, noise_mm=26, drape=1.5)
        F.cavity()
        out += [o[0] for o in F.made]
    return out


def clear_of(obs, tree, side, gap=3.0):
    """The wrap pressed in where the arm, as posed, lies against a pouch: every vertex kept `gap` mm short of the first pouch wall
    on its ray from the arm's axis, eased over the cloth round it. tree: the pouches in the upper arm's rest space."""
    from mathutils import Vector
    gh, el = C.bone_mm(f"upperarm01.{side}"), C.bone_mm(f"lowerarm01.{side}")
    d = G.unit(el - gh)
    worst = 0.0
    for o in obs:
        V = np.array([tuple(v.co) for v in o.data.vertices]) * 1000.0
        ax = gh + ((V - gh) @ d)[:, None] * d
        R = V - ax
        r = np.linalg.norm(R, axis=1)
        push = np.zeros(len(V))
        for i in np.nonzero(r > 30.0)[0]:
            h = tree.ray_cast(Vector(ax[i] + R[i] / r[i] * 25.0), Vector(R[i] / r[i]), 60.0)
            if h[0] is not None:
                push[i] = max(r[i] - (25.0 + h[3] - gap), 0.0)
        push = np.minimum(push, 26.0)
        hit = np.nonzero(push > 0.05)[0]
        if len(hit):
            worst = max(worst, float(push.max()))
            D = np.sqrt(((V[:, None, :] - V[hit][None]) ** 2).sum(2))
            push = np.maximum(push, (push[hit][None] * np.clip(1 - D / 24.0, 0, 1) ** 1.5).max(1))
            V = V - R / np.maximum(r, 1e-6)[:, None] * push[:, None]
            o.data.vertices.foreach_set("co", (V / 1000.0).ravel())
            o.data.update()
    return round(worst, 1)


def pouch_tree(rig, side):
    """The carrier's pouches in the hero pose, in the upper arm's rest space."""
    import os
    import bpy
    if not os.path.exists(os.path.join(C.PARTS_DIR, "carrier.blend")):
        return None
    c = C.load_part("carrier", rig)
    obs = [o for o in c.all_objects if o.type == "MESH" and o.name.startswith("Carrier.Pouch")]
    out = sleeve_trees(rig, obs, f"upperarm01.{side}")[1:] if obs else []
    for o in list(c.all_objects):
        bpy.data.objects.remove(o)
    bpy.data.collections.remove(c)
    return out[0] if out else None


# ---------------------------------------------------------------- elbows and forearms

def around_limb(a, d, e0, e1, rows):
    """Cage rows [(mm along, [(deg from e0 toward e1, radius mm), ...]), ...] as rest points."""
    out = []
    for s, cols in rows:
        out.append([np.asarray(a, float) + d * s + (math.cos(math.radians(p)) * e0 + math.sin(math.radians(p)) * e1) * r for p, r in cols])
    return np.array(out)


GUARD_DEG = (-118.0, -78.0, -40.0, -4.0, 30.0, 70.0, 116.0)      # the shell's columns round the arm
GUARD_ROWS = ((98.0, 55.5), (112.0, 54.0), (150.0, 51.0), (196.0, 46.5), (236.0, 43.0), (258.0, 43.5))     # mm from the elbow, radius (raised where needed)
GUARD_FACE = {"L": 0.0, "R": 0.0}      # deg: turn the whole guard round the arm


def groove(pts, w=1.5):
    """A narrow seam along a line, as a cut's polygon."""
    p = np.asarray(pts, float)
    d = np.gradient(p, axis=0)
    n = np.column_stack([-d[:, 1], d[:, 0]]) / np.linalg.norm(d, axis=1, keepdims=True)
    return np.concatenate([p + n * w / 2, (p - n * w / 2)[::-1]])


def build_guard(side, coll, M, trees, views, info):
    """The forearm guard (2026-12-22, still_16: it had been a stack of faceted boxes): one long smooth shell, a cone from below the
    elbow to the wrist, with thin seams; a grey face let into its outer side; a raised collar round its top, its other end folded
    round the crook and over the shell; a low cuff at the wrist. Rigid on lowerarm01, so no twist can shear it."""
    el, wr = C.bone_mm(f"lowerarm01.{side}"), C.bone_mm(f"wrist.{side}")
    d = G.unit(wr - el)
    n = np.asarray(views[side, "lowerarm01"]["rows"])[2]
    e0 = G.unit(n - d * (n @ d))                                  # the side of the forearm the hero camera sees
    import shirt_sleeves as SS
    arm = SS.Arm(side)
    back = arm.at(np.array([arm.L1 - 10.0]))[2][0]
    e1 = np.cross(d, e0)
    e1 = e1 if e1 @ back > 0 else -e1                             # + toward the point of the elbow
    f = math.radians(GUARD_FACE[side])
    e0, e1 = math.cos(f) * e0 + math.sin(f) * e1, math.cos(f) * e1 - math.sin(f) * e0
    rows = around_limb(el, d, e0, e1, [(s, [(p, r) for p in GUARD_DEG]) for s, r in GUARD_ROWS])
    F, info[f"Guard{side}"] = PK.fitted(rows, coll, f"Guard{side}", 0.5 * (el + wr), trees, 4.0, fillet=6.0)
    N = f"Guard.{side}"
    M = {**lit(M), "plate": lit(M)["tan"]} if side == "R" else M      # the drawn right guard is pale all over
    un, vn = F.un, F.vn
    U = lambda p: float(np.interp(p, GUARD_DEG, un))              # noqa: E731
    W = lambda s: float(np.interp(s, [r[0] for r in GUARD_ROWS], vn))      # noqa: E731
    at = lambda q: np.array([(U(p), W(s)) for p, s in q])         # noqa: E731  (degrees round, mm down) -> field
    soft = dict(crease=False, smooth_outline=False)
    F.plate(f"{N}.Liner", K.rect(U(-112) if side == "L" else U(-66), U(110), W(104), W(252)), 2.6, M["liner"], chamfer=(1, 1), under=2.6, gap=-3.7, crease=False)
    F.H[:] = 0
    shell = at([(-40, 112), (-28, 103), (0, 100), (60, 100), (104, 102), (113, 112), (113, 246), (104, 256), (40, 257), (-28, 256), (-38, 248), (-42, 190)])
    F.plate(f"{N}.Shell", shell, 4.6, M["guard"], chamfer=(1.8, 1.6), corner=6.0, under=6.0, spacing=4.0,
            cuts=[(groove(at([(-14, 142), (-17, 176), (-21, 210)])), 1.3), (groove(at([(12, 126), (8, 160), (3, 196), (-1, 224)])), 1.5),
                  (groove(at([(-39, 226), (-24, 224), (-1, 224)])), 1.1)], **soft)
    # the grey face, let in flush along the long seam
    face = at([(17, 132), (44, 128), (84, 130), (100, 138), (104, 204), (92, 218), (50, 224), (5, 222), (7, 200)])
    F.plate(f"{N}.Panel", face, 0.9, M["plate"], chamfer=(0.9, 0.8), corner=7.0, spacing=4.0, cuts=[(groove(at([(38, 158), (30, 178)]), 1.3), 0.7), (groove(at([(46, 160), (40, 174)]), 1.3), 0.7)], **soft)
    # the collar round the top, and its other end folded over from the crook
    F.plate(f"{N}.Collar", at([(4, 99), (60, 98.6), (108, 100), (115, 108), (114, 122), (98, 125), (60, 122), (28, 120), (15, 121), (6, 113)]), 2.6, M["tan"],
            chamfer=(1.9, 1.7), corner=5.0, spacing=4.0, cuts=[(groove(at([(62, 101), (60, 120)]), 1.2), 0.9)], **soft)
    F.plate(f"{N}.Fold", at([(-117, 96), (-70, 92), (-30, 92), (-9, 97), (-7, 103), (-20, 124), (-28, 129), (-44, 127), (-80, 123), (-117, 128)]), 4.0, M["tan"],
            chamfer=(1.9, 1.7), corner=5.0, under=5.6, drape=5.0, gap=0.4, spacing=4.0, cuts=[(at([(-38, 101), (-23, 100), (-30, 115), (-40, 114)]), 0.7)], **soft)
    # the cuff at the wrist: the band on the crook side, the rest of it on the shell, a small tag and a grey bracket on that
    F.plate(f"{N}.Band", at([(-117, 226), (-62, 225), (-46, 228), (-45, 252), (-58, 257), (-117, 257)]), 4.4, M["tan"], chamfer=(1.8, 1.6), corner=4.0, under=6.0, spacing=4.0,
            cuts=[(PK.slot((U(-64), W(238)), 8, 5.0), 1.6)], **soft)
    F.plate(f"{N}.Cuff", at([(-38, 230), (-30, 228), (30, 229), (108, 230), (113, 238), (113, 252), (104, 257.5), (-28, 257.5), (-38, 250)]), 1.9, M["tan"], chamfer=(1.7, 1.5), corner=4.0, spacing=4.0, **soft)
    F.plate(f"{N}.Tag", at([(-15, 226), (-1, 226), (-3, 246), (-17, 246)]), 1.6, M["plate2"] if "plate2" in M else M["plate"], chamfer=(0.9, 0.8), corner=1.5, **soft)
    F.plate(f"{N}.Bracket", at([(22, 224), (40, 221), (52, 228), (54, 246), (46, 256), (26, 256), (18, 240)]), 1.8, M["plate"], chamfer=(1.2, 1.1), corner=3.5,
            cuts=[(PK.slot((U(36), W(236)), 10.0, 6.0, 35), 1.7)], **soft)
    bolt(F, f"{N}.Bolt.1", (U(-24), W(108)), 2.6, 1.4, M["steel"])
    bolt(F, f"{N}.Bolt.2", (U(92), W(112)), 2.8, 1.5, M["steel"])
    bolt(F, f"{N}.Bolt.3", (U(40), W(250)), 2.4, 1.3, M["steel"])
    bolt(F, f"{N}.Bolt.4", (U(-80), W(243)), 2.8, 1.5, M["steel"])
    F.cavity()
    out = [o[0] for o in F.made] + [o for o in coll.objects if o.name.startswith(f"{N}.Bolt")]
    f = AP.fore_uv(side)
    for o in out:
        V = np.array([tuple(v.co) for v in o.data.vertices]) * 1000.0 - el
        AP.set_uv(o, f(np.degrees(np.arctan2(V @ e1, V @ e0)), V @ d))
    return [(o, f"lowerarm01.{side}") for o in out]


def tube_field(side, bd, body, rig, coll, name, th0=0.0, g=2.0, lift=0.4):
    """The smooth sleeve (without its folds) as a carrier_kit Field: u = mm round the arm from theta th0 (0 the back of the
    elbow, + the top and outside), v = mm along the arm. Returns (Field, radius, s of v = 0)."""
    import shirt_sleeves as SS
    sl = SS.build(side, bd, body, rig, folds=False)
    nt = SS.NT
    P = sl["V"].reshape(-1, nt, 3)
    sv, th = sl["s"][::nt], sl["th"][:nt]
    r = float(np.median(np.linalg.norm(P - P.mean(1, keepdims=True), axis=2)[(sv > 280) & (sv < 420)]))
    us = np.arange(-math.pi * r, math.pi * r + g, g)
    vs = np.arange(0.0, sv[-1] - sv[0], g)
    fi = (np.degrees(us / r) + th0 + 180.0) / 360.0 * nt
    fj = vs / (sv[1] - sv[0])
    i0, j0 = np.floor(fi).astype(int), np.clip(np.floor(fj).astype(int), 0, len(sv) - 2)
    a_, b_ = (fi - i0)[None, :, None], (fj - j0)[:, None, None]
    i1, i0 = (i0 + 1) % nt, i0 % nt
    S = (P[j0][:, i0] * (1 - a_) + P[j0][:, i1] * a_) * (1 - b_) + (P[j0 + 1][:, i0] * (1 - a_) + P[j0 + 1][:, i1] * a_) * b_
    N = np.cross(np.gradient(S, axis=1), np.gradient(S, axis=0))
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    if float((N * (S - S.mean(1, keepdims=True))).sum()) < 0:
        N = -N
    N = K.smooth(N, 2.0)
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    F = PK.PlateField(us, vs, S + N * lift, N, coll, name)
    F.r, F.s0, F.th0 = r, float(sv[0]), th0
    return F


ELBOW_DEG = (-48.0, -25.0, 0.0, 25.0, 48.0)
# along the arm (mm from the elbow's middle), and how far each corner stands off the pad there
ELBOW_CAP = ((-36.0, (7, 8, 5, 8, 7)), (-20.0, (6, 14, 9, 14, 6)), (4.0, (5, 16, 11, 16, 5)), (26.0, (5, 14, 10, 14, 5)), (42.0, (6, 9, 6, 9, 6)))
ELBOW_LAME = ((32.0, (5, 6, 5, 6, 5)), (52.0, (5, 11, 6, 11, 5)), (76.0, (5, 7, 5, 7, 5)))


from shirt_sleeves import PAD_AT as SLV_PAD  # noqa: E402  (where the pad sits round the elbow, deg)


def build_elbow(side, coll, M, bd, body, rig, trees, info, bind):
    """A cloth pad over the point of the elbow (soft, with the sleeve), a creased cap on it and a second plate below, both rigid
    with one weight set shared by the two bones (`bind`)."""
    n = f"ElbowPad.{side}"
    M = lit(M) if side == "R" else M
    F = tube_field(side, bd, body, rig, coll, f"Elbow{side}", th0=SLV_PAD[side], lift=1.2 if side == "L" else 2.2)
    r, mid = F.r, 330.0 - F.s0
    U = lambda p: math.radians(p) * r          # noqa: E731
    if side == "L":                                          # only as wide as the caps: the drawn elbow is sleeve
        pad = [(U(-50), mid - 38), (U(50), mid - 38), (U(58), mid - 24), (U(58), mid + 62), (U(48), mid + 78), (U(-48), mid + 78), (U(-58), mid + 62), (U(-58), mid - 24)]
    else:                                                    # a tan cloth cup round the whole elbow, as drawn
        pad = [(U(-104), mid - 40), (U(-70), mid - 58), (U(70), mid - 58), (U(104), mid - 40), (U(118), mid), (U(112), mid + 48), (U(66), mid + 66), (U(-66), mid + 66), (U(-112), mid + 48), (U(-118), mid)]
    qa, lo, hi = max(q[0] for q in pad) - 12.0, min(q[1] for q in pad), max(q[1] for q in pad)
    F.layer(f"{n}.Pad", pad, 2.6, M["wrap"] if side == "R" else M["liner"], roll=2.0, tape=6.0, tape_h=0.6, corner=8.0, spacing=3.4, drape=0, noise=0.5, noise_mm=30, sink=0.6,
            hfun=lambda a, b: 1.5 * (np.abs(np.sin(np.pi * (b - mid) / 12.0)) ** 0.5 - 0.5) * np.clip((qa - np.abs(a)) / 4.0, 0, 1) *
            np.clip((b - lo - 9.0) / 4.0, 0, 1) * np.clip((hi - 9.0 - b) / 4.0, 0, 1))     # quilted in channels round the elbow
    F.cavity()
    soft = [o[0] for o in F.made]
    hard = []
    for tag, tab, mat in (("Lame", ELBOW_LAME, "plate"), ("Cap", ELBOW_CAP, "plate")):
        rows = []
        for v, hs in tab:
            q = []
            for p, h in zip(ELBOW_DEG, hs):
                b, nn = F.at(U(p) * (0.95 if tag == "Cap" else 0.85), mid + v, h, on_top=False)
                q.append(b[0] + 0 * nn[0])
            rows.append(q)
        P, info[f"Elbow{side}.{tag}"] = PK.fitted(rows, coll, f"Elbow{side}{tag}", F.S[int(mid / F.gv)].mean(0), trees, 3.2,
                                                  crisp_u={1: 1.0, 2: 0.0, 3: 1.0}, crisp_v={1: 1.0, len(tab) - 2: 1.0})
        a, b = P.us[-1], P.vs[-1]
        q = 0.22 * a
        out = [(0, 0.30 * b), (q * 0.8, 0.06 * b), (q * 1.6, 0), (a - q * 1.6, 0), (a - q * 0.8, 0.06 * b), (a, 0.30 * b), (a, 0.62 * b), (a - q, b), (q, b), (0, 0.62 * b)]
        cuts = [(PK.slot((0.15 * a, 0.46 * b), 16, 4.0), 1.6), (PK.slot((0.85 * a, 0.46 * b), 16, 4.0), 1.6)] if tag == "Cap" else []
        P.plate(f"{n}.{tag}", out, 5.0, M[mat], chamfer=(2.8, 2.6), corner=2.0, under=6.5, cuts=cuts)
        if tag == "Cap":
            c = np.array([(P.un[1] + 4, P.vn[1] - 2), (P.un[3] - 4, P.vn[1] - 2), (P.un[3] - 5, P.vn[3] - 2), (0.5 * a + 9, P.vn[3] + 8), (0.5 * a - 9, P.vn[3] + 8), (P.un[1] + 5, P.vn[3] - 2)])
            P.plate(f"{n}.Boss", c, 3.0, M["tan"], chamfer=(2.4, 2.2), corner=2.5)
        for k, x in enumerate((0.12, 0.88)):
            bolt(P, f"{n}.{tag}.Bolt.{k + 1}", (x * a, (0.62 if tag == "Cap" else 0.5) * b), 2.8, 1.6, M["steel"])
        P.cavity()
        hard += [o[0] for o in P.made] + [o for o in coll.objects if o.name.startswith(f"{n}.{tag}.Bolt")]
    return soft, [(o, bind) for o in hard]


def build_forearms(coll, M, bd, body, rig, clothing, views):
    """Both elbows and forearm guards: (soft pieces, [(object, bone)], info)."""
    soft, hard, info = [], [], {}
    for side in ("L", "R"):
        bone = f"lowerarm01.{side}"
        shirt = list(clothing["shirt"].all_objects)
        half = {f"upperarm02.{side}": 0.5, bone: 0.5}         # the elbow's cap turns half as far as the elbow bends
        s, h = build_elbow(side, coll, M, bd, body, rig, sleeve_trees(rig, shirt, half, side), info, half)
        trees = sleeve_trees(rig, shirt, bone, side)
        soft += s
        hard += h
        gl = [o for o in (clothing["gloves"].all_objects if "gloves" in clothing else []) if f".{side}." in o.name]
        hard += build_guard(side, coll, M, trees + (sleeve_trees(rig, gl, bone)[1:] if gl else []), views, info)
    return soft, hard, info


# ---------------------------------------------------------------- the knee caps (drawn: ref/zoom_armour_lknee_x8.png)

def build_knee(side, coll, M, surf, sgn):
    """The knee's hard cap on surf(u, v) -> (point, normal): u mm across (+ the outside), v mm up from its middle. A frame plate
    with slots, a faceted boss with a dark worn face, a bridge across its top and a block at its foot. Returns its pieces."""
    g, c = 2.0, 8.0
    uc, vc = np.arange(-80, 81, c), np.arange(-104, 105, c)
    Q = np.array([[np.concatenate(surf(float(u), float(v))) for u in uc] for v in vc])
    coarse = K.Field(uc, vc, Q[..., :3], Q[..., 3:], None)
    us, vs = np.arange(-78, 78 + g, g), np.arange(-98, 98 + g, g)
    A, B = np.meshgrid(us, vs)
    S, N = K.smooth(coarse._bil(coarse.S, A, B), 2.5), K.smooth(coarse._bil(coarse.N, A, B), 2.5)
    N /= np.linalg.norm(N, axis=2, keepdims=True)
    F = PK.PlateField(us, vs, S, N, coll, f"Knee{side}")
    before = set(coll.objects)
    n = f"Kneepad.{side}.Cap"
    # 2026-12-22 (still_16): one moulded piece, read corner by corner off ref/zoom_armour_lknee_x8.png: a broad flat shield whose
    # border runs into a low boss (16 mm; it had been a 30 mm gem on a frame of its own)
    a_ = math.radians({"L": -5.0, "R": -4.0}[side])              # turned a little on the knee: its top and foot run as the drawn ones
    tw = lambda q: np.asarray(q, float) @ np.array([[math.cos(a_), math.sin(a_)], [-math.sin(a_), math.cos(a_)]])      # noqa: E731
    to = AP.knee_place()
    WIDE = np.array([1.05, 0.98])

    def px(q):
        return tw(to(np.atleast_2d(np.array(q, float)) * 0.625 - [250.0, 275.0]) * WIDE)
    frame = px([(142, 165), (430, 90), (478, 98), (556, 168), (590, 245), (604, 380), (618, 560), (604, 660), (560, 752), (345, 800), (322, 794), (196, 662), (212, 634), (168, 500), (146, 458),
                (72, 372), (60, 300), (88, 210)])
    out = px([(160, 262), (420, 194), (505, 224), (566, 330), (584, 545), (552, 706), (345, 772), (292, 684), (224, 622), (178, 474), (118, 372), (118, 304)])
    inn = px([(236, 354), (470, 292), (526, 590), (530, 700), (338, 744), (304, 640)])
    pt = np.concatenate([out, inn])
    hh = np.concatenate([np.zeros(12), [16.0, 16.0, 15.5, 11.0, 11.0, 14.5]])
    from mathutils import Vector
    from mathutils.geometry import delaunay_2d_cdt
    ring = [(k, (k + 1) % 12) for k in range(12)] + [(12 + k, 12 + (k + 1) % 6) for k in range(6)] + [(17, 14)]
    ribs = [(0, 12), (1, 13), (2, 13), (5, 15), (6, 16), (8, 17), (11, 12)]
    tri = [tuple(f) for f in delaunay_2d_cdt([Vector(p) for p in pt], ring + ribs, [], 1, 1e-4, True)[2] if len(f) == 3]

    def rise(a, b):
        q = np.column_stack([a, b])
        h = np.zeros(len(q))
        for t in tri:
            A3 = np.column_stack([pt[list(t)], np.ones(3)])
            w = np.linalg.solve(A3.T, np.column_stack([q, np.ones(len(q))]).T).T
            ok = (w > -0.01).all(1)
            h[ok] = np.maximum(h[ok], (w[ok] @ hh[list(t)]))
        return h

    def bevelled(a, b):                                          # its edges rolled over about 3 mm
        o = 1.3 * np.array([(0, 0), (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (.7, .7), (-.7, .7), (.7, -.7), (-.7, -.7)])
        step = 1.7 * np.clip(-K.poly_dist(np.column_stack([a, b]), out) / 1.4, 0, 1)      # the rim stands over the boss's foot
        return np.mean([rise(a + x, b + y) for x, y in o], axis=0) + step
    inner = [(12 + k, 12 + (k + 1) % 6) for k in range(6)] + [(17, 14)] + ribs
    F.creases = [pt[[a, b]] for a, b in inner] + [pt[[k, (k + 1) % 12]] for k in range(12)]
    F.max_wall = 40.0
    worn = {tuple(np.round(pt[a], 3)) + tuple(np.round(pt[b], 3)) for a, b in inner}
    c1 = lambda c, L, w, deg=0.0: PK.slot(px([c])[0], L, w, deg)   # noqa: E731
    cuts = [(px([(174, 212), (406, 154), (409, 171), (177, 229)]), 4.5), (c1((506, 200), 18, 4.6, 38), 3.0), (c1((549, 278), 8, 4.6, 12), 3.0), (c1((546, 335), 10, 5.0, -10), 3.0),
            (c1((583, 460), 36, 3.6, -3), 3.0), (c1((566, 640), 12, 5.2, -12), 3.0), (c1((140, 336), 10, 5.0, -4), 2.6), (c1((290, 706), 12, 6.0, 25), 3.0),
            (px([(386, 712), (490, 690), (493, 710), (389, 734)]), 3.0)]
    cap_ = F.plate(f"{n}.Shell", frame, 9.0, M["knee_rim"], chamfer=(4.0, 3.6), corner=5.0, under=11.0, cuts=cuts, spacing=5.0, hfun=bevelled, corners=pt[12:],
                   crease_r=1.4, crease_wear=lambda ln: 0.6 if tuple(np.round(ln[0], 3)) + tuple(np.round(ln[1], 3)) in worn else 4.0, sharp=30.0)
    # the high face and the lower one are the darkest paint on the cap; the facets round them take the light
    me = cap_.data
    me.materials.append(M["knee"])
    me.materials.append(M["knee_face"])
    uvb = next(np.column_stack([u_, v_]) for o_, _a, u_, v_, _h in F.made if o_ is cap_)
    for pg in me.polygons:
        c_ = uvb[list(pg.vertices)].mean(0)
        for t_ in tri:
            w = np.linalg.solve(np.column_stack([pt[list(t_)], np.ones(3)]).T, np.append(c_, 1.0))
            if (w > 0).all():
                pg.material_index = 2 if min(t_) >= 12 else 1
    F.plate(f"{n}.Lug", px([(412, 150), (440, 143), (446, 186), (418, 193)]), 2.0, M["tan"], chamfer=(1.0, 0.9), corner=1.0, crease=False)      # the block at the slot's end
    for k, (q, r_) in enumerate((((342, 776), 3.8), ((98, 350), 3.8), ((236, 668), 3.4), ((594, 600), 3.4), ((478, 134), 3.8), ((582, 300), 3.0))):
        bolt(F, f"{n}.Bolt.{k + 1}", px([q])[0], r_, 1.8, M["steel"])
    F.cavity()
    f = AP.knee_uv(side)
    new = [o for o in coll.objects if o not in before]
    from mathutils.kdtree import KDTree
    kd = KDTree(S.shape[0] * S.shape[1])
    for i, q in enumerate(S.reshape(-1, 3)):
        kd.insert(q, i)
    kd.balance()
    g2 = np.column_stack([A.ravel(), B.ravel()])
    for o in new:
        V = np.array([tuple(v.co) for v in o.data.vertices]) * 1000.0
        uv_ = np.array([g2[kd.find(q)[1]] for q in V])
        for m_, anc, u_, v_, _h in F.made:
            if m_ is o:
                uv_ = np.column_stack([F._bil(np.tile(us, (len(vs), 1)), u_, v_), F._bil(np.tile(vs[:, None], (1, len(us))), u_, v_)])
        AP.set_uv(o, f((uv_ @ np.array([[math.cos(a_), -math.sin(a_)], [math.sin(a_), math.cos(a_)]])) / WIDE))
    return new
