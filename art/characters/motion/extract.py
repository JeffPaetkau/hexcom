"""Recorded human movement -> game/assets/soldiers/motion/motion.json, which the game's Recordings.cs plays.

    python -I extract.py        (which recordings, where from and on what terms: SOURCES.md)

What is kept of a walk is what a figure needs that is driven by the ground it covers: when each boot is down (in steps, not seconds), how it
travels between two places, how it tilts, and what hips, chest and head do meanwhile. All of it against distance, so no speed makes a boot slide.
Turns are (forward, left, right) in degrees and places metres, as everywhere in the soldiers' code. Every man is brought to the size of our rig.
Body channels carry only what moves: how a soldier holds himself on the whole is said in Postures.cs, and this is laid on top.
"""
import glob
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from bvh import Take  # noqa: E402

ROOTS = [r"E:/hexcom-wt/material/mocap", r"E:/hexcom/art/characters/sgt_morgan/assets/mocap"]
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "..", "game", "assets", "soldiers", "motion", "motion.json"))
HIP = 1.0269                              # our rig's hip joints above the sole
BALL, HEEL, ANKLE = 0.150, 0.070, 0.1117  # Rig.cs: the ball ahead of the ankle, the heel behind it, the ankle above the sole
BODY, SWING, STANCE = 32, 16, 12          # samples
SIDES = ("Left", "Right")


def angles(r):
    """Turn matrices as (forward, left, right), what Rig.Turn takes."""
    y = np.arctan2(r[:, 0, 2], r[:, 2, 2])
    x = np.arcsin(np.clip(-r[:, 1, 2], -1, 1))
    z = np.arctan2(r[:, 1, 0], r[:, 1, 1])
    return np.degrees(np.stack([-x, np.unwrap(y), -np.unwrap(z)], 1))


def smooth(v, n):
    """A running mean with soft ends."""
    n = max(1, int(n) | 1)
    k = np.hanning(n + 2)[1:-1]; k /= k.sum()
    pad = np.pad(v, [(n // 2, n // 2)] + [(0, 0)] * (v.ndim - 1), mode="edge")
    return np.apply_along_axis(lambda a: np.convolve(a, k, "valid"), 0, pad)


def sample(v, at):
    """Rows of v at fractional indices."""
    i = np.clip(np.floor(at).astype(int), 0, len(v) - 2); f = np.asarray(at - i)
    return v[i] * (1 - f)[(...,) + (None,) * (v.ndim - 1)] + v[i + 1] * f[(...,) + (None,) * (v.ndim - 1)]


class Man:
    """A take with everything on it that is asked for later, at 60 frames a second."""

    def __init__(self, path):
        self.name = os.path.splitext(os.path.basename(path))[0]
        t = Take(path, 0.0564 if "cmu" in path.replace("\\", "/").split("/")[-2] else 0.01)
        # These were filmed at 60 a second and the files say 120: he would walk at three and a half steps a second, and duck faster than he can fall.
        if self.name.startswith("143_") or self.name in ("77_09", "77_10", "77_14"): t.dt *= 2
        hips = t.joint("Hips").copy()
        toes = [t.joint(s + "ToeBase", s + "Toe") for s in SIDES]
        ankles = [t.joint(s + "Foot", s + "Ankle") for s in SIDES]
        leg = (np.linalg.norm(t.joint("LeftUpLeg", "LeftHip") - t.joint("LeftLeg", "LeftKnee"), axis=1) + np.linalg.norm(t.joint("LeftLeg", "LeftKnee") - ankles[0], axis=1)).mean()
        floor = np.percentile(np.minimum(toes[0][:, 1], toes[1][:, 1]), 10)
        self.size = 0.9194 / leg
        self.dt = 1 / 60
        at = np.arange(0, (len(t) - 1) * t.dt, self.dt) / t.dt
        n = 5
        self.hips = smooth(sample(hips, at), n) * self.size
        self.toes = [smooth(sample(a, at), 3) * self.size for a in toes]
        self.ankles = [smooth(sample(a, at), 3) * self.size for a in ankles]
        for a in [self.hips, *self.toes, *self.ankles]: a[:, 1] -= floor * self.size
        self.turns = [smooth(sample(angles(f), at), n) for f in (t.frame("Hips"), t.frame("Spine1", "Chest4"), t.frame("Head"))]
        self.v = np.gradient(self.hips, self.dt, axis=0); self.v[:, 1] = 0
        self.speed = smooth(np.linalg.norm(self.v, axis=1), 21)
        going = np.percentile(self.speed, 75)
        # A foot is down while its toe neither travels nor rises.
        self.down, self.pitch = [], []
        for a, b in zip(self.toes, self.ankles):
            along = a - b
            tilt = np.degrees(np.arctan2(-along[:, 1], np.linalg.norm(along[:, [0, 2]], axis=1)))
            still = smooth(np.linalg.norm(np.gradient(a, self.dt, axis=0)[:, [0, 2]], axis=1), 5) < max(0.42, 0.36 * going)
            low = a[:, 1] < np.percentile(a[:, 1], 5) + 0.045
            d = self.tidy(still & low)
            flat = np.median(tilt[d]) if d.any() else np.median(tilt)
            self.down.append(d); self.pitch.append(tilt - flat)

    @staticmethod
    def tidy(d):
        d = d.copy()
        for want in (True, False):
            i = 0
            while i < len(d):
                j = i
                while j < len(d) and d[j] == d[i]: j += 1
                if d[i] != want and j - i < 6 and i > 0 and j < len(d): d[i:j] = want
                i = j
        return d

    def body(self, at, heading, centre):
        """Hips (right, up, behind) about a moving centre, then hips', chest's and head's turns about the way he goes."""
        c, s = np.cos(heading), np.sin(heading)
        off = sample(self.hips, at) - centre
        place = np.stack([off[:, 0] * c - off[:, 2] * s, sample(self.hips, at)[:, 1], off[:, 0] * s + off[:, 2] * c], 1)
        turns = [sample(t, at).copy() for t in self.turns]
        for t in turns: t[:, 1] = (t[:, 1] - np.degrees(heading) + 180) % 360 - 180
        return np.concatenate([place, *turns], 1)

    def contacts(self, side):
        """(put down, lifted) frames."""
        d = np.concatenate([[False], self.down[side], [False]]).astype(int)
        e = np.diff(d); return list(zip(np.where(e == 1)[0], np.where(e == -1)[0] - 1))


def boot(m, side, at, heading):
    """The place under the ball if the boot stands on it or is lifted by the heel, else as if it lay flat round its heel; and its tilt."""
    tilt = sample(m.pitch[side], at); r = np.radians(tilt)
    ahead = np.stack([-np.sin(heading), np.zeros_like(r), -np.cos(heading)], 1)
    ankle = sample(m.ankles[side], at)
    flat = np.median(m.ankles[side][m.down[side], 1]); ankle[:, 1] += ANKLE - flat
    up = np.array([0, 1.0, 0])
    fore = lambda f, h: ahead * (f * np.cos(r) + h * np.sin(r))[:, None] + up * (h * np.cos(r) - f * np.sin(r))[:, None]
    ball = ankle + fore(BALL, -ANKLE)
    heel = ankle + fore(-HEEL, -ANKLE) + ahead * (BALL + HEEL)
    return np.where((tilt >= 0)[:, None], ball, heel), tilt


def flipped(m):
    """The same man in a looking glass."""
    f = Man.__new__(Man); f.__dict__.update(m.__dict__)
    x = np.array([-1.0, 1, 1])
    f.hips = m.hips * x; f.toes = [m.toes[1] * x, m.toes[0] * x]; f.ankles = [m.ankles[1] * x, m.ankles[0] * x]
    f.turns = [t * [1, -1, -1] for t in m.turns]; f.v = m.v * x
    f.down, f.pitch = m.down[::-1], m.pitch[::-1]
    return f


def cycles(m, slowest=0.85, bend=14, wide=0.42):
    """Whole strides of a straight, steady walk or run, from standing over the left boot to standing over it again."""
    found = []
    over = [[], []]
    for side in (0, 1):
        for a, b in m.contacts(side):
            whole = a >= 2 and b <= len(m.hips) - 3
            way = m.v[a:b + 1].mean(0); way /= np.linalg.norm(way) + 1e-9
            ball = m.toes[side][(a + b) // 2]
            past = (m.hips[a:b + 1] - ball) @ way
            k = np.where((past[:-1] < 0) & (past[1:] >= 0))[0]
            if len(k): over[side].append((a, a + k[0] + past[k[0]] / (past[k[0]] - past[k[0] + 1]), b, whole))
    for i in range(len(over[0]) - 1):
        t0, t2 = over[0][i][1], over[0][i + 1][1]
        mid = [r for r in over[1] if t0 < r[1] < t2]
        if len(mid) != 1 or not mid[0][3] or not (over[0][i][3] or over[0][i + 1][3]) or not 33 < t2 - t0 < 120: continue
        at = np.linspace(t0, t2, BODY + 1)
        way = sample(m.hips, np.array([t0, t2])); go = way[1] - way[0]; go[1] = 0
        far = np.linalg.norm(go); heading = np.arctan2(-go[0], -go[2]); speed = far / ((t2 - t0) * m.dt)
        yaw = sample(m.turns[0][:, 1:2], np.array([t0, t2]))[:, 0]
        if speed < slowest or abs(yaw[1] - yaw[0]) > bend: continue
        head = np.full(BODY + 1, heading)
        centre = way[0] + np.linspace(0, 1, BODY + 1)[:, None] * go
        b = m.body(at, head, centre)
        # What is left over at the ends is shared out, so that a stride joins on to itself.
        b -= (b[-1] - b[0]) * (np.linspace(0, 1, BODY + 1)[:, None] - 0.5)
        # Sideways: both boots and the hips about the middle line of the feet.
        right = np.array([np.cos(heading), 0, -np.sin(heading)]); ahead = go / far
        c = {"from": m.name, "speed": round(speed, 3), "step": round(far / 2, 3), "hip": round(float(sample(m.hips, at)[:, 1].mean() - HIP), 3)}
        unit = (t2 - t0) / 2
        feet, ok = [], True
        # Where the recording begins or ends in the middle of a step, the same foot's other step says how long it stands.
        for side, (land, mid_t, lift, _) in ((0, over[0][i] if over[0][i][3] else over[0][i + 1]), (1, mid[0])):
            # Its way through the air after this step, or before it where the recording ends too soon.
            then = [a for a, _ in m.contacts(side) if lift < a < lift + 2 * unit]; before = [b2 for _, b2 in m.contacts(side) if land - 2 * unit < b2 < land]
            if then: swing_at = np.linspace(lift, then[0], SWING + 1)
            elif before: swing_at = np.linspace(before[-1], land, SWING + 1)
            else: ok = False; break
            p, tilt = boot(m, side, swing_at, np.full(SWING + 1, heading))
            a, z = p[0], p[-1]; span = (z - a) @ ahead
            if span < 0.55 * far: ok = False; break
            e = ((p - a) @ ahead) / span
            line = a + (z - a) * e[:, None]
            stance_at = np.linspace(land, lift, STANCE + 1)
            tilt2 = sample(m.pitch[side], stance_at)
            feet.append({"land": round((mid_t - land) / unit, 3), "lift": round((lift - mid_t) / unit, 3),
                         "go": e, "side": (p - line) @ right, "rise": np.maximum(p[:, 1] - line[:, 1], 0), "tilt": tilt, "roll": tilt2,
                         "out": float(((m.toes[side][int(mid_t)] - way[0]) @ right))})
        if not ok: continue
        line = (feet[0]["out"] + feet[1]["out"]) / 2
        b[:, 0] -= line
        if abs(feet[1]["out"] - feet[0]["out"]) > wide or feet[1]["out"] - feet[0]["out"] < -0.07: continue
        for s, f in zip((-1, 1), feet): f["out"] = round(s * (f["out"] - line), 3)
        c["lean"] = [round(float(v), 1) for v in (b[:-1, 3].mean(), b[:-1, 6].mean(), b[:-1, 9].mean())]
        b[:-1, 1] -= b[:-1, 1].mean(); b[:, 2] -= b[:-1, 2].mean(); b[:, 3:] -= b[:-1, 3:].mean(0)
        # Heads bowed to the ground cannot be read off as turns; a man's eyes stay level anyway.
        if np.ptp(b[:, 9]) > 14 or np.ptp(b[:, 10]) > 24: b[:, 9:] = -0.25 * b[:, 6:9]
        c["body"], c["feet"] = b[:-1], feet
        found.append(c)
    return found


def standing(m, least=3.6, most=14.0):
    """Stretches in which neither foot moves: what a man does who is only waiting."""
    found, both = [], m.down[0] & m.down[1]
    i = 0
    while i < len(both):
        j = i
        while j < len(both) and both[j]: j += 1
        if (j - i) * m.dt >= least:
            i0, i1 = i + 12, min(j - 12, i + 12 + int(most / m.dt))
            at = np.arange(i0, i1, 4.0)
            head = np.full(len(at), np.radians(np.median(m.turns[0][i0:i1, 1])))
            b = m.body(at, head, np.median(m.hips[i0:i1], 0) * [1, 0, 1])
            b -= np.median(b, 0)
            n = 18  # joined to its own beginning over a second and a bit
            f = (0.5 - 0.5 * np.cos(np.linspace(0, np.pi, n)))[:, None]
            b[:n] = b[-n:] * (1 - f) + b[:n] * f
            b = b[:-n]
            if len(b) > 40 and np.ptp(b[:, 10]) < 100 and np.abs(b[:, :3]).max() < 0.09 and np.abs(b[:, 3:6]).max() < 25: found.append({"from": m.name, "every": 4 * m.dt, "body": b})
        i = max(j, i + 1)
    return found


def edges(m):
    """The first two steps out of standing, and what is left to settle after the last one."""
    starts, stops = [], []
    down = [m.contacts(0), m.contacts(1)]
    lifts = sorted((b, s) for s in (0, 1) for _, b in down[s] if b < len(m.hips) - 3)
    lands = sorted((a, s) for s in (0, 1) for a, _ in down[s] if a > 2)
    quiet = (m.speed < 0.12) & m.down[0] & m.down[1]
    for lift, side in lifts:
        if lift < 40 or not quiet[lift - 40:lift - 25].all() or lift + 95 > len(m.hips) or m.speed[lift + 45:lift + 80].min() < 0.6: continue
        moved = np.where(m.speed[lift - 40:lift + 30] > 0.16)[0]
        if not len(moved): continue
        t0 = lift - 40 + moved[0]
        go = m.hips[lift + 70] - m.hips[t0]; heading = np.arctan2(-go[0], -go[2]); go[1] = 0; way = go / np.linalg.norm(go)
        yaw = np.degrees(heading); base = m.turns[0][max(t0 - 10, 0), 1]
        if abs((base - yaw + 180) % 360 - 180) > 25: continue
        first = [a for a, s in lands if s == side and a > lift]; second = [a for a, s in lands if s != side and a > lift]
        if not first or not second or second[0] < first[0]: continue
        marks = [float(t0)]
        for a, s in ((first[0], side), (second[0], 1 - side)):
            past = (m.hips[a:a + 40] - m.toes[s][a + 3]) @ way; k = np.where(past >= 0)[0]
            if not len(k): break
            marks.append(float(a + k[0]))
        if len(marks) < 3 or not marks[0] < marks[1] < marks[2]: continue
        at = np.concatenate([np.linspace(marks[0], marks[1], 13)[:-1], np.linspace(marks[1], marks[2], 13)])
        b = m.body(at, np.full(25, heading), sample(m.hips, at) * [1, 0, 1])
        line = np.stack([np.cos(heading), 0, -np.sin(heading)]); middle = (m.toes[0][t0] + m.toes[1][t0]) / 2
        b[:, 0] = (sample(m.hips, at) - middle) @ line; b[:, 2] = 0
        b -= b[0]
        starts.append({"from": m.name, "first": side, "lift": round((lift - marks[0]) / (marks[1] - marks[0]), 3), "body": b, "seconds": round((marks[2] - marks[0]) * m.dt, 3)})
    for land, side in lands:
        if land < 60 or land + 75 > len(m.hips) or m.speed[land - 45:land - 25].min() < 0.55 or not quiet[land + 40:land + 70].all(): continue
        if any(a > land and a < land + 60 for a, _ in lands): continue
        at = np.linspace(land, land + 66, 23)
        heading = np.radians(np.median(m.turns[0][land + 50:land + 66, 1]))
        b = m.body(at, np.full(23, heading), sample(m.hips, at) * [1, 0, 1])
        ahead = np.array([-np.sin(heading), 0, -np.cos(heading)]); right = np.array([np.cos(heading), 0, -np.sin(heading)])
        off = sample(m.hips, at) - m.hips[land + 66]
        b[:, 0] = off @ right; b[:, 2] = -(off @ ahead)
        b -= b[-1]
        b *= np.minimum(1, (22 - np.arange(23)) / 5)[:, None]
        if np.abs(b[:, 4]).max() > 30: continue
        stops.append({"from": m.name, "last": side, "body": b, "seconds": round(66 * m.dt, 3)})
    return starts, stops


def stretch(m, a, b, every=1 / 30):
    """A piece of a take as it is: hips, chest and head against how he stood when it began."""
    at = np.arange(a, b, every) / m.dt; n = len(at); i = int(a / m.dt)
    head = np.full(n, np.radians(m.turns[0][i, 1]))
    out = m.body(at, head, np.tile(m.hips[i] * [1, 0, 1], (n, 1)))
    return {"from": m.name, "every": every, "body": out - out[0]}


def crossing(m, a, b, every=1 / 30):
    """Up on to something, over it and down in one go: what the body does, about the way he goes. Afterwards he turns round, which is left out."""
    at = np.arange(a, b, every) / m.dt; n = len(at)
    go = m.hips[int((b - 0.1) / m.dt)] - m.hips[int((a + 0.3) / m.dt)]; heading = np.arctan2(-go[0], -go[2])
    line = m.hips[int(a / m.dt)] * [1, 0, 1] + np.linspace(0, 1, n)[:, None] * go * [1, 0, 1]
    out = m.body(at, np.full(n, heading), line)
    turned = np.clip((np.arange(n) * every + a - 50.6) / 0.6, 0, 1)
    for k in (4, 7, 10): out[:, k] *= 1 - turned ** 2 * (3 - 2 * turned)
    out[:, :3] -= np.median(out[:, :3], 0); out[:, 9] -= np.median(out[:, 9])
    out[:, 3] -= out[0, 3]; out[:, 6] -= out[0, 6]
    return {"from": m.name, "every": every, "body": smooth(out, 5)}


def fall(path, a, b, every=1 / 30, low_legs={}, ahead=0):
    """All of him, for a man who has no say in it any more. Turns as quaternions (x, y, z, w), places from the ground under where he stood."""
    m, t = Man(path), Take(path, 0.0564)
    at = np.arange(a, b, every) / t.dt; i0 = int(at[0])
    hips = t.joint("Hips") * m.size; stood = np.concatenate([t.joint("LeftToeBase")[:int(0.4 / t.dt), 1], t.joint("RightToeBase")[:int(0.4 / t.dt), 1]])
    floor = np.median(stood) * m.size - 0.03
    f = t.frame("Hips"); yaw = np.arctan2(f[i0, 0, 2], f[i0, 2, 2])
    if ahead:
        # Already level when it begins, his hips say nothing about where he was facing: he fell the way his head lies.
        lies = (t.joint("Head") - t.joint("Hips"))[int(at[-1])]; yaw = np.arctan2(-lies[0], -lies[2])
    c, s = np.cos(-yaw), np.sin(-yaw)
    back = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
    zero = hips[i0] * [1, 0, 1] + [0, floor, 0] + back.T @ [0, 0, ahead]
    place = lambda *n: (sample(t.joint(*n), at) * m.size - zero) @ back.T
    def turns(*n):
        r = back @ t.frame(*n)[np.round(at).astype(int)]
        q = np.array([quaternion(x) for x in r])
        for k in range(1, len(q)):
            if q[k] @ q[k - 1] < 0: q[k] *= -1
        return q
    out = {"from": m.name, "every": every, "pelvis": place("Hips"), "hip": turns("Hips"), "chest": turns("Spine1"), "head": turns("Head"),
           "ankles": [place("LeftFoot"), place("RightFoot")], "toes": [place("LeftToeBase"), place("RightToeBase")], "knees": [place("LeftLeg"), place("RightLeg")],
           "hands": [place("LeftHand"), place("RightHand")], "elbows": [place("LeftForeArm"), place("RightForeArm")]}
    # One was pulled off his feet and the other threw himself through the air for it: a man who is shot keeps his by the ground, and is no higher
    # above them than his legs are long.
    for k, low in low_legs.items():
        for v in out[k]: v[:, 1] = low + np.maximum(0, v[:, 1] - low) * 0.3
    if low_legs:
        far = [np.linalg.norm((out["pelvis"] - a)[:, [0, 2]], axis=1) for a in out["ankles"]]
        most = np.max([a[:, 1] + np.sqrt(np.maximum(0, 0.90 ** 2 - f ** 2)) for a, f in zip(out["ankles"], far)], 0)
        sink = np.minimum(0, smooth(most - out["pelvis"][:, 1], 3))
        for v in (out["pelvis"], *out["hands"], *out["elbows"], *out["knees"]): v[:, 1] += sink
    # Joints lie in the middle of a body with kit on it: what comes too near the ground lifts all of him, and hands and feet by themselves.
    need = np.max([0.135 - out["pelvis"][:, 1], 0.05 - np.min([k[:, 1] for k in out["knees"]], 0)], 0)
    out["pelvis"][:, 1] += np.maximum(0, smooth(need, 5))
    for k, low in (("ankles", 0.075), ("toes", 0.03), ("hands", 0.045), ("elbows", 0.055), ("knees", 0.065)):
        for v in out[k]: v[:, 1] = np.maximum(v[:, 1], low)
    return out


def sideways(f, roll=62):
    """The same fall on to a shoulder: he is rolled about the line he comes to lie along while he drops, and what is then uppermost sinks on to the rest.
    Nobody on these takes ended on his side, so this last quarter of it is ours."""
    both = ("ankles", "toes", "knees", "hands", "elbows")
    f["from"] += ", rolled"
    for v in [f["pelvis"]] + [v for k in both for v in f[k]]: v[:, 0] *= -1
    for k in ("hip", "chest", "head"): f[k] = f[k] * [1, -1, -1, 1]
    for k in both: f[k] = f[k][::-1]
    high = f["pelvis"][:, 1]; n = len(high); top, bottom = high[0], high.min()
    # He begins to roll as his knees go and is over by the time he is down.
    done = np.maximum.accumulate(np.clip((top - high) / (top - bottom), 0, 1)); done = done ** 2 * (3 - 2 * done)
    middle = f["pelvis"].copy()
    for i in range(n):
        a = -np.radians(roll) * done[i]; c, s = np.cos(a), np.sin(a)
        r = np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])
        for k in both:
            for v in f[k]: v[i] = r @ (v[i] - middle[i]) + middle[i]
        q = np.array([0, 0, np.sin(a / 2), np.cos(a / 2)])
        for k in ("hip", "chest", "head"):
            x, y, z, w = f[k][i]
            f[k][i] = [q[3] * x + q[2] * -y, q[3] * y + q[2] * x, q[3] * z + q[2] * w, q[3] * w - q[2] * z]
    f["pelvis"][:, 1] = np.maximum(f["pelvis"][:, 1], 0.135 + 0.045 * done)
    for k, low in (("ankles", 0.075), ("toes", 0.045), ("hands", 0.045), ("elbows", 0.055), ("knees", 0.065)):
        for v in f[k]: v[:, 1] = low + np.maximum(0, v[:, 1] - low) * (1 - 0.72 * done)
    # On his side nobody lies stretched out: his knees come forward, the upper one further.
    for v, out, up in zip(f["knees"], (0.14, 0.27), (0.03, 0.08)): v[:, 0] += out * done; v[:, 1] += up * done
    for v, out, up in zip(f["ankles"], (0.02, 0.10), (0.03, 0.12)): v[:, 0] += out * done; v[:, 2] += up * done
    for v, out, up in zip(f["toes"], (0.02, 0.10), (0.03, 0.12)): v[:, 0] += out * done; v[:, 2] += up * done
    return f


ARMS = 0.632                              # our rig's upper arm and forearm


def idling(name, a, b, arms, every=1 / 12, most=0.40, turn=40):
    """A stretch of somebody waiting: his body outright and not as a change, where his feet are planted one after the other, and what his hands do.

    A guard's facing says where he looks, so whoever turned right round here turns only so far, and stays near his place. arms: "both" hands stay on
    the weapon, "one" (the right) does, or "none" and it hangs on its sling.
    """
    m, t = Man(path(name)), Take(path(name), 0.0564 if "_ID" not in name else 0.01)
    at = np.arange(a, b, every) / m.dt
    heading = np.radians(np.median(sample(m.turns[0], at)[:, 1])); centre = np.median(sample(m.hips, at), 0) * [1, 0, 1]
    every_frame = np.arange(int(at[0]), int(at[-1]) + 1).astype(float)
    whole = m.body(every_frame, np.full(len(every_frame), heading), centre)
    own = whole[:, 4].copy(); less = turn * np.tanh(own / turn) - own
    near = min(1, most / max(1e-6, np.abs(whole[:, [0, 2]]).max()))
    walks = whole[:, [0, 2]].copy()
    for k in (4, 7, 10): whole[:, k] += less
    whole[:, [0, 2]] *= near
    # As tall as our own man when he stands up straight.
    whole[:, 1] += 1.014 - np.percentile(whole[:, 1], 90)
    whole[:, 1] = np.maximum(whole[:, 1], 0.93)
    c, s = np.cos(heading), np.sin(heading); f0 = int(every_frame[0])
    plants = [[], []]
    for side in (0, 1):
        ball, _ = boot(m, side, every_frame, np.full(len(every_frame), heading))
        off = ball - centre; ball = np.stack([off[:, 0] * c - off[:, 2] * s, off[:, 0] * s + off[:, 2] * c], 1)
        toe = m.toes[side] - m.ankles[side]; foot = np.degrees(np.arctan2(-toe[:, 0], -toe[:, 2]))[f0:f0 + len(every_frame)] - np.degrees(heading)
        foot = (foot + 180) % 360 - 180
        for i0, i1 in m.contacts(side):
            i0, i1 = max(i0 - f0, 0), min(i1 - f0, len(every_frame) - 1)
            if i1 - i0 < 12: continue
            k = (i0 + i1) // 2; d = np.radians(np.median(less[i0:i1]))
            r = np.median(ball[i0:i1], 0) - np.median(walks[i0:i1], 0)
            r = np.array([r[0] * np.cos(d) + r[1] * np.sin(d), -r[0] * np.sin(d) + r[1] * np.cos(d)])
            place = np.median(whole[i0:i1][:, [0, 2]], 0) + r
            yaw = np.median(foot[i0:i1]) + np.degrees(d)
            hip = np.median(whole[i0:i1, 4]); yaw = hip + np.clip(yaw - hip, -32 if side == 0 else -30, 30 if side == 0 else 32)
            # No boot stands on the other or crosses it, and none further out than a man stands.
            h = np.radians(hip); right = np.array([np.cos(h), -np.sin(h)]); behind = np.array([np.sin(h), np.cos(h)])
            q = place - np.median(whole[i0:i1][:, [0, 2]], 0); out = np.clip((q @ right) * (1 if side else -1), 0.105, 0.24); back = np.clip(q @ behind, -0.34, 0.12)
            place = np.median(whole[i0:i1][:, [0, 2]], 0) + right * out * (1 if side else -1) + behind * back
            last = plants[side][-1] if plants[side] else None
            if last and np.hypot(*(last[1] - place)) < 0.05 and abs(last[2] - yaw) < 12: last[3] = i1; continue
            plants[side].append([i0, place, yaw, i1])
    # He is off to the next place from the moment he leaves this one.
    feet = []
    for side in (0, 1):
        rows = np.zeros((len(at), 4)); p = plants[side]; tilt = smooth(m.pitch[side], 9)
        for n, x in enumerate(at):
            i = x - f0; k = 0
            while k < len(p) - 1 and i > p[k][3]: k += 1
            stands = p[k][0] <= i <= p[k][3]
            rows[n] = (p[k][1][0], p[k][2], p[k][1][1], np.clip(tilt[int(x)] - 4, 0, 30) if stands else 0)
        rows[:, 3] = smooth(rows[:, 3], 3); feet.append(rows)
    real = at * m.dt / t.dt
    chest = t.frame("Spine1", "Chest4"); hands = []
    sh = [t.joint("LeftArm", "LeftShoulder"), t.joint("RightArm", "RightShoulder")]; el = [t.joint("LeftForeArm", "LeftElbow"), t.joint("RightForeArm", "RightElbow")]; ha = [t.joint("LeftHand", "LeftWrist"), t.joint("RightHand", "RightWrist")]
    span = np.mean([np.linalg.norm(sh[k] - el[k], axis=1) + np.linalg.norm(el[k] - ha[k], axis=1) for k in (0, 1)])
    size = ARMS / span; i = np.clip(np.round(real).astype(int), 0, len(t) - 1)
    for k in (0, 1):
        into = chest[i].transpose(0, 2, 1); side = 1 if k else -1
        wrist = np.einsum("fij,fj->fi", into, ha[k][i] - sh[k][i]) * size + [side * 0.2114, 0, 0]
        elbow = np.einsum("fij,fj->fi", into, el[k][i] - sh[k][i]) * size
        fore = wrist - elbow - [side * 0.2114, 0, 0]; fore /= np.linalg.norm(fore, axis=1)[:, None]
        palm = wrist + fore * 0.075
        # Not in his own kit: round him there is a hand's breadth of belt and pouches more than there was round the man recorded.
        low = np.clip((-palm[:, 1] - 0.10) / 0.12, 0, 1); near_ = np.sqrt((palm[:, 0] / 0.265) ** 2 + (palm[:, 2] / 0.215) ** 2)
        out = 1 + low * (np.maximum(1, 1 / np.maximum(near_, 0.3)) - 1)
        palm[:, 0] *= out; palm[:, 2] *= out
        hands.append(np.concatenate([smooth(palm, 3), smooth(elbow, 3), smooth(fore, 3)], 1))
    body = smooth(sample(whole, at - f0), 3)
    def short(v, metres): return [round(float(x), 3 if i % v.shape[1] in metres else 1) for i, x in enumerate(v.ravel())]
    return {"from": m.name, "every": every, "arms": arms, "body": short(body, (0, 1, 2)), "feet": [short(f, (0, 2)) for f in feet], "hands": [[round(float(x), 2) for x in h.ravel()] for h in hands],
            "says": [m.name, round(len(at) * every, 1), "steps", sum(len(p) - 1 for p in plants), "yaw", round(float(np.ptp(body[:, 4]))), "head", round(float(np.ptp(body[:, 10])))]}


def quaternion(m):
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2; return np.array([(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4])
    i = int(np.argmax(np.diag(m))); j, k = (i + 1) % 3, (i + 2) % 3
    s = np.sqrt(max(1e-12, 1 + m[i, i] - m[j, j] - m[k, k])) * 2; q = np.zeros(4)
    q[i] = s / 4; q[3] = (m[k, j] - m[j, k]) / s; q[j] = (m[j, i] + m[i, j]) / s; q[k] = (m[k, i] + m[i, k]) / s
    return q


def turning(m):
    """How head, chest and hips share a turn on the spot: seconds each is behind the head, half way round."""
    h, c, b = m.turns[2][:, 1], m.turns[1][:, 1], m.turns[0][:, 1]
    late, long = [], []
    marks = np.arange(np.ceil((h.min() + 30) / 90) * 90 - 45, h.max() - 20, 90)
    for a in marks:
        k = [np.where((v[:-1] < a) & (v[1:] >= a))[0] for v in (h, c, b)]
        if all(len(x) for x in k): late.append([(x[0] - k[0][0]) * m.dt for x in k])
    return np.array(late)


def mirrored(b):
    """Left for right."""
    b = b.copy(); b[:, 0] *= -1
    for k in (4, 5, 7, 8, 10, 11): b[:, k] *= -1
    return b


def spread(found, most):
    """The least odd ones first: near the middle of all of them, and no two alike."""
    if not found: return []
    flat = np.array([f["body"].ravel() for f in found]); weigh = 1 / (flat.std(0) + 1e-3)
    odd = np.abs((flat - np.median(flat, 0)) * weigh).mean(1)
    keep = [i for i in np.argsort(odd)[: max(most * 2, int(len(found) * 0.7))]]
    chosen = [keep[0]]
    while len(chosen) < min(most, len(keep)):
        far = [min(np.abs((flat[i] - flat[j]) * weigh).mean() for j in chosen) if i not in chosen else -1 for i in keep]
        chosen.append(keep[int(np.argmax(far))])
    return [found[i] for i in chosen]


def tidy(o):
    if isinstance(o, np.ndarray): return [round(float(x), 3 if o.ndim > 1 and o.shape[1] == 12 else 4) for x in o.ravel()]
    if isinstance(o, dict): return {k: tidy(v) for k, v in o.items()}
    if isinstance(o, list): return [tidy(v) for v in o]
    return o


def path(name):
    for r in ROOTS:
        for d in ("cmu", "cmu_stand", "100style_idle"):
            p = f"{r}/{d}/{name}.bvh"
            if os.path.exists(p): return p
    raise FileNotFoundError(name)


CROUCHED = ("136_09", "77_14", "77_01", "139_29")
RUNS = ("35_17", "16_35", "77_10", "143_03", "143_02", "127_05", "16_55", "127_33", "127_25")


# People waiting. What the arms do says how the weapon is carried meanwhile.
IDLE = [("137_28", 0.2, 15.6, "none"), ("137_28", 15.6, 30.8, "none"), ("137_41", 0.2, 17.4, "one"), ("137_41", 17.6, 43.0, "none"), ("111_28", 0.3, 15.7, "none"), ("113_21", 0.2, 11.2, "both"),
        ("18_08", 0.2, 9.8, "none"), ("139_02", 0.2, 7.6, "both"), ("40_10", 0.3, 16.0, "one"), ("40_10", 16.8, 30.0, "none"), ("40_10", 35.6, 51.4, "none"), ("40_11", 0.3, 17.0, "both"), ("40_11", 17.4, 31.4, "none"),
        ("40_11", 32.4, 49.8, "one"), ("82_08", 0.3, 9.0, "both")]


def limps():
    """Strides of a man with a bad leg, the left one."""
    all_ = cycles(Man(path("LimpLeft_ID")), 0.5, 20, 0.45) + cycles(flipped(Man(path("LimpRight_ID"))), 0.5, 20, 0.45) + cycles(Man(path("DragLeftLeg_ID")), 0.5, 20, 0.45) + cycles(flipped(Man(path("DragRightLeg_ID"))), 0.5, 20, 0.45)
    return [c for c in all_ if all(0.3 < f["land"] + f["lift"] < 1.8 for f in c["feet"])]


def main():
    found = {"walk": [], "jog": [], "run": [], "crouch": []}; stands, starts, stops = [], [], []
    names = {os.path.basename(p)[:-4] for r in ROOTS for p in glob.glob(r + "/cmu*/*.bvh")} | {os.path.basename(p)[:-4] for p in glob.glob(ROOTS[1] + "/100style_idle/*_ID.bvh")}
    names -= {"90_16", "90_17", "90_18", "69_16", "40_07", "77_09", "139_07"}
    for name in sorted(names):
        m = Man(path(name))
        how = (0.45, 30, 0.6) if name in CROUCHED else (0.85, 30, 0.42) if name in RUNS else (0.85, 14, 0.42)
        for c in cycles(m, *how) + cycles(flipped(m), *how):
            if name in CROUCHED: kind = "crouch" if c["hip"] < -0.045 else None
            else: kind = "walk" if c["speed"] < 1.9 else "jog" if c["speed"] < 3.7 else "run"
            # Creeping along bent double he drags his strides: only what flies between two steps is a run.
            most = 0.85 if kind in ("jog", "run") else 1.6
            if kind and all(0.3 < f["land"] + f["lift"] < most for f in c["feet"]): found[kind].append(c)
        a, b = edges(m); starts += a; stops += b
        if "_ID" not in name or name.startswith("Neutral"): stands += standing(m)
    print("strides:", {k: len(v) for k, v in found.items()}, "starts", len(starts), "stops", len(stops), "standing", len(stands))
    for k, v in found.items():
        for c in v:
            if k != "walk" or "_ID" not in c["from"]: print("  ", k, c["from"], "speed", c["speed"], "step", c["step"], "hip", c["hip"], "lean", c["lean"], "down", [round(f["land"] + f["lift"], 2) for f in c["feet"]], "bob", round(float(np.ptp(c["body"][:, 1])), 3))
    # The recorded first steps as if all had begun with the left boot, the last as if all had ended with it.
    for s in starts:
        if s["first"] == 1: s["body"], s["first"] = mirrored(s["body"]), 0
    for s in stops:
        if s["last"] == 1: s["body"], s["last"] = mirrored(s["body"]), 0
    own = [w for w in found["walk"] if "_ID" not in w["from"]]
    data = {"walk": spread(own, 12) + spread([w for w in found["walk"] if "_ID" in w["from"]], 8), "jog": spread(found["jog"], 8), "run": spread(found["run"], 8), "crouch": spread(found["crouch"], 14),
            "start": spread(starts, 8), "stop": spread(stops, 8), "stand": stands[:18],
            "idle": [idling(*x) for x in IDLE],
            "limp": limps(), "over": [crossing(Man(path("40_07")), 48.5, 51.3)],
            "duck": [stretch(Man(path("77_09")), 3.58, 4.24)], "down": [stretch(Man(path("139_07")), 0.80, 1.70), stretch(Man(path("77_01")), 0.90, 1.90)], "up": [stretch(Man(path("139_07")), 2.75, 3.50)],
            "fall": [fall(path("90_18"), 0.55, 1.75, low_legs={"ankles": 0.10, "toes": 0.035, "knees": 0.075}), fall(path("90_16"), 3.68, 4.6, ahead=0.45, low_legs={"ankles": 0.09, "toes": 0.04, "knees": 0.075}),
                     sideways(fall(path("90_18"), 0.55, 1.75, low_legs={"ankles": 0.10, "toes": 0.035, "knees": 0.075}))]}
    late = turning(Man(path("69_16"))); print("turning on the spot: chest and hips behind the head by", np.median(late, 0).round(2), "s, from", len(late), "quarter turns")
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", newline="\n") as f: json.dump(tidy(data), f, separators=(",", ":"))
    print("kept:", {k: len(v) for k, v in data.items()}, os.path.getsize(OUT) // 1024, "KB")
    for k in ("walk", "jog", "run", "crouch"):
        w = data[k]
        print(k, "speed", [float(c["speed"]) for c in w], "hip", round(float(np.mean([c["hip"] for c in w])), 3), "lean", np.mean([c["lean"] for c in w], 0).round(1))
        print("   body swing:", np.mean([np.ptp(c["body"], 0) / 2 for c in w], 0).round(3))
        print("   tilt lifted, highest, landing", np.mean([[f["tilt"][0], f["tilt"].max(), f["tilt"][-1]] for c in w for f in c["feet"]], 0).round(1), "rise", np.mean([f["rise"].max() for c in w for f in c["feet"]]).round(3), "out", np.mean([f["out"] for c in w for f in c["feet"]]).round(3))
    print("duck", data["duck"][0]["body"][[3, 6, 9, 11]].round(2)); print("idle:", [x["says"] for x in data["idle"]])
    print("stand from", [(s["from"], len(s["body"])) for s in data["stand"]])


if __name__ == "__main__": main()
