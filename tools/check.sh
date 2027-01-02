#!/bin/bash
# The whole check of this worktree without a picture or a window, in under ten minutes:  bash tools/check.sh [hands|rules|auto|cuts|shaders]
# Builds first, so no Godot of this worktree may be up. Three at a time, each with its own time limit, one line each; the logs are in $R.
# Leaves with 1 if anything failed.
D=$(cd "$(dirname "$0")/.." && pwd); cd "$D"
R="$(cygpath -m "$LOCALAPPDATA")/Temp/hexcom_runs/check-$(basename "$D")"; mkdir -p "$R"
what=${1:-all}; began=$SECONDS

for p in game rules/Hexcom.Rules.Tests; do
  dotnet build $p --nologo > "$R/build.txt" 2>&1 || { echo "FAILED  build of $p"; grep -m5 " error " "$R/build.txt"; exit 1; }
done

say() { echo "$1" | tee -a "$res"; }

# What a log complains of. Without a picture Godot keeps its textures in a list that is not meant for several threads (texture_owner in
# servers/rendering/dummy/storage/texture_storage.h; the one of the real renderer is), and the site is built on another thread while the briefing is
# drawn: now and then two get the same place. Nobody with a screen can meet that, so an error from there does not count, nor the ones it began with.
errors() {
  tr -d '\r' < "$1" | awk '
    /^ERROR/ { line = $0; getline; if (/rendering\/dummy/ || line ~ /RendererDummy/) { held = ""; next } if (/rid_owner\.h/) { held = held line "\n"; next } printf "%s%s\n", held, line; held = ""; next }
    /Unhandled/
    END { printf "%s", held }'
}

# hand NAME SECONDS flags: a raid, or a part of one, by made-up mouse and keys
hand() {
  local n=$1 s=$2 t=$SECONDS c; shift 2
  bash run.sh $s headless --hand-test "$@" > "$R/$n.txt" 2>&1; c=$?
  local sum; sum=$(grep -a -o "[0-9]* steps, [0-9]* failed" "$R/$n.txt" | tail -1)
  if [ $c = 0 ] && [ -z "$(errors "$R/$n.txt")" ]; then say "ok      $n: $sum, $((SECONDS - t)) s"
  else say "FAILED  $n: exit $c$([ $c = 124 ] && echo " (time limit $s s)"), ${sum:-no end}, $((SECONDS - t)) s"; { grep -a "FAILED" "$R/$n.txt"; errors "$R/$n.txt"; } | head -4 | cut -c1-200 | sed 's/^/          /'; fi
}

# turns NUMBER: so many frames of a soldier's joints worked out for postures put together by chance, and none that Godot will not have
turns() {
  local t=$SECONDS c end; bash run.sh 120 headless res://scenes/SoldierDemo.tscn --turns $1 > "$R/turns.txt" 2>&1; c=$?
  end=$(grep -a -o "turns: [0-9]* frames, [0-9]* failed" "$R/turns.txt")
  if [ $c = 0 ] && [[ "$end" = *" 0 failed" ]] && [ -z "$(errors "$R/turns.txt")" ]; then say "ok      $end, $((SECONDS - t)) s"
  else say "FAILED  ${end:-turns: no end}, exit $c, $((SECONDS - t)) s"; grep -a -m4 "^OUT  " "$R/turns.txt" | cut -c1-200 | sed 's/^/          /'; fi
}

# auto SEED: a whole raid by the bot
auto() {
  local t=$SECONDS c end; bash run.sh 120 headless --auto --seed $1 > "$R/auto$1.txt" 2>&1; c=$?
  end=$(grep -a -o "^over: seed [0-9]* [A-Za-z]* in round [0-9]*" "$R/auto$1.txt")
  if [ -n "$end" ] && grep -a -q "faults 0;" "$R/auto$1.txt" && [ -z "$(errors "$R/auto$1.txt")" ]; then say "ok      auto $1: ${end#over: seed $1 }, $((SECONDS - t)) s"
  else say "FAILED  auto $1: exit $c, ${end:-no end}, $((SECONDS - t)) s"; { grep -a "FAULT" "$R/auto$1.txt"; errors "$R/auto$1.txt"; } | head -4 | cut -c1-200 | sed 's/^/          /'; fi
}

# cuts NAME SCENARIO SEED ...: over all action shots of these raids, in how many frames the one the picture is of can be seen; under 94 in a hundred is a failure,
# and so is anybody with a mark drawn over him there (DAUBED), and a cut that for more than half of it has nobody in it at all, as of a blast that fills the room.
# By itself: as a hit lands, and in the ten frames after, head and shoulders of whoever it hits; under 95 in a hundred is a failure. SCENARIO raid is a whole one from its start.
cuts() {
  local n=$1 t=$SECONDS; shift; : > "$R/$n.txt"
  while [ $# -ge 2 ]; do HEXCOM_FPS=60 bash run.sh 300 headless --cut-test --auto $([ $1 = raid ] || echo --scenario $1) --seed $2 >> "$R/$n.txt" 2>&1; shift 2; done
  local sum; sum=$(grep -a "^watched cut" "$R/$n.txt" | sed 's/.*: \([0-9]*\) of \([0-9]*\) frames.*/\1 \2/' | awk '{s += $1; n += $2; c++} END {printf "%d cuts, %d of %d frames, %d", c, s, n, n ? 100 * s / n : 0}')
  local none; none=$(grep -a "^watched cut" "$R/$n.txt" | sed -n 's/.* of \([0-9]*\) frames, \([0-9]*\) with nobody.*/\1 \2/p' | awk '$2 * 2 > $1 {n++} END {print n + 0}')
  local hits; hits=$(grep -a "^watched cut" "$R/$n.txt" | sed -n 's/.*hit seen \([0-9]*\) of \([0-9]*\).*/\1 \2/p' | awk '{s += $1; n += $2; c++} END {printf "%d hits seen %d", c, n ? 100 * s / n : 100}')
  # On the way to whoever is seen first the lens goes through nothing.
  local through; through=$(grep -a "^watched flight" "$R/$n.txt" | grep -a -c -v "something in 0 of")
  if [ "${sum##* }" -ge 94 ] && [ "$none" = 0 ] && [ "$through" = 0 ] && [ "${hits##* }" -ge 95 ] && ! grep -a -q "^DAUBED" "$R/$n.txt" && [ -z "$(errors "$R/$n.txt")" ]; then say "ok      $n: $sum in a hundred, none without people, $hits in a hundred, $((SECONDS - t)) s"
  else say "FAILED  $n: $sum in a hundred, $none without people, $hits in a hundred, $((SECONDS - t)) s"; { grep -a -m3 "^DAUBED" "$R/$n.txt"; grep -a "^watched flight" "$R/$n.txt" | grep -a -v "something in 0 of"; grep -a "^watched cut" "$R/$n.txt" | awk '{match($0, /: [0-9]+ of [0-9]+/); split(substr($0, RSTART + 2, RLENGTH - 2), a, " of "); none = 0; if (match($0, /, [0-9]+ with nobody/)) none = substr($0, RSTART + 2) + 0; hit = 0; if (match($0, /hit seen [0-9]+ of [0-9]+/)) { split(substr($0, RSTART + 9, RLENGTH - 9), h, " of "); hit = h[1] + 0 < h[2] + 0 } if (hit || a[1] < a[2] * 0.9 || none * 2 > a[2]) print}'; errors "$R/$n.txt"; } | head -8 | cut -c1-200 | sed 's/^/          /'; fi
}

# rules NAME FILTER
rules() {
  local t=$SECONDS; timeout 900 dotnet test rules/Hexcom.Rules.Tests --no-build --nologo --filter "$2" > "$R/rules-$1.txt" 2>&1; local c=$?
  local sum; sum=$(grep -a -o "Failed: *[0-9]*, Passed: *[0-9]*" "$R/rules-$1.txt" | tr -s ' ')
  if [ $c = 0 ]; then say "ok      rules, $1: $sum, $((SECONDS - t)) s"; else say "FAILED  rules, $1: ${sum:-no end}, $((SECONDS - t)) s"; grep -a "^ *Failed Hexcom" "$R/rules-$1.txt" | cut -c1-180 | sed 's/^ */          /'; fi
}

# shaders: forty seconds really drawn, for what is drawn without a window compiles none of them. Waits for the card, so it is not one of "all"
shaders() {
  local t=$SECONDS bad; timeout 900 bash run.sh 40 --auto --scenario firefight --seed 11 > "$R/shaders.txt" 2>&1
  bad=$(grep -a -A3 "SHADER ERROR\|Shader compilation failed" "$R/shaders.txt" | head -6)
  if [ -z "$bad" ] && grep -a -q "Vulkan\|D3D12\|Forward+" "$R/shaders.txt"; then say "ok      shaders, $((SECONDS - t)) s"
  else say "FAILED  shaders, $((SECONDS - t)) s"; echo "${bad:-it has not drawn}" | cut -c1-200 | sed 's/^/          /'; fi
}

jobs=()
# The long ones first, so that nothing is left alone at the end.
if [ $what = all ] || [ $what = rules ]; then jobs+=("rules matches FullyQualifiedName~.MindsMatchTests." "rules minds FullyQualifiedName~.MindsBehaviourTests." "rules others FullyQualifiedName!~.MindsMatchTests.&FullyQualifiedName!~.MindsBehaviourTests."); fi
if [ $what = all ] || [ $what = hands ]; then
  jobs+=("hand raid11 420 --skip-briefing --seed 11" "hand raid12 420 --skip-briefing --seed 12" "hand raid13 420 --skip-briefing --seed 13"
<<<<<<< HEAD
    "hand briefing 120 --turn-only --seed 11" "hand camera 240 --camera-test --skip-briefing --seed 11" "hand pointer 120 --point-test --skip-briefing --seed 11" "hand stance 120 --stance-test --skip-briefing --seed 11" "hand stance-core 120 --stance-test --scenario core --seed 12" "hand exits 120 --exit-test --skip-briefing --seed 11" "hand exits-leaving 120 --exit-test --scenario leaving --seed 11" "hand door-grenade 90 --scenario round --seed 3"
    "hand flight 90 --cut-test --scenario shot --seed 7" "hand knife 90 --scenario knife --seed 24" "hand pistol 90 --scenario silenced --seed 24" "hand gas 90 --scenario gas --seed 24" "turns 60000")
=======
    "hand briefing 120 --turn-only --seed 11" "hand camera 240 --camera-test --skip-briefing --seed 11" "hand pointer 120 --point-test --skip-briefing --seed 11" "hand door-grenade 90 --scenario round --seed 3"
    "hand flight 90 --cut-test --scenario shot --seed 7" "hand knife 90 --scenario knife --seed 24" "hand pistol 90 --scenario silenced --seed 24" "hand gas 90 --scenario gas --seed 24" "turns 60000")
>>>>>>> ec11d956
fi
if [ $what = all ] || [ $what = cuts ]; then jobs+=("cuts cuts1 firefight 7 inside 5" "cuts cuts2 indoors 3 firefight 4" "cuts cuts3 round-5 21 round-9 11" "cuts cuts4 raid 733"); fi
if [ $what = shaders ]; then jobs+=("shaders"); fi
if [ $what = all ] || [ $what = auto ]; then jobs+=("auto 11" "auto 12" "auto 13"); fi

# run JOB NUMBER: what it says goes to a file of its own, and a job that failed is kept for later
run() {
  res="$R/results.$2.txt"; : > "$res"; $1
  grep -q "^FAILED" "$res" && echo "$1" >> "$R/again.txt"
}
for i in $(seq 1 120); do : > "$R/results.$i.txt"; done; : > "$R/again.txt"; i=0
for j in "${jobs[@]}"; do
  while [ "$(jobs -rp | wc -l)" -ge 3 ]; do wait -n; done
  i=$((i + 1)); run "$j" $i &
done
wait
# What failed is tried once more by itself: some of it looks at the clock, and others may have had the machine. What failed twice is broken.
mapfile -t again < "$R/again.txt"
i=60
for j in "${again[@]}"; do i=$((i + 1)); echo "once more, alone:"; run "$j" $i; done
{ for i in $(seq 1 60); do grep "^ok" "$R/results.$i.txt"; done; for i in $(seq 61 120); do cat "$R/results.$i.txt"; done; } > "$R/results.txt"
bad=$(grep -c "^FAILED" "$R/results.txt")
echo "$(grep -c "^ok" "$R/results.txt") ok, $bad failed, $((SECONDS - began)) s; logs in $R"
[ "$bad" = 0 ]
