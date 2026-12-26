"""Makes the outpost's textures: python make_textures.py <the sgt_morgan assets/textures folder>.

Surfaces go into two tall atlases that Godot imports as texture arrays, one square a layer (see LAYERS):
  site_albedo.png  colour as a multiplier: mid grey leaves the paint in the mesh alone
  site_surface.png normal x, normal y, roughness, height
Dirt and rock are made here from noise; the rest are CC0 photographs, shrunk and evened out. site_decals.png is lettering and marks.
"""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SRC = sys.argv[1]
N = 1024
LAYERS = ["concrete", "paint", "steel", "dark", "tread", "grille", "cloth", "rock", "dirt", "gravel"]
rng = np.random.default_rng(7)


def noise(beta, n=N, low=0, high=None, seed=None):
    """Noise that tiles, power falling as frequency to the beta; nought to one."""
    r = np.random.default_rng(seed) if seed is not None else rng
    f = np.fft.fftfreq(n)[:, None] ** 2 + np.fft.fftfreq(n)[None, :] ** 2
    f = np.sqrt(f) * n
    f[0, 0] = 1
    amp = f ** (-beta / 2)
    amp[f < low] = 0
    if high: amp *= np.exp(-(f / high) ** 2)
    amp[0, 0] = 0
    v = np.real(np.fft.ifft2(np.fft.fft2(r.standard_normal((n, n))) * amp))
    return ranks(v)


def ranks(v):
    lo, hi = np.percentile(v, [0.5, 99.5])
    return np.clip((v - lo) / (hi - lo), 0, 1)


def smooth(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def cells(count, n=N, seed=1, squash=1.0):
    """Nearest and second nearest distance to scattered points, in pixels, tiling; and which point."""
    r = np.random.default_rng(seed)
    pts = r.random((count, 2)) * n
    side = max(3, int(np.sqrt(count / 2)))
    size = n / side
    bins = [[[] for _ in range(side)] for _ in range(side)]
    for k, (x, y) in enumerate(pts): bins[int(y / size) % side][int(x / size) % side].append(k)
    f1, f2, who = np.full((n, n), 1e9), np.full((n, n), 1e9), np.zeros((n, n), int)
    for by in range(side):
        for bx in range(side):
            y0, y1, x0, x1 = int(by * size), int((by + 1) * size), int(bx * size), int((bx + 1) * size)
            yy, xx = np.mgrid[y0:y1, x0:x1].astype(float)
            a, b, w = np.full(yy.shape, 1e9), np.full(yy.shape, 1e9), np.zeros(yy.shape, int)
            for dy in (-2, -1, 0, 1, 2):
                for dx in (-2, -1, 0, 1, 2):
                    for k in bins[(by + dy) % side][(bx + dx) % side]:
                        px = pts[k, 0] + n * np.floor((bx + dx) / side)
                        py = pts[k, 1] + n * np.floor((by + dy) / side)
                        d = np.hypot(xx - px, (yy - py) * squash)
                        near = d < a
                        b = np.where(near, a, np.minimum(b, d))
                        w = np.where(near, k, w)
                        a = np.where(near, d, a)
            f1[y0:y1, x0:x1], f2[y0:y1, x0:x1], who[y0:y1, x0:x1] = a, b, w
    return f1, f2, who


def ragged(maps, amount, seed, low=6):
    """The same maps read through a wobble, so that nothing made of cells keeps round or ruled edges."""
    wx, wy = (((noise(1.7, seed=seed + k, low=low) - .5) * 2 * amount) for k in (0, 1))
    yy, xx = np.mgrid[0:N, 0:N]
    j, i = np.round(yy + wy).astype(int) % N, np.round(xx + wx).astype(int) % N
    return [m[j, i] for m in maps]


def normal(h, metres, tile):
    """Slopes of a height map given in metres over a tile so many metres wide."""
    step = tile / N
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * metres / (2 * step)
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * metres / (2 * step)
    k = 1 / np.sqrt(dx * dx + dy * dy + 1)
    return -dx * k * .5 + .5, dy * k * .5 + .5          # y up, as OpenGL has it


def load(path, mode="RGB"):
    return np.asarray(Image.open(f"{SRC}/{path}").convert(mode).resize((N, N), Image.LANCZOS)).astype(float) / 255


def even(rgb, strength=1.0, keep=0.35):
    """Colour as a multiplier about mid grey: slow drifts of tone flattened so the tile does not show, contrast scaled."""
    lum = rgb.mean(2)
    soft = np.real(np.fft.ifft2(np.fft.fft2(lum) * np.exp(-((np.fft.fftfreq(N)[:, None] ** 2 + np.fft.fftfreq(N)[None, :] ** 2) * N * N) / 18)))
    flat = rgb / np.maximum(soft, .02)[..., None]
    tone = flat.mean((0, 1))
    grey = flat.mean(2, keepdims=True)
    flat = (grey + (flat / tone - grey) * keep)
    return np.clip(.5 + (flat - 1) * .5 * strength, 0, 1)


def photo(colour, nor, rough, height=None, strength=1.0, rough_to=(.35, .8)):
    a = even(load(colour), strength)
    n = load(nor)
    r = load(rough, "L")
    lo, hi = np.percentile(r, [2, 98])
    r = rough_to[0] + np.clip((r - lo) / max(hi - lo, .02), 0, 1) * (rough_to[1] - rough_to[0])
    h = load(height, "L") if height else a.mean(2)
    return a, np.dstack([n[..., 0], n[..., 1], r, ranks(h)])


def grey(v): return np.repeat(v[..., None], 3, 2)


def dirt():
    """Packed dust with stones trodden into it, four metres a tile."""
    base, fine, mid = noise(2.2, seed=11), noise(1.0, seed=12, low=30), noise(1.8, seed=13, low=4)
    h = .55 * base + .22 * mid + .12 * fine
    col = np.stack([.50 + .16 * (mid - .5) + .10 * (fine - .5), .50 + .15 * (mid - .5) + .10 * (fine - .5), .50 + .11 * (mid - .5) + .11 * (fine - .5)], 2)
    for count, size, seed, lift in ((7000, 3.6, 21, .14), (1500, 6.5, 22, .22), (130, 12, 23, .34)):
        f1, f2, who = cells(count, seed=seed, squash=1.3)
        f1, who = ragged((f1, who), size * .30, seed * 7, low=N / size / 6)
        r = np.random.default_rng(seed)
        radius = size * (r.random(count) ** 1.8 * .9 + .25)[who]
        radius *= (noise(1.4, seed=31) > .3) * .6 + .4
        dome = np.sqrt(np.clip(1 - (f1 / radius) ** 2, 0, 1))
        rim = smooth(1.7, 1.0, f1 / radius) * (dome == 0)
        h += dome * lift - rim * .05
        shade = (.4 + .26 * r.random(count))[who][..., None] * (np.array([1.03, 1, .96]) + .06 * (r.random((count, 3)) - .5)[who])
        on = (dome > .15)[..., None]
        col = np.where(on, col * .25 + shade * .75, col) * (1 - .35 * rim[..., None])
    f1, f2, _ = cells(46, seed=41)
    f1, f2 = ragged((f1, f2), 22, 44)
    crack = smooth(3.4, .6, (f2 - f1) + 5 * (noise(1.6, seed=42, low=6) - .5)) * smooth(.5, .72, noise(2.4, seed=43))
    h -= crack * .22
    col *= 1 - .4 * crack[..., None]
    # Softened before its slopes are taken: grain a texel wide, under a sun this low, turns into black pepper.
    h = np.real(np.fft.ifft2(np.fft.fft2(h) * np.exp(-2 * (np.pi * 1.6) ** 2 * (np.fft.fftfreq(N)[:, None] ** 2 + np.fft.fftfreq(N)[None, :] ** 2))))
    nx, ny = normal(ranks(h), .06, 4)
    return np.clip(col, 0, 1), np.dstack([nx, ny, .86 + .12 * fine, ranks(h)])


def gravel():
    """Broken stone, two and a half metres a tile."""
    h = .2 * noise(2, seed=51)
    col = grey(.34 + .14 * noise(1.2, seed=52, low=12))
    for count, size, seed, lift in ((9000, 6, 61, .35), (3200, 11, 62, .6), (500, 20, 63, 1.0)):
        f1, f2, who = cells(count, seed=seed, squash=1.15)
        r = np.random.default_rng(seed)
        edge = np.clip((f2 - f1) / size, 0, 1)
        live = (r.random(count) < (.9 if size < 10 else .5))[who]
        stone = smooth(.05, .45, edge) * live * np.clip(1.3 - f1 / (size * 1.6), 0, 1)
        facet = (r.random((count, 2)) - .5)[who]
        yy, xx = np.mgrid[0:N, 0:N]
        h = np.maximum(h, stone * lift * (.75 + .4 * r.random(count)[who]))
        shade = (.36 + .4 * r.random(count))[who][..., None] * (np.array([1.04, 1, .95]) + .1 * (r.random((count, 3)) - .5)[who])
        col = np.where((stone > .25)[..., None], shade * (.75 + .25 * stone[..., None]), col)
    nx, ny = normal(h, .05, 2.5)
    return np.clip(col, 0, 1), np.dstack([nx, ny, np.full((N, N), .88), ranks(h)])


def rock():
    """Weathered sandstone in beds, three metres a tile."""
    yy = np.mgrid[0:N, 0:N][0] / N
    warp = noise(2.6, seed=71)
    beds = np.zeros((N, N))
    for k, a in ((5, .5), (11, .3), (23, .2)): beds += a * (np.abs(((yy * k + warp * k * .22) % 1) - .5) * 2) ** .6
    f1, f2, who = cells(34, seed=72, squash=2.4)
    f1, f2, who = ragged((f1, f2, who), 46, 78, low=3)
    crack = smooth(6, .5, f2 - f1) * smooth(.45, .7, noise(2.2, seed=73, low=3))
    fine = noise(1.1, seed=74, low=24)
    h = .45 * beds + .35 * noise(2, seed=75) + .12 * fine - .5 * crack + .12 * np.random.default_rng(72).random(34)[who]
    tone = .5 + .2 * (beds - .5) + .13 * (fine - .5) + .14 * (noise(2.2, seed=76) - .5)
    col = np.stack([tone * 1.03, tone, tone * .95], 2) * (1 - .45 * crack[..., None])
    nx, ny = normal(ranks(h), .10, 3)
    return np.clip(col, 0, 1), np.dstack([nx, ny, .8 + .15 * fine, ranks(h)])


def tread():
    """Chequer plate, a metre a tile."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    h = np.zeros((N, N))
    k = 12
    for flip in (0, 1):
        u, v = (xx * k + flip * .5) % 1 - .5, (yy * k + flip * .5) % 1 - .5
        s = 1 if flip else -1
        a, b = (u + s * v) * .7071, (u - s * v) * .7071
        h = np.maximum(h, np.clip(1.25 - (a / .36) ** 2 - (b / .085) ** 2, 0, 1))
    wear = noise(1.7, seed=81)
    col = grey(.46 + .13 * (wear - .5) + .12 * smooth(.4, .9, h))
    nx, ny = normal(h, .006, 1)
    return col, np.dstack([nx, ny, .62 - .22 * h * wear + .15 * (wear - .5), h])


def grille():
    """Louvres, eight to the metre."""
    yy = np.mgrid[0:N, 0:N][0] / N
    v = (yy * 8) % 1
    h = np.where(v < .62, 1 - .75 * v / .62, 0)
    h = np.asarray(Image.fromarray((h * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(1.6))).astype(float) / 255
    col = grey(np.where(v < .62, .52 - .12 * v, .07))
    nx, ny = normal(h, .035, 1)
    return col, np.dstack([nx, ny, np.full((N, N), .55), h])


def surfaces():
    c = "concrete_floor_worn_001/concrete_floor_worn_001_"
    made = {
        "concrete": photo(c + "diff_2k.jpg", c + "nor_gl_2k.jpg", c + "rough_2k.jpg", c + "disp_2k.jpg", 1.5, (.72, .95)),
        "paint": photo("Plastic018B/Plastic018B_2K-JPG_Color.jpg", "Plastic018B/Plastic018B_2K-JPG_NormalGL.jpg", "Plastic018B/Plastic018B_2K-JPG_Roughness.jpg", None, .9, (.42, .72)),
        "steel": photo("Metal038/Metal038_2K-JPG_Color.jpg", "Metal038/Metal038_2K-JPG_NormalGL.jpg", "Metal038/Metal038_2K-JPG_Roughness.jpg", None, 1.1, (.3, .62)),
        "dark": photo("Metal046B/Metal046B_2K-JPG_Color.jpg", "Metal046B/Metal046B_2K-JPG_NormalGL.jpg", "Metal046B/Metal046B_2K-JPG_Roughness.jpg", None, .35, (.45, .8)),
        "tread": tread(), "grille": grille(),
        "cloth": photo("Fabric063/Fabric063_2K-JPG_Color.jpg", "Fabric063/Fabric063_2K-JPG_NormalGL.jpg", "Fabric063/Fabric063_2K-JPG_Roughness.jpg", None, .6, (.8, .95)),
        "rock": rock(), "dirt": dirt(), "gravel": gravel(),
    }
    a = np.vstack([made[k][0] for k in LAYERS])
    s = np.vstack([made[k][1] for k in LAYERS])
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("uint8"), "RGB").save("site_albedo.png", optimize=True)
    Image.fromarray((np.clip(s, 0, 1) * 255 + .5).astype("uint8"), "RGBA").save("site_surface.png", optimize=True)

    grime = load("SurfaceImperfections017/SurfaceImperfections017_2K-JPG_Opacity.jpg", "L")
    Image.fromarray((np.dstack([noise(2.0, seed=91), noise(1.2, seed=92, low=8), ranks(grime)]) * 255).astype("uint8"), "RGB").save("site_noise.png", optimize=True)


# Decals ------------------------------------------------------------------------------------------------------------------------

def decals():
    """A sheet of 2048 in cells of 256; the table in SiteDecals.cs says what is where."""
    S, C = 2048, 256
    sheet = Image.new("RGBA", (S, S), (255, 255, 255, 0))

    def font(size, weight=b"Bold Condensed"):
        f = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", size)
        f.set_variation_by_name(weight)
        return f

    def stencil(text, w, h, size, colour=(236, 232, 220), weight=b"Bold Condensed"):
        """Lettering with the bridges a cut stencil has, a little worn."""
        k = 2
        im = Image.new("L", (w * k, h * k), 0)
        d = ImageDraw.Draw(im)
        f = font(size * k, weight)
        x0, y0, x1, y1 = d.textbbox((0, 0), text, font=f)
        x = (w * k - (x1 - x0)) / 2 - x0
        for ch in text:
            d.text((x, (h * k - (y1 - y0)) / 2 - y0), ch, font=f, fill=255)
            cw = d.textlength(ch, font=f)
            if ch in "ABDOPQR0469":
                d.rectangle([x + cw / 2 - size * k * .028, 0, x + cw / 2 + size * k * .028, h * k], fill=0)
            x += cw
        a = np.asarray(im.resize((w, h), Image.LANCZOS)).astype(float) / 255
        a *= .55 + .45 * smooth(.16, .34, worn[:h, :w])
        return tint(a, colour)

    def tint(a, colour):
        out = np.zeros(a.shape + (4,), "uint8")
        out[..., :3] = colour
        out[..., 3] = np.clip(a * 255, 0, 255)
        return Image.fromarray(out, "RGBA")

    def put(im, cx, cy): sheet.paste(im, (int(cx * C), int(cy * C)))

    worn = np.tile(noise(1.3, seed=101), (2, 2))
    white, amber, black, red = (236, 232, 220), (232, 150, 38), (22, 22, 24), (206, 54, 36)

    def label(number, name, w=1024, h=256):
        """How the station marks a building: its number, a bar, its name spaced wide over a rule with a run of ticks. One to a building."""
        k = 2
        im = Image.new("L", (w * k, h * k), 0)
        d = ImageDraw.Draw(im)
        u = h * k / 256
        f = font(int(236 * u), b"Bold")
        x0, y0, x1, y1 = d.textbbox((0, 0), number, font=f)
        d.text((14 * u - x0, 128 * u - (y0 + y1) / 2), number, font=f, fill=255)
        x = 14 * u + (x1 - x0) + 30 * u
        d.rectangle([x, 40 * u, x + 13 * u, 216 * u], fill=255)
        x += 44 * u
        # As large as fits: it has to be read from the height the game is played at.
        for size in range(150, 60, -4):
            f, gap = font(int(size * u), b"Bold SemiCondensed"), 7 * u
            if x + sum(d.textlength(ch, font=f) + gap for ch in name) < w * k - 10 * u: break
        left = x
        for ch in name:
            d.text((x, 164 * u), ch, font=f, fill=255, anchor="ls")
            x += d.textlength(ch, font=f) + gap
        x -= gap
        d.rectangle([left, 180 * u, x, 187 * u], fill=255)
        r = np.random.default_rng(sum(map(ord, name)))
        t = left
        while t < x - 14 * u:
            wide = float(r.choice([5, 5, 11, 20])) * u
            d.rectangle([t, 197 * u, min(t + wide, x), 216 * u], fill=235)
            t += wide + float(r.choice([6, 9, 15])) * u
        a = np.asarray(im.resize((w, h), Image.LANCZOS)).astype(float) / 255
        return tint(a * (.62 + .38 * smooth(.16, .34, worn[:h, :w])), white)

    def glyph(draw):
        im = Image.new("L", (1024, 1024), 0)
        draw(ImageDraw.Draw(im))
        return tint(np.asarray(im.resize((256, 256), Image.LANCZOS)) / 255 * (.62 + .38 * smooth(.15, .35, worn[:256, :256])), white)

    def ring(d, n, r, fill, turn=0.0):
        d.polygon([(512 + r * np.cos(turn + 2 * np.pi * i / n), 512 + r * np.sin(turn + 2 * np.pi * i / n)) for i in range(n)], fill=fill)

    def freight(d):
        ring(d, 8, 480, 255, np.pi / 8); ring(d, 8, 420, 0, np.pi / 8)
        for y in (330, 480, 630): d.polygon([(300, y + 90), (512, y - 50), (724, y + 90), (724, y + 160), (512, y + 20), (300, y + 160)], fill=255 if y == 330 else 150)

    def flame(d):
        ring(d, 4, 500, 255); ring(d, 4, 430, 0)
        d.polygon([(512, 230), (640, 420), (680, 580), (610, 720), (512, 770), (414, 720), (344, 580), (430, 520), (440, 400)], fill=255)
        d.polygon([(520, 520), (580, 640), (512, 710), (446, 640)], fill=0)

    def drop(d):
        ring(d, 48, 480, 255); ring(d, 48, 415, 0)
        d.polygon([(512, 220), (660, 500), (664, 600), (610, 700), (512, 740), (414, 700), (360, 600), (364, 500)], fill=255)

    # Rows 0 and 1: a line to a building, 1024 by 256 each.
    put(label("07", "KESTREL"), 0, 0)
    put(label("01", "COMMAND"), 4, 0)
    # The barracks' plates are narrow, so theirs is stacked.
    im = Image.new("L", (1024, 512), 0)
    d = ImageDraw.Draw(im)
    f = font(400, b"Bold")
    x0, y0, x1, y1 = d.textbbox((0, 0), "02", font=f)
    d.text((40 - x0, 20 - y0), "02", font=f, fill=255)
    d.rectangle([40 + x1 - x0 + 50, 20, 40 + x1 - x0 + 76, 20 + y1 - y0], fill=255)
    for t in range(6): d.rectangle([40 + x1 - x0 + 120, 20 + t * 52, 40 + x1 - x0 + 120 + (260, 90, 180, 260, 60, 140)[t], 20 + t * 52 + 24], fill=235)
    f = font(172, b"Bold")
    x = 40
    for ch in "BARRACKS": d.text((x, 330), ch, font=f, fill=255); x += d.textlength(ch, font=f) + 14
    a = np.asarray(im.resize((512, 256), Image.LANCZOS)) / 255
    put(tint(a * (.62 + .38 * smooth(.16, .34, worn[:256, :512])), white), 0, 1)
    put(label("03", "GENERATOR"), 4, 1)
    # Row 2: signs without words, and three shorter markings.
    put(glyph(freight), 0, 2)
    put(glyph(flame), 1, 2)
    put(label("04", "GATEHOUSE", 512, 128), 2, 2)
    put(stencil("K7-219", 512, 128, 118, weight=b"SemiBold"), 2, 2.5)
    put(glyph(drop), 4, 2)
    stop = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    d = ImageDraw.Draw(stop)
    d.rounded_rectangle([20, 20, 1004, 1004], 90, fill=red + (255,))
    ring(d, 8, 400, white + (255,), np.pi / 8); ring(d, 8, 320, red + (255,), np.pi / 8)
    d.rectangle([330, 462, 694, 562], fill=white + (255,))
    put(stop.resize((256, 256), Image.LANCZOS), 5, 2)
    put(stencil("PAD 2", 512, 256, 178, weight=b"SemiBold"), 6, 2)
    # Row 3: figures.
    for i, t in enumerate(("01", "02", "03", "04", "05", "06")): put(stencil(t, 256, 256, 230), i, 3)
    put(stencil("CORE", 512, 256, 235, amber), 6, 3)

    # Row 4: hazard stripes (1024), a warning plate, an arrow, a badge.
    yy, xx = np.mgrid[0:256, 0:1024]
    stripes = ((xx + yy) // 64) % 2
    a = (.75 + .25 * smooth(.12, .3, worn[:256, :1024]))
    im = np.zeros((256, 1024, 4), "uint8")
    im[..., :3] = np.where(stripes[..., None] == 1, amber, black)
    im[..., 3] = a * 255
    put(Image.fromarray(im, "RGBA"), 0, 4)

    plate = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    d = ImageDraw.Draw(plate)
    d.rounded_rectangle([14, 14, 242, 242], 18, fill=amber + (255,), outline=black + (255,), width=10)
    d.polygon([(128, 38), (226, 208), (30, 208)], fill=black + (255,))
    d.polygon([(136, 82), (102, 150), (127, 150), (115, 196), (156, 132), (131, 132), (147, 82)], fill=amber + (255,))
    put(plate, 4, 4)

    arrow = np.zeros((256, 256))
    im = Image.fromarray(arrow.astype("uint8"))
    d = ImageDraw.Draw(im)
    for k in (0, 78): d.polygon([(40, 128 + k), (128, 40 + k), (216, 128 + k), (216, 172 + k), (128, 84 + k), (40, 172 + k)], fill=255)
    put(tint(np.asarray(im) / 255 * (.6 + .4 * smooth(.15, .35, worn[:256, :256])), white), 5, 4)

    # The station's badge: a stooping kestrel in a ring.
    im = Image.new("L", (1024, 1024), 0)
    d = ImageDraw.Draw(im)
    d.ellipse([60, 60, 964, 964], fill=255)
    d.ellipse([130, 130, 894, 894], fill=0)
    d.polygon([(512, 800), (440, 560), (180, 330), (470, 440), (512, 250), (554, 440), (844, 330), (584, 560)], fill=255)
    d.rectangle([486, 40, 538, 150], fill=0)
    put(tint(np.asarray(im.resize((512, 512), Image.LANCZOS)) / 255 * (.55 + .45 * smooth(.15, .35, worn[:512, :512])), white), 6, 4)

    # Row 5: small plates and readouts.
    def small(text, colour, back):
        p = Image.new("RGBA", (256, 128), (0, 0, 0, 0))
        dd = ImageDraw.Draw(p)
        dd.rounded_rectangle([6, 6, 250, 122], 10, fill=back + (255,))
        dd.multiline_text((128, 64), text, font=font(44), fill=colour + (255,), anchor="mm", align="center", spacing=2)
        return p
    put(small("EAR\nPROTECTION", white, (30, 80, 130)), 0, 5.5)
    put(small("NO STEP", black, amber), 1, 5)
    put(small("HIGH\nVOLTAGE", amber, black), 1, 5.5)
    # Screens.
    for i in range(4):
        p = Image.new("RGBA", (256, 256), (4, 16, 22, 255))
        dd = ImageDraw.Draw(p)
        r = np.random.default_rng(200 + i)
        ink = [(90, 230, 240, 255), (255, 170, 60, 255), (120, 235, 170, 255), (90, 200, 255, 255)][i]
        dim = tuple(int(c * .35) for c in ink[:3]) + (255,)
        for y in range(16, 256, 24): dd.line([8, y, 248, y], fill=(10, 40, 50, 255))
        if i == 0:
            for q in (100, 70, 40): dd.ellipse([128 - q, 128 - q, 128 + q, 128 + q], outline=dim, width=3)
            dd.pieslice([28, 28, 228, 228], 290, 330, fill=dim)
            for _ in range(7): x, y = r.integers(50, 206, 2); dd.ellipse([x - 5, y - 5, x + 5, y + 5], fill=ink)
        elif i == 1:
            for x in range(18, 240, 20): dd.rectangle([x, 236 - int(r.integers(30, 190)), x + 12, 236], fill=ink if r.random() > .3 else dim)
        elif i == 2:
            for y in range(18, 240, 16): dd.rectangle([16, y, 16 + int(r.integers(40, 210)), y + 7], fill=ink if r.random() > .4 else dim)
        else:
            y = 128 + np.cumsum(r.normal(0, 9, 60)); y = np.clip(y - y.mean() + 128, 20, 236)
            dd.line([(10 + k * 4, float(v)) for k, v in enumerate(y)], fill=ink, width=5)
            dd.rectangle([14, 14, 110, 40], fill=dim); dd.rectangle([150, 200, 242, 238], outline=ink, width=3)
        put(p, 2 + i, 5)

    # Rows 6 and 7: dirt. Runs down a wall, an oil stain, scorch, cracks.
    yy, xx = np.mgrid[0:512, 0:512] / 512
    streak = np.repeat(noise(1.0, seed=111, low=4)[:1, :512], 512, 0)
    length = .25 + .75 * np.repeat(noise(1.2, seed=112, low=3)[:1, :512], 512, 0)
    a = smooth(.45, .9, streak) * np.clip(1 - yy / length, 0, 1) ** 1.3 * smooth(0, .08, xx) * smooth(1, .92, xx) * (.6 + .4 * worn[:512, :512])
    put(tint(a * .8, (46, 36, 28)), 0, 6)
    d = np.hypot(xx - .5, yy - .5) * 2 + .7 * (noise(2.2, seed=113)[:512, :512] - .5)
    put(tint(smooth(.8, .35, d) * (.55 + .3 * worn[:512, :512]), (20, 18, 17)), 2, 6)
    put(tint(smooth(.95, .05, d) ** 1.6 * .85, (24, 21, 20)), 4, 6)
    f1, f2, _ = cells(26, n=1024, seed=114)
    a = smooth(3.2, .8, (f2 - f1) + 4 * (noise(1.6, seed=115, low=6) - .5))[:512, :512] * smooth(1, .5, np.hypot(xx - .5, yy - .5) * 2)
    put(tint(a * .85, (30, 27, 25)), 6, 6)
    sheet.save("site_decals.png", optimize=True)


# "decals" alone redraws the lettering, which takes a second; the surfaces take a minute and need the photographs.
if "decals" not in sys.argv: surfaces()
decals()
