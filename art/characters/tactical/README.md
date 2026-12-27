# The tactical soldiers

Builds the light, game-ready soldiers of `game/assets/soldiers/`: Sgt. Morgan's own trousers, boots, gloves and vest, jackets and shirts cut and hung
by a cloth simulation, MakeHuman's heads and procedural kit. The game's side (posing, walking, actions, drawing) is `game/scripts/soldiers/`; look at
everything in `game/scenes/SoldierDemo.tscn` (options at the top of `SoldierDemo.cs`; `--noon` is the light to judge a man in). What they should look
like: `docs/look.md`.

    bash build.sh [from]      from: hi | heads | cloth | gear | low | bake (default) | men | game

| Step | Script | What it does |
| --- | --- | --- |
| hi | `export_hi.py` (Blender) | Morgan's parts out of his .glb, in the game's axes |
| heads | `heads.py`, `arms.py`, `prints.py`, `rifle.py` | eleven heads, bare arms and the tailor's dummy from MakeHuman (CC0); the two camouflage prints; the service rifle (CC0) painted anew |
| cloth | `cut.py`, `tailor.py` (Blender), `hang.py`, `shell.py` | cuts jacket, combat shirt and T-shirt round the dummy, longer than he is; hangs them on him with his arms half way to the ready; carries the folds back to the rest pose, sews on hems and collar; measures the dressed man for the webbing |
| gear | `mesh_gear.py` with `gear.py`, `weapons.py`, `sdf.py` | each helmet, cap, pouch and pack meshed from its distance function; name `kit`, `weapons` or a piece to do only that |
| low | `lowpoly.py` (Blender) | fewer triangles and an unfolding; stops if a piece loses its shape |
| bake | `wear.py sheet`, `bake.py` | `worn_*`: Morgan's own pictures, greyed, beside the baked garments, for both armies; `kit_*`: all heads and kit |
| men | `wear.py men` | every man of `gear.WEARS` put together: his build, how the print falls on him, how much of each part is kept |
| game | `textures.py`, `make_soldiers.gd` | .webp and .res files with levels of detail |

- **Axes**: the game's. x to his right, y up, -z ahead, soles at 0. From Morgan's Blender: (x, y, z) -> (-x, z + 0.0362, y).
- **Who wears what**: `WEARS` at the end of `gear.py`: a1 to a6 ours, b1 to b6 and the officer theirs, off1 to off3 theirs off duty.
  `SoldierLook.Outfit` picks one by role and `Variant`; fading and dust also go by `Variant`. A new outfit is a new line there and `build.sh men`.
- **Folds**: `rig.HALF` says how far towards `ready.txt` (a pose written out of the game) the dummy stands while the cloth falls. Hung on a straight
  arm the sleeve tears its folds at the elbow, on a fully bent one the arm slips out of it. Looser cloth is `CUTS` in `cut.py`; stiffer is `tailor.py`'s bending.
- **The dummy must be whole**: `shell.grid` fills what a ball of the given radius cannot get into. A hole wider than the ball empties him, and the
  garment comes out as scraps.
- **The skeleton** is written twice and must agree: `rig.py` here, `Rig.cs` in the game.
- **Colour**: clothes are baked in grey. `base.a` says what gives them their colour in `soldier.gdshader`: the army's print (1), its webbing colour (.5,
  `SoldierBody.Webbing`), a man's skin (.12), or nothing (0: the colour is baked). `orm.a` is where dust settles. So another print, webbing or
  amount of dirt needs no new bake.
- **What moves by itself** (off; `--lively` turns it on: the men cost more graphics time than they should without it): vertex colour says how loosely a point hangs (r) and how near it is to the left elbow, the right one, a knee or hip (gba): `life()`
  in `wear.py`. `SoldierBody.Live` runs one spring a man and measures his joints; the shader lets pouches, pack and hem trail and deepens the creases
  (`creases_normal`, laid on every man differently) where he bends.
- **Nothing glows**, and no colour says whose side a man is on: the HUD does. He is told from the ground by light and dark: vest, helmet (`tone`) and boots
  are darker than his cloth.
- **Hats**: the side turned to his head is left out of the mesh. A crown lower than his skull is taken for that side, and leaves a hole in it.
- **Decimating flat faces**: Blender's decimator puts vertices anywhere on a perfectly flat face, because every collapse
  there costs nothing; boxes came out torn. `lowpoly.py` shakes the vertices by 0.02 mm first, which cures it.
- **Levels of detail** change over by pixel size, written by hand in `make_soldiers.gd`: the engine's own measure is so strict that it hardly ever would.
  Each piece is thinned by itself and may not shrink: thinned as one man he loses what hangs on nothing, his head first. Look at everybody from play height
  in a small window after every change (`--view tactical --away 35 --size 1600x900`).
- Intermediates are in `art/characters/sgt_morgan/cache/tactical/field/` (not committed). A whole build takes about 45 minutes and 6 GB of memory.
- **Morgan's face goes nowhere near these files.** Only his clothes are read.

## Graphics time

At 4K on the RTX 3050, five men at 6 to 8 m and nine at 25 m (`--bench 14 --near 5`), nobody else on the card: **2.3 ms more than the men before 26 December** (15.4 against 13.1), and the
limit is 1.5. Runs of the same build differ by up to 0.5 ms. Tried: sway and folds only within 15 m, a plainer mesh for the shadows (no gain either can show); level
switches at 2.0 and 8.0 mm (+1.6, but the holes below are then seen from 6 m). What is left is the number of triangles in the nearest level: about 80 000 a squad man.

## Next: cloth and webbing that do not look moulded

ChatGPT was shown raid pictures at 4K from the soldier's camera (27 December 2026) and took every man for a computer game's. Its reasons, heaviest first,
and what to do about them:

1. **Cloth**: bulky, angular lumps with the camouflage painted over them; no pull across a bent knee, no pressed folds behind it, no fine wrinkles at the cuff,
   nothing dented by a strap. -> Creases that run across the pull at knee and elbow instead of any way (`creases` turned by the limb's direction); a finer
   set at cuffs and waist; the weave as a relief of its own at true size, close by only; cloth pressed in under belt and straps in `cut.py` and `tailor.py`.
2. **Webbing**: the vest is one solid with grooves. -> Straps with an edge of 2 to 3 mm, stitching, gaps and overlaps in the relief; some loops that sag
   and curl; pouches that bulge by what is in them; less even dark in the hollows (`orm.r`), so that a gap is dark and a groove is not.
3. **Faces**: waxy cheek, hair like a cap, an abrupt neck. They were first on the list before the shadows and weather in `bake.face`.
4. **Holes at the second level** (from 8 m at 4K, 4 m at 1080p): camouflage through the holster fronts, cuts in the boot toes. `nearest` only compares boxes, so
   it takes a level that has lost a face. More triangles for boots and belt were not enough. -> Keep the near level for those two, or close them by hand.
5. Postures alike (the movement's side), every material shining alike (roughness: leather, polymer and cloth further apart), limbs too thick.

## The leader is the photoreal Morgan

`game/scripts/soldiers/Morgan.cs` draws the squad's leader with a light copy of the showcase's model when `game/assets/soldiers/morgan/` is there,
and `SoldierBody` with the plain figure when it is not. **That folder is ignored by git** (as `game/characters/morgan` is) and made by:

    source art/characters/sgt_morgan/cache/env.sh; GODOT=<godot console> bash art/characters/tactical/morgan.sh <game/characters/morgan> <cache folder>

- `morgan.py` moves his 169 bones' weights onto 65 of them and puts each knee pad on a bone of its own, packs seven parts' textures into one 4096 sheet and reads nothing it did not find in
  his files; `morgan_mesh.gd` thins and joins the parts, and makes the levels of detail. The pixel sizes at which they change over are written by
  hand (`SIZES`): the engine's own measure is so strict that it never changes over. Any coarser than the last and he loses his vest.
- He is moved by the same `PoseSolver` as the others, for `Rig.cs`'s joints were measured from him. `Morgan.Write` gives the bones between two
  joints their share. His fingers' grip comes from his hero pose (`morgan_hands.py` prints it).
- `morgan.gdshader` prints his shirt and trousers with the squad's camouflage and lightens his webbing to theirs, by where they lie on his sheet
  (the marks in the alpha of `worn_base` are no longer used). `SoldierLook.StandIn` asks for the plain figure.
