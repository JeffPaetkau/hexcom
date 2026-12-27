#!/bin/bash
# Everything from Morgan's export to the game's files, or the later steps only.   build.sh [from]
#   from: hi (2 min) | heads (2) | cloth (15) | gear (2) | low (3) | bake (12, the default) | men (2) | game
set -e -o pipefail; cd "$(dirname "$0")"; source /e/hexcom/art/characters/sgt_morgan/cache/env.sh; CACHE=E:/hexcom/art/characters/sgt_morgan/cache/tactical/field; GAME="$(cygpath -m "$PWD/../../../game")"
from=${1:-bake}; steps="hi heads cloth gear low bake men"; on=
GODOT="${GODOT:-$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe}"
for s in $steps; do
  [ "$s" = "$from" ] && on=1; [ -n "$on" ] || continue; echo "== $s"
  case $s in
    hi) bash blend.sh export_hi.py | grep "^\[hi\]" ;;
    heads) for p in heads arms prints; do "$SGT_PYIMG" -I $p.py; done; bash blend.sh rifle.py | grep "^\[rifle\]"; "$SGT_PYIMG" -I rifle.py ;;
    cloth) "$SGT_PYIMG" -I cut.py; for g in jacket shirt tee; do bash blend.sh tailor.py -- $g | grep "^\[tailor\]" & done; wait; "$SGT_PYIMG" -I hang.py; "$SGT_PYIMG" -I shell.py ;;
    gear) "$SGT_PYIMG" -I mesh_gear.py ;;
    low) "$SGT_PYIMG" -I wrap.py; bash blend.sh lowpoly.py -- jacket shirt tee kit weapons carrier belt trousers boots neckcloth knees gloves {jacket,shirt,tee,kit,carrier,belt,trousers,boots,neckcloth,knees,gloves}:{1,2} 2>&1 | grep -E "^\[low\]|Error" ;;
    bake) "$SGT_PYIMG" -I wear.py sheet & "$SGT_PYIMG" -I bake.py kit; wait $!; "$SGT_PYIMG" -I wear.py kits; "$SGT_PYIMG" -I bake.py weapons --size 1024 ;;
    men) "$SGT_PYIMG" -I wear.py men ;;
  esac
done
"$SGT_PYIMG" -I textures.py
"$GODOT" --headless --path "$GAME" --script "$(cygpath -m "$PWD/make_soldiers.gd")" -- "$CACHE" 2>&1 | grep -E "make|rror"
"$GODOT" --headless --path "$GAME" --import 2>&1 | grep -iE "error" || true
echo "== built"
