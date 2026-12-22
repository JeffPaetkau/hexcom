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
metal), which is what makes edges catch light. All repeated props share one mesh. 242 objects, 622 000 triangles.

## Layout (world metres, camera at (0, -4.5, 0.6) looking +Y)

| Mass | Where | Size |
|---|---|---|
| Shell | X -15.8..23.8, Y -12..26 | 40 x 38 m, 11 m high; trusses at 9 m |
| Bench 1 with the helmets | front edge (-1.4, 3.1) to (-0.75, 4.5) | 1.6 x 0.62, 1.02 high |
| Cases in front of it | Y 2.6..3.9 | dark case 0.60 x 0.50 x 0.68; labelled case 0.30 x 0.36 x 0.73 |
| Rails (vests, garments, six rifles) | behind the benches | 2.0 to 2.06 high |
| Pallet racks behind the menu | (-3.8, 5.9), (-4.1, 9.3), (-5.1, 3.0), (-7.5, 7.5) | 2.7 x 0.9 x 6.4 |
| Portal columns behind his right shoulder | Y 7.4..12.8 | 11 m tall; the warm-lit wall shows through at px 547-575 |
| Dropship | flank plane Y = 14.9 - 0.26 (X - 1.5), nose at X 1.5, tail beyond the frame | about 11 m long, 4.8 beam, belly 1.0-1.4, top 4.9 |
| Ramp | foot (5.0, 11.5) to sill (6.6, 14.3) | 1 m wide, rises 1.80 at about 29 degrees |
| Crates | along Y 12..13 under and beside the ship | 0.3 to 0.9 |
| Red chest and grey cases | (3.5, 4.0) | 0.56 high |
| Right wall, lit bay beyond the nose | Y 19..22 | |

The ship lies slightly tail-nearer. The picture contradicts itself there (its knuckle line says tail farther, its frames and
its ramp say tail nearer); the ramp and frames won, and the knuckle's descent is built as taper.

## Light

**His lamps are not to be touched here**: Key, Cool, CheekCool, Fill, RimCool and RimWarm are solved against the reference (`lamp_fit.py`, `lamp_solve.py`).
`SPREAD_GAIN` states every energy as if at 180 degrees of spread (Cycles brightens a narrowed area light).
**Lamps for the set only** (`only_set=True`, light linking to the `Set` collection): BenchFill, FloorLeft, FarWall, MidFill, HeadWall, WarmCrates, Bracket.
They give back what the set lost when his lamps were narrowed. `only_set="Ramp"` links RampTop and BayDown to the ramp alone, because
they used to wash the hull beside it. `Sheen0-4` are warm lamps behind him that make the pool on the floor; `Streak0-3` make the long lamp reflections. None has a fitting modelled.
`ShipRim` stands behind the ship and draws its top edges.
Haze is a depth fog from the mist pass plus soft additive cards (`Set.Glow`); bloom is the compositor's glare. AgX, Medium High Contrast, no further
grade. Aperture f/2.4: take 1 measured f/1.5, which blurred the rack more than the picture does.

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

- **Ship**: the lofted hull is only the base. `armour(points, thickness, paint)` raises a plate over an outline given in reference pixels, `stud()` a slot,
  vent or lamp, `rib()` a strut; all cast onto the hull with a BVH, so an outline read off the picture lands where it is drawn. The hatch is a stepped
  collar with sloped walls and machinery inside. The knuckle was lowered to the belly line: with it higher the hatch broke over two facets.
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

## Decisions

- No haze volume: it costs too much on this card, and Godot has the same fog and glow controls.
- Nothing is projected or painted from the reference. The set holds up from other angles (`renders/scene/view_high.png`).
- The six rifles are the CC0 low-poly M4 from OpenGameArt already in `assets/`. Nothing was downloaded.

## Still wrong, or not done

- Hull: still too bright on the lit side and lower aft, too dark on the very top; the drawn upper plates are paler and smoother.
- Ramp: the inner rails lack the drawn bright glints, so the mean is low although the typical tone matches.
- Benches: contrast is about twice the drawn one, dark gaps against bright edges.
- Floor right of him: too bright and too warm, mostly from his own key lamp. The far joints are finer than drawn.
- The far crates are cleaner and more alike than the drawn clutter; the tanks and stands barely read in the haze.
- Top right: its median is 0.58 of the reference and it is less blue; the drawn panels there are pale blue-grey.
- Helmets are rounder and glossier than drawn.
- Godot, from the second pass: the upper rack too bright, the red chest far too dark, a visible spotlight edge on a column.
