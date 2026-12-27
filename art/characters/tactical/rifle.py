"""The service rifle: the CC0 M4A1 by Nisu (opengameart.org, in sgt_morgan/assets/models/oga_m4a1_nisu), brought to the game's axes and painted anew.

  bash blend.sh rifle.py          -> <cache>/rifle.npz (mesh, sharp edges) and rifle_ao.png        then:  $SGT_PYIMG -I rifle.py
    -> game/assets/soldiers/rifle_{base,normal,orm}.webp, <cache>/gun_service_rifle.bin
"""
import os, sys  # noqa: E401
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E402
FROM = "E:/hexcom/art/characters/sgt_morgan/assets/models/oga_m4a1_nisu/M4A1/"
GRIP = np.array([.0005, -.083, -.070]); SIZE = 1024                  # the middle of the pistol grip in his file, where the palm goes


def blender():
    import apart  # noqa: F401
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=FROM + "M4A1.fbx"); bpy.context.view_layer.update()
    obs = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in obs]
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM"); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    part = {o.name: len(o.data.polygons) for o in obs}; bpy.ops.object.join(); o = bpy.context.view_layer.objects.active; me = o.data; bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode="OBJECT")
    # how much sky each place sees
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 64; im = bpy.data.images.new("ao", SIZE, SIZE); m = bpy.data.materials.new("m"); m.use_nodes = True; t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = im; m.node_tree.nodes.active = t; me.materials.clear(); me.materials.append(m)
    sc.world = bpy.data.worlds.new("w"); sc.world.light_settings.distance = .05; bpy.ops.object.bake(type="AO", margin=6); im.filepath_raw = R.CACHE + "/rifle_ao.png"; im.file_format = "PNG"; im.save()
    n = len(me.polygons); v = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", v); t = np.empty(n * 3, np.int32); me.loops.foreach_get("vertex_index", t); uv = np.empty(n * 6); me.uv_layers[0].data.foreach_get("uv", uv); no = np.empty(n * 9); me.corner_normals.foreach_get("vector", no)
    import bmesh; bm = bmesh.new(); bm.from_mesh(me); e = np.array([[*e.verts[0].co, *e.verts[1].co] for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle_signed(0) > .5])
    turn = lambda a: np.stack([a[..., 0], a[..., 2], -a[..., 1]], -1)  # noqa: E731
    np.savez(R.CACHE + "/rifle.npz", v=turn(v.reshape(-1, 3) - GRIP), tri=t.reshape(-1, 3), uv=uv.reshape(-1, 3, 2), n=turn(no.reshape(-1, 3, 3)), edges=np.stack([turn(e[:, :3] - GRIP), turn(e[:, 3:] - GRIP)], 1)); print("[rifle]", part, n, "edges", len(e))


def paint():
    from PIL import Image
    from scipy import ndimage
    from scipy.spatial import cKDTree
    from bake import frames, raster, write
    from sdf import fbm, noise
    g = dict(np.load(R.CACHE + "/rifle.npz")); uv = g["uv"].astype(np.float32); low = dict(v=g["v"], tri=g["tri"], uv=uv, piece=np.ones(len(uv), int)); _, x, s = frames(low, True); n = g["n"].astype(np.float32); x = x - n * (x * n).sum(2, keepdims=True); x /= np.maximum(np.linalg.norm(x, axis=2, keepdims=True), 1e-9)
    own, bc = raster(np.concatenate([uv[..., :1] % 1.0001, uv[..., 1:] % 1.0001], 2), SIZE); at = np.argwhere(own >= 0); t = own[at[:, 0], at[:, 1]]; b = bc[at[:, 0], at[:, 1]][..., None]; p = (g["v"][g["tri"][t]] * b).sum(1)
    pic = lambda k: np.asarray(Image.open(FROM + f"M4A1_{k}.png").convert("RGB").resize((SIZE, SIZE), Image.LANCZOS), np.float32)[at[:, 0], at[:, 1]] / 255  # noqa: E731
    metal = pic("Metallic")[:, 0]; bare = pic("Base_Color")[:, 0] > .45; ao = np.asarray(Image.open(R.CACHE + "/rifle_ao.png").convert("L"), np.float32)[at[:, 0], at[:, 1]] / 255
    e = g["edges"]; k = np.linspace(0, 1, 24)[None, :, None]; near = cKDTree((e[:, :1] * (1 - k) + e[:, 1:] * k).reshape(-1, 3)).query(p, workers=4)[0]; rub = fbm(p, .035); fine = noise(p, .0022)
    # where hands and slings rub it: the edges first, more by the magazine well, the sight and the muzzle
    m = metal > .5; w = np.exp(-near / .0007) * np.clip(.35 + .55 * rub + .35 * fine, 0, 1) * np.where(m, 1, .25); sc = np.clip((noise(p * [1, 9, 1], .010) - 1.75) * 3, 0, 1) * .5 * m; w = np.clip(w + sc, 0, 1)
    c = np.where(m[:, None], [.215, .218, .222], [.165, .163, .158]) * (1 + .07 * rub[:, None] + .04 * fine[:, None]); c = np.where(bare[:, None], [.34, .335, .32], c); c = c * (1 - w[:, None]) + np.array([.47, .46, .44]) * w[:, None]
    ro = np.where(m, .50, .64) + .07 * rub + .03 * fine; ro = ro * (1 - w) + .36 * w; me = np.where(m, .35, 0) * (1 - w) + .85 * w * m + bare * .4; grime = np.clip((.75 - ao) * 1.4, 0, 1); c = c * (1 - .45 * grime[:, None]); ro = np.clip(ro + .25 * grime, 0, 1)
    d = np.clip(.18 + .35 * grime + .25 * np.clip(rub, 0, 1), 0, 1); nm = pic("Normal"); idx = ndimage.distance_transform_edt(own < 0, return_distances=False, return_indices=True)
    grain = np.stack([noise(p, .0009) * .05, noise(p + .3, .0009) * .05, 0 * ro], 1) * (~m)[:, None]; nm = np.clip(nm + grain * .5, 0, 1)
    for kind, vals in (("base", np.c_[c, 0 * ro]), ("orm", np.c_[ao, ro, me, d]), ("normal", nm)):
        im = np.zeros((SIZE, SIZE, vals.shape[1]), np.float32); im[at[:, 0], at[:, 1]] = vals; Image.fromarray(np.clip(im[idx[0], idx[1]] * 255 + .5, 0, 255).astype(np.uint8)).save(f"{R.GAME}/rifle_{kind}.webp", quality=93, exact=True, method=5)
    v = g["v"]; print("[rifle] size", v.min(0).round(3), v.max(0).round(3), "vertices", write(R.CACHE + "/gun_service_rifle.bin", dict(gun="service_rifle"), low, np.arange(len(uv)), (n, x, s)))


blender() if "bpy" in sys.modules or os.path.basename(sys.executable).startswith("blender") else paint()
