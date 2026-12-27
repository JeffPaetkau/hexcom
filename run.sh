#!/bin/bash
# Runs the game from this worktree: bash run.sh [seconds] <flags after -->. It draws on a desktop nobody sees (tools/unseen.py): no window on
# any screen. Not while somebody plays: then it says so and ends with 3.
G="$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
D=$(cd "$(dirname "$0")" && pwd -W); T=$1; shift
if [ "$1" = headless ]; then shift; timeout "$T" "$G" --audio-driver Dummy --headless --path "$D/game" -- "$@"
else
  bash "$D/tools/playing.sh" && { echo "somebody is playing: nothing drawn" >&2; exit 3; }
  python -I "$D/tools/unseen.py" "$T" "$G" --audio-driver Dummy --path "$D/game" -- "$@"
fi
