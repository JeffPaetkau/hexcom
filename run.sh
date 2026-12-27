#!/bin/bash
# Runs the game from this worktree: bash run.sh [seconds] <flags after -->. It draws on a desktop nobody sees (tools/unseen.py), one run at a time.
G="$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
PY="E:/hexcom/art/characters/sgt_morgan/assets/ai/venv/Scripts/python.exe"
T=$1; shift
if [ "$1" = headless ]; then shift; timeout "$T" "$G" --audio-driver Dummy --headless --path "$(dirname "$0")/game" -- "$@"
else "$PY" -I E:/hexcom/tools/unseen.py "$T" "$(cygpath -w "$G")" --audio-driver Dummy --path "$(cd "$(dirname "$0")/game" && pwd -W)" ${SCENE:-} -- "$@"; fi
