"""Look at him as motion rather than as pictures: the speed of head, chest, hips, hands and rifle through a stretch of a recording.

  "$SGT_PYIMG" -I scripts/anim/plot_motion.py stand.csv [--from 0 --to 70] [--out renders/standing/motion.png]

Prints, for the stretch: the largest unsmoothed acceleration and jerk of each part and when; dead stops (a part that was moving goes to
less than a tenth of the slowest it ever is while standing, and stays there); and moves that begin on the same frame. The rifle is judged
by the right palm, which is fixed on its grip.
"""
import argparse
import csv
import os

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np

ap = argparse.ArgumentParser()
ap.add_argument("csv")
ap.add_argument("--from", dest="a", type=float, default=0)
ap.add_argument("--to", dest="b", type=float, default=70)
ap.add_argument("--out", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "renders", "standing", "motion.png"))
a = ap.parse_args()
rows = list(csv.reader(open(a.csv, encoding="utf-8")))
head, rows = rows[0], rows[1:]
col = {k: i for i, k in enumerate(head)}
t = np.array([float(r[0]) for r in rows])
keep = (t >= a.a) & (t <= a.b)
rows = [r for r, k in zip(rows, keep) if k]
t = t[keep]
dt = np.median(np.diff(t))


def get(k):
    return np.array([float(r[col[k]]) for r in rows])


def xyz(k):
    return np.stack([get(f"{k}_{c}") for c in "xyz"], 1) * 1000


parts = {"head": "head", "chest": "chest", "hips": "hips", "left hand": "palmL", "rifle (right hand)": "palmR", "left heel": "heelL", "left ball": "ballL"}
fig, ax = plt.subplots(5, 1, figsize=(20, 18), sharex=True)
starts = []
for name, key in parts.items():
    p = xyz(key)
    v = np.gradient(p, dt, axis=0)
    s = np.linalg.norm(v, axis=1)
    acc = np.linalg.norm(np.gradient(v, dt, axis=0), axis=1)[3:-3]
    jerk = np.linalg.norm(np.gradient(np.gradient(v, dt, axis=0), dt, axis=0), axis=1)[3:-3]
    print(f"{name:20s} speed: median {np.median(s):5.1f}, most {s.max():5.0f} mm/s at {t[s.argmax()]:.1f} s; acceleration most {acc.max() / 1000:.2f} m/s2 at {t[acc.argmax() + 3]:.2f} s; "
          f"jerk most {jerk.max() / 1000:.0f} m/s3 at {t[jerk.argmax() + 3]:.2f} s")
    row = 0 if key in ("head", "chest", "hips") else 1 if key.startswith("palm") else 2
    ax[row].plot(t, s, lw=0.9, label=name)
    if row < 2:
        still = s < 0.3
        run = np.split(np.arange(len(s)), np.flatnonzero(np.diff(still.astype(int))) + 1)
        dead = [r for r in run if still[r[0]] and len(r) * dt > 0.25]
        if dead:
            print(f"    dead stops: {', '.join(f'{t[r[0]]:.1f} s for {len(r) * dt:.2f}' for r in dead[:6])}")
for k in ("look_x", "look_y", "gaze_x"):
    ax[3].plot(t, get(k), lw=0.9, label=k)
ax[3].plot(t, get("blink") * 10, lw=0.6, label="blink x10")
for k in ("breath", "hips_roll", "chest_roll", "chest_pitch"):
    ax[4].plot(t, get(k), lw=0.9, label=k)
for axis, name in zip(ax, ("body, mm/s", "hands, mm/s", "left foot, mm/s", "gaze and head, deg", "breath and turns, deg")):
    axis.set_ylabel(name)
    axis.legend(loc="upper right", fontsize=9, ncol=4)
    axis.grid(alpha=0.3)
last = None
for r, at in zip(rows, t):
    what = r[-1].split("; ")
    if last is not None:
        for i, w in enumerate(what):
            if w and w != last[i]:
                starts.append((at, w))
                ax[0].axvline(at, color="k", lw=0.5, alpha=0.5)
                ax[0].text(at, ax[0].get_ylim()[1] * (0.95 - 0.12 * i), w, fontsize=8, rotation=0)
    last = what
print("events:", "; ".join(f"{at:.1f} {w}" for at, w in starts))
same = [(x, y) for x, y in zip(starts, starts[1:]) if abs(x[0] - y[0]) < 0.12]
print("begin together:", same or "none")
fig.tight_layout()
fig.savefig(a.out, dpi=70)
