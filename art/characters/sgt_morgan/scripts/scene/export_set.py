"""The set for Godot: cache/scene/godot/hangar.glb (meshes, plain PBR maps) and hangar.json (lights, haze cards, fog, exposure, camera).

  "$SGT_BLENDER" -b --python scripts/scene/export_set.py [-- --check]      (--check: import the .glb again and render it in the hero view)
Nothing is baked by rendering: textures.py paints plain maps, so this only converts them to JPEG and writes them out. Positions
are given twice, in Blender's axes (Z up) and in Godot's (Y up: x, z, -y), which are also the .glb's axes.
"""
import json, math, os, struct, subprocess, sys, time
import bpy
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE); PROJECT = os.path.dirname(SCR)
for p in (HERE, SCR): sys.path.insert(0, p)
import kit, layout as LY, render_scene as RS
from eval import camproj
OUT = os.path.join(PROJECT, "cache", "scene", "godot"); GLB = os.path.join(OUT, "hangar.glb"); JPG = os.path.join(PROJECT, "cache", "scene", "tex_jpg")
gd = lambda v: [round(float(v[0]), 4), round(float(v[2]), 4), round(float(-v[1]), 4)]
rn = lambda v, n=4: [round(float(x), n) for x in v]


def spread_gain(deg):
    h = math.radians(deg) / 2; return 1.0 if deg >= 179 else math.tan(h) / (math.tan(h) - h)


# fitted by eye and box means in Godot 4.7.2 against the Blender render: a spot's edge falloff, missing bounce, no spread on area lights
TRIM = {"RackHigh": 1.2, "RackBack": .6, "Rack": 2.6, "ShipTop": .42, "ShipFront": .5, "ShipRim": .6, "RampTop": .5, "BayDown": .6, "FarFloor": .5, "Streak": .55, "Sheen": .7, "Columns": .6, "Gap": .6, "RightCase": 3.0, "WallWash": .85}


def node(name, L):
    """Godot's area light has no spread, so only the lamps that must read as rectangles in the wet floor, or that light him, stay area lights; the set's
    aimed lamps become spots of the same on-axis brightness. Shadows where a missing one would show."""
    spread = math.degrees(L.spread); area = name in ("Key", "Cool", "Fill") or name.startswith(("Sheen", "Streak")) or spread > 118
    sh = name in ("Key", "Cool", "ShipTop", "ShipFront", "Rack", "RackHigh", "Columns", "Sheen2", "FarFloor", "RampTop")
    return {"node": "AreaLight3D", "shadow": sh} if area else {"node": "SpotLight3D", "spot_angle_deg": round(spread / 2, 1), "light_size_m": round(min(L.size, L.size_y) / 2, 3), "shadow": sh}


def lights():
    out = []
    for o in sorted(bpy.data.collections["Set.Light"].objects, key=lambda o: o.name):
        L = o.data; M = np.array(o.matrix_world); d = -M[:3, 2]; e180 = L.energy * spread_gain(math.degrees(L.spread)); i = e180 / math.pi
        out.append({"name": o.name[4:], "type": "area", "size_m": [round(L.size, 3), round(L.size_y, 3)], "colour_linear": rn(L.color), "spread_deg": round(math.degrees(L.spread), 1), "power_w": round(L.energy, 3),
                    "on_axis_w_per_sr": round(i, 4), "godot": {"position": gd(o.matrix_world.translation), "direction": gd(d), "up": gd(M[:3, 1]), "light_energy": round(i / math.pi * next((k for p, k in TRIM.items() if o.name[4:].startswith(p)), 1.0), 4), "light_energy_physical": round(i / math.pi, 4), **node(o.name[4:], L)},
                    "blender": {"position": rn(o.matrix_world.translation), "direction": rn(d)}, "cull_mask": 2 if o.name[4:] in ("Key", "Cool", "CheekCool", "Fill", "RimCool", "RimWarm", "KeyHigh", "KeyLow") else 3, "on": "him" if o.name[4:] in ("Key", "Cool", "CheekCool", "Fill", "RimCool", "RimWarm", "KeyHigh", "KeyLow") else "floor reflections" if o.name[4:].startswith(("Sheen", "Streak")) else "set"})
    return out


def main():
    t0 = time.time(); os.makedirs(OUT, exist_ok=True); os.makedirs(JPG, exist_ok=True)
    code = "import cv2,glob,os,sys\nfor f in glob.glob(sys.argv[1]+'/*_*.png'):\n b=os.path.basename(f)\n if b.startswith('_'): continue\n cv2.imwrite(os.path.join(sys.argv[2],b[:-4]+'.jpg'),cv2.imread(f),[cv2.IMWRITE_JPEG_QUALITY,94,cv2.IMWRITE_JPEG_SAMPLING_FACTOR,cv2.IMWRITE_JPEG_SAMPLING_FACTOR_444])"
    subprocess.run([os.environ["SGT_PYIMG"], "-c", code, kit.TEX, JPG], check=True)
    bpy.ops.wm.open_mainfile(filepath=os.path.join(PROJECT, "cache", "scene", "hangar.blend"))
    data = {"doc": "The hangar set's lights, haze and exposure, written by art/characters/sgt_morgan/scripts/scene/export_set.py. Axes: 'godot' is Y up, -Z away from the hero camera, the same axes as hangar.glb. "
                   "godot.light_energy_physical is on_axis_w_per_sr / pi: with attenuation 2 (and area_normalize_energy on) a Godot light of that energy lights a surface as brightly as Cycles does; measured in Godot 4.7.2 against a white wall. godot.light_energy is that times a trim fitted to the Blender picture: use it first. cull_mask: Godot's area lights have no spread, so the lamps on him would flood the racks; put the set on render layer 1, him on layer 2 and the floor nodes (Set.floor, Set.floor.seams) on both. godot_check.gd is a worked example of reading this file.",
            "lights": lights()}
    cards = []
    for o in bpy.data.collections["Set.Glow"].objects:
        m = o.data.materials[0]; e = next(n for n in m.node_tree.nodes if n.type == "EMISSION"); s = next(n for n in m.node_tree.nodes if n.type == "MATH" and n.operation == "MULTIPLY"); c = o.matrix_world.translation
        cards.append({"godot_position": gd(c), "blender_position": rn(c), "radius_m": round(max(v.co.x for v in o.data.vertices), 3), "colour_linear": rn(e.inputs[0].default_value[:3]), "strength": round(s.inputs[1].default_value, 4)})
    data["glow_cards"] = {"doc": "additive unshaded quads facing the hero camera; brightness = strength * max(0, 1 - r / radius) ^ 1.8; not in the .glb", "cards": cards}
    F = RS.FOG; data["fog"] = {"model": "exponential in distance beyond `clear`", "density_per_m": F["density"], "clear_m": F["clear"], "colour_linear": F["colour"], "godot": {"fog_mode": "depth", "fog_density": .62, "fog_depth_begin": F["clear"], "fog_depth_end": 48.0, "fog_depth_curve": .75, "note": "a fit to the exponential fog beyond the clear distance"}}
    data["glow"] = {"threshold": 2.0, "strength": .12, "size": .4}; data["world"] = {"ambient_linear": RS.WORLD, "godot_ambient_linear": [.0035, .0046, .0060], "note": "the Godot value also stands in for bounced light"}
    data["exposure"] = {"ev": RS.EXPOSURE, "tonemap": "AgX", "look": "AgX - Medium High Contrast", "godot": {"tonemap_mode": "AgX", "tonemap_exposure": .92, "tonemap_agx_contrast": 1.45, "note": "the contrast stands in for Blender's Medium High Contrast look"}}
    v = 2 * math.degrees(math.atan(camproj.H / 2 / camproj.F_PX)); data["camera"] = {"blender_position": list(camproj.HERO_LOC), "godot_position": gd(camproj.HERO_LOC), "pitch_up_deg": camproj.PITCH_DEG, "lens_mm": camproj.LENS_MM, "sensor_mm": camproj.SENSOR_MM, "vertical_fov_deg": round(v, 3), "aspect": [camproj.W, camproj.H], "fstop": RS.FSTOP, "focus_m": 4.55}
    for n in ("Set.Glow", "Set.Light"):
        for o in list(bpy.data.collections[n].objects): bpy.data.objects.remove(o)
    for im in bpy.data.images:
        f = os.path.join(JPG, im.name[4:] + ".jpg")
        if im.name.startswith("Set.") and os.path.exists(f): im.filepath = f; im.reload()
    bpy.ops.preferences.addon_enable(module="io_scene_gltf2")
    bpy.ops.export_scene.gltf(filepath=GLB, export_format="GLB", export_image_format="AUTO", export_apply=False, export_yup=True, export_cameras=False, export_lights=False, export_animations=False, export_skins=False, export_morph=False, export_tangents=False, export_vertex_color="MATERIAL", export_extras=False)
    data["glb"] = check_glb(); json.dump(data, open(os.path.join(OUT, "hangar.json"), "w"), indent=1)
    print(f"[export] {GLB} {os.path.getsize(GLB) / 1e6:.1f} MB, {len(data['lights'])} lights, {time.time() - t0:.1f} s", json.dumps(data["glb"]), flush=True)


def check_glb():
    """Read the file back and make sure every map arrived; put the hull tones' factors in if the exporter could not."""
    b = open(GLB, "rb").read(); n = struct.unpack("<I", b[12:16])[0]; g = json.loads(b[20:20 + n]); bad, fixed = [], 0
    for m in g["materials"]:
        p = m.get("pbrMetallicRoughness", {}); name = m["name"][4:]; base = name.replace(".edge", "")
        if name in kit.LAMP or name in ("glass", "visor", "visor.lit"): continue
        if "baseColorTexture" not in p or (name != "label" and "metallicRoughnessTexture" not in p) or (not name.endswith(".edge") and name not in ("label", "floor.out") and "normalTexture" not in m): bad.append(name)
        if "metallicRoughnessTexture" in p: m["occlusionTexture"] = {"index": p["metallicRoughnessTexture"]["index"]}; fixed += 1      # the same map's red channel
        if base in ("hulldark", "nose"):
            f = [min(1, x * (1.5 if name.endswith(".edge") else 1)) for x in LY.HULL[base]] + [1.0]
            if not np.allclose(p.get("baseColorFactor", [1] * 4), f, atol=.01): p["baseColorFactor"] = f
    if fixed:
        j = json.dumps(g, separators=(",", ":")).encode(); j += b" " * (-len(j) % 4); r = b[20 + n:]; open(GLB, "wb").write(b[:8] + struct.pack("<I", 20 + len(j) + len(r)) + struct.pack("<I", len(j)) + b[16:20] + j + r)
    col = sum("COLOR_0" in q["attributes"] for m in g["meshes"] for q in m["primitives"]); prim = sum(len(m["primitives"]) for m in g["meshes"])
    return {"materials": len(g["materials"]), "images": len(g.get("images", [])), "meshes": len(g["meshes"]), "nodes": len(g["nodes"]), "surfaces": prim, "surfaces_with_vertex_colour": col, "materials_missing_a_map": bad, "occlusion_linked": fixed}


if __name__ == "__main__":
    try:
        main(); rc = 0
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
