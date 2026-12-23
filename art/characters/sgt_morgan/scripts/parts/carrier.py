"""Carrier: a JPC 2.0 / plate-carrier class vest, size Medium (SAPI Medium plates). Since 2026-12-22 its front and
shoulder straps are carrier_front.py's: a soft vest shell over the plate with a bound neckline and armholes, and webbing,
pocket, hard admin panel, buckles, laddered strap runs, flapped magazine pouches, yokes and padded straps laid on it piece
by piece (carrier_kit.py), in the part's own worn nylon, webbing and metal (carrier_mat.py) with wear read off the
reference (carrier_paint.py). The back and the
sides are carrier_back.py's: the cummerbund, the rear shell with its zip-on panel, handle, pouch and radio. This script
fits the plates, calls them in order, binds and saves. Notes: scripts/parts/carrier.md (sections 14 and 15).

  "$SGT_BLENDER" -b --python scripts/parts/carrier.py [-- --no-render]
  -> cache/parts/carrier.blend (Part.Carrier), cache/parts/carrier.json, renders/carrier/*.png

Method: the plates are rigid multi-curve shells, so each bag's inner face is an analytic surface (a plane fitted to the
chest or back in the plate's area, bent by the SAPI curvatures R 254 across and R 457 along) pushed out until it clears the
shirt and gaiter. The front shell blends that plate with the shirt as cloth over both. The cummerbund lies on the shirt, laps over the
shell's side wings, and the rear shell lies over its back ends. The shoulder
straps lie on the shirt, the shell and the rear bag, fitted in the rest pose and again in the solved hero pose
(carrier_kit.posed_conform), so they rest on the raised shoulders. Everything is bound to Morgan.Rig by smooth weights
(carrier_kit.Weights; the older parts by transfer). Idempotent: it starts from base.blend every time.
SGT_CARRIER_TAG=carrier_dev writes cache/parts/carrier_dev.blend instead (tools/carrier_look_loop.py --part carrier_dev).
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C  # noqa: E402
import gear_common as G  # noqa: E402
import belt_rig as BR  # noqa: E402  (cases and pouches shared with the belt)
import carrier_back as BK  # noqa: E402
import carrier_front as FR  # noqa: E402  (2026-12-22: the front and the straps, laid piece by piece)
import carrier_kit as KIT  # noqa: E402
import carrier_mat as MAT  # noqa: E402
import carrier_paint as PT  # noqa: E402
from shirt import STRAP  # noqa: E402  (the strap corridor the gaiter is pressed flat in)

PART, TAG = "Carrier", os.environ.get("SGT_CARRIER_TAG", "carrier")

# Real dimensions (mm); sources in carrier.md.
PLATE_W, PLATE_H = 241.0, 318.0          # SAPI Medium 9.5 x 12.5 in
PLATE_R_LAT, PLATE_R_LONG = 254.0, 457.0  # multi-curve
BAG_W, BAG_H = 285.0, 340.0              # plate + about 22 per side; top 8 above the plate
REAR_RAISE = -25.0                       # rear bag top relative to the throat point (round 1: +15); 50 above the front
CB_H, CB_T = 150.0, 12.0                 # cummerbund: 3 PALS rows, padded
STRAP_X = STRAP["x"]                     # strap centre lines either side of the sternum (shirt.STRAP)
SIDE_POUCH = (54.0, 30.0, 140.0)
CLR = 2.0                                # bag inner face over the shirt
PAD_REAR_IN = 30.0                       # round 10b: the pad's rear run converges this far toward the centre (x 140 -> 110)

# every material is the part's own (carrier_mat.TABLE, belt_rig.MATS): nothing for common.library_pass to swap; look_loop.py
# reads this name
MATERIALS = {}


def notch_z(bd):
    """Suprasternal notch: the deepest point of the front midline between chest and neck (mm)."""
    V, ib = bd["V"], bd["in_body"]
    best = None
    for z in np.arange(1470, 1580, 2.0):
        s = ib & (np.abs(V[:, 0]) < 8) & (np.abs(V[:, 2] - z) < 2.5) & (V[:, 1] < 0)
        if s.any():
            y = V[s, 1].min()
            if best is None or y > best[1]:
                best = (z, y)
    return best


class PlateBag:
    """A plate bag's inner surface: depth w = s_out * y (outward positive), w_in(x, z) = A + b (z - zc) -
    x^2 / 2R_lat - (z - zc)^2 / 2R_long, A set so the surface clears the clothing by CLR everywhere over the
    bag's area. s_out = -1 front, +1 rear."""

    def __init__(self, under, s_out, z_top, z_bot_area, halfw):
        self.s, self.zt = s_out, z_top
        self.zc = z_top - 8.0 - PLATE_H / 2.0
        xs = np.arange(-halfw, halfw + 0.1, 8.0)
        zs = np.arange(z_bot_area, z_top + 0.1, 8.0)
        S = []
        for z in zs:
            for x in xs:
                p, _n = under.hit((x, s_out * 600.0, z), (0.0, -s_out, 0.0), 900.0)
                if p is not None:
                    S.append((x, z, s_out * p[1]))
        S = np.array(S)
        plate = (np.abs(S[:, 0]) < PLATE_W / 2) & (S[:, 1] > self.zc - PLATE_H / 2) & (S[:, 1] < self.zc + PLATE_H / 2)
        dz = S[:, 1] - self.zc
        curv = S[:, 0] ** 2 / (2 * PLATE_R_LAT) + dz ** 2 / (2 * PLATE_R_LONG)
        # the plate's pitch: the one that lies closest to the chest over the plate's area while clearing it
        # everywhere over the bag (a plate rests on the most prominent points and hangs from the straps)
        best = None
        for b in np.linspace(-0.8, 0.8, 321):
            A = np.max(S[:, 2] + CLR - b * dz + curv)
            g = (A + b * dz - curv) - S[:, 2]
            m = float(g[plate].mean())
            if best is None or m < best[0]:
                best = (m, b, A)
        self.b, self.A = float(best[1]), float(best[2])
        gap = (self.A + self.b * dz - curv) - S[:, 2]
        self.gap_stats = {"min": round(float(gap.min()), 1), "p50": round(float(np.median(gap)), 1),
                          "max": round(float(gap.max()), 1)}
        # the gap along the centre line (|x| < 40), per 40 mm band from the top: where the bag stands off
        rows = {}
        for z0 in np.arange(z_top, z_bot_area, -40.0):
            m = (np.abs(S[:, 0]) < 40) & (S[:, 1] <= z0) & (S[:, 1] > z0 - 40)
            if m.any():
                rows[int(round(z0))] = round(float(np.median(gap[m])), 1)
        self.gap_stats["centre_by_z"] = rows

    def w_in(self, x, z):
        dz = z - self.zc
        return self.A + self.b * dz - x * x / (2 * PLATE_R_LAT) - dz * dz / (2 * PLATE_R_LONG)

    def point(self, x, z, off=0.0):
        """Point on the inner surface (off = 0) or off mm outward along its normal, and the normal."""
        w = self.w_in(x, z)
        dwdx = -x / PLATE_R_LAT
        dwdz = self.b - (z - self.zc) / PLATE_R_LONG
        n = G.unit(np.array([-dwdx, self.s, -dwdz]))
        p = np.array([x, self.s * w, z])
        return p + n * off, n

    def surf(self, off=0.0):
        return lambda u, v: self.point(u, v, off)


# --------------------------------------------------------------------------- round 2 helpers


def main(render=True):
    import bpy
    body, rig = C.open_base()
    bd = C.body_data(body)
    clothing = G.load_clothing(rig)
    under_t, note_t = G.clothing_under(bd, clothing, "torso")
    under_w, _note_w = G.clothing_under(bd, clothing, "waist")
    under_cb = G.Under(under_t.layers + under_w.layers)     # the cummerbund rides over the trousers' waistband
    G.say("torso surface:", note_t)
    coll = C.part_collection(PART)
    paint = PT.build()
    KIT.SLOTS.update(PT.SLOTS)
    KM = MAT.build(paint)
    # the cases' worn tan face, clips and black sides (belt_rig.MATS), under this part's own names
    KM.update({k: v for k, v in MAT.build(paint, only=("case_side", "case_face", "clip_tan"), part=PART, table=BR.MATS).items() if k in BR.MATS})
    KM.update({"belt_web": KM["web_olive"], "strap_black": KM["web_dark"], "strap_metal": KM["metal"], "pouch_brown": KM["pouch"],
               "lid_grey": KM["pouch_grey"], "pouch_olive": KM["pouch"]})
    nz_mid, ny = notch_z(bd)            # round 1's estimate: the deepest point of the front midline (the throat)
    # the suprasternal notch proper lies between the clavicles' sternal ends (ANSUR II: suprasternale height
    # 0.818 x stature = 1500 for this man; the throat point above it was round 1's error)
    nz = 0.5 * (C.bone_mm("clavicle.L")[2] + C.bone_mm("clavicle.R")[2])
    G.say(f"suprasternal notch z {nz:.0f} y {ny:.0f}")
    out = {"notch_mm": [round(float(nz), 1), round(float(ny), 1)], "throat_midline_mm": round(float(nz_mid), 1),
           "under": note_t}

    # ---------------------------------------------------------------- plate bags
    zt_f = FR.PLATE_TOP + 8.0           # 2026-12-22: the plate's top 29 below the notch (drawn; it was 60), the shell over it
    zb_f = hem = FR.HEM
    front = PlateBag(under_t, -1, zt_f, zb_f + 10.0, BAG_W / 2.0)   # the rigid plate; the soft flap follows below
    zt_r = nz_mid + REAR_RAISE          # the rear bag: 50 above the front's top, overlapping the cummerbund
    zb_r = zt_r - BAG_H
    rear = PlateBag(under_t, +1, zt_r, zb_r, BAG_W / 2.0)
    out["front_bag"] = {"top": zt_f, "bottom": zb_f, "hem": hem, "tilt_dw_dz": round(front.b, 3),
                        "gap_to_shirt": front.gap_stats}
    out["rear_bag"] = {"top": zt_r, "bottom": zb_r, "tilt_dw_dz": round(rear.b, 3), "gap_to_shirt": rear.gap_stats}
    G.say("front bag", out["front_bag"], "rear bag", out["rear_bag"])

    # 2026-12-22: the front is a soft vest shell with everything sewn on it piece by piece (carrier_front.py)
    W = KIT.Weights(bd, rig, {k: v for k, v in G.arms_to_clavicle().items() if not k.startswith("shoulder01")})
    WS = KIT.Weights(bd, rig, {}, sigma=13.0, limb=0.9)      # over the shoulders: as the shirt they lie on
    front_F, front_ex, out["front_shell"] = FR.build_front(under_t, front, coll, KM)
    pouches = FR.build_pouches(front_F, coll, KM)
    front_F.cavity()
    for sf in front_F.subs:
        sf.cavity()
    bag_f = bpy.data.objects["Carrier.Front.Bag"]
    # ---------------------------------------------------------------- the back and the sides (carrier_back.py)
    zc0 = hem - 8.0
    under_cb = G.Under(under_cb.layers + [(G.objects_bvh([bag_f, bpy.data.objects["Carrier.Front.Wing.L"],
                                                          bpy.data.objects["Carrier.Front.Wing.R"]]), 0.0)])
    ys = []                             # the torso's centre line (y) at the cummerbund: midway between front and back
    for z in (zc0, zc0 + CB_H / 2, zc0 + CB_H):
        pf, _ = under_t.hit((0, -600, z), (0, 1, 0))
        pb, _ = under_t.hit((0, 600, z), (0, -1, 0))
        ys.append((pf[1] + pb[1]) / 2.0)
    cy = float(np.mean(ys))
    cbs = BK.build_cummerbund(under_cb, coll, KM, cy, zc0, CB_H)
    out["cummerbund"] = {"z": [round(zc0), round(zc0 + CB_H)], "rise": BK.RISE}
    cb_bvh = G.objects_bvh([o for F in cbs for o, *_ in F.made])
    rear_F, rear_ex, rear_items = BK.build_rear(G.Under(under_t.layers + [(cb_bvh, 0.0)]), rear, coll, KM, zt_r, zb_r)
    bag_r = bpy.data.objects["Carrier.Rear.Bag"]
    rear_top = [bpy.data.objects[f"Carrier.Rear.{n}"] for n in ("Yoke", "LandL", "LandR", "LandLockL", "LandLockR")]

    # ---------------------------------------------------------------- shoulder straps (carrier_front.build_straps)
    under_pad = G.Under([(G.objects_bvh([bag_r, *rear_top, bag_f, bpy.data.objects["Carrier.Front.Yokepanel.L"],
                                         bpy.data.objects["Carrier.Front.Yokepanel.R"]]), 0.4)] + under_t.layers)
    # the front and the rear bag are bound now, so the straps can be fitted to them in the hero pose too
    for F in [front_F, rear_F] + front_F.subs:
        F.bind(W, rig)
    lie_on = [bag_f, bag_r, *rear_top] + [bpy.data.objects[f"Carrier.Front.Yokepanel.{t}"] for t in "LR"]
    straps = FR.build_straps(under_pad, coll, KM, nz_mid, STRAP_X, PAD_REAR_IN, zt_r,
                             conform=(WS, rig, lie_on + [o for o in clothing["shirt"].all_objects if o.type == "MESH"]) if "shirt" in clothing else None)
    out["straps"] = {k: {q: v[q] for q in ("pad_top_z", "len", "posed_gap_before")} for k, v in straps.items()}

    # ---------------------------------------------------------------- side and back items on the cummerbund
    carrier_now = [o for o in coll.all_objects if o.name.startswith(("Carrier.Cummerbund", "Carrier.Rear.Bag", "Carrier.Front.Bag"))]
    lay_side = G.Under([(G.objects_bvh(carrier_now), 0.8)] + under_t.layers)

    def on_side(theta_deg, zc, size):
        th = math.radians(theta_deg)
        d = np.array([math.sin(th), -math.cos(th), 0.0])
        c = np.array([0.0, cy, zc])
        p, n = lay_side.hit(c + d * 500.0, -d, 500.0)
        n = G.unit(np.array([n[0], n[1], 0.0]))
        up = np.array([0.0, 0.0, 1.0])
        xa = G.unit(np.cross(up, n))
        Mx = np.eye(4)
        Mx[:3, :3] = np.column_stack([xa, n, up])
        Mx[:3, 3] = p + n * size[1] / 2.0
        Mx = G.seat(lay_side, Mx, size)
        return Mx, p, n, xa

    pistols = BK.pistol_mags(coll, on_side, zc0 + 62.0, KM)
    out["pistol_mags"] = {"centres": [[round(float(v)) for v in m[:3, 3]] for _, _, m in pistols]}

    # a flapped pouch on the left flank, just behind the third magazine pouch (drawn, half hidden by the arm)
    Mu, *_ = on_side(68.0, zc0 + 96.0, SIDE_POUCH)
    side = FR.pouch(coll, "Carrier.UtilPouch.L", SIDE_POUCH, Mu, KM, seed=5, flap=0.40, hem="round", tab="strap", low="band", lay_mat="pouch_grey", sag=3.0)

    # ---------------------------------------------------------------- bind and finish
    kit = set()
    for F in cbs:
        F.bind(W, rig)
    for F in [v[q] for v in straps.values() for q in ("field", "bed")]:
        F.bind(WS, rig)
    for F in [front_F, rear_F] + cbs + front_F.subs + [v[q] for v in straps.values() for q in ("field", "bed")]:
        kit |= {o.name for o, *_ in F.made}
    for ob, p in front_ex + rear_ex:
        W.bind(ob, rig, anchors=None if p is None else np.reshape(p, (1, 3)), rigid=p is not None)
        kit.add(ob.name)
    for body_p, Fp, st, Mx in pouches + [(*side, Mu)]:
        at = Mx[:3, 3] - Mx[:3, 1] * 20.0
        for ob in [body_p] + st + [o for o, *_ in Fp.made]:
            W.bind(ob, rig, anchors=at[None], rigid=True)
            kit.add(ob.name)
    for objs, fields, Mx in rear_items + pistols:
        at = Mx[:3, 3] - Mx[:3, 1] * 20.0
        for ob in list(objs) + [o for F in fields for o, *_ in F.made]:
            W.bind(ob, rig, anchors=at[None], rigid=True)
            kit.add(ob.name)
    loose = [o.name for o in coll.all_objects if o.name not in kit]
    if loose:
        G.say("carrier: not bound by the kit:", loose)
    for ob in list(coll.all_objects):
        KIT.plain_attrs(ob)
    # fewer, whole objects: each pouch and its flap, tab and seams; each strap; the ladders; the panel
    FR.join_groups(coll)
    BK.join_back(coll)
    out["objects"] = sorted(o.name for o in coll.all_objects)
    out["materials"] = C.library_pass(coll, PART, MATERIALS, side_dust={"L": 1.0, "R": 0.9}, say_tag=TAG)
    if render:
        rep = G.finish_part(TAG, coll, body, rig, clothing, (0.0, 0.0, 1330.0), 760.0,
                            ["ref.torso_vest", "ref.soldier_full"], extra=out)
        out["check"] = rep
        with open(os.path.join(C.PARTS_DIR, f"{TAG}.json"), "w") as f:
            json.dump(out, f, indent=1)
    else:
        C.save_part(TAG, coll, extra=out)
    return out


if __name__ == "__main__":
    main(render="--no-render" not in C._argv())
