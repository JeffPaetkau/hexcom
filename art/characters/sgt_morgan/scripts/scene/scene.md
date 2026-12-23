# The hangar (the scene around Sgt. Morgan)

Asked for by Jeff on 2026-12-22: the reference picture without its menu, with him standing in it. Everything is built by
script; the .blend is an artifact. Left/Right are his own (his left is the viewer's right, +X).

## Files and commands (Git Bash, `source cache/env.sh` first)

| File | What it does |
|---|---|
| `build_hangar.py` | the set: writes `cache/scene/hangar.blend`, collection `Set` with `Set.Floor/Left/Back/Ship/Right/Glow/Light` (about 20 s; paints missing textures first) |
| `layout.py` | shared by the build and the painter: the paints table, the hull sheet, the floor's joints in reference pixels |
| `textures.py` | paints every map as plain PBR files in `cache/scene/tex/` (about 2 min; `--only floor,hull,caseblue`) |
| `measure.py` | mean (median) linear luminance of 19 regions, ours over the reference's; `--base still_05.png` checks that his cheek has not moved |
| `still.sh` | the still: him from the shared caches, render, close-ups |
| `export_set.py` | `cache/scene/godot/hangar.glb` and `hangar.json` |
| `godot_check.sh`, `godot_check.gd` | import both into a throwaway Godot project and photograph it from the hero camera: `renders/scene/godot_hero.png` |
| `kit.py` | the mesh builder, the materials and the reusable props |
| `hullform.py` | the dropship's form: rings traced off the reference in pixels, put in depth by the plane each lies in |
| `ship.py` | the loft on those rings and everything laid on it |
| `hull_check.py` | the hull in clay with the traced outline over it, beside the reference |
| `labels.py` | the stencil and sticker atlas `cache/scene/tex/labels.png` (PIL; the build calls it when the atlas is missing) |
| `soldier.py` | assembles him fresh from `cache/parts` into `cache/scene/soldier.blend`, and a light stand-in into `standin.blend` |
| `render_scene.py` | puts both together and renders to `renders/scene/` |
| `compare.py` | reference beside render, and the mean colour of 24 boxes against the reference |

```
"$SGT_BLENDER" -b --python scripts/scene/build_hangar.py
"$SGT_BLENDER" -b --python scripts/scene/soldier.py            # when a part has changed
"$SGT_BLENDER" -b --python scripts/scene/render_scene.py -- --figure soldier --samples 256 --percent 100 --out hangar_final [--save]
"$SGT_PYIMG" scripts/scene/compare.py renders/scene/hangar_final.png renders/scene/hangar_final_compare.png --scale 1
```
`--figure standin` renders in 5 to 20 s and is what to use for layout and light. `--view side|high|back|bench|ship` are other
cameras; `--save` keeps the combined scene in `cache/scene/scene_full.blend`. `SGT_SCENE_DEV=armour,shirt` makes `soldier.py`
take those parts from their `<part>_dev` cache while another agent is mid-round.

## Method

Layout is written in **reference pixels plus a depth**: `fl(x, y)` casts a pixel onto the floor, `on_y(x, y, Y)` onto a
vertical plane, `on_plane` onto a hull facet, all through the matched hero camera (`eval/camproj.py`, not changed). To move
something, read its pixel off the reference and edit that line. Boxes chamfer with a second material (`<paint>.edge`, worn bare
metal), which is what makes edges catch light. All repeated props share one mesh. 245 objects, 686 000 triangles.

## Layout (world metres, camera at (0, -4.5, 0.6) looking +Y)

| Mass | Where | Size |
|---|---|---|
| Shell | X -15.8..23.8, Y -12..26 | 40 x 38 m, 11 m high; trusses at 9 m |
| Bench 1 with the helmets | front edge (-1.4, 3.1) to (-0.75, 4.5) | 1.6 x 0.62, 1.02 high |
| Cases in front of it | Y 2.6..3.9 | dark case 0.60 x 0.50 x 0.68; labelled case 0.30 x 0.36 x 0.73 |
| Rails (vests, garments, six rifles) | behind the benches | 2.0 to 2.06 high |
| Pallet racks behind the menu | (-3.8, 5.9), (-4.1, 9.3), (-5.1, 3.0), (-7.5, 7.5) | 2.7 x 0.9 x 6.4 |
| Portal columns behind his right shoulder | Y 7.4..12.8 | 11 m tall; the warm-lit wall shows through at px 547-575 |
| Dropship | axis yawed 33 degrees, tail nearer; widest line passes (6.05, 14.05); nose at (1.5, 19.6), tail beyond the frame | about 14 m long, 4.7 beam, belly 1.0-1.3, top 4.8 |
| Ramp | foot (5.0, 11.5) to sill (6.6, 14.3) | 1 m wide, rises 1.80 at about 29 degrees |
| Crates | along Y 12..13 under and beside the ship | 0.3 to 0.9 |
| Red chest and grey cases | (3.5, 4.0) | 0.56 high |
| Right wall, lit bay beyond the nose | Y 22.6..25.4 | |

## Light

**His lamps are not to be touched here**: Key, Cool, CheekCool, Fill, RimCool and RimWarm are solved against the reference (`lamp_fit.py`, `lamp_solve.py`).
`SPREAD_GAIN` states every energy as if at 180 degrees of spread (Cycles brightens a narrowed area light).
**Lamps for the set only** (`only_set=True`, light linking to the `Set` collection): BenchFill, FloorLeft, FarWall, MidFill, HeadWall, WarmCrates, Bracket.
`only_set="Ship"`, `"Gantry"`, `"Ramp"` and `"Right"` reach one collection: ShipEdge and BayIn, TopPanels, RampTop and BayDown, MidFill.
They give back what the set lost when his lamps were narrowed. The ramp's two are linked because
they used to wash the hull beside it. `Sheen0-4` are warm lamps behind him that make the pool on the floor; `Streak0-3` make the long lamp reflections. None has a fitting modelled.
`ShipRim` stands behind the ship and draws its top edges.
Haze is a depth fog from the mist pass plus soft additive cards (`Set.Glow`); bloom is the compositor's glare. AgX, Medium High Contrast, no further
grade. Aperture f/2.2.

## Surfaces (second pass, 2026-12-22)

No Blender node mixes are left. `textures.py` paints base colour, ORM (occlusion, roughness, metallic) and normal maps with numpy:
- **Paints**: 23 tiling sets at 0.6 to 4 m, 512 or 1024 px, each worn one with an `.edge` set (paint broken through to steel) for the chamfers.
- **Hull**: one 8 x 4 m sheet at 4096 x 2048 with panel lines, rivets, hatches, stencils, chips along the lines and soot runs. `hulldark` and `nose`
  are colour factors on the same maps. UVs are world X and Z, so a marking sits at the X and (4 - Z) written in `hull()`.
- **Floor**: painted in world metres, two unique sheets: `NEAR` 5 x 5 m at 1.6 mm a pixel around him, `FAR` 22 x 22 m at 5.4 mm. Each slab is a connected
  piece between the joints with its own tone and polish. Damp patches are placed by hand in the list inside `floor()`. A small tiling sheet covers the rest.
- Contact grime is in the vertex colour (`Col`), multiplied into the base colour.
- The fine concrete grain is Poly Haven concrete_floor_worn_001 (CC0). Everything else is generated.

## Godot

`hangar.glb` (60 MB, JPEG maps, Y up, 492 surfaces, 64 materials) has meshes and materials only. `hangar.json` has 31 lights, the haze cards, fog,
glow, exposure and camera. Checked in Godot 4.7.2 with `godot_check.sh`: everything loads and the picture is recognisably the same.
- `light_energy_physical` = on-axis W/sr / pi. Measured against a white wall, an `AreaLight3D` with attenuation 2 and normalised energy of that value matches Cycles.
  `light_energy` is that times a trim fitted to the Blender picture (`TRIM` in `export_set.py`); use it first.
- Godot's area lights have no spread, so the four lamps on him would flood the racks: set on render layer 1, him on layer 2, floor nodes on both,
  and each light's `cull_mask` from the file.
- Fog is fitted as depth fog. `tonemap_agx_contrast` 1.45 stands in for Blender's contrast look.
- Not done: LODs, collision, lightmaps or probes, and any test with him in the scene.

## Third pass: the still (2026-12-22)

- **Ship**: rebuilt in the fourth pass, below.
- **Ramp**: two open box trusses, inner rails in bolted lengths, dark treads between lit rungs, end lamps, its own collection `Set.Ramp`.
- **Middle distance**: `cr(x0, x1, y0, y1, paint)` stands a crate on the floor line of its own pixels; `post()` does the same for poles and tanks.
- **Between his legs**: the portal columns at px 717-866 now stop at px y 440-470, which his body hides, so the hazy far wall shows. From other
  views they hang in the air.
- **Floor**: wider dark joints far off with yellow and steel lips, long swept bands, less waviness; the slabs on the viewer's right are painted darker and bluer.
- The Godot files in `cache/scene/godot` are from the second pass. Re-exporting would write the set-only lamps without their linking.

| Region (px) | still_05 | still_07 |
|---|---|---|
| between his legs, 780-840 x 560-690 | 0.19 (0.13) | 1.08 (0.85) |
| benches, 420-640 x 500-780 | 0.63 (0.33) | 1.13 (0.63) |
| floor left, 420-620 x 800-930 | 0.62 (0.82) | 0.75 (1.06) |
| wall by his head, 870-935 x 60-150 | 0.78 (0.70) | 0.97 (0.99) |
| wall by his chest, 965-1040 x 130-300 | 1.47 (1.48) | 1.20 (1.24) |
| hull, lit side, 1140-1255 x 280-420 | 1.41 (1.68) | 1.18 (1.34) |
| hull top, 1060-1250 x 255-330 | 1.05 (0.99) | 0.88 (0.76) |
| hull, lower aft, 1290-1430 x 440-510 | 1.47 (1.23) | 1.62 (1.40) |
| ramp, 1470-1600 x 500-660 | 1.07 (1.35) | 0.74 (1.05) |
| floor right, 1000-1320 x 860-935 | 1.52 (1.43) | 1.32 (1.14) |
| his cheek, 770-784 x 76-90, against still_05 | 1 | 1.005 |

## Fourth pass: the ship's form (2026-12-22)

`hullform.py` holds 11 rings of 9 points each (sky line, deck edge, shoulder, upper, waterline, lower, bilge, turn, keel) read off the reference on a
pixel grid. One assumption turns them into a body: the frames are flat, square to an axis yawed 33 degrees and raked 21, tops toward the nose. A
traced pixel's ray then meets its ring's plane at one point. Only the waterline point needs a depth, from the plan's taper. The sections come out rounded and
agree with each other (belly 1.0 to 1.3 m up, crown 4.4 to 4.8), and the perspective of the sky line and the belly fits, which the older, nearly broadside ship did not.
Near the frame's right edge the rays run along the ring planes, so the last good section is carried on from there. What the UNIT STATS panel hides is continued by eye.

To change the shape edit `RINGS`, run `hull_check.py` both ways and compare `renders/scene/stage_20_hull_clay_outline.png` (bare) and
`stage_21_hull_plates_outline.png` (plated). On the loft: `skin(u0, u1, v0, v1)` is a plate in loft coordinates, `armour(points)` one over a pixel outline,
`rib(points)` a bent strut, `stud()` a slot, vent or lamp whose own centre lands on its pixel.

| Region | still_07 | still_09 |
|---|---|---|
| between his legs | 1.08 (0.85) | 0.86 (0.76) |
| benches | 1.13 (0.63) | 1.10 (0.86) |
| floor left | 0.75 (1.06) | 0.73 (1.03) |
| wall by his head | 0.97 (0.99) | 0.89 (0.88) |
| wall by his chest | 1.20 (1.24) | 0.97 (1.03) |
| hull, lit side | 1.18 (1.34) | 1.25 (1.28) |
| hull top | 0.88 (0.76) | 1.00 (0.90) |
| hull, lower aft | 1.62 (1.40) | 1.20 (1.08) |
| ramp | 0.74 (1.05) | 0.87 (1.02) |
| floor right | 1.32 (1.14) | 1.24 (0.99) |
| top right | 0.89 (0.58) | 1.67 (0.83) |
| his cheek against still_05 | 1.005 | 1.001 |

## Fifth pass: grounding him, the floor, depth (2026-12-22)

- **Contact**: the bright floor under his soles was the diffuse floor lit by his own front lamps, so shadow could not darken it. The concrete's albedo went from
  .069 to .05 and its roughness from about .29 to .36. Dark soles, cast shadow and his reflection now come from geometry and lamps. On top of
  that `FEET` in `textures.py` paints soft damp prints in front of each sole (albedo x .48 at most, smoother), which darken and break up his reflection.
  **They are fixed to this pose**: if his feet move, move them.
- **FloorBounce** (`only_set="him"`: everything but the set) gives him back the light the paler floor threw up at him.
- **Surface**: grit drawn out in depth (`grain`), because at this camera height a pixel is eight times deeper than wide and round grit averages away. Chipped
  joints, dull dust, tyre marks and scratches act mostly on roughness: on a floor seen by its shine, albedo marks do not show.
- **Seam lips** near him are at most 0.2 m long and bare steel only when short. The rod at (390, 822) was one long bare lip.
- **Depth**: aperture f/1.9. The lamps at (1120, 66) and (1118, 538) are soft-edged glow cards, no longer solid emitters. More blue in the haze under the ship and between his legs.
- `render_scene.py` takes `--crop x0,y0,x1,y1`, `--set` and `--him`; the last two compare two sets with the same man.

| Region | still_11 | still_12 |
|---|---|---|
| under his right boot, 690-752 x 899-914 | 1.94 (2.14) | 0.85 (0.86) |
| under his left boot, 908-972 x 911-926 | 1.18 (1.22) | 0.76 (0.44) |
| reflection, right boot, 700-752 x 914-940 | 3.69 (3.43) | 2.01 (1.07) |
| reflection, left boot, 912-970 x 926-940 | 2.04 (2.06) | 1.38 (1.06) |
| pool between his feet | 1.14 (1.20) | 0.99 (1.03) |
| floor left / right | 1.05 (1.56) / 1.37 (1.17) | 1.02 (1.34) / 1.20 (1.05) |
| cases, 505-640 x 600-770 | 1.43 (1.20) | 1.16 (1.00) |
| between his legs | 0.85 (0.77) | 1.04 (1.05) |
| wall by his head | 0.82 (0.87) | 0.71 (0.87) |

His right cheek is 1.024 of the old set's with the same man and the same lamps. Against still_11 it is 0.865, because RimWarm went from 125 to 12 and the
paint of his temple changed in between.

## Sixth pass: small corrections (2026-12-22)

- **Lifted out of black**, with lamps that reach only the set: RackDeep and RailFill behind the benches, a stronger RackHigh and BenchFill; ShipLow, ShipAft and a stronger BayIn on the ship.
- **Streak0-3** about doubled; the rougher floor had swallowed them.
- **Joints of kind `hair`** (`layout.py`): slabs butted together, a broken 9 mm line in the texture only, no groove or lips. The two that read as a cable behind his boots are now
  of this kind. Slabs differ more in polish, so a joint shows as a change of shine.
- **Lamp discs**: aperture f/2.2, the two glow-card lamps a third smaller. **Labels**: duller and slightly blurred.

| Region | still_11 | still_13 | still_14 |
|---|---|---|---|
| cases | 1.43 (1.20) | 0.91 (0.85) | 0.99 (0.91) |
| benches | 1.39 (1.08) | 0.89 (0.81) | 0.89 (0.90) |
| floor left | 1.05 (1.56) | 0.78 (0.86) | 0.93 (1.06) |
| floor right | 1.37 (1.17) | 1.14 (0.97) | 1.38 (1.32) |
| floor far | 1.12 (1.12) | 0.99 (1.22) | 1.29 (1.39) |
| hull, lit side | 1.27 (1.33) | 1.20 (1.24) | 1.26 (1.33) |
| hull top | 1.02 (0.90) | 0.98 (0.84) | 1.01 (0.88) |
| hull, lower aft | 1.26 (1.13) | 1.08 (0.93) | 1.29 (1.18) |
| under his right / left boot | 1.94 / 1.18 | 0.57 / 0.54 | 0.62 / 0.64 |
| pool | 1.09 (1.14) | 0.98 (1.03) | 1.03 (1.05) |

His cheek is 0.995 of the committed set's, same lamps, same man; forehead, left cheek, jaw and scarf are within 1 %.

## Decisions

- No haze volume: it costs too much on this card, and Godot has the same fog and glow controls.
- Nothing is projected or painted from the reference. The set holds up from other angles (`renders/scene/view_high.png`).
- The six rifles are the CC0 low-poly M4 from OpenGameArt already in `assets/`. Nothing was downloaded.

## Still wrong, or not done

- Hull lit side about a quarter too bright; the drawn plates are paler against darker slots, ours are more even. Its paint is bluer than drawn.
- The loft bulges a little lower than the drawing behind the chin, about px 1270-1330; the landing gear hides most of it.
- What lies under the UNIT STATS panel, the domes on the ship's back included, is invented.
- Top right: a few panels are now too bright and the rest still dark (mean 1.67, median 0.83); the drawn ones are an even pale blue-grey.
- Floor: less fine contrast than drawn (0.17 against 0.23 at the left, 0.09 against 0.14 between his feet, 0.10 against 0.13 at the right); the drawn long seams are darker and glint more. The far floor on the right is about a third too bright. The strip at the very bottom edge under his right boot's reflection is still too bright.
- The contact under both boots is deeper than drawn (about 0.6).
- The columns left of his head are now too bright (1.54), from the lamps that lift the racks.
- The benches look a little flat through the haze card that lifts their gaps.
- The far crates are tidier than the drawn clutter.
- Godot, from the second pass, before the ship and the set-only lamps changed: the upper rack too bright, the red chest far too dark, a visible spotlight edge.
