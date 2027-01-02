"""The game's 23 bones, and which of Morgan's 163 each one stands for.

Space of everything in this folder: metres, x to the soldier's right, y up, -z ahead of him, the sole of the boot at 0. (Godot's own, so nothing is
turned on the way in.) From Morgan's Blender space: (x, y, z) -> (-x, z + SOLE, y). game/scripts/soldiers/Rig.cs holds the same joints.
"""
import os
import re

import numpy as np

SOLE = 0.0362
HERE = os.path.dirname(os.path.abspath(__file__))
HI = r"E:/hexcom/art/characters/sgt_morgan/cache/tactical"                  # export_hi.py's parts
CACHE = os.environ.get("SGT_TACTICAL", r"E:/hexcom-wt/looks/tmp/field3")         # what the game's files were last made from; HI/field is of 27 December, and a bake from there would bring the old clothes back
if not os.path.isdir(CACHE): raise SystemExit(f"[rig] {CACHE} is not there: point SGT_TACTICAL at a copy, or start with an empty folder and build.sh heads")
MORGAN = r"E:/hexcom/game/characters/morgan"
GAME = os.path.normpath(os.path.join(HERE, "..", "..", "..", "game", "assets", "soldiers"))

NAMES = ["Pelvis", "Spine", "Chest", "Neck", "Head",
         "ClavicleL", "UpperArmL", "LowerArmL", "HandL", "FingersL",
         "ClavicleR", "UpperArmR", "LowerArmR", "HandR", "FingersR",
         "ThighL", "ShinL", "FootL", "ToesL", "ThighR", "ShinR", "FootR", "ToesR"]
B = {n: i for i, n in enumerate(NAMES)}
REST = np.array([[0, 1.0269, .0146], [0, 1.1288, .0369], [0, 1.2664, .0406], [0, 1.6276, -.0026], [0, 1.7203, -.0332],
                 [-.0241, 1.5488, -.0184], [-.2114, 1.5199, -.0076], [-.4393, 1.2686, -.0112], [-.5746, 1.1397, -.2029], [-.6210, 1.0880, -.2880],
                 [.0241, 1.5488, -.0184], [.2114, 1.5199, -.0076], [.4393, 1.2686, -.0112], [.5746, 1.1397, -.2029], [.6210, 1.0880, -.2880],
                 [-.1125, 1.0269, .0146], [-.1582, .5706, -.0198], [-.1996, .1117, 0], [-.1720, .0620, -.1514],
                 [.1125, 1.0269, .0146], [.1582, .5706, -.0198], [.1996, .1117, 0], [.1720, .0620, -.1514]])


def to_game(v):
    v = np.asarray(v)
    return np.stack([-v[..., 0], v[..., 2] + SOLE, v[..., 1]], -1)


def turn_to_game(n):
    return np.stack([-n[..., 0], n[..., 2], n[..., 1]], -1)


def bone_of(name):
    """Index of the game bone that carries this bone of Morgan's."""
    side = name[-1] if name.endswith((".L", ".R")) else ""
    n = name[:-2] if side else name
    if n.startswith(("root", "pelvis")): return B["Pelvis"]
    if n in ("spine05", "spine04"): return B["Pelvis"] if n == "spine05" else B["Spine"]
    if n == "spine03": return B["Spine"]
    if n in ("spine02", "spine01") or n.startswith("breast"): return B["Chest"]
    if n.startswith("neck"): return B["Neck"] if n != "neck03" else B["Head"]
    if n.startswith(("clavicle", "shoulder01")): return B["Clavicle" + side]
    if n.startswith("upperarm"): return B["UpperArm" + side]
    if n.startswith("lowerarm"): return B["LowerArm" + side]
    if n.startswith(("wrist", "metacarpal")): return B["Hand" + side]
    if n.startswith("finger1"): return B["Hand" + side]
    if n.startswith("finger"): return B["Fingers" + side]
    if n.startswith("upperleg"): return B["Thigh" + side]
    if n.startswith("lowerleg"): return B["Shin" + side]
    if n.startswith("foot"): return B["Foot" + side]
    if re.match(r"toe\d", n): return B["Toes" + side]
    return B["Head"]


OVER = {"Spine": "Pelvis", "Chest": "Spine", "Neck": "Chest", "Head": "Neck", **{a + s: b + (s if b not in ("Chest", "Pelvis") else "") for s in "LR" for a, b in (
    ("Clavicle", "Chest"), ("UpperArm", "Clavicle"), ("LowerArm", "UpperArm"), ("Hand", "LowerArm"), ("Fingers", "Hand"), ("Thigh", "Pelvis"), ("Shin", "Thigh"), ("Foot", "Shin"), ("Toes", "Foot"))}}
HALF = .55


def pose(name, t, half=None):
    """Axes and origins of the bones `t` of the way into the tailor's posture, which is HALF of the one written down in ready.txt: every joint turned that much."""
    q = np.loadtxt(os.path.join(HERE, name)); M = np.stack([q[:, 0:3], q[:, 3:6], q[:, 6:9]], 2); O = q[:, 9:12]; t = t * (HALF if half is None else half); N, P = np.zeros_like(M), np.zeros_like(O)
    order = ["Pelvis"] + list(OVER)
    for n in order:
        b = B[n]; up = B[OVER[n]] if n in OVER else None; L = M[b] if up is None else M[up].T @ M[b]; c = np.clip((np.trace(L) - 1) / 2, -1, 1); a = np.arccos(c); x = np.array([L[2, 1] - L[1, 2], L[0, 2] - L[2, 0], L[1, 0] - L[0, 1]])
        if a > 2e-3: x = x / np.linalg.norm(x); K = np.array([[0, -x[2], x[1]], [x[2], 0, -x[0]], [-x[1], x[0], 0]]); L = np.eye(3) + np.sin(a * t) * K + (1 - np.cos(a * t)) * K @ K
        N[b] = L if up is None else N[up] @ L; P[b] = REST[b] * (1 - t) + O[b] * t if up is None else P[up] + N[up] @ (REST[b] - REST[up])
    return N, P


def posed(v, w, M, O):
    out = np.zeros_like(v, dtype=np.float64)
    for b in range(23):
        k = w[:, b] > 1e-4
        if k.any(): out[k] += w[k, b][:, None] * ((v[k] - REST[b]) @ M[b].T + O[b])
    return out
