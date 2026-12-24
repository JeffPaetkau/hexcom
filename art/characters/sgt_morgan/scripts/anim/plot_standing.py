"""Plots for measure_standing.py (called by it with its results): PNGs into renders/standing/mocap/."""
import os
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
BL, OR, GR, GY = "#2a6fbb", "#d9722c", "#3a8f5c", "#8a8f98"
plt.rcParams.update({"font.size": 9, "axes.spines.top": False, "axes.spines.right": False, "axes.grid": True, "grid.alpha": .25, "lines.linewidth": 1.1, "legend.frameon": False})

def plots(g, m):
    PL = g["PL"]; lp = m["lp"]; DEG = m["DEG"]; J = g["J"]
    def save(fig, n): fig.tight_layout(); fig.savefig(os.path.join(PL, n), dpi=110); plt.close(fig); print("plot", n)
    # 1 quiet time series
    sz = [m["rms"](S["pelvis_ml"]) + m["rms"](S["pelvis_ap"]) for _, S in g["Q"]]; od = np.argsort(sz); pick = [od[int(len(od) * q)] for q in (.2, .5, .8)]
    fig, ax = plt.subplots(3, 3, figsize=(16, 9), gridspec_kw=dict(width_ratios=[2, 2, 1]))
    for r, i in enumerate(pick):
        c, S = g["Q"][i]; t = np.arange(len(S["pelvis_ml"])) / c["fs"]
        for k, a in ((0, "ap"), (1, "ml")):
            for w, col in (("head", OR), ("pelvis", BL)): y = S[w + "_" + a] * 1000; ax[r, k].plot(t, y - y.mean(), color=col, label=w)
            ax[r, k].set_ylim(-35, 35); ax[r, k].set_title("%s, told to stand still: %s, mm" % (c["id"], {"ap": "fore-aft (+ forward)", "ml": "sideways (+ his left)"}[a])); ax[r, k].set_xlabel("s")
        for w, col in (("head", OR), ("pelvis", BL)): ax[r, 2].plot((S[w + "_ml"] - S[w + "_ml"].mean()) * 1000, (S[w + "_ap"] - S[w + "_ap"].mean()) * 1000, color=col, lw=.7)
        ax[r, 2].set_aspect("equal"); ax[r, 2].set_xlim(30, -30); ax[r, 2].set_ylim(-35, 35); ax[r, 2].set_title("from above, mm (his left on the left)")
    ax[0, 0].legend(ncol=2, loc="upper right"); save(fig, "quiet_paths.png")
    # 2 casual
    ids = ["113_21", "111_28", "18_08", "137_41", "40_10"]; by = {c["id"]: (c, S) for c, S in zip(g["U"], g["US"])}
    fig, ax = plt.subplots(len(ids), 3, figsize=(16, 13), gridspec_kw=dict(width_ratios=[2, 2, 1]))
    for r, i in enumerate(ids):
        c, S = by[i]; t = np.arange(len(S["pelvis_ml"])) / c["fs"]; a = ax[r, 0]
        for a0, a1 in m["planted"](c): a.axvspan(a0 / c["fs"], a1 / c["fs"], color=GR, alpha=.08, lw=0)
        a.plot(t, c["p"]["anL"][:, 0] * 1000, color=GY, lw=.8, label="ankles"); a.plot(t, c["p"]["anR"][:, 0] * 1000, color=GY, lw=.8); a.plot(t, S["head_ml"] * 1000, color=OR, label="head"); a.plot(t, S["pelvis_ml"] * 1000, color=BL, label="pelvis"); a.set_title("%s unconstrained: sideways, mm (green: both feet planted)" % i)
        a = ax[r, 1]
        for k, col in (("head_yaw", OR), ("chest_yaw", GR), ("pelvis_yaw", BL)): a.plot(t, S[k] * DEG, color=col, label=k[:-4])
        a.set_title("yaw, deg (+ his left)"); a = ax[r, 2]; a.plot(S["head_ml"] * 1000, S["head_ap"] * 1000, color=OR, lw=.7); a.plot(S["pelvis_ml"] * 1000, S["pelvis_ap"] * 1000, color=BL, lw=.7); a.set_aspect("equal", "datalim"); a.invert_xaxis(); a.set_title("from above, mm")
    ax[0, 0].legend(ncol=3, fontsize=8); ax[0, 1].legend(ncol=3, fontsize=8); ax[-1, 0].set_xlabel("s"); ax[-1, 1].set_xlabel("s"); save(fig, "casual_paths.png")
    # 3 spectra
    fig, ax = plt.subplots(1, 3, figsize=(16, 5.2)); O = g["OS"]
    for k, col, l in (("pelvis_ap", BL, "pelvis fore-aft"), ("pelvis_ml", GR, "pelvis sideways"), ("head_ap", OR, "head fore-aft"), ("head_ml", "#b04a8a", "head sideways")): f, p = g["spec"][k]; q = (f > .015) & (f < 5); ax[0].loglog(f[q], p[q] * 1e6, color=col, label=l)
    ax[0].set_title("Told to stand still, 60 s, median of %d trials: mm²/Hz" % len(g["Q"]))
    for k, col in (("pelvis_yaw", BL), ("pelvis_roll", GR), ("pelvis_pitch", "#b04a8a"), ("chest_rel_pelvis_yaw", OR), ("head_yaw", "#444")): f, p = g["spec"][k]; q = (f > .015) & (f < 5); ax[1].loglog(f[q], p[q] * DEG ** 2, color=col, label=k)
    ax[1].set_title("Same trials, rotations: deg²/Hz")
    q = (O["f"] > .004) & (O["f"] < 5); ax[2].loglog(O["f"][q], O["SPC"][0][q] * 1e6, color=OR, label="head, major axis"); ax[2].loglog(O["f"][q], O["SPC"][1][q] * 1e6, color=BL, label="head, minor axis"); ft = J["long_still_head"]["signals"]["head_major"]["spectrum_fit"]
    F = O["f"][q]; ax[2].loglog(F, ft["A"] * F ** -ft["a"] / (1 + (F / ft["knee_hz"]) ** 2) ** ((ft["b"] - ft["a"]) / 2), "--", color=GY, label="fit: f^-%.1f, knee %.2f Hz, f^-%.1f" % (ft["a"], ft["knee_hz"], ft["b"])); ax[2].set_title("6-8 min standing still, median of %d people: mm²/Hz" % len(O["people"]))
    for a in ax: a.legend(); a.set_xlabel("Hz")
    save(fig, "spectra.png")
    # 4 shift profiles
    x = np.linspace(-.5, 1.5, 81); tt = np.linspace(0, 1, 400); mj = 10 * tt ** 3 - 15 * tt ** 4 + 6 * tt ** 5; t1, t9 = np.interp([.1, .9], mj, tt); xm = (tt - t1) / (t9 - t1)
    fig, ax = plt.subplots(1, 3, figsize=(16, 5)); good = g["good"]
    for a, E, ti in ((ax[0], [e for e in g["ev"]["shift"] if e["clip"] in good], "Weight shifts, settling clips"), (ax[1], [e for e in g["ev"]["shift"] if e["clip"] in ("140_06", "140_07", "77_02", "137_19")], "Performed continuous sway"), (ax[2], [e for e in g["OS"]["AD"] if e["size"] > .03], "Head drift steps > 30 mm, told to stand still")):
        Y = np.array([e["_y"] for e in E]); [a.plot(x, y, color=GY, lw=.5, alpha=.5 if len(Y) < 60 else .12) for y in Y]; a.plot(x, np.nanmedian(Y, 0), color=BL, lw=2.5, label="median of %d" % len(Y)); a.plot(np.r_[-.5, xm, 1.5], np.r_[0, mj, 1], "--", color=OR, lw=1.8, label="minimum jerk"); a.set_ylim(-.5, 1.6); a.set_title(ti); a.set_xlabel("time, 0 = 10 % done, 1 = 90 % done"); a.legend(loc="upper left")
    save(fig, "shift_profiles.png")
    # 5 size-duration and head turns
    fig, ax = plt.subplots(1, 3, figsize=(16, 5))
    for ids, col, l in ((good, BL, "settling"), (("140_06", "140_07", "77_02", "137_19"), OR, "performed sway")): E = [e for e in g["ev"]["shift"] if e["clip"] in ids]; ax[0].scatter([e["size"] * 1000 for e in E], [e["dur"] for e in E], s=16, color=col, label=l)
    ax[0].set(title="Weight shifts: 10-90 % time against size", xlabel="pelvis travel, mm", ylabel="s", ylim=(0, 5)); ax[0].legend(); T = g["T"]
    for p, col, l in ((True, BL, "feet planted"), (False, GY, "while stepping")): E = [e for e in T if e["planted"] == p]; ax[1].scatter([e["amp"] * DEG for e in E], [e["peak"] * DEG for e in E], s=14, color=col, label=l); ax[2].scatter([e["amp"] * DEG for e in E], [e["dur"] for e in E], s=14, color=col)
    ax[1].set(title="Head turns: peak speed, " + J["head_turns"]["peak_speed_fit"], xlabel="amplitude, deg", ylabel="deg/s", xscale="log", yscale="log"); ax[1].legend(); ax[2].set(title="Head turns: " + J["head_turns"]["duration_fit"], xlabel="amplitude, deg", ylabel="s"); save(fig, "shift_and_turn_scaling.png")
    # 6 ten minutes
    L = [r for r in g["LONG"] if "_12_" in r["id"]]; fig, ax = plt.subplots(len(L), 1, figsize=(16, 3.6 * len(L)), squeeze=False)
    for a, r in zip(ax[:, 0], L):
        for k, col in (("head_ap", OR), ("pelvis_ap", BL), ("pelvis_ml", GR)): y = r["S"][k] * 1000; a.plot(np.arange(len(y)) / 100, y - y.mean(), color=col, lw=.6, label=k)
        a.set_title("%s: ten minutes told to stand still, mm" % r["id"]); a.legend(ncol=3); a.set_xlabel("s")
    save(fig, "ten_minutes_still.png")
