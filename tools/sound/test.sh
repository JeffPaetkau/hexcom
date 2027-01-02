#!/bin/bash
# The sounds of a raid in a minute and a half, played by the game itself into a file: bash tools/sound/test.sh out.wav [film.avi | --with-him | --near]
# Without a window, unless a film is asked for: that is drawn by tools/unseen.py, on a desktop nobody sees.
G="$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
ROOT="$(cd "$(dirname "$0")/../.." && pwd -W)"
OUT="$(realpath -m "$1")"; OUT="$(cygpath -m "$OUT")"
mkdir -p "$(dirname "$OUT")"
NEAR=""; [ "$2" = "--near" ] && { NEAR="$2"; set -- "$1"; }
HIM=""; [ "$2" = "--with-him" ] && { HIM="$2"; set -- "$1"; }
if [ -n "$2" ]; then
  FILM="$(cygpath -m "$(realpath -m "$2")")"
  "${PYTHON:-E:/hexcom/art/characters/sgt_morgan/assets/ai/venv/Scripts/python.exe}" -I "$ROOT/tools/unseen.py" 900 "$G" --audio-driver Dummy --path "$ROOT/game" --write-movie "$FILM" --fixed-fps 60 -- --sound-test "$OUT" --seed 1
else
  timeout 420 "$G" --headless --audio-driver Dummy --path "$ROOT/game" --max-fps 120 -- --sound-test "$OUT" --seed 1 $HIM $NEAR
fi
