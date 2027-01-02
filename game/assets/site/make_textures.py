"""Makes the outpost's textures: python make_textures.py <the sgt_morgan assets/textures folder> <the Poly Haven textures folder>.

Surfaces go into two sheets, four squares across, that Godot imports as texture arrays, one square a layer (see LAYERS):
  site_albedo.webp  colour as a multiplier: mid grey leaves the paint in the mesh alone
  site_surface.webp normal x, normal y, roughness, height
Nearly all of them are CC0 scans, shrunk and evened out so that the repeat does not show; chequer plate and louvres are drawn here.
site_decals.png is lettering and marks. site_blades.png is eight blades of grass side by side, root at the top.
"""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SRC, SCANS = (sys.argv[1:3] + ["", ""])[:2]
N = 1024
LAYERS = ["concrete", "paint", "steel", "dark", "tread", "grille", "cloth", "rock", "dirt", "gravel",
          "container", "sheet", "iron", "cast", "blockwork", "asphalt", "slabwall", "rust", "straw", "peeling",
          "packed", "mire", "grit", "boulder"]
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


def photo(colour, nor, rough, height=None, strength=1.0, rough_to=(.35, .8), keep=.35):
    a = even(load(colour), strength, keep)
    n = load(nor)
    r = load(rough, "L")
    lo, hi = np.percentile(r, [2, 98])
    r = rough_to[0] + np.clip((r - lo) / max(hi - lo, .02), 0, 1) * (rough_to[1] - rough_to[0])
    h = load(height, "L") if height else a.mean(2)
    return a, np.dstack([n[..., 0], n[..., 1], r, ranks(h)])


def grey(v): return np.repeat(v[..., None], 3, 2)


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


def straw():
    """Dead grass from above, two metres and a half a tile: blades flopped out of their roots, the later over the earlier and lighter for it."""
    r = np.random.default_rng(6)
    im, high = Image.new("F", (N, N), .20), Image.new("F", (N, N), 0)
    d, e = ImageDraw.Draw(im), ImageDraw.Draw(high)
    for t in range(900):
        x, y = r.random(2) * N
        way, up = r.random() * 6.283, (t / 900) ** .7
        for _ in range(26):
            a, l = way + r.normal(0, 1.1), N * r.uniform(.03, .10)
            x0, y0 = x + r.normal(0, N * .012), y + r.normal(0, N * .012)
            x1, y1 = x0 + np.cos(a) * l * .55, y0 + np.sin(a) * l * .55
            a += r.normal(0, .5)
            x2, y2 = x1 + np.cos(a) * l * .45, y1 + np.sin(a) * l * .45
            v = .24 + .42 * up * r.uniform(.6, 1.25)
            for ox in (-N, 0, N):
                for oy in (-N, 0, N):
                    if not (-N * .12 < x + ox < N * 1.12 and -N * .12 < y + oy < N * 1.12): continue
                    at = [(x0 + ox, y0 + oy), (x1 + ox, y1 + oy), (x2 + ox, y2 + oy)]
                    d.line(at[:2], fill=v * .72, width=3); d.line(at[1:], fill=v, width=2)
                    e.line(at, fill=.2 + .8 * up, width=3)
    v = np.asarray(im).astype(float)
    a = even(grey(v), 1.5, 1)
    h = np.asarray(high.convert("F")).astype(float)
    nx, ny = normal(h, .012, 1)
    return a, np.dstack([nx, ny, np.full((N, N), .92), h])


def scan(name, strength=1.0, keep=.35, rough_to=(.7, .95)):
    """One of the Poly Haven scans, as the rest."""
    global SRC
    home, SRC = SRC, SCANS
    c = f"{name}/{name}_"
    made = photo(c + "diff_2k.jpg", c + "nor_gl_2k.jpg", c + "rough_2k.jpg", c + "disp_2k.jpg", strength, rough_to, keep)
    SRC = home
    return made


def surfaces():
    c = "concrete_floor_worn_001/concrete_floor_worn_001_"
    made = {
        "concrete": photo(c + "diff_2k.jpg", c + "nor_gl_2k.jpg", c + "rough_2k.jpg", c + "disp_2k.jpg", 1.5, (.72, .95)),
        "paint": scan("green_metal_rust", 1.0, .10, (.42, .75)),
        "steel": photo("Metal038/Metal038_2K-JPG_Color.jpg", "Metal038/Metal038_2K-JPG_NormalGL.jpg", "Metal038/Metal038_2K-JPG_Roughness.jpg", None, 1.1, (.3, .62)),
        "dark": photo("Metal046B/Metal046B_2K-JPG_Color.jpg", "Metal046B/Metal046B_2K-JPG_NormalGL.jpg", "Metal046B/Metal046B_2K-JPG_Roughness.jpg", None, .35, (.45, .8)),
        "tread": tread(), "grille": grille(),
        "cloth": photo("Fabric063/Fabric063_2K-JPG_Color.jpg", "Fabric063/Fabric063_2K-JPG_NormalGL.jpg", "Fabric063/Fabric063_2K-JPG_Roughness.jpg", None, .6, (.8, .95)),
        "rock": scan("rock_face_03", 1.2, .5), "dirt": scan("dry_ground_rocks", 1.0, .5), "gravel": scan("brown_mud_dry", 1.0, .5),
        "container": scan("container_side", 1.2, .1, (.5, .8)), "sheet": scan("box_profile_metal_sheet", 1.2, .1, (.5, .8)), "iron": scan("worn_corrugated_iron", 1.0, .6, (.5, .85)),
        "cast": scan("concrete_wall_006", 1.0, .6), "blockwork": scan("concrete_pavement", 1.1, .4), "asphalt": scan("tarred_gravel", 1.2, .3, (.75, .95)),
        "slabwall": scan("concrete_slab_wall", 1.0, .6), "rust": scan("rusty_painted_metal", 1.0, 1.0, (.6, .95)), "straw": straw(),
        "peeling": scan("painted_concrete", 1.0, .25, (.5, .9)),
        "packed": scan("sandy_gravel", 1.6, .4), "mire": scan("muddy_tracks", 1.5, .5, (.55, .95)), "grit": scan("gravelly_sand", 1.2, .4), "boulder": scan("rock_boulder_dry", 1.2, .6),
    }

    def sheet(k):
        rows = [np.hstack([made[n][k] for n in LAYERS[i:i + 4]]) for i in range(0, len(LAYERS), 4)]
        return (np.clip(np.vstack(rows), 0, 1) * 255 + .5).astype("uint8")
    Image.fromarray(sheet(0), "RGB").save("site_albedo.webp", quality=90, method=5)
    Image.fromarray(sheet(1), "RGBA").save("site_surface.webp", quality=92, method=5, exact=True)

    grime = load("SurfaceImperfections017/SurfaceImperfections017_2K-JPG_Opacity.jpg", "L")
    Image.fromarray((np.dstack([noise(2.0, seed=91), noise(1.2, seed=92, low=8), ranks(grime)]) * 255).astype("uint8"), "RGB").save("site_noise.png", optimize=True)


# Decals ------------------------------------------------------------------------------------------------------------------------

def stuck_up(put, plate, font):
    """What hangs indoors: signs, a plan, two sheets that people fill in, and the front of a panel. All of it could be read, and none of it need be."""
    white, black, red, green, blue, cream = (214, 210, 200), (34, 33, 32), (150, 48, 38), (62, 104, 78), (64, 88, 112), (206, 202, 188)
    # Nothing rains on these.
    clean = lambda *a: plate(*a, grime=.16)
    ink = lambda c: c + (255,)

    def fire(d, k):
        d.text((128 * k, 52 * k), "FIRE POINT", font=font(42 * k), fill=ink(white), anchor="mm")
        d.rounded_rectangle([84 * k, 104 * k, 124 * k, 222 * k], 12 * k, fill=ink(white))
        d.rectangle([96 * k, 90 * k, 112 * k, 106 * k], fill=ink(white))
        d.line([(108 * k, 92 * k), (146 * k, 92 * k), (152 * k, 132 * k)], fill=ink(white), width=7 * k)
        d.polygon([(178 * k, 120 * k), (198 * k, 158 * k), (196 * k, 200 * k), (172 * k, 218 * k), (152 * k, 200 * k), (152 * k, 166 * k), (166 * k, 176 * k)], fill=ink(white))
    put(clean(256, 256, red, white, fire), 3, 1)

    def out(d, k):
        d.rectangle([150 * k, 44 * k, 222 * k, 156 * k], fill=ink(white))
        d.ellipse([86 * k, 40 * k, 108 * k, 62 * k], fill=ink(white))
        for line in (((94, 66), (84, 106)), ((84, 106), (112, 126), (106, 156)), ((84, 106), (66, 128), (40, 130)), ((94, 70), (120, 84), (136, 76)), ((92, 70), (66, 76), (56, 96))):
            d.line([(x * k, y * k) for x, y in line], fill=ink(white), width=11 * k, joint="curve")
        d.text((128 * k, 204 * k), "WAY OUT", font=font(46 * k), fill=ink(white), anchor="mm")
    put(clean(256, 256, green, white, out), 4, 1)

    def staff(d, k):
        d.rectangle([10 * k, 10 * k, 246 * k, 84 * k], fill=ink(blue))
        d.text((128 * k, 47 * k), "NOTICE", font=font(44 * k), fill=ink(white), anchor="mm")
        for n, t in enumerate(("WATCH STAFF ONLY", "BEYOND THIS POINT", "SIGN IN AND OUT")): d.text((128 * k, (120 + 40 * n) * k), t, font=font(24 * k), fill=ink(black), anchor="mm")
    put(clean(256, 256, white, None, staff), 6, 3)

    def circuits(d, k):
        r = np.random.default_rng(301)
        d.text((16 * k, 14 * k), "CIRCUITS  DB-4", font=font(20 * k), fill=ink(black))
        names = ("LIGHTS CORRIDOR", "LIGHTS STORE", "SOCKETS N", "SOCKETS S", "FANS", "SPARE", "RELAY A", "RELAY B", "DOORS", "HEATERS", "SPARE", "GATE", "ALARM")
        for n, t in enumerate(names):
            y = (46 + 15 * n) * k
            d.line([(14 * k, y), (242 * k, y)], fill=(130, 126, 116, 255), width=k)
            d.text((18 * k, y + k), f"{n + 1:02d}", font=font(12 * k), fill=ink(black))
            d.text((52 * k, y + k), t, font=font(12 * k), fill=ink(blue if r.random() < .3 else black))
            d.text((204 * k, y + k), str(int(r.choice([6, 10, 16, 32]))), font=font(12 * k), fill=ink(black))
        d.line([(50 * k, 128 * k), (150 * k, 124 * k)], fill=ink(red), width=2 * k)
    put(clean(256, 256, cream, None, circuits), 7, 3)

    def plan(d, k):
        d.rectangle([10 * k, 10 * k, 246 * k, 48 * k], fill=ink(green))
        d.text((128 * k, 29 * k), "IN CASE OF FIRE", font=font(25 * k), fill=ink(white), anchor="mm")
        wall = lambda *p: d.line([(x * k, y * k) for x, y in p], fill=ink(black), width=3 * k)
        wall((22, 64), (234, 64), (234, 122), (168, 122), (168, 172), (22, 172), (22, 64))
        wall((22, 110), (234, 110)); wall((22, 122), (168, 122)); wall((94, 64), (94, 110)); wall((162, 64), (162, 110)); wall((94, 122), (94, 172))
        d.line([(70 * k, 90 * k), (70 * k, 116 * k), (30 * k, 116 * k)], fill=ink(green), width=4 * k)
        d.line([(130 * k, 90 * k), (130 * k, 116 * k), (200 * k, 116 * k), (200 * k, 134 * k)], fill=ink(green), width=4 * k)
        d.ellipse([124 * k, 76 * k, 136 * k, 88 * k], fill=ink(red))
        for n, w in enumerate((190, 204, 150, 176)): d.rectangle([22 * k, (186 + 14 * n) * k, (22 + w) * k, (191 + 14 * n) * k], fill=(112, 110, 104, 255))
    put(clean(256, 256, white, None, plan), 6, 4)

    def sheet_of(title, colour, cols, rows, seed, cross):
        def draw(d, k):
            r = np.random.default_rng(seed)
            d.rectangle([0, 0, 256 * k, 44 * k], fill=ink(colour))
            d.text((16 * k, 22 * k), title, font=font(26 * k), fill=ink(white), anchor="lm")
            x0, y0, w, h = 14, 58, 228 / cols, 184 / rows
            for a in range(cols + 1): d.line([((x0 + a * w) * k, y0 * k), ((x0 + a * w) * k, (y0 + 184) * k)], fill=(140, 136, 126, 255), width=k)
            for b in range(rows + 1): d.line([(x0 * k, (y0 + b * h) * k), ((x0 + 228) * k, (y0 + b * h) * k)], fill=(140, 136, 126, 255), width=k)
            for b in range(rows):
                for a in range(cols):
                    x, y, n = x0 + a * w, y0 + b * h, b * cols + a
                    if cross:
                        if n < 31: d.text(((x + 4) * k, (y + 2) * k), str(n + 1), font=font(14 * k), fill=ink(black))
                        if n < 12: d.line([((x + 5) * k, (y + h - 5) * k), ((x + w - 5) * k, (y + 5) * k)], fill=ink(red), width=3 * k)
                    elif r.random() < (.95 if a == 0 else .5):
                        q = [((x + 4 + (w - 9) * i / 7) * k, (y + h * .55 + r.normal(0, h * .16)) * k) for i in range(8)]
                        d.line(q, fill=(52, 60, 96, 255), width=2 * k, joint="curve")
        return draw
    put(clean(256, 256, cream, None, sheet_of("WATCHES", (92, 90, 84), 5, 9, 303, False)), 7, 4)
    put(clean(256, 256, white, None, sheet_of("JANUARY", (122, 60, 46), 7, 5, 304, True)), 6, 5)

    def panel(d, k):
        d.rectangle([0, 0, 256 * k, 256 * k], fill=(74, 77, 77, 255))
        for n in range(2):
            x = 20 + 112 * n
            d.rectangle([x * k, 18 * k, (x + 96) * k, 84 * k], fill=(208, 206, 196, 255), outline=ink(black), width=3 * k)
            d.arc([(x + 12) * k, 32 * k, (x + 84) * k, 104 * k], 205, 335, fill=ink(black), width=2 * k)
            a = np.radians(232 + 46 * n)
            d.line([((x + 48) * k, 78 * k), ((x + 48 + 40 * np.cos(a)) * k, (78 + 40 * np.sin(a)) * k)], fill=ink(red), width=2 * k)
        for b in range(2):
            for a in range(6):
                x, y = 20 + 37 * a, 104 + 62 * b
                d.rectangle([x * k, y * k, (x + 28) * k, (y + 40) * k], fill=(38, 39, 39, 255))
                d.rectangle([(x + 9) * k, (y + (4 if (a * 3 + b) % 5 else 20)) * k, (x + 19) * k, (y + (20 if (a * 3 + b) % 5 else 36)) * k], fill=(150, 150, 142, 255))
                d.rectangle([x * k, (y + 44) * k, (x + 28) * k, (y + 51) * k], fill=(196, 192, 178, 255))
        d.text((20 * k, 232 * k), "RELAY SUPPLY  400 V", font=font(16 * k), fill=ink(white))
    put(clean(256, 256, (74, 77, 77), None, panel), 7, 5)


def decals():
    """A sheet of 2048 in cells of 256; the table in Kit.cs (Marks) says what is where. Small, worn, and only what somebody had a reason to put there."""
    S, C = 2048, 256
    sheet = Image.new("RGBA", (S, S), (255, 255, 255, 0))
    worn = np.tile(noise(1.3, seed=101), (2, 2))
    white, black, red, yellow = (214, 210, 200), (30, 29, 28), (150, 48, 38), (196, 158, 62)

    def font(size, weight=b"SemiBold"):
        f = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", size)
        f.set_variation_by_name(weight)
        return f

    def tint(a, colour):
        out = np.zeros(a.shape + (4,), "uint8")
        out[..., :3] = colour
        out[..., 3] = np.clip(a * 255, 0, 255)
        return Image.fromarray(out, "RGBA")

    def put(im, cx, cy): sheet.paste(im, (int(cx * C), int(cy * C)))

    def lettering(lines, w, h, colour=white, weight=b"SemiBold", bridges=False, wear=.5, left=True):
        """Lines of (text, size, from the left, from the top), sprayed or stuck on, and rubbed since."""
        k = 2
        im = Image.new("L", (w * k, h * k), 0)
        d = ImageDraw.Draw(im)
        for text, size, x, y in lines:
            f = font(size * k, weight)
            for ch in text:
                d.text((x * k, y * k), ch, font=f, fill=255)
                cw = d.textlength(ch, font=f)
                if bridges and ch in "ABDOPQR0469": d.rectangle([x * k + cw / 2 - size * k * .03, y * k, x * k + cw / 2 + size * k * .03, (y + size * 1.2) * k], fill=0)
                x += cw / k + size * .03
        a = np.asarray(im.resize((w, h), Image.LANCZOS)).astype(float) / 255
        return tint(a * (1 - wear + wear * smooth(.18, .42, worn[:h, :w])), colour)

    def plate(w, h, back, edge=None, draw=None, grime=.38):
        k = 4
        im = Image.new("RGBA", (w * k, h * k), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        d.rounded_rectangle([3 * k, 3 * k, (w - 3) * k, (h - 3) * k], 8 * k, fill=back + (255,), outline=edge + (255,) if edge else None, width=5 * k)
        if draw: draw(d, k)
        a = np.asarray(im.resize((w, h), Image.LANCZOS)).astype(float)
        grime = 1 - grime + grime * smooth(.1, .6, worn[40:40 + h, 90:90 + w])[..., None]
        a[..., :3] *= grime
        return Image.fromarray(a.astype("uint8"), "RGBA")

    # Rows 0 and 1: what is written on freight containers, four owners' numbers and four tables of weights.
    for i, (owner, number, kind) in enumerate((("KTLU 204117", "3", "22G1"), ("HNSU 881402", "6", "22G1"), ("GRDU 550963", "1", "22G1"), ("KTLU 318840", "9", "22G1"), ("ORVU 117305", "8", "22G1"), ("HNSU 440276", "2", "22G1"))):
        put(lettering([(owner, 66, 8, 8), (number, 66, 446, 8), (kind, 46, 330, 80)], 512, 128, wear=.65), *(((i % 2) * 2, (i // 2) * .5) if i < 4 else (2, 5 + (i - 4) * .5)))
        if i > 3: continue
        r = np.random.default_rng(i)
        put(lettering([(a + f"  {int(r.integers(2100, 30480)):>6} KG  {int(r.integers(4900, 67200)):>6} LB", 21, 8, 4 + 24 * n) for n, a in enumerate(("MAX GROSS", "TARE     ", "NET      ", "CU CAP   "))], 512, 128, wear=.6, weight=b"Regular"), 4 + (i % 2) * 2, (i // 2) * .5)
    # Row 1: a notice for the fence, a small voltage plate, a flammable one, a map and three sheets of paper.
    def notice(d, k):
        d.rectangle([10 * k, 10 * k, 246 * k, 74 * k], fill=red + (255,))
        d.text((128 * k, 42 * k), "RESTRICTED AREA", font=font(27 * k), fill=white + (255,), anchor="mm")
        for n, t in enumerate(("NO ENTRY WITHOUT", "AUTHORITY.", "PHOTOGRAPHY", "PROHIBITED.")): d.text((128 * k, (102 + 32 * n) * k), t, font=font(26 * k), fill=black + (255,), anchor="mm")
    put(plate(256, 256, white, black, notice), 0, 1)

    def volts(d, k):
        d.polygon([(128 * k, 34 * k), (222 * k, 204 * k), (34 * k, 204 * k)], fill=yellow + (255,), outline=black + (255,), width=9 * k)
        d.polygon([(136 * k, 84 * k), (104 * k, 146 * k), (127 * k, 146 * k), (116 * k, 190 * k), (154 * k, 130 * k), (131 * k, 130 * k), (146 * k, 84 * k)], fill=black + (255,))
    put(plate(256, 256, (188, 184, 172), None, volts), 1, 1)

    def flame(d, k):
        d.polygon([(128 * k, 10 * k), (246 * k, 128 * k), (128 * k, 246 * k), (10 * k, 128 * k)], fill=red + (255,), outline=white + (255,), width=6 * k)
        d.polygon([(128 * k, 60 * k), (160 * k, 110 * k), (166 * k, 146 * k), (150 * k, 176 * k), (106 * k, 176 * k), (90 * k, 146 * k), (100 * k, 116 * k), (114 * k, 128 * k)], fill=white + (255,))
    im = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    flame(ImageDraw.Draw(im), 4)
    put(im.resize((256, 256), Image.LANCZOS), 2, 1)

    stuck_up(put, plate, font)
    h = noise(3.0, seed=121)[:512, :512]
    lines = np.abs((h * 26) % 1 - .5) * 2
    chart = np.dstack([.80 - .10 * h, .80 - .05 * h, .70 - .14 * h]) * np.where(lines > .93, .74, 1)[..., None]
    chart[::64] *= .82
    chart[:, ::64] *= .82
    im = Image.fromarray((np.clip(chart, 0, 1) * 255).astype("uint8"), "RGB").convert("RGBA")
    d = ImageDraw.Draw(im)
    d.line([(40, 470), (120, 360), (230, 330), (300, 210), (420, 170), (490, 60)], fill=(150, 60, 45, 255), width=5)
    d.rectangle([0, 0, 511, 511], outline=(226, 222, 208, 255), width=16)
    put(im, 4, 4)
    for i in range(3):
        im = Image.new("RGBA", (256, 256), (222, 219, 208, 255))
        d = ImageDraw.Draw(im)
        r = np.random.default_rng(130 + i)
        d.rectangle([24, 20, 24 + int(r.integers(60, 150)), 32], fill=(60, 58, 56, 255))
        for y in range(50, 236, 13):
            if r.random() < .85: d.rectangle([24, y, 24 + int(r.integers(90, 208)), y + 4], fill=(120, 118, 114, 255))
        if i == 1: d.rectangle([120, 120, 226, 214], fill=(150, 152, 148, 255), outline=(70, 70, 70, 255))
        put(im, 5 + i, 1)

    # Row 2: a tail number, warnings stencilled on machines, a yellow line and a white one.
    put(lettering([("K7-219", 92, 20, 8)], 512, 128, wear=.45, bridges=True), 2, 2.5)
    put(lettering([("NO STEP", 88, 20, 14)], 512, 128, wear=.55), 4, 2.5)
    put(lettering([("DANGER  KEEP CLEAR", 44, 12, 34)], 512, 128, red, wear=.4), 6, 2.5)
    put(lettering([("DIESEL", 96, 24, 8)], 512, 128, wear=.6, bridges=True), 0, 2.5)
    for i, colour in enumerate(((188, 154, 74), (206, 202, 192))):
        a = smooth(.30, .52, .55 * np.tile(noise(1.5, seed=140 + i), (2, 2))[:128, :1024] + .45 * worn[:128, :1024])
        edge = smooth(0, 7, np.minimum(np.arange(128), 127 - np.arange(128)) - 4 * worn[0:128, 0])[:, None]
        put(tint(a * edge * .85, colour), 4 * i, 2)
    # Row 3: figures, stencilled.
    for i, t in enumerate(("01", "02", "03", "04", "05", "06")): put(lettering([(t, 200, 18, 4)], 256, 256, wear=.7, bridges=True), i, 3)

    # Row 4: screens as they really are: a grey window or two, a trace, a list, one that is off.
    for i in range(4):
        im = Image.new("RGBA", (256, 256), (26, 30, 34, 255))
        d = ImageDraw.Draw(im)
        r = np.random.default_rng(200 + i)
        ink, dim = (168, 176, 178, 255), (84, 94, 98, 255)
        d.rectangle([0, 0, 255, 16], fill=(58, 66, 72, 255))
        if i == 0:
            d.rectangle([10, 28, 160, 240], fill=(44, 54, 56, 255))
            for q in (66, 44, 22): d.ellipse([85 - q, 134 - q, 85 + q, 134 + q], outline=dim, width=2)
            for y in range(30, 236, 13): d.rectangle([172, y, 172 + int(r.integers(20, 72)), y + 5], fill=dim)
        elif i == 1:
            for y in range(30, 244, 12):
                d.rectangle([12, y, 60, y + 5], fill=dim)
                d.rectangle([74, y, 74 + int(r.integers(30, 165)), y + 5], fill=ink if r.random() < .3 else dim)
        elif i == 2:
            for b in range(3):
                y = 60 + 72 * b + np.cumsum(r.normal(0, 3.2, 58))
                d.rectangle([10, 26 + 72 * b, 246, 90 + 72 * b], fill=(36, 42, 46, 255))
                d.line([(12 + k * 4, float(np.clip(v, 30 + 72 * b, 88 + 72 * b))) for k, v in enumerate(y)], fill=ink, width=2)
        else: d.rectangle([0, 0, 255, 255], fill=(16, 17, 18, 255))
        put(im, i, 4)

    # Rows 6 and 7: dirt. Runs down a wall, an oil stain, scorch, cracks. Row 5: rust that has run from bolts, and a boot-black scuff.
    yy, xx = np.mgrid[0:512, 0:512] / 512
    streak = np.repeat(noise(1.0, seed=111, low=4)[:1, :512], 512, 0)
    length = .25 + .75 * np.repeat(noise(1.2, seed=112, low=3)[:1, :512], 512, 0)
    a = smooth(.45, .9, streak) * np.clip(1 - yy / length, 0, 1) ** 1.3 * smooth(0, .08, xx) * smooth(1, .92, xx) * (.6 + .4 * worn[:512, :512])
    put(tint(a * .8, (46, 38, 31)), 0, 6)
    put(tint((a * .9)[::2, :], (104, 62, 40)), 0, 5)
    d = np.hypot(xx - .5, yy - .5) * 2 + .7 * (noise(2.2, seed=113)[:512, :512] - .5)
    put(tint(smooth(.8, .35, d) * (.55 + .3 * worn[:512, :512]), (20, 18, 17)), 2, 6)
    put(tint(smooth(.95, .05, d) ** 1.6 * .85, (24, 21, 20)), 4, 6)
    f1, f2, _ = cells(26, n=1024, seed=114)
    a = smooth(3.2, .8, (f2 - f1) + 4 * (noise(1.6, seed=115, low=6) - .5))[:512, :512] * smooth(1, .5, np.hypot(xx - .5, yy - .5) * 2)
    put(tint(a * .85, (30, 27, 25)), 6, 6)
    sheet.save("site_decals.png", optimize=True)


def blades():
    """Eight blades out of the scan of a meadow, pulled straight, each filling its column to both edges: the mesh has the shape, so nothing need be cut out."""
    im = np.asarray(Image.open(SCANS + "/../models/grass_medium_01/textures/grass_medium_01_diff_2k.jpg").convert("RGB")).astype(float) / 255
    # Down the middle of each, x and y from (1420, 300) in half pixels, and half its width.
    lines = [(12, (160, 500, 165, 750, 152, 1050, 143, 1400, 148, 1650, 153, 1790)), (13, (270, 240, 272, 500, 262, 900, 252, 1250, 236, 1500, 233, 1670)),
             (13, (387, 230, 385, 500, 376, 750, 374, 1000, 376, 1350, 382, 1700, 389, 1860)), (13, (490, 230, 492, 450, 481, 800, 480, 1100, 482, 1400, 484, 1700, 492, 1870)),
             (12, (543, 260, 560, 430, 573, 700, 573, 1100, 577, 1500, 590, 1750, 597, 1850)), (12, (630, 440, 655, 700, 660, 1000, 658, 1300, 664, 1700, 672, 1860)),
             (7, (640, 200, 700, 380, 770, 680, 815, 950, 842, 1300, 858, 1600, 868, 1740)), (7, (715, 160, 800, 420, 880, 760, 912, 1050, 935, 1400, 954, 1710))]
    out = np.zeros((256, 128, 3))
    for k, (half, p) in enumerate(lines):
        y = np.linspace(p[1], p[-1], 256)
        x = np.interp(y, p[1::2], p[0::2])
        wide = half * (1 - .75 * smooth(.45, 1, np.linspace(0, 1, 256)))
        for i in range(16):
            u = (x + wide * (i - 7.5) / 8) / 2 + 1420
            out[:, k * 16 + i] = im[np.round(y / 2 + 300).astype(int), np.round(u).astype(int)]
    grey = out @ np.array([.30, .55, .15])
    out = grey[..., None] + (out - grey[..., None]) * .45      # it was a wet summer where that grew
    out = out / out.mean((0, 1)) * .5
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save("site_blades.png", optimize=True)


# "decals" alone redraws the lettering, which takes a second; the surfaces take a minute and need the photographs.
if "blades" in sys.argv: blades(); sys.exit()
if "decals" not in sys.argv: surfaces(); blades()
decals()
