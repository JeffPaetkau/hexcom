"""How clothes and kit go with the 23 bones, and with eight more that stand half way between two of them.

A point hung on two bones is drawn towards the joint by as much as it is bent: hips and knees went hollow when a man knelt, and plates stood off them.
What two bones share goes to a bone that has turned by half of what the joint has, and stays as far out as it was (SoldierBody.Halves makes the same ones).
And whatever lies on cloth goes as the cloth under it does.
"""
import numpy as np
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
import rig as R

B = R.B; COUNT = 61                                                         # 23, the fingers' 30, and these
JOIN = (("Thigh", "Shin", 53), ("Pelvis", "Thigh", 55), ("UpperArm", "LowerArm", 57), ("Clavicle", "UpperArm", 59))
WAIST = dict(sewn_jacket=(1.045, .030, .10), sewn_shirt=(1.020, .035, .10), sewn_tee=(1.023, .032, .10), trousers=(1.015, .035, .10))     # middle of the belt over it, half its width, and how far from there it is let go


def soft(W):
    """Weights on the bones with what two of them share given to the one between."""
    O = np.zeros((len(W), COUNT), np.float32); O[:, :W.shape[1]] = W
    for a, b, k in JOIN:
        for i, s in enumerate("LR"):
            p, c = B[a] if a in B else B[a + s], B[b + s]; A = O[:, p] + (O[:, B["Chest"]] if a == "Clavicle" else 0); h = np.minimum(A, O[:, c]); part = np.where(A > 0, h / np.maximum(A, 1e-9), 0); O[:, p] *= 1 - part      # a shoulder lies between chest and arm
            if a == "Clavicle": O[:, B["Chest"]] *= 1 - part
            O[:, c] -= h; O[:, k + i] += 2 * h
    return O


def parted(W):
    """And back again, half to each: whoever asks which limb a point belongs to knows only the 23."""
    O = W.copy()
    for a, b, k in JOIN:
        for i, s in enumerate("LR"): h = O[:, k + i] / 2; O[:, B[a] if a in B else B[a + s]] += h; O[:, B[b + s]] += h; O[:, k + i] = 0
    return O


def turned(v, t):
    """The strip a tailor turns under at a hem, facing inwards: pressed to the body it came out through the cloth before it, a black hole below the belt."""
    c = v[t].astype(float); m = c.mean(1); n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); r = m * [1, 0, 1] - [0, 0, .01]; r /= np.maximum(np.linalg.norm(r, axis=1, keepdims=True), 1e-9); f = (n * r).sum(1); trunk = np.abs(m[:, 0]) < .24
    return trunk & (m[:, 1] < v[np.abs(v[:, 0]) < .2, 1].min() + .065) & (f * np.sign(np.median(f[trunk & (m[:, 1] < 1.3)])) < -.1)


def inside(name, v, W):
    """How far below the middle of the belt a point of our shirt or T-shirt is, 0 to 1: there it is tucked into the trousers."""
    arm = W[:, [B[n + s] for n in ("Clavicle", "UpperArm", "LowerArm", "Hand", "Fingers") for s in "LR"]].sum(1) > .02; return np.clip((WAIST[name][0] + .008 - v[:, 1]) / .016, 0, 1) * ~arm


def waistband(name, his):
    """The top of trousers under a shirt tucked into them, drawn in from the middle of the belt up: the large triangles of a shirt far off slope in through it."""
    k = np.clip((his[:, 1] - WAIST[name][0] - .004) / .02, 0, 1) * .03; o = his.astype(float); q = o[:, [0, 2]] - [0, .010]; r = np.linalg.norm(q, axis=1); o[:, [0, 2]] -= q * (k / np.maximum(r, .05))[:, None]; return o.astype(his.dtype)


def tucked_in(name, his, W, cloth, normal, level):
    """Our shirt: inside the trousers below the belt, outside them above it, so that one goes over into the other where the belt hides and holds both, however he stoops. Far off it is cut short there: its few large triangles cannot do both."""
    k = inside(name, his, W); o = his.astype(float); m = np.flatnonzero((k > 0) | (o[:, 1] < cloth[:, 1].max() + .01) & (np.hypot(o[:, 0], o[:, 2]) < .24) & (W[:, B["Pelvis"]] + W[:, B["Spine"]] > .5)); tree = cKDTree(cloth); u = k[m]; deep = -.004 if level else -.020
    if level: o[:, 1] = np.where(k > 0, np.maximum(o[:, 1], WAIST[name][0] - .014), o[:, 1])
    for _ in range(3): d, j = tree.query(o[m], k=8); q = np.exp(-(d - d[:, :1]) / .008); q /= q.sum(1, keepdims=True); n = (normal[j] * q[..., None]).sum(1); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); off = (((o[m][:, None] - cloth[j]) * normal[j]).sum(2) * q).sum(1); o[m] += n * (u * (np.minimum(off, deep) - off) + (1 - u) * (np.maximum(off, .008) - off))[:, None]
    return o.astype(his.dtype)


def waist(name, v, W):
    """Under a belt the cloth is held: it goes with the hips, as the belt does."""
    if name not in WAIST: return W
    at, half, far = WAIST[name]; y = v[:, 1]; k = np.clip(1 - (np.abs(y - at) - half) / np.where(y > at, far, far * .5), 0, 1); k = k * k * (3 - 2 * k); arm = W[:, [B[n + s] for n in ("UpperArm", "LowerArm", "Hand", "Fingers") for s in "LR"]].sum(1); k = (k * (1 - np.clip(arm * 3, 0, 1)))[:, None]
    O = W * (1 - k); O[:, B["Pelvis"]] += k[:, 0]; return O


def bloused(name, his, W):
    """Above a belt the cloth hangs over its edge: nowhere narrower than the belt is, or that stands round him like a hoop."""
    if name not in WAIST or name == "trousers": return his
    at, half, _ = WAIST[name]; c = np.array([0, .010]); q = his[:, [0, 2]] - c; r = np.linalg.norm(q, axis=1); a = np.arctan2(q[:, 0], -q[:, 1]); y = his[:, 1]; arm = W[:, [B[n + s] for n in ("Clavicle", "UpperArm", "LowerArm", "Hand", "Fingers") for s in "LR"]].sum(1) > .02
    ring = np.flatnonzero((np.abs(y - at) < half * .8) & ~arm); bins = np.linspace(-np.pi, np.pi, 49); wide = np.array([max([*r[ring][np.abs(np.angle(np.exp(1j * (a[ring] - b)))) < .16], 0]) for b in bins]); wide = np.interp(bins, bins[wide > 0], wide[wide > 0]) + .0035
    up = (y - at - half * .8) / .09; k = np.clip(up * 6, 0, 1) * np.clip(1 - up, 0, 1) ** .7 * ~arm; to = np.interp(a, bins, wide) * (1 - .012 * (1 + np.sin(a * 11 + 3 * np.sin(a * 2)))); grow = k * np.maximum(to - r, 0); o = his.copy(); o[:, [0, 2]] += (q / np.maximum(r, 1e-6)[:, None] * grow[:, None]).astype(o.dtype); return o


def slim(his):
    """The guards about the hips, coat and trousers alike: two layers and two belts made a pear of him from behind."""
    y = his[:, 1]; k = np.clip((y - .70) / .18, 0, 1) * np.clip((1.055 - y) / .07, 0, 1); k = k * k * (3 - 2 * k); return (his * np.stack([1 - .085 * k, 1 + 0 * k, 1 - .03 * k], 1)).astype(his.dtype)


def tucked(his, out):
    """The jacket's own collar is pressed down to a slope up to the coat's, and goes in under it. `out`: how far outside that collar a place is."""
    d = out(his); his = np.c_[his[:, 0], np.where(d < .060, np.minimum(his[:, 1], 1.584 + .55 * np.clip(d - .010, 0, 1)), his[:, 1]), his[:, 2]].astype(his.dtype); k = np.clip((his[:, 1] - 1.482) / .012, 0, 1) * np.clip((.022 - d) / .010, 0, 1); q = (his - [0, 0, -.02]) * [1, 0, 1]; o = his - q / np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-6) * (k * np.maximum(d + .0085, 0))[:, None]; return o.astype(his.dtype)


class Cloth:
    """What a piece of kit lies on: points of some garments and how they go."""
    def __init__(self, *parts): self.v = np.concatenate([p[0] for p in parts]).astype(float); self.W = np.concatenate([p[1] for p in parts]); self.tree = cKDTree(self.v)

    def under(self, p, near=12, reach=.02):
        d, i = self.tree.query(p, k=near); q = np.exp(-(d - d[:, :1]) / reach); return (self.W[i] * (q / q.sum(1, keepdims=True))[..., None]).sum(1)


def surface(v, t):
    """A cloth as places close enough together to lie on, with the way each faces outwards."""
    p = v[t]; n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); w = np.array([(1, 1, 1), (4, 1, 1), (1, 4, 1), (1, 1, 4), (1, 1, 0), (0, 1, 1), (1, 0, 1)], float); w /= w.sum(1, keepdims=True)
    out = np.sign((v[t[:, 0]] * np.cross(v[t[:, 1]], v[t[:, 2]])).sum()); return np.einsum("kc,tcd->tkd", w, p).reshape(-1, 3), np.repeat(n * out, len(w), 0)


def pressed(p, cloth, normal, deep=.0070):
    """Straps drawn tight: their middle no farther than `deep` from the cloth of this man. They were cut round the jacket before it was his."""
    d, i = cKDTree(p).query(p, k=min(24, len(p))); side = np.exp(-(d / .014) ** 2); side /= side.sum(1, keepdims=True); tree = cKDTree(cloth)
    for _ in range(3):
        d, j = tree.query(p, k=10); q = np.exp(-(d - d[:, :1]) / .006); q /= q.sum(1, keepdims=True); n = (normal[j] * q[..., None]).sum(1); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        off = (((p[:, None] - cloth[j]) * normal[j]).sum(2) * q).sum(1); p = p - n * np.clip((off[i] * side).sum(1) - deep, 0, .030)[:, None]
    return p


def capped(p, W, cloth, normal):
    """The cups on his knees set back until their rims press a centimetre into the cloth: it draws in as the knee bends, and they would hover over it."""
    o = p.copy()
    for b in (JOIN[0][2], JOIN[0][2] + 1):
        m = np.flatnonzero(W[:, b] > .99)
        if len(m): _, j = cKDTree(cloth).query(p[m]); o[m, 2] += np.clip(np.percentile(((p[m] - cloth[j]) * normal[j]).sum(1), 20) + .012, -.010, .030)
    return o


def rounded(his):
    """Trousers in front of the knee, in a ball about the joint and not a box: bent, its corners swung out through the pad that lies there."""
    o = his.astype(float)
    for s in "LR":
        c = R.REST[B["Shin" + s]]; q = o - c; r = np.hypot(q[:, 1], q[:, 2]); k = np.clip((.125 - np.abs(q[:, 1])) / .06, 0, 1) * np.clip((-.005 - q[:, 2]) / .03, 0, 1) * (np.abs(q[:, 0]) < .125); k = k * k * (3 - 2 * k); o[:, 1:] -= q[:, 1:] * (k * np.maximum(1 - .086 / np.maximum(r, 1e-6), 0) * .9)[:, None]
    return o.astype(his.dtype)


def below(v, W):
    """Under the knee the front of a trouser leg soon goes with the shin: on the joint's own bone it hung down from a knee on the ground."""
    O = W.copy()
    for i, s in enumerate("LR"): q = v - R.REST[B["Shin" + s]]; k = .5 * np.clip((-q[:, 1] - .035) / .05, 0, 1) * np.clip((-.01 - q[:, 2]) / .03, 0, 1); h = O[:, JOIN[0][2] + i] * k; O[:, JOIN[0][2] + i] -= h; O[:, B["Shin" + s]] += h
    return O


def things(v, t):
    """Which loose thing of a piece each point belongs to."""
    one = np.unique(np.round(v, 5), axis=0, return_inverse=True)[1].reshape(-1); a = one[t]; n = one.max() + 1
    return connected_components(coo_matrix((np.ones(len(a) * 2), (np.r_[a[:, 0], a[:, 1]], np.r_[a[:, 1], a[:, 2]])), (n, n)), False)[1][one]


def seated(v, t, cloth, hard):
    """`hard`: every loose thing goes as one, as the cloth under the whole of it does, and a cup on a knee with the bone half way round that knee; otherwise as the cloth under it, like a strap, whose two edges go together."""
    o = cloth.under(v)
    if hard is None: d, i = cKDTree(v).query(v, k=min(48, len(v))); q = np.exp(-(d / .016) ** 2); return (o[i] * (q / q.sum(1, keepdims=True))[..., None]).sum(1)
    which = things(v, t)
    for k in np.unique(which):
        m = (which == k) & hard
        if not m.any(): continue
        o[m] = o[m].mean(0); c = v[m].mean(0)
        for i, s in enumerate("LR"):
            if np.linalg.norm((c - R.REST[B["Shin" + s]])[:2]) < .05 and c[2] < -.04 and np.ptp(v[m][:, 1]) < .22: o[m] = 0; o[m, JOIN[0][2] + i] = 1
    return o / np.maximum(o.sum(1, keepdims=True), 1e-9)


def skirted(v, cloth, way):
    """The guards' coat: as the trousers under it; what hangs behind keeps rather to the hips, and its top to the belt."""
    o = cloth.under(v, 90, .018); back = .55 * np.clip((np.abs(way) - 1.50) / .50, 0, 1); o *= 1 - back[:, None]; o[:, B["Pelvis"]] += back; k = np.clip((1.045 - v[:, 1]) / .05, 0, 1); o *= k[:, None]; o[:, B["Pelvis"]] += 1 - k; return o
