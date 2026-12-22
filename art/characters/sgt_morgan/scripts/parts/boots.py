"""Boots: a pair of tall, laced leather combat boots after the drawing (LOWA Zephyr / Meindl class last and height, 210 mm
outside), on take 1's scan-transferred foot, sock and 297 mm last (scripts/stages/foot.py). Notes: scripts/parts/boots.md.

  "$SGT_BLENDER" -b --python scripts/parts/boots.py [-- --no-render] [--base FILE] [--tag NAME]
  -> cache/parts/boots.blend (Part.Boots: Sock.{L,R}.Body, Boot.{L,R}.Upper, .Stays, .Tongue, .Collar, .Rand,
     .Sole, .Lugs, .Eyelets, .Laces, .Strap, .Keepers, .Buckle, .Stitches, .Tacks),
     cache/parts/boots.json, cache/parts/boots_lasts.blend (Boot.{L,R}.Last and its markers: the construction
     lasts, kept out of the part so the assembly's clash test never sees the foot inside them), renders/boots/*.png
  --base: the body file (default cache/stages/base.blend; a development copy such as cache/stages/foot_dev.blend);
  --tag: the cache name (default boots).

Round 14 (boots.md §14): the upper, sole and lacing are built by boots_form.py, piece by piece on an authored form. Here:
the sock and the last (take 1's part 01, stages/foot/sock.py and last.py), the foot frame, the eyelets, strap, stitches
and materials, the binding to the rig, the measurements and the renders.

Object names are the ones the trousers' hem and the assembly's reports know: .Upper is the lining, quarter, overlays,
counter and toe cap; .Stays the lace facings and the cuff; .Rand the rubber tab on the toe.

Frame: the boot is built in the REST body's frame with its footbed under the rest foot; the sole plane is the one
the hero pose seats the foot on (pose_solve.py: the heel landmark at 36, the 1st and 5th metatarsal heads at 24,
each at its rest height), so in rest the soles reach below z = 0 and in the pose they land on the floor.
Coordinates along the foot: s (mm from the heel landmark toward the toe landmark), t (lateral), z (rest).
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import boots_form as BF  # noqa: E402
import common as C  # noqa: E402

PART, TAG = "Boot", "boots"
HEEL_SEAT, BALL_SEAT = C.BOOT["heel_seat"], C.BOOT["ball_seat"]
RIM_Z = C.BOOT["rim_z_rest"]                     # 176: rim in the rest frame (212 above the sole)
TOE_SPRING = 15.0
STACK_HEEL, STACK_BALL, STACK_TOE = 46.0, 28.0, 27.0   # floor -> the sole's top (the welt)
SOCK_CLEAR = 4.2                                 # the form this far off the skin at least (sock 0.3 + its 2.2-3.0 + lining)
COLLAR = {"tall": 20.0, "thick": 8.0}

# the materials (apply_library): overrides on the library's recipes, and the wear this part places itself (placed_wear)
DUST = {"amount": 1.3, "rough": 0.85, "thin": "#6a5a48", "thick": "#8d7b63"}      # the drawing's brown dirt
LEATHER = {"albedo_hex": "#342d26", "rough": 0.47, "rough_span": 0.26, "normal_strength": 0.45, "polish__rough": 0.32,
           "polish__coat": 0.16, "crease__albedo_add": 0.0, "scuff__cover": 0.03, "scuff__albedo_add": 0.02, "dust": DUST}
TEXTILE = {"albedo_hex": "#1f1d1a", "rough": 0.88, "weave__crown_mm": 0.10, "dust": dict(DUST, amount=0.8, up_low=None, up_high=None, up_power=None)}
TONGUE = {"albedo_hex": "#28231e", "rough": 0.70, "rough_span": 0.2, "normal_strength": 0.4, "polish__coat": 0.0, "dust": DUST}
WALL = {"albedo_hex": "#242529", "rough": 0.42, "rough_range": (0.36, 0.50), "scuff__streak_cover": 0.015, "scuff__share": 0.18, "dust": DUST}
EYELET = {"f0": (0.045, 0.043, 0.040), "rough": 0.5, "edge__f0": (0.30, 0.28, 0.25)}
TREAD = {"albedo_hex": "#1c1c1d", "dust": DUST}
LACE = {"albedo_hex": "#25211d"}
THREAD = {"albedo_hex": "#454038"}
WORN = {"hex": "#65594a", "rough": 0.56, "noise_mm": 5.0, "lo": -0.35, "hi": 1.30, "amount": 0.92}
SOIL = {"hex": "#4c4132", "rough": 0.88, "noise_mm": 9.0, "lo": -0.1, "hi": 0.9, "amount": 0.85}
DUST_SIDE = {"L": 1.25, "R": 0.8}                # the left boot the dustier (Decision 3, Q7)
CLAY = {"Upper": (0.36, 0.36, 0.37), "Stays": (0.40, 0.40, 0.41), "Tongue": (0.30, 0.30, 0.31),
        "Collar": (0.30, 0.30, 0.31), "Rand": (0.22, 0.22, 0.23), "Sole": (0.25, 0.25, 0.26),
        "Lugs": (0.20, 0.20, 0.21), "Eyelets": (0.55, 0.55, 0.56), "Laces": (0.42, 0.40, 0.38)}


def smoothstep(e0, e1, x):
    t = np.clip((np.asarray(x, float) - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


class FootFrame:
    """Along-foot coordinate s (mm from the heel back, toward the toe), lateral t, and the sole functions."""

    LANDMARKS = None   # set by main(): stages/foot/marks.foot_landmarks(body), the points the pose seats

    def __init__(self, side):
        lm = FootFrame.LANDMARKS or C.base_json()["landmarks"]
        self.side = side
        self.heel = np.array(lm[f"heel_{side}"]["rest_mm"])
        toe = np.array(lm[f"toe_{side}"]["rest_mm"])
        ball = (np.array(lm[f"mt1_{side}"]["rest_mm"]) + np.array(lm[f"mt5_{side}"]["rest_mm"])) / 2.0
        u = toe[:2] - self.heel[:2]
        self.length = float(np.linalg.norm(u))
        self.u = np.array([*(u / self.length), 0.0])
        self.t = np.array([-self.u[1], self.u[0], 0.0])           # left of the foot axis
        if (self.t[0] > 0) != (side == "L"):
            self.t = -self.t                                       # t points outward (lateral)
        self.s_ball = float((ball - self.heel)[:2] @ self.u[:2])
        # round 3: the sole plane is the pose's (pose_solve seats the heel landmark itself at HEEL_SEAT and the
        # metatarsal heads at BALL_SEAT); round 2 put HEEL_SEAT 30 mm ahead of it, which sank the posed soles 3 mm
        self.s_seat = 0.0
        self.k = (HEEL_SEAT - BALL_SEAT) / (self.s_ball - self.s_seat)
        self.tip = self.length + 20.0                              # set by the last

    def s_of(self, P):
        return (np.atleast_2d(P)[:, :2] - self.heel[:2]) @ self.u[:2]

    def t_of(self, P):
        return (np.atleast_2d(P)[:, :2] - self.heel[:2]) @ self.t[:2]

    def xyz(self, s, t, z):
        s, t, z = np.broadcast_arrays(np.asarray(s, float), np.asarray(t, float), np.asarray(z, float))
        xy = self.heel[:2] + s[..., None] * self.u[:2] + t[..., None] * self.t[:2]
        return np.concatenate([xy, z[..., None]], -1)

    def z_bottom(self, s):
        s = np.asarray(s, float)
        z = -HEEL_SEAT + self.k * (s - self.s_seat)
        spring = TOE_SPRING * np.clip((s - self.s_ball) / (self.tip - self.s_ball), 0, 1) ** 2
        return z + spring

    def stack(self, s):
        return np.interp(s, [0.0, 60.0, self.s_ball, self.tip], [STACK_HEEL, STACK_HEEL, STACK_BALL, STACK_TOE])

    def z_top(self, s):
        return self.z_bottom(s) + self.stack(s)

    def h_of(self, P):
        """Height above the floor in the pose, near enough: above the sole plane (no toe spring)."""
        s = np.clip(self.s_of(P), -20.0, self.s_ball)
        return np.atleast_2d(P)[:, 2] - (-HEEL_SEAT + self.k * (s - self.s_seat))


# --------------------------------------------------------------------------- the sock and the last (take 1 part 01)

SOCK_LAST_DOC = ("take 1 part 01 (archive/v1/scripts/parts/01_foot_ankle_sock.py stages sock and last), on "
                 "scripts/stages/foot/sock.py and last.py")


def _joint_cubes(body, side, co_world):
    """{cube ("toe-1-1", ...): world mm} of one side's MakeHuman joint cubes on the rest body with the foot."""
    from lib import sculpt as S
    pre = "joint-l-" if side == "L" else "joint-r-"
    names = [g.name for g in body.vertex_groups if g.name.startswith(pre + "toe-") or g.name == pre + "ankle"]
    W = S.group_weights_many(body, names)
    return {n[len(pre):]: co_world[W[n] > 0.5].mean(axis=0) for n in names if (W[n] > 0.5).any()}


def _toe_line(m, ix, f, side, cubes_f):
    co = m.co * 1000.0
    tips = {}
    for k in (1, 5):
        q = f.to_f(co[ix.toe[side][k]])
        tips[k] = q[np.argmin(q[:, 1])]
    return {"mtp1": tuple(cubes_f["toe-1-1"][:2]), "mtp5": tuple(cubes_f["toe-5-1"][:2]),
            "tip1": tuple(tips[1][:2]), "tip5": tuple(tips[5][:2])}


def _ball_points(m, ix, f, side, cubes_f):
    """The 1st metatarsal head's medial and the 5th's lateral extreme (F, z 5-40) across the MTP joint cubes."""
    q = f.to_f(m.co[ix.region[side]] * 1000.0)
    q = q[(q[:, 2] > 5.0) & (q[:, 2] < 40.0)]
    out = []
    for name, sign in (("toe-1-1", -1.0), ("toe-5-1", 1.0)):
        y = cubes_f[name][1]
        sl = q[np.abs(q[:, 1] - y) < 5.0]
        p = sl[np.argmax(sign * sl[:, 0])]
        out.append(np.array([p[0], y, p[2]]))
    return out[0], out[1]


def build_socks_and_lasts(body, rig, coll, say):
    """Take 1's sock and last on this body (its Foot.Contact key, Foot.NailBed groups and nail plates come from
    scripts/stages/foot.py). The socks go into the part (bound to the rig by main); the lasts are returned (world mm
    grids, faces, markers) and written to their own cache by main(). Returns ({side: record}, the knit group)."""
    import bpy
    from lib import sculpt as S
    from lib import materials as M
    from stages.foot import footmetrics as fm, sock as SK, last as LS
    if body.data.shape_keys is None or "Foot.Contact" not in body.data.shape_keys.key_blocks:
        raise RuntimeError("Body.Mesh has no Foot.Contact: the body needs scripts/stages/foot.py (base.py runs it)")
    fm._INDEX.clear()
    m = fm.read(body)
    ix = fm.index(body, m)
    rest = S.mix(body, exclude=("Foot.Contact",)) * 1000.0
    kb = body.data.shape_keys.key_blocks["Foot.Contact"]
    old = kb.value
    kb.value = 1.0
    loaded = S.mix(body) * 1000.0
    kb.value = old
    beds = S.group_weights_many(body, [f"Foot.NailBed.{k}" for k in range(1, 6)])
    group = SK.knit_group()
    out = {}
    for side in ("L", "R"):
        f = fm.frame(m, ix, side)
        plates = [bpy.data.objects[n] for n in (f"Foot.{side}.Nail.{k}" for k in range(1, 6)) if n in bpy.data.objects]
        cubes = {k: f.to_f(v) for k, v in _joint_cubes(body, side, rest).items()}
        toe = _toe_line(m, ix, f, side, cubes)
        L = fm.foot(m, ix, side, toes=False)["foot_length"]
        # the sock: the rest foot's rendered surface with its nails, a membrane 0.3 mm off
        V, T = SK.skin_read(body, f, 0.0, plates)
        res = SK.make(V, T, toe, L)
        name = f"Sock.{side}.Body"
        sob = bpy.data.objects.new(name, SK.build_mesh(name, res["inner"], f))
        coll.objects.link(sob)
        groups = {f"sock_{k}": v for k, v in res["regions"].items()}
        groups["sock_thickness"] = res["thickness"] / SK.T_MAX
        SK.set_groups(sob, groups)
        try:
            sob.data.materials.clear()
            M.assign(sob, "Knit.Sock.WoolNylon")
            for g in ("sock_heel", "sock_toe"):
                if sob.vertex_groups.get(g) is not None:
                    M.assign(sob, "Knit.Sock.WoolNylon.Reinforced", faces=g)
        except Exception as e:  # noqa: BLE001
            say(f"{side}: sock knit material failed ({type(e).__name__}: {e})")
        sob["sgt_clay"] = (0.55, 0.50, 0.42)
        sob["doc"] = "take 1 spec 01 §4.11: the sock's inner surface 0.3 mm off the skin; Solidify, Subdivision, Knit"
        # the last: the loaded foot (Foot.Contact 1), its nails moved with their toes, socked at the loaded thickness
        shift = LS.nail_shift(body, f, side, rest, loaded, beds)
        V, T = SK.skin_read(body, f, 1.0, plates, shift)
        tree = SK.bvh(V, T)
        b1, b5 = _ball_points(m, ix, f, side, cubes)
        z_b = LS.insole_z()
        sts, corner = SK.stations(V, top_z=LS.COLLAR_Z, fine_from=toe["tip5"][1] + 10.0)

        def off(G0, N0, kept, b1=b1, b5=b5, toe=toe, L=L):
            reg = SK.regions(G0, N0, L, toe, float(G0[..., 1].max()))
            t_ = SK.thickness(reg, loaded=True)
            a = LS.regions(G0, N0, L, float(0.5 * (b1[1] + b5[1])))
            return SK.OFFSET_MM + LS.FACET_MM + t_ + LS.ALLOW["ball_side"] * a["ball"] + \
                LS.ALLOW["instep"] * a["instep"] + LS.ALLOW["heel_side"] * a["heel"]

        sk_front = LS.socked_toe_y(V)
        G, kept, info = LS.build(V, T, sts, tree, off, sk_front - LS.TOE_ALLOWANCE, b1, b5, z_b,
                                 taper_from=toe["tip5"][1] + 10.0)
        P = G.reshape(-1, 3)
        tip, pt = P[np.argmin(P[:, 1])], P[np.argmax(P[:, 1])]
        spring = LS.spring_angle(P[P[:, 2] < z_b + 25.0], b1, b5, z_b)
        bl = 0.5 * (b1[1] + b5[1])
        out[side] = {"G_f": G, "G_w": f.to_w(G), "N_w": f.vec_to_w(SK.grid_normals(G)), "frame": f,
                     "faces": LS.faces(G.shape[0], SK.N_AROUND), "insole_z": z_b,
                     "markers_f": {"Pternion": [pt[0], pt[1], z_b], "Ball1": [b1[0], b1[1], z_b],
                                   "Ball5": [b5[0], b5[1], z_b], "ToeTip": tip.tolist()},
                     "measure": {"last_length_mm": round(info["length"], 2), "toe_box_stretch": round(info["k"], 4),
                                 "insole_z_frameF_mm": round(z_b, 2),
                                 "socked_toe_front_y_mm": round(sk_front, 2),
                                 "toe_room_ahead_of_standing_socked_toe_mm": round(sk_front - float(P[:, 1].min()), 2),
                                 "toe_room_ahead_of_standing_bare_toe_mm": round(float(V[:, 1].min() - P[:, 1].min()), 2),
                                 "foot_length_mm": round(L, 2),
                                 "toe_spring_deg_read": None if spring is None else round(spring, 2),
                                 "width_at_ball_line_mm": round(float(np.ptp(P[np.abs(P[:, 1] - bl) < 4.0][:, 0])), 1),
                                 "sock_rings": int(res["inner"].shape[0])}}
        say(f"{side}: sock {res['inner'].shape[0]} rings; last {info['length']:.1f} mm, tip {LS.TOE_ALLOWANCE} ahead of "
            f"the standing socked toe; toe spring read {spring}")
    return out, group


def _inside(bvh, p):
    from mathutils import Vector
    votes = 0
    for d in ((0.2718, 0.5772, 0.7701), (-0.6931, -0.1414, 0.7071), (0.11, -0.83, -0.55)):
        dv = Vector(d).normalized()
        o, n = Vector(p), 0
        for _ in range(64):
            hit = bvh.ray_cast(o, dv, 3000.0)
            if hit[0] is None:
                break
            n += 1
            o = hit[0] + dv * 1e-3
        votes += n % 2
    return votes >= 2


def robust_signed(V, bvh, near=6.0):
    """Signed distance (mm) to the skin, + outside: the nearest distance, its sign from ray parity (for points
    within `near` or read inside by the face normal), else from the face normal."""
    from mathutils import Vector
    d, _ = C.signed_dist(V, bvh)
    for i in np.nonzero(d < near)[0]:
        loc, n, _k, dist = bvh.find_nearest(Vector(V[i]))
        d[i] = -dist if _inside(bvh, V[i]) else dist
    return d


def robust_push(V, bvh, clear, iters=3):
    """Points nearer than `clear` mm to the skin (or inside it, by parity) moved out to `clear`: along the line from
    the nearest point when outside, along the face normal when inside."""
    from mathutils import Vector
    V = np.array(V, float)
    for _ in range(iters):
        d = robust_signed(V, bvh)
        bad = np.nonzero(d < clear)[0]
        if not len(bad):
            break
        for i in bad:
            loc, n, _k, dist = bvh.find_nearest(Vector(V[i]))
            loc = np.array(loc)
            u = (V[i] - loc) / max(dist, 1e-6) if d[i] > 0.05 else np.array(n)
            V[i] = loc + u * clear
    return V


def save_lasts(lasts, path, say):
    """cache/parts/<tag>_lasts.blend: Boot.{L,R}.Last (world, rest) and Empties for its markers."""
    import bpy
    from stages.foot import sock as SK
    ids = set()
    coll = bpy.data.collections.new("Aux.Boots.Lasts")
    bpy.context.scene.collection.children.link(coll)
    for side, rec in lasts.items():
        name = f"Boot.{side}.Last"
        me = SK.build_mesh(name, rec["G_f"], rec["frame"], face_list=rec["faces"], uv=False)
        ob = bpy.data.objects.new(name, me)
        coll.objects.link(ob)
        ob.hide_render = True
        ob["doc"] = SOCK_LAST_DOC
        ob["measure"] = json.dumps(rec["measure"])
        ids.add(ob)
        for k, p in rec["markers_f"].items():
            e = bpy.data.objects.new(f"{name}.{k}", None)
            e.empty_display_type, e.empty_display_size = "SPHERE", 0.004
            e.location = tuple(rec["frame"].to_w(np.asarray(p, float)) / 1000.0)
            coll.objects.link(e)
            ids.add(e)
    ids.add(coll)
    tmp = path + ".tmp.blend"
    bpy.data.libraries.write(tmp, ids, path_remap="NONE", fake_user=True, compress=False)
    os.replace(tmp, path)
    say("boots", "lasts saved", path)
    return coll


# --------------------------------------------------------------------------- the upper's objects


def piece_object(name, parts, coll, mats, slot_of):
    """One object from boots_form's pieces: `parts` [(kind, panel dict)]; slot_of(kind, face) -> material slot. Carries
    UV.Real (metres, the grid's own arcs), the crease and edge attributes, sharp edges where a panel turns over, and is
    welded where the grid's ring closes."""
    import bmesh
    V, F, M, d, sharp, slot, b = [], [], [], [], [], [], 0
    for kind, p in parts:
        V.append(p["V"]), M.append(p["M"]), d.append(p["d"])
        F += [tuple(i + b for i in f) for f in p["F"]]
        slot += [slot_of(kind, p, k) for k in range(len(p["F"]))]
        sharp += [(i + b, j + b) for i, j in p["sharp"]]
        b += len(p["V"])
    V, M, d = np.vstack(V), np.vstack(M), np.concatenate(d)
    ob = C.mesh_object(name, V, F, coll, mats=mats, face_mat=slot)
    me = ob.data
    if len(me.polygons) != len(F):
        C.say(TAG, f"{name}: {len(F) - len(me.polygons)} faces dropped by validate")
    col = lambda n: M[:, 6 + BF.COLS.index(n)]
    vertex_uv(ob, np.column_stack([col("U"), col("V")]))
    for n, x in (("crease", col("crease")), ("soil", col("soil")), ("edge_d", np.minimum(d, 60.0)), ("side_h", col("h")), ("along_s", col("s"))):
        me.attributes.new(n, "FLOAT", "POINT").data.foreach_set("value", x.astype(np.float32))
    ev = np.empty(2 * len(me.edges), np.int64)
    me.edges.foreach_get("vertices", ev)
    ev = np.sort(ev.reshape(-1, 2), 1)
    sh = np.sort(np.array(sharp, np.int64).reshape(-1, 2), 1)
    key = lambda e: e[:, 0] * (len(V) + 1) + e[:, 1]
    me.attributes.new("sharp_edge", "BOOLEAN", "EDGE").data.foreach_set("value", np.isin(key(ev), key(sh)))
    bm = bmesh.new()
    bm.from_mesh(me)
    seam = [v for v in bm.verts if v.is_boundary]
    bmesh.ops.remove_doubles(bm, verts=seam, dist=2e-6)
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    return ob


def oriented(V, F, away):
    """Faces wound so they look away from the point `away` (judged on the middle face)."""
    f = F[len(F) // 2]
    if np.cross(V[f[1]] - V[f[0]], V[f[-1]] - V[f[0]]) @ (V[list(f)].mean(0) - away) < 0:
        return [tuple(reversed(q)) for q in F]
    return F


def build_tongue(g):
    """The tongue's padded top, standing 12 mm over the rim between the facings."""
    ff, c = g.form.ff, g.c
    half = 0.5 * BF.GAP[1] + 5.0
    a = np.linspace(-half, half, 15)
    P, N = g.across(np.zeros(15), a, -1.0)
    V, F = [], []
    for k, z in enumerate(np.linspace(-14.0, 12.0, 9)):
        V.append(P + np.array([0.0, 0.0, 1.0]) * np.minimum(z, 12.0 - 9.0 * np.abs(a / half) ** 4)[:, None] + ff.u * 2.5 * smoothstep(-4, 12, z))
    V = np.vstack(V)
    F = [(i * 15 + j, i * 15 + j + 1, (i + 1) * 15 + j + 1, (i + 1) * 15 + j) for i in range(8) for j in range(14)]
    return V, oriented(V, F, ff.xyz(*g.form.rim_c, RIM_Z))


def build_collar(g):
    """The padded collar: a roll round the rim from one facing round the back to the other."""
    R, A = g.P[-1], g.a[-1]
    half = 0.5 * BF.GAP[1] + 3.0
    n = 90
    x = np.linspace(half, A[-1] * 2 - half, n)         # from the lateral facing round the back
    ring = np.vstack([R[:-1], R[:-1]])
    arc = np.concatenate([A[:-1], A[:-1] + 2 * A[-1]])
    o = np.argsort(arc)
    Pk = np.column_stack([np.interp(x, arc[o], ring[o, k]) for k in range(3)])
    ct = g.form.ff.xyz(*g.form.rim_c, RIM_Z)
    O = Pk - ct
    O[:, 2] = 0
    O = BF.unit(O)
    V, k = [], 12
    for i in range(n):
        sc = min(1.0, 0.5 + 0.5 * min(i, n - 1 - i) / 4.0)
        for q in range(k):
            b = 2 * math.pi * q / k
            V.append(Pk[i] + O[i] * (0.5 * COLLAR["thick"] * sc * math.cos(b) + 1.5)
                     + np.array([0, 0, 0.5 * COLLAR["tall"] * (0.6 + 0.4 * sc) * math.sin(b) - 0.5 * COLLAR["tall"] + 6.0]))
    V = np.array(V)
    F = [(i * k + q, (i + 1) * k + q, (i + 1) * k + (q + 1) % k, i * k + (q + 1) % k) for i in range(n - 1) for q in range(k)]
    f = F[len(F) // 2]
    cen = V[(n // 2) * k:(n // 2 + 1) * k].mean(0)
    if np.cross(V[f[1]] - V[f[0]], V[f[3]] - V[f[0]]) @ (V[list(f)].mean(0) - cen) < 0:
        F = [tuple(reversed(q)) for q in F]
    F += [tuple(range(k)), tuple(range((n - 1) * k + k - 1, (n - 1) * k - 1, -1))]
    return V, F


def build_eyelets(g, S, tops, coll, side):
    """Seven rolled eyelets a side (four on the facing, three on the cuff), each seated a little unevenly. Returns the object
    and {(pair, side): the lace's point}."""
    from lib import gear_hardware as GH
    L, A = BF.pair_places(g)
    ey = GH.eyelet(flange_d=11.5, hole_d=6.0, proud=0.9, barrel_d=7.6)
    out, holes = [], {}
    for k in range(len(L)):
        up = g.across(np.array([L[k] - 4.0]), np.array([0.0]))[0][0] - g.across(np.array([L[k] + 4.0]), np.array([0.0]))[0][0]
        for sg in (1.0, -1.0):
            P, N = g.across(np.array([L[k]]), np.array([sg * A[k]]), tops[k])
            M = _out_frame(GH.frame_on(S, P[0], up, seed=(0 if side == "L" else 50) + 3 * k + int(sg > 0), seat_mm=0.5, tilt_deg=3.0), N[0])
            out.append(GH.conform(ey, S, M).transformed(M))
            holes[(k, sg)] = M[:3, 3] - M[:3, 2] * 0.5
    ob = GH.to_object(f"Boot.{side}.Eyelets", GH.Piece.join(out, bevel=ey.bevel), part="Boot", coll=coll)
    from lib import materials as M
    M.assign(ob, "Metal.Gunmetal", part="Boot", variant="Metal.Eyelet", **EYELET)
    return ob, holes



# --------------------------------------------------------------------------- hardware, strap

STRAP_H, STRAP_W, STRAP_T, STRAP_SO = 141.0, 17.0, 1.6, 0.8     # the cuff's strap: drawn at h 125-155 on the right boot
LOCK_PHI, KEEPER_PHI = 150.0, 84.0                              # spec 02 §0 item 5


def _surface(ob):
    from lib import sweep
    return sweep.Surface(ob)


def _rest_z(ff, h, s):
    """Rest z of a height h above the floor (the pose's sole plane, no toe spring) at station s."""
    return h + (-HEEL_SEAT + ff.k * (s - ff.s_seat))


def shaft_point(S, last, ff, phi_deg, h, out=0.0):
    """The upper's surface point at spec 02's phi (0 the toe side, + lateral, 180 the back) and height h: a ray
    from the shaft's axis outward. Returns (point, normal) in world mm."""
    zc = _rest_z(ff, h, float(np.interp(h - 36.0, last.zs, last.cs)))
    cs, ct = float(np.interp(zc, last.zs, last.cs)), float(np.interp(zc, last.zs, last.ct))
    a = math.radians(phi_deg)
    d = math.cos(a) * ff.u + math.sin(a) * ff.t
    o = ff.xyz(cs, ct, zc)
    hit = S.ray(o, d / np.linalg.norm(d), 250.0)
    if hit is None or hit[0] is None:
        raise RuntimeError(f"no shaft surface at phi {phi_deg}, h {h}")
    p, n = np.asarray(hit[0], float), np.asarray(hit[1], float)
    return p + n * out, n


def phi_of(last, ff, P, h):
    zc = _rest_z(ff, h, float(np.interp(h - 36.0, last.zs, last.cs)))
    cs, ct = float(np.interp(zc, last.zs, last.cs)), float(np.interp(zc, last.zs, last.ct))
    return math.degrees(math.atan2(float(ff.t_of(P)[0]) - ct, float(ff.s_of(P)[0]) - cs))


def _out_frame(M, outward):
    """frame_on's frame with +Z turned to the outward side (the stays' mesh normals are not reliably outward)."""
    if M[:3, 2] @ outward < 0:
        M = M.copy()
        M[:3, 2] = -M[:3, 2]
        M[:3, 1] = np.cross(M[:3, 2], M[:3, 0])
    return M


def build_strap(S, last, ff, g, coll, side):
    """The drawing's cuff strap (spec 02 §4.10, take 1's lib_gear.build_strap on the real boot): a three-quarter
    ring at h 158 from under the medial stay round the heel to a ladder-lock at phi 150, the lateral strap from under
    the lateral stay back through the lock and forward on itself through the lateral keeper as the tail; two
    leather keepers at phi +-72; tacks at the folds and anchors."""
    from lib import gear_hardware as GH, gear_webbing as GW, gn_stitches as GS, sweep
    h, w, t, so = STRAP_H + (0.0 if side == "L" else 1.5), STRAP_W, STRAP_T, STRAP_SO
    sd = 0 if side == "L" else 40
    # the ends are sewn down behind the cuff's eyelets
    Lq = float(g.Lrow[np.argmin(np.abs(ff.h_of(g.P[:, g.c]) - h - 6.0))])
    edge = {}
    for sgn in (1.0, -1.0):
        P, _ = g.across(np.array([Lq]), np.array([sgn * (0.5 * float(g.gap(Lq)) + 21.0)]))
        edge[sgn] = phi_of(last, ff, P, h)
    pb, nb = shaft_point(S, last, ff, LOCK_PHI, h)
    fwd = shaft_point(S, last, ff, LOCK_PHI - 10.0, h)[0] - shaft_point(S, last, ff, LOCK_PHI + 10.0, h)[0]
    lock = GH.ladder_lock(24.0, 18.0, 3.0, 3.0, 2, arch=1.2, edge_r=1.1)
    M = GH.frame_on(S, pb, (0.0, 0.0, 1.0), lift=6.3)
    y = sweep._unit(fwd - (fwd @ M[:3, 2]) * M[:3, 2])
    x = np.cross(y, M[:3, 2])
    M[:3, 0], M[:3, 1] = x, y
    lock_ob = GH.to_object(f"Boot.{side}.Buckle", lock, matrix=M, material="Metal.Gunmetal", part="Boot", coll=coll)
    rear_bar = M[:3, :3] @ np.array([0.0, -7.5, 1.2 * (1 - (15.0 / 18.0) ** 2)]) + M[:3, 3]
    gap = 3.4
    s_end = float(nb @ (rear_bar - pb)) - (t + gap / 2.0)
    e_m = edge[-1.0]
    phis = [e_m, e_m - 14.0, -90.0, -125.0, -160.0, 180.0, 165.0]
    ctrl = [shaft_point(S, last, ff, p, h)[0] for p in phis]
    end = rear_bar - nb * (t + gap / 2.0)
    path_m = sweep.surface_path(S, ctrl + [end - nb * s_end], standoff=[so] * len(phis) + [s_end], step=1.0)
    strap_m = GW.strap(path_m, w, t, roll_deg=0.4, z_jitter=0.3, seed=5 + sd)
    sweep.fold_end(strap_m, 12.0, gap=gap)
    tail_so = so + t + 0.3
    e_l = edge[1.0]
    p_in = sweep.surface_path(S, [shaft_point(S, last, ff, p, h)[0] for p in (e_l, 75.0, 100.0, 120.0, 140.0, 152.0)],
                              standoff=so + t, step=1.0)
    path_in = sweep.Path(p_in.co, -p_in.normal, True, p_in.on, False, p_in.surface, p_in.standoff)
    path_out = sweep.surface_path(S, [shaft_point(S, last, ff, p, h)[0] for p in (146.0, 130.0, 100.0, KEEPER_PHI,
                                                                                  KEEPER_PHI - 20.0, KEEPER_PHI - 30.0)],
                                  standoff=tail_so, step=1.0)
    joined = sweep.Path.join([path_in, path_out])
    slots = [GH.through(lock, 0, thickness=t, direction=1, wrap=-1, snug=True), GH.over(lock, 1, direction=1),
             GH.through(lock, 1, thickness=t, direction=-1, wrap=1, snug=True)]
    threaded = sweep.thread(joined, lock_ob, slots, lead=5.0, clear=0.3)
    strap_l = GW.strap(threaded, w, t, roll_deg=0.4, z_jitter=0.25, seed=6 + sd)
    sweep.fold_end(strap_l, 10.0)
    straps = GW.webbing(f"Boot.{side}.Strap", [strap_m, strap_l], part="Boot", coll=coll)
    keepers, kst = [], []
    for phi, standoff in ((KEEPER_PHI, 5.2), (-KEEPER_PHI, 3.4)):
        c, n = shaft_point(S, last, ff, phi, h)
        along = shaft_point(S, last, ff, phi + 3.0, h)[0] - shaft_point(S, last, ff, phi - 3.0, h)[0]
        keepers.append(GW.keeper(S, c, along, span=19.5, width=12.0, thickness=2.0, standoff=standoff, tab=8.0,
                                 seed=int(phi) + sd))
    kob = GW.webbing(f"Boot.{side}.Keepers", [k.strip for k in keepers], part="Boot", coll=coll, bevel=0.5,
                     material="Leather.Boot.FullGrain")
    for k, kp in enumerate(keepers):
        kst.append(kp.box_x(kob, size=(6.0, 9.0), pitch=2.4, seed=7 + k + sd))
    tacks = [GW.fold_tack(straps, strap_l, length=12.0, width=4.0, seed=1 + sd),
             GW.fold_tack(straps, strap_m, length=12.0, width=4.0, from_end=7.5, seed=2 + sd)]
    pen = {nm: round(sweep.penetration(sw, S)["max_mm"], 2) for nm, sw in (("medial", strap_m), ("lateral", strap_l))}
    info = {"h": h, "anchor_phi": [round(e_m, 1), round(e_l, 1)], "lock_phi": LOCK_PHI, "keeper_phi": KEEPER_PHI,
            "into_boot_mm": pen, "tightest_bend_mm": round(threaded.min_bend_radius(), 2)}
    return [straps, kob, lock_ob], kst, tacks, info


def build_stitches(rows, coll, side, extra):
    from lib import gn_stitches as GS
    p0, p1, n = BF.stitch_rows(rows)
    st = GS.Stitches.join([GS.Stitches(p0, p1, n)] + extra)
    return GS.stitch_object(f"Boot.{side}.Stitches", st, part="Boot", radius=0.42, sink=0.05, bow=0.25, coll=coll, **THREAD), len(st)


# --------------------------------------------------------------------------- materials


def grid_weights(smooth, side, body, rig, coll):
    """The skin's weights on the unworn form, smoothed over it: one weight field for every layer of the boot. (Taken per
    object from the nearest skin, two leathers a millimetre apart, or two neighbours either side of the ankle's hollow,
    landed on different faces and the posed ankle tore into steps.) Returns (points mm, weights, group names)."""
    P = smooth.P[::2, ::2]
    n = np.arange(P.shape[0] * P.shape[1]).reshape(P.shape[:2])
    P = P.reshape(-1, 3)
    F = np.stack([n[:-1, :-1], n[:-1, 1:], n[1:, 1:], n[1:, :-1]], -1).reshape(-1, 4).tolist()
    ob = C.mesh_object("Aux.Weights", P, F, coll)
    C.bind(ob, body, rig, collapse={"toe*": f"foot.{side}"})
    names = [g.name for g in ob.vertex_groups]
    W = np.zeros((len(P), len(names)))
    for v in ob.data.vertices:
        for e in v.groups:
            W[v.index, e.group] = e.weight
    W = W.reshape(*n.shape, -1)
    import bpy
    bpy.data.objects.remove(ob, do_unlink=True)
    for _ in range(60):
        A = W.copy()
        A[:, 1:-1] = 0.5 * W[:, 1:-1] + 0.25 * (W[:, :-2] + W[:, 2:])
        A[1:-1] = 0.5 * A[1:-1] + 0.25 * (A[:-2] + A[2:])
        A[:, 0] = A[:, -1] = 0.5 * (A[:, 0] + A[:, -1])
        W = A
    W = W.reshape(-1, len(names))
    return P, W / np.maximum(W.sum(1, keepdims=True), 1e-9), names


def bind_field(ob, field, rig):
    """Bound to the rig by grid_weights' field: each vertex the inverse-distance mean of its four nearest form points."""
    import bmesh
    from mathutils import kdtree
    P, W, names = field
    kd = kdtree.KDTree(len(P))
    for i, p in enumerate(P):
        kd.insert(p, i)
    kd.balance()
    for n in names:
        if n not in ob.vertex_groups:
            ob.vertex_groups.new(name=n)
    gi = [ob.vertex_groups[n].index for n in names]
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    dl = bm.verts.layers.deform.verify()
    for v in bm.verts:
        near = kd.find_n(v.co * 1000.0, 4)
        k = np.array([1.0 / (d + 0.3) for _, _, d in near])
        w = (W[[i for _, i, _ in near]] * k[:, None]).sum(0) / k.sum()
        for j, x in zip(gi, w):
            if x > 1e-4:
                v[dl][j] = float(x)
    bm.to_mesh(ob.data)
    bm.free()
    arm = ob.modifiers.new("Armature", "ARMATURE")
    arm.object = rig
    while ob.modifiers[0] != arm:
        ob.modifiers.move(len(ob.modifiers) - 1, 0)
    ob.parent = rig
    ob.matrix_parent_inverse = rig.matrix_world.inverted()


def set_loop_uv(ob, corner_uv):
    """corner_uv: one (u, v) per face corner in polygon order; returns False if the mesh's loops differ."""
    me = ob.data
    if len(corner_uv) != len(me.loops):
        return False
    lay = me.uv_layers.get("UV.Real") or me.uv_layers.new(name="UV.Real")
    lay.data.foreach_set("uv", np.asarray(corner_uv, np.float32).ravel())
    return True


def vertex_uv(ob, uv):
    """Per-vertex UV.Real (metres) spread to the loops."""
    me = ob.data
    vi = np.empty(len(me.loops), np.int64)
    me.loops.foreach_get("vertex_index", vi)
    return set_loop_uv(ob, np.asarray(uv)[vi])


def strip_uv(V):
    """A plain metric UV for a strip or tube built row by row: arc length along the first two axes it spans
    (principal components), good enough for a grain or weave at real scale."""
    c = V.mean(0)
    _, _, vt = np.linalg.svd(V - c, full_matrices=False)
    return (V - c) @ vt[:2].T * 0.001


def placed_wear(mat, worn=None, soil=None):
    """Spliced into a library material ahead of its grime and dust: the point attributes `worn` (turned edges, crests, the
    toe) rub the finish through to a paler, rougher leather, `soil` (the foot of an edge, creases, over the welt) packs
    dirt in; both broken by a noise so neither draws a line."""
    from lib import mat_core as K, mat_catalogue as MC
    nb = K.NodeBuilder(mat.node_tree)
    if mat.node_tree.nodes.get("Boot.PlacedWear"):
        return
    first = next(n for n in mat.node_tree.nodes if n.type == "GROUP" and n.node_tree.name.startswith("MG.Weather."))
    take = lambda k: (first.inputs[k].links[0].from_socket if first.inputs[k].links else
                      (tuple(first.inputs[k].default_value)[:3] if k == "Base Color" else first.inputs[k].default_value))
    col, r = take("Base Color"), take("Base Roughness")
    lo, hi = K.NOISE_BANDS[3]
    for key, w in (("worn", worn), ("soil", soil)):
        if w is None:
            continue
        n = nb.map_range(nb.noise(nb.coords("Object"), 1000.0 / w["noise_mm"], detail=3.0), lo, hi, 0.0, 1.0)
        m = nb.math("MULTIPLY", nb.math("MULTIPLY", nb.attr(key), nb.smoothstep(n, w["lo"], w["hi"])), w["amount"], clamp=True)
        col = nb.mix(m, col, MC.hex_to_linear(w["hex"]))
        r = nb.mix(m, r, w["rough"], kind="FLOAT")
    mat.node_tree.links.new(col, first.inputs["Base Color"])
    mat.node_tree.links.new(r, first.inputs["Base Roughness"])
    nb.node("NodeFrame").name = "Boot.PlacedWear"


def apply_library(built, side, g):
    """Dark, oiled full-grain leather on every leather piece, a woven lining, a duller leather tongue, black rubber, the
    lace; the dust zones and the placed wear. Returns the materials' names."""
    from lib import materials as M
    ff = g.form.ff
    pts = lambda ob: np.array([tuple(v.co) for v in ob.data.vertices]) * 1000.0

    def attr(ob, name, x):
        a = ob.data.attributes.get(name) or ob.data.attributes.new(name, "FLOAT", "POINT")
        a.data.foreach_set("value", np.broadcast_to(np.asarray(x, np.float32), (len(ob.data.vertices),)).copy())

    def zones(ob, P):
        s, h = ff.s_of(P), ff.h_of(P)
        M.wear_zones(ob, "boot.toe", {"toe": smoothstep(180.0, 215.0, s), "vamp": 0.9 * smoothstep(120.0, 165.0, s),
                                      "quarters": 1.6 * smoothstep(80.0, 50.0, h)})

    def leather(ob, faces=None):
        P = pts(ob)
        s, t, h = ff.s_of(P), ff.t_of(P), ff.h_of(P)
        n = len(P)
        d = np.empty(n, np.float32)
        ob.data.attributes["edge_d"].data.foreach_get("value", d)
        toe = smoothstep(228.0, 268.0, s)
        attr(ob, "worn", np.maximum(np.exp(-d / 1.3), 0.32 * toe))
        attr(ob, "polish", np.maximum.reduce([0.8 * smoothstep(195.0, 225.0, s), 0.8 * smoothstep(60.0, 35.0, s) * smoothstep(125.0, 105.0, h),
                                              np.full(n, 0.35)]))
        placed_wear(M.assign(ob, "Leather.Boot.FullGrain", part="Boot", faces=faces, **LEATHER), WORN, SOIL)
        zones(ob, P)

    up = built["Upper"]
    fm = np.empty(len(up.data.polygons), np.int32)
    up.data.polygons.foreach_get("material_index", fm)
    leather(up, np.nonzero(fm == 0)[0])
    placed_wear(M.assign(up, "Cordura.500D.Black", part="Boot", faces=np.nonzero(fm == 1)[0], **TEXTILE), None, SOIL)
    placed_wear(M.assign(up, "Leather.Boot.FullGrain", part="Boot", variant="Leather.Tongue", faces=np.nonzero(fm == 2)[0], **TONGUE), None, SOIL)
    leather(built["Stays"])
    for k in ("Tongue", "Collar"):
        ob = built[k]
        vertex_uv(ob, strip_uv(pts(ob)))
        M.assign(ob, "Cordura.500D.Black", part="Boot", **TEXTILE)
        M.wear_zones(ob, "boot.toe", {"collar_top": 1.0})
    ob = built["Rand"]
    d = np.empty(len(ob.data.vertices), np.float32)
    ob.data.attributes["edge_d"].data.foreach_get("value", d)
    attr(ob, "worn", np.maximum(0.9 * np.exp(-d / 2.0), 0.22)), attr(ob, "soil", 0.0)
    placed_wear(M.assign(ob, "Rubber.Rand.Black", part="Boot", variant="Rubber.Wall", **WALL), WORN, SOIL)
    M.wear_zones(ob, "boot.toe", {"bumper_top": 1.0})
    so = built["Sole"]
    sm = np.empty(len(so.data.polygons), np.int32)
    so.data.polygons.foreach_get("material_index", sm)
    P = pts(so)
    over = P[:, 2] - ff.z_top(ff.s_of(P))
    attr(so, "worn", 0.7 * smoothstep(-4.0, -1.0, over)), attr(so, "soil", 0.8 * np.maximum(smoothstep(-2.0, 1.0, over), smoothstep(-6.5, -4.6, over) * smoothstep(-3.4, -4.4, over)))
    placed_wear(M.assign(so, "Rubber.Rand.Black", part="Boot", variant="Rubber.Wall", faces=np.nonzero(sm == 0)[0], **WALL), WORN, SOIL)
    M.assign(so, "Rubber.Outsole.Black", part="Boot", faces=np.nonzero(sm == 1)[0], **TREAD)
    M.wear_zones(so, "boot.toe", {"quarters": 1.6})
    M.assign(built["Lugs"], "Rubber.Rand.Black", part="Boot", variant="Rubber.Wall", **WALL)
    attr(built["Lugs"], "worn", 0.3), attr(built["Lugs"], "soil", 0.35)
    la = built["Laces"]
    vertex_uv(la, strip_uv(pts(la)))
    M.assign(la, "Lace.Nylon.Black", part="Boot", **LACE)
    M.wear_zones(la, "boot.toe", {"laces": 1.0})
    for ob in built.values():
        ob["wear_dust_scale"] = DUST_SIDE[side]
        used = np.empty(len(ob.data.polygons), np.int32)
        ob.data.polygons.foreach_get("material_index", used)
        used = set(used.tolist())
        for i in range(len(ob.data.materials) - 1, -1, -1):      # the flat slots the library replaced
            if i not in used and i == len(ob.data.materials) - 1:
                ob.data.materials.pop(index=i)
    return sorted({m.name for ob in built.values() for m in ob.data.materials if m})


# --------------------------------------------------------------------------- main


def _isolate_foot(body, side, top_mm=300.0):
    """One foot of the evaluated rest body below top_mm, as a render copy (the other foot hidden from X-ray views)."""
    import bmesh
    import bpy
    sg = 1.0 if side == "L" else -1.0
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(body.evaluated_get(dg), depsgraph=dg)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not (sg * v.co.x > 0.03 and v.co.z < top_mm / 1000.0)],
                     context="VERTS")
    bm.to_mesh(me)
    bm.free()
    for poly in me.polygons:
        poly.use_smooth = True
    return bpy.data.objects.new(f"Aux.Foot.{side}", me)


def slice_edges(V, F, axis, value):
    """Points where the mesh's edges cross the plane coordinate[axis] = value (V (n, 3), F faces)."""
    E = C.edges_of(F)
    a, b = V[E[:, 0], axis] - value, V[E[:, 1], axis] - value
    m = a * b < 0
    u = a[m] / (a[m] - b[m])
    return V[E[m, 0]] + (V[E[m, 1]] - V[E[m, 0]]) * u[:, None]


def sections(body, lasts, uppers, path):
    """Section data in frame F for the left and right feet (JSON for the plotting step, renders/boots/sections_*.png):
    the long section through the 2nd toe's axis (x 0), across the ball line, across the heel 35 mm ahead of the
    pternion; the loaded bare foot, the last, and the upper's outer surface."""
    import bpy
    from stages.foot import footmetrics as fm, sock as SK
    fm._INDEX.clear()
    out = {}
    for side, rec in lasts.items():
        f = rec["frame"]
        plates = [bpy.data.objects[n] for n in (f"Foot.{side}.Nail.{k}" for k in range(1, 6)) if n in bpy.data.objects]
        Vf, Tf = SK.skin_read(body, f, 1.0, plates)
        G = rec["G_f"].reshape(-1, 3)
        Vu, Fu = uppers[side]
        Uf = f.to_f(Vu)
        b1, b5 = rec["markers_f"]["Ball1"], rec["markers_f"]["Ball5"]
        yb = 0.5 * (b1[1] + b5[1])
        cuts = {"long_x0": (0, 0.0, (1, 2)), "ball": (1, yb, (0, 2)), "heel": (1, -35.0, (0, 2))}
        o = {}
        for name, (ax, val, keep) in cuts.items():
            o[name] = {"skin": slice_edges(Vf, [tuple(t) for t in Tf], ax, val)[:, list(keep)].round(2).tolist(),
                       "last": slice_edges(G, rec["faces"], ax, val)[:, list(keep)].round(2).tolist(),
                       "upper": slice_edges(Uf, Fu, ax, val)[:, list(keep)].round(2).tolist(),
                       "axes": ["xyz"[k] for k in keep], "at": round(float(val), 2)}
        o["insole_z"] = rec["insole_z"]
        o["measure"] = rec["measure"]
        out[side] = o
    with open(path, "w") as fh:
        json.dump(out, fh)
    return path


def render_round3(coll, lasts_path, extra, say):
    """The round's renders: rest clay x3 and the hero crops (render_part), closeups of the left boot (lateral, front
    three-quarter, medial-back, below, the throat and laces, the right boot's medial profile), and the left last
    over the foot in X-ray (lateral and top)."""
    import bpy
    C.render_part(TAG, coll, (0, -40, 90), (700, 420), crops=("ref.boots_feet", "ref.soldier_full"))
    rig_ = bpy.data.objects[C.RIG]
    C.rest_pose(rig_)
    out_dir = os.path.join(C.RENDERS, TAG)
    for side, views in (("L", None), ("R", None)):
        sc_ = bpy.data.collections.new(f"Aux.Boot{side}")
        bpy.context.scene.collection.children.link(sc_)
        for o in coll.all_objects:
            if f".{side}." in o.name:
                sc_.objects.link(o)
        ff = extra[side]["ff"]
        cen = ff.xyz(140.0, 20.0, 60.0)
        if side == "L":
            g = extra[side]["grid"]
            q = g.across(np.array([g.e1_L * 0.6]), np.array([0.0]))[0][0]
            shots = (("L_lateral", ff.t * 1.0 + np.array([0, 0, 0.12]), cen, 1150.0, 85.0),
                     ("L_front34", ff.u * 0.75 + ff.t * 0.55 + np.array([0, 0, 0.35]), cen, 1150.0, 85.0),
                     ("L_medial_back", -ff.u * 0.6 - ff.t * 0.7 + np.array([0, 0, 0.3]), cen, 1150.0, 85.0),
                     ("L_rear", -ff.u + np.array([0, 0, 0.15]), cen, 1150.0, 85.0),
                     ("L_below", np.array([0.0, 0.0, -1.0]) + ff.t * 0.02, cen, 1150.0, 85.0),
                     ("L_throat", ff.u * 0.8 + ff.t * 0.2 + np.array([0, 0, 0.45]), q, 420.0, 85.0),
                     ("L_laces_front", ff.u * 1.0 + np.array([0, 0, 0.25]), q, 520.0, 85.0))
        else:
            shots = (("R_medial", -ff.t * 1.0 + np.array([0, 0, 0.12]), cen, 1150.0, 85.0),
                     ("R_front34", ff.u * 0.75 - ff.t * 0.55 + np.array([0, 0, 0.35]), cen, 1150.0, 85.0))
        for name, d, tgt, dist, lens in shots:
            d = d / np.linalg.norm(d)
            restore = C.visible_only([sc_], keep_body=False)
            C._workbench(bpy.context.scene, "OBJECT", bg=(0.86, 0.86, 0.84))
            for ob in sc_.all_objects:
                ob.color = (*(ob.get("sgt_clay") or (0.4, 0.4, 0.4)), 1.0)
            cam = C._aux_camera()
            bpy.context.scene.camera = cam
            cam.data.type, cam.data.lens, cam.data.sensor_fit = "PERSP", lens, "AUTO"
            bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y = 1100, 800
            C._look(cam, np.asarray(tgt) + d * dist, tgt)
            C._render(os.path.join(out_dir, f"{TAG}_closeup_{name}.png"))
            restore()
        bpy.data.collections.remove(sc_)
    # the left last over the bare foot (X-ray), lateral and from above, then the boot over the last
    with bpy.data.libraries.load(lasts_path, link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n == "Boot.L.Last"]
    lc = bpy.data.collections.new("Aux.Last")
    bpy.context.scene.collection.children.link(lc)
    for ob in dst.objects:
        lc.objects.link(ob)
        ob.hide_render = False
        ob["sgt_clay"] = (0.35, 0.55, 0.85)
    sc = bpy.context.scene
    ff = extra["L"]["ff"]
    cen = ff.xyz(150.0, 5.0, 40.0)
    body = bpy.data.objects[C.BODY]
    foot = _isolate_foot(body, "L")
    lc.objects.link(foot)
    nails = [o for o in bpy.data.objects if o.name.startswith("Foot.L.Nail.")]
    for name, d, with_boot in (("last_L_lateral", ff.t * 1.0, False), ("last_L_top", np.array([0.0, 0.0, 1.0]) + ff.u * 0.01, False),
                               ("last_L_in_boot_lateral", ff.t * 1.0, True)):
        keep = [lc] + ([coll] if with_boot else [])
        restore = C.visible_only(keep, keep_body=False)
        for o in nails:
            o.hide_render = False
        C._workbench(sc, "OBJECT", bg=(0.95, 0.95, 0.94))
        sh = sc.display.shading
        sh.show_xray, sh.xray_alpha = True, 0.35
        for o in lc.all_objects:
            o.color = (0.35, 0.55, 0.85, 1.0)
        foot.color = (0.85, 0.45, 0.40, 1.0)
        if with_boot:
            for o in coll.all_objects:
                o.hide_render = not o.name.startswith("Boot.L.")
                o.color = (0.3, 0.3, 0.3, 1.0)
        cam = C._aux_camera()
        sc.camera = cam
        cam.data.type, cam.data.ortho_scale, cam.data.sensor_fit = "ORTHO", 0.36, "AUTO"
        sc.render.resolution_x, sc.render.resolution_y = 1200, 900 if "top" not in name else 1000
        C._look(cam, cen + d / np.linalg.norm(d) * 1500.0, cen)
        C._render(os.path.join(out_dir, f"{TAG}_{name}.png"))
        sh.show_xray = False
        restore()
    bpy.data.collections.remove(lc)


def _args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

    def opt(name, default):
        return argv[argv.index(name) + 1] if name in argv else default
    return argv, opt


def main():
    import bpy
    import time
    from stages.foot import marks, sock as SK
    from lib import gn_stitches as GS
    t0 = time.perf_counter()
    args, opt = _args()
    base = opt("--base", None)
    if base:
        C.BASE_BLEND = os.path.join(C.PROJECT, base)
    tag = opt("--tag", TAG)
    body, rig = C.open_base()
    FootFrame.LANDMARKS = marks.foot_landmarks(body)
    coll = C.part_collection(PART, "Part.Boots")
    bvh0 = C.skin_bvh(C.body_data(body))
    flat = lambda k, h, r=0.5: C.flat_material(f"Boot.Mat.{k}", h, r)
    mats = {k: flat(k, h) for k, h in (("Leather", "#201e1c"), ("Textile", "#1c1b1a"), ("Rubber", "#151515"), ("Lace", "#333129"))}
    say = lambda *a: C.say(TAG, *a)
    lasts, knit = build_socks_and_lasts(body, rig, coll, say)
    say(f"socks and lasts in {time.perf_counter() - t0:.1f} s")
    objs, meas, extra, uppers = [], {}, {}, {}
    for side in ("L", "R"):
        ff = FootFrame(side)
        form = BF.Form(ff)
        g = BF.Grid(form, RIM_Z)
        moved = g.clear(lambda V: robust_signed(V, bvh0), SOCK_CLEAR)
        bl = C.bvh_from(lasts[side]["G_w"].reshape(-1, 3), lasts[side]["faces"] if lasts[side]["frame"].s > 0 else
                        [tuple(reversed(q)) for q in lasts[side]["faces"]])
        sel = g.hz.reshape(-1) > 0
        dl, _ = C.signed_dist(g.P.reshape(-1, 3)[sel], bl)
        say(f"{side}: grid {g.nr} x {g.nc}; {moved[0]} points moved clear of the skin (max {moved[1]:.1f} mm at s, t, h {moved[2]}); the form to the "
            f"last: min {dl.min():.1f}, 5th percentile {np.percentile(dl, 5):.1f} mm")
        smooth = g.copy()                              # the unworn form: what the laces lie over
        BF.shape(g, side)
        parts, tops, info = BF.construct(g)
        built, P_ = {}, f"Boot.{side}."
        slot = lambda kind, p, k: 0 if kind != "base" else (2 if k < len(p["tongue"]) and p["tongue"][k] else 1)
        built["Upper"] = piece_object(P_ + "Upper", [parts[k] for k in ("Lining", "Quarter", "Binding", "Counter", "Overlay", "Overlay2",
                                                                       "ToeCap")], coll, [mats["Leather"], mats["Textile"], mats["Textile"]], slot)
        built["Stays"] = piece_object(P_ + "Stays", [parts["Stay"], parts["Cuff"]], coll, [mats["Leather"]], lambda *a: 0)
        built["Rand"] = piece_object(P_ + "Rand", [parts["Bumper"]], coll, [mats["Rubber"]], lambda *a: 0)
        V, F = build_tongue(g)
        built["Tongue"] = C.mesh_object(P_ + "Tongue", V, F, coll, mat=mats["Textile"])
        V, F = build_collar(g)
        built["Collar"] = C.mesh_object(P_ + "Collar", V, F, coll, mat=mats["Textile"])
        V, F, smat, lugs, sole = BF.build_sole(form)
        built["Sole"] = C.mesh_object(P_ + "Sole", V, F, coll, mats=[mats["Rubber"], mats["Rubber"]], face_mat=smat)
        built["Lugs"] = C.mesh_object(P_ + "Lugs", *lugs, coll, mat=mats["Rubber"])
        for k in ("Sole", "Lugs"):
            built[k].data.set_sharp_from_angle(angle=math.radians(28.0))
        S_st = C_surface(built["Stays"])
        built["Eyelets"], holes = build_eyelets(g, S_st, tops, coll, side)
        V, F = BF.build_laces(smooth, holes, tops, 7 if side == "L" else 19)
        built["Laces"] = C.mesh_object(P_ + "Laces", V, F, coll, mat=mats["Lace"])
        rows = [r for _, p in parts.values() for r in p["rows"]]
        kst, strap_info = [], {}
        try:
            cuff = C.mesh_object("Aux.Cuff", parts["Cuff"][1]["V"], parts["Cuff"][1]["F"], coll)
            sobs, kst, tacks, strap_info = build_strap(C_surface(cuff), form, ff, g, coll, side)
            built["Tacks"] = GS.tack_object(P_ + "Tacks", GS.Stitches.join(tacks), part="Boot", coll=coll)
            for ob in sobs:
                built[ob.name.split(".")[-1]] = ob
        except Exception as e:  # noqa: BLE001
            import traceback
            traceback.print_exc()
            say(f"{side}: strap failed ({type(e).__name__}: {e})")
        bpy.data.objects.remove(cuff, do_unlink=True)
        built["Stitches"], n_st = build_stitches(rows, coll, side, kst)
        try:
            say(f"{side}: library materials: {', '.join(apply_library(built, side, g))}")
        except Exception as e:  # noqa: BLE001 - the flat colours stay on any library problem
            import traceback
            traceback.print_exc()
            say(f"{side}: library materials failed ({type(e).__name__}: {e}); flat colours kept")
        field = grid_weights(smooth, side, body, rig, coll)
        for k, ob in built.items():
            ob["sgt_clay"] = CLAY.get(k, (0.30, 0.30, 0.31))
            bake_transform(ob)
            if k in ("Sole", "Lugs"):
                C.bind(ob, body, rig, only=[f"foot.{side}"],
                       collapse={"toe*": f"foot.{side}", f"lowerleg02.{side}": f"foot.{side}"})
            else:
                bind_field(ob, field, rig)
        sock = bpy.data.objects[f"Sock.{side}.Body"]
        C.bind(sock, body, rig)
        SK.add_modifiers(sock, knit)
        built["Sock"] = sock
        C.solidify(built["Tongue"], 6.0, inward=True)
        for k in ("Tongue", "Collar"):
            C.subsurf(built[k], 1)
        objs += list(built.values())
        o, s_ = sole["outline"], sole["s"]
        o = np.column_stack([o, np.zeros(len(o))])
        os_, ot = ff.s_of(o), ff.t_of(o)
        sec = [float(np.ptp(ot[np.abs(os_ - x) < 5.0])) for x in np.arange(os_.min() + 5.0, os_.max() - 5.0, 5.0)]
        h_c, s_c = ff.h_of(g.P[:, g.c]), ff.s_of(g.P[:, g.c])
        toe = (s_c > 200.0)
        meas[side] = {"outsole_length_mm": round(float(np.ptp(os_)), 1), "outsole_section_width_max_mm": round(max(sec), 1),
                      "outsole_width_at_ball_mm": round(float(np.ptp(ot[np.abs(os_ - ff.s_ball) < 6.0])), 1),
                      "outsole_width_at_heel_mm": round(float(np.ptp(ot[np.abs(os_ - 35.0) < 6.0])), 1),
                      "toe_crown_z_over_floor_mm": {int(x): round(float(np.interp(x, s_c[toe][::-1], (g.P[:, g.c, 2] - ff.z_bottom(s_c))[toe][::-1])), 1)
                                                    for x in (215, 230, 245, 260, 275, 288)},
                      "foot_length_mm": round(lasts[side]["measure"]["foot_length_mm"], 1), "s_ball_mm": round(ff.s_ball, 1),
                      "last": lasts[side]["measure"], "form_to_last_min_mm": round(float(dl.min()), 1),
                      "rim_above_floor_at_heel_mm": round(RIM_Z + HEEL_SEAT, 1),
                      "lowest_eyelets_h_mm": round(float(ff.h_of(g.across(np.array([g.e1_L]), np.array([0.0]))[0])[0]), 1),
                      "strap": strap_info, "stitches": n_st, "construction": info,
                      "vertices": {k: len(ob.data.vertices) for k, ob in built.items()}}
        extra[side] = {"ff": ff, "grid": g}
        q = np.arange(g.nr * g.nc).reshape(g.nr, g.nc)
        uppers[side] = (g.P.reshape(-1, 3), np.stack([q[:-1, :-1], q[:-1, 1:], q[1:, 1:], q[1:, :-1]], -1).reshape(-1, 4).tolist())
    sec_path = sections(body, lasts, uppers, os.path.join(C.PARTS_DIR, f"{tag}_sections.json"))
    lasts_path = os.path.join(C.PARTS_DIR, f"{tag}_lasts.blend")
    lcoll = save_lasts(lasts, lasts_path, say)
    check = [o for o in objs if o.name.endswith((".Upper", ".Collar", ".Tongue", ".Sole"))]
    rest = C.clearance(check, body, "rest")
    used = C.apply_hero_pose(rig)
    posed = C.clearance(check, body, "hero pose")
    floor = {}
    for side in ("L", "R"):
        Vp, _ = C.evaluated_world_mm(bpy.data.objects[f"Boot.{side}.Lugs"])
        Vq, _ = C.evaluated_world_mm(bpy.data.objects[f"Boot.{side}.Sole"])
        floor[side] = {"lug_min_z_mm": round(float(Vp[:, 2].min()), 1), "lug_p2_z_mm": round(float(np.percentile(Vp[:, 2], 2)), 1),
                       "sole_base_min_z_mm": round(float(Vq[:, 2].min()), 1)}
    say("posed soles:", json.dumps(floor))
    C.rest_pose(rig)
    say(json.dumps(meas, default=str))
    bpy.data.collections.remove(lcoll)
    C.save_part(tag, coll, {"round": 14, "base": os.path.relpath(C.BASE_BLEND, C.PROJECT), "measure_mm": meas,
                            "posed_soles": floor, "clearance_rest": rest, "clearance_posed": posed, "pose": used,
                            "lasts": os.path.relpath(lasts_path, C.PROJECT), "seconds": round(time.perf_counter() - t0, 1)})
    if "--no-render" not in args:
        render_round3(coll, lasts_path, extra, say)



def bake_transform(ob):
    """Move an object's own transform into its mesh (round 3: the ladder-lock came from gear_hardware with a
    matrix; common.load_part reads matrix_world from the freshly loaded cache before any depsgraph update, gets the
    identity and so put the buckles on the floor between the feet in the assembly). Round 4: common.save_part and
    load_part now carry object transforms themselves; this stays, harmless."""
    from mathutils import Matrix
    if ob.type != "MESH" or ob.parent is not None:
        return
    M = ob.matrix_basis.copy()
    if all(abs(M[i][j] - (1.0 if i == j else 0.0)) < 1e-9 for i in range(4) for j in range(4)):
        return
    ob.data.transform(M)
    ob.matrix_basis = Matrix.Identity(4)


def C_surface(ob):
    from lib import sweep
    return sweep.Surface(ob)


if __name__ == "__main__":
    main()
