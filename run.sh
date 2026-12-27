#!/bin/bash
# Runs the game from this worktree: bash run.sh [seconds] <flags after -->. It draws on a desktop nobody sees (unseen.py): no window on any
# screen, one run at a time from whatever worktree, and none while Jeff plays: it waits its turn, and the seconds count from its start.
G="$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
D=$(cd "$(dirname "$0")" && pwd -W); T=$1; shift
if [ "$1" = headless ]; then shift; timeout "$T" "$G" --audio-driver Dummy --headless --path "$D/game" -- "$@"
else
  U=E:/hexcom/tools/unseen.py; [ -f "$U" ] || U="$D/tools/unseen.py"
  python -I "$U" "$T" "$G" --audio-driver Dummy --path "$D/game" -- "$@"
fi
