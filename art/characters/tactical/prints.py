"""The two armies' cloth, ours printed and theirs plain, as sheets that repeat: 1024 pixels to 64 cm of cloth, with its threads. $SGT_PYIMG -I prints.py"""
import os, sys  # noqa: E401
import numpy as np
from PIL import Image
from scipy import ndimage
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E402
N = 1024; rng = np.random.default_rng(11); lin = lambda c: (np.array(c, float) / 255) ** 2.2  # noqa: E731


def field(cm, stretch=1.):
    """Smooth lumps of this size, -2 to 2, the ends meeting the beginnings."""
    s = cm * N / 64 / 2.4; a = ndimage.gaussian_filter(rng.random((N, N)), (s, s * stretch), mode="wrap"); return (a - a.mean()) / a.std()


def lumps(cm, stretch=1.5, ragged=.55): return (field(cm, stretch) + ragged * field(cm / 3, stretch) + ragged * .55 * field(cm / 8, 1.2)) / np.hypot(1, ragged)
def lay(im, where, colour): im[where] = colour
def share(f, part): return f > np.quantile(f, 1 - part)


def arid():
    """Grey-green and dust: large soft shapes, brown twigs and pale flecks over them."""
    im = np.tile(lin((132, 125, 102)), (N, N, 1)); soft = np.clip(field(22) * .5 + .5, 0, 1)[..., None]; im = im * (1 - soft) + lin((118, 116, 93)) * soft
    lay(im, share(lumps(17), .36), lin((93, 99, 78))); lay(im, share(lumps(11), .24), lin((146, 137, 112))); lay(im, share(lumps(8, 2.2), .15), lin((87, 75, 56))); lay(im, share(lumps(4.5, 2.6), .06), lin((62, 55, 43))); lay(im, share(lumps(3.2, 1.8), .045), lin((166, 157, 132)))
    return im * .52 + lin((108, 101, 78)) * .44                 # dust and washing have drawn the colours together: strong camouflage looks new, and like a toy's


def plain():
    """The guards' cloth: one dark, cool grey-green, paler where sun and washing have been at it, darker where it is greasy or wet."""
    im = np.tile(lin((57, 62, 58)), (N, N, 1)); a = np.clip(lumps(14, 1.4) * .30, -.5, .5)[..., None]; b = np.clip(lumps(5, 1.2, .9) - .9, 0, 1)[..., None]; im = im * (1 + .42 * a); im = im * (1 - .30 * b) + lin((79, 84, 78)) * .30 * b
    spots = np.clip(lumps(3.5, 1.0, 1.0) - 1.5, 0, .8)[..., None]; return im * (1 - .45 * spots)


def cloth(im):
    """The print has sunk into threads and been washed: edges a little soft, colour a little uneven, a rib every five millimetres."""
    im = ndimage.gaussian_filter(im, (1.1, 1.1, 0), mode="wrap"); y, x = np.mgrid[:N, :N]; t = .5 + .25 * np.sin(2 * np.pi * x / 4) * np.sign(np.sin(2 * np.pi * y / 8)) + .25 * np.sin(2 * np.pi * (y + x) / 4); g = rng.normal(0, 1, (N, N)); g = ndimage.gaussian_filter(g, .7, mode="wrap") * 1.6
    rib = np.maximum(np.maximum(0, 1 - np.minimum(x % 8, 8 - x % 8) / 1.2) * .5, np.maximum(0, 1 - np.minimum(y % 8, 8 - y % 8) / 1.2) * .5); k = 1 + .09 * (t - .5) + .055 * g + .05 * rib + .045 * field(9) + .03 * field(1.5); return np.clip(im * k[..., None], 0, 1)


def creases():
    """What a bent joint does to cloth: folds that run round the limb and fork, sharp on top and soft between, as a relief that repeats every 46 cm. The limb lies along y. Every man wears another part of it."""
    lean = lambda f, k: np.stack([np.roll(f[:, i], k * i) for i in range(N)], 1)  # noqa: E731
    a, b, c = field(6.5, 4.5), lean(field(5, 4.0), 1), lean(field(5, 4.0), -1); fold = lambda f: (1 - np.abs(f)).clip(-.6, 1)  # noqa: E731
    h = fold(a) * .0050 + np.maximum(fold(b), fold(c)) * .0024 + fold(field(2.2, 2.5)) * .0007 + field(16) * .0012; h = ndimage.gaussian_filter(h, N * .003, mode="wrap"); step = .46 / N
    gx, gy = [(np.roll(h, -1, i) - np.roll(h, 1, i)) / (2 * step) for i in (1, 0)]; n = np.stack([-gx, gy, np.ones_like(h)], 2); return n / np.linalg.norm(n, axis=2, keepdims=True)


if __name__ == "__main__":
    for name, make in (("squad", arid), ("enemy", plain)):
        im = cloth(make()); Image.fromarray((im ** (1 / 2.2) * 255 + .5).astype(np.uint8)).save(f"{R.GAME}/{name}_print.webp", quality=93, method=5); print("[prints]", name, "mean", (im.mean((0, 1)) ** (1 / 2.2) * 255).round(), "albedo", im.mean().round(3))
    n = creases(); Image.fromarray((n * 127.5 + 127.5).astype(np.uint8)).resize((512, 512), Image.LANCZOS).save(f"{R.GAME}/creases_normal.webp", quality=94, method=5); print("[prints] creases, slope", np.percentile(np.hypot(n[..., 0], n[..., 1]), [50, 95]).round(2))
