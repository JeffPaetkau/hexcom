# Session log (take 2)

Newest first. One entry per working session: what was done, what is next, anything a fresh
session must know. Take 1's log is `archive/v1/notes/session_log.md`.

## 2026-12-24 (early morning): he stands in the hangar, live

The checkpoint is there: `game/scenes/Hangar.tscn`, key 8 for the reference's camera, wheel and right button to look round him.
Accepted state of the game folder: `cache/godot/good_11` (local only; to go back to an older one read `scripts/export_godot.md` first).

- **Movement** (`game/scripts/motion/`, `scripts/anim/standing.md`): layers, no clip. 38 of 38 checks over 10 simulated minutes. Nobody has judged it
  as moving video yet: agents see stills, plots and measurements only.
- **Speed**: about 26 ms a frame at 3840x2160 (RTX 3050), capped at an even 30 fps (`--uncapped` lifts it). A black cover hides the first 7 to 10 s.
  60 fps would need the set's light baked.
- **Hangar**: the half behind the reference's camera is built (`scripts/scene/rear.md`). Between about 195 and 240 degrees the racks keep the
  camera within 2.8 m of him.
- **A fresh reviewer** put the head first among what gave him away. So: swept, lower hair, brown sides, firm mouth, chin 5 mm longer, slimmer
  neck; a soft scarf traced from the drawing (`shirt_scarf.py`); dry gloves, painted shoulder plate, finished back, footprints under the boots.
  In an unlabelled test the new head won 8 of 8 pairs; that was before the last changes to hair and mouth.
- **Film**: `bash scripts/anim/film.sh` -> `renders/standing/morgan_standing.mp4` (66 s, 24 MB). The first compression froze his sway and jumped at
  every key frame; the settings in film.sh are measured against the raw recording, so keep them.
- **Known flaws**: a notch of a few pixels at the right edge of his neck, a dark flap in the right armpit, thin hair behind the left ear, straps and
  pouches that do not swing, the vest a little soft at arm's length, racks darker than in the still. In the Blender still with the new
  head and scarf (`renders/scene/still_22.png`) the front hair renders smoother and paler than the drawing's.
- **Loose gear, tried and left out**: thigh cases, thigh pouches, strap end and back pouch on damped springs. It works without a new export (four
  bones added when the model loads, +0.14 ms), but standing still it moves 2 to 5 mm, about 2 pixels in the reference view, so nobody sees it. Worth
  taking up again when he walks: `cache/godot/gear/patch/` (this PC only), pictures in `renders/standing/gear/`.
- **Likeness, a fresh eye** (drawing, still_22 and game side by side): the bones match, but "brother", not the same man. In order: hair (in the game it
  reads as curls), lashes that clump black, an arched mouth, neck and scarf, no frown creases, patchy stubble. Round 3 of the head works on it.
- **Version C, chosen by Jeff** (07:40: "Overall looks really good. Head looks like the same man even if small details are off"; the hangar matters only as a
  showcase) and installed: the head's third round (straighter hair, clear eyes, flat mouth, frown creases), a scarf that stands open, a slimmer near side of
  the neck (`scanhead/neck_line.py`), brighter racks and right floor (`scripts/godot/hangar.py`), softer sharpening (`FsrSharpness` 1.5 in `HangarSet.cs`).
  Costs: a little more sparkle on rails and helmets; a black slit in a scarf fold at 40 degrees right, further than he turns.
- **What Jeff wants fixed now: the left arm and its hold under the rifle**, "does not look natural at all". Cause: the forearm turned 147 degrees on the elbow (a real
  one stops near 77 that way), because `ARMS` pulled the elbow onto the drawn pixel. Joint limits come first now, the drawing second.
  Jeff chose Hold 1 ("closest to reference. But the other holds might be used as he shifts. Also check the thumb."). Solved in clay, on copies only:
  `cache/r13arm/holds/holds.json` (E = home, B = hand near the magazine, A = muzzle low, and the paths between them), pictures
  `renders/pose/left_arm/holds_E_B_A_round2.png` and `final_holds.png`. With it goes the side pouch, forward and thinner, in `carrier.py`:
  `SIDE_POUCH` (30, 16, 116), `on_side` angle 45.
- **Stopped at 11:13 on Jeff's word** (test windows kept opening on their main monitor; never again while they use the PC). No source was changed. Left to do:
  1. write pose, limits, sockets, holds and pouch into the sources (backup made in `cache/r13arm/before/`); 2. refit sleeves and arm plates (the left plates
  were laid out for the twisted arm); 3. finish the shifting between holds (`cache/holds_motion/`, its measurements rest on old hold values); 4. export.
- **Stop only processes you started, by exact PID.** An agent force-stopped every large python.exe at 08:00 and most likely killed Jeff's `cnc_sender.py`.
- **Mocap** was used only for measured numbers. If CC BY recordings ever drive him directly they need a credit (`scripts/anim/mocap_sources.json`).

## 2026-12-23 (evening): Jeff's review of still_19, and the 24-hour run

Jeff: "way better. Getting into actually usable territory." What he asked for:

- **The gun does not matter**: it will be swappable equipment. So: sockets and hand IK, not a hand welded to one rifle.
- **Pose and rigging matter as systems to build off of.**
- **The neck has a weird bump**, "like the head was just plopped on a random body".
- **Head and gaze** do not feel right: the original has a casual look into the distance.
- **The face looks like someone, but it is not the reference man.**
- **Next checkpoint: this scene, live in Godot, with him just standing there.** A soldier told to stand still: breathing, subtle weight
  shifts, slight adjustments. Not doing anything, not going anywhere. Plus a recorded video.
- Not watching; up to 24 hours (to about 19:30 on Dec 24). Budget: 99.9 % at the reset (Tue Dec 29, 3 PM), up to 10 % ahead of the bar
  for this run. Fable or GPT only where they add real value. Free, openly licensed motion capture may be downloaded; record source and
  licence. The whole PC may be used.
- **ChatGPT is reached headless** from E:/hexcom: `codex exec -m gpt-6.3-astra -c model_reasoning_effort=high -i <image> "<prompt>"`
  (Jeff chose the model). gen/REQUESTS.md is now only the record.

### The night's work, up to 21:10

- **The face is now fitted to the right man.** The earlier pictures (gen/R001) showed a different one. ChatGPT drew five views from the
  reference's own head (`gen/R010/`), and the fit uses those plus the reference. See "The right man, and a neck that carries him" in
  `scripts/parts/scanhead/scanhead.md`.
- **The neck bump had a measured cause**: in the rest pose the head sat 9 mm off centre, 6 degrees down and 20 mm forward, and the head bone
  took the whole turn. `scripts/stages/neck_solve.py` centres it and shares the turn over neck01-03 and the head.
- **Colour**: hair browner, stubble and chin darker and warmer, the CheekCool lamp neutral. The chin was still about 1.3 to 1.6 times the
  reference and the neck about 0.6 to 0.8 at the last measurement (id6); the final head (id7) was compared by eye only.
- **Nape, fixed in two goes**: `finish.py` filled the unseen back of the head from empty texture (black patches), then from bare skin (wedges).
  Now each side's strip stops where its hair does. Tested on a copy (`cache/r10head/nape`); `cache/scanhead/tex` and head.blend still hold
  the version with wedges until `finish.py` and `head_scan.py` are run again. A thin hard line remains at the hairline. Not yet rendered.
- **Left arm**: elbow wider, like the drawing; shirt, carrier and armour rebuilt for it (pose agent).
- **still_21** (21:52) is the first full still with every rebuilt part and the nape fix in head.blend. On a 1 px grid over the drawing, read by
  eye: brows, eyes, nose, mouth, ears and jaw width within about 2 px; the chin 2 to 3 px (about 5 mm) short, left as it is for now. Light
  against the drawing: chin 1.3 to 1.6 times, forehead 1.05 to 1.25, neck 0.6 to 0.8. The back of the head has not been rendered in Cycles.
- **Speed in Godot**, read with the PC quiet: 28 fps at 1920x1080 in the hero view, all of it GPU. The game opens full-screen at 3840x2160, not
  measured. Being cut now, with `--film` planned to keep the full look for recordings.
- **In Godot** (agents, not committed yet): he stands and moves by layers in `game/scripts/motion/Standing.cs`, no clip; free mocap was used
  only for measured numbers. The final soldier, the engine head and an honest frame rate are still to come.

## 2026-12-22: the head, the parts one by one, the hangar, the still

- **Head** rebuilt from measured data (`scripts/parts/scanhead/scanhead.md`, PLAN decision 8). Jeff: "Much much much better", then
  the double ears, fixed. A blind review (Fable) before its fixes: likeness 6/10, realism 6/10.
- **Pose**: the left hand cups the handguard (hold6); cap the forearm's twist and free the elbow in depth.
- **Parts, one agent each, from the drawing**: boots, carrier front, carbine, gloves, arms and sleeves, belt and leg rigs (landed,
  second pass running), trousers (running). Each part's .md has its round.
- **The hangar** (`scripts/scene/scene.md`), as a set in Blender and as `game/scenes/Hangar.tscn` in Godot (key 8: the
  reference's camera). The soldier in the game folder is still the round 9 mesh.
- **Jeff, 14:25: "No animation for now. Focus on the still scene."** So: judge only from the reference's camera, in the hangar.
  `bash scripts/scene/still.sh <name>` renders it from the part caches and cuts reference-beside-ours close-ups.
- **His lamps solved, not guessed** (`scripts/scene/lamp_fit.py`, `lamp_solve.py`): one render with each lamp as a light group,
  strengths fitted to 17 patches of the reference. The key is small, warm and well round to his right.
- **Left open**: the exporter hides the other parts while baking one, but neither the speed-up nor equal textures was
  confirmed (the comparison run was cut off); `shirt` and `armour` depend on `hero_pose.json` and assemble.py does not know it.
- **Evening: every part went round again for the still**, then two blind reviews (Fable, fresh each time). still_11: likeness 6.5, realism
  5.5. still_13, after ten fixes: 6.5 and 5. **Absolute scores from different reviewers do not compare** (knee caps: "soft lumps", then
  "low-poly"). An unlabelled side-by-side of the two (Opus) put still_13 closer on 11 of 12 points, boots equal. **Judge progress by
  unlabelled pairs; use single reviews only for finding faults.**
- **A lamp for one place must not reach another**: SleeveWarm at a 40 degree spread glared in his eye and cut hard shadows on his face.
  Look at the head at 200 % after every change of light.
- **Six unlabelled pairs, six wins** (11 v 13, 13 v 15, 15 v 16, 16 v 17, 17 v 18, 18 v 19); the last 9 points of 9. What moved most: a
  relaxed brow (`RELAX` in place.py), ash-brown swept hair clipped flat at the sides, one-shell guards, moulded knee caps with tan
  rims, straps with metal rails, matte trousers with hard creases. Fable was used twice, for single reviews; the pairs are Opus.
- **What still separates still_19 from the drawing**, by the last reviewer's estimate: face and hair 30 %, the left arm's pose 20 %, cloth
  from thigh to boot 20 %, light on the lower body 15 %, armour finish 10 %.
- **When two reviewers want opposite things** (the right pauldron: more edge-on, then less), leave the part alone. **When several agree, still
  measure**: "his face is too broad" was hair, not bone (scanhead/face_measure.py). A measuring box must move with its part: mine
  missed the knee caps' 28 mm and had them painted too dark for a round.
- **Next**: a feasibility test of the left elbow on copies (cache/r12elbow/); an edge light for the lower body; softer brows and hair that
  blends into the sides. Open for Jeff: the rifle at real size or as drawn. The walk and the full Godot export wait for Jeff.

## 2026-11-16 — round 10's second pair, rounds 11 and 11b; stopped at about 21:45 while round 12 was building

**Done and committed.**
- **Round 10 critics:** 6, 6, 4 (`notes/critic/soldier_r10/`); ChatGPT's R007 scored 5.
- **Head, round 10, on Fable:** skin, strand stubble, eyes, and 64k hair curves with a glTF proxy. The eye band
  was a brow shelf in the face shape.
- **Trousers and shirt:** the hems fall over the real boots, and the trousers now depend on the boots.
- **Armour and boots, round 10b:** wear on edges and recesses, compact pauldrons, hex knee centres.
- **Round 11 rendered** (face round 5 wired in). Critics:
  - First round on PLAN.md Decision 7. C1 was Fable (4); C2 should have been ChatGPT but it ran out of tokens,
    so Opus stood in (5); C3 Opus (5).
  - Two blocking: the left hand, and "the face is another man".
- **The hold (round 11):** the left hand cups the handguard from below, using the `--hold` terms in
  `pose_solve.py`.
- **Head, round 11b, on Fable:** shape round 6 (brows at the drawn height, leaner jaw, hollower cheeks); the
  hair a crop with haired sides; the skin desaturated.
- **Face round 6 wired in by hand, not by `--rebuild base`.** A base change makes assemble start a fresh pose
  solve, which loses the hold. The steps:
  1. base.py
  2. `head.py --check r11b`
  3. `build_face_targets("r11b")`
  4. `pose_contact.py --export`
  5. `pose_solve.py --continue-from cache/r11hold/pose_x_hold2.npz --hold` (cost 121)
  6. `pose.write_basis()`
  
  Commit cabd5dd.

**Round 12 rendered** just before shutdown (`renders/round_12/`, packet sha 6e1b5c60; no re-solve, the hold kept). Resume at step 3:
1. Run `assemble.py --status`. Check that `pose_needs_solve()` says no re-solve; never let it start a fresh solve,
   because that loses the hold.
2. Run `--rebuild`, then `--round 12 --packet`.
3. Critics per Decision 7: C1 Fable, C2 ChatGPT (an R009 request in `gen/REQUESTS.md`; R008 is still `taken`, so
   close it as superseded), C3 Opus. Tally and copy to `notes/critic/soldier_r12/`.
4. Re-export to Godot. The new hair proxy and the head's render-only objects are untested in the exporter.

**Open, worst first.**
- **The right hand:** still beside the pistol grip, not wrapped round it. Needs a web-on-backstrap term.
- **The boots:** round 10b's lightening made them read as pale low trainers (all three round 11 critics). Go darker
  again, and keep the toe height.
- **The face:** the dark band under the brows and the flat modelling. Both head passes point to a missing fill on
  the shadow side; test a soft fill in `scripts/eval/scene.py` against the whole figure before adopting it. Lips,
  nose tip, and feature spacing about 5 % wide (an eye-bone move).
- **The carrier:** reads flat and clean; the shoulder straps bridge over gaps (ChatGPT D1); torn strap tops at the
  gaiter.
- **The armour:** plates still read pale and clean; forearm guards still read as stacked cylinders.
- **The trousers:** lower legs are smooth tubes; the seat still shows from behind; a sock gap shows at the hem.
- **Smaller items:** wire hooks under the right drop-leg pouch; skin showing at the left shoulder.
- **`assemble.py`:** when the base changes, re-solve by `--continue-from` the last state instead of a fresh solve.

## 2026-11-15 (late) — round 10, first pair; paused at 22:30 for the night

- **ChatGPT as a fourth critic (R006, round 9).** Overall 4, 22 defects. It caught a broken elbow strap (D1)
  that the three Claude critics missed. Recorded in `notes/critic/soldier_r9/G1_compare.md`.
- **Soft gear (52be96e, 3accada).**
  - Carrier and pouches rebuilt as Cordura over plates and magazines (new `scripts/parts/softgear.py`).
  - Front buckles and admin panel; shoulder pads rest on the shirt and land on the rear bag; the belt is fitted
    per section.
  - Outer-thigh leg rig; radio on the rear bag; tan antenna.
  - A hood over the holstered pistol, on a compact frame (belt.md §14, under Decision 2).
- **Armour and boots (d1ac212).**
  - Straps cleared from the posed sleeve (D1 fixed); worn, grimy plates; upper-arm plates on webbing.
  - Tapered two-plate forearm guards; smaller faceted knee caps.
  - Boots with a toe cap, a suede vamp, panels and a 123 mm sole.
- **Round 10 rendered** (`renders/round_10/`, packet sha 4e199da4).
  - I looked at the hero frame myself. The armour's new grime reads as big, soft, pale camouflage blotches (a
    regression: the plates look like fabric pads), and the right boot still reads smooth at hero scale.
  - Critic C1 was running when Jeff paused; C2 and C3 have not run.
  - R007 (ChatGPT's review of round 10) is `taken`, but ChatGPT ran out of tokens.

**Resume.**
1. If `renders/round_10/critic/results/C1.json` exists, run C2 and then C3; otherwise start with C1. Tally,
   copy to `notes/critic/soldier_r10/`, commit.
2. R007 when ChatGPT is back.
3. Round 10's second pair:
   - Trousers and shirt: seat, shin folds, base colour 1.4 x, even camo, hems out of the boots, a soft roll in
     place of the spiky blousing.
   - The hold and the head: the left hand under the handguard, the head turned further, the stock against the
     carrier, face skin and hair.
   - Armour's grime as scratches, streaks and edge wear rather than blotches, and the boots' panels lighter so
     they read.
4. Then the Godot re-export.

## 2026-11-15 (evening) — round 9: cloth and mass, the hard kit

Two lanes in parallel, each committed on its own:
- **Cloth and mass (22204a1).** The trousers were rewritten: a per-slice hull of the body plus ease, a gusset and
  cloth-simulated drape on the rest body (`scripts/parts/cloth.py`, cached in `cache/cloth/`), with blousing
  over the boots. Brown field dust comes from an optional dust colour in `mat_groups.weather`. Shirt sleeves have
  27-29 mm of ease and simulated folds above the elbow. The carrier's bags, pouches and pads are thicker.
- **Hard kit (ae0ea44).** The armour colour was measured from the zoom crops: worn tan-grey, with no bare
  steel. A `mat_hard` bug made the painted chip threshold draw ~6 % chips at a stated 0.3 %. The right shoulder
  cap now sits forward, the elbow pads are domed and the knee caps faceted. The gloves gained a knuckle guard
  and pads. The boots have a taller toe, a rand and a chunkier sole (now 141-147 mm wide, too wide). The belt
  is a padded band, and the carbine's rail zebra stripes were toned down.
- **Critic round 9 (`notes/critic/soldier_r9/`): 6, 6, 4** (round 8: 4, 5, 4), 0 blocking, 53 items. Worst:
  - the right boot reads as a galosh (all three critics);
  - the armour reads as clean pale plastic;
  - the seat still shows the cleft from behind;
  - the shins carry even foil-like lumps where real cloth folds in a few large planes;
  - the forearm guards read as a cone or drum;
  - the holster lid stands off the hip;
  - the face is waxy, and the hair a hard cap;
  - the pauldrons are slabs with ragged stair-stepped top edges;
  - the upper-arm bands are too bright;
  - the carrier front is plain;
  - the left hand grips overhand;
  - the head turns too little;
  - the trouser legs differ in value from each other and from thigh to shin.

**Next (round 10, worst first).**
- Boots: lace to the toe, panel seams, a narrower sole.
- Armour: grime, contrast and darker plates; fix the pauldrons' ragged edges.
- Trousers:
  - smooth the seat;
  - fold the shins in larger planes;
  - raise the base colour about 1.4 x;
  - make the camo even across both legs.
- Forearm guards: taper them.
- The pose: the left hand cradling from below, the head turned further.
- The head's skin and hair.

## 2026-11-15 — round 8: the look (grade, material separation, wear)

**The evaluation's colour, decided by measurement** (`scripts/tools/look_stats.py`: per-part medians and
chromaticity over each part's exact mask, the lit and shaded bands, the key and cool sides). At spec 17's 4500 K
key the neutral gain onto the reference's neutrals (shirt, gloves, carbine, boots) was (0.73, 1, 1.28) / G in the
lit AND the shaded band, and the key side split from the cool side 1.24 x in r/g against the reference's 1.04 x.
A grade scales both sides alike, so the light's colour was changed: `scripts/eval/scene.py` key 5800 K, the cool
light (0.55, 0.76, 1.00) -> (0.66, 0.82, 1.00). Ungraded neutral gain then (0.96, 1, 0.98). `grade.json`: lift and
gain neutral and no black crush (the reference's darks are neutral to warm, not teal; spec 17's grade pushed the
shadows blue), saturation 0.92 kept. Graded neutral gain (1.01, 1, 1.00). `assemble.py` now grades every Cycles
panel (`<label>_cycles.png` graded over the backdrop, `_cycles_ungraded.png` 16-bit beside it), and the critic
packet says graded.

**Look loop** (`scripts/tools/look_loop.py`): re-materials a copy of `cache/assembled.blend` in memory (catalogue,
part tables, the carbine's material function), sets the lights, renders the hero crops and flat part masks into
`renders/look/<run>/`; no cache is written. Library 16.4 and the parts' changes: see each part's notes, round 8.

**Round 8 rendered** (`renders/round_08/`, on round 7's pose; every part rebuilt): graded neutral gain (1.03, 1, 0.94)
/ G (lit 1.01, 1, 0.94; shaded 1.08, 1, 0.91). Per-part graded median ratio (reference / render) and r/g, b/g against
the reference's: trousers 1.57 (1.14, 0.94 vs 1.05, 0.89), shirt 0.97 (1.04, 0.96 vs 1.12, 0.92), gloves 1.15,
carrier 1.00 (1.17, 0.75 vs 1.21, 0.78), armour 0.93 (1.03, 1.06 vs 1.16, 0.91), belt 0.76, carbine 0.83, boots 1.95
(not touched). The real rebuild showed two things the in-memory copies could not: the emblem plate laid out on the
cap's radius came out 80 mm tall (now on its own radius: 56.5 x 68.4), and in round 7's pose the carbine read
brighter (ratio 0.66 at hardcoat F0 0.095; now 0.080). `--packet` is refused by packet.py for rounds past 5
(spec 18 §8.1.5); its console print no longer crashes on a redirected cp1252 stdout.

## 2026-11-15 — round 5: materials for the whole soldier (head and skin aside)

**Done (uncommitted, for Jeff's review).**
- Library (`scripts/lib/`, LIB_VERSION 16.3, lint and every family self-test pass): painted textures from the image
  queue addressed like CC0 sets (`mat_catalogue.GEN_TEXTURES`, `mat_core.asset_path`); **variants**
  (`materials.get(id, part, variant)` -> `<Part>.Mat.<Variant>`, lint checks it); builders `printed` and `cloth`
  (`mat_fabric`), `painted`, `lens`, `decal` (`mat_hard`); dust's up-facing band exposed to recipes (cloth holds dust
  on its sides); 23 new recipes (camouflage ripstop, olive 500D/1000D Cordura, black ripstop, FR jersey, fleece,
  neoprene, glove knit and synthetic leather, olive and coyote webbing, the painted armour, moulded tan and textured
  black polymer, TPR, moulded rubber, brass, phosphate steel, burnt bronze, brushed FDE, the strobe and optic
  lenses, the emblem decal). `lib/uv.py real_project()`: a metric `UV.Real` by Smart UV Project scaled per island.
  `scripts/tools/seamless.py`: the half-offset blend (R000 and R004 made seamless).
- Parts: each script has a `MATERIALS` table (flat material -> recipe, variant, overrides) applied by
  `common.library_pass()` before the cache is saved (it also makes `UV.Real`, sets `wear_dust_scale` per side,
  drops the flats, runs lint). Trousers (R002 print, dust zones by height, left leg dustier), shirt (jersey torso,
  ripstop sleeves, fleece gaiter), gloves (knit back, synthetic-leather palm by normal, neoprene cuff, TPR guard),
  carrier (R000 Cordura, webbing, polymer, brass antenna), armour (painted shells worn to tan with R004, knee-cap
  frames, the R003 emblem decal on `UV.Decal`, the strobe), belt, carbine (round 2's metal and polymer retuned,
  the rest onto recipes). Boots: take 1's leather retuned in the catalogue. Each part's notes have a round-5 section.
- Requests: R004 (worn grey paint over tan, the armour) made, used, closed. R000/R002/R003 used.
- Round 5 rendered (`renders/round_05/`); albedos tuned against the hero frame with per-part medians over an exact
  part mask (a Workbench flat-colour pass) on a fast loop that re-renders `cache/assembled.blend` after updating its
  library materials in place (scratch tools, not committed).

**Evaluation light (checked, not changed).** `assemble.py` scales spec 17's lights by 0.3 (round 0's choice);
with that the skin anchor's luminance lands on the reference (median ratio 0.97), so the level is right. The
colour is not: against the reference every neutral surface renders warm. The per-channel gain that maps the
skin's render median onto the reference's is (1.04, 1.33, 1.72) in linear light, and the black and grey
materials show the same cast, so it is the 4500 K key (and no grade in the panels), not the materials. The
albedos were kept physically neutral and judged with that cast divided out; re-balancing the key's temperature
(or grading the Cycles panel) is an integration decision.

**Per-part medians, round 5 (cast removed; ratio = reference / render luminance, 1 is a match; round 4 in brackets):**
trousers 1.13 (2.20), shirt 0.76 (0.59), boots 1.09 (1.35), gloves 0.90 (0.99), carrier 1.10 (0.84), armour 0.80
(0.47), belt 0.57 (0.68; its mask lies mostly where the drawn rigs are not), carbine 1.14 (1.81).

**Next.** Wear masks per part (the reference's scuffs, stains and edge fraying are coarser and stronger than ours);
garment panel UVs (the camouflage jumps at Smart-UV islands); the boots' crease and polish fields; the emblem
mask without its outer outline; the evaluation light's colour.

## 2026-11-14 — take 2 begins (Opus, local workstation)

**Jeff's decision.** Back up and start fresh, breadth first: a basic MakeHuman model and skeleton,
posed as in the reference, then every part handed to sub-agents for a round of improvements, then
evaluation, integration, repeat. Kept from take 1: the reference image, the reality-wins rule, the
"keep diving down in detail until it is right" approach, and the work, evaluate, repeat cycle.
Everything else is archived for reference only.

**Done.**
- Take 1 tagged `sgt_morgan-v1` (9edc6b6) and moved to `archive/v1/` (specs, notes, part and
  research scripts, `build_all.py`, `interfaces.json`), with `archive/v1/README.md` saying what is
  still worth reading. The shared tooling stayed in `scripts/` (setup, lib, eval, tools, server).
- `PLAN.md` written (take 2's method, stages, part owners, the rules for a part); `CLAUDE.md`
  updated to point at it.
- Jeff asked for a review of Can It Code?'s "How I Make Any Custom Human Animation With AI" and
  related videos: `notes/research_canitcode.md`. In short: generators and scans for soft living
  forms, code for exact hard parts (the foot's lesson again); choose the skeleton with retargeting
  in mind; an image-to-pose model could replace hand-fitting the hero pose.
- Round 0 (base body, `default` rig, hero pose through the matched camera) handed to an agent.
- **Round 0 (5bcd966)**: `scripts/stages/` (base.py, pose_solve.py, pose.py, keypoints.py,
  eval_round0.py; README). MPFB male 1835 mm, the `default` rig, the hero pose solved to MediaPipe
  and take 1's landmarks through the matched camera (2-10 px on most joints; right wrist 19, hips
  18-20, both explained). The head turns to his LEFT (the image), not right as PLAN.md first said.
- **Round 1, every part a blockout**: carbine (eb5ff4f), clothing: trousers, shirt and gaiter,
  boots, gloves with `scripts/parts/common.py` (e4b3595), gear: carrier, armour, belt with
  `gear_common.py` (7f6b1f4; the P9 holster at the right rear hip, hidden, because the image shows
  no pistol), head and body (7341f97: a male chest, skin, eyes; 81 MPFB face targets fitted to
  landmarks, still heavy and broad, MPFB's targets used up). `scripts/assemble.py` (ced5676)
  rebuilds stale items in order, assembles the posed soldier, renders the hero frame and every
  ref crop with sheets, a turnaround, a clash report and a critic packet; a full rebuild and
  evaluation takes about 200 s. Round 1 rebuilt on one body (64ed4ea): `notes/round_01_*.md`.
  Worst in round 1: the neck (thin gaiter, the carrier straps a yoke, the bag 5 cm high), the
  forearm guards as cones, small pauldron caps, the leg rigs as saddlebags, clog boots, trousers
  like leggings from behind, the hands and stock 15-25 mm inside the carbine, the face.
- **Round 2 started** two at a time: shirt and carrier (the neck), boots and trousers. Next pair:
  the pose and hands (re-solve the hold against the real carbine and the carrier; finger curls;
  a face term for the head yaw) with gloves, and armour with belt. Then head (a new route: MPFB's
  targets are exhausted; a 3D face from the image or a generator, transferred onto MPFB's head as
  the foot's scan was) and carbine round 2.
- **Round 2 so far (evening)**: shirt and carrier, the neck (800d936: a cowl gaiter under the
  straps, the bag 75 mm lower, PALS, buckles, binding); boots and trousers (1a0b57a: laced boots
  with take 1's materials, trousers with seat room and hem rolls; still smooth, no drape); armour
  and belt (734b0ec: straight segmented forearm guards clear of the elbow, bigger pauldron caps,
  two-piece knee caps, the right leg rig turned to the camera and moved inboard); carbine
  (438a410: the forged and moulded forms, take 1's metal and polymer recipes). Jeff: the foot and
  boot work must start from take 1's (cfdc3a0: boots.md §6, body.md §5, a PLAN.md rule).
  Second pass on the Can It Code? videos (19fd287): our hero pose is the single-view depth case.
- **Still running at 21:53 when Jeff stopped for the night** (uncommitted on disk):
  (1) the pose and hands pass: contact and non-penetration terms in `pose_solve.py`
  (`pose_contact.py`, `face_targets.json`), finger curls fitted to the grips, a face term for the
  head yaw, the left foot's heading from 15.5° to about 5°, then the glove fit; (2) the foot port
  and boots round 3: take 1's scan-transferred foot as `scripts/stages/foot.py` (+ `foot/`), the
  sock and 297 mm last, the boots rebuilt round the last per take 1's spec 02, developed on copies
  (`cache/stages/foot_dev.blend`) until the pose pass is done, then wired into assemble and
  evaluated as round 3. If either was cut off, resume it from its files and notes; check
  `git status` and `scripts/assemble.py --status` first.
- **Next after those**: head round 2 by a new route (MPFB's face targets are exhausted: a 3D face
  from the image or a generator, transferred onto MPFB's head as the foot's scan was), then a
  full rebuild and the round 2/3 evaluation with the blind critics on the whole soldier, then
  round 3 per part from each part's notes. Open for Jeff: the plate-top height (60 mm below the
  notch, as drawn), the P9 holster's place (hidden at the right rear hip), spec 02's Q13-Q19,
  and whether to use paid generators (Tripo/Meshy/Higgsfield, an image model for textures).
