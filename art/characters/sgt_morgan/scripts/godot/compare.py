"""The Blender still beside the same view in Godot, cropped: left the still, right the engine.

  "$SGT_PYIMG" -I scripts/godot/compare.py <capture.png> <out prefix> [--still renders/scene/still_20_2x.png]
Writes <prefix>_{full,head,chest,arms,legs,boots}.png and prints each region's mean linear brightness (still / engine).
"""
import sys, cv2, numpy as np
a = sys.argv[1:]; still = a[a.index("--still") + 1] if "--still" in a else "renders/scene/still_20_2x.png"
W, H = 1672, 941
lin = lambda i: np.where(i / 255 <= .04045, i / 255 / 12.92, ((i / 255 + .055) / 1.055) ** 2.4)
s, g = cv2.imread(still)[:, :, :3], cv2.imread(a[0])[:, :, :3]
crops = {"full": (560, 0, 1000, 941), "head": (735, 0, 880, 165), "chest": (640, 130, 960, 400), "arms": (620, 300, 960, 560), "legs": (640, 480, 980, 760), "boots": (620, 740, 1000, 930)}
for n, (x0, y0, x1, y1) in crops.items():
    out = []
    for i in (s, g):
        k = i.shape[1] / W; c = i[round(y0 * k):round(y1 * k), round(x0 * k):round(x1 * k)]
        z = 1100 / max(y1 - y0, (x1 - x0) * .85)
        out.append(cv2.resize(c, (round((x1 - x0) * z), round((y1 - y0) * z)), interpolation=cv2.INTER_AREA if c.shape[0] > (y1 - y0) * z else cv2.INTER_CUBIC))
    m = [lin(o.astype(np.float32)).mean((0, 1))[::-1] for o in out]
    print(f"{n:6s} still {m[0].round(4)} engine {m[1].round(4)} ratio {(m[1] / m[0]).round(2)}")
    cv2.imwrite(f"{a[1]}_{n}.png", np.concatenate([out[0], np.zeros((out[0].shape[0], 8, 3), np.uint8), out[1]], 1))
