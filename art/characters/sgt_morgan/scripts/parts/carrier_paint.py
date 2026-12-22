"""The carrier's painted wear, read off the reference (2026-12-22; carrier.md section 14): the drawn admin panel, pocket and
pouch faces, cut from ref/crop_torso_vest.png as quads, flattened (each divided by its own broad shading, so the drawing's
light is not baked in) and laid out in one small atlas of albedo ratios (0.5 = no change) for UV.Paint. build() runs inside
Blender (numpy only) and returns the packed image; SLOTS go to carrier_kit.
"""
import os

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
REF = os.path.join(PROJECT, "ref", "crop_torso_vest.png")
SIZE = 1024


def panel_px(u, v):
    t = (u + 82.0) / 175.0
    return 334 + t * 252, 188 - t * 30 + (1503 - v) / 82.0 * 104


def panel_quad(u0, v0, u1, v1):
    return [panel_px(u0, v1), panel_px(u1, v1), panel_px(u1, v0), panel_px(u0, v0)]


# slot: (quad TL, TR, BR, BL in the crop's pixels, floor of the ratio, strength of the light-dark part)
QUADS = {
    "panel": (panel_quad(-80, 1424, 91, 1500), 0.72, 1.0),
    "panelA": (panel_quad(-76, 1428, -33, 1491), 0.70, 1.1),
    "panelB": (panel_quad(-29, 1443, 21, 1477), 0.80, 0.9),
    "panelC": (panel_quad(25, 1434, 86, 1495), 0.70, 1.1),
    "pocketL": ([(367, 297), (406, 293), (407, 360), (368, 364)], 0.6, 1.1),
    "pocketR": ([(466, 290), (514, 285), (521, 353), (470, 358)], 0.5, 1.2),
    "pouchAFlap": ([(533, 386), (611, 386), (610, 468), (532, 468)], 0.55, 1.2),
    "pouchALow": ([(532, 546), (606, 546), (604, 584), (536, 584)], 0.6, 1.2),
    "pouchBFlap": ([(664, 400), (724, 410), (720, 492), (657, 478)], 0.55, 1.2),
    "pouchBLow": ([(650, 548), (714, 552), (710, 590), (648, 586)], 0.6, 1.2),
}
SLOTS = {}


def blur(A, s):
    r = int(3 * s)
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / s) ** 2)
    k /= k.sum()
    for ax in (0, 1):
        pad = [(0, 0)] * A.ndim
        pad[ax] = (r, r)
        A = np.apply_along_axis(lambda m: np.convolve(m, k, mode="valid"), ax, np.pad(A, pad, mode="reflect" if A.shape[ax] > r else "edge"))
    return A


def cut(img, quad, n=220):
    q = np.array(quad, float)
    w = 0.5 * (np.linalg.norm(q[1] - q[0]) + np.linalg.norm(q[2] - q[3]))
    h = 0.5 * (np.linalg.norm(q[3] - q[0]) + np.linalg.norm(q[2] - q[1]))
    W, H = int(round(w * 1.4)), int(round(h * 1.4))
    a, b = np.meshgrid((np.arange(W) + 0.5) / W, (np.arange(H) + 0.5) / H)
    P = ((1 - a) * (1 - b))[..., None] * q[0] + (a * (1 - b))[..., None] * q[1] + (a * b)[..., None] * q[2] + ((1 - a) * b)[..., None] * q[3]
    x, y = np.clip(P[..., 0] - 0.5, 0, img.shape[1] - 2), np.clip(P[..., 1] - 0.5, 0, img.shape[0] - 2)
    i, j = x.astype(int), y.astype(int)
    fx, fy = (x - i)[..., None], (y - j)[..., None]
    return img[j, i] * (1 - fx) * (1 - fy) + img[j, i + 1] * fx * (1 - fy) + img[j + 1, i] * (1 - fx) * fy + img[j + 1, i + 1] * fx * fy


def build():
    import bpy
    from eval import grade as GR
    im = np.asarray(GR.read_png(REF))
    im = im[..., :3].astype(float)
    if im.max() > 1.5:
        im = im / (65535.0 if im.max() > 256 else 255.0)
    L = np.where(im <= 0.04045, im / 12.92, ((im + 0.055) / 1.055) ** 2.4)
    A = np.full((SIZE, SIZE, 3), 0.5)
    x, y, shelf = 24, 24, 0
    for nm, (quad, floor, k) in QUADS.items():
        c = cut(L, quad)
        lum = c @ np.array([0.2126, 0.7152, 0.0722])
        s = 0.22 * min(c.shape[:2])
        broad = blur(lum, max(s, 6.0))
        r = np.clip((lum / np.maximum(broad, 1e-4)), 0.05, 4.0)
        r = r + 0.6 * (r - blur(r, 2.0))                       # the crop is an enlargement: a little of its edge back
        r = np.clip(1 + k * (r - 1), floor, 1.95)
        chroma = c / np.maximum(lum[..., None], 1e-4)
        chroma = chroma / np.median(chroma.reshape(-1, 3), axis=0)
        chroma = 1 + 0.6 * (np.clip(blur(chroma, 1.5), 0.6, 1.7) - 1)
        R = np.clip(r[..., None] * chroma, 0.05, 1.98) * 0.5
        h, w = R.shape[:2]
        if x + w + 16 > SIZE:
            x, y, shelf = 24, y + shelf + 16, 0
        P = np.pad(R, ((6, 6), (6, 6), (0, 0)), mode="edge")
        A[y - 6:y + h + 6, x - 6:x + w + 6] = P
        SLOTS[nm] = (x / SIZE, 1 - (y + h) / SIZE, (x + w) / SIZE, 1 - y / SIZE)
        x += w + 16
        shelf = max(shelf, h)
    old = bpy.data.images.get("Carrier.Img.Paint")
    if old:
        bpy.data.images.remove(old)
    img = bpy.data.images.new("Carrier.Img.Paint", SIZE, SIZE, alpha=False)
    img.colorspace_settings.name = "Non-Color"
    px = np.ones((SIZE, SIZE, 4), np.float32)
    px[..., :3] = A[::-1]
    img.pixels.foreach_set(px.ravel())
    img.update()
    img.pack()
    return img
