#!/bin/bash
# Runs the game from this worktree: bash run.sh [seconds] <flags after -->. Test windows open on the small fourth screen.
G="$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
T=$1; shift
if [ "$1" = headless ]; then shift; timeout "$T" "$G" --audio-driver Dummy --headless --path "$(dirname "$0")/game" -- "$@"
else timeout "$T" "$G" --audio-driver Dummy --path "$(dirname "$0")/game" --position 7700,760 -- "$@"; fi
