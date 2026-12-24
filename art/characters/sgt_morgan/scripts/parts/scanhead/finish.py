"""bake.npz -> the maps Blender uses: albedo with its holes filled, pore relief, roughness, hair and beard masks.

  "$SGT_PYIMG" -I scripts/parts/scanhead/finish.py
"""
import os, sys, time
import numpy as np, cv2
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ict, bake as B, fit as F


TONE = np.float32([.79, .63, .54])              # measured in the hangar still against the drawing: R010's flat light is paler and pinker
FLATTEN = .34                                   # how much of the pictures' own soft shade (sockets, nose side) is evened out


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
            k_ = cv2.GaussianBlur(np.maximum(low_ * (.55 + .45 * chin), .62 * chin).astype(np.float32), (0, 0), S / 400)[..., None]
            out = out * (1 - k_ + k_ * np.float32([.60, .50, .41]))
            # ... and even: the pictures' has patches of 2 to 5 mm that read as spots a step away. Those go, the hairs' own scale and the beard's shape stay
            cheek = np.clip((by - 36) / 16, 0, 1) * np.clip((px - 24) / 12, 0, 1); below = np.clip((by - 74) / 12, 0, 1)
            patch = cv2.GaussianBlur((np.maximum(cheek, below) * np.clip((.42 - lo) / .10, 0, 1) * (w > 0)).astype(np.float32), (0, 0), S / 250)
            ll = np.log(np.maximum(out @ np.float32([.2126, .7152, .0722]), 3e-3)).astype(np.float32)
            spots = cv2.GaussianBlur(ll, (0, 0), S / 900) - cv2.GaussianBlur(ll, (0, 0), S / 110)
            out = out * (np.exp(-.42 * patch * spots) * (1 - .15 * patch))[..., None] * (1 + patch[..., None] * np.float32([-.03, .0, .08]))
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
        out = out * (1 - .52 * cv2.GaussianBlur(side.astype(np.float32), (0, 0), S / 500))[..., None]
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
        cv2.imwrite(os.path.join(B.TEX, f"{name}_height.png"), (np.clip(.5 + h * (.8 if name == "face" else .4), 0, 1) * 65535).astype(np.uint16))
        prev.append(cv2.resize(s8(B.srgb(out)), (1300, 1300), interpolation=cv2.INTER_AREA))
    cv2.imwrite(os.path.join(F.OUT, "maps.png"), cv2.cvtColor(np.concatenate(prev, 1), cv2.COLOR_RGB2BGR))


if __name__ == "__main__":
    main()
    sys.stdout.flush(); os._exit(0)
