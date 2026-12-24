# figure -> private game: glb, shirt textures, head parts, import
. /e/hexcom/art/characters/sgt_morgan/cache/round4_c/tools/env.sh; L=$R4/log/game.log; : > $L; D=$R4/game/characters/morgan
(export CUDA_VISIBLE_DEVICES= RUN_C=godot/figure.py; "$SGT_BLENDER" -b --python $T/run_c.py -- --out $R4/glb </dev/null >> $L 2>&1)
cp $R4/glb/morgan.glb $D/morgan.glb; for c in base orm normal; do cmp -s $R4/parts/finished/shirt_$c.png $D/morgan_shirt_$c.png || cp $R4/parts/finished/shirt_$c.png $D/morgan_shirt_$c.png; done
HEAD_DEST=$D "$SGT_PYIMG" -I scripts/parts/scanhead_c/engine.py install </dev/null >> $L 2>&1
rm -f $R4/game/.godot/imported/morgan.glb-*; timeout 170 "$GODOT" --headless --path "$R4/game" --import </dev/null >> $L 2>&1; echo "== done $(date +%T)" >> $L
