# The hangar (the scene around Sgt. Morgan)

Asked for by Jeff on 2026-12-22: the reference picture without its menu, with him standing in it. Everything is built by
script; the .blend is an artifact. Left/Right are his own (his left is the viewer's right, +X).

## Files and commands (Git Bash, `source cache/env.sh` first)

| File | What it does |
|---|---|
| `build_hangar.py` | the set: writes `cache/scene/hangar.blend`, collection `Set` with `Set.Floor/Left/Back/Ship/Right/Glow/Light` (about 8 s) |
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
metal), which is what makes edges catch light. All repeated props share one mesh. 184 objects, 246 000 triangles.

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

## Decisions

- No haze volume: it costs too much on this card, and Godot has the same fog and glow controls.
- Nothing is projected or painted from the reference. The set holds up from other angles (`renders/scene/view_high.png`).
- Textures are CC0 sets already in `assets/` (ambientCG Metal046B, Metal027, SurfaceImperfections017; Poly Haven
  concrete_floor_worn_001; cgbookcase PolishedConcrete01) and the CC0 low-poly M4 from OpenGameArt. Nothing was downloaded.

## Still wrong, or not done

- The helmets are stubbier and boxier in the face than the drawn ones, and their visors do not glow blue.
- The hanging vests read as stiff slabs. The big dark case is plainer than the drawn one.
- The gantry over the ship is a guess at a shape that is mostly unreadable in the picture.
- The rack side is a little brighter than the reference, the far wall left of the nose a little darker.
- Floor seams are flatter; the drawn ones have more broken, glinting metal.
- Hull paint is soft blotches; the drawn hull has finer chips and small markings.
- Export: UVs are real, but the paint and floor materials are Blender node mixes of tiling maps. They must be baked, or rebuilt as
  a Godot shader, before the set can go to Godot. Not tested in Godot.
- `cache/parts/armour.blend` (13:05 on 2026-12-22) holds a left shoulder cap 0.44 x 0.30 x 0.48 m in the rest pose, about twice its size. The final render takes
  armour and shirt from their `_dev` caches. Run `soldier.py` without `SGT_SCENE_DEV` once those parts land.
