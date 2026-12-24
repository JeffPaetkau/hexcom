"""The two CMU clips retargeted onto Morgan.Rig, and the static Rest and Hero actions. Used by figure.py.

Lifted from the first exporter (2026-11-15; how the retarget works and what is wrong with it: export_godot.md, "Motion").
The standing man's real animation is made in scripts/anim and the game's AnimationTree; these clips stay for scenes/Morgan.tscn.
"""
import json
import math
import os
import urllib.request

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

PROJECT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CACHE = os.path.join(PROJECT, "cache", "godot")
MOCAP = os.path.join(PROJECT, "assets", "mocap", "cmu")
HERO_JSON = os.path.join(PROJECT, "scripts", "stages", "hero_pose.json")
CMU_URL = "https://raw.githubusercontent.com/meshula/cmu-mocap/master/data/{subject:03d}/{name}.bvh"
FPS = 30
SRC_FPS = 120
WALK = ("35_01", 35)
IDLE = ("77_02", 77)
IDLE_SECONDS = 6.0

# target bone -> (its direction end: a bone whose head ends the segment, or TAIL; None = no alignment),
# source joint, source end. The trunk, neck and head are not aligned: both rests stand upright there and
# the two skeletons put those joints at different anatomical points (CMU's Neck sits on Spine1), so
# matching segment directions bent him forward; the limbs are aligned (A-pose arms onto T-pose arms,
# MPFB's slightly bent rest legs onto straight ones).
MAP = {
    "root": (None, "Hips", None),
    "spine05": (None, "LowerBack", None),
    "spine03": (None, "Spine", None),
    "spine02": (None, "Spine1", None),
    "neck01": (None, "Neck", None),
    "neck02": (None, "Neck1", None),
    "head": (None, "Head", None),
}
for s, S in (("L", "Left"), ("R", "Right")):
    MAP.update({
        f"clavicle.{s}": (f"upperarm01.{s}", f"{S}Shoulder", f"{S}Arm"),
        f"upperarm01.{s}": (f"lowerarm01.{s}", f"{S}Arm", f"{S}ForeArm"),
        f"lowerarm01.{s}": (f"wrist.{s}", f"{S}ForeArm", f"{S}Hand"),
        f"wrist.{s}": (f"finger3-1.{s}", f"{S}Hand", f"{S}HandIndex1"),
        f"upperleg01.{s}": (f"lowerleg01.{s}", f"{S}UpLeg", f"{S}Leg"),
        f"lowerleg01.{s}": (f"foot.{s}", f"{S}Leg", f"{S}Foot"),
        f"foot.{s}": (f"toe3-1.{s}", f"{S}Foot", f"{S}ToeBase"),
    })



def say(*a):
    print("[figure]", *a, flush=True)


def fetch(name, subject):
    os.makedirs(MOCAP, exist_ok=True)
    path = os.path.join(MOCAP, f"{name}.bvh")
    if not os.path.exists(path):
        url = CMU_URL.format(subject=subject, name=name)
        say(f"downloading {url}")
        with urllib.request.urlopen(url, timeout=60) as r:
            data = r.read()
        if not data.startswith(b"HIERARCHY"):
            raise RuntimeError(f"{url} is not a BVH file")
        open(path, "wb").write(data)
    return path


def load_bvh(path):
    before = set(bpy.data.objects)
    bpy.ops.import_anim.bvh(filepath=path, target="ARMATURE", global_scale=1.0, frame_start=1, use_fps_scale=False,
                            update_scene_fps=False, update_scene_duration=False, use_cyclic=False,
                            rotate_mode="NATIVE", axis_forward="-Z", axis_up="Y")
    src = next(o for o in bpy.data.objects if o not in before)
    act = src.animation_data.action
    last = int(max(k.co[0] for fc in _fcurves(act) for k in fc.keyframe_points))
    return src, last


def _fcurves(act):
    if hasattr(act, "fcurves") and len(act.fcurves):
        return act.fcurves
    out = []
    for layer in getattr(act, "layers", []):
        for strip in layer.strips:
            for bag in strip.channelbags:
                out += list(bag.fcurves)
    return out


def sample_source(src, frames):
    """World rotations (3x3) and joint heads of every source bone at each frame (scene frame numbers)."""
    names = [b.name for b in src.data.bones]
    rots = {n: [] for n in names}
    pos = {n: [] for n in names}
    tails = {n: [] for n in names}
    sc = bpy.context.scene
    for f in frames:
        sc.frame_set(int(f))
        mw = src.matrix_world
        for n in names:
            pb = src.pose.bones[n]
            m = mw @ pb.matrix
            rots[n].append(m.to_3x3().normalized())
            pos[n].append(mw @ pb.head)
            tails[n].append(mw @ pb.tail)
    return rots, pos, tails


def facing_of(pos, i):
    left = pos["LeftUpLeg"][i] - pos["RightUpLeg"][i]
    left.z = 0
    fwd = left.normalized().cross(Vector((0, 0, 1)))
    return fwd


def heading_rotation(src_dir, dst=Vector((0, -1, 0))):
    a = math.atan2(src_dir.y, src_dir.x)
    b = math.atan2(dst.y, dst.x)
    return Matrix.Rotation(b - a, 3, "Z")


class Target:
    def __init__(self, rig):
        self.rig = rig
        self.bones = rig.data.bones
        self.order = []

        def walk(b):
            self.order.append(b.name)
            for c in b.children:
                walk(c)
        for b in self.bones:
            if b.parent is None:
                walk(b)
        self.rest = {b.name: b.matrix_local.copy() for b in self.bones}
        self.rel = {b.name: (self.rest[b.parent.name].inverted() @ self.rest[b.name]) if b.parent else self.rest[b.name]
                    for b in self.bones}

    def head(self, n):
        return self.rest[n].translation.copy()

    def tail(self, n):
        return self.bones[n].tail_local.copy()

    def fk(self, basis):
        """Armature-space posed matrices for every bone given {name: basis 4x4} (missing = identity)."""
        posed = {}
        for n in self.order:
            b = self.bones[n]
            B = basis.get(n, Matrix.Identity(4))
            posed[n] = (posed[b.parent.name] @ self.rel[n] @ B) if b.parent else (self.rel[n] @ B)
        return posed


def retarget(tgt, src, s_frames, hero_fingers, travel_dir=None):
    """Bake the source frames onto the target: returns a list of {bone: basis 4x4} and per-frame root positions."""
    rots, pos, tails = sample_source(src, [1] + list(s_frames))
    # index 0 is the T-pose (frame 1)
    up = Vector((0, 0, 1))
    f_rest = facing_of(pos, 0)
    G_rest = heading_rotation(f_rest)
    if travel_dir is None:
        fw = Vector((0, 0, 0))
        for i in range(1, len(s_frames) + 1):
            fw += facing_of(pos, i)
        travel_dir = fw.normalized()
    G_walk = heading_rotation(travel_dir)

    def src_end(n, end, i):
        return (tails[n][i] if end == "TAIL" else pos[end][i])

    aligned = {}
    for t, (tend, s, send) in MAP.items():
        T_rest = tgt.rest[t].to_3x3()
        if tend is None:
            aligned[t] = T_rest
            continue
        d_t = ((tgt.tail(t) if tend == "TAIL" else tgt.head(tend)) - tgt.head(t)).normalized()
        seg = G_rest @ (src_end(s, send, 0) - pos[s][0])
        if seg.length < 1e-6:
            raise RuntimeError(f"source segment {s} -> {send} has no length; map it to another end joint")
        d_s = seg.normalized()
        C = d_t.rotation_difference(d_s).to_matrix()
        aligned[t] = C @ T_rest
    S_rest_inv = {s: rots[s][0].inverted() for (_, s, _) in MAP.values()}

    # scale from leg lengths
    def leglen_src(i):
        return (pos["LeftUpLeg"][i] - pos["LeftLeg"][i]).length + (pos["LeftLeg"][i] - pos["LeftFoot"][i]).length
    leg_t = (tgt.head("upperleg01.L") - tgt.head("lowerleg01.L")).length + \
        (tgt.head("lowerleg01.L") - tgt.head("foot.L")).length
    scale = leg_t / leglen_src(0)

    frames = []
    hips0 = pos["Hips"][0]
    root_rest = tgt.head("root")
    for i in range(1, len(s_frames) + 1):
        world = {}
        for t, (_, s, _) in MAP.items():
            world[t] = G_walk @ rots[s][i] @ S_rest_inv[s] @ G_rest.inverted() @ aligned[t]
        root_pos = root_rest + scale * (G_walk @ (pos["Hips"][i] - hips0))
        basis = {}
        posed = {}
        for n in tgt.order:
            b = tgt.bones[n]
            if n in hero_fingers:
                basis[n] = hero_fingers[n].to_matrix().to_4x4()
            if n in world:
                if b.parent is None:
                    P = Matrix.Translation(root_pos) @ world[n].to_4x4()
                    basis[n] = tgt.rel[n].inverted() @ P
                else:
                    loc = (posed[b.parent.name] @ tgt.rel[n]).translation
                    P = Matrix.Translation(loc) @ world[n].to_4x4()
                    basis[n] = tgt.rel[n].inverted() @ posed[b.parent.name].inverted() @ P
            B = basis.get(n, Matrix.Identity(4))
            posed[n] = (posed[b.parent.name] @ tgt.rel[n] @ B) if b.parent else (tgt.rel[n] @ B)
        frames.append(basis)
    return frames, scale, G_walk


def contact_points(tgt, boots):
    """Each boot's heel and toe sole points, in its foot bone's rest frame."""
    me = boots.data
    co = np.array([v.co for v in me.vertices]) @ np.array(boots.matrix_world.to_3x3()).T + np.array(boots.matrix_world.translation)
    pts = {}
    for side, sign in (("L", 1), ("R", -1)):
        sel = co[co[:, 0] * sign > 0.02]
        zmin = sel[:, 2].min()
        sole = sel[sel[:, 2] < zmin + 0.012]
        heel = sole[sole[:, 1].argmax()]
        toe = sole[sole[:, 1].argmin()]
        inv = tgt.rest[f"foot.{side}"].inverted()
        pts[side] = [inv @ Vector(heel), inv @ Vector(toe)]
        say(f"boot {side}: sole z {zmin * 1000:.1f} mm, heel {Vector(heel)}, toe {Vector(toe)}")
    return pts, float(min(co[:, 2]))


def ground(tgt, frames, pts):
    """Pin the lowest sole point to z = 0 each frame; returns contact info per frame."""
    info = []
    for basis in frames:
        posed = tgt.fk(basis)
        world = {s: [posed[f"foot.{s}"] @ p for p in pts[s]] for s in pts}
        low = min(p.z for s in world for p in world[s])
        r = basis["root"]
        P = tgt.rel["root"] @ r
        P = Matrix.Translation((0, 0, -low)) @ P
        basis["root"] = tgt.rel["root"].inverted() @ P
        for s in world:
            for p in world[s]:
                p.z -= low
        info.append(world)
    return info


def fix_feet(tgt, frames, sole, toe_out_deg=6.0, flat_deg=(8.0, 20.0), tilt_deg=(-65.0, 30.0), near=0.03):
    """Re-aim each foot from its sole rather than from the CMU ankle-to-ball segment, whose roll and yaw
    do not carry over to MPFB's foot (the boots came out pigeon-toed, rolled onto an edge in the swing and
    heel-down in stance). Kept from the retarget: the ankle position and the sole's heel-to-toe tilt
    (clamped to tilt_deg). Set here: no roll (the sole's width level), the heading of the pelvis turned out
    by toe_out_deg, and, on a foot within `near` of the lower foot, a tilt under flat_deg[0] eased to flat
    (fading out by flat_deg[1], so heel strike and heel-off keep their angle)."""
    up = Vector((0, 0, 1))
    root_fwd = tgt.rest["root"].to_3x3().inverted() @ Vector((0, -1, 0))
    loc = {}
    for s in sole:
        R0 = tgt.rest[f"foot.{s}"]
        f0 = (R0 @ sole[s][1]) - (R0 @ sole[s][0])
        f0.z = 0
        Ri = R0.to_3x3().inverted()
        loc[s] = _frame(Ri @ f0.normalized(), Ri @ up)

    for basis in frames:
        P = tgt.fk(basis)
        h = P["root"].to_3x3() @ root_fwd
        h.z = 0
        h.normalize()
        low = {s: min((P[f"foot.{s}"] @ p).z for p in sole[s]) for s in sole}
        lowest = min(low.values())
        for s, sign in (("L", 1.0), ("R", -1.0)):
            n = f"foot.{s}"
            f = P[n].to_3x3() @ loc[s].col[0]
            tilt = math.degrees(math.asin(max(-1.0, min(1.0, f.z))))
            tilt = max(tilt_deg[0], min(tilt_deg[1], tilt))
            a = abs(tilt)
            w = 1.0 if a <= flat_deg[0] else 0.0 if a >= flat_deg[1] else (flat_deg[1] - a) / (flat_deg[1] - flat_deg[0])
            if low[s] - lowest > near:
                w = 0.0
            tilt = math.radians(tilt * (1.0 - w))
            hd = Matrix.Rotation(math.radians(toe_out_deg) * sign, 3, "Z") @ h
            fd = hd * math.cos(tilt) + Vector((0, 0, math.sin(tilt)))
            Rd = _frame(fd, up) @ loc[s].transposed()
            Pn = Matrix.Translation(P[n].translation) @ Rd.to_4x4()
            parent = tgt.bones[n].parent.name
            basis[n] = tgt.rel[n].inverted() @ P[parent].inverted() @ Pn
            P[n] = Pn


def _frame(f, u):
    """Orthonormal 3x3 with columns: f, u made perpendicular to f, and their cross product."""
    f = f.normalized()
    u = (u - f * u.dot(f)).normalized()
    m = Matrix.Identity(3)
    for i, c in enumerate((f, u, f.cross(u))):
        m.col[i] = c
    return m


def static_frames(tgt, basis, pts):
    """A two-frame static action's frames, grounded on the lowest sole point."""
    frames = [{n: B.copy() for n, B in basis.items()}]
    if "root" not in frames[0]:
        frames[0]["root"] = Matrix.Identity(4)
    ground(tgt, frames, pts)
    return [frames[0], {n: B.copy() for n, B in frames[0].items()}]


def contacts(tgt, basis, pts):
    posed = tgt.fk(basis)
    return {s: [posed[f"foot.{s}"] @ p for p in pts[s]] for s in pts}


def leg_lift(tgt, basis, side, dz):
    """Two-bone IK: move the ankle of one leg up by dz (m), keeping the knee's bend plane and the foot's
    orientation; rewrites the basis of upperleg01, lowerleg01 and foot."""
    posed = tgt.fk(basis)
    ul, ll, ft = f"upperleg01.{side}", f"lowerleg01.{side}", f"foot.{side}"
    H, K, A = posed[ul].translation, posed[ll].translation, posed[ft].translation
    T = A + Vector((0, 0, dz))
    l1, l2 = (K - H).length, (A - K).length
    d = min((T - H).length, l1 + l2 - 1e-4)
    u = (T - H).normalized()
    T = H + u * d
    a = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
    h = math.sqrt(max(l1 * l1 - a * a, 0.0))
    w = (K - H) - u * (K - H).dot(u)
    if w.length < 1e-6:
        return
    K2 = H + u * a + w.normalized() * h

    def about(p, R):
        return Matrix.Translation(p) @ R.to_4x4() @ Matrix.Translation(-p)
    R1 = (K - H).rotation_difference(K2 - H).to_matrix()
    M1 = about(H, R1)
    Mth = M1 @ posed[ul]
    Msh = M1 @ posed[ll]
    A1 = M1 @ A
    R2 = (A1 - K2).rotation_difference(T - K2).to_matrix()
    Msh = about(K2, R2) @ Msh
    Mft = Matrix.Translation(T) @ posed[ft].to_3x3().to_4x4()
    bones = tgt.bones
    I = Matrix.Identity(4)
    basis[ul] = tgt.rel[ul].inverted() @ posed[bones[ul].parent.name].inverted() @ Mth
    # the twist bones between thigh and shin and between shin and foot keep their basis
    mid = bones[ll].parent.name
    posed_mid = Mth @ tgt.rel[mid] @ basis.get(mid, I) if bones[mid].parent.name == ul else None
    if posed_mid is None:
        return
    basis[ll] = tgt.rel[ll].inverted() @ posed_mid.inverted() @ Msh
    mid2 = bones[ft].parent.name
    if bones[mid2].parent.name != ll:
        return
    posed_mid2 = Msh @ tgt.rel[mid2] @ basis.get(mid2, I)
    basis[ft] = tgt.rel[ft].inverted() @ posed_mid2.inverted() @ Mft


def clean_feet(tgt, frames, pts, v, fps=FPS, near=0.04, fast=0.35, clearance=0.012):
    """For a looped, in-place walk moving at v: pin the ground to the sole point that is still (the
    slowest of those within `near` of the lowest) rather than to the lowest, smooth that over three frames,
    then lift any sole point that is moving faster than `fast` m/s but lower than `clearance` with leg IK,
    so a foot that arrives early skims in rather than skating on the ground. frames[-1] == frames[0]."""
    N = len(frames) - 1

    def world(P, k, s, j):
        p = P[k % N][s][j]
        return Vector((p.x, p.y - v * k / fps, p.z))

    def speeds(P):
        sp = []
        for k in range(N):
            sp.append({s: [((world(P, k + 1, s, j) - world(P, k - 1, s, j)).xy.length * fps / 2) for j in range(2)]
                       for s in pts})
        return sp
    P = [contacts(tgt, frames[k], pts) for k in range(N)]
    sp = speeds(P)
    dz = []
    for k in range(N):
        cand = [(P[k][s][j].z, sp[k][s][j]) for s in pts for j in range(2)]
        low = min(z for z, _ in cand)
        z_support = min((c for c in cand if c[0] <= low + near), key=lambda c: c[1])[0]
        dz.append(-z_support)
    dz = [(dz[(k - 1) % N] + 2 * dz[k] + dz[(k + 1) % N]) / 4 for k in range(N)]
    R = tgt.rel["root"]
    for k in range(N):
        frames[k]["root"] = R.inverted() @ Matrix.Translation((0, 0, dz[k])) @ R @ frames[k]["root"]
    P = [contacts(tgt, frames[k], pts) for k in range(N)]
    sp = speeds(P)
    lifted = 0
    for k in range(N):
        for s in pts:
            low = [P[k][s][j].z for j in range(2) if sp[k][s][j] > fast]
            if low and min(low) < clearance:
                leg_lift(tgt, frames[k], s, clearance - min(low))
                lifted += 1
    frames[N] = {n: B.copy() for n, B in frames[0].items()}
    say(f"  feet: ground pinned to the still sole point, {lifted} foot-frames lifted clear")
    return [contacts(tgt, frames[k], pts) for k in range(N + 1)]


def make_loop(frames, n_blend=None):
    """Spread the mismatch between frame N (a copy of the next cycle's start) and frame 0 over the cycle,
    and remove the root's linear horizontal drift. frames has N+1 entries; returns N+1 with last == first."""
    N = len(frames) - 1
    first, last = frames[0], frames[N]
    out = []
    drift = last["root"].translation - first["root"].translation
    for k, basis in enumerate(frames):
        u = k / N
        nb = {}
        for n, B in basis.items():
            q = B.to_quaternion()
            if n in first and n in last:
                d = last[n].to_quaternion() @ first[n].to_quaternion().inverted()
                q = Quaternion((1, 0, 0, 0)).slerp(d.inverted(), u) @ q
            t = B.translation.copy()
            if n == "root":
                t = t - drift * u
            nb[n] = Matrix.Translation(t) @ q.to_matrix().to_4x4()
        out.append(nb)
    out[N] = {n: B.copy() for n, B in out[0].items()}
    return out, drift


def center_root(tgt, frames):
    """In place: the hips' sway stays, their mean horizontal offset from the rest position goes."""
    R = tgt.rel["root"]
    arm = [(R @ f["root"]).translation for f in frames]
    mean = sum(arm, Vector()) / len(arm) - tgt.head("root")
    for basis in frames:
        P = Matrix.Translation((-mean.x, -mean.y, 0)) @ R @ basis["root"]
        basis["root"] = R.inverted() @ P


def gait_cycle(src, last):
    """Two successive plants of the left foot (its speed drops under a threshold) at 120 fps."""
    frames = list(range(2, last + 1))
    _, pos, _ = sample_source(src, frames)
    # The ankle's speed is too noisy at 120 fps to threshold; its height is not: a plant is where the
    # left ankle comes down through a quarter of its swing height.
    p = np.array([[v.x, v.y, v.z] for v in pos["LeftFoot"]])
    hips = np.array([[v.x, v.y] for v in pos["Hips"]])
    v_hips = np.linalg.norm(hips[-1] - hips[0]) / (len(frames) / SRC_FPS)
    z = p[:, 2]
    thr = z.min() + 0.25 * (z.max() - z.min())
    starts = [i for i in range(1, len(z)) if z[i] <= thr < z[i - 1]]
    # skip the start-up: take the last two plants that are a full cycle apart
    best = None
    for a, b in zip(starts, starts[1:]):
        if 0.7 * SRC_FPS < b - a < 1.6 * SRC_FPS:
            best = (a, b)
    if best is None:
        raise RuntimeError(f"no gait cycle found in the walk; plants at {starts}")
    a, b = best
    travel = Vector((hips[-1][0] - hips[0][0], hips[-1][1] - hips[0][1], 0)).normalized()
    return frames[a], frames[b], travel, v_hips


def quiet_window(src, last, seconds):
    """The idle window (seconds long) where the hips move least and the ends match best."""
    step = SRC_FPS // FPS
    frames = list(range(2, last + 1, step))
    rots, pos, _ = sample_source(src, frames)
    hips = np.array([[v.x, v.y, v.z] for v in pos["Hips"]])
    n = int(seconds * FPS)
    best, best_i = 1e9, 0
    for i in range(0, len(frames) - n - 1, 3):
        seg = hips[i:i + n + 1]
        wander = np.ptp(seg[:, 0]) + np.ptp(seg[:, 1])
        ends = np.linalg.norm(seg[-1] - seg[0])
        ang = sum(rots[j][i].to_quaternion().rotation_difference(rots[j][i + n].to_quaternion()).angle
                  for j in ("Hips", "Spine1", "Head", "LeftArm", "RightArm", "LeftUpLeg", "RightUpLeg"))
        score = wander + 2 * ends + 0.05 * ang
        if score < best:
            best, best_i = score, i
    return frames[best_i], frames[best_i + n], best


def key_action(rig, name, frames, bones):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = act
    prev = {}
    for k, basis in enumerate(frames):
        for n in bones:
            pb = rig.pose.bones[n]
            B = basis.get(n, Matrix.Identity(4))
            q = B.to_quaternion()
            if n in prev and prev[n].dot(q) < 0:
                q = -q
            prev[n] = q
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = q
            pb.keyframe_insert("rotation_quaternion", frame=k, group=n)
            if n == "root":
                pb.location = B.translation
                pb.keyframe_insert("location", frame=k, group=n)
    for fc in _fcurves(act):
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"
    rig.animation_data.action = None
    track = rig.animation_data.nla_tracks.new()
    track.name = name
    track.strips.new(name, 0, act)
    track.mute = True
    return act


def slide_report(info, v, fps=FPS):
    """How far a sole point (each heel and toe on its own) slides on the ground while it is down, once the
    body travels forward at v (m/s): the worst and the mean over its contacts, metres."""
    runs = []
    for side in ("L", "R"):
        for j in range(2):
            run = []
            for k, w in enumerate(info + [None]):
                pt = w[side][j] if w is not None else None
                if pt is not None and pt.z < 0.01:
                    q = pt + Vector((0, -v * k / fps, 0))
                    run.append(Vector((q.x, q.y)))
                else:
                    if len(run) > 2:
                        runs.append(max((p - run[0]).length for p in run))
                    run = []
    return (max(runs), sum(runs) / len(runs)) if runs else (0.0, 0.0)


def planted_speed(info, fps=FPS):
    sp = []
    for side in ("L", "R"):
        for k in range(1, len(info)):
            a = min(info[k - 1][side], key=lambda p: p.z)
            b = min(info[k][side], key=lambda p: p.z)
            if a.z < 0.005 and b.z < 0.005:
                sp.append((b.y - a.y) * fps)  # in place, a planted foot slides back (+Y) as fast as he walks
    return float(np.median(sp)) if sp else 0.0

def add_actions(rig, boots):
    """Walk, Idle, Rest and Hero on muted NLA tracks. Returns the record for morgan_motion.json."""
    rig.animation_data_clear()
    rig.data.pose_position = "POSE"
    tgt = Target(rig)
    hero = json.load(open(HERO_JSON))
    quats = {n: Quaternion(q) for n, q in hero["bones"].items()}
    fingers = {n: q for n, q in quats.items() if n.startswith(("finger", "metacarpal"))}
    hero_pose = {n: q.to_matrix().to_4x4() for n, q in quats.items()}
    r = hero["root_bone"]
    hero_pose[r] = Matrix.Translation(hero["root_location"]) @ hero_pose.get(r, Matrix.Identity(4))
    pts, sole_z = contact_points(tgt, boots)
    keyed = sorted(set(MAP) | set(fingers) | set(hero_pose))
    motion = {"source": "CMU Graphics Lab Motion Capture Database (mocap.cs.cmu.edu), BVH by B. Hahne via "
                        "github.com/meshula/cmu-mocap", "fps": FPS, "in_place": True}

    src, last = load_bvh(fetch(*WALK))
    a, b, travel, v_src = gait_cycle(src, last)
    step = (b - a) / round((b - a) / (SRC_FPS / FPS))
    s_frames = [a + round(k * step) for k in range(round((b - a) / step) + 1)]
    frames, scale, _ = retarget(tgt, src, s_frames, fingers, travel_dir=travel)
    frames, drift = make_loop(frames)
    center_root(tgt, frames)
    fix_feet(tgt, frames, pts)
    info = ground(tgt, frames, pts)
    v = planted_speed(info)
    info = clean_feet(tgt, frames, pts, v)
    worst, mean = slide_report(info, v)
    say(f"walk: planted-foot speed {v:.3f} m/s, slide worst {worst * 100:.1f} cm mean {mean * 100:.1f} cm")
    key_action(rig, "Walk", frames, keyed)
    motion["walk"] = {"clip": WALK[0], "seconds": (len(frames) - 1) / FPS, "speed_mps": round(v, 4), "slide_cm_worst": round(worst * 100, 1)}
    act = src.animation_data.action
    bpy.data.objects.remove(src, do_unlink=True); bpy.data.actions.remove(act)

    src, last = load_bvh(fetch(*IDLE))
    a, b, _ = quiet_window(src, last, IDLE_SECONDS)
    frames, _, _ = retarget(tgt, src, list(range(a, b + 1, SRC_FPS // FPS)), fingers)
    frames, drift = make_loop(frames)
    center_root(tgt, frames)
    fix_feet(tgt, frames, pts)
    ground(tgt, frames, pts)
    key_action(rig, "Idle", frames, keyed)
    motion["idle"] = {"clip": IDLE[0], "seconds": (len(frames) - 1) / FPS}
    act = src.animation_data.action
    bpy.data.objects.remove(src, do_unlink=True); bpy.data.actions.remove(act)

    key_action(rig, "Rest", static_frames(tgt, {}, pts), keyed)
    key_action(rig, "Hero", static_frames(tgt, hero_pose, pts), keyed)
    for pb in rig.pose.bones:
        pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0)
    bpy.context.scene.frame_set(0); bpy.context.scene.render.fps = FPS
    motion["rest_sole_z_m"] = round(sole_z, 4)
    return motion
