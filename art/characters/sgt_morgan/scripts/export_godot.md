# Sgt. Morgan in Godot: the export (rewritten 2026-12-23)

```bash
source cache/env.sh
"$SGT_PYIMG" -I scripts/export_godot.py                        # whatever changed since the last export, into game/characters/morgan, imported
"$SGT_PYIMG" -I scripts/export_godot.py --parts gloves,shirt   # look at these parts only; --force rebuilds them regardless
"$SGT_PYIMG" -I scripts/export_godot.py --pose                 # a new hero_pose.json or sockets.json: no baking
"$SGT_PYIMG" -I scripts/export_godot.py --rollback             # the previous export back
```

A part is redone when its cache, its line in `godot/table.py` or `godot/part.py` changed. The previous export stays in `cache/godot/previous`.

## How it works

| Step | File | What |
|---|---|---|
| decimate | `godot/part.py --geometry` | all of a part's objects in the **rest pose**; big ones decimated together, so triangles go where the shape needs them; bolts and rails kept whole |
| cull, unwrap | `--unwrap` | faces nobody can see are removed (no ray gets 35 cm clear of the part and its neighbours, in the rest pose **or** the hero pose: by the rest pose alone the sleeve had a hole beside the shoulder cap); one UV map |
| bake | `--bake` | one joined full mesh onto one joined game mesh: base colour, ORM (occlusion, roughness, metallic), normal |
| finish | `godot/layout.py`, `godot/finish.py` | the last touch on six parts' textures (below); a change to `finish.py` alone needs no bake |
| assemble | `godot/figure.py` | weights, sockets, head, clips -> `morgan.glb`; the rifle -> `rifle.glb` |
| materials | `godot/materials.py` | PNGs, one `.tres` per material, import settings |
| the set | `godot/hangar.py` | the hangar's lamps for Godot (after `scene/export_set.py`); `--json` for the lamps alone |

`--adopt --parts a,b` counts these parts' bakes as current after a change to `part.py` that does not touch them. `--dry` installs nothing.

- **Three Cycles sessions a part instead of one an object.** Cycles bakes one object at a time and loads the scene for each. Joining breaks
  materials that read the object, so `part.py` stores what they read as attributes: object coordinates, Object Info random, custom
  properties, position, and whether the object has an attribute at all. **Join fills a missing colour attribute with white where Cycles
  reads nothing**: the boots' keepers came out white until the zeros were written in.
- **Layers**: overlapping objects are baked 3 m apart along X, with everything else standing in as occluders, so a ray from a strap cannot find
  the pouch above it and contact dirt is still that of the assembled man.
- **Fabrics are softened to the bake's resolution first.** The Cordura photograph has 9 pixels a millimetre, the bake 2, and one sample a
  texel drew moire bands over every pouch.
- **Baked in the rest pose**, so a new hero pose alone needs no bake. Only the cull looks at the hero pose; after a big change of pose, `--force`.
- **Weights** (`SKIN` in table.py): plates, pouches, pads and buckles ride on one bone; the carrier does not follow the neck or the upper arms; the
  scarf follows neck01 only. After that the rest shape is solved again so that **the hero pose is exactly as the part scripts made it**.
  Pieces therefore sit up to 7 cm off in the Rest pose. Judge from Hero.
- **Textures**: colour as BC7 (Godot packs it on the processor, about 18 s a 4K map), normals BC5, ORM BC1.

## The last touch (finish.py, 2026-12-24)

What the still never showed. Each texel's place on him comes from `layout.py`, so effects are placed in metres. The bakes are not altered; the results are in
`cache/godot/parts/finished`, and `materials.py` prefers them.

| Part | What |
|---|---|
| trousers | seat and backs of the legs as dark and warm as the front, stains, dust; seams (middle, yoke, seat panel) and folds in the normal map |
| shirt | the waist darker, its crackle replaced by a rib and soft folds; the back and the backs of the sleeves dry, half the crackle |
| gloves | roughness .50 -> about .70 with variation, a grain, the bare tan of the finger ends dulled |
| belt, carrier, armour | buckles and snaps less metallic, rougher, darker |
| shirt, scarf (2026-12-24) | its front lies on the drawing in the game's light (1.03 to 1.12); the sides had a third of it, now 0.35 to 0.45. Folds as baked |
| shirt, folds | where cloth passes through itself in the rest pose the bake is wrong (black flecks in the scarf's front crease, a torn patch in the right armpit): `mend` |
| shirt, right sleeve | a sawtooth down the fold and the lip of a flap in the armpit: `calm` averages the normals of the hero pose and writes the difference into the normal map. Folded faces share texels there; `OUTSIDE` gives them to the outer face |
| armour, left shoulder | its neutral grey was bare steel in the cool light: matt olive-grey paint, metal only at worn edges and scratches |
| armour, knees | normal map and paint sharpened, a broken bright line on the ridges, dark corners |

## Contact with the floor

`game/scripts/ContactShadow.cs`: a decal under each boot that writes occlusion, on floor materials whose occlusion acts on direct light. It follows the foot
bones and fades as a sole lifts. Shadow maps cannot do it: most of the floor's shine is from lamps that cast no shadow of him. The outlines are "soles" in
`morgan_motion.json` (`figure.py`). The floor's own baked occlusion is off for it; `--no-contact` leaves the marks out. Cost: not measurable. The
screen-space occlusion now dims the floor's shine too; `FLOOR` in `hangar.py` gives that back.

## Sockets and the rifle

`morgan.glb` has a bone `socket.<name>` for every entry under "body" in `stages/sockets.json`. A weapon's own origin is its grip, so under
`socket.hand_R` it needs no offset; its nodes `hand_L`, `stock`, `ready`, `back` and `muzzle` mark the rest. `game/scripts/Equipment.cs` hangs
a weapon on a socket. The glTF exporter turns objects to Y up but leaves bone axes alone; `figure.py` undoes that turn on the weapon.

## Two levels: live and `--film`

`HangarSet.cs` and `godot/hangar.py` (`LIVE`, `LIVE_GAIN`). A lamp's `godot` entry in `hangar.json` is the film's; its `live` entry replaces fields of it.

| | live (default) | `--film` |
|---|---|---|
| 3D resolution | at most 1080 lines, FSR up to the window | 1.5 times the window |
| antialiasing | MSAA 2x, SMAA | MSAA 4x, SMAA |
| his shadows | `Morgan_Shade`, `Rifle_Shade` (66k triangles) | his real meshes (460k) |
| sharpening of the enlarged picture | `Sharpness` 1.5 of 2 (the engine's 0.2 drew worms in the clipped hair) | none |
| lamps | eleven set lamps and two sheens off, three of its own (`LIVE_ONLY`: racks, right floor), Cool and Fill as spots, evenly filtered shadows | all, soft shadows by lamp size, finest filter |
| SSIL, lens blur | off | on |
| frames | a fixed 30 (`--uncapped` lifts it) | as recorded |

- **The stand-ins** (`figure.py` `shade`) are the joined meshes decimated, pulled in 1.2 mm, the soles sunk 2 cm so no light creeps under them.
  `characters/morgan/import.gd` makes them shadow-only.
- **Godot redraws a lamp's shadow only when something moves on a layer the lamp lights.** The sheen lamps light the floor alone, so his dark
  reflection stayed where his boots had first stood until the stand-in was put on the floor's layer too (`HangarSet.PlaceFigure`).
- **A black cover** hides the first frames (up to 0.9 s of compiling on a cold start) and lifts once 30 frames in a row were under 45 ms.
  Not with `--view`, `--shot` or `--write-movie`.

Measured 2026-12-23 on the RTX 3050 with nothing else running, full-screen at 3840x2160, uncapped: hero 25.5 ms, chest-up 25.7 ms (1 % low 30.8 and
30.1). Capped, once round him and up to his face (`orbit.gd`): 33.3 ms on average, 34 worst. The same scene took 36.2 ms at 1920x1080 before
the cuts. What an effect costs: `bench.gd -- --view hero --costs`.

## The light

- `lamps_blender.py` (Cycles, light groups) and `lamps.gd` (Godot) record every lamp on him alone; `lamps_fit.py` compares them. All wanted
  about 0.6 of `light_energy_physical`. The gains are in `hangar.py`.
- Tone curve fitted on a ramp put through both: AgX, exposure 1.0, contrast 1.45, white 8.
- `lampscan.gd` switches lamps off one by one; eleven that change nothing are dropped. A frame costs lamps times pixels in their range.
- Set lamps cast no shadow of him, so their maps are not redrawn every frame.

## Checking

- `compare.py <capture> <prefix>`: the still beside the engine, cropped, with brightness ratios by region.
- `flex.py`: poses past what a standing man does, stretch per mesh, pictures with a colour per part.
- `bench.gd` (frame times, one effect off at a time), `first.gd` (the first minute as the player gets it, and the pacing), `orbit.gd` (hitches while
  the camera moves). **Only meaningful with no render running on the card.**
- `round.gd`: him, or a spot of him (feet, seat, pad, thumb ...), from eight sides in one run.
- `muzzle.gd` and `muzzle.py`: millimetres between the rifle and his left thigh over time. It never touches: at least 268 for the last 35 cm, 348 for the tip.
- With `--shot` Godot saves the picture and may then hang on exit; kill it.

## Still wrong

- The racks and the darker half of the right floor are darker than the still; his arms by about a tenth.
- At arm's length the vest is a little soft: 1.9 texels a millimetre against 2.7 on the cloth, because its pieces fill only 38 % of the sheet.
- 60 frames a second at 4K would need the set's light baked into its textures.

## Cloth that folds through itself in the rest pose (2026-12-24)

Bakes and game mesh are made in the rest pose, but the cloth is shaped in the hero pose. A sharp fold that is sound there can pass through itself at rest;
its normals then point inwards and the bake's rays land on the wrong side. `folds=True` in `table.py` SKIN: `figure.py` gives those vertices the hero
pose's normals (`folds.py`), `layout.py` marks them (`fold`), `finish.py` fills shade and relief from round them (`mend`). Only the shirt needs it so far.

Head turns: `round.gd --head 40` (or -40) turns the head on the chest, the neck sharing it as in the game; spot `neck` shows scarf and jaw.

Full run from nothing, dry, eight parts at 4K: 862 s (geometry 130, bakes 506, finishing 185, figure 33).

## The neck's edge under the scarf (2026-12-24, good_10)

The head's own skirt of skin (`collar.res`, hung by `head_parts.gd`) covers the ragged end of the neck and turns with the neck's bones. `head_parts.gd` only
runs when morgan.glb is imported: after a change to it or to `collar.res`, delete `.godot/imported/morgan.glb-*` in the game and run `--import`, or the old
skirt stays. Checked at 0, 15, 20 and 40 degrees each way. Still there: a notch a few pixels wide at the right edge of his neck, seen from straight ahead and close
up with the head turned to his left; older than the skirt, cleaner with it.

## Accepted states (`cache/godot/good_N`, this PC only)

good_11 (2026-12-24, morning) is Jeff's choice C: round 3 head, slimmer neck, open scarf, brighter racks and right floor, softer sharpening. `cache/godot/good_11/README.txt` says how to
go back to good_10, and which sources and part caches (`cache/godot/before_c/`) go with that: the game alone goes back in two minutes, but the next export would bring C again.
