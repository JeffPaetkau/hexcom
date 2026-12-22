"""bake.npz -> the maps Blender uses: albedo with its holes filled, pore relief, roughness, hair and beard masks.

  "$SGT_PYIMG" -I scripts/parts/scanhead/finish.py
"""
import os, sys, time
import numpy as np, cv2
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ict, bake as B, fit as F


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
        fill = B.pull(tex, w)
        a = cv2.GaussianBlur(w, (0, 0), S / 1400)[..., None] * (w > 0)[..., None]
        out = np.where(m[..., None], tex * a + fill * (1 - a), fill).astype(np.float32)
        # skin tone below the collar line, where the shirt was
        if name == "neck":
            low = pos[..., 1] < ey - 150
            t = np.clip((ey - 140 - pos[..., 1]) / 20, 0, 1)[..., None] * (1 - w[..., None])
            out = np.where(m[..., None], out * (1 - t) + skin * .95 * t, out).astype(np.float32)
        s8 = lambda x: (np.clip(x, 0, 1) * 255 + .5).astype(np.uint8)
        cv2.imwrite(os.path.join(B.TEX, f"{name}_albedo.png"), cv2.cvtColor(s8(B.srgb(out)), cv2.COLOR_RGB2BGR))
        # relief: fine light and dark of the skin, in log luminance, between two scales; hairs count less than pores
        L = np.log(np.maximum(out @ np.float32([.2126, .7152, .0722]), 2e-3))
        k = S / 4096 * (1 if name == "face" else 2)
        band = cv2.GaussianBlur(L, (0, 0), 1.2 * k) - cv2.GaussianBlur(L, (0, 0), 9 * k)
        wide = cv2.GaussianBlur(L, (0, 0), 6 * k) - cv2.GaussianBlur(L, (0, 0), 40 * k)
        h = np.clip(band * 1.0, -.35, .25) + np.clip(wide * .7, -.35, .25)
        h *= np.clip(cv2.GaussianBlur(w, (0, 0), 6 * k), 0, 1)
        cv2.imwrite(os.path.join(B.TEX, f"{name}_height.png"), (np.clip(.5 + h * .8, 0, 1) * 65535).astype(np.uint16))
        prev.append(cv2.resize(s8(B.srgb(out)), (1300, 1300), interpolation=cv2.INTER_AREA))
    cv2.imwrite(os.path.join(F.OUT, "maps.png"), cv2.cvtColor(np.concatenate(prev, 1), cv2.COLOR_RGB2BGR))


if __name__ == "__main__":
    main()
    sys.stdout.flush(); os._exit(0)
