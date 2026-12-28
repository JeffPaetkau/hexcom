# Where the assets come from

## site/ (the outpost)

The originals are not in the repository: they are thirty times the size of what is made of them. All of Poly Haven's and ambientCG's are CC0.

| File | Made by | From |
| --- | --- | --- |
| `site_albedo.webp`, `site_surface.webp`, `site_noise.png` | `site/make_textures.py` | the layers below |
| `site_decals.png` | `site/make_textures.py decals` | drawn by the script; letters rasterised from Bahnschrift, a font that comes with Windows |
| `ground_colour.jpg`, `ground_masks.png` | `SiteDemo -- --bake <textures>` (`GroundPaint.cs`) | `dry_ground_rocks`, `brown_mud_dry`, `sandy_gravel_02`, `tarred_gravel`, `damaged_concrete_floor`, `cracked_concrete`, `sandy_gravel`, `muddy_tracks`, Poly Haven, and the outpost's own plan |
| `scans.res`, `scans_colour.webp`, `scans_surface.webp` | `SiteDemo -- --pack <models>` (`Scans.cs`) | the models below |
| `sky.exr` | `SiteDemo -- --sky <hdr>` (`SkyLight.cs`) | `drackenstein_quarry_puresky`, Poly Haven, the sun's disc taken out |

**Surfaces.** Poly Haven: `concrete_floor_worn_001` (concrete), `green_metal_rust` (paint), `rock_face_03` (rock), `rock_boulder_dry` (boulder), `sandy_gravel` (packed), `muddy_tracks` (mire), `gravelly_sand` (grit), `dry_ground_rocks` (dirt), `brown_mud_dry` (gravel),
`container_side`, `box_profile_metal_sheet`, `worn_corrugated_iron`, `concrete_wall_006` (cast), `concrete_pavement` (blockwork), `tarred_gravel` (asphalt), `concrete_slab_wall`,
`rusty_painted_metal` (rust), `painted_concrete` (peeling). ambientCG: `Metal038` (steel), `Metal046B` (dark), `Fabric063` (cloth),
`SurfaceImperfections017` (grime). Tread, grille, straw and noise are made by the script.

**Models**, all Poly Haven, cut to a few hundred or a few thousand triangles: `boulder_01`, `namaqualand_boulder_02` to `_06`, `namaqualand_rocks_01`, `namaqualand_stones_01` (pebbles), `concrete_road_barrier`,
`concrete_road_barrier_02`, `wooden_military_crate`, `old_military_crate`, `plastic_crate_02`, `ammo_box`, `metal_jerrycan_green`, `Barrel_01`, `barrel_03`, `propane_tank`,
`small_lpg_tank`, `portable_generator`, `old_military_compressor`, `exterior_aircon_unit`, `power_box_01`, `utility_box_01`, `flood_lights`, `security_camera_01`, `old_tyre`,
`hand_truck`, `tool_cart`, `metal_office_desk`, `steel_frame_shelves_01`, `worn_metal_rack`, `metal_tool_chest`, `shrub_02`, `dry_branches_medium_01`. `site_blades.png` is eight blades out of the photograph of `grass_medium_01` (`make_textures.py ... blades`).

Everything else is built in code (`scripts/site`).

Since the place moved to 2060 these are still packed and drawn nowhere: `wooden_military_crate`, `Barrel_01`, `barrel_03`, `small_lpg_tank`, `old_military_compressor`, `exterior_aircon_unit`
(both), `utility_box_01`, `security_camera_01`, `hand_truck`, `tool_cart`, `metal_office_desk`, `steel_frame_shelves_01`, `metal_tool_chest`, `portable_generator`, `shrub_02`. They are twenty-one of the forty-two squares, some
6 MB of the 12 the three `scans` files take.

## Other folders

- `sound/`: every sound and the music, synthesised by `tools/sound/make.py`; see `sound/SOURCES.md`.
