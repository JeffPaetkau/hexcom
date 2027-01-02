"""The gloves and rifles as the game draws them, for fit_hands.py: a glove bent by its finger bones, how deep a place is in a rifle, and a plain picture of both.

The raw numbers come from the game:  Godot --headless --path game res://scenes/SoldierDemo.tscn -- --surfaces FOLDER
Hand space is the rest pose in the game's axes: right +X, up +Y, forward -Z. Weapon space has its origin in the pistol grip, barrel along -Z.
"""
import json
import os

import numpy as np
from scipy.ndimage import map_coordinates
from scipy.spatial import cKDTree

HERE = os.path.dirname(os.path.abspath(__file__))
HAND = os.path.normpath(os.path.join(HERE, "..", "..", "..", "game", "assets", "soldiers", "hand.json"))
# Rig.cs: PalmR and PalmL, columns: along the fingers, across (the right thumb on -Y, the left on +Y), out of the palm.
PALM = {"R": (np.array([[.429, .501, -.751], [-.473, -.584, -.660], [-.769, .639, -.013]]), np.array([.5868, 1.0880, -.2571])),
        "L": (np.array([[-.429, .501, .751], [-.473, .584, -.660], [-.769, -.639, -.013]]), np.array([-.5868, 1.0880, -.2571]))}


def unit(v):
    return v / np.linalg.norm(v, axis=-1, keepdims=True)


def turn(axis, degrees):
    a, t = unit(np.asarray(axis, float)), np.radians(degrees)
    k = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) * np.cos(t) + np.sin(t) * k + (1 - np.cos(t)) * np.outer(a, a)


def square(m):
    x = unit(m[:, 0]); y = unit(m[:, 1] - x * (m[:, 1] @ x))
    return np.stack([x, y, np.cross(x, y)], 1)


def matrix(q):
    x, y, z, w = np.asarray(q, float) / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - w * z), 2 * (x * z + w * y)], [2 * (x * y + w * z), 1 - 2 * (x * x + z * z), 2 * (y * z - w * x)], [2 * (x * z - w * y), 2 * (y * z + w * x), 1 - 2 * (x * x + y * y)]])


def quaternion(m):
    w = np.sqrt(max(1e-12, 1 + np.trace(m))) / 2
    if w > .05: return np.array([m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], 4 * w * w]) / (4 * w)
    from scipy.spatial.transform import Rotation
    return Rotation.from_matrix(m).as_quat()


class Glove:
    """One hand of a man, as it hangs on his finger bones."""

    def __init__(self, folder, side, outfit="a0", table=None):
        table = table or json.load(open(HAND)); self.side = side; flip = np.array([-1, 1, 1.]) if side == "L" else np.ones(3)
        rows = np.fromfile(os.path.join(folder, f"glove_{outfit}.v"), "f4").reshape(-1, 36).astype(float); tris = np.fromfile(os.path.join(folder, f"glove_{outfit}.t"), "f4").reshape(-1, 3).astype(int)
        mine = rows[:, 0] * flip[0] > 0; to = np.cumsum(mine) - 1
        self.v = rows[mine, :3]; part = rows[mine, 3:]; self.t = to[tris[mine[tris].all(1)]]
        first = 0 if side == "L" else 15; self.w = part[:, first:first + 15]; self.rest = np.maximum(0, 1 - self.w.sum(1))
        self.joint = np.array(table["joints"]).reshape(15, 3) * flip; self.baked = np.array([matrix(q) for q in table["baked"][side]])
        self.closed = self.joint.copy()
        for i in range(15):
            if i % 3: self.closed[i] = self.closed[i - 1] + self.baked[i - 1] @ (self.joint[i] - self.joint[i - 1])
        palm, at = PALM[side]; self.palm, self.palm_at = square(palm), at
        # Each place of the glove in the space of every bone that has a hand in it.
        self.own = np.einsum("bji,vbj->vbi", self.baked, self.v[:, None] - self.closed[None])
        self.bone = np.where(self.w.max(1) > .5, self.w.argmax(1), -1)
        self.bone[(self.rest > .5)] = -2
        # Where each finger ends, straight.
        self.tip = []
        for f in range(5):
            b = f * 3 + 2; d = unit(self.joint[b] - self.joint[b - 1]); own = self.own[self.w[:, b] > .6, b]; self.tip.append(self.joint[b] + d * np.quantile(own @ d, .99))
        self.tip = np.array(self.tip)

    def joints(self, turns):
        at = self.joint.copy()
        for i in range(15):
            if i % 3: at[i] = at[i - 1] + turns[i - 1] @ (self.joint[i] - self.joint[i - 1])
        return at

    def bent(self, turns, which=None):
        """Its places with the fingers turned so, in hand space."""
        s = slice(None) if which is None else which; at = self.joints(turns)
        return np.einsum("vb,vbi->vi", self.w[s], at[None] + np.einsum("bij,vbj->vbi", np.asarray(turns), self.own[s])) + self.rest[s, None] * self.v[s]

    def on(self, p, basis, origin):
        """From hand space to the weapon's, the palm there having these columns and this middle."""
        return (p - self.palm_at) @ (basis @ self.palm.T).T + origin


class Rifle:
    """How deep a place is in a rifle: metres, above zero inside it."""

    def __init__(self, folder, name, step=.0015):
        v = np.fromfile(os.path.join(folder, name + ".v"), "f4").reshape(-1, 3).astype(float); t = np.fromfile(os.path.join(folder, name + ".t"), "f4").reshape(-1, 3).astype(int)
        self.v, self.t, self.step = v, t, step; self.low = v.min(0) - .012; n = np.ceil((v.max(0) + .012 - self.low) / step).astype(int) + 1
        a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]; k = np.maximum(1, np.ceil(np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2 / .0010 ** 2 * 1.5).astype(int))
        i = np.repeat(np.arange(len(t)), k); r = np.random.default_rng(1).random((len(i), 2)); f = r.sum(1) > 1; r[f] = 1 - r[f]
        self.skin = a[i] * (1 - r.sum(1))[:, None] + b[i] * r[:, :1] + c[i] * r[:, 1:]; self.tree = cKDTree(self.skin)
        votes = np.zeros(n, int)
        for axis in range(3): votes += self.inside(axis, n)
        self.solid = votes >= 2; grid = np.stack(np.meshgrid(*[np.arange(m) for m in n], indexing="ij"), -1).reshape(-1, 3) * step + self.low
        far = self.tree.query(grid, distance_upper_bound=.03, workers=-1)[0]; far[~np.isfinite(far)] = .03
        self.field = np.where(self.solid.reshape(-1), far, -far).reshape(n)

    def filled(self, ball=.008):
        """The same without the slots and holes a finger does not go into."""
        import copy
        from scipy.ndimage import distance_transform_edt as edt
        r = copy.copy(self); pad = int(np.ceil(ball / self.step)) + 2; s = np.pad(self.solid, pad); s |= edt(edt(~s) * self.step < ball) * self.step > ball; s = s[pad:-pad, pad:-pad, pad:-pad]
        r.field = np.where(s, np.maximum(self.field, (edt(s) - .5) * self.step), np.maximum(-.03, (.5 - edt(~s)) * self.step)); return r

    def inside(self, axis, n):
        """Along the lines of one direction: how often it has been gone into, less how often out of."""
        u, w = [k for k in range(3) if k != axis]; cross = np.zeros(n, np.int16); g = (self.v - self.low) / self.step
        for t in self.t:
            p = g[t]; d = (p[1, u] - p[0, u]) * (p[2, w] - p[0, w]) - (p[1, w] - p[0, w]) * (p[2, u] - p[0, u])
            if abs(d) < 1e-9: continue
            lo, hi = np.ceil(p.min(0) - 1e-9).astype(int), np.floor(p.max(0)).astype(int); a, b = np.meshgrid(np.arange(lo[u], hi[u] + 1), np.arange(lo[w], hi[w] + 1), indexing="ij")
            x, y = a + .0137, b + .0091
            l1 = ((x - p[0, u]) * (p[2, w] - p[0, w]) - (y - p[0, w]) * (p[2, u] - p[0, u])) / d; l2 = ((p[1, u] - p[0, u]) * (y - p[0, w]) - (p[1, w] - p[0, w]) * (x - p[0, u])) / d
            ok = (l1 >= 0) & (l2 >= 0) & (l1 + l2 <= 1)
            if not ok.any(): continue
            h = np.ceil(p[0, axis] + l1[ok] * (p[1, axis] - p[0, axis]) + l2[ok] * (p[2, axis] - p[0, axis])).astype(int).clip(0, n[axis] - 1); index = [None] * 3
            index[u], index[w], index[axis] = a[ok].clip(0, n[u] - 1), b[ok].clip(0, n[w] - 1), h
            np.add.at(cross, tuple(index), 1 if d > 0 else -1)
        return np.cumsum(cross, axis) != 0

    def deep(self, p):
        q = ((p - self.low) / self.step).T
        return map_coordinates(self.field, q, order=1, cval=-.03, mode="constant")


def picture(parts, eye, at, up=(0, 1, 0), size=520, wide=.24):
    """Parts are (places, triangles, colour); seen from `eye` along parallel lines."""
    z = unit(np.asarray(eye, float) - at); x = unit(np.cross(up, z)); y = np.cross(z, x); im = np.full((size, size, 3), .93); deep = np.full((size, size), -9.)
    for v, t, colour in parts:
        q = np.stack([(v - at) @ x, -(v - at) @ y, (v - at) @ z], 1); q[:, :2] = q[:, :2] / wide * size + size / 2; n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
        light = .35 + .65 * np.abs(n @ unit(z + .5 * y + .4 * x))
        for k, tri in enumerate(t):
            p = q[tri]; lo = np.floor(p.min(0)[:2]).astype(int).clip(0, size - 1); hi = np.ceil(p.max(0)[:2]).astype(int).clip(0, size - 1)
            if (p.max(0)[:2] < 0).any() or (p.min(0)[:2] > size).any(): continue
            d = (p[1, 0] - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[1, 1] - p[0, 1]) * (p[2, 0] - p[0, 0])
            if abs(d) < 1e-9: continue
            X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); l1 = ((X - p[0, 0]) * (p[2, 1] - p[0, 1]) - (Y - p[0, 1]) * (p[2, 0] - p[0, 0])) / d; l2 = ((p[1, 0] - p[0, 0]) * (Y - p[0, 1]) - (p[1, 1] - p[0, 1]) * (X - p[0, 0])) / d
            h = p[0, 2] + l1 * (p[1, 2] - p[0, 2]) + l2 * (p[2, 2] - p[0, 2]); s = deep[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1]; ok = (l1 >= 0) & (l2 >= 0) & (l1 + l2 <= 1) & (h > s)
            s[ok] = h[ok]; im[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1][ok] = np.array(colour) * light[k]
    return (im * 255).astype(np.uint8)


def fine(hi, side, table, one=.0018):
    """Morgan's own glove, thinned to a place every two millimetres and hung on the fingers as Hands.Hang does it: a Glove of more places and no triangles."""
    g = Glove.__new__(Glove); g.side = side; flip = np.array([-1, 1, 1.]) if side == "L" else np.ones(3); z = np.load(hi); v = z["v"].astype(float); W = z["w"]
    mine = (v[:, 0] * flip[0] > 0) & (W[:, [8, 9, 13, 14]].sum(1) > .9); v = v[mine]; _, first = np.unique(np.floor(v / one).astype(int), axis=0, return_index=True); g.v = v[first]; g.t = None
    g.joint = np.array(table["joints"]).reshape(15, 3) * flip; g.baked = np.array([matrix(q) for q in table["baked"][side]]); g.closed = g.joint.copy()
    for i in range(15):
        if i % 3: g.closed[i] = g.closed[i - 1] + g.baked[i - 1] @ (g.joint[i] - g.joint[i - 1])
    at = np.array([p[:3] for p in table["glove"]]) * flip; on = np.zeros((len(at), 15))
    for k, p in enumerate(table["glove"]):
        for b, w in zip(p[3::2], p[4::2]): on[k, int(b)] = w
    places = at * (1 - on.sum(1))[:, None] + np.einsum("gb,gbi->gi", on, g.closed[None] + np.einsum("bij,gbj->gbi", g.baked, at[:, None] - g.joint[None]))
    d, k = cKDTree(places).query(g.v, k=3); w = 1 / (d ** 2 + 1e-6); w /= w.sum(1, keepdims=True); g.w = np.einsum("vk,vkb->vb", w, on[k]); g.rest = np.maximum(0, 1 - g.w.sum(1))
    palm, at = PALM[side]; g.palm, g.palm_at = square(palm), at; g.own = np.einsum("bji,vbj->vbi", g.baked, g.v[:, None] - g.closed[None])
    g.bone = np.where(g.w.max(1) > .5, g.w.argmax(1), -1); g.bone[g.rest > .5] = -2
    g.tip = np.array([g.joint[f * 3 + 2] + (d := unit(g.joint[f * 3 + 2] - g.joint[f * 3 + 1])) * np.quantile(g.own[g.w[:, f * 3 + 2] > .6, f * 3 + 2] @ d, .99) for f in range(5)])
    return g
