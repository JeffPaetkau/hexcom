"""Reads a BVH file and works out where every joint is. Plain data in, arrays out; nothing in the file is run."""
import numpy as np


def load(path):
    names, parent, offset, channels, stack = [], [], [], [], []
    lines = open(path, errors="replace").read().split("\n")
    i, current = 0, None
    while not lines[i].startswith("MOTION"):
        t = lines[i].split()
        if t and t[0] in ("ROOT", "JOINT"):
            names.append(t[1]); parent.append(stack[-1] if stack else -1); current = len(names) - 1
        elif t and t[0] == "End": current = None
        elif t and t[0] == "{": stack.append(-2 if current is None else current)
        elif t and t[0] == "}": stack.pop()
        elif t and t[0] == "OFFSET" and stack[-1] != -2: offset.append([float(x) for x in t[1:4]])
        elif t and t[0] == "CHANNELS": channels.append(t[2:])
        i += 1
    n, dt = int(lines[i + 1].split()[1]), float(lines[i + 2].split()[2])
    rows = np.array([[float(x) for x in l.split()] for l in lines[i + 3:i + 3 + n] if l.strip()])
    return names, parent, np.array(offset), channels, dt, rows


def turn(axis, a):
    c, s, o, z = np.cos(a), np.sin(a), np.ones_like(a), np.zeros_like(a)
    m = {"X": [[o, z, z], [z, c, -s], [z, s, c]], "Y": [[c, z, s], [z, o, z], [-s, z, c]], "Z": [[c, -s, z], [s, c, z], [z, z, o]]}[axis]
    return np.array(m).transpose(2, 0, 1)


class Take:
    """A recording in our axes: he looks along -z, his right is +x, metres."""

    def __init__(self, path, unit, drop=1):
        self.names, parent, offset, channels, self.dt, rows = load(path)
        frames, k, where, how = len(rows), 0, [], []
        for i in range(len(self.names)):
            r, t = np.tile(np.eye(3), (frames, 1, 1)), np.tile(offset[i], (frames, 1))
            for c in channels[i]:
                v = rows[:, k]; k += 1
                if c.endswith("position"):
                    if i == 0: t[:, "XYZ".index(c[0])] = v
                else: r = r @ turn(c[0], np.radians(v))
            if parent[i] < 0: how.append(r); where.append(t)
            else:
                how.append(how[parent[i]] @ r)
                where.append(where[parent[i]] + np.einsum("fij,fj->fi", how[parent[i]], t))
        about = np.diag([-1.0, 1.0, -1.0])
        # The first frame of the CMU files is a T-pose somebody put in front.
        self.at = np.array(where).transpose(1, 0, 2)[drop:] @ about * unit
        self.turn = about @ np.array(how).transpose(1, 0, 2, 3)[drop:] @ about
        self.parent = parent

    def __len__(self): return len(self.at)

    def joint(self, *names):
        for n in names:
            if n in self.names: return self.at[:, self.names.index(n)]
        raise KeyError(names)

    def frame(self, *names):
        for n in names:
            if n in self.names: return self.turn[:, self.names.index(n)]
        raise KeyError(names)
