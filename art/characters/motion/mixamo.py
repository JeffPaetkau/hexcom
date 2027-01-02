"""Recordings from Mixamo -> game/assets/soldiers/motion/local/, which is not in git and must not be: SOURCE.txt beside the recordings.

    blender -b --factory-startup -P fbx_joints.py -- in.fbx out.json      once for each, into tmp/fbx
    python -I mixamo.py                                                    what the game plays
    python -I mixamo.py sheet out.png name [frames] [from] [to] [bearings]  the recording itself as a stick figure
"""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
JOINTS = os.path.join(ROOT, "tmp", "fbx")


class Rec:
    """One of them in our axes: he looks along -z, his right is +x, metres, 30 pictures a second."""

    def __init__(self, name):
        d = json.load(open(os.path.join(JOINTS, name + ".json")))
        self.name, self.dt = name, 1 / d["fps"]
        self.bones = [b.split(":")[-1] for b in d["bones"]]
        self.parent = [None if p is None else self.bones.index(p.split(":")[-1]) for p in d["parents"]]
        about = np.array([[-1.0, 0, 0], [0, 0, 1], [0, 1, 0]])
        t, r = np.array(d["t"]), np.array(d["rest"])
        self.at = t[:, :, 9:] @ about.T
        self.axes = about @ t[:, :, :9].reshape(len(t), -1, 3, 3).transpose(0, 1, 3, 2)
        rest = about @ r[:, :9].reshape(-1, 3, 3).transpose(0, 2, 1)
        # Against how he stands with his arms out, so that every joint's turn is that of a man who looks along -z.
        self.turn = self.axes @ rest.transpose(0, 2, 1)
        self.rest = r[:, 9:] @ about.T

    def __len__(self): return len(self.at)

    def i(self, name): return self.bones.index(name)

    def joint(self, name): return self.at[:, self.i(name)]

    def frame(self, name): return self.turn[:, self.i(name)]


def sheet(out, name, n=12, a=0, b=None, bearings=(90, 0), wide=1.9, tile=(160, 230)):
    from PIL import Image, ImageDraw
    t = Rec(name); b = len(t) - 1 if b is None else min(b, len(t) - 1)
    img = Image.new("RGB", (tile[0] * n, tile[1] * len(bearings)), (236, 232, 226)); d = ImageDraw.Draw(img); s = tile[0] / wide
    for row, bearing in enumerate(bearings):
        r0 = np.radians(bearing); right = np.cos(r0) * np.array([-1.0, 0, 0]) + np.sin(r0) * np.array([0, 0, -1.0])
        for k, i in enumerate(np.linspace(a, b, n).astype(int)):
            c = t.joint("Hips")[i]; base = tile[1] * (row + 1) - 18
            P = lambda q: (tile[0] * (k + .5) + ((q - c) @ right) * s, base - q[1] * s)
            d.line([(tile[0] * k, base), (tile[0] * (k + 1), base)], fill=(170, 165, 158))
            for j, p in enumerate(t.parent):
                if p is None or "Hand" in t.bones[j] and t.bones[j][-1].isdigit(): continue
                m = t.bones[j]; col = (40, 90, 190) if m.startswith("Left") else (200, 60, 40) if m.startswith("Right") else (50, 50, 50)
                d.line([P(t.at[i, p]), P(t.at[i, j])], fill=col, width=1 if "Hand" in m and m[-1].isdigit() else 3)
            if row == 0: d.text((tile[0] * k + 4, 4), "%d  %.2f s" % (i, i * t.dt), fill=(90, 90, 90))
        d.text((4, tile[1] * row + 16), name, fill=(0, 0, 0))
    img.save(out)


OUT = os.path.join(ROOT, "game", "assets", "soldiers", "motion", "local", "reload.json")

# What is kept of each, in its own seconds, and when in it: the left hand leaves the fore-end, has the magazine, draws it, lets it fall, has the new one,
# has it home, lets go of it, takes the cocking handle, has it back, is on the fore-end again. Out of the crouched one the places where he fumbles are cut.
RELOADS = {
    "stand": ("reload_stand", [(0.0, 2.80)], dict(leaves=0.24, grabs=0.52, draws=0.66, drops=0.88, pouch=1.27, home=1.57, lets=1.72, cocks=2.02, cocked=2.16, back=2.50)),
    "crouch": ("reload_crouch", [(0.0, 0.50), (0.86, 2.95), (3.22, 4.30), (5.20, 5.95)], dict(leaves=0.20, grabs=0.98, draws=1.12, drops=1.52, pouch=1.78, home=2.88, lets=3.30, cocks=3.95, cocked=4.25, back=5.42)),
    "walk": ("reload_walk", [(0.45, 3.25)], dict(leaves=0.72, grabs=1.02, draws=1.14, drops=1.34, pouch=1.72, home=2.10, lets=2.20, cocks=2.50, cocked=2.66, back=3.04)),
}
FADE = 0.14


def angles(r):
    """Turn matrices as (forward, left, right), what Rig.Turn takes."""
    return np.degrees(np.stack([-np.arcsin(np.clip(-r[:, 1, 2], -1, 1)), np.unwrap(np.arctan2(r[:, 0, 2], r[:, 2, 2])), -np.unwrap(np.arctan2(r[:, 1, 0], r[:, 1, 1]))], 1))


def unit(v): return v / np.linalg.norm(v, axis=1)[:, None]


def reload(name, parts, marks, every=1 / 30):
    """Against how he stands at first, aiming level straight ahead: hips, chest and head; the weapon from between the shoulders; the left palm on the weapon and on the man."""
    t = Rec(name)
    mid = (t.joint("LeftArm") + t.joint("RightArm")) / 2
    palm = lambda s: t.joint(s + "Hand") + 0.9 * (t.joint(s + "HandMiddle1") - t.joint(s + "Hand"))
    r, l = palm("Right"), palm("Left")
    gun = np.einsum("fij,jk->fik", t.frame("RightHand"), t.frame("RightHand")[0].T)
    hips = t.joint("Hips"); went = hips - hips[:1]
    if name.endswith("walk"): went = went - went[-1:] * np.arange(len(t))[:, None] / (len(t) - 1)
    turns = [angles(t.frame(b)) for b in ("Hips", "Spine2", "Head")]
    h = t.frame("LeftHand")
    fist = np.linalg.norm(t.joint("LeftHandMiddle4" if "LeftHandMiddle4" in t.bones else "LeftHandMiddle3") - t.joint("LeftHand"), axis=1)
    rows = np.concatenate([went, *[a - a[:1] for a in turns], r - mid, angles(gun), np.einsum("fji,fj->fi", gun, l - r), l - mid,
                           unit(h @ np.array([-1.0, 0, 0])), unit(h @ np.array([0, -1.0, 0])), unit(t.joint("LeftForeArm") - t.joint("LeftArm")), np.clip((fist - 0.115) / 0.07, 0, 1)[:, None]], 1)

    def at(sec):
        x = np.clip(np.asarray(sec) / t.dt, 0, len(t) - 1.001); i = x.astype(int); f = (x - i)[:, None]
        return rows[i] * (1 - f) + rows[i + 1] * f

    # One part runs on for a moment while the next begins.
    total, starts = 0.0, []
    for a, b in parts: starts.append(total); total += b - a
    clock = np.arange(0, total, every); out = at(parts[0][0] + clock)
    for k in range(1, len(parts)):
        w = np.clip((clock - starts[k]) / FADE + 0.5, 0, 1); w = (w * w * (3 - 2 * w))[:, None]
        out = out * (1 - w) + at(parts[k][0] + clock - starts[k]) * w
    when = {}
    for m, sec in marks.items():
        k = [i for i, (a, b) in enumerate(parts) if a <= sec <= b][0]; when[m] = round(starts[k] + sec - parts[k][0], 3)
    arm = np.linalg.norm(t.joint("LeftArm")[0] - t.joint("LeftForeArm")[0]) + np.linalg.norm(t.joint("LeftForeArm")[0] - t.joint("LeftHand")[0])
    return {"from": name, "every": every, "arm": round(float(arm), 4), "when": when, "wide": out.shape[1], "rows": [round(float(x), 3) for x in out.ravel()]}


def reloads():
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    data = {k: reload(*v) for k, v in RELOADS.items()}
    with open(OUT, "w", newline="\n") as f: json.dump(data, f, separators=(",", ":"))
    for k, d in data.items(): print(k, d["from"], len(d["rows"]) // d["wide"], "rows of", d["wide"], "%.2f s" % (len(d["rows"]) // d["wide"] * d["every"]), d["when"])
    print(OUT, os.path.getsize(OUT) // 1024, "KB")


if __name__ == "__main__":
    a = sys.argv[1:]
    if a and a[0] == "sheet": sheet(a[1], a[2], int(a[3]) if len(a) > 3 else 12, int(a[4]) if len(a) > 4 else 0, int(a[5]) if len(a) > 5 else None, [float(x) for x in a[6].split(",")] if len(a) > 6 else (90, 0))
    else: reloads()
