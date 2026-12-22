"""Gloves (2026-12-22, gloves.md section 14; round 6's shell): a pair of hard-knuckle tactical gloves (Mechanix M-Pact class: stretch knit back,
synthetic leather palm with a palm-heel reinforcement, a moulded dome on each knuckle, a padded panel on the back of the
hand, three ribbed segment pads a finger, a cuff closing with a strap), fitted to the MPFB hands.
Round 6 put the bulk on the back (padded knit, BACK_PAD) and kept the palm and finger fronts where round 5's shell
was: the hands are solved against the carbine with this shell as their surface. Notes: scripts/parts/gloves.md.

  "$SGT_BLENDER" -b --python scripts/parts/gloves.py [-- --no-render]
  -> cache/parts/gloves.blend (Part.Gloves: Glove.{L,R}.Shell, .Knuckle, .Panel, .Pad.{2..5}[.Prox|.Tip], .PalmPatch, .CuffStrap,
     .CuffTab),
     cache/parts/gloves.json,
     renders/gloves/*.png

Shell: the hand skin and the forearm up to 50 mm proximal of the wrist joint, refined, pushed out 1.8 mm
(knit 1.2 + air; capped between the fingers by the gap test) and 11 mm over the cuff (3.5 air over the
shirt cuff + 3 neoprene + the sleeve itself), smoothed lightly, cut at the cuff edge; round 6: 1.6 mm more on
the back of the hand and 1.0 on the backs of the fingers, 0.35 mm grooves for the fourchette seams and a panel
seam behind the guard; 2026-12-22: the fingers' backs bridged over nails and creases (outward, under 2 mm). Domes, panel,
pads, strap: moulded plates laid on the shell by rays. All take weights from the body. Finishes: gloves_mat.py.
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C  # noqa: E402

PART, TAG = "Glove", "gloves"
HAND_EASE, CUFF_EASE = 1.8, 11.0
CUFF_LEN = 30.0                         # cuff edge, mm proximal of the wrist joint (round 9, critics r8 m18 / m25: the
                                        # reference's short cuffs end under the forearm guard; 50 read as a long gauntlet)
GUARD = {"half_h": 18.0, "back": 16.0}    # round 9's one-piece guard: only its place is left (the panel seam behind it)
# round 6 (critics m20, m31, m51: "smooth rubber mannequin hands"): an M-Pact-class build. The palm and the finger
# fronts stay where round 5's shell was (the hands are solved against the carbine with this shell as their surface);
# the bulk goes on the back.
BACK_PAD = (1.6, 1.0)        # extra ease on the back of the hand and on the backs of the fingers (padded knit)
SIDE_SEAM = 0.8              # the fourchette seams along the fingers' sides and the panel seam behind the guard: grooves
PALM_PATCH = {"half_w": 30.0, "half_h": 24.0, "thick": 0.8, "back": 52.0}   # the palm-heel reinforcement (on the palm side)
COLOURS = {"knit": "#1e1c1b", "cuff": "#1b1c1e", "guard": "#2f2c2a", "pad": "#2a2826", "palm": "#232120",
           "panel": "#2f2c2a"}
# (2026-12-22: the finishes are gloves_mat.TABLE; the solid-view colours above stay)


def palm_faces(V, F, fc, side):
    """Face materials with the palm (2) on knit faces (0) whose normal looks out of the palm side of the hand
    (against the hand frame's z, the back of the hand) by more than 0.25."""
    _, _, _, z, _ = hand_frame(side)
    V = np.asarray(V, float)
    fc = np.array(fc, np.int32)
    N, Cn = [], []
    for f in F:
        p = V[list(f)]
        n = np.cross(p[1] - p[0], p[-1] - p[0])
        N.append(n / max(np.linalg.norm(n), 1e-12))
        Cn.append(p.mean(0))
    N, Cn = np.array(N), np.array(Cn)
    # the shell's winding: outward when the normals point away from the shell's own centroid on the whole
    if np.einsum("ij,ij->i", N, Cn - Cn.mean(0)).sum() < 0:
        N = -N
    fc[(fc == 0) & (N @ z < -0.25)] = 2
    return fc


def smoothstep(e0, e1, x):
    t = np.clip((np.asarray(x, float) - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def hand_frame(side):
    """Origin at the knuckle line's centre, x across the knuckles (index -> little), y along the fingers,
    z out of the back of the hand."""
    heads = np.array([C.bone_mm(f"finger{k}-1.{side}") for k in (2, 3, 4, 5)])
    O = heads.mean(0)
    x = heads[3] - heads[0]
    x /= np.linalg.norm(x)
    y = C.bone_mm(f"finger3-1.{side}", "tail") - C.bone_mm(f"metacarpal3.{side}")
    y -= x * (y @ x)
    y /= np.linalg.norm(y)
    z = np.cross(x, y)
    thumb = C.bone_mm(f"finger1-3.{side}", "tail")
    if (thumb - O) @ z > 0:                       # the thumb lies on the palm side
        z = -z
    return O, x, y, z, heads


def build_shell(bd, side, bvh0):
    V0 = bd["V"]
    sg = 1.0 if side == "L" else -1.0
    el, wr = C.bone_mm(f"lowerarm01.{side}"), C.bone_mm(f"wrist.{side}")
    d = (wr - el) / np.linalg.norm(wr - el)
    hand = C.weight_sum(bd, C.is_hand)
    fore = C.weight_sum(bd, lambda n: n.startswith("lowerarm"))
    s0 = (V0 - wr) @ d
    keep = bd["in_body"] & (np.sign(V0[:, 0]) == sg) & ((hand > 0.3) | ((fore > 0.3) & (s0 > -CUFF_LEN - 40)))
    V, F, _ = C.submesh(V0, bd["F"], keep)
    V, F = C.bisect(V, F, wr - d * (CUFF_LEN + 20), d, keep="above")
    V, F, N = C.refine_on_skin(V, F, bvh0, cuts=1)
    s = (V - wr) @ d
    off = HAND_EASE + (CUFF_EASE - HAND_EASE) * (1 - smoothstep(4.0, 26.0, s))
    # round 6: padding on the back only (the palm and the finger fronts keep round 5's ease, so the grip holds)
    O, hx, hy, hz, _heads = hand_frame(side)
    dz = N @ hz
    fingers = C.weight_sum(bd, lambda n: n.startswith("finger") and not n.startswith("finger1"))
    fv = _nearest_skin_weight(V, bd, fingers)
    back = smoothstep(0.15, 0.55, dz) * smoothstep(4.0, 26.0, s)
    off = off + back * (BACK_PAD[0] * (1.0 - fv) + BACK_PAD[1] * fv)
    # the fourchette seams along the fingers' sides (where the back meets the palm) as shallow grooves
    off = off - SIDE_SEAM * fv * (1.0 - smoothstep(0.06, 0.16, np.abs(dz)))
    # the panel seam across the back of the hand, 22 mm behind the knuckle guard's proximal edge
    yb = (V - O) @ hy + GUARD["back"] + GUARD["half_h"] + 22.0
    off = off - SIDE_SEAM * (1.0 - fv) * smoothstep(0.2, 0.5, dz) * (1.0 - smoothstep(0.6, 1.6, np.abs(yb)))
    off = C.limit_by_gap(V, N, off, bvh0, share=0.5, floor=0.6)
    E = C.edges_of(F)
    off = C.smooth_field(off, E, iters=3)
    V1 = V + N * off[:, None]
    V1, F, ex = C.bisect(V1, F, wr - d * CUFF_LEN, d, keep="above", extra=s[:, None])
    E = C.edges_of(F)
    V1 = C.despike(V1, E, factor=2.0)
    V1 = C.taubin(V1, E, iters=4, lam=0.5, mu=-0.53, pin=C.boundary_verts(F, len(V1)))
    V1 = C.push_out(V1, bvh0, np.maximum(0.6 * HAND_EASE, 0.8))
    # 2026-12-22: no nails, no bare-hand creases: on the backs of the fingers the leather bridges them (each point goes
    # out to its neighbourhood's furthest distance from the bone, at most 1.8 mm); padding between the joints; the palm side untouched
    Ns = C.vertex_normals(V1, F)
    if np.einsum("ij,ij->i", Ns, V1 - V1.mean(0)).sum() < 0:
        Ns = -Ns
    fv1 = _nearest_skin_weight(V1, bd, C.weight_sum(bd, lambda n: n.startswith("finger")))
    dorsal = np.zeros(len(V1))
    joint = segment_field(V1, side)
    for k in (1, 2, 3, 4, 5):
        m = joint["finger"] == k
        dorsal[m] = smoothstep(-0.05, 0.35, np.einsum("ij,j->i", Ns[m], joint["dorsal"][k]))
    rho = joint["dist"].copy()                       # distance from the finger's bones: closed over its hollows, then smoothed
    for _ in range(4):
        rho = np.maximum(rho, _neighbour_max(rho, E))
    rho = C.smooth_field(rho, E, 12)
    fill = np.clip(rho - joint["dist"] - 0.2, 0.0, 1.8) * dorsal * smoothstep(0.5, 0.95, fv1)
    pads = 0.9 * np.exp(-0.5 * ((np.abs(joint["to_joint"]) - 11.0) / 4.5) ** 2) * dorsal * smoothstep(0.5, 0.95, fv1)
    fill = C.smooth_field(np.minimum(fill + pads, 2.0), E, 3)
    fill = fill * smoothstep(0.05, 0.4, dorsal)           # nothing at all on the finger pads: the hold is solved on them
    V1 = V1 + Ns * fill[:, None]
    s1 = (V1 - wr) @ d
    face_cuff = [1 if s1[list(f)].mean() < 6.0 else 0 for f in F]
    return V1, F, face_cuff


def _neighbour_max(x, E):
    y = np.array(x, float)
    np.maximum.at(y, E[:, 0], x[E[:, 1]])
    np.maximum.at(y, E[:, 1], x[E[:, 0]])
    return y


def segment_field(V, side):
    """For points V (mm): the nearest finger (1-5) and its segment, the signed distance along the finger to the nearest
    bending joint (its MCP, PIP or DIP), and each finger's own dorsal direction."""
    O, x, y, z, _ = hand_frame(side)
    n = len(V)
    best, fing, tj = np.full(n, 1e9), np.zeros(n, int), np.full(n, 99.0)
    dorsal = {}
    for k in (1, 2, 3, 4, 5):
        J = [C.bone_mm(f"finger{k}-1.{side}"), C.bone_mm(f"finger{k}-2.{side}"), C.bone_mm(f"finger{k}-3.{side}"),
             C.bone_mm(f"finger{k}-3.{side}", "tail")]
        ax = J[3] - J[0]
        ax /= np.linalg.norm(ax)
        if k == 1:                       # the thumb's back looks away from the palm and out to the thumb's own side
            dz = 0.6 * z - 0.8 * x
            dz = dz - ax * (dz @ ax)
        else:
            dz = z - ax * (z @ ax)
        dorsal[k] = dz / np.linalg.norm(dz)
        for i in range(3):
            a, b = J[i], J[i + 1]
            t = np.clip(((V - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
            d = np.linalg.norm(V - (a + t[:, None] * (b - a)), axis=1)
            m = d < best
            u = (b - a) / np.linalg.norm(b - a)
            sa, sb = (V - a) @ u, (V - b) @ u
            s = np.where((np.abs(sa) < np.abs(sb)) | (i == 2), sa, sb)
            best[m], fing[m], tj[m] = d[m], k, s[m]
    return {"finger": fing, "to_joint": tj, "dorsal": dorsal, "dist": best}


def set_attrs(ob, V, **f):
    """Point attributes for gloves_mat (floats) and rest_pos (metres)."""
    me = ob.data
    n = len(me.vertices)
    full = dict(ed=99.0, seam=99.0, along=0.0, crease=99.0, flex=0.0, hi=0.0)
    full.update(f)
    for nm, v in full.items():
        a = me.attributes.get(nm) or me.attributes.new(nm, "FLOAT", "POINT")
        a.data.foreach_set("value", np.broadcast_to(np.asarray(v, np.float32), (n,)).copy())
    a = me.attributes.get("rest_pos") or me.attributes.new("rest_pos", "FLOAT_VECTOR", "POINT")
    a.data.foreach_set("vector", (np.asarray(V, np.float32) * 0.001).ravel())


def shell_attrs(V, F, side, bd):
    """Seam distances, creases and high spots on the shell (all mm on the rest hand)."""
    O, x, y, z, heads = hand_frame(side)
    N = C.vertex_normals(V, F)
    if np.einsum("ij,ij->i", N, V - V.mean(0)).sum() < 0:
        N = -N
    el, wr = C.bone_mm(f"lowerarm01.{side}"), C.bone_mm(f"wrist.{side}")
    da = (wr - el) / np.linalg.norm(wr - el)
    s = (V - wr) @ da
    sf = segment_field(V, side)
    fw = _nearest_skin_weight(V, bd, C.weight_sum(bd, lambda n: n.startswith("finger") and not n.startswith("finger1")))
    tw = _nearest_skin_weight(V, bd, C.weight_sum(bd, lambda n: n.startswith("finger1")))
    P = V - O
    u, v = P @ x, P @ y
    seams, alongs = [], []
    # fourchettes: down both sides of each finger, where its surface turns from back to palm
    dn = np.zeros(len(V))
    for k in (1, 2, 3, 4, 5):
        m = sf["finger"] == k
        dn[m] = N[m] @ sf["dorsal"][k]
    four = np.where((fw > 0.5) | (tw > 0.6), np.abs(np.arcsin(np.clip(dn, -1, 1))) * 8.5 + 0.0, 99.0)
    seams.append(four)
    alongs.append(sf["to_joint"])
    # the back's panel seams: an arc behind the knuckles, one line to the wrist on the little finger's side
    dz = N @ z
    back = (dz > 0.25) & (fw < 0.6) & (tw < 0.6)
    ang = 0.012 * u * u
    seams.append(np.where(back & (s > 4), np.abs(v + 15.0 + ang), 99.0))
    alongs.append(u)
    seams.append(np.where(back & (s > 4) & (v < -14), np.abs(u - 35.0 + 0.10 * v), 99.0))     # (thumb side: the gusset's seam)
    alongs.append(v)
    # the thumb's gusset: round its base; the palm's heel
    p1, p2 = C.bone_mm(f"finger1-1.{side}"), C.bone_mm(f"finger1-2.{side}")
    ta = (p2 - p1) / np.linalg.norm(p2 - p1)
    st = (V - p1) @ ta
    r = np.linalg.norm(V - p1 - st[:, None] * ta, axis=1)
    seams.append(np.where((r < 26) & (tw > 0.15), np.abs(st - 14.0), 99.0))
    alongs.append(np.arctan2((V - p1) @ z, (V - p1) @ np.cross(ta, z)) * 15)
    # the cuff: its bound edge, the seam where it joins the hand
    a2 = np.arctan2((V - wr) @ z, (V - wr) @ np.cross(da, z)) * 32
    for s0 in (-CUFF_LEN + 3.0, 6.5):
        seams.append(np.abs(s - s0))
        alongs.append(a2)
    S = np.array(seams)
    j = S.argmin(0)
    seam = S[j, np.arange(len(V))]
    along = np.array(alongs)[j, np.arange(len(V))]
    flex = smoothstep(0.45, 0.9, np.maximum(fw, tw)) * (0.55 + 0.45 * np.abs(dn)) * (1 - smoothstep(5.5, 9.0, np.abs(sf["to_joint"])))
    wrist = (fw < 0.3) & (tw < 0.3) & (s > -2) & (s < 30)                  # the wrist's folds, in the same field
    cr = np.where(wrist, (s - 14.0) * 0.55, sf["to_joint"])
    flex = np.where(wrist, 0.9 * smoothstep(-2, 4, s) * (1 - smoothstep(22, 30, s)), flex)
    # what stands proud: knuckles, the bent joints' backs, the fingertips
    hi = np.zeros(len(V))
    for h in heads:
        hi = np.maximum(hi, np.exp(-0.5 * (np.linalg.norm(V - h - z * 12.0, axis=1) / 9.0) ** 2))
    for k in (1, 2, 3, 4, 5):
        for i, a in ((2, 0.85), (3, 0.6)):
            jn = C.bone_mm(f"finger{k}-{i}.{side}")
            hi = np.maximum(hi, a * np.exp(-0.5 * (np.linalg.norm(V - jn - sf["dorsal"][k] * 9.0, axis=1) / 6.5) ** 2))
        tip = C.bone_mm(f"finger{k}-3.{side}", "tail")
        hi = np.maximum(hi, 0.8 * np.exp(-0.5 * (np.linalg.norm(V - tip, axis=1) / 9.0) ** 2))
    return dict(seam=seam, along=along, crease=cr, flex=flex, hi=hi)


def moulded(bvh, O, x, y, z, hw, hh, r, height, nu=20, nv=18, lift=0.0):
    """A moulded plate laid on the glove: a rounded-rectangle sheet (half sizes hw, hh, corner share r 0..1) whose rim dips
    0.4 mm into the shell and whose face stands height(u, v, d) mm over it, d = mm in from the rim. Returns V, F, d, v."""
    from mathutils import Vector
    def grid(n):
        t = np.linspace(-1, 1, n + 1)
        return np.sign(t) * (1 - (1 - np.abs(t)) ** 1.35)          # rows gather at the rim
    au, av = grid(nu), grid(nv)
    U, W = np.meshgrid(au, av)
    U, W = U.ravel(), W.ravel()
    eu, ew = U * np.sqrt(1 - 0.5 * W * W), W * np.sqrt(1 - 0.5 * U * U)
    uu, vv = hw * ((1 - r) * U + r * eu), hh * ((1 - r) * W + r * ew)
    ring = np.maximum(np.abs(U), np.abs(W)) > 0.9999
    R = np.c_[uu[ring], vv[ring]]
    d = np.array([np.min(np.hypot(R[:, 0] - a, R[:, 1] - b)) for a, b in zip(uu, vv)])
    B, D = [], []
    for a, b, q in zip(uu, vv, d):
        hit = bvh.ray_cast(Vector(O + x * a + y * b + z * 45.0), Vector(-z), 90.0)
        if hit[0] is None:
            hit = bvh.find_nearest(Vector(O + x * a + y * b))
        p, n = np.array(hit[0]), np.array(hit[1])
        n = n if n @ z > 0 else -n
        dr = 0.45 * z + 0.55 * n
        dr /= np.linalg.norm(dr)
        B.append(p)
        D.append(dr)
    # a stiff plate bridges what it lies on: the seat under it is faired, and never sinks below the glove by more than 0.3
    B0, D = np.array(B).reshape(nv + 1, nu + 1, 3), np.array(D).reshape(nv + 1, nu + 1, 3)
    B = B0.copy()
    for _ in range(24):
        B[1:-1, 1:-1] = 0.5 * B[1:-1, 1:-1] + 0.125 * (B[:-2, 1:-1] + B[2:, 1:-1] + B[1:-1, :-2] + B[1:-1, 2:])
        D[1:-1, 1:-1] = 0.5 * D[1:-1, 1:-1] + 0.125 * (D[:-2, 1:-1] + D[2:, 1:-1] + D[1:-1, :-2] + D[1:-1, 2:])
    D /= np.linalg.norm(D, axis=2, keepdims=True)
    sink = np.einsum("ijk,ijk->ij", B - B0, D)
    B = B + D * np.maximum(-0.3 - sink, 0.0)[..., None]
    B, D = B.reshape(-1, 3), D.reshape(-1, 3)
    rise = 1 - (1 - np.minimum(d / 2.0, 1.0)) ** 2.4
    ht = np.array([height(a, b, q) for a, b, q in zip(uu, vv, d)])
    V = B + D * (-0.4 + (0.4 + ht + lift) * rise)[:, None]
    F = [(j * (nu + 1) + i, j * (nu + 1) + i + 1, (j + 1) * (nu + 1) + i + 1, (j + 1) * (nu + 1) + i) for j in range(nv) for i in range(nu)]
    if sum(np.cross(V[f[2]] - V[f[0]], V[f[3]] - V[f[1]]) @ z for f in F) < 0:
        F = [t[::-1] for t in F]
    return V, F, d, vv


def _nearest_skin_weight(V, bd, w):
    """The skin weight field w (per body vertex) at points V: the value of the nearest real body vertex."""
    from mathutils import kdtree
    ib = np.nonzero(bd["in_body"])[0]
    kd = kdtree.KDTree(len(ib))
    for i in ib:
        kd.insert(tuple(bd["V"][i]), int(i))
    kd.balance()
    return np.array([w[kd.find(tuple(p))[1]] for p in V])


def plate_on(bvh, O, x, y, z, half_w, half_h, thick, bumps=(), nu=28, nv=12, edge=5.0, relief=None):
    """A sheet over the glove: a grid in the (x, y) plane of the hand frame, rays down -z onto the shell,
    raised by 0.6 + thick x a flat-topped profile (+ bosses: (u, v, radius, height))."""
    from mathutils import Vector
    us, vs = np.linspace(-half_w, half_w, nu + 1), np.linspace(-half_h, half_h, nv + 1)
    V = []
    for v in vs:
        for u in us:
            P0 = O + x * u + y * v + z * 60.0
            hit = bvh.ray_cast(Vector(P0), Vector(-z), 120.0)
            p = np.array(hit[0]) if hit[0] is not None else O + x * u + y * v
            du = max(0.0, abs(u) - (half_w - edge)) / edge
            dv = max(0.0, abs(v) - (half_h - edge)) / edge
            q = min(1.0, math.hypot(du, dv))
            h = thick * math.cos(q * math.pi / 2) ** 0.6
            for (bu, bv, br, bh) in bumps:
                rr = math.hypot(u - bu, v - bv) / br
                if rr < 1:
                    h += bh * math.cos(rr * math.pi / 2) ** 2 * (1 - q)
            if relief is not None:
                h += relief(u, v) * (1 - q)
            V.append(p + z * (0.6 + h))
    V = np.array(V)
    F = []
    for j in range(nv):
        for i in range(nu):
            k = j * (nu + 1) + i
            F.append((k, k + 1, k + nu + 2, k + nu + 1))
    f = F[len(F) // 2]
    if np.cross(V[f[1]] - V[f[0]], V[f[3]] - V[f[0]]) @ z < 0:
        F = [tuple(reversed(t)) for t in F]
    return V, F


def main():
    import bpy
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    body, rig = C.open_base()
    coll = C.part_collection(PART, "Part.Gloves")
    bd = C.body_data(body)
    bvh0 = C.skin_bvh(bd)
    mats = {k: C.flat_material(f"Glove.Mat.{k.title()}", h, 0.7) for k, h in COLOURS.items()}
    objs, meas = [], {}
    for side in ("L", "R"):
        V, F, fc = build_shell(bd, side, bvh0)
        fc = palm_faces(V, F, fc, side)
        sh = C.mesh_object(f"Glove.{side}.Shell", V, F, coll, mats=[mats["knit"], mats["cuff"], mats["palm"]],
                           face_mat=fc)
        sh["sgt_clay"] = (0.40, 0.40, 0.42)
        shell_bvh = C.bvh_from(V, F)
        O, x, y, z, heads = hand_frame(side)
        set_attrs(sh, V, **shell_attrs(V, F, side, bd))
        parts = [sh]

        def plate(nm, key, c, ax, ay, az, hw, hh, r, height, nu=18, nv=16, hi=None):
            Vp, Fp, d, vv = moulded(shell_bvh, c, ax, ay, az, hw, hh, r, height, nu, nv)
            ob = C.mesh_object(f"Glove.{side}.{nm}", Vp, Fp, coll, mat=mats[key])
            set_attrs(ob, Vp, ed=d, along=vv, hi=np.clip(d / 5.0, 0, 1) * (0.55 if hi is None else hi))
            ob["sgt_clay"] = (0.30, 0.30, 0.32)
            parts.append(ob)
            return ob
        # 2026-12-22 (the drawn glove, ref/zoom_arm_rhand_grip_x8.png): a separate moulded dome on each knuckle, a padded
        # panel with a raised border on the back of the hand behind them, three segment pads a finger (the last over where the nail showed). Rounds 6 to 9's
        # one-piece 92 x 36 guard was a lump that folded into spikes over the bent knuckles.
        dome = []
        for i, h in enumerate(heads):
            c = h - y * 5.0
            Vp, Fp, d, vv = moulded(shell_bvh, c, x, y, z, 9.3, 11.5, 0.62,
                                    lambda u, v, q: 2.6 + 2.6 * max(0.0, 1 - (u / 9.3) ** 2 - (v / 11.5) ** 2), 14, 16)
            dome.append((Vp, Fp, d, vv))
        Vg = np.vstack([q[0] for q in dome])
        Fg = [tuple(int(a) + sum(len(q[0]) for q in dome[:i]) for a in f) for i, q in enumerate(dome) for f in q[1]]
        gd = C.mesh_object(f"Glove.{side}.Knuckle", Vg, Fg, coll, mat=mats["guard"])
        dg = np.concatenate([q[2] for q in dome])
        set_attrs(gd, Vg, ed=dg + 1.2, along=np.concatenate([q[3] for q in dome]), hi=np.clip((dg - 2.0) / 5.0, 0, 1))
        gd["sgt_clay"] = (0.30, 0.30, 0.32)
        parts.append(gd)
        plate("Panel", "panel", O - y * 43.0 - x * 1.0, x, y, z, 30.5, 22.5, 0.30,
              lambda u, v, q: 2.4 - 0.9 * smoothstep(3.0, 4.2, q) + 0.5 * smoothstep(5.0, 9.0, q), 30, 22, hi=0.45)
        for k in (2, 3, 4, 5):
            for i, (tag, share, hw, hh, th) in enumerate((("Prox", 0.60, 7.8, 0.25, 2.0), ("", 0.50, 7.3, 0.33, 1.9), ("Tip", 0.52, 6.7, 0.40, 1.1))):
                a = C.bone_mm(f"finger{k}-{i + 1}.{side}")
                b = C.bone_mm(f"finger{k}-{i + 1}.{side}", "tail") if i == 2 else C.bone_mm(f"finger{k}-{i + 2}.{side}")
                ln = float(np.linalg.norm(b - a))
                gy = (b - a) / ln
                gx = x - gy * (x @ gy)
                gx /= np.linalg.norm(gx)
                gz = np.cross(gx, gy)
                gz = gz if gz @ z > 0 else -gz
                w = hw * (0.88 if k == 5 else 1.0)
                plate(f"Pad.{k}" + (f".{tag}" if tag else ""), "pad", a + gy * share * ln, gx, gy, gz, w, hh * ln, 0.42,
                      lambda u, v, q, th=th, w=w: th - 0.5 * (u / w) ** 2, 14, 16)
        # round 6: the palm-heel reinforcement: a 0.8 mm synthetic-leather patch laid on the palm side (rays from the
        # palm onto the shell), so the palm front moves out under 1 mm
        Vq, Fq = plate_on(shell_bvh, O - y * PALM_PATCH["back"], x, y, -z, PALM_PATCH["half_w"], PALM_PATCH["half_h"],
                          PALM_PATCH["thick"] - 0.6, nu=24, nv=18, edge=4.0)
        Vq = Vq - (-z) * 0.45                       # plate_on lifts 0.6 + thick: the sheet 0.15-0.35 over the shell
        pp = C.mesh_object(f"Glove.{side}.PalmPatch", Vq, Fq, coll, mat=mats["palm"])
        pp["sgt_clay"] = (0.36, 0.36, 0.38)
        set_attrs(pp, Vq, **{k_: v_ for k_, v_ in shell_attrs(Vq, Fq, side, bd).items() if k_ != "seam"})
        parts.append(pp)
        # round 6: the cuff's closure: a hook-and-loop tab lying on the cuff's back (dorsal) side, its pull end raised
        el_, wr_ = C.bone_mm(f"lowerarm01.{side}"), C.bone_mm(f"wrist.{side}")
        da = (wr_ - el_) / np.linalg.norm(wr_ - el_)
        zc = z - da * (z @ da)
        zc /= np.linalg.norm(zc)
        xc = np.cross(da, zc)
        # 2026-12-22: a webbing strap round the cuff, 17 wide and 1.4 thick, its hook-and-loop end lapped over the back
        c0 = wr_ - da * (CUFF_LEN * 0.5 - 3.0)
        prof = [(-8.5, -0.3), (-8.2, 1.1), (-7.4, 1.4), (-4.0, 1.4), (0.0, 1.5), (4.0, 1.4), (7.4, 1.4), (8.2, 1.1), (8.5, -0.3)]
        Vt, Ft, ea, aa = [], [], [], []
        nt_ = 72
        from mathutils import Vector
        for i in range(nt_):
            t = 2 * math.pi * i / nt_
            dr = math.cos(t) * zc + math.sin(t) * xc
            for w_, h_ in prof:
                q = c0 + da * w_
                hit = shell_bvh.ray_cast(Vector(q + dr * 90.0), Vector(-dr), 90.0)
                q = np.array(hit[0]) if hit[0] is not None else q + dr * 35.0
                Vt.append(q + dr * h_)
                ea.append(8.5 - abs(w_))
                aa.append(t * 36.0)
        m_ = len(prof)
        Ft = [(i * m_ + j_, i * m_ + j_ + 1, ((i + 1) % nt_) * m_ + j_ + 1, ((i + 1) % nt_) * m_ + j_) for i in range(nt_) for j_ in range(m_ - 1)]
        Vt = np.array(Vt)
        f_ = Ft[0]
        if np.cross(Vt[f_[1]] - Vt[f_[0]], Vt[f_[3]] - Vt[f_[0]]) @ zc < 0:
            Ft = [t_[::-1] for t_ in Ft]
        st = C.mesh_object(f"Glove.{side}.CuffStrap", Vt, Ft, coll, mat=mats["pad"])
        set_attrs(st, Vt, ed=np.array(ea) + 0.4, along=np.array(aa), hi=0.25)
        st["sgt_clay"] = (0.32, 0.32, 0.34)
        parts.append(st)
        strap_bvh = C.bvh_from(np.vstack([V, Vt]), list(F) + [tuple(a + len(V) for a in f) for f in Ft])
        Vt, Ft, d_, v_ = moulded(strap_bvh, c0, xc, da, zc, 15.0, 7.2, 0.25, lambda u, v, q: 1.2 + 0.8 * smoothstep(8.0, 15.0, u), 16, 10)
        tb = C.mesh_object(f"Glove.{side}.CuffTab", Vt, Ft, coll, mat=mats["guard"])
        set_attrs(tb, Vt, ed=d_, along=v_, hi=np.clip(d_ / 4, 0, 1) * 0.6)
        tb["sgt_clay"] = (0.32, 0.32, 0.34)
        parts.append(tb)
        for o in parts:
            C.bind(o, body, rig)
            if o is sh:
                C.solidify(o, 1.0, inward=True)
            elif o.name.endswith('PalmPatch'):
                C.solidify(o, 0.6, inward=False)        # round 6: the patch's top under 1 mm over the shell
            C.subsurf(o, 1)
        objs += parts
        Vw, _ = C.evaluated_world_mm(sh)
        meas[side] = {"knuckle_dome_mm": [18.6, 23.0, 5.2],
                      "knuckle_breadth_mm": round(float(np.linalg.norm(heads[3] - heads[0])), 1),
                      "cuff_len_mm": CUFF_LEN, "verts": len(Vw)}
    import gloves_mat
    lib = {"gloves_mat": gloves_mat.apply(coll)}
    rest = C.clearance(objs, body, "rest")
    used = C.apply_hero_pose(rig)
    posed = C.clearance(objs, body, "hero pose")
    C.rest_pose(rig)
    C.save_part(TAG, coll, {"measure_mm": meas, "clearance_rest": rest, "clearance_posed": posed, "pose": used,
                            "materials": lib})
    if "--no-render" not in args:
        wr = C.bone_mm("wrist.L")
        C.render_part(TAG, coll, (wr[0] + 30, wr[1] - 70, wr[2] - 50), (330, 330), crops=("ref.hands_rifle", "ref.soldier_full"))
        C.rest_pose(rig)
        O, x, y, z, _ = hand_frame("L")
        C.render_view(TAG, [coll], "rest_dorsal_L", O + z * 500 - y * 30, O - y * 30, 300)


if __name__ == "__main__":
    main()
