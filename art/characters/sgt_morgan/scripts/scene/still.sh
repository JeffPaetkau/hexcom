#!/bin/bash
# The still picture from the current part caches: bash scripts/scene/still.sh <name> [samples] [--same] [--big]   (--same: him unchanged; --big: rendered at 200 % and
# shrunk, which keeps the pores, weave and strands the denoiser takes away at 100 %)
# -> renders/scene/<name>.png and <name>_{top,mid,legs}.png, the reference left and ours right.
cd "$(dirname "$0")/../.."; source cache/env.sh; N="$1"; S="${2:-96}"
P=100; case "$*" in *--big*) P=200;; esac
case "$*" in *--same*) true;; *) false;; esac || "$SGT_BLENDER" -b --python scripts/scene/soldier.py </dev/null 2>&1 | grep -E "^\[soldier\]|Error|Traceback"
"$SGT_BLENDER" -b --python scripts/scene/render_scene.py -- --figure soldier --samples "$S" --percent $P --out "$N" </dev/null 2>&1 | grep -E "^\[scene\]|Error|Traceback"
"$SGT_PYIMG" -I - "$N" <<'PY'
import sys, cv2, numpy as np
r = cv2.imread('ref/reference_full.png')[:, :, :3]; o = cv2.imread(f'renders/scene/{sys.argv[1]}.png')[:, :, :3]
if o.shape[1] > 1672:                                                # keep the big one beside it; shrink in linear light, then a light sharpening
    cv2.imwrite(f'renders/scene/{sys.argv[1]}_2x.png', o); f = o.astype(np.float32) / 255; f = np.where(f <= .04045, f / 12.92, ((f + .055) / 1.055) ** 2.4)
    f = np.clip(cv2.resize(f.astype(np.float32), (1672, 941), interpolation=cv2.INTER_AREA), 0, 1); f = np.where(f <= .0031308, f * 12.92, 1.055 * f ** (1 / 2.4) - .055).astype(np.float32)
    o = (np.clip(f + .35 * (f - cv2.GaussianBlur(f, (0, 0), .8)), 0, 1) * 255 + .5).astype(np.uint8); cv2.imwrite(f'renders/scene/{sys.argv[1]}.png', o)
for n, (x0, y0, x1, y1) in {'top': (600, 0, 980, 400), 'mid': (600, 330, 980, 640), 'legs': (600, 560, 1000, 930)}.items():
    a = np.concatenate([i[y0:y1, x0:x1] for i in (r, o)], 1); cv2.imwrite(f'renders/scene/{sys.argv[1]}_{n}.png', cv2.resize(a, None, fx=3, fy=3, interpolation=cv2.INTER_CUBIC))
PY
