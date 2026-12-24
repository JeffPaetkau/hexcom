"""Textures, Godot materials and import settings for the soldier, written beside the .glb files. Plain Python; no Blender, no Godot.

  "$SGT_PYIMG" -I scripts/godot/materials.py <folder> [part ...]

<folder>/morgan_<part>_{base,orm,normal}.png     copied from cache/godot/parts/finished (finish.py) or parts (only when changed, so Godot re-imports only those)
<folder>/materials/<name>.tres                   one material per name used in the .glb files (LOOK below); tune the look here
<folder>/*.import                                compression, mipmaps, normal-map and roughness handling; Godot fills in the rest and its uid is kept
"""
import json, os, re, shutil, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from table import PARTS, OUT, PROJECT  # noqa: E402

HEAD = os.path.join(PROJECT, "cache", "scanhead", "game")
RES = "res://characters/morgan/"

# material name -> extra properties. ORM: occlusion, roughness, metallic in one texture.
LOOK = {
    "Morgan.Trousers": {"metallic_specular": .25}, "Morgan.Shirt": {"metallic_specular": .25}, "Morgan.Gloves": {"metallic_specular": .30},
    "Morgan.Boots": {"metallic_specular": .42}, "Morgan.Carrier": {"metallic_specular": .33}, "Morgan.Belt": {"metallic_specular": .33},
    "Morgan.Armour": {"metallic_specular": .45}, "Morgan.Carbine": {"metallic_specular": .5},
}
# the head: (base, normal, properties). Mechanisms, not tints: the colours are the head's own maps (head_scan.py)
# Skin scatter is in screen space and a fixed width, so at a full figure's distance it blurs the face to wax: little of it.
SKIN = {"subsurf_scatter_enabled": True, "subsurf_scatter_strength": .10, "subsurf_scatter_skin_mode": True, "metallic_specular": .45, "cull_mode": 0}
# Hair and lashes: alpha scissor sharpened to the pixel and handed to the multisampling (alpha to coverage); hashed alpha crawled and read as curls.
CARD = {"transparency": 2, "alpha_scissor_threshold": .35, "alpha_antialiasing_mode": 1, "alpha_antialiasing_edge": .2, "cull_mode": 2}
HEADS = {
    "Morgan.Head.Face": ("face_base", "face_normal", {**SKIN, "roughness": .52}),
    "Morgan.Head.Neck": ("neck_base", "neck_normal", {**SKIN, "roughness": .58}),
    "Morgan.Head.Eye": ("eye", None, {"albedo_color": (.55, .55, .55), "roughness": .16, "metallic_specular": .22}),
    "Morgan.Head.Hair": ("hair", None, {**CARD, "roughness": .6, "metallic_specular": .3}),
    "Morgan.Head.Lash": ("lash", None, {**CARD, "roughness": .7, "metallic_specular": .2}),
    "Morgan.Head.Mouth": (None, None, {"albedo_color": (.075, .018, .015), "roughness": .35}),
    "Morgan.Head.Gums": (None, None, {"albedo_color": (.26, .075, .065), "roughness": .25}),
    "Morgan.Head.Teeth": (None, None, {"albedo_color": (.50, .43, .33), "roughness": .18}),
}


def source(part, ch):
    """The finished map where there is one, else the bake."""
    f = os.path.join(OUT, "finished", f"{part}_{ch}.png")
    return f if os.path.exists(f) else os.path.join(OUT, f"{part}_{ch}.png")


def copy(src, dst):
    if not os.path.exists(dst) or os.path.getsize(src) != os.path.getsize(dst) or os.path.getmtime(src) > os.path.getmtime(dst):
        shutil.copyfile(src, dst); return True
    return False


def write(path, text):
    if not os.path.exists(path) or open(path, encoding="utf-8").read() != text:
        open(path, "w", encoding="utf-8", newline="\n").write(text)


def settings(path, importer, params):
    """Set these import parameters in <path>.import, keeping all else (the uid above all)."""
    f = path + ".import"
    t = open(f, encoding="utf-8").read() if os.path.exists(f) else f'[remap]\n\nimporter="{importer}"\n\n[params]\n\n'
    for k, v in params.items():
        line = f"{k}={v}"
        pat = re.compile(r"^" + re.escape(k) + r"=(\{.*?^\}|.*?)$", re.M | (re.S if "\n" in v or k == "_subresources" else 0))
        if k == "_subresources":
            pat = re.compile(r"^_subresources=\{.*?\}$(?=\n[a-z\[]|\Z)", re.M | re.S)
        t = pat.sub(lambda m: line, t, count=1) if pat.search(t) else t.rstrip("\n") + "\n" + line + "\n"
    write(f, t)


def texture(name, kind, normal=None):
    # BC7 for colour only: Godot packs it on the processor, 18 s a 4K map; normals as BC5 and ORM as BC1 take a second and look the same
    p = {"compress/mode": "2", "compress/high_quality": "true" if kind == "base" else "false", "mipmaps/generate": "true", "detect_3d/compress_to": "0", "compress/normal_map": "1" if kind == "normal" else "2",
         "roughness/mode": "1"}
    if kind == "orm" and normal:                                    # a bumpy normal map shrinks to a smooth one: its lost bumps go into the roughness mipmaps
        p["roughness/mode"] = "3"; p["roughness/src_normal"] = f'"{RES}{normal}"'
    return p


def value(v):
    if isinstance(v, bool):
        return "true" if v else "false"
    if isinstance(v, tuple):
        s = [x * 12.92 if x <= .0031308 else 1.055 * x ** (1 / 2.4) - .055 for x in v]      # Godot's colours are sRGB
        return "Color(%s, 1)" % ", ".join(f"{x:.4f}" for x in s)
    return f"{v:g}" if isinstance(v, float) else str(v)


def material(folder, name, kind, textures, props):
    ext, body = [], []
    for i, (slot, tex) in enumerate(textures.items(), 1):
        ext.append(f'[ext_resource type="Texture2D" path="{RES}{tex}" id="{i}"]')
        body.append(f'{slot} = ExtResource("{i}")')
    if "normal_texture" in textures:
        body.append("normal_enabled = true")
    body += [f"{k} = {value(v)}" for k, v in props.items()]
    write(os.path.join(folder, "materials", name + ".tres"),
          f'[gd_resource type="{kind}" load_steps={len(ext) + 1} format=3]\n\n' + "\n".join(ext) + f'\n\n[resource]\nresource_name = "{name}"\n' + "\n".join(body) + "\n")


IMPORT = """# Post-import script of morgan.glb and rifle.glb. Written by art/characters/sgt_morgan/scripts/godot/materials.py.
@tool
extends EditorScenePostImport


func _post_import(scene: Node) -> Object:
	if scene.find_child("Morgan_Head", true, false) and ResourceLoader.exists("res://characters/morgan/head/hair.res"):
		load("res://characters/morgan/head/head_parts.gd").hang(scene)      # hair, brows, lashes, stubble and eyes, on his head bone
	# A light stand-in casts the shadows of everything but his head: seven lamps draw him again every frame.
	for shade in scene.find_children("*_Shade", "MeshInstance3D", true, false):
		shade.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY
		for part in shade.get_parent().get_children():
			if part is MeshInstance3D and part != shade and part.name != "Morgan_Head":
				part.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return scene
"""


def main(folder, parts):
    os.makedirs(os.path.join(folder, "materials"), exist_ok=True)
    changed, names = [], []
    for p in PARTS:
        name = "Morgan." + p.capitalize(); names.append(name)
        t = {ch: f"morgan_{p}_{ch}.png" for ch in ("base", "orm", "normal")}
        if all(os.path.exists(source(p, ch)) for ch in t):
            for ch, f in t.items():
                if copy(source(p, ch), os.path.join(folder, f)):
                    changed.append(f)
        for ch, f in t.items():
            settings(os.path.join(folder, f), "texture", texture(f, ch, t["normal"]))
        material(folder, name, "ORMMaterial3D", {"albedo_texture": t["base"], "orm_texture": t["orm"], "normal_texture": t["normal"]},
                 {"cull_mode": 2, "ao_enabled": True, "ao_light_affect": .1, "texture_filter": 5, **LOOK.get(name, {})})
    made = os.path.exists(os.path.join(PROJECT, "cache", "scanhead", "engine", "installed.json"))       # the head as ribbons, two-surface eyes and its own shaders
    if made:
        sys.path.insert(0, os.path.join(PROJECT, "scripts", "parts", "scanhead"))
        import engine
        names += engine.install(folder)
    for name, (b, n, props) in ({} if made else HEADS).items():
        names.append(name); tx = {}
        for slot, f, kind in (("albedo_texture", b, "base"), ("normal_texture", n, "normal")):
            if f:
                if copy(os.path.join(HEAD, f + ".png"), os.path.join(folder, f"morgan_{f}.png")):
                    changed.append(f)
                tx[slot] = f"morgan_{f}.png"; settings(os.path.join(folder, tx[slot]), "texture", texture(f, kind))
        material(folder, name, "StandardMaterial3D", tx, {"texture_filter": 5, **props})
    write(os.path.join(folder, "import.gd"), IMPORT)
    for glb in ("morgan.glb", "rifle.glb"):
        sub = {"materials": {n: {"use_external/enabled": True, "use_external/path": f"{RES}materials/{n}.tres"} for n in names if (n == "Morgan.Carbine") == (glb == "rifle.glb")}}
        settings(os.path.join(folder, glb), "scene", {"meshes/ensure_tangents": "true", "meshes/generate_lods": "true", "meshes/create_shadow_meshes": "true", "meshes/force_disable_compression": "true",
                                                      "gltf/embedded_image_handling": "0", "gltf/naming_version": "2", "import_script/path": f'"{RES}import.gd"', "_subresources": json.dumps(sub, indent=0).replace(": true", ": true")})
    print("[materials]", len(names), "materials; textures changed:", ", ".join(changed) or "none", flush=True)


if __name__ == "__main__":
    main(os.path.abspath(sys.argv[1]), set(sys.argv[2:]))
