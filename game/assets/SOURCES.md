# Where the assets come from

## site/ (the outpost)

Everything is packed by `site/make_textures.py` into two texture arrays (`site_albedo.png`, `site_surface.png`), a noise map and a decal sheet.
Run it with the folder that holds the source textures as its argument.

| Layer | Source | Licence |
| --- | --- | --- |
| Concrete | `concrete_floor_worn_001`, Poly Haven | CC0 |
| Paint | `Plastic018B`, ambientCG | CC0 |
| Steel | `Metal038`, ambientCG | CC0 |
| Dark | `Metal046B`, ambientCG | CC0 |
| Cloth | `Fabric063`, ambientCG | CC0 |
| Wear over several layers | `SurfaceImperfections017`, ambientCG | CC0 |
| Tread, grille, rock, dirt, gravel, noise | made by the script | ours |
| Decals and lettering | drawn by the script; letters rasterised from Bahnschrift, a font that comes with Windows | ours, font licensed with Windows |

All geometry is built in code (`scripts/site`). Nothing was downloaded for it.

## Other folders

- `sound/`: every sound and the music, synthesised by `tools/sound/make.py`; see `sound/SOURCES.md`.
