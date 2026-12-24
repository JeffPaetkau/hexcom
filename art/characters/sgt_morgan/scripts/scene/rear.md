# The other half of the hangar

Asked for on 2026-12-23: he stands live in `game/scenes/Hangar.tscn` and the player can turn all the way round him, so the half the reference does not show had to exist.
The accepted set (`hangar.blend`, `hangar.glb`, `hangar.json`) is not touched. This half is three files beside it.

```bash
source cache/env.sh
"$SGT_BLENDER" -b --python scripts/scene/rear_bake.py -- 200 OPTIX     # build, check, bake (45 s) -> cache/hangar2/rear.glb, rear.json, rear_decals.png
"$SGT_BLENDER" -b --python scripts/scene/rear.py                       # build and check only -> cache/hangar2/rear.blend
"$SGT_BLENDER" -b --python scripts/scene/rear_sheet.py -- [--lit]      # contact sheet by Cycles on the processor, clay or lit
```

| File | What |
|---|---|
| `rear.py` | layout: door wall, side aisle with a gallery, right wall, racks, roof, crane, floor paint, props, the ship's stern; `LIGHTS` (for the bake) and `REAL` (in the game) |
| `rear_bake.py` | Cycles light into vertex colours, export |
| `rear_tex.py` | the atlas of floor paint, stencils and signs |
| `rear_sheet.py`, `rear_montage.py` | pictures |
| `game/scripts/HangarRear.cs` | loads it, its shaders, and `HangarRoom`, which keeps the player's camera out of the racks |

## Rules it keeps

- **Nothing new inside the reference camera's view** (`check()`, 3 % margin). One exception: `header`, the beam and post under the portal columns that stop in the air behind his hips.
  It is shown to the player's own camera only.
- **Nothing within 10.4 m of him below 7 m**: the player's camera goes 10 m out.
- **The real lamps touch nothing that view shows** (`check_real()` counts it). Render layer 32 is the new half, 64 the ship's hull; new lamps reach the floor's layer 4, the hull, or, from outside
  the view, the nearest rack. The set's own lamps do not reach layer 32.

## How it is lit

- Colour of a corner = (light / peak) ^ (1 / power), alpha = contact dirt; the shader is unshaded: albedo x light, with the normal map leaning it. No lamps, no shadows, no lightmap.
  Large faces are cut to 60 cm so the pools of light have a grain.
- The bake takes metal, holes and bumps off the paints first. A black base colour bakes as no light at all, hence the grey stand-in under the decals.
- `floor.light`: a sheet 1.2 mm over the floor that only adds, a 25 cm grid, faded out before the reference view begins. Real spots with next to no energy and full specular give the wet shine.
- `floor.slab`: the far floor sheet mirrored over the plain outer one, which was visibly rougher.
- `Bounce` (2026-12-24): the props get the glow of the lit floor on top, by which way a face looks; the bake left crates and drums black. The set's own three crates right of the picture's
  edge (`LightUnseen`) get the same light in an added pass, only where the reference's camera looks past them or at their far side: that view does not change by a pixel.
- COLOR must be clamped at 0 in the shader: multisampling extrapolates it below, and the power of a negative number is a white spark with a halo.
- Paints come from `hangar.glb` by material name, so they are in memory once.

## The player's camera

`HangarRoom.Allow` finds the longest clear distance along the line from him, against boxes round the set's pieces and a ceiling at 6.9 m. It looks 36 degrees to each side with an allowance of 22 cm a
degree, so the camera starts drawing in before a rack's edge. `TacticalCamera.Room` is null on the board.
