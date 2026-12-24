"""Test and plot how he stands, from a recording of the running game (game/scripts/motion/MotionProbe.cs).

  "$GODOT" --headless --path game res://scenes/Hangar.tscn -- --record stand.csv --seconds 600
  "$SGT_PYIMG" -I scripts/anim/check_standing.py stand.csv [--out renders/standing]

Prints one line per test (ok / FAIL, the number, the limit), writes checks.json and the plots: paths.png (hips, head, hands,
feet over the whole run), against_mocap.png (sway, spectrum and shifts beside real people), plan.png (hips and head from above).
Limits come from stand_stats.json. Speeds and jerks are taken after a 3 Hz low-pass (4th order, zero phase), as the mocap's were.
"""
import argparse
import csv
import glob
import json
import os
import sys

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
from scipy.signal import butter, sosfiltfilt, welch

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
SOCKETS = json.load(open(os.path.join(HERE, "..", "stages", "sockets.json")))
DERIVED = os.path.join(PROJECT, "assets", "mocap", "derived")


def load(path):
    with open(path, encoding="utf-8") as f:
        rows = list(csv.reader(f))
    head, rows = rows[0], [r for r in rows[1:] if len(r) == len(rows[0])]
    return {k: ([r[i] for r in rows] if k == "doing" else np.array([float(r[i]) for r in rows])) for i, k in enumerate(head)}


def xyz(d, name):
    return np.stack([d[f"{name}_{a}"] for a in "xyz"], 1)


def smooth(x, rate, hz=3.0):
    return sosfiltfilt(butter(4, hz, fs=rate, output="sos"), x, axis=0)


def deriv(x, rate, n):
    for _ in range(n):
        x = np.gradient(x, 1 / rate, axis=0)
    return x


def windows_rms(x, rate, seconds):
    n = int(seconds * rate)
    return np.array([np.std(x[i:i + n]) for i in range(0, len(x) - n + 1, n)])


def loops(d, rate):
    """The best match between any 8 s of the whole pose and any other, as a share of its own typical movement: 0 is a loop."""
    step = int(rate / 5)
    keys = ["hips_x", "hips_z", "hips_yaw", "hips_roll", "chest_pitch", "chest_roll", "chest_yaw", "head_x", "head_z", "head_yaw",
            "head_pitch", "palmL_x", "palmL_y", "palmL_z", "elbowL", "kneeR", "kneeL"]
    X = np.stack([d[k][::step] for k in keys], 1)
    X = (X - X.mean(0)) / (X.std(0) + 1e-9)
    w = 40
    n = len(X) - w
    best, at = 9.0, (0, 0)
    for lag in range(w, n):
        e = ((X[lag:] - X[:-lag]) ** 2).mean(1)
        c = np.convolve(e, np.ones(w) / w, "valid")
        i = int(c.argmin())
        if c[i] < best:
            best, at = float(c[i]), (i * step / rate, (i + lag) * step / rate)
    return np.sqrt(best), at


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("csv")
    ap.add_argument("--out", default=os.path.join(PROJECT, "renders", "standing"))
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    d = load(a.csv)
    t = d["t"]
    rate = 1 / np.median(np.diff(t))
    minutes = (t[-1] - t[0]) / 60
    results = []

    def test(name, value, limit, ok, unit=""):
        results.append({"test": name, "value": value if isinstance(value, str) else round(float(value), 3), "limit": limit, "ok": bool(ok)})
        print(f"{'ok  ' if ok else 'FAIL'} {name}: {value if isinstance(value, str) else format(float(value), '.3g')} {unit} (limit {limit})")

    print(f"{minutes:.1f} min at {rate:.0f} Hz")
    # feet
    steps = 0
    for side in "RL":
        moving = d[f"step{side}"] > 0
        edges = np.flatnonzero(np.diff(moving.astype(int)))
        starts = np.r_[0, edges + 2]
        slide = lift = 0.0
        planted = ~moving
        run = np.split(np.arange(len(t)), edges + 1)
        for r in run:
            if len(r) < 5 or not planted[r].all():
                continue
            r = r[1:-1]
            for p in ("heel", "ball", "edge"):
                q = xyz(d, p + side)[r]
                slide = max(slide, np.linalg.norm(q[:, [0, 2]] - q[0, [0, 2]], axis=1).max())
                lift = max(lift, np.abs(q[:, 1] - q[0, 1]).max())
        n = int((np.diff(moving.astype(int)) > 0).sum())
        steps += n
        test(f"foot {side} slide while planted", slide * 1000, "2 mm", slide < 0.002, "mm")
        test(f"foot {side} lift or roll while planted", lift * 1000, "2 mm", lift < 0.002, "mm")
        low = min(xyz(d, p + side)[:, 1].min() - np.median(xyz(d, p + side)[:, 1]) for p in ("heel", "ball", "edge"))
        test(f"foot {side} sinks below the floor in a step", -low * 1000, "3 mm", low > -0.003, "mm")
    for side in "RL":
        g = d[f"gap{side}_mm"]
        test(f"hand {side} off its grip", g.max(), "2 mm", g.max() < 2, "mm")
        test(f"hand {side} turned on its grip", d[f"gap{side}_deg"].max(), "1 deg", d[f"gap{side}_deg"].max() < 1, "deg")
    # joints; the wrists' base angles are flexion and ulnar deviation in scripts/stages/sockets.json
    for side in "RL":
        k, e = d[f"knee{side}"], d[f"elbow{side}"]
        test(f"knee {side}", f"{k.min():.1f} to {k.max():.1f}", "3 to 35 deg", k.min() > 3 and k.max() < 35)
        test(f"elbow {side}", f"{e.min():.1f} to {e.max():.1f}", "8 to 145 deg", e.min() > 8 and e.max() < 145)
        flex, ulnar = (base + d[f"wrist{side}_{part}"] for base, part in zip(SOCKETS["arm_ik"][side]["wrist_deg"], ("flex", "side")))
        test(f"wrist {side} flexion", f"{flex.min():.1f} to {flex.max():.1f}", "-60 to 70 deg", flex.min() > -60 and flex.max() < 70)
        test(f"wrist {side} towards the little finger", f"{ulnar.min():.1f} to {ulnar.max():.1f}", "-20 to 32 deg", ulnar.min() > -20 and ulnar.max() < 32)
        v = np.abs(d[f"wrist{side}_twist"])
        test(f"wrist {side} twist away from the hero pose", v.max(), "12 deg", v.max() < 12, "deg")
    ey, ep = d["gaze_x"] - d["look_x"], d["gaze_y"] - d["look_y"]
    test("eyes in the head, sideways", np.abs(ey).max(), "30 deg", np.abs(ey).max() <= 30, "deg")
    test("eyes in the head, up and down", np.abs(ep).max(), "22 deg", np.abs(ep).max() <= 22, "deg")
    # smoothness
    for part, lim in (("hips", 21.0), ("head", 25.0), ("palmL", 25.0), ("chest", 21.0)):
        j = np.linalg.norm(deriv(smooth(xyz(d, part), rate), rate, 3), axis=1)[int(rate):-int(rate)]
        test(f"jerk, {part}: peak", j.max(), f"{lim} m/s3 (real shifts, 90th percentile 21)", j.max() < lim, "m/s3")
    for part in ("hips", "chest", "head"):
        raw = xyz(d, part)
        acc = np.linalg.norm(deriv(raw, rate, 2), axis=1)[5:-5]
        test(f"unfiltered acceleration, {part}: peak", acc.max(), "4 m/s2", acc.max() < 4, "m/s2")
    # loop
    l, at = loops(d, rate)
    test("closest any 8 s comes to repeating (0 = a loop)", l, f"over 0.15; at {at[0]:.0f} s and {at[1]:.0f} s", l > 0.15)
    # the classic failures
    b = d["breath"]
    share = []
    for part in ("chest_y", "chest_pitch", "head_y"):
        f, p = welch(d[part], rate, nperseg=int(60 * rate))
        band = (f > 0.17) & (f < 0.33)
        share.append(p[band].sum() / p[(f > 0.02) & (f < 3)].sum())
    test("breathing robot: breathing's share of the chest's movement", max(share[:2]), "under 0.6", max(share[:2]) < 0.6)
    q = int(rate / 5)
    x = np.stack([d["head_x"], d["head_z"]], 1)[::q] * 1000
    back, when = 0.0, 0.0
    for sign in (1, -1):
        for col in range(2):
            y = x[:, col] * sign
            for j in range(25, len(y) - 25):
                b2 = min(y[j] - y[j - 25:j].min(), y[j] - y[j:j + 25].min())
                if b2 > back:
                    back, when = b2, j * q / rate
    test("swaying drunk: the head's largest there-and-back within 10 s", back, f"55 mm; at {when:.0f} s", back < 55, "mm")
    v = np.linalg.norm(deriv(smooth(xyz(d, "head"), rate), rate, 1)[:, [0, 2]], axis=1)
    test("swaying drunk: head's median speed", np.median(v) * 1000, "4 to 16 mm/s (real, still: 6 to 12)", 0.004 < np.median(v) < 0.016, "mm/s")
    kn = [np.ptp(d["kneeR"]), np.ptp(d["kneeL"])]
    r = np.corrcoef(d["load"], d["kneeR"] - d["kneeL"])[0, 1]
    test("floating torso: the leg with the weight is the straighter", r, "under -0.5", r < -0.5)
    test("floating torso: knees work (range, right and left)", f"{kn[0]:.1f}, {kn[1]:.1f}", "over 5 deg", min(kn) > 5)
    c = np.corrcoef(d["load"], d["hips_x"])[0, 1]
    test("floating torso: hips follow the load", abs(c), "over 0.9", abs(c) > 0.9)
    sym = np.corrcoef(d["palmL_x"] - d["chest_x"], d["palmR_x"] - d["chest_x"])[0, 1]
    active = windows_rms(np.linalg.norm(xyz(d, "hips")[:, [0, 2]], axis=1), rate, 10)
    test("constant motion: busy against quiet 10 s windows, hips", np.percentile(active, 90) / np.percentile(active, 10), "over 3", np.percentile(active, 90) / np.percentile(active, 10) > 3)
    mean = float(np.mean(d["load"]))
    test("symmetry: time on the right leg, on the left", f"{np.mean(d['load'] > .55):.2f}, {np.mean(d['load'] < .45):.2f}", "both over 0.1, unequal", min(np.mean(d["load"] > .55), np.mean(d["load"] < .45)) > 0.1)
    weight = smooth(d["load"][:, None], rate, 1.0)[:, 0]
    dl = np.abs(deriv(weight, rate, 1)) > 0.02
    shifts = int((np.diff(dl.astype(int)) > 0).sum())
    print(f"weight moves {shifts / minutes:.1f}/min, steps {steps / minutes:.2f}/min, blinks {(np.diff((d['blink'] > .5).astype(int)) > 0).sum() / minutes:.1f}/min, mean load {mean:.2f}, "
          f"hips range {np.ptp(d['hips_x']) * 1000:.0f} x {np.ptp(d['hips_y']) * 1000:.0f} x {np.ptp(d['hips_z']) * 1000:.0f} mm, hands' tie {sym:.2f}")

    json.dump({"minutes": minutes, "results": results}, open(os.path.join(a.out, "checks.json"), "w"), indent=1)

    # plots
    m = (t - t[0]) / 60
    fig, ax = plt.subplots(8, 1, figsize=(18, 20), sharex=True)
    rows = [("hips, mm", [("hips_x", "to his left"), ("hips_y", "up"), ("hips_z", "forward")], 1000),
            ("head, mm", [("head_x", "to his left"), ("head_y", "up"), ("head_z", "forward")], 1000),
            ("turns, deg", [("hips_roll", "hips roll"), ("chest_roll", "chest roll"), ("chest_pitch", "chest pitch"), ("chest_yaw", "chest yaw")], 1),
            ("knees, deg", [("kneeR", "right"), ("kneeL", "left")], 1),
            ("gaze and head, deg left", [("gaze_x", "eyes"), ("look_x", "head")], 1),
            ("left hand, mm", [("palmL_x", "to his left"), ("palmL_y", "up"), ("palmL_z", "forward")], 1000),
            ("feet, heel height mm", [("heelR_y", "right"), ("heelL_y", "left")], 1000),
            ("breath", [("breath", "breath")], 1)]
    for axis, (title, series, k) in zip(ax, rows):
        for key, name in series:
            v = d[key] * k
            axis.plot(m, v - (np.median(v) if k == 1000 else 0), lw=0.8, label=name)
        axis.set_ylabel(title)
        axis.legend(loc="upper right", fontsize=8, ncol=4)
        axis.grid(alpha=0.25)
    ax[-1].set_xlabel("minutes")
    fig.tight_layout()
    fig.savefig(os.path.join(a.out, "paths.png"), dpi=75)

    real = {}
    for f in sorted(glob.glob(os.path.join(DERIVED, "*.json"))):
        j = json.load(open(f))
        real[os.path.basename(f)[:-5]] = j
    fig, ax = plt.subplots(2, 3, figsize=(18, 10))
    if real:
        names = [n for n in real if n.startswith("quiet")][:3] + [n for n in real if n.startswith("casual")][:4]
        for n in names:
            j = real[n]
            p = next((j[k] for k in ("pelvis_pos",) if k in j), (j.get("signals") if isinstance(j.get("signals"), dict) else {}).get("pelvis_pos"))
            if p is None:
                continue
            p = np.array(p, float)
            fs = float(j.get("rate_hz", j.get("fps", 30)))
            style = dict(lw=0.8, alpha=0.7, ls="-" if n.startswith("quiet") else "--")
            for col, axis_i in ((0, 0), (1, 2)):
                x = p[:, axis_i] * 1000
                ax[0, col].plot(np.arange(len(x)) / fs, x - np.median(x), label=n, **style)
                f, s = welch(x, fs, nperseg=min(len(x), int(30 * fs)))
                ax[1, col].loglog(f[1:], s[1:], **style)
    for col, key in ((0, "hips_x"), (1, "hips_z")):
        x = d[key] * 1000
        n = int(90 * rate)
        ax[0, col].plot(np.arange(n) / rate, x[n:2 * n] - np.median(x[n:2 * n]), "k", lw=1.8, label="Morgan, 90 to 180 s")
        f, s = welch(x, rate, nperseg=int(30 * rate))
        ax[1, col].loglog(f[1:], s[1:], "k", lw=2)
        ax[0, col].set_title(f"hips {'sideways' if col == 0 else 'fore and aft'}, mm")
        ax[1, col].set_title("power, mm2/Hz")
        ax[1, col].set_xlim(0.03, 6)
        ax[1, col].set_ylim(1e-5, 1e5)
        ax[0, col].legend(fontsize=7)
    ax[0, 2].plot(d["hips_x"] * 1000, d["hips_z"] * 1000, lw=0.5, label="hips")
    ax[0, 2].plot(d["head_x"] * 1000, d["head_z"] * 1000, lw=0.5, label="head")
    for s in "RL":
        ax[0, 2].plot(d[f"ball{s}_x"] * 1000, d[f"ball{s}_z"] * 1000, lw=1.2, label=f"foot {s}")
        ax[0, 2].plot(d[f"heel{s}_x"] * 1000, d[f"heel{s}_z"] * 1000, lw=1.2)
    ax[0, 2].set_aspect("equal")
    ax[0, 2].invert_yaxis()
    ax[0, 2].legend(fontsize=7)
    ax[0, 2].set_title("from above, mm (his front down)")
    e = d["gaze_x"] - d["look_x"]
    big = np.flatnonzero(np.abs(np.diff(d["gaze_x"])) * rate > 150)
    n0 = big[0] if len(big) else 0
    s = slice(max(0, n0 - int(rate)), n0 + int(4 * rate))
    ax[1, 2].plot(t[s], d["gaze_x"][s], label="eyes in space")
    ax[1, 2].plot(t[s], d["look_x"][s], label="head")
    ax[1, 2].plot(t[s], e[s], label="eyes in head")
    ax[1, 2].plot(t[s], d["chest_yaw"][s], label="chest")
    ax[1, 2].plot(t[s], d["blink"][s] * 10, label="blink x10")
    ax[1, 2].legend(fontsize=7)
    ax[1, 2].set_title("the first gaze shift, deg")
    fig.tight_layout()
    fig.savefig(os.path.join(a.out, "against_mocap.png"), dpi=75)
    bad = [r for r in results if not r["ok"]]
    print(f"{len(results) - len(bad)} of {len(results)} pass")
    sys.exit(1 if bad else 0)


main()
