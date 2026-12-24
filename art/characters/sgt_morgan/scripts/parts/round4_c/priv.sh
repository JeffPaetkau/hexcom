# priv.sh name args...: one picture out of the running private game
. /e/hexcom/art/characters/sgt_morgan/cache/round4_c/tools/env.sh; O=renders/head_engine/r4/game; n=$1; shift; mkdir -p $O; rm -f $O/$n.png
"$GODOT" --path "$GP" res://scenes/Hangar.tscn --windowed --resolution ${RES:-1920x1080} --position 40,40 -- --shot $P/$O/$n.png "$@" </dev/null > $O/$n.log 2>&1 &
p=$!; for i in $(seq 1 60); do [ -s $O/$n.png ] && break; kill -0 $p 2>/dev/null || break; sleep 1; done; sleep 1; echo "$n ${i}s"; mine "r4/game/$n.png"
