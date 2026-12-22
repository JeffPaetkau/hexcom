"""The head part's build from round 12 on: the scan head (scripts/parts/scanhead/, scanhead.md) on Morgan.Rig.

  "$SGT_PYIMG" -I scripts/assemble.py --rebuild head
  "$SGT_BLENDER" -b --python scripts/parts/head_scan.py [-- --no-render]

Reads cache/scanhead/{placed,hair}.npz and tex/, which scripts/parts/scanhead/run.py makes from the pictures. The
head was placed in the hero shot, in world space; here the hero pose is undone vertex by vertex (inverse skinning), so
the part lies in the rig's rest pose like every other and comes back onto the reference when the pose is applied.
Above the jaw it is rigid on the head bone; down the neck it takes the body's own neck weights. The body's head is
masked in on_assemble(), not deleted. head_build.py and its modules are the old head, kept for reference.
"""
import json
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
SCRIPTS = os.path.join(PROJECT, "scripts")
for p in (SCRIPTS, HERE, os.path.join(SCRIPTS, "stages"), os.path.join(HERE, "scanhead")):
    if p not in sys.path:
        sys.path.insert(0, p)
NECK = ("neck01", "neck02", "neck03")
HIDE = ("Body.Eyes", "Body.Eyebrows", "Body.Eyelashes")


def bone_matrices(rig):
    """{bone: 4 x 4 numpy, rest world -> posed world} in metres."""
    out = {}
    Mw = np.array(rig.matrix_world)
    Mi = np.linalg.inv(Mw)
    for pb in rig.pose.bones:
        out[pb.name] = Mw @ np.array(pb.matrix) @ np.linalg.inv(np.array(pb.bone.matrix_local)) @ Mi
    return out


def neck_weights(body, W, z_top, z_low):
    """Per vertex {bone: weight}: head alone above z_top (world mm, posed), the nearest body skin's own neck
    weights below z_low, a blend between. body is posed; W in posed world mm."""
    import bpy
    from mathutils import kdtree
    dg = bpy.context.evaluated_depsgraph_get()
    names = {g.index: g.name for g in body.vertex_groups}
    use = set(NECK) | {"head", "spine01"}
    vs = [v for v in body.data.vertices if any(names[g.group] in use and g.weight > .2 for g in v.groups)]
    B = bone_matrices(bpy.data.objects["Morgan.Rig"])
    pts = []
    for v in vs:
        w = {names[g.group]: g.weight for g in v.groups if names[g.group] in B and g.weight > 1e-4}
        s = sum(w.values())
        M = sum(B[k] * (x / s) for k, x in w.items())
        pts.append((M @ np.array([*(body.matrix_world @ v.co), 1.0]))[:3] * 1000)
    kd = kdtree.KDTree(len(vs))
    for i, p in enumerate(pts):
        kd.insert(p, i)
    kd.balance()
    out = []
    for p in W:
        t = np.clip((z_top - p[2]) / max(z_top - z_low, 1e-6), 0, 1)
        t = t * t * (3 - 2 * t)
        w = {"head": 1 - t}
        if t > 0:
            acc, tot = {}, 0.0
            for _, i, d in kd.find_n(p, 6):
                k = 1 / (d + 2.0)
                for g in vs[i].groups:
                    n = names[g.group]
                    if n in NECK or n in ("head", "spine01"):
                        acc[n] = acc.get(n, 0) + g.weight * k
            tot = sum(acc.values())
            for n, x in acc.items():
                w[n] = w.get(n, 0) + t * x / tot
        out.append({n: x for n, x in w.items() if x > 1e-3})
    return out


# the scan model's own expression shapes carried into the game head as shape keys (ARKit names): what a face needs to
# look alive at game distance. More are one name away (cache/scanhead/ict.npz, expr_names).
FACE_KEYS = {"blink": ("eyeBlink_L", "eyeBlink_R"), "squint": ("eyeSquint_L", "eyeSquint_R"), "brow_down": ("browDown_L", "browDown_R"),
             "brow_up": ("browInnerUp_L", "browInnerUp_R", "browOuterUp_L", "browOuterUp_R"), "jaw_open": ("jawOpen",),
             "smile": ("mouthSmile_L", "mouthSmile_R"), "frown": ("mouthFrown_L", "mouthFrown_R"), "press": ("mouthPress_L", "mouthPress_R"),
             "shout": ("jawOpen", "mouthUpperUp_L", "mouthUpperUp_R", "mouthLowerDown_L", "mouthLowerDown_R", "browDown_L", "browDown_R")}


def face_keys(objs, H):
    """Shape keys on the game head's skin and lashes. H: posed world -> rest, for the head bone."""
    import ict
    D = ict.load()
    names = list(D["expr_names"])
    Z = np.load(os.path.join(ict.WORK, "placed.npz"))
    A = np.linalg.lstsq(np.c_[Z["P"][:11248], np.ones(11248)], Z["W"][:11248], rcond=None)[0][:3]     # model mm -> world mm
    n = 0
    for ob in objs:
        ids = np.empty(len(ob.data.vertices), np.int32)
        ob.data.attributes["ict"].data.foreach_get("value", ids)
        co = np.empty(len(ids) * 3, np.float32); ob.data.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
        ob.shape_key_add(name="Basis")
        for key, parts in FACE_KEYS.items():
            d = sum(D["expr"][names.index(p)] for p in parts)[ids].astype(float) * 10.0 @ A / 1000 @ H[:3, :3].T
            if np.abs(d).max() < 2e-5:
                d = d * 0
            k = ob.shape_key_add(name=key)
            k.data.foreach_set("co", (co + d).astype(np.float32).ravel())
            k.value = 0.0
        n += 1
    return n


def bl_build(argv):
    import bpy
    import common as C
    import scene as SC
    import hair as HR
    t0 = time.perf_counter()
    body, rig = C.open_base()
    used = C.apply_hero_pose(rig)
    bpy.context.view_layer.update()
    coll = C.part_collection("Head")
    B = bone_matrices(rig)
    H = np.linalg.inv(B["head"])
    unhead = lambda P: (np.c_[P.reshape(-1, 3) / 1000, np.ones(P.size // 3)] @ H.T)[:, :3].reshape(P.shape) * 1000
    head, info = SC.build(coll=coll, prefix="Head", hair=False)[1:]
    eye_z = np.array(info["ball_world"])[:, 2].mean()
    HR.build(coll, head, info, prefix="Head", xf=unhead)
    import game as GM
    if os.path.exists(os.path.join(GM.OUT, "game.npz")):
        GM.build(coll, info, np.load(os.path.join(SC.WORK, "placed.npz"))["W"])
    n = 0
    for ob in list(coll.all_objects):
        if ob.type == "CURVES":
            ob["sgt_bone"], ob["sgt_role"], ob["sgt_clay"] = "head", "render", (0.2, 0.15, 0.12)
            continue
        co = np.empty(len(ob.data.vertices) * 3, np.float32)
        ob.data.vertices.foreach_get("co", co)
        W = co.reshape(-1, 3).astype(float) * 1000
        if ob.name in ("Head.Skin", "Head.Game.Skin"):
            ws = neck_weights(body, W, eye_z - 88, eye_z - 150)
        else:
            ws = [{"head": 1.0}] * len(W)
            if ".Tear" in ob.name:
                ob["sgt_role"] = "render"
        R = np.empty_like(W)
        for i, w in enumerate(ws):
            s = sum(w.values())
            M = sum(B[k] * (x / s) for k, x in w.items())
            R[i] = (np.linalg.inv(M) @ np.r_[W[i] / 1000, 1.0])[:3]
        ob.data.vertices.foreach_set("co", R.astype(np.float32).ravel())
        ob.data.update()
        if ob.get("normals_from") == "skull":                      # hair cards shade like the head they lie on
            c = unhead(np.array([np.array(info["ball_world"]).mean(0) + [0, 95, 25]]))[0] / 1000
            nn = R - c
            ob.data.normals_split_custom_set_from_vertices((nn / np.linalg.norm(nn, axis=1, keepdims=True)).tolist())
        groups = {}
        for i, w in enumerate(ws):
            s = sum(w.values())
            for k, x in w.items():
                groups.setdefault(k, []).append((i, x / s))
        for k, lst in groups.items():
            vg = ob.vertex_groups.new(name=k)
            for i, x in lst:
                vg.add([i], x, "REPLACE")
        m = ob.modifiers.new("Armature", "ARMATURE")
        m.object = rig
        ob.modifiers.move(len(ob.modifiers) - 1, 0)               # skin first, subdivide after
        ob.parent = rig
        n += 1
    game = [o for o in coll.all_objects if o.name.startswith(("Head.Game.Skin", "Head.Game.Lash", "Head.Game.Mouth", "Head.Game.Gums", "Head.Game.Teeth"))]
    if game:
        print("[head] face keys on", face_keys(game, H), "meshes:", ", ".join(FACE_KEYS), flush=True)
    C.rest_pose(rig)
    extra = {"part": "head", "build": "scan head (scripts/parts/scanhead)", "pose": str(used), "placed": info, "objects": [o.name for o in coll.all_objects],
             "source": "ICT-FaceKit light model (MIT, USC ICT); gen/R001 pictures", "seconds": round(time.perf_counter() - t0, 1)}
    C.save_part("head", coll, extra)
    print("[head]", n, "meshes bound,", extra["seconds"], "s", flush=True)
    return 0


def on_assemble(body, rig, coll):
    """Called by scripts/assemble.py: mask the body's own head, hide its eyes and hair cards, hang the hair on the head bone."""
    import bpy
    from head_look import attach_to_bones
    for n in HIDE:
        o = bpy.data.objects.get(n)
        if o:
            o.hide_render = o.hide_viewport = True
    names = {g.index: g.name for g in body.vertex_groups}

    def under(b):
        while b:
            if b.name in ("head", "neck03", "neck02"):
                return True
            b = b.parent
        return False
    hot = {i for i, x in names.items() if x in rig.data.bones and under(rig.data.bones[x])}
    vg = body.vertex_groups.get("Head.Hide") or body.vertex_groups.new(name="Head.Hide")
    ids = [v.index for v in body.data.vertices if sum(g.weight for g in v.groups if g.group in hot) > .5]
    vg.add(ids, 1.0, "REPLACE")
    m = body.modifiers.get("Head.Mask") or body.modifiers.new("Head.Mask", "MASK")
    m.vertex_group, m.invert_vertex_group = vg.name, True
    return {"applied": True, "masked_body_vertices": len(ids), "on_bones": attach_to_bones(coll, rig)}


if __name__ == "__main__":
    try:
        rc = bl_build(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    except Exception:
        import traceback
        traceback.print_exc()
        rc = 1
    sys.stdout.flush()
    os._exit(rc)
