"""Fewer triangles and one unfolding for a garment, or for all the kit. Blender.

  bash blend.sh lowpoly.py -- [jacket shirt tee kit weapons carrier ... carrier:1 kit:2 ...]     -> <cache>/low_<name>[_<level>].npz: v, tri, uv (per corner), piece (per triangle), names
"""
import os
import sys

import bmesh
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import apart  # noqa: E402,F401
import rig as R  # noqa: E402

BODY = {"jacket": 5000, "shirt": 4200, "tee": 5500}   # the weapons have none
SIZE = {"kit": 1.0, "weapons": 1.0, "rifles": 1.0}     # the gear's share of the sheet's resolution against the body's
SHARE = {1: .38, 2: .10}                                # "carrier:1": what is left of low_carrier for eight metres and beyond, and for play height
NEAR = dict(head_=1.35, hood=2.4, drum=2.2, lowvisor=2.0, ridge=1.4, comms=1.5, breast=1.25, spine=1.5, visor_=1.4, tag=2., straps=1.6, collar=1.3, shells=1.2, arms_=1.4)   # more of the sheet for faces, and for what the camera behind his head has before it all the time


def mesh(name, v, t):
    me = bpy.data.meshes.new(name); me.from_pydata([], [], []); me.vertices.add(len(v)); me.vertices.foreach_set("co", v.astype(np.float32).ravel())
    me.loops.add(len(t) * 3); me.loops.foreach_set("vertex_index", t.astype(np.int32).ravel()); me.polygons.add(len(t))
    me.polygons.foreach_set("loop_start", np.arange(0, len(t) * 3, 3, dtype=np.int32)); me.update(calc_edges=True); me.validate()
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob); return ob


def reduce(ob, tris, keep=None):
    m = ob.modifiers.new("d", "DECIMATE"); m.ratio = min(1, tris / len(ob.data.polygons)); m.use_collapse_triangulate = True
    if keep is not None:
        g = ob.vertex_groups.new(name="k")
        for w in np.unique(keep): g.add(np.flatnonzero(keep == w).tolist(), float(w), "REPLACE")
        m.vertex_group = "k"; m.vertex_group_factor = 1.0; m.invert_vertex_group = False
    bpy.context.view_layer.objects.active = ob; bpy.ops.object.modifier_apply(modifier="d"); ob.vertex_groups.clear()


def nearest(p, q):
    """The row of p nearest to each of q."""
    from mathutils.kdtree import KDTree
    k = KDTree(len(p)); [k.insert(x, i) for i, x in enumerate(p)]; k.balance(); return np.array([k.find(x)[1] for x in q])


def faithful(ob, v):
    """How far, in mm, 99 % of the dense surface lies at most from the light one."""
    from mathutils.bvhtree import BVHTree
    b = BVHTree.FromPolygons([x.co for x in ob.data.vertices], [tuple(p.vertices) for p in ob.data.polygons])
    return 1000 * np.percentile([b.find_nearest(x)[3] for x in v[np.random.default_rng(0).choice(len(v), min(3000, len(v)), False)]], 99)


def calm(me, uv):
    """An island of slivers has next to no area, so giving all islands one scale by area blows it up over the whole sheet: such islands go back by the length of their edges."""
    n = len(uv); t = np.array([p.vertices for p in me.polygons]); v = np.array([x.co for x in me.vertices])[t]; at = np.arange(n)
    def root(i):
        while at[i] != i: at[i] = at[at[i]]; i = at[i]
        return i
    seen = {}
    for f in range(n):
        for c in range(3):
            k = (int(t[f, c]), round(float(uv[f, c, 0]), 6), round(float(uv[f, c, 1]), 6)); g = seen.setdefault(k, f)
            if g != f: at[root(f)] = root(g)
    isle = np.unique([root(i) for i in range(n)], return_inverse=True)[1]
    r = np.bincount(isle, np.linalg.norm(uv - np.roll(uv, 1, 1), axis=2).sum(1)) / np.maximum(np.bincount(isle, np.linalg.norm(v - np.roll(v, 1, 1), axis=2).sum(1)), 1e-9)
    area = np.linalg.norm(np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]), axis=1); o = np.argsort(r[isle]); usual = r[isle][o][np.searchsorted(np.cumsum(area[o]), area.sum() / 2)]
    s = np.minimum(1, 1.3 * usual / np.maximum(r, 1e-12)); print("[low] islands", len(r), "calmed", int((s < 1).sum()), flush=True); return uv * s[isle][:, None, None]


def charts(ob, W):
    """Cuts the body into front, back and side pieces of each limb and unfolds them: a few dozen large islands in place of a thousand crumbs."""
    b = R.B; me = ob.data; part = np.zeros(23, int)
    for i, group in enumerate((("Pelvis", "Spine", "Chest", "ClavicleL", "ClavicleR"), ("Neck", "Head"), ("UpperArmL",), ("UpperArmR",), ("LowerArmL",), ("LowerArmR",), ("HandL", "FingersL"), ("HandR", "FingersR"),
                               ("ThighL",), ("ThighR",), ("ShinL",), ("ShinR",), ("FootL", "ToesL"), ("FootR", "ToesR"))):
        for n in group: part[b[n]] = i
    ends = [("Pelvis", "Neck"), ("Neck", "Head"), ("UpperArmL", "LowerArmL"), ("UpperArmR", "LowerArmR"), ("LowerArmL", "HandL"), ("LowerArmR", "HandR"), ("HandL", "FingersL"), ("HandR", "FingersR"), ("ThighL", "ShinL"), ("ThighR", "ShinR"), ("ShinL", "FootL"), ("ShinR", "FootR"), ("ToesL", "FootL"), ("ToesR", "FootR")]
    t = np.array([p.vertices for p in me.polygons]); n = np.array([p.normal for p in me.polygons]); P = np.zeros((len(W), 14))
    for i in range(23): P[:, part[i]] += W[:, i]
    lab = P[t].sum(1).argmax(1); sides = np.zeros(len(t), int)
    for i, (a, c) in enumerate(ends):
        ax = R.REST[b[c]] - R.REST[b[a]]; ax /= np.linalg.norm(ax); f = np.array([0, 0, -1.]) if i not in (12, 13, 6, 7) else np.array([1., 0, 0]) if i in (12, 13) else np.array([-.7 if i == 6 else .7, .7, 0]); f -= ax * (f @ ax); f /= np.linalg.norm(f); o = np.cross(ax, f); m = lab == i
        q = np.arctan2(n[m] @ o, n[m] @ f); sides[m] = np.floor((q + np.pi / 4) / (np.pi / 2)).astype(int) % 4 if i in (0, 8, 9, 10, 11) else (np.abs(q) > np.pi / 2)
    lab = lab * 4 + sides; bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); near = [[e.link_faces[0 if e.link_faces[1] == f else 1].index for e in f.edges if len(e.link_faces) == 2] for f in bm.faces]
    wide = [set(x) | {k for j in x for k in near[j]} for x in near]
    for _ in range(14):
        new = lab.copy()
        for i, x in enumerate(wide):
            if len(x) > 2:
                v, c = np.unique(np.append(lab[list(x)], lab[i]), return_counts=True); new[i] = v[c.argmax()] if c.max() > (lab[list(x)] == lab[i]).sum() + 1 else lab[i]
        if (new == lab).all(): break
        lab = new
    for e in bm.edges: e.seam = bool(len(e.link_faces) != 2 or lab[e.link_faces[0].index] != lab[e.link_faces[1].index])
    bm.to_mesh(me); bm.free(); me.uv_layers.new(name="uv"); bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.unwrap(method="MINIMUM_STRETCH", iterations=250, margin=0, fill_holes=False); bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.empty(len(t) * 6, np.float32); me.uv_layers["uv"].data.foreach_get("uv", uv); uv = uv.reshape(-1, 3, 2); a, c = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; ua = np.abs(a[:, 0] * c[:, 1] - a[:, 1] * c[:, 0]); wa = np.array([p.area for p in me.polygons]) * 2
    r = np.sqrt(ua / np.maximum(wa, 1e-12)); again = np.zeros(len(t), np.int32); left = 0
    for c in np.unique(lab):                                                       # a chart that would not lie flat goes to the plain projector instead
        m = lab == c; q = r[m] / max(np.average(r[m], weights=wa[m]), 1e-12); bad = wa[m][(q < .55) | (q > 1.9)].sum() / wa[m].sum(); again[m] = bad > .22; left += bad > .22
    me.attributes.new("again", "INT", "FACE").data.foreach_set("value", again); print("[low] charts", len(np.unique(lab)), "given up", left, flush=True)


def sewn(name):
    """A garment of the tailor's, and the bare arms that come out of a short sleeve."""
    parts = [np.load(f"{R.CACHE}/sewn_{name}.npz")] + ([np.load(f"{R.CACHE}/arms.npz")] if name == "tee" else []); at = np.cumsum([0] + [len(p["v"]) for p in parts])
    v = np.concatenate([p["v"] for p in parts]); t = np.concatenate([p["tri"] + a for p, a in zip(parts, at)]); w = np.concatenate([p["w"] for p in parts])
    _, one, to = np.unique(np.round(v, 6), axis=0, return_index=True, return_inverse=True); return dict(v=v[one], tri=to.reshape(-1)[t], w=w[one])   # split along the seams of a picture it could not be thinned: the shirt would go instead


args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["jacket", "shirt", "tee", "kit", "weapons"]
for arg in args:
    bpy.ops.wm.read_factory_settings(use_empty=True); faction, _, level = arg.partition(":"); level = int(level or 0); share = SHARE.get(level, 1)
    if level:                                                                       # from the level before the first, which is already closed and clean
        l = np.load(f"{R.CACHE}/low_{faction}.npz"); g = {}
        for j, n in enumerate(l["names"]):
            t = l["tri"][l["piece"] == j]
            if len(t): u, at = np.unique(t, return_inverse=True); g |= {f"{n}.v": l["v"][u], f"{n}.t": at.reshape(-1, 3), f"{n}.n": np.array(max(48, len(t) * share * (1.7 if level == 2 and n in ("belt", "gaiter", "rig", "rig_tee", "ruck", "spine", "undervest", "web_belt", "holds", "greatcoat", "garrison", "collar", "closure") else 1)))}
        if faction in BODY: s = sewn(faction); near = nearest(s["v"], g["body.v"]); s = dict(v=g["body.v"], tri=g["body.t"], w=s["w"][near]); g = {}
    else: g = dict(np.load(f"{R.CACHE}/gear_{faction}.npz")) if faction not in BODY else {}; s = sewn(faction) if faction in BODY else None
    g = {k: v for k, v in g.items() if not k.startswith("body.")}; names = ["body"] + sorted({n[:-2] for n in g if n.endswith(".v")}); obs = []; off = {}
    if faction in BODY:
        ob = mesh("body", s["v"], s["tri"]); W = s["w"]
        # face and hands keep more than their share: the weight is how gladly a vertex goes
        fine = W[:, [R.B["Head"], R.B["HandL"], R.B["HandR"], R.B["FingersL"], R.B["FingersR"]]].sum(1) > .5
        reduce(ob, 60000); print("[low] first pass", len(ob.data.polygons), flush=True)
        from mathutils.kdtree import KDTree
        k = KDTree(len(W)); [k.insert(s["v"][i], i) for i in range(0, len(W), 1 if level else 8)]; k.balance()
        arms = W[:, [R.B[n + s] for n in ("UpperArm", "LowerArm") for s in "LR"]].sum(1) > .5; hold = np.where(fine, .25, np.where(arms, .6, 1.)); keep = np.array([hold[k.find(v.co)[1]] for v in ob.data.vertices]); reduce(ob, BODY[faction] * share, keep); obs.append(ob)
        charts(ob, np.array([W[k.find(v.co)[1]] for v in ob.data.vertices]))
    for n in names[1:]:
        # On a perfectly flat face every collapse costs nothing and the decimator puts the vertices anywhere: a tremble of 0.02 mm keeps it honest.
        v = g[n + ".v"]; o = mesh(n, v + np.random.default_rng(1).normal(0, 2e-5, v.shape), g[n + ".t"]); want = int(g[n + ".n"]); reduce(o, want); obs.append(o); off[n] = faithful(o, v)
    print("[low]", faction, "mm off:", " ".join(f"{n} {d:.1f}" for n, d in off.items()), flush=True)
    if not level and (bad := [n for n, d in off.items() if d > 10]): raise SystemExit(f"[low] lost their shape: {bad}")
    for i, o in enumerate(obs, start=0 if faction in BODY else 1):
        a = o.data.attributes.new("piece", "INT", "FACE"); a.data.foreach_set("value", np.full(len(o.data.polygons), i, np.int32)); o.select_set(True)
        print("[low]", faction, names[i], len(o.data.polygons), flush=True)
    for o in obs[1:]: o.data.uv_layers.new(name="uv")
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.join(); me = obs[0].data; piece = np.empty(len(me.polygons), np.int32); me.attributes["piece"].data.foreach_get("value", piece)
    again = np.zeros(len(me.polygons), np.int32)
    if "again" in me.attributes: me.attributes["again"].data.foreach_get("value", again)
    if "uv" not in me.uv_layers: me.uv_layers.new(name="uv")
    bpy.context.tool_settings.mesh_select_mode = (False, False, True)
    for v in me.vertices: v.select = False
    for e in me.edges: e.select = False
    for p in me.polygons: p.select = bool(piece[p.index] > 0 or again[p.index])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.smart_project(angle_limit=np.radians(74), island_margin=0, area_weight=.3, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT"); n = len(me.polygons); piece = np.empty(n, np.int32); me.attributes["piece"].data.foreach_get("value", piece)
    uv = np.empty(n * 6, np.float32); me.uv_layers["uv"].data.foreach_get("uv", uv); uv = calm(me, uv.reshape(n, 3, 2)); uv[piece > 0] *= SIZE.get(faction, 1); uv *= np.array([next((k for n, k in NEAR.items() if x.startswith(n)), 1.) for x in names])[piece][:, None, None]; me.uv_layers["uv"].data.foreach_set("uv", uv.ravel())
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.uv.pack_islands(margin=[.0016, .002 if faction == "kit" else .006, .003 if faction == "kit" else .010][level], margin_method="FRACTION", rotate=True, shape_method="CONVEX")
    bpy.ops.object.mode_set(mode="OBJECT"); me.uv_layers["uv"].data.foreach_get("uv", ravel := np.empty(n * 6, np.float32)); uv = ravel.reshape(n, 3, 2)
    v = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", v); t = np.empty(n * 3, np.int32); me.loops.foreach_get("vertex_index", t)
    a = uv[:, 1] - uv[:, 0]; b = uv[:, 2] - uv[:, 0]; print("[low]", faction, "sheet used", round(float(np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum() / 2), 3), "lo", uv.min(), "hi", uv.max(), flush=True)
    np.savez(f"{R.CACHE}/low_{arg.replace(':', '_')}.npz", v=v.reshape(-1, 3), tri=t.reshape(-1, 3), uv=uv, piece=piece, names=np.array(names))
