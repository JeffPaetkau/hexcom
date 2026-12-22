"""Carrier: a JPC 2.0 / plate-carrier class vest, size Medium (SAPI Medium plates). Since 2026-12-22 its front and
shoulder straps are carrier_front.py's: a soft vest shell over the plate with a bound neckline and armholes, and webbing,
pocket, hard admin panel, buckles, laddered strap runs, flapped magazine pouches, yokes and padded straps laid on it piece
by piece (carrier_kit.py), in the part's own worn nylon, webbing and metal (carrier_mat.py) with wear read off the
reference (carrier_paint.py). This script fits the plates, builds the rear bag with its PALS and drag handle, the
cummerbund, the radio pouch with its antenna, the pistol-magazine carrier and the flank pouch, binds and saves.
Notes: scripts/parts/carrier.md (section 14 for the rebuild).

  "$SGT_BLENDER" -b --python scripts/parts/carrier.py [-- --no-render]
  -> cache/parts/carrier.blend (Part.Carrier), cache/parts/carrier.json, renders/carrier/*.png

Method: the plates are rigid multi-curve shells, so each bag's inner face is an analytic surface (a plane fitted to the
chest or back in the plate's area, bent by the SAPI curvatures R 254 across and R 457 along) pushed out until it clears the
shirt and gaiter. The front shell blends that plate with the shirt as cloth over both. The cummerbund follows convex hulls
of the torso sections, laps over the shell's side wings, and is clamped behind the rear bag's inner face. The shoulder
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
import carrier_front as FR  # noqa: E402  (2026-12-22: the front and the straps, laid piece by piece)
import carrier_kit as KIT  # noqa: E402
import carrier_mat as MAT  # noqa: E402
import carrier_paint as PT  # noqa: E402
import softgear as SG  # noqa: E402  (round 10: pouches as fabric round their contents)
from shirt import STRAP  # noqa: E402  (the strap corridor the gaiter is pressed flat in)
from lib import gear_hardware as GH, gear_webbing as GW, sweep as SW  # noqa: E402

PART, TAG = "Carrier", os.environ.get("SGT_CARRIER_TAG", "carrier")

# Real dimensions (mm); sources in carrier.md.
PLATE_W, PLATE_H = 241.0, 318.0          # SAPI Medium 9.5 x 12.5 in
PLATE_R_LAT, PLATE_R_LONG = 254.0, 457.0  # multi-curve
BAG_W, BAG_H = 285.0, 340.0              # plate + about 22 per side; top 8 above the plate
BAG_T = 37.0                             # round 9 (m8, m33: "a thin slab"): back panel and foam 7 + plate 25 + front
                                         # laminate and PALS backing 5 (round 2: 31); 18 at the margin
BAG_MARGIN_T = 16.0                      # the bag's soft margin outside the plate (round 2: 14, round 9: 18)
BAG_ROLL = 18.0                          # round 10 (G1 D3, D13: "a hard suitcase"): the fabric rolls over the plate's edge
                                         # over this width, rounded at both ends (round 9: a straight 16 mm ramp)
BAG_NOISE = (1.0, 60.0)                  # round 10: the padded face's soft unevenness, mm and feature size (outer face only)
CORNER_CLIP = 50.0                       # shooter's-cut corners, 45 deg
REAR_RAISE = -25.0                       # rear bag top relative to the throat point (round 1: +15); 50 above the front
CB_H, CB_T = 150.0, 12.0                 # cummerbund: 3 PALS rows, padded
CB_FRONT_X = 138.0                       # where its front ends lie on the shell's wings
CB_RISE = 45.0                           # the band's rise from the front to the back (clears the belt there)
STRAP_X = STRAP["x"]                     # strap centre lines either side of the sternum (shirt.STRAP)
RADIO_POUCH = (70.0, 52.0, 220.0)        # Fight Light class pouch for a PRC-152 class radio (66 x 38 x 165 body,
                                         # 70 wide for its 2.6 in width; round 1-9: 76 x 57 x 229)
ANTENNA = (100.0, 34.0, 12.0)            # round 10 (m42, zoom_carrier13_antenna_x14): tan tube, yellow end, flat black cap
ANTENNA_LEAN = 20.0                      # deg out toward his left (the drawn antenna rises outside the strap); round 10b:
                                         # 14 -> 20 with the pouch 18 mm further in
PISTOL_POUCH = (100.0, 38.0, 105.0)      # double pistol-magazine polymer carrier
SIDE_POUCH = (54.0, 30.0, 140.0)
CLR = 2.0                                # bag inner face over the shirt
PALS_W, PALS_T, PALS_COL, PALS_PITCH = 25.4, 1.3, 38.1, 50.8     # MIL-spec PALS (spec 13 §3.3)
BIND_R = 7.0                             # bound edge: 25 mm tape folded over the 14 mm margin
REAR_PALS = (5, 6)                       # round 10: rows x cells on the rear bag
RADIO_X = 56.0                           # round 10: the radio pouch on the rear bag's PALS at x (his left), top 55 below the
RADIO_TOP_DROP = 55.0                    # rear bag's top (m44: it hung off the bag's edge at 128 deg, on nothing); round 10b:
                                         # x 74 -> 56 and 40 -> 55 below, clear of the converged strap end (PAD_REAR_IN)
PAD_REAR_IN = 30.0                       # round 10b: the pad's rear run converges this far toward the centre (x 140 -> 110)

COL = {"steel": "#777f85", "cap": "#151718", "poly_black": "#24211e", "mag": "#1e1d1c", "radio": "#1d1e1f"}
# 2026-12-22: the nylon, webbing, panel and worn metal are the part's own (carrier_mat.TABLE); these few hard things keep the
# library's recipes (common.library_pass swaps the flat colours above for them)
MATERIALS = {
    "Carrier.Mat.PolyBlack": ("Polymer.Black.Textured", "PolyBlack", {}),
    "Carrier.Mat.Mag": ("Polymer.Black.Textured", "Mag", {"albedo_hex": "#2e2d2b"}),
    "Carrier.Mat.Radio": ("Polymer.Black.Textured", "Radio", {}),
    "Carrier.Mat.Steel": ("Metal.Gunmetal", "Steel", {"f0": (0.40, 0.41, 0.42), "aniso": 0.0}),
    "Carrier.Mat.Cap": ("Rubber.Moulded.Black", "Cap", {}),
}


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


def bag_halfw(z, z_top, w=BAG_W, h=BAG_H, clip=CORNER_CLIP, r=20.0):
    hw = w / 2.0
    z_bot = z_top - h
    if z > z_top - clip:
        return max(hw - clip + (z_top - z), 5.0) if z <= z_top else hw - clip
    if z < z_bot + r:
        dz = r - (z - z_bot)
        return hw - (r - math.sqrt(max(r * r - dz * dz, 0.0)))
    return hw


def torso_ring(under, z, cy, thetas, rmax=420.0):
    """Convex hull radii of the clothed torso section at height z around (0, cy), at angles thetas
    (0 = front -Y, +90 = his left +X)."""
    Q = []
    for th in np.linspace(0, 2 * math.pi, 144, endpoint=False):
        d = np.array([math.sin(th), -math.cos(th), 0.0])
        c = np.array([0.0, cy, z])
        p, _n = under.hit(c + d * rmax, -d, rmax)
        if p is not None:
            Q.append((p[0], p[1]))
    Q = np.array(Q)
    xs, ys = np.sin(thetas), -np.cos(thetas)
    # convex_radii uses angles measured in the standard (x, y) plane
    ang = np.arctan2(ys, xs)
    return G.convex_radii(0.0, cy, Q, ang)


# --------------------------------------------------------------------------- round 2 helpers

def bake_matrix(ob):
    """Apply an object's matrix to its mesh (the binds and the checks expect world-space identity objects)."""
    from mathutils import Matrix
    ob.data.transform(ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)
    return ob






def flat(ob, mat):
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    return ob


def tube(name, coll, pts, radius, mat, closed=False, sides=10, squash=None):
    """A round (or squashed) tube along points (mm): bindings, bungee cord."""
    P = SW.Path(np.asarray(pts, float), closed=closed).resampled(3.0)
    ob = SW.Tube(P, radius, sides=sides, squash=squash, caps=not closed).to_object(name, coll)
    return flat(ob, mat)


def bag_outline(zt, zb, hw_fn, n=12):
    """The bag's outline in (u, v), counter-clockwise from the bottom centre (the top corners clipped, the
    bottom corners rounded by bag_halfw)."""
    vs = np.linspace(zb + 0.5, zt - 0.5, 70)
    right = [(hw_fn(v), v) for v in vs]
    left = [(-hw_fn(v), v) for v in vs[::-1]]
    top = [(u, zt) for u in np.linspace(right[-1][0], -right[-1][0], n)[1:-1]]
    bot_r = [(u, zb) for u in np.linspace(0.0, right[0][0], n)[:-1]]
    bot_l = [(u, zb) for u in np.linspace(left[-1][0], 0.0, n)[1:]]
    return bot_r + right + top + left + bot_l


def binding(name, coll, bag, outline, thick_fn, mat):
    """The bound edge: a tube of BIND_R round the bag's outline at its mid-thickness (the bag's margin is 14
    thick, so the tape reads as a rolled edge 15 thick, proud of both faces)."""
    pts = [bag.point(u, v, 0.5 * thick_fn(u, v) + 1.0)[0] for (u, v) in outline]   # proud of the outer face, not the inner
    return tube(name, coll, pts, BIND_R, mat, closed=True, sides=10)


def pals(name, coll, target_ob, rows, ncell, mat, seed=0, start=0.0):
    """PALS rows (lib.gear_webbing.pals_rows) on the target object's surface: rows are control points (mm)
    along each row; ncell cells of PALS_COL each, the first column `start` mm from the row's start."""
    surf = SW.Surface(target_ob)
    cols = start + np.arange(ncell + 1) * PALS_COL
    res = GW.pals_rows(surf, rows, cols, width=PALS_W, thickness=PALS_T, sag=3.0, seed=seed, step=2.0)
    strips = res["strips"]
    ob = GW.webbing(name, strips, part="carrier", material=None, coll=coll)
    flat(ob, mat)
    return ob, res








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
    M = {k: G.mat(f"Carrier.Mat.{k.title().replace('_', '')}", v) for k, v in COL.items()}
    paint = PT.build()
    KIT.SLOTS.update(PT.SLOTS)
    KM = MAT.build(paint)
    # the parts kept from the earlier rounds (rear bag, cummerbund, radio) wear the same nylon as the new front
    M.update({"cordura": KM["shell"], "cummerbund": KM["shell2"], "radio_pouch": KM["pouch"], "webbing": KM["web_olive"],
              "webbing_pals": KM["web_dark"], "webbing_cb": KM["web_dark"], "binding": KM["web_dark"], "antenna": KM["antenna_tan"],
              "antenna_tip": KM["antenna_brass"], "poly_tan": KM["panel"]})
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

    def hw_r(v):
        h = bag_halfw(v, zt_r)
        return (-h, h)
    def taper(zt):
        """Bag thickness: the full 31 over the plate, falling to 14 at the bag's margin (fabric and foam)."""
        zpc = zt - 8.0 - PLATE_H / 2.0

        def f(u, v):
            ex = max(abs(u) - (PLATE_W / 2.0 - 6.0), 0.0)
            ez = max(abs(v - zpc) - (PLATE_H / 2.0 - 6.0), 0.0)
            # shooter's cut: the plate's corners are clipped like the bag's
            ec = max((abs(u) + (v - zt + 8.0)) - (PLATE_W / 2.0 - CORNER_CLIP + 2.0), 0.0) / math.sqrt(2)
            e = max(ex, ez, ec)
            # round 10: a rounded roll over the plate's edge (the fabric wrapping a plate: a cosine, flat at both ends;
            # a quarter round put the outer face 6 mm further out at the edge, into the carbine's butt), then the margin
            return BAG_MARGIN_T + (BAG_T - BAG_MARGIN_T) * 0.5 * (1.0 + math.cos(math.pi * min(e / BAG_ROLL, 1.0)))
        return f
    bag_r = G.slab("Carrier.Rear.Bag", coll, rear.surf(), hw_r, zb_r, zt_r, BAG_T, M["cordura"], nu=36, nv=40,
                   bevel_mm=6.0, segments=3, t_field_fn=taper(zt_r))
    # 2026-12-22: the front is a soft vest shell with everything sewn on it piece by piece (carrier_front.py)
    W = KIT.Weights(bd, rig, {k: v for k, v in G.arms_to_clavicle().items() if not k.startswith("shoulder01")})
    WS = KIT.Weights(bd, rig, {}, sigma=13.0, limb=0.9)      # over the shoulders: as the shirt they lie on
    front_F, front_ex, out["front_shell"] = FR.build_front(under_t, front, coll, KM)
    pouches = FR.build_pouches(front_F, coll, KM)
    front_F.cavity()
    for sf in front_F.subs:
        sf.cavity()
    bag_f = bpy.data.objects["Carrier.Front.Bag"]
    SG.fabric_noise(bag_r, BAG_NOISE[0], BAG_NOISE[1], seed=32, outward=(0.0, 1.0, 0.0))
    tf_r = taper(zt_r)
    binding("Carrier.Rear.Binding", coll, rear, bag_outline(zt_r, zb_r, lambda v: bag_halfw(v, zt_r)), tf_r,
            M["binding"])
    # round 10 (G1 D13: "the rear bag a smooth hard suitcase"; m44: the radio pouch attached to nothing): a JPC's back
    # carries a PALS field, 5 rows x 6 cells from 25 above its bottom, and a drag handle at the top
    rear_rows_z = [zb_r + 25.0 + PALS_PITCH * k for k in range(REAR_PALS[0])]
    half_r = REAR_PALS[1] / 2.0 * PALS_COL

    def rear_row(z, hw, n=22):
        return [rear.point(u, z, tf_r(u, z))[0] for u in np.linspace(-hw - 2.0, hw + 2.0, n)]
    pals_r, _ = pals("Carrier.Rear.PALS", coll, bag_r, [rear_row(z, half_r) for z in rear_rows_z], REAR_PALS[1],
                     M["webbing_pals"], seed=13, start=2.0)
    out["pals_rear"] = {"rows_z": [round(z) for z in rear_rows_z], "cells": REAR_PALS[1]}
    hz = zt_r - 32.0
    hp, hn = [], []
    for u in np.linspace(-66.0, 26.0, 25):          # off centre toward his right, clear of the radio pouch
        lift = 16.0 * max(0.0, 1.0 - ((u + 20.0) / 36.0) ** 2) ** 0.7 if abs(u + 20.0) < 36.0 else 0.0
        p0, n0 = rear.point(u, hz, tf_r(u, hz) + 0.4)
        hp.append(p0 + n0 * lift)
        hn.append(n0)
    G.strip("Carrier.Rear.Handle", coll, np.array(hp), hn, 38.0, 2.2, M["webbing"], bevel_mm=0.6)

    # ---------------------------------------------------------------- cummerbund (left and right halves)
    zc0, zc1 = hem - 8.0, hem - 8.0 + CB_H
    # it laps over the shell's side wings (its front end is one more edge in the stack)
    under_cb = G.Under(under_cb.layers + [(G.objects_bvh([bag_f, bpy.data.objects["Carrier.Front.Wing.L"],
                                                          bpy.data.objects["Carrier.Front.Wing.R"]]), 0.0)])
    # torso centre line (y) at the cummerbund: midway between front and back
    ys = []
    for z in (zc0, (zc0 + zc1) / 2, zc1):
        pf, _ = under_t.hit((0, -600, z), (0, 1, 0))
        pb, _ = under_t.hit((0, 600, z), (0, -1, 0))
        ys.append((pf[1] + pb[1]) / 2.0)
    cy = float(np.mean(ys))
    nth = 72
    rows = 8
    zrows = np.linspace(zc0, zc1, rows + 1)

    def rear_halfw(z):
        return bag_halfw(z, zt_r) if zb_r <= z <= zt_r else 0.0

    cb_grid = {}
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        # angular extent at mid height: from 25 mm behind the front bag's edge to 25 mm behind the rear bag's
        zm = (zc0 + zc1) / 2
        th_all = np.radians(np.linspace(0.5, 179.5, 360))
        R = torso_ring(under_cb, zm, cy, sgn * th_all)
        x = np.sin(th_all) * R
        yv = cy - np.cos(th_all) * R
        fh = CB_FRONT_X
        rh = max(rear_halfw(zc1 - 10) - 25.0, 0.0)
        i0 = int(np.argmax((x >= fh) & (yv < cy)))
        back = np.nonzero((x >= rh) & (yv > cy))[0]
        i1 = int(back[-1]) if len(back) else len(th_all) - 1
        thetas = sgn * np.linspace(th_all[i0], th_all[i1], nth)
        Pin, Pout = [], []
        # the band rises toward the back (CB_RISE), where the belt and the trousers' waist ride higher
        wb = np.clip(((1.0 - np.cos(np.abs(thetas))) / 2.0 - 0.35) / 0.55, 0.0, 1.0)
        wb = wb * wb * (3 - 2 * wb)
        for z in zrows:
            R0 = G.fill_nan(torso_ring(under_cb, z, cy, thetas)[None])[0]
            R1 = G.fill_nan(torso_ring(under_cb, z + CB_RISE, cy, thetas)[None])[0]
            Rz = R0 * (1 - wb) + R1 * wb
            d = np.column_stack([np.sin(thetas), -np.cos(thetas), np.zeros(nth)])
            c = np.column_stack([np.zeros(nth), np.full(nth, cy), z + CB_RISE * wb])
            pin = c + d * (Rz[:, None] + 1.0)
            pout = c + d * (Rz[:, None] + 1.0 + CB_T)
            # behind the front bag / flap and the rear bag: keep both faces behind the bag's inner face
            for arr in (pin, pout):
                for k in range(nth):
                    px, py, pz = arr[k]
                    if py > cy and abs(px) < rear_halfw(pz):
                        lim = rear.w_in(px, pz) - 0.8
                        arr[k, 1] = min(py, lim)
            Pin.append(pin)
            Pout.append(pout)
        Pin, Pout = np.array(Pin), np.array(Pout)
        V, F = G.slab_from_grid(Pin, np.zeros_like(Pin), 0.0, outer=Pout)
        G.new_mesh(f"Carrier.Cummerbund.{side}", V, F, coll, M["cummerbund"], bevel_mm=4.0)
        cb_grid[side] = (Pout, zrows)
    out["cummerbund"] = {"z": [round(zc0), round(zc1)], "thick": CB_T}

    # ---------------------------------------------------------------- shoulder straps (carrier_front.build_straps)
    under_pad = G.Under([(G.objects_bvh([bag_r, pals_r, bag_f, bpy.data.objects["Carrier.Front.Yokepanel.L"],
                                         bpy.data.objects["Carrier.Front.Yokepanel.R"]]), 0.4)] + under_t.layers)
    # the front and the rear bag are bound now, so the straps can be fitted to them in the hero pose too
    for F in [front_F] + front_F.subs:
        F.bind(W, rig)
    collapse = G.arms_to_clavicle()
    for ob in (bag_r, pals_r):
        G.soft_bind(ob, body, rig, collapse=collapse)
    lie_on = [bag_f, bag_r, pals_r] + [bpy.data.objects[f"Carrier.Front.Yokepanel.{t}"] for t in "LR"]
    straps = FR.build_straps(under_pad, coll, KM, nz_mid, STRAP_X, PAD_REAR_IN, zt_r,
                             conform=(WS, rig, lie_on + [o for o in clothing["shirt"].all_objects if o.type == "MESH"]) if "shirt" in clothing else None)
    out["straps"] = {k: {q: v[q] for q in ("pad_top_z", "len", "posed_gap_before")} for k, v in straps.items()}

    # ---------------------------------------------------------------- PALS on the cummerbund (3 rows a side)
    for side, (Pout_s, zr) in cb_grid.items():
        rows_pts = []
        for zq in (zc0 + 25.0, zc0 + 75.0, zc0 + 125.0):
            j = float(np.interp(zq, zr, np.arange(len(zr))))
            j0 = int(min(math.floor(j), len(zr) - 2))
            f = j - j0
            row = (1 - f) * Pout_s[j0] + f * Pout_s[j0 + 1]
            rows_pts.append(row[::3])
        pals(f"Carrier.Cummerbund.{side}.PALS", coll, bpy.data.objects[f"Carrier.Cummerbund.{side}"], rows_pts, 6,
             M["webbing_cb"], seed=21 if side == "L" else 22, start=22.0)

    # ---------------------------------------------------------------- side and back items on the cummerbund
    carrier_now = [o for o in coll.all_objects if o.name.startswith(("Carrier.Cummerbund", "Carrier.Rear.Bag",
                                                                     "Carrier.Front.Bag"))]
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

    # radio pouch, radio top with knobs, the bungee over it, and the antenna. Round 10 (m44: "hangs off the back plate's
    # edge, attached to nothing"): the pouch stands on the rear bag's PALS at RADIO_X (his left), its top RADIO_TOP_DROP
    # below the bag's top, a soft Cordura pouch round the radio; (m42: "black with a ball tip") the antenna is the drawn
    # tan tube with a yellow end and a short flat black cap, its base at the pouch's outer top corner, leaning out 14 deg
    # and back 5 so it rises behind the left shoulder as drawn
    lay_rear = G.Under([(G.objects_bvh([bag_r, pals_r]), 0.6)])
    rw, rd, rh = RADIO_POUCH
    rzc = zt_r - RADIO_TOP_DROP - rh / 2.0
    pr, nr = rear.point(RADIO_X, rzc, tf_r(RADIO_X, rzc) + PALS_T + 3.5)
    up_r = G.unit(np.array([0.0, 0.0, 1.0]) - nr * nr[2])
    xr = G.unit(np.cross(up_r, nr))
    if xr[0] < 0:                                   # +x toward his left, the pouch's outer side
        xr = -xr
    Mr = np.eye(4)
    Mr[:3, :3] = np.column_stack([xr, nr, up_r])
    Mr[:3, 3] = pr + nr * rd / 2.0
    Mr = G.seat(lay_rear, Mr, RADIO_POUCH, gap=0.3)
    resr = SG.soft_pouch("Carrier.Radio.Pouch", coll, RADIO_POUCH, Mr, M["radio_pouch"], bind_mat=M["webbing"],
                         flap=False, bulge=2.0, side_bulge=0.8, pf=4.0, noise=0.6, seed=51)
    pouch = resr["body"]
    top = Mr[:3, 3] + up_r * (rh / 2.0)
    Mtop = Mr.copy()
    Mtop[:3, 3] = top + up_r * 9.0
    G.rbox("Carrier.Radio.Body", coll, (66.0, 40.0, 18.0), Mtop, M["radio"], bevel_mm=4.0)
    base = top + up_r * 18.0 + xr * 20.0
    for kk, (du, dd) in enumerate(((-16.0, -6.0), (2.0, 8.0))):       # volume and channel knobs
        G.cyl(f"Carrier.Radio.Knob.{kk + 1}", coll, top + up_r * 18.0 - xr * (du + 22.0) + nr * dd, up_r, 8.0, 12.0,
              M["radio"], n=16)
    bung = [Mr[:3, 3] + nr * (rd / 2.0 + 2.5) + xr * u + up_r * (rh / 2.0 + h)
            for u, h in ((-30, -30), (-18, 4), (0, 12), (18, 4), (30, -30))]
    tube("Carrier.Radio.Bungee", coll, bung, 2.0, M["binding"], sides=8)
    lean = math.radians(ANTENNA_LEAN)
    ax = G.unit(up_r * math.cos(lean) + xr * math.sin(lean) + nr * math.sin(math.radians(5.0)))
    G.cyl("Carrier.Radio.Antenna.Steel", coll, base, ax, 9.0, 22.0, M["steel"], n=20)
    G.cyl("Carrier.Radio.Antenna.Tube", coll, base + ax * 22.0, ax, 13.0, ANTENNA[0], M["antenna"], n=24)
    G.cyl("Carrier.Radio.Antenna.Tip", coll, base + ax * (22.0 + ANTENNA[0]), ax, 13.0, ANTENNA[1], M["antenna_tip"],
          n=24, bevel_mm=0.8)
    G.cyl("Carrier.Radio.Antenna.Cap", coll, base + ax * (22.0 + ANTENNA[0] + ANTENNA[1]), ax, 12.0, ANTENNA[2],
          M["cap"], n=24, bevel_mm=1.6)
    ant_top = base + ax * (22.0 + sum(ANTENNA))
    G.join(pouch, [o for k, o in resr.items() if k not in ("body", "hem_z") and o is not None] +
           [bpy.data.objects[n] for n in (
               "Carrier.Radio.Body", "Carrier.Radio.Knob.1", "Carrier.Radio.Knob.2", "Carrier.Radio.Bungee",
               "Carrier.Radio.Antenna.Steel", "Carrier.Radio.Antenna.Tube", "Carrier.Radio.Antenna.Tip",
               "Carrier.Radio.Antenna.Cap")])
    out["radio"] = {"pouch_centre": [round(float(v)) for v in Mr[:3, 3]], "antenna_base": [round(float(v)) for v in base],
                    "antenna_top": [round(float(v)) for v in ant_top], "on": "rear bag PALS", "x": RADIO_X}
    G.say("radio", out["radio"])

    # double pistol-magazine carrier on the right flank, on the cummerbund's rows (round 1 hung it below
    # them, into the belt)
    Mp, pp, np_, xp = on_side(290.0, zc0 + 58.0, PISTOL_POUCH)
    G.rbox("Carrier.PistolMags.Body", coll, PISTOL_POUCH, Mp, M["poly_black"], bevel_mm=4.0)
    for k, du in enumerate((-24.0, 24.0)):
        Mq = Mp.copy()
        Mq[:3, 3] = Mp[:3, 3] + xp * du + np_ * (PISTOL_POUCH[1] / 2.0 + 1.7) + np.array([0, 0, -2.0])
        G.rbox(f"Carrier.PistolMags.Plate.{k + 1}", coll, (40.0, 3.0, 92.0), Mq, M["poly_tan"], bevel_mm=1.2)
        Mm = Mp.copy()
        Mm[:3, 3] = Mp[:3, 3] + xp * du + np.array([0, 0, PISTOL_POUCH[2] / 2.0 + 11.8])
        G.rbox(f"Carrier.PistolMags.Mag.{k + 1}", coll, (34.0, 16.0, 23.0), Mm, M["mag"], bevel_mm=2.0)
    out["pistol_mags"] = {"centre": [round(float(v)) for v in Mp[:3, 3]], "size": PISTOL_POUCH}

    # a flapped pouch on the left flank, just behind the third magazine pouch (drawn, half hidden by the arm)
    Mu, *_ = on_side(64.0, zc0 + 92.0, SIDE_POUCH)
    side = FR.pouch(coll, "Carrier.UtilPouch.L", SIDE_POUCH, Mu, KM, seed=5, flap=0.42)

    # ---------------------------------------------------------------- bind and finish
    collapse = G.arms_to_clavicle()
    kit = set()
    for F in [v[q] for v in straps.values() for q in ("field", "bed")]:
        F.bind(WS, rig)
    for F in [front_F] + front_F.subs + [v[q] for v in straps.values() for q in ("field", "bed")]:
        kit |= {o.name for o, *_ in F.made}
    for ob, p in front_ex:
        W.bind(ob, rig, anchors=None if p is None else np.reshape(p, (1, 3)), rigid=p is not None)
        kit.add(ob.name)
    for body_p, Fp, st, Mx in pouches + [(*side, Mu)]:
        at = Mx[:3, 3] - Mx[:3, 1] * 20.0
        for ob in [body_p] + st + [o for o, *_ in Fp.made]:
            W.bind(ob, rig, anchors=at[None], rigid=True)
            kit.add(ob.name)
    for ob in list(coll.all_objects):
        KIT.plain_attrs(ob)
        if ob.name in kit:
            pass
        elif ob.name == "Carrier.Radio.Pouch":      # it rides the rear bag it is sewn to (from the skin it stood off it)
            G.mount_bind(ob, rig, bag_r, Mr[:3, 3])
        elif ob not in (bag_r, pals_r):
            G.soft_bind(ob, body, rig, collapse=collapse)
    # fewer, whole objects: each pouch and its flap, tab and seams; each strap; the ladders; the panel
    FR.join_groups(coll)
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
