"""The game files from the finished parts: morgan.glb (skeleton, skinned meshes, sockets, clips) and one .glb per weapon. Seconds, no baking.

  blender -b --python scripts/godot/figure.py -- --out <folder>

morgan.glb   Morgan.Rig (MPFB's 163 bones under their own names, then one bone `socket.<name>` per entry of scripts/stages/sockets.json
             "body"), a skinned mesh Morgan.<Part> per part, Morgan.Head with its shape keys, Morgan.Hair, and the clips Rest, Hero, Walk, Idle.
rifle.glb    not skinned. Its origin is the grip: the root node IS the frame hand_R, so hung on the bone socket.hand_R with no offset it sits
             in his right hand. Children: Rifle.Mesh, and the empties hand_L, stock, ready, back, muzzle. To hang it anywhere else, put the
             weapon's node of that name on the body's socket of that name.
No textures in either: materials.py writes them beside, with a Godot material per name.
"""
import json, os, sys, time
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE); PROJECT = os.path.dirname(SCR)
for p in (HERE, SCR, os.path.join(SCR, "parts"), os.path.join(SCR, "stages")):
    sys.path.insert(0, p)
import common as C, head_scan as HS, motion  # noqa: E402
import folds as FO  # noqa: E402
import part as PT  # noqa: E402
from table import PARTS, OUT, SKIN  # noqa: E402

SOCKETS = os.path.join(SCR, "stages", "sockets.json")
T0 = time.time()


def say(*a):
    print("[figure]", f"{time.time() - T0:6.1f}", *a, flush=True)


def frame(d):
    q = d["quaternion_xyzw"]
    return Matrix.Translation(d["position"]) @ Quaternion((q[3], *q[:3])).to_matrix().to_4x4()


def add_sockets(rig, body):
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    eb = rig.data.edit_bones
    for name, s in body.items():
        p = eb[s["bone"]]
        b = eb.new("socket." + name)
        b.head, b.tail = (0, 0, 0), (0, .05, 0)
        b.parent = p; b.use_connect = False; b.use_deform = False
        b.matrix = p.matrix @ frame(s)
    bpy.ops.object.mode_set(mode="OBJECT")
    say("sockets:", ", ".join(f"{n} on {s['bone']}" for n, s in body.items()))


def plain(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_backface_culling = False
    return m


def weights(ob, bones):
    W = np.zeros((len(ob.data.vertices), len(bones)), np.float32); at = {n: i for i, n in enumerate(bones)}
    col = [at.get(g.name, -1) for g in ob.vertex_groups]
    for v in ob.data.vertices:
        for g in v.groups:
            if col[g.group] >= 0:
                W[v.index, col[g.group]] = g.weight
    return W / np.maximum(W.sum(1, keepdims=True), 1e-9)


def loose(me):
    """A label per vertex: which loose piece it belongs to."""
    T = PT.tri_array(me); lab = np.arange(len(me.vertices))
    while True:
        m = lab[T].min(1); new = lab.copy()
        for k in range(3):
            np.minimum.at(new, T[:, k], m)
        new = new[new]
        if (new == lab).all():
            return np.unique(lab, return_inverse=True)[1]
        lab = new


def reskin(ob, part, bones, H):
    """The game's own weights (SKIN in table.py), and the rest shape that goes with them.

    move     a bone's share given to another: a plate carrier does not follow the neck, a scarf does not follow the skull
    rigid    loose pieces smaller than this (metres) are hard in life: one set of weights for the whole piece, its strongest bone(s)
    folds    normals from the hero pose where the cloth folds through itself in the rest pose (black flecks otherwise)
    The parts are sculpted in the hero pose and carried back to rest through their first weights. So after a change of weights the rest shape
    is solved again: posed as the hero, every vertex lies exactly where the part's script put it. H: each bone's hero matrix, rest to posed."""
    rule = SKIN.get(part, {}); me = ob.data; W0 = weights(ob, bones); W = W0.copy()
    for a, b in rule.get("move", {}).items():
        for i, n in enumerate(bones):
            if n == a or (a.endswith("*") and n.startswith(a[:-1])):
                t = b.replace("{s}", n[-1]); W[:, bones.index(t)] += W[:, i]; W[:, i] = 0
    n_hard = 0
    if rule.get("rigid"):
        inv = loose(me); k = inv.max() + 1; co = PT.coords(me)
        lo = np.full((k, 3), 9.); hi = -lo
        np.minimum.at(lo, inv, co); np.maximum.at(hi, inv, co)
        mean = np.zeros((k, len(bones))); np.add.at(mean, inv, W); mean /= np.bincount(inv)[:, None]
        np.put_along_axis(mean, np.argsort(-mean, axis=1)[:, rule.get("bones", 1):], 0, axis=1); mean /= np.maximum(mean.sum(1, keepdims=True), 1e-9)
        hard = np.linalg.norm(hi - lo, axis=1) < rule["rigid"]; n_hard = int(hard.sum())
        W = np.where(hard[inv][:, None], mean[inv], W)
    np.put_along_axis(W, np.argsort(-W, axis=1)[:, 4:], 0, axis=1); W[W < .004] = 0; W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    co = np.c_[PT.coords(me), np.ones(len(W))]; Hf = H.reshape(len(bones), 16)
    posed = np.einsum("nij,nj->ni", (W0 @ Hf).reshape(-1, 4, 4), co)
    back = np.einsum("nij,nj->ni", np.linalg.inv((W @ Hf).reshape(-1, 4, 4)), posed)[:, :3]
    moved = np.linalg.norm(back - co[:, :3], axis=1)
    me.vertices.foreach_set("co", back.astype(np.float32).ravel()); me.update()
    if rule.get("folds"):
        T = PT.tri_array(me); M = (W @ Hf).reshape(-1, 4, 4)[:, :3, :3]; n0 = FO.normals(back, T); want = FO.normals(posed[:, :3], T)
        got = np.einsum("nij,nj->ni", M, n0); got /= np.maximum(np.linalg.norm(got, axis=1, keepdims=True), 1e-9)
        bad = (got * want).sum(1) < .77                                      # 40 degrees out: cloth that passes through itself only in the rest pose
        n0[bad] = np.einsum("nij,nj->ni", np.linalg.inv(M[bad]), want[bad]); n0 /= np.maximum(np.linalg.norm(n0, axis=1, keepdims=True), 1e-9)
        me.normals_split_custom_set_from_vertices(n0.astype(np.float32)); say(part, int(bad.sum()), "normals taken from the hero pose")
    ob.vertex_groups.clear()
    for i, n in enumerate(bones):
        idx = np.flatnonzero(W[:, i])
        if len(idx):
            g = ob.vertex_groups.new(name=n); q = np.round(W[idx, i], 3)
            for w in np.unique(q):
                g.add(idx[q == w].tolist(), float(w), "REPLACE")
    say(part, n_hard, "hard pieces; rest shape moved by up to", round(float(moved.max()) * 1000, 1), "mm, 99 % under", round(float(np.percentile(moved, 99)) * 1000, 1))


def shade(objs, name, tris_wanted, rig=None, inset=.0012, sink=0.0):
    """A light copy that casts the shadows (import.gd sets it so): seven lamps draw him again every frame, and 500k triangles each cost 8 ms.
    Pulled in a millimetre, so that its coarser faces do not shade the real ones they stand in for."""
    copies = []
    for o in objs:
        c = o.copy(); c.data = o.data.copy(); c.modifiers.clear(); bpy.context.scene.collection.objects.link(c); copies.append(c)
        while c.data.uv_layers:
            c.data.uv_layers.remove(c.data.uv_layers[0])
        c.data.materials.clear()
    ob = PT.join(copies, name); me = ob.data
    n = np.empty(len(me.vertices) * 3, np.float32); me.vertex_normals.foreach_get("vector", n)
    before = PT.tri_count(me)
    m = ob.modifiers.new("D", "DECIMATE"); m.ratio = min(1.0, tris_wanted / before); m.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob; bpy.ops.object.modifier_apply(modifier="D")
    me = ob.data; co = PT.coords(me); n = np.empty(len(co) * 3, np.float32); me.vertex_normals.foreach_get("vector", n)
    co = co - n.reshape(-1, 3) * inset
    if sink:                                                       # the soles reach into the floor, so no light creeps under them
        co[co[:, 2] < co[:, 2].min() + .012, 2] -= sink
    me.vertices.foreach_set("co", co.astype(np.float32).ravel()); me.update()
    me.materials.append(plain("Morgan.Shade"))
    if rig is not None:
        bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
        bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4); bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
        ob.parent = rig; m = ob.modifiers.new("Armature", "ARMATURE"); m.object = rig
    ob.name = ob.data.name = name
    say(name, "casts the shadows:", before, "->", PT.tri_count(me), "triangles")
    return ob


def soles(boots, bones, H, frames):
    """Where each boot meets the floor in the hero pose: the outline of its lowest 7 mm, as points in the foot bone's own frame. The game lays a
    contact shadow under it (ContactShadow.cs)."""
    from mathutils.geometry import convex_hull_2d
    co = PT.posed(boots, bones, H); floor = co[:, 2].min(); out = {}
    for s, sign in (("L", 1), ("R", -1)):
        P = co[(co[:, 0] * sign > 0) & (co[:, 2] < floor + .007)]
        ring = P[convex_hull_2d([Vector(p[:2]) for p in P])]
        step = np.linalg.norm(np.diff(ring, axis=0, append=ring[:1]), axis=1); at = np.r_[0, np.cumsum(step)]; closed = np.r_[ring, ring[:1]]
        t = np.arange(24) / 24 * at[-1]; ring = np.stack([np.interp(t, at, closed[:, k]) for k in range(2)] + [np.full(24, floor)], 1)
        M = frames["foot." + s].inverted()
        out["foot." + s] = [[round(float(x), 4) for x in M @ Vector(p)] for p in ring]
    return out


def export(path, objs, **kw):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.hide_set(False); o.hide_viewport = False; o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=False, export_texcoords=True, export_normals=True,
                              export_tangents=True, export_materials="EXPORT", export_image_format="NONE", export_yup=True, export_cameras=False, export_lights=False, **kw)
    say("wrote", path, round(os.path.getsize(path) / 1e6, 1), "MB")


def main(out):
    os.makedirs(out, exist_ok=True)
    sock = json.load(open(SOCKETS, encoding="utf-8"))
    body, rig = C.open_base()
    keep = {body.name, rig.name}
    head = C.load_part("head", rig)
    HS.on_assemble(body, rig, head)
    ready = [o for o in head.all_objects if o.get("sgt_game") == "ready"]
    for o in list(bpy.data.objects):
        if o.name not in keep and o not in ready:
            bpy.data.objects.remove(o, do_unlink=True)
    C.apply_hero_pose(rig); bpy.context.view_layer.update()
    bones = [b.name for b in rig.data.bones]
    H = np.array([rig.pose.bones[n].matrix @ rig.data.bones[n].matrix_local.inverted() for n in bones])
    feet = {n: rig.pose.bones[n].matrix.copy() for n in ("foot.L", "foot.R")}
    C.rest_pose(rig)
    rig.data.pose_position = "REST"
    tris = {}
    figure = []
    for p in PARTS:
        if p == "carbine":
            continue
        low = PT.fetch(p, "low")
        if low is None:
            say("MISSING", p); continue
        bpy.context.scene.collection.objects.link(low)
        low.name = low.data.name = "Morgan." + p.capitalize()
        low.data.materials.clear(); low.data.materials.append(plain(low.name))
        reskin(low, p, bones, H)
        low.parent = rig
        m = low.modifiers.new("Armature", "ARMATURE"); m.object = rig
        a = low.data.attributes.get("gx_level")
        if a:
            low.data.attributes.remove(a)
        tris[p] = PT.tri_count(low.data); figure.append(low)
    outline = soles(next(o for o in figure if o.name == "Morgan.Boots"), bones, H, feet)
    casts = shade(figure, "Morgan.Shade", 60000, rig, sink=.02)
    # his own skin shows nowhere but at the head, which brings its neck: the body stays out
    bpy.data.objects.remove(body, do_unlink=True)
    for o in ready:
        o.hide_render = o.hide_viewport = False
        o.data.uv_layers[0].name = "UVMap"
        for m in o.modifiers:
            if m.type == "ARMATURE":
                m.object = rig
    if os.path.exists(os.path.join(PROJECT, "cache", "scanhead", "engine", "installed.json")) or os.environ.get("SGT_HEADPARTS"):     # hair, lashes and eyes hang on the head bone (scanhead/engine.py)
        for o in [o for o in ready if any(k in o.name for k in (".Hair", ".Eye.", ".Lash."))]:
            ready.remove(o); bpy.data.objects.remove(o, do_unlink=True)
    hair = [o for o in ready if "Hair" in o.name]
    skin = sorted([o for o in ready if o not in hair], key=lambda o: "Skin" not in o.name)
    for name, g in (("Morgan.Head", skin), ("Morgan.Hair", hair)):
        if not g:
            continue
        ob = PT.join(g, name); ob.name = ob.data.name = name
        tris[name[7:].lower()] = PT.tri_count(ob.data); figure.append(ob)
    for m in {s.material for o in figure + [casts] for s in o.material_slots}:       # names only: no images, so the file stays small
        m.use_nodes = False
    say("triangles", tris, "total", sum(tris.values()))
    add_sockets(rig, sock["body"])
    rec = motion.add_actions(rig, bpy.data.objects["Morgan.Boots"])
    zs = max((o.matrix_world @ v.co).z for o in figure if o.name in ("Morgan.Head", "Morgan.Hair") for v in o.data.vertices)
    rec["rest_height_m"] = round(zs - rec["rest_sole_z_m"], 4); rec["triangles"] = sum(tris.values()); rec["triangles_by_part"] = tris; rec["soles"] = outline
    rig.data.pose_position = "POSE"
    export(os.path.join(out, "morgan.glb"), [rig] + figure + [casts], export_skins=True, export_all_influences=False, export_morph=True, export_morph_normal=True, export_morph_animation=False,
           export_animations=True, export_animation_mode="ACTIONS", export_force_sampling=True, export_frame_range=False, export_nla_strips=True, export_anim_single_armature=True,
           export_reset_pose_bones=True, export_rest_position_armature=True, export_def_bones=False, export_optimize_animation_size=False)
    json.dump(rec, open(os.path.join(out, "morgan_motion.json"), "w"), indent=1)

    # ---- the rifle
    w = sock["weapons"]["ar12_carbine"]
    F = frame(w["frames"]["hand_R"]["blender"])
    low = PT.fetch("carbine", "low")
    if low is not None:
        bpy.context.scene.collection.objects.link(low)
        low.vertex_groups.clear()
        low.data.attributes.remove(low.data.attributes["gx_level"])
        low.data.materials.clear(); low.data.materials.append(plain("Morgan.Carbine"))
        low.name = low.data.name = "Rifle.Mesh"
        # the exporter turns objects to Y up (Y) but leaves bone axes as they are; undone here, so grip and socket coincide number for number
        Y = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1))); G = F.inverted()
        low.data.transform(Y.inverted() @ G)
        root = bpy.data.objects.new("Rifle", None); bpy.context.scene.collection.objects.link(root)
        low.parent = root
        cast = shade([low], "Rifle.Shade", 6000); cast.parent = root
        nodes = [root, low, cast]
        for n, f in w["frames"].items():
            if n != "hand_R":
                e = bpy.data.objects.new(n, None); bpy.context.scene.collection.objects.link(e); e.parent = root; e.matrix_local = Y.inverted() @ G @ frame(f["blender"]) @ Y; nodes.append(e)
        e = bpy.data.objects.new("muzzle", None); bpy.context.scene.collection.objects.link(e); e.parent = root; e.matrix_local = Y.inverted() @ G @ Matrix.Translation(w["muzzle"]) @ Y; nodes.append(e)
        say("rifle", PT.tri_count(low.data), "triangles")
        export(os.path.join(out, "rifle.glb"), nodes, export_skins=False, export_animations=False)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    rc = 0
    try:
        main(os.path.abspath(a[a.index("--out") + 1]))
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
