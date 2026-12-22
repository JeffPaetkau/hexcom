#!/bin/bash
# The still picture from the current part caches: bash scripts/scene/still.sh <name> [samples] [--same]   (--same: him unchanged)
# -> renders/scene/<name>.png and <name>_{top,mid,legs}.png, the reference left and ours right.
cd "$(dirname "$0")/../.."; source cache/env.sh; N="$1"; S="${2:-96}"
[ "$3" = "--same" ] || "$SGT_BLENDER" -b --python scripts/scene/soldier.py </dev/null 2>&1 | grep -E "^\[soldier\]|Error|Traceback"
"$SGT_BLENDER" -b --python scripts/scene/render_scene.py -- --figure soldier --samples "$S" --percent 100 --out "$N" </dev/null 2>&1 | grep -E "^\[scene\]|Error|Traceback"
"$SGT_PYIMG" -I - "$N" <<'PY'
import sys, cv2, numpy as np
r = cv2.imread('ref/reference_full.png')[:, :, :3]; o = cv2.imread(f'renders/scene/{sys.argv[1]}.png')[:, :, :3]
for n, (x0, y0, x1, y1) in {'top': (600, 0, 980, 400), 'mid': (600, 330, 980, 640), 'legs': (600, 560, 1000, 930)}.items():
    a = np.concatenate([i[y0:y1, x0:x1] for i in (r, o)], 1); cv2.imwrite(f'renders/scene/{sys.argv[1]}_{n}.png', cv2.resize(a, None, fx=3, fy=3, interpolation=cv2.INTER_CUBIC))
PY
