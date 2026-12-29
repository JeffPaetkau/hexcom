"""What only the camera behind his shoulder sees: sheets that repeat, laid by soldier.gdshader over whatever is baked, which has a texel a millimetre and no more. $SGT_PYIMG -I near.py
  weave.webp    6.4 cm of ripstop: r g how it slopes, b how open a point lies, a how much print a thread took
  crumple.webp  40 cm of small creases, as cloth has that was slept in: the same, a where dirt and sun have been
  grain.webp    8 cm: r g the slope of moulded plastic with its scratches, b a the slope of skin, its pores and lines"""
import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image
from scipy import ndimage
import rig as R
rng = np.random.default_rng(23)


def field(n, px, stretch=1.):
    """Smooth noise that repeats, its lumps about so many pixels wide."""
    f = np.fft.fftfreq(n); k = np.exp(-2 * (np.pi * px * .35) ** 2 * ((f[:, None] / stretch * stretch ** 2) ** 2 + f[None, :] ** 2)); g = np.fft.ifft2(np.fft.fft2(rng.normal(size=(n, n))) * k).real; return (g - g.mean()) / g.std()


def slope(h, metres):
    s = metres / len(h); return (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * s), (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * s)


def save(name, *channels):
    im = np.stack(channels, 2); Image.fromarray((np.clip(im, 0, 1) * 255 + .5).astype(np.uint8), "RGBA").save(f"{R.GAME}/{name}.webp", quality=97, alpha_quality=100, exact=True, method=5); print("[near]", name, "mean", im.mean((0, 1)).round(3), "spread", im.std((0, 1)).round(3))


def packed(gx, gy, most): return .5 + .5 * np.clip(gx / most, -1, 1), .5 + .5 * np.clip(gy / most, -1, 1)


def weave(n=1024, side=.064, threads=72):
    y, x = np.mgrid[:n, :n] / n * threads; x = x + .10 * field(n, 60) + .05 * field(n, 9); y = y + .10 * field(n, 60) + .05 * field(n, 9); i, j = np.floor(x), np.floor(y); u, v = x - i - .5, y - j - .5
    own = lambda k: rng.normal(size=threads)[k.astype(int) % threads]  # noqa: E731
    fat = lambda k: np.where(k.astype(int) % 8 == 0, 1.5, 1.)  # noqa: E731       # every eighth thread is double: that is what stops a tear, and what one sees
    over = np.where((i + j) % 2 == 0, 1., -1.); warp = np.sqrt(np.clip(1 - (u / .56) ** 2, 0, 1)) * (1 + .10 * own(i)) * fat(i) + .42 * over * np.cos(np.pi * v); weft = np.sqrt(np.clip(1 - (v / .56) ** 2, 0, 1)) * (1 + .10 * own(j)) * fat(j) - .42 * over * np.cos(np.pi * u)
    top = np.maximum(warp, weft); fibre = np.where(warp > weft, field(n, 2.2, .3), field(n, 2.2, 3.)); h = ndimage.gaussian_filter(top + .07 * fibre, .8, mode="wrap") * side / threads * .20
    gx, gy = slope(h, side); open_ = np.clip((top - np.quantile(top, .03)) / (np.quantile(top, .97) - np.quantile(top, .03)), 0, 1); thread = np.where(warp > weft, .10 * own(i), .10 * own(j)); save("weave", *packed(gx, gy, 1.2), open_, np.clip(.5 + thread + .10 * fibre + .10 * field(n, 26), 0, 1))


def crumple(n=1024, side=.40):
    h = np.zeros((n, n))
    for px, tall in ((150, .0030), (84, .0020), (46, .0011), (24, .00048)):           # each fold is a sharp ridge between two soft hollows, bent by the larger ones
        a = field(n, px, 1.35); b = field(n, px, .75); h = h + tall * np.maximum(1 - 1.5 * np.abs(a), 1 - 1.7 * np.abs(b)).clip(-.8, 1)
    h = ndimage.gaussian_filter(h, 1.6, mode="wrap"); gx, gy = slope(h, side); low = h - ndimage.gaussian_filter(h, 16, mode="wrap"); low = np.clip(.5 + low / (4.5 * low.std()), 0, 1)
    save("crumple", *packed(gx, gy, 1.0), low, np.clip(.5 + .13 * field(n, 90) + .09 * field(n, 30) + .06 * field(n, 7), 0, 1))


def grain(n=1024, side=.08):
    p = .000045 * np.clip(field(n, 9), -1.2, 2) + .000020 * field(n, 4)                                          # the mould was etched
    y, x = np.mgrid[:n, :n]; lines = np.zeros((n, n))
    for _ in range(150):                                                                              # and it has lain on stones since
        a = rng.normal(.5, .9); l, w = rng.exponential(110) + 20, rng.uniform(.7, 1.6); cx, cy = rng.uniform(0, n, 2); dx, dy = (x - cx + n / 2) % n - n / 2, (y - cy + n / 2) % n - n / 2; s, t = dx * np.cos(a) + dy * np.sin(a), -dx * np.sin(a) + dy * np.cos(a) + .0006 * (dx ** 2) * rng.normal(0, .4)
        lines = np.maximum(lines, np.exp(-(t / w) ** 2) * np.clip(1 - (2 * s / l) ** 2, 0, 1) * rng.uniform(.3, 1))
    gx, gy = slope(p - .00012 * lines, side)
    from scipy.spatial import cKDTree
    m = 5200; q = rng.uniform(0, n, (m, 2))                                                            # a pore every millimetre and a bit, and the net of fine lines from one to the next
    for _ in range(3):
        d, i = cKDTree(q, boxsize=n).query(np.stack([y.ravel()[::7], x.ravel()[::7]], 1)); c = np.zeros((m, 3)); np.add.at(c, i, np.c_[(np.stack([y.ravel()[::7], x.ravel()[::7]], 1) - q[i] + n / 2) % n - n / 2, np.ones(len(i))]); q = (q + c[:, :2] / np.maximum(c[:, 2:], 1)) % n
    d, _ = cKDTree(q, boxsize=n).query(np.stack([y.ravel(), x.ravel()], 1), k=2); a, b = d[:, 0].reshape(n, n), d[:, 1].reshape(n, n); s = -.00007 * np.exp(-((b - a) / 2.6) ** 2) * (1 + .5 * field(n, 40)) - .00009 * np.exp(-(a / 2.4) ** 2) + .000025 * field(n, 10)
    sx, sy = slope(ndimage.gaussian_filter(s, .8, mode="wrap"), side); print("[near] slopes", np.quantile(np.abs(gx), .95).round(2), np.quantile(np.abs(sx), .95).round(2)); save("grain", *packed(gx, gy, .6), *packed(sx, sy, .6))


weave(); crumple(); grain()
