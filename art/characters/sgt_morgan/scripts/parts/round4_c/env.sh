cd /e/hexcom/art/characters/sgt_morgan; source cache/env.sh
P=E:/hexcom/art/characters/sgt_morgan; R4=$P/cache/round4_c; T=cache/round4_c/tools
GODOT="$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
GP=${LIVE:-$R4/game}; SH=$P/scripts/parts/scanhead_c
ED=$R4/${ENGD:-scanhead}; export HEAD_ENG=$ED/engine/ HEAD_SRC=$ED/src/godot/ JOBE=$ED/engine/ SCANHEAD_WORK=$R4/scanhead SGT_GODOT_OUT=$R4/parts
J(){ "$SGT_PYIMG" -I $T/job.py "$@" </dev/null | grep -v " at \|\["; }
mine(){ powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process | Where-Object { \$_.Name -like 'Godot*' -and \$_.CommandLine -like '*$1*' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" </dev/null; }
serve(){ mine 'round4_c/tools/engine_shot.gd'; rm -f $ED/engine/{job,done}.json; (nohup "$GODOT" --path "$GP" --windowed --position 60,60 --disable-vsync -s $R4/tools/engine_shot.gd -- --watch </dev/null > $ED/engine/serve.log 2>&1 &); for i in $(seq 1 70); do grep -q "watching\|Parse Error" $ED/engine/serve.log 2>/dev/null && break; sleep 1; done; grep "Parse Error\|SCRIPT ERROR" $ED/engine/serve.log | head -3; }
