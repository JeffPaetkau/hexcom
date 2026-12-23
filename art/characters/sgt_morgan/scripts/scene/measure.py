"""Mean (median) luminance of the set's regions, ours over the reference's, and his cheek against a base render (run with $SGT_PYIMG):
  measure.py renders/scene/a.png [--base renders/scene/still_05.png] [--linear]"""
import argparse, os
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
HERE = os.path.dirname(os.path.abspath(__file__)); REF = os.path.join(HERE, "..", "..", "ref", "reference_full.png")
BOX = {"under R boot": (690, 899, 752, 914), "under L boot": (908, 911, 972, 926), "refl. R boot": (700, 914, 752, 940), "refl. L boot": (912, 926, 970, 940), "pool between": (770, 850, 890, 930), "cases": (505, 600, 640, 770), "between legs": (780, 560, 840, 690), "benches": (420, 500, 640, 780), "floor left": (420, 800, 620, 930), "wall by head": (870, 60, 935, 150), "wall by chest": (965, 130, 1040, 300), "hull lit side": (1140, 280, 1255, 420), "hull top": (1060, 255, 1250, 330), "hull low": (1290, 440, 1430, 510),
       "ramp": (1470, 500, 1600, 660), "floor right": (1000, 860, 1320, 935), "floor far": (980, 700, 1600, 740), "floor mid": (1000, 780, 1300, 840), "crates": (990, 600, 1330, 690), "nose bay": (1090, 560, 1190, 620), "columns": (600, 0, 740, 160), "gap": (547, 0, 600, 200), "top": (1180, 0, 1580, 60), "under": (1330, 580, 1400, 640), "pool": (770, 830, 890, 930)}
ap = argparse.ArgumentParser(); ap.add_argument("render"); ap.add_argument("--base", default=""); ap.add_argument("--display", action="store_true"); a = ap.parse_args()
def lum(p):
    x = np.asarray(Image.open(p).convert("RGB").resize((1672, 941)), float) / 255
    if not a.display: x = np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4)
    return x @ [.2126, .7152, .0722], x
(R, Rc), (M, Mc) = lum(REF), lum(a.render)
for k, (x0, y0, x1, y1) in BOX.items():
    p, q = R[y0:y1, x0:x1], M[y0:y1, x0:x1]; c, d = Rc[y0:y1, x0:x1].mean((0, 1)), Mc[y0:y1, x0:x1].mean((0, 1)); print(f"{k:14s} {q.mean() / p.mean():5.2f} ({np.median(q) / max(np.median(p), 1e-5):5.2f})   r/b ref {c[0] / c[2]:.2f} ours {d[0] / d[2]:.2f}   sd {q.std() / p.std():.2f}")
def fine(x, b): y = x[b[1]:b[3], b[0]:b[2]]; g = gaussian_filter(y, 2); return float(((y - g) / (g + .004)).std())          # relative contrast of what is smaller than about 4 px
for k, b in (("in front of him", (600, 890, 690, 941)), ("between his feet", (765, 850, 895, 930)), ("floor right", (1000, 850, 1320, 941)), ("floor left", (420, 800, 620, 941))): print(f"fine detail {k:17s} ref {fine(R, b):.3f} ours {fine(M, b):.3f}")
if a.base: B = lum(a.base)[0]; print("cheek against base", round(M[76:90, 770:784].mean() / B[76:90, 770:784].mean(), 3))
