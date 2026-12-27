"""Shot from his left he goes down on his right side: knees, hip, shoulder, and the head last. Nobody on the recordings ends on his side, so this one is
worked out by hand as a jointed figure; how long he takes to the ground is what the recorded falls take (90_18).

    <venv python> -I aside.py out.png     # the keys as a stick figure from the front, from his right and from above
"""
import sys
import numpy as np

THIGH, SHIN, REACH = 0.460, 0.4607, 0.915
UPPER, FORE = 0.28, 0.27
SOCKET, SHOULDER = 0.1125, 0.2114
# seconds | pelvis right, up, back | hip forward, left, right | chest the same | head the same | right and left ankle | which way the right and left knee point
# | right and left palm from between the shoulders in the chest's frame | elbows the same way
KEYS = [
    (0.00, (0.00, 0.93, 0.00), (4, 0, 0), (8, 0, 0), (6, 0, 0), (0.14, .112, 0.02), (-0.14, .112, -0.02), (0.2, 0, -1), (-0.2, 0, -1), (0.16, -0.36, -0.26), (-0.10, -0.24, -0.42), (0.4, -0.8, 0), (-0.4, -0.8, -0.1)),
    (0.10, (0.03, 0.89, 0.01), (6, -4, 4), (6, -14, 15), (-6, 12, -10), (0.14, .112, 0.02), (-0.14, .112, -0.02), (0.3, 0, -1), (0.1, 0, -1), (0.26, -0.40, -0.22), (-0.26, -0.24, -0.34), (0.6, -0.8, 0.1), (-0.8, -0.5, 0)),
    (0.22, (0.09, 0.74, 0.03), (14, -6, 10), (22, -10, 22), (10, 6, 6), (0.15, .112, 0.02), (-0.13, .115, -0.02), (0.5, 0, -1), (0.35, 0, -1), (0.36, -0.40, -0.26), (-0.40, -0.22, -0.26), (0.8, -0.6, 0.1), (-0.9, -0.2, 0.1)),
    (0.34, (0.22, 0.50, 0.06), (18, 2, 30), (30, 0, 38), (34, 6, 26), (0.12, .105, 0.03), (-0.12, .120, -0.01), (0.85, 0, -1), (0.7, 0, -1), (0.40, -0.22, -0.38), (-0.46, -0.12, -0.18), (0.8, -0.5, 0.1), (-0.9, 0.1, 0.1)),
    (0.45, (0.38, 0.25, 0.08), (14, 8, 62), (30, 10, 56), (36, 16, 40), (0.03, .095, 0.10), (-0.10, .125, 0.00), (0.9, 0, -1), (0.9, 0.2, -1), (0.36, 0.02, -0.44), (-0.44, -0.10, -0.22), (0.6, -0.4, -0.3), (-0.8, 0.2, -0.2)),
    (0.53, (0.46, 0.185, 0.07), (12, 12, 80), (22, 16, 80), (18, 16, 62), (-0.03, .085, 0.17), (-0.09, .130, 0.02), (0.7, 0, -1), (0.8, 0.3, -1), (0.24, 0.16, -0.46), (-0.30, -0.14, -0.36), (0.5, -0.2, -0.6), (-0.6, 0.1, -0.5)),
    (0.60, (0.49, 0.180, 0.06), (14, 14, 87), (18, 18, 86), (6, 16, 97), (-0.05, .080, 0.20), (-0.08, .160, 0.04), (0.6, 0, -1), (0.7, 0.3, -1), (0.16, 0.20, -0.44), (-0.08, -0.18, -0.46), (0.5, 0, -0.8), (-0.4, 0, -0.7)),
    (0.70, (0.51, 0.190, 0.05), (18, 16, 84), (20, 20, 80), (12, 18, 80), (-0.06, .080, 0.21), (-0.08, .170, 0.02), (0.5, 0, -1), (0.6, 0.2, -1), (0.15, 0.20, -0.43), (0.10, -0.20, -0.46), (0.5, 0, -0.8), (-0.2, -0.1, -0.8)),
    (0.90, (0.52, 0.180, 0.04), (22, 18, 88), (22, 24, 83), (16, 22, 90), (-0.06, .080, 0.20), (-0.06, .130, -0.10), (0.4, 0, -1), (0.4, 0.0, -1), (0.15, 0.20, -0.43), (0.15, -0.20, -0.44), (0.5, 0, -0.8), (-0.1, -0.1, -0.8)),
    (1.20, (0.52, 0.175, 0.04), (22, 20, 90), (24, 28, 85), (18, 25, 93), (-0.06, .080, 0.20), (-0.05, .095, -0.14), (0.4, 0, -1), (0.4, -0.1, -1), (0.15, 0.20, -0.42), (0.17, -0.20, -0.42), (0.5, 0, -0.8), (-0.1, -0.1, -0.8)),
]


def turn(forward, left, right):
    a, b, c = np.radians(left), -np.radians(forward), -np.radians(right)
    y = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    x = np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]])
    z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]])
    return y @ x @ z


def at(t):
    """Through the keys without going past any of them."""
    T = np.array([k[0] for k in KEYS]); V = np.array([np.concatenate(k[1:]) for k in KEYS])
    i = int(np.clip(np.searchsorted(T, t) - 1, 0, len(T) - 2)); h = T[i + 1] - T[i]; u = np.clip((t - T[i]) / h, 0, 1)
    def go(j):
        if j in (0, len(T) - 1): return np.zeros(V.shape[1])
        b, a = T[j] - T[j - 1], T[j + 1] - T[j]; x, y = (V[j] - V[j - 1]) / b, (V[j + 1] - V[j]) / a; w, v = 2 * a + b, a + 2 * b
        with np.errstate(all="ignore"): return np.nan_to_num(np.where(x * y > 0, (w + v) / (w / x + v / y), 0.0))
    return (2 * u**3 - 3 * u * u + 1) * V[i] + (u**3 - 2 * u * u + u) * h * go(i) + (3 * u * u - 2 * u**3) * V[i + 1] + (u**3 - u * u) * h * go(i + 1)


def bend(a, b, first, second, pole):
    """The joint between two bones, and the far end where they can reach it."""
    d = b - a; far = np.linalg.norm(d); most = first + second - 0.006
    if far > most: b = a + d / far * most; d, far = b - a, most
    u = d / far; p = pole - u * (pole @ u); p /= np.linalg.norm(p); c = np.clip((first**2 + far**2 - second**2) / (2 * first * far), -1, 1)
    return a + (u * c + p * np.sqrt(1 - c * c)) * first, b


def pose(t):
    v = at(t).reshape(-1, 3); pelvis, ankles, points = v[0].copy(), [v[5].copy(), v[4].copy()], [v[7], v[6]]
    hip, chest, head = turn(*v[1]), turn(*v[2]), turn(*v[3])
    middle = turn(*(v[1] * 0.55 + v[2] * 0.45)); ribs = pelvis + hip @ [0, .1019, .0223] + middle @ [0, .1376, .0037]; shoulders = ribs + chest @ [0, .2535, -.0482]
    o = {"pelvis": pelvis, "hip": hip, "chest": chest, "head": head, "shoulders": shoulders, "neck": ribs + chest @ [0, .3612, -.0432], "ankles": [], "toes": [], "knees": [], "hands": [], "elbows": []}
    for k, side in enumerate((-1, 1)):
        knee, ankle = bend(pelvis + hip @ [side * SOCKET, 0, 0], ankles[k], THIGH, SHIN, points[k])
        if knee[1] < 0.075: knee[1] = 0.075
        # Standing the sole is on the ground; lying the foot hangs on in the line of the shin.
        lies = np.clip((0.5 - pelvis[1]) / 0.3, 0, 1); shin = (ankle - knee) / np.linalg.norm(ankle - knee)
        flat = np.array([side * 0.15, -0.36, -1]); fore = np.cross(np.cross(shin, points[k]), shin); hangs = shin * 0.75 + fore / np.linalg.norm(fore) * 0.66
        toe = flat / np.linalg.norm(flat) * (1 - lies) + hangs * lies; toe = ankle + 0.17 * toe / np.linalg.norm(toe)
        hand = shoulders + chest @ v[9 - k]; hand[1] = max(hand[1], 0.05)
        elbow, hand = bend(shoulders + chest @ [side * SHOULDER, 0, 0], hand, UPPER, FORE, chest @ v[11 - k]); elbow[1] = max(elbow[1], 0.055); toe[1] = max(toe[1], 0.04)
        for n, x in (("knees", knee), ("ankles", ankle), ("toes", toe), ("hands", hand), ("elbows", elbow)): o[n].append(x)
    return o


def aside(quaternion, every=1 / 30, seconds=1.2):
    all_ = [pose(t) for t in np.arange(0, seconds, every)]
    out = {"from": "by hand, timed after 90_18", "every": every, "pelvis": np.array([o["pelvis"] for o in all_])}
    for k in ("hip", "chest", "head"):
        q = np.array([quaternion(o[k]) for o in all_])
        for i in range(1, len(q)):
            if q[i] @ q[i - 1] < 0: q[i] *= -1
        out[k] = q
    for k in ("ankles", "toes", "knees", "hands", "elbows"): out[k] = [np.array([o[k][s] for o in all_]) for s in (0, 1)]
    return out


if __name__ == "__main__":
    from PIL import Image, ImageDraw
    times = np.linspace(0, 1.2, 14); size, scale = 230, 95; sheet = Image.new("RGB", (size * len(times), size * 3), (205, 205, 205)); d = ImageDraw.Draw(sheet)
    for i, t in enumerate(times):
        o = pose(t)
        for j, view in enumerate((lambda p: (-p[0] + .4, p[1], -p[2]), lambda p: (-p[2], p[1], p[0]), lambda p: (p[0] - .3, -p[2] + 1.1, p[1]))):
            xy = lambda p: (size * i + size / 2 + view(p)[0] * scale, size * j + size - 14 - view(p)[1] * scale)
            if j < 2: d.line([(size * i, size * j + size - 14), (size * i + size, size * j + size - 14)], fill=(120, 120, 120))
            green, blue, red = (90, 110, 80), (60, 90, 190), (190, 70, 50); crown = o["neck"] + o["head"] @ [0, .2, -.02]
            seg = [(o["pelvis"], o["shoulders"], 24, green), (o["neck"], crown, 15, (200, 150, 120)), (crown, crown + o["head"] @ [0, -.06, -.13], 5, (120, 60, 40))]
            for s, col in ((0, blue), (1, red)):
                x = (-1, 1)[s]; seg += [(o["pelvis"] + o["hip"] @ [x * SOCKET, 0, 0], o["knees"][s], 13, col), (o["knees"][s], o["ankles"][s], 10, col), (o["ankles"][s], o["toes"][s], 8, tuple(c // 2 for c in col)),
                                        (o["shoulders"] + o["chest"] @ [x * SHOULDER, 0, 0], o["elbows"][s], 8, tuple(min(255, c + 60) for c in col)), (o["elbows"][s], o["hands"][s], 7, tuple(min(255, c + 60) for c in col))]
            for a, b, w, col in sorted(seg, key=lambda q: view(q[0])[2] + view(q[1])[2]): d.line([xy(a), xy(b)], fill=col, width=w); [d.ellipse([xy(p)[0] - w / 2, xy(p)[1] - w / 2, xy(p)[0] + w / 2, xy(p)[1] + w / 2], fill=col) for p in (a, b)]
        d.text((size * i + 4, 4), f"{t:.2f}", fill=(0, 0, 0))
    sheet.save(sys.argv[1])
