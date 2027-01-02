#!/bin/bash
# Runs the game from this worktree: bash run.sh [seconds] <flags after -->. It draws on a desktop nobody sees (unseen.py): no window on any
# screen, one run at a time from whatever worktree, and none while Jeff plays: it waits its turn, and the seconds count from its start.
# HEXCOM_FPS=30: every frame counts as a thirtieth of a second however long it takes, for films that are saved picture by picture.
G="$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
# A scene other than the raid comes first: bash run.sh 60 res://scenes/GridDemo.tscn --views yard --shot E:/somewhere/grid
D=$(cd "$(dirname "$0")" && pwd -W); T=$1; shift; S=()
if [ "$1" = headless ]; then shift; case "$1" in res://*) S=("$1"); shift;; esac
  timeout "$T" "$G" --audio-driver Dummy --headless ${HEXCOM_FPS:+--fixed-fps $HEXCOM_FPS} --path "$D/game" "${S[@]}" -- "$@"
else
  case "$1" in res://*) S=("$1"); shift;; esac
  U=E:/hexcom/tools/unseen.py; [ -f "$U" ] || U="$D/tools/unseen.py"
  python -I "$U" "$T" "$G" --audio-driver Dummy ${HEXCOM_FPS:+--fixed-fps $HEXCOM_FPS} --path "$D/game" "${S[@]}" -- "$@"
fi
