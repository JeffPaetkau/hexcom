"""Draws cache/scene/tex/rear_decals.png: worn floor paint, stencils and signs for the half of the hangar behind the camera (run with $SGT_PYIMG; rear.py calls it).

CELLS (pixels x0, y0, x1, y1 of the 2048 square) is read by rear.py too."""
import os, sys
S = 2048
CELLS = {"yellow": (0, 0, 2048, 64), "white": (0, 80, 2048, 144), "hazard": (0, 160, 2048, 288), "07": (0, 304, 640, 944), "keep": (656, 304, 1680, 464), "arrow": (1696, 304, 2040, 944), "B7": (656, 480, 1168, 944), "danger": (1184, 480, 1680, 640), "exit": (1184, 656, 1680, 784),
         "nostep": (1184, 800, 1680, 944), "scuff": (0, 960, 1024, 1984), "panel": (1040, 960, 1552, 1472), "sign": (1568, 960, 2040, 1472), "volt": (1040, 1488, 1296, 1744), "fire": (1312, 1488, 1568, 1744), "bay3": (1040, 1760, 2040, 1984)}


def main():
    import numpy as np
    from PIL import Image, ImageDraw, ImageFont, ImageFilter
    R = np.random.default_rng(12); im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    Y, W, K, RED = (176, 128, 40, 255), (150, 153, 150, 255), (22, 24, 26, 255), (140, 40, 30, 255)
    F = lambda n: ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", n)
    def text(cell, s, n, col, dy=0):
        x0, y0, x1, y1 = CELLS[cell]; f = F(n); b = d.textbbox((0, 0), s, font=f); d.text(((x0 + x1 - b[0] - b[2]) / 2, (y0 + y1 - b[1] - b[3]) / 2 + dy), s, font=f, fill=col)
    d.rectangle((0, 8, S, 56), fill=Y); d.rectangle((0, 88, S, 136), fill=W); d.rectangle((0, 168, S, 280), fill=Y)
    for x in range(-200, S + 200, 128): d.polygon([(x, 280), (x + 64, 280), (x + 176, 168), (x + 112, 168)], fill=K)
    text("07", "07", 560, W); text("keep", "KEEP CLEAR", 172, Y); text("B7", "B", 480, W); text("danger", "DANGER", 118, RED); text("bay3", "BAY 3", 250, W); text("nostep", "NO STEP", 112, W)
    x0, y0, x1, y1 = CELLS["arrow"]; m = (x0 + x1) // 2; d.polygon([(m, y0 + 20), (x1 - 20, y0 + 230), (m + 60, y0 + 230), (m + 60, y1 - 20), (m - 60, y1 - 20), (m - 60, y0 + 230), (x0 + 20, y0 + 230)], fill=Y)
    x0, y0, x1, y1 = CELLS["exit"]; d.rectangle((x0 + 4, y0 + 4, x1 - 4, y1 - 4), fill=(20, 92, 66, 255)); text("exit", "EXIT 2", 96, W)
    x0, y0, x1, y1 = CELLS["panel"]; d.rectangle((x0 + 4, y0 + 4, x1 - 4, y1 - 4), fill=(120, 122, 118, 255)); d.rectangle((x0 + 24, y0 + 24, x1 - 24, y0 + 110), fill=RED); text("panel", "NOTICE", 72, W, -188)
    for i in range(9): d.rectangle((x0 + 40, y0 + 150 + i * 36, x0 + 40 + int(R.integers(200, 420)), y0 + 166 + i * 36), fill=K)
    x0, y0, x1, y1 = CELLS["sign"]; d.rectangle((x0 + 4, y0 + 4, x1 - 4, y1 - 4), fill=Y); d.polygon([((x0 + x1) / 2, y0 + 40), (x1 - 60, y0 + 380), (x0 + 60, y0 + 380)], fill=K); text("sign", "!", 230, Y, 0); d.rectangle((x0 + 60, y0 + 410, x1 - 60, y0 + 440), fill=K); d.rectangle((x0 + 100, y0 + 456, x1 - 100, y0 + 480), fill=K)
    x0, y0, x1, y1 = CELLS["volt"]; d.rectangle((x0 + 4, y0 + 4, x1 - 4, y1 - 4), fill=Y); d.polygon([(x0 + 150, y0 + 30), (x0 + 70, y0 + 140), (x0 + 124, y0 + 140), (x0 + 100, y0 + 226), (x0 + 186, y0 + 110), (x0 + 132, y0 + 110)], fill=K)
    x0, y0, x1, y1 = CELLS["fire"]; d.rectangle((x0 + 4, y0 + 4, x1 - 4, y1 - 4), fill=RED); text("fire", "F", 200, W)
    # wear: coarse flakes, fine holes, and long scrapes
    def noise(n, blur): a = np.asarray(Image.fromarray((R.random((n, n)) * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC).filter(ImageFilter.GaussianBlur(blur)), float); return (a - a.mean()) / a.std()
    a = np.asarray(im.getchannel("A"), float) / 255; w = noise(64, 6) * .7 + noise(256, 2) * .7 + noise(1024, .8) * .5
    keep = np.clip((1.05 - w) * 1.6, .10, 1); signs = np.zeros((S, S), bool)
    for c in ("exit", "panel", "sign", "volt", "fire"): q = CELLS[c]; signs[q[1]:q[3], q[0]:q[2]] = True
    a *= np.where(signs, np.clip(keep + .55, 0, 1), keep * .92)
    # soft dark scuffs: tyre marks and drips
    x0, y0, x1, y1 = CELLS["scuff"]; sc = Image.new("L", (1024, 1024), 0); q = ImageDraw.Draw(sc)
    for k in range(7):
        r = R.uniform(500, 1400); cx, cy = R.uniform(-600, 1600), R.uniform(-900, 100) - r * .2; q.ellipse((cx - r, cy - r, cx + r, cy + r), outline=int(R.uniform(50, 130)), width=int(R.uniform(14, 34)))
    sc = np.asarray(sc.filter(ImageFilter.GaussianBlur(5)), float) / 255; g = np.linspace(-1, 1, 1024); fall = np.clip(1.25 - np.hypot(*np.meshgrid(g, g)) * 1.3, 0, 1); a[y0:y0 + 1024, x0:x0 + 1024] = sc * fall * np.clip(.8 - .4 * w[y0:y0 + 1024, x0:x0 + 1024], 0, 1)
    rgb = np.asarray(im.convert("RGB")).copy(); rgb[y0:y0 + 1024, x0:x0 + 1024] = (12, 12, 13); rgb = (rgb * np.clip(1 - .10 * noise(200, 3), .6, 1.15)[..., None]).clip(0, 255)
    out = Image.fromarray(np.dstack([rgb, a * 255]).astype(np.uint8), "RGBA"); p = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "cache", "scene", "tex", "rear_decals.png"); out.save(p); print("[tex]", p)


if __name__ == "__main__": main()
