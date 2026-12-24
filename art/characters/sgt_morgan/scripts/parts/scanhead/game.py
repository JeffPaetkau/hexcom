"""The scan head for a game engine: its own textures (no re-bake), opaque eyes, alpha cards for hair and lashes.

  "$SGT_PYIMG" -I scripts/parts/scanhead/game.py       -> cache/scanhead/game/*.png, game.npz
  build(coll, head, info, xf)                          in Blender (head_scan.py): Head.Game.* objects, hidden from Cycles

ob["sgt_role"] = "export", ob["sgt_game"] = "ready": scripts/export_godot.py takes these as they are and drops the
render objects. Since 2026-12-23 hair, eyes and lashes in the engine come from engine.py instead (scanhead.md, "In the engine");
skin, mouth and teeth are still these. Cards: three to a tuft, along the same guides the strands follow, so both heads wear one haircut.
"""
import json, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import ict
OUT = os.path.join(ict.WORK, "game")
STRIPS = 8


def bleed(rgb, a, n=24):
    """Colour spread under the transparent edge, so mip-maps and filtering do not pull in black."""
    import cv2
    w = (a > .02).astype(np.float32)
    c = rgb * w[..., None]
    for s in (2, 5, 12, 30, 80):
        cb, wb = cv2.GaussianBlur(c, (0, 0), s), cv2.GaussianBlur(w, (0, 0), s)
        m = (w < .5) & (wb > 1e-3)
        c[m] = cb[m] / wb[m][:, None]
        w = np.where(m, 1.0, w).astype(np.float32)
    c[w < .5] = rgb[a > .02].mean(0)
    return c


def strands(W, H, n, rng, root, tip, taper=.5, wave=.02, thick=(2.0, .7), short=.35):
    """n strands down a card W x H (root at the top): premultiplied draw at 2 x, returns rgb, alpha."""
    import cv2
    k = 2
    A = np.zeros((H * k, W * k), np.float32); C = np.zeros((H * k, W * k, 3), np.float32)
    locks = np.sort(rng.random(6)) * .8 + .1
    for i in range(n):
        x0 = rng.random() * .86 + .07
        lk = locks[np.abs(locks - x0).argmin()]
        L = 1 - short * rng.random() ** 1.6
        t = np.linspace(0, L, 22)
        ph, am = rng.random() * 6.28, wave * rng.normal()
        x = x0 + (lk * .55 + .5 * .45 - x0) * taper * (t ** 1.3) + am * np.sin(t * 5 + ph) * t
        f = np.clip(rng.normal(1, .28), .45, 1.7)
        for j in range(21):
            c = (root * (1 - t[j]) + tip * t[j]) * f
            th = max(1, int(round((thick[0] * (1 - t[j] / L) + thick[1] * t[j] / L) * k)))
            p, q = (int(x[j] * W * k), int(t[j] * H * k * .985)), (int(x[j + 1] * W * k), int(t[j + 1] * H * k * .985))
            cv2.line(C, p, q, tuple(float(v) for v in c), th, cv2.LINE_AA)
            cv2.line(A, p, q, 1.0, th, cv2.LINE_AA)
    r = lambda z: cv2.resize(z, (W, H), interpolation=cv2.INTER_AREA)
    a = np.clip(r(A), 0, 1)
    c = r(C) / np.maximum(a, .05)[..., None]
    return c, a


def make():
    import cv2, bake as B
    os.makedirs(OUT, exist_ok=True)
    rng = np.random.default_rng(3)
    put = lambda n, x: cv2.imwrite(os.path.join(OUT, n), x)
    bgr = lambda x: (np.clip(B.srgb(x), 0, 1) * 255 + .5).astype(np.uint8)[..., ::-1]
    # ---- skin: half size, and the relief as a tangent-space normal map
    for name, S, k in (("face", 2048, 4.2), ("neck", 1024, 4.2)):
        im = cv2.imread(os.path.join(B.TEX, name + "_albedo.png"))
        put(name + "_base.png", cv2.resize(im, (S, S), interpolation=cv2.INTER_AREA))
        h = cv2.imread(os.path.join(B.TEX, name + "_height.png"), cv2.IMREAD_UNCHANGED).astype(np.float32) / 65535
        h = cv2.resize(h, (S, S), interpolation=cv2.INTER_AREA)
        gx, gy = cv2.Sobel(h, cv2.CV_32F, 1, 0, scale=.125), cv2.Sobel(h, cv2.CV_32F, 0, 1, scale=.125)
        n = np.stack([-gx * k, gy * k, np.ones_like(h)], 2)
        n /= np.linalg.norm(n, axis=2, keepdims=True)
        put(name + "_normal.png", ((n[..., ::-1] * .5 + .5) * 255 + .5).astype(np.uint8))
    # ---- hair atlas
    W, H = 128, 1024
    root, tip = np.float32([.018, .0105, .007]), np.float32([.070, .043, .028])
    rgb, al = [], []
    for s in range(STRIPS):
        c, a = strands(W, H, 26 + 4 * (s % 4), rng, root, tip, taper=.25 + .1 * (s % 5), wave=.06, thick=(2.6, 1.3), short=.45 + .1 * (s % 3))
        a = a * np.clip(np.linspace(0, 1, H) * 14 + .2, 0, 1)[:, None]
        rgb.append(c); al.append(a)
    c, a = np.concatenate(rgb, 1), np.concatenate(al, 1)
    put("hair.png", np.dstack([bgr(bleed(c, a)), (a * 255).astype(np.uint8)]))
    # ---- lashes: strands along v
    c, a = strands(1024, 128, 58, rng, np.float32([.008, .006, .005]), np.float32([.012, .009, .007]), taper=.0, wave=.012, thick=(2.0, 1.1), short=.55)
    put("lash.png", np.dstack([bgr(bleed(c, a)), (a * 255).astype(np.uint8)]))
    # ---- eye: looking straight down its axis, 26 mm across
    E = 1024
    yy, xx = np.mgrid[0:E, 0:E]
    X, Y = (xx - E / 2 + .5) / E * 26, -(yy - E / 2 + .5) / E * 26
    r, th = np.hypot(X, Y), np.arctan2(Y, X)
    n1 = cv2.GaussianBlur(rng.normal(0, 1, (E, E)).astype(np.float32), (0, 0), 3); n1 /= n1.std()
    fib = np.zeros((E, E), np.float32)
    for f in (37, 61, 97, 151):
        fib += np.sin(th * f + rng.random() * 6 + n1 * .5) / 4
    from numpy import interp
    ramp = lambda rr: np.stack([interp(rr, [0, 2.1, 3.0, 4.2, 4.8, 5.3, 5.7], c_) for c_ in
                                ([.070, .110, .115, .105, .035, .008, .01], [.038, .064, .108, .118, .040, .008, .01], [.018, .032, .088, .118, .042, .009, .01])], -1)
    iris = ramp(r + fib * .35) * (1 + .38 * fib)[..., None]
    pup = np.clip((r - 1.85) / .2, 0, 1)[..., None]
    iris = iris * pup + .0008 * (1 - pup)
    scl = np.float32([.48, .42, .375]) * (1 - np.clip((r - 7) / 6, 0, 1))[..., None] + np.float32([.30, .17, .145]) * np.clip((r - 7) / 6, 0, 1)[..., None]
    v = np.zeros((E, E), np.float32)
    for _ in range(46):
        t0 = rng.random() * 6.28; rr = 12.8; p = []
        while rr > 7.2 + rng.random() * 2:
            p.append((int((rr * np.cos(t0) / 26 + .5) * E), int((.5 - rr * np.sin(t0) / 26) * E))); rr -= .35; t0 += rng.normal(0, .035)
        cv2.polylines(v, [np.array(p)], False, float(rng.uniform(.25, .8)), 1, cv2.LINE_AA)
    scl = scl * (1 - .55 * v[..., None] * np.float32([.4, 1, 1]))
    k = np.clip((r - 4.95) / .6, 0, 1)[..., None]; k = k * k * (3 - 2 * k)
    # the upper lid's own shade on the ball, which engines without good occlusion lack
    lid = 1 - .5 * np.clip((Y - 1.8) / 4.5, 0, 1)[..., None]
    put("eye.png", bgr((iris * (1 - k) + scl * k) * lid))
    # ---- cards along the tuft guides
    Z = np.load(os.path.join(ict.WORK, "hair.npz"))
    G_ = Z["guides"].astype(float); M, K = G_.shape[:2]
    ctr = G_[:, 0].mean(0) + [0, 0, -45]
    V, UV, Fc, N = [], [], [], []
    seg = 5
    sel = np.linspace(0, K - 1, seg + 1).round().astype(int)
    for i in range(M):
        g = G_[i][sel]
        L = np.linalg.norm(np.diff(g, axis=0), axis=1).sum()
        if L < 4:
            continue
        t = np.gradient(g, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True)
        up = g[0] - ctr; up /= np.linalg.norm(up)
        for q in range(7):
            roll = np.radians([-30, 0, 28, 62, -66, 12, -14][q] + rng.normal(0, 12))
            b0 = np.cross(t, up); b0 /= np.maximum(np.linalg.norm(b0, axis=1, keepdims=True), 1e-6)
            n0 = np.cross(b0, t)
            b = b0 * np.cos(roll) + n0 * np.sin(roll)
            off = (b0[0] * rng.normal(0, 3.4) + np.cross(b0[0], up) * rng.normal(0, 3.0))
            w = (3.0 + 1.2 * rng.random()) * np.linspace(1.0, .8, seg + 1)[:, None]
            s = rng.uniform(.72, 1.1)
            c = g[0] + (g - g[0]) * s + off * np.linspace(1, .55, seg + 1)[:, None]
            st = rng.integers(STRIPS); fl = rng.random() < .5
            u0, u1 = st / STRIPS + .004, (st + 1) / STRIPS - .004
            if fl:
                u0, u1 = u1, u0
            base = len(V)
            for j in range(seg + 1):
                for sgn, u in ((-1, u0), (1, u1)):
                    p = c[j] + b[j] * w[j] * sgn
                    V.append(p); UV.append((u, 1 - j / seg * .995 - .002))
                    n = p - ctr; n /= np.linalg.norm(n); N.append(n)
            for j in range(seg):
                a_ = base + 2 * j
                Fc.append((a_, a_ + 1, a_ + 3, a_ + 2))
    np.savez(os.path.join(OUT, "game.npz"), cards_v=np.array(V, np.float32), cards_uv=np.array(UV, np.float32), cards_f=np.array(Fc, np.int32), cards_n=np.array(N, np.float32))
    print("cards", len(Fc) * 2, "triangles from", M, "tufts")


def material(name, base, normal=None, rough=.5, alpha=False, spec=None):
    import bpy
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.use_backface_culling = False
    t = m.node_tree; t.nodes.clear()
    N, L = t.nodes.new, t.links.new
    o, b, i = N("ShaderNodeOutputMaterial"), N("ShaderNodeBsdfPrincipled"), N("ShaderNodeTexImage")
    i.image = bpy.data.images.load(os.path.join(OUT, base), check_existing=True)
    L(i.outputs[0], b.inputs["Base Color"]); L(b.outputs[0], o.inputs[0])
    b.inputs["Roughness"].default_value = rough
    if alpha:
        r = N("ShaderNodeMath"); r.operation = "ROUND"        # the glTF exporter reads this as alpha MASK at 0.5
        L(i.outputs[1], r.inputs[0]); L(r.outputs[0], b.inputs["Alpha"])
    if normal:
        n, nm = N("ShaderNodeTexImage"), N("ShaderNodeNormalMap")
        n.image = bpy.data.images.load(os.path.join(OUT, normal), check_existing=True)
        n.image.colorspace_settings.name = "Non-Color"
        L(n.outputs[0], nm.inputs["Color"]); L(nm.outputs[0], b.inputs["Normal"])
    return m


def build(coll, info, W):
    """Head.Game.*: W the placed vertices in posed world mm. Returns the new objects (not yet bound)."""
    import bpy
    import scene as SC
    D = ict.load()
    fv, ft, uv = D["fv"], D["ft"], D["uv"]
    inr = lambda r: (fv[:, 0] >= r[0]) & (fv[:, 0] < r[1])
    made = []
    src = bpy.data.objects["Head.Skin"]
    sk = src.copy(); sk.data = src.data.copy(); sk.name = "Head.Game.Skin"
    coll.objects.link(sk)
    sk.modifiers.clear()
    slot = np.empty(len(sk.data.polygons), np.int32); sk.data.polygons.foreach_get("material_index", slot)
    sk.data.materials.clear()                                    # this resets every face to slot 0
    sk.data.materials.append(material("Morgan.Head.Face", "face_base.png", "face_normal.png", .55))
    sk.data.materials.append(material("Morgan.Head.Neck", "neck_base.png", "neck_normal.png", .6))
    sk.data.polygons.foreach_set("material_index", slot)
    made.append(sk)
    em = material("Morgan.Head.Eye", "eye.png", None, .08)
    for s, r in (("R", ict.EYE_R), ("L", ict.EYE_L)):
        ob, us = SC.mesh(f"Head.Game.Eye.{s}", coll, W, fv, ft, uv, [em], None, np.flatnonzero(inr((r[0], r[0] + 770))))
        q = D["mean"][us] * 10.0
        iris = D["mean"][r[0] + 770:r[1]] * 10.0
        ax = iris[iris[:, 2] > np.percentile(iris[:, 2], 40)].mean(0)
        l = ob.data.uv_layers["UV"].data
        idx = np.empty(len(ob.data.loops), np.int32); ob.data.loops.foreach_get("vertex_index", idx)
        u = np.stack([(q[idx, 0] - ax[0]) / 26 + .5, (q[idx, 1] - ax[1]) / 26 + .5], 1)
        l.foreach_set("uv", np.clip(u, .01, .99).astype(np.float32).ravel())
        made.append(ob)
    lm = material("Morgan.Head.Lash", "lash.png", None, .6, alpha=True)
    P = np.load(os.path.join(ict.WORK, "placed.npz"))["P"]
    for s, rn in (("R", "lash_R"), ("L", "lash_L")):
        ob, us = SC.mesh(f"Head.Game.Lash.{s}", coll, W, fv, ft, uv, [lm], None, np.flatnonzero(inr(ict.RANGES[rn])))
        l = ob.data.uv_layers["UV"].data
        n = len(ob.data.loops)
        u = np.empty(n * 2, np.float32); l.foreach_get("uv", u); u = u.reshape(-1, 2)
        idx = np.empty(n, np.int32); ob.data.loops.foreach_get("vertex_index", idx)
        d = np.linalg.norm(P[us][idx] - np.array(info["ball_" + s]), axis=1)
        poly = np.repeat(np.arange(len(ob.data.polygons)), [p.loop_total for p in ob.data.polygons])
        comp = (us[idx] - ict.RANGES[rn][0]) // 114
        out = np.zeros_like(u)
        for c in np.unique(comp):
            k = comp == c
            x = (u[k] - u[k].min(0)) / np.maximum(np.ptp(u[k], 0), 1e-6)
            cu, cv = np.corrcoef(x[:, 0], d[k])[0, 1], np.corrcoef(x[:, 1], d[k])[0, 1]
            a, b, sg = (x[:, 0], x[:, 1], cv) if abs(cv) > abs(cu) else (x[:, 1], x[:, 0], cu)
            out[k] = np.stack([a * .98 + .01, (1 - b if sg > 0 else b) * .98 + .01], 1)
        l.foreach_set("uv", out.astype(np.float32).ravel())
        made.append(ob)
    # the inside of the mouth, for when it opens
    def plain(name, rgb, rough):
        m = bpy.data.materials.new(name); m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough
        return m
    for nm, rng, mt in (("Mouth", ict.RANGES["mouth"], plain("Morgan.Head.Mouth", (.075, .018, .015), .35)),
                        ("Gums", ict.RANGES["gums"], plain("Morgan.Head.Gums", (.26, .075, .065), .25)),
                        ("Teeth", ict.RANGES["teeth"], plain("Morgan.Head.Teeth", (.50, .43, .33), .18))):
        ob, _ = SC.mesh(f"Head.Game.{nm}", coll, W, fv, ft, uv, [mt], None, np.flatnonzero(inr(rng)))
        made.append(ob)
    Z = np.load(os.path.join(OUT, "game.npz"))
    me = bpy.data.meshes.new("Head.Game.Hair")
    me.from_pydata((Z["cards_v"] / 1000).tolist(), [], Z["cards_f"].tolist())
    lay = me.uv_layers.new(name="UV")
    idx = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", idx)
    lay.data.foreach_set("uv", Z["cards_uv"][idx].ravel())
    me.materials.append(material("Morgan.Head.Hair", "hair.png", None, .55, alpha=True))
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    ob = bpy.data.objects.new("Head.Game.Hair", me)
    coll.objects.link(ob)
    ob["normals_from"] = "skull"
    made.append(ob)
    for o in made:
        o["sgt_role"], o["sgt_game"] = "export", "ready"
        o.hide_render = True
    return made


if __name__ == "__main__":
    make()
    sys.stdout.flush(); os._exit(0)
