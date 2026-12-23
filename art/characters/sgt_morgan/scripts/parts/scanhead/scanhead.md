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
