#!/usr/bin/env bash
# Films Sgt. Morgan standing in the real hangar for a phone: 1920x1080, 30 fps, 66 s, H.264, about 25 MB. Every frame is rendered at its
# own time (--write-movie, --fixed-fps), so a busy graphics card makes it slower, never jerky.
#   bash scripts/anim/film.sh [out.mp4] [view] [seconds] [game folder] [more arguments for the scene, e.g. --seed 3]
# view: film (hold, drift in to chest and head, back out) or any of MorganShowcase's views: hero, side, hands, face, legs, back, close.
set -e
ART="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="${1:-$ART/renders/standing/morgan_standing.mp4}"; VIEW="${2:-film}"; SECONDS_LONG="${3:-66}"; GAME="${4:-$ART/../../../game}"
shift $(( $# < 4 ? $# : 4 ))
GODOT="${GODOT:-$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64.exe}"
FPS="${FPS:-30}"; SIZE="${SIZE:-1920x1080}"
LEAD=15        # the first frames, while reflections and shadows settle, are filmed and cut off
TMP="$ART/cache/godot/film_$$.avi"; LOG="$ART/cache/godot/film_$VIEW.log"
mkdir -p "$(dirname "$OUT")"
OUT="$(cd "$(dirname "$OUT")" && pwd)/$(basename "$OUT")"; GAME="$(cd "$GAME" && pwd)"
trap 'rm -f "$GAME/override.cfg"' EXIT
# The movie takes its size from the project, whatever the window is told; an override file beside project.godot is the way round that.
printf "[display]\nwindow/size/viewport_width=%s\nwindow/size/viewport_height=%s\n" "${SIZE%x*}" "${SIZE#*x}" > "$GAME/override.cfg"
( cd "$GAME" && "$GODOT" --path . res://scenes/Hangar.tscn --windowed --write-movie "$(cygpath -m "$TMP")" \
    --fixed-fps "$FPS" --quit-after $((SECONDS_LONG * FPS + LEAD)) -- --view "$VIEW" --film "$@" ) > "$LOG" 2>&1 || true
[ -s "$TMP" ] || { echo "nothing filmed; see $LOG"; exit 1; }
# Godot's frames are full-range JPEG; phones expect ordinary video range.
PICTURE="trim=start_frame=$LEAD,setpts=PTS-STARTPTS,scale=in_range=full:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p"
TAGS="-color_range tv -colorspace bt709 -color_primaries bt709 -color_trc bt709"
cd "$ART/cache/godot"
# A quality, not a size: two passes to 22 MB starved the still stretches, so his sway froze and jumped back at every key frame (each 8.3 s).
# Key frames only while the camera moves, where nobody sees them; no macroblock tree and small dead zones, so slow movement survives.
KEYS=(); [ "$VIEW" = film ] && KEYS=(-force_key_frames "28,32,53.5,57")
ffmpeg -y -loglevel error -i "$TMP" -vf "$PICTURE" $TAGS -c:v libx264 -preset medium -profile:v high -level:v 4.1 -crf "${CRF:-23}" -maxrate 12M -bufsize 16M \
    "${KEYS[@]}" -x264-params "mbtree=0:keyint=infinite:scenecut=0:deadzone-inter=8:deadzone-intra=6:aq-mode=3" -movflags +faststart -an "$OUT"
# KEEP=1 leaves the film as Godot wrote it, to look for faults the compression might hide or make.
[ -n "$KEEP" ] && mv "$TMP" "${OUT%.*}_raw.avi"
rm -f "$TMP"
ls -la "$OUT"; ffprobe -v error -show_entries stream=codec_name,width,height,r_frame_rate:format=duration -of csv "$OUT"
