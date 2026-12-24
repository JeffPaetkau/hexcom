"""Weapon-independent sockets: writes scripts/stages/sockets.json (the data; nothing in the engine needs this file).

  "$SGT_PYIMG" scripts/stages/sockets.py [--measure] [--pose FILE] [--draft]

The rule, for every socket: a frame A fixed to a bone and a frame F fixed to the weapon coincide,
    bone * A = weapon * F.
The body's frames (hands, chest, back, holster) never name a weapon; each weapon brings its own F for the same names.
--measure reads the holster's box and the back's kit out of the part caches with Blender (cache/stages/socket_anchors.json);
otherwise the last measurement is used. Follow-up of a new pose: run it again.
README "Sockets". Units: metres; bones as in Morgan.Rig (glTF and Godot keep the same bone axes, checked on morgan.glb).
"""
import argparse
import json
import math
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
ANCHORS = os.path.join(PROJECT, "cache", "stages", "socket_anchors.json")
OUT = os.path.join(HERE, "sockets.json")

if "bpy" in sys.modules or os.path.basename(sys.executable).lower().startswith("blender"):
    import bpy                                         # the --measure half, inside Blender
    res = {}
    for part, names in (("belt", ("Belt.",)), ("carrier", ("Carrier.",))):
        bpy.ops.wm.open_mainfile(filepath=os.path.join(PROJECT, "cache", "parts", f"{part}.blend"))
        for o in bpy.data.objects:
            if o.type == "MESH" and o.name.startswith(names):
                V = [[round(c, 5) for c in (o.matrix_world @ v.co)] for v in o.data.vertices]
                res[o.name] = V if o.name == "Belt.Holster" else [v for v in V if v[1] > 0.10][::7]
    with open(ANCHORS, "w", encoding="utf-8") as f:
        json.dump({k: v for k, v in res.items() if v}, f)
    sys.exit(0)

import numpy as np  # noqa: E402
sys.path.insert(0, HERE)
import pose_solve as PS  # noqa: E402

C_GLTF = np.array([[1.0, 0, 0], [0, 0, 1], [0, -1, 0]])     # a point of an object: Blender (x, y, z) -> glTF (x, z, -y)
P9 = {"length": 0.196, "bore_to_top": 0.012}


def unit(v):
    return np.asarray(v, float) / np.linalg.norm(v)


def frame(x, z, o):
    """x kept, z made square to it."""
    x = unit(x)
    z = np.asarray(z, float)
    z = unit(z - x * (z @ x))
    M = np.eye(4)
    M[:3, :3], M[:3, 3] = np.stack([x, np.cross(z, x), z], 1), o
    return M


def entry(M, weapon=False):
    """A frame as data: position, quaternion (x, y, z, w) and the named axes; for a weapon's frame also in glTF / Godot axes."""
    q = PS.Rot.from_matrix(M[:3, :3]).as_quat()
    q = -q if q[3] < 0 else q
    e = {"position": [round(float(v), 5) for v in M[:3, 3]], "quaternion_xyzw": [round(float(v), 6) for v in q]}
    if weapon:
        R = C_GLTF @ M[:3, :3]
        q = PS.Rot.from_matrix(R).as_quat()
        q = -q if q[3] < 0 else q
        e = {"blender": e, "godot": {"position": [round(float(v), 5) for v in C_GLTF @ M[:3, 3]],
                                     "quaternion_xyzw": [round(float(v), 6) for v in q]}}
    return e


def hand_rest(model, d, s):
    """The hand's own frame in its wrist bone: origin at the middle of the glove's palm, X along the fingers (wrist to middle
    knuckle), Z out of the palm. Read at rest, so it belongs to the hand and to no weapon."""
    H = model.H
    w, i2, i5, m3 = H[f"wrist.{s}"], H[f"finger2-1.{s}"], H[f"finger5-1.{s}"], H[f"finger3-1.{s}"]
    n = np.cross(m3 - w, i5 - i2) * (1 if s == "R" else -1)
    names = [str(x) for x in d["bone_names"]]
    dom = np.array([names[i] for i in d[f"pts_glove_{s}_bi"][:, 0]])
    m = np.array([x.startswith("metacarpal") for x in dom]) & (d[f"pts_glove_{s}_N"].astype(float) @ unit(n) > 0.35)
    o = d[f"pts_glove_{s}_V"][m].astype(float).mean(0) / 1000.0
    return np.linalg.inv(model.sk.rest[f"wrist.{s}"]) @ frame(m3 - w, n, o)


def reach(model, P, G, side, H, F, hero_twist, turn=0.0, shift=(0, 0, 0), slack=10.0):
    """Can the arm still put the hand on the weapon (left where it is) after the chest has turned about the vertical through
    the pelvis by `turn` deg and moved by `shift` m? Tries every elbow swivel. Returns (ok, what is nearest its limit)."""
    W = G @ F @ np.linalg.inv(H)
    piv = P[model.root][:3, 3]
    R = PS.rv([0, 0, PS.D(turn)])
    S0, E0, W0 = (P[f"{b}.{side}"][:3, 3] for b in ("upperarm01", "lowerarm01", "wrist"))
    S = R @ (S0 - piv) + piv + np.asarray(shift)
    L1, L2 = np.linalg.norm(E0 - S0), np.linalg.norm(W0 - E0)
    t = W[:3, 3]
    D = np.linalg.norm(t - S)
    if D > (L1 + L2) * math.cos(PS.D(5.0)):
        return False, "reach"
    u = (t - S) / D
    a = (L1 ** 2 - L2 ** 2 + D ** 2) / (2 * D)
    h = math.sqrt(max(L1 ** 2 - a ** 2, 0.0))
    e0 = R @ (E0 - S0)
    e0 = unit(e0 - u * (e0 @ u))
    e1 = np.cross(u, e0)
    J = {b: (W @ np.linalg.inv(P[f"wrist.{side}"]) @ P[f"{b}.{side}"])[:3, 3] for b in ("finger2-1", "finger3-1", "finger5-1")}
    best = None
    for sw in range(-60, 61, 3):
        E = S + u * a + h * (math.cos(PS.D(sw)) * e0 + math.sin(PS.D(sw)) * e1)
        jj = {**{f"{k}.{side}": v for k, v in J.items()}, f"wrist.{side}": t, f"lowerarm01.{side}": E}
        fl, dv = model.wrist_angles_from(jj, side)
        fl, dv = fl - model.wrist_rest[side][0], dv - model.wrist_rest[side][1]
        el = model.angle(S, E, t)
        tw = abs(forearm_turn(S, E, t, jj, side)) - abs(hero_twist)
        lim = {"elbow straight": 8.0 - el, "elbow bent": el - 145.0, "wrist flexion": fl - 70.0, "wrist extension": -60.0 - fl,
               "wrist ulnar": dv - 32.0, "wrist radial": -22.0 - dv, "forearm twist": tw - slack}
        k = max(lim, key=lim.get)
        if best is None or lim[k] < best[0]:
            best = (lim[k], k, sw)
    return best[0] <= 0.0, best[1]


def forearm_turn(S, E, W, J, side):
    """deg from neutral (thumb toward the upper arm); beyond +-90 is past a real forearm."""
    f = unit(W - E)
    v = S - E
    v = unit(v - f * (v @ f))
    k = J[f"finger5-1.{side}"] - J[f"finger2-1.{side}"]
    k = unit(k - f * (k @ f))
    n = np.cross(f, k) * (1 if side == "R" else -1)
    return math.degrees(math.atan2(n @ v, -k @ v))


def follow(model, P, G, H, F):
    out = {"doc": "The weapon held still in the world while the chest moves over it (the hardest case; with the weapon riding on the "
                  "chest the hands never leave it). Largest move before a joint limit, each direction alone; elbow free to swing. "
                  "Limits: elbow 8 to 145 deg, wrist flexion 70 / extension 60, ulnar 32 / radial 22, forearm twist at most 10 "
                  "deg more than in the hero pose."}
    for s in "LR":
        J = {f"{b}.{s}": P[f"{b}.{s}"][:3, 3] for b in ("finger2-1", "finger5-1")}
        tw = forearm_turn(*(P[f"{b}.{s}"][:3, 3] for b in ("upperarm01", "lowerarm01", "wrist")), J, s)
        q = {"forearm_turn_deg": round(tw, 1)}
        for nm, d in (("to_his_left", (1, 0, 0)), ("to_his_right", (-1, 0, 0)), ("forward", (0, -1, 0)), ("back", (0, 1, 0)), ("up", (0, 0, 1)), ("down", (0, 0, -1))):
            mm, why = 0, None
            for k in range(1, 61):
                ok, w = reach(model, P, G, s, H[s], F[s], tw, shift=np.array(d) * k * 0.0025)
                if not ok:
                    why = w
                    break
                mm = k * 2.5
            q[f"sway_{nm}_mm"] = [mm, why]
        for nm, sg in (("left", 1.0), ("right", -1.0)):
            a, why = 0.0, None
            for k in range(1, 61):
                ok, w = reach(model, P, G, s, H[s], F[s], tw, turn=sg * k * 0.5)
                if not ok:
                    why = w
                    break
                a = k * 0.5
            q[f"torso_turn_{nm}_deg"] = [a, why]
        bad = []
        for i in range(24):                                    # 3 cm any way in the floor plane together with 5 deg either way
            for t in (-5.0, 5.0):
                sh = 0.03 * np.array([math.cos(i * math.pi / 12), math.sin(i * math.pi / 12), 0])
                ok, w = reach(model, P, G, s, H[s], F[s], tw, turn=t, shift=sh)
                if not ok:
                    bad.append(w)
        q["sway_30mm_with_turn_5deg"] = "within limits in every direction" if not bad else f"{len(bad)} of 48 directions fail: {sorted(set(bad))}"
        out[s] = q
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--measure", action="store_true")
    ap.add_argument("--pose", default=PS.OUT_JSON)
    ap.add_argument("--draft", action="store_true")
    a = ap.parse_args()
    if a.measure or not os.path.exists(ANCHORS):
        from lib import env
        cmd, environ = env.blender_cmd(["-b", "--factory-startup", "--python", os.path.abspath(__file__)])
        subprocess.run(cmd, env=environ, cwd=PROJECT, check=True, stdout=subprocess.DEVNULL)
    anc = {k: np.array(v) for k, v in json.load(open(ANCHORS, encoding="utf-8")).items()}
    base = json.load(open(PS.BASE_JSON, encoding="utf-8"))
    model = PS.Model(base, json.load(open(PS.KP_JSON, encoding="utf-8")))
    hero = json.load(open(a.pose, encoding="utf-8"))
    sk = model.sk
    b = {n: PS.rot4(PS.Rot.from_quat([q[1], q[2], q[3], q[0]]).as_matrix()) for n, q in hero["bones"].items()}
    r = hero["root_bone"]
    rb = b.pop(r)
    rb[:3, 3] = hero["root_location"]
    P = sk.fk(b, sk.rest[r] @ rb)
    G = np.array(hero["carbine_frame"]["matrix_world"])
    d = np.load(PS.CONTACT_NPZ)
    H = {s: hand_rest(model, d, s) for s in "LR"}
    F = {s: np.linalg.inv(G) @ P[f"wrist.{s}"] @ H[s] for s in "LR"}
    # the stock: the butt pad's middle on the carrier, axes the weapon's own
    butt = np.eye(4)
    butt[:3, 3] = np.array(PS.CARBINE["butt_pad_centre"]) / 1000.0
    chest = "spine01"
    A_butt = np.linalg.inv(P[chest]) @ G @ butt
    ready = np.linalg.inv(P[chest]) @ G
    # the holster's box (rest): long axis down, mouth at the top, thin axis out from the hip
    V = anc["Belt.Holster"]
    c = V.mean(0)
    U = np.linalg.svd(V - c)[2]
    ax = [u for u in U]
    dn = max(ax, key=lambda u: abs(u[2]))
    dn = dn if dn[2] < 0 else -dn
    rest_ = sorted((u for u in ax if abs(u @ dn) < 0.5), key=lambda u: np.ptp((V - c) @ u))
    fwd = rest_[-1] if rest_[-1][1] < 0 else -rest_[-1]
    mouth = c - dn * np.ptp((V - c) @ dn) / 2
    hol = np.linalg.inv(sk.rest["pelvis.R"]) @ frame(dn, fwd, mouth)
    # the back: a plane over everything the slung weapon crosses, muzzle down to his left, butt behind his right shoulder
    K = np.concatenate([v for k, v in anc.items() if len(v)])
    body_back = np.array([0.0, 1.0, 0.0])
    slung = unit(np.array([0.42, 0.0, -0.91]))                 # bore: down and to his left
    mid = np.array([-0.02, 0.0, 1.28])
    side = np.cross(slung, body_back)
    rel = K - mid
    near = (np.abs(rel @ side) < 0.10) & (np.abs(rel @ slung) < 0.45)
    y = float(K[near][:, 1].max()) + 0.004
    # Z out from his back, X along the bore: the weapon's left side lies on the plane
    back = np.linalg.inv(sk.rest["spine02"]) @ frame(slung, body_back, np.array([mid[0], y, mid[2]]))
    W_back = frame((1, 0, 0), (0, -1, 0), (0.02, 0.030, -0.01))      # the carbine's left side (+Y, 30 mm out) at its middle
    pistol_h = frame((1, 0, 0), (0, 0, 1), (0.0, 0.0, 0.0))
    fing = {s: {n: hero["bones"][n] for n in hero["bones"] if n.startswith(("finger", "metacarpal")) and n.endswith("." + s)} for s in "LR"}
    arm = {}
    for s in "LR":
        S, E, W = (P[f"{q}.{s}"][:3, 3] for q in ("upperarm01", "lowerarm01", "wrist"))
        u = unit(W - S)
        pole = unit((E - S) - u * ((E - S) @ u))
        arm[s] = {"chain": [f"upperarm01.{s}", f"upperarm02.{s}", f"lowerarm01.{s}", f"lowerarm02.{s}", f"wrist.{s}"],
                  "upper_length": round(float(np.linalg.norm(E - S)), 4), "fore_length": round(float(np.linalg.norm(W - E)), 4),
                  "elbow_pole": {"bone": chest, "direction": [round(float(v), 4) for v in P[chest][:3, :3].T @ pole],
                                 "doc": "which way the elbow points off the shoulder-wrist line, in the chest bone's axes"},
                  "wrist_deg": [round(v, 1) for v in model.wrist_angles(P, s)]}
    sl = hero.get("arm_twist")
    out = {
        "doc": "Sockets of Morgan.Rig, independent of any weapon. For every socket the body's frame (fixed to a bone) and the weapon's "
               "frame of the same name coincide: bone_world * body.frame = weapon_world * weapon.frame. So weapon_world = bone_world * "
               "A * inverse(F), and an IK target for a hand is wrist_world = weapon_world * F * inverse(A). Written by sockets.py from "
               "hero_pose.json; change it there, not here.",
        "status": "draft: the arm may still move a few mm" if a.draft else "final for the 2026-12-23 pose",
        "conventions": {
            "units": "metres, the model's own size (scale by whatever the game scales the man by); quaternions x, y, z, w",
            "bone_space": "a bone's own axes with its head as the origin. The same numbers in Blender, glTF and Godot (the exporter "
                          "keeps bone axes; checked on morgan.glb to 1e-6)",
            "weapon_space_blender": "origin on the bore above the trigger, +X to the muzzle, +Z up through the sights, +Y the weapon's left",
            "weapon_space_godot": "the same object after glTF: (x, y, z) -> (x, z, -y): +X to the muzzle, +Y up, -Z the weapon's left",
            "hand_frame": "origin the middle of the gloved palm; +X the fingers' direction (wrist to middle knuckle); +Z the palm's "
                          "normal, out of the palm into what it holds; the thumb is on -Y for the right hand, +Y for the left",
            "attach_frame": "back and holster: +X along the bore to the muzzle; back +Z away from his back, holster +Z the way the sights face"},
        "body": {
            "hand_R": {"bone": "wrist.R", **entry(H["R"]), "role": "the grip; leads: the weapon hangs from this hand"},
            "hand_L": {"bone": "wrist.L", **entry(H["L"]), "role": "the support hand; follows by IK"},
            "stock": {"bone": chest, **entry(A_butt), "role": "where a long gun's butt pad rests on the carrier, right of the breastbone",
                      "soft": {"position_mm": 15, "rotation": "free: the frame's axes are the low-ready direction only"}},
            "ready": {"bone": chest, **entry(ready), "role": "the carried weapon's own origin and axes in the hero pose (low ready), for an "
                      "engine that lets the weapon ride on the chest and drives both hands to it"},
            "back": {"bone": "spine02", **entry(back), "role": "slung across the back, butt behind his right shoulder, muzzle down to his "
                     "left; the plane clears the radio and the rear pouch"},
            "holster": {"bone": "pelvis.R", **entry(hol), "role": "the holster's mouth at the right rear hip, a sidearm muzzle down"}},
        "arm_ik": {"doc": "Start each frame's IK from the hero pose's arm (hero_pose.json), not from rest, and swing the bones the shortest way: the "
                          "arm's own turn is shared over upperarm01, upperarm02, lowerarm01, lowerarm02 and the wrist there ('twist': deg against the "
                          "parent), and a solver that rebuilds it from rest puts it all in one joint and wrings the sleeve. When the target turns "
                          "the hand further, give lowerarm01 a quarter of it, lowerarm02 two thirds, counted from the elbow.",
                   **arm, "twist": sl or {}, "limits_deg": {"elbow": [8, 145], "wrist_flexion": [-60, 70], "wrist_ulnar": [-20, 30]}},
        "weapons": {
            "ar12_carbine": {
                "kind": "long gun", "root_object": "Carbine.Root",
                "frames": {"hand_R": entry(F["R"], True), "hand_L": entry(F["L"], True), "stock": entry(butt, True), "ready": entry(np.eye(4), True),
                           "back": entry(W_back, True)},
                "hand_L_slide": {"axis": "weapon +X", "from_mm": -40, "to_mm": 60,
                                 "doc": "the handguard is one section from x 0.117 to 0.457: the support frame may slide this far along it"},
                "muzzle": [0.545, 0.0, 0.0],
                "fingers_wxyz": {"doc": "local bone rotations closing each hand on this weapon", **fing}},
            "p9_sidearm": {"kind": "sidearm", "frames": {"holster": entry(pistol_h, True)},
                           "doc": "the holster frame only: origin at the middle of the slide where the holster's mouth crosses it. Its grip "
                                  "frame has not been posed"}},
        "adding_a_weapon": [
            "Model it in the weapon space above (origin on the bore over the trigger).",
            "hand_R: put the hand frame on its pistol grip: origin where the palm's middle meets the grip's right rear, +Z into the grip (toward the weapon's left), "
            "+X the way the fingers go round. A grip raked like the AR's can copy ar12_carbine's frame moved to its own grip.",
            "hand_L: on the underside of its fore-end, no further forward than the carbine's (x 0.27) plus 60 mm; +Z up into the "
            "fore-end, +X mostly across it to the weapon's right and down. For another fore-end width move the origin along +Z by the difference of the half heights.",
            "stock: the butt pad's middle, axes the weapon's. If its length of pull differs, keep hand_R and let the stock frame miss by "
            "up to the soft limit, or turn the weapon about the grip until the butt lies on the carrier.",
            "back: origin at the middle of its left side, +X along the bore, +Z the weapon's right (its left side lies on his back).",
            "fingers_wxyz: start from the carbine's; close them on the new grip."]}
    out["follow"] = follow(model, P, G, H, F)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        json.dump(out, f, indent=1)
    err = max(float(np.abs(P[f"wrist.{s}"] @ H[s] - G @ F[s]).max()) for s in "LR")
    print("sockets.json written; rule checked to", err)
    print("back plane y", round(y, 3), "palm L in the gun (mm)", (F["L"][:3, 3] * 1000).round(1), "normal", F["L"][:3, 2].round(2), "fingers", F["L"][:3, 0].round(2))
    print("palm R in the gun (mm)", (F["R"][:3, 3] * 1000).round(1), "normal", F["R"][:3, 2].round(2), "fingers", F["R"][:3, 0].round(2))
    print(json.dumps(out["follow"], indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
