# The tactical soldiers

Builds the light, game-ready soldiers of `game/assets/soldiers/`: Sgt. Morgan's own trousers, boots, gloves and vest, jackets and shirts cut and hung
by a cloth simulation, MakeHuman's heads and procedural kit. The game's side (posing, walking, actions, drawing) is `game/scripts/soldiers/`; look at
everything in `game/scenes/SoldierDemo.tscn` (options at the top of `SoldierDemo.cs`; `--noon` is the light to judge a man in). What they should look
like: `docs/look.md`.

    bash build.sh [from]      from: hi | heads | cloth | gear | low | bake (default) | men | game

What the steps hand to each other (the cache, 3.7 GB) lies in **`E:/hexcom-wt/looks/tmp/field3`**; that is the default of `rig.py` and `build.sh`, and `SGT_TACTICAL` names another. Never
bake from `E:/hexcom/art/characters/sgt_morgan/cache/tactical/field`: that is the state of 27 December, and everything since would be undone. Without the folder the tools stop and say so.

| Step | Script | What it does |
| --- | --- | --- |
| hi | `export_hi.py` (Blender) | Morgan's parts out of his .glb, in the game's axes |
| heads | `heads.py`, `arms.py`, `prints.py`, `near.py` | eleven heads, bare arms and the tailor's dummy from MakeHuman (CC0); our camouflage and the guards' plain cloth; weave, creases and pores for close by |
| cloth | `cut.py`, `tailor.py` (Blender), `hang.py`, `shell.py` | cuts jacket, combat shirt and T-shirt round the dummy, longer than he is; hangs them on him with his arms half way to the ready; carries the folds back to the rest pose, sews on hems and collar; measures the dressed man for the webbing |
| gear | `mesh_gear.py` with `gear.py`, `weapons.py`, `sdf.py` | each helmet, plate, pack, coat and rifle meshed from its distance function; name `kit`, `weapons` or a piece to do only that |
| low | `wrap.py`, `lowpoly.py` (Blender) | draws one closed skin over each of Morgan's own things (vest, belt, trousers, boots, knee pads, neckcloth), which are hundreds of loose pieces and opened holes when they were thinned, and leaves out the lining of trousers and boots, which came through the cloth at every bend; fewer triangles and an unfolding; stops if a piece loses its shape |
| bake | `wear.py sheet`, `bake.py` | `worn_*`: Morgan's own pictures, greyed, beside the baked garments, for both armies; `kit_*`: all heads and kit; `rifles_*`: the two rifles. What each piece of the kit came out as is kept: name a piece whose paint you changed in `SGT_AGAIN=hood,legs` |
| men | `wear.py men` | every man of `gear.WEARS` put together: his build, how the print falls on him, how much of each part is kept |
| game | `textures.py`, `make_soldiers.gd` | .webp and .res files with levels of detail |

- **Axes**: the game's. x to his right, y up, -z ahead, soles at 0. From Morgan's Blender: (x, y, z) -> (-x, z + 0.0362, y).
- **Who wears what**: `WEARS` at the end of `gear.py`: a0 the leader (his head is Morgan's), a1 to a5 ours, b1 to b6 and the officer theirs, off1 to off3 theirs off duty.
  `SoldierLook.Outfit` picks one by role and `Variant`; fading and dust also go by `Variant`. A new outfit is a new line there and `build.sh men`.
- **Folds**: `rig.HALF` says how far towards `ready.txt` (a pose written out of the game) the dummy stands while the cloth falls. Hung on a straight
  arm the sleeve tears its folds at the elbow, on a fully bent one the arm slips out of it. Looser cloth is `CUTS` in `cut.py`; stiffer is `tailor.py`'s bending.
- **The dummy must be whole**: `shell.grid` fills what a ball of the given radius cannot get into. A hole wider than the ball empties him, and the
  garment comes out as scraps.
- **The skeleton** is written twice and must agree: `rig.py` here, `Rig.cs` in the game.
- **Colour**: clothes are baked in grey. `base.a` says what gives them their colour in `soldier.gdshader`: the army's print (1), its webbing colour (.5,
  `SoldierBody.Webbing`), a man's skin (.12), the skin of the kit's heads, whose colour is baked (.13), or nothing (0: the colour is baked). `orm.a` is where dust settles. So another print, webbing or
  amount of dirt needs no new bake.
- **What moves by itself** (`--rigid` turns it off): vertex colour says how loosely a point hangs (r) and how near it is to the left elbow, the right one, a knee or hip (gba): `life()`
  in `wear.py`. `SoldierBody.Live` runs one spring a man and measures his joints; the shader lets pouches, pack and hem trail and deepens the folds
  (`creases_normal`: they run round the limb, others on every man) where he bends.
- **From behind the shoulder** (0.5 m, 2 700 pixels a metre at 1080p) no baked sheet is fine enough: the kit has some 850 texels a metre, the helmet cover 2 000. What is finer
  `soldier_near.gdshader` adds, which is `soldier.gdshader` with `CLOSE_UP`: weave and pores (`weave`, `grain`) fade out at 1.6 mm a pixel, small creases (`crumple`) at 2.2; from there on
  `SoldierBody.Near` gives him the plain one, for the layer costs by being in the shader, seen or not. It is laid by `CUSTOM0`: `wear.pattern()`, metres on the cloth, not stretched. A mesh made anew
  in the game must name that list again (`Hands.Threads`). `NEAR` in `lowpoly.py` says which pieces get more of the sheet than their size: helmet covers, collar, straps, heads. Pieces nobody
  wears are left off the sheet. Cloth is dull all over (roughness .96) and lit by plain Lambert: light wrapped round the folds made it wax, and Burley costs 0.5 ms among many lamps.
- **Nothing glows** but a lamp of 6 mm that says a set is on, and no colour says whose side a man is on: the HUD does. He is told from the ground by light and dark: vest, helmet (`tone`) and boots
  are darker than his cloth.
- **Hats**: the side turned to his head is left out of the mesh. A crown lower than his skull is taken for that side, and leaves a hole in it.
- **Decimating flat faces**: Blender's decimator puts vertices anywhere on a perfectly flat face, because every collapse
  there costs nothing; boxes came out torn. `lowpoly.py` shakes the vertices by 0.02 mm first, which cures it.
- **Levels of detail**: three meshes of every piece, made by `lowpoly.py` (`carrier`, `carrier:1`, `carrier:2`), each closed, unfolded for itself and baked into its own tile of
  the sheet: thinning one mesh in the engine opened holes or stopped at the seams of its picture. `make_soldiers.gd` says at what size of a pixel they change over. The print
  is laid by `wear.pattern()` as the sheet unfolds the garment, threads along the limb and at most 12 % stretched near by; farther levels ask the first, so nothing jumps. After a change look at every outfit at every level, from where it begins and
  from half as far: `SoldierDemo --level N` draws only that one, prints its triangles and puts its number in the picture's name.
- **Webbing**: `gear.webbing()`, and `wear.laid()` for belts: every length of tape faded in its own way, pale where it is rubbed, stitched, dark in the gaps and not in the grooves.
- **Armour** (`docs/pictures/future_a.webp` is the aim): `gear.composite()` paints it: edges scratched to the bare stuff, dust in the joints, bolts only where something is held. Plates
  hang on one bone each (`RIGID`) and do not sway. Told apart by outline at 30 m: **ours** round, close helmet with ear cups, visor up or down, pack along the spine with an aerial,
  short closed rifle; **theirs** a deep helmet flared over ears and nape under a cover of their cloth, with a low visor one sees into, a lamp at the temple and over the crown a broad pale plate, by which they are known from 20 m; every other one a half mask; the radio in the collar, a ribbed set on the back, short straight coat closed at the side with the
  collar up, thin angular plates, dark grey-green, long angular rifle. Ours are told apart from behind by the number on tape (`tag`), scarf, rolled poncho, bottle; `p2` and
  `p3` are a2 and a3 with the visor up, for their portraits only.
- **Two walls closer together than a piece's `step` grow together in hundreds of small tunnels**: near by nothing shows, but the farther levels collapse. Let them overlap or
  drop the side nobody sees (`hide`), and look at levels 1 and 2 of every new piece.
- **Joints** (`joints.py`, `SoldierBody.Halves`): at each hip, knee, elbow and shoulder a bone stands half way round the bend, after the fingers' (53 to 60), and what two bones shared hangs on
  it; otherwise cloth is drawn in towards a bent joint, and the plates stand off it. Plates go as the cloth under the whole of them does (`seated`), straps point by point, the guards' coat as the
  trousers below it (`skirted`), and under a belt the cloth is held to the hips (`waist`). Then the
  cloth of each man is fitted to what he wears: our shirts tucked into the trousers under the belt (`tucked_in`; the tailor's turned-under hems are cut off, `turned`: they came through as black holes), bulged over the belt, tucked under the guards' collar, round in front of the knee; the straps are drawn down to it (`pressed`), and the knee cups, which hang on the knee's bone alone, pressed a
  centimetre into it (`capped`). Plates have a pad of
  foam down to the cloth, for their inner side is left out (`gear.padding`). A new piece that lies on cloth wants a line in `wear.men()`.
- **Glass and lamps**: `base.a` = .04 (`gear.GLASS`). Smooth (`orm.g` < .4) it is glass: what the sheet shows there is drawn a centimetre behind it. Rough (> .75) it is a lamp, which shines a little.

## Graphics time

At 4K on the RTX 3050, five men at 6 to 8 m and nine at 25 m (`--bench 14 --near 5`), nobody else on the card: **1.0 ms more than the men before 26 December** (14.0
against 13.05; the limit is 1.5), sway and folds included. Runs of the same build differ by up to 0.5 ms. Triangles near by, at the second level and far off: a squad man
34 000 to 38 000, 14 000, 4 400; a guard 28 000, 10 700, 3 100 (since 2 January some 6 000 more near by, for the gloves, and 1 200 at the second level). The fine layer for close by adds 0.1 ms here and less than can be
told from the noise behind the shoulder in the raid (sharpness held at .55). What counts is triangles: sway and folds only within 15 m, and a plainer mesh for the shadows, gained nothing
that can be measured.

## Next

Aiming over the closed helmet is provisional (`WeaponSpec.SquadRifle.Ring`): the eye is 5 cm beside and above the sight. The specialists still carry the first rifles' shapes.

## The leader is the photoreal Morgan

He wears `a0`, the squad's kit without a head; `game/scripts/soldiers/Morgan.cs` puts his own face, neck, eyes and hair on it when `game/assets/soldiers/morgan/` is there, and is not
used when it is not. The folder is in git with the ICT credit (the full `game/characters/morgan` is not) and is made by:

    source art/characters/sgt_morgan/cache/env.sh; GODOT=<godot console> bash art/characters/tactical/morgan.sh <game/characters/morgan> <cache folder>

- `morgan.py` takes the head's surfaces and textures out of his files; `morgan_mesh.gd` thins them and makes the levels of detail, whose pixel sizes are written by hand (`SIZES`), for the
  engine's own measure never changes over; `morgan_cap.gd` takes away the hair under the helmet and holds his neck inside the collar; `morgan_tan.py`
  tones neck and throat like his cheeks, once, on new sheets.
- His joints are `Rig.cs`'s: they were measured from him. Two bones more bend his neck. `SoldierLook.StandIn` asks for the plain figure.
