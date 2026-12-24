"""The soldier for the set: assembled from the current part caches in the hero pose, saved as two files of our own.

  "$SGT_BLENDER" -b --python scripts/scene/soldier.py            writes cache/scene/soldier.blend (the real parts, live materials)
                                                                  and   cache/scene/standin.blend (one light mesh per part, plain colours)
Nothing under scripts/parts or cache/parts is written; the parts are loaded exactly as quick_figure.py loads them.
"""
import json, os, sys, time
import bpy
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE); PROJECT = os.path.dirname(SCR)
for p in (SCR, os.path.join(SCR, "parts"), os.path.join(SCR, "stages"), os.path.join(SCR, "parts", "scanhead")):
    sys.path.insert(0, p)
import common as C, head_scan as HS, assemble as A

OUT = os.environ.get("SGT_SCENE_OUT") or os.path.join(PROJECT, "cache", "scene")      # another folder: a trial assembly
COL = {"boots": (.035, .028, .022), "trousers": (.030, .030, .032), "shirt": (.028, .028, .030), "gloves": (.022, .022, .022),
       "carrier": (.085, .070, .050), "armour": (.13, .105, .078), "belt": (.05, .045, .033), "carbine": (.02, .02, .022),
       "head": (.40, .24, .17), "body": (.40, .24, .17)}


def build():
    t0 = time.time()
    hero = json.load(open(A.HERO_JSON, encoding="utf-8"))
    body, rig = C.open_base()
    part_of = {}
    dev = [x for x in os.environ.get("SGT_SCENE_DEV", "").split(",") if x]      # parts to take from their <part>_dev cache (another agent mid-round)
    only = [x for x in os.environ.get("SGT_SCENE_ONLY", "").split(",") if x]      # a quick look at a few parts
    for p in A.PARTS:
        if p == "carbine" or (only and p not in only):
            continue
        c = C.load_part(p + "_dev" if p in dev else p, rig)
        if p == "head" and c:
            HS.on_assemble(body, rig, c)
        for o in (c.all_objects if c else ()):
            part_of[o.name] = p
    C.apply_hero_pose(rig)
    c, _ = A.place_carbine(rig, hero)
    for o in c.all_objects:
        part_of[o.name] = "carbine"
    part_of[body.name] = "body"
    os.makedirs(OUT, exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "soldier.blend"), copy=True, compress=False)
    print("[soldier] saved", round(time.time() - t0, 1), "s", flush=True)
    if not only:
        standin(part_of)


def standin(part_of):
    dg = bpy.context.evaluated_depsgraph_get()
    acc = {}
    for inst in dg.object_instances:
        o = inst.object
        name = inst.parent.original.name if inst.is_instance and inst.parent else o.original.name
        p = part_of.get(name)
        if p is None or o.type != "MESH" or o.original.hide_render:
            continue
        me = o.to_mesh()
        n = len(me.vertices)
        if n:
            co = np.empty(n * 3, np.float32); me.vertices.foreach_get("co", co)
            M = np.array(inst.matrix_world)
            co = co.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
            me.calc_loop_triangles()
            t = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get("vertices", t)
            a = acc.setdefault(p, [[], [], 0]); a[0].append(co); a[1].append(t.reshape(-1, 3) + a[2]); a[2] += n
        o.to_mesh_clear()
    coll = bpy.data.collections.new("Standin")
    for p, (V, F, n) in acc.items():
        V, F = np.concatenate(V), np.concatenate(F)
        me = bpy.data.meshes.new("Standin." + p); me.from_pydata(V.tolist(), [], F.tolist())
        ob = bpy.data.objects.new("Standin." + p, me); coll.objects.link(ob)
        m = bpy.data.materials.new("Standin." + p); m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*COL[p], 1); b.inputs["Roughness"].default_value = .55
        me.materials.append(m)
        if len(F) > 60000:
            bpy.context.scene.collection.children.link(coll) if coll.name not in bpy.context.scene.collection.children else None
            d = ob.modifiers.new("D", "DECIMATE"); d.ratio = 60000 / len(F)
            e = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get())); ob.modifiers.clear(); ob.data = e
        ob.data.shade_smooth()
        print("[standin]", p, len(F), "->", len(ob.data.polygons), flush=True)
    bpy.data.libraries.write(os.path.join(OUT, "standin.blend"), {coll, *coll.objects}, fake_user=True)


if __name__ == "__main__":
    try:
        build(); rc = 0
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
