#!/usr/bin/env bash
# Films Sgt. Morgan standing in the real hangar for a phone: 1920x1080, 30 fps, 66 s, H.264, under 25 MB. Every frame is rendered at its
# own time (--write-movie, --fixed-fps), so a busy graphics card makes it slower, never jerky.
#   bash scripts/anim/film.sh [out.mp4] [view] [seconds] [game folder] [more arguments for the scene, e.g. --seed 3]
# view: film (hold, drift in to chest and head, back out) or any of MorganShowcase's views: hero, side, hands, face, legs, back, close.
set -e
ART="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="${1:-$ART/renders/standing/morgan_standing.mp4}"; VIEW="${2:-film}"; SECONDS_LONG="${3:-66}"; GAME="${4:-$ART/../../../game}"
shift $(( $# < 4 ? $# : 4 ))
GODOT="${GODOT:-$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64.exe}"
FPS="${FPS:-30}"; SIZE="${SIZE:-1920x1080}"; MB="${MB:-22}"
TMP="$ART/cache/godot/film_$$.avi"; LOG="$ART/cache/godot/film_$VIEW.log"
mkdir -p "$(dirname "$OUT")"
trap 'rm -f "$TMP" "$GAME/override.cfg"' EXIT
# The movie takes its size from the project, whatever the window is told; an override file beside project.godot is the way round that.
printf "[display]\nwindow/size/viewport_width=%s\nwindow/size/viewport_height=%s\n" "${SIZE%x*}" "${SIZE#*x}" > "$GAME/override.cfg"
( cd "$GAME" && "$GODOT" --path . res://scenes/Hangar.tscn --windowed --write-movie "$(cygpath -m "$TMP")" \
    --fixed-fps "$FPS" --quit-after $((SECONDS_LONG * FPS)) -- --view "$VIEW" --film "$@" ) > "$LOG" 2>&1 || true
[ -s "$TMP" ] || { echo "nothing filmed; see $LOG"; exit 1; }
# Two passes to a size, not a quality, so it always fits.
RATE=$(( MB * 8000 / SECONDS_LONG ))k
cd "$ART/cache/godot"
ffmpeg -y -loglevel error -i "$TMP" -c:v libx264 -preset slow -b:v "$RATE" -pass 1 -passlogfile "film_$$" -an -f null NUL
ffmpeg -y -loglevel error -i "$TMP" -c:v libx264 -preset slow -b:v "$RATE" -maxrate 8M -bufsize 12M -pass 2 -passlogfile "film_$$" -pix_fmt yuv420p -movflags +faststart -an "$OUT"
rm -f "film_$$"*.log "film_$$"*.mbtree
ls -la "$OUT"; ffprobe -v error -show_entries stream=codec_name,width,height,r_frame_rate:format=duration -of csv "$OUT"
