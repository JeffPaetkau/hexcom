"""Shirt, round 1 blockout: a Crye G3 class combat shirt (snug knit torso tucked into the trousers, roomier
ripstop sleeves to hook-and-loop cuffs at the wrist) as an offset shell from the rest body, and a fleece
neck gaiter (280 mm tube, 3 mm wall) worn pushed down into three rolls. Notes: scripts/parts/shirt.md.

  "$SGT_BLENDER" -b --python scripts/parts/shirt.py [-- --no-render]
  -> cache/parts/shirt.blend (Part.Shirt: Shirt.Shell, Shirt.Gaiter), cache/parts/shirt.json, renders/shirt/

Shell: the torso, neck and arm skin (legs, head and hands excluded by bone weight) copied and refined,
pushed out by an ease field (torso 5 mm, sleeves 10 to 14 mm tapering to 5 at the cuff, blended by the arm
bones' weights), capped across the armpit, each sleeve segment moved toward its sectional convex hull,
smoothed, cut at the collar line, the tucked hem and both wrists, pushed out to a minimum clearance.
Gaiter, since 2026-12-24: shirt_scarf.py, called at the end of main(); it replaces the one described next.
Gaiter, round 1: rings round the neck axis from a seat ring on the clavicles to a saddle-shaped top (higher at the
back), each point a ray to the skin plus the shirt collar plus the rolls' profile.
Both bound to Morgan.Rig by weight transfer from Body.Mesh.
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cloth as K  # noqa: E402
import common as C  # noqa: E402
import shirt_mat  # noqa: E402
import shirt_sleeves as SLV  # noqa: E402
import shirt_wraps as WR  # noqa: E402

PART, TAG = "Shirt", os.environ.get("SGT_SHIRT_TAG", "shirt")     # shirt_dev: work in progress, outside the shared cache
TORSO_EASE = 5.0
TUCK_EASE = 2.0      # under the trousers' waistband the knit is pressed to the skin (round 1: 3.5, it showed through)
# Sleeve ease (mm off the skin) by arm parameter (0 shoulder, 1 elbow, 2 wrist). Round 9 (critics m11, m17, m39:
# "painted on"): a G3-class sleeve is cut full, about 20-30 mm of ease on the upper arm where the reference's arm
# carries its bulk, 24 at the elbow; it then draws in to the cuff inside the glove. Round 2's was 12-19.
# Round 10 (m8, m2: "a wetsuit over bloated upper arms", the figure stockier than the lean drawn man): round 9's 27-29 mm
# all round read as inflation, not slack. The upper sleeve comes back to 20-21 mm and the slack is shown as folds
# instead (SLEEVE_FOLDS): a real sleeve's surplus lies in gathers above the crook, not in an even balloon.
SLEEVE = [(-0.05, 6.0), (0.05, 7.5), (0.10, 3.0), (2.0, 3.0)]      # 2026-12-22: only the stub inside the new sleeve's head (shirt_sleeves.py)
# Round 9: the back spans the shoulder blades (m11: the scapulae showed through from behind): above the tuck and
# below the collar, behind the spine's line (y > BACK_SPAN["y0"]), each horizontal section moves out to its convex
# hull, plus a little ease, as a woven-backed shirt hangs from the shoulder blades.
ELBOW_RELAX = (0.70, 1.35, 40)    # round 9: arm-parameter band and Taubin passes that blend the two hulls at the elbow
BACK_SPAN9 = {"z": (1080.0, 1520.0), "y0": 15.0, "ease": 3.0, "ramp": 60.0, "smooth": 0}
# Round 10 (m8, m32: the back muscles show through from behind): the span starts lower (the lower back between the
# carrier and the waistband shows), with more ease, and the spanned back is relaxed (Taubin) so the lats and the spine's
# columns stop showing as relief; the tuck below 1060 is laid back on the skin as before.
# (first try from 1050 over 40: the spanned lower back stood 4.5 mm proud of the trousers' waistband, 84 vertices of
# the trousers inside the shirt in the pose; now from just over the waistband's top at the back, 1087)
BACK_SPAN = {"z": (1085.0, 1520.0), "y0": 15.0, "ease": 6.0, "ramp": 50.0, "smooth": 24}
COLLAR = {"co": (0.0, -60.0, 1542.0), "no": (0.0, -0.35, 1.0)}    # collar top: 1542 front, ~1584 back (under the gaiter)
COLLAR_SIDE = (48.0, 84.0, 60.0)      # |x| from, to; how much higher the collar line runs there (mm)
HEM_Z = 930.0                                                     # tucked hem, inside the trousers
# Round 10: the solve's lift 26 -> 20. With the slimmer upper sleeve the 26 mm surplus gathered at the elbow instead
# (elbow ease median 28, round 9 20) and pushed the right sleeve 10 mm out through the elbow pad's lower strap.
CUFF_BEYOND_WRIST = 8.0                                           # the cuff edge past the wrist joint (mm)
# The carrier's shoulder straps (carrier.py imports this): centre line |x| and pad width (mm). The gaiter is
# pressed flat under them.
STRAP = {"x": 140.0, "w": 64.0}
COLOURS = {"shirt": "#2c2927", "gaiter": "#383029"}   # the solid-view colours (round 1); Cycles uses MATERIALS
# Materials round (round 5, 2026-11-15): a G3-class combat shirt is FR jersey on the torso (under the carrier)
# and NYCO ripstop on the sleeves (faces outboard of the shoulder joints, sleeve_faces()); the gaiter fleece.
MATERIALS = {
    "Shirt.Mat.Shirt": ("Knit.Jersey.FR", "Shirt", {}),
}


def smoothstep(e0, e1, x):
    t = np.clip((np.asarray(x, float) - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def arm_param(V, side):
    """0 at the shoulder joint, 1 at the elbow, 2 at the wrist, by projection on the nearer arm segment."""
    sh, el, wr = C.bone_mm(f"upperarm01.{side}"), C.bone_mm(f"lowerarm01.{side}"), C.bone_mm(f"wrist.{side}")
    out = np.zeros(len(V))
    best = np.full(len(V), 1e9)
    for k, (a, b) in enumerate(((sh, el), (el, wr))):
        d = b - a
        t = np.clip(((V - a) @ d) / (d @ d), -0.5, 1.2)
        dist = np.linalg.norm(V - (a + np.outer(np.clip(t, 0, 1), d)), axis=1)
        m = dist < best
        out[m] = k + t[m]
        best[m] = dist[m]
    return out


def elbow_back(side):
    """The elbow joint (rest mm) and the unit direction from it to the point of the elbow: the rest arm is bent
    45 deg, so the joint lies off the shoulder-wrist line on the extensor side."""
    sh, el, wr = C.bone_mm(f"upperarm01.{side}"), C.bone_mm(f"lowerarm01.{side}"), C.bone_mm(f"wrist.{side}")
    d = wr - sh
    back = el - (sh + d * (((el - sh) @ d) / (d @ d)))
    return el, back / np.linalg.norm(back)


def build_shell(bd, bvh0, sim=True):
    V0 = bd["V"]
    leg = C.weight_sum(bd, lambda n: n.startswith(("upperleg", "lowerleg", "foot", "toe")))
    head = C.weight_sum(bd, lambda n: C.is_head(n) and not n.startswith("neck"))
    hand = C.weight_sum(bd, lambda n: n.startswith(("finger", "metacarpal")))
    keep = bd["in_body"] & ((leg < 0.5) | (V0[:, 2] > HEM_Z - 60)) & (head < 0.3) & (hand < 0.3) & (V0[:, 2] > HEM_Z - 120)
    V, F, _ = C.submesh(V0, bd["F"], keep)
    V, F, N = C.refine_on_skin(V, F, bvh0, cuts=1)
    C.say(TAG, f"shell region {len(V)} verts")
    # ease: torso, sleeves by arm parameter, blended by the arm bones' weights (nearest skin vertex)
    from mathutils.kdtree import KDTree
    kd = KDTree(len(V0))
    for i, v in enumerate(V0):
        kd.insert(v, i)
    kd.balance()
    near = np.array([kd.find(v)[1] for v in V])
    w_arm = C.weight_sum(bd, lambda n: n.startswith(("upperarm", "lowerarm", "wrist")))[near]
    w_arm = np.clip(w_arm * 1.3, 0, 1)
    off = TORSO_EASE - (TORSO_EASE - TUCK_EASE) * (1 - smoothstep(1060.0, 1100.0, V[:, 2]))  # pressed where tucked
    ps, pv = zip(*SLEEVE)
    for side, sg in (("L", 1.0), ("R", -1.0)):
        m = np.sign(V[:, 0]) == sg
        t = arm_param(V[m], side)
        sl = np.interp(t, ps, pv)
        off[m] = TORSO_EASE * (1 - w_arm[m]) + sl * w_arm[m]
    off = C.limit_by_gap(V, N, off, bvh0, share=0.5, floor=1.5)
    E = C.edges_of(F)
    off = C.smooth_field(off, E, iters=4)
    V1 = V + N * off[:, None]
    # sleeves hang: each segment toward its sectional convex hull
    for side, sg in (("L", 1.0), ("R", -1.0)):
        sh, el, wr = C.bone_mm(f"upperarm01.{side}"), C.bone_mm(f"lowerarm01.{side}"), C.bone_mm(f"wrist.{side}")
        m = np.sign(V[:, 0]) == sg
        t = np.zeros(len(V))
        t[m] = arm_param(V[m], side)
        for (a, b, lo, hi) in ((sh, el, 0.15, 1.0), (el, wr, 1.0, 1.72)):
            sel = m & (t >= lo) & (t < hi) & (w_arm > 0.7)
            V1 = C.convexify_along(V1, sel, a, b - a, slab=8.0, k=0.85)
    # round 9: the two segments' hulls met in a step at the elbow (the forearm's hull, which takes in the
    # olecranon, starts wider than the upper arm's ends: notes section 6 item 6); the sleeve is relaxed over the joint
    tt = np.full(len(V), -1.0)
    for side, sg in (("L", 1.0), ("R", -1.0)):
        m = np.sign(V[:, 0]) == sg
        tt[m] = arm_param(V[m], side)
    band = (tt > ELBOW_RELAX[0]) & (tt < ELBOW_RELAX[1]) & (w_arm > 0.7)
    V1 = C.taubin(V1, C.edges_of(F), iters=ELBOW_RELAX[2], lam=0.5, mu=-0.53, pin=~band)
    # round 9: the back spans the shoulder blades
    zb0, zb1 = BACK_SPAN["z"]
    back = (V[:, 1] > BACK_SPAN["y0"]) & (V[:, 2] > zb0) & (V[:, 2] < zb1) & (w_arm < 0.3)
    Vh = C.convexify_along(V1, back, np.zeros(3), np.array([0.0, 0.0, 1.0]), slab=8.0, k=1.0,
                           centre=np.array([0.0, 20.0]))
    grow = (Vh - V1)[:, :2]
    moved = np.linalg.norm(grow, axis=1) > 0.05
    wz = smoothstep(zb0, zb0 + BACK_SPAN["ramp"], V[:, 2]) * (1 - smoothstep(zb1 - 80.0, zb1, V[:, 2]))
    V1[:, :2] += grow * wz[:, None]
    if moved.any():
        dirn = grow[moved] / np.linalg.norm(grow[moved], axis=1)[:, None]
        V1[np.nonzero(moved)[0], :2] += dirn * (BACK_SPAN["ease"] * wz[moved])[:, None]
    if BACK_SPAN["smooth"]:
        relax = back & (wz > 0.05)
        V1 = C.taubin(V1, C.edges_of(F), iters=BACK_SPAN["smooth"], lam=0.5, mu=-0.53, pin=~relax)
    # cuts: collar line, tucked hem, wrists
    # 2026-12-22: raised over the tops of the shoulders, where a patch of bare skin showed beside the straps
    up = COLLAR_SIDE[2] * smoothstep(COLLAR_SIDE[0], COLLAR_SIDE[1], np.abs(V1[:, 0]))
    V1[:, 2] -= up
    V1, F = C.bisect(V1, F, COLLAR["co"], COLLAR["no"], keep="below")
    V1[:, 2] += COLLAR_SIDE[2] * smoothstep(COLLAR_SIDE[0], COLLAR_SIDE[1], np.abs(V1[:, 0]))
    V1, F = C.bisect(V1, F, (0, 0, HEM_Z), (0, 0, 1), keep="above")
    for side in ("L", "R"):
        el, wr = C.bone_mm(f"lowerarm01.{side}"), C.bone_mm(f"wrist.{side}")
        d = (wr - el) / np.linalg.norm(wr - el)
        V1, F = C.bisect(V1, F, wr + d * CUFF_BEYOND_WRIST, d, keep="below")
    # drop small islands left by the cuts (e.g. bits of hand) : keep the largest connected piece
    V1, F = largest_piece(V1, F)
    E = C.edges_of(F)
    pin = C.boundary_verts(F, len(V1))
    V1 = C.taubin(V1, E, iters=10, lam=0.5, mu=-0.53, pin=pin)
    V1 = C.push_out(V1, bvh0, np.where(V1[:, 2] < 1060.0, TUCK_EASE - 0.3, 3.0))
    # 2026-12-22: the arms end just past the joint; the sleeves are their own tubes (shirt_sleeves.py)
    lim = C.weight_sum(bd, lambda n: n.startswith(("upperarm", "lowerarm", "wrist")))
    kd2 = KDTree(len(V0))
    for i, v in enumerate(V0):
        kd2.insert(v, i)
    kd2.balance()
    wa = np.array([lim[kd2.find(v)[1]] for v in V1])
    ta = np.zeros(len(V1))
    for side, sg in (("L", 1.0), ("R", -1.0)):
        m = np.sign(V1[:, 0]) == sg
        ta[m] = arm_param(V1[m], side)

    def under_arm(V, side):
        """1 on the side of the arm that faces the body, -1 on the outside: there a tongue of the chest's cloth stays, inside
        the sleeve (cut away with the rest it left a hole in the armpit)."""
        sh, el = C.bone_mm(f"upperarm01.{side}"), C.bone_mm(f"lowerarm01.{side}")
        d = (el - sh) / np.linalg.norm(el - sh)
        inn = np.array([-1.0 if side == "L" else 1.0, 0.0, -1.0])
        inn -= d * (inn @ d)
        r = V - sh
        r = r - np.outer(r @ d, d)
        return r @ (inn / np.linalg.norm(inn)) / np.maximum(np.linalg.norm(r, axis=1), 1e-6)
    med = np.where(V1[:, 0] > 0, under_arm(V1, "L"), under_arm(V1, "R"))
    far = (wa > 0.5) & (((ta > SLV.CUT_T) & (med < 0.2)) | (ta > 0.42))
    F = [f for f in F if not far[list(f)].any()]
    V1, F = largest_piece(V1, F)
    # the armhole: a clean line across what is left of each arm, lying over the head of the sleeve
    # (only the arm's own cloth: under the arm the same plane would cut the side of the chest)
    for side, sg in (("L", 1.0), ("R", -1.0)):
        sh, el = C.bone_mm(f"upperarm01.{side}"), C.bone_mm(f"lowerarm01.{side}")
        d = (el - sh) / np.linalg.norm(el - sh)
        near = (V1[:, 0] * sg > 178.0) & (np.linalg.norm(V1 - sh, axis=1) < 130.0) & (under_arm(V1, side) < 0.2)
        reg = [f for f in F if near[list(f)].all()]
        rest = [f for f in F if not near[list(f)].all()]
        ids = sorted({i for f in reg for i in f})
        re_ = {v: k for k, v in enumerate(ids)}
        Vr, Fr = C.bisect(V1[ids], [tuple(re_[i] for i in f) for f in reg], sh + d * SLV.ARMHOLE, d, keep="below")
        n1 = len(V1)
        V2 = np.concatenate([V1, Vr])
        F2 = rest + [tuple(i + n1 for i in f) for f in Fr]
        kd3 = KDTree(n1)                                     # sewn back to the rest by place
        for i, v in enumerate(V1):
            kd3.insert(v, i)
        kd3.balance()
        to = np.arange(len(V2))
        for k, v in enumerate(Vr):
            _c, i, dist = kd3.find(v)
            if dist < 1e-3:
                to[n1 + k] = i
        F = [tuple(int(to[i]) for i in f) for f in F2]
        V1, F = largest_piece(V2, F)
    # the tail under the trousers lies on the skin at TUCK_EASE (smoothing bridged the lumbar hollow, so the
    # trousers, which hug it, came through the shirt at the lower back: round 1's clash 13)
    w = 1.0 - smoothstep(1040.0, 1080.0, V1[:, 2])
    sel = w > 0
    d, n = C.signed_dist(V1[sel], bvh0)
    V1[sel] += n * ((TUCK_EASE - d) * w[sel])[:, None]
    return V1, F


def sleeve_measure(shell, bd):
    """Round 10: his left sleeve's girths (hull of the section across the segment) and ease (shell to skin, p10 /
    median / p90 mm) at mid humerus, the elbow and mid forearm, and the back's ease; rest."""
    V, _ = C.evaluated_world_mm(shell)
    d_skin, _n = C.signed_dist(V, C.skin_bvh(bd))
    out = {}
    sh, el, wr = C.bone_mm("upperarm01.L"), C.bone_mm("lowerarm01.L"), C.bone_mm("wrist.L")
    m = V[:, 0] > 0
    t = np.full(len(V), -9.0)
    t[m] = arm_param(V[m], "L")
    for label, t0, a, b in (("upper_arm", 0.5, sh, el), ("elbow", 1.0, sh, el), ("forearm", 1.5, el, wr)):
        d = (b - a) / np.linalg.norm(b - a)
        ax_d = np.linalg.norm((V - a) - np.outer((V - a) @ d, d), axis=1)
        sel = (np.abs(t - t0) < 0.04) & (ax_d < 85.0)          # the sleeve, not the torso beside it
        if sel.sum() < 8:
            continue
        P = V[sel] - (V[sel] @ d)[:, None] * d[None]
        e1 = np.cross(d, [0.0, 0.0, 1.0])
        if np.linalg.norm(e1) < 1e-6:
            e1 = np.cross(d, [1.0, 0.0, 0.0])
        e1 /= np.linalg.norm(e1)
        e2 = np.cross(d, e1)
        H = C.hull2d(np.column_stack([P @ e1, P @ e2]))
        out[f"{label}_girth_mm"] = round(float(np.linalg.norm(np.diff(np.vstack([H, H[:1]]), axis=0), axis=1).sum()), 1)
        out[f"{label}_ease_mm"] = [round(float(x), 1) for x in np.percentile(d_skin[sel], [10, 50, 90])]
    for label, lo, hi in (("upper_back", 1300.0, 1450.0), ("lower_back", 1090.0, 1200.0)):
        sel = (V[:, 2] > lo) & (V[:, 2] < hi) & (np.abs(V[:, 0]) < 140) & (V[:, 1] > 0)
        out[f"{label}_ease_mm"] = [round(float(x), 1) for x in np.percentile(d_skin[sel], [10, 50, 90])]
    return out


def largest_piece(V, F):
    n = len(V)
    parent = np.arange(n)

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for f in F:
        r0 = find(f[0])
        for v in f[1:]:
            r = find(v)
            if r != r0:
                parent[r] = r0
    roots = np.array([find(i) for i in range(n)])
    vals, cnt = np.unique(roots, return_counts=True)
    big = vals[np.argmax(cnt)]
    keep = roots == big
    Vn, Fn, _ = C.submesh(V, F, keep)
    return Vn, Fn


def measure(shell, gaiter):
    V, _ = C.evaluated_world_mm(shell)
    out = {}
    for label, z in (("chest", 1360.0), ("waist", 1180.0)):
        sel = (np.abs(V[:, 2] - z) < 4.0) & (np.abs(V[:, 0]) < 190)
        P = V[sel][:, :2]
        if len(P) > 8:
            H = C.hull2d(P)
            out[f"{label}_girth_hull_mm"] = round(float(np.linalg.norm(np.diff(np.vstack([H, H[:1]]), axis=0), axis=1).sum()), 1)
    Vg, _ = C.evaluated_world_mm(gaiter)
    out["gaiter_height_front_back_mm"] = [round(float(Vg[:, 2].min()), 1), round(float(Vg[:, 2].max()), 1)]
    out["gaiter_width_x_mm"] = round(float(Vg[:, 0].ptp()), 1)
    return out


def main():
    import bpy
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    body, rig = C.open_base()
    coll = C.part_collection(PART)
    bd = C.body_data(body)
    bvh0 = C.skin_bvh(bd)
    Vs, Fs = build_shell(bd, bvh0)
    n0 = len(Vs)
    sleeves = [SLV.build(s, bd, body, rig) for s in ("L", "R")]
    Vall, Fall = [Vs], list(Fs)
    k = n0
    for sl in sleeves:
        sl["at"] = k
        Vall.append(sl["V"])
        Fall += [tuple(i + k for i in f) for f in sl["F"]]
        k += len(sl["V"])
    shell = C.mesh_object("Shirt.Shell", np.concatenate(Vall), Fall, coll, mat=C.flat_material("Shirt.Mat.Shirt", COLOURS["shirt"], 0.85))
    shell["sgt_clay"] = (0.44, 0.47, 0.52)
    C.bind(shell, body, rig)
    SLV.finish(shell, sleeves, shirt_mat)
    C.say(TAG, "armpits:", SLV.armpits(shell, body, rig, n0))
    C.solidify(shell, 1.2, inward=True)
    C.subsurf(shell, 1)
    # 2026-12-22: the scarf and the bunched waist, modelled on the posed man from the reference's camera (shirt_wraps.py)
    gaiter, waist = WR.build(coll, bd, body, rig, shell, shirt_mat)
    lib = C.library_pass(coll, "Shirt", MATERIALS, side_dust={"L": 0.9, "R": 1.0}, say_tag=TAG)
    SLV.uv(shell, sleeves)
    rest = C.clearance([shell, gaiter], body, "rest")
    lay_rest = C.clearance_between(gaiter, shell, "rest")
    meas = measure(shell, gaiter)
    meas.update(sleeve_measure(shell, bd))
    C.say(TAG, json.dumps(meas))
    used = C.apply_hero_pose(rig)
    posed = C.clearance([shell, gaiter], body, "hero pose")
    lay_pose = C.clearance_between(gaiter, shell, "hero pose")
    C.rest_pose(rig)
    C.save_part(TAG, coll, {"measure_mm": meas, "clearance_rest": rest, "clearance_posed": posed,
                            "gaiter_over_shirt": {"rest": lay_rest, "posed": lay_pose}, "pose": used,
                            "materials": lib})
    # 2026-12-24: the scarf made above is only a stand-in; the real one is put on the saved part (needs the head and carrier caches)
    import shirt_scarf
    coll = shirt_scarf.build(TAG, TAG) or coll
    if "--no-render" not in args:
        C.render_part(TAG, coll, (0, -40, 1260), (1400, 900), crops=("ref.torso_vest", "ref.arm_R", "ref.arm_L", "ref.soldier_full"))


if __name__ == "__main__":
    main()
