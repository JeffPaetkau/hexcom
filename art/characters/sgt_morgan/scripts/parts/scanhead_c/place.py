"""Put the scan head in the hero shot: pose it on the reference's face, aim the eyes, give world millimetres.

  "$SGT_PYIMG" -I scripts/parts/scanhead/place.py      shape.npz, fit.npz -> cache/scanhead/placed.npz, placed.json
"""
import json, os, sys
import numpy as np
from scipy.optimize import least_squares
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ict, geom as G, fit as F

LOC = np.array([0.0, -4500.0, 600.0])
PITCH = np.radians(93.9)
EYE_DEPTH = -112.0                             # world y of his eyes: 20 mm further back than round 12, so the head rests over the body's own neck
RELAX = {}                                     # a last touch on the expression, by the model's own shapes
TENSE = {"browDown": .22, "eyeSquint": .20}     # a resting attention, as drawn: goes in after the camera is fitted, and blinks add to it (head_scan.face_keys)
LEAN = dict(chin=4.2, jaw=1.3, cheek=.6, neck=.045)      # model mm (x 1.196 = mm): the drawing is leaner than the pictures. Chin down, jaw corners and lower cheeks in; neck: share of its width
EXPR = 1.0                                     # how much of the drawing's own expression (less frown than R001's)


def world(cam, P):
    """OpenCV camera coordinates of the hero camera -> world mm."""
    c, s = np.cos(PITCH), np.sin(PITCH)
    R = np.array([[1, 0, 0], [0, c, -s], [0, s, c]])
    return (cam.cam(P) * [1, -1, -1]) @ R.T + LOC


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def lean(p, eye):
    """The drawing's longer chin and narrower jaw. p model mm, eye the point between the eyes; nothing above the mouth moves."""
    x, y, z = (p - eye * [1, 1, 0]).T                                    # depth from the model's own origin (nose 116, chin 111, jaw corners 62, ears 42)
    o = p.copy(); k = LEAN
    front = ss(34, 104, z)                                                 # the chin and what carries it; not the jaw corners, not the throat
    o[:, 1] -= k["chin"] * ss(-60, -94, y) * front * (1 - ss(-128, -175, y))
    side = ss(16, 44, np.abs(x)) * ss(18, 42, z)
    o[:, 0] -= np.sign(x) * side * (k["jaw"] * ss(-34, -66, y) * (1 - ss(-108, -140, y)) + k["cheek"] * np.exp(-((y + 48) / 16) ** 2 / 2))
    o[:, 0] -= x * k["neck"] * ss(-84, -112, y) * (1 - ss(20, 70, z) * (1 - ss(-108, -130, y)))
    return o


def soften(p, eye, reach=(3, 14), sigma=5.0, amount=.55):
    """The jaw's edge rounded into the neck, from the ear to the chin: within reach (model mm above, below) of the jaw line the skin goes to the
    mean of its surroundings, along its own normal only so that the maps stay where they are. Judge it in clay: under the stubble a hard edge hides."""
    from scipy.spatial import cKDTree
    jaw = p[ict.LM68[1:16]]; k = np.linspace(0, len(jaw) - 1, 400); jaw = np.stack([np.interp(k, np.arange(len(jaw)), jaw[:, c]) for c in range(3)], 1)
    d, j = cKDTree(jaw).query(p); under = p[:, 1] < jaw[j, 1]
    w = np.where(under, 1 - ss(reach[1] * .35, reach[1] * 1.35, d), 1 - ss(reach[0] * .3, reach[0] * 1.3, d)) * (np.abs(p[:, 0]) < 78) * ss(12, 34, np.abs(p[:, 0]))      # not the chin: it would be planed flat
    o = p.copy()
    for _ in range(2):
        t = cKDTree(o); hot = np.flatnonzero(w > .01); dd, n = t.query(o[hot], k=90); g = np.exp(-dd ** 2 / (2 * sigma ** 2)); g /= g.sum(1, keepdims=True)
        m = (o[n] * g[..., None]).sum(1); c = o[n] - m[:, None]; C = np.einsum("nk,nki,nkj->nij", g, c, c); nn = np.linalg.eigh(C)[1][:, :, 0]
        o[hot] += nn * (((m - o[hot]) * nn).sum(1) * w[hot] * amount)[:, None]
    return o


SEAM = 1.15                             # model mm the middle of the mouth comes down


def shut(p, eye, D):
    """Lips just touching, a little tension at the corners. The hero camera looks up from knee height, into a slit where the lower lip lies behind the upper.
    Nothing further than the lips' own surroundings moves: chin and jaw are what the scarf is fitted to."""
    names = [str(n) for n in D["expr_names"]]; L = p[ict.LM68]; o = p.copy(); f = slice(0, ict.EYE_L[0])
    mid = L[62] * .5 + L[66] * .5; near = np.exp(-(((p[f] - mid) / [26, 11, 24]) ** 2).sum(1) ** 2)
    for n in ("mouthPress_L", "mouthPress_R"):
        o[f] += .22 * near[:, None] * D["expr"][names.index(n)].astype(float)[f] * 10.0
    x = p[f, 0]; xs = np.array([L[k][0] for k in (60, 61, 62, 63, 64)]); up = np.array([L[k] for k in (60, 61, 62, 63, 64)]); lo = np.array([L[k] for k in (60, 67, 66, 65, 64)])
    at = lambda q, c: np.interp(x, xs, q[:, c])
    my, mz = (at(up, 1) + at(lo, 1)) / 2, (at(up, 2) + at(lo, 2)) / 2; in_x = ss(xs[0], xs[0] + 7, x) * ss(xs[-1], xs[-1] - 7, x)
    dy = p[f, 1] - my; low = dy < 0; w = in_x * np.exp(-(dy / np.where(low, 6.5, 4.0)) ** 2) * np.exp(-((p[f, 2] - mz) / 9) ** 2)
    o[f, 1] += w * np.where(low, 1.05, -.65); o[f, 2] += w * np.where(low, 1.3, -.4)
    o[f, 1] -= SEAM * near * np.exp(-((x - L[62][0]) / 13) ** 2)          # the drawn seam is nearly level: ours arched and read as a pout
    return o


def main():
    D = ict.load()
    S = np.load(os.path.join(ict.WORK, "shape.npz"))
    Z = np.load(os.path.join(ict.WORK, "fit.npz"))
    J = json.load(open(os.path.join(ict.WORK, "fit.json")))
    P = S["P"] + EXPR * (Z["Phero"] - Z["P"])
    D = ict.load(); names = [str(n) for n in D["expr_names"]]                  # three blind reviewers read him as scowling: brows up and apart, eyes a little open
    for n, k in RELAX.items():
        for s in ("_L", "_R"):
            P = P + k * D["expr"][names.index(n + s)].astype(float) * 10.0
    # everything the refinement did not carry follows the nearest skin (lashes, tears, occlusion shells)
    from scipy.spatial import cKDTree
    d = S["P"] - S["P0"]
    rest = np.arange(24591, len(P))
    t = cKDTree(S["P0"][:9409])
    dist, j = t.query(S["P0"][rest], k=6)
    w = 1 / np.maximum(dist, .2) ** 2
    P[rest] += (d[j] * w[..., None]).sum(1) / w.sum(1, keepdims=True)
    img = F.picture("hero")
    lm = G.landmarks(img)
    ids, ct, cb = Z["corr_ids"], Z["corr_t"], Z["corr_b"]
    q = np.einsum("nk,nkj->nj", cb, P[ct])
    c0 = G.Cam(**J["cams"]["hero"])
    f = 46 / 36 * 1672 * 5
    wt = np.array([.1 if i in F.TOP else .3 if i in F.OVAL else 1. for i in ids])

    def res(x):
        c = G.Cam(x[:3], x[3:6] * 100, f, c0.cx, c0.cy, 850, 850)
        r = (c.project(q)[0] - lm[ids]) / 4 * wt[:, None]
        return (r / np.sqrt(1 + (r ** 2).sum(1, keepdims=True) / 6)).ravel()

    s = least_squares(res, np.r_[c0.r, c0.t / 100], x_scale="jac")
    cam = G.Cam(s.x[:3], s.x[3:6] * 100, f, c0.cx, c0.cy, 850, 850)
    err = np.linalg.norm(cam.project(q)[0] - lm[ids], axis=1)
    info = {"landmark_median_px_x5": float(np.median(err)), "cam": cam.dump()}
    # gaze
    gaze = {}
    for name, rng, k in (("R", ict.EYE_R, 468), ("L", ict.EYE_L, 473)):
        a, b = rng
        scl = P[a:a + 770]
        A = np.c_[2 * scl, np.ones(len(scl))]
        back = scl[:, 2] < np.percentile(scl[:, 2], 60)
        o = np.linalg.lstsq(A[back], (scl[back] ** 2).sum(1), rcond=None)[0][:3]
        iris = P[a + 770:b]
        front = iris[iris[:, 2] > np.percentile(iris[:, 2], 40)].mean(0)

        def g(x):
            R = G.rodrigues([x[0], x[1], 0])
            return np.r_[(cam.project(((front - o) @ R.T + o)[None])[0][0] - lm[k]) / 3, x * .4]

        x = least_squares(g, [0, 0]).x
        gaze[name] = np.degrees(x)
        info["gaze_" + name] = np.degrees(x).round(2).tolist()
        info["ball_" + name] = o.round(2).tolist()
        info["residual_" + name] = g(x)[:2].round(2).tolist()
    m = .6 * gaze["R"] + .4 * gaze["L"]                              # one far point: both eyes turn alike; the near eye is read better
    ball = np.zeros((2, 3))
    for i, (name, rng) in enumerate((("R", ict.EYE_R), ("L", ict.EYE_L))):
        o = np.array(info["ball_" + name])
        v = np.radians(.5 * m + .5 * gaze[name]) if np.abs(gaze["R"] - gaze["L"]).max() < 12 else np.radians(m)
        R = G.rodrigues([v[0], v[1], 0])
        P[rng[0]:rng[1]] = (P[rng[0]:rng[1]] - o) @ R.T + o
        ball[i] = o
    names = [str(n) for n in D["expr_names"]]
    for n, k in TENSE.items():
        for s_ in ("_L", "_R"):
            P = P + k * D["expr"][names.index(n + s_)].astype(float) * 10.0
    P = np.concatenate([lean(P[:ict.EYE_L[0]], ball.mean(0)), P[ict.EYE_L[0]:]]); P[:11248] = soften(P[:11248], ball.mean(0))       # skin, mouth, teeth; eyes and what hangs on the lids stay
    P = shut(P, ball.mean(0), D)
    info["tense"] = TENSE
    # scale and distance look alike to a camera: take the distance of the body's own eyes, which sets the head's size
    k = (EYE_DEPTH - LOC[1]) / (world(cam, ball)[:, 1].mean() - LOC[1])
    place = lambda p: LOC + k * (world(cam, p) - LOC)
    Wd = place(P)
    info["scale"] = float(k)
    info["ball_world"] = place(ball).round(1).tolist()
    info["ball_distance_mm"] = float(np.linalg.norm(place(ball)[0] - place(ball)[1]))
    fwd = world(cam, np.array([[0, 0, 100.], [0, 0, 0], [0, 100, 0]]))
    a = fwd[0] - fwd[1]
    info["head_yaw_deg"] = float(np.degrees(np.arctan2(a[0], -a[1])))
    info["head_pitch_deg"] = float(np.degrees(np.arcsin(a[2] / np.linalg.norm(a))))
    np.savez(os.path.join(ict.WORK, "placed.npz"), P=P, W=Wd, iris_R=P[ict.EYE_R[0]:].mean(0))
    json.dump(info, open(os.path.join(ict.WORK, "placed.json"), "w"), indent=1)
    print(json.dumps({k: v for k, v in info.items() if k != "cam"}), "world bounds", Wd[:11248].min(0).round(), Wd[:11248].max(0).round())


if __name__ == "__main__":
    main()
    sys.stdout.flush(); os._exit(0)
