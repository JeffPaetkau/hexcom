"""Foot placements that let him rest on one nearly straight leg: the smallest step from the hero pose that does it.

  "$SGT_PYIMG" -I scripts/anim/find_stances.py

For each resting stance it tries steps of the free foot and hip positions, solves both knees at the height where the leg with the weight
has the bend asked for, and prints the closest to the wanted free knee. Millimetres and degrees, X his left, Z forward, from the hero
pose. The winners go into game/characters/morgan/morgan_standing.json by hand; the game solves the knees itself.
"""
import json
import os

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
J = json.load(open(os.path.join(HERE, "..", "stages", "hero_pose.json")))["joints_world_mm"]
P = {k: np.array([v[0], v[2], -v[1]]) for k, v in J.items()}
HIP = {s: P[f"upperleg01.{s}"] for s in "RL"}
KNEE = {s: P[f"lowerleg01.{s}"] for s in "RL"}
ANKLE = {s: P[f"foot.{s}"] for s in "RL"}
UP = {s: np.linalg.norm(KNEE[s] - HIP[s]) for s in "RL"}
LOW = {s: np.linalg.norm(KNEE[s] - ANKLE[s]) for s in "RL"}
MID = (HIP["R"] + HIP["L"]) / 2
FLAT = np.array([1, 0, 1])
LINE = (ANKLE["R"] - ANKLE["L"]) * FLAT
BASE = float(((MID - ANKLE["L"]) * FLAT) @ LINE / (LINE @ LINE))
OFF = (MID - ANKLE["L"]) * FLAT - LINE * BASE


def bend(s, d):
    return np.degrees(np.arccos(np.clip((d * d - UP[s] ** 2 - LOW[s] ** 2) / (2 * UP[s] * LOW[s]), -1, 1)))


def reach2(s, b):
    return UP[s] ** 2 + LOW[s] ** 2 + 2 * UP[s] * LOW[s] * np.cos(np.radians(b))


def solve(side, load, foot, drop, knee, yaw):
    """Knees and hip height with the weight on `side`, the other foot moved by `foot`, the hips dropped `drop` deg on the free side."""
    a = {s: v.copy() for s, v in ANKLE.items()}
    free = "L" if side == "R" else "R"
    a[free] += [foot[0], 0, foot[1]]
    line = (a["R"] - a["L"]) * FLAT
    c = a["L"] * FLAT + line * load + OFF
    r, y = np.radians(-drop if side == "R" else drop), np.radians(yaw)
    turn = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]]) @ np.array(
        [[np.cos(r), -np.sin(r), 0], [np.sin(r), np.cos(r), 0], [0, 0, 1]])
    s = {k: turn @ (HIP[k] - MID) for k in "RL"}
    d = (c + s[side] - a[side]) * FLAT
    h = a[side][1] + np.sqrt(reach2(side, knee) - d @ d) - s[side][1]
    out = {k: bend(k, np.linalg.norm(np.array([c[0], h, c[2]]) + s[k] - a[k])) for k in "RL"}
    over = np.linalg.norm(d)
    return h - MID[1], out[side], out[free], over, np.linalg.norm(line)


print(f"hero: load {BASE:.3f}, knees R {bend('R', np.linalg.norm(HIP['R'] - ANKLE['R'])):.1f} L {bend('L', np.linalg.norm(HIP['L'] - ANKLE['L'])):.1f}, ankles {np.linalg.norm(LINE):.0f} mm apart")
for side, loads in (("R", np.arange(0.70, 0.86, 0.02)), ("L", np.arange(0.16, 0.40, 0.02))):
    best = []
    for load in loads:
        for x in range(0, 150, 15):
            for z in range(-150, 151, 15):
                foot = (-x, z) if side == "R" else (x, z)
                if np.hypot(*foot) > 145:
                    continue
                h, k, f, over, apart = solve(side, load, foot, 4.0, 6.0, 0)
                if apart < 300 or not np.isfinite(f) or f < 11:
                    continue
                best.append(((f - 19) ** 2 / 9 + (np.hypot(*foot) / 60) ** 2 + (over / 45) ** 2 + (h / 15) ** 2, round(float(load), 2), foot, h, k, f, over, apart))
    best.sort(key=lambda b: b[0])
    print(f"weight on {side}")
    for b in best[:6]:
        print(f"  load {b[1]:.2f} ({b[1] - BASE:+.2f}) free foot {b[2]} mm, hips {b[3]:+.0f} mm, knees {b[4]:.0f} and {b[5]:.0f}, hip joint {b[6]:.0f} mm off its ankle, feet {b[7]:.0f} apart")

print("swapping legs with the feet where a step left them (left foot, then right foot, moved):")
for lf, rf in (((-105, -60), (0, 0)), ((-105, -20), (0, 0)), ((-60, -30), (45, 30)), ((-40, 0), (60, 30)), ((0, 0), (90, 45)), ((-75, -30), (20, 10))):
    keep = {s: v.copy() for s, v in ANKLE.items()}
    ANKLE["L"] += [lf[0], 0, lf[1]]
    ANKLE["R"] += [rf[0], 0, rf[1]]
    for side, loads in (("R", (0.70, 0.74, 0.78)), ("L", (0.36, 0.32, 0.28, 0.24))):
        print(f"  L{lf} R{rf} on {side}: " + "; ".join("load {:.2f}: hips {:+.0f}, knees {:.0f} and {:.0f}, joint {:.0f} off".format(l, *solve(side, l, (0, 0), 4.5, 6.0, 0)[:4]) for l in loads))
    ANKLE.update(keep)
