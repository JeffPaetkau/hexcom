"""Paints every texture of the set as plain PBR maps (run with $SGT_PYIMG; build_hangar.py calls it when a map is missing).

  "$SGT_PYIMG" scripts/scene/textures.py [--only caseblue,floor,hull] [--sheet]
Writes cache/scene/tex/<name>_{base,orm,nor}.png: base colour (sRGB), ORM (glTF order: occlusion, roughness, metallic), normal
(OpenGL). Everything tiles except the floor's two sheets (NEAR and FAR in layout.py), which are painted in world metres. The
noise is spectral, so it is periodic by construction. The concrete's fine grain comes from Poly Haven concrete_floor_worn_001 (CC0).
"""
import argparse, os, sys, zlib
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)); PROJECT = os.path.dirname(os.path.dirname(HERE)); sys.path.insert(0, HERE)
import layout as LY
TEX = os.path.join(PROJECT, "cache", "scene", "tex"); ASSET = os.path.join(PROJECT, "assets", "textures"); os.makedirs(TEX, exist_ok=True)
FEET = ((-.215, -.13, .13, .20), (-.235, -.42, .10, .20), (.200, -.28, .082, .15), (.205, -.52, .075, .16))              # x, y, half width, half depth: just in front of each sole, and toward the camera
STEEL = np.array([.23, .23, .235]); RUST = np.array([.060, .030, .016]); DUST = np.array([.120, .108, .090]); SOOT = np.array([.008, .008, .009])


def seed(s): return np.random.default_rng(zlib.crc32(s.encode()))
def sm(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def enc(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
def dec(c): return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def noise(h, w, lo, hi, rng, ax=1.0, ay=1.0, slope=1.0):
    """Periodic noise, normalised to 0..1 by its percentiles: energy between lo and hi cycles per tile, stretched by ax, ay."""
    fy, fx = np.fft.fftfreq(h)[:, None] * h * ay, np.fft.rfftfreq(w)[None] * w * ax; f = np.hypot(fx, fy); f[0, 0] = 1
    a = np.where((f >= lo) & (f <= hi), f ** -slope, 0); a[0, 0] = 0
    n = np.fft.irfft2(a * np.exp(2j * np.pi * rng.random(f.shape)), (h, w)); p, q = np.percentile(n[::4, ::4], (1, 99)); return np.clip((n - p) / (q - p), 0, 1).astype(np.float32)


def strokes(h, w, n, rng, length, width=1, ang=None, curve=0.0, val=(.3, 1.0)):
    """Tiling scratches: anti-aliased polylines, drawn again across the borders."""
    im = np.zeros((h, w), np.float32)
    for _ in range(n):
        L = rng.uniform(*length); a = rng.uniform(0, np.pi) if ang is None else rng.normal(*ang); p = rng.uniform(0, 1, 2) * (w, h); t = np.linspace(0, 1, 7); k = rng.normal(0, curve)
        q = p + np.stack([np.cos(a + k * t) * L * t, np.sin(a + k * t) * L * t], 1); v = float(rng.uniform(*val))
        for dx in (-w, 0, w):
            for dy in (-h, 0, h):
                r = q + (dx, dy)
                if (r.max(0) > 0).all() and (r.min(0) < (w, h)).all(): cv2.polylines(im, [np.round(r * 16).astype(np.int32)], False, v, width, cv2.LINE_AA, 4)
    return im


def normal(hgt, mpp, wrap=True):
    """Height in metres to an OpenGL normal map; mpp metres per pixel."""
    if wrap: gx = (np.roll(hgt, -1, 1) - np.roll(hgt, 1, 1)) / (2 * mpp); gy = (np.roll(hgt, -1, 0) - np.roll(hgt, 1, 0)) / (2 * mpp)
    else: gy, gx = np.gradient(hgt, mpp)
    n = np.stack([-gx, gy, np.ones_like(gx)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); return n * .5 + .5


def save(name, base=None, orm=None, nor=None, opx=None):
    def w(a, s, px=None):
        a = (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
        if px and px < a.shape[1]: a = cv2.resize(a, (px, px * a.shape[0] // a.shape[1]), interpolation=cv2.INTER_AREA)
        cv2.imwrite(os.path.join(TEX, f"{name}_{s}.png"), a[..., ::-1])
    if base is not None: w(enc(base), "base")
    if orm is not None: w(orm, "orm", opx)
    if nor is not None: w(nor, "nor")
    print("[tex]", name, flush=True)


def lay(c, m, col): return c + (np.asarray(col) - c) * m[..., None]


# ------------------------------------------------------------------ tiling paints
def paint(name):
    col, r0, m0, gr, wear, tile, style, px = LY.PAINT[name]; rng = seed(name); h = w = px; col = np.array(col); mpp = tile / px; k = px / 1024
    N = lambda lo, hi, **o: noise(h, w, lo, hi, rng, **o)
    blot, mid, fine = N(1, 12, slope=1.2), N(6, 60), N(80 * k, 420 * k, slope=.3); runs = N(3, 90, ax=.9, ay=.05, slope=.7) * 0 + noise(h, w, 3, 70, rng, ax=1.0, ay=14.0, slope=.6); hgt = np.zeros((h, w), np.float32)
    c = np.tile(col, (h, w, 1)) * (1 + .18 * (blot - .5) + .14 * (mid - .5) + .10 * (fine - .5))[..., None]; r = r0 + .10 * (mid - .5) + .06 * (fine - .5); m = np.full((h, w), float(m0), np.float32)
    if style == "cloth":
        y, x = np.mgrid[0:h, 0:w]; wv = np.sin(x * 2 * np.pi * 110 * k / w * 2) * np.sin(y * 2 * np.pi * 110 * k / h * 2); wr = N(2, 18, ax=.5, slope=1.5)
        c *= (.82 + .30 * wr + .06 * wv)[..., None]; c = lay(c, sm(blot, .55, .95) * .35 * gr, DUST * .5); hgt = .0004 * wv + .006 * wr
        save(name, c, np.stack([np.ones_like(r), r, m], -1), normal(hgt, mpp), px); return
    # grime: dark films in the hollows, runs from the top down, pale dust
    c = lay(c, sm(blot * .6 + mid * .4, .50, .85) * .60 * gr, SOOT * 1.4 + col * .25); c = lay(c, sm(runs, .62, .95) * .55 * gr, SOOT + .02 * RUST); r = r + .14 * gr * sm(blot, .5, .9)
    c = lay(c, sm(N(2, 30, ay=.35), .60, .98) * .24 * gr, DUST * (.4 + .6 * min(1, col.mean() * 8)))
    if style == "wall":                                                              # sheet joints, rust weeping from fixings
        y = np.arange(h)[:, None] / h; x = np.arange(w)[None] / w; j = np.minimum(np.abs((x * 4) % 1 - .5), np.abs((y * 2 + .25) % 1 - .5) * 2)
        ln = np.exp(-(((x * 4) % 1 - .5) / .012) ** 2) + np.exp(-(((y * 2) % 1 - .5) / .010) ** 2) * np.ones_like(x); ln = np.clip(ln, 0, 1) * np.ones((h, w)); c = lay(c, ln * .7, SOOT); hgt -= .004 * ln.astype(np.float32)
        c = lay(c, sm(runs, .75, .97) * sm(blot, .3, .7) * .5, RUST)
    # scuffs and scratches: lighter, smoother
    sc = strokes(h, w, int((260 if style == "case" else 160) * (.4 + wear)), rng, (12 * k, 130 * k), 1, curve=.5) * sm(N(2, 9), .35, .75); sc = np.maximum(sc, .7 * strokes(h, w, int(26 * wear), rng, (150 * k, 480 * k), 1, curve=.25))
    c = lay(c, sc * .55 * wear, np.minimum(col * 3.0 + .05, .42)); r -= .08 * sc
    # chips: islands of bare steel with a dark rim, clustered where the film is thin
    cl = N(2, 10, slope=1.3); isl = .72 * N(10, 70, slope=1.1) + .28 * N(60, 260 * k + 20, slope=.7); lim = .90 - .10 * wear - .20 * sm(cl, .50, .95) * wear
    ch = sm(isl, lim, lim + .03) if wear else np.zeros((h, w)); rim = np.clip(cv2.GaussianBlur(ch.astype(np.float32), (0, 0), 1.6 * k + .4) * 1.6, 0, 1) * (1 - ch)
    c = lay(c, rim * .65, SOOT * 1.5 + RUST * .3); c = lay(c, ch * .9, STEEL * .85); m = m + (.85 - m) * ch * .8; r = r + (.36 - r) * ch
    hgt += .0012 * mid + .00006 * fine - .0005 * ch.astype(np.float32) - .0002 * sc
    ao = 1 - .3 * sm(blot, .6, .95); save(name, c, np.stack([ao, np.clip(r, .08, 1), np.clip(m, 0, 1)], -1), normal(hgt, mpp), px // 2)
    if wear:                                                                       # the worn bevel: the same paint, broken through along most of its length
        n = 512 if px > 512 else 256; e = np.repeat(np.repeat(c[:n, :n], 1, 0), 1, 1); q = .70 * noise(n, n, 3, 30, rng, slope=1.0) + .30 * noise(n, n, 20, 110, rng, slope=.8); lim = .66 - .22 * wear; b = sm(q, lim, lim + .07)
        rb = np.clip(cv2.GaussianBlur(b.astype(np.float32), (0, 0), 2) * 1.5, 0, 1) * (1 - b); e = lay(e, rb * .6, SOOT * 1.5); e = lay(e, b * .92, STEEL * (1.0 + .5 * (noise(n, n, 8, 90, rng) - .5))[..., None])
        r2 = r[:n, :n] + (.30 - r[:n, :n]) * b; m2 = m[:n, :n] + (.9 - m[:n, :n]) * b; save(name + ".edge", e, np.stack([np.ones_like(r2), np.clip(r2, .08, 1), np.clip(m2, 0, 1)], -1), None, n // 2)


# ------------------------------------------------------------------ the dropship's skin: 8 x 4 m
def font(n):
    for f in ("C:/Windows/Fonts/bahnschrift.ttf", "C:/Windows/Fonts/arialbd.ttf", "DejaVuSans-Bold.ttf"):
        try: return ImageFont.truetype(f, n)
        except OSError: pass
    return ImageFont.load_default()


def hull():
    W, H = 4096, 2048; ppm = W / 8.0; rng = seed("hull"); N = lambda lo, hi, **o: noise(H, W, lo, hi, rng, **o)
    rects = []
    def split(x0, y0, x1, y1, d):
        w, h = x1 - x0, y1 - y0
        if d == 0 or (w < 1.1 * ppm and h < .7 * ppm) or (d < 3 and rng.random() < .22): rects.append((x0, y0, x1, y1)); return
        t = rng.uniform(.3, .7)
        if w > h * rng.uniform(1.0, 2.2): x = int(x0 + w * t); split(x0, y0, x, y1, d - 1); split(x, y0, x1, y1, d - 1)
        else: y = int(y0 + h * t); split(x0, y0, x1, y, d - 1); split(x0, y, x1, y1, d - 1)
    split(0, 0, W, H, 6)
    tone, ln, rv, dr = np.ones((H, W), np.float32), np.zeros((H, W), np.float32), np.zeros((H, W), np.float32), np.zeros((H, W), np.float32)
    for x0, y0, x1, y1 in rects:
        tone[y0:y1, x0:x1] = rng.choice((.62, .82, .92, .97, 1.0, 1.04, 1.10, 1.22), p=(.05, .1, .15, .2, .2, .15, .1, .05)); dr[y0:y1, x0:x1] = rng.normal(0, .035)
        for a, b in (((x0, y0), (x1, y0)), ((x0, y0), (x0, y1))): cv2.line(ln, a, b, 1.0, int(rng.choice((4, 5, 7))), cv2.LINE_AA)
        if rng.random() < .75:
            s = int(.018 * ppm) + 6
            for x in range(x0 + s, x1 - s, int(.085 * ppm)): cv2.circle(rv, (x, y0 + s), 3, 1.0, -1, cv2.LINE_AA); cv2.circle(rv, (x, y1 - s), 3, 1.0, -1, cv2.LINE_AA)
        if rng.random() < .35 and x1 - x0 > 260 and y1 - y0 > 180:                       # a hatch or a filler cap in the panel
            w, h = rng.uniform(.16, .4) * ppm, rng.uniform(.12, .26) * ppm; x, y = rng.uniform(x0 + 40, max(x0 + 41, x1 - w - 40)), rng.uniform(y0 + 40, max(y0 + 41, y1 - h - 40)); p = [int(v) for v in (x, y, x + w, y + h)]
            cv2.rectangle(ln, p[:2], p[2:], 1.0, 4, cv2.LINE_AA); tone[p[1]:p[3], p[0]:p[2]] *= rng.choice((.7, .88, 1.12)); [cv2.circle(rv, q, 4, 1.0, -1, cv2.LINE_AA) for q in ((p[0] + 12, p[1] + 12), (p[2] - 12, p[1] + 12), (p[0] + 12, p[3] - 12), (p[2] - 12, p[3] - 12))]
    base = np.array([.150, .154, .162]); blot, mid, fine = N(2, 14, slope=1.3), N(12, 120), N(200, 900, slope=.3)
    c = np.tile(base, (H, W, 1)) * (tone * (1 + .16 * (blot - .5) + .14 * (mid - .5) + .10 * (fine - .5)))[..., None]
    # markings, under the wear
    im = Image.new("L", (W, H), 0); d = ImageDraw.Draw(im); red = Image.new("L", (W, H), 0); dd = ImageDraw.Draw(red)
    def t(x, y, s, n, dst=None): (dst or d).text((x * ppm, y * ppm), s, font=font(int(n * ppm)), fill=255)
    for x, y, s, n in ((1.55, 1.30, "HX-22", .30), (5.6, 1.05, "HX-22", .30), (3.3, .92, "07", .52), (7.2, 1.7, "07", .40), (.6, 1.95, "NO STEP", .085), (2.5, 2.35, "NO STEP", .085), (4.6, 1.72, "GROUND HERE", .07), (6.5, 2.2, "HYD 210 BAR", .07), (3.9, 2.55, "LIFT", .10), (1.0, 2.6, "FUEL JP-8", .08), (5.2, 2.7, "KEEP CLEAR", .10), (7.0, .7, "VENT", .08), (2.1, .55, "NO STEP", .085)): t(x, y, s, n)
    for x, y, n in ((2.62, 1.55, .16), (6.05, 1.75, .16), (4.75, 2.2, .14)): t(x, y, "RESCUE", n * .7, dd); dd.polygon([(int((x + .55) * ppm), int((y + .02) * ppm)), (int((x + .72) * ppm), int((y + .06) * ppm)), (int((x + .55) * ppm), int((y + .11) * ppm))], fill=255)
    for x0, y0, L in ((.4, 2.82, 1.3), (4.1, 2.85, 1.1)):
        for i in range(int(L / .09)): x = (x0 + i * .09) * ppm; d.polygon([(x, (y0 + .09) * ppm), (x + 20, (y0 + .09) * ppm), (x + 60, y0 * ppm), (x + 40, y0 * ppm)], fill=255)
    for _ in range(26): x, y = rng.uniform(0, 7.8), rng.uniform(.4, 3.2); w, h = rng.choice(((.05, .03), (.09, .02), (.03, .06))); d.rectangle([x * ppm, y * ppm, (x + w) * ppm, (y + h) * ppm], fill=int(rng.uniform(120, 230)))
    hold = sm(N(30, 260, slope=.6), .22, .42); c = lay(c, np.asarray(im, np.float32) / 255 * hold * .72, (.36, .37, .37)); c = lay(c, np.asarray(red, np.float32) / 255 * hold * .8, (.22, .030, .022))
    # soot and water runs hang from the lines and hatches; a long smear aft of the vents
    src = ln * sm(N(8, 90, ay=.2), .55, .85); run = np.zeros_like(src); acc = np.zeros(W, np.float32)
    for i in range(2 * H): acc = acc * .9945 + src[i % H] * .05; run[i % H] = acc                       # carried down the sheet, wrapping once
    run = np.clip(cv2.GaussianBlur(run, (0, 0), 1.5) * 1.5, 0, 1) * sm(N(20, 300, ax=1.0, ay=12, slope=.5), .25, .75); c = lay(c, run * .75, SOOT * 1.6 + RUST * .15)
    smear = sm(N(2, 40, ax=.10, slope=1.0), .66, .98); c = lay(c, smear * .5, SOOT * 2); c = lay(c, sm(blot * .5 + mid * .5, .60, .85) * .20, SOOT * 3)
    # chips: thick along the lines, sparse elsewhere; scratches
    near = np.clip(cv2.GaussianBlur(ln, (0, 0), 14) * 5, 0, 1); isl = .65 * N(50, 330, slope=1.0) + .35 * N(260, 1000, slope=.7); lim = .83 - .24 * near - .10 * sm(N(3, 16), .55, .95); ch = sm(isl, lim, lim + .025)
    rim = np.clip(cv2.GaussianBlur(ch, (0, 0), 2.2) * 1.7, 0, 1) * (1 - ch); sc = strokes(H, W, 700, rng, (30, 330), 2, ang=(0.05, .5), curve=.3) * sm(N(3, 14), .4, .8)
    c = lay(c, rim * .6, SOOT * 2); c = lay(c, sc * .4, (.26, .265, .27)); c = lay(c, ch * .85, STEEL * 1.25); lite = np.roll(ln, 5, 0) * (1 - ln); c = lay(c, lite * .35, (.24, .245, .255)); c = lay(c, ln * .92, SOOT * .6); c = lay(c, rv * .55, SOOT * 2)
    r = .55 + dr + .12 * (mid - .5) + .14 * run + .10 * smear - .08 * sc; r = r + (.36 - r) * ch; m = .12 + .7 * ch; hgt = -.006 * cv2.GaussianBlur(ln, (0, 0), 1.2) - .0012 * rv - .0005 * ch + .010 * N(4, 22, slope=1.5)
    save("hull", c, np.stack([1 - .5 * ln, np.clip(r, .1, 1), m], -1), normal(hgt, 1 / ppm), 2048)
    n = 512; q = .5 * noise(n, n, 4, 30, rng, slope=.9) + .5 * noise(n, n, 20, 160, rng, slope=.5); b = sm(q, .50, .58); e = np.tile(base * 1.1, (n, n, 1)); e = lay(e, np.clip(cv2.GaussianBlur(b, (0, 0), 2) * 1.5, 0, 1) * (1 - b) * .6, SOOT * 2); e = lay(e, b * .9, STEEL * 1.35)
    save("hull.edge", e, np.stack([np.ones((n, n)), .46 - .14 * b, .12 + .75 * b], -1), None, 256)


# ------------------------------------------------------------------ the floor, painted in world metres
_g = {}


def grid(key, *a, **o):
    if key not in _g: _g[key] = noise(2048, 2048, *a, seed(key), **o)
    return _g[key]


def floor():
    d0 = cv2.imread(os.path.join(ASSET, "concrete_floor_worn_001", "concrete_floor_worn_001_diff_2k.jpg"))[..., ::-1].astype(np.float32) / 255; g0 = dec(d0).mean(-1); g0 = g0 / cv2.GaussianBlur(g0, (0, 0), 60)
    h0 = cv2.imread(os.path.join(ASSET, "concrete_floor_worn_001", "concrete_floor_worn_001_disp_2k.jpg"), 0).astype(np.float32) / 255; h0 -= cv2.GaussianBlur(h0, (0, 0), 60)
    seams = LY.seams_world(); longs = seams[:len(LY.LONG)]; T = seed("slabs").normal(0, 1, (509, 3)).astype(np.float32); rk = seed("scuff")
    # each slab is one connected piece between the joints, with its own tone and polish
    n = 2600; m = np.ones((n, n), np.uint8); q = lambda p: np.round(np.stack([(p[:, 0] + 11) / 26 * n, (22 - p[:, 1]) / 26 * n], 1)).astype(np.int32)
    for sm_, _k in seams: cv2.polylines(m, [q(sm_)], False, 0, 2)
    _, lab = cv2.connectedComponents(m, connectivity=4); d, idx = cv2.distanceTransformWithLabels(1 - m, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
    ys, xs = np.nonzero(m); look = np.zeros(idx.max() + 1, np.int32); look[idx[ys, xs]] = lab[ys, xs]; slab = look[idx].astype(np.float32)
    # scuffs, drags, tyre marks: one list in world metres, drawn into both sheets
    marks = []
    for _ in range(2600):
        p = np.array([rk.uniform(-7, 10), rk.uniform(-2.5, 14)]); 
        if rk.random() < .45: s, _k = seams[rk.integers(len(seams))]; i = rk.integers(len(s) - 1); p = s[i] + (s[i + 1] - s[i]) * rk.random() + rk.normal(0, .10, 2)
        a = rk.normal(.15, .5) if rk.random() < .6 else rk.uniform(0, 3.14); L = rk.uniform(.03, .7) ** 1.3; k = rk.normal(0, .7); t = np.linspace(0, 1, 9); marks.append((p + np.stack([np.cos(a + k * t) * L * t, np.sin(a + k * t) * L * t], 1), rk.uniform(.0008, .0045), rk.uniform(.25, 1.0), "l" if rk.random() < .68 else "d"))
    tyres = []
    for x0, a, k, off in ((-1.35, 1.75, -.22, .60), (1.9, 1.30, .25, .58), (-1.6, 1.15, .35, .62), (2.6, 2.2, -.5, .70), (.4, 1.62, .12, .62)):
        t = np.linspace(0, 1, 40)
        for s in (-1, 1):
            q = np.stack([x0 + np.cumsum(np.cos(a + k * t)) * .42, -2.6 + np.cumsum(np.sin(a + k * t)) * .42], 1); n = np.stack([-np.sin(a + k * t), np.cos(a + k * t)], 1); tyres.append(q + n * s * off)
    for tag, (x0, y0, S, px) in (("near", LY.NEAR), ("far", LY.FAR)):
        mpp = S / px; j = (np.arange(px) + .5) * mpp; X, Y = np.meshgrid((x0 + j).astype(np.float32), (y0 + S - j).astype(np.float32))
        def at(im, period, ox=0.0, oy=0.0, px_=2048, sx=1.0, sy=1.0): u, v = ((X * sx + ox) / period % 1) * px_, ((-Y * sy + oy) / period % 1) * px_; return cv2.remap(im, u.astype(np.float32), v.astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)
        to = lambda p: np.round(np.stack([(p[:, 0] - x0) / mpp, (y0 + S - p[:, 1]) / mpp], 1) * 16).astype(np.int32)
        lab = cv2.remap(slab, ((X + 11) / 26 * slab.shape[1]).astype(np.float32), ((22 - Y) / 26 * slab.shape[0]).astype(np.float32), cv2.INTER_NEAREST).astype(np.int32) % len(T)
        tt = T[lab]; tone = 1 + .15 * np.clip(tt[..., 0], -1.6, 1.8); sr = .060 * np.clip(tt[..., 1], -1.5, 1.8); warm = .035 * tt[..., 2]
        big, mid, fine = at(grid("big", 2, 26, slope=1.4), 13.0), at(grid("mid", 4, 90, slope=1.1), 3.7, 1.3), at(grid("fine", 60, 700, slope=.5), 1.9)
        sweep = at(grid("sweep", 3, 120, slope=.9), 9.0, sx=.16, sy=1.0); det = at(g0, 2.4, .4); dh = at(h0, 2.4, .4)
        grain = at(grid("grain", 90, 900, slope=.2), 1.6, .5, .3, sy=.15)      # seen at 8 degrees a pixel is eight times deeper than wide: grit that reads has to run in depth
        grit, peb = at(grid("grit", 120, 1000, slope=.15), 1.55, .2), at(grid("peb", 30, 260, slope=.6), 2.1, .7)
        c = np.stack([.049 * (1 + warm), .0495 * np.ones_like(X), .052 * (1 - warm)], -1) * (tone * det ** 1.8 * (.60 + .55 * mid + .28 * big) * (.50 + .40 * grit + .26 * peb + .42 * grain))[..., None]
        r = .355 + sr + .15 * (mid - .5) + .15 * (sweep - .5) + .16 * (grit - .5) + .14 * (peb - .5) + .22 * (1 - det) + .36 * (grain - .5)
        c *= 1 - np.array([.50, .44, .36], np.float32) * sm(X, .10, .65)[..., None] * (1 - sm(Y, 2.6, 5.0))[..., None]           # the slabs on the viewer's right are darker and bluer
        # wear lanes and drags polish; dust collects along the joints
        ln, wide = np.zeros((px, px), np.float32), np.zeros((px, px), np.float32)
        hair = np.zeros((px, px), np.float32)
        for s, k in seams: cv2.polylines(hair if k == "hair" else ln, [to(s)], False, 1.0, max(1, round({"edge": .062, "joint": .026, "grate": .17, "hair": .009}[k] / mpp)), cv2.LINE_AA, 4); cv2.polylines(wide, [to(s)], False, 1.0, max(1, round(.10 / mpp)), cv2.LINE_AA, 4)
        ln = np.maximum(ln, hair * sm(mid * .55 + peb * .45, .40, .58) * .85)                    # filled with dirt here, open there
        wide = cv2.GaussianBlur(wide, (0, 0), .035 / mpp); crumb = sm(at(grid("crumb", 90, 900, slope=.4), 1.7) * .6 + mid * .4, .52, .68) * np.clip(wide * 1.6, 0, 1); c = lay(c, crumb * .45, (.120, .112, .100)); r += .12 * crumb; bandy = np.clip(at(grid("bandy", 2, 14, slope=1.2), 11.0, sx=.07, sy=1.0) - .5, -.5, .5); r += .16 * bandy; c *= (1 + .35 * bandy)[..., None]      # long swept bands across the bay
        c = lay(c, np.clip(wide * 1.3, 0, 1) * sm(big, .3, .7) * .45, (.018, .017, .016))
        L, D, B = (np.zeros((px, px), np.float32) for _ in range(3))
        for q, w, v, k in marks: cv2.polylines(L if k == "l" else D, [to(q)], False, float(v), max(1, round(w / mpp)), cv2.LINE_AA, 4)
        for q in tyres: cv2.polylines(B, [to(q)], False, .55, round(.20 / mpp), cv2.LINE_AA, 4)
        B = cv2.GaussianBlur(B, (0, 0), .012 / mpp) * sm(at(grid("fine", 60, 700), .9, .3), .3, .8) * sm(mid, .35, .8)
        c = lay(c, L * .75, (.150, .148, .145)); c = lay(c, np.maximum(D * .8, B * .8), (.010, .010, .011)); r += .22 * L - .04 * D + .30 * B
        # dust lies dull in broad patches; it has been walked and driven off elsewhere
        dust = sm(at(grid("dust", 2, 60, slope=1.1), 6.7, 2.0), .56, .86) * (.45 + .75 * grit); c = lay(c, np.clip(dust, 0, 1) * .34, (.098, .092, .083)); r += .17 * dust
        # the joints' lips are chipped: bites of broken aggregate, pale at the bottom, ragged at the rim
        far_ = cv2.distanceTransform((ln < .5).astype(np.uint8), cv2.DIST_L2, 5) * mpp; bite = sm(peb * .6 + at(grid("bite", 14, 120, slope=.8), 1.3, .9) * .4 - far_ * 11, .40, .47) * (ln < .5); c = lay(c, bite * .75, np.array([.090, .086, .078]) * 1.0); c = lay(c, np.clip(cv2.GaussianBlur(bite.astype(np.float32), (0, 0), .006 / mpp) * 2, 0, 1) * (1 - bite) * .6, (.012, .012, .012)); r += .20 * bite
        # damp: films that follow the low ground and the joints, sharp at the lip, nearly mirror inside
        lo = big * .50 + .20 * at(grid("big", 2, 26, slope=1.4), 7.9, 3.0, 1.0) + mid * .22 + .16 * np.clip(wide, 0, 1)
        for bx, by, bw, bd, bk in ((-.95, -.28, .60, .20, .22), (1.35, .10, .75, .22, .30), (.50, -.62, .40, .12, .26), (2.3, 2.1, .9, .30, .30), (-1.7, 1.3, .8, .22, .28), (.15, 1.5, .5, .2, .22), (3.6, 4.6, 1.2, .5, .3), (-.6, 5.2, 1.0, .5, .3), (5.5, 7.8, 1.6, .7, .3)): lo = lo + bk * np.exp(-((X - bx) / bw) ** 2 - ((Y - by) / bd) ** 2)
        damp = sm(lo + .07 * (peb - .5), .640, .735); film = sm(lo, .50, .68) * (1 - damp)
        c *= (1 - .30 * film - .52 * damp)[..., None]; r = r - .05 * film; r = r + (.085 + .05 * fine - r) * damp * .9
        # trodden wet: soft darker prints where he has shifted his boots, so his reflection breaks up in them
        foot = sum(np.exp(-((X - fx) / fw) ** 2 - ((Y - fy) / fd) ** 2) for fx, fy, fw, fd in FEET); foot = np.clip(foot, 0, 1) * (.55 + .45 * sm(mid * .5 + peb * .5, .30, .62)); c *= (1 - .44 * foot)[..., None]; r = r + (.20 + .10 * (grain - .5) - r) * foot * .66
        spots = sm(at(grid("spots", 14, 60, slope=.8), 6.1), .95, .99) * sm(big, .4, .7); c = lay(c, spots * .6, (.012, .011, .010)); r -= .07 * spots
        c = lay(c, ln * .88, (.010, .010, .010)); r = r + (.55 - r) * ln
        hg = .0016 * dh + .00022 * grit + .0007 * peb + .00045 * grain - .0025 * bite; hg = hg * (1 - .85 * damp) + .0017 * at(grid("wave", 3, 24, slope=1.6), 4.2) + .0008 * at(grid("wave2", 6, 40, slope=1.4), 2.3) - .003 * cv2.GaussianBlur(ln, (0, 0), 1.2)
        save("floor." + tag, np.clip(c, .004, 1), np.stack([1 - .6 * ln, np.clip(r, .06, .8), np.zeros_like(r)], -1), normal(hg.astype(np.float32), mpp, False), px // 2)
    rng = seed("floor.out"); n = 1024; q = noise(n, n, 2, 60, rng, slope=1.1); f = noise(n, n, 60, 400, rng, slope=.4); c = np.array([.05, .051, .054]) * (.7 + .5 * q + .15 * f)[..., None]; save("floor.out", c, np.stack([np.ones((n, n)), .30 + .12 * (q - .5), np.zeros((n, n))], -1), None, 512)


if __name__ == "__main__":
    ap = argparse.ArgumentParser(); ap.add_argument("--only", default=""); ap.add_argument("--sheet", action="store_true"); a = ap.parse_args()
    jobs = {**{k: (lambda k=k: paint(k)) for k in LY.PAINT}, "hull": hull, "floor": floor}
    for k in (a.only.split(",") if a.only else jobs): jobs[k]()
    if a.sheet:
        fs = [f"{k}_base.png" for k in ("caseblue", "caseblue.edge", "casedark", "casegrey", "beam", "wall", "steel", "gold", "cloth", "hull", "floor.near", "floor.far", "floor.near", "hull")]; fs[12] = "floor.near_orm.png"; fs[13] = "hull_orm.png"
        o = np.zeros((2 * 520, 7 * 520, 3), np.uint8)
        for i, f in enumerate(fs): p = os.path.join(TEX, f); o[(i // 7) * 520:(i // 7) * 520 + 512, (i % 7) * 520:(i % 7) * 520 + 512] = cv2.resize(cv2.imread(p), (512, 512), interpolation=cv2.INTER_AREA)
        cv2.imwrite(os.path.join(TEX, "_sheet.png"), np.clip(o.astype(np.float32) ** .75 * 255 ** .25, 0, 255).astype(np.uint8))
