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
