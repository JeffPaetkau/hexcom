#!/bin/bash
# Everything from Morgan's export to the game's files, or the later steps only.   build.sh [from] [size]
#   from: hi (2 min) | heads (1) | shell (3) | gear (2) | low (4) | bake (8, the default) | meshes (weights and wearing only) | game     size: 4096
set -e -o pipefail; cd "$(dirname "$0")"; source /e/hexcom/art/characters/sgt_morgan/cache/env.sh; CACHE=E:/hexcom/art/characters/sgt_morgan/cache/tactical/field; GAME="$(cygpath -m "$PWD/../../../game")"
from=${1:-bake}; size=${2:-4096}; steps="hi heads shell gear low bake"; on=
GODOT="${GODOT:-$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe}"
for s in $steps; do
  [ "$s" = "$from" ] && on=1; [ -n "$on" ] || continue; echo "== $s"
  case $s in
    hi) "$SGT_BLENDER" -b --python-exit-code 1 --python export_hi.py | grep "^\[hi\]" ;;
    heads) for p in heads arms prints; do "$SGT_PYIMG" -I $p.py; done; "$SGT_BLENDER" -b --python-exit-code 1 --python rifle.py | grep "^\[rifle\]"; "$SGT_PYIMG" -I rifle.py ;;
    shell) "$SGT_PYIMG" -I shell.py ;;
    gear) "$SGT_PYIMG" -I mesh_gear.py ;;
    low) "$SGT_BLENDER" -b --python-exit-code 1 --python lowpoly.py 2>&1 | grep -E "^\[low\]|Error" ;;
    bake) for f in squad enemy off weapons; do "$SGT_PYIMG" -I bake.py $f --size $(case $f in weapons) echo $((size / 4)) ;; off) echo $((size / 2)) ;; *) echo $size ;; esac); done ;;
  esac
done
[ "$from" = meshes ] && "$SGT_PYIMG" -I bake.py --meshes
"$SGT_PYIMG" -I textures.py
"$GODOT" --headless --path "$GAME" --script "$(cygpath -m "$PWD/make_soldiers.gd")" -- "$CACHE" 2>&1 | grep -E "make|rror"
"$GODOT" --headless --path "$GAME" --import 2>&1 | grep -iE "error" || true
echo "== built"
