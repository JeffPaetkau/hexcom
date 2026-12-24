"""Is he seen to breathe? A column of pixels across his shoulder, one per frame, side by side: breathing shows as a slow wave in the edge.

  "$SGT_PYIMG" -I scripts/anim/breath_strip.py film.mp4 --from 36 --to 50 --x 560 1000 --y 340 400 [--out strip.png]

Prints, per column, how far the strongest edges move up and down (the 5th to 95th percentile, in pixels) in the 0.15 to 0.4 Hz band.
"""
import argparse
import subprocess

import numpy as np
from PIL import Image
from scipy.signal import butter, sosfiltfilt

ap = argparse.ArgumentParser()
ap.add_argument("film")
ap.add_argument("--from", dest="a", type=float, default=36)
ap.add_argument("--to", dest="b", type=float, default=50)
ap.add_argument("--x", type=int, nargs="+", default=[700, 1200])
ap.add_argument("--y", type=int, nargs="+", help="row to look near, one per column; the strongest edge within 40 rows is followed")
ap.add_argument("--fps", type=float, default=30)
ap.add_argument("--out", default="strip.png")
a = ap.parse_args()
probe = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v", "-show_entries", "stream=width,height", "-of", "csv=p=0", a.film], capture_output=True, text=True)
w, h = (int(v) for v in probe.stdout.strip().split(",")[:2])
raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-ss", str(a.a), "-t", str(a.b - a.a), "-i", a.film, "-f", "rawvideo", "-pix_fmt", "gray", "-"], capture_output=True).stdout
film = np.frombuffer(raw, np.uint8).reshape(-1, h, w)
strips = []
for n, x in enumerate(a.x):
    col = film[:, :, x - 2:x + 3].mean(2).astype(float)                      # frames x rows
    strips.append(col.T)
    ref = col.mean(0)
    grad = np.abs(np.gradient(ref))
    grad[: h // 20] = 0
    if a.y:
        grad[: max(a.y[n] - 40, 0)] = 0
        grad[a.y[n] + 40:] = 0
    for y in np.argsort(grad)[::-1][:1]:
        y0, y1 = max(20, y - 60), min(h - 20, y + 60)
        shift = []
        base = np.gradient(ref)[y0:y1]
        for f in col:
            g = np.gradient(f)
            s = [float((g[y0 + d:y1 + d] * base).sum()) for d in range(-15, 16)]
            k = int(np.argmax(s))
            if 0 < k < 30:
                p, q, r = s[k - 1:k + 2]
                k += 0.5 * (p - r) / (p - 2 * q + r)
            shift.append(k - 15)
        shift = np.array(shift)
        band = sosfiltfilt(butter(2, [0.15, 0.4], "band", fs=a.fps, output="sos"), shift)
        print(f"x {x}, edge at y {y}: breathing band {np.percentile(band, 95) - np.percentile(band, 5):.1f} px, all movement {np.ptp(shift):.1f} px")
wide = np.concatenate([np.repeat(s, 3, axis=1) for s in strips], 1)
Image.fromarray(wide.clip(0, 255).astype(np.uint8)).save(a.out)
