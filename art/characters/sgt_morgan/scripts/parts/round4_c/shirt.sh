# shirt_c.blend -> game mesh and textures in cache/round4_c/parts
. /e/hexcom/art/characters/sgt_morgan/cache/round4_c/tools/env.sh; L=$R4/log/shirt.log; : > $L
export RUN_C=godot/part.py; for s in --geometry --unwrap --bake; do "$SGT_BLENDER" -b --python $T/run_c.py -- shirt $s </dev/null >> $L 2>&1 || echo "FAILED $s" >> $L; echo "== $s $(date +%T)" >> $L; done
RUN_C=godot/layout.py "$SGT_BLENDER" -b --python $T/run_c.py -- shirt </dev/null >> $L 2>&1
"$SGT_PYIMG" -I scripts/godot/finish.py shirt </dev/null >> $L 2>&1; echo "== done $(date +%T)" >> $L
