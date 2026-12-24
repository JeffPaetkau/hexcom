"""How each lamp lights him in Godot against Cycles: "$SGT_PYIMG" -I scripts/godot/lamps_fit.py -> gain per lamp, and by body region."""
import os, sys
import numpy as np
D = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "cache", "godot", "lamps", "")
R = {"face": (770, 45, 835, 130), "chest": (740, 190, 860, 340), "armR": (650, 180, 710, 350), "armL": (870, 180, 930, 380), "thighs": (720, 440, 850, 590), "shins": (700, 690, 740, 780), "shinL": (890, 690, 920, 790)}
lum = lambda i: i @ np.array([.2126, .7152, .0722])
print("%-12s %7s %7s | gain needed, then engine / Cycles by region: %s" % ("lamp", "Cycles", "Godot", " ".join("%7s" % r for r in R)))
for n in ("All", "Key", "KeyHigh", "KeyLow", "Cool", "CheekCool", "Fill", "RimCool", "RimWarm", "SleeveWarm", "ShinCool", "FloorBounce", "Rest", "Ambient"):
    raw = open(D + f"g_{n}.raw", "rb").read(); w, h = np.frombuffer(raw[:8], np.uint32); g = np.frombuffer(raw[8:], np.float32).reshape(h, w, 3)
    b = np.load(D + f"b_{n}.npy") if os.path.exists(D + f"b_{n}.npy") else np.zeros((941, 400, 3), np.float32)
    k = g.shape[1] / 1672
    v = [(lum(b[y0:y1, x0 - 600:x1 - 600]).mean(), lum(g[round(y0 * k):round(y1 * k), round(x0 * k):round(x1 * k)]).mean()) for x0, y0, x1, y1 in R.values()]
    B, G = np.array(v).T
    print("%-12s %7.4f %7.4f | %5.2f   %s" % (n, B.mean(), G.mean(), B.sum() / max(G.sum(), 1e-9), " ".join("%7.2f" % (y / max(x, 1e-6)) if x > 2e-4 else "   %.4f" % y for x, y in v)))
