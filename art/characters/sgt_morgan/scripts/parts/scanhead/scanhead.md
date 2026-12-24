# The scan head (2026-12-22, Opus 5.6)

Replaces the sculpted MPFB head (`../head.md`, rounds 1-11b, kept for reference). Jeff that morning: "What we have now
isn't usable at all."

## Why it works where six rounds did not

The old route sculpted a generic head by code towards measurements and painted procedural skin on it. Two things
were missing, and both were already lying about:

1. **A shape made from people.** ICT-FaceKit's light model (USC ICT, MIT licence; `assets/ai/ict_facekit`, commit
   da5f95a) is 100 identity modes measured from light-stage scans. Every face it makes is an anatomically possible
   one, so fitting it needs only landmarks and outlines; the first fit was already recognisably the man, in clay.
2. **The pictures as the skin.** A face's likeness sits as much in its colouring as in its shape. `gen/R001` (ChatGPT's
   front, three-quarter and profile, 1254 px, evenly lit) had been used only as a sculpting guide. Projected onto the
   fitted head they give his own pores, brows, stubble and clipped sides.

General lesson for the other parts: **fit measured or real geometry, then project evenly lit pictures of the part.**

## Steps (`run.py`, all numpy and MediaPipe; then `../head_scan.py` in Blender)

| Step | What | Result |
|---|---|---|
| `ict.py` | packs the model | `cache/scanhead/ict.npz` |
| `fit.py` | one identity, four cameras (R001 x 3 and the reference), two expressions; MediaPipe on the pictures and on renders of the model gives the correspondences; outlines by nearest contour | landmarks 3.2 px (front, of 1254), outlines 0.7-1.0 px |
| `refine.py` | vertex offsets under a Laplacian: optical flow between pictures through the model, the pictured lid lines, landmarks, outlines; the two halves partly averaged (one-sided modes cracked a nostril); nostril lining kept inside | front landmarks 1.6 px, lids 0.5 px |
| `bake.py` | the pictures projected to 4096 px UV, his right side from mirrored left-side pictures; side views bent by the leftover flow first so nothing doubles; two-band blend; each view's light divided out by a spherical-harmonic fit on bare skin | `tex/*_raw.png` |
| `finish.py` | baked shade evened, holes filled (chin pit, back of the head), the drawing's tone (`TONE`), pore relief from fine luminance | `tex/{face,neck}_{albedo,height}.png` |
| `place.py` | posed on the reference's face through the hero camera; size from the body's own eye depth (eyes 64.8 mm apart); eyes aimed by the pictured irises | `placed.npz` |
| `hair.py` | about 118 000 long strands in 401 tufts and 40 000 clipped ones: where hair grows from the skin map, tuft direction from the pictures' own stroke direction, long/clipped border from a line on the profile (`LINE`); lashes inside the model's lash strips | `hair.npz` |
| `game.py` | engine version: 2048 px textures and normal maps, opaque painted eyes, 28 000 triangles of alpha hair cards on the same tuft guides | `game/` |

`head_scan.py` undoes the hero pose vertex by vertex, so the head rests with the rig and returns exactly onto the
reference when posed; the body's own head is masked, not deleted; the gaiter hides the join.

`scene.py` is the look loop: `"$SGT_BLENDER" -b cache/assembled.blend --python scripts/parts/scanhead/scene.py --
--out renders/scanhead/x --views head,eyes,side,t:front,t:L` (hides the part in the file, builds a fresh one).
`preview_game.py` shows the engine version.

## Decisions

- **A soft low front fill in the evaluation light** (`scripts/eval/scene.py`, `Scene.Light.F.Fill`). The drawing's eye
  sockets are filled; ours went black. Fable asked for it in rounds 10 and 11b.
- Lights, grade and render modules no longer mark parts stale (`assemble.py` `LOOK_ONLY`).
- Credits must name: ICT-FaceKit, USC Institute for Creative Technologies, MIT licence.

## Still wrong

1. The far side of the hair is a little wide, and lit fringe tips go blond in the key from the side.
2. The ear sits about 6 mm larger and lower than drawn (it is R001's ear).
3. No facial bones drive the new face yet (it is rigid on the head bone). The model carries 53 expression shapes, so
   talking and blinking are available when the game needs them.
4. Only the left-side pictures exist; his right side is a mirror of them, moles included.

## In the hangar still (2026-12-22, evening)

Judged at 145 px of head height, then at three times that in the same light (`render_scene.py --crop 735,0,880,165 --percent 300`).

- **Wax was the lack of both ends**: the drawn face has bright broken highlights over darker skin; ours was one even mid-tone (fine
  detail on the forehead an eighth of the drawn). Now `SKIN` tone .83, rougher and smoother patches, specular .55, coat .18, pores and
  2 to 6 mm blotches in the material. Twice these amounts aged him ten years.
- **Hair**: tufts nearly straight (curl 14 to 58 degrees), 6.4 mm apart, no lift at the clipper line. Curl 6 to 48 with full lift was a
  hedgehog; tufts 8.6 mm apart read as stars.
- **The pale temple was a lamp, not paint**: RimWarm from behind grazed the clipped hairs. Found by switching lamps off one at a time.
- **Render bigger, then shrink**: at 100 % the denoiser takes the pores and strands away; 200 % reduced to the frame keeps them.
- **"His face is too broad" was hair, not bone** (three reviewers, still_16 to still_18). `face_measure.py`: jaw and cheekbones are 6 to 7 %
  NARROWER than drawn for the eye distance, 3 % for the face's length. The clipped sides stood out past the ears; at 1.6 to 5.5 mm,
  lying flat, the head reads as drawn. Leave the jaw alone.

## The right man, and a neck that carries him (2026-12-23, evening)

Jeff on still_19: "it's not the same guy as the reference", "the neck has a weird bump like the head was just plopped on a random
body", "the original has this kinda casual look into the distance". All three had one cause each.

- **R001 is another man.** Squarer, heavier brow, scowling; the head had been fitted faithfully to him. `gen/R010` is the drawing's own face
  carried round by the image model (three-quarter from the crop first, then front, both profiles and the other three-quarter from that one).
  `fit.py` now takes six pictures: those five (`PLAIN`) and the drawing. Exact slopes made the fit minutes instead of a quarter hour.
- **Both sides are his own now**: no mirrored pictures. Each ear has its marks on its own profile (`refine.py` `EAR_L`, `EAR_R`; the mesh's points in
  `ear_points.json`). The profiles wear the ears 3 to 9 mm higher than the front views; the shape follows the views that face the camera and the
  projection remembers where each profile had them (`P_side`).
- **Eyeballs are seated against their own lids** (`seat_balls`, `lids_clear`); moved with the socket's mean, they came through the lids.
- **The nose moves as one piece** (`lining`): moved point by point a wing tore and its lining showed.
- **The loose lock** is painted out of the skin (`bake.py` `without_lock`) and grown as hair.
- **The neck bump**: posed only for the hero camera, the head undone into the rest pose sat 9 mm off the neck's middle, 6 degrees down and 20 mm forward, and
  the head bone took the whole turn. `scripts/stages/neck_solve.py` gives the head a level, centred rest place and bends neck01-03 and head until it
  lands on the drawing (within 2.5 mm); `head_scan.py` `neck_weights` lets the neck bones take over one after the other below the jaw and
  `neck_fit` brings the foot of the neck onto the body's own. Look at it with `cache/neck/look.py` style clay views, bare and with the scarf.
- **Order when the face or the pose changes**: `run.py --from fit` (or later step), `neck_solve.py`, `head_scan.py`.
- **A trial head beside the accepted one**: `SCANHEAD_WORK`, `SGT_HERO_JSON`, `SGT_HEAD_AS=_dev`, `SGT_SCENE_DEV=head`, `SGT_SCENE_ONLY=head,shirt,carrier`,
  `SGT_SCENE_OUT`; a look then costs about a minute. `bake.py --size 2048` for trials; 4096 needs 8 GB of memory.
- The steps table above still describes each step; "Still wrong" 2 and 4 are settled by this round.

## In the engine (2026-12-23, night)

The head in Godot, second way: `engine.py` in place of `game.py`'s hair cards and painted eyes. `game.py` still makes the skin,
mouth and teeth meshes; its hair, eyes and lashes no longer go into morgan.glb.

| Step | Command | Makes |
|---|---|---|
| 1 | `"$SGT_BLENDER" -b --python scripts/parts/scanhead/engine_rest.py` (after the shirt: the scarf shades the throat) | `cache/scanhead/engine/rest.npz`: the head in the skeleton's rest pose, face keys, what each point sees |
| 2 | `"$SGT_PYIMG" -I scripts/parts/scanhead/engine.py` | hair, eyes, collar, skin, then the `.res` meshes. The baked light takes 5 min when the strands changed, else the whole is 3 min |
| 3 | `scripts/godot/materials.py` (part of the export), or `engine.py install` | copies into `game/characters/morgan/head/`, writes the materials, `installed.json` |

After each import of morgan.glb, `import.gd` (written by `scripts/godot/materials.py`) calls `head_parts.gd`, which hangs the parts on the bones: `HeadParts` on `head`; `CollarPart` is skinned. All values are in `engine_look.json`; both the look loop and the game read it. `hair_shadowed.gdshader` is written from
`hair.gdshader`. To go back to the old head, delete `installed.json` and export.

**Look loop.** `engine_shot.gd --watch` keeps one Godot open on a private copy of the game and reads shaders and values afresh for
each job (about 2 s a picture); cameras are in `engine_views.json`, the Cycles pictures to compare with come from `engine_ref.py`.

**Hair, brows, lashes, stubble** are ribbons on the real strands, turned to the camera in the vertex shader.
- Opaque, without alpha: alpha to coverage puts a material in Godot's transparent pass. MSAA smooths the outline; 2x is enough.
- A ribbon is never thinner than about a pixel. Each has a rank, and as ribbons widen the high ranks go, so density stays the same at
  any distance and nothing crawls. The levels of detail are prefixes of the same ranked list. Two traps: `PROJECTION_MATRIX[1][1]`
  is negative in Godot (without `abs` nothing widens), and any other floor on the width must count in the thinning, or lashes
  turn into black bars far off.
- Light: Marschner's three paths (fits by Karis) plus scatter between hairs. What reaches a point through the hair and past the skull
  is baked per point as spherical harmonics. Hair takes no shadow maps (its own made one side black) and casts none; its shade on
  the skin is in the skin's `vis` maps. Stubble and brows do take shadow maps, or they glitter under the jaw.
- `rim_tint` colours the shine of lamps behind him; white shine made the crown blue-grey.

**Eyes**: one ball, an iris seen through a refracting cornea, lids' shade baked as harmonics. Aim them with the instance parameter
`gaze` (radians, yaw to his left, pitch up) on `Eye_R` and `Eye_L`; do not turn the nodes. Spots stand for soft boxes, so their glint is dimmed.

**Skin** scatters per channel in `light()` (red wraps further and sees a smoother surface), not by the engine's blur over the screen,
which waxed the pores. `gain` 1.60/1.54/1.55 stands for the bounces Cycles has and the engine lacks. `skin()` also fills the bare
wedges the photographs left at the nape, fades the hair's edge there, and takes the grey out of the upper lid, which shows when he blinks.

**Collar** (the skirt): the skin ends at a ragged edge inside the scarf, which showed as pale teeth when he turned 20 to 40 degrees to his right. `collar()` lays an even
ring of 96 steps over that edge and on down into the shirt. It starts 7 mm above the teeth on the skin and passes outside them, because the foot flares there; its top hangs
on the same bones as the skin it continues, its foot on `spine01`; vertex colour darkens it inside the scarf (`f_in` in `skin.gdshader`, 1 for all other skin). Two traps:
the neck material also ends at its seam with the face, so take the edge of the whole skin; and `head_parts.gd` runs when morgan.glb is **imported**, so after a change
to it delete `.godot/imported/morgan.glb-*` and import again, or the old node stays with a surface that has no material (white).

**Dots on the side of the neck** when he turns to his right are not the head's: the lamp `Cool` is 3 x 3 m, so the scarf's soft shadow is wider
than the engine's few samples can fill. `"shadow_blur": 0.5` on that lamp in hangar.json takes nearly all of them away at no cost.

**Checked in the live hangar** (Hangar.tscn, 2x MSAA, standing motion): a minute chest-up and 20 s from the hero camera; blinks, glances to 38
degrees, lids, scarf. For a 4K window the game draws 1080 lines and scales up with FSR; tested by shifting the picture by parts of a pixel, the
hair changes less than the chest straps. Cost, measured by the export agent on a quiet card: 1.0 ms for head and hair, hero view, 1080 lines.

**Weaker than Cycles**: the forehead locks throw no shadow on the skin; ears do not glow. The lids follow the gaze only through
`blink`, which the motion code sets when he looks down.

## Second round in the engine (2026-12-24, night)

A fresh reviewer named the head first among what gives him away. Everything was tried on copies and compared with the drawing; the numbers are from the hero view.

| What was wrong | Cause | Where it is put right |
|---|---|---|
| Clipped sides silver grey at 63 s, white specks behind | light passing *through* single short hairs, and the skin's own shine under them | `through` 0, `brown`, `far_gain`, `far_spec` in `hair.gdshader`; `hair_spec` in `skin.gdshader`; values in `engine_look.json` |
| Hair like a cap with even spikes | one length up to the clipper line, tufts lifted off a skin that faces forward at the hairline | `hair.py`: the grade is 45 mm wide, all tufts sweep to his left, the fringe goes up and over, tufts are 8.6 mm apart |
| Hair one flat brown | the root was darkened in colour only, and scatter takes the root of the colour | `deep`: light left at the root of a long hair |
| Lone spike at the crown | nothing held a tuft to its neighbours | `lim`: 6 mm above them along the middle, up to 15 at the sides. 3 mm everywhere made a helmet |
| Face too short and wide, blank | the pictures' face, not the drawing's | `place.py`: `lean` (chin 5 mm down, jaw corners 1.6 mm in), `soften` (jaw into neck), `TENSE`, `shut` (lips) |
| Neck too wide | fitted to the body's own | `SLIM` in `head_scan.py`, right down to the foot. **The scarf is fitted to this neck: do not change it alone** |
| Stubble in spots, wax-like folds before his left ear | the pictures and a seam in them | `finish.py`: `patch`, `wax` |

Learnt on the way:
- **Look at shape in clay** (`clay.py`). A jaw cut twice as deep looked right under stubble and read as gaunt and pinched in clay.
- **Look at shine in the running game.** Close views at 4x MSAA showed none of the specks that 2x at 1080 lines did.
- The skin is in morgan.glb, the hair is not: after a change of shape the look loop shows new stubble on an old chin until the figure is exported.
- The resting squint is in the shape, so `blink` in `head_scan.face_keys` takes it off again; without that the lids overshoot.
- `HEAD_ENG`, `HEAD_SRC`, `SCANHEAD_WORK`, `SGT_HEAD_AS` and `HEAD_FAST=1` (coarse light, one minute instead of six) keep a trial apart from the accepted head.

To see under the cloth, give the look loop `"hide": ["Shirt"]`; `turn` works again since it stops the standing motion.

Still weak: the key `press` at full strength opens a pixel-wide nick beside his right nostril. `engine.py` treats the last 410 long strands as the forehead lock, and `hair.py` now makes fewer than that, so some
ordinary strands get its darker colour; it is part of the approved look. The scalp close behind his left ear is thinly haired in a near profile; his right clipped side is darker than the drawn one (red 103 against 136).

## Third round (2026-12-24, before dawn; Jeff chose it in the morning, in the game since good_11)

A fresh reviewer's five points, and the neck and scarf that go with them. The head before it: `cache/godot/before_c/` (this PC only).

| Point | What was found | Where |
|---|---|---|
| Hair reads as curls | true. A tuft was 8.6 mm, 6 pixels in the game, each with its own bend and dark root | `hair.py`: 13 mm tufts, one drifting direction, longer and straighter; below the grade clipped hair, not short tufts; `far_flat` in the shader |
| Front 20 to 25 px too low | only at the peak, 4 px of the drawing; his right side was 5 to 7 too *high* | `press()` moves the top onto `OUTLINE`, the drawn outline, in the hero camera; `TIPS` picks the tufts that stand up; `cache/scanhead_c/tools/sil.py` (this PC only) measured it |
| Lashes hide the eye | true. A lash is drawn a pixel wide, .65 mm, at its full 8 mm | `far_cut` (shorter far off), the lower ones go first (`engine.py`, `low`) |
| Mouth, creases, lids, beard | true, but for the jaw, which was as dark as drawn already; the chin patch was too strong and the front of the chin too light | `SEAM` in `place.py`, `features()` in `finish.py` |

Learnt: **what is fitted to the hero view must fade out behind the ears** (`ahead`, `ah_`): the first try gave him a lid of hair and specks from behind. Look at t = 63 too, where he
turns his other temple: a strip of hair put beside it for the hero view stood on bare skin there. The clip is read off `*_roots.png`, so repainting the skin does not cut his hair anew.
Not `--shot` as it comes: that is 900 lines. The game draws 1080 and enlarges them (FSR) on a 4K screen, so judge hair at 3840 x 2160. The engine's own sharpening drew worms in the
clipped hair: `Sharpness` 1.5 in `HangarSet.cs`.

**The neck** (`neck_line.py`). The outline on his right ran 5 px of the drawing outside the drawn one: one field moves the skin (`head_scan.py` calls it) and the stubble on it
(`hair.py`), nothing on the face, jaw or ear. `foot()` holds the breadth below z 1605, where the scan widens again and stood out of the open scarf as a spur, and draws the skin 32 mm further down.

**The throat's shade** (`Scarfed` in `engine_rest.py`). The scarf counts in what the throat sees, at 40 % of its directions: with all of them the skin shader turned the edge red.

**Order, always all of it**, because the scarf is fitted to the neck and the neck's shade to the scarf: `hair.py`, `head_scan.py`, `shirt_scarf.py` (shirt.md section 24), `engine_rest.py`,
`engine.py`, then the export. Rebuilt this way from the sources, head and scarf came out the same as the chosen ones to the vertex.
