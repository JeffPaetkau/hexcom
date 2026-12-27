#!/bin/bash
# The sounds of a raid in about a minute, played by the game itself into a file: bash tools/sound/test.sh out.wav [keep.avi]
# As a film, for only then do frames and sound keep the same time; the film is thrown away unless it is given a name. The window opens on the small fourth screen.
G="$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
ROOT="$(cd "$(dirname "$0")/../.." && pwd -W)"
OUT="$(realpath -m "$1")"; OUT="$(cygpath -m "$OUT")"
mkdir -p "$ROOT/tmp" "$(dirname "$OUT")"
timeout 600 "$G" --audio-driver Dummy --path "$ROOT/game" --position 7700,760 --write-movie "$ROOT/tmp/sound_test.avi" --fixed-fps 60 -- --sound-test "$OUT" --seed 1
if [ -n "$2" ]; then mv "$ROOT/tmp/sound_test.avi" "$2"; else rm -f "$ROOT/tmp/sound_test.avi"; fi
