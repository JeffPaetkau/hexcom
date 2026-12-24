"""How his neck carries his head into the hero pose: neck01, neck02, neck03 and head share the turn.

  "$SGT_BLENDER" -b --python scripts/stages/neck_solve.py [-- --dry]
      cache/scanhead/{placed.npz, placed.json, fit.json} -> the four bones in scripts/stages/hero_pose.json

Until 2026-12-23 the scan head was put on the reference by eye position alone and the head bone took the whole turn:
undone into the rest pose it sat 9 mm off the neck's middle and 6 degrees down, which is the bump Jeff saw. Here the
head has a rest place of its own (level, centred, his eyes where the body's are), and the neck is bent until the head
bone carries that rest head onto the placed one. Nothing else in the pose changes.
"""
import json, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
for p in (HERE, os.path.join(PROJECT, "scripts"), os.path.join(PROJECT, "scripts", "parts"), os.path.join(PROJECT, "scripts", "parts", "scanhead")):
    if p not in sys.path:
        sys.path.insert(0, p)
BONES = ("neck01", "neck02", "neck03", "head")
# of the whole turn, a real neck gives about half at the top two joints and spreads the rest (goniometry of the cervical spine)
SHARE = np.array([.12, .17, .21, .50])
EYES = (0.0, -131.0, 1729.0)                 # rest place of the point between the eyes, mm (y, z: the placed head turned level about its joint)


def quat(v):
    a = np.linalg.norm(v)
    return np.r_[np.cos(a / 2), (v / a * np.sin(a / 2)) if a > 1e-12 else v * 0]


def rot(r):
    th = float(np.linalg.norm(r))
    if th < 1e-12:
        return np.eye(3)
    k = np.asarray(r) / th
    K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]])
    return np.eye(3) + np.sin(th) * K + (1 - np.cos(th)) * K @ K


def log(R):
    c = np.clip((np.trace(R) - 1) / 2, -1, 1); a = np.arccos(c)
    w = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]])
    return w * (.5 if a < 1e-6 else a / (2 * np.sin(a)))


def similarity(P, W):
    """Model mm -> world mm: scale, rotation (rows act on row vectors), offset."""
    A = np.linalg.lstsq(np.c_[P, np.ones(len(P))], W, rcond=None)[0]
    k = np.cbrt(abs(np.linalg.det(A[:3])))
    return k, A[:3] / k, A[3]


def rest_place(body_eyes):
    """Model mm -> rest world mm: (k, R, t). Level as in the front picture, looking along -Y, his eyes over the neck."""
    import ict
    Z = np.load(os.path.join(ict.WORK, "placed.npz"))
    J = json.load(open(os.path.join(ict.WORK, "fit.json")))
    info = json.load(open(os.path.join(ict.WORK, "placed.json")))
    k, Rh, th = similarity(Z["P"][:11248].astype(float), Z["W"][:11248].astype(float))
    pitch = J["cams"]["front"]["r"][0]
    tilt = rot([pitch, 0, 0])
    axes = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]], float)      # model x -> x, y -> z, z -> -y  (rows)
    R = tilt.T @ axes                                                 # row vectors: p R
    mid = (np.array(info["ball_R"]) + np.array(info["ball_L"])) / 2
    at = np.array([b if a is None else a for a, b in zip(EYES, body_eyes)], float)
    return (k, R, at - k * mid @ R), (k, Rh, th), np.degrees(pitch)


def main(dry=False):
    import bpy, common as C, pose as PO
    body, rig = C.open_base()
    eyes = bpy.data.objects["Body.Eyes"]
    at_eyes = np.array([0.0 if e is None else e for e in EYES])
    co = np.array([eyes.matrix_world @ v.co for v in eyes.data.vertices]) * 1000
    rest, placed, pitch = rest_place(co.mean(0))
    k, R0, t0 = rest; _, R1, t1 = placed
    # target: the head bone's rest -> posed world matrix (mm)
    T = np.eye(4); T[:3, :3] = (R0.T @ R1).T; T[:3, 3] = t1 - t0 @ (R0.T @ R1)
    C.apply_hero_pose(rig); bpy.context.view_layer.update()
    Ml = {b: np.array(rig.data.bones[b].matrix_local) for b in BONES}
    Mw = np.array(rig.matrix_world)
    par = rig.data.bones[BONES[0]].parent.name
    Ppose = Mw @ np.array(rig.pose.bones[par].matrix); Prest = Mw @ np.array(rig.data.bones[par].matrix_local)

    def head(x):
        """Head bone's rest -> posed world, mm, for four local rotation vectors."""
        M, L = Ppose, Prest
        for i, b in enumerate(BONES):
            r = Mw @ Ml[b]
            S = np.eye(4); S[:3, :3] = rot(x[3 * i:3 * i + 3])
            M = M @ np.linalg.inv(L) @ r @ S; L = r
        D = M @ np.linalg.inv(L)
        D = D.copy(); D[:3, 3] *= 1000
        return D
    at = np.array([0, -120.0, (co.mean(0))[2]])                       # where position counts: the face
    full = log(np.linalg.inv(Ppose[:3, :3] @ np.linalg.inv(Prest[:3, :3])) @ T[:3, :3])
    want = np.concatenate([(Mw @ Ml[b])[:3, :3].T @ full * s for b, s in zip(BONES, SHARE)])

    def res(x):
        D = head(x)
        return np.r_[(D[:3, :3] @ at + D[:3, 3] - T[:3, :3] @ at - T[:3, 3]) / .6, np.degrees(log(T[:3, :3].T @ D[:3, :3])) / .3,
                     np.degrees(x - want) / 6.0]
    x = want.copy()
    for _ in range(60):
        r = res(x); Jm = np.stack([(res(x + 1e-6 * e) - r) / 1e-6 for e in np.eye(len(x))], 1)
        d = np.linalg.lstsq(Jm, -r, rcond=None)[0]; x = x + d
        if np.abs(d).max() < 1e-9:
            break
    r = res(x)
    out = {"rest_pitch_in_picture_deg": round(float(pitch), 1), "turn_deg": round(float(np.degrees(np.linalg.norm(full))), 1),
           "face_off_mm": (r[:3] * .6).round(2).tolist(), "head_off_deg": (r[3:6] * .3).round(2).tolist(),
           "each_bone_deg": {b: np.degrees(x[3 * i:3 * i + 3]).round(1).tolist() for i, b in enumerate(BONES)}}
    print("[neck] body eyes", co.mean(0).round(1), "eyes", at_eyes.round(1)); print("[neck]", json.dumps(out), flush=True)
    if not dry:
        d = json.load(open(PO.HERO_JSON, encoding="utf-8"))
        for i, b in enumerate(BONES):
            d["bones"][b] = quat(x[3 * i:3 * i + 3]).round(8).tolist()
        d["neck"] = {"by": "scripts/stages/neck_solve.py", **out}
        with open(PO.HERO_JSON, "w", encoding="utf-8", newline="\n") as f:
            json.dump(d, f, indent=1); f.write("\n")


if __name__ == "__main__":
    try:
        main("--dry" in sys.argv); rc = 0
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
