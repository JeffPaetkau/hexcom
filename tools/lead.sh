#!/bin/bash
# A raid led from outside, by words: what a hand would do and what stands on the screen. Orders are kept, and the next start of the same raid goes on from there.
#   bash tools/lead.sh start NAME [drawn SECONDS] [--seed 733 --way pad --difficulty normal ...]     begin it, or take it up again, in the background
#   bash tools/lead.sh NAME "key F1" "at 20,-29" say "goto 20,-29" "wait 20" log "shot after"         do these and print what came of them
#   bash tools/lead.sh NAME quit
# The words: HandTest.Lead.cs. Pictures and orders.txt: %LOCALAPPDATA%/Temp/hexcom_runs/lead/NAME. Delete orders.txt to begin anew.
H=$(cd "$(dirname "$0")/.." && pwd); R="$LOCALAPPDATA/Temp/hexcom_runs/lead"
if [ "$1" = start ]; then
  N=$2; shift 2; L="$R/$N"; mkdir -p "$L"; rm -f "$L/up" "$L/ask" "$L/told"
  B=--skip-briefing; [[ " $* " = *" --read "* ]] && B=
  if [ "$1" = drawn ]; then W=("$2"); shift 2; else W=(3600 headless); fi
  nohup bash "$H/run.sh" "${W[@]}" --lead "$(cygpath -m "$L")" $B "$@" > "$L/run.log" 2>&1 &
  echo "started, a drawn one waits for the card: ready when $L/up is there"; exit
fi
L="$R/$1"; shift
[ -f "$L/up" ] || { echo "not up (yet)"; tail -2 "$L/run.log"; exit 1; }
rm -f "$L/told"; printf '%s\n' "$@" > "$L/ask.part"; mv "$L/ask.part" "$L/ask"
for ((i = 0; i < 1000; i++)); do [ -f "$L/told" ] && { cat "$L/told"; [ "$1" = quit ] && rm -f "$L/up"; exit; }; sleep 0.1; done
echo "no answer"; tail -3 "$L/run.log"; exit 1
