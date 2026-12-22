# The hangar (the scene around Sgt. Morgan)

Asked for by Jeff on 2026-12-22: the reference picture without its menu, with him standing in it. Everything is built by
script; the .blend is an artifact. Left/Right are his own (his left is the viewer's right, +X).

## Files and commands (Git Bash, `source cache/env.sh` first)

| File | What it does |
|---|---|
| `build_hangar.py` | the set: writes `cache/scene/hangar.blend`, collection `Set` with `Set.Floor/Left/Back/Ship/Right/Glow/Light` (about 20 s; paints missing textures first) |
| `layout.py` | shared by the build and the painter: the paints table, the hull sheet, the floor's joints in reference pixels |
| `textures.py` | paints every map as plain PBR files in `cache/scene/tex/` (about 2 min; `--only floor,hull,caseblue`) |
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
metal), which is what makes edges catch light. All repeated props share one mesh. 215 objects, 600 000 triangles.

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

Key, Cool and Fill light him from the measured directions and take narrower spreads so they do not flood the set. The Cool
light is further forward than in his evaluation scene (azimuth about 75 instead of 100 degrees) because his left cheek in the reference is
nearly as bright as the right. `SPREAD_GAIN` states every energy as if at 180 degrees of spread (Cycles brightens a narrowed area light).
`Sheen` is a warm lamp 9 m behind him, hidden by him in the hero frame: it makes the warm pool on the floor. `Streak0-3` stand in front of
the ship and make the long lamp reflections. These lamps are invisible to the camera and have no fitting modelled.
Haze is a depth fog from the mist pass plus five soft additive cards (`Set.Glow`); bloom is the compositor's glare. AgX, Medium
High Contrast, no further grade. Aperture f/2.4: take 1 measured f/1.5, which blurred the rack more than the picture does.

`CheekCool` is a small cool lamp for his left cheek and side. `Sheen0-4` replaced the one broad warm lamp, so the pool breaks into streaks.
`ShipRim` stands behind the ship and draws its top edges.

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

## Decisions

- No haze volume: it costs too much on this card, and Godot has the same fog and glow controls.
- Nothing is projected or painted from the reference. The set holds up from other angles (`renders/scene/view_high.png`).
- The six rifles are the CC0 low-poly M4 from OpenGameArt already in `assets/`. Nothing was downloaded.

## Still wrong, or not done

- His left cheek is about 16 % darker than drawn (it was 27 %).
- The hull is about a quarter brighter than drawn, and its facets are flatter: the drawn flank has a smoother, more sculpted form and a deeper window.
- The floor on the viewer's right is about a fifth too bright, and the lamp streaks are cleaner than the drawn ones.
- The big case's front is busier in its gaps but its panels are plainer than drawn; the drawn one has odd-shaped cut-outs.
- Helmets are rounder and glossier than the drawn ones, whose masks are more mechanical.
- The gantry and machinery at the top right are invented: the picture is mostly unreadable there.
- In Godot: the upper rack area is about twice as bright as the reference, the red chest far too dark, and some spots show a visible edge on the portal columns.
