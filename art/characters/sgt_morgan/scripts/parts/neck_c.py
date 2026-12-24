"""TRIAL (2026-12-24, round 4): the near side of his neck brought in to the drawing's outline, on a copy of the round 3 head.

  "$SGT_BLENDER" -b --python scripts/parts/neck_c.py            cache/parts/head_c.blend -> cache/parts/head_c4.blend
  "$SGT_PYIMG" -I scripts/parts/neck_c.py                       cache/scanhead_c/hair.npz -> cache/round4_c/scanhead/hair.npz (stubble and clipped hair on that skin)

Measured in the hero view: his neck's outline on his right ran at x 766 of the drawing's pixels from the ear down, the drawn one at 771; the neck was 138 mm
broad there. One field in the posed world (mm) moves both: nothing on the face, the jaw's line or the ear, all of it 25 mm below and behind them.
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
RIGHT, LEFT = 11.5, 3.0                     # mm inward on his right (5.5 px of the drawing) and his left (not visible in the drawing: kept small)
DOWN = 32.0                                 # mm the skin goes on further down inside the scarf
MID, HALF = -79.0, 68.0                     # the neck's middle and half breadth, posed
EAR = (1644.0, 1668.0)                      # all of it below the first height, nothing above the second (the lobe ends at 1660)
# the jaw's line from ear to chin to ear, posed (LM68 points 1..15 of cache/scanhead_c/placed.npz)
JAW = np.array([(-141, -92, 1697), (-137, -94, 1678), (-130, -97, 1660), (-120, -104, 1636), (-100, -113, 1613), (-81, -124, 1602), (-59, -140, 1597), (-39, -139, 1593), (-22, -128, 1601),
                (-12, -105, 1609), (-4, -86, 1621), (6, -69, 1643), (8, -59, 1666), (12, -52, 1679), (14, -49, 1699)], float)


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def field(P):
    """Displacement (n x 3, mm) of posed points P (n x 3, mm)."""
    P = np.asarray(P, float).reshape(-1, 3)
    line = np.concatenate([a + (b - a) * np.linspace(0, 1, 12, endpoint=False)[:, None] for a, b in zip(JAW[:-1], JAW[1:])] + [JAW[-1:]])
    away = np.empty(len(P))
    for i in range(0, len(P), 20000):
        d = P[i:i + 20000, None] - line[None]
        r = np.linalg.norm(d, axis=2)
        k = r.argmin(1)
        c = d[np.arange(len(k)), k]
        away[i:i + 20000] = np.where(0.7 * c[:, 1] - 0.7 * c[:, 2] > 0, r[np.arange(len(k)), k], 0)       # only below or behind the line
    m = ss(6, 40, away) * (1 - ss(*EAR, P[:, 2]))
    s = (MID - P[:, 0]) / HALF                                                                             # + his right
    D = np.zeros_like(P)
    D[:, 0] = m * (RIGHT * ss(.12, .85, s) - LEFT * ss(.12, .85, -s))
    return D


def foot(P):
    """Below z 1605 the scan widens again to its ragged edge, which stood out of the open scarf as a spur: held to the breadth it has just above."""
    c = np.array([-82.0, -12.0])
    q = P[:, :2] - c
    r, a = np.linalg.norm(q, axis=1), np.arctan2(q[:, 0], -q[:, 1])
    low = (P[:, 2] < 1612) & (P[:, 1] > -100)
    band = (P[:, 2] > 1598) & (P[:, 2] < 1622) & (r < 110) & (P[:, 1] > -92)                       # not the jaw
    g = np.radians(np.arange(-180, 180, 5.0))
    far = np.full(len(g), np.nan)
    for i, x in enumerate(g):
        k = band & (np.abs(np.angle(np.exp(1j * (a - x)))) < .14)
        if k.sum() > 2:
            far[i] = np.percentile(r[k], 80)
    ok = ~np.isnan(far)
    far = np.interp(g, g[ok], far[ok], period=2 * np.pi)
    far = (np.roll(far, 1) + 2 * far + np.roll(far, -1)) / 4
    side = ss(np.radians(25), np.radians(60), np.abs(a))                                             # the throat itself runs forward to the collar bones: left alone
    over = np.maximum(r - np.interp(a, g, far, period=2 * np.pi), 0) * side * low * (1 - ss(1596, 1612, P[:, 2]))
    D = np.zeros_like(P)
    D[:, :2] = -q / np.maximum(r, 1)[:, None] * over[:, None]
    # and drawn out downwards: the sheet's edge (z 1535 to 1565), with the ring that goes on from it, came into sight in the lower opening
    D[:, 2] = -DOWN * np.clip((1600 - P[:, 2]) / 50, 0, 1) ** 1.5 * ss(-104, -94, P[:, 1])
    return D


def skin():
    import bpy
    sys.path[:0] = [HERE, os.path.dirname(HERE)]
    import common as C
    import shirt_sleeves as SLV
    body, rig = C.open_base()
    coll = C.load_part("head_c", rig)
    C.apply_hero_pose(rig)
    bpy.context.view_layer.update()
    for name in ("Head.Skin", "Head.Game.Skin"):
        ob = bpy.data.objects[name]
        me = ob.data
        n = len(me.vertices)
        names = [g.name for g in ob.vertex_groups]
        W = np.zeros((n, len(names)))
        for v in me.vertices:
            for g in v.groups:
                W[v.index, g.group] = g.weight
        W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
        M = np.einsum("vb,bij->vij", W, np.array([SLV.pose_mats(rig, [b])[0] for b in names]))

        def get(store):
            a = np.empty(n * 3, np.float32)
            store.foreach_get("co", a)
            return a.reshape(-1, 3).astype(float) * 1000
        R = get(me.vertices)
        P = np.einsum("vij,vj->vi", M[:, :3, :3], R) + M[:, :3, 3]
        D = field(P)
        D += foot(P + D)
        d = np.einsum("vij,vj->vi", np.linalg.inv(M[:, :3, :3]), D)                                      # the same move in the rest pose
        for store in ([k.data for k in me.shape_keys.key_blocks] if me.shape_keys else []) + [me.vertices]:
            store.foreach_set("co", ((get(store) + d) / 1000).astype(np.float32).ravel())
        me.update()
        z = P[:, 2]
        C.say("neck", name, "moved up to", np.abs(D[:, 0]).max().round(1), "mm;", int((np.abs(D[:, 0]) > .1).sum()), "of", n, "points, z", z[np.abs(D[:, 0]) > .1].min().round(), "to", z[np.abs(D[:, 0]) > .1].max().round())
    C.rest_pose(rig)
    import json
    info = json.load(open(os.path.join(C.PARTS_DIR, "head_c.json")))
    C.save_part("head_c4", coll, {**info, "neck_c": {"right": RIGHT, "left": LEFT}})


def strands():
    src, dst = (os.path.join(PROJECT, "cache", *p, "hair.npz") for p in (("scanhead_c",), ("round4_c", "scanhead")))
    Z = dict(np.load(src))
    for k in ("fuzz", "short"):
        d = field(Z[k][:, 0])
        Z[k] = (Z[k] + d[:, None]).astype(np.float32)
        print("[neck]", k, int((np.abs(d[:, 0]) > .1).sum()), "of", len(d), "strands moved, up to", np.abs(d[:, 0]).max().round(1), "mm")
    np.savez(dst, **Z)


if __name__ == "__main__":
    if "bpy" in sys.modules:
        skin()
    else:
        strands()
