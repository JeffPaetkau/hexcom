"""Sgt. Morgan's neck and throat in the tone of his cheeks as the sun leaves them (the skin shader lifts sunlight by 1.6), sunburnt and a little dirty: the scan had him pale under the collar, and from behind in the sun that was the brightest thing in
the picture. Works on the finished sheets, once, as morgan.py left them (git restore them before another run).  $SGT_PYIMG -I morgan_tan.py"""
import os
import numpy as np
from PIL import Image
from scipy import ndimage
HOME = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../game/assets/soldiers/morgan"))
WEIGH = np.array((.21, .72, .07)); step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))  # noqa: E731
load = lambda n: (np.asarray(Image.open(f"{HOME}/{n}.webp").convert("RGB")) / 255.) ** 2.2  # noqa: E731
face = load("face_base"); h, w = face.shape[:2]; cheek = np.median(np.concatenate([face[int(.36 * h):int(.44 * h), int(a * w):int((a + .10) * w)].reshape(-1, 3) for a in (.24, .66)]), 0)
rng = np.random.default_rng(5); print("[tan] cheek", (cheek ** (1 / 2.2) * 255).round())


def noise(n, cm):
    f = ndimage.gaussian_filter(rng.normal(size=(n, n)), cm); return f / f.std()


def tan(im, where):
    """Whatever is brighter than his cheeks comes down to them; hair and shadow keep their own."""
    n = len(im); lum = im @ WEIGH; ref = (cheek @ WEIGH) * .33; to = ref * (np.maximum(lum, 1e-5) / ref) ** .30; k = np.where(lum > ref, to / np.maximum(lum, 1e-5), 1)
    k = k * (1 - .12 * np.clip(noise(n, n * .012) * .6 + noise(n, n * .003) * .5, 0, 1.6)); skin = step(.35, .9, lum / ref)[..., None]
    out = im * k[..., None]; burnt = (out @ WEIGH)[..., None] * cheek / (cheek @ WEIGH) * np.array((.95, 1.02, .98)); out = out * (1 - .8 * skin) + burnt * .8 * skin; return im + (out - im) * where[..., None]


y, x = np.mgrid[:h, :w] / h; side = step(.36, .44, np.abs(x - .5)) * step(.56, .64, y)
for name, im in (("face_base", tan(face, np.maximum(step(.74, .84, y), side))), ("neck_base", tan(load("neck_base"), np.ones((1024, 1024))))):
    Image.fromarray((np.clip(im, 0, 1) ** (1 / 2.2) * 255 + .5).astype(np.uint8)).save(f"{HOME}/{name}.webp", quality=94, method=5)
