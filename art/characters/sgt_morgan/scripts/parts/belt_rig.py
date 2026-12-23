"""The battle belt and the two drop-leg rigs as layered kit (2026-12-22; belt.md section 15), with carrier_kit's method: every
piece is laid on what is already there. belt.py calls these; positions are read off ref/crop_belt_hips.png and
ref/zoom_belt14_* through the hero camera. On a thigh u runs round it (mm at R0, 0 the front, + toward his left), v is rest
height; on the belt u runs round the waist the same way and v is mm above the belt's middle.
"""
import math

import numpy as np

import carrier_front as FR
import carrier_kit as K
import gear_common as G
from lib import gear_hardware as GH

R0 = 100.0
PANEL_DEG = {"R": -10.0, "L": 31.0}               # the panels' middles round the thighs (0 the front, + to his left)
MATS = {
    "belt_sleeve": ("fabric", dict(albedo="#332f27", stitch=0.5, edge="#857c6a", dust=0.2)),
    "belt_web": ("fabric", dict(albedo="#574d3c", edge="#958b76", rib=1.0, weave=0.3, contrast=0.9, stitch=0.35)),
    "strap_black": ("fabric", dict(albedo="#2a2825", edge="#847d71", rib=0.8, weave=0.3, contrast=0.8, stitch=0.3, edge_w=0.45, mottle=0.35, patch=0.6, rough=0.70, sheen=0.03, spec=0.42)),
    "strap_edge": ("fabric", dict(albedo="#302a22", edge="#6f624e", stitch=0.0, weave=0.4)),
    "leather_tan": ("fabric", dict(albedo="#5f4d36", edge="#92805f", dirt="#0f0a06", grime=1.6, stain=1.9, rub=0.6, stitch=0.6, weave=0.15, contrast=0.5, mottle=0.6, rough=0.7,
                                   spec=0.4, patch=1.3)),
    "leather_dark": ("fabric", dict(albedo="#3a2f22", edge="#75664f", dirt="#0f0a06", grime=1.6, stain=1.9, rub=0.6, stitch=0.9, weave=0.15, contrast=0.5, mottle=0.6,
                                    rough=0.7, spec=0.35, patch=1.3)),
    "panel_black": ("fabric", dict(albedo="#2a2826", edge="#6f6a61", stitch=0.5, dust=0.2)),
    "panel_grey": ("fabric", dict(albedo="#32312d", edge="#7f7a70", stitch=0.5, weave=0.5, stain=1.4, grime=1.3, rub=0.7, dust=0.1)),
    "case_side": ("hard", dict(albedo="#252321", edge="#7f786c", under="#4c4945", rough=0.55, edge_w=0.7, chips=0.2, scratch=0.35)),
    "case_face": ("hard", dict(albedo="#2c2a27", edge="#93897a", under="#4a4540", rough=0.46, metal=0.35, chips=0.3, scratch=0.35, mottle=0.5,
                               cont=0.4, edge_mm=1.7, edge_w=0.9, grime=1.1)),
    "case_brown": ("hard", dict(albedo="#4b3d2c", edge_w=0.8, edge="#8f8068", under="#2c2620", rough=0.55, chips=0.5, scratch=0.3, bare=0.3, mottle=0.55, cont=0.4,
                                edge_mm=1.5, grime=1.2)),
    "clip_tan": ("hard", dict(albedo="#5d4c35", edge="#b5a386", under="#5b4a36", rough=0.42, metal=0.3, cont=0.8, chips=0.2, grime=0.6)),
    "pouch_olive": ("fabric", dict(albedo="#383429", edge="#827a68", paint=0.0, dust=0.02, patch=1.0, rub=0.4, stain=1.5, grime=1.3, tile=0.14)),
    "pouch_brown": ("fabric", dict(albedo="#393226", edge="#7f7460", dust=0.0, patch=1.0, rub=0.35, stain=1.5, grime=1.3)),
    "pouch_front": ("fabric", dict(albedo="#66573f", edge="#a99c82", dust=0.0, patch=1.0, rub=0.7, stain=1.2, grime=1.1)),
    "lid_grey": ("fabric", dict(albedo="#3c3b34", edge="#8b8576", dust=0.05, patch=1.0, rub=0.5, stain=1.4, grime=1.2)),
    "strap_metal": ("hard", dict(albedo="#3c3935", edge="#b5ab9b", under="#8f8a80", rough=0.38, metal=0.6, edge_w=0.85, metal_edge=0.3, edge_mm=1.5, broken=0.0,
                                 cont=0.2, grime=0.6, chips=0.1)),
    "holster_hard": ("hard", dict(albedo="#23211f", edge="#77716a", under="#4a4844", rough=0.55, edge_w=0.6, chips=0.2, scratch=0.4)),
}
# the kit's short names on this part's own materials
ALIAS = {"web_dark": "strap_black", "web_olive": "belt_web", "web_grey": "belt_web", "metal": "strap_metal", "steel": "strap_metal",
         "black": "case_side", "pouch": "pouch_olive", "pouch_grey": "lid_grey", "shell": "belt_web"}


# --------------------------------------------------------------------------- the belt

def belt_field(Rrows, vs, ths, centre, n, ex, ey, coll):
    """The waist band as a Field: u along it from the front (+ his left), cut at the back; v across it."""
    def dirs(t):
        return np.outer(np.sin(t), ex) - np.outer(np.cos(t), ey)
    t = np.linspace(-math.pi, math.pi, 721)
    mid = np.interp(np.mod(t, 2 * math.pi), np.append(ths, 2 * math.pi), np.append(Rrows[len(Rrows) // 2], Rrows[len(Rrows) // 2][0]))
    P = dirs(t) * mid[:, None]
    L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])
    L -= np.interp(0.0, t, L)
    us = np.arange(L[0], L[-1], 1.5)
    tu = np.interp(us, L, t)
    vv = np.arange(vs[0], vs[-1] + 1.5, 1.5)
    S = np.zeros((len(vv), len(us), 3))
    rows = np.array([np.interp(np.mod(tu, 2 * math.pi), np.append(ths, 2 * math.pi), np.append(r, r[0])) for r in Rrows])
    for j, v in enumerate(vv):
        k = np.interp(v, vs, np.arange(len(vs)))
        k0 = min(int(k), len(vs) - 2)
        r = rows[k0] * (1 - k + k0) + rows[k0 + 1] * (k - k0)
        S[j] = centre + n * v + dirs(tu) * r[:, None]
    N = np.cross(np.gradient(S, axis=1), np.gradient(S, axis=0))
    N /= np.linalg.norm(N, axis=2, keepdims=True)
    if float((N * np.repeat(dirs(tu)[None], len(vv), 0)).sum()) < 0:
        N = -N
    F = K.Field(us, vv - 0.5 * (vs[0] + vs[-1]), S, K.smooth(N, 3.0), coll, "Belt")       # v from the belt's middle
    F.u_of = lambda deg: float(np.interp(math.radians(deg), t, L))
    return F


def build_belt(F, coll, M):
    L0, L1 = F.us[0] + 0.5, F.us[-1] - 0.5
    bk = F.u_of(-9.0)

    def lay(nm, o, t, m, **kw):
        kw.setdefault("spacing", 5.0)
        return F.layer(f"Belt.Belt.{nm}", o, t, M[m], **kw)
    root = F.layer("Belt.Belt", K.rect(L0, L1, -26, 26), 5.5, M["belt_sleeve"], roll=2.6, tape=5.5, tape_h=0.9, noise=0.9, crown=0.8, under=5.0,
                   sink=0, drape=0, spacing=5.5)
    lay("Outer", K.rect(L0, L1, -21, 21), 2.6, "belt_web", roll=1.0, noise=0.4, drape=1.0)
    # PALS tacks and the webbing's bights between them
    for k, u in enumerate(np.arange(L0 + 14, L1 - 14, 38.1)):
        if abs(u - bk) < 62:
            continue
        lay(f"Cell{k}", K.rect(u + 1.2, u + 36.9, -13, 13), 1.6, "belt_web", roll=0.9, drape=0.5, spacing=4.5,
            hfun=lambda a, b, u=u: 1.9 * np.sin(np.clip((a - u) / 38.1, 0, 1) * math.pi) ** 0.8)
        lay(f"Tack{k}", K.rect(u - 1.0, u + 1.6, -12, 12), 0.9, "belt_sleeve", roll=0.5, drape=0.5, spacing=3)
    # keepers: black elastic loops round the whole belt
    for k, deg in enumerate((-36, 22, 44, 98, 140, -146)):
        u = F.u_of(deg)
        lay(f"Keeper{k}", K.rect(u - 9, u + 9, -26.5, 26.5), 2.0, "strap_black", roll=0.8, drape=2.5, spacing=4)
        lay(f"KeeperTab{k}", K.rect(u - 6, u + 6, -7, 7), 1.6, "case_side", roll=0.9, corner=1.5, drape=0.5, spacing=3)
    # the front buckle: an AustriAlpin Cobra: two plates, the body with its cut-outs, side releases, the running tail
    lay("Tail", K.rect(bk + 30, bk + 104, -19, 19), 2.4, "belt_web", roll=0.9, drape=2, corner=[2, 9, 9, 2])
    lay("TailLoop", K.rect(bk + 78, bk + 90, -23, 23), 2.2, "strap_black", roll=0.8, drape=2, spacing=4)
    lay("Buckle.L", K.rect(bk - 46, bk - 16, -23, 23), 5.0, "strap_metal", roll=1.6, edge0=0.4, corner=3, drape=2, flat=True, spacing=4)
    lay("Buckle.R", K.rect(bk + 16, bk + 46, -23, 23), 5.0, "strap_metal", roll=1.6, edge0=0.4, corner=3, drape=2, flat=True, spacing=4)
    lay("Buckle.Body", [(bk - 24, -20), (bk + 24, -20), (bk + 28, -8), (bk + 28, 8), (bk + 24, 20), (bk - 24, 20), (bk - 28, 8), (bk - 28, -8)],
        5.0, "case_side", roll=1.8, edge0=0.4, corner=3, drape=1, spacing=4)
    lay("Buckle.Face", K.rect(bk - 15, bk + 15, -11, 11), 1.4, "strap_metal", roll=0.9, corner=2, drape=0, spacing=4)
    for s in (-1, 1):
        lay(f"Buckle.Rel{s}", K.rect(bk - 9, bk + 9, *sorted((s * 16, s * 24))), 3.0, "clip_tan", roll=1.2, corner=2, drape=0.5, spacing=3)
        lay(f"Buckle.Slot{s}", K.rect(*sorted((bk + s * 36, bk + s * 41)), -17, 17), 0.9, "strap_black", roll=0.6, corner=1, drape=0, spacing=3)
    F.cavity(6.0, 5.0)
    return root


# --------------------------------------------------------------------------- cases and pouches

def mag_case(coll, nm, size, Mx, M, lid=0.33, seed=0, face="case_face", cap=True):
    """A tall worn magazine case, the magazine's narrow edge outward: black sides, a scuffed tan face, a lid over its upper
    third, a clip on the face under the lid. Returns ([rigid objects], [fields])."""
    w, d, h = size
    objs, fields = [], []
    body = K.pouch_body(coll, nm, size, Mx, M["case_side"], r=4.0, rb=4.0, bulge=0.3, noise=0.15, seed=seed + 1)
    F = K.pouch_field(coll, nm, size, Mx, r=4.0, bulge=0.3)
    hl = h * (1 - lid)

    def lay(f, n_, o, t, m, **kw):
        kw.setdefault("spacing", 4.0)
        return f.layer(f"{nm}.{n_}", o, t, M[m], **kw)
    e = w / 2
    lay(F, "Face", K.rect(-e + 1.5, e - 1.5, 3, hl - 2), 2.4, face, roll=1.1, edge0=0.4, corner=2.2, drape=0, noise=0.2)
    lay(F, "Rib", [(-e + 6, 21), (-e + 9, 21), (-e + 9, hl - 12), (-e + 6, hl - 12)], 0.9, "case_side", roll=0.5, drape=0)
    lay(F, "Foot", K.rect(-e + 0.5, e - 0.5, 2, 13), 2.0, face, roll=1.0, corner=1.6, drape=0.5, spacing=3)
    lay(F, "Slot", K.rect(-6.5, 6.5, hl - 47, hl - 5), 0.8, "case_side", roll=0.5, corner=5.5, drape=0, spacing=3)
    lay(F, "ClipStem", K.rect(-3.4, 3.4, hl - 44, hl - 12), 2.6, "clip_tan", roll=1.2, corner=2.6, drape=0, spacing=2.5)
    lay(F, "ClipHead", [(-8, hl - 17), (8, hl - 17), (9.5, hl - 5), (6, hl + 1), (-6, hl + 1), (-9.5, hl - 5)], 3.6, "clip_tan", roll=1.5, corner=3,
        drape=0, spacing=2.5)
    objs, tops = [body], []
    if cap:
        # the lid: a cap over the top, a little wider and deeper than the body, its lip a dark line all round
        lh = h * lid + 4
        Ml = Mx.copy()
        Ml[:3, 3] = Mx[:3, 3] + Mx[:3, 2] * (hl + lh / 2 - h / 2) + Mx[:3, 1] * 0.6
        ls = (w + 4.5, d + 5.0, lh)
        cap_ = K.pouch_body(coll, f"{nm}.Lid", ls, Ml, M["case_side"], r=5.0, rb=3.0, bulge=0.3, noise=0.15, seed=seed + 5)
        FL = K.pouch_field(coll, f"{nm}.Lid", ls, Ml, r=5.0, bulge=0.3)
        lay(FL, "Lid.Face", K.rect(-ls[0] / 2 + 1.2, ls[0] / 2 - 1.2, 2, lh + 6), 1.8, face, roll=1.0, edge0=0.4, corner=[2.5, 2.5, 1, 1], drape=0, noise=0.2)
        lay(FL, "Lid.Emboss", K.rect(-7.5, 7.5, 9, lh - 9), 1.4, face, roll=1.0, corner=7, drape=0, spacing=3)
        lay(FL, "Lid.Inner", K.rect(-3.6, 3.6, 14, lh - 14), 0.7, "case_side", roll=0.5, corner=3.4, drape=0, spacing=2.5)
        objs.append(cap_)
        tops.append(FL)
    # the sides: a pressed panel and a strap slot on each
    for s, tag in ((1, "A"), (-1, "B")):
        Ms = side_frame(Mx, size, s)
        FS = K.pouch_field(coll, f"{nm}.{tag}", (d, w, h), Ms, r=3.0, bulge=0.0)
        lay(FS, f"Side{tag}", K.rect(-d / 2 + 7, d / 2 - 7, 9, hl - 8), 1.2, "case_side", roll=0.9, corner=3, drape=0, spacing=5)
        lay(FS, f"SideSlot{tag}", K.rect(-d / 2 + 13, d / 2 - 13, hl * 0.45, hl * 0.45 + 7), 0.8, "strap_black", roll=0.5, corner=2, drape=0)
        lay(FS, f"SideRib{tag}", K.rect(-d / 2 + 11, d / 2 - 11, 18, 22), 0.9, "case_side", roll=0.6, corner=1, drape=0)
        fields.append(FS)
    st = []
    for (a, b) in ((-e + 6.5, 17), (e - 6.5, 17)):
        p, n = F.at(a, b, -0.2)
        st.append(G.cyl(f"{nm}.Stud{len(st)}", coll, p[0], n[0], 1.9, 0.8, M["strap_metal"], n=10, bevel_mm=0.3, dome=0.7))
    for f in [F] + tops:
        f.cavity(5.0, 4.0)
    fields += [F] + tops
    objs += st
    return objs, fields


def side_frame(Mx, size, s):
    """The frame of a box's side face (s = +1: its +x side) as a front: x along the depth, y out of that side."""
    M = np.array(Mx, float)
    x, y = Mx[:3, 0], Mx[:3, 1]
    M[:3, 0], M[:3, 1] = -y * s, x * s
    return M


def drop_pouch(coll, nm, size, Mx, M, seed=0, mat="pouch_olive", lid="lid_grey", flap=0.47, tab="clip", sides=True, hem="plain", sag=2.5):
    """One of the left stack's flapped pouches: kit pouch, a greyer worn flap, bound and patched sides."""
    w, d, h = size
    body = K.pouch_body(coll, nm, size, Mx, M[mat], r=3.5, rb=4.0, bulge=0.8, noise=0.9, nscale=24.0, sag=sag, seed=seed + 1)
    F = K.pouch_field(coll, nm, size, Mx, r=3.5, bulge=0.5)
    vh, e = h * (1 - flap), w / 2

    def lay(f, n_, o, t, m, **kw):
        kw.setdefault("spacing", 4.0)
        return f.layer(f"{nm}.{n_}", o, t, M[m], **kw)
    lay(F, "Low", K.rect(-e + 2, e - 2, 6, vh * 0.42), 1.6, lid, crown=1.0, corner=3, noise=0.6)
    lay(F, "Strap", K.rect(-8, 8, 10, vh + 8), 2.2, "belt_web", roll=0.8, corner=1.2)
    lay(F, "Buckle", K.rect(-11, 11, vh * 0.30, vh * 0.30 + 15), 3.0, "strap_metal", roll=1.3, edge0=0.4, corner=2, spacing=3, drape=1)
    lay(F, "BuckleIn", K.rect(-7, 7, vh * 0.30 + 4, vh * 0.30 + 11), 1.0, "strap_black", roll=0.6, corner=1, spacing=3, drape=0)
    hp = [(q * (e + 2), vh + dz) for q, dz in FR.HEMS[hem]]
    lay(F, "Flap", hp + [(e + 2.5, h + d - 12), (-e - 2.5, h + d - 12)], 3.6, lid, roll=0.9, edge0=0.6, crown=0.2, noise=1.2,
        noise_mm=19, corner=[1.5] * len(hp) + [1.2, 1.2], gap=1.0, under=3.2, hfun=lambda a, b: 1.8 * np.clip(1 - (b - vh) / 18, 0, 1) ** 2 - 2.8 * np.exp(-((b - vh - 0.5 * (h - vh) - (0.5 if seed % 2 else -0.4) * a) / 3.0) ** 2),
        efun=lambda a, b: np.abs(b - (h - 1.0)) + 0.35)
    lay(F, "FlapBand", K.rect(-e - 1, e + 1, vh + 30, vh + 34), 0.8, mat, roll=0.6, drape=0.5)
    if tab == "clip":
        lay(F, "Tab", K.rect(-9, 9, vh - 16, vh + 20), 2.4, "belt_web", roll=1.0, corner=1.6, drape=2.5)
        lay(F, "Clip", [(-10, vh - 8), (10, vh - 8), (10, vh + 8), (5, vh + 12), (-5, vh + 12), (-10, vh + 8)], 3.8, "strap_metal", roll=1.5, edge0=0.4,
            corner=2.2, spacing=3, drape=0.5)
        lay(F, "ClipIn", K.rect(-5.5, 5.5, vh - 4, vh + 5), 1.4, "strap_black", roll=0.7, spacing=3, drape=0)
    else:
        lay(F, "Tab", K.rect(-8, 8, vh - 14, vh + 16), 2.6, "belt_web", roll=1.0, corner=2, drape=2.5, tape=2.0, tape_h=0.4)
    fields = [F]
    if sides:
        for s, tg in ((1, "A"), (-1, "B")):
            FS = K.pouch_field(coll, f"{nm}.{tg}", (d, w, h), side_frame(Mx, size, s), r=4.0, bulge=1.0)
            q = d / 2
            lay(FS, f"Side{tg}", K.rect(-q + 4, q - 4, 6, h - 8), 1.6, "pouch_brown", roll=1.0, crown=1.2, corner=4, noise=0.7, tape=4.0, tape_h=0.6, drape=0)
            lay(FS, f"SideWeb{tg}", K.rect(-q + 3, q - 3, h * 0.50, h * 0.50 + 20), 1.6, "pouch_brown", roll=0.8, corner=1, drape=1.5)
            lay(FS, f"SideLow{tg}", K.rect(-q + 9, q - 9, 14, h * 0.36), 1.4, "pouch_brown", roll=0.8, corner=3, crown=0.8, drape=0.5)
            lay(FS, f"SideTag{tg}", K.rect(-4, 5, h * 0.64, h * 0.76), 0.9, "strap_black", roll=0.6, corner=1.2, drape=0.5, spacing=3)
            FS.cavity(5.0, 4.0)
            fields.append(FS)
    st = []
    for (a, b) in ((e - 6, vh + 7), (-e + 6, vh + 7), (e - 7, 11)):
        p, n = F.at(a, b, -0.2)
        st.append(G.cyl(f"{nm}.Stud{len(st)}", coll, p[0], n[0], 1.9, 0.8, M["strap_metal"], n=10, bevel_mm=0.3, dome=0.7))
    F.cavity(5.0, 5.0)
    return [body] + st, fields


# --------------------------------------------------------------------------- the thighs

def thigh_strap(F, nm, z, M, buckle_u, tail_dir, th=math.pi, w=44.0, edge=True, slack=0.0):
    """A webbing strap round the thigh: the band, its bound edges, the doubled running end, a tri-glide of worn metal rods
    and two keepers. buckle_u: where the glide lies; tail_dir: +-1, the way the running end goes."""
    L = th * R0 - 1.0

    def lay(n_, o, t, m, **kw):
        kw.setdefault("spacing", 5.0)
        return F.layer(f"{nm}{n_}", o, t, M[m], **kw)
    h = w / 2
    wob = lambda a, b: slack * np.sin(a / 21.0 + z) * (1 - (np.abs(b - z) / h) ** 2)          # noqa: E731
    root = lay("", K.rect(-L, L, z - h, z + h), 2.4, "strap_black", roll=0.9, drape=0, hfun=wob, under=2.4, sink=0)
    if edge:                                        # leather-bound edges, worn pale
        for s, a, b in (("A", h - 4.0, h + 0.8), ("B", -h - 0.8, -h + 4.0)):
            lay(f".Edge{s}", K.rect(-L, L, z + a, z + b), 1.0, "strap_edge", roll=0.7, drape=0.5, spacing=4)
    d = tail_dir
    lay(".Tail", K.rect(*sorted((buckle_u - d * 8, buckle_u + d * 118)), z - h + 3, z + h - 3), 2.2, "strap_black", roll=0.9, drape=1.5, corner=1.5,
        hfun=lambda a, b: 1.0 * np.sin(np.abs(a - buckle_u) / 15.0) ** 2)
    lay(".Root", K.rect(*sorted((buckle_u - d * 58, buckle_u + d * 6)), z - h + 2, z + h - 2), 2.2, "strap_black", roll=0.9, drape=1.5, corner=1.5)
    lay(".RootTack", K.rect(*sorted((buckle_u - d * 54, buckle_u - d * 49)), z - h + 5, z + h - 5), 0.8, "strap_edge", roll=0.5, drape=0.5, spacing=3)
    g = 22.5
    for k, a in enumerate((-8.0, 0.0, 8.0)):      # the glide: three rods between two rails
        lay(f".Rod{k}", K.rect(buckle_u + a - 1.7, buckle_u + a + 1.7, z - g, z + g), 3.4 if k != 1 else 2.6, "strap_metal", roll=2.0, corner=1.6,
            drape=1.2, spacing=3)
    for s in (-1, 1):
        lay(f".Rail{s}", K.rect(buckle_u - 9.6, buckle_u + 9.6, *sorted((z + s * (g - 3.4), z + s * g))), 3.2, "strap_metal", roll=1.8, corner=1.6, drape=1.2,
            spacing=3)
    for k, a in enumerate((44, 92)):
        lay(f".Keeper{k}", K.rect(buckle_u + d * a - 5, buckle_u + d * a + 5, z - h - 1.5, z + h + 1.5), 2.0, "strap_black", roll=0.8, drape=2, spacing=4)
    F.cavity(5.0, 4.0)
    return root


def seat(F, u, v, size, rot=0.0, gap=0.4, face=None, turn=0.0, up=None):
    """A case's frame on the panel field: seated on the highest thing under its back; `face`: the outward direction its front
    is turned toward (blend `turn`), so a row of cases faces one way as drawn."""
    w, d, h = size
    Mx = F.frame(u, v, 0.0, rot)
    if face is not None and turn > 0:
        y = G.unit(Mx[:3, 1] * (1 - turn) + np.asarray(face) * turn)
        if up is None:
            z = G.unit(Mx[:3, 2] - y * np.dot(Mx[:3, 2], y))
        else:                                   # a row of cases stands parallel, on its own upright (drawn), not on the hip's slope
            z = G.unit(np.asarray(up, float))
            y = G.unit(y - z * np.dot(y, z))
        x = Mx[:3, 0] - y * np.dot(Mx[:3, 0], y)
        x = G.unit(x - z * np.dot(x, z))
        Mx[:3, 0], Mx[:3, 1], Mx[:3, 2] = x, y, z
    best = -1e9
    for a in np.linspace(-0.42, 0.42, 5):
        for b in np.linspace(-0.46, 0.46, 11):
            p, _ = F.at(u + a * w, v + b * h, 0.0)
            best = max(best, float(np.dot(p[0] - Mx[:3, 3], Mx[:3, 1])))
    Mx[:3, 3] += Mx[:3, 1] * (best + gap + d / 2)
    return Mx


def right_rig(F, coll, M):
    """The drop-leg panel on his right thigh: a leather-faced hanger widening into a black panel, two tall cases, a spare
    magazine behind the outer one, a stitched tail. Returns (rigid groups, fields)."""
    c = R0 * math.radians(PANEL_DEG["R"])

    def lay(nm, o, t, m, **kw):
        kw.setdefault("spacing", 5.0)
        return F.layer(f"Belt.Rig.R.{nm}", o, t, M[m], **kw)
    lay("Platform", [(c - 62, 638), (c + 60, 638), (c + 66, 660), (c + 66, 800), (c + 52, 832), (c + 34, 880), (c + 28, 1024), (c - 26, 1024), (c - 32, 880),
                     (c - 54, 832), (c - 66, 800), (c - 68, 660)], 6.0, "panel_black", roll=2.4, tape=5.5, tape_h=1.0, corner=12, crown=1.0, under=5.0,
        sink=0, drape=0)
    # coyote leather, worn brown: broad only where it meets the panel, narrow above, the upper part dark under the pouch
    def creased(a, b):
        z = 0.0
        for v0, sl, am in ((838, 0.35, 2.4), (868, -0.5, 2.0), (905, 0.3, 1.6)):
            t = b - v0 - sl * (a - c - 28)
            z = z - am * np.exp(-(t / 2.6) ** 2) + 0.6 * am * np.exp(-((t - 5.5) / 3.2) ** 2)
        return z
    lay("LeatherTop", [(c + 9, 872), (c + 34, 866), (c + 26, 930), (c + 22, 1022), (c + 9, 1022)], 2.4, "leather_dark", roll=1.1, corner=3, noise=1.2, noise_mm=22,
        tape=3.0, tape_h=0.4, hfun=creased, spacing=3.6)
    lay("Leather", [(c + 14, 804), (c + 50, 799), (c + 47, 822), (c + 39, 850), (c + 33, 880), (c + 9, 884), (c + 11, 846)], 2.6, "leather_tan", roll=1.2,
        corner=[4, 6, 5, 5, 3, 3, 4], noise=1.6, noise_mm=20, tape=3.2, tape_h=0.5, hfun=creased, spacing=3.6)
    for q, (a_, z) in enumerate(((19, 812), (41, 809), (15, 877), (29, 875))):
        lay(f"HangRivet{q}", K.rect(c + a_, c + a_ + 4, z, z + 4), 1.2, "case_side", roll=1.0, corner=2.0, drape=0, spacing=2.5)
    lay("HangStrap", K.rect(c - 22, c + 12, 850, 1022), 2.4, "strap_black", roll=0.9, corner=1.2, drape=2)
    lay("HangGlide", K.rect(c - 26, c + 16, 918, 924), 3.4, "strap_metal", roll=1.6, corner=1.6, spacing=3)
    lay("HangGlide2", K.rect(c - 26, c + 16, 932, 938), 3.4, "strap_metal", roll=1.6, corner=1.6, spacing=3)
    for k, z in enumerate((680, 730, 780)):
        lay(f"PALS{k}", K.rect(c - 60, c + 60, z - 12, z + 12), 1.6, "strap_black", roll=0.7, drape=1,
            hfun=lambda a, b: 1.8 * np.abs(np.sin((a - c) * math.pi / 38.1)) ** 0.7)
    rigid, fields = [], []
    fc = F.normal(np.array([c + 26.0]), np.array([725.0]))[0]
    up = np.array([0.20, 0.02, 1.0])                 # posed, their feet stand a little out from his leg, as drawn
    for k, (u, v, size, rot) in enumerate(((c - 16, 724, (35.0, 47.0, 166.0), 0.0), (c + 24, 727, (37.0, 46.0, 164.0), 0.0))):
        Mx = seat(F, u, v, size, rot, face=fc, turn=0.92, up=up + np.array([0.03 * k, 0, 0]))
        # the standoff block between the panel and the case (their backs are flat, the thigh is round)
        Mb = Mx.copy()
        Mb[:3, 3] += -Mx[:3, 1] * (size[1] / 2 + (7.0 if k == 0 else 5.0)) + Mx[:3, 2] * 6.0
        blk = G.rbox(f"Belt.Rig.R.Carrier.{k + 1}.Block", coll, (size[0] - 6.0, 18.0 if k == 0 else 14.0, 104.0), Mb, M["case_side"], bevel_mm=3.0)
        o, f = mag_case(coll, f"Belt.Rig.R.Carrier.{k + 1}", size, Mx, M, seed=20 + k)
        rigid.append((o + [blk], f, Mx))
        if k == 0:
            # the spare magazine standing behind the outer case (drawn: a black rounded top above it), in an elastic sleeve
            ms = (30.0, 24.0, 150.0)
            Mm = Mx.copy()
            Mm[:3, 3] += Mx[:3, 0] * 1.0 - Mx[:3, 1] * 13.0 + Mx[:3, 2] * 48.0
            b = K.pouch_body(coll, "Belt.Rig.R.Carrier.1.PMAG", ms, Mm, M["case_side"], r=6.0, rb=5.0, bulge=0.5, noise=0.1, seed=31)
            fm = K.pouch_field(coll, "Belt.Rig.R.Carrier.1.PMAG", ms, Mm, r=6.0, bulge=0.5)
            for j in range(4):
                fm.layer(f"Belt.Rig.R.Carrier.1.PMAG.Rib{j}", K.rect(-11, 11, 108 + 8 * j, 111 + 8 * j), 1.0, M["case_side"], roll=0.7, drape=0, spacing=3)
            rigid.append(([b], [fm], Mm))
    # the strap end hanging out of the panel's foot: flat webbing with a folded, tacked tip (not cord)
    K_ = np.array(rigid[0][2])
    foot = K_[:3, 3] - K_[:3, 2] * 82.0 - K_[:3, 1] * 16.0 + K_[:3, 0] * 4.0
    p = np.array([foot + K_[:3, 1] * (2.5 * math.sin(t * 2.4)) + K_[:3, 2] * (10 - 50 * t) + K_[:3, 0] * (2.5 * t) for t in np.linspace(0, 1, 14)])
    tail = G.strip("Belt.Rig.R.Tail", coll, p, [K_[:3, 1]] * 14, 19.0, 4.4, M["strap_black"], bevel_mm=0.5)
    tip = G.strip("Belt.Rig.R.TailTip", coll, p[-4:] - K_[:3, 1] * 1.2, [K_[:3, 1]] * 4, 21.5, 6.8, M["case_side"], bevel_mm=1.2)
    rigid.append(([tail, tip], [], K_))
    F.cavity()
    return rigid, fields


def left_rig(F, coll, M):
    """The stack on his left thigh: a grey panel with two flat pockets showing toward the front, and outside it three worn
    olive pouches one behind the other, facing out."""
    c = R0 * math.radians(PANEL_DEG["L"])

    def lay(nm, o, t, m, **kw):
        kw.setdefault("spacing", 5.0)
        return F.layer(f"Belt.Rig.L.{nm}", o, t, M[m], **kw)
    lay("Platform", [(c - 96, 676), (c + 74, 660), (c + 80, 690), (c + 80, 850), (c + 58, 880), (c + 36, 910), (c + 32, 1024), (c - 30, 1024), (c - 36, 910),
                     (c - 84, 872), (c - 100, 850), (c - 102, 700)], 6.0, "panel_grey", roll=2.4, tape=5.5, tape_h=1.0, corner=12, crown=1.0, under=5.0,
        sink=0, drape=0)
    lay("Hanger", K.rect(c - 22, c + 22, 868, 1022), 2.6, "strap_black", roll=0.9, corner=1.2)
    lay("HangGlide", K.rect(c - 26, c + 26, 916, 924), 3.4, "strap_metal", roll=1.6, corner=1.6, spacing=3)
    lay("HangGlide2", K.rect(c - 26, c + 26, 934, 942), 3.4, "strap_metal", roll=1.6, corner=1.6, spacing=3)
    lay("PocketA", K.rect(c - 92, c - 34, 786, 850), 7.0, "panel_grey", roll=2.6, crown=2.0, noise=0.8, corner=4)
    lay("PocketAFlap", K.rect(c - 93, c - 33, 818, 852), 2.6, "panel_grey", roll=1.1, noise=0.6, corner=3, drape=2)
    lay("PocketB", K.rect(c - 94, c - 34, 690, 778), 7.0, "panel_grey", roll=2.6, crown=2.0, noise=0.8, corner=4)
    lay("PocketBWell", K.rect(c - 82, c - 60, 704, 760), 1.4, "strap_black", roll=0.9, corner=3, drape=0.5)
    lay("PocketBIn", K.rect(c - 78, c - 64, 709, 755), 1.8, "panel_grey", roll=0.9, corner=2, drape=0.5)
    for k, z in enumerate((706, 757, 808)):
        lay(f"PALS{k}", K.rect(c - 32, c + 76, z - 12, z + 12), 1.6, "strap_black", roll=0.7, drape=1,
            hfun=lambda a, b: 1.8 * np.abs(np.sin((a - c) * math.pi / 38.1)) ** 0.7)
    rigid, fields = [], []
    fc = F.normal(np.array([c + 14.0]), np.array([770.0]))[0]
    spec = ((c + 0, 774, (52.0, 49.0, 184.0), 2.0, "clip", "lid_grey"), (c + 41, 770, (36.0, 42.0, 178.0), 1.0, "clip", "lid_grey"),
            (c + 68, 768, (22.0, 37.0, 174.0), 0.0, "tab", "pouch_olive"))
    for k, (u, v, size, rot, tab, lid) in enumerate(spec):
        Mx = seat(F, u, v, size, rot, face=fc, turn=0.45)
        o, f = drop_pouch(coll, f"Belt.Rig.L.MagPouch.{k + 1}", size, Mx, M, seed=40 + 3 * k, tab=tab, lid=lid, hem=("cut", "round", "plain")[k], flap=(0.47, 0.42, 0.5)[k])
        rigid.append((o, f, Mx))
    F.cavity()
    return rigid, fields


def join_all(coll):
    """Merge the sewn pieces into whole items."""
    fams = [("Belt.Belt", "Belt.Belt."), ("Belt.Holster.Shell", tuple(f"Belt.Holster.{n}" for n in ("Guard", "Rib", "Slot", "Lever", "Stud"))), ("Belt.Pouch.RF.Back", "Belt.Pouch.RF."), ("Belt.Pouch.LF", "Belt.Pouch.LF."), ("Belt.Pouch.F1", "Belt.Pouch.F1."), ("Belt.Pouch.F2", "Belt.Pouch.F2."), ("Belt.Pouch.F3", "Belt.Pouch.F3."), ("Belt.Pouch.Rear", "Belt.Pouch.Rear."),
            ("Belt.Rig.R.Carrier.1", "Belt.Rig.R.Carrier.1."), ("Belt.Rig.R.Carrier.2", "Belt.Rig.R.Carrier.2."), ("Belt.Rig.R.Tail", "Belt.Rig.R.TailTip")]
    fams += [(f"Belt.Rig.L.MagPouch.{k}", f"Belt.Rig.L.MagPouch.{k}.") for k in (1, 2, 3)]
    fams += [(f"Belt.Rig.{s}.Strap.{k}", f"Belt.Rig.{s}.Strap.{k}.") for s in "LR" for k in (1, 2)]
    fams += [(f"Belt.Rig.{s}.Platform", tuple(f"Belt.Rig.{s}.{n}" for n in ("Leather", "Hang", "PALS", "Pocket"))) for s in "LR"]
    K.join_families(coll, fams)


def belt_pouches(hang, coll, M):
    """The pouches hanging on the belt. hang(deg, size, top_off) gives a frame lying on the belt and the hip."""
    out = []
    # his right front hip: two narrow cells under ONE bound lid (drawn): the lid's face split by a dark groove, its rim taped
    size = (78.0, 44.0, 138.0)
    Mx = hang(-52.0, size, 30.0)
    back = K.pouch_body(coll, "Belt.Pouch.RF.Back", (74.0, 10.0, 128.0), _shift(Mx, 0, -17.0, 0), M["panel_black"], r=3.0, rb=3.0, bulge=0, noise=0.2, seed=60)
    objs, fields = [back], []
    for k, s in enumerate((-1, 1)):
        o, f = mag_case(coll, f"Belt.Pouch.RF.{k + 1}", (33.0, 40.0, 134.0), _shift(Mx, s * 19.5, 2.0, s * -1.0), M, lid=0.42, seed=62 + 3 * k, face="case_brown", cap=False)
        objs += o
        fields += f
    ls = (80.0, 47.0, 62.0)
    Ml = _shift(Mx, 0.0, 2.6, 41.0)
    objs.append(K.pouch_body(coll, "Belt.Pouch.RF.Lid", ls, Ml, M["panel_black"], r=5.0, rb=6.0, bulge=0.6, noise=0.7, nscale=22.0, seed=69))
    FL = K.pouch_field(coll, "Belt.Pouch.RF.Lid", ls, Ml, r=5.0, bulge=0.6)

    def lid(n_, o, t, m, **kw):
        kw.setdefault("spacing", 3.6)
        return FL.layer(f"Belt.Pouch.RF.Lid.{n_}", o, t, M[m], **kw)
    lid("Skin", [(-40, 5), (-34, 0), (-3, -1), (3, -1), (34, 0), (40, 5), (41, ls[2] + 30), (-41, ls[2] + 30)], 2.6, "panel_black", roll=0.9, edge0=0.6, corner=1.5, drape=0,
        noise=0.9, noise_mm=18, tape=4.5, tape_h=1.0)
    for s in (-1, 1):
        lid(f"Face{s}", K.rect(*sorted((s * 4.5, s * 34.5)), 7, ls[2] + 6), 1.8, "case_brown", roll=0.9, corner=2.5, drape=0.5, noise=0.7, noise_mm=16)
        lid(f"Latch{s}", K.rect(*sorted((s * 15.5, s * 23.5)), 4, 22), 2.4, "strap_metal", roll=1.2, corner=2, drape=0.5, spacing=2.8)
    lid("Groove", K.rect(-2.6, 2.6, 3, ls[2] + 14), 2.2, "strap_black", roll=1.0, drape=0.5, corner=1)
    FL.cavity(5.0, 4.0)
    fields.append(FL)
    out.append((objs, fields, Mx))
    # his left front, beside the carbine: small flapped pouches in a row on the belt (drawn between the optic and his forearm)
    for k, (deg, size, hem, mat) in enumerate(((19.0, (37.0, 24.0, 92.0), "round", "pouch_front"), (31.5, (34.0, 26.0, 96.0), "plain", "pouch_front"),
                                               (44.5, (39.0, 24.0, 88.0), "cut", "pouch_front"))):
        Mk = hang(deg, size, (72.0, 76.0, 68.0)[k])
        o, f = small_pouch(coll, f"Belt.Pouch.F{k + 1}", size, Mk, M, seed=120 + k, mat=mat, hem=hem)
        out.append((o, f, Mk))
    # his left hip: a dark flapped box
    size = (76.0, 44.0, 112.0)
    Mx = hang(66.0, size, 28.0)
    o, f = drop_pouch(coll, "Belt.Pouch.LF", size, Mx, M, seed=70, mat="panel_black", lid="panel_grey", tab="tab")
    out.append((o, f, Mx))
    # the small of the back, his left: a dressing pouch lying on the belt
    size = (128.0, 50.0, 92.0)
    Mx = hang(152.0, size, 40.0)
    o, f = drop_pouch(coll, "Belt.Pouch.Rear", size, Mx, M, seed=76, mat="pouch_brown", lid="pouch_olive", tab="clip", flap=0.55)
    out.append((o, f, Mx))
    return out


def _shift(M, a, y, z):
    M = np.array(M, float)
    M[:3, 3] += M[:3, 0] * a + M[:3, 1] * y + M[:3, 2] * z
    return M


def dress_holster(coll, Mh, size, M):
    """The hooded holster's moulded face: a raised body panel with its trigger-guard step, a slide rib, screws, the hood's
    pivot boss and thumb lever, and the leg strap's slot plate. Returns (objects, fields)."""
    w, d, h = size
    F = K.pouch_field(coll, "Belt.Holster", size, Mh, r=6.0, bulge=0.0)
    e = w / 2

    def lay(n_, o, t, m, **kw):
        kw.setdefault("spacing", 4.0)
        return F.layer(f"Belt.Holster.{n_}", o, t, M[m], **kw)
    lay("Shell", [(-e + 3, 8), (e - 8, 4), (e - 3, 60), (e - 3, h - 30), (-e + 3, h - 24)], 2.2, "holster_hard", roll=1.6, corner=7, drape=0)
    lay("Guard", [(-e + 5, h - 78), (e - 14, h - 84), (e - 9, h - 46), (-e + 5, h - 40)], 2.4, "holster_hard", roll=1.8, corner=9, drape=0.5, crown=1.0)
    lay("Rib", K.rect(-4, 7, 14, h - 88), 2.0, "holster_hard", roll=1.6, corner=4, drape=0.5)
    lay("Slot", K.rect(-e + 9, e - 12, 22, 29), 0.9, "strap_black", roll=0.6, corner=3, drape=0.5, spacing=3)
    lay("Lever", [(e - 20, h - 34), (e - 5, h - 34), (e - 4, h - 12), (e - 12, h - 8), (e - 20, h - 14)], 3.0, "case_side", roll=1.5, corner=3, drape=0.5, spacing=3)
    lay("LeverGrip", K.rect(e - 17, e - 8, h - 30, h - 27), 1.2, "case_side", roll=0.7, corner=1, drape=0, spacing=2.5)
    st = []
    for (a, b, q) in ((-e + 11, h - 16, 6.5), (-e + 10, 14, 2.6), (e - 13, 14, 2.6), (-e + 10, h - 92, 2.6), (e - 12, h - 92, 2.6)):
        p, n = F.at(a, b, -0.3)
        st.append(G.cyl(f"Belt.Holster.Stud{len(st)}", coll, p[0], n[0], q, 1.4 if q > 4 else 0.9, M["strap_metal"], n=16, bevel_mm=0.4, dome=0.6))
    F.cavity(5.0, 4.0)
    return st, [F]


def small_pouch(coll, nm, size, Mx, M, seed=0, mat="pouch_brown", hem="plain"):
    """A small belt pouch: a soft body, a flap over more than half of it, a snap tab, a webbing row below."""
    w, d, h = size
    body = K.pouch_body(coll, nm, size, Mx, M[mat], r=3.0, rb=3.5, bulge=1.2, noise=0.8, nscale=16.0, sag=2.0, seed=seed)
    F = K.pouch_field(coll, nm, size, Mx, r=2.6, bulge=1.2)
    e, vh = w / 2, 0.42 * h

    def lay(n_, o, t, m, **kw):
        kw.setdefault("spacing", 3.2)
        return F.layer(f"{nm}.{n_}", o, t, M[m], **kw)
    lay("Web", K.rect(-e - 0.5, e + 0.5, 6, 16), 1.6, "strap_black", roll=0.7)
    hp = [(q * (e + 1.5), vh + 0.6 * dz) for q, dz in FR.HEMS[hem]]
    lay("Flap", hp + [(e + 1.8, h + d - 9), (-e - 1.8, h + d - 9)], 2.8, mat, roll=0.9, edge0=0.6, noise=0.8, noise_mm=14,
        corner=[1.2] * len(hp) + [1, 1], gap=0.8, under=2.6, tape=3.0, tape_h=0.4, efun=lambda a, b: np.abs(b - (h - 0.6)) + 0.35)
    lay("Tab", K.rect(-6, 6, vh - 9, vh + 9), 2.0, "belt_web", roll=0.8, corner=1.5, drape=2)
    p, n = F.at(0.0, vh - 3.0, -0.2)
    st = [G.cyl(f"{nm}.Snap", coll, p[0], n[0], 3.4, 1.0, M["strap_metal"], n=14, bevel_mm=0.3, dome=0.8)]
    F.cavity(4.0, 4.0)
    return [body] + st, [F]
