#!/bin/bash
# Makes the raid's Morgan out of the showcase's: bash morgan.sh <game/characters/morgan> <cache folder> [mesh] [textures]
# He lands in game/assets/soldiers/morgan, in git since 27 December 2026; without it the raid's leader is the plain figure.
# Needs $SGT_PYIMG (python with numpy and PIL) and $GODOT.
set -e
HERE="$(cd "$(dirname "$0")" && pwd -W 2>/dev/null || pwd)"; GAME="$HERE/../../../game"; TO="$GAME/assets/soldiers/morgan"; FROM="$1"; CACHE="$2"; shift 2
"$SGT_PYIMG" -I "$HERE/morgan.py" "$FROM" "$CACHE" "$TO" "$@"
case "$*" in ""|*textures*) "$SGT_PYIMG" -I "$HERE/morgan_tan.py";; esac      # only on new sheets, or it would tan him twice
"$GODOT" --headless --path "$GAME" --script "$HERE/morgan_mesh.gd" -- "$CACHE" "$FROM" 2>&1 | grep -E "morgan|rror"
"$GODOT" --headless --path "$GAME" --script "$HERE/morgan_cap.gd" 2>&1 | grep -E "morgan|rror"
"$GODOT" --headless --path "$GAME" --import > /dev/null 2>&1 || true
# as the other soldiers' pictures: compressed for the card, with smaller copies for far off
for f in "$TO"/*.webp.import; do
  n=2; case "$f" in *normal*) n=1;; esac
  sed -i "s/^compress\/mode=.*/compress\/mode=2/; s/^compress\/high_quality=.*/compress\/high_quality=true/; s/^compress\/normal_map=.*/compress\/normal_map=$n/; s/^mipmaps\/generate=.*/mipmaps\/generate=true/; s/^detect_3d\/compress_to=.*/detect_3d\/compress_to=0/" "$f"
done
"$GODOT" --headless --path "$GAME" --import 2>&1 | grep -iE "error" || true
du -sh "$TO"
