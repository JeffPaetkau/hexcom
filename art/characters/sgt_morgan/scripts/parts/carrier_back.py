"""The carrier's back and sides as layered kit (2026-12-22; carrier.md section 15), by carrier_kit's method like the front:
the cummerbund's two halves on the shirt and over the front shell's wings, the rear shell over the plate and over the
cummerbund's ends, and on it the zip-on panel with its webbing, the handle, the patch field, a flapped pouch and the radio.
u is mm across the back (0 the spine, + his left); on the cummerbund u runs round the torso from the front.
"""
import math

import numpy as np

import belt_rig as BR
import carrier_front as FR
import carrier_kit as K
import gear_common as G

CB_R0 = 150.0
RISE = 45.0                 # the band's rise from the front to the back (clears the belt there)
RADIO = (64.0, 44.0, 196.0)
RADIO_U, RADIO_TOP = 96.0, 1462.0


def rear_field(under, plate, coll, top, bottom, clear=7.0, thick=33.0):
    """The rear shell's outer surface: shirt (and cummerbund) + clear blended with the plate in its pocket."""
    cu, cv = np.arange(-186, 187, 6.0), np.arange(bottom - 14, top + 16, 6.0)
    f = np.sign(cu) * np.maximum(np.abs(cu) - FR.FAN_U, 0.0) / FR.FAN_R
    D = np.column_stack([np.sin(f), np.cos(f), np.zeros(len(f))])
    C0 = np.column_stack([np.clip(cu, -FR.FAN_U, FR.FAN_U), np.full(len(cu), 20.0)])
    R = np.full((len(cv), len(cu)), np.nan)
    for j, z in enumerate(cv):
        for i in range(len(cu)):
            o = np.array([C0[i, 0], C0[i, 1], z])
            p, _n = under.hit(o + D[i] * 600.0, -D[i], 760.0)
            if p is not None:
                R[j, i] = float(np.dot(p - o, D[i]))
    R = G.fill_nan(R)
    E = np.maximum(K.smooth(K.dilate(R, 2), 2.5), R)
    E = np.maximum(K.smooth(E, 1.5), R)
    U, Vv = np.meshgrid(cu, cv)
    w = np.array([[plate.w_in(u, z) for u in cu] for z in cv]) - 20.0 + thick
    zt = top - 12.0
    ex, ez = np.maximum(np.abs(U) - 120.5, 0), np.maximum(np.maximum(Vv - zt, zt - 318 - Vv), 0)
    ec = np.maximum((np.abs(U) + (Vv - zt)) - (120.5 - 46.0), 0) / math.sqrt(2)
    e = np.maximum(np.hypot(ex, ez), ec)
    drop = np.where(e < 34, 46.0 * (e / 34.0) ** 1.8, 46.0 + (e - 34) * 3)
    Rs = FR.smax(E + clear, w - drop, 11.0)
    us, vs = np.arange(cu[0], cu[-1], 1.5), np.arange(cv[0], cv[-1], 1.5)
    T = K.Field(cu, cv, np.zeros((*Rs.shape, 3)), np.ones((*Rs.shape, 3)), coll)
    A, B = np.meshgrid(us, vs)
    Rf = K.smooth(T._bil(Rs, A, B), 3.0)
    ff = np.sign(us) * np.maximum(np.abs(us) - FR.FAN_U, 0.0) / FR.FAN_R
    S = np.zeros((*A.shape, 3))
    S[..., 0] = np.clip(us, -FR.FAN_U, FR.FAN_U)[None] + np.sin(ff)[None] * Rf
    S[..., 1] = 20.0 + np.cos(ff)[None] * Rf
    S[..., 2] = B
    N = np.cross(np.gradient(S, axis=1), np.gradient(S, axis=0))
    N /= np.linalg.norm(N, axis=2, keepdims=True)
    if N[len(vs) // 2, len(us) // 2, 1] < 0:
        N = -N
    return K.Field(us, vs, S, K.smooth(N, 2.0), coll, "Rear")


def pals_row(lay, tag, a0, a1, z, web, tack, c=0.0, xf=None, sag=2.2):
    """One PALS row: the webbing bowed between its bar tacks every 38.1 mm."""
    kw = {} if xf is None else {"xf": xf}
    lay(f"{tag}", K.rect(a0, a1, z - 12.7, z + 12.7), 1.6, web, roll=0.7, drape=1.0, spacing=4.5,
        hfun=lambda a, b: sag * np.abs(np.sin((a - c) * math.pi / 38.1)) ** 0.7, **kw)
    k0 = math.ceil((a0 + 3 - c) / 38.1)
    for k in range(k0, int((a1 - 3 - c) // 38.1) + 1):
        lay(f"{tag}.T{k}", K.rect(c + 38.1 * k - 1.2, c + 38.1 * k + 1.2, z - 11, z + 11), 0.8, tack, roll=0.5, drape=0, spacing=3, **kw)


def build_cummerbund(under, coll, M, cy, z0, h):
    """The two halves: a padded bound band rising toward the back, three PALS rows, an elastic gusset behind, the pull tab and
    a tube buckle at the front end where it closes on the shell's wing. Returns [Field]."""
    out = []
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        a, d = np.array([0.0, cy, z0]), np.array([0.0, 0.0, -1.0])
        e0, e1 = np.array([0.0, -1.0, 0.0]), np.array([sgn, 0.0, 0.0])
        F = K.limb_field(under, a, d, e0, e1, (math.radians(40), math.radians(158)), (z0 - 14, z0 + h + RISE + 16), CB_R0, coll, f"Cummerbund.{side}",
                         sm=(4.0, 2.0), rmax=420.0, lift=0.8, env=3)
        ua, ub = CB_R0 * math.radians(50.0), CB_R0 * math.radians(150.0)

        def rise(u):
            t = np.clip((np.asarray(u, float) - CB_R0 * math.radians(78)) / (CB_R0 * math.radians(52)), 0, 1)
            return RISE * t * t * (3 - 2 * t)

        def xf(a_, b_):
            return a_, b_ + z0 + rise(a_)

        def lay(nm, o, t, m, F=F, side=side, xf=xf, **kw):
            kw.setdefault("spacing", 5.0)
            kw.setdefault("xf", xf)
            return F.layer(f"Carrier.Cummerbund.{side}.{nm}", o, t, M[m], **kw)
        F.layer(f"Carrier.Cummerbund.{side}", [(ua, 14), (ua + 14, 2), (ub, 2), (ub, h), (ua + 30, h), (ua, h - 26)], 7.0, M["shell2"], xf=xf, roll=3.0, tape=6.0,
                tape_h=0.9, crown=1.5, noise=1.2, corner=[8, 8, 2, 2, 10, 10], under=6.0, sink=0, drape=0, spacing=5.5)
        for k, z in enumerate((26.0, 76.8, 127.6)):
            pals_row(lay, f"PALS{k}", ua + 34, ub - 58, z, "web_dark", "web_olive", c=ua + 36)
        for k in range(4):                    # the elastic gusset: ribs
            lay(f"Elastic{k}", K.rect(ub - 52 + 12 * k, ub - 44 + 12 * k, 5, h - 3), 2.4, "web_dark", roll=1.6, drape=1.0, crown=0.5)
        lay("End", K.rect(ua + 5, ua + 29, 20, h - 26), 2.4, "web_olive", roll=1.0, corner=3, tape=3.0, tape_h=0.5)
        lay("Pull", [(ua - 5, 58), (ua + 17, 54), (ua + 17, 82), (ua - 5, 78)], 2.6, "web_dark", roll=1.0, corner=3, drape=2)
        lay("Tube", K.rect(ua + 21, ua + 28, 24, h - 30), 4.0, "black", roll=2.2, corner=2.5, spacing=3, drape=1.5)
        for k, z in enumerate((40, 70, 100)):
            lay(f"TubeTooth{k}", K.rect(ua + 17, ua + 32, z - 4, z + 4), 2.0, "black", roll=1.0, corner=1.5, spacing=3, drape=1)
        F.cavity()
        out.append(F)
    return out


def build_rear(under, plate, coll, M, top, bottom):
    """The rear shell and what is sewn and clipped on it. Returns (Field, [(object, anchor)], [(objects, fields, frame)])."""
    F = rear_field(under, plate, coll, top, bottom)
    zb, zt = bottom, top

    def lay(nm, o, t, m, **kw):
        kw.setdefault("spacing", 5.0)
        return F.layer(f"Carrier.Rear.{nm}", o, t, M[m], **kw)
    half = [(0, zb), (126, zb), (150, zb + 12), (161, zb + 60), (160, zb + 170), (148, zb + 226), (141, zb + 280), (137, zb + 318), (122, zt + 2), (0, zt + 4)]
    F.layer("Carrier.Rear.Bag", half + [(-x, z) for x, z in half[::-1] if x > 0], 7.0, M["shell"], roll=4.0, tape=6.5, tape_h=1.4, noise=1.8, noise_mm=55,
            spacing=5.5, corner=10.0, under=9.0, drape=0, sink=0)
    # the upper back: a facing with the hook-and-loop patch field, the drag handle over it
    lay("Yoke", [(-126, zt - 88), (126, zt - 88), (127, zt - 34), (110, zt - 6), (-110, zt - 6), (-127, zt - 34)], 2.4, "shell2", crown=1.4, noise=0.9,
        corner=6, tape=4, tape_h=0.5)
    lay("PatchField", K.rect(-62, 34, zt - 82, zt - 50), 1.6, "web_dark", roll=0.7, corner=2)
    lay("Patch", K.rect(-46, 18, zt - 77, zt - 56), 1.2, "patch_grey", roll=0.7, corner=2, drape=0.5)
    # the zip-on panel: its own bound edge, coil zips down both sides with cord pulls
    lay("Panel", [(-112, zb + 14), (112, zb + 14), (113, zb + 246), (-113, zb + 246)], 6.0, "shell2", crown=3.5, crown_w=22, noise=1.6, corner=9, tape=5.0,
        tape_h=0.9)
    for s, tg in ((-1, "R"), (1, "L")):
        lay(f"Zip{tg}", K.rect(*sorted((s * 116, s * 122)), zb + 22, zb + 240), 2.0, "black", roll=1.2, drape=0.5, spacing=3.5,
            hfun=lambda a, b: 0.5 * np.sin(b * 1.6))
        lay(f"ZipTape{tg}", K.rect(*sorted((s * 124, s * 131)), zb + 24, zb + 238), 1.2, "web_dark", roll=0.6, drape=0.5)
        lay(f"Pull{tg}", K.rect(*sorted((s * 115, s * 123)), zb + 212, zb + 232), 2.6, "steel", roll=1.2, corner=2, drape=0.5, spacing=2.5)
        lay(f"PullCord{tg}", K.rect(*sorted((s * 116.5, s * 121)), zb + 178, zb + 214), 2.4, "web_olive", roll=1.4, corner=2, drape=0.8, spacing=2.5)
        # the straps' landing: a doubled web and a ladder-lock where the shoulder strap comes down
        x = s * 108
        lay(f"Land{tg}", K.rect(x - 19, x + 19, zt - 118, zt - 30), 2.2, "web_olive", roll=0.9, corner=1.5, drape=2)
        lay(f"LandLock{tg}", K.rect(x - 24, x + 24, zt - 92, zt - 74), 3.6, "black", roll=1.4, edge0=0.4, corner=2.5, drape=1, spacing=3.5)
        for q, z in enumerate((zt - 90, zt - 78)):
            lay(f"LandBar{tg}{q}", K.rect(x - 25, x + 25, z - 1.6, z + 1.6), 2.6, "metal", roll=1.4, corner=1.2, drape=0, spacing=3)
        lay(f"LandTail{tg}", K.rect(x - 17, x + 17, zt - 146, zt - 88), 2.0, "web_olive", roll=0.9, corner=[4, 4, 1, 1], drape=2)
    for k in range(5):
        pals_row(lay, f"PALS.{k + 1}", -106, 106, zb + 36 + 50.8 * k - 8, "web_dark", "web_olive")
    for k, (u, v) in enumerate(((-104, zb + 236), (104, zb + 236), (-104, zb + 24), (104, zb + 24))):
        lay(f"Tack{k}", K.rect(u - 6, u + 6, v - 2, v + 2), 0.8, "web_olive", roll=0.5, drape=0, spacing=3)
    ex, items = [], []
    # the drag handle: a padded web grip, its ends boxed and tacked to the facing
    us = np.linspace(-78, 30, 40)
    p, n = F.at(us, np.full(40, zt - 26.0), 0.3)
    lift = 17.0 * np.clip(1 - ((us + 24) / 40.0) ** 2, 0, 1) ** 0.6
    h = G.strip("Carrier.Rear.Handle", coll, p + n * lift[:, None], list(n), 30.0, 3.4, M["web_olive"], bevel_mm=1.2)
    ex.append((h, None))
    g = 12
    q = (p + n * (lift[:, None] + 1.7))[g:-g]
    ex.append((G.tube("Carrier.Rear.HandleGrip", coll, q, 6.5, M["web_dark"], sides=10, step=3.0), None))
    for u in (-70, 22):
        lay(f"HandleBox{u}", K.rect(u - 9, u + 9, zt - 40, zt - 12), 1.4, "web_dark", roll=0.7, corner=1, drape=2, spacing=3.5)
    # a flapped general-purpose pouch on his right of the panel
    size = (108.0, 40.0, 148.0)
    Mx = FR.seat_on(F, -50.0, zb + 112.0, size, 0.0, gap=0.4)
    o, f = BR.drop_pouch(coll, "Carrier.Rear.Pouch", size, Mx, M, seed=90, mat="pouch", lid="pouch_grey", tab="clip", flap=0.42)
    items.append((o, f, Mx))
    # the radio: a sleeve on the panel's left, its retention strap, the set with its knobs, the antenna
    Mr = FR.seat_on(F, RADIO_U, RADIO_TOP - RADIO[2] / 2.0, RADIO, 0.0, gap=0.4)
    items.append((*radio(coll, Mr, M), Mr))
    F.cavity()
    return F, ex, items


def radio(coll, Mr, M):
    w, d, h = RADIO
    nm = "Carrier.Radio.Pouch"
    body = K.pouch_body(coll, nm, RADIO, Mr, M["pouch"], r=5.0, rb=6.0, bulge=1.2, noise=0.7, seed=95)
    F = K.pouch_field(coll, nm, RADIO, Mr, r=5.0, bulge=1.2)

    def lay(n_, o, t, m, **kw):
        kw.setdefault("spacing", 4.5)
        return F.layer(f"{nm}.{n_}", o, t, M[m], **kw)
    e = w / 2
    lay("Face", K.rect(-e + 3, e - 3, 8, h - 34), 1.8, "pouch", roll=1.0, crown=1.0, corner=4, noise=0.7, tape=4, tape_h=0.5)
    lay("Rim", K.rect(-e - 1, e + 1, h - 13, h - 5), 2.2, "web_dark", roll=1.0)
    for k, z in enumerate((40, 90, 140)):
        lay(f"Web{k}", K.rect(-e - 1, e + 1, z - 12, z + 12), 1.6, "web_dark", roll=0.7, drape=1.5, hfun=lambda a, b: 1.2 * np.abs(np.cos(a * math.pi / 38.1)))
    lay("Strap", K.rect(-10, 10, 118, h + d - 8), 2.4, "web_olive", roll=0.9, corner=1.2, drape=3)
    lay("StrapClip", K.rect(-13, 13, 126, 150), 4.0, "black", roll=1.6, edge0=0.4, corner=2.5, drape=1, spacing=3)
    lay("StrapClipIn", K.rect(-8, 8, 131, 143), 1.4, "metal", roll=0.8, corner=1.5, drape=0, spacing=3)
    F.cavity(5.0, 5.0)
    x, n, up = Mr[:3, 0], Mr[:3, 1], Mr[:3, 2]
    if x[0] < 0:
        x = -x                                         # toward his left
    top = Mr[:3, 3] + up * h / 2
    Mt = np.array(Mr)
    Mt[:3, 3] = top + up * 8.0 - n * 1.0
    objs = [body, G.rbox(f"{nm}.Set", coll, (w - 6, d - 8, 20.0), Mt, M["black"], bevel_mm=3.5)]
    for k, (a, b, r, hh) in enumerate(((-18, 5, 7.5, 13), (-1, 7, 6.0, 10), (-9, -9, 4.0, 7))):
        c = top + up * 17.0 + x * a + n * b
        objs.append(G.cyl(f"{nm}.Knob{k}", coll, c, up, r, hh, M["black"], n=14, bevel_mm=1.0))
        objs.append(G.cyl(f"{nm}.KnobMark{k}", coll, c + up * hh, up, r * 0.55, 0.7, M["metal"], n=10, bevel_mm=0.2))
    lean = math.radians(17.0)
    ax = G.unit(up * math.cos(lean) + x * math.sin(lean) + n * math.sin(math.radians(3.0)))
    b0 = top + up * 17.0 + x * (e - 15.0)
    parts = ((0, 12, 9.0, "metal"), (12, 8, 11.0, "black"), (20, 96, 12.0, "antenna_tan"), (116, 3, 13.0, "metal"), (119, 30, 12.4, "antenna_brass"),
             (149, 3, 13.0, "metal"), (152, 16, 11.6, "black"))
    for k, (s, ln, r, m) in enumerate(parts):
        objs.append(G.cyl(f"{nm}.Antenna{k}", coll, b0 + ax * s, ax, r, ln, M[m], n=22, bevel_mm=0.8))
    return objs, [F]


def pistol_mags(coll, on_side, z, M):
    """Two flapless pistol-magazine cases side by side on his right flank."""
    size = (36.0, 30.0, 112.0)
    out = []
    for k, th in enumerate((284.0, 299.0)):
        Mp = on_side(th, z, size)[0]
        o, f = BR.mag_case(coll, f"Carrier.PistolMags.{k + 1}", size, Mp, M, lid=0.36, seed=100 + 7 * k)
        out.append((o, f, Mp))
    return out


def join_back(coll):
    import bpy
    fams = [("Carrier.Rear.Bag", tuple(f"Carrier.Rear.{n}" for n in ("Yoke", "Patch", "Panel", "Zip", "Pull", "Land", "PALS", "Tack", "Handle"))),
            ("Carrier.Rear.Pouch", "Carrier.Rear.Pouch."), ("Carrier.Radio.Pouch", "Carrier.Radio.Pouch."), ("Carrier.PistolMags.1", "Carrier.PistolMags.1."),
            ("Carrier.PistolMags.2", "Carrier.PistolMags.2."), ("Carrier.Cummerbund.L", "Carrier.Cummerbund.L."), ("Carrier.Cummerbund.R", "Carrier.Cummerbund.R.")]
    K.join_families(coll, fams)
