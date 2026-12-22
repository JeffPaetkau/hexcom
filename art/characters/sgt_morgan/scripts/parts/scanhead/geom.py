"""Rasteriser, cameras and MediaPipe for the scan head (numpy + numba; no bpy). Model space here: ICT axes in mm
(+Y up, +Z out of the face, +X his left). A camera is (rvec, t, f, cx, cy, w, h), OpenCV style: x right, y down."""
import math, os
import numpy as np
import numba as nb

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
FLIP = np.diag([1.0, -1.0, -1.0])


def rodrigues(r):
    th = float(np.linalg.norm(r))
    if th < 1e-12:
        return np.eye(3)
    k = np.asarray(r) / th
    K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]])
    return np.eye(3) + math.sin(th) * K + (1 - math.cos(th)) * K @ K


class Cam:
    def __init__(s, r, t, f, cx, cy, w, h):
        s.r, s.t, s.f, s.cx, s.cy, s.w, s.h = np.asarray(r, float), np.asarray(t, float), float(f), cx, cy, w, h
        s.R = FLIP @ rodrigues(s.r)

    def cam(s, P):
        return P @ s.R.T + s.t

    def project(s, P):
        q = s.cam(P)
        return np.stack([s.f * q[:, 0] / q[:, 2] + s.cx, s.f * q[:, 1] / q[:, 2] + s.cy], 1), q[:, 2]

    @property
    def eye(s):
        return -s.R.T @ s.t

    def scaled(s, k):
        return Cam(s.r, s.t, s.f * k, s.cx * k, s.cy * k, int(round(s.w * k)), int(round(s.h * k)))

    def dump(s):
        return dict(r=s.r.tolist(), t=s.t.tolist(), f=s.f, cx=s.cx, cy=s.cy, w=s.w, h=s.h)


@nb.njit(cache=True)
def raster(xy, z, T, w, h):
    """Per pixel: triangle index (-1 empty) and perspective-correct barycentrics, nearest surface."""
    tid = np.full((h, w), -1, np.int32)
    zb = np.full((h, w), 1e30)
    bc = np.zeros((h, w, 3), np.float32)
    for i in range(T.shape[0]):
        a, b, c = T[i]
        if z[a] <= 1 or z[b] <= 1 or z[c] <= 1:
            continue
        x0, y0, x1, y1, x2, y2 = xy[a, 0], xy[a, 1], xy[b, 0], xy[b, 1], xy[c, 0], xy[c, 1]
        A = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(A) < 1e-12:
            continue
        xa, xb = max(int(min(x0, x1, x2) - 0.5), 0), min(int(max(x0, x1, x2) + 0.5), w - 1)
        ya, yb = max(int(min(y0, y1, y2) - 0.5), 0), min(int(max(y0, y1, y2) + 0.5), h - 1)
        for py in range(ya, yb + 1):
            for px in range(xa, xb + 1):
                X, Y = px + 0.5, py + 0.5
                u = ((x1 - X) * (y2 - Y) - (x2 - X) * (y1 - Y)) / A
                v = ((x2 - X) * (y0 - Y) - (x0 - X) * (y2 - Y)) / A
                g = 1 - u - v
                if u < -1e-9 or v < -1e-9 or g < -1e-9:
                    continue
                iz = u / z[a] + v / z[b] + g / z[c]
                d = 1 / iz
                if d < zb[py, px]:
                    zb[py, px] = d
                    tid[py, px] = i
                    bc[py, px, 0], bc[py, px, 1], bc[py, px, 2] = u / z[a] * d, v / z[b] * d, g / z[c] * d
    return tid, bc, zb


def render(P, T, cam, attr=None, cull=False):
    if T.max() >= len(P):
        raise IndexError(f"triangle vertex {T.max()} of {len(P)}")    # numba does not check
    xy, z = cam.project(P)
    if cull:
        a, b, c = xy[T[:, 0]], xy[T[:, 1]], xy[T[:, 2]]
        ar = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1])
        keep = np.flatnonzero(ar < 0)
        tid, bc, zb = raster(xy, z, T[keep], cam.w, cam.h)
        tid = np.where(tid >= 0, keep[tid], -1).astype(np.int32)
    else:
        tid, bc, zb = raster(xy, z, T, cam.w, cam.h)
    if attr is None:
        return tid, bc, zb
    m = tid >= 0
    out = np.zeros(tid.shape + attr.shape[1:], np.float32)
    out[m] = np.einsum("nk,nk...->n...", bc[m], attr[T[tid[m]]])
    return out, m


def normals(P, T):
    n = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    N = np.zeros_like(P)
    for k in range(3):
        np.add.at(N, T[:, k], n)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)


def shade(P, T, cam, col, light=(0.25, 0.45, 0.9), amb=0.45):
    """A plain lit picture (uint8 RGB) for MediaPipe and for looking at the form. col: per-vertex linear-ish RGB."""
    N = normals(P, T)
    L = np.array(light) / np.linalg.norm(light)
    out, m = render(P, T, cam, np.concatenate([N, col], 1).astype(np.float32))
    n = out[..., :3] / np.maximum(np.linalg.norm(out[..., :3], axis=2, keepdims=True), 1e-9)
    s = amb + (1 - amb) * np.clip(n @ L, 0, 1)
    img = np.where(m[..., None], out[..., 3:] * s[..., None], 0.68)
    return (np.clip(img, 0, 1) * 255).astype(np.uint8)


def sample(img, xy, interp=None):
    """Bilinear picture samples at continuous pixels xy (n, 2)."""
    import cv2
    n, w = len(xy), 1024
    h = (n + w - 1) // w
    m = np.zeros((h * w, 2), np.float32)
    m[:n] = xy - 0.5
    m = m.reshape(h, w, 2)
    r = cv2.remap(img, m[..., 0], m[..., 1], cv2.INTER_LINEAR if interp is None else interp, borderMode=cv2.BORDER_REPLICATE)
    return r.reshape((h * w,) + img.shape[2:])[:n]


_DET = None


def landmarks(rgb):
    """MediaPipe's 478 points in the image's pixels, or None."""
    global _DET
    import mediapipe as mp
    from mediapipe.tasks.python import BaseOptions, vision
    if _DET is None:
        buf = open(os.path.join(PROJECT, "assets", "ai", "mediapipe", "face_landmarker.task"), "rb").read()
        _DET = vision.FaceLandmarker.create_from_options(vision.FaceLandmarkerOptions(
            base_options=BaseOptions(model_asset_buffer=buf), num_faces=1, min_face_detection_confidence=0.2,
            min_face_presence_confidence=0.2))
    r = _DET.detect(mp.Image(image_format=mp.ImageFormat.SRGB, data=np.ascontiguousarray(rgb)))
    if not r.face_landmarks:
        return None
    h, w = rgb.shape[:2]
    return np.array([(p.x * w, p.y * h) for p in r.face_landmarks[0]])
