"""Hands fitted to every rifle -> game/assets/soldiers/hand.json (the fingers) and the palms for WeaponSpec.cs, which it prints. Some five minutes.

    python -I fit_hands.py FOLDER [rifle ...] [--left]      FOLDER: what the game wrote with --surfaces (see surfaces.py)

The palm is laid against the weapon in many ways and the best is kept: the left one under the fore-end, cupped, its heel on his side of it; the right one as high on
the grip as it goes. In each of them the fingers are closed joint by joint, each until the glove's own surface meets the metal, and the thumb comes over from the
other side. The forefinger lies along the receiver, a little bent, and once more with its pad on the trigger. fit_first.py made the joints, the glove's weights and
the open hand, and the closed one of Morgan's own carbine; those are kept.
"""
import json
import os
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from surfaces import HAND, Rifle, fine, quaternion, turn, unit  # noqa: E402

GLOVES = os.environ.get("SGT_GLOVES", r"E:/hexcom/art/characters/sgt_morgan/cache/tactical/hi_gloves.npz")
# Where along the barrel the left palm goes.
RIFLES = {"squad_rifle": -.262, "guard_rifle": -.285, "energy_carbine": -.285, "smg": -.215, "auto_rifle": -.325, "marksman_rifle": -.325, "kinetic_rifle": -.300, "energy_rifle": -.315}
GIVE = .0010                                                        # a glove gives so much


class Hand:
    def __init__(self, glove, rifle):
        self.g, self.r = glove, rifle; g = glove; self.out = g.palm[:, 2]
        self.parts = [g.own[g.bone == b, b] for b in range(15)]; self.parts = [p[:: max(1, len(p) // 90)] for p in self.parts]
        flat = g.bone == -2; self.flat = g.v[flat][:: max(1, flat.sum() // 500)]
        # The web between thumb and forefinger, and what of the palm is turned to what he holds.
        self.face = ((self.flat - g.palm_at) @ self.out > -.004) & (np.linalg.norm(self.flat - g.palm_at, axis=1) < .062)
        self.axis = [unit(np.cross(unit(g.joint[f * 3 + 2] - g.joint[f * 3]), self.out)) for f in range(5)]

    def lay(self, along, faces, near, start=.09):
        """The palm against the weapon from ten centimetres off."""
        x = unit(np.array(along, float)); z = np.array(faces, float); z = unit(z - x * (z @ x)); self.basis = np.stack([x, np.cross(z, x), z], 1); self.turn = self.basis @ self.g.palm.T; n = z
        p = (self.flat - self.g.palm_at) @ self.turn.T + near; steps = np.arange(-start, .05, .001)
        d = self.r.deep((p[None] + steps[:, None, None] * n).reshape(-1, 3)).reshape(len(steps), -1).max(1); hit = np.argmax(d > GIVE * 1.5)
        self.origin = np.array(near) + n * (steps[hit] - .0005 if d.max() > GIVE * 1.5 else 0); q = p + self.origin - near; self.lies = self.r.deep(q)
        return self

    def deep(self, b, at, turns):
        """How deep a finger's part is for many turns of its bone about one joint: one number each."""
        p = at[None, None] + np.einsum("aij,vj->avi", turns, self.parts[b]); w = (p - self.g.palm_at) @ self.turn.T + self.origin
        return self.r.deep(w.reshape(-1, 3)).reshape(len(turns), -1).max(1)

    def close(self, f, spread, first=(-25, 85), least=(-3, -2), most=(105, 70)):
        g, at, out, gaps = self.g, self.g.joint[f * 3], [], []; side = turn(self.out, spread); total = None
        for k in range(3):
            low, high = first if k == 0 else (total + least[k - 1], total + most[k - 1]); a = np.arange(low, high + .1, 1.5); R = np.array([side @ turn(self.axis[f], x) for x in a]); d = self.deep(f * 3 + k, at, R)
            free = d < GIVE
            # From open to closed: up to the last before it goes in. Where it is in already when open, the first that is free.
            if free.any(): i = int(np.argmax(free)); j = i + int(np.argmax(~free[i:])) - 1 if (~free[i:]).any() else len(a) - 1
            else: j = int(np.argmin(d))
            # A finger that meets nothing closes only as the one before it does.
            # Nor does one go further round than its neighbour.
            if k and not (~free).any(): j = min(j, int(np.argmin(np.abs(a - total - 32))))
            total = a[j]
            if k == 0: self.root = total
            out.append(R[j]); gaps.append(-float(d[j])); at = at + R[j] @ (g.joint[f * 3 + k + 1] - g.joint[f * 3 + k] if k < 2 else 0 * self.out)
        return np.array(out), np.array(gaps)

    def places(self, f, turns):
        """Its joints and its tip on the weapon."""
        g = self.g; p = [g.joint[f * 3]]; ends = [g.joint[f * 3 + 1], g.joint[f * 3 + 2], g.tip[f]]
        for k in range(3): p.append(p[-1] + turns[k] @ (ends[k] - g.joint[f * 3 + k]))
        return (np.array(p) - g.palm_at) @ self.turn.T + self.origin

    def thumb(self, along, bound, step=12):
        """Over the other side: on the weapon with all its length if it can be, along it, no more bent than need be."""
        g = self.g; whole = unit(g.tip[0] - g.joint[0]); a1 = unit(np.cross(whole, self.out)); a2 = unit(np.cross(a1, whole)); tried, far = [], []
        roots = [(a, b) for a in range(-60, 73, step) for b in range(-72, 73, step)]; R0 = np.array([turn(a1, a) @ turn(a2, b) for a, b in roots]); d0 = self.deep(0, g.joint[0], R0)
        for (a, b), R, d in zip(roots, R0, d0):
            if d > .004: continue
            p1 = g.joint[0] + R @ (g.joint[1] - g.joint[0])
            for which in (a1, a2):
                flex = R @ which; cs = np.arange(-60, 61, 10.); C = np.array([turn(flex, c) @ R for c in cs]); d1 = self.deep(1, p1, C)
                for c, R1, e1 in zip(cs, C, d1):
                    if e1 > GIVE * 1.5: continue
                    p2 = p1 + R1 @ (g.joint[2] - g.joint[1]); es = np.arange(0, 46, 9.) * (1 if c >= 0 else -1); E = np.array([turn(flex, c + e) @ R for e in es]); d2 = self.deep(2, p2, E)
                    for e, R2, e2 in zip(es, E, d2):
                        if e2 > GIVE * 1.5: continue
                        t = np.array([R, R1, R2]); q = self.places(0, t)
                        cost = -e1 * 60 - e2 * 140 - max(d, -.02) * 15 + 1.2 * (1 - unit(q[3] - q[2]) @ unit(np.array(along, float))) + .5 * (1 - unit(q[2] - q[1]) @ unit(np.array(along, float))) + (abs(a) + abs(b)) * .006 + (abs(c) + abs(e)) * .004 + bound(q)
                        tried.append((cost, len(tried), t))
        if not tried: return 99., np.array([np.eye(3)] * 3)
        best = min(tried); return best[0], best[2]

    def along(self, f, way, bends=(0, 9, 15), low=-.02):
        """A finger along the weapon, a little bent, brought in from the side until it touches."""
        g = self.g; whole = unit(g.tip[f] - g.joint[f * 3]); best = None
        for side in np.arange(40, -25, -1.):
            w = unit(np.array(way, float) + np.array([np.tan(np.radians(side)), 0, 0])); d0 = self.turn @ whole; ax = np.cross(d0, w); R = self.turn.T @ turn(ax, np.degrees(np.arctan2(np.linalg.norm(ax), d0 @ w))) @ self.turn
            t = np.array([turn(R @ self.axis[f], b) @ R for b in bends]); q = (self.places(f, t) - self.origin) @ self.turn + g.palm_at
            if max(self.deep(f * 3 + k, q[k], t[k:k + 1])[0] for k in range(3)) > GIVE * .5: break
            best = t
        return best

    def pull(self, trigger):
        """The forefinger with its pad on the trigger."""
        g = self.g; best = (9e9, None); own = g.tip[1] - g.joint[5]
        for a in range(-30, 61, 5):
            for s in range(-25, 31, 5):
                R = turn(self.out, s) @ turn(self.axis[1], a)
                if self.deep(3, g.joint[3], R[None])[0] > GIVE: continue
                p1 = g.joint[3] + R @ (g.joint[4] - g.joint[3]); flex = R @ self.axis[1]; cs = np.arange(0, 96, 6.); C = np.array([turn(flex, c) @ R for c in cs]); d1 = self.deep(4, p1, C)
                for c, R1, d in zip(cs, C, d1):
                    if d > GIVE: continue
                    p2 = p1 + R1 @ (g.joint[5] - g.joint[4]); es = np.arange(4, 61, 8.); E = np.array([turn(flex, c + e) @ R for e in es]); d2 = self.deep(5, p2, E)
                    for e, R2, dd in zip(es, E, d2):
                        pad = p2 + R2 @ (own * .62 + self.out * .0075); q = (pad - g.palm_at) @ self.turn.T + self.origin; cost = np.linalg.norm(q - trigger) * 100 + max(0, dd - GIVE) * 300 + (abs(a) + abs(s)) * .002 + abs(e - 25) * .002
                        if cost < best[0]: best = (cost, np.array([R, R1, R2]))
        return best


def trigger_of(r):
    """The blade before the grip: the middle of its front."""
    for y in (.010, .006, .014, .002):
        z = np.arange(-.022, -.085, -.0005); s = np.array([r.deep(np.array([[x, y, k] for x in (-.002, 0, .002)])).max() for k in z]) > 0; free = np.argmax(~s)
        run = np.argmax(s[free:]) + free
        if s[run]:
            end = run + (np.argmax(~s[run:]) if (~s[run:]).any() else 0)
            if z[run] - z[end] < .014 and z[run] > -.078: return np.array([0, y, z[end]])
    return np.array([.001, .012, -.060])


def left(glove, r, z):
    """Cupped under the fore-end: his fingers go across under it and up its far side, the thumb up the near one."""
    h = Hand(glove, r); best = (9e9,); x = np.array([0, 0, z]); under = next(y for y in np.arange(-.06, .12, .001) if r.deep(np.array([[0, y, z]]))[0] > 0)
    for tilt in (10, 18, 26):
        for yaw in (24, 34, 44):
            for lean in (6, 18):
                for off in (-.030, -.024, -.018, -.010):
                    a, t, l = np.radians([yaw, tilt, lean]); n = np.array([np.sin(t), np.cos(t), 0]); across = np.array([np.cos(t), -np.sin(t), 0]); way = np.cos(a) * across - np.sin(a) * np.array([0, 0, 1.]); way = way + np.sin(l) * n
                    h.lay(way, n, np.array([off, under, z]))
                    h.root = 71.; fingers = [h.close(f, s, (-25, h.root + 14)) for f, s in ((1, -5), (2, -1), (3, 2), (4, 5))]; gaps = np.array([g for _, g in fingers]); tips = np.array([h.places(f, t)[3] for f, (t, _) in zip((1, 2, 3, 4), fingers)])
                    face = h.lies[h.face]; touch = (face > -.004).mean()
                    cost = np.clip(gaps, 0, .03)[:, 1:].mean() * 260 + np.clip(gaps, 0, .03)[:, 0].mean() * 60 - touch * 2.2 + np.maximum(0, -gaps - .002).sum() * 450 + np.maximum(0, gaps[:, 2] - .003).sum() * 300 + np.maximum(0, .004 - tips[:, 0]).sum() * 60 + np.maximum(0, under + .012 - tips[:, 1]).sum() * 40 + abs(yaw - 36) * .012 + abs(tilt - 18) * .035 + abs(lean) * .01
                    if cost < best[0]: best = (cost, (h.basis.copy(), h.turn.copy(), h.origin.copy()), [t for t, _ in fingers], gaps, touch, (tilt, yaw, lean, off))
    h.basis, h.turn, h.origin = best[1]
    c, thumb = h.thumb((.02, .18, -1), lambda q: 60 * max(0, q[3, 0] + .010) + 30 * max(0, under + .010 - q[3, 1]), 12)
    print("  left ", "%.2f" % best[0], "tilt yaw lean off", best[5], "palm touching %.2f" % best[4], "gaps mm", (best[3] * 1000).round(1).tolist(), "thumb %.2f" % c, flush=True)
    return h, [thumb] + best[2]


def right(glove, r):
    """High on the grip, the web of the hand behind it under the receiver."""
    h = Hand(glove, r); best = (9e9,)
    back = lambda y: next((z for z in np.arange(0, .06, .001) if r.deep(np.array([[0, y, z]]))[0] < 0), .045)
    for yaw in (-6, 6, 18, 30):
        for rake in (-14, -4, 6):
            for roll in (-12, 0, 12):
                for y in (-.036, -.028, -.020, -.012):
                    for z in (.022, .032, .042):
                        a, b, c = np.radians([yaw, rake, roll]); way = np.array([np.sin(a), np.sin(b), -np.cos(a)]); n = np.array([-np.cos(a), np.sin(c), -np.sin(a)])
                        h.lay(way, n, np.array([.0, y, 0]) + np.array([np.sin(a), 0, -np.cos(a)]) * -(z - .010)); face = h.lies[h.face]
                        if h.lies.max() > .003: continue
                        root = (h.g.joint[3] - h.g.palm_at) @ h.turn.T + h.origin; fingers = [h.close(f, s) for f, s in ((2, 0), (3, 0), (4, -4))]; gaps = np.array([g for _, g in fingers]); tips = np.array([h.places(f, t)[3] for f, (t, _) in zip((2, 3, 4), fingers)])
                        cost = np.clip(gaps, 0, .03)[:, 1:].mean() * 260 + np.clip(gaps, 0, .03)[:, 0].mean() * 80 - (face > -.004).mean() * 2.2 + np.maximum(0, -gaps - .002).sum() * 300 + max(0, .034 - root[1]) * 30 + np.maximum(0, tips[:, 0] + .006).sum() * 40 + np.maximum(0, -.030 - tips[:, 2]).sum() * 60 + np.linalg.norm((web := ((h.g.joint[3] + h.g.joint[1]) / 2 - h.g.palm_at) @ h.turn.T + h.origin)[[0, 2]] - [.006, back(min(web[1], .034)) + .014]) * 30 + (abs(yaw - 10) + abs(rake) + abs(roll)) * .005
                        if cost < best[0]: best = (cost, (h.basis.copy(), h.turn.copy(), h.origin.copy()), [t for t, _ in fingers], gaps, (face > -.004).mean(), (yaw, rake, roll, y, z), root)
    h.basis, h.turn, h.origin = best[1]
    c, thumb = h.thumb((-.05, -.25, -1), lambda q: 200 * max(0, q[3, 0] + .018) + 200 * max(0, q[2, 0] + .010) + 40 * max(0, q[3, 1] - .040), 12); guard = .040
    lie = next((t for up in (.0, .06, .12, .18, .24) if (t := h.along(1, (-.02, up, -1))) is not None and h.places(1, t)[3, 1] > guard), None); lie = lie if lie is not None else h.along(1, (-.02, .24, -1)); at = trigger_of(r); pulled = h.pull(at)
    print("  right", "%.2f" % best[0], "yaw rake roll y z", best[5], "knuckle", best[6].round(3).tolist(), "palm touching %.2f" % best[4], "gaps mm", (best[3] * 1000).round(1).tolist(), "thumb %.2f" % c, "trigger", at.round(3).tolist(), "pad off %.2f" % pulled[0], flush=True)
    return h, [thumb, lie] + best[2], [thumb, pulled[1]] + best[2]


def one(job):
    folder, name, lefts = job; table = json.load(open(HAND)); r = Rifle(folder, name); hl, l = left(fine(GLOVES, "L", table), r.filled(), RIFLES[name])
    if lefts: listed = lambda t: np.round([quaternion(m) for finger in t for m in finger], 4).tolist(); return name, {"L": listed(l)}, [None, (hl.basis.T.round(4).tolist(), hl.origin.round(4).tolist())]
    hr, rr, press = right(fine(GLOVES, "R", table), r)
    listed = lambda t: np.round([quaternion(m) for finger in t for m in finger], 4).tolist()
    return name, {"L": listed(l), "R": listed(rr), "press": listed(press)}, [(h.basis.T.round(4).tolist(), h.origin.round(4).tolist()) for h in (hr, hl)]


if __name__ == "__main__":
    folder, names = sys.argv[1], [a for a in sys.argv[2:] if a in RIFLES] or [*RIFLES]; where = sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv else HAND
    table = json.load(open(where if os.path.exists(where) else HAND)); v = lambda p: "new Vector3(" + ", ".join(f"{x:.4f}f" for x in p) + ")"
    from concurrent.futures import as_completed
    pool = ProcessPoolExecutor(3)
    for job in as_completed([pool.submit(one, (folder, n, "--left" in sys.argv)) for n in names]):
        name, fingers, palms = job.result(); table[name] = table.get(name, {}) | fingers; palms = [p or table["palms"][name][i] for i, p in enumerate(palms)]; table.setdefault("palms", {})[name] = palms; print(name); json.dump(table, open(where, "w"), separators=(",", ":"))
        for side, (b, o) in zip(("Right", "Left"), palms): print(f"            {side} = new Transform3D(new Basis({v(b[0])}, {v(b[1])}, {v(b[2])}).Orthonormalized(), {v(o)}),")
    json.dump(table, open(where, "w"), separators=(",", ":"))
