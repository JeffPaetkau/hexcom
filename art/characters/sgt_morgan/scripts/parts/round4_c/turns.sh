# turns.sh tag: the head at 0/15/20/40 degrees each way on the chest (hero is 22.2 to his left), engine look loop, round 4 game
. /e/hexcom/art/characters/sgt_morgan/cache/round4_c/tools/env.sh; n=$1; serve; J ${n}_x front parts >/dev/null
J ${n}_h neckR,rise,riseF,riseR,riseL,riseB,front,L,R,back 'turn=[0,0]' parts
for p in "m0 -22.2" "l15 -7.2" "l20 -2.2" "l40 17.8" "r15 -37.2" "r20 -42.2" "r40 -62.2"; do set -- $p; J ${n}_$1 neckR,rise,riseF,riseR,riseL,back,front "turn=[$2,0]" | grep -v " s$"; done
mine 'round4_c/tools/engine_shot.gd'
