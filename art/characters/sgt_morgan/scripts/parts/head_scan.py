"""The head part's build from round 12 on: the scan head (scripts/parts/scanhead/, scanhead.md) on Morgan.Rig.

  "$SGT_PYIMG" -I scripts/assemble.py --rebuild head
  "$SGT_BLENDER" -b --python scripts/parts/head_scan.py [-- --no-render]

Reads cache/scanhead/{placed,hair}.npz and tex/, which scripts/parts/scanhead/run.py makes from the pictures. The
head was placed in the hero shot, in world space; here the hero pose is undone vertex by vertex (inverse skinning), so
the part lies in the rig's rest pose like every other and comes back onto the reference when the pose is applied.
The pose comes from scripts/stages/neck_solve.py, which bends the neck so the head rests level and centred on it; above
the jaw it is rigid on the head bone, down the neck the neck bones take over one after the other (neck_weights). The body's head is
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
SLIM = .930                                      # the neck where it shows, against the body's: the drawing's is slimmer. Right down to its foot: widening again there brings the sheet's ragged edge into sight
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


JOIN = dict(front=(-128.0, -112.0), back=(12.0, -56.0), reach=(74.0, 96.0))    # (y, height over the eyes) of the line under the jaw and skull; mm the neck bones take over in, front and back
CHAIN = ("spine01", "neck01", "neck02", "neck03", "head")


def neck_weights(R, eye):
    """Per rest vertex {bone: weight}. Everything above the line from the throat under the chin to the nape under the
    skull is the head's; below it the bones of the neck take over one after the other, evenly, so a turn runs down the
    whole neck and nothing hinges at one height. R rest mm; eye the point between the eyes."""
    (yf, zf), (yb, zb) = JOIN["front"], JOIN["back"]
    y = R[:, 1] - eye[1] - 131.0
    f = np.clip((y - yf) / (yb - yf), -.2, 1.2)
    line = zf + (zb - zf) * f
    n = np.hypot(1.0, (zb - zf) / (yb - yf))
    d = (line - (R[:, 2] - eye[2])) / n                              # mm below the line
    L = JOIN["reach"][0] + (JOIN["reach"][1] - JOIN["reach"][0]) * np.clip(f, 0, 1)
    t = np.clip((d + 6) / L, 0, 1)
    c = 4 * (1 - t * t * (3 - 2 * t))
    lo = np.minimum(c.astype(int), 3); w = c - lo
    return [{k: x for k, x in ((CHAIN[i], 1 - u), (CHAIN[i + 1], u)) if x > 1e-3} for i, u in zip(lo, w)], t


def neck_fit(R, t, body, eye):
    """Bring the scan's neck over the body's own towards its foot, where the collar and gaiter are fitted to the body:
    the section's middle and width at each height, eased in by t."""
    names = {g.index: g.name for g in body.vertex_groups}
    use = {"neck01", "neck02", "neck03", "head", "spine01"}
    b = np.array([[*(body.matrix_world @ v.co)] for v in body.data.vertices if sum(g.weight for g in v.groups if names[g.group] in use) > .6]) * 1000
    out = R.copy(); log = []
    zs = np.arange(eye[2] - 160, eye[2] - 70, 6.0)
    def box(p, z):
        q = p[np.abs(p[:, 2] - z) < 6]
        q = q[np.abs(q[:, 0]) < 92]
        return None if len(q) < 12 else np.r_[(q[:, 0].min() + q[:, 0].max()) / 2, (q[:, 1].min() + q[:, 1].max()) / 2, np.ptp(q[:, 0]) / 2, np.ptp(q[:, 1]) / 2]
    skin = R[t > .02]
    A, B = [box(skin, z) for z in zs], [box(b, z) for z in zs]
    ok = [i for i in range(len(zs)) if A[i] is not None and B[i] is not None]
    if len(ok) < 4:
        return R, []
    A, B, zk = np.array([A[i] for i in ok]), np.array([B[i] for i in ok]), zs[ok]
    at = lambda M, k: np.interp(R[:, 2], zk, np.convolve(np.pad(M[:, k], 2, "edge"), np.ones(5) / 5, "valid"))
    e = np.clip((t - .25) / .6, 0, 1); e = e * e * (3 - 2 * e)
    for k in (0, 1):
        m = at(A, k); g = np.clip(at(B, k + 2) * (SLIM if k == 0 else 1.0) / np.maximum(at(A, k + 2), 1), .86, 1.1)
        out[:, k] = R[:, k] * (1 - e) + ((R[:, k] - m) * g + (at(B, k) if k == 0 else np.clip(at(B, k), m - 14, m + 14))) * e
    return out, [[float(z - eye[2])] + (B[i] - A[i]).round(1).tolist() for i, z in enumerate(zk)][::4]


from head_keys import FACE_KEYS  # noqa: E402  (scanhead/head_keys.py)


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
            if key == "blink":                                          # shut is shut: what the resting squint has already raised comes off again
                d = d - json.load(open(os.path.join(ict.WORK, "placed.json"))).get("tense", {}).get("eyeSquint", 0) * sum(D["expr"][names.index(p)] for p in FACE_KEYS["squint"])[ids].astype(float) * 10.0 @ A / 1000 @ H[:3, :3].T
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
    B = bone_matrices(rig)                                       # the pose must be neck_solve.py's for this placed head
    H = np.linalg.inv(B["head"])
    unhead = lambda P: (np.c_[P.reshape(-1, 3) / 1000, np.ones(P.size // 3)] @ H.T)[:, :3].reshape(P.shape) * 1000
    head, info = SC.build(coll=coll, prefix="Head", hair=False)[1:]
    eye = unhead(np.array(info["ball_world"], float).mean(0)[None])[0]
    HR.build(coll, head, info, prefix="Head", xf=unhead)
    import game as GM
    if os.path.exists(os.path.join(GM.OUT, "game.npz")):
        GM.build(coll, info, np.load(os.path.join(SC.WORK, "placed.npz"))["W"])
    else:
        print("[head] WARNING: no", os.path.join(GM.OUT, "game.npz"), "- the game meshes are left out", flush=True)
    n = 0
    for ob in list(coll.all_objects):
        if ob.type == "CURVES":
            ob["sgt_bone"], ob["sgt_role"], ob["sgt_clay"] = "head", "render", (0.2, 0.15, 0.12)
            continue
        co = np.empty(len(ob.data.vertices) * 3, np.float32)
        ob.data.vertices.foreach_get("co", co)
        W = co.reshape(-1, 3).astype(float) * 1000
        R = unhead(W)                                              # the whole head and neck, rigid, to where it rests on the body
        if ob.name in ("Head.Skin", "Head.Game.Skin"):
            ws, t = neck_weights(R, eye)
            R, info["neck_join"] = neck_fit(R, t, body, eye)
        else:
            ws = [{"head": 1.0}] * len(W)
            if ".Tear" in ob.name:
                ob["sgt_role"] = "render"
        R = R / 1000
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
    import neck_line as NL
    info["neck_line"] = NL.skin(rig, [bpy.data.objects[n] for n in ("Head.Skin", "Head.Game.Skin") if n in bpy.data.objects])      # after the keys: they move with it
    C.rest_pose(rig)
    extra = {"part": "head", "build": "scan head (scripts/parts/scanhead)", "pose": str(used), "placed": info, "objects": [o.name for o in coll.all_objects],
             "source": "ICT-FaceKit light model (MIT, USC ICT); gen/R010 pictures", "seconds": round(time.perf_counter() - t0, 1)}
    C.save_part("head" + os.environ.get("SGT_HEAD_AS", ""), coll, extra)      # "_dev": a trial beside the accepted part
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
