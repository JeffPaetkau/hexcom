"""What engine.py needs from the built head part: where the head rests on the rig, and how the face keys move it.

  "$SGT_BLENDER" -b --python scripts/parts/scanhead/engine_rest.py      cache/parts/head.blend -> cache/scanhead/engine/rest.npz

The scarf stands round the neck when it is worked out what the skin sees, so the shirt (cache/parts/shirt.blend) is built first; it in turn is fitted to the head.

All in the engine's axes (metres, +Y up, he faces +Z), in the skeleton's rest space.
  A (3 x 4)      posed world millimetres (hair.npz, placed.npz) -> rest
  skin_v, skin_f, skin_ict, skin_uv (per loop)     Head.Game.Skin at rest; skin_w, skin_wn: weights and bones; keys: names; skin_d (keys, verts, 3): what each key moves
  lash_v, lash_d                                    the lash strips' vertices and keys
"""
import os, sys
import bpy
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); PROJECT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
sys.path.insert(0, HERE)
import ict
OUT = os.path.join(ict.WORK, "engine"); os.makedirs(OUT, exist_ok=True)
HEAD = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(PROJECT, "cache", "parts", "head.blend")
with bpy.data.libraries.load(HEAD, link=False) as (src, dst):
    dst.objects = [o for o in src.objects if o.startswith("Head.Game.") or o.startswith("Head.Tear")]
O = {o.name: o for o in dst.objects}
print("[rest]", sorted(O))
g = lambda p: np.stack([p[:, 0], p[:, 2], -p[:, 1]], 1)


def co(me):
    a = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", a); return a.reshape(-1, 3).astype(float)


def ids(me):
    a = np.empty(len(me.vertices), np.int32); me.attributes["ict"].data.foreach_get("value", a); return a


def keys(me):
    b = me.shape_keys.key_blocks; out, names = [], []
    base = np.empty(len(me.vertices) * 3, np.float32); b[0].data.foreach_get("co", base)
    for k in b[1:]:
        a = np.empty_like(base); k.data.foreach_get("co", a); out.append(g((a - base).reshape(-1, 3))); names.append(k.name)
    return np.array(out, np.float32), names


W = np.load(os.path.join(ict.WORK, "placed.npz"))["W"].astype(float)
t = O["Head.Game.Teeth"].data
A = np.linalg.lstsq(np.c_[W[ids(t)], np.ones(len(t.vertices))], g(co(t)), rcond=None)
err = np.abs(np.c_[W[ids(t)], np.ones(len(t.vertices))] @ A[0] - g(co(t))).max() * 1000
A = A[0].T
print("[rest] rigid to", round(err, 4), "mm; scale", np.cbrt(np.linalg.det(A[:, :3])) * 1000)
s = O["Head.Game.Skin"].data
s.calc_loop_triangles()
F = np.array([x.vertices for x in s.loop_triangles], np.int32); FL = np.array([x.loops for x in s.loop_triangles], np.int32)
uv = np.empty(len(s.loops) * 2, np.float32); s.uv_layers[0].data.foreach_get("uv", uv)
mat = np.array([s.polygons[x.polygon_index].material_index for x in s.loop_triangles], np.int32)
d, names = keys(s)
lv, ld = [], []
for n in sorted(O):
    if ".Lash." in n:
        lv.append(g(co(O[n].data))); ld.append(keys(O[n].data)[0])

# ---- the eyes: a ball turned on a lathe, with the scan model's own profile (white, then the bulge of the cornea)
import json
from mathutils import Vector
from mathutils.bvhtree import BVHTree
info = json.load(open(os.path.join(ict.WORK, "placed.json")))
M = A[:, :3] * 1000; TX = lambda p: (p @ M.T + A[:, 3] * 1000)                 # world mm -> rest mm
ec, eb, prof = [], [], []
AN = np.arange(0, 181, 3.0)
for s_, r in (("R", ict.EYE_R), ("L", ict.EYE_L)):
    c = np.array(info["ball_world"]["RL".index(s_)]); sc, ir = W[r[0]:r[0] + 770], W[r[0] + 770:r[1]]
    q = np.load(ict.NPZ)["mean"][r[0]:r[1]] * 10.0; ax = q[770:][q[770:, 2] > np.percentile(q[770:, 2], 40)].mean(0)
    a_ = ir[np.hypot(q[770:, 0] - ax[0], q[770:, 1] - ax[1]) < 1.5].mean(0) - c
    c = TX(c); z = M @ a_ / 1000; z /= np.linalg.norm(z); x = np.cross([0, 1, 0], z); x /= np.linalg.norm(x); y = np.cross(z, x)
    p = TX(sc) - c; d_ = np.linalg.norm(p, axis=1); an = np.degrees(np.arccos(np.clip(p @ z / d_, -1, 1)))
    prof.append([np.average(d_, weights=np.exp(-((an - k) / 2.6) ** 2 / 2) + 1e-9) for k in AN]); ec.append(c); eb.append(np.stack([x, y, z], 1))
prof = np.mean(prof, 0)
V = g(co(s)) * 1000
bvh = BVHTree.FromPolygons([Vector(v) for v in V], F.tolist())


class Scarfed:
    """The head, and on the throat's side the scarf round it, which shuts SHARE of the directions: shut out by all of them, the skin's shaded edge turned red."""
    SHARE, TOP, FULL = .40, 1662.0, 1622.0           # rest height (mm): above TOP the scarf is not counted (the face), below FULL wholly

    def __init__(self, head):
        self.head, f = head, os.path.join(PROJECT, "cache", "parts", "shirt.blend")
        if not os.path.exists(f):
            print("[rest] WARNING: no", f, "- the neck is lit as if he wore no scarf", flush=True); self.TOP = -1e9; return
        with bpy.data.libraries.load(f, link=False) as (_, d_):
            d_.objects = ["Shirt.Gaiter"]
        me = d_.objects[0].data
        self.scarf = BVHTree.FromPolygons([Vector(v) for v in g(co(me)) * 1000], [tuple(x.vertices) for x in me.polygons])

    def ray_cast(self, o, d_, reach):
        h = self.head.ray_cast(o, d_, reach)
        if h[0] is not None or o[1] > self.TOP:
            return h
        k = 1 - self.SHARE * min(1, max(0, (o[2] - 5) / 35)) * min(1, max(0, (self.TOP - o[1]) / (self.TOP - self.FULL)))
        if k > 0 and (hash((round(d_[0], 4), round(d_[1], 4))) % 997) / 997 < k:      # the same directions for every point: no grain
            return h
        q = self.scarf.ray_cast(o, d_, reach)
        return q if q[0] is not None else h


bvh = Scarfed(bvh)
n = 128; i = np.arange(n) + .5; zz = 1 - 2 * i / n; ph = np.pi * (1 + 5 ** .5) * i; rr = np.sqrt(1 - zz * zz)
DIR = np.stack([rr * np.cos(ph), rr * np.sin(ph), zz], 1); DV = [Vector(d_) for d_ in DIR]
import time; t0 = time.time()
E = 48; u = (np.arange(E) + .5) / E * 2 - 1; ev = np.zeros((2, E, E, n), bool)
for k in range(2):
    for a_ in range(E):
        for b_ in range(E):
            r2 = u[a_] ** 2 + u[b_] ** 2
            if r2 > 1.0:
                continue
            lo = np.array([u[b_], u[a_], np.sqrt(max(1 - r2, 0))]); an = np.degrees(np.arccos(lo[2]))      # row: up; column: his left
            p = Vector(ec[k] + eb[k] @ lo * (np.interp(an, AN, prof) + .25)); wn = eb[k] @ lo
            for m_ in range(n):
                if DIR[m_] @ wn > -.15:
                    ev[k, a_, b_, m_] = bvh.ray_cast(p, DV[m_], 160.0)[0] is None
print("[rest] eyes seen", round(time.time() - t0, 1), "s", flush=True)
N = np.zeros_like(V); fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
for k in range(3):
    np.add.at(N, F[:, k], fn)
N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
sv = np.zeros((len(V), n), bool)
for k in range(len(V)):
    p = Vector(V[k] + N[k] * .35)
    for m_ in np.flatnonzero(DIR @ N[k] > -.1):
        sv[k, m_] = bvh.ray_cast(p, DV[m_], 160.0)[0] is None
print("[rest] skin seen", round(time.time() - t0, 1), "s", flush=True)
vg = [x.name for x in O["Head.Game.Skin"].vertex_groups]; sw = np.zeros((len(V), len(vg)), np.float32)       # the bones the skin hangs on
for v in s.vertices:
    for x in v.groups:
        sw[v.index, x.group] = x.weight
used = np.flatnonzero(sw.max(0) > 0)
np.savez(os.path.join(OUT, "rest.npz"), skin_w=sw[:, used], skin_wn=np.array([vg[k] for k in used]), A=A, skin_v=g(co(s)), skin_f=F, skin_fl=FL, skin_uv=uv.reshape(-1, 2), skin_mat=mat, skin_ict=ids(s), skin_d=d, keys=np.array(names),
         lash_v=np.concatenate(lv), lash_d=np.concatenate(ld, 1), eye_c=np.array(ec), eye_b=np.array(eb), eye_angle=AN, eye_r=prof, dirs=DIR, eye_seen=ev, skin_seen=sv, skin_n=N)
print("[rest] skin", len(s.vertices), "verts", len(F), "tris; keys", names)
sys.stdout.flush(); os._exit(0)
