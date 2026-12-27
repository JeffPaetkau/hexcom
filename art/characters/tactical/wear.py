"""The one sheet of all clothing, and every man dressed.  $SGT_PYIMG -I wear.py [sheet] [men]

  sheet -> game/assets/soldiers/worn_{base,normal,orm}.webp: Morgan's own trousers, boots, gloves, vest, belt, knee pads and neckcloth with their own pictures,
           greyed so that either army's print and webbing colour them; and the jacket, combat shirt and T-shirt sewn by cut.py, tailor.py and hang.py
  men   -> <cache>/man_<outfit>.bin for make_soldiers.gd: the parts in gear.WEARS, his build, and how much of each part is kept near and far
"""
import json
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bake as K  # noqa: E402
import gear as G  # noqa: E402
import rig as R  # noqa: E402
from sdf import fbm  # noqa: E402
from shell import LO, STEP, grid, load, outward, samples  # noqa: E402
from wrap import SKINS, corners  # noqa: E402

PX = 1024
# column, row and size on a sheet of four by four; how it is coloured (its own leather and rubber; or what dyes it, how light, how much of its own contrast it keeps)
PARTS = {
    "carrier": ((0, 0, 2), (.5, 1.0, .9)), "sewn_jacket": ((2, 0, 2), None), "trousers": ((0, 2, 1), (1, 1.0, .75)), "belt": ((1, 2, 1), (.5, .92, .9)), "boots": ((2, 2, 1), "own"), "gloves": ((3, 2, 1), "own"),
    "neckcloth": ((0, 3, 1), (.5, 1.0, .75)), "sewn_shirt": ((1, 3, 1), None), "sewn_tee": ((2, 3, 1), None), "knees": ((3, 3, 1), "own"),
}
FROM = dict(knees="armour", neckcloth="shirt")
SHARES = .40, .11                                                           # of the triangles near by: what is left from eight metres, and from play height
GLOVES = 3400                                                               # they are too closely folded round the grip for a skin of their own, and are thinned as they are
KIT = 1.                                                                    # of what lowpoly.py left of helmets, heads and webbing


def part(name):
    """One of Morgan's own things: its surface, its own unfolding and frames."""
    h = load(FROM.get(name, name)); t = h["tri"]
    if name == "carrier": m = h["v"][t]; t = t[~((m[..., 1].min(1) > 1.53) & (m[..., 2].min(1) > .165) & (m[..., 0].max(1) < -.105))]      # the stub of his aerial: its stem is too thin to last, and the rest hung in the air
    if name == "neckcloth": m = h["v"][t]; t = t[(m[..., 1].min(1) > 1.525) & (np.hypot(m[..., 0], m[..., 2] + .02).max(1) < .150)]
    used = np.unique(t); to = np.full(len(h["v"]), -1); to[used] = np.arange(len(used)); h = {k: h[k][used] for k in ("v", "n", "uv", "w")} | {"tri": to[t]}
    low = dict(v=h["v"], tri=h["tri"], uv=h["uv"][h["tri"]], piece=np.zeros(len(t), int)); _, x, s = K.frames(low, False); n = h["n"][h["tri"]]; x = x - n * (x * n).sum(2, keepdims=True); x /= np.maximum(np.linalg.norm(x, axis=2, keepdims=True), 1e-9)
    if name == "knees":                                                         # all of a pad with its shin, cup and straps, while he is built; in the game with a bone of its own: padded()
        for a, b in (("ThighL", "ShinL"), ("ThighR", "ShinR")): h["w"][:, R.B[b]] += h["w"][:, R.B[a]]; h["w"][:, R.B[a]] = 0
    return low, (n, x, s), h["w"]


def sewn(name):
    """Something of the tailor's, thinned and unfolded by lowpoly.py."""
    low = dict(np.load(f"{R.CACHE}/low_{name[5:]}.npz")); fr = K.frames(low, False); W = np.zeros((len(low["v"]), 23), np.float32); P, w = [], []
    for k in K.DYE[name[5:]]: h = load(k); P.append(h["v"]); w.append(h["w"])
    d, k = cKDTree(np.concatenate(P)).query(low["v"], k=4); return low, fr, np.concatenate(w)[k].mean(1)


def own_picture(name, px, dye):
    """His own picture of it, greyed or dyed as bake.spread does with a surface, and where dust lies."""
    low, fr, _ = part(name); stem = f"{R.MORGAN}/morgan_{FROM.get(name, name)}_"; pic = [np.asarray(Image.open(stem + k + ".png").convert("RGB").resize((px, px), Image.LANCZOS), np.float32) / 255 for k in ("base", "normal", "orm")]
    owner, bary = K.raster(low["uv"].copy(), px); at = np.argwhere(owner >= 0); t = owner[at[:, 0], at[:, 1]]; bc = bary[at[:, 0], at[:, 1]][..., None]; p = (low["v"][low["tri"][t]] * bc).sum(1); f = low["v"][low["tri"][t]]; n = np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0]) * np.sign((outward(low["v"], low["tri"])[low["tri"].reshape(-1)] * fr[0].reshape(-1, 3)).sum()); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    lev, shade, keep = (0, 1, 1) if dye == "own" else dye; c, nm, o = pic; l = c.mean(2); m = np.median(l[at[:, 0], at[:, 1]])
    if lev == 1:                                                                # what lay in the shade of his own holsters is let out of it
        on = (owner >= 0).astype(np.float32); wide = ndimage.gaussian_filter(l * on, px * .02) / np.maximum(ndimage.gaussian_filter(on, px * .02), 1e-3); l = l * (m / np.maximum(wide, m * .2)) ** .75; near = ndimage.gaussian_filter(l * on, px * .006) / np.maximum(ndimage.gaussian_filter(on, px * .006), 1e-3); l = l * np.maximum(.80 * m / np.maximum(near, m * .15), 1) ** .85; o[..., 0] = .45 + .55 * o[..., 0]
    k = np.clip(l / m, .30 if lev < 1 else .40, 3) ** (.8 * keep); k = np.where(k > 1, 1 + (k - 1) * .5, k)
    C = np.zeros((px, px, 4), np.float32); C[..., :3] = (.5 * shade * k)[..., None]; C[..., 3] = lev; C[..., :3] = c * dict(boots=.66, knees=.74).get(name, .9) if dye == "own" else C[..., :3]; d = np.zeros((px, px), np.float32); d[at[:, 0], at[:, 1]] = K.dust(p, n); i = ndimage.distance_transform_edt(owner < 0, return_distances=False, return_indices=True); d = d[i[0], i[1]]
    O = np.concatenate([o, d[..., None]], 2); O[..., 0] = .25 + .75 * O[..., 0]; O[..., 3] *= .4 if dye == "own" else 1; O[..., 1] = np.maximum(O[..., 1], .80 if lev == 1 else .62); return C, nm, O


def skin(name):
    """A part under the one closed skin wrap.py and lowpoly.py gave it."""
    low = dict(np.load(f"{R.CACHE}/low_{name}.npz")); old, _, W = part(name); d, k = cKDTree(old["v"]).query(low["v"], k=4); w = 1 / (d + 1e-4); w = (W[k] * (w / w.sum(1, keepdims=True))[..., None]).sum(1); return low, K.frames(low, False), w


def laid(name, px, dye):
    """His own picture of it, laid on its skin: colour, dust and shade from the nearest thing that faces the same way, and every edge the skin has lost as relief."""
    C, N, O = own_picture(name, 2 * PX, dye); old, fr, W = part(name); h = corners(old, W, fr[0]); P, NN, uv, _, t = samples(h, .0008); S = 2 * PX; at = [(1 - uv[:, 1]) * S - .5, uv[:, 0] * S - .5]
    C, N, O = [np.stack([ndimage.map_coordinates(im[..., c], at, order=1, mode="nearest") for c in range(im.shape[2])], 1).astype(np.float32) for im in (C, N, O)]; N = N * 2 - 1; nw = (NN * np.maximum(N[:, 2:], .1) + K.pictured(h, t, uv, N)).astype(np.float32)
    low, (n, x, sg), _ = skin(name); owner, bary = K.raster(low["uv"].copy(), px); at = np.argwhere(owner >= 0); t = owner[at[:, 0], at[:, 1]]; bc = bary[at[:, 0], at[:, 1]][..., None]; p = (low["v"][low["tri"][t]] * bc).sum(1); n = (n[t] * bc).sum(1); x = (x[t] * bc).sum(1); b = np.cross(n, x) * sg[t, :1]
    un = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); tree = cKDTree(P); q = K.nearest(tree, NN, [P], p + un * .002, un)[0]; q = p + un * np.clip(((q - p) * un).sum(1), -.012, .008)[:, None]; c, w, o = K.nearest(tree, NN, [C, nw, O], q, un, soft=.0006)
    tn = np.stack([(w * x).sum(1), (w * b).sum(1), (w * n).sum(1)], 1); tn[:, 2] = np.maximum(tn[:, 2], .15 * np.linalg.norm(tn[:, :2], axis=1) + 1e-6); tn /= np.maximum(np.linalg.norm(tn, axis=1, keepdims=True), 1e-9); fill = ndimage.distance_transform_edt(owner < 0, return_distances=False, return_indices=True); out = []
    for v in (c, tn * .5 + .5, o): im = np.zeros((px, px, v.shape[1]), np.float32); im[at[:, 0], at[:, 1]] = v; out.append(im[fill[0], fill[1]])
    return out


def sheet():
    S = 4 * PX; C, N, O = np.zeros((S, S, 4), np.float32), np.zeros((S, S, 3), np.float32) + [.5, .5, 1], np.zeros((S, S, 4), np.float32); game = R.GAME
    for name, ((x, y, s), dye, *_) in PARTS.items():
        px = s * PX; at = np.s_[y * PX:y * PX + px, x * PX:x * PX + px]
        if dye: C[at], N[at], O[at] = (laid if name in SKINS else own_picture)(name, px, dye)
        else:
            K.SIZE, R.GAME, K.EXT = px, R.CACHE, ".png"; low = dict(np.load(f"{R.CACHE}/low_{name[5:]}.npz")); K.bake(name[5:], low, {}, K.frames(low, False))
            C[at], O[at], N[at] = [np.asarray(Image.open(f"{R.CACHE}/{name[5:]}_{k}.png"), np.float32) / 255 for k in ("base", "orm", "normal")]
        K.say("sheet", name)
    R.GAME = game
    for k, im in (("base", C), ("orm", O), ("normal", N)): Image.fromarray(np.clip(im * 255 + .5, 0, 255).astype(np.uint8)).save(f"{game}/worn_{k}.webp", quality=93, alpha_quality=92, exact=True, method=4)


def cloth_width(low, sel=None):
    """Metres of cloth to the width of its picture."""
    u, v = low["uv"], low["v"][low["tri"]]; u, v = (u, v) if sel is None else (u[sel], v[sel]); a, b = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]; return float(np.sqrt(np.linalg.norm(np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]), axis=1).sum() / np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum()))


PRINT = .60                                                                 # metres of cloth to the print


def seen(parts, have):
    """Which triangles of each part any light can reach when all are worn together: the inside of a boot, or his waistband under a jacket, need none of the budget."""
    _, out = grid([samples(dict(v=have[n][0]["v"], n=have[n][0]["v"], uv=have[n][0]["v"][:, :2], w=have[n][2], tri=have[n][0]["tri"]), .0025)[0] for n in parts], .010); far = ndimage.distance_transform_edt(~out) * STEP; keep = {}
    for n in parts:
        c = have[n][0]["v"][have[n][0]["tri"]]; m = c.mean(1); keep[n] = np.zeros(len(c), bool)
        for w in [(1, 1, 1), (8, 1, 1), (1, 8, 1), (1, 1, 8), (5, 5, 1), (1, 5, 5), (5, 1, 5)]:                    # any corner of it will do: they are large
            q = (c * (np.array(w) / sum(w))[None, :, None]).sum(1); d = far[tuple(np.round((q - LO) / STEP).astype(int).T)]; keep[n] |= (d < .0125) | (n in ("trousers", "gloves") or n[:5] == "sewn_") & (m[:, 1] < .92) & (d < .024)   # below the belt he bends, and shows more
    return keep


def life(low, W, name):
    """How a point moves by itself: how loosely it hangs, and how much cloth folds there when the left elbow, the right one or a knee is bent. The game's shader does the rest."""
    v = low["v"].astype(float); skin = np.load(f"{R.CACHE}/nude.npz")["v"]; off = cKDTree(skin).query(v)[0]; still = W[:, [R.B[n] for n in ("Neck", "Head", "HandL", "HandR", "FingersL", "FingersR", "ShinL", "ShinR", "FootL", "FootR", "ToesL", "ToesR")]].sum(1)
    y, trunk = v[:, 1], W[:, [R.B[n] for n in ("Pelvis", "Spine", "ThighL", "ThighR")]].sum(1); loose = np.clip((off - .055) / .08, 0, 1) if name in ("carrier", "belt", "kit") else 0 * y
    if name == "sewn_jacket": loose = .6 * np.clip((.985 - y) / .10, 0, 1) * trunk
    if name == "sewn_tee": loose = .4 * np.clip((1.02 - y) / .08, 0, 1) * trunk
    fold = np.zeros((len(v), 3))
    if name[:5] == "sewn_":
        for i, j in enumerate(("LowerArmL", "LowerArmR")): fold[:, i] = np.exp(-(np.linalg.norm(v - R.REST[R.B[j]], axis=1) / .11) ** 2)
    if name == "trousers":
        for j, r, k in (("ShinL", .14, 1), ("ShinR", .14, 1), ("ThighL", .16, .8), ("ThighR", .16, .8)): fold[:, 2] = np.maximum(fold[:, 2], k * np.exp(-(np.linalg.norm(v - R.REST[R.B[j]], axis=1) / r) ** 2))
    return np.c_[loose * np.clip(1 - still, 0, 1), fold].astype(np.float32)


def block(low, fr, W, alive, T, his, cell, surface, near, wide, shift):
    """Some triangles of one part as a mesh of its own: a row a vertex (place, normal, tangent, sheet, print, life), bones, weights, triangles."""
    n, x, sg = fr; was = outward(low["v"], low["tri"]); way = np.sign((was[low["tri"].reshape(-1)] * n.reshape(-1, 3)).sum()); vi = low["tri"][T].reshape(-1); uv = low["uv"][T].reshape(-1, 2); turn = n[T].reshape(-1, 3) + way * (outward(his, low["tri"]) - was)[vi] * .9; turn /= np.maximum(np.linalg.norm(turn, axis=1, keepdims=True), 1e-9)
    X, Y, S = cell; at = np.stack([(X + uv[:, 0] * S) / 4, (Y + S * (1 - uv[:, 1])) / 4], 1); row = np.concatenate([his[vi], turn, x[T].reshape(-1, 3), sg[T].reshape(-1, 1), at, uv * wide / PRINT + shift, alive[vi]], 1).astype(np.float32)
    _, first, inv = np.unique(np.round(row, 5), axis=0, return_index=True, return_inverse=True); row, vi = row[first], vi[first]; w = W[vi]; b = np.argsort(-w, axis=1)[:, :4]; w = np.take_along_axis(w, b, 1); w /= np.maximum(w.sum(1, keepdims=True), 1e-9)
    return dict(surface=surface, near=int(min(near, len(T))), far=int(min(near, len(T)) * SHARES[0]), least=int(min(near, len(T)) * SHARES[1]), vertices=len(row), triangles=len(T)), row.astype("<f4").tobytes() + b.astype("<i4").tobytes() + w.astype("<f4").tobytes() + inv.reshape(-1, 3)[:, ::-1 if way > 0 else 1].astype("<i4").tobytes()


def padded(W):
    """Knee pads hang on two bones that turn by half of what the knee does, as Morgan's do (SoldierBody.Knees): behind the 23 and the fingers' 30."""
    out = np.zeros((len(W), 55), np.float32); out[:, 53], out[:, 54] = W[:, R.B["ShinL"]], W[:, R.B["ShinR"]]; return out


def men():
    have = {n: (skin(n) if n in SKINS else part(n) if PARTS[n][1] else sewn(n)) for n in PARTS}; have = {n: (*x, cloth_width(x[0]), life(x[0], x[2], n)) for n, x in have.items()}; low = dict(np.load(f"{R.CACHE}/low_kit.npz")); pieces = G.kit(); fr = K.frames(low, False); names = [str(x) for x in low["names"]]; KW = np.zeros((len(low["v"]), 23), np.float32)
    for j, n in enumerate(names):
        if j: u = np.unique(low["tri"][low["piece"] == j]); KW[u] = pieces[n].weights(low["v"][u].astype(float))
    wide = cloth_width(low); alive = life(low, KW, "kit")
    sights = {}
    for man, (role, (parts, wears)) in enumerate(G.WEARS.items()):
        sight = sights.setdefault(tuple(parts), None) or seen(parts, have); sights[tuple(parts)] = sight; out = []; r = np.random.default_rng(100 + man)
        for n in parts:
            l, f, W, width, mine = have[n]; T = np.arange(len(l["tri"])); m = l["v"][l["tri"]].mean(1)
            side = (np.abs(m[:, 0]) > .115) & (m[:, 1] > 1.0) & (n == "sewn_shirt")     # his flank and armpit show between the vest's halves when he lifts an arm
            T = T[(sight[n] | side)[T]]
            his = K.built(l["v"], l["tri"], W, np.full(len(l["v"]), .0 if n in ("belt", "carrier", "knees", "gloves", "boots") else .6), 100 + man, n != "sewn_tee")
            out.append(block(l, f, padded(W) if n == "knees" else W, mine, T, his, PARTS[n][0], 0, GLOVES if n == "gloves" else len(T), width, r.random(2)))
        keep = np.zeros(len(low["tri"]), bool); covers = [(pieces[w].layer, pieces[w].covers) for w in wears if pieces[w].covers]
        for w in wears:
            mine = low["piece"] == names.index(w); under = np.zeros(len(low["v"]), bool); u = np.unique(low["tri"][mine])
            for layer, f in covers:
                if layer > pieces[w].layer: under[u] |= f(low["v"][u].astype(float))
            keep |= mine & ~under[low["tri"]].all(1)
        his = K.built(low["v"], low["tri"], KW, np.zeros(len(low["v"])), 100 + man, "sewn_tee" not in parts); shift = r.random(2)
        for j in np.unique(low["piece"][keep]): T = np.flatnonzero(keep & (low["piece"] == j)); out.append(block(low, fr, KW, alive, T, his, (0, 0, 4), 1, len(T) * KIT, wide, shift))
        with open(f"{R.CACHE}/man_{role}.bin", "wb") as f:
            h = json.dumps(dict(role=role, blocks=[o[0] for o in out])).encode(); f.write(len(h).to_bytes(4, "little") + h); [f.write(o[1]) for o in out]
        K.say(role, *[f"{k} {sum(o[0][k] for o in out)}" for k in ("near", "far", "least")])


if __name__ == "__main__":
    want = sys.argv[1:] or ["sheet", "men"]
    if "sheet" in want: sheet()
    if "men" in want: men()
