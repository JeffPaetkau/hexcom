# Armour

Build: `"$SGT_BLENDER" -b --python scripts/parts/armour.py [-- --no-render]` (about 2 min; the arms are section 15). Output:
`cache/parts/armour.blend` (collection `Part.Armour`), `cache/parts/armour.json`, `renders/armour/*.png`,
`renders/armour/armour_check.json`.

## 1. What it is (real identity and dimensions)

No issued military pauldron exists; the classes follow take 1's spec 12 §3.1.

| Piece | Built (mm) | Class / source |
|---|---|---|
| Pauldron tier 1, cap | round 2: 150 wide at the top, 122 at the lip, lower corners chamfered 28, upper corners rounded 14; spans 104 deg (-54..+50) about its centre direction at a mean radius of 86 from the shoulder joint (about 155 developed); wall 3 with a rolled rim bead 1.1 proud, 4 wide; two 7 mm dome rivets; inner face 12 over the shirt, 2 over the carrier's strap pads, 1.5 over tier 2 | sport shoulder cup (motocross / lacrosse class), spec 12 §3.2 |
| Tier 2, mid plate | 118 arc x 90 tall (round 2: s 76-166 below the joint, 12 higher, under the cap's lip), wall 3, rim bead 0.9, recessed panel 70 x 28 x 1.5 | spec 12 §3.2 (80 tall, arc 100) |
| Tier 3, bicep band | 200 deg x 48 tall (s 190-238), wall 2.5, rim bead 0.8, mid groove 1 deep; black elastic closing the medial 160 deg; silver cam buckle 30 x 36 x 7 with a 24 x 26 lever at the front end | spec 12 §3.2 (s 214-262 raised 24 so it clears the forearm guard at 102 deg elbow flexion) |
| Emblem (left) | shield 50 x 95, 1 mm plate 1.5 proud of the cap | drawn; US practice: unit insignia on the left |
| IR strobe (left) | 30 x 45 x 18 on tier 2's rear edge | Adventure Lights VIP class |
| Forearm guard | round 2: neoprene sleeve 3 mm, d 52-258 from the elbow (its proximal edge 40 lower on the flexor side, d 92); four straight plates, each lapping over the next with a flared lip: elbow band d 57-90 (170 deg, its edge receding 18 at the sides, lip +6), upper plate d 84-158 (196 deg, lip +7), lower plate d 150-228 (196 deg, lip +4), wrist band d 222-254 (226 deg); walls 2.5-3, rim beads 0.9, a 14 mm rib 2.5 proud and two 1.2 mm grooves on the upper and lower plates; 4 mm foam under each; inner faces 8 over the straight surface; straps 25 x 1.4 round the flexor side at d 100 and 238 with 32 x 26 ladder-locks | Hatch Centurion class riot guard, 220-260 long (spec 12 §3.3) |
| Elbow cap | fin 14 x 40 x 5 on the lateral epicondyle, pad 30 x 28 x 6 just below | drawn (spec 12 D6: no real product this small) |
| Knee pad | round 2: octagonal cap 160 x 190 in two lames (main v -95..48, upper lame v 36..95 over it), 3.5 wall, 20 mm dome over the patella, a 12 mm frame with a 1.2 rim bead and the centre panel 2 below it, a centre ridge on the main lame; padded base 7 thick, 12 larger all round; 38 mm strap round the back of the knee with a 50 x 32 ladder-lock and a tan tail on the medial side; red tab 30 x 14 x 3 on the lateral edge | Alta AltaFlex / Crye AirFlex class (Alta 229 x 165 x 38) |

Round 6 (section 9) supersedes this table for the forearm guards (two plates), the elbow (a pad, not the fin and
pad chips), the knee pads (one faceted cap 150 x 164) and the pauldron cap's pad (7 mm over a 6 mm foam liner).

## 2. What the reference shows (crop_arm_*, zoom_armour_*, crop_legs_knees)

Worn tan-grey moulded shells (the left side reads blue-grey under the cool light: one colour, spec 12 D1). The
cap is a bent plate over the front of the shoulder with the shield emblem; below it a plate with the strobe at
its rear edge; a tan band above the elbow; a small fin on the left elbow; segmented forearm guards from elbow to
glove cuff; external hexagonal knee caps on black bases, strap and buckle on the medial side.

## 3. Departures and why

- Tier 2 is 9 mm longer and 15 mm wider and tier 3 sits 24 mm higher than spec 12, see the table.
- The forearm guard's elbow band is 170 deg, not 230, with its proximal edge receding 18 mm at the sides, and the
  upper strap crosses the flexor side at d 100, not on the elbow band: at the hero pose's 107 deg elbow anything
  on the flexor side above d 90 meets the biceps.
- The forearm guard is four plates (spec 12: three): the main plate is split so the two halves can ride the two
  forearm bones (lowerarm01, lowerarm02) and the pronation twist opens a lap instead of bending a plate.
- The knee base is soft (neoprene, bound by weights to follow the knee pocket); only the cap is rigid.
- Round 2: the pauldron cap is turned back at rest (`CAP_FWD` -0.25, `CAP_UP` 1.3), because the hero pose turns
  the upper arms in (left about 40 deg): posed, its centre faces out, up and a little forward on the outside of
  each shoulder, as drawn. It is still rigid on upperarm01. Bound to shoulder01 (tried) it stayed at the rest
  pose's abduction and stood off the adducted arm like a wing.

## 4. Round 1 (2026-11-14)

- Every shell is a slab over a smooth radius field round a limb axis (`gear_common.LimbSurf`/`Field`): rays from
  the axis outward through the shirt and glove caches (walking through a garment's solidified thickness), the
  field smoothed and kept outside the raw surface. The cap is a gnomonic patch of rays from the shoulder joint.
  The knee pads use rays inward onto the trousers' knee pocket.
- Fitted to the shirt (sleeves) and glove caches and to the trousers cache with its knee pocket.
- Rigging, rigid pieces skinned 100 % to one bone (`gear_common.rigid_bind`): cap, emblem, tier 2 and strobe to
  `upperarm01`; tier 3 and its elastic to `upperarm02`; elbow band, main plate and foam to `lowerarm01`; wrist
  band to `lowerarm02` (so the pronation twist carries it); elbow fin to `upperarm02`, pad to `lowerarm01`; knee
  cap to `lowerleg01`. Soft (weights from the body): the guard sleeves, the knee bases and straps. The brief asked
  for bone parenting; single-bone skinning is the same motion, survives `common.save_part`/`load_part` (which
  only restores Armature modifiers and plain parents) and exports to glTF as skinning.
- Colours: shells #7b7064, knee cap #6a6158, black #1d1c1b, emblem #a9b3bd, strobe #9fb0bf.

Renders opened: `armour_rest_{front,side,threequarter}.png`, `armour_hero_arm_R_pair.png`,
`armour_hero_arm_L_pair.png`, `armour_hero_legs_knees_pair.png`, `renders/round_01/gear_hero*.png`.

Check (`armour_check.json`):
- rest: no overlap with body or clothing; gear/gear only at designed joints (cap lip over tier 2 66-68, tier 3
  band edge on its elastic 22, knee base under its strap 60, elbow pad on the sleeve 14-16, strobe on tier 2 20);
- posed: the right guard's sleeve and plates cross the shirt at the inner elbow (sleeve 558 shirt triangles, body
  96) because the elbow folds 102 deg; the carbine's stock crosses the right guard (sleeve 113, main plate 85) but
  reaches only 0.5-0.7 mm into it; the stock is 15 mm inside the right arm's skin itself (pose, not armour);
  main and wrist plates overlap 30-38 under pronation.

Round 1 still-wrong list (done in round 2 except the knee height):

1. **The forearm guards are fat cones**: their radius follows the clothed forearm near the elbow, so the elbow
   end flares; the drawn guard is a straighter, segmented sleeve with a longitudinal rib and grooves.
2. **The pauldron cap is too small and too close in the hero frame**: the drawn cap stands out further and
   covers more of the shoulder top; tier 2 is a curved strip, not the drawn plate with a recess and vents.
3. **No details**: rim beads, rivets, slots, the knee caps' frame steps and slots, buckles, ladder-locks, the
   red tab, the X-star on the emblem.
4. **Knee pads sit higher than drawn**: the drawn thighs are short (CLAUDE.md, accepted), so the overlay misses.
5. **Right elbow fold**: soft sleeve and shirt cross at 102 deg; needs corrective weights or a split sleeve.

## 5. Round 2 (2026-11-14)

Brief: straight segmented forearm guards starting 25 mm lower that clear the right elbow's ~100 deg fold; a
larger pauldron cap on the outside of the shoulder, over (and clear of) the carrier's strap pads; the next
level of form (rims, straps and buckles, the knee caps' real shape).

- **Forearm guards** (`StraightSurf`, `GUARD`): per angle round the forearm, the shell's radius is a straight
  line along the forearm fitted to the clothed samples (shirt sleeve, glove cuff) and raised until nothing is
  outside it, per plate. Four plates (elbow band, upper, lower, wrist band) built from the wrist up, each with a
  flared lip that laps over the plate below (lifts 4-7 mm only over the last 10 mm; laying each whole plate
  over the next stacked 25 mm at the elbow, the first try). The elbow band now starts at d 57 (round 1: 32),
  spans 170 deg with its edge receding 18 mm at the sides; the sleeve starts at d 52 on the back of the forearm
  and d 92 on the flexor side and is weighted with the upper-arm bones folded into lowerarm01, so it moves with
  the forearm and does not fold into the elbow; the upper strap crosses the flexor side at d 100, below the fold.
  Upper plate and elbow band on lowerarm01, lower plate and wrist band on lowerarm02. Rib, grooves, rim beads,
  foam step, two straps with ladder-locks (`lib.gear_hardware.ladder_lock` 32 x 26).
- **Pauldron cap**: 150 / 122 wide, 104 deg tall (-54..+50) about a centre `CAP_UP` 1.3 x up + down the arm,
  turned back (`CAP_FWD` -0.25): the hero pose turns both upper arms in (the left about 40 deg), so posed the cap
  faces out, up and a little forward on the outside of each shoulder (posed centre L about (0.65, -0.65, 0.4),
  R (-0.75, -0.4, 0.5)). It is fitted over the shirt (arm and torso regions), the carrier's `Carrier.Strap.*`
  objects (2 mm, from `cache/parts/carrier.blend`, so armour now builds after the carrier: `assemble.py` DEPS got
  "carrier" for armour) and tier 2 (1.5 mm). Rolled rim bead, two dome rivets, emblem as before. A try with the
  cap on shoulder01 left it at the rest pose's abduction, standing off the adducted arm like a wing.
- **Tiers 2 and 3**: tier 2 moved 12 mm up (s 76-166) under the cap's lip, rim bead and the recessed panel; tier 3
  rim bead, mid groove and a silver cam buckle at its front end.
- **Knee pads**: an articulated cap: main lame (v -95..48) with a 20 mm dome over the patella, a 12 mm stepped
  frame with a rim bead, the centre panel 2 mm down and a centre ridge; an upper lame (v 36..95) lapping over it;
  a 7 mm padded base; the strap's ladder-lock and tan tail on the medial side; the red tab on the lateral edge.
- New shared helpers in `gear_common.py` (appended, nothing else changed): `hw_object` (a gear_hardware piece as
  a world-space object with a flat material), `tube`, `edge_profile` (the rim-bead thickness field),
  `smoothstep`.

Renders opened: `renders/armour/armour_hero_{arm_L,arm_R,legs_knees,soldier_full}_pair.png` (three builds),
`armour_rest_threequarter.png`; round 2 assembly `arm_R_compare`, `arm_L_compare`, `legs_knees_compare`,
`torso_vest_compare`, `soldier_full_compare`, `belt_hips_compare` and `_overlay`, `turnaround.png`.

What they show: the left forearm guard now lies on the drawn guard (overlay) as four straight shingled shells
with ribs; the right guard, seen end-on, reads as the drawn stacked rings. The caps sit on the outside of the
shoulders: the left cap with its emblem where the drawn one is, the right one as an outboard wedge, close to the
image's edge-on view. The knee caps show the two lames and the frame at close range but read as flat tan plates at
full frame; the right one faces out with the turned-out right leg.

Clashes (`renders/round_02/clashes.md`, hero pose of 19:01): body-armour none (round 1: 32.9 mm at the right
elbow); carrier-armour none (1.1); trousers-armour none (1.0). Left: Guard.R.Elbow 11.9 mm inside the shirt at
the right elbow (-366, 60, 1286), where the shirt itself is 18.7 mm inside the body (the shirt's elbow pinch);
Guard.R.Lower 10.9 mm into the carbine's stock (the pose: the stock lies inside the right forearm).

## 6. Still wrong, ranked for round 3

1. **The right elbow**: the shirt's sleeve collapses into the 107 deg fold and the elbow band sits under its
   bulge (11.9 mm). Needs the pose/body corrective at the elbow (or shirt weights); then recheck the band.
2. **The pauldron caps are smooth cups, not the drawn bent plate**: the drawn cap has a flat outer face, a sharp
   30 mm bend to a short top flange and a strap tab slot; ours follows the shoulder's rounded field. A
   developable (two-facet) surface would read better. The links (elastic straps) between cap and tier 2 are
   missing; the cap and tier 2 ride one bone, so a link can now be rigid too.
3. **Knee caps read flat at full frame**: the dome is lost in the pocket's own curve; the drawn cap is a
   hexagon with a strong forward bulge (30 mm) and a dark recessed centre. Slots, holes and the boss are missing.
   The right knee cap faces out with the turned-out right leg (pose); the knee pads sit higher than drawn (the
   accepted thigh length).
4. **Forearm guards**: the elbow band is a plain ring; the drawn band has a cam buckle and hook; the left guard's
   grey window and the stencils are missing; colour is uniform (the materials round).
5. **Tier 2's vents and window, the strobe's clip, the X-star on the emblem** are still missing.

## 7. For integration

- The carbine's stock lies inside the right forearm (Guard.R.Lower 10.9 mm, the skin and shirt more): the pose
  re-solve should take it out; the guard then needs about 12 mm of the skin clear.
- `armour.py` reads `cache/parts/carrier.blend` (strap pads) and so must build after the carrier; DEPS updated.
- Built on the base of 19:00 and hero_pose.json of 19:01; the pose agent's re-solve (pose.py of 20:18) was not
  yet in the assembly. If the right elbow opens to 90-100 deg the guard only gets easier; if the right thigh
  turns in, the belt's right rig theta must follow (belt.md).

## 8. Round 5 (2026-11-15): materials

`MATERIALS` in armour.py (swapped by `common.library_pass`):
- **`Polymer.Painted.Armour`** (new, `painted` builder in `mat_hard.py`) on the pauldrons, guard plates and
  bands (`Shell`) and the knee caps (`Knee`). Reading of the reference (it supersedes spec 16's
  Polymer.Tan.Painted, D8): FDE-moulded shells field-painted a dark grey, worn back to the tan on the rims, in
  chips, and on the knee caps' raised frames. The paint (#454648) carries ChatGPT's R004 worn-paint swatch (made
  seamless, box-projected at 150 mm, 60 %: scratches, tan specks, uneven cover) and a 35 mm mottle. The rims are
  found by a Bevel node (2.5 mm; knee 3.5 mm) against the TRUE normal, because the plates' bevelled,
  weighted-normal edges already round the shading normal and the library's MG.Mask.EdgeBevel (which compares with
  it) saw nothing there. Chips are a noise above a 1.5 % cover (knee 4 %) gathered in patches; the substrate is
  tan #7a705e, 0.08 mm lower, rougher. The knee caps' frames are a point attribute `paint_wear` written from the
  slab's own grid (`frame_wear()`: 1 within 9-12.5 mm of the outline), worn at 0.9, broken by a 12 mm noise. Dust
  from preset `armour.top` (0.5; knee 0.6), grime in the slots.
- **Emblem: `Decal.Emblem`** (new, `decal` builder): a brushed blue-grey anodised plate (F0 0.14-0.19) with
  ChatGPT's R003 mask thresholded (0.30-0.42) as a light grey dielectric mark on `UV.Decal`, a planar 0-1 UV from
  the plate's principal axes (`decal_uv()`: v up, u to the right seen from outside, never mirrored); the emblem
  kept at its aspect at 92 % of the plate's width, its point 12 % above the plate's.
- **Strobe: `Lens.Strobe.Polycarbonate`** (frosted, transmission 0.35). Sleeves, bases, straps:
  `Neoprene.Black`; foam `Foam.ClosedCell.Black`; rivets `Metal.Gunmetal`; the cam buckle a brighter gunmetal;
  the red tab `Polymer.Black.Smooth` recoloured #7a3f42; the strap tails `Webbing.Nylon.Coyote`.
- `wear_dust_scale` 1.0 left, 0.85 right.

Renders opened: `renders/round_05/arm_L_compare.png` (the emblem reads: chevron and X on the blue-grey plate),
`arm_R_compare.png`, `legs_knees_compare.png`, `torso_vest_compare.png`.

Still wrong (materials):
1. The drawn plates read lighter and greyer on their worn faces, with broad pale rims; ours are darker with fine
   specks and narrow rims (a rim is only as wide as the bevel radius).
2. The R004 tan specks and the dust drift read as a fine speckle at hero scale; the reference's wear is coarser.
3. The emblem's outer triangle paints a light outline inside the plate's rim; on the drawn plate only the X and
   chevron are light. A mask without the outline (a follow-up request) would fix it.
4. The strobe is a frosted box: no body, no clip.

## 9. Round 6 (2026-11-15): form fixes after the first whole-soldier critic round

Critic items (notes/critic/soldier_r5/tally.md): m7/m10 pauldrons as flat cards standing off over dark gaps;
m17/m25/m28 forearm guards as telescoping rings crossing the right elbow crease; m22 the left elbow pad missing and
the left guard short of the wrist; m33/m2/m29 knee pads as tall flat plates, the right one standing off the outer
knee and gaping at the top; m36/m44 chips and silver clips hovering off the elbows and bands. Evidence: the
`ref/zoom_armour_*` and `zoom_arm_*` crops and take 1's spec 12 §2-§3 (cap seat on a 6 mm foam pad at shirt + 0.2;
guard plates over sleeve + foam; knee cap forward bulge 30, frame 12 with slots).

**Causes of the floating bits.**
- The elbow "chips" (m36) were round 1's lateral elbow fin and pad, rigid boxes seated 3 mm off the sleeve on two
  different bones: they hovered at every elbow angle. Replaced by a real elbow pad (below).
- The silver clips (m44) were the bicep bands' cam buckles, 3-4 mm off the band. Now a flat gunmetal ladder-lock
  (30 x 24 x 2.6) lying on the band's end, the elastic through it.
- The knee caps were rigid on `lowerleg01`: wherever the knee bent or the shin twisted against the thigh (the hero
  pose turns the right leg out), the cap swung off the trousers' knee pocket, and the separate upper lame flared off
  the thigh (the "empty scoop"). Now one cap, **mounted on the skin at the kneecap** (`gear_common.mount_bind` on
  Body.Mesh), so it seats on the kneecap whatever the leg's turn.

**What changed.**
- **Pauldrons**: the cap's pad 12 -> 7 mm, filled by a 6 mm foam liner (`Tier1.Foam`); its top flange stops at -40 deg
  (was -54: it reached over the carrier's strap pad and lifted the whole cap); the field smoothed 4 times (was 10:
  that flattened the cup into a plank); a 25 mm webbing link from the cap's top edge up over the strap pad
  (`Tier1.Link`). Tier 2: pad 6 -> 4.5 over a 4 mm foam liner, arc 118 -> 140 mm (wraps the deltoid), and a 20 mm
  elastic strap round the inner arm (`Tier2.Strap`).
- **Forearm guards, a gauntlet**: two plates instead of four rings: a long shaped main shell d 96-214 over the outer
  160 deg of the forearm, its proximal edge receding 30 mm at the sides (a rounded tongue toward the elbow), rib
  and grooves; a wrist plate d 204-258 (150 deg) under its lip down to the glove cuff; the sleeve 4 mm (was 3),
  from d 84 (124 on the flexor side), so nothing lies above d 84 and nothing crosses the elbow crease; straps at
  d 122 and 240. Plates, foam and ladder-locks mounted on the forearm's skin at their centres (they follow its
  twist).
- **Elbow pads, both arms** (the reference has one on the left, m22): a domed cap 70 x 80 (3 mm wall, rim bead,
  recessed centre) on a 4 mm neoprene base, centred on the point of the elbow a little to the outside, with
  18 mm straps round the upper arm 52 mm above the joint (on the flexed right arm only round the back and sides,
  its ends in the fold) and round the forearm 74 mm below it. Cap and base are
  soft-bound (per-vertex weights): mounted as one piece the first try rotated with half the right elbow's 107 deg
  fold and stood off it at both ends.
- **Knee pads**: a faceted dome 150 x 164 (was 160 x 190 in two lames): planar facets (sides, top, bottom) rising
  22 mm to a flat central plate, the 12 mm frame with its rim bead, the centre panel 2 mm down with the ridge, three
  18 x 5 slots a side in the frame; the padded base follows the dome (the foam a hard cap sits on), so the cap lies
  on it; the red tab lies on the lateral facet; the ladder-lock lies on the strap and is mounted on it.

Materials: new objects use existing slots (foam liners `Armour.Mat.Foam`, link and straps `Armour.Mat.Black`, the
ladder-lock `Armour.Mat.Metal`, the elbow cap `Armour.Mat.Shell`); `Armour.Mat.Silver` is now unused. **MATERIALS
table not edited.**

**Renders opened** (renders/round_06/): `arm_R_compare`, `arm_L_compare`, `arm_R/L_parts`, `legs_knees_compare`,
`hands_rifle_cycles`, `soldier_full_compare`, `turnaround`. What they show, honestly:
- The pauldron caps now hug the deltoid as curved cups over their foam (no dark gap), the left with its emblem; the
  mid plates wrap the arm; the bicep bands carry a dark ladder-lock instead of the silver block.
- The left forearm guard runs from below the elbow to the glove cuff as a long shell with a rounded tongue toward
  the elbow and a wrist plate under its lip; the elbow pad shows as a dark oval cap on the outside of the elbow,
  edge-on, close to the drawn one.
- The right forearm guard, seen nearly end-on, still reads as a broad cuff in two stacked segments: two plates are
  better than four rings, but from this camera any shell round the forearm shows its two edges.
- The knee caps read as faceted domed caps with a central plate, the right one seated on the knee and facing his
  right with the turned-out leg (m16, the pose's). They still look a little pillow-like (rounded dome, soft facets).
- The arms carry many bands (tier 2 strap, tier 3 band, the elbow straps): busy in the parts colours, nearly
  invisible black on black in Cycles.

**Stand-off check** (`renders/round_06/standoff.md`): no armour object flagged (round 5: both pauldron caps and mid
plates, both knee caps, the left knee lame and both elbow pads).

**Clashes** (`renders/round_06/clashes.md`): `Guard.R.Wrist.Foam` 5 mm into the right glove's cuff shell and 3 mm into
the shirt (the wrist plate laps over the cuff and its foam lies inside the cuff shell; hidden); the carbine's stock
0.7 mm into the right guard's sleeve. The first try's full elbow straps went 13-15 mm into the shirt at the flexed
right elbow; the right upper strap now leaves out the crease (its ends lie in the fold).

## 10. Still wrong, ranked for round 7

1. **The right forearm guard from the hero camera** still reads as a cuff of rings; a more sculpted main shell
   (a raised spine, a flared lower edge, an asymmetric outline) and a single strap would help more than plate count.
2. **Knee caps**: facets too soft (the softmin blend, k 0.05) and the dome too round; the drawn cap has crisp
   bevelled facets, slots and a D-slot, and a darker pitted centre. Size 150 x 164 against take 1's measured
   160 x 190 (the critics read the old 190 as too tall; revisit once the pose turns the right leg in).
3. **Bands on the arms**: the tier 2 strap and the elbow straps add rings; consider black elastic hidden under the
   plates and keep the bicep band as the only visible ring.
4. The elbow pad is soft-bound: it follows the skin, so the cap bends a little over the flexed right elbow.
5. Tier 2's vents, the strobe's clip and the emblem's outer outline are as round 5 left them.

## 11. Round 8 (2026-11-15): the look (critics m9, m49, m50, m12, m23, m52, m34)

**Painted steel, blue-grey, semi-gloss, worn grey at the edges** (`Polymer.Painted.Armour`, LIB_VERSION 16.4):
- Paint #454648 -> #313336, roughness 0.58 -> 0.44 (semi-gloss: below §3.1's paint band on purpose, the drawn
  plates carry a clear key highlight), the mottle grey (#3d3f42, was tan #5a564c). With the evaluation light
  corrected (scene.py: key 5800 K) the shells' hue is neutral grey; they read blue-grey on the cool side, as drawn.
- **Where the paint is gone, bare steel** (`substrate.f0` (0.50, 0.51, 0.53), metallic, roughness 0.30, a 35 %
  grey primer ring #6c6e70 between paint and metal): the worn rims catch the key brightly instead of going tan.
- **The speckle (m12, m23, m52) is gone from the faces.** It had three sources: R004's tan specks (R004 is replaced by
  **R005**, a worn blue-grey paint over steel with fine light scratches and no tan, requested and delivered this
  round, made seamless, 60 % strength, 30 % saturation, scratches clipped at 1.3 x the mean), the dust's drift map box-projected over every open
  face (now amount 0.3, off the open faces, into the recesses: open 0.15, shelter 1.4 over 10 mm, 60 mm patches),
  and the chips' noise. Chips are now **where paint chips: within 4 mm of an edge** (the part's own edge distance
  along its surface, the point attribute `edge_near`, `materials.edge_distance()`: boundary edges and edges whose
  faces meet at more than 30 deg), 7 % cover there, 0.3 % on the faces, always gathered in 40 mm patches. A Bevel
  node cannot find that band on these shells: wider than half the 3 mm thickness it reaches the inner face and
  marked the whole plate (a first try, round 8, put chips everywhere). The rims are the Bevel mask at 1.2 mm
  plus a 3 mm band of `edge_near`, broken by a noise.
- **Rubbing** where something else lies on the shell (`rub`: occlusion by other objects within 12 mm, AO over all
  objects less AO over the plate alone), 35 %.
- The knee caps keep a tan moulding under the paint (the drawn caps' frames are worn tan): `Armour.Mat.Knee`
  overrides `substrate__f0` None, #7a705e; chips 1 % / 10 % near the edges; dust 0.45.

**Emblem (m34)**: the plate is a **58 x 70 rounded square, corners r 10** (`EMBLEM_W/H/R`; it was a 50 x 95 shield
tapering to a point), and the decal prints **only R003's inner mark** (the X under the chevron):
`gen/R003/emblem_mask_inner.png`, made by `scripts/tools/emblem_inner.py` (R003's light pixels inside the
triangle outline's inner edge, polygon shrunk 5 px, plus the chevron), GEN_TEXTURES `R003.emblem_inner`; the mark
44 mm wide (76 % of the plate), centred (`Decal.Emblem` mask box (0.2046, 0.2612, 0.7934, 0.9718)). The plate's
height is laid out on its own radius (r_cap + pad + shell + 1.4 mm; on r_cap the first rebuild made it 80 mm tall):
built 56.5 x 68.4 (`emblem_decal_uv`). Seen in round 8 (`renders/round_08/arm_L_cycles.png`, zoomed): a light
blue-grey rounded-square plate with the X under the chevron, no outline; at hero scale the mark reads as a small
star-like X.

Look-loop renders opened (`renders/look/M1`..`M6`): `sheet_arm_L_graded`, `sheet_torso_vest_graded`,
`sheet_legs_knees_graded`, the diagnostics `renders/look/scratch/diag*.png`.

Still wrong: the forearm guards' many grooves give many edges, so their wear is still busier than the drawing's;
the drawn plates' broad pale worn faces (light blue-grey on the left pauldron) are not modelled; the knee caps'
centres lack the drawn pitting.

## 12. Round 9 (2026-11-15): colour by measurement, the right cap, the elbow, the knees, the guards

Critics r8: m6 / m12 (black with a uniform white salt speckle; the reference reads worn tan/olive with blue-grey faces),
m2 (the right pauldron a fin), m5 (a thin disc edge-on off the left elbow), m31 (spikes on the right shoulder top),
m3 (knee pads soft black pillows), m13 / m25 (the right forearm guard a short cuff at the elbow).

**Colour, decided by measuring the reference** (medians over plate faces in `ref/zoom_armour_*`, sRGB 8-bit):

| Crop region | Median | r/g | b/g |
|---|---|---|---|
| right forearm guard, main plate (key-lit) | #a99687 | 1.13 | 0.90 |
| left forearm guard, upper plate | #89786b | 1.14 | 0.89 |
| right knee cap, frame (top) / centre plate | #877665 / #4d443d | 1.14 / 1.13 | 0.86 / 0.90 |
| right knee cap, upper plate | #847973 | 1.09 | 0.95 |
| left tier 2, face (cool-lit) / its rim | #758598 / #494341 | 0.88 / 1.09 | 1.14 / 0.97 |
| left pauldron face (cool-lit) | #595d68 | 0.96 | 1.12 |

So the plates are a mid-value worn tan-grey (take 1's spec 12 §2: lit right cap #90877c, paint #837163, D1 "one colour,
the left's blue-grey is the cool light"); only faces turned to the cool light read blue-grey, and their rims read tan.
Round 8's dark blue-grey paint over bright steel (#313336, steel F0 0.5) was the wrong reading. Now (`ARMOUR_TAN`,
overrides in MATERIALS; the recipe in the catalogue is unchanged): paint #6a6862, roughness 0.36, a 45 mm mottle toward
#4d4b45 at 0.5, R005 at 0.25 and 20 % saturation; worn to a paler matte of its own tan (substrate #948a78, dielectric,
roughness 0.70; no bare metal, no primer); dust 0.2, rub 0.15, grime 0.9. Knee caps: centre #605b52 (R005 at 0.5 for
texture), the raised frame worn to #9a8a70, no rub. In the look loop (round 8's assembly, 24 spp, graded) the armour's
median ratio is 0.97 (round 8 0.93) and r/g, b/g 1.24, 0.79 against the reference's 1.17, 0.91 (round 8: 1.03, 1.06):
the value and the warm side now agree, the hue is still a little too yellow-saturated, and the blue-grey on the cool
side is weaker than drawn (cool side r/g 1.26 against 1.12).

**The speckle's real cause (m12), fixed in `lib/mat_hard.py` `build_painted`**: `K.cover_threshold()` returns a
threshold on the RAW noise Fac (centred 0.5, its spread from NOISE_BAND), but the chips compared it with `_noise01()`, the
same noise remapped from that band to 0-1. So a stated 0.3 % face cover drew about 6 % and the 7 % edge cover about 30 %,
and even cover 0 drew spots (found by elimination in the look loop: edge, dust, frame and rub each set to 0 left the
spots; chips are now compared raw). This affects only the painted builder (the armour shells and the carbine's FDE).
With it fixed: chips 0 on the faces, 1.5 % within 4 mm of an edge (shell), none on the knee caps.

**Form.**
- **Right pauldron (m2, m31)**: `CAP_FWD` per side, R +0.30 (was -0.25 both): the cap is turned forward at rest, so in
  the hero pose it caps the front and top of the deltoid and faces the camera instead of standing edge-on outboard like a
  fin. The left is unchanged. **The webbing link** from the cap's top edge over the strap pad (`Tier1.Link`) is removed:
  in the clay it rose off the right shoulder top as the critics' stray spikes.
- **Elbow pads (m5)**: 76 x 88 (70 x 80), the cap and base **domed 13 mm** over the point of the elbow (`e_dome`, (1 -
  r^2)^0.7), the base built on the skin with the dome as its thickness (foam fills it, no void): a cup about 20 mm deep,
  not a disc.
- **Knee caps (m3)**: a taller shield 156 x 184 (150 x 164), narrowing in steps to a 80 mm bottom edge (octagon lo 40 /
  44, hi 52 / 22); crisper facets (softmin k 0.02, was 0.05) rising 26 mm (22); the frame stands 3.2 mm over the
  recessed centre (2.0), cap wall 5.0 (3.5); the sides lifted (u / hw)^2 x 16 mm off the knee pocket (`KNEE_FLAT`) so the
  cap is a flatter shell instead of a tube wrapping the knee, the base built on the pocket with that lift as its
  thickness (no gap), its margin 7 mm (12); centre 12 mm below the joint (8).
- **Forearm guards (m13, m25)**: the arcs widened, left main / wrist 210 / 200 deg (160 / 150), right 180 / 190 (210
  put the right main shell 9.9 mm into the carbine's stock, which lies along the right forearm); with the 30 mm glove
  cuffs (gloves.md §12) the guards reach the glove. d ranges unchanged (main 96-214, wrist 204-258).

**Renders opened**: `renders/armour/armour_hero_legs_knees_pair.png` (solid view), the look loop's
`renders/look/hk1`..`hk7` (`sheet_arm_L_graded`, `sheet_arm_R_graded`, `sheet_legs_knees_graded`, and the elimination
tests `hk4`-`hk6`), and in-memory hero crops in Cycles (scratch, not a round): `torso_vest`, `arm_R`, `arm_L`,
`legs_knees`. What they show, honestly:
- The armour now reads worn tan-grey with thin paler worn rims and no speckle; next to the reference it is too clean,
  flat and slightly olive (the drawn plates carry strong highlights, dark grime, blue-grey faces on the cool side).
- The right pauldron caps the shoulder's front as a curved shell facing the camera: no fin. A small jagged notch shows
  at its lower front corner in the torso crop.
- The left elbow pad is a thick domed cap on the outer elbow.
- The knee caps are flatter shields with a visible tan frame along the bottom and corners; the centre plate's step is
  faint at hero distance, and they still read smoother and rounder than the drawn faceted caps.
- The right forearm guard, seen nearly end-on, still reads as a broad cuff near the elbow: the guard does reach the
  wrist, but the hero pose foreshortens the forearm (the drawn forearm is more side-on). A pose item, not the guard's.

- The right tier 2's elastic strap is left out (in the pose it went 12 mm into the body at the armpit with the round-9
  clothing; one ring fewer on the arm). The left one stays.

Stand-off and clashes (in-memory assembly of the current caches, the other agent's round-9 clothing of 18:22-18:24, not a
round): stand-off flags `Guard.R.Wrist.Foam` 8.9 mm (the foam under the wrist plate's lip), `Kneepad.L.LadderLock` 6.4;
round 8's armour flags were none, and no cap, plate or pad is flagged now. Clashes: body-armour none (round 8: 4 vertices,
1.5 mm); armour in the shirt 418 vertices, 6.7 mm (round 8: 217, 4.1; the wrist foams and the right elbow's upper strap
under the round-9 sleeves); armour-carbine 95 / 107 vertices, 4.0 / 1.9 mm (round 8: 22 / 73, 3.9 / 1.8; the right main
shell at the butt pad); gloves-armour 20, 0.9 mm; trousers-armour 11, 0.6 mm.

### Still wrong, for round 10
1. The look: too clean and flat beside the drawn plates (grime in recesses, broad pale worn faces, the blue-grey cool
   faces); r/g 1.24 against 1.17.
2. Knee caps: the facets and the stepped centre plate read weakly at hero distance; no D-slot or boss.
3. The right forearm guard from the hero camera (pose foreshortening).
4. The right cap's lower front corner notch; the bands on the upper arm (tier 2 strap, elbow straps) still add rings.

## 13. Round 10 (2026-11-15): the broken strap, the look by texture, a long arm plate, two-plate guards, smaller caps

Critics r9 (`notes/critic/soldier_r9/tally.md`, `G1_compare.md`): G1 D1 (blocking: the right elbow pad's upper strap in
floating pieces), m2 / m25 / m45 / m48 (pale clean plastic), m8 / m20 (the pale upper-arm bands, the brightest marks on
the figure, standing proud), m12 / m16 / m17 / m31 / m35 / m39 / D7 (pauldrons: ragged edges, the right one high and flat,
the left wants a dome and a second outer-arm plate), m4 / m13 / m15 / m27 / D5 / D6 (guards: a cone with wrist rings, a
flared drum), m14 / m25 / m37 / D4 / D21 (knee caps oversized, boxy, glossy).

**D1, the strap in pieces: why.** The straps are rings fitted to the REST sleeve (`LimbSurf`, 0.6 mm over it) and bound by
the body's weights. The round-9 sleeve has 27-29 mm of ease and simulated folds and deforms by its own weights, so in the
hero pose its folds above the flexed right elbow came up through the strap in patches (clash test: `ElbowPad.R.Strap.Up`
52 vertices, 5.4 mm inside the shirt). **Fix: `posed_clear()`** (armour.py). In the hero pose each strap's inner/outer
vertex pairs are tested against the posed sleeve's outer face (for the upper-arm strap also the posed tier-2 plate); where
the inner face is less than 0.8 mm outside, the pair is pushed out at rest along its own thickness by the shortfall, spread
to its neighbours, at most 6 mm a vertex. A vertex needing more than 12 mm on the first pass lies in the elbow's crease
(where the right strap's ends lie by design) and is left. Pushed (mm, final build): right elbow straps 6.0 / 6.0 (the cap),
left 2.5; upper-arm straps 2.6 / 6.0. After mounting it also clears the guard shells: `Guard.L.Lower` and its foam 6.0 (the
left sleeve bunches at the wrist), `Guard.R.Lower` 1.4. In clay (`zoom_elbowR_side`, scratch) the right strap is one
continuous band.

**The look (m2 and the rest): measured, then by texture.** `look_stats.py` over the whole armour mask (graded; crops
torso_vest, arm_R, arm_L, legs_knees, boots_feet) gave a median ratio (reference / render) of 0.35 for round 9 (render
#6a645e, Y 0.131, against the reference's #403c3a, Y 0.046); see the final numbers below. That mask misleads for the plates:
it holds the black sleeves and straps too, and the drawn arms lie a little elsewhere, so under our mask the reference is
largely dark shirt. A shell-only mask (scratch `shellmask.py` / `shellstats.py`: the objects carrying Armour.Mat.Shell or
.Knee, graded render, eroded 2 px) gives the plates' own value, against §12's measured reference plates:

| Crop | Round 9 plates, Y median (p10-p90) | Round 10 | Reference plates (§12) |
|---|---|---|---|
| arm_L | 0.210 (0.023-0.345) | 0.178 (0.021-0.275) | 0.198 / 0.228 / 0.110 (guard, tier 2, pauldron) |
| arm_R | 0.240 (0.049-0.424) | 0.216 (0.057-0.358) | 0.320 (lit guard) |
| legs_knees | 0.050 (0.019-0.159) | 0.071 (0.026-0.185) | 0.190 frame, 0.060 centre, 0.198 upper plate |
| torso_vest | 0.225 (0.031-0.382) | 0.197 (0.030-0.328) | |

So the round-9 plates were not too pale in value; their fault was uniformity: no texture-scale contrast, a glossy sheen,
thin bright rims. A darker paint was tried first (`renders/look/r10_m1`, albedo #4f4c46): it matched the whole-mask median
better (ratio 0.69) but put the plates at Y 0.12-0.14, near black beside the drawn mid-tone plates; rejected. Now
(`ARMOUR_TAN`): paint #6a655c, roughness 0.50 (0.36), a fine grime mottle (14 mm, toward #2e2b27 at 0.65), R005's scratches
at 0.9 on a 90 mm tile with the bright ones up to 2 x, worn rims over 4 mm to a tan-gold #b09c7c, chips within 4 mm of the
edges at 5 % (0.4 % on the faces), grime 1.4 in the recesses. Knee caps (`Armour.Mat.Knee`): matte (0.62), the centre
#746a5e grimed, the frame worn to #a08a68 and broken (0.35).

**Upper arm (m8, m20, m31).** Tier 2 is a long outer-arm plate, s 78-228 x 112 mm with chamfered lower corners and two vent
slots below the strap; its recessed panel is gone (the panel's worn rim drew a pale outline on the plate, "the pale square
patch"; ramped over 5 mm it still did). The
pale moulded bicep band (tier 3) is gone: a 38 mm coyote webbing strap (`Pauldron.*.Tier3.Strap`, `Armour.Mat.Band`,
Webbing.Nylon.Coyote at #3d3329) runs round the arm 0.4 mm over the sleeve at s 148-186, across the plate's lower middle as
drawn, lifted over the plate where it crosses it, soft-bound, with a flat 44 x 26 ladder-lock in front of the plate, moved with its strap's push and mounted
on the strap (left on the skin it went 2.8-3.2 mm into the posed sleeve); the right strap leaves out the medial 100 deg
(a full ring went 2.1 mm into the torso at the armpit, as round 9's tier-2 strap did). Round 6's
elastic strap round mid tier 2 is gone (one ring fewer).

**Pauldrons (m12, m16, m17, m31, m35, m39, D7).** The ragged top edges were not geometry: in clay (round 9's `zoom_paulL`,
`zoom_paulR`) the edges are clean. In Cycles the thin bright worn band along them, broken by its noise, read as torn card; the
broader, softer rim (4 mm, noise 0.3) replaces it. The caps are domed (`CAP_DOME` 9 mm at the centre over the fitted shoulder,
0 at the outline; `CAP_SMOOTH` 4 -> 10, the dome carrying the curvature), and rays that start inside the arm are dropped. The
right cap sits lower on the outer deltoid (`CAP_UP` R 1.3 -> 1.0, `CAP_FWD` R 0.30 -> 0.12). A cubic polynomial fit of the cap
(tried first, for smooth edges) had to be raised 8-32 mm to clear the samples and stood off; dropped.

**Forearm guards (m4, m13, m15, m27, D5, D6).** Two shingled dorsal shells instead of a main shell and a wrist plate: Main d
96-186 (176 deg, right 172), Lower d 178-256 (160 deg) reaching the glove cuff; a three-plate version (tried) read as rings.
`StraightSurf(hug=True)`: per angle the line is the upper hull of the clothed samples over the middle of its range (the
least-area line above every sample), so a plate tapers with the forearm instead of keeping the least-squares slope raised
over its fattest sample (the "air round the glove cuff"). Padding 9 -> 6.5 mm (sleeve 4 -> 2.5, foam 4 -> 3). Straps at d 128
and 222. Grooves 1.2 -> 0.8 mm with soft walls (they drew pale worn flutes).

**Knee caps (m14, m25, m37, D4, D21).** 156 x 184 -> 132 x 176 (`KNEE_HW` 66, `KNEE_HH` 88, octagon lo (32, 40), hi (44, 20));
facets rising 18 mm (26), crisper (k 0.012); a 7 mm patella dome on the central plate (`KNEE_PATELLA`); side lift 16 -> 8;
base 6 mm, margin 6. The knee ladder-locks sat in the gap past their strap's end ("floats" in the stand-off test since round
9); now on the strap's end (`thl = -(th0 + 0.42)`).

**Numbers, final build** (scratch in-memory assembly of the final caches with the other agent's carrier of 21:44, not a
round; round 9's figures in brackets, same method on round 9's caches):
- Whole armour mask (`look_stats.py`, graded, crops torso_vest, arm_R, arm_L, legs_knees, boots_feet; `renders/look/r10_base`
  -> `r10_final`): median ratio 0.35 -> 0.42 (render #6a645e -> #685c53 against #403c3a); Y p90 0.347 -> 0.302 (reference
  0.244); p10 0.010 -> 0.010 (0.006); r/g, b/g 1.13, 0.88 -> 1.29, 0.81 against 1.10, 0.94. The shell-only figures are in the
  table above; the plates' hue is r/g 1.11-1.24, b/g 0.81-0.88 against the reference plates' 1.09-1.14 / 0.86-0.95: a little
  warm, the left side's cool blue-grey weaker than drawn.
- Clashes: armour in shirt 66 vertices, 2.6 mm (418, 6.7; the deepest now `Pauldron.R.Tier2.Foam`, hidden under its plate);
  shirt in armour 31, 1.7 (42, 1.7); armour in carbine 47, 3.4 (95, 4.0); carbine in armour 72, 1.2 (107, 1.9); gloves in
  armour 20, 0.9 (20, 0.9); armour in body none (none); trousers in armour none (11, 0.6).
- Stand-off: `Guard.R.Lower.Foam` 10.5 mm, the foam under the main shell's lapping lip (round 9's `Guard.R.Wrist.Foam` 8.9,
  the same design); `Kneepad.L.LadderLock` (6.4 in round 9) no longer flagged; nothing else.

**Renders opened**: clay zooms in the hero pose from scratch in-memory assemblies (round 9's caches and each build of this
round): `zoom_elbowR_side`, `zoom_paulL`, `zoom_paulR`, `zoom_armL`, `zoom_knees`, `turn_side_R` (G1's D1 box cropped:
`d1_after.png`), `turn_front`; Cycles look-loop sheets (graded) `renders/look/r10_base`, `r10_m1`, `r10_m2`, `r10_m3`, `r10_d1`,
`r10_final`, `r10_final2`: `sheet_arm_L`, `sheet_arm_R`, `sheet_legs_knees`, `sheet_torso_vest`. What they show: the right
elbow's upper strap is one band; the left upper arm reads as the drawn stack (domed cap with emblem, long plate with the strobe,
a dark strap across it); the plates carry grime, scratches and tan worn rims instead of an even pale grey; the knee caps are
smaller matte shields with a tan frame; the forearm guards are two tapered shells.

### Still wrong, for round 11
1. The right forearm guard from the hero camera still reads as a broad cuff (seen end-on: the pose's foreshortening, §12).
2. The plates are a little warm and the left side's cool blue-grey is weak; the grime reads as soft blotches, not the drawn
   streaks and scuffs (a directional grime or scratch map would help); worn rims are uniform round every edge.
3. The knee caps sit higher than the drawn ones (the accepted thigh length) and their sides are smooth; no D-slot or boss.
4. The right pauldron shows a shallow crease where its field crosses the tier-2 plate's top edge (the cap's field takes the
   plate as a step).
5. `Guard.R.Lower.Foam` stands off 10.5 mm under the main shell's lip (hidden; designed). The right elbow pad's straps were
   pushed the full 6 mm cap in places; the lower one shows as a thin arc in the crease from the side.

## 14. Round 10b (2026-11-16): the grime regression, rolled rims, a compact right cap, hex knee plates

Critics r10 (`notes/critic/soldier_r10/tally.md`, `G1_compare.md`): m11 / m13 / D3 (the round-10 grime: big, soft, pale
camouflage blotches, "stone", the same noise on every plate; also our own look at the hero frame), m45 (cut card: uniform
thickness, sharp corners), m6 / m7 / D7 (the right pauldron a long flat slab above the shoulder line, standing off the
deltoid), m29 / m27 (the left one flat cards; the emblem a pale star), m4 / m22 / D2 (knee caps flat slabs, puffy cushions or
deep bowls with pale faces), m9 / m12 / m31 / D10 (forearm guards: short bands, or flared tubes with gaps at the rim; the left
one high), m36 (the elbow pad a tiny puck).

**The look.** The blotches were the round-10 mottle (14 mm noise toward #2e2b27 at 0.65) and R005's soft clouds at 0.9 (R005
carries low-frequency light clouds under its fine scratches, `renders/look/scratch/r005.png`). Now (`ARMOUR_TAN`): paint
#666460 (cooler; was #6a655c), mottle 0.10 at 60 mm, R005 at 0.65 on its catalogue tile of 150 mm (70 and 90 both fail lint
L6), roughness span 0.10 (0.20); the worn rim 1.8 mm, broken by its noise at 0.95, at amount 0.55 (the rolled rims below made
the Bevel mask fire along every outline, a continuous tan line); chips only within 3.5 mm of an edge (22 % there, 0 on the
faces), rub 0.35, grime 1.6 / cavity 1.6, and two library additions (below): `object_jitter` 1.0 (each plate in its own
turned, scaled and shifted texture space) and `low_grime` 0.9 (grime along each plate's lower edges, 10 mm band). Knee face
#524f4b (was #746a5e), no mottle, the frame worn tan as before (break 0.25).

**Library (additive, defaults keep the old behaviour; LIB_VERSION unchanged):** `lib/mat_hard.py build_painted`:
`rec["object_jitter"]` (0 = the plain object coordinates; else Object Info Random drives a rotation, a +-25 % scale and an
offset of the coordinates every noise and box projection reads; the mottle, chip-patch, rub and frame noises now take that
coordinate explicitly, identical when it is 0); `rec["low_grime"]` {amount 0 = off, hex, band_mm, below, above, noise_mm}:
the paint darkened toward `hex` within band_mm of an edge where the rest mesh's Generated z is low. `lib/mat_catalogue.py
POLYMER_PAINTED_ARMOUR`: the two keys added at 0 (overrides refuse unknown keys).

**Plates only** (the shell and knee materials under a material mask, Workbench flat, eroded 2 px; graded Cycles at 32 spp from
an in-memory assembly of the current caches, scratch `asm_look.py` / `matstats.py`, not a round; Y median (p10-p90), r/g / b/g):

| Crop | Round 10 (this session's baseline) | Round 10b | Reference plates (section 12) |
|---|---|---|---|
| arm_L | 0.171 (0.021-0.278), 1.14 / 0.87 | 0.196 (0.027-0.279), 1.07 / 0.93 | 0.198 / 0.228 / 0.110; 0.88-1.14 / 0.89-1.14 |
| arm_R | 0.212 (0.048-0.348), 1.24 / 0.81 | 0.241 (0.056-0.339), 1.17 / 0.89 | 0.320 (lit guard); 1.13 / 0.90 |
| torso_vest | 0.191 (0.028-0.323), 1.19 / 0.85 | 0.219 (0.034-0.303), 1.10 / 0.90 | |
| legs_knees | 0.071 (0.023-0.197), 1.40 / 0.75 | 0.047 (0.016-0.162), 1.28 / 0.85 | 0.190 frame, 0.060 centre; 1.13-1.14 / 0.86-0.90 |

Whole armour mask (`look_stats.py`, graded): median ratio 0.45 -> 0.51 (render #655a52 -> #5e5753 against #423f3c); r/g, b/g
1.27, 0.82 -> 1.17, 0.91 against 1.13 / 1.10, 0.94 / 0.91. The hue is now inside the reference plates' range; the arm plates'
value stays at the drawn mid tone (a darker paint, #5e5d5a, `renders/look/r10b_vB`, put arm_L at 0.175; not taken).

**Form.**
- **Rolled rims** (m45): `rolled()` replaces the flat edge bead on every shell (cap, tier 2, guards, elbow cap, knee cap): the
  wall thins to 0.65 x at the very edge and swells 1.3-1.5 mm in a half sine over the 4-5 mm inside it. Corners rounded
  (`round_corner_hw`): cap 16 above / 24 below (were 45-degree chamfers), tier 2 16 below / 8 above.
- **Right pauldron** (m6, m7, D7): `CAP_W` R 126 / 106 (150 / 122), `CAP_Q` R -30..38 deg (-40..50; about 110 mm, was 145),
  `CAP_UP` R 1.0 -> 0.85, `CAP_DOME` R 15 (9). **Left** (m29): dome 13 (9); the emblem plate 2.2 mm thick (1.0), decal UV
  63.9 x 75.0. **Emblem** (m27): `Decal.Emblem` f0 (0.045, 0.055, 0.072), rough 0.55 (was the light anodised 0.14-0.19), a
  dark steel-blue panel under the light mark.
- **Knee caps** (m4, m22, D2): 124 x 164 (132 x 176), facets rising 15 mm (18), the face 1.2 mm under the frame (3: the
  "bowl"), no patella dome (7: the "cushion"), and a raised hexagonal centre plate (`KNEE_HEX`: 48 wide, 68 point to point,
  5 mm proud over 8 mm chamfered flanks) in place of the centre ridge.
- **Forearm guards** (m9, m12, m31, D10): narrower dorsal shells, Main d 92-182 at 160 deg (R 158; was 96-186 at 176 / 172),
  Lower d 174-264 at 150 deg (178-256 at 160) onto the 30 mm glove cuff, the main shell's lap over the lower one ramped over
  18 mm (10; lift 5.7 mm).
- **Elbow pads** (m36): 94 x 100 (76 x 88), dome 8 (13), base 3 (4), straps at 56 / 78 mm (52 / 74).

**Clashes and stand-off** (`clash_report` / `standoff_report` on the in-memory assembly; baseline -> 10b): armour in carbine
49 v / 3.4 mm -> 22 / 3.4 (`Guard.R.Sleeve` at the stock); carbine in armour 72 / 1.1 (same); armour in shirt 76 / 1.9 -> 66 /
2.1 (`Guard.L.Lower.Foam` at the bunched left cuff); shirt in armour 25 / 1.7 -> 30 / 1.7; gloves in armour 20 / 0.9 (same);
armour in trousers none -> 6 / 0.5 (`Kneepad.R.LadderLock` on the knee pocket); armour in body none. posed_clear pushes:
upper-arm straps 1.7 / 4.7, right elbow strap 6.0 (the cap), the left guard's lower shell and foam 6.0 (the cap). Stand-off:
only `Guard.R.Lower.Foam` 10.7 mm (10.5; designed, under the main shell's lip). Lint errors 0.

**Renders opened**: `renders/look/r10b_base/sheet_*_graded.png` (before), `renders/look/r10b_vA/pair_*.png`,
`r10b_vC/pair_arm_R.png`, `renders/look/r10b_final/sheet_{arm_R,arm_L,torso_vest,legs_knees}_graded.png`, clay zooms
`renders/look/r10b_zoom/armour_sheet.png` (`paulR`, `paulL`, `kneeR`, `kneeL`, `armL`). What they show: the blotches are gone;
the plates are one even blue-grey paint with broken tan rims; the right cap is a smaller domed shell cupping the front of the
deltoid and no longer rises past the shoulder line in `torso_vest`; the emblem is a dark panel with a light mark; the knee caps
have a dark face inside the tan frame and a raised hex plate; the elbow pad wraps the point of the elbow.

### Still wrong, for round 11
1. **Too clean now.** The drawn plates carry dense fine scratches, scuffs and dark grime over the faces; ours read as clean
   painted grey with tan rims. R005's scratches barely read at hero distance. A scratch and scuff map made for this
   (directional, denser near edges and contact points) is the next step, not more noise.
2. The emblem's mark reads as an arrow or chevron at hero scale, not the drawn crossed X (R003's inner mark).
3. Forearm guards: from the hero camera they still read as two bands, the right one end-on (the pose's foreshortening,
   section 12), and a strip of sleeve shows between the left guard and the glove (its lower shell is pushed out the full 6 mm
   by the bunched sleeve). Segmenting the main shell waits on the pose.
4. Knee caps: the hex plate reads, but the facets are smooth, with no slots, bolts or pitting; the face is a shade dark (knee
   median 0.047 against the drawn centre's 0.060) and warm (r/g 1.28).
5. The right pauldron is still a single shell; the drawn one has articulated plates under it.

## 15. 2026-12-22: the arms and the knee caps rebuilt from scratch

Why: beside the rebuilt head, boots and carrier the arms read as a toy (pale smooth slabs with a painted tan edge). No tuning
of the slabs gives the drawing's stack of angular plates, so everything on the arms and the knee caps is new. Sections 4-14
describe the old pieces and are history, except the knee pads' base, strap, ladder-lock, tail and tab, which are kept.

**Files**
- `plate_kit.py`: the method. A cage of a few corners is lofted into a surface, creased where a row or column is crisp
  (`cage_field`); `PlateField.plate()` lays one solid plate on it: real wall, chamfered edge, mesh lines along the creases,
  slots cut in, a closed back, and what the material wears by (`ed` mm from an edge, crease or slot; `cav` depth under
  neighbours). `View` turns corners typed as pixels of the reference crop (1500 high) plus a depth toward the hero camera into
  the arm bone's rest space. `fitted()` moves whole corners out, never single vertices, where the drawn depth would enter the
  sleeve, so facets stay flat.
- `arm_plates.py`: the layout. **Move things here.** Upper arms in reference pixels (`CAP_L`, `ARM_L`, `CAP_R`, `ARM_R`),
  elbows and forearms in the limb's own coordinates (`ELBOW_*`, `GUARD_*`), knee caps in mm (`build_knee`).
- `armour_mat.py`: gunmetal paint worn through a tan undercoat to steel (`TABLE`); the `_r` rows are his right side, dustier
  and paler as drawn. Lint prints L1 for them (not built by the library), as for the carrier's.
- `tools/arms_look_loop.py`: the loop used here (`--prep` a look file, swap `armour_dev` / `shirt_dev`, clay, Cycles, `--clash`,
  `--views`, `--bend` test poses, sheets). `SGT_ARMOUR_TAG=armour_dev` and `SGT_SHIRT_TAG=shirt_dev` keep work in progress out
  of the shared caches.

**It depends on `hero_pose.json`.** The plates are laid on the arm as the hero pose holds it, facing the camera as drawn, then
carried to the rest body. After a new pose rebuild the shirt, then the armour (assemble.py does not know this). `AUTHORED` holds
where the joints lay when the corners were read; the layout follows the limb from there. The pose of today (elbow 4 cm in and up,
forearm twist 136 degrees) was taken up this way without moving a corner.

**What it is now**
- Shoulder caps: a creased shell on a dark liner, a faceted lower lip, bolts and slots; left: a raised tan frame, a dark gasket
  line and a blue-grey panel with a small worn mark (the white decal is gone); right: a second plate on its outer face.
- Upper arms: a long plate, a tan rail with slots down its front edge, a box on a bracket (left), a second plate (right), and an
  olive cloth wrap round the arm under them, hemmed and creased.
- Elbows: a cloth pad (left narrow and dark, right a tan cup), a creased cap with a raised tan boss, a second plate below.
- Forearm guards: a flat-sided main shell, a collar, a raised panel, a clamp with an inset and a bracket at the wrist, two bands
  on the crook side.
- Knee caps: a notched frame with slots and bolts and a tall faceted boss. Mounted on the skin at the kneecap as before.

**Rigging.** Upper-arm plates 100 % `upperarm01`; guards 100 % `lowerarm01`, which carries no wrist twist, so the shell cannot
shear; elbow caps one weight set, half `upperarm02` half `lowerarm01`, so they turn half as far as the elbow bends; wraps and
elbow pads by the sleeves' smooth weights. Looked at in clay at rest, in a 28 degree arm swing and with the elbows bent 75 degrees:
nothing tears, no plate leaves the arm.

**Clashes**, hero pose, the caches of 14:05 (assemble.clash_report on a look copy); before = this morning's caches and pose:

| Pair | Before | Now |
|---|---|---|
| armour and carbine (the stock) | 23 verts, 2.3 mm | none |
| armour and gloves | 5 verts, 0.7 mm | none |
| armour and body | none | none |
| shirt and armour | 1279 verts, 4.4 mm | 125 verts, 3.4 mm (the right elbow's cloth cup in the sleeve's folds) |
| trousers and armour | none | 5 verts, 1.0 mm |

Picture: `renders/armour/2026-12-22_arms_ref_before_after.png` (reference, before, after, both arms, hero camera).

**Still wrong**
1. The left cap and arm plates sit about 13 mm further in than drawn, the right ones about 27 mm further out and turned 16
   degrees off the drawn place (`SHIFT`, `TURN`): the drawn shoulders are not our body's. The left upper arm is also shorter in
   the picture than drawn, because the solved arm points more toward the camera.
2. The left elbow faces the camera in this pose; the drawing has its cap edge-on at the outline. The pad is turned 30 degrees to
   the outside (`shirt_sleeves.PAD_AT`), as far as it still covers the bone, and it still takes room the drawing gives to sleeve.
3. The drawn right elbow is a large tan cup with a fin standing off it; ours shows as a narrow edge.
4. The light: the drawn plates have a hard bright edge where the light catches them and near-black undersides; ours are flatter
   and the right arm's lit side is still darker than drawn. No paint was projected from the reference.
5. The emblem's mark is a plain worn X; the drawn one has a third, broken stroke and more contrast with its panel.
6. The cloth wraps are smoother than drawn (few folds and no frayed hem).
7. The knee caps' boss is broader and flatter than drawn, and the side slots are small.
8. Hidden sides are guesses: the caps' backs, and the right cap's outer plate. The liners stop short of the edges, so from
   low behind there is an open gap under the caps' lower lips.
9. Not exported: plain node trees with AO nodes and attributes, as the carrier's. 41 pieces on the left arm, 33 on the right, 236,000 faces with the
   knees: join and thin them for the game.

## 16. 2026-12-22, evening: the paint, the emblem and the knee caps for the still

Judged in the hangar through the reference's own camera (`scripts/scene/`), after the lamps were solved on his skin.
- **`armour_mat.plate` rewritten.** The first version drew an even gold line round every edge and an even greenish tan between. Now
  gunmetal and brown-tan mix in large areas, grime pools over them, and an edge is rubbed only in runs of a few centimetres, thin,
  brightest at the lip. The backs and the walls of every plate count as recesses (`cav`), so undersides go near black.
- **`armour_paint.py`: wear read off the reference.** The arm crops and the knee close-ups, flattened plate by plate (each divided by
  its own broad shading), in one atlas for `UV.Paint`, multiplied in at 0.6-0.75. The upper arms' plates know their drawn pixel
  (`View.px`); the guards and knee caps are laid on theirs by a few correspondences (`FORE`, `KNEE`).
- **The knee cap's boss** is modelled corner by corner from the drawing (`build_knee`, pixels of `zoom_armour_lknee_x8.png` with
  heights): a dark face 30 mm high, a steep top facet that takes the light, a sloping lower face with the slot. The frame has its own
  browner paint (`knee_rim`).
- **The emblem**: a dark matt field (specular down, so the cool lamp no longer washes it out) and an off-white mark in five worn
  strokes.

Still wrong, seen in the still (`renders/scene/still_arms*.png`):
1. His left cap's outer face and arm plate are up to 1.6 x too bright where the cool lamp grazes them, and the cap's front about 0.8 x:
   one paint cannot give both; the drawn front flank is lit and ours is turned away.
2. The guards' light and dark patches are larger and softer than the drawn scratches and panel lines.
3. The left knee sits higher than drawn (the accepted thigh length), so its cap covers less shin; the lower slot of the boss is lost
   where it crosses the face's edge, and the frame's lower corners hide under the boss.
4. The pixel layout of the guards is by a cylinder's rule, good to about a centimetre: the drawn panel lines do not fall on ours.

## 17. 2026-12-22, night: after the blind review of still_11 (armour 5/10)

- **His right shoulder and upper arm are laid on the arm itself now** (`WRAP_CAP_R`, `WRAP_ARM_R`, `wrapped()`): rows down the arm and
  columns round it from the side the camera sees, every corner at its own stand-off (3-20 mm) from the sleeve as the hero pose holds
  it. The pixel layout had stood off up to 27 mm and read as a board. Walls 8-9 mm, bevels 5 mm, the cap over the deltoid to the strap,
  the arm plate tucked under its lip. Section 15's `CAP_R`, `ARM_R`, `SHIFT["R"]` and `TURN` only place the paint on them now.
- **One metal, not two.** The review's "blue-and-cream mottling" was the two-hue mix plus the hue of the wear read off the picture.
  `armour_mat.plate` has one grey-brown per plate; dirt only darkens it; the picture's wear is used in light and dark alone, at 0.25-0.45;
  scratches are few; wear is confined to edges, creases and slots, narrow and bright.
- **Dark joints** (`seat()`): a thin near-black bed shows 2 mm round every plate that lies on another. More and larger screws, slots
  and joint lines on the guards.
- **Knee caps**: the rim 7 % larger and the boss 6 % smaller, so the rim, its slots and six studs show all round; flat facets with hard
  creases (`sharp=9`); the high face and the lower one carry a darker paint (`knee_face`) than the facets that take the light.
- Measured patch by patch with the hue's spread, scratch `samp3.py`; the numbers are in the session's report.

## 18. 2026-12-22, evening: after the review of still_13

- **Right cap and arm plate turned out** (`WRAP_CAP_R`, `WRAP_ARM_R`): the front edge starts 42-67 degrees round the arm instead of 11-40, so
  the still sees a narrow face and the bevels. Dark metal (`plate_r` #34302d) with a pale worn rim and a rubbed lower end
  (`plate(low=...)`, on the new attribute `down`, 0-1 along the plate).
- **Left cap's front edge touches the sleeve** (`fitted(pull={column: (stand-off mm, share)})`): the gap along it is closed.
- **Scratches and chips gather at corners** (new attribute `cor`, mm from the nearest outline corner or given point / 60), fewer and in
  the paint's own pale tone, not white. Slots have no wear line of their own (it came out as sawteeth on the mesh).
- **Knee caps**: the boss's edges rolled over about 4 mm (`bevelled`, `sharp=30`), the rim browner-grey and its wear less yellow.
- **Emblem**: a pointed shield inset in a thin clean frame (`frame`), and five tapered blades read off the drawing at 24 x.

Still wrong, seen in `renders/scene/still_arms3.png`:
1. The right cap and plate are still wider than drawn, and the pale lower end ends in a blotchy edge.
2. The left cap's front flank is 0.64 x the drawn brightness and is plainer than drawn (no rivet cluster or brown rub).
3. The knee caps' faces are now cleaner than drawn: they want the drawing's dark, low-contrast pitting, not scratches. His right cap's face
   is 0.53 x as bright, his left 1.4 x.
4. The emblem's blades are blunter than drawn at the still's size.

## 19. 2026-12-22, evening: after the unlabelled comparison (still_15)

- **Slots wider than long never showed**: `PK.slot(c, L, w)` with L < w folds over itself. The left rail's four slots and the cap's small
  hole are rectangles or proper slots now.
- **Left cap**: warm brown-grey (`plate` #5a5754 with a soft brown rub from the edges, `rub`), more chips at the rim, pits; its lower band
  is a lapped plate of its own (`Hem`) on the drawn crease, a brown flange shows round the emblem, a washer, bolt and studs at the inner edge.
- **Knee caps**: the frame follows the boss (waist and foot tab on the inner side), 8.5 mm thick with a raised border; a `Step` layer lies between;
  the whole cap turned 4-5 degrees to the drawn line; dark pitting (`pit`) and more of the drawing's own light and dark (`paint` 0.7-0.8);
  creases polished instead of chipped.
- **Right arm plate** has its own darker paint (`plate2_r`); the cap's pale end stops on its crease (`low`).
- **Guards**: broad dark drags along the plate with paler ones beside (`scuff`), more of the drawing's wear; the right guard is pale all over.

Still wrong, seen in `renders/scene/still_arms4.png`:
1. The left cap sits about 5 px higher than drawn and its lower band is less faceted; the plate below lacks the drawn bright outer edge.
2. The knees' lower halves: the drawn frame sweeps up into the boss's top facet as one piece, ours are still separate layers.
3. The right guard's drawn curved collar and recessed emblem are not modelled; ours has straight panel lines there.
4. His right knee's face is 0.78 x as bright as drawn; the left arm plate 0.82 x.

## 20. 2026-12-22, night: shapes, judged in clay beside the drawing (after still_16)

- **Forearm guards** (`build_guard`, new): one smooth cone from below the elbow to the wrist (`GUARD_ROWS`, no creases, `fillet=6`), thin
  seams (`groove`), a grey face flush in it, a raised collar at the top, its other end folded round the crook over the shell, a low cuff,
  a tag and a bracket. It starts 104 mm below the elbow (91 before), as drawn. Both sides.
- **Left elbow** turned 32 degrees outward (`shirt_sleeves.PAD_AT["L"]` -62): its plates are seen edge-on, as drawn, not as more boxes above the guard.
- **Left shoulder**: the cap 3-5 px wider to the front, its walls 7 mm with a 4.4 mm bevel, its front and outer faces flat with a worn crease
  between them; the lower band larger; the upper-arm plate 7 px wider, 13 px lower and squarer, its rail half as wide.
- **Knee caps** (`build_knee`, new): one moulded piece read off ref/zoom_armour_lknee_x8.png, a border running into a 16 mm boss (30 before),
  5 % wider, 4 mm bevelled edge, six steel bolts.
- **Knee height**: `KNEE_DZ` -40 (was -12), 28 mm lower, 13 px in the still. The limit is about -45: the patella reaches about 30 mm above the
  joint's axis, and the cap's top edge (now 46 mm above it) has to cover it with a margin. The drawing's caps sit 45 mm under our joint.
- **Left wrap** pressed in where the third pouch lies against the arm (`clear_of`, `pouch_tree`). assemble's clash report still names two
  vertices at 18.5 mm: false; they are 14-19 mm outside the pouch, matched to the open front edge of its unclosed mesh.
- **Right plates**: wider, brighter worn edges (`plate2_r`).

Still wrong, seen in `renders/scene/still_arms5.png`:
1. The forearm itself hangs steeper than drawn (the elbow about 27 px further in), so the guard cannot lie on the drawn one.
2. The knees' lower faces tip down and stay dark; the drawn ones are lit brown.
3. Between the left sleeve and the elbow pad the cloth is smooth, without folds.
4. The knees' dark border slots are lost on his right (they face away).

## 21. 2026-12-22, night: faces, not outlines (after still_17)

- `armour_mat.plate` gained `expose` (edge wear only within about 17 mm of a corner and in a few short runs), `mottle` (small dark patches of
  worn-in dirt), `hair` (fine scratches over the whole face), `soot` (more grime in recesses), `gloss` (roughness 0.24 up and down, over a lower
  base). On every plate but the right pauldron and arm plate (`plate_r`, `plate2_r`), which stay as they were.
- **Left cap** 5 % smaller about its middle, emblem and studs with it (`CAP_Z`).
- **Knee pads**: `Kneepad.*.Lip`, the pad's quilted upper lip in three channels, fills the band between cap and trouser cuff (`knee_lip`).
- Knee paint darker.

Still wrong, seen in `renders/scene/still_arms6.png`:
1. The left cap's front is darker than drawn (0.78) and its lower band's mottling is stronger than drawn.
2. The knees' top facets are 0.65 x as bright as drawn now, the faces 0.5-0.75 x.
3. The red tab on the left knee is brighter and pinker than drawn.

## 22. 2026-12-22, late: even paint, small chips (after still_18, where the mottle lost the knees and guards)

- The clouds came from five places, not one: `mottle`, the broad dirt, the soft brown rub, `gloss` and `scuff`. `cloud` (1 = as before) scales the
  dirt and the rub; mottle 0.08-0.30, cloud 0.25-0.35, gloss 0.45 now. Guards: mottle 0.08, scuff 0.12 left, 0.6 right.
- `nicks`: small sharp chips on the open face, a few together. The threshold is touchy: 0.56 gave a rash of speckles, 1.02 a few chips.
- **Knee caps**: the rim stands 1.7 mm over the boss's foot (`step` in `bevelled`) and is lighter and tanner (#6b5d4a) than the facets (#59524a)
  and the face (#443f3a), its edge worn nearly all round.
- **Emblem**: the mark #ebe8de with no wear or dirt of its own.
- The right pauldron and arm plate untouched.

Still wrong, seen in `renders/scene/still_arms7.png`:
1. The knees' faces carry an even sprinkle of small chips where the drawing has a few larger flakes at the lower edge.
2. The knee rim's tan is a little yellower than drawn, and the boss is wider in proportion to it.
3. The right guard is 1.2 x as bright as drawn and lacks the drawn dark scuffs.
4. The cool highlights on the left cap's lower band and arm plate are broader than the drawn ones.

## 23. 2026-12-23: rebuilt on the pose with the left elbow out (stages/README.md, 2026-12-23)

- Rebuilt, no number moved: the corners are carried onto the arm as the pose holds it. `upperarm01.L` is turned 45 degrees from rest there instead of 88
  (`spread_twist`), so the plates sit about 50 degrees nearer the arm's outside when it hangs. The elbow cap now lies at the drawn cap's edge and the guard slants as drawn.
- Clashes: with the shirt 3.4 mm at most (before 3.4), with the carrier and carbine none.

Still wrong, seen in `renders/scene/elbow_01.png` (before the upper arm's turn was shared) and `cache/r12elbow/arm_r2.png` (clay, as built now):
1. The left stack leans about 10 degrees more than drawn: our shoulder joint is 11 px further in and 21 px lower than drawn, so the upper arm slants.
   The foot of the arm plate ends about 11 px outside the drawn one.
2. The elbow cap sits about 15 px higher than drawn.
