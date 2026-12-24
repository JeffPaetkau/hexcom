"""The hangar set into the game, with what the soldier needs from its lamps. Plain Python.

  "$SGT_BLENDER" -b --python scripts/scene/export_set.py      (12 s: cache/scene/godot/hangar.glb and hangar.json from the set as last built)
  "$SGT_PYIMG" -I scripts/godot/hangar.py [game folder] [--json]     (--json: the lamps only; no 80 MB .glb, no texture import)

export_set.py knows which lamps are his only for its older ones; the rest is read from build_hangar.py's own `only_set` here. Then TUNE: shadows,
and the trims that bring him in Godot to the Blender still, region by region (compare.py), since Godot's spots stand in for narrowed area lamps.
"""
import json, os, re, shutil, sys
HERE = os.path.dirname(os.path.abspath(__file__)); PROJECT = os.path.dirname(os.path.dirname(HERE))
SRC = os.path.join(PROJECT, "cache", "scene", "godot"); LOG = os.path.join(PROJECT, "cache", "godot")

HIS = ("Key", "KeyHigh", "KeyLow", "Cool", "CheekCool", "Fill", "RimCool", "RimWarm")
SHADOW = dict(shadow=True, shadow_caster_mask=2, shadow_bias=.02, shadow_normal_bias=1.0, shadow_blur=1.0)
# lamp -> changed fields of its "godot" entry; "gain" multiplies light_energy. Gains: lamps_blender.py + lamps.gd + lamps_fit.py (2026-12-23), the mean
# over his face, chest, arms and legs of Cycles / Godot for each lamp alone. All want about .6: a unit difference, not a taste.
TUNE = {
    "Key": dict(SHADOW, gain=.61), "KeyHigh": dict(SHADOW, gain=.60), "KeyLow": dict(SHADOW, gain=.56), "Cool": dict(SHADOW, gain=.63, shadow_blur=.5), "CheekCool": dict(SHADOW, gain=.45),
    "Fill": dict(gain=.65), "RimCool": dict(SHADOW, gain=.75), "RimWarm": dict(gain=.70), "SleeveWarm": dict(SHADOW, gain=.52), "ShinCool": dict(gain=.38), "FloorBounce": dict(gain=.18),
}
FLOOR = 1.045                                                   # the shine gives back what the screen-space occlusion takes from it since his contact shadow (ContactShadow.TakeOn)
DIM = .02                                                       # light at the edge of a lamp's range
# lampscan.gd, 2026-12-23: switched off one by one, these change the hero picture no more than nothing does (mean under .0008 of white)
DROP = {"Bracket", "NoseBay", "ShipFront", "BayDown", "BayIn", "WallWash", "HeadWall", "Helmets", "ShipRim", "ShipTop", "FloorBounce"}
NO_SHADOW = {"Columns", "FarFloor"}                              # set lamps whose shadow nobody sees
REST = .6                                                       # every other lamp
# AgX: the curve of a ramp put through Blender's "Medium High Contrast" and through Godot's; mean error 1.8 of 255 at these, 3.5 at the old
WORLD = {"exposure": {"tonemap_exposure": 1.0, "tonemap_agx_contrast": 1.45, "tonemap_agx_white": 8.0}, "world": {"godot_ambient_linear": [.0020, .0028, .0038]}}


# What the live scene does more cheaply than the film (--film): fields that replace those of "godot", or off. Bench: bench.gd.
# Costs at 1080p, cumulative (cuts, 2026-12-23): shadows whose softness follows the lamp's size 2.4 ms, the set's shadows 1.1, two streaks 1.1, two sheens .6
FLAT = dict(light_size_m=0.0, shadow_blur=2.2)                  # an evenly filtered shadow
LIVE = {
    # his broad lamps as spots of the same brightness on the axis: an area lamp costs four times as much a pixel
    # (not the key: as a spot it made his face 14 % too bright, and at the fixed 30 there is time for the real one)
    "Cool": dict(FLAT, node="SpotLight3D", spot_angle_deg=68.0, spot_angle_attenuation=.45, shadow_blur=3.0),
    "Fill": dict(node="SpotLight3D", spot_angle_deg=62.0, light_size_m=0.0, spot_angle_attenuation=.6),
    **{n: dict(FLAT) for n in ("KeyHigh", "KeyLow", "CheekCool", "RimCool", "SleeveWarm")}, **{n: dict(light_size_m=0.0) for n in ("RimWarm", "ShinCool")},
    # set lamps that change the hero picture by about a thousandth
    **{n: dict(off=True) for n in ("FarWall", "WarmCrates", "ShipLow", "Belly", "RightCase", "RackBack", "MidFill", "ShipAft", "Gap", "Glint")},
    **{n: dict(light_size_m=0.0) for n in ("BenchFill", "FarFloor", "FloorLeft", "Gantry", "RackDeep", "RailFill", "ShipEdge", "TopPanels", "Columns")},
    **{n: dict(light_size_m=0.0, shadow=False) for n in ("RampTop",)}, **{n: dict(light_size_m=0.0, shadow_blur=1.5) for n in ("Rack", "RackHigh")},
    # the sheen from three heads instead of five
    "Sheen1": dict(off=True), "Sheen3": dict(off=True),
}
# brighter racks and right floor (2026-12-24): racks .59 -> .94 of the drawing's brightness, right floor .50 -> .77, for .3 ms; pictures renders/scene/live_light/
LIVE["BenchFill"].update(light_energy=13.0, specular=.05, direction=[.38, -.5, -.8], up=[0, 1, 0], spot_angle_deg=42.0, range=6.0)
LIVE["RailFill"].update(light_energy=.8, specular=3.0)
LIVE["FarFloor"].update(off=True)                               # FloorRight does its work
# lamps of the live scene only: energy 0 on film
LIVE_ONLY = {
    "FloorRight": dict(cull_mask=4, colour=[.76, .87, 1.0], position=[3.9, 8.0, -4.6], direction=[0, -1, -.12], up=[0, 0, -1], light_energy=130.0, spot_angle_deg=46.0, range=22.0, specular=0.0),
    "RackWarm": dict(cull_mask=1, colour=[1.0, .72, .45], position=[-.7, 2.6, -3.8], direction=[-.2, -.85, .1], up=[0, 0, -1], light_energy=4.0, spot_angle_deg=50.0, range=4.5, specular=.8),
    "RedChest": dict(cull_mask=1, colour=[.8, .92, 1.0], position=[2.4, 2.6, -.6], direction=[.27, -.42, -.86], up=[0, 1, 0], light_energy=18.0, spot_angle_deg=20.0, range=7.5, specular=.4),
}


# what the live lamps need to give the film's brightness back
LIVE_GAIN = {"Sheen0": 1.6, "Sheen2": 1.6, "Sheen4": 1.6, "KeyHigh": 1.05, "KeyLow": 1.08, "Cool": 1.12, "TopPanels": 1.35, "ShipEdge": 1.35, "FarFloor": 1.6}


def main(dst, only_json):
    d = json.load(open(os.path.join(SRC, "hangar.json"), encoding="utf-8"))
    code = open(os.path.join(PROJECT, "scripts", "scene", "build_hangar.py"), encoding="utf-8").read()
    only = {}
    for m in re.finditer(r'area\("(\w+)",(.*?)(?=area\("|\n)', code):
        o = re.search(r'only_set=("?\w+"?)', m[2])
        only[m[1]] = "set" if "**S" in m[2] else (o[1].strip('"') if o else None)
    d["lights"] = [l for l in d["lights"] if l["name"] not in DROP]
    for l in d["lights"]:
        n, g = l["name"], l["godot"]
        w = only.get(n)
        l["cull_mask"] = 2 if n in HIS else 8 if w == "him" else 1 if w else 3
        t = dict(TUNE.get(n, {})); k = t.pop("gain", REST)
        g.update(t); g["light_energy"] = round(g["light_energy"] * k, 4)
        # What a frame costs is lamps times pixels in their range, area lamps four times a spot (cost.gd, 2026-12-23: 18 ms for the area lamps, 11 the spots).
        mirror = n.startswith(("Sheen", "Streak"))              # seen only as streaks in the wet floor: on its layer alone, at full reach
        if mirror:
            l["cull_mask"] = 4; g["shadow"] = False; g["light_energy"] = round(g["light_energy"] * FLOOR, 4)
            if n.startswith("Sheen"):                           # behind him: his legs must cut the sheen, or he floats on a bright floor
                g.update(SHADOW, shadow_caster_mask=16, shadow_bias=.01, shadow_normal_bias=.3, shadow_blur=.2)
            continue
        if g["node"] == "AreaLight3D" and n not in HIS and w != "him":
            g.update(node="SpotLight3D", spot_angle_deg=min(75.0, round(l["spread_deg"] / 2, 1)), light_size_m=round(min(l["size_m"]) / 2, 3), specular=0.0)      # a broad lamp's dim sheen, not a glint in every visor
        g["range"] = round(min(30.0, max(4.0, (g["light_energy"] / DIM) ** .5)), 1)
        if n in HIS or w == "him":
            g["range"] = 9.0
        elif n in NO_SHADOW:
            g["shadow"] = False
        elif g["shadow"]:
            g["shadow_caster_mask"] = 1                         # the set alone: nothing moves, so Godot keeps the map instead of drawing it every frame
    for l in d["lights"]:
        if l["name"] in LIVE:
            l["live"] = dict(LIVE[l["name"]])
        k = LIVE_GAIN.get(l["name"])
        if k:
            l.setdefault("live", {})["light_energy"] = round(l["godot"]["light_energy"] * k, 4)
    for n, c in LIVE_ONLY.items():
        g = {k: c[k] for k in ("position", "direction", "up", "spot_angle_deg", "range", "specular")}
        d["lights"].append({"name": n, "type": "live only", "colour_linear": c["colour"], "godot": dict(g, node="SpotLight3D", shadow=False, light_size_m=0.0, light_energy=0.0),
                            "cull_mask": c["cull_mask"], "on": "floor" if c["cull_mask"] == 4 else "set", "live": {"light_energy": c["light_energy"]}})
    d["exposure"]["godot"].update(WORLD.get("exposure", {})); d["world"].update(WORLD.get("world", {}))
    d["floor"] = {"roughness": .8}                              # times the floor's own roughness map
    json.dump(d, open(os.path.join(dst, "hangar.json"), "w", encoding="utf-8"), indent=1)
    if not only_json:
        shutil.copyfile(os.path.join(SRC, "hangar.glb"), os.path.join(dst, "hangar.glb"))
    print("[hangar] his:", [l["name"] for l in d["lights"] if l["cull_mask"] in (2, 8)], "set only:", [l["name"] for l in d["lights"] if l["cull_mask"] == 1])


if __name__ == "__main__":
    a = [x for x in sys.argv[1:] if not x.startswith("--")]
    main(a[0] if a else os.path.normpath(os.path.join(PROJECT, "..", "..", "..", "game", "characters", "hangar")), "--json" in sys.argv)
