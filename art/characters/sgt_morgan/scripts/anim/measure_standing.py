"""Measure how real people stand idle and write stand_stats.json, derived/*.json and plots.

Run (from anywhere, always isolated):
  python -I measure_standing.py --root E:/hexcom/art/characters/sgt_morgan [--quick] [--no-plots]
Fetch the data first with fetch_mocap.py. --quick uses 8 quiet subjects and one Oslo edition.

Data (licences in mocap_sources.json)
  duarte_balance   27 young adults x 2 trials, 60 s told to stand still, 42 markers, 100 Hz
  oslo_standstill  head marker of ~170 adults, 6-8 min told to stand still; Sverm 2011: 2 people, 10 min, trunk markers
  hagio_breath     15 adults, distance navel to L4 during quiet standing
  cmu_stand        unconstrained: waiting, standing about, talking (BVH, 120 fps)
  100style_idle    one actor, 100 styled idles of about 13 s (Xsens BVH, 60 fps)

Conventions: metres, radians, seconds inside; JSON values carry their unit. Axes after alignment to
the clip's own mean pelvis heading: X = his left, Y = up, Z = forward. Rotations R = Ry(yaw) Rx(pitch)
Rz(roll): yaw + turns to his left, pitch + tips forward, roll + lifts his left side.
RMS is about the window's mean unless the name says detrended. "Shift" is any monotone lateral pelvis
excursion of at least 20 mm (1 Hz low-pass), measured between its two turning points.
"""
import argparse, glob, json, os, re, struct, time, warnings
import numpy as np
from scipy import signal, optimize
from scipy.spatial.transform import Rotation as Rot
warnings.filterwarnings("ignore")

CMU_UNIT = 0.0254 / 0.45            # CMU's documented length unit, metres
BANDS = [(0.005, 0.01), (0.01, 0.02), (0.02, 0.05), (0.05, 0.1), (0.1, 0.2), (0.2, 0.5), (0.5, 1), (1, 2), (2, 4)]
DEG = 180 / np.pi

# ---------------------------------------------------------------- small maths
def lp(x, fs, fc, order=4):
    if fc >= fs / 2: return x
    return signal.sosfiltfilt(signal.butter(order, fc / (fs / 2), output="sos"), x, axis=0)
def bp(x, fs, lo, hi, order=2):
    return signal.sosfiltfilt(signal.butter(order, [lo / (fs / 2), hi / (fs / 2)], "band", output="sos"), x, axis=0)
def det(x): return signal.detrend(x, axis=0)
def rms(x): return float(np.sqrt(np.mean((x - x.mean()) ** 2)))
def unit(v): return v / np.linalg.norm(v, axis=-1, keepdims=True)
def frame(up, fwd):
    """rotation matrices with columns left, up, forward, from an up hint (kept) and a forward hint"""
    y = unit(up); x = unit(np.cross(y, fwd)); z = np.cross(x, y)
    return np.stack([x, y, z], -1)
def ypr(R):
    """yaw, pitch, roll (radians, unwrapped) of R = Ry Rx Rz"""
    a = Rot.from_matrix(R).as_euler("YXZ"); return np.unwrap(a, axis=0)
def psd(x, fs, seg=None):
    x = det(x); n = len(x) if seg is None else min(int(seg * fs), len(x))
    return signal.welch(x, fs, "hann", n, n // 2, detrend="linear")
def bandrms(x, fs):
    f, p = psd(x, fs); df = f[1]; T = len(x) / fs; out = {}
    for lo, hi in BANDS:
        m = (f >= lo) & (f < hi)
        out["%g-%g" % (lo, hi)] = float(np.sqrt(p[m].sum() * df)) if m.any() and hi < fs / 2 and lo * T >= 1 else None
    return out
def agg(v, scale=1.0, nd=3):
    v = np.array([a for a in v if a is not None and np.isfinite(a)], float) * scale
    if not len(v): return None
    q = np.percentile(v, [10, 25, 50, 75, 90])
    r = lambda a: float("%.*g" % (nd, a))
    return dict(median=r(q[2]), p25=r(q[1]), p75=r(q[3]), p10=r(q[0]), p90=r(q[4]), min=r(v.min()), max=r(v.max()), n=len(v))
def fitspec(f, p, lo=0.03, hi=4.0):
    """broken power law S = A f^-a / (1 + (f/k)^2)^((b-a)/2): slope a below the knee k (Hz), b above; p is
    the one-sided density in mm^2/Hz or deg^2/Hz"""
    m = (f >= lo) & (f <= hi) & (p > 0); lf, y = np.log(f[m]), np.log(p[m]); w = 1 / np.sqrt(f[m])
    mod = lambda q: q[0] - q[1] * lf - (q[2] - q[1]) / 2 * np.log1p(np.exp(2 * (lf - q[3])))
    r = optimize.least_squares(lambda q: (mod(q) - y) * np.sqrt(w), [y[len(y) // 3], 1.5, 4, np.log(.4)], bounds=([-90, 0, 1, np.log(.08)], [30, 3.5, 9, np.log(2.5)]))
    return dict(form="S = A f^-a / (1 + (f/knee)^2)^((b-a)/2)", A=float(np.exp(r.x[0])), a=round(float(r.x[1]), 2), b=round(float(r.x[2]), 2), knee_hz=round(float(np.exp(r.x[3])), 3), fitted_hz=[lo, hi], rms_error_factor=round(float(np.exp(np.sqrt(np.mean((mod(r.x) - y) ** 2)))), 2))
def deriv(x, fs, n=1):
    for _ in range(n): x = np.gradient(x, 1 / fs, axis=0)
    return x

# ---------------------------------------------------------------- loaders
def table(path, skip):
    t = open(path, "rb").read().decode("latin1").replace("\r", "").split("\n", skip)[skip]
    n = len(t.split("\n", 1)[0].rstrip("\t").split("\t"))
    if "\t\t" in t or "nul" in t.lower():
        rows = [l.split("\t")[:n] for l in t.split("\n") if l.strip()]
        return np.array([[float(c) if c.strip() and c.lower() != "null" else np.nan for c in (r + [""] * n)[:n]] for r in rows])
    a = np.fromstring(t, sep=" "); return a[:len(a) // n * n].reshape(-1, n)

def bvh(path):
    L = open(path, encoding="latin1").read().replace("\r", ""); h, m = L.split("MOTION", 1)
    names, par, off, ch, st, end = [], [], [], [], [], False
    for l in h.split("\n"):
        w = l.split()
        if not w: continue
        if w[0] in ("ROOT", "JOINT"): names.append(w[1]); par.append(st[-1] if st else -1); off.append(None); ch.append([]); cur = len(names) - 1
        elif w[0] == "End": names.append(names[cur] + "_end"); par.append(cur); off.append(None); ch.append([]); cur = len(names) - 1
        elif w[0] == "{": st.append(cur)
        elif w[0] == "}": st.pop(); cur = st[-1] if st else 0
        elif w[0] == "OFFSET": off[cur] = [float(a) for a in w[1:4]]
        elif w[0] == "CHANNELS": ch[cur] = w[2:]
    ml = m.strip().split("\n"); ft = float(ml[1].split(":")[1]); D = np.array([np.fromstring(l, sep=" ") for l in ml[2:] if l.strip()])
    P, R, k = {}, {}, 0
    for j, n in enumerate(names):
        o = np.tile(np.array(off[j]), (len(D), 1)); r = np.tile(np.eye(3), (len(D), 1, 1)); c = ch[j]
        if c:
            v = D[:, k:k + len(c)]; k += len(c); rc = [i for i, a in enumerate(c) if "rot" in a]
            r = Rot.from_euler("".join(c[i][0] for i in rc), v[:, rc], degrees=True).as_matrix()
            pc = [i for i, a in enumerate(c) if "pos" in a]
            if pc: o = v[:, pc]
        if par[j] < 0: P[n], R[n] = o, r
        else:
            q = names[par[j]]; P[n] = P[q] + np.einsum("nij,nj->ni", R[q], o); R[n] = R[q] @ r
    return P, R, 1 / ft

JM = dict(cmu=dict(chest="Spine1", head="Head", neck="Neck1", top="Head_end", shL="LeftArm", shR="RightArm", elL="LeftForeArm", haL="LeftHand", haR="RightHand",
                   hipL="LeftUpLeg", hipR="RightUpLeg", knL="LeftLeg", knR="RightLeg", anL="LeftFoot", anR="RightFoot", toL="LeftToeBase", toR="RightToeBase"),
          xsens=dict(chest="Chest4", head="Head", neck="Neck", top="Head_end", shL="LeftShoulder", shR="RightShoulder", elL="LeftElbow", haL="LeftWrist", haR="RightWrist",
                     hipL="LeftHip", hipR="RightHip", knL="LeftKnee", knR="RightKnee", anL="LeftAnkle", anR="RightAnkle", toL="LeftToe", toR="RightToe"))

def align(c):
    """turn the clip so the mean pelvis heading is +Z, and put the mean ankle midpoint at the origin"""
    a = ypr(c["Rp"])[:, 0].mean(); A = Rot.from_euler("Y", -a).as_matrix()
    o = (c["p"]["anL"] + c["p"]["anR"]).mean(0) / 2 @ A.T
    fl = min(np.percentile(c["p"][k][:, 1], 5) for k in ("anL", "anR"))
    for k in c["p"]: c["p"][k] = c["p"][k] @ A.T - [o[0], fl - 0.08, o[2]]
    for k in ("Rp", "Rc", "Rh"): c[k] = A @ c[k]
    return c

def load_bvh(path, kind, unit_m, a=0, b=None):
    P, R, fs = bvh(path); J = JM[kind]; s = slice(a, b)
    p = {k: P[v][s] * unit_m for k, v in J.items()}
    p["pelvis"] = (p["hipL"] + p["hipR"]) / 2; p["headc"] = (p["head"] + p["top"]) / 2; p["chestp"] = (p["shL"] + p["shR"]) / 2
    c = dict(id=os.path.basename(path)[:-4], fs=fs, p=p, Rp=R["Hips"][s].copy(), Rc=R[J["chest"]][s].copy(), Rh=R[J["head"]][s].copy())
    leg = np.median(np.linalg.norm(p["hipL"] - p["knL"], axis=1) + np.linalg.norm(p["knL"] - p["anL"], axis=1))
    c["stature"] = float(leg / 0.491)
    return align(c)

def load_duarte(path):
    h = open(path).readline().strip().split("\t"); D = table(path, 1); fs = 100.0
    M = {h[i][:-2]: np.stack([-D[:, i + 2], D[:, i + 1], D[:, i]], -1) for i in range(1, len(h) - 2, 3)}
    g = lambda *n: sum(M[k] for k in n) / len(n)
    asis, psis = g("R.ASIS", "L.ASIS"), g("R.PSIS", "L.PSIS")
    def fr(left, right, fwd): x = unit(left - right); y = unit(np.cross(fwd, x)); return np.stack([x, y, np.cross(x, y)], -1)
    c = dict(id=os.path.basename(path)[:-7], fs=fs, M=M)
    c["Rp"] = fr(g("L.ASIS", "L.PSIS"), g("R.ASIS", "R.PSIS"), asis - psis)
    c["Rc"] = frame(g("IJ", "C7") - g("PX", "T7"), g("IJ", "PX") - g("C7", "T7"))
    c["Rh"] = fr(g("L.Front.Head", "L.Back.Head"), g("R.Front.Head", "R.Back.Head"), g("L.Front.Head", "R.Front.Head") - g("L.Back.Head", "R.Back.Head"))
    c["p"] = dict(pelvis=(asis + psis) / 2, headc=g("L.Front.Head", "L.Back.Head", "R.Front.Head", "R.Back.Head"), chestp=g("IJ", "C7"),
                  shL=M["L.Shoulder"], shR=M["R.Shoulder"], hipL=g("L.ASIS", "L.PSIS"), hipR=g("R.ASIS", "R.PSIS"), knL=M["L.Knee"], knR=M["R.Knee"],
                  gtL=M["L.GTR"], gtR=M["R.GTR"], anL=M["L.Ankle"], anR=M["R.Ankle"], toL=M["L.MT2"], toR=M["R.MT2"], cog=M["COG"], IJ=M["IJ"], PX=M["PX"], T7=M["T7"], C7=M["C7"])
    g_ = path.replace("mkr", "grf")
    if os.path.exists(g_):
        G = table(g_, 1); c["loadL"] = G[:, 5] / (G[:, 2] + G[:, 5]); c["cop"] = np.stack([-G[:, 18], G[:, 16]], -1)
    return align(c)

def gone(x):
    """a marker the cameras lost is written as 0 0 0 or left blank"""
    x = x.copy(); x[(x == 0).all(1) | np.isnan(x).any(1)] = np.nan; return x

def load_qtm(path):
    H = open(path, encoding="latin1").read(4000).split("\n"); i = next(k for k, l in enumerate(H) if l.startswith("MARKER_NAMES"))
    fs = float(next(l for l in H if l.startswith("FREQUENCY")).split()[1]); n = H[i].strip().split("\t")[1:]
    D = table(path, i + 2)[:, :3 * len(n)]; 
    return {k: gone(D[:, 3 * j:3 * j + 3]) / 1000 for j, k in enumerate(n)}, fs

def xls_numbers(path):
    """all numeric cells of the first sheets of a BIFF8 .xls as {(sheet,row,col): value}; numbers only, nothing is evaluated"""
    b = open(path, "rb").read(); ss = 1 << struct.unpack_from("<H", b, 30)[0]; sec = lambda n: b[512 + n * ss:512 + (n + 1) * ss]
    dif = [x for x in struct.unpack_from("<109I", b, 76) if x < 0xFFFFFFF0]; fat = []
    for x in dif: fat += struct.unpack("<%dI" % (ss // 4), sec(x))
    def chain(n):
        o = []; seen = 0
        while n < 0xFFFFFFF0 and seen < len(fat): o.append(sec(n)); n = fat[n]; seen += 1
        return b"".join(o)
    d = chain(struct.unpack_from("<I", b, 48)[0]); wb = b""
    for i in range(0, len(d) - 127, 128):
        nm = d[i:i + 64].decode("utf-16le", "ignore").rstrip("\0")
        if nm in ("Workbook", "Book"): wb = chain(struct.unpack_from("<I", d, i + 116)[0])[:struct.unpack_from("<I", d, i + 120)[0]]
    def rk(v):
        x = float(struct.unpack("<i", struct.pack("<I", v))[0] >> 2) if v & 2 else struct.unpack("<d", b"\0\0\0\0" + struct.pack("<I", v & 0xFFFFFFFC))[0]
        return x / 100 if v & 1 else x
    o, i, sh = {}, 0, -1
    while i + 4 <= len(wb):
        t, n = struct.unpack_from("<HH", wb, i); r = wb[i + 4:i + 4 + n]; i += 4 + n
        if t == 0x809: sh += 1
        elif t == 0x203: a = struct.unpack_from("<HHHd", r); o[sh, a[0], a[1]] = a[3]
        elif t == 0x27E: a = struct.unpack_from("<HHHI", r); o[sh, a[0], a[1]] = rk(a[3])
        elif t == 0xBD:
            row, c0 = struct.unpack_from("<HH", r)
            for k in range((n - 6) // 6): o[sh, row, c0 + k] = rk(struct.unpack_from("<I", r, 4 + 6 * k + 2)[0])
    return o

# ---------------------------------------------------------------- signals and per-window measures
def signals(c):
    """the named series every measure uses (metres, radians)"""
    p, S = c["p"], {}; ax = dict(ml=0, vert=1, ap=2)
    for w, k in (("pelvis", "pelvis"), ("head", "headc"), ("chest", "chestp")):
        for a, i in ax.items(): S[w + "_" + a] = p[k][:, i]
    for w, R in (("pelvis", c["Rp"]), ("chest_rel_pelvis", c["Rp"].transpose(0, 2, 1) @ c["Rc"]), ("head_rel_chest", c["Rc"].transpose(0, 2, 1) @ c["Rh"]), ("head", c["Rh"]), ("chest", c["Rc"])):
        e = ypr(R)
        for i, a in enumerate(("yaw", "pitch", "roll")): S[w + "_" + a] = e[:, i]
    tilt = lambda l, r: np.arctan2(l[:, 1] - r[:, 1], np.hypot(l[:, 0] - r[:, 0], l[:, 2] - r[:, 2]))
    S["shoulder_line_tilt"], S["hip_line_tilt"] = tilt(p["shL"], p["shR"]), tilt(p["hipL"], p["hipR"])
    if "haL" in p:
        for s in "LR":
            v = np.einsum("nji,nj->ni", c["Rc"], p["ha" + s] - p["chestp"])
            for a, i in ax.items(): S["hand%s_rel_chest_%s" % (s, a)] = v[:, i]
    return S
ANG = ("yaw", "pitch", "roll", "tilt")
def scale(k): return (DEG, "deg") if k.endswith(ANG) else (1000, "mm")

def sway(S, fs, fc=6):
    o = {}
    for k, x in S.items():
        j3 = deriv(lp(x, fs, 3), fs, 3)[int(fs / 2):-int(fs / 2)]; x = lp(x, fs, fc); v = deriv(x, fs)
        o[k] = dict(rms=rms(x), rms_detrended=float(np.sqrt(np.mean(det(x) ** 2))), range=float(np.ptp(x)), speed_rms=float(np.sqrt(np.mean(v ** 2))), jerk_rms=float(np.sqrt(np.mean(j3 ** 2))),
                    jerk_peak=float(np.abs(j3).max()), bands=bandrms(x, fs))
    return o
def pool(L, src):
    """list of sway() dicts -> medians and ranges with units"""
    o = {}
    for k in L[0]:
        s, u = scale(k); r = lambda q: agg([d[k][q] for d in L], s)
        o[k] = {"rms_" + u: r("rms"), "rms_detrended_" + u: r("rms_detrended"), "range_" + u: r("range"), "speed_rms_%s_s" % u: r("speed_rms"),
                "jerk_rms_3hz_%s_s3" % u: r("jerk_rms"), "jerk_peak_3hz_%s_s3" % u: r("jerk_peak"),
                "band_rms_" + u: {b: (lambda a: a and a["median"])(agg([d[k]["bands"][b] for d in L], s)) for b in L[0][k]["bands"]}}
    return dict(source=src, n_windows=len(L), signals=o)

def link(a, b, fs):
    """relation of b to a (both 1-D): correlation, regression gain, rms ratio, coherence, gain and phase by band"""
    a, b = det(lp(a, fs, 6)), det(lp(b, fs, 6)); o = dict(corr=float(np.corrcoef(a, b)[0, 1]), gain=float(a @ b / (a @ a)), rms_ratio=float(b.std() / a.std()))
    n = min(len(a), int(20 * fs)); f, pab = signal.csd(a, b, fs, "hann", n); _, paa = signal.welch(a, fs, "hann", n); _, pbb = signal.welch(b, fs, "hann", n)
    for nm, lo, hi in (("0.05-0.3", .05, .3), ("0.3-1", .3, 1), ("1-3", 1, 3)):
        m = (f >= lo) & (f <= hi); s = pab[m].sum()
        o[nm] = dict(gain=float(abs(s) / paa[m].sum()), phase_deg=float(np.angle(s) * DEG), coherence=float(abs(s) ** 2 / (paa[m].sum() * pbb[m].sum())))
    return o
def pool_link(L):
    o = {k: agg([d[k] for d in L]) for k in ("corr", "gain", "rms_ratio")}
    for b in ("0.05-0.3", "0.3-1", "1-3"): o["%s Hz" % b] = {k: agg([d[b][k] for d in L]) for k in ("gain", "phase_deg", "coherence")}
    return o

# ---------------------------------------------------------------- events
def steps(c, vth=0.10):
    """foot moves: ankle or toe horizontal speed above vth for at least 0.1 s"""
    fs, o = c["fs"], []
    for s in "LR":
        a, t = lp(c["p"]["an" + s], fs, 8), lp(c["p"]["to" + s], fs, 8)
        v = np.maximum(np.hypot(*deriv(a, fs)[:, [0, 2]].T), np.hypot(*deriv(t, fs)[:, [0, 2]].T)); m = v > vth
        i = 0
        while i < len(m):
            if m[i]:
                j = i
                while j < len(m) and m[j:j + int(.12 * fs) + 1].any(): j += 1
                if j - i > 0.1 * fs and i > 0 and j < len(m):
                    w = slice(max(i - 3, 0), j + 3)
                    o.append(dict(foot=s, t=i / fs, dur=(j - i) / fs, ankle_move=float(np.hypot(*(a[min(j, len(a) - 1)] - a[i])[[0, 2]])), toe_move=float(np.hypot(*(t[min(j, len(t) - 1)] - t[i])[[0, 2]])),
                                  lift=float(np.ptp(a[w][:, 1])), toe_lift=float(np.ptp(t[w][:, 1]))))
                i = j
            i += 1
    return sorted(o, key=lambda e: e["t"])

def turning(x, th):
    """indices of alternating extrema separated by at least th (hysteresis)"""
    e, d, hi, lo, ih, il = [], 0, x[0], x[0], 0, 0
    for i, v in enumerate(x):
        if v > hi: hi, ih = v, i
        if v < lo: lo, il = v, i
        if d >= 0 and hi - v > th: e.append(ih); d, lo, il = -1, v, i; hi = v; ih = i
        elif d <= 0 and v - lo > th: e.append(il); d, hi, ih = 1, v, i; lo = v; il = i
    e.append(ih if d > 0 else il); return e

def onset(x, i, j, frac):
    y = (x[i:j + 1] - x[i]) / (x[j] - x[i]); return i + int(np.argmax(y >= frac))

def planted(c, tmin=1.5, vth=0.10):
    """index ranges in which neither foot moves (speed under vth), for at least tmin seconds"""
    fs = c["fs"]; m = np.ones(len(c["p"]["pelvis"]), bool); w = int(.12 * fs)
    for k in ("anL", "anR", "toL", "toR"): m &= np.hypot(*deriv(lp(c["p"][k], fs, 6), fs)[:, [0, 2]].T) < vth
    m = np.convolve(~m, np.ones(2 * w + 1), "same") < .5
    d = np.diff(np.r_[0, m.astype(int), 0]); return [(a, b) for a, b in zip(np.where(d == 1)[0], np.where(d == -1)[0]) if b - a >= tmin * fs]

def shifts(c, S, th=0.02):
    """in-place weight shifts: both feet planted, pelvis travel along the ankle-to-ankle line of that stance"""
    fs, P, o = c["fs"], c["p"], []
    for s0, s1 in planted(c):
        p = {k: v[s0:s1] for k, v in P.items()}; mid = (p["anL"] + p["anR"]).mean(0) / 2; ax = (p["anL"] - p["anR"]).mean(0); ax[1] = 0; wd = np.linalg.norm(ax); ax = ax / wd; fw = np.cross(ax, [0, 1, 0])
        if wd < .08: continue
        L = {k: (p[v] - mid) @ ax for k, v in (("pelvis", "pelvis"), ("chest", "chestp"), ("head", "headc"))}; F = (p["pelvis"] - mid) @ fw
        Z = {k: S[k][s0:s1] for k in ("hip_line_tilt", "shoulder_line_tilt", "pelvis_yaw", "chest_rel_pelvis_roll")}
        kf = {q: np.arccos(np.clip(np.sum(unit(p["kn" + q] - p["hip" + q]) * unit(p["an" + q] - p["kn" + q]), 1), -1, 1)) for q in "LR"}
        x3 = lp(L["pelvis"], fs, 3); e = turning(lp(L["pelvis"], fs, 1), th)
        for i, j in zip([0] + e[:-1], e):
            if j - i < .25 * fs: continue
            # rest of the excursion can sit on a plateau: 10 % and 90 % levels are taken from the ends
            d = x3[j] - x3[i]
            if abs(d) < th: continue
            a, b = onset(x3, i, j, .1), onset(x3, i, j, .9); T = (b - a) / fs; i0, j0 = max(0, a - int(.2 * T * fs)), min(len(x3) - 1, b + int(.2 * T * fs)); sg = np.sign(d)
            g = lambda x: float(x[j0] - x[i0]); un = "R" if d > 0 else "L"; ld = "L" if d > 0 else "R"; v = deriv(x3, fs)[i:j + 1] * sg
            def lead(x):
                """ms by which x's velocity leads the pelvis's (cross-correlation over the shift, +-400 ms)"""
                w = int(.4 * fs); vp = deriv(x3, fs); vx = deriv(lp(x, fs, 3), fs); lo, hi = max(w, i0), min(len(vp) - w - 1, j0)
                if hi - lo < .3 * fs: return None
                r = [np.corrcoef(vp[lo:hi], vx[lo + q:hi + q])[0, 1] for q in range(-w, w + 1)]; k = int(np.argmax(r))
                return None if r[k] < .6 or k in (0, 2 * w) else -(k - w) / fs * 1000
            hold = 0.0
            for q in range(b, len(x3)):
                if abs(x3[q] - x3[j]) > .35 * abs(d): break
                hold = (q - b) / fs
            back = float(abs(d) - abs(x3[min(len(x3) - 1, j + int(1.5 * fs))] - x3[i])) / abs(d) if j + .5 * fs < len(x3) else None
            jk = deriv(x3, fs, 3)[i0:j0 + 1]; lean = np.arctan2(L["chest"] - L["pelvis"], p["chestp"][:, 1] - p["pelvis"][:, 1])
            grid = (np.arange(len(x3)) - a) / max(b - a, 1); y = np.interp(np.linspace(-.5, 1.5, 81), grid, (x3 - x3[i]) / d, left=np.nan, right=np.nan)
            o.append(dict(clip=c["id"], t=(s0 + a) / fs, size=float(abs(d)), to=ld, dur=T, hold=hold, settle_back=back, peak_speed=float(v.max()), peak_speed_ratio=float(v.max() * T / (abs(d) * .8)), peak_time=float((np.argmax(v) + i - a) / max(b - a, 1)),
                          stance=float(wd), from_frac=float(x3[i] * sg / wd + .5), to_frac=float(x3[j] * sg / wd + .5), forward=g(F), pelvis_drop_unloaded=float(sg * g(Z["hip_line_tilt"])), pelvis_drop=float(sg * g(p["hipL"][:, 1] - p["hipR"][:, 1])), height=g(p["pelvis"][:, 1]),
                          knee_unloaded=g(kf[un]), knee_loaded=g(kf[ld]), yaw=float(sg * g(Z["pelvis_yaw"])), shoulder_tilt=float(sg * g(Z["shoulder_line_tilt"])), chest_roll_rel=float(sg * g(Z["chest_rel_pelvis_roll"])), trunk_lean=float(sg * g(lean)),
                          head_travel=float(sg * g(L["head"]) / abs(d)), chest_travel=float(sg * g(L["chest"]) / abs(d)), lead_chest_ms=lead(L["chest"]), lead_head_ms=lead(L["head"]), jerk_peak=float(np.abs(jk).max()), jerk_rms=float(np.sqrt(np.mean(jk ** 2))), _y=y.tolist()))
    return o

def head_turns(c, S, on=8 / DEG, pk=20 / DEG, amin=5 / DEG):
    """yaw turns of the head in space: speed over `on` deg/s, peak over `pk`, amplitude over `amin`"""
    fs = c["fs"]; pl = planted(c, .5); y = lp(S["head_yaw"], fs, 6); v = deriv(y, fs); cy, py = lp(S["chest_yaw"], fs, 6), lp(S["pelvis_yaw"], fs, 6); o, i = [], 1; n = len(y)
    while i < n:
        if abs(v[i]) > on:
            j = i; s = np.sign(v[i])
            while j < n and (v[j] * s > on or (v[j:j + int(.15 * fs)] * s > on).any()): j += 1   # bridge dips under 0.15 s
            j = min(j, n - 1); A = y[j] - y[i]; k = min(n - 1, j + int(.3 * fs)); i1 = max(0, i - int(.1 * fs))
            if abs(A) > amin and np.abs(v[i:j]).max() > pk and i > 1 and j < n - 1:
                a, b = onset(y, i, j, .1), onset(y, i, j, .9); on_ = lambda x: next((q for q in range(i1, k) if abs(x[q] - x[i1]) > .1 * abs(A)), None)
                w = on_(cy)
                o.append(dict(clip=c["id"], planted=any(q0 <= i and k <= q1 for q0, q1 in pl), t=i / fs, end=j / fs, amp=abs(A), dur=(j - i) / fs, d1090=(b - a) / fs, peak=float(np.abs(v[i:j]).max()), chest_share=float((cy[k] - cy[i1]) / (y[k] - y[i1])) if abs(y[k] - y[i1]) > amin / 2 else None,
                              pelvis_share=float((py[k] - py[i1]) / (y[k] - y[i1])) if abs(y[k] - y[i1]) > amin / 2 else None, chest_lag_ms=None if w is None else (w - a) / fs * 1000,
                              pitch=float(S["head_pitch"][j] - S["head_pitch"][i]), roll=float((S["head_roll"][j] - S["head_roll"][i]) * np.sign(A)), jerk_peak=float(np.abs(deriv(lp(y, fs, 3), fs, 3)[i:j]).max())))
            i = j
        i += 1
    return o

def breaths(x, fs):
    """x rises on inspiration. Returns per-breath period, inspiratory fraction, depth, or None if no clear rhythm"""
    y = bp(det(x), fs, 0.1, 0.7); f, p = psd(y, fs); m = (f > .1) & (f < .6); f0 = f[m][np.argmax(p[m])]
    e = turning(lp(y, fs, 1), 0.7 * y.std()); e = e[1:-1]
    if len(e) < 7: return None
    if y[e[0]] > y[e[1]]: e = e[1:]
    lo, hi = np.array(e[0::2]), np.array(e[1::2]); n = min(len(lo) - 1, len(hi)); T = np.diff(lo)[:n] / fs; ti = (hi[:n] - lo[:n]) / fs; d = y[hi[:n]] - y[lo[:n]]
    return dict(rate_spectral=float(60 * f0), rate=float(60 / T.mean()), cv_period=float(T.std() / T.mean()), ti_frac=float(np.median(ti / T)), depth=float(np.median(d)), cv_depth=float(d.std() / d.mean()), T=T.tolist(), y=y)

# ---------------------------------------------------------------- main
CASUAL = {"40_10": 1, "40_11": 1, "137_28": 1, "140_06": 1, "140_07": 1, "141_20": 1, "111_28": 1, "113_21": 1, "77_02": 1, "137_41": 1, "137_19": 1, "18_08": 1, "19_08": 1}
SETTLE = "40_10 40_11 137_28 137_41 111_28 113_21 18_08 19_08".split()   # weight really settles on a leg; the rest sway without stopping (performed game idles)
DROP = ["141_20"]                                                       # dances about, not standing
STYLES = "Neutral ArmsBySide ArmsFolded ArmsBehindBack HandsInPockets Akimbo Proud Stiff LegsApart WideLegs Heavyset Depressed LookUp Followed CrowdAvoidance OnPhoneLeft OnPhoneRight Angry March Rushed".split()

def evstats(E, spec):
    return {"%s_%s" % (k, u) if u else k: agg([e[k] for e in E], s) for k, s, u in spec}

def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--root", required=True); ap.add_argument("--quick", action="store_true"); ap.add_argument("--no-plots", action="store_true"); A = ap.parse_args()
    mo = os.path.join(A.root, "assets/mocap"); D = os.path.join(mo, "derived"); PL = os.path.join(A.root, "renders/standing/mocap"); OUT = os.path.join(A.root, "scripts/anim/stand_stats.json")
    os.makedirs(D, exist_ok=True); os.makedirs(PL, exist_ok=True); J, K = {}, {}
    # quiet, full body
    fl = sorted(glob.glob(mo + "/duarte_balance/PDS*mkr.txt")); fl = fl[:16] if A.quick else fl; Q, SW, W30 = [], [], []
    for f in fl:
        c = load_duarte(f)
        if any(np.isnan(v).any() for v in c["p"].values()): print("nan", c["id"]); continue
        S = signals(c); Q.append((c, S)); SW.append(sway(S, c["fs"])); h = len(S["pelvis_ml"]) // 2
        W30 += [sway({k: v[s] for k, v in S.items()}, c["fs"]) for s in (slice(0, h), slice(h, None))]
    src = "duarte_balance: %d trials of %d young adults, 60 s, eyes open, told to stand still" % (len(Q), len({c["id"][:5] for c, _ in Q}))
    J["quiet_60s"] = pool(SW, src); J["quiet_30s"] = pool(W30, src + "; halves")
    fs = 100.0; spec = {}
    for k in Q[0][1]:
        P = np.array([psd(S[k][:6000], fs)[1] for _, S in Q if len(S[k]) >= 6000]); f = np.fft.rfftfreq(6000, 1 / fs); spec[k] = (f, np.median(P, 0)); J["quiet_60s"]["signals"][k]["spectrum_fit"] = fitspec(f, np.median(P, 0) * scale(k)[0] ** 2 + 1e-30)
    J["quiet_links"] = dict(source=src, what="b regressed on a; phase > 0 means b leads", **{n: pool_link([link(S[a], S[b], fs) for _, S in Q]) for n, a, b in
        (("head_vs_pelvis_ap", "pelvis_ap", "head_ap"), ("head_vs_pelvis_ml", "pelvis_ml", "head_ml"), ("chest_vs_pelvis_ap", "pelvis_ap", "chest_ap"), ("chest_vs_pelvis_ml", "pelvis_ml", "chest_ml"),
         ("chestpitch_vs_pelvis_ap", "pelvis_ap", "chest_rel_pelvis_pitch"), ("chestroll_vs_pelvisroll", "pelvis_roll", "chest_rel_pelvis_roll"), ("chestyaw_vs_pelvisyaw", "pelvis_yaw", "chest_rel_pelvis_yaw"),
         ("shoulderline_vs_hipline", "hip_line_tilt", "shoulder_line_tilt"), ("headpitch_vs_chestpitch", "chest_pitch", "head_pitch"))})
    J["quiet_links"]["rigid_pendulum_head_to_pelvis_ratio"] = agg([(c["p"]["headc"][:, 1].mean() - .08) / (c["p"]["pelvis"][:, 1].mean() - .08) for c, _ in Q])
    J["quiet_load"] = dict(source=src, share_on_left=agg([c["loadL"].mean() for c, _ in Q if "loadL" in c]), share_heavier_leg=agg([max(c["loadL"].mean(), 1 - c["loadL"].mean()) for c, _ in Q if "loadL" in c]), share_sd=agg([c["loadL"].std() for c, _ in Q if "loadL" in c]))
    # breathing from the same trials
    B, X = [], []
    for c, S in Q:
        p = c["p"]; dep = np.linalg.norm(p["PX"] - p["T7"], axis=1); r = breaths(dep, fs)
        if not r: continue
        y = r.pop("y"); q = lambda x: float(bp(det(x), fs, .1, .7) @ y / (y @ y)) * r["depth"]; coh = lambda x: float(np.corrcoef(bp(det(x), fs, .1, .7), y)[0, 1])
        r.update(shoulder_rise=q((p["shL"][:, 1] + p["shR"][:, 1]) / 2 - p["pelvis"][:, 1]), sternum_rise=q(p["IJ"][:, 1] - p["pelvis"][:, 1]), upper_depth=q(np.linalg.norm(p["IJ"] - p["C7"], axis=1)), c7_rise=q(p["C7"][:, 1] - p["pelvis"][:, 1]),
                 shoulder_width=q(np.linalg.norm(p["shL"] - p["shR"], axis=1)), chest_pitch=q(S["chest_rel_pelvis_pitch"]), pelvis_ap=q(S["pelvis_ap"]), head_ap=q(S["head_ap"]), head_vert=q(S["head_vert"]), corr_shoulder=coh((p["shL"][:, 1] + p["shR"][:, 1]) / 2 - p["pelvis"][:, 1])); B.append(r)
    J["breathing_chest"] = dict(source=src + "; depth = distance xiphoid to T7, others regressed on it, peak to peak per breath", n_with_rhythm=len(B),
        **evstats(B, [("rate", 1, "per_min"), ("rate_spectral", 1, "per_min"), ("cv_period", 1, ""), ("ti_frac", 1, "of_period"), ("depth", 1000, "mm"), ("cv_depth", 1, "")] + [(k, 1000, "mm") for k in ("shoulder_rise", "sternum_rise", "upper_depth", "c7_rise", "shoulder_width", "pelvis_ap", "head_ap", "head_vert")] + [("chest_pitch", DEG, "deg"), ("corr_shoulder", 1, "")]))
    H = []
    for f in sorted(glob.glob(mo + "/hagio_breath/breath/*QSt*.xls")):
        o = xls_numbers(f); cols = sorted({k[::2] for k in o}); X.append((os.path.basename(f), {c: np.array([o[k] for k in sorted(o) if k[::2] == c]) for c in cols}))
    for n, d in X:
        x = max(d.values(), key=len); r = breaths(x, len(x) / 30.0)          # 30 s trials, metres, navel to L4
        if r: r.pop("y"); H.append(dict(r, id=n))
    J["breathing_belly"] = dict(source="hagio_breath: %d quiet-standing trials of %d adults (30 s assumed per trial of 3000 samples), distance navel to L4" % (len(H), len({h["id"][:10] for h in H})),
        **evstats(H, [("rate", 1, "per_min"), ("rate_spectral", 1, "per_min"), ("cv_period", 1, ""), ("ti_frac", 1, "of_period"), ("depth", 1000, "mm"), ("cv_depth", 1, "")]))
    # unconstrained
    U = []
    for k in CASUAL:
        if k not in DROP: U.append(load_bvh(mo + "/cmu_stand/%s.bvh" % k, "cmu", CMU_UNIT, 2))
    cut = {l.split(",")[0]: l.split(",")[9:11] for l in open(mo + "/100style_idle/Frame_Cuts.csv").read().split("\n")[1:] if l}
    for k in STYLES: U.append(load_bvh(mo + "/100style_idle/%s_ID.bvh" % k, "xsens", .01, int(cut[k][0]), int(cut[k][1])))
    US = [signals(c) for c in U]; J["casual_clips"] = {}
    ev = dict(shift=[], turn=[], step=[])
    for c, S in zip(U, US):
        T = len(S["pelvis_ml"]) / c["fs"]; a, b, s = shifts(c, S), head_turns(c, S), steps(c); ev["shift"] += a; ev["turn"] += b; ev["step"] += [dict(e, clip=c["id"]) for e in s]; w = sway(S, c["fs"])
        r = lambda k: round(w[k]["rms"] * scale(k)[0], 2)
        J["casual_clips"][c["id"]] = dict(kind="weight settles" if c["id"] in SETTLE else "performed continuous sway or fidget" if not c["id"].endswith("_ID") else "one actor, styled idle", seconds=round(T, 1), stature_m=round(c["stature"], 2), shifts=len(a), head_turns=len(b), foot_moves=len(s), stance_width_mm=round(float(np.median(c["p"]["anL"][:, 0] - c["p"]["anR"][:, 0])) * 1000), **{k + "_rms_" + scale(k)[1]: r(k) for k in ("pelvis_ml", "pelvis_ap", "pelvis_vert", "head_ml", "head_ap", "pelvis_yaw", "pelvis_roll", "chest_rel_pelvis_yaw", "head_yaw")}, pelvis_ml_range_mm=round(w["pelvis_ml"]["range"] * 1000))
    good = set(SETTLE); SP = [("size", 1000, "mm"), ("dur", 1, "s_10_90"), ("hold", 1, "s_cut_short_by_steps_or_clip_end"), ("settle_back", 1, "fraction_returned_1p5s_later"), ("peak_speed", 1000, "mm_s"), ("peak_speed_ratio", 1, "times_mean_10_90_speed"), ("peak_time", 1, "of_10_90"), ("stance", 1000, "mm"),
        ("from_frac", 1, "of_stance_0_is_unloading_ankle"), ("to_frac", 1, "of_stance_1_is_loaded_ankle"), ("forward", 1000, "mm"), ("pelvis_drop_unloaded", DEG, "deg"), ("pelvis_drop", 1000, "mm_across_hips"), ("height", 1000, "mm"), ("knee_unloaded", DEG, "deg"), ("knee_loaded", DEG, "deg"), ("yaw", DEG, "deg_plus_turns_towards_loaded_side"),
        ("shoulder_tilt", DEG, "deg_plus_loaded_side_up"), ("chest_roll_rel", DEG, "deg_plus_loaded_side_up"), ("trunk_lean", DEG, "deg_plus_towards_loaded_side"), ("head_travel", 1, "of_pelvis"), ("chest_travel", 1, "of_pelvis"), ("lead_chest_ms", 1, "plus_leads_pelvis"), ("lead_head_ms", 1, "plus_leads_pelvis"), ("jerk_peak", 1, "m_s3_at_3hz"), ("jerk_rms", 1, "m_s3_at_3hz")]
    sec = lambda ids: sum((b - a) / c["fs"] for c in U if c["id"] in ids for a, b in planted(c)); tot = lambda ids: sum(len(c["p"]["pelvis"]) / c["fs"] for c in U if c["id"] in ids)
    for nm, ids in (("weight_shifts_settling", good), ("weight_shifts_performed_sway", {"140_06", "140_07", "77_02", "137_19"})):
        E = [e for e in ev["shift"] if e["clip"] in ids]; J[nm] = dict(source="cmu_stand " + " ".join(sorted(ids)), what="feet planted, pelvis travel >= 20 mm along the line between the ankles", n=len(E), planted_seconds=round(sec(ids)), per_planted_minute=round(60 * len(E) / sec(ids), 1), minimum_jerk_reference="a minimum-jerk move has peak_speed_ratio 1.19 and peak_time 0.5", **evstats(E, SP))
        if nm.endswith("settling"): O1 = [e for e in E if e["to_frac"] >= .8]; J["weight_shifts_onto_one_leg"] = dict(source=J[nm]["source"], what="the subset that ends with the pelvis at least 80 % of the way to the loaded ankle", n=len(O1), clips=sorted({e["clip"] for e in O1}), **evstats(O1, SP))
    hid = good | {"140_06", "77_02", "Followed_ID", "CrowdAvoidance_ID", "Depressed_ID"}; T = [e for e in ev["turn"] if e["clip"] in hid and e["amp"] < np.pi]; cl = [c["id"] for c in U]
    la, ld_, lv = np.log([e["amp"] * DEG for e in T]), np.array([e["dur"] for e in T]), np.log([e["peak"] * DEG for e in T]); pv = np.polyfit(la, lv, 1); pd_ = np.polyfit(np.exp(la), ld_, 1)
    H_ = [b["t"] - a["end"] for a, b in zip(T[:-1], T[1:]) if a["clip"] == b["clip"]]; dr, sdv = [], []
    for a, b in zip(T[:-1], T[1:]):
        if a["clip"] == b["clip"] and b["t"] - a["end"] > 1:
            i = cl.index(a["clip"]); y = lp(US[i]["head_yaw"], U[i]["fs"], 6)[int((a["end"] + .2) * U[i]["fs"]):int((b["t"] - .1) * U[i]["fs"])] * DEG
            dr.append(abs(np.polyfit(np.arange(len(y)) / U[i]["fs"], y, 1)[0])); sdv.append(np.std(signal.detrend(y)))
    J["head_turns"] = dict(source="head yaw in space, cmu_stand and 3 looking-about 100style idles: " + " ".join(sorted(hid)), n=len(T), seconds=round(tot(hid)), per_minute=round(60 * len(T) / tot(hid), 1), **evstats(T, [("amp", DEG, "deg"), ("dur", 1, "s"), ("d1090", 1, "s_10_90"), ("peak", DEG, "deg_s"), ("chest_share", 1, "of_head_turn"), ("pelvis_share", 1, "of_head_turn"), ("chest_lag_ms", 1, ""), ("jerk_peak", DEG, "deg_s3_at_3hz")]),
        feet_planted=dict(n=sum(e["planted"] for e in T), **evstats([e for e in T if e["planted"]], [("amp", DEG, "deg"), ("dur", 1, "s"), ("peak", DEG, "deg_s"), ("chest_lag_ms", 1, "")]),
            share_for_turns_over_15_deg=evstats([e for e in T if e["planted"] and e["amp"] * DEG > 15], [("chest_share", 1, ""), ("pelvis_share", 1, "")])),
        peak_speed_fit="peak deg/s = %.1f * amp_deg^%.2f" % (np.exp(pv[1]), pv[0]), duration_fit="duration s = %.2f + %.4f * amp_deg" % (pd_[1], pd_[0]), hold_s=agg(H_), hold_drift_deg_s=agg(dr), hold_wander_sd_deg=agg(sdv),
        by_amplitude={"%d-%d" % r: dict(n=len(q), dur_s=agg([e["dur"] for e in q]), peak_deg_s=agg([e["peak"] for e in q], DEG), chest_share=agg([e["chest_share"] for e in q])) for r in ((5, 15), (15, 30), (30, 60), (60, 180)) for q in [[e for e in T if r[0] <= e["amp"] * DEG < r[1]]]})
    F = [e for e in ev["step"] if e["clip"] in good]; small = [e for e in F if e["ankle_move"] < .15]
    J["foot_moves"] = dict(source="cmu_stand " + " ".join(sorted(good)), n=len(F), n_small=len(small), per_minute_small=round(60 * len(small) / tot(good), 1), small=evstats(small, [("ankle_move", 1000, "mm"), ("toe_move", 1000, "mm"), ("dur", 1, "s"), ("lift", 1000, "mm_ankle"), ("toe_lift", 1000, "mm")]), all=evstats(F, [("ankle_move", 1000, "mm"), ("dur", 1, "s"), ("lift", 1000, "mm_ankle")]))
    # hands: still styled idles (one actor) and the longest planted stretch of each settling clip
    still = [i for i, c in enumerate(U) if c["id"].endswith("_ID") and J["casual_clips"][c["id"]]["head_turns"] == 0 and J["casual_clips"][c["id"]]["foot_moves"] == 0]
    J["still_idle_one_actor"] = pool([sway(US[i], U[i]["fs"]) for i in still], "100style_idle, one actor, 7-19 s each: " + " ".join(U[i]["id"][:-3] for i in still))
    pz = []
    for c, S in zip(U, US):
        if c["id"] in good:
            a, b = max(planted(c), key=lambda q: q[1] - q[0])
            if (b - a) / c["fs"] > 4: pz.append(sway({k: v[a:b] for k, v in S.items()}, c["fs"]))
    J["casual_planted"] = pool(pz, "longest planted stretch over 4 s of each settling clip")
    # long head recordings
    OS, LONG = oslo(mo, D, A.quick, J)
    J["_x"] = dict(OS=OS); derived(D, J, Q, U, US, LONG)
    return dict(J=J, Q=Q, U=U, US=US, ev=ev, spec=spec, A=A, D=D, PL=PL, OUT=OUT, OS=OS, LONG=LONG, T=T, good=good)

def fill(x, fs, gap=0.25):
    """interpolate missing samples; None when more than 2 % is missing or a gap is over 1 s"""
    m = np.isnan(x[:, 0])
    if m.mean() > .02: return None
    if m.any():
        d = np.diff(np.r_[0, m.astype(int), 0]); L = np.where(d == -1)[0] - np.where(d == 1)[0]
        if L.max() > fs: return None
        i = np.arange(len(x)); x = np.stack([np.interp(i, i[~m], x[~m, k]) for k in range(3)], -1)
    return x

def readjust(H, fs, amin=0.012, w=5.0):
    """step-like changes of mean head position: difference of the means of the 5 s before and after a
    1 s guard, over amin and over 3 times the local sway SD; one event per 5 s. Returns size, 10-90 % time, profile"""
    h = lp(H[:, [0, 1]], fs, 2); n = len(h); k = int(w * fs); g = int(.5 * fs); cs = np.vstack([np.zeros(2), np.cumsum(h, 0)]); c2 = np.r_[0, np.cumsum((h ** 2).sum(1))]
    i = np.arange(k + g, n - k - g); a = (cs[i - g] - cs[i - g - k]) / k; b = (cs[i + g + k] - cs[i + g]) / k
    va = (c2[i - g] - c2[i - g - k]) / k - (a ** 2).sum(1); vb = (c2[i + g + k] - c2[i + g]) / k - (b ** 2).sum(1); d = np.linalg.norm(b - a, axis=1); sd = np.sqrt(np.maximum((va + vb) / 2, 1e-12)); q = np.where((d > amin) & (d > 3 * sd), d, 0); o = []
    while q.max() > 0:
        j = int(np.argmax(q)); u = (b[j] - a[j]) / d[j]; c = i[j]; m = int(4 * fs); z = (h[max(0, c - m):c + m] - a[j]) @ u / d[j]
        q[max(0, j - k):j + k] = 0; c0 = min(m, c)
        up = np.where(z >= .5)[0]; up = up[np.argmin(abs(up - c0))] if len(up) else c0
        x = up
        while x > 0 and z[x] > .1: x -= 1
        y = up
        while y < len(z) - 1 and z[y] < .9: y += 1
        if z[x] <= .1 and z[y] >= .9: o.append(dict(t=(c - c0 + x) / fs, size=float(d[j]), dur=(y - x) / fs, overshoot=float(max(z[y:y + int(2 * fs)].max() - 1, 0)), _y=np.interp(np.linspace(-.5, 1.5, 81), (np.arange(len(z)) - x) / max(y - x, 1), z, left=np.nan, right=np.nan).tolist()))
    return o

def surrogate(H, rng):
    """same power and cross spectrum, random phases: what pure sway of this person would look like"""
    X = np.fft.rfft(H - H.mean(0), axis=0); X *= np.exp(2j * np.pi * rng.random(len(X)))[:, None]; return np.fft.irfft(X, len(H), axis=0)

def oslo(mo, D, quick, J):
    """head-only and trunk recordings of 6-10 min"""
    cache = os.path.join(D, "_cache"); os.makedirs(cache, exist_ok=True); P = []
    for y in ("2012",) if quick else ("2012", "2018"):
        fn = cache + "/oslo_%s.npz" % y
        if not os.path.exists(fn):
            o = {}
            for f in sorted(glob.glob(mo + "/oslo_standstill/%s/*0001.tsv" % y) + glob.glob(mo + "/oslo_standstill/%s/nm*.tsv" % y)):
                M, fs = load_qtm(f)
                for k, x in M.items():
                    x = fill(x, fs)
                    if x is None or np.median(x[:, 2]) < 1.2: continue
                    if k.lower().startswith("st"): k = "static_" + k
                    o[os.path.basename(f)[:-4] + "/" + k] = lp(x, fs, 10)[::int(fs / 50)]
            np.savez_compressed(fn, **o)
        z = np.load(fn); P += [(y + "/" + k, z[k]) for k in z.files]
    fs = 50.0; people = [(k, x) for k, x in P if "static" not in k]; stat = [(k, x) for k, x in P if "static" in k]; R, AD, SPC = [], [], []; grow = {t: [] for t in (5, 10, 30, 60, 120, 300)}
    f0 = None; rng = np.random.default_rng(1); TH = (.012, .02, .03, .045); real, fake = {t: 0 for t in TH}, {t: 0 for t in TH}
    for k, x in people:
        h = x - x.mean(0); w, v = np.linalg.eigh(np.cov(h[:, :2].T)); u = v[:, 1]; H = np.stack([h[:, :2] @ u, h[:, :2] @ [-u[1], u[0]], h[:, 2]], -1); S = dict(head_major=H[:, 0], head_minor=H[:, 1], head_vert=H[:, 2])
        n = int(60 * fs); wn = [sway({a: b[i:i + n] for a, b in S.items()}, fs) for i in range(0, len(H) - n + 1, n)]
        s3 = np.linalg.norm(deriv(lp(H, fs, 5), fs), axis=1); e = readjust(H, fs); z = readjust(surrogate(H, rng), fs)
        for t in TH: real[t] += sum(q["size"] >= t for q in e); fake[t] += sum(q["size"] >= t for q in z)
        R.append(dict(id=k, whole=sway(S, fs), win=wn, speed=float(s3.mean()), n_adj=len(e), minutes=len(H) / fs / 60)); AD += [dict(q, id=k) for q in e]
        for t in grow:
            m = int(t * fs)
            if len(H) >= m: grow[t].append(np.median([np.sqrt(h[i:i + m, :2].var(0).sum()) for i in range(0, len(H) - m + 1, m)]))
        f0, a = signal.welch(H[:, 0], fs, "hann", int(200 * fs), detrend="linear"); SPC.append([a, signal.welch(H[:, 1], fs, "hann", int(200 * fs), detrend="linear")[1]])
    SPC = np.median(np.array(SPC), 0); mins = sum(r["minutes"] for r in R)
    med = {k: dict(rms_60s_mm=agg([np.median([w[k]["rms"] for w in r["win"]]) for r in R], 1000), rms_whole_mm=agg([r["whole"][k]["rms"] for r in R], 1000), range_60s_mm=agg([np.median([w[k]["range"] for w in r["win"]]) for r in R], 1000), range_whole_mm=agg([r["whole"][k]["range"] for r in R], 1000), speed_rms_mm_s=agg([r["whole"][k]["speed_rms"] for r in R], 1000),
           jerk_rms_3hz_mm_s3=agg([r["whole"][k]["jerk_rms"] for r in R], 1000), band_rms_mm={b: agg([r["whole"][k]["bands"][b] for r in R], 1000)["median"] for b in R[0]["whole"][k]["bands"]}) for k in ("head_major", "head_minor", "head_vert")}
    med["head_major"]["spectrum_fit"] = fitspec(f0, SPC[0] * 1e6, .01, 4); med["head_minor"]["spectrum_fit"] = fitspec(f0, SPC[1] * 1e6, .01, 4)
    J["long_still_head"] = dict(source="oslo_standstill 2012 and 2018: head marker of %d people told to stand as still as they can, %.0f person-minutes" % (len(R), mins), axes="major and minor horizontal axis of each person's own scatter; major is mostly fore-aft", signals=med,
        mean_3d_speed_mm_s=agg([r["speed"] for r in R], 1000), horizontal_rms_by_window_mm={"%d s" % t: agg(v, 1000) for t, v in grow.items()}, static_marker_noise=dict(n=len(stat), jerk_rms_3hz_mm_s3=agg([sway(dict(a=x[:, 0]), fs)["a"]["jerk_rms"] for _, x in stat], 1000), speed_rms_mm_s=agg([sway(dict(a=x[:, 0]), fs)["a"]["speed_rms"] for _, x in stat], 1000)))
    J["readjustments_when_told_still"] = dict(source=J["long_still_head"]["source"], what="step-like changes of mean head position >= 12 mm and > 3 local SD",
        reading="phase-randomised copies of the same recordings give as many or more: these are peaks of slow sway, not separate posture changes", test_against_pure_sway={"over %d mm" % round(t * 1000): dict(per_minute=round(real[t] / mins, 3), per_minute_in_phase_randomised_copy=round(fake[t] / mins, 3)) for t in TH}, large_ones_over_30_mm=evstats([e for e in AD if e["size"] >= .03], [("size", 1000, "mm_head"), ("dur", 1, "s_10_90"), ("overshoot", 1, "fraction")]), n=len(AD), per_minute=round(len(AD) / mins, 3), per_person_per_minute=agg([r["n_adj"] / r["minutes"] for r in R]), share_of_people_with_none=round(float(np.mean([r["n_adj"] == 0 for r in R])), 2), **evstats(AD, [("size", 1000, "mm_head"), ("dur", 1, "s_10_90"), ("overshoot", 1, "fraction")]))
    # Sverm: trunk markers, two people, 10 min each
    LONG, SV, LK = [], [], []; fs = 100.0
    for f in sorted(glob.glob(mo + "/oslo_standstill/sverm2011/sverm2011_1[2-5]_*.tsv")):
        h = open(f, encoding="utf8").readline().strip().split("\t"); X = table(f, 1)
        for p in ("s1", "s2"):
            M = {}
            for n in sorted({c[3:-2] for c in h if c.startswith(p + "_")}):
                x = X[:, [h.index("%s_%s_%s" % (p, n, a)) for a in "xyz"]] ; x = fill(gone(x) / 1000, fs)
                if x is not None: M[n] = x
            if not {"sacrum", "head", "c7", "lfoot", "rfoot"} <= set(M): continue
            l = M["lfoot"].mean(0) - M["rfoot"].mean(0); l[2] = 0; l = unit(l); fw = np.cross(l, [0, 0, 1.0]); B = np.stack([l, [0, 0, 1.0], fw], -1); o = (M["lfoot"] + M["rfoot"]).mean(0) / 2; M = {k: (v - o) @ B for k, v in M.items()}
            fr = "navle" if "navle" in M else "solar" if "solar" in M else "sternum"
            sgn = 1 if fr not in M or (M[fr] - M["sacrum"])[:, 2].mean() > 0 else -1
            S = {"%s_%s" % (a, b): M[m][:, i] for a, m in (("pelvis", "sacrum"), ("head", "head"), ("chest", "c7")) for b, i in (("ml", 0), ("vert", 1), ("ap", 2))}
            if "lsho" in M and "rsho" in M: d = M["lsho"] - M["rsho"]; S["shoulder_line_tilt"] = np.arctan2(d[:, 1], np.hypot(d[:, 0], d[:, 2])); S["chest_yaw"] = np.unwrap(np.arctan2(-d[:, 2], d[:, 0]))
            LONG.append(dict(id=os.path.basename(f)[:-4] + "_" + p, S=S, M=M, facing_ok=sgn == 1)); SV.append(sway(S, fs)); LK.append({a: link(S["pelvis_" + a], S["head_" + a], fs) for a in ("ap", "ml")})
    ks = set.intersection(*[set(x) for x in SV]); J["long_still_trunk"] = pool([{k: v for k, v in x.items() if k in ks} for x in SV], "oslo_standstill Sverm 2011 sessions 12-15, 2 people x 4 recordings of 10 min, sacrum, C7 and head markers")
    J["long_still_trunk"]["head_vs_pelvis"] = {a: pool_link([x[a] for x in LK]) for a in ("ap", "ml")}
    return dict(R=R, AD=AD, f=f0, SPC=SPC, people=people), LONG

def derived(D, J, Q, U, US, LONG):
    """30 Hz signals for comparison plots and possibly for driving motion"""
    def put(name, fs, S, src, lic, dt, extra):
        n = len(next(iter(S.values()))); t = np.arange(0, n / fs, 1 / 30); o = {}
        for k, x in S.items():
            x = np.asarray(x, float); y = lp(x, fs, 10); y = det(y) if dt else y - y.mean(0); y = np.stack([np.interp(t, np.arange(n) / fs, y[:, i]) for i in range(y.shape[1])], -1); o[k] = np.round(y, 6).tolist()
        json.dump(dict(id=name, source=src, license=lic, fps=30, seconds=round(n / fs, 2), frames=len(t), units="metres, radians", axes="X = his left, Y = up, Z = forward", processing=("linearly detrended" if dt else "mean removed") + ", low-pass 10 Hz", **extra, signals=o), open(os.path.join(D, name + ".json"), "w"))
    rv = lambda R: (Rot.from_matrix(R).mean().inv() * Rot.from_matrix(R)).as_rotvec()
    def body(c, S):
        o = dict(pelvis_pos=c["p"]["pelvis"], pelvis_rotvec=rv(c["Rp"]), chest_rel_pelvis_rotvec=rv(c["Rp"].transpose(0, 2, 1) @ c["Rc"]), head_rel_pelvis_rotvec=rv(c["Rp"].transpose(0, 2, 1) @ c["Rh"]), head_pos=c["p"]["headc"])
        if "loadL" in c: o["load_share_left"] = c["loadL"][:, None]
        if "haL" in c["p"]: o.update({"hand%s_pos_in_chest" % s: np.stack([S["hand%s_rel_chest_%s" % (s, a)] for a in ("ml", "vert", "ap")], -1) for s in "LR"}, ankleL_pos=c["p"]["anL"], ankleR_pos=c["p"]["anR"])
        return o
    sz = [rms(S["pelvis_ml"]) + rms(S["pelvis_ap"]) for _, S in Q]; od = np.argsort(sz); pick = [od[int(len(od) * q)] for q in (.2, .5, .5, .8)]; pick[2] = od[min(len(od) - 1, int(len(od) * .5) + 1)]
    note = "rotation vectors are relative to the clip's own mean orientation"
    for i in dict.fromkeys(pick): c, S = Q[i]; put("quiet_" + c["id"], c["fs"], body(c, S), "duarte_balance " + c["id"], "CC0 1.0", True, dict(rotations=note, task="told to stand still, eyes open"))
    for r in LONG:
        if "_13_" in r["id"] or "_12_" in r["id"]:
            S = r["S"]; o = {"%s_pos" % a: np.stack([S["%s_%s" % (a, b)] for b in ("ml", "vert", "ap")], -1) for a in ("pelvis", "chest", "head")}
            if "chest_yaw" in S: o["shoulder_line_yaw_tilt"] = np.stack([S["chest_yaw"], S["shoulder_line_tilt"]], -1)
            put("long10min_" + r["id"].split("2011_")[1], 100.0, o, "oslo_standstill " + r["id"], "CC BY 4.0, Jensenius & Bjerkestrand, fourMs Lab, University of Oslo", True, dict(task="told to stand still for 10 min; positions of the sacrum, C7 and head-top markers"))
    for c, S in zip(U, US):
        if c["id"] in ("113_21", "111_28", "18_08", "19_08", "137_41", "40_10", "137_28", "Neutral_ID", "HandsInPockets_ID"):
            s = c["id"].endswith("_ID"); put("casual_" + c["id"], c["fs"], body(c, S), ("100style_idle " if s else "cmu_stand ") + c["id"], "CC BY 4.0, The 100STYLE Dataset - Ian Mason" if s else "CMU mocap.cs.cmu.edu, free for all uses", False, dict(rotations=note, task="unconstrained, acted")) 

def finish(g):
    J, OUT = dict(g["J"]), g["OUT"]; J.pop("_x", None); J.pop("_events", None)
    here = os.path.dirname(OUT); lit = os.path.join(here, "literature.json"); des = os.path.join(here, "stand_design.json")
    head = dict(schema=1, status="full" if not g["A"].quick else "quick", written=time.strftime("%Y-%m-%d %H:%M:%S"), conventions=__doc__.split("Conventions:")[1].strip(), statistics="median, quartiles, 10th/90th percentile, min, max, n over windows, trials or events")
    if os.path.exists(des): head["design"] = json.load(open(des, encoding="utf8"))
    J = {**head, **J}
    if os.path.exists(lit): J["literature"] = json.load(open(lit, encoding="utf8"))["items"]
    json.dump(J, open(OUT, "w", encoding="utf8"), indent=1, ensure_ascii=False); print("wrote", OUT, os.path.getsize(OUT))
if __name__ == "__main__":
    g = main(); finish(g)
    if not g["A"].no_plots:
        import importlib.util
        sp = importlib.util.spec_from_file_location("plot_standing", os.path.join(os.path.dirname(os.path.abspath(__file__)), "plot_standing.py")); m = importlib.util.module_from_spec(sp); sp.loader.exec_module(m); m.plots(g, globals())
