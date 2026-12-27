# Interface assets

| File | Source | Licence |
|---|---|---|
| `SofiaSansCondensed.ttf` | Sofia Sans Condensed 4.101, variable weight, (c) 2019 The Sofia Sans Project Authors, https://github.com/lettersoup/Sofia-Sans, copied from this machine | SIL Open Font License 1.1, https://scripts.sil.org/OFL (embedding and bundling allowed) |

The icons and the stand-in busts are drawn for this game, as SVG text in `scripts/hud/HudIcons.cs`.

`station_above.webp` and `station_afar.webp` are our own outpost, drawn by our own game with nobody in it, for the briefing. They have to be taken again when anything
in the place moves: `SiteDemo.tscn` with `--above --off fog --size 2048x1288 --shot`, and with `--eye -78,16,58 --at 0,1,-4 --fov 38 --size 2560x1440 --shot`; then to WebP.
