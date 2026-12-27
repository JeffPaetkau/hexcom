"""Bare arms for a man in a T-shirt: MakeHuman's (CC0), moved from its joints to the game's.  $SGT_PYIMG -I arms.py  -> <cache>/arms.npz, as heads.py's;
and nude.npz, the whole man bare, for the tailor to hang clothes on"""
import json, os, sys  # noqa: E401
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig as R  # noqa: E402
import heads as H  # noqa: E402

if __name__ == "__main__":
    v, vt, faces, group = H.obj(H.MP.read([n for n in H.MP.namelist() if n.endswith("3dobjs/base.obj")][0]).decode())
    for k, w in {"macrodetails/caucasian-male-young": 1, "macrodetails/universal-male-young-averagemuscle-averageweight": .4, "macrodetails/universal-male-young-maxmuscle-averageweight": .6}.items(): t = H.targets(k); v[t[0]] += w * t[1]
    joint = lambda n: v[np.unique([c[0] for f in np.flatnonzero(group == "joint-" + n) for c in faces[f]])].mean(0) * [-1, 1, -1]  # noqa: E731
    keep = np.flatnonzero(group == "body"); t = H.triangles([faces[f] for f in keep]); p = v * [-1, 1, -1]; name = [n for n in H.MP.namelist() if "weights.default" in n][0]; bones = json.loads(H.MP.read(name))["weights"]
    W = np.zeros((len(v), 23)); [np.add.at(W, (np.array([x[0] for x in l], int), R.bone_of(b)), [x[1] for x in l]) for b, l in bones.items() if l]
    out, take = np.zeros_like(p), np.zeros(len(p), bool); eyes = np.mean([p[np.unique([c[0] for f in np.flatnonzero(group == f"helper-{s}-eye") for c in faces[f]])].mean(0) for s in "lr"], 0); nude = (p - eyes) * .1072 + H.EYES
    for s, side in (("l", "L"), ("r", "R")):
        J = [joint(f"{s}-{n}") for n in ("shoulder", "elbow", "hand")]; G = [R.REST[R.B[n + side]] for n in ("UpperArm", "LowerArm", "Hand")]; sgn = np.sign(G[1][0]); mine = (np.sign(p[:, 0]) == sgn)
        def frame(a, b): z = (b - a) / np.linalg.norm(b - a); x = np.cross(z, [0, 0, -1.]); x /= np.linalg.norm(x); return np.stack([x, np.cross(z, x), z], 1)
        lower = np.clip(W[:, [R.B["LowerArm" + side], R.B["Hand" + side], R.B["Fingers" + side]]].sum(1) / np.maximum(W.sum(1), 1e-9), 0, 1)[:, None]; q = 0
        for (a, b), (c, d), w in (((J[0], J[1]), (G[0], G[1]), 1 - lower), ((J[1], J[2]), (G[1], G[2]), lower)): long = np.linalg.norm(d - c) / np.linalg.norm(b - a); q = q + w * ((p - a) @ frame(a, b) * [.1035, .1035, long] @ frame(c, d).T + c)
        along = (q - G[0]) @ (G[1] - G[0]) / ((G[1] - G[0]) @ (G[1] - G[0])); down = (q - G[1]) @ (G[2] - G[1]) / ((G[2] - G[1]) @ (G[2] - G[1])); k = np.clip((along + .12) / .42, 0, 1); k = (k * k * (3 - 2 * k) * mine * np.clip(1.4 * W[:, [R.B[n + side] for n in ("UpperArm", "LowerArm", "Hand", "Fingers")]].sum(1) / np.maximum(W.sum(1), 1e-9) - .1, 0, 1))[:, None]; nude = nude * (1 - k) + q * k; m = mine & (along > .10) & (down < .92) & (W[:, [R.B["UpperArm" + side], R.B["LowerArm" + side], R.B["Hand" + side]]].sum(1) > .5); out[m] = q[m]; take |= m
    b = t[..., 0]; b = b[nude[b][..., 1].min(1) > .80]; f = nude[b]; b = b if (f[:, 0] * np.cross(f[:, 1], f[:, 2])).sum() > 0 else b[:, ::-1]; np.savez(f"{R.CACHE}/nude.npz", v=nude.astype(np.float32), n=H.smooth_normals(nude, b).astype(np.float32), uv=np.zeros((len(nude), 2), np.float32), tri=b.astype(np.int32), w=W.astype(np.float32))
    t = t[take[t[..., 0]].all(1)]; used = np.unique(t[..., 0]); to = np.full(len(v), -1); to[used] = np.arange(len(used)); t[..., 0] = to[t[..., 0]]; w = W[used] / np.maximum(W[used].sum(1, keepdims=True), 1e-9)
    P, uv, t2 = H.finer(out[used], vt, t); n = H.smooth_normals(P, t2[..., 0]); c = np.array([R.REST[R.B["LowerArmR"]] * [np.sign(x), 1, 1] for x in P[:, 0]]); flip = ((P - c) * n).sum() < 0; t2, n = (t2[:, ::-1], -n) if flip else (t2, n)
    from scipy.spatial import cKDTree
    k = cKDTree(out[used]).query(P, k=3)[1]; key, inv = np.unique(t2.reshape(-1, 2), axis=0, return_inverse=True)
    np.savez(f"{R.CACHE}/arms.npz", v=P[key[:, 0]].astype(np.float32), n=n[key[:, 0]].astype(np.float32), uv=uv[key[:, 1]].astype(np.float32), tri=inv.reshape(-1, 3).astype(np.int32), w=w[k].mean(1)[key[:, 0]].astype(np.float32), mat=np.zeros(len(t2), np.int32), mats=np.array(["arms"]),
             base=np.asarray(H.picture(H.SKINS, "jartur69_middleage", "base").resize((2048, 2048))))
    print("[arms]", len(t2), P.min(0).round(3), P.max(0).round(3), "scale along", round(float(long), 4))
