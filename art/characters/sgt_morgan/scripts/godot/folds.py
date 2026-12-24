"""Smooth normals of a game mesh, for figure.py and layout.py. (Not in part.py: a change there bakes every part again.)"""
import numpy as np


def normals(co, T):
    """One normal per vertex, area weighted, from the triangles T."""
    f = np.cross(co[T[:, 1]] - co[T[:, 0]], co[T[:, 2]] - co[T[:, 0]]); n = np.zeros((len(co), 3))
    for k in range(3):
        np.add.at(n, T[:, k], f)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
