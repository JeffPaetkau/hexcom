# head_c4.blend -> rest.npz and the engine's meshes and maps
. /e/hexcom/art/characters/sgt_morgan/cache/round4_c/tools/env.sh; L=$R4/log/head.log; : > $L; export CUDA_VISIBLE_DEVICES=
"$SGT_BLENDER" -b --python $T/rest_c.py -- $P/cache/parts/head_c4.blend </dev/null >> $L 2>&1
"$SGT_PYIMG" -I scripts/parts/scanhead_c/engine.py ${*:-hair eyes collar skin build} </dev/null >> $L 2>&1; echo "== done $(date +%T)" >> $L
