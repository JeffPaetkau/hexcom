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
| low | `wrap.py`, `lowpoly.py` (Blender) | draws one closed skin over each of Morgan's own things (vest, belt, trousers, boots, knee pads, neckcloth), which are hundreds of loose pieces and opened holes when they were thinned; fewer triangles and an unfolding; stops if a piece loses its shape |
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
- **What moves by itself** (`--rigid` turns it off): vertex colour says how loosely a point hangs (r) and how near it is to the left elbow, the right one, a knee or hip (gba): `life()`
  in `wear.py`. `SoldierBody.Live` runs one spring a man and measures his joints; the shader lets pouches, pack and hem trail and deepens the folds
  (`creases_normal`: they run round the limb, others on every man) where he bends.
- **Nothing glows**, and no colour says whose side a man is on: the HUD does. He is told from the ground by light and dark: vest, helmet (`tone`) and boots
  are darker than his cloth.
- **Hats**: the side turned to his head is left out of the mesh. A crown lower than his skull is taken for that side, and leaves a hole in it.
- **Decimating flat faces**: Blender's decimator puts vertices anywhere on a perfectly flat face, because every collapse
  there costs nothing; boxes came out torn. `lowpoly.py` shakes the vertices by 0.02 mm first, which cures it.
- **Levels of detail**: three meshes of every piece, made by `lowpoly.py` (`carrier`, `carrier:1`, `carrier:2`), each closed, unfolded for itself and baked into its own tile of
  the sheet: thinning one mesh in the engine opened holes or stopped at the seams of its picture. `make_soldiers.gd` says at what size of a pixel they change over. The print
  is laid by `wear.bolt()`, rolled round each limb and the same at every level, so nothing jumps. After a change look at every outfit at every level, from where it begins and
  from half as far: `SoldierDemo --level N` draws only that one, prints its triangles and puts its number in the picture's name.
- **Webbing**: `gear.webbing()` and, for Morgan's vest and belt, `wear.laid()`: every length of tape faded in its own way, pale where it is rubbed, stitched, dark in the gaps
  and not in the grooves. `gear.tails()` are the loose ends.
- **Knee pads** hang on two bones of their own (`wear.padded`, `SoldierBody.Knees`).

## Graphics time

At 4K on the RTX 3050, five men at 6 to 8 m and nine at 25 m (`--bench 14 --near 5`), nobody else on the card: **1.0 ms more than the men before 26 December** (14.0
against 13.05; the limit is 1.5), sway and folds included. Runs of the same build differ by up to 0.5 ms. Triangles near by, at the second level and far off: a squad man
33 000, 12 700, 3 600; an enemy 24 000, 9 100, 2 800. What counts is triangles: sway and folds only within 15 m, and a plainer mesh for the shadows, gained nothing
that can be measured.

## Next: cloth and webbing that do not look moulded

ChatGPT was shown raid pictures at 4K from the soldier's camera (27 December 2026) and took every man for a computer game's. Its reasons, heaviest first,
and what to do about them:

1. **Cloth**: bulky, angular lumps with the camouflage painted over them; nothing dented by a strap. Folds now run round the limb and deepen where it bends. Still to do: a finer
   set at cuffs and waist; the weave as a relief of its own at true size, close by only; cloth pressed in under belt and straps in `cut.py` and `tailor.py`.
2. **Webbing**: the vest is one solid with grooves. It now has faded lengths, rubbed edges, stitches, dark gaps and loose ends, but all in the picture: still to do are
   loops that sag and curl, and pouches that bulge by what is in them, in the mesh.
3. **Faces**: waxy cheek, hair like a cap, an abrupt neck. They were first on the list before the shadows and weather in `bake.face`.
4. Postures alike (the movement's side), every material shining alike (roughness: leather, polymer and cloth further apart), limbs too thick.

## The leader is the photoreal Morgan

`game/scripts/soldiers/Morgan.cs` draws the squad's leader with a light copy of the showcase's model when `game/assets/soldiers/morgan/` is there,
and `SoldierBody` with the plain figure when it is not. That folder is in git since 27 December 2026 (the full `game/characters/morgan` is not) and is made by:

    source art/characters/sgt_morgan/cache/env.sh; GODOT=<godot console> bash art/characters/tactical/morgan.sh <game/characters/morgan> <cache folder>

- `morgan.py` moves his 169 bones' weights onto 65 of them and puts each knee pad on a bone of its own, packs seven parts' textures into one 4096 sheet and reads nothing it did not find in
  his files; `morgan_mesh.gd` thins and joins the parts, and makes the levels of detail. The pixel sizes at which they change over are written by
  hand (`SIZES`): the engine's own measure is so strict that it never changes over. Any coarser than the last and he loses his vest.
- He is moved by the same `PoseSolver` as the others, for `Rig.cs`'s joints were measured from him. `Morgan.Write` gives the bones between two
  joints their share. His fingers' grip comes from his hero pose (`morgan_hands.py` prints it).
- `morgan.gdshader` prints his shirt and trousers with the squad's camouflage and lightens his webbing to theirs, by where they lie on his sheet
  (the marks in the alpha of `worn_base` are no longer used). `SoldierLook.StandIn` asks for the plain figure.
