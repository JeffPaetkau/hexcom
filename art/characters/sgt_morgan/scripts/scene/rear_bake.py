"""Bakes the light of rear.py's lamps into the vertex colour of every new piece and writes cache/hangar2/rear.glb and rear.json. Called by rear.py --bake N, or alone:

  "$SGT_BLENDER" -b --python scripts/scene/rear_bake.py -- [samples] [CPU|OPTIX]        (on the saved rear.blend)

The colour of a corner: rgb = (light / PEAK) ^ (1 / POWER), where light is what a white surface there would send out (direct and bounced, the accepted set standing in as an
occluder with its own lamps off); alpha = the contact dirt of kit.py. In the game: EMISSION = albedo * light. Corners buried in a neighbour come out black, so each corner is
lifted to a share of its face's brightest and smoothed with the others that share its place and direction. No picture goes into the file: materials are matched by name
to those of hangar.glb, and only the decal atlas travels beside it.
"""
import json, math, os, sys, time
import bpy
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE); PROJECT = os.path.dirname(SCR)
for p in (HERE, SCR): sys.path.insert(0, p)
OUT = os.path.join(PROJECT, "cache", "hangar2"); PEAK, POWER = 2.0, 3.0
gd = lambda v: [round(float(v[0]), 4), round(float(v[2]), 4), round(float(-v[1]), 4)]


def smooth(o, L):
    """L (corners, 3): bring up the corners that lie inside something else, then average over corners with the same place and normal."""
    me = o.data; n = len(me.loops); start = np.empty(len(me.polygons), int); me.polygons.foreach_get("loop_start", start); tot = np.empty(len(me.polygons), int); me.polygons.foreach_get("loop_total", tot); f = np.repeat(np.arange(len(start)), tot)
    lum = L.sum(1); mx = np.zeros(len(start)); np.maximum.at(mx, f, lum); k = np.maximum(lum, .30 * mx[f]) / np.maximum(lum, 1e-7); best = np.zeros((len(start), 3)); np.maximum.at(best, f, L); L = np.where((lum < 1e-5)[:, None], .30 * best[f], L * k[:, None])
    vi = np.empty(n, int); me.loops.foreach_get("vertex_index", vi); N = np.empty(len(me.polygons) * 3); me.polygons.foreach_get("normal", N); q = np.round(N.reshape(-1, 3)[f] * 2).astype(int); key = np.c_[vi, q]; _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel()
    s = np.zeros((inv.max() + 1, 3)); np.add.at(s, inv, L); c = np.bincount(inv); return (s / c[:, None])[inv]


def bake(samples=48, device="CPU"):
    t0 = time.time(); sc = bpy.context.scene; import rear_sheet_load as RL
    S = RL.load(os.path.join(PROJECT, "cache", "scene", "hangar.blend"), "Set")
    for o in list(S.all_objects):
        if o.type == "LIGHT" or o.name.startswith("Set.glow"): bpy.data.objects.remove(o)
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"
    if device != "CPU":
        p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = device; p.get_devices(); [setattr(d, "use", d.type == device) for d in p.devices]; sc.cycles.device = "GPU"
    sc.cycles.samples = samples; sc.cycles.max_bounces = 4; sc.cycles.diffuse_bounces = 3; sc.cycles.use_adaptive_sampling = False; sc.cycles.sample_clamp_indirect = 2.0; sc.cycles.caustics_reflective = False; sc.render.threads_mode = "FIXED"; sc.render.threads = 6; sc.render.use_persistent_data = True
    import rear; rear.check_real(S)
    for m in bpy.data.materials:                                                          # light only: no metal (it has no dull light to bake), no holes, no bumps
        for n in (m.node_tree.nodes if m.use_nodes else ()):
            if n.type == "BSDF_PRINCIPLED":
                for k in ("Metallic", "Alpha", "Normal"): [m.node_tree.links.remove(l) for l in list(n.inputs[k].links)]
                if m.name in ("Set.R.decal", "Set.label"): [m.node_tree.links.remove(l) for l in list(n.inputs["Base Color"].links)]; n.inputs["Base Color"].default_value = (.3, .3, .3, 1)      # black where the atlas is empty: light over colour would be none
                n.inputs["Metallic"].default_value = 0; n.inputs["Alpha"].default_value = 1
    sc.world = None; b = sc.render.bake; b.use_pass_direct = b.use_pass_indirect = True; b.use_pass_color = False; b.target = "VERTEX_COLORS"
    M = sorted((o for o in bpy.data.collections["Rear"].objects if o.type == "MESH"), key=lambda o: o.name)
    for o in M:
        if ".paint" in o.name or o.name.startswith("Rear.floor"): o.visible_shadow = False; o.visible_diffuse = False
    # one mesh for the bake: Cycles prepares the whole scene for each object
    names = [o.name for o in M]; dirt = {}
    for o in M:
        c = o.data.color_attributes["Col"]; a = np.empty(len(o.data.loops) * 4, np.float32); c.data.foreach_get("color", a); dirt[o.name] = a.reshape(-1, 4)[:, 0].copy(); o.data.color_attributes.new("Light", "FLOAT_COLOR", "CORNER"); o.data.color_attributes.active_color = o.data.color_attributes["Light"]
    counts = [len(o.data.loops) for o in M]; bpy.ops.object.select_all(action="DESELECT"); dup = []
    for o in M: d = o.copy(); d.data = o.data.copy(); sc.collection.objects.link(d); dup.append(d); o.hide_render = True
    for d in dup:
        if d.name.startswith("Rear.floor.light"): d.data.transform(__import__("mathutils").Matrix.Translation((0, 0, .004)))      # over the paint, which would shade it
        d.select_set(True)
    for o in S.all_objects:
        if o and o.name.startswith("Set.shell"): o.hide_render = True                           # the new walls stand in front of the old shell
    bpy.context.view_layer.objects.active = dup[0]; bpy.ops.object.join(); J = bpy.context.view_layer.objects.active; J.visible_shadow = True; J.visible_diffuse = True; J.data.color_attributes.active_color = J.data.color_attributes["Light"]; print(f"[bake] joined, {len(J.data.loops)} corners, {time.time() - t0:.0f} s", flush=True)
    assert len(J.data.loops) == sum(counts)
    bpy.ops.object.bake(type="DIFFUSE", pass_filter={"DIRECT", "INDIRECT"}, target="VERTEX_COLORS", use_clear=True, margin=0); a = np.empty(len(J.data.loops) * 4, np.float32); J.data.color_attributes["Light"].data.foreach_get("color", a); a = a.reshape(-1, 4)[:, :3]
    print(f"[bake] {samples} samples, {time.time() - t0:.0f} s, light: median {np.median(a):.4f}, 95 % {np.percentile(a, 95):.3f}, 99.9 % {np.percentile(a, 99.9):.2f}", flush=True)
    # join puts the active object first and the rest in the scene's order: find each piece again by its corner count and first corners
    np.savez(os.path.join(OUT, "bake.npz"), light=a, counts=counts, names=names); bpy.data.objects.remove(J); i = 0; rep = {}
    for o, n in zip(M, counts):
        o.hide_render = False; L = smooth(o, a[i:i + n].astype(float)) if o.name != "Rear.floor.light" else a[i:i + n].astype(float)
        if o.name == "Rear.floor.light":
            vi = np.empty(n, int); o.data.loops.foreach_get("vertex_index", vi); s = np.zeros((vi.max() + 1, 3)); np.add.at(s, vi, L); L = (s / np.bincount(vi)[:, None])[vi]
        i += n; rep[o.name[5:]] = round(float(L.mean()), 3); c = np.empty((n, 4), np.float32); c[:, :3] = np.clip(L / PEAK, 0, 1) ** (1 / POWER); c[:, 3] = dirt[o.name]
        o.data.color_attributes["Light"].data.foreach_set("color", c.ravel()); o.data.color_attributes.remove(o.data.color_attributes["Col"]); o.data.color_attributes.active_color = o.data.color_attributes["Light"]; o.data.color_attributes.render_color_index = 0
    fl, fp = bpy.data.objects["Rear.floor.light"].data, bpy.data.objects["Rear.floor.paint"].data                  # the paint takes the light of the sheet under it, which shaded it in the bake
    from mathutils.kdtree import KDTree
    k = KDTree(len(fl.loops)); C = np.empty(len(fl.loops) * 4, np.float32); fl.color_attributes["Light"].data.foreach_get("color", C); C = C.reshape(-1, 4)
    for i, l in enumerate(fl.loops): k.insert(fl.vertices[l.vertex_index].co, i)
    k.balance(); D = np.ones((len(fp.loops), 4), np.float32)
    for i, l in enumerate(fp.loops): q = k.find(fp.vertices[l.vertex_index].co); D[i, :3] = .84 * C[q[1], :3] * (q[2] < .4)              # worn paint, not a lamp
    fp.color_attributes["Light"].data.foreach_set("color", D.ravel())
    print("[bake] mean light:", json.dumps(rep), flush=True); export(M)


def export(M):
    """rear.glb: geometry and names only. The aisle, walls and props are joined by zone, so a view draws a few hundred surfaces less."""
    zones = {}
    for o in M:
        n = o.name[5:]; z = n if n in ("floor.light", "floor.slab") else "paint" if "paint" in n else n if n.split(".")[0] in ("door", "aisle", "gallery", "roof", "crane", "stern") else "right" if n.startswith(("right", "locker", "gas", "rack.4", "rack.5")) else "racks" if n.startswith("rack") else "far.wall" if n.startswith("far") else "header" if n == "header" else "lamps" if n == "bay.lamps" else "props.ship" if n.startswith(("steps", "worklamp")) else "props"
        z = {"door.wall": "door.sides", "door.lamps": "door", "aisle.lamps": "aisle"}.get(z, z); zones.setdefault(z, []).append(o)
    for z, os_ in zones.items():
        bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in os_]; bpy.context.view_layer.objects.active = os_[0]
        if len(os_) > 1: bpy.ops.object.join()
        o = bpy.context.view_layer.objects.active; o.name = o.data.name = "Rear." + z
    bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in bpy.data.collections["Rear"].objects]
    for m in bpy.data.materials:                                                          # bare materials: the game puts the real ones on by name
        if m.use_nodes: m.node_tree.nodes.clear(); m.use_nodes = False
    bpy.ops.preferences.addon_enable(module="io_scene_gltf2"); p = os.path.join(OUT, "rear.glb")
    bpy.ops.export_scene.gltf(filepath=p, export_format="GLB", use_selection=True, export_yup=True, export_cameras=False, export_lights=False, export_animations=False, export_skins=False, export_morph=False, export_tangents=False, export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_active_vertex_color_when_no_material=True, export_extras=False)
    L = {n: {"emission_linear": [round(c * s, 4) for c in col]} for n, (col, s) in __import__("kit").LAMP.items()}
    json.dump({"doc": "The half of the hangar behind the reference's camera; see scripts/scene/rear.md. light in the vertex colour: (rgb ^ power) * peak = what a white surface sends out", "peak": PEAK, "power": POWER, "gain": 1.5, "gain_floor": 3.4, "lamps": L, "lights": lights(), "cards": [dict(godot_position=gd(p), radius_m=r, colour_linear=list(c), strength=s) for p, r, c, s in __import__("rear").CARDS]}, open(os.path.join(OUT, "rear.json"), "w"), indent=1)
    import shutil; shutil.copyfile(os.path.join(PROJECT, "cache", "scene", "tex", "rear_decals.png"), os.path.join(OUT, "rear_decals.png"))
    print(f"[export] {p} {os.path.getsize(p) / 1e6:.1f} MB, zones {sorted(zones)}", flush=True)


def lights():
    """The few real lamps of this half, spots without shadows: on the wet floor (mask 4) and on the ship's hull (mask 64). Filled in by rear.py's REAL list."""
    import rear
    return [dict(name=n, godot_position=gd(at), godot_target=gd(to), angle=a, edge=e, colour_linear=list(c), energy=en, range=r, mask=m, specular=s) for n, at, to, a, e, c, en, r, m, s in rear.REAL]


if __name__ == "__main__":
    try:
        a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; import rear; rear.build(); bake(int(a[0]) if a else 48, a[1] if len(a) > 1 else "CPU"); rc = 0
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
