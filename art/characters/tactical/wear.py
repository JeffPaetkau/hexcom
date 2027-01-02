"""The one sheet of all clothing, and every man dressed.  $SGT_PYIMG -I wear.py [sheet] [kits] [men]

  sheet -> game/assets/soldiers/worn_{base,normal,orm}.webp: Morgan's own trousers, boots, gloves, vest, belt, knee pads and neckcloth with their own pictures,
           greyed so that either army's print and webbing colour them; and the jacket, combat shirt and T-shirt sewn by cut.py, tailor.py and hang.py
  kits  -> the coarser levels of helmets, heads and webbing, below what bake.py wrote into kit_*.webp
  men   -> <cache>/man_<outfit>.bin for make_soldiers.gd: the parts in gear.WEARS, his build, at three levels of detail
"""
import hashlib
import json
import os
import shutil
import sys

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bake as K  # noqa: E402
import gear as G  # noqa: E402
import joints as J  # noqa: E402
import rig as R  # noqa: E402
from sdf import fbm, noise  # noqa: E402
from shell import LO, STEP, grid, load, outward, samples  # noqa: E402
from wrap import SKINS, corners  # noqa: E402

PX = 1024
# column, row and size on a sheet of four by four; how it is coloured (its own leather and rubber; or what dyes it, how light, how much of its own contrast it keeps)
PARTS = {
    "carrier": ((0, 0, 2), (.5, 1.0, .9)), "sewn_jacket": ((2, 0, 2), None), "trousers": ((0, 2, 1), (1, 1.0, .75)), "belt": ((1, 2, 1), (.5, .92, .9)), "boots": ((2, 2, 1), "own"), "gloves": ((3, 2, 1), "own"),
    "neckcloth": ((0, 3, 1), (.5, 1.0, .30)), "sewn_shirt": ((1, 3, 1), None), "sewn_tee": ((2, 3, 1), None), "knees": ((3, 3, 1), "own"),
}
# The two coarser levels, each thinned and unfolded for itself so that no seam holds it back: column, row and size of their tiles, in rows of their own below the others.
FAR = {(n, 1): (i * .5, 4, .5) for i, n in enumerate(("carrier", "sewn_jacket", "trousers", "belt", "boots", "gloves", "sewn_shirt", "sewn_tee"))} | {(n, 1): (i * .5, 4.5, .5) for i, n in enumerate(("neckcloth", "knees"))} | {
    (n, 2): (1 + i * .25, 4.5, .25) for i, n in enumerate(PARTS)}
KITS = {0: (0, 0, 4), 1: (0, 4, 1), 2: (1, 4, .5)}                          # and of the kit's sheet
WIDE, HIGH = 4, 5
FROM = dict(knees="armour", neckcloth="shirt")
GLOVES = 10000                                                               # they are too closely folded round the grip for a skin of their own, and are thinned as they are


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


def suffix(level): return f"_{level}" if level else ""


def sewn(name, level=0):
    """Something of the tailor's, thinned and unfolded by lowpoly.py."""
    low = dict(np.load(f"{R.CACHE}/low_{name[5:]}{suffix(level)}.npz")); fr = K.frames(low, False); W = np.zeros((len(low["v"]), 23), np.float32); P, w = [], []
    for k in K.DYE[name[5:]]: h = load(k); P.append(h["v"]); w.append(h["w"])
    d, k = cKDTree(np.concatenate(P)).query(low["v"], k=4); keep = ~J.turned(low["v"], low["tri"]); low = {n: x[keep] if n in ("tri", "uv", "piece") else x for n, x in low.items()}; return low, tuple(x[keep] for x in fr), np.concatenate(w)[k].mean(1)


V3 = np.array((.150, .142, .128), np.float32)                                  # the gloves, brought together


def own_picture(name, px, dye):
    """His own picture of it, greyed or dyed as bake.spread does with a surface, and where dust lies."""
    low, fr, _ = part(name); stem = f"{R.MORGAN}/morgan_{FROM.get(name, name)}_"; pic = [np.asarray(Image.open(stem + k + ".png").convert("RGB").resize((px, px), Image.LANCZOS), np.float32) / 255 for k in ("base", "normal", "orm")]
    owner, bary = K.raster(low["uv"].copy(), px); at = np.argwhere(owner >= 0); t = owner[at[:, 0], at[:, 1]]; bc = bary[at[:, 0], at[:, 1]][..., None]; p = (low["v"][low["tri"][t]] * bc).sum(1); f = low["v"][low["tri"][t]]; n = np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0]) * np.sign((outward(low["v"], low["tri"])[low["tri"].reshape(-1)] * fr[0].reshape(-1, 3)).sum()); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    lev, shade, keep = (0, 1, 1) if dye == "own" else dye; c, nm, o = pic; l = c.mean(2); m = np.median(l[at[:, 0], at[:, 1]])
    if name == "gloves":                                                        # leather and knit, one colour each: dust in clouds makes plates and bones of his fingers
        on = (owner >= 0).astype(np.float32)[..., None]; wide = ndimage.gaussian_filter(c * on, (px * .012, px * .012, 0)) / np.maximum(ndimage.gaussian_filter(on, (px * .012, px * .012, 0)), 1e-3); c = np.clip((wide * .55 + V3 * .45) * (1 + (c / np.maximum(wide, 1e-3) - 1) * .38), 0, 1)
    if lev == 1:                                                                # what lay in the shade of his own holsters is let out of it
        on = (owner >= 0).astype(np.float32); wide = ndimage.gaussian_filter(l * on, px * .02) / np.maximum(ndimage.gaussian_filter(on, px * .02), 1e-3); l = l * (m / np.maximum(wide, m * .2)) ** .75; near = ndimage.gaussian_filter(l * on, px * .006) / np.maximum(ndimage.gaussian_filter(on, px * .006), 1e-3); l = l * np.maximum(.80 * m / np.maximum(near, m * .15), 1) ** .85; o[..., 0] = .45 + .55 * o[..., 0]
    k = np.clip(l / m, .30 if lev < 1 else .40, 3) ** (.8 * keep); k = np.where(k > 1, 1 + (k - 1) * .5, k)
    C = np.zeros((px, px, 4), np.float32); C[..., :3] = (.5 * shade * k)[..., None]; C[..., 3] = lev; C[..., :3] = c * dict(boots=.66, knees=.74).get(name, .9) if dye == "own" else C[..., :3]; d = np.zeros((px, px), np.float32); d[at[:, 0], at[:, 1]] = K.dust(p, n); i = ndimage.distance_transform_edt(owner < 0, return_distances=False, return_indices=True); d = d[i[0], i[1]]
    O = np.concatenate([o, d[..., None]], 2); O[..., 0] = .25 + .75 * O[..., 0]; O[..., 3] *= .4 if dye == "own" else 1; O[..., 1] = np.maximum(O[..., 1], .80 if lev == 1 or name == "gloves" else .62); return C, nm, O


def skin(name, level=0):
    """A part under the one closed skin wrap.py and lowpoly.py gave it."""
    low = dict(np.load(f"{R.CACHE}/low_{name}{suffix(level)}.npz")); old, _, W = part(name); d, k = cKDTree(old["v"]).query(low["v"], k=4); w = 1 / (d + 1e-4); w = (W[k] * (w / w.sum(1, keepdims=True))[..., None]).sum(1); return low, K.frames(low, False), w


def lengths(low):
    """Which loose piece of the whole each triangle belongs to."""
    one = np.unique(np.round(low["v"], 5), axis=0, return_inverse=True)[1].reshape(-1)[low["tri"]]; n = one.max() + 1; return connected_components(coo_matrix((np.ones(len(one) * 2), (np.r_[one[:, 0], one[:, 1]], np.r_[one[:, 1], one[:, 2]])), (n, n)), False)[1][one[:, 0]]


def laid(name, dye, *tiles):
    """His own picture of it, laid on its skin: colour, dust and shade from the nearest thing that faces the same way, and every edge the skin has lost as relief."""
    C, N, O = own_picture(name, 2 * PX, dye); old, fr, W = part(name); h = corners(old, W, fr[0]); P, NN, uv, _, t = samples(h, .0008); S = 2 * PX; web = name in ("carrier", "belt"); length = lengths(old)[t]; at = [(1 - uv[:, 1]) * S - .5, uv[:, 0] * S - .5]
    C, N, O = [np.stack([ndimage.map_coordinates(im[..., c], at, order=1, mode="nearest") for c in range(im.shape[2])], 1).astype(np.float32) for im in (C, N, O)]; N = N * 2 - 1; nw = (NN * np.maximum(N[:, 2:], .1) + K.pictured(h, t, uv, N)).astype(np.float32)
    if web:                                                                     # every length of tape has faded and worn in its own way
        r = np.random.default_rng(3); n = length.max() + 1; fade = np.clip(r.normal(1, .13, n), .72, 1.32); C[:, :3] *= fade[length, None] * (1 + .10 * fbm(P, .06) + .06 * noise(P, .0022))[:, None]; O[:, 1] = np.clip(O[:, 1] + r.normal(0, .05, n)[length], .6, 1)
        nw = nw + .10 * np.stack([noise(P + j, .0018) for j in (.1, .2, .3)], 1)
    tree = cKDTree(P)
    for level, px in tiles:
        low, (n, x, sg), _ = skin(name, level); owner, bary = K.raster(low["uv"].copy(), px); at = np.argwhere(owner >= 0); t = owner[at[:, 0], at[:, 1]]; bc = bary[at[:, 0], at[:, 1]][..., None]; p = (low["v"][low["tri"][t]] * bc).sum(1); n = (n[t] * bc).sum(1); x = (x[t] * bc).sum(1); b = np.cross(n, x) * sg[t, :1]
        un = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); q = K.nearest(tree, NN, [P], p + un * .002, un)[0]; q = p + un * np.clip(((q - p) * un).sum(1), -.012, .008)[:, None]; c, w, o, at_ = K.nearest(tree, NN, [C, nw, O, P], q, un, soft=.004 if name == "neckcloth" else .0006)
        if web:                                                                 # a gap is dark, a groove is not; an edge stands out, and is rubbed pale
            deep = np.clip(((p - at_) * un).sum(1) - .0012, 0, .008) / .005; w = w + 1.1 * (w - un * (w * un).sum(1, keepdims=True)); o[:, 0] = np.clip(1.25 * o[:, 0] - .05, 0, 1) * np.exp(-1.3 * deep); c[:, :3] *= np.exp(-1.0 * deep)[:, None]
        steep = .15
        if name == "neckcloth": w = w * np.where((w * un).sum(1, keepdims=True) < 0, -1, 1); steep = 2.6                     # one layer of cloth, and half of it was drawn inside out: with its folds as steep as his, low sun made a zebra of it
        tn = np.stack([(w * x).sum(1), (w * b).sum(1), (w * n).sum(1)], 1); tn[:, :2] *= .38 if name == "neckcloth" else 1; tn[:, 2] = np.maximum(tn[:, 2], steep * np.linalg.norm(tn[:, :2], axis=1) + 1e-6); tn /= np.maximum(np.linalg.norm(tn, axis=1, keepdims=True), 1e-9); fill = ndimage.distance_transform_edt(owner < 0, return_distances=False, return_indices=True); out = []
        if web and level == 0:
            im = np.zeros((px, px, 2), np.float32); im[at[:, 0], at[:, 1]] = tn[:, :2] / np.maximum(tn[:, 2:], .3); im = im[fill[0], fill[1]]; im = ndimage.gaussian_filter(im, (1.2, 1.2, 0)); bent = np.gradient(im[..., 0], axis=1) - np.gradient(im[..., 1], axis=0); inside = ndimage.binary_erosion(owner >= 0, iterations=3)
            bent = np.where(inside, bent, 0)[at[:, 0], at[:, 1]]; s_ = max(np.percentile(np.abs(bent), 97), 1e-6); c[:, :3] *= (1 + .38 * np.clip(bent / s_, 0, 1) - .40 * np.clip(-bent / s_, 0, 1))[:, None]
        for v in (c, tn * .5 + .5, o): im = np.zeros((px, px, v.shape[1]), np.float32); im[at[:, 0], at[:, 1]] = v; out.append(im[fill[0], fill[1]])
        yield level, out


def sheet():
    S = PX * WIDE, PX * HIGH; C, N, O = np.zeros((S[1], S[0], 4), np.float32), np.zeros((S[1], S[0], 3), np.float32) + [.5, .5, 1], np.zeros((S[1], S[0], 4), np.float32); game = R.GAME

    def put(cell, tile):
        x, y, s = [int(v * PX) for v in cell]; at = np.s_[y:y + s, x:x + s]; C[at], N[at], O[at] = tile
    for name, (cell, dye) in PARTS.items():
        tiles = {0: cell, 1: FAR[name, 1], 2: FAR[name, 2]}
        if dye:
            if name not in SKINS or name == "gloves": put(tiles.pop(0), own_picture(name, cell[2] * PX, dye))
            for level, tile in laid(name, dye, *[(k, int(c[2] * PX)) for k, c in tiles.items()]): put(tiles[level], tile)
        else:
            for level, c in tiles.items():
                K.SIZE, R.GAME, K.EXT = int(c[2] * PX), R.CACHE, ".png"; low = dict(np.load(f"{R.CACHE}/low_{name[5:]}{suffix(level)}.npz")); K.bake(name[5:], low, {}, K.frames(low, False)); base, orm, nm = [np.asarray(Image.open(f"{R.CACHE}/{name[5:]}_{k}.png"), np.float32) / 255 for k in ("base", "orm", "normal")]; put(c, (base, nm, orm))
        K.say("sheet", name)
    R.GAME = game
    for k, im in (("base", C), ("orm", O), ("normal", N)): Image.fromarray(np.clip(im * 255 + .5, 0, 255).astype(np.uint8)).save(f"{game}/worn_{k}.webp", quality=93, alpha_quality=92, exact=True, method=4)


def kits():
    """The kit's coarser levels below bake.py's sheet of the finest."""
    game = R.GAME; old = {}
    for k in ("base", "orm", "normal"):                                         # fresh from bake.py, or the copy that was put by: writing it again and again would wear it out
        if Image.open(f"{game}/kit_{k}.webp").height == 4 * PX: shutil.copy(f"{game}/kit_{k}.webp", f"{R.CACHE}/kit_{k}_fine.webp")
        old[k] = np.asarray(Image.open(f"{R.CACHE}/kit_{k}_fine.webp"))
    new = {k: np.zeros((HIGH * PX, WIDE * PX, v.shape[2]), np.uint8) for k, v in old.items()}
    for k, v in old.items(): new[k][:4 * PX] = v
    for level in (1, 2):
        x, y, s = [int(v * PX) for v in KITS[level]]; K.SIZE, R.GAME, K.EXT = s, R.CACHE, ".png"; low = dict(np.load(f"{R.CACHE}/low_kit_{level}.npz")); K.bake("kit", low, G.kit(), K.frames(low, False))
        for k in new: new[k][y:y + s, x:x + s] = np.asarray(Image.open(f"{R.CACHE}/kit_{k}.png"))
    R.GAME = game
    for k, v in new.items(): Image.fromarray(v).save(f"{game}/kit_{k}.webp", quality=93, alpha_quality=92, exact=True, method=4)


LIMBS = [("Pelvis", "Neck", .17), ("Neck", "Head", .13)] + [(a + s, b + s, r) for s in "LR" for a, b, r in (("UpperArm", "LowerArm", .065), ("LowerArm", "Hand", .055), ("Thigh", "Shin", .095), ("Shin", "Foot", .075), ("Hand", "Fingers", .05))]
OF = {n: i for i, g in enumerate([("Pelvis", "Spine", "Chest", "ClavicleL", "ClavicleR"), ("Neck", "Head")] + [g for s in "LR" for g in (("UpperArm" + s,), ("LowerArm" + s,), ("Thigh" + s,), ("Shin" + s, "Foot" + s, "Toes" + s), ("Hand" + s, "Fingers" + s))]) for n in g}


PATTERNS = {}


def pattern(low, W, ident):
    """Where on his cloth every corner lies, in metres, twice: as the sheet has it unfolded, which stretches nothing and is cut where the sheet is, each piece turned so that its threads run
    along the limb; and where the print is taken from: the same, but for helmets, on which it would be cut anywhere: there it is laid over the crown like a cap. Farther levels ask the
    nearest triangle of the first, so that nothing jumps when they change."""
    if ident in PATTERNS: return PATTERNS[ident]
    v, t, uv = low["v"].astype(float), low["tri"], low["uv"].astype(float) * [1, -1]; c = v[t]; name, level = ident; piece = low["piece"] if name == "kit" else np.zeros(len(t), int)
    if level:
        first, cut0 = PATTERNS[name, 0, "low"], PATTERNS[name, 0][0]; f = first["v"].astype(float)[first["tri"]]; m = c.mean(1); out = np.zeros((len(t), 3, 2)); on = np.zeros(len(t), int); p0 = first["piece"] if name == "kit" else np.zeros(len(f), int)
        nf = np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0]); nf /= np.maximum(np.linalg.norm(nf, axis=1, keepdims=True), 1e-12); n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
        for j in np.unique(piece):
            a, b = np.flatnonzero(piece == j), np.flatnonzero(p0 == j); near = b[cKDTree(np.c_[f[b].mean(1), nf[b] * .02]).query(np.c_[m[a], n[a] * .02])[1]]; q = f[near]; on[a] = PATTERNS[name, 0, "isle"][near]
            e = np.stack([q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]], 2); g = np.linalg.pinv(e); u = cut0[near]; d = np.stack([u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]], 2); out[a] = u[:, :1] + np.einsum("nij,njk,nck->nci", d, g, c[a] - q[:, :1])
        same = np.unique(np.c_[t.reshape(-1), np.repeat(on, 3), np.round(uv.reshape(-1, 2) * 16384)], axis=0, return_inverse=True)[1].reshape(-1); n = np.bincount(same)      # neighbours that asked different triangles agree on the corner they share, or every point is there many times over
        out = np.stack([np.bincount(same, out[..., i].reshape(-1)) / n for i in (0, 1)], 1)[same].reshape(-1, 3, 2)
    else:
        PATTERNS[name, 0, "low"] = low; a, b = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; flat = np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]); real = np.linalg.norm(np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]), axis=1); out = uv.copy()
        for j in np.unique(piece): k = piece == j; out[k] *= np.sqrt(np.median(real[k & (flat > 1e-12)] / flat[k & (flat > 1e-12)]))
        key = np.unique(np.c_[t.reshape(-1), np.round(uv.reshape(-1, 2) * 16384)], axis=0, return_inverse=True)[1].reshape(-1, 3); from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
        isle = connected_components(coo_matrix((np.ones(2 * len(key)), (np.r_[key[:, 0], key[:, 1]], np.r_[key[:, 1], key[:, 2]])), shape=(key.max() + 1,) * 2), directed=False)[1][key[:, 0]]; PATTERNS[name, 0, "isle"] = isle
        limb = np.zeros((len(t), len(LIMBS))); [np.add.at(limb.T, OF[n], W[t, i].sum(1)) for n, i in R.B.items()]; ax = np.array([R.REST[R.B[b]] - R.REST[R.B[a]] if i > 1 else [0, -1., 0] for i, (a, b, _) in enumerate(LIMBS)]); ax = (ax / np.linalg.norm(ax, axis=1, keepdims=True))[limb.argmax(1)]
        e = np.stack([c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]], 1); d = np.stack([out[:, 1] - out[:, 0], out[:, 2] - out[:, 0]], 1); down = np.einsum("nij,nj->ni", np.linalg.pinv(d), np.einsum("nij,nj->ni", e, ax)) * real[:, None]      # which way on the sheet goes down the limb
        s = np.zeros((isle.max() + 1, 2)); np.add.at(s, isle, np.nan_to_num(down)); s /= np.maximum(np.linalg.norm(s, axis=1, keepdims=True), 1e-12); s[np.abs(s).sum(1) < .5] = 0, 1; s = s[isle][:, None]; out = np.stack([out[..., 0] * s[..., 1] - out[..., 1] * s[..., 0], (out * s).sum(2)], 2) + (np.stack([isle * .3719, isle * .6137], 1) % 1)[:, None]
    laid = out.copy(); helmet = np.isin(piece, [i for i, x in enumerate(low["names"]) if str(x) in ("hood", "drum", "mandible", "knit", "beret")]) if name == "kit" else np.zeros(len(t), bool)
    if helmet.any(): q = c[helmet] - [0, 1.793, -.0705]; far = np.hypot(q[..., 0], q[..., 2]); laid[helmet] = np.stack([q[..., 0], q[..., 2]], 2) / np.maximum(far, 1e-6)[..., None] * (np.arctan2(far, q[..., 1]) * .125)[..., None]
    PATTERNS[ident] = out, laid = np.round(out, 4), np.round(laid, 4); return out, laid


PRINT = .60                                                                 # metres of cloth to the print


def seen(parts, have):
    """Which triangles of each part any light can reach when all are worn together: the inside of a boot, or his waistband under a jacket, need none of the budget."""
    _, out = grid([samples(dict(v=have[n][0]["v"], n=have[n][0]["v"], uv=have[n][0]["v"][:, :2], w=have[n][2], tri=have[n][0]["tri"]), .0025)[0] for n in parts], .010); far = ndimage.distance_transform_edt(~out) * STEP; keep = {}
    for n in parts:
        c = have[n][0]["v"][have[n][0]["tri"]]; m = c.mean(1); keep[n] = np.zeros(len(c), bool)
        for w in [(1, 1, 1), (8, 1, 1), (1, 8, 1), (1, 1, 8), (5, 5, 1), (1, 5, 5), (5, 1, 5)]:                    # any corner of it will do: they are large
            q = (c * (np.array(w) / sum(w))[None, :, None]).sum(1); d = far[tuple(np.round((q - LO) / STEP).astype(int).T)]; keep[n] |= (d < .0125) | (n in ("trousers", "gloves") or n[:5] == "sewn_") & (m[:, 1] < (1.03 if n == "trousers" else .92)) & (d < .024)   # below the belt he bends, and shows more
    return keep


def looked(parts, level, have):
    """seen(), or what it said the last time about the very same clothes: it takes a minute."""
    mark = hashlib.md5(b"".join(have[n][0]["v"].tobytes() + have[n][0]["tri"].tobytes() + have[n][2].tobytes() for n in parts)).hexdigest()[:12]; path = f"{R.CACHE}/seen_{level}_{mark}.npz"
    if not os.path.exists(path): np.savez(path, **seen(parts, have))
    return dict(np.load(path))


def life(low, W, name):
    """How a point moves by itself: how loosely it hangs, and how much cloth folds there when the left elbow, the right one or a knee is bent. The game's shader does the rest."""
    v = low["v"].astype(float); skin = np.load(f"{R.CACHE}/nude.npz")["v"]; off = cKDTree(skin).query(v)[0]; still = W[:, [R.B[n] for n in ("Neck", "Head", "HandL", "HandR", "FingersL", "FingersR", "ShinL", "ShinR", "FootL", "FootR", "ToesL", "ToesR")]].sum(1)
    y, trunk = v[:, 1], W[:, [R.B[n] for n in ("Pelvis", "Spine", "ThighL", "ThighR")]].sum(1); loose = np.clip((off - .055) / .08, 0, 1) if name in ("carrier", "belt", "kit") else 0 * y
    if name == "sewn_jacket": loose = .6 * np.clip((.985 - y) / .10, 0, 1) * trunk
    fold = np.zeros((len(v), 3))
    if name[:5] == "sewn_":
        for i, j in enumerate(("LowerArmL", "LowerArmR")): fold[:, i] = np.exp(-(np.linalg.norm(v - R.REST[R.B[j]], axis=1) / .11) ** 2)
    if name == "trousers":
        for j, r, k in (("ShinL", .14, 1), ("ShinR", .14, 1), ("ThighL", .16, .8), ("ThighR", .16, .8)): fold[:, 2] = np.maximum(fold[:, 2], k * np.exp(-(np.linalg.norm(v - R.REST[R.B[j]], axis=1) / r) ** 2))
    return np.c_[loose * np.clip(1 - still, 0, 1), fold].astype(np.float32)


def block(low, fr, W, alive, T, his, cell, surface, level, near, shift, ident):
    """Some triangles of one part as a mesh of its own: a row a vertex (place, normal, tangent, sheet, print, life), bones, weights, triangles."""
    n, x, sg = fr; was = outward(low["v"], low["tri"]); way = np.sign((was[low["tri"].reshape(-1)] * n.reshape(-1, 3)).sum()); vi = low["tri"][T].reshape(-1); uv = low["uv"][T].reshape(-1, 2); turn = n[T].reshape(-1, 3) + way * (outward(his, low["tri"]) - was)[vi] * .9; turn /= np.maximum(np.linalg.norm(turn, axis=1, keepdims=True), 1e-9)
    cut, print_ = pattern(low, J.parted(W), ident); X, Y, S = cell; at = np.stack([(X + uv[:, 0] * S) / WIDE, (Y + S * (1 - uv[:, 1])) / HIGH], 1); row = np.concatenate([his[vi], turn, x[T].reshape(-1, 3), sg[T].reshape(-1, 1), at, (print_[T].reshape(-1, 2) / PRINT + shift), alive[vi], cut[T].reshape(-1, 2)], 1).astype(np.float32)
    _, first, inv = np.unique(np.round(row, 5), axis=0, return_index=True, return_inverse=True); row, vi = row[first], vi[first]; w = W[vi]; b = np.argsort(-w, axis=1)[:, :4]; w = np.take_along_axis(w, b, 1); w /= np.maximum(w.sum(1, keepdims=True), 1e-9)
    return dict(surface=surface, level=level, near=int(min(near, len(T))), vertices=len(row), triangles=len(T)), row.astype("<f4").tobytes() + b.astype("<i4").tobytes() + w.astype("<f4").tobytes() + inv.reshape(-1, 3)[:, ::-1 if way > 0 else 1].astype("<i4").tobytes()


def men():
    levels = 0, 1, 2; pieces = G.kit(); have = {}
    for k in levels:
        some = {n: skin(n, k) if n in SKINS and (k or n != "gloves") else part(n) if PARTS[n][1] else sewn(n, k) for n in PARTS}; have[k] = {n: (*x, life(x[0], x[2], n)) for n, x in some.items()}
    goes = {k: {n: J.waist(n, x[0]["v"], J.below(x[0]["v"], J.soft(x[2])) if n == "trousers" else J.soft(x[2])) for n, x in have[k].items()} for k in levels}          # with the joints' own bones, and held under the belt
    for k in levels:                                                        # what is tucked in goes as the trousers round it
        for n in ("sewn_shirt", "sewn_tee"): v = have[k][n][0]["v"].astype(float); h = J.inside(n, v, have[k][n][2])[:, None]; goes[k][n] = goes[k][n] * (1 - h) + J.Cloth((have[0]["trousers"][0]["v"], goes[0]["trousers"])).under(v) * h
    on = {side: J.Cloth(*[(have[0][n][0]["v"], goes[0][n]) for n in (top, "trousers", "boots")]) for side, top in ((0, "sewn_shirt"), (1, "sewn_jacket"))}
    for k in levels: goes[k]["belt"] = J.seated(have[k]["belt"][0]["v"], have[k]["belt"][0]["tri"], on[0], have[k]["belt"][0]["v"][:, 1] < .98); goes[k]["knees"] = J.seated(have[k]["knees"][0]["v"], have[k]["knees"][0]["tri"], on[0], np.ones(len(have[k]["knees"][0]["v"]), bool))
    kit, tight = {}, {}
    for k in levels:
        low = dict(np.load(f"{R.CACHE}/low_kit{suffix(k)}.npz")); names = [str(x) for x in low["names"]]; v = low["v"]; KW = np.zeros((len(low["v"]), J.COUNT), np.float32); ties = {}
        for j, n in enumerate(names):
            u = np.unique(low["tri"][low["piece"] == j])
            if len(u) and n in pieces:
                p = low["v"][u].astype(float); w = J.soft(pieces[n].weights(p)); tri = np.searchsorted(u, low["tri"][low["piece"] == j])
                if n in ("legs", "arms_"): w = J.seated(p, tri, on[0], np.ones(len(p), bool))
                if n == "holds": w = J.seated(p, tri, on[0], None)
                if n == "greatcoat": w = J.skirted(p, on[1], G.hangs(p))
                if n == "closure": low_ = np.clip((1.48 - p[:, 1]) / .06, 0, 1)[:, None]; w = w * (1 - low_) + J.seated(p, tri, on[1], None) * low_
                if n == "garrison": q = J.seated(p, tri, on[1], None); w = np.where(p[:, 1:2] < .8, q, w)
                if n == "breast": aside = (np.abs(p[:, 0]) > .20) | (p[:, 1] < .8); q = J.seated(p, tri, on[1], aside); w = np.where(aside[:, None], q, w)
                free = w.sum(1) < .01; w[free] = J.seated(p, tri, on[1], None)[free]; ties[n] = u[free if n == "breast" else (p[:, 1] < .8) if n == "garrison" else np.full(len(u), n == "holds")]; KW[u] = w                                # a strap that leaves it to the cloth
        mine = life(low, KW, "kit"); tight[k] = ties; mine[np.unique(low["tri"][np.isin(low["piece"], [names.index(n) for n in G.RIGID])]), 0] = 0; kit[k] = low, K.frames(low, False), KW, mine, names
    sights = {}
    for man, (role, (parts, wears)) in enumerate(G.WEARS.items()):
        out = []; r = np.random.default_rng(100 + man); shift = {n: r.random(2) for n in [*parts, "kit"]}
        for k in levels:
            cloth = []; sight = sights.get((k, tuple(parts))) or looked(parts, k, have[k]); sights[k, tuple(parts)] = sight
            for n in parts:
                l, f, W, mine = have[k][n]; m = l["v"][l["tri"]].mean(1); side = (np.abs(m[:, 0]) > .115) & (m[:, 1] > 1.0) & (n == "sewn_shirt"); T = np.flatnonzero((sight[n] | side) & ~((n == "sewn_jacket") & ("greatcoat" in wears) & ((m[:, 1] < 1.020) | (m[:, 1] > 1.520) & (G.collared(m) < -.004))))      # his flank and armpit show between the vest's halves when he lifts an arm
                his = K.built(l["v"], l["tri"], W, np.full(len(l["v"]), .0 if n in ("belt", "carrier", "knees", "gloves", "boots") else .6), 100 + man, n != "sewn_tee"); his = J.bloused(n, his, W); his = J.tucked(his, G.collared) if n == "sewn_jacket" and "closure" in wears else his
                if n == "trousers" and "greatcoat" in wears: his = J.slim(his)
                if n == "trousers": his = J.rounded(his)
                if n == "trousers": his = next((J.waistband(x, his) for x in parts if x in ("sewn_shirt", "sewn_tee")), his)
                if n in ("sewn_shirt", "sewn_tee"): his = J.tucked_in(n, his, W, *cloth[0], k)
                if n in ("sewn_jacket", "sewn_shirt", "trousers"): cloth.append(J.surface(his, l["tri"]))
                out.append(block(l, f, goes[k][n], mine, T, his, FAR[n, k] if k else PARTS[n][0], 0, k, GLOVES if n == "gloves" and not k else len(T), shift[n], (n, k)))
            low, fr, KW, alive, names = kit[k]; keep = np.zeros(len(low["tri"]), bool); covers = [(pieces[w].layer, pieces[w].covers) for w in wears if pieces[w].covers]
            for w in wears:
                mine = low["piece"] == names.index(w); under = np.zeros(len(low["v"]), bool); u = np.unique(low["tri"][mine])
                for layer, f in covers:
                    if layer > pieces[w].layer: under[u] |= f(low["v"][u].astype(float))
                keep |= mine & ~under[low["tri"]].all(1)
            his = K.built(low["v"], low["tri"], J.parted(KW), np.zeros(len(low["v"])), 100 + man, "sewn_tee" not in parts); T = np.flatnonzero(keep)
            if "greatcoat" in wears: u = np.unique(low["tri"][low["piece"] == names.index("greatcoat")]); his[u] = J.slim(his[u])
            laid_ = [np.concatenate(x) for x in zip(*cloth)]
            for w in wears:
                if w in ("legs", "breast"): u = np.unique(low["tri"][low["piece"] == names.index(w)]); his[u] = J.capped(his[u], KW[u], *laid_)
                if len(tight[k].get(w, ())): his[tight[k][w]] = J.pressed(his[tight[k][w]], *laid_)
            out.append(block(low, fr, KW, alive, T, his, KITS[k], 1, k, len(T), shift["kit"], ("kit", k)))
        with open(f"{R.CACHE}/man_{role}.bin", "wb") as f:
            h = json.dumps(dict(role=role, blocks=[o[0] for o in out])).encode(); f.write(len(h).to_bytes(4, "little") + h); [f.write(o[1]) for o in out]
        K.say(role, *[f"level {k}: {sum(o[0]['near'] for o in out if o[0]['level'] == k)}" for k in levels])


if __name__ == "__main__":
    want = sys.argv[1:] or ["sheet", "kits", "men"]
    if "sheet" in want: sheet()
    if "kits" in want: kits()
    if "men" in want: men()
