"""The recording itself as a stick figure: python -I stick.py out.png file.bvh from to [frames] [bearing] [metres across]. Left limbs blue, right red."""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bvh import Take  # noqa: E402


def strip(path, a, b, n=12, bearing=80, wide=1.9, tile=(158, 236), follow=True, up=6):
    t = Take(path, 0.0564 if "cmu" in path.replace("\\", "/").split("/")[-2] else 0.01)
    at = np.linspace(a, b, n) / t.dt
    hips = t.joint("Hips"); i0 = int(at[0]); i1 = min(int(at[-1]), len(t) - 1)
    go = hips[i1] - hips[i0]
    f = t.frame("Hips")[i0]; face = np.arctan2(f[0, 2], f[2, 2])
    way = np.arctan2(-go[0], -go[2]) if np.hypot(go[0], go[2]) > 0.8 else face
    # The camera on a compass round him, looking at him: from in front at 0, from his right at 90.
    r0 = np.radians(bearing); right = np.cos(r0) * np.array([-np.cos(way), 0, np.sin(way)]) + np.sin(r0) * np.array([-np.sin(way), 0, -np.cos(way)])
    img = Image.new("RGB", (tile[0] * n, tile[1]), (236, 232, 226)); d = ImageDraw.Draw(img)
    floor = np.percentile(t.at[..., 1], 1)
    for k, i in enumerate(at):
        i = min(int(i), len(t) - 1); c = hips[i] if follow else hips[i0]
        s = tile[0] / wide
        depth = np.cross(right, [0, 1, 0])
        def P(q):
            r = q - c; return (tile[0] * (k + .5) + (r @ right) * s, tile[1] - 22 - (q[1] - floor - (r @ depth) * np.sin(np.radians(up))) * s)
        d.line([(tile[0] * k, tile[1] - 22), (tile[0] * (k + 1), tile[1] - 22)], fill=(170, 165, 158))
        for j, p in enumerate(t.parent):
            if p < 0: continue
            nme = t.names[j]; col = (40, 90, 190) if nme.startswith(("Left", "LH", "LT")) else (200, 60, 40) if nme.startswith(("Right", "RH", "RT")) else (50, 50, 50)
            d.line([P(t.at[i, p]), P(t.at[i, j])], fill=col, width=3)
        h = P(t.joint("Head")[i] + t.frame("Head")[i] @ np.array([0, .1, 0])); d.ellipse([h[0] - 8, h[1] - 9, h[0] + 8, h[1] + 9], outline=(50, 50, 50), width=2)
        d.text((tile[0] * k + 4, 4), "%.2f s" % (i * t.dt), fill=(90, 90, 90))
    return img


if __name__ == "__main__":
    a = sys.argv
    strip(a[2], float(a[3]), float(a[4]), int(a[5]) if len(a) > 5 else 12, float(a[6]) if len(a) > 6 else 80, float(a[7]) if len(a) > 7 else 1.9).save(a[1])
