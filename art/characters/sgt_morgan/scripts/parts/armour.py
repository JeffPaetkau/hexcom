"""Armour (arms and knee caps rebuilt 2026-12-22, armour.md section 15): the hard kit on his arms and knees.

The arms are laid out in arm_plates.py on plate_kit.py: shoulder caps, upper-arm plates with the box and rail, cloth wraps,
elbow pads and caps, forearm guards, each plate a solid piece rigid on one bone, placed on the arm as the hero pose holds it
and facing the hero camera as drawn (so after a new pose: rebuild). Their materials: armour_mat.py. Here: the knee pads (a
padded base on the trousers' pocket, the cap from arm_plates.build_knee, strap, ladder-lock, tan tail, red tab) and the binds.
Notes: scripts/parts/armour.md.

  "$SGT_BLENDER" -b --python scripts/parts/armour.py [-- --no-render]
  -> cache/parts/armour.blend (Part.Armour), cache/parts/armour.json, renders/armour/*.png
  SGT_ARMOUR_TAG=armour_dev writes armour_dev.blend instead; SGT_SHIRT_TAG=shirt_dev reads the shirt in progress.

Rigging: plates 100 % on one bone (upperarm01; the guards lowerarm01, which carries no wrist twist); the elbow caps one weight
set shared by upperarm02 and lowerarm01, so they turn half as far as the elbow bends; the cloth (wraps, elbow pads) by smooth
weights that are a function of place alone (shirt_sleeves.weights), as the sleeves; the knee caps MOUNTED on the skin at the
kneecap (gear_common.mount_bind); knee bases and straps by weights from the body. It starts from base.blend every time.
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C  # noqa: E402
import gear_common as G  # noqa: E402
from lib import gear_hardware as GH  # noqa: E402
import arm_plates as AP  # noqa: E402
import plate_kit as PK  # noqa: E402
import armour_mat as MATS  # noqa: E402
import armour_paint as PT  # noqa: E402
import shirt_sleeves as SLV  # noqa: E402

PART, TAG = "Armour", os.environ.get("SGT_ARMOUR_TAG", "armour")     # armour_dev: work in progress, outside the shared cache

COL = {"black": "#1d1c1b", "tan": "#8a7560", "metal": "#5b5a58", "red": "#a0545c"}   # solid-view colours; Cycles uses MATERIALS
MATERIALS = {
    "Armour.Mat.Black": ("Neoprene.Black", "Black", {}),
    "Armour.Mat.Metal": ("Metal.Gunmetal", "Metal", {}),
    "Armour.Mat.Red": ("Polymer.Black.Smooth", "Red", {"albedo_hex": "#7a3f42", "rough": 0.55}),
    "Armour.Mat.Tan": ("Webbing.Nylon.Coyote", "Tan", {}),
}



# Knee pad: unrolled octagon (u across, + lateral; v up), round 6: a faceted domed cap 150 x 164 (was 160 x 190
# in two lames, a tall flat plate whose upper lame gaped) with a flat central plate, on a padded base 12 larger
# Round 9 (critics r8 m3, all three: "soft black pillows"; ref/zoom_armour_rknee_x8): a tall faceted shield,
# 156 x 184 (take 1 measured 160 x 190), narrowing in steps to the bottom, crisp facets (softmin k 0.02, was 0.05)
# rising 26 mm to the central plate, a 12 mm tan frame standing 3.2 mm over the recessed centre (was 2), the black
# base showing 7 mm round it (was 12)
# Round 10 (critics r9 m14, m25, m37, D4, D21: oversized, boxy, glossy, smeared highlights; the drawn cap narrower,
# faceted, with a domed patella and a tan rim): 156 x 184 -> 132 x 176, the facets rising 18 mm (26) to the central
# plate with a 7 mm patella dome on it (KNEE_PATELLA), the side lift 16 -> 8 mm, crisper facets (k 0.012)
# Round 10b (critics r10 m4, m22, D2: flat slabs, puffy cushions or deep bowls with pale faces; the drawn cap a dark face
# inside a tan rim with a faceted, hex-like centre plate): 124 x 164 (132 x 176), the face only 1.2 mm under the frame (3:
# the "bowl"), a raised hexagonal centre plate with chamfered flanks in place of the ridge and the patella dome (the
# "cushion"), the facets rising 15 mm (18)
KNEE_HW, KNEE_HH = 66.0, 86.0
KNEE_BASE_T, KNEE_CAP_T, KNEE_DOME = 6.0, 4.5, 4.0     # 2026-12-22: the facets are the cap's own boss now
KNEE_K, KNEE_MB = 0.012, 6.0
KNEE_FLAT = 8.0               # round 9: the sides lifted (u / hw)^2 x this off the knee pocket, so the cap is a flatter
                              # shell over a thicker foam base and stops wrapping the knee like a tube (the "pillow")
KNEE_FACET = (26.0, 24.0, 32.0)   # the facets' runs (mm) from the outline to the central plate: sides, top, bottom
KNEE_BASE_OFF = 1.6           # over the trousers' knee pocket
KNEE_DZ = -40.0               # cap centre relative to the knee joint (the pocket's centre)



def octagon_hw(v, hw=KNEE_HW, hh=KNEE_HH, lo=(30.0, 36.0), hi=(40.0, 18.0)):
    """Half width of the knee cap's octagon at height v (centre 0): bottom edge lo[0] wide rising over
    lo[1] to the full width, top edge hi[0] over hi[1]."""
    if v < -hh + lo[1]:
        t = (v + hh) / lo[1]
        return lo[0] + (hw - lo[0]) * max(0.0, min(1.0, t))
    if v > hh - hi[1]:
        t = (hh - v) / hi[1]
        return hi[0] + (hw - hi[0]) * max(0.0, min(1.0, t))
    return hw


LimbSurf, numeric_normal = G.LimbSurf, G.numeric_normal


def main(render=True):
    import bpy
    body, rig = C.open_base()
    bd = C.body_data(body)
    clothing = AP.load_clothing(rig)
    under_a, note_a = G.clothing_under(bd, clothing, "arm")
    under_l, note_l = G.clothing_under(bd, clothing, "leg")
    G.say("arm surface:", note_a, "| leg surface:", note_l)
    coll = C.part_collection(PART)
    M = {k: G.mat(f"Armour.Mat.{k.title().replace('_', '')}", v) for k, v in COL.items()}
    out = {"under": {"arm": note_a, "leg": note_l}}
    rigid = []      # (object, bone)
    soft = []       # (object, collapse map or None)
    mounts = []     # round 6: (object, rest point mm): mounted on the skin there (gear_common.mount_bind on Body.Mesh)

    # 2026-12-22: the arms' plates and wraps, laid out from the drawing on the hero-posed arm (arm_plates.py)
    views = PK.hero_views(rig)
    AM = MATS.build(img=PT.build())
    parts, out["drawn_depth_gave_mm"] = AP.build_upper(coll, AM, rig, list(clothing["shirt"].all_objects), views, AP.strap_trees(rig))
    rigid += parts
    wraps = AP.build_wraps(coll, AM, under_a)
    pt_ = AP.pouch_tree(rig, "L")
    if pt_ is not None:
        G.say("left wrap pressed in by the pouches, mm:", AP.clear_of([o for o in wraps if ".L." in o.name], pt_, "L"))
    s_, h_, inf = AP.build_forearms(coll, AM, bd, body, rig, clothing, views)
    wraps += s_
    rigid += h_
    out["drawn_depth_gave_mm"].update(inf)
    G.say("plates lifted to clear the sleeve:", out["drawn_depth_gave_mm"])

    for side, sgn in (("L", 1.0), ("R", -1.0)):
        S = {}
        # ------------------------------------------------ knee pad: padded base, domed main cap, upper lame
        kn = C.bone_mm(f"lowerleg01.{side}")
        top = C.bone_mm(f"upperleg02.{side}")
        bot = C.bone_mm(f"lowerleg02.{side}")
        d_k, f_k, l_k = G.limb_frame(top, bot, side)
        s_kn = float(np.dot(kn - top, d_k))
        leg = LimbSurf(under_l, top, d_k, f_k, l_k, (-1.6, 1.6), (s_kn - 150.0, s_kn + 150.0), nth=36, ns=30,
                       iters=6)
        r_k = float(leg.F(0.0, s_kn)) + 2.0
        sc = s_kn - KNEE_DZ     # v up = -s; the cap centre KNEE_DZ (negative = below) from the joint

        def dome(u, v):
            # round 6: a faceted dome: planar ramps from the outline up to a flat central plate (the drawn cap's
            # facets), the edges between facets softened over 3 mm
            es = max(0.0, octagon_hw(v) - abs(u)) / KNEE_FACET[0]
            et = max(0.0, KNEE_HH - v) / KNEE_FACET[1]
            eb = max(0.0, v + KNEE_HH) / KNEE_FACET[2]
            k = KNEE_K
            m = -k * math.log(math.exp(-es / k) + math.exp(-et / k) + math.exp(-eb / k) + math.exp(-1.0 / k))
            return KNEE_DOME * max(0.0, m) + KNEE_FLAT * min(1.0, abs(u) / KNEE_HW) ** 2

        def kvs(off, domed=False):
            base_f = leg.surf(off, r0=r_k)

            def f(u, v):
                p, n = base_f(u, sc - v)
                if domed:
                    h = dome(u, v)
                    p = p + n * h
                    # normal of the domed surface, numerically
                    n = numeric_normal(lambda uu, vv: base_f(uu, sc - vv)[0] + base_f(uu, sc - vv)[1] * dome(uu, vv),
                                       u, v, n)
                return p, n
            return f

        mb = KNEE_MB
        # round 6: the padded base fills the cap's dome (the foam a hard cap sits on), so the cap lies on it
        # round 9: built on the knee pocket itself with the dome as its thickness (the foam fills from the pocket up to
        # the cap, so the lifted sides never leave a gap under the base), easing off over the margin
        def base_t(u, v):
            hw = octagon_hw(max(-KNEE_HH, min(KNEE_HH, v)))
            uc = max(-hw, min(hw, u))
            vc = max(-KNEE_HH, min(KNEE_HH, v))
            out_ = max(abs(u) - hw, abs(v) - KNEE_HH, 0.0)
            return KNEE_BASE_T + dome(uc, vc) * (1.0 - 0.6 * G.smoothstep(out_, 0.0, mb))
        ob = G.slab(f"Kneepad.{side}.Base", coll, kvs(KNEE_BASE_OFF, False),
                    lambda v: (-octagon_hw(v) - mb, octagon_hw(v) + mb), -KNEE_HH - mb, KNEE_HH + mb, KNEE_BASE_T,
                    M["black"], nu=32, nv=34, bevel_mm=3.0, segments=3, t_field_fn=base_t)
        soft.append((ob, None))                    # padded neoprene: follows the knee pocket
        # its upper lip (2026-12-22): the quilted neoprene the drawing shows over the cap, in three channels up to the trousers' cuff
        lip0, lip1 = KNEE_HH - 10.0, KNEE_HH + 5.0          # a thin dark rim: at +36 it hid the trousers' tan bands (their round 18 reaches the caps)

        def lip_t(u, v):
            k = (v - lip0) / (lip1 - lip0)
            q = abs(math.sin(math.pi * k * 3.5)) ** 0.45
            return 1.2 + 6.8 * q * (1.0 - 0.25 * k) * G.smoothstep(66.0 - abs(u), 0.0, 9.0)
        ob = G.slab(f"Kneepad.{side}.Lip", coll, kvs(KNEE_BASE_OFF, False), lambda v: (-66.0 + 0.10 * (v - lip0), 66.0 - 0.10 * (v - lip0)), lip0, lip1, 4.0,
                    AM["knee_lip"], nu=30, nv=46, bevel_mm=0.8, segments=2, t_field_fn=lip_t)
        soft.append((ob, None))
        cap_off = KNEE_BASE_OFF + KNEE_BASE_T + 0.8
        # 2026-12-22: the hard cap, plate by plate, from the drawing (arm_plates.build_knee)
        su = 1.0 if (leg.dirv(0.5) - leg.dirv(-0.5)) @ l_k > 0 else -1.0
        cap_s = kvs(cap_off - 0.6, True)
        caps = AP.build_knee(side, coll, AM, lambda u, v: cap_s(su * u, v), sgn)
        # round 6: the cap rides the skin's weights at the kneecap (rigid on the shin, the round-5 caps swung off the
        # pocket wherever the knee bent or the shin twisted against the thigh: the right one gaped at the outer knee)
        kpoint, _n = kvs(0.0)(0.0, 0.0)
        mounts += [(ob, kpoint) for ob in caps]
        # red tab on the lateral side facet (v 10 in the cap's frame), lying on it
        pt, nt = kvs(cap_off + KNEE_CAP_T + 0.2, True)(KNEE_HW + 3.0, 14.0)
        ob = G.rbox(f"Kneepad.{side}.Tab", coll, (30.0, 14.0, 3.0), G.frame(pt + nt * 1.6, -d_k, nt), M["red"],
                    bevel_mm=1.2)
        mounts.append((ob, kpoint))
        # strap: 38 mm elastic round the back of the knee; ladder-lock and tan tail on the medial side
        ring = LimbSurf(under_l, top, d_k, f_k, l_k, (-math.pi, math.pi), (s_kn - 30.0, s_kn + 40.0), nth=60,
                        ns=8, iters=3)
        th0 = (KNEE_HW + 6.0) / r_k
        s_st = s_kn + 10.0
        ob = G.slab(f"Kneepad.{side}.Strap", coll, ring.surf(1.4), lambda v: (th0, 2 * math.pi - th0 - 0.30),
                    s_st - 19.0, s_st + 19.0, 2.0, M["black"], nu=30, nv=3, bevel_mm=0.5)
        soft.append((ob, None))
        thl = -(th0 + 0.42)          # round 10: on the strap's end (at -(th0 + 0.17) it hung in the gap past it: "floats")
        pl, nl = ring.surf(1.4 + 2.0 + 0.2)(thl, s_st)
        ob = G.hw_object(f"Kneepad.{side}.LadderLock", coll, GH.ladder_lock(50.0, 32.0, 4.0, 3.5, 2),
                         G.frame(pl + nl * 1.8, d_k, nl), M["metal"])
        mounts.append((ob, pl))      # round 6: on its strap (rigid on the shin it stood 6 mm off)
        ob = G.slab(f"Kneepad.{side}.Tail", coll, ring.surf(1.4 + 2.0 + 0.4), lambda v: (thl - 0.62, thl - 0.17),
                    s_st - 18.0, s_st + 18.0, 1.5, M["tan"], nu=10, nv=3, bevel_mm=0.4)
        soft.append((ob, None))
        S["knee_radius_mm"] = round(r_k, 1)
        S["knee_centre_z"] = round(float((top + d_k * sc)[2]), 1)
        out[side] = S

    # ------------------------------------------------ bind
    for ob in wraps:
        P = np.array([tuple(v.co) for v in ob.data.vertices]) * 1000.0
        q, inv = np.unique(np.round(P / 4.0).astype(int), axis=0, return_inverse=True)
        nm, W = SLV.weights(bd, (q * 4.0)[:, None, :], blur=False)
        AP.apply_weights(ob, rig, nm, W[:, 0][np.asarray(inv).ravel()])
    for ob, bone in rigid:
        if isinstance(bone, dict):
            AP.apply_weights(ob, rig, list(bone), np.tile(list(bone.values()), (len(ob.data.vertices), 1)))
        else:
            G.rigid_bind(ob, rig, bone)
    for ob, collapse in soft:
        G.soft_bind(ob, body, rig, collapse=collapse)
    out["mounted"] = {ob.name: G.mount_bind(ob, rig, body, pt, k=8) for ob, pt in mounts}
    out["rigid"] = {ob.name: bone for ob, bone in rigid}
    out["soft"] = [ob.name for ob, _c in soft]
    G.say(json.dumps({k: v for k, v in out.items() if k in ("L", "R")}))
    out["materials"] = C.library_pass(coll, PART, MATERIALS, side_dust={"L": 1.0, "R": 0.85}, say_tag=TAG)
    if render:
        rep = G.finish_part(TAG, coll, body, rig, clothing, (0.0, 0.0, 1000.0), 1900.0,
                            ["ref.arm_R", "ref.arm_L", "ref.legs_knees", "ref.soldier_full"], extra=out)
        out["check"] = rep
        with open(os.path.join(C.PARTS_DIR, f"{TAG}.json"), "w") as f:
            json.dump(out, f, indent=1)
    else:
        C.save_part(TAG, coll, extra=out)
    return out


if __name__ == "__main__":
    main(render="--no-render" not in C._argv())
