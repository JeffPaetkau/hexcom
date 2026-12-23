"""Solves the strengths of the lamps on him from lamp_fit.py's one render (see there).

The reference is only known as display values, so our own frame gives the display -> scene-light curve (its pixels are known
in both), and the reference's regions are read back through it. Each region is a box on the same material in both pictures;
its weight says how far its paint can be trusted. Contrast between regions decides, so one shared exposure term is NOT
allowed: the floor and the set keep theirs.
"""
import os, sys
import numpy as np, cv2
from scipy.optimize import minimize
P = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
Z = dict(np.load(os.path.join(P, "cache", "scene", "lamps.npz"))); X0, Y0, X1, Y1 = Z.pop("box")
Z = {n: cv2.resize(v, (int(X1 - X0), int(Y1 - Y0)), interpolation=cv2.INTER_LINEAR) for n, v in Z.items()}      # the pass may be rendered at half size
names = [n for n in Z if n != "All"]; OURS = ("Key", "KeyHigh", "KeyLow", "Cool", "CheekCool", "Fill", "RimCool", "RimWarm", "FloorBounce")
ref = cv2.imread(os.path.join(P, "ref", "reference_full.png"))[:, :, 2::-1] / 255.; our = cv2.imread(os.path.join(P, "renders", "scene", sys.argv[1] if len(sys.argv) > 1 else "still_01.png"))[:, :, 2::-1] / 255.
W = np.array([.2126, .7152, .0722]); L = {n: Z[n] @ W for n in names}; allY = Z["All"] @ W; rest = np.maximum(allY - sum(L[n] for n in OURS) - sum(L[n] for n in names if n not in OURS), 0)
cur = rest + sum(L[n] for n in OURS)
# display luminance <-> scene luminance, from our frame (both blurred a little: the render is denoised, the passes are not)
b = lambda i: cv2.GaussianBlur(i.astype(np.float32), (0, 0), 2)
disp = b((our @ W)[Y0:Y1, X0:X1]); lin = b(cur); q = np.linspace(.5, 99.8, 160); D, S = np.percentile(disp, q), np.percentile(lin, q); D = np.maximum.accumulate(D + np.arange(len(D)) * 1e-7)
to_scene, to_disp = (lambda d: np.exp(np.interp(d, D, np.log(S + 1e-5)))), (lambda s: np.interp(np.log(s + 1e-5), np.log(S + 1e-5), D))
# region: reference box, our box, weight
R = {"forehead": ((775, 48, 812, 60), (782, 46, 818, 58), 2), "cheek R": ((768, 72, 782, 86), (770, 76, 784, 90), 3), "nose": ((803, 72, 812, 90), (808, 76, 816, 94), 1.5), "cheek L": ((818, 72, 828, 88), (822, 76, 832, 92), 3),
     "chin": ((795, 118, 815, 128), (798, 122, 818, 132), 1), "neck shadow": ((775, 128, 800, 145), (780, 134, 806, 146), 1), "chest plate": ((752, 200, 810, 228), (745, 196, 825, 232), 1.5), "vest L": ((835, 230, 860, 262), (838, 236, 862, 262), 1),
     "pouches": ((808, 272, 832, 330), (808, 280, 832, 335), 1), "forearm R": ((650, 310, 690, 345), (645, 310, 675, 345), 1.5), "forearm L": ((890, 365, 925, 400), (870, 365, 910, 410), 1.5), "shoulder L": ((905, 185, 945, 250), (905, 185, 942, 225), 1.5),
     "sleeve L": ((880, 205, 905, 250), (880, 205, 900, 240), .8), "thigh R": ((705, 455, 765, 500), (715, 440, 770, 480), 1), "thigh L": ((820, 480, 850, 560), (815, 470, 845, 545), 1), "shin R": ((700, 720, 740, 770), (697, 700, 735, 750), 1), "shin L": ((880, 730, 920, 780), (880, 715, 920, 765), 1), "knee cap R": ((690, 615, 742, 698), (669, 612, 727, 694), 1), "knee cap L": ((862, 612, 930, 700), (858, 608, 926, 692), 1), "boot R": ((650, 860, 740, 885), (655, 860, 745, 885), .5), "sleeve R": ((668, 215, 700, 262), (680, 215, 712, 262), 1), "shin L outer": ((935, 690, 952, 760), (930, 680, 948, 750), 1), "temple R": ((757, 45, 770, 75), (757, 48, 770, 76), 1), "hair top": ((770, 22, 830, 38), (770, 20, 835, 36), 1)}
cut = lambda i, x: i[x[1]:x[3], x[0]:x[2]]; own = lambda i, x: i[x[1] - Y0:x[3] - Y0, x[0] - X0:x[2] - X0]
T = np.array([to_scene(cut(ref @ W, r)).mean() for r, _, _ in R.values()]); w = np.array([x[2] for x in R.values()]); A = np.array([[own(L[n], o).mean() for n in names] for _, o, _ in R.values()]); B = np.array([own(rest, o).mean() for _, o, _ in R.values()])
x0 = np.array([1. if n in OURS else 0. for n in names])


def err(x): return float((w * (np.log(A @ x + B + 1e-4) - np.log(T + 1e-4)) ** 2).sum() + .02 * (np.abs(x) * A.mean(0) / A.mean()).sum())     # a small price per lamp, so unneeded ones go out


best = min((minimize(err, s, method="L-BFGS-B", bounds=[(0, 6)] * len(x0)) for s in (x0, x0 * .5 + .2, np.full(len(x0), .3), np.full(len(x0), 1.))), key=lambda r: r.fun); x = best.x
print("error %.2f -> %.2f" % (err(x0), err(x))); print("strengths", {n: round(float(v), 2) for n, v in zip(names, x)})
for (n, _), t, a, c in zip(R.items(), T, A @ x0 + B, A @ x + B): print("%-12s ours/ref  before %.2f  after %.2f" % (n, a / t, c / t))
print("what each lamp gives, share of the whole now:"); k = A * x0; [print("  %-12s" % n, " ".join("%s %.2f" % (nm, v) for nm, v in zip(names, r / max(r.sum() + b0, 1e-6)) if v > .15)) for n, r, b0 in zip(R, k, B)]
new = rest + sum(v * L[n] for n, v in zip(names, x)); rgb = sum(v * Z[n] for n, v in zip(names, x)) + np.maximum(Z["All"] - sum(Z[n] for n in names), 0)
g = lambda s: to_disp(cv2.medianBlur(s.astype(np.float32), 3))
pic = lambda c: np.clip(c / np.maximum(c @ W, 1e-5)[..., None] ** 1.0 * 1.0, 0, 3)
show = np.clip(g(new)[..., None] * np.clip(pic(cv2.medianBlur(rgb.astype(np.float32), 3)), 0, 1.6) ** .6, 0, 1)
cv2.imwrite(os.path.join(P, "renders", "scene", "lamp_solve.png"), (np.concatenate([ref[Y0:Y1, X0:X1], our[Y0:Y1, X0:X1], show], 1)[:, :, ::-1] * 255).astype(np.uint8))
# a blend: the solver's answer mixed with what is there, for when it would throw out lamps that already work on the face
if len(sys.argv) > 2:
    t = float(sys.argv[2]); y = x0 * (1 - t) + x * t
    for kv in sys.argv[3:]:
        k_, v_ = kv.split("="); y[names.index(k_)] = float(v_)
    print("blend %.2f error %.2f" % (t, err(y)), {n: round(float(v), 2) for n, v in zip(names, y)})
    print("  ".join("%s %.2f" % (n, v) for n, v in zip(R, (A @ y + B) / T)))
