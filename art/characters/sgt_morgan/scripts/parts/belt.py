"""Belt: a padded battle belt with webbing, a Cobra-type buckle and pouches, two drop-leg rigs, and a hooded belt holster
with the P9 at the right rear hip. Since 2026-12-22 the belt, straps, panels, cases and pouches are belt_rig.py's, laid piece
by piece with carrier_kit's method in the part's own worn materials; this script fits them to the clothing (rest) and to the
solved hero pose, builds the holster and pistol, binds and saves. Notes: scripts/parts/belt.md (section 15).

  "$SGT_BLENDER" -b --python scripts/parts/belt.py [-- --no-render]
  -> cache/parts/belt.blend (Part.Belt), cache/parts/belt.json, renders/belt/*.png

Method: the waist band is a hull of the waist section in the trousers' tilted waist plane; the straps and panels are
surfaces round each thigh's axis (carrier_kit.limb_field) over the trousers, then moved by the gap measured in the hero pose
(carrier_kit.posed_conform), so they depend on the trousers cache and on hero_pose.json. Cases and pouches are rigid, seated
on their panel or the belt, with the weights of the spot they hang on. SGT_BELT_TAG=belt_dev writes belt_dev.blend instead.
"""
import json
import math
import os
import sys

import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C  # noqa: E402
import gear_common as G  # noqa: E402
import belt_rig as BR  # noqa: E402  (2026-12-22: the belt and the leg rigs, laid piece by piece)
import carrier_kit as KIT  # noqa: E402
import carrier_mat as MAT  # noqa: E402

PART, TAG = "Belt", os.environ.get("SGT_BELT_TAG", "belt")

BELT_W, BELT_T = 50.0, 9.0                       # round 9 (critic r8 m36: "a narrow flat strap"): a padded battle belt,
                                                 # 50 x 9 (a 2 in sleeve over the 1.75 in rigger belt; HSGI Sure-Grip /
                                                 # Blue Force Gear class), was the bare rigger belt 44.5 x 5.5
WAIST_PLANE = ((0.0, 0.0, 1072.0), (0.0, -0.15, 1.0))   # the trousers' waist plane (trousers.py WAIST)
BELT_TOP_BELOW = 3.0                             # belt top 3 mm under the waistband's top edge
BELT_LIFT = 0.6                                  # round 10: the cinched band's inner face over the trousers (rounds 1-9: 1.0
                                                 # over the widest row, so up to 7 mm off where the waist narrows)
STRAPS_Z = {"R": (788.0, 712.0), "L": (662.0,)}  # thigh straps' heights (rest); the trousers flatten their folds under them
STRAP_BUCKLE = {"R": (48.0, 1.0, 46.0), "L": (-34.0, -1.0, 46.0)}   # the glide (u mm), the running end's way, the width
BELT_STACK = 12.0                                # the belt's layers over its inner face
HOLSTER_THETA = -115.0                           # deg round the belt: right rear hip (round 10: -122 -> -115, where
                                                 # the hip is flatter and the grip can follow it)
HOLSTER_GAP = 1.0                                # round 6: its back 1 mm off the belt and trousers (2.5, plus a pelvis-bone
                                                 # bind while the belt followed the thigh, left it hinged into the air)
HOLSTER = (54.0, 42.0, 182.0)                    # along the belt, out, tall (Safariland 6378 ALS class, P226); round 9:
                                                 # slimmer (60 x 50 x 190) and its back conformed to the hip (critics r8
                                                 # m10, m32: it jutted off the rear hip)
P9_SLIDE = (34.0, 30.0, 196.0)                   # P226: slide length 196, height about 34, width 30
P9_GRIP = (86.0, 32.0, 48.0)                     # grip length, width, depth; round 10b: a compact frame (P229 class),
                                                 # its rearward run 86 (105), so the hooded grip ends near the buttock
HOOD_WALL, HOOD_IN = 3.0, 0.6                    # round 10b: the hood's moulded wall over the grip and slide; on the side
                                                 # toward the body only this much (it lies close to the hip)
HOOD_DOWN = 34.0                                 # round 10b: the hood blends down the holster's top this far
P9_RAKE = 8.0                                    # round 10: the grip's rise above horizontal (round 6-9: 14)
GRIP_CLEAR = 4.0                                 # round 10: the grip's end this far off the hip (its side face)
HOLSTER_DROP = 32.0                              # round 10: the holster hangs this much lower (a mid-ride drop, as a
                                                 # Safariland UBL mid-ride; the grip then lies beside the belt, not above it
                                                 # where the lumbar curve leaves it 40 mm off the back)
HOLSTER_REACH = 34.0                             # round 10: how far conform_back may bend the back onto the hip (round 9: 22)

COL = {"slide": "#4f5050"}
# the pistol keeps the library's gunmetal; everything else wears belt_rig.MATS
MATERIALS = {"Belt.Mat.Slide": ("Metal.Gunmetal", "Slide", {})}


def hang_frame(p, d, t, n, size, top_off, under, drop=None):
    """Round 6: the frame of an item hanging from the belt (holster, pouch): its top `top_off` above the belt's
    mid line at p, its back face lying on the belt there AND on what lies under its lower part (the hip, a cargo
    pocket), so it tilts with the body instead of standing straight down and touching at one point. Columns: x
    along the belt (t), y outward, z up the item."""
    drop = drop if drop is not None else 0.8 * size[2]
    q0 = p - n * drop
    lo, _nl = under.hit(q0 + d * 200.0, -d, 400.0)
    ax = n if lo is None else G.unit(p - lo)
    ax = G.unit(ax) if np.dot(ax, n) > 0.5 else n            # never more than 60 deg off the waist plane's normal
    dd = G.unit(d - ax * np.dot(d, ax))
    xx = G.unit(np.cross(dd, ax))
    if np.dot(xx, t) < 0:
        xx = -xx
    M = np.eye(4)
    M[:3, :3] = np.column_stack([xx, dd, ax])
    M[:3, 3] = p + dd * (size[1] / 2.0 + 1.0) + ax * (top_off - size[2] / 2.0)
    return M


def settle(M, size, bvh, gap, grid=7):
    """Round 6: lay a hanging item's back face on the real surfaces under it (belt, trousers with their pockets;
    Solidify on): rays from the back face inward find the nearest contact in its upper and its lower third; the
    item's axis is turned to the line through the two and then moved in until the closest point is `gap` off.
    G.seat against an offset plane of layers left the round-5 holster 6-12 mm off the belt."""
    M = np.array(M, float)
    for _ in range(2):
        xx, dd, ax, c = M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3]
        top, bot, allh = None, None, []
        for a in np.linspace(-0.4, 0.4, grid):
            for b in np.linspace(-0.48, 0.48, grid):
                q = c - dd * size[1] / 2.0 + xx * a * size[0] + ax * b * size[2]
                h = bvh.ray_cast(Vector(q + dd * 30.0), Vector(-dd), 150.0)
                if h[0] is None:
                    continue
                dist = h[3] - 30.0
                allh.append(dist)
                if b > 0.15 and (top is None or dist < top[0]):
                    top = (dist, np.array(h[0]))
                if b < -0.15 and (bot is None or dist < bot[0]):
                    bot = (dist, np.array(h[0]))
        if top is not None and bot is not None:
            an = G.unit(top[1] - bot[1])
            if np.dot(an, ax) > 0.8:
                dn = G.unit(dd - an * np.dot(dd, an))
                xn = G.unit(np.cross(dn, an))
                if np.dot(xn, xx) < 0:
                    xn = -xn
                M[:3, 0], M[:3, 1], M[:3, 2] = xn, dn, an
        if allh:
            M[:3, 3] = M[:3, 3] - M[:3, 1] * (min(allh) - gap)
    return M


def conform_back(ob, M, size, bvh, gap, reach=22.0):
    """Round 9: bend a hanging box's back onto the real surface under it (a kydex holster is moulded to sit on the
    hip, not a flat box touching it at two points): every vertex in the back half moves along -y (the frame's
    outward axis) until it lies `gap` (plus its own depth into the box) off the surface, if that is within `reach`
    mm; the move fades to nothing at the box's mid-plane."""
    xx, dd, ax, c = M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3]
    me = ob.data
    V = np.array([v.co for v in me.vertices]) * 1000.0
    moved = 0
    for i, p in enumerate(V):
        y = float(np.dot(p - c, dd))
        depth = y + size[1] / 2.0                     # 0 on the back face, size[1] on the front
        w = 1.0 - G.smoothstep(depth, 2.0, size[1] / 2.0)
        if w <= 0.0:
            continue
        q = p - dd * depth                            # its foot on the back plane
        h = bvh.ray_cast(Vector(q + dd * 30.0), Vector(-dd), 30.0 + reach)
        if h[0] is None:
            continue
        shift = (h[3] - 30.0) - gap                   # + : the surface lies further in than the back plane
        if shift > 0.0:
            V[i] = p - dd * shift * w
            moved += 1
    for v, p in zip(me.vertices, V):
        v.co = p / 1000.0
    me.update()
    return moved


def hood_shell(name, coll, Mh, Mg, Ms, mat):
    """Round 10b: the holster's hood: the convex hull of the grip box (grown HOOD_WALL, HOOD_IN on the body's side), the
    slide's rear end (grown HOOD_WALL) and the holster's rim HOOD_DOWN below its mouth (grown HOOD_WALL), made with
    bmesh's convex hull and rounded by a Bevel."""
    import bmesh
    pts = []

    def corners(M, size, grow_out, grow_in, z_lo=None, z_hi=None):
        xa, ya, za, c = M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3]
        out = []
        for i in (-1, 1):
            for j in (-1, 1):
                for k in (-1, 1):
                    gy = grow_out if j > 0 else grow_in
                    hz = size[2] / 2.0
                    zz = (z_hi if k > 0 else z_lo) if z_lo is not None else k * (hz + HOOD_WALL)
                    out.append(c + xa * i * (size[0] / 2.0 + HOOD_WALL) + ya * j * (size[1] / 2.0 + gy) + za * zz)
        return out
    # the grip, in its own frame (x along it, y outward, z across)
    pts += corners(Mg, P9_GRIP, HOOD_WALL, HOOD_IN)
    # the slide's rear end above the mouth (x along the belt, y outward, z up)
    hz = P9_SLIDE[2] / 2.0
    pts += corners(Ms, P9_SLIDE, HOOD_WALL, HOOD_IN, z_lo=hz - 30.0, z_hi=hz + HOOD_WALL)
    # the holster's rim, HOOD_DOWN below its mouth
    pts += corners(Mh, HOLSTER, 0.8, -0.5, z_lo=HOLSTER[2] / 2.0 - HOOD_DOWN, z_hi=HOLSTER[2] / 2.0)
    me_pts = np.array(pts)
    ob = C.mesh_object(name, me_pts, [], coll, mat=mat)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.convex_hull(bm, input=bm.verts[:], use_existing_faces=False)
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return G._finish(ob, bevel_mm=5.0, segments=3, angle=50.0)


def roots_posed(F, W, rig, roots):
    """The straps bound now, so the panel can be fitted over them in the hero pose."""
    F.bind(W, rig)
    return list(roots)


def belt_frame():
    co, no = WAIST_PLANE
    n = G.unit(no)
    ey = G.unit(np.array([0.0, 1.0, 0.0]) - n * n[1])
    ex = np.cross(ey, n)
    if ex[0] < 0:
        ex = -ex
    return np.asarray(co, float), n, ex, ey


def main(render=True):
    import bpy
    body, rig = C.open_base()
    bd = C.body_data(body)
    clothing = G.load_clothing(rig)
    under_w, note_w = G.clothing_under(bd, clothing, "waist")
    under_l, note_l = G.clothing_under(bd, clothing, "leg")
    G.say("waist:", note_w, "| legs:", note_l)
    coll = C.part_collection(PART)
    M = {k: G.mat(f"Belt.Mat.{k.title().replace('_', '')}", v) for k, v in COL.items()}
    out = {"under": {"waist": note_w, "legs": note_l}}
    KM = MAT.build(None, part=PART, table=BR.MATS)
    KM.update({a: KM[b] for a, b in BR.ALIAS.items()})
    M["holster"] = KM["holster_hard"]
    V0 = bd["V"]
    arm = C.weight_sum(bd, C.is_arm)
    hips = (V0[:, 2] > 940.0) & (V0[:, 2] < 1200.0) & (arm < 0.2)
    WB = KIT.Weights(bd, rig, {}, sigma=26.0, keep=hips)
    cloth = [o for k in ("trousers", "shirt") if k in clothing for o in clothing[k].all_objects if o.type == "MESH"]
    kit_rigid, kit_soft = [], []          # (objects, fields, anchor point); (field, weights)
    rigid, soft, mounts = [], [], []     # mounts: (object, the soft-bound carrier it sits on, rest point mm)

    # ---------------------------------------------------------------- belt band
    co, n, ex, ey = belt_frame()
    vc = -BELT_TOP_BELOW - BELT_W / 2.0                  # belt centre offset along the plane normal
    pf, _ = under_w.hit(co + n * vc - ey * 600.0, ey)
    pb, _ = under_w.hit(co + n * vc + ey * 600.0, -ey)
    cy = (np.dot(pf - co, ey) + np.dot(pb - co, ey)) / 2.0
    centre = co + ey * cy

    def dir_b(th):
        return math.sin(th) * ex - math.cos(th) * ey

    ths = np.linspace(0, 2 * math.pi, 96, endpoint=False)
    vs = np.linspace(vc - BELT_W / 2.0, vc + BELT_W / 2.0, 5)
    R = []
    for v in vs:
        o = centre + n * v
        Q = []
        for th in np.linspace(0, 2 * math.pi, 180, endpoint=False):
            d = dir_b(th)
            p, _ = under_w.hit(o + d * 450.0, -d, 450.0)
            if p is not None:
                Q.append((np.dot(p - o, ex), np.dot(p - o, ey)))
        Q = np.array(Q)
        ang = np.arctan2(-np.cos(ths), np.sin(ths))
        R.append(G.convex_radii(0.0, 0.0, Q, ang))
    R = G.fill_nan(np.array(R))
    rmax_row = R.max(0)                                  # rounds 1-9: a stiff belt, the widest row everywhere
    # round 10 (G1 D14, stand-off 7.0-7.4 mm: "a rigid hoop standing off the body at the back"): the belt is cinched, so
    # each row of the band lies on its own section's hull, BELT_LIFT over the trousers; across the band's width the
    # rows are eased a little toward each other (a 50 mm padded sleeve does not crease to every section)
    Rfit = 0.75 * R + 0.25 * R.mean(0)[None, :]
    Rfit = np.maximum(Rfit, R)
    rmid_row = Rfit[len(vs) // 2]
    out["belt"] = {"fit": "per row (round 10)", "lift_mm": BELT_LIFT}
    FB = BR.belt_field(Rfit + BELT_LIFT, vs, ths, centre, n, ex, ey, coll)
    try:
        out["belt"]["posed_gap_before"] = KIT.posed_conform(FB, WB, rig, cloth, clear=0.6, lo=-8.0, hi=22.0, stiff=None, st=6)
    except (OSError, KeyError) as e:
        out["belt"]["posed_gap_before"] = str(e)
    belt = BR.build_belt(FB, coll, KM)
    kit_soft.append((FB, WB))

    def belt_point(th_deg, v=vc, off=0.0):
        th = math.radians(th_deg)
        r = float(np.interp(th % (2 * math.pi), np.append(ths, 2 * math.pi), np.append(rmid_row, rmid_row[0])))
        d = dir_b(th)
        t = math.cos(th) * ex + math.sin(th) * ey         # tangent toward +theta
        return centre + n * v + d * (r + BELT_LIFT + BELT_T + off), d, t

    # ---------------------------------------------------------------- drop-leg rigs
    for side, sgn in (("R", -1.0), ("L", 1.0)):
        top = C.bone_mm(f"upperleg02.{side}")
        kn = C.bone_mm(f"lowerleg01.{side}")
        d_t, f_t, l_t = G.limb_frame(top, kn, side)
        e1 = l_t * sgn                                   # + round the thigh toward his left on both legs
        own = C.weight_sum(bd, lambda nm, sd=side: C.is_leg(nm) and nm.endswith(f".{sd}"))
        other = C.weight_sum(bd, lambda nm, sd=side: C.is_leg(nm) and not nm.endswith(f".{sd}"))
        keep = own > 0.3
        layers = [(G.skin_bvh(bd, keep), 2.0)]
        if "trousers" in clothing:
            layers.insert(0, (G.region_bvh(bd, list(clothing["trousers"].all_objects), keep), 0.4))
        under_side = G.Under(layers)
        WL = KIT.Weights(bd, rig, {}, sigma=26.0, keep=(other < 0.25) & (arm < 0.2) & (V0[:, 0] * sgn > -5.0) &
                         (V0[:, 2] > 480.0) & (V0[:, 2] < 1120.0))
        z_s = STRAPS_Z[side]
        FS = KIT.limb_field(under_side, top, d_t, f_t, e1, (-math.pi, math.pi), (min(z_s) - 40.0, max(z_s) + 40.0), BR.R0, coll,
                            f"Strap.{side}", sm=(2.0, 1.2), lift=0.6, step=(5.0, 6.0))
        try:
            gaps = KIT.posed_conform(FS, WL, rig, cloth, clear=0.8, lo=-14.0, hi=24.0, stiff=False, st=4)
        except (OSError, KeyError) as e:
            gaps = str(e)
        roots = []
        for k, z in enumerate(z_s):
            u_b, dr, w = STRAP_BUCKLE[side]
            roots.append(BR.thigh_strap(FS, f"Belt.Rig.{side}.Strap.{k + 1}", z, KM, u_b, dr, w=w, edge=side == "R", slack=0.5))
        kit_soft.append((FS, WL))
        under_p = G.Under(list(under_l.layers) + [(G.objects_bvh([o for o, *_ in FS.made]), 0.3)])
        c = BR.PANEL_DEG[side]
        FP = KIT.limb_field(under_p, top, d_t, f_t, e1, (math.radians(c - 85), math.radians(c + 85)), (616.0, 1046.0), BR.R0, coll,
                            f"Panel.{side}", sm=(4.0, 2.5), rmax=260.0, lift=1.0)
        try:
            gp = KIT.posed_conform(FP, WL, rig, cloth + roots_posed(FS, WL, rig, roots), clear=1.0, lo=-10.0, hi=26.0, stiff=False, st=8)
        except (OSError, KeyError) as e:
            gp = str(e)
        rr, ff = (BR.right_rig if side == "R" else BR.left_rig)(FP, coll, KM)
        kit_soft.append((FP, WL))
        kit_rigid += [(o, f, m[:3, 3], WL) for o, f, m in rr]
        out[f"rig_{side}"] = {"panel_deg": c, "straps_z": list(z_s), "strap_gap_before": gaps, "panel_gap_before": gp}

    # ---------------------------------------------------------------- holster and P9 at the right rear hip
    p, d, t = belt_point(HOLSTER_THETA, off=0.0)
    top_off = BELT_W / 2.0 + 3.0 - HOLSTER_DROP     # round 10: a mid-ride drop, so the grip rides at the belt
    belt_bvh = G.objects_bvh([o for o, *_ in FB.made])
    under_h = G.Under([(belt_bvh, 0.6)] + list(under_w.layers) + list(under_l.layers))
    Mh = hang_frame(p, d, t, n, HOLSTER, top_off, under_h)
    Mh = G.seat(under_h, Mh, HOLSTER, gap=HOLSTER_GAP)
    real = G.objects_bvh([o for o, *_ in FB.made] + (list(clothing["trousers"].all_objects) if "trousers" in clothing else []))
    Mh = settle(Mh, HOLSTER, real, HOLSTER_GAP)
    fwd, d, up = Mh[:3, 0], Mh[:3, 1], Mh[:3, 2]           # +x on his right side runs toward the front
    hol = G.rbox("Belt.Holster", coll, HOLSTER, Mh, M["holster"], bevel_mm=6.0)
    conform_back(hol, Mh, HOLSTER, real, HOLSTER_GAP, reach=HOLSTER_REACH)
    # open the holster's mouth (the top face) so the pistol sits inside it, and give it walls
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(hol.data)
    zc = Mh[:3, 3]
    topf = [f for f in bm.faces if np.dot(np.array(f.calc_center_median()) * 1000.0 - zc, up) > HOLSTER[2] / 2.0 - 0.5]
    bmesh.ops.delete(bm, geom=topf, context="FACES_ONLY")
    bm.to_mesh(hol.data)
    bm.free()
    hol.modifiers.clear()
    G.C.add_mod(hol, "SOLIDIFY", "Solidify", thickness=2.5 * G.MM, offset=-1.0, use_even_offset=True, use_rim=True)
    bw = hol.modifiers.new("Bevel", "BEVEL")
    bw.width, bw.segments, bw.limit_method = 1.5 * G.MM, 2, "ANGLE"
    # pistol, muzzle down: slide inside the holster, its rear 16 mm and the grip above the mouth
    slide_c = Mh[:3, 3] + up * (HOLSTER[2] / 2.0 + 16.0 - P9_SLIDE[2] / 2.0)
    Ms = np.eye(4)
    Ms[:3, :3] = np.column_stack([fwd, d, up])
    Ms[:3, 3] = slide_c
    g_base = slide_c + up * (P9_SLIDE[2] / 2.0 + 10.0) - fwd * 6.0
    # round 10 (m5: "its top angled ~40 deg off the body, like an open lid"): the grip runs rearward from the slide; on
    # the rounded rear hip a grip laid along the belt's tangent ends 30-40 mm off the body. A real holster is worn
    # canted so the grip follows the hip: turn it toward the body (about the holster's up axis) until its end clears
    # the buttock by GRIP_CLEAR, and lower its rake
    near_objs = [belt, body] + [o for k in ("trousers", "shirt") if k in clothing for o in clothing[k].all_objects]
    near = G.objects_bvh(near_objs)
    cands = []
    for deg in np.arange(-30.0, 31.0, 1.0):
        h = G.unit(-fwd * math.cos(math.radians(deg)) - d * math.sin(math.radians(deg)))
        ga = G.unit(h * math.cos(math.radians(P9_RAKE)) + up * math.sin(math.radians(P9_RAKE)))
        gaps = []
        for f in (0.5, 1.0):                       # the grip's middle and its end, measured to the nearest surface
            q = near.find_nearest(Vector(g_base + ga * (f * P9_GRIP[0] + 4.0)))
            gaps.append((q[3] if q[0] is not None else 99.0) - P9_GRIP[1] / 2.0)
        cands.append((max(gaps), min(gaps), float(deg)))
    ok = [c for c in cands if c[1] >= 1.0]          # never into the hip or the back
    pick = min(ok or cands, key=lambda c: (abs(c[0] - GRIP_CLEAR), abs(c[2])))
    best = (pick[2], pick[0])
    turn = best[0]
    h = G.unit(-fwd * math.cos(math.radians(turn)) - d * math.sin(math.radians(turn)))
    g_ax = G.unit(h * math.cos(math.radians(P9_RAKE)) + up * math.sin(math.radians(P9_RAKE)))
    Mg = np.eye(4)
    dg = G.unit(d - g_ax * np.dot(d, g_ax))
    Mg[:3, :3] = np.column_stack([g_ax, dg, np.cross(g_ax, dg)])
    Mg[:3, 3] = g_base + g_ax * (P9_GRIP[0] / 2.0 + 4.0)
    p9 = G.boxes("Belt.P9", coll, [((P9_SLIDE[0], P9_SLIDE[1], P9_SLIDE[2]), Ms), (P9_GRIP, Mg)], M["slide"],
                 bevel_mm=3.0)
    # round 6: bound by weights like the belt and the trousers under it (rigid on pelvis.R, round 1-5, it stayed while
    # the hip under it followed the turned-out thigh; mounted on the belt, the first try, its lower half still met
    # the hip or left it): the kydex bends a little over the hip in the pose, hidden at the rear
    # round 10b (coordinator, after round 10's m5 fix: "an L with the grip block sticking out"): a Safariland ALS/SLS
    # class hood, moulded in the holster's polymer, over the slide's rear and the whole grip, its underside sloping from
    # the grip's end down onto the holster's rear face; the side toward the body only HOOD_IN off the grip, so the hood
    # lies close to the hip. One convex moulding: the side view shows holster and hood as one shape.
    hood = hood_shell("Belt.Holster.Hood", coll, Mh, Mg, Ms, M["holster"])
    hs, hf = BR.dress_holster(coll, Mh, HOLSTER, KM)
    soft += hs + [o for F in hf for o, *_ in F.made]
    soft.append(hol)
    soft.append(p9)
    soft.append(hood)
    out["holster"] = {"theta_deg": HOLSTER_THETA, "centre": [round(float(v)) for v in Mh[:3, 3]], "bind": "weights",
                      "hood": "convex moulding over the slide's rear and the grip (round 10b)",
                      "grip_turn_deg": float(turn), "grip_tip_gap_mm": None if best[1] is None else round(float(best[1]), 1)}

    # ---------------------------------------------------------------- pouches on the belt (drawn: a double magazine pouch at
    # his right front hip, a dark flapped box at the left; a dressing pouch behind, for the back view)
    def hang(deg, size, top_off, turn=0.0):
        p, d, t = belt_point(deg, off=BELT_STACK)
        Mr = hang_frame(p, d, t, n, size, top_off, G.Under([(belt_bvh, 0.4)] + list(under_w.layers) + list(under_l.layers)))
        Mr = G.seat(G.Under([(belt_bvh, 0.4)] + list(under_w.layers) + list(under_l.layers)), Mr, size, gap=0.6)
        return settle(Mr, size, real, 0.8)
    kit_rigid += [(o, f, m[:3, 3], WB) for o, f, m in BR.belt_pouches(hang, coll, KM)]
    # ---------------------------------------------------------------- bind
    kit = set()
    for F, W in kit_soft:
        F.bind(W, rig)
        kit |= {o.name for o, *_ in F.made}
    for objs, fields, at, W in kit_rigid:
        for ob in list(objs) + [o for F in fields for o, *_ in F.made]:
            W.bind(ob, rig, anchors=np.reshape(at, (1, 3)), rigid=True)
            kit.add(ob.name)
    for ob in soft:
        G.soft_bind(ob, body, rig)
    for ob in coll.all_objects:
        KIT.plain_attrs(ob)
    BR.join_all(coll)
    out["mounted"] = {}
    for ob, carrier, pt in mounts:
        out["mounted"][ob.name] = {"on": carrier.name, "weights": G.mount_bind(ob, rig, carrier, pt)}
    out["objects"] = sorted(o.name for o in coll.all_objects)
    G.say(json.dumps({k: v for k, v in out.items() if k not in ("objects", "mounted")}))
    out["materials"] = C.library_pass(coll, PART, MATERIALS, side_dust={"L": 1.0, "R": 0.8}, say_tag=TAG)
    if render:
        rep = G.finish_part(TAG, coll, body, rig, clothing, (0.0, 0.0, 860.0), 900.0,
                            ["ref.belt_hips", "ref.legs_knees", "ref.soldier_full"], extra=out)
        out["check"] = rep
        with open(os.path.join(C.PARTS_DIR, f"{TAG}.json"), "w") as f:
            json.dump(out, f, indent=1)
    else:
        C.save_part(TAG, coll, extra=out)
    return out


if __name__ == "__main__":
    main(render="--no-render" not in C._argv())
