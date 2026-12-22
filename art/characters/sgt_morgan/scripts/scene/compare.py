"""Reference beside a scene render (run with $SGT_PYIMG):  compare.py render.png out.png [--blur N] [--crop x0,y0,x1,y1] [--scale S] [--stack] [--gamma G]
Prints the mean display colour of a grid of cells clear of the menu and of him, reference against render."""
import argparse, os
import numpy as np
from PIL import Image, ImageFilter
HERE = os.path.dirname(os.path.abspath(__file__)); REF = os.path.join(HERE, "..", "..", "ref", "reference_full.png")
ap = argparse.ArgumentParser(); ap.add_argument("render"); ap.add_argument("out"); ap.add_argument("--blur", type=float, default=0); ap.add_argument("--crop"); ap.add_argument("--scale", type=float, default=.6); ap.add_argument("--stack", action="store_true"); ap.add_argument("--gamma", type=float, default=1)
a = ap.parse_args(); r = Image.open(REF).convert("RGB"); m = Image.open(a.render).convert("RGB").resize(r.size, Image.LANCZOS)
CELLS = {"rack": (410, 520, 650, 760), "rackup": (410, 220, 545, 420), "colsL": (600, 0, 740, 160), "gap": (547, 0, 600, 200), "wallR": (870, 90, 1055, 200), "wallmid": (965, 420, 1000, 600), "top": (1180, 0, 1580, 60), "hull": (1140, 280, 1255, 420), "hullow": (1290, 440, 1430, 510),
         "nosebay": (1090, 560, 1190, 620), "under": (1330, 580, 1400, 640), "ramp": (1470, 500, 1600, 660), "crates": (990, 600, 1330, 690), "floorfar": (980, 700, 1600, 740), "floormid": (1000, 780, 1300, 840), "floorR": (1000, 860, 1320, 935), "floorL": (200, 800, 600, 930), "pool": (770, 830, 890, 930), "brow": (772, 50, 800, 72), "cheekR": (785, 92, 805, 108), "cheekL": (830, 92, 845, 108), "chest": (770, 205, 830, 250), "thighR": (720, 560, 770, 590), "red": (1635, 640, 1672, 760)}
R, M = np.asarray(r, float), np.asarray(m, float)
for k, (x0, y0, x1, y1) in CELLS.items():
    p, q = R[y0:y1, x0:x1].reshape(-1, 3).mean(0), M[y0:y1, x0:x1].reshape(-1, 3).mean(0); print(f"{k:9s} ref {p.round(0)}  ours {q.round(0)}  ratio {q.mean() / p.mean():.2f}")
if a.blur: r, m = (i.filter(ImageFilter.GaussianBlur(a.blur)) for i in (r, m))
if a.crop: b = [int(v) for v in a.crop.split(",")]; r, m = r.crop(b), m.crop(b)
f = lambda i: i.resize((round(i.width * a.scale), round(i.height * a.scale)), Image.LANCZOS)
r, m = f(r), f(m); o = Image.new("RGB", (r.width, r.height * 2 + 6) if a.stack else (r.width * 2 + 6, r.height)); o.paste(r, (0, 0)); o.paste(m, (0, r.height + 6) if a.stack else (r.width + 6, 0))
if a.gamma != 1: o = o.point(lambda v: int(255 * (v / 255) ** (1 / a.gamma)))
o.save(a.out)
