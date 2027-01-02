#!/bin/bash
# The whole check of this worktree without a picture or a window, in under ten minutes:  bash tools/check.sh [hands|rules|auto]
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

# auto SEED: a whole raid by the bot
auto() {
  local t=$SECONDS c end; bash run.sh 120 headless --auto --seed $1 > "$R/auto$1.txt" 2>&1; c=$?
  end=$(grep -a -o "^over: seed [0-9]* [A-Za-z]* in round [0-9]*" "$R/auto$1.txt")
  if [ -n "$end" ] && grep -a -q "faults 0;" "$R/auto$1.txt" && [ -z "$(errors "$R/auto$1.txt")" ]; then say "ok      auto $1: ${end#over: seed $1 }, $((SECONDS - t)) s"
  else say "FAILED  auto $1: exit $c, ${end:-no end}, $((SECONDS - t)) s"; { grep -a "FAULT" "$R/auto$1.txt"; errors "$R/auto$1.txt"; } | head -4 | cut -c1-200 | sed 's/^/          /'; fi
}

# rules NAME FILTER
rules() {
  local t=$SECONDS; timeout 560 dotnet test rules/Hexcom.Rules.Tests --no-build --nologo --filter "$2" > "$R/rules-$1.txt" 2>&1; local c=$?
  local sum; sum=$(grep -a -o "Failed: *[0-9]*, Passed: *[0-9]*" "$R/rules-$1.txt" | tr -s ' ')
  if [ $c = 0 ]; then say "ok      rules, $1: $sum, $((SECONDS - t)) s"; else say "FAILED  rules, $1: ${sum:-no end}, $((SECONDS - t)) s"; grep -a "^ *Failed Hexcom" "$R/rules-$1.txt" | cut -c1-180 | sed 's/^ */          /'; fi
}

jobs=()
# The long ones first, so that nothing is left alone at the end.
if [ $what = all ] || [ $what = rules ]; then jobs+=("rules matches FullyQualifiedName~.MindsMatchTests." "rules minds FullyQualifiedName~.MindsBehaviourTests." "rules others FullyQualifiedName!~.MindsMatchTests.&FullyQualifiedName!~.MindsBehaviourTests."); fi
if [ $what = all ] || [ $what = hands ]; then
  jobs+=("hand raid11 420 --skip-briefing --seed 11" "hand raid12 420 --skip-briefing --seed 12" "hand raid13 420 --skip-briefing --seed 13"
    "hand briefing 120 --turn-only --seed 11" "hand camera 120 --camera-test --skip-briefing --seed 11" "hand pointer 120 --point-test --skip-briefing --seed 11" "hand door-grenade 90 --scenario round --seed 3"
    "hand knife 90 --scenario knife --seed 24" "hand pistol 90 --scenario silenced --seed 24" "hand gas 90 --scenario gas --seed 24")
fi
if [ $what = all ] || [ $what = auto ]; then jobs+=("auto 11" "auto 12" "auto 13"); fi

# run JOB NUMBER: what it says goes to a file of its own, and a job that failed is kept for later
run() {
  res="$R/results.$2.txt"; : > "$res"; $1
  grep -q "^FAILED" "$res" && echo "$1" >> "$R/again.txt"
}
for i in $(seq 1 40); do : > "$R/results.$i.txt"; done; : > "$R/again.txt"; i=0
for j in "${jobs[@]}"; do
  while [ "$(jobs -rp | wc -l)" -ge 3 ]; do wait -n; done
  i=$((i + 1)); run "$j" $i &
done
wait
# What failed is tried once more by itself: some of it looks at the clock, and others may have had the machine. What failed twice is broken.
mapfile -t again < "$R/again.txt"
i=20
for j in "${again[@]}"; do i=$((i + 1)); echo "once more, alone:"; run "$j" $i; done
{ for i in $(seq 1 20); do grep "^ok" "$R/results.$i.txt"; done; for i in $(seq 21 40); do cat "$R/results.$i.txt"; done; } > "$R/results.txt"
bad=$(grep -c "^FAILED" "$R/results.txt")
echo "$(grep -c "^ok" "$R/results.txt") ok, $bad failed, $((SECONDS - began)) s; logs in $R"
[ "$bad" = 0 ]
