# How it is built

## Layers

1. **`rules/Hexcom.Rules/`**: engine-free C#. `Sites/` describes the ground, walls, props and places. `Battles/` runs the battle. `Minds/`
   is the enemy AI. Deterministic from a seed and a list of orders.
2. **`game/`**: Godot. Everything is built in code.
   - `scripts/site/` draws a `Site`: buildings, walls, props, lamps, sky.
   - `scripts/soldiers/` the soldiers and their weapons and animation. Knows no rules.
   - `scripts/fx/` shots, impacts, sounds. Knows no rules.
   - `scripts/hud/` the 2D interface, fed by plain view-model records. Knows no rules.
   - `scripts/battle/` joins them: reads the battle, plays its events, turns clicks into orders.
   - The hangar and Morgan showcase (`Hangar*.cs`, `MorganShowcase.cs`, `motion/`) are separate. Do not break them.

The parts that "know no rules" each have a demo scene that shows them alone, so they can be built and judged on their own.

## Worktrees

Each builder works in its own worktree under `E:/hexcom-wt/<name>` on a branch of the same name, commits often there, and never pushes
or merges. The lead merges to `master`. Stay inside the files you own; ask the lead for anything else.
Assets that git ignores (the full Morgan, the hangar) exist only in `E:/hexcom`: read them from there, never write there.

## Build, test, picture

```bash
dotnet build Hexcom.sln --nologo -v q
dotnet test rules/Hexcom.Rules.Tests --nologo -v q
GODOT="$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
"$GODOT" --headless --path game --import      # once in a new worktree and after adding assets
"$GODOT" --path game --position 7700,760 res://scenes/<Scene>.tscn -- --shot out.png
```

Godot cannot draw headless, so a capture opens a window. **It must not open on the primary monitor.** Pass
`--position 7700,760` (Jeff's small fourth screen), make capture runs windowed and non-focusing, and quit by themselves. One capture at a
time per builder; never leave a window open. The machine has 8 threads and a 6 GB RTX 3050 shared by everyone: no long full-load runs.

**Blender** scripts are started with `bash art/characters/tactical/blend.sh <script.py> [-- arguments]`, never with `blender` itself. It sets
`BLENDER_USER_RESOURCES` to a folder of the worktree's own. Without it, `read_factory_settings` throws the packages of Jeff's add-ons out of their Blender
folder, as happened on 2026-12-27; a new script imports `apart` first, which refuses to run that way.

New assets go in git under `game/assets/`, small (1K or 2K textures, compressed), about 150 MB in all, with their source and licence noted in
`game/assets/SOURCES.md`. Use what is already on this disk; do not download anything.

## Cleaning up

Delete only files whose full names you wrote yourself, one by one or in a folder you made for them. Never delete by pattern in a shared place such as
the Windows Temp folder: on 2026-12-25 `rm -f s[0-9]*` there may have taken files of Jeff's. Temporary files go in your worktree's ignored `shots/` or `tmp/`.
