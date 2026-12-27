#!/bin/bash
# blend.sh <script.py> [-- arguments]: a script of this folder in Blender, with a settings folder of its own (tmp/blender_home). In the user's own folder,
# read_factory_settings() makes Blender throw out the packages their add-ons need.
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; home="$here/../../../tmp/blender_home"; mkdir -p "$home"
export BLENDER_USER_RESOURCES="$(cd "$home" && { pwd -W 2>/dev/null || pwd; })"
script="$1"; shift
exec "${BLENDER:-/c/Program Files/Blender Foundation/Blender 4.5/blender.exe}" -b --python-exit-code 1 --python "$here/$script" "$@"
