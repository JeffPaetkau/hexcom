"""Smooth noise in space."""
import numpy as np
from scipy import ndimage

_rng = np.random.default_rng(3); _n = [ndimage.gaussian_filter(_rng.random((64, 64, 64)), 1.0, mode="wrap") for _ in range(2)]
_n = [(a - a.mean()) / a.std() for a in _n]


def noise(p, size, k=0):
    """Smooth noise, about -2 to 2, lumps of this size."""
    return ndimage.map_coordinates(_n[k], (p / size * 2 + 17.3 * k).T, order=1, mode="grid-wrap")


def fbm(p, size, k=0): return (noise(p, size, k) + .5 * noise(p, size / 2, 1 - k) + .25 * noise(p, size / 4, k)) / 1.35
