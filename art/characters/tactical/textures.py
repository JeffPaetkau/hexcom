"""Import settings for the sheets: BC7 colour, BC5 normals, mipmaps. Godot fills in the rest on --import; an existing uid is kept."""
import glob, os, re, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E401,E402
for f in glob.glob(R.GAME + "/*.webp"):
    normal = f.endswith("_normal.webp"); p = {"compress/mode": 2, "compress/high_quality": "false" if normal else "true", "compress/normal_map": 1 if normal else 2, "mipmaps/generate": "true",
                                             "roughness/mode": 1, "process/fix_alpha_border": "false", "detect_3d/compress_to": 0}
    i = f + ".import"; name = "res://assets/soldiers/" + os.path.basename(f); old = open(i, encoding="utf8").read() if os.path.exists(i) else ""
    uid = re.search(r'uid="(.*?)"', old); body = '[remap]\n\nimporter="texture"\ntype="CompressedTexture2D"\n' + (f'uid="{uid[1]}"\n' if uid else "") + f'\n[deps]\n\nsource_file="{name}"\n\n[params]\n\n' + "".join(f"{k}={v}\n" for k, v in p.items())
    if not old or any(f"{k}={v}\n" not in old for k, v in p.items()): open(i, "w", encoding="utf8", newline="\n").write(body); print("[textures]", name)
