"""The plates' painted wear read off the reference (2026-12-22, for the still; armour.md section 16). The arm crops and the knee
close-ups are flattened plate by plate (each divided by its own broad shading, so the drawing's light is not baked in) into one
atlas of albedo ratios (0.5 = no change) for UV.Paint. The upper arms' plates know their drawn pixel (plate_kit.View); the
forearm guards and knee caps are laid on theirs by the few correspondences below. build() -> the packed image."""
import math
import os

import numpy as np

import carrier_paint as CP

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(os.path.dirname(os.path.dirname(HERE)), "ref")
SIZE = 2048
# sheet: (file, scale from the 1500-high working pixels to the file, x0, y0 in the atlas, plates' outlines in working pixels)
SHEETS = {
    "L": ("crop_arm_left_viewerright.png", (703, 1500), (8, 8), [
        [(218, 98), (240, 38), (300, 26), (345, 49), (408, 120), (452, 160), (474, 285), (481, 343), (467, 388), (370, 366), (305, 288), (266, 170)],
        [(293, 380), (328, 344), (352, 352), (410, 372), (412, 398), (442, 500), (482, 520), (499, 656), (405, 618), (385, 632), (343, 558)],
        [(412, 400), (458, 416), (490, 442), (500, 515), (480, 512), (430, 494)],
        [(262, 884), (338, 932), (392, 1000), (380, 1058), (212, 1264), (128, 1148), (48, 1160), (122, 1008), (160, 920)]]),
    "R": ("crop_arm_right_viewerleft.png", (797, 1500), (724, 8), [
        [(498, 70), (380, 146), (304, 280), (276, 376), (292, 386), (362, 282), (440, 184), (492, 96)],
        [(366, 354), (346, 345), (266, 440), (196, 556), (204, 566), (243, 552), (318, 444)],
        [(290, 657), (345, 672), (495, 727), (400, 772), (386, 868), (228, 850), (214, 760), (240, 702)]]),
    "KL": ("zoom_armour_lknee_x8.png", (500, 550), (1530, 8), [[(90, 105), (300, 58), (370, 125), (385, 210), (380, 345), (350, 460), (208, 494), (126, 412), (102, 300), (42, 235), (40, 160)]]),
    "KR": ("zoom_armour_rknee_x8.png", (500, 553), (1530, 580), [[(45, 40), (215, 62), (300, 130), (304, 215), (240, 262), (238, 370), (264, 390), (190, 484), (60, 450), (26, 330), (14, 180)]]),
}
# knee caps: (u, v) mm on the cap (+u the outside, +v up) -> working pixels of its sheet
KNEE = {"L": [((-42, 80), (90, 105)), ((32, 85), (298, 60)), ((66, 36), (388, 205)), ((64, -30), (382, 345)), ((54, -66), (350, 460)), ((-22, -85), (208, 494)),
              ((-48, -60), (126, 412)), ((-51, -30), (102, 300)), ((-66, 46), (40, 180))],
        "R": [((-42, 80), (215, 62)), ((32, 85), (48, 38)), ((66, 36), (14, 180)), ((64, -30), (24, 330)), ((54, -66), (58, 450)), ((-22, -85), (190, 484)),
              ((-48, -60), (264, 392)), ((-51, -30), (238, 300)), ((-66, 46), (308, 180))]}
# forearm guards: the drawn axis (mm from the elbow, working pixels), the direction across it toward the point of the elbow and
# the half width there
FORE = {"L": ((88, (268, 985)), (250, (130, 1212)), (0.86, 0.52), (126, 98)), "R": ((88, (222, 762)), (250, (392, 806)), (-0.10, 1.0), (108, 74))}


def homography(pairs):
    A = []
    for (u, v), (x, y) in pairs:
        A += [[u, v, 1, 0, 0, 0, -u * x, -v * x, -x], [0, 0, 0, u, v, 1, -u * y, -v * y, -y]]
    A = np.array(A, float) * 1.0
    A[:, :2] /= 60.0
    A[:, 3:5] /= 60.0
    A[:, 6:8] /= 60.0
    h = np.linalg.svd(A)[2][-1].reshape(3, 3)
    return lambda q: (lambda w: np.column_stack([w[:, 0] / w[:, 2], w[:, 1] / w[:, 2]]))(np.column_stack([q[:, 0] / 60.0, q[:, 1] / 60.0, np.ones(len(q))]) @ h.T)


def to_uv(sheet, xy):
    x0, y0 = SHEETS[sheet][2]
    w, h = SHEETS[sheet][1]
    return np.column_stack([(x0 + np.clip(xy[:, 0], 1, w - 2)) / SIZE, 1.0 - (y0 + np.clip(xy[:, 1], 1, h - 2)) / SIZE])


def knee_place():
    """Working pixels of the left knee's sheet -> (u, v) mm on the cap: the boss's corners are typed in as drawn."""
    return homography([((x - 250.0, y - 275.0), (u, v)) for (u, v), (x, y) in KNEE["L"]])


def knee_uv(side):
    f = homography(KNEE[side])
    return lambda uv: to_uv("K" + side, f(np.asarray(uv, float)))


def fore_uv(side):
    (s0, a), (s1, b), n, (r0, r1) = FORE[side]
    a, b, n = np.array(a, float), np.array(b, float), np.array(n, float)

    def f(deg, s):                                            # deg from the side the camera sees, s mm from the elbow
        t = ((np.asarray(s, float) - s0) / (s1 - s0))[:, None]
        k = np.sin(np.radians(np.clip(deg, -78, 78)))[:, None]
        return to_uv(side, a + (b - a) * t + n * k * (r0 + (r1 - r0) * t))
    return f


def set_uv(ob, uv):
    """UV.Paint from one coordinate per vertex."""
    me = ob.data
    li = np.zeros(len(me.loops), int)
    me.loops.foreach_get("vertex_index", li)
    lay = me.uv_layers.get("UV.Paint") or me.uv_layers.new(name="UV.Paint")
    lay.data.foreach_set("uv", uv[li].astype(np.float32).ravel())


def build():
    import bpy
    from eval import grade as GR
    A = np.full((SIZE, SIZE, 3), 0.5)
    for _nm, (fn, (w, h), (x0, y0), polys) in SHEETS.items():
        im = np.asarray(GR.read_png(os.path.join(REF, fn)))[..., :3].astype(float)
        if im.max() > 1.5:
            im = im / (65535.0 if im.max() > 256 else 255.0)
        L = np.where(im <= 0.04045, im / 12.92, ((im + 0.055) / 1.055) ** 2.4)
        jj, ii = np.meshgrid((np.arange(h) + 0.5) * L.shape[0] / h - 0.5, (np.arange(w) + 0.5) * L.shape[1] / w - 0.5, indexing="ij")
        i, j = np.clip(ii.astype(int), 0, L.shape[1] - 2), np.clip(jj.astype(int), 0, L.shape[0] - 2)
        fx, fy = np.clip(ii - i, 0, 1)[..., None], np.clip(jj - j, 0, 1)[..., None]
        L = L[j, i] * (1 - fx) * (1 - fy) + L[j, i + 1] * fx * (1 - fy) + L[j + 1, i] * (1 - fx) * fy + L[j + 1, i + 1] * fx * fy
        lum = L @ np.array([0.2126, 0.7152, 0.0722])
        gy, gx = np.mgrid[0:h, 0:w]
        pts = np.column_stack([gx.ravel() + 0.5, gy.ravel() + 0.5])
        out = np.full((h, w, 3), 0.5)
        for poly in polys:
            import carrier_kit as CK
            P = np.array(poly, float)
            lo, hi = np.maximum(P.min(0).astype(int) - 40, 0), np.minimum(P.max(0).astype(int) + 40, [w, h])
            sel = (slice(lo[1], hi[1]), slice(lo[0], hi[0]))
            d = CK.poly_dist(pts.reshape(h, w, 2)[sel].reshape(-1, 2), P).reshape(hi[1] - lo[1], hi[0] - lo[0])
            m = (d > 0).astype(float)
            s = 0.16 * math.sqrt(m.sum())
            l_ = lum[sel]
            broad = CP.blur(l_ * m, s) / np.maximum(CP.blur(m, s), 1e-3)
            r = np.clip(l_ / np.maximum(broad, 1e-4), 0.08, 4.0)
            r = r + 0.5 * (r - CP.blur(r, 2.5))
            r = np.clip(r, 0.16, 1.98)
            c = L[sel] / np.maximum(l_[..., None], 1e-4)
            med = np.median(c[d > 3], axis=0)
            c = 1 + 0.75 * (np.clip(np.stack([CP.blur(c[..., k], 2.0) for k in range(3)], 2) / med, 0.6, 1.6) - 1)
            R = np.clip(r[..., None] * c, 0.05, 1.98) * 0.5
            # the outline's own pixels belong half to the background: fade to neutral across them, and keep a margin
            k = np.clip((d - 2.0) / 5.0, 0, 1)[..., None]
            out[sel] = np.where(m[..., None] > 0, 0.5 + (R - 0.5) * k, out[sel])
        A[y0:y0 + h, x0:x0 + w] = out
    old = bpy.data.images.get("Armour.Img.Paint")
    if old:
        bpy.data.images.remove(old)
    img = bpy.data.images.new("Armour.Img.Paint", SIZE, SIZE, alpha=False)
    img.colorspace_settings.name = "Non-Color"
    px = np.ones((SIZE, SIZE, 4), np.float32)
    px[..., :3] = A[::-1]
    img.pixels.foreach_set(px.ravel())
    img.update()
    img.pack()
    return img
