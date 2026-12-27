"""Hands fitted to the rifles -> game/assets/soldiers/hand.json, which the game's Hands.cs reads. About a minute.

    python -I fit_hands.py [--rifle-of-morgan faces.bin]

A palm is pushed against the weapon until the glove lies on it, each finger is bent joint by joint until the next part of it meets the metal,
the thumb is the best of ten thousand, the forefinger lies along the receiver, and once more with its pad on the trigger. Needs Morgan's model
(git-ignored) for the glove and the rifle's mesh from the tactical cache. Morgan's own carbine is a Godot mesh: faces.bin is its GetFaces() as
raw floats; without it his hold is kept as it is in hand.json. How the glove was closed when the uniforms were baked ("baked") is kept too: it
is what export_hi.py takes from the hero clip. Prints the palms for WeaponSpec.cs and Morgan.cs.
Hand space is the rest pose in the game's axes: right +X, up +Y, forward -Z. Weapon space has its origin in the pistol grip, barrel along -Z.
"""
import json
import os
import struct
import sys

import numpy as np
from scipy.spatial import cKDTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ROOT, "game", "assets", "soldiers", "hand.json")
MODEL = r"E:/hexcom/game/characters/morgan/morgan.glb"
RIFLES = r"E:/hexcom/art/characters/sgt_morgan/cache/tactical/field/gear_rifles.npz"    # mesh_gear.py
SOLE = 0.0362                                   # Morgan's origin above his soles
WRIST = np.array([0.5746, 1.1397, -0.2029])     # Rig.cs: Hand.R
# Rig.cs: PalmR, columns: along the fingers, across, out of the palm
PALM = np.array([[.429, .501, -.751], [-.473, -.584, -.660], [-.769, .639, -.013]])
PALM_AT = np.array([.5868, 1.0880, -.2571])


def unit(v):
    return v / np.linalg.norm(v, axis=-1, keepdims=True)


def turn(axis, degrees):
    a, t = unit(np.asarray(axis, float)), np.radians(degrees)
    k = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) * np.cos(t) + np.sin(t) * k + (1 - np.cos(t)) * np.outer(a, a)


def quaternion(m):
    w = np.sqrt(max(1e-12, 1 + np.trace(m))) / 2
    return np.array([m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], 4 * w * w]) / (4 * w)


def square(m):
    x = unit(m[:, 0]); y = unit(m[:, 1] - x * (m[:, 1] @ x))
    return np.stack([x, y, np.cross(x, y)], 1)


def points(v, t, spacing=.0012):
    """A mesh as points close together."""
    a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
    n = np.maximum(1, np.ceil(np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2 / spacing ** 2 * 1.5).astype(int))
    i = np.repeat(np.arange(len(t)), n); r = np.random.default_rng(1).random((len(i), 2)); f = r.sum(1) > 1; r[f] = 1 - r[f]
    return a[i] * (1 - r.sum(1))[:, None] + b[i] * r[:, :1] + c[i] * r[:, 1:]


class Glove:
    """Morgan's glove and its finger bones at rest."""

    def __init__(self):
        b = open(MODEL, "rb").read(); n = struct.unpack("<I", b[12:16])[0]; g = json.loads(b[20:20 + n]); raw = b[28 + n:]

        def read(i):
            a = g["accessors"][i]; view = g["bufferViews"][a["bufferView"]]
            c = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
            t = np.dtype({5126: "f4", 5123: "u2", 5121: "u1", 5125: "u4"}[a["componentType"]]); s = view.get("byteStride", 0) or t.itemsize * c
            r = np.frombuffer(raw, "u1", count=s * (a["count"] - 1) + t.itemsize * c, offset=view.get("byteOffset", 0) + a.get("byteOffset", 0))
            r = np.ascontiguousarray(np.lib.stride_tricks.as_strided(r, (a["count"], t.itemsize * c), (s, 1))).view(t).reshape(a["count"], c)
            return r / np.iinfo(t).max if a.get("normalized") else r

        node = next(x for x in g["nodes"] if x.get("name") == "Morgan.Gloves"); skin = g["skins"][node["skin"]]
        part = g["meshes"][node["mesh"]]["primitives"][0]["attributes"]; to = np.array([-1, 1, -1.]); up = np.array([0, SOLE, 0])
        names = [g["nodes"][j]["name"] for j in skin["joints"]]
        bones = np.linalg.inv(read(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1))[:, :3, 3] * to + up
        self.v = read(part["POSITION"]) * to + up; j = read(part["JOINTS_0"]).astype(int); w = read(part["WEIGHTS_0"])
        self.at, self.weight = {}, {}
        for side in "LR":
            index = [names.index(f"finger{f}-{k}.{side}") for f in range(1, 6) for k in (1, 2, 3)]
            self.at[side] = bones[index].reshape(5, 3, 3); self.weight[side] = np.stack([(w * (j == i)).sum(1) for i in index], 1)


class Hand:
    """One hand on one weapon."""

    def __init__(self, glove, side, weapon):
        self.side, self.tree = side, weapon
        flip = np.array([1, 1, 1.]) if side == "R" else np.array([-1, 1, 1.])
        self.wrist = WRIST * flip
        palm = PALM * flip[:, None]
        if side == "L": palm[:, 1] *= -1                          # Rig.PalmL has the thumb on +Y
        self.palm, self.palm_at = square(palm), PALM_AT * flip
        self.joint = glove.at[side]; weight = glove.weight[side]; mine = glove.v[:, 0] * flip[0] > 0
        self.v, self.w = glove.v[mine], weight[mine]; tip, thick = [], []
        for f in range(5):
            last = self.w[:, f * 3 + 2]; d = unit(self.joint[f, 2] - self.joint[f, 1])
            tip.append(self.joint[f, 2] + d * np.quantile((self.v[last > .6] - self.joint[f, 2]) @ d, .99)); r = []
            for k in range(3):
                a = self.joint[f, k]; d = unit((self.joint[f, k + 1] if k < 2 else tip[f]) - a); q = self.v[self.w[:, f * 3 + k] > .7] - a
                r.append(np.median(np.linalg.norm(q - np.outer(q @ d, d), axis=1)) if len(q) > 5 else .011)
            thick.append(r)
        self.tip, self.thick = np.array(tip), np.array(thick)
        self.bones = [[self.joint[f, 1] - self.joint[f, 0], self.joint[f, 2] - self.joint[f, 1], self.tip[f] - self.joint[f, 2]] for f in range(5)]

    def lay(self, along, faces, near, give=.002):
        """The palm against the weapon: fingers this way, the palm facing that way, pushed on from ten centimetres off until it lies there and gives."""
        x = unit(np.array(along, float)); z = np.array(faces, float); z = unit(z - x * (z @ x)); self.basis = np.stack([x, np.cross(z, x), z], 1)
        self.turn = self.basis @ self.palm.T; self.origin = np.zeros(3); palm = self.on(self.v[self.w.sum(1) < .3]); n = self.basis[:, 2]; off = np.array(near) - n * .10
        while (off - near) @ n < .05:
            d = self.tree.query(palm + off)[0].min()
            if d < .0007: break
            off = off + n * max(d * .8, .0004)
        self.origin = off + n * give
        return self

    def on(self, p):
        """From the hand at rest to the weapon."""
        return (p - self.palm_at) @ self.turn.T + self.origin

    def gap(self, a, b, r, n=8, start=.08):
        k = np.linspace(start, 1, n)[:, None]
        return (self.tree.query(self.on(a) * (1 - k) + self.on(b) * k)[0] - r).min()

    def close(self, f, spread, start=-15, most=(95, 105, 75), least=(0, 8, 6), press=.0005):
        """A finger round it, joint by joint."""
        along, out = unit(self.joint[f, 2] - self.joint[f, 0]), self.palm[:, 2]; axis = unit(np.cross(along, out)); side = turn(out, spread); p, total, turns = self.joint[f, 0], start, []
        for k in range(3):
            best = low = total + (least[k] if k else 0)
            for a in np.arange(low, total + most[k], 1.5):
                if self.gap(p, p + side @ turn(axis, a) @ self.bones[f][k], self.thick[f, k]) < press: break
                best = a
            turns.append(side @ turn(axis, best)); p = p + turns[-1] @ self.bones[f][k]; total = best
        return turns

    def straight(self, f, along):
        """A finger straight along the weapon, brought in from the side until it touches."""
        a0, whole = self.joint[f, 0], self.tip[f] - self.joint[f, 0]; d0 = unit(self.turn @ whole); best = None
        for a in np.arange(35, -20, -1.):
            w = unit(unit(np.array(along, float)) + np.array([np.tan(np.radians(a)), 0, 0])); ax = np.cross(d0, w)
            t = self.turn.T @ turn(ax, np.degrees(np.arctan2(np.linalg.norm(ax), d0 @ w))) @ self.turn
            if self.gap(a0 + t @ whole * .35, a0 + t @ whole, max(self.thick[f, 1], .010), 10) < .0003: break
            best = t
        return [best] * 3

    def thumb(self, along, tip, over):
        """The best of all thumbs: against the weapon, along it, and no more bent than need be. `over` says which places of tip and knuckle are out of the question."""
        a0, whole = self.joint[0, 0], unit(self.tip[0] - self.joint[0, 0]); a1 = unit(np.cross(whole, self.palm[:, 2])); a2 = unit(np.cross(a1, whole)); tried = []
        for a in range(-80, 81, 10):
            for b in range(-80, 81, 10):
                root = turn(a1, a) @ turn(a2, b)
                for flex in (root @ a1, root @ a2):
                    for c in (-40, -20, 0, 20, 40):
                        for e in (-30, -15, 0, 15, 30):
                            if c * e < 0: continue
                            t = [root, turn(flex, c) @ root, turn(flex, c + e) @ root]; p = [a0]
                            for k in range(3): p.append(p[-1] + t[k] @ self.bones[0][k])
                            tried.append((t, p, abs(a) + abs(b) + abs(c) + abs(e)))
        p = self.on(np.array([t[1] for t in tried]).reshape(-1, 3)).reshape(-1, 4, 3); k = np.linspace(.1, 1, 6)[None, :, None]
        g = [(self.tree.query((p[:, i, None] * (1 - k) + p[:, i + 1, None] * k).reshape(-1, 3))[0].reshape(-1, 6) - r).min(1) for i, r in enumerate((.014, .0125, .0105))]
        cost = abs(g[1]) * 40 + abs(g[2]) * 60 + 1 - unit(p[:, 3] - p[:, 2]) @ unit(np.array(along, float)) + np.array([t[2] for t in tried]) * .004 + np.linalg.norm(p[:, 3] - tip, axis=1) * 6
        cost += 1e3 * ((g[0] < -.006) | (g[1] < -.0025) | (g[2] < -.001) | over(p[:, 3], p[:, 2]))
        return tried[int(cost.argmin())][0]

    def pull(self, trigger):
        """The forefinger with its pad on the trigger."""
        a0 = self.joint[1, 0]; axis = unit(np.cross(unit(self.joint[1, 2] - a0), self.palm[:, 2])); best = (9e9,)
        for a in range(-60, 61, 5):
            for s in range(-25, 26, 5):
                t0 = turn(self.palm[:, 2], s) @ turn(axis, a); flex = t0 @ axis; p1 = a0 + t0 @ self.bones[1][0]
                if min(self.tree.query(self.on(np.array([a0 + t0 @ self.bones[1][0] * .6, p1])))[0]) < .0095: continue
                for c in range(0, 100, 6):
                    t1 = turn(flex, c) @ t0; p2 = p1 + t1 @ self.bones[1][1]; free = self.tree.query(self.on(p2))[0]
                    for e in range(0, 60, 8):
                        t2 = turn(flex, c + e) @ t0; pad = self.on(p2 + t2 @ self.bones[1][2] * .65)
                        cost = np.linalg.norm(pad - trigger) * 60 + (abs(a) + abs(s)) * .002 + max(0, .0080 - free) * 60
                        if cost < best[0]: best = (cost, [t0, t1, t2])
        return best[1]


def listed(turns):
    return np.round([quaternion(t) for finger in turns for t in finger], 4).tolist()


def hold(glove, weapon, places, left_at, trigger, thumb=(-.034, .105)):
    tree = cKDTree(weapon); best = (9e9,)
    # the right hand: where on the grip the thumb gets over to the other side best
    for near in places:
        hand = Hand(glove, "R", tree).lay((-.30, -.10, -1), (-1, 0, -.35), near)
        t = hand.thumb((.05, -.30, -1), np.array([-.028, .012, -.006]), lambda tip, knuckle: (tip[:, 0] > -.018) | (knuckle[:, 0] > -.012) | (tip[:, 1] > .045))
        p = hand.joint[0, 0]
        for k in range(3): p = p + t[k] @ hand.bones[0][k]
        far = np.linalg.norm(hand.on(p) - [-.028, .012, -.006])
        if far < best[0]: best = (far, hand, t)
    right = best[1]; fingers = [best[2], right.straight(1, (-.02, .10, -1))] + [right.close(f, s) for f, s in ((2, 0), (3, 0), (4, -4))]
    left = Hand(glove, "L", tree).lay((.70, -.48, -.50), (.55, .83, 0), left_at)
    support = [left.thumb((.05, .15, -1), np.array([*thumb, left_at[2] - .075]), lambda tip, knuckle: tip[:, 0] > 0)] + [left.close(f, s) for f, s in ((1, 6), (2, 2), (3, -2), (4, -6))]
    for name, hand in (("Right", right), ("Left", left)): print(name, "columns", hand.basis.T.round(4).tolist(), "at", hand.origin.round(4).tolist())
    return {"L": listed(support), "R": listed(fingers), "press": listed([fingers[0], right.pull(np.array(trigger))] + fingers[2:])}


def main():
    glove = Glove(); kept = json.load(open(OUT)); out = {"about": kept["about"], "joints": glove.at["R"].reshape(-1, 3).round(5).tolist()}
    # How much of every finger bone is in a place of the glove, one hand, thinned out; the other is its mirror image.
    mine = (glove.v[:, 0] > 0) & (glove.v[:, 1] < 1.150); v, w = glove.v[mine], glove.weight["R"][mine]
    _, one = np.unique(np.floor(v / .0075).astype(int), axis=0, return_index=True)
    out["glove"] = [p.round(4).tolist() + [x for k in np.argsort(-q)[:3] if q[k] > .02 for x in (int(k), round(float(q[k]), 2))] for p, q in zip(v[one], w[one])]
    out["baked"] = kept["baked"]
    rifles = np.load(RIFLES)
    for name, left_at, thumb in (("squad_rifle", (-.004, .055, -.255), (-.036, .072)), ("guard_rifle", (-.004, .075, -.285), (-.034, .080))):
        print(name); out[name] = hold(glove, points(rifles[name + ".v"].astype(float), rifles[name + ".t"]), [(0, -.004, .030)], left_at, (.001, .018, -.0590), thumb)
    out["service_rifle"] = kept["service_rifle"]                    # the specialists' weapons are still held as the first rifle was
    if "--rifle-of-morgan" in sys.argv:
        faces = np.fromfile(sys.argv[sys.argv.index("--rifle-of-morgan") + 1], "f4").reshape(-1, 3).astype(float)
        out["carbine"] = hold(glove, points(faces, np.arange(len(faces)).reshape(-1, 3)), [(0, -.002, .026)], (-.004, .080, -.300), (.001, .016, -.0744))
    else:
        out["carbine"] = kept["carbine"]
    loose = {}
    for side in "LR":
        hand = Hand(glove, side, None); a = unit(np.cross(unit(hand.tip[0] - hand.joint[0, 0]), hand.palm[:, 2]))
        loose[side] = listed([[turn(a, x) for x in (6, 14, 22)]] + [[turn(np.cross(unit(hand.joint[f, 2] - hand.joint[f, 0]), hand.palm[:, 2]), x + 3 * f) for x in (10, 28, 42)] for f in range(1, 5)])
    out["loose"] = loose
    where = sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv else OUT
    json.dump(out, open(where, "w"), separators=(",", ":")); print(where, os.path.getsize(where), "bytes")


main()
