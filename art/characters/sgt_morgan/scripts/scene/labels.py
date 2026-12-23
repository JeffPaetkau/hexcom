"""Draws cache/scene/tex/labels.png, the 4 x 4 atlas of stickers and stencils (run with $SGT_PYIMG; build_hangar.py calls it)."""
import os, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "..", "..", "cache", "scene", "tex"); os.makedirs(OUT, exist_ok=True)
S = 256; im = Image.new("RGBA", (S * 4, S * 4), (0, 0, 0, 0)); d = ImageDraw.Draw(im); R = random.Random(4)
def font(n):
    for f in ("C:/Windows/Fonts/bahnschrift.ttf", "C:/Windows/Fonts/arialbd.ttf", "DejaVuSans-Bold.ttf"):
        try: return ImageFont.truetype(f, n)
        except OSError: pass
    return ImageFont.load_default()
W, K, G = (96, 98, 95, 255), (28, 30, 32, 255), (120, 124, 124, 215)
def o(c, r): return c * S, r * S
def text(c, r, s, n, col, dy=0):
    x, y = o(c, r); f = font(n); b = d.textbbox((0, 0), s, font=f); d.text((x + S / 2 - (b[2] + b[0]) / 2, y + S / 2 - (b[3] + b[1]) / 2 + dy), s, font=f, fill=col)
x, y = o(0, 0); d.rectangle((x + 4, y + 4, x + 251, y + 251), fill=W); d.rectangle((x + 60, y + 50, x + 196, y + 150), outline=K, width=16); d.line((x + 128, y + 150, x + 128, y + 210), fill=K, width=16); d.line((x + 60, y + 210, x + 196, y + 210), fill=K, width=14)
x, y = o(1, 0); d.rectangle((x + 4, y + 4, x + 251, y + 251), fill=W); d.polygon([(x + 128, y + 26), (x + 190, y + 120), (x + 66, y + 120)], outline=K, width=12)
for i in range(5): d.rectangle((x + 40, y + 140 + i * 20, x + 40 + R.randint(90, 175), y + 149 + i * 20), fill=K)
x, y = o(2, 0)
for i in range(6): d.rectangle((x + 60, y + 14 + i * 40, x + 196, y + 38 + i * 40), fill=(150, 120, 110, 255) if i in (1, 4) else G)
x, y = o(3, 0)
for i in range(-2, 8): d.polygon([(x + i * 50, y + 250), (x + i * 50 + 25, y + 250), (x + i * 50 + 125, y + 6), (x + i * 50 + 100, y + 6)], fill=(200, 150, 40, 255))
d.rectangle((S * 2 + 200, 0, S * 3 - 1, S), fill=(0, 0, 0, 0)) if False else None
x, y = o(0, 1); d.rectangle((x + 4, y + 20, x + 251, y + 236), fill=W); d.rectangle((x + 30, y + 90, x + 180, y + 120), fill=K)
text(1, 1, "7", 230, G); text(2, 1, "04", 200, G); text(3, 1, "D2", 200, G)
text(0, 2, "CX-114", 70, G, -30); text(0, 2, "FRAGILE", 52, G, 40)
text(1, 2, "MED 07", 72, G, -30); text(1, 2, "LOT 2291", 46, G, 40)
text(2, 2, "ORD-9", 84, G, -30); text(2, 2, "KEEP DRY", 48, G, 40)
text(3, 2, "\u2191 \u2191", 170, G)
text(0, 3, "HX 22", 86, G); text(1, 3, "BAY 3", 88, G); text(2, 3, "NO STEP", 62, G); text(3, 3, "12", 210, G)
# wear: knock holes into everything
n = Image.effect_noise((S * 4, S * 4), 120).filter(ImageFilter.GaussianBlur(2.2)); a = im.getchannel("A")
hole = n.point(lambda v: 255 if v > 112 else int(max(0, (v - 100) * 21)))
im.putalpha(Image.composite(a, a.point(lambda v: int(v * .25)), hole)); im = im.filter(ImageFilter.GaussianBlur(1.6)); im.save(os.path.join(OUT, "labels.png"))
