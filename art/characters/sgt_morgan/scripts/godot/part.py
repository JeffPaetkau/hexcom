"""One part of Sgt. Morgan, from its cache to a game mesh and three textures. Run by scripts/export_godot.py:

  blender -b --python scripts/godot/part.py -- <part> [--geometry] [--unwrap] [--bake] [--size 4096] [--tris 60000] [--device OPTIX|CPU]

  --geometry   cache/parts/<part>.blend -> cache/godot/parts/<part>_raw.blend: one decimated, skinned mesh in the rest pose
  --unwrap     that, less the faces nobody can see (its neighbours' _raw.blend count), with a UV map -> <part>_low.blend
  --bake       that mesh and the part's full meshes -> cache/godot/parts/<part>_{base,orm,normal}.png

How it is fast. Cycles bakes one object at a time and starts a session for each: scene, trees and textures loaded again. So
everything is baked from ONE joined full mesh onto ONE joined game mesh: three sessions a part, whatever the number of objects.
Joining breaks materials that read the object (its coordinates, its Object Info random number, its custom properties, world
position), so those four are written into the full mesh as attributes and the nodes re-pointed at them (`detach_materials`).

How layers stay apart. A ray from a strap must not find the pouch above it. Objects whose boxes overlap are moved to different
levels, LEVEL metres apart along X, in the full and the game mesh alike; at each level every other object stands in as an
occluder, so contact dirt and occlusion are those of the assembled soldier.

Rest pose throughout: a new hero pose alone never needs a new bake.
"""
import json, math, os, sys, time
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE); PROJECT = os.path.dirname(SCR)
for p in (HERE, SCR, os.path.join(SCR, "parts"), os.path.join(SCR, "stages")):
    sys.path.insert(0, p)
from lib import env  # noqa: E402
from table import PARTS, OUT  # noqa: E402

LEVEL = 3.0
STRIP = {"SUBSURF", "SOLIDIFY", "BEVEL", "WEIGHTED_NORMAL", "NODES"}
T0 = time.time()


def say(*a):
    print("[part]", f"{time.time() - T0:6.1f}", *a, flush=True)


def tri_count(me):
    return len(me.loops) - 2 * len(me.polygons)


# ------------------------------------------------------------------------------------------------ loading

def load(part):
    import common as C
    body, rig = C.open_base()
    if part == "carbine":
        path = os.path.join(PROJECT, "cache", "parts", "carbine.blend")
        with bpy.data.libraries.load(path, link=False) as (src, dst):
            dst.collections = [c for c in src.collections if c == "Part.Carbine"]
        coll = dst.collections[0]
        bpy.context.scene.collection.children.link(coll)
    else:
        coll = C.load_part(part, rig)
    rig.data.pose_position = "REST"
    for im in bpy.data.images:
        if im.source == "FILE" and im.packed_file is None and im.filepath and not os.path.exists(bpy.path.abspath(im.filepath)):
            alt = os.path.join(PROJECT, "cache", im.filepath.replace("\\", "/").lstrip("/"))
            if os.path.exists(alt):
                im.filepath = alt; im.reload()
            else:
                say("IMAGE MISSING", im.name, im.filepath)
    bpy.context.view_layer.update()
    drop = PARTS[part].get("drop", ())
    objs = [o for o in coll.all_objects if o.type == "MESH" and not o.hide_render and not o.name.startswith(tuple(drop) or ("\0",))]
    for o in objs:
        o.hide_viewport = False
        for m in o.modifiers:
            if m.type == "ARMATURE":
                m.show_viewport = False
    return rig, sorted(objs, key=lambda o: o.name)


def carbine_world():
    """The rifle as the hero pose holds it, turned only: which of its faces look up decides where dust lies."""
    from mathutils import Matrix
    M = Matrix(json.load(open(os.path.join(SCR, "stages", "hero_pose.json")))["carbine_frame"]["matrix_world"])
    return M.to_3x3().normalized().to_4x4()


def mesh_of(o, full):
    """The object's mesh with its modifiers (full), or without those that only round or thicken it, in the part's rest space."""
    shown = []
    if not full:
        for m in o.modifiers:
            if m.type in STRIP and m.show_viewport:
                m.show_viewport = False; shown.append(m)
        bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    e = o.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(e, preserve_all_data_layers=True, depsgraph=dg)
    for m in shown:
        m.show_viewport = True
    return me


def host_of(name, part):
    for k, h in PARTS[part].get("hosts", {}).items():
        if k in name:
            for s in ("L", "R"):
                h2 = h.replace("{s}", s)
                if f".{s}." in name and "{s}" in h:
                    return h2
            return h
    return None


def assign_levels(boxes, gap=.03):
    """boxes {name: (lo, hi)} -> {name: level}: two objects whose boxes come within gap of each other get different levels."""
    levels, out = [], {}
    for n in sorted(boxes, key=lambda n: -np.prod(boxes[n][1] - boxes[n][0] + .001)):
        lo, hi = boxes[n]
        for i, lv in enumerate(levels):
            if all((lo > h + gap).any() or (hi < l - gap).any() for l, h in lv):
                lv.append((lo, hi)); out[n] = i; break
        else:
            levels.append([(lo, hi)]); out[n] = len(levels) - 1
    return out


def coords(me):
    co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def put(me, name, data, kind="FLOAT", domain="POINT"):
    a = me.attributes.get(name)
    if a is not None:
        me.attributes.remove(a)
    a = me.attributes.new(name, kind, domain)
    a.data.foreach_set("vector" if kind == "FLOAT_VECTOR" else "value", np.asarray(data, np.float32).ravel())


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = name
    return ob


# ------------------------------------------------------------------------------------------------ the game mesh

def geometry(part, tris):
    P = PARTS[part]
    rig, objs = load(part)
    names = {o.name for o in objs}
    boxes, meshes = {}, {}
    for o in objs:
        if len(o.data.polygons) == 0 or host_of(o.name, part) in names:       # baked detail only (stitches, marks): no game mesh
            continue
        me = mesh_of(o, False)
        me.transform(o.matrix_world)
        co = coords(me)
        boxes[o.name] = (co.min(0), co.max(0)); meshes[o.name] = me
    level = {n: 0 for n in meshes} if P.get("flat") else assign_levels(boxes)
    made, keep = [], []
    before = 0
    for n, me in meshes.items():
        src = bpy.data.objects[n]
        put(me, "gx_level", np.full(len(me.vertices), level[n]))
        ob = bpy.data.objects.new("Low." + n, me)
        bpy.context.scene.collection.objects.link(ob)
        for g in src.vertex_groups:
            ob.vertex_groups.new(name=g.name)
        ob.data.materials.clear()
        t = tri_count(me); before += t
        (keep if t <= P.get("keep_below", 260) or any(k in n for k in P.get("whole", ())) else made).append(ob)
    kept = sum(tri_count(o.data) for o in keep)
    say(part, len(meshes), "objects", before, "triangles;", len(keep), "small ones kept whole,", kept, "; levels", max(level.values()) + 1)
    # decimated in classes, each class as one mesh, so triangles go where the shape needs them rather than evenly
    classes = P.get("shares", {"": 1.0})
    groups = {k: [] for k in classes}
    for o in made:
        k = max((k for k in classes if k in o.name[4:]), key=len, default="")
        groups.setdefault(k, []).append(o)
    share = sum(classes.get(k, 1.0) for k, g in groups.items() if g)
    out = list(keep)
    for k, g in groups.items():
        if not g:
            continue
        ob = join(g, "Low.class." + (k or "rest"))
        t = tri_count(ob.data); want = (tris - kept) * classes.get(k, 1.0) / share
        if want < t:
            m = ob.modifiers.new("D", "DECIMATE"); m.ratio = want / t; m.use_collapse_triangulate = True
            bpy.context.view_layer.objects.active = ob
            bpy.ops.object.modifier_apply(modifier="D")
        say("  class", repr(k), len(g), "objects", t, "->", tri_count(ob.data))
        out.append(ob)
    low = join(out, "Low." + part)
    me = low.data
    # tidy: loose bits and slivers left by the decimation
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.dissolve_degenerate(threshold=1e-6)
    bpy.ops.mesh.delete_loose()
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.quads_convert_to_tris()
    for uv in list(me.uv_layers):
        pass
    bpy.ops.object.mode_set(mode="OBJECT")
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    for n in [a.name for a in me.attributes if not a.is_internal and not a.is_required and a.name != "gx_level"]:
        a = me.attributes.get(n)
        if a is not None and a.name not in ("position", ".edge_verts", ".corner_vert", ".corner_edge", "material_index", "sharp_face", "sharp_edge"):
            me.attributes.remove(a)
    if low.vertex_groups:                                                   # four bones a vertex, normalised
        bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    low.parent = None
    json.dump({"triangles_raw": tri_count(me), "source_triangles": before, "objects": len(meshes), "levels": level, "geometry_s": round(time.time() - T0, 1)},
              open(os.path.join(OUT, part + "_low.json"), "w"), indent=1)
    bpy.data.libraries.write(os.path.join(OUT, part + "_raw.blend"), {low}, fake_user=True)


def fetch(part, kind):
    """The game mesh object of a part, linked into the scene; kind raw (decimated) or low (culled and unwrapped). None if not built."""
    f = os.path.join(OUT, f"{part}_{kind}.blend")
    if not os.path.exists(f):
        return None
    with bpy.data.libraries.load(f, link=False) as (s, d):
        d.objects = ["Low." + part]
    return d.objects[0]


def tri_array(me):
    t = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", t)
    return t.reshape(-1, 3)


def posed(ob, bones, H):
    """The mesh's vertices in the hero pose, through its own weights."""
    at = {n: i for i, n in enumerate(bones)}; col = [at.get(g.name, -1) for g in ob.vertex_groups]
    W = np.zeros((len(ob.data.vertices), len(bones)), np.float32)
    for v in ob.data.vertices:
        for g in v.groups:
            if col[g.group] >= 0:
                W[v.index, col[g.group]] = g.weight
    n = W.sum(1); W[n < 1e-6, at["root"]] = 1; W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    return np.einsum("nij,nj->ni", (W @ H.reshape(len(bones), 16)).reshape(-1, 4, 4), np.c_[coords(ob.data), np.ones(len(W))])[:, :3]


def cull(part, low, bones, H, far=.35, rings=2):
    """Remove faces from which nothing outside can be seen, neither in the rest pose nor in the hero pose (backs of pouches, liners, the sleeve
    under a pad): no ray of 26 over either side travels `far` metres clear of this part and its neighbours. Two rings of faces round the
    visible ones are kept for movement. (By the rest pose alone the sleeve had a hole beside the shoulder cap once he held the rifle.)"""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    objs = [low] + [o for o in (fetch(q, "raw") for q in PARTS[part].get("near", ())) if o is not None]
    T = tri_array(low.data); F, n0 = [], 0
    for o in objs:
        F.append(tri_array(o.data) + n0); n0 += len(o.data.vertices)
    F = np.concatenate(F).tolist()
    k = np.arange(26) + .5
    ph, z = np.pi * (1 + 5 ** .5) * k, 1 - .92 * k / 26                      # over the hemisphere, the steepest first
    D = np.stack([np.cos(ph) * np.sqrt(1 - z * z), np.sin(ph) * np.sqrt(1 - z * z), z], 1)
    seen = np.zeros(len(T), bool)
    for V in ([coords(o.data) for o in objs], [posed(o, bones, H) for o in objs]):
        P = V[0]; cast = BVHTree.FromPolygons(np.concatenate(V).tolist(), F, all_triangles=True).ray_cast
        c = P[T].mean(1); n = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
        h = np.where(np.abs(n[:, :1]) < .8, [[1., 0, 0]], [[0, 1., 0]]); u = np.cross(n, h); u /= np.maximum(np.linalg.norm(u, axis=1, keepdims=True), 1e-9); w = np.cross(n, u)
        for sgn in (1, -1):
            for i in np.flatnonzero(~seen):
                R = D[:, :1] * u[i] + D[:, 1:2] * w[i] + D[:, 2:] * n[i] * sgn
                o = Vector(c[i] + n[i] * sgn * 6e-4)
                for d in R.tolist():
                    if cast(o, Vector(d), far)[0] is None:
                        seen[i] = True; break
    keep = seen
    for _ in range(rings):
        vis = np.zeros(len(low.data.vertices), bool); vis[T[keep].ravel()] = True
        keep = vis[T].any(1)
    import bmesh
    bm = bmesh.new(); bm.from_mesh(low.data); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.flatnonzero(~keep)], context="FACES")
    bm.to_mesh(low.data); bm.free()
    say(part, "hidden faces removed:", int((~keep).sum()), "of", len(keep))


def unwrap(part):
    P = PARTS[part]
    import common as C
    body, rig = C.open_base(); C.apply_hero_pose(rig); bpy.context.view_layer.update()
    bones = [b.name for b in rig.data.bones]; H = np.array([rig.pose.bones[n].matrix @ rig.data.bones[n].matrix_local.inverted() for n in bones])
    C.rest_pose(rig)
    low = fetch(part, "raw"); me = low.data
    bpy.context.scene.collection.objects.link(low)
    bpy.ops.object.select_all(action="DESELECT"); low.select_set(True); bpy.context.view_layer.objects.active = low
    if P.get("cull", True) and part != "carbine":
        cull(part, low, bones, H)
    me.uv_layers.new(name="UVMap")
    if me.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    bpy.ops.object.shade_smooth()
    if P.get("sharp", 0):
        me.set_sharp_from_angle(angle=math.radians(P["sharp"]))
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(P.get("uv_angle", 66)), island_margin=0.0, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(shape_method="CONVEX", rotate=True, margin_method="ADD", margin=4.0 / P["size"], scale=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv)
    t3 = uv.reshape(-1, 3, 2); d1, d2 = t3[:, 1] - t3[:, 0], t3[:, 2] - t3[:, 0]
    fill = np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]).sum() / 2
    area = sum(p.area for p in me.polygons)
    px_mm = P["size"] * math.sqrt(fill / area) / 1000
    say(part, tri_count(me), "triangles, UV fill", round(float(fill), 3), "texels per mm", round(px_mm, 2))
    f = os.path.join(OUT, part + "_low.json"); info = json.load(open(f))
    info.update(triangles=tri_count(me), uv_fill=round(float(fill), 3), texels_per_mm=round(px_mm, 2), unwrap_s=round(time.time() - T0, 1))
    json.dump(info, open(f, "w"), indent=1)
    bpy.data.libraries.write(os.path.join(OUT, part + "_low.blend"), {low}, fake_user=True)


# ------------------------------------------------------------------------------------------------ the full mesh and its materials

COLOURS = {}                                                        # full_mesh() -> detach_materials(): the colour attributes of the part


def hash_name(name):
    """Object Info's Random, as Blender makes it from the object's name."""
    i = 0
    for c in name.encode():
        i = (i * 37 + c) & 0xffffffff
    rot = lambda x, k: ((x << k) | (x >> (32 - k))) & 0xffffffff
    a = b = c = (0xdeadbeef + (2 << 2) + 13) & 0xffffffff
    a = (a + i) & 0xffffffff
    for x, y, z, k in ((0, 1, 2, 14), (1, 2, 0, 11), (2, 0, 1, 25), (0, 1, 2, 16), (1, 2, 0, 4), (2, 0, 1, 14), (0, 1, 2, 24)):
        v = [a, b, c]                                                       # final(a, b, c) of lookup3
        # c ^= b; c -= rot(b,14); a ^= c; a -= rot(c,11); ...
        t, s = {(0, 1, 2): (2, 1), (1, 2, 0): (0, 2), (2, 0, 1): (1, 0)}[(x, y, z)]
        v[t] = ((v[t] ^ v[s]) - rot(v[s], k)) & 0xffffffff
        a, b, c = v
    return c / 0xffffffff


def full_mesh(part, objs, level):
    from mathutils import Matrix
    names = {o.name for o in objs}
    props = sorted({k for o in objs for k in o.keys() if isinstance(o[k], (int, float)) and k.startswith("wear")})
    asked = set()                                                        # attributes whose Alpha is read: 1 where the object has them, else 0

    def ask(nt, seen):
        for n in nt.nodes:
            if n.type == "ATTRIBUTE" and n.outputs["Alpha"].is_linked:
                asked.add((n.attribute_type, n.attribute_name))
            if n.type == "GROUP" and n.node_tree and n.node_tree.name not in seen:
                seen.add(n.node_tree.name); ask(n.node_tree, seen)
    for m in {s.material for o in objs for s in o.material_slots if s.material and s.material.node_tree}:
        ask(m.node_tree, set())
    # colour attributes some objects lack: Cycles reads a missing one as nothing, alpha 0, but joining would fill it with white
    colours = {a.name: (a.data_type, a.domain) for o in objs for a in o.data.color_attributes}
    COLOURS.update(colours)
    out, occl = [], []
    turn = carbine_world() if part == "carbine" else Matrix.Identity(4)
    for o in objs:
        me = mesh_of(o, True)
        if len(me.polygons) == 0:
            bpy.data.meshes.remove(me); continue
        lv = level.get(host_of(o.name, part) if host_of(o.name, part) in names else o.name, 0)
        n = len(me.vertices)
        put(me, "gx_objco", coords(me), "FLOAT_VECTOR")
        nn = np.empty(n * 3, np.float32); me.vertex_normals.foreach_get("vector", nn)
        put(me, "gx_objn", nn, "FLOAT_VECTOR")
        me.transform(turn @ o.matrix_world)
        put(me, "gx_pos", coords(me), "FLOAT_VECTOR")
        put(me, "gx_rand", np.full(n, hash_name(o.name)))
        for k, (kind, domain) in colours.items():
            if me.attributes.get(k) is None:
                a = me.attributes.new(k, kind, domain); a.data.foreach_set("color", np.zeros(len(a.data) * 4, np.float32))
        for kind, k in asked:
            if k in colours:
                continue
            put(me, "gxhas_" + k, np.full(n, float((k in o.keys()) if kind == "OBJECT" else (me.attributes.get(k) is not None))))
        for k in props:
            put(me, k, np.full(n, float(o.get(k, 0.0))))
        ob = bpy.data.objects.new("Full." + o.name, me)
        bpy.context.scene.collection.objects.link(ob)
        plain = bpy.data.objects.new("Occ." + o.name, me.copy())
        occl.append((lv, plain))
        for v in (me,):
            v.transform(Matrix.Translation((lv * LEVEL, 0, 0)))
        out.append(ob)
    full = join(out, "Full." + part)
    return full, occl, turn


def soften_images(px_mm):
    """The library's fabrics carry 8 to 15 pixels a millimetre and the bake 2: one sample a texel then draws moire bands over every pouch.
    Each tiled image is averaged down to what the bake can hold. (UV.Paint images fit already.)"""
    from lib.mat_catalogue import __dict__ as cat
    native = {}
    for d in cat.values():
        if isinstance(d, dict):
            for k, v in d.items():
                if isinstance(k, str) and isinstance(v, dict) and isinstance(v.get("native_mm"), (int, float)):
                    native[k] = float(v["native_mm"])
    native["R000.cordura"] = 125.0                                       # as carrier_mat.py and shirt_mat.py lay it
    n = 0
    for im in bpy.data.images:
        a = im.get("lib_asset") or (".".join(im.name.split(".")[2:-1]) if im.name.startswith("Lib.Img.") else None)
        if a not in native or a.startswith("R002") or not im.size[0]:
            continue
        w, h = im.size
        W = max(8, round(native[a] * px_mm * .75)); H = max(8, round(W * h / w))
        if W >= w * .8:
            continue
        px = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(h, w, 4)
        srgb = im.colorspace_settings.name == "sRGB"
        if srgb:
            px[..., :3] = np.where(px[..., :3] <= .04045, px[..., :3] / 12.92, ((px[..., :3] + .055) / 1.055) ** 2.4)
        for ax, m in ((0, H), (1, W)):                                   # exact area average along one axis, by running sums
            q = np.moveaxis(px, ax, 0); k = q.shape[0]
            c = np.concatenate([np.zeros((1,) + q.shape[1:], np.float64), np.cumsum(q, 0, dtype=np.float64)])
            e = np.linspace(0, k, m + 1); i = np.minimum(e.astype(int), k - 1); t = (e - i).reshape(-1, *[1] * (q.ndim - 1))
            v = c[i] * (1 - t) + c[i + 1] * t
            px = np.moveaxis((np.diff(v, axis=0) * m / k).astype(np.float32), 0, ax)
        if srgb:
            px[..., :3] = np.where(px[..., :3] <= .0031308, px[..., :3] * 12.92, 1.055 * np.maximum(px[..., :3], 0) ** (1 / 2.4) - .055)
        cs = im.colorspace_settings.name
        new = bpy.data.images.new(im.name + ".soft", W, H, alpha=False, float_buffer=False); new.colorspace_settings.name = cs
        new.pixels.foreach_set(np.ascontiguousarray(px).ravel()); new.pack()
        im.user_remap(new); n += 1
    say("fabric images softened:", n)


def detach_materials(mats):
    """Re-point every node that reads the object at the attributes full_mesh() stored. Groups are copied once."""
    done = {}

    def attr(nt, name, x):
        a = nt.nodes.new("ShaderNodeAttribute"); a.attribute_type = "GEOMETRY"; a.attribute_name = name
        return a.outputs[x]

    def walk(nt):
        for n in list(nt.nodes):
            if n.type == "GROUP" and n.node_tree:
                g = done.get(n.node_tree.name)
                if g is None:
                    g = n.node_tree.copy(); done[n.node_tree.name] = done[g.name] = g
                    walk(g)
                n.node_tree = g
            swap = {"TEX_COORD": {"Object": ("gx_objco", "Vector"), "Normal": ("gx_objn", "Vector")}, "NEW_GEOMETRY": {"Position": ("gx_pos", "Vector")},
                    "OBJECT_INFO": {"Random": ("gx_rand", "Fac")}}.get(n.type, {})
            for s, (name, x) in swap.items():
                if n.type == "TEX_COORD" and s == "Object" and n.object is not None:
                    continue
                o = n.outputs[s]
                if o.is_linked:
                    src = attr(nt, name, x)
                    for l in list(o.links):
                        nt.links.new(src, l.to_socket)
            if n.type == "ATTRIBUTE" and not n.attribute_name.startswith("gx"):
                if n.outputs["Alpha"].is_linked and n.attribute_name not in COLOURS:      # "has this object the attribute?": joined, every object would
                    src = attr(nt, "gxhas_" + n.attribute_name, "Fac")
                    for l in list(n.outputs["Alpha"].links):
                        nt.links.new(src, l.to_socket)
                if n.attribute_type == "OBJECT":
                    n.attribute_type = "GEOMETRY"
    for m in mats:
        if m.use_nodes:
            walk(m.node_tree)
        else:
            m.use_nodes = True


SPEC = {"BSDF_PRINCIPLED": ("Base Color", "Roughness", "Metallic"), "BSDF_DIFFUSE": ("Color", 1.0, 0.0), "BSDF_GLOSSY": ("Color", "Roughness", 1.0),
        "BSDF_ANISOTROPIC": ("Color", "Roughness", 1.0), "SUBSURFACE_SCATTERING": ("Color", .5, 0.0), "BSDF_TRANSLUCENT": ("Color", .8, 0.0),
        "BSDF_SHEEN": ("Color", .9, 0.0), "BSDF_TRANSPARENT": ("Color", .5, 0.0), "BSDF_REFRACTION": ("Color", "Roughness", 0.0),
        "BSDF_GLASS": ("Color", "Roughness", 0.0), "EMISSION": ("Color", 1.0, 0.0)}


def emit_copy(mat, ch, ao_dist, back, cache):
    """A copy of mat whose every BSDF glows its base colour (ch 'base'), or occlusion, roughness and metallic as one colour ('orm')."""
    def has(nt):
        return any(n.type in SPEC or (n.type == "GROUP" and n.node_tree and has(n.node_tree)) for n in nt.nodes)

    def value(nt, n, what):
        s = n.inputs.get(what) if isinstance(what, str) else None
        if s is None:
            return None, float(what) if not isinstance(what, str) else 0.0
        return (s.links[0].from_socket, None) if s.is_linked else (None, s.default_value)

    def walk(nt):
        L = nt.links.new
        for n in list(nt.nodes):
            if n.type == "GROUP" and n.node_tree and has(n.node_tree):
                key = (n.node_tree.name, ch)
                if key not in cache:
                    cache[key] = n.node_tree.copy(); walk(cache[key])
                n.node_tree = cache[key]
                continue
            spec = SPEC.get(n.type)
            if spec is None:
                continue
            em = nt.nodes.new("ShaderNodeEmission")
            if ch == "base":
                src, v = value(nt, n, spec[0])
                al, av = value(nt, n, "Alpha") if n.type == "BSDF_PRINCIPLED" else (None, 1.0)
                if al is not None and back is not None:                  # worn paint: what shows through is the metal it lies on
                    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
                    L(al, mx.inputs["Factor"]); mx.inputs[6].default_value = (*back, 1)
                    if src is not None:
                        L(src, mx.inputs[7])
                    else:
                        mx.inputs[7].default_value = tuple(v)
                    L(mx.outputs[2], em.inputs[0])
                elif src is not None:
                    L(src, em.inputs[0])
                else:
                    em.inputs[0].default_value = (*tuple(v)[:3], 1)
            else:
                c = nt.nodes.new("ShaderNodeCombineColor")
                ao = nt.nodes.new("ShaderNodeAmbientOcclusion"); ao.samples = 16; ao.inputs["Distance"].default_value = ao_dist
                L(ao.outputs["AO"], c.inputs[0])
                for i in (1, 2):
                    src, v = value(nt, n, spec[i])
                    if src is not None:
                        L(src, c.inputs[i])
                    else:
                        c.inputs[i].default_value = v
                L(c.outputs[0], em.inputs[0])
            for l in list(n.outputs[0].links):
                L(em.outputs[0], l.to_socket)
            nt.nodes.remove(n)
    m = mat.copy(); m.name = f"{mat.name}.__{ch}"
    walk(m.node_tree)
    for n in m.node_tree.nodes:
        if n.type == "OUTPUT_MATERIAL":
            for l in list(n.inputs["Displacement"].links):
                m.node_tree.links.remove(l)
    return m


def specular_of(mats, me):
    """Mean Specular IOR Level over the full mesh, by area: Godot's metallic_specular is one number a material."""
    area = np.zeros(max(1, len(mats)))
    a = np.empty(len(me.polygons), np.float32); me.polygons.foreach_get("area", a)
    i = np.empty(len(me.polygons), np.int32); me.polygons.foreach_get("material_index", i)
    np.add.at(area, np.clip(i, 0, len(mats) - 1), a)
    v = []
    for m in mats:
        b = [n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"] if m and m.use_nodes else []
        v.append(b[0].inputs["Specular IOR Level"].default_value if b and not b[0].inputs["Specular IOR Level"].is_linked else .4)
    return float((np.array(v) * area[:len(v)]).sum() / max(area.sum(), 1e-9))


def bake(part, size, device):
    from mathutils import Matrix
    P = PARTS[part]
    info = json.load(open(os.path.join(OUT, part + "_low.json")))
    level = info["levels"]
    rig, objs = load(part)
    full, occl, turn = full_mesh(part, objs, level)
    say(part, "full mesh", tri_count(full.data), "triangles")
    for o in list(bpy.data.objects):
        if o not in (full, rig) and not o.name.startswith("Occ."):
            bpy.data.objects.remove(o, do_unlink=True)
    low = fetch(part, "low")
    bpy.context.scene.collection.objects.link(low)
    lv = np.empty(len(low.data.vertices), np.float32); low.data.attributes["gx_level"].data.foreach_get("value", lv); lv = np.round(lv)
    low.data.transform(turn)
    co = coords(low.data).copy(); co[:, 0] += lv * LEVEL
    low.data.vertices.foreach_set("co", co.ravel()); low.data.update()
    # occluders: at every level, the part's other objects, and the game meshes of the parts round it
    grey = bpy.data.materials.new("gx_grey")
    levels = sorted(set(level.values()) | {0})
    for l, o in occl:
        o.data.materials.clear(); o.data.materials.append(grey)
    others = []
    for q in P.get("near", ()):
        o = fetch(q, "raw")
        if o is not None:
            o.data.materials.clear(); o.data.materials.append(grey); others.append(o)
    n = 0
    for k in levels:
        for l, o in occl + [(-1, o) for o in others]:
            if l == k:
                continue
            i = bpy.data.objects.new("OccI", o.data); i.matrix_world = Matrix.Translation((k * LEVEL, 0, 0))
            bpy.context.scene.collection.objects.link(i); i.hide_select = True; n += 1
    say(part, len(levels), "levels,", n, "occluders")
    mats = [s.material for s in full.material_slots]
    for i, m in enumerate(mats):
        if m is None:
            full.material_slots[i].material = mats[i] = bpy.data.materials.new(f"gx_plain{i}")
    spec = specular_of(mats, full.data)
    detach_materials(set(mats))
    soften_images(info["texels_per_mm"] * size / P["size"])
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    os.environ["SGT_DEVICE"] = device
    dev = env.use_device(sc)
    sc.cycles.use_denoising = False; sc.cycles.use_adaptive_sampling = False
    sc.render.use_persistent_data = False
    # world: nothing, so only what we ask for is there
    if sc.world:
        sc.world.use_nodes = False; sc.world.color = (0, 0, 0)
    gm = bpy.data.materials.new("gx_target"); gm.use_nodes = True
    tex = gm.node_tree.nodes.new("ShaderNodeTexImage"); gm.node_tree.nodes.active = tex
    low.data.materials.clear(); low.data.materials.append(gm)
    b = sc.render.bake
    b.margin = 16; b.margin_type = "EXTEND"
    back = P.get("under")
    stats = {"device": dev, "size": size, "specular": round(spec, 3), "passes": {}}
    for ch in ("base", "orm", "normal"):
        t = time.time()
        img = bpy.data.images.new(f"{part}.{ch}", size, size, alpha=False, float_buffer=False)
        img.generated_color = {"base": (.05, .05, .045, 1), "orm": (1, .8, 0, 1), "normal": (.5, .5, 1, 1)}[ch]
        if ch != "base":
            img.colorspace_settings.name = "Non-Color"
        tex.image = img
        if ch != "normal":
            cache = {}
            copies = {m.name: emit_copy(m, ch, P.get("ao", .05), back, cache) for m in set(mats)}
            for i, m in enumerate(mats):
                full.material_slots[i].material = copies[m.name]
        else:
            for i, m in enumerate(mats):
                full.material_slots[i].material = m
        bpy.ops.object.select_all(action="DESELECT")
        full.select_set(True); low.select_set(True)
        bpy.context.view_layer.objects.active = low
        sc.cycles.samples = {"base": 6, "orm": 6, "normal": 8}[ch]
        kw = dict(use_selected_to_active=True, use_cage=True, cage_extrusion=P.get("extrude", .003), max_ray_distance=P.get("reach", .010), margin=16, use_clear=False)
        bpy.ops.object.bake(type="NORMAL" if ch == "normal" else "EMIT", **({"normal_space": "TANGENT"} if ch == "normal" else {}), **kw)
        t1 = time.time()
        px = np.empty(size * size * 4, np.float32); img.pixels.foreach_get(px); q = px.reshape(-1, 4)
        if ch == "normal":                                                   # a ray that met the back of a surface: call it flat
            bad = q[:, 2] < .52
            q[bad, :3] = (.5, .5, 1); img.pixels.foreach_set(px); stats["normal_back_hits"] = round(float(bad.mean()), 4)
        img.filepath_raw = os.path.join(OUT, f"{part}_{ch}.png"); img.file_format = "PNG"; img.save()
        stats["passes"][ch] = {"bake_s": round(t1 - t, 1), "save_s": round(time.time() - t1, 1), "mean": [round(float(x), 4) for x in px.reshape(-1, 4)[:, :3].mean(0)]}
        say(part, ch, size, "px on", dev, stats["passes"][ch])
    stats["seconds"] = round(time.time() - T0, 1)
    json.dump(stats, open(os.path.join(OUT, part + "_bake.json"), "w"), indent=1)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    part = a[0]
    opt = lambda k, d: a[a.index(k) + 1] if k in a else d
    rc = 0
    try:
        os.makedirs(OUT, exist_ok=True)
        if "--geometry" in a:
            geometry(part, int(opt("--tris", PARTS[part]["tris"])))
        if "--unwrap" in a:
            unwrap(part)
        if "--bake" in a:
            bake(part, int(opt("--size", PARTS[part]["size"])), opt("--device", "OPTIX"))
        say(part, "done")
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
