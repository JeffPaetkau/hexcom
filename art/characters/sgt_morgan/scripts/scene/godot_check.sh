#!/bin/bash
# Import cache/scene/godot/hangar.glb into a throwaway Godot project and photograph it from the hero camera:
#   bash scripts/scene/godot_check.sh        -> renders/scene/godot_hero.png
cd "$(dirname "$0")/../.."; T=cache/scene/godot_test; mkdir -p $T
G="$(ls "$(cygpath -u "$LOCALAPPDATA")"/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono*/*/Godot_v4.7*_console.exe 2>/dev/null | head -1)"
cp cache/scene/godot/hangar.glb cache/scene/godot/hangar.json scripts/scene/godot_check.gd $T/
printf 'config_version=5\n[application]\nconfig/name="hangar_check"\nconfig/features=PackedStringArray("4.7","Forward Plus")\n[rendering]\nrenderer/rendering_method="forward_plus"\nlights_and_shadows/positional_shadow/atlas_size=8192\n' > $T/project.godot
(cd $T && "$G" --headless --import > import.log 2>&1; "$G" --script godot_check.gd --resolution 1672x941 --position 20,20 2>&1 | grep "SHOT\|ERROR\|SCRIPT")
cp $T/godot_hero.png renders/scene/godot_hero.png
