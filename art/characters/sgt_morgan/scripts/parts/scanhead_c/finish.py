"""bake.npz -> the maps Blender uses: albedo with its holes filled, pore relief, roughness, hair and beard masks.

  "$SGT_PYIMG" -I scripts/parts/scanhead/finish.py
"""
import os, sys, time
import numpy as np, cv2
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ict, bake as B, fit as F


TONE = np.float32([.79, .63, .54])              # measured in the hangar still against the drawing: R010's flat light is paler and pinker
FLATTEN = .34                                   # how much of the pictures' own soft shade (sockets, nose side) is evened out


def features(out, pos, P, ey, S, w):
    """What the drawing's face has and the pictures' has not (reviewed 2026-12-24): lines that give him his age, cooler lids, a firmer mouth, an even shadow of beard.
    pos: model mm a texel. Returns the colour and the lines, 0..1, for the relief."""
    L = P[ict.LM68]; x, y, z = pos[..., 0], pos[..., 1] - ey, pos[..., 2]; ax = np.abs(x); m = z > 40
    gray = lambda c, h_: (c @ np.float32([.2126, .7152, .0722]))[..., None] * np.float32(h_)
    def stroke(pts, wide):                                                # a soft line through points (x, y), thinning out at both ends
        q = np.array(pts, float); t_ = np.linspace(0, 1, 60); k = np.linspace(0, 1, len(q)); c = np.stack([np.interp(t_, k, q[:, 0]), np.interp(t_, k, q[:, 1])], 1); a = np.sin(np.pi * np.clip(t_ * .9 + .05, 0, 1)) ** .7
        xs, ys = x[::4, ::4].astype(np.float32), y[::4, ::4].astype(np.float32); best = np.zeros(xs.shape, np.float32)
        box = (xs > q[:, 0].min() - 5 * wide) & (xs < q[:, 0].max() + 5 * wide) & (ys > q[:, 1].min() - 5 * wide) & (ys < q[:, 1].max() + 5 * wide); xb, yb = xs[box], ys[box]; v = np.zeros(len(xb), np.float32)
        for (cx, cy), s in zip(c, a):
            v = np.maximum(v, s * np.exp(-(((xb - cx) / wide) ** 2 + ((yb - cy) / (wide * 1.2)) ** 2) / 2))
        best[box] = v
        return cv2.resize(best, (x.shape[1], x.shape[0]), interpolation=cv2.INTER_LINEAR) * m
    frown = np.maximum(stroke([(-6.5, 9), (-7.0, 17), (-5.6, 27)], 1.0), .75 * stroke([(5.8, 10), (6.6, 17), (5.6, 25)], 1.0))
    bag = np.maximum(stroke([(-14, -8), (-21, -15), (-30, -18), (-39, -16)], 1.3), stroke([(14, -8), (21, -15), (30, -18), (39, -16)], 1.3))
    # lids and sockets: the red goes, a little shade comes
    lid = np.exp(-(((ax - 31) / 17) ** 2 + ((y + 8) / 5.5) ** 2) ** 1.5) * m; sock = np.exp(-(((ax - 24) / 17) ** 2 + ((y - 9) / 9) ** 2) ** 1.5) * m
    k = np.clip(.55 * lid + .45 * sock, 0, .6)[..., None].astype(np.float32); out = out * (1 - k) + gray(out, [1.36, .93, .69]) * k
    out = out * (1 - .10 * lid - .16 * sock)[..., None]
    out = out * (1 - .34 * frown - .20 * bag)[..., None] * (1 + (.34 * frown + .20 * bag)[..., None] * np.float32([.10, -.02, -.06]))
    # mouth: corners out of the dark, the lower lip redder and as wide as the drawn one
    cor = sum(np.exp(-(((x - L[j][0]) / 4.2) ** 2 + ((pos[..., 1] - L[j][1]) / 3.2) ** 2)) for j in (48, 54)) * m
    out = out * (1 + .60 * cor * np.clip((.16 - out @ np.float32([.2126, .7152, .0722])) / .12, 0, 1))[..., None]
    mid, bot = (L[65] + L[66] + L[67]) / 3, L[57]; h_ = mid[1] - bot[1]; half = .5 * (L[54][0] - L[48][0])
    u_ = np.clip(np.abs(x - mid[0]) / (half * .88), 0, 1.2); yc = mid[1] - .5 * h_ + (.5 * h_ + .5) * u_ ** 2; lip = np.exp(-(((pos[..., 1] - yc) / (.78 * h_ * np.sqrt(np.clip(1.05 - u_ ** 2, .05, 1)))) ** 2) ** 2) * (u_ < 1.02) * m
    lip = cv2.GaussianBlur(lip.astype(np.float32), (0, 0), S / 700)[..., None]; out = out * (1 - lip + lip * np.float32([.80, .62, .64]))
    # beard: an even shadow, densest along the jaw, so that moustache and chin patch do not stand alone
    by = -y; jaw = ss_(38, 66, by + .30 * (ax - 40)) * (1 - ss_(104, 122, by)) * ss_(8, 30, z) * (1 - np.exp(-(ax / 12) ** 2) * (by < 62)); jaw = cv2.GaussianBlur((jaw * (.70 + .30 * ss_(62, 88, by))).astype(np.float32), (0, 0), S / 160)
    lum = out @ np.float32([.2126, .7152, .0722]); wide = cv2.GaussianBlur(lum.astype(np.float32), (0, 0), S / 130); pale = np.clip((wide - .10) / .16, 0, 1)
    out = out * (1 - (jaw * pale)[..., None] * np.float32([.52, .50, .46]))
    front = np.exp(-(ax / 34) ** 4) * ss_(80, 97, by) * (1 - ss_(110, 124, by)) * m; out = out * (1 - (cv2.GaussianBlur(front.astype(np.float32), (0, 0), S / 130))[..., None] * np.float32([.40, .38, .35]))      # the front of the chin is as dark as the jaw in the drawing
    patch = np.exp(-(((x) / 13) ** 2 + ((by - 71) / 9) ** 2) ** 1.5) * m; tash = np.exp(-(((ax - 20) / 12) ** 2 + ((by - 51) / 8) ** 2) ** 1.5) * m
    out = out * (1 + (.62 * patch + .22 * tash) * np.clip((.14 - lum) / .09, 0, 1))[..., None]
    return out.astype(np.float32), np.clip(frown + .8 * bag, 0, 1).astype(np.float32)


def ss_(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def main():
    Z = np.load(os.path.join(ict.WORK, "bake.npz"))
    P = np.load(os.path.join(ict.WORK, "shape.npz"))["P"]
    ey = P[ict.EYE_L[0]:ict.EYE_R[1], 1].mean()
    prev = []
    skin = None
    for name in ("face", "neck"):
        tex, have, m, pos, nor = (Z[f"{name}_{k}"] for k in ("tex", "have", "m", "pos", "nor"))
        S = tex.shape[0]
        w = cv2.erode(have, np.ones((3, 3)), iterations=S // 1024) * m
        lum = tex @ np.float32([.2126, .7152, .0722])
        if name == "face":
            # the shaded pit under the chin is shadow, not beard: lift it towards the jaw's own beard
            y, z = pos[..., 1], pos[..., 2]
            ok = (w > 0) & (pos[..., 1] < ey + 40)
            skin = np.median(tex[(w > 0) & (np.abs(y - ey + 25) < 12) & (np.abs(pos[..., 0]) > 35) & (z > 60)], 0)
            print("skin albedo", skin)
            low = cv2.GaussianBlur(lum * w, (0, 0), S / 90) / np.maximum(cv2.GaussianBlur(w, (0, 0), S / 90), 1e-3)
            under = np.clip((-nor[..., 1] - .35) / .35, 0, 1) * np.clip((ey - 70 - y) / 15, 0, 1) * m
            target = .42 * (skin @ np.float32([.2126, .7152, .0722]))
            g = np.where(low > 1e-4, np.clip(target / np.maximum(low, 1e-4), 1, 2.6), 1)
            g = cv2.GaussianBlur((1 + (g - 1) * under).astype(np.float32), (0, 0), S / 120)
            tex = tex * g[..., None]
        if name == "face":
            # even out the shade the pictures carry: brightness at a 9 mm scale, read off bare skin only (no brow, beard, hair)
            l0 = tex @ np.float32([.2126, .7152, .0722])
            med = cv2.GaussianBlur(l0 * w, (0, 0), S / 500) / np.maximum(cv2.GaussianBlur(w, (0, 0), S / 500), 1e-3)
            bare = (w > 0) & (pos[..., 1] < ey + 60) & (pos[..., 1] > ey - 42) & (np.abs(pos[..., 0]) < 64) & (med > .075)
            brow = (pos[..., 1] > ey + 9) & (med < .16)
            bare = cv2.erode((bare & ~brow).astype(np.uint8), np.ones((5, 5)), iterations=3).astype(np.float32)
            sg = S / 75
            bw = cv2.GaussianBlur(bare, (0, 0), sg)
            low = cv2.GaussianBlur(l0 * bare, (0, 0), sg) / np.maximum(bw, 1e-4)
            t0 = float(np.median(low[bare > 0]))
            g = np.exp(FLATTEN * np.clip(np.log(t0 / np.maximum(low, 1e-3)), -.35, 1.0))
            g = 1 + (g - 1) * np.clip(bw * 4, 0, 1)
            sat = np.clip((g - 1) * .35, 0, .3)[..., None]          # shaded skin is also redder: pull it back
            tex = tex * g[..., None]
            tex = tex * (1 - sat) + (tex @ np.float32([.2126, .7152, .0722]))[..., None] * sat * np.float32([1.18, .97, .86])
            # the blind pit under the chin: the throat's own stubble from just below, matched to its surroundings
            pit = (~(w > 0)) & m & (np.abs(pos[..., 0]) < 30) & (pos[..., 1] < ey - 85) & (pos[..., 1] > ey - 125)
            if pit.any():
                yy = np.flatnonzero(pit.any(1)); h = yy[-1] - yy[0] + 1
                sh = int(h * 1.12)
                src = np.roll(tex, -sh, 0); sw = np.roll(w, -sh, 0)
                a = cv2.GaussianBlur(cv2.dilate(pit.astype(np.uint8), np.ones((9, 9)), iterations=3).astype(np.float32), (0, 0), 8) * (sw > 0)
                f0 = B.pull(tex, w)
                ls = cv2.GaussianBlur(src, (0, 0), 30)
                det = src / np.maximum(ls, 1e-3)
                dk = f0 * np.clip(det, .35, 1.8)
                tex = np.where((w > 0)[..., None], tex * (1 - a[..., None]) + dk * a[..., None], dk).astype(np.float32)
                w = np.maximum(w, (a > .3).astype(np.float32))
        if name == "neck":
            # the back of the head, which no picture shows: the clipped hair either side of the gap, carried across it
            lum = tex @ np.float32([.2126, .7152, .0722]); wk = (w > 0).astype(np.float32)
            dark = cv2.GaussianBlur(lum * wk, (0, 0), S / 200) / np.maximum(cv2.GaussianBlur(wk, (0, 0), S / 200), 1e-3) < .13
            for _ in range(2):
                T2, W2 = tex.copy(), w.copy()
                for y in range(0, S):
                    k = np.flatnonzero(w[y] > 0)
                    if len(k) < 40:
                        continue
                    L_, R_ = k[k < S // 2], k[k >= S // 2]
                    if not len(L_) or not len(R_):
                        continue
                    l, r = L_[-1], R_[0]
                    gap = r - l - 1
                    if gap < 4 or gap > S * .3:
                        continue
                    g = np.arange(l + 1, r)
                    # strokes copied from the neighbouring strip, not mirrored: from the left up to the middle, then the right
                    # each side's strip ends where its picture does, and where clipped hair turns to bare skin
                    def run(edge, step):
                        n = 0
                        while n < gap and 0 <= edge + step * n < S and w[y, edge + step * n] > 0 and dark[y, edge + step * n] == dark[y, edge]:
                            n += 1
                        return min(gap // 2 + 14, n - 4)
                    sl, sr = run(l, -1), run(r, 1)
                    if max(sl, sr) < 20:
                        continue
                    a_ = l - sl + (g - l) % sl if sl >= 20 else r + sr - (r - g) % sr
                    b_ = r + sr - (r - g) % sr if sr >= 20 else l - sl + (g - l) % sl
                    f = np.clip((g - (l + r) / 2) / 14 + .5, 0, 1)[:, None]
                    T2[y, g] = tex[y, np.clip(a_, 0, S - 1)] * (1 - f) + tex[y, np.clip(b_, 0, S - 1)] * f
                    W2[y, g] = 1
                tex, w = T2, W2
                break
        fill = B.pull(tex, w)
        a = cv2.GaussianBlur(w, (0, 0), S / 1400)[..., None] * (w > 0)[..., None]
        out = np.where(m[..., None], tex * a + fill * (1 - a), fill).astype(np.float32)
        # skin tone below the collar line, where the shirt was
        if name == "neck":
            low = pos[..., 1] < ey - 150
            t = np.clip((ey - 140 - pos[..., 1]) / 20, 0, 1)[..., None] * (1 - w[..., None])
            out = np.where(m[..., None], out * (1 - t) + skin * np.float32([.80, .74, .70]) * t, out).astype(np.float32)
        # the drawing's tone goes on skin; hair keeps the photograph's own brown
        lo = cv2.GaussianBlur(out @ np.float32([.2126, .7152, .0722]), (0, 0), S / 700)
        hairy = np.clip((.17 - lo) / .10, 0, 1)
        if name == "face":
            hairy = hairy * np.clip((pos[..., 1] - ey - 20) / 25 + (np.abs(pos[..., 0]) > 58), 0, 1)
            # beside the nose root light bounces between two walls of skin and comes out orange: paler skin there
            px, py = np.abs(pos[..., 0]), pos[..., 1] - ey
            pit = np.exp(-((px - 17) / 9) ** 2 - ((py - 5) / 9) ** 2)[..., None] * .25
            gr = (out @ np.float32([.2126, .7152, .0722]))[..., None] * np.float32([1.12, .98, .9])
            out = out * (1 - pit) + gr * pit
            # ear, neck and beard carry less of the drawing's warmth than the lit face does
            cool = np.clip((ey - 62 - pos[..., 1]) / 25, 0, 1) * .30 + np.clip((np.abs(pos[..., 0]) - 70) / 8, 0, 1) * .34
            cool = np.clip(cool, 0, .4)[..., None]
            gr = (out @ np.float32([.2126, .7152, .0722]))[..., None] * np.float32([1.16, .97, .88])
            out = out * (1 - cool) + gr * cool
            # the source pictures' frown lines between the brows, eased in colour here and in relief below
            calm = np.exp(-((pos[..., 0] / 13) ** 2 + ((pos[..., 1] - ey - 21) / 15) ** 2))
            out = out * (1 - .65 * calm[..., None]) + cv2.GaussianBlur(out, (0, 0), S / 110) * .65 * calm[..., None]
            # brows and moustache a shade lighter and broken up: solid dark bars in the still
            bar = np.clip((.115 - lo) / .06, 0, 1) * np.exp(-((py - 15) / 11) ** 2) * (px < 60) + np.clip((.13 - lo) / .07, 0, 1) * np.exp(-((py + 48) / 9) ** 2) * (px < 34)
            bar = cv2.GaussianBlur(bar.astype(np.float32), (0, 0), S / 700)[..., None]
            out = out * (1 + .55 * bar)
            # stubble: the drawing's is dark and warm, most of all on the chin and under the lip
            by = ey - pos[..., 1]
            low_ = np.clip((by - 40) / 22, 0, 1) * np.clip((.36 - lo) / .16, 0, 1)
            chin = np.clip((by - 66) / 20, 0, 1) * np.clip((44 - px) / 20, 0, 1)
            k_ = cv2.GaussianBlur(np.maximum(low_ * (.62 + .10 * chin), .34 * chin).astype(np.float32), (0, 0), S / 400)[..., None]
            out = out * (1 - k_ + k_ * np.float32([.60, .50, .41]))
            # ... and even: the pictures' has patches of 2 to 5 mm that read as spots a step away. Those go, the hairs' own scale and the beard's shape stay
            cheek = np.clip((by - 36) / 16, 0, 1) * np.clip((px - 17) / 10, 0, 1); below = np.clip((by - 74) / 12, 0, 1)
            patch = cv2.GaussianBlur((np.maximum(cheek, below) * np.clip((.42 - lo) / .10, 0, 1) * (w > 0)).astype(np.float32), (0, 0), S / 250)
            ll = np.log(np.maximum(out @ np.float32([.2126, .7152, .0722]), 3e-3)).astype(np.float32)
            spots = cv2.GaussianBlur(ll, (0, 0), S / 900) - cv2.GaussianBlur(ll, (0, 0), S / 110)
            out = out * (np.exp(-.62 * patch * spots) * (1 - .15 * patch))[..., None] * (1 + patch[..., None] * np.float32([-.03, .0, .08]))
            # before his left ear the pictures' seam left folds like melted wax: plain skin there, in colour and (below) in relief
            wax = np.exp(-(((pos[..., 2] - P[ict.LM68[16], 2] - 1.5) / 8) ** 2 + ((pos[..., 1] - ey + 30) / 16) ** 2) ** 2) * (pos[..., 0] > 52) * (nor[..., 0] > .35) * (np.abs(pos[..., 0]) < 74)
            wax = cv2.GaussianBlur(wax.astype(np.float32), (0, 0), S / 250)
            out = out * (1 - .9 * wax[..., None]) + cv2.GaussianBlur(out, (0, 0), S / 130) * .9 * wax[..., None]
            # upper lids and sockets came out orange in the hangar's one-sided light: a little cooler and darker
            sock = np.exp(-((px - 31) / 20) ** 2 - ((py - 9) / 9) ** 2)[..., None] * .55
            gr = (out @ np.float32([.2126, .7152, .0722]))[..., None] * np.float32([1.14, .97, .90])
            out = out * (1 - sock) + gr * sock
        out = out * (1 - .40 * cv2.GaussianBlur(Z[f"{name}_inner"], (0, 0), S / 900))[..., None]        # the nostrils' inside is in the dark
        # the throat takes less of that warmth: measured .6 of the drawn blue there with the face's own tone
        thr = np.clip((ey - 98 - pos[..., 1]) / 18, 0, 1)[..., None]
        out = out * (1 + thr * np.float32([.36, .52, .64]))
        out = out * (TONE * (1 - hairy[..., None]) + np.float32([.8, .76, .72]) * hairy[..., None])
        # the clipped sides: the pictures' flat light leaves hair and scalp there twice as bright as the drawing's (measured in the
        # hangar still, 2026-12-22), so he read as blond at the temples
        side = np.clip((.32 - lo) / .10, 0, 1) * np.clip((np.abs(pos[..., 0]) - 52) / 10, 0, 1) * np.clip((pos[..., 1] - ey - 4) / 14, 0, 1) * m
        s8 = lambda x: (np.clip(x, 0, 1) * 255 + .5).astype(np.uint8)
        cv2.imwrite(os.path.join(B.TEX, f"{name}_roots.png"), cv2.cvtColor(s8(B.srgb(out * (1 - .52 * cv2.GaussianBlur(side.astype(np.float32), (0, 0), S / 500))[..., None])), cv2.COLOR_RGB2BGR))      # where hair grows is read off this one: repainting the skin must not give him another haircut
        out = out * (1 - np.float32([.44, .42, .38])[None, None] * cv2.GaussianBlur(side.astype(np.float32), (0, 0), S / 500)[..., None])
        line = np.zeros(out.shape[:2], np.float32)
        if name == "face":
            out, line = features(out, pos, P, ey, S, w)
        s8 = lambda x: (np.clip(x, 0, 1) * 255 + .5).astype(np.uint8)
        cv2.imwrite(os.path.join(B.TEX, f"{name}_albedo.png"), cv2.cvtColor(s8(B.srgb(out)), cv2.COLOR_RGB2BGR))
        # relief: fine light and dark of the skin, in log luminance, between two scales; hairs count less than pores
        L = np.log(np.maximum(out @ np.float32([.2126, .7152, .0722]), 2e-3))
        k = S / 4096 * (1 if name == "face" else 2)
        band = cv2.GaussianBlur(L, (0, 0), 1.2 * k) - cv2.GaussianBlur(L, (0, 0), 9 * k)
        wide = cv2.GaussianBlur(L, (0, 0), 6 * k) - cv2.GaussianBlur(L, (0, 0), 40 * k)
        h = np.clip(band * 1.0, -.35, .25) + np.clip(wide * .7, -.35, .25)
        if name == "face":
            L2 = np.log(np.maximum(cv2.GaussianBlur(tex @ np.float32([.2126, .7152, .0722]), (0, 0), 5 * k), 2e-3))
            fold = cv2.GaussianBlur(L2, (0, 0), 10 * k) - cv2.GaussianBlur(L2, (0, 0), 75 * k)
            bare_ = np.clip((np.exp(cv2.GaussianBlur(L2, (0, 0), 20 * k)) - .10) / .06, 0, 1)      # not brow, beard or hair
            h = h * (1 - .7 * calm) * (1 - .9 * wax)
            h = h + (1 - .75 * calm) * np.clip(fold, -.34, .18) * 1.05 * bare_ * (1 - .9 * wax)
        h *= np.clip(cv2.GaussianBlur(w, (0, 0), 6 * k), 0, 1)
        h = h - .30 * line
        cv2.imwrite(os.path.join(B.TEX, f"{name}_height.png"), (np.clip(.5 + h * (.8 if name == "face" else .4), 0, 1) * 65535).astype(np.uint16))
        prev.append(cv2.resize(s8(B.srgb(out)), (1300, 1300), interpolation=cv2.INTER_AREA))
    cv2.imwrite(os.path.join(F.OUT, "maps.png"), cv2.cvtColor(np.concatenate(prev, 1), cv2.COLOR_RGB2BGR))


if __name__ == "__main__":
    main()
    sys.stdout.flush(); os._exit(0)
