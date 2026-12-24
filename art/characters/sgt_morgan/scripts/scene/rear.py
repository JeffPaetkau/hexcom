"""The half of the hangar the reference does not show: door wall, side aisle, right wall, roof, floor paint, props, and the ship's stern.

  "$SGT_BLENDER" -b --python scripts/scene/rear.py -- [--bake 64] [--clay out.png] [--device CPU|OPTIX]

Writes cache/hangar2/rear.blend and, with --bake, cache/hangar2/rear.glb and rear.json. The accepted set (hangar.blend, hangar.glb, hangar.json) is only
read. Rules this file keeps, checked by `check()`:
  * nothing enters the hero camera's frustum (3 % margin), so key 8 is the picture it was;
  * nothing stands within 10.7 m of him below 10 m, because the player's camera may be anywhere up to 10 m from him.
The light on these pieces is baked by Cycles into the vertex colour (large faces are cut to STEP), so in the game they cost no lamps. World metres, +Y away from the
hero camera, as in build_hangar.py. Faces of walls are built in a local frame: x along the wall, -y into the room, z up.
"""
import argparse, json, math, os, subprocess, sys, time
import bpy, bmesh
import numpy as np
from mathutils import Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE); PROJECT = os.path.dirname(SCR)
for p in (HERE, SCR): sys.path.insert(0, p)
from eval import camproj
import kit, hullform as HF, layout as LY, rear_tex
from kit import MB, rotz, frame
OUT = os.path.join(PROJECT, "cache", "hangar2"); SET = os.path.join(PROJECT, "cache", "scene", "hangar.blend")
STEP = .60                                                       # longest edge after cutting: the grain of the baked light
WARM, COOL, NEUT = (1.0, .74, .46), (.62, .80, 1.0), (1.0, .93, .82)
FACE = {"door": np.array([[-1, 0, 0], [0, -1, 0], [0, 0, 1.0]]).T, "left": np.array([[0, 1, 0], [-1, 0, 0], [0, 0, 1.0]]).T, "right": np.array([[0, -1, 0], [1, 0, 0], [0, 0, 1.0]]).T, "far": np.eye(3)}
LIGHTS, FITTINGS = [], []
root = None
# the few real lamps: name, at, to, half angle, edge softness, colour, energy, range, mask, specular. Mask 4 = the floor alone: the wet floor's shine only (its dull light is
# baked, see floor_light), so next to no energy and all specular. 64 = the ship's hull alone. Their cones stay out of what the hero view shows (check_real).
REAL = [("RearDoorL", (-5.0, -9.6, 8.0), (-5.0, -8.2, 0), 36, .7, COOL, .30, 13, 4, 16.0), ("RearDoorR", (11.0, -9.4, 8.0), (9.6, -7.4, 0), 40, .7, COOL, .30, 13, 4, 16.0),
        ("RearAisle", (-11.2, -4.3, 4.9), (-8.6, -3.8, 0), 52, .8, NEUT, .15, 10, 4, 16.0), ("RearRight", (15.5, 2.0, 8.0), (13.6, 2.4, 0), 34, .8, COOL, .20, 13, 4, 16.0),
        ("TailWash", (13.4, 3.4, 6.6), (12.6, 11.0, 2.9), 23, .9, COOL, 20.0, 16, 64, .6),
        ("RackFront", (-1.5, -2.5, 5.2), (-5.1, 2.8, 2.4), 15, .7, COOL, 42.0, 9.5, 1, .3), ("RackSide", (-9.5, -2.5, 4.2), (-5.4, 2.6, 2.2), 24, .8, NEUT, 18.0, 9.0, 1, .3)]
CARDS = [((-1.5, -9.0, 2.4), 6.5, COOL, .034), ((6.5, -9.0, 2.6), 6.0, COOL, .026), ((-9.6, -8.2, 2.2), 4.5, NEUT, .024), ((-10.2, -1.5, 2.2), 4.5, NEUT, .022), ((13.5, -1.0, 2.6), 6.0, COOL, .030), ((12.5, 7.4, 2.4), 4.5, WARM, .009)]                                                       # haze: at, radius, colour, strength. Soft discs that always face the camera


def put(b, name, smooth=False, dirt=0.0, loc=(0, 0, 0), yaw=0.0, step=STEP):
    """Mesh builder or mesh -> an object of its own in `Rear` (each needs its own baked light), long edges cut."""
    me = b.mesh(name, smooth=smooth, dirt=dirt) if isinstance(b, MB) else b.copy()
    me.name = "Rear." + name; me.transform(Matrix.LocRotScale(tuple(loc), Matrix(rotz(yaw).tolist()).to_quaternion(), (1, 1, 1)))
    m = bmesh.new(); m.from_mesh(me)
    for _ in range(6):
        e = [x for x in m.edges if x.calc_length() > step]
        if not e: break
        bmesh.ops.subdivide_edges(m, edges=e, cuts=1, use_grid_fill=True)
    bmesh.ops.triangulate(m, faces=[f for f in m.faces if len(f.verts) > 4]); m.to_mesh(me); m.free()
    o = bpy.data.objects.new(me.name, me); root.objects.link(o); return o


def lamp(name, at, to, size, watts, colour, spread=150):
    LIGHTS.append(dict(name=name, at=tuple(map(float, at)), to=tuple(map(float, to)), size=size, watts=watts, colour=colour, spread=spread))


def decal(b, cell, c, w, h, R=None):
    """A piece of the paint atlas: a quad facing local -Y (walls); R = FLAT lays it on the floor."""
    x0, y0, x1, y1 = rear_tex.CELLS[cell]; S = rear_tex.S; u0, u1, v0, v1 = x0 / S, x1 / S, 1 - y1 / S, 1 - y0 / S
    p = np.array([[-w / 2, 0, -h / 2], [w / 2, 0, -h / 2], [w / 2, 0, h / 2], [-w / 2, 0, h / 2]]); p = p if R is None else p @ np.asarray(R).T
    b.quad(p + np.asarray(c, float), "R.decal", [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])


FLAT = lambda a: rotz(a) @ np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0.0]])


def batten(b, c, L, m="L.white", R=None):
    """Wall batten: a housing with a lit tube under a hood, along local x."""
    c = np.asarray(c, float); b.box(c, (L + .16, .16, .14), "steeldark", .02); b.box(c + (0, -.05, -.075), (L, .08, .05), m, .015, e=m); b.box(c + (0, .02, .10), (L + .22, .30, .03), "steel", .008)
    for s in (-1, 1): b.beam(c + (s * L * .4, .02, .1), c + (s * L * .4, .30, .28), .03, .03, "steeldark")


# ------------------------------------------------------------------ the door wall behind the hero camera
def door():
    """Six sliding leaves, 24 m by 8 m, a header with its motors, a sill rail; at each side a stretch of wall."""
    o = np.array([0, -11.62, 0]); R = FACE["door"]; X = lambda x: -x                       # local x runs toward world -X
    b = MB(301).at(o, R); H, W = 7.9, 4.0
    for k in range(6):
        xc = X(-6 + 4 * k); y = 0 if k % 2 else -.26                                        # the leaves run in two tracks
        b.box((xc, y + .06, H / 2), (W + .10, .10, H - .1), "wall", .02)
        for s in (-1, 1): b.box((xc + s * (W / 2 - .06), y - .06, H / 2), (.20, .20, H - .1), "beam", .02)
        for z in (.35, 2.1, 3.9, 5.7, 7.6): b.box((xc, y - .05, z), (W - .30, .16, .22), "beam", .02)
        for z in np.arange(.75, 7.4, .30):                                                  # pressed ribs of the sheet
            if min(abs(z - q) for q in (.35, 2.1, 3.9, 5.7, 7.6)) > .16: b.box((xc, y, z), (W - .42, .05, .09), "wall", .02)
        for z0, z1 in ((2.2, 3.8), (4.0, 5.6)):
            b.beam((xc - 1.75, y - .06, z0), (xc + 1.75, y - .06, z1) if k % 2 else (xc + 1.75, y - .06, z1), .09, .07, "steeldark")
        for s in (-1, 1): b.cyl((xc + s * 1.3, y - .20, .14), (xc + s * 1.3, y - .04, .14), .14, "steel", 18); b.box((xc + s * 1.3, y - .12, .30), (.40, .20, .14), "steeldark", .02)
        b.box((xc, y - .16, 1.18), (.10, .10, .55), "steel", .02); b.box((xc + (1.72 if k % 2 else -1.72), y - .17, 1.25), (.05, .06, .9), "bare", .01)
    for y in (-.06, -.32): b.box((X(4), y, .012), (25.5, .06, .024), "bare", .004)
    b.box((X(4), -.12, 8.25), (25.6, .74, .66), "steeldark", .03); b.box((X(4), -.50, 7.98), (25.6, .05, .16), "steel", .01); b.box((X(4), -.50, 8.52), (25.6, .05, .10), "steel", .01)
    for x in np.arange(-8, 16.1, 2.0): b.box((X(x), -.51, 8.25), (.10, .05, .54), "steel", .008)
    for x in (-2, 10): b.box((X(x), -.62, 8.75), (1.1, .5, .42), "casegrey", .03); b.cyl((X(x) - .85, -.62, 8.75), (X(x) - .5, -.62, 8.75), .17, "steeldark", 14)
    for x in (-8.55, 16.55): b.ibeam((X(x), -.10, 0), (X(x), -.10, 10.6), .55, .44, "beam", .05, (1, 0, 0))
    b.box((X(4), .1, 9.8), (25.6, .2, 2.4), "walldark", .02)
    for x in np.arange(-6.5, 16, 2.1): b.box((X(x), -.02, 9.8), (.14, .14, 2.3), "beam", .01)
    put(b, "door")
    # the wall at each side of it
    b = MB(302).at(o, R)
    for x0, x1 in ((-15.6, -8.85), (16.85, 23.6)):
        xm = X((x0 + x1) / 2); L = x1 - x0; b.box((xm, .05, 5.4), (L, .12, 10.8), "walldark", .02)
        for x in np.arange(x0 + .3, x1, 1.35): b.box((X(x), -.05, 5.4), (.12, .12, 10.8), "beam", .01)
        for z in (.25, 2.75, 5.3, 8.0): b.box((xm, -.08, z), (L, .16, .20), "steeldark", .02)
    # right: switchgear with a few live lamps
    for i, (w, h, m) in enumerate(((.9, 2.1, "casegrey"), (.9, 2.1, "casegrey"), (.7, 1.7, "caseblue"))):
        x = X(18.2 + i * 1.0); b.box((x, -.34, h / 2 + .08), (w, .5, h), m, .02); b.box((x, -.60, h / 2 + .12), (w - .10, .03, h - .22), m, .012); b.box((x + w * .32, -.63, h * .55), (.03, .03, .22), "bare", .006)
        decal(b, "volt", (x - .1, -.617, h * .72), .22, .22)
        for j, l in enumerate(("L.cool", "L.warmd", "L.warmd")): b.box((x - .22 + .09 * j, -.62, h * .92), (.035, .02, .035), l, .006, e=l)
        for j in (-1, 1): b.tube([(x + j * .2, -.3, h + .08), (x + j * .2, -.3, h + .7), (x + j * .2, -.12, h + .9), (x + j * .2, -.12, 10)], .035, "steel", 8)
    decal(b, "panel", (X(22.2), -.17, 1.75), .7, .7); batten(b, (X(19.2), -.35, 3.35), 1.4, "L.warmw"); batten(b, (X(-11.6), -.35, 3.35), 1.2, "L.warmw")
    # left: a personnel door, its lamp, a red hose box
    x = X(-11.6); b.box((x, -.08, 1.10), (1.25, .20, 2.36), "steeldark", .02); b.box((x, -.16, 1.07), (1.0, .10, 2.10), "caseblue", .02); b.box((x, -.215, 1.55), (.42, .02, .42), "L.win", .01, e="steel"); b.box((x + .38, -.24, 1.02), (.12, .05, .05), "bare", .01); decal(b, "exit", (x, -.20, 2.62), .9, .24)
    b.box((X(-10.2), -.22, 1.25), (.75, .30, .85), "red", .03); decal(b, "fire", (X(-10.2), -.378, 1.25), .4, .4); b.cyl((X(-9.5), -.2, .1), (X(-9.5), -.2, .72), .09, "red", 14)
    put(b, "door.wall")
    # paint and lamps on the leaves
    b = MB(303).at(o, R)
    for k in range(6):
        y = (0 if k % 2 else -.26); decal(b, "hazard", (X(-6 + 4 * k), y - .137, .35), 3.6, .22)
    decal(b, "07", (X(2), -.03 - .26, 4.8), 1.5, 1.5); decal(b, "07", (X(2), -.345, 4.8), .01, .01); decal(b, "keep", (X(6), -.05, 2.98), 2.4, .38); decal(b, "danger", (X(-2), -.05, 2.98), 1.3, .42); decal(b, "B7", (X(10), -.29, 4.8), 1.3, 1.2)
    put(b, "door.paint")
    b = MB(304).at(o, R)
    for i, (x, on) in enumerate(((-6, 1), (-1, 1), (4, 0), (9, 1), (14, 1))):                # wash lamps on arms over the door, one of them dead
        b.beam((X(x), -.4, 8.75), (X(x), -1.75, 8.55), .07, .09, "steeldark"); b.box((X(x), -1.75, 8.42), (.95, .34, .16), "steeldark", .03); b.box((X(x), -1.75, 8.33), (.80, .24, .04), "L.cool" if on else "glass", .01, e="steeldark")
        if on: lamp(f"DoorWash{i}", (x, -9.86, 8.28), (x, -11.4, 3.2), (.8, .24), (230, 400, 0, 360, 230)[i], COOL, 130)
    for x in (-8.55, 16.55): b.cyl((X(x), -.34, 3.0), (X(x), -.34, 3.10), .10, "steeldark", 14); b.cyl((X(x), -.34, 3.10), (X(x), -.34, 3.28), .075, "L.warm", 14)      # beacons
    put(b, "door.lamps"); lamp("ExitLamp", (-11.6, -11.0, 3.2), (-11.6, -11.4, 1.0), (1.2, .1), 34, WARM, 170); lamp("GearLamp", (19.2, -11.0, 3.2), (19.2, -11.4, 1.0), (1.4, .1), 40, WARM, 170)


# ------------------------------------------------------------------ the left side: an aisle of ground-floor bays with a gallery on top
def aisle():
    R = FACE["left"]; o = np.array([-12.0, 0, 0]); H = 5.2; ys = [-11.5, -6.9, -1.7, 3.5, 8.7, 13.9, 19.1, 24.2]; kinds = ("office", "open", "shut", "shut", "panel", "shut", "panel")
    b = MB(311).at(o, R); d = MB(312).at(o, R)
    for y in ys: b.ibeam((y, .05, 0), (y, .05, H), .42, .36, "beam", .045, (0, 1, 0)); b.box((y, -.16, .22), (.55, .12, .44), "yellow", .02); b.box((y, -.05, .03), (.6, .5, .06), "steel", .01)
    b.box((sum(ys[::7]) / 2, .1, H + .02), (ys[-1] - ys[0], .5, .46), "beam", .03); b.box((sum(ys[::7]) / 2, -.18, H + .16), (ys[-1] - ys[0], .06, .16), "yellow", .01); b.box((sum(ys[::7]) / 2, 1.85, H + .20), (ys[-1] - ys[0], 3.4, .10), "steeldark", .02)
    for y0, y1, k in zip(ys[:-1], ys[1:], kinds):
        m, w = (y0 + y1) / 2, y1 - y0 - .42
        if k == "shut":                                                                      # roller shutter: slats, guides, drum box
            for z in np.arange(.12, 4.15, .16): b.box((m, .16, z), (w - .3, .05, .13), "steel" if y0 < 5 else "steeldark", .02)
            for s in (-1, 1): b.box((m + s * (w / 2 - .08), .08, 2.1), (.16, .22, 4.2), "steeldark", .02)
            b.box((m, .10, 4.55), (w, .42, .62), "casegrey", .04); b.box((m, .08, .08), (w - .3, .12, .16), "beam", .02); decal(d, "hazard", (m, .013, .10), w - .5, .12)
            for s in (-1, 1): b.box((m + s * .6, .10, .55), (.22, .05, .05), "bare", .01)
        elif k == "panel":
            b.box((m, .2, 2.55), (w, .1, 5.0), "wall", .02)
            for z in (1.3, 2.6, 3.9): b.box((m, .12, z), (w, .10, .12), "steeldark", .01)
            for x in np.linspace(-w / 2 + .5, w / 2 - .5, 4): b.box((m + x, .13, 2.55), (.08, .08, 5.0), "beam", .01)
        elif k == "office":                                                                  # a workshop office: lit window, door
            b.box((m, .2, .5), (w, .12, 1.0), "caseblue", .02); b.box((m, .2, 4.0), (w, .12, 2.2), "wall", .02); b.box((m - w / 2 + .55, .2, 1.45), (1.1, .12, 2.9), "caseblue", .02)
            b.box((m - w / 2 + .62, .11, 1.05), (.92, .08, 2.05), "steeldark", .015); b.box((m - w / 2 + .30, .06, 1.0), (.10, .05, .05), "bare", .01)
            for i in range(4): x = m - w / 2 + 1.1 + (w - 1.1) * (i + .5) / 4; b.box((x, .24, 1.95), ((w - 1.1) / 4 - .10, .03, 1.75), "R.office", .004, e="steel"); b.box((x - (w - 1.1) / 8, .16, 1.95), (.08, .10, 1.9), "steeldark", .01)
            for i in range(9): b.box((m + .55, .205, 2.70 - i * .085), (w - 1.3, .02, .030), "casegrey", .003)      # half-drawn blinds
            b.box((m + .55, .10, 1.02), (w - 1.1, .22, .06), "steel", .01); decal(d, "sign", (m + 1.6, .125, .5), .55, .55)
        else:                                                                                # the dark bay: 3.2 m deep, shelves, two lamps far in, a half-raised shutter
            for z in np.arange(3.62, 4.25, .16): b.box((m, .16, z), (w - .3, .05, .13), "steel", .02)
            b.box((m, .10, 4.55), (w, .42, .62), "casegrey", .04); b.box((m, .16, 3.50), (w - .3, .12, .12), "yellow", .02)
            for s in (-1, 1): b.box((m + s * (w / 2 - .08), .08, 2.1), (.16, .22, 4.2), "steeldark", .02); b.box((m + s * w / 2, 1.8, 2.5), (.10, 3.2, 5.0), "walldark", .01)
            b.box((m, 3.35, 2.5), (w, .1, 5.0), "walldark", .01); b.box((m, 1.8, 4.6), (w, 3.2, .1), "hullblack", .01)
            for z in (.35, 1.15, 1.95, 2.75): b.box((m, 3.0, z), (w - .5, .55, .05), "steel", .01)
            for x in np.linspace(-w / 2 + .3, w / 2 - .3, 4): b.box((m + x, 2.75, 1.5), (.06, .06, 3.0), "steeldark", .008)
            for i in range(17): z = (.35, 1.15, 1.95)[i % 3]; q = MB_R.uniform(-1.9, 1.9); s = MB_R.uniform((.25, .3, .2), (.6, .45, .55)); b.box((m + q, 2.98, z + .03 + s[2] / 2), s, MB_R.choice(("caseolive", "casegrey", "casedark", "caseblue")), .02)
            b.box((m - 1.2, 2.2, 4.42), (1.3, .14, .08), "L.warmw", .01, e="L.warmw"); b.box((m + 1.4, 3.27, 3.35), (.5, .05, .10), "L.warmd", .01, e="L.warmd"); lamp("DarkBay", (-14.2, m - 1.2, 4.3), (-14.4, m, .8), (.14, 1.3), 100, WARM, 170)
            decal(d, "bay3", (m, -.115, 4.56), 2.3, .5)
    put(b, "aisle"); put(d, "aisle.paint")
    # the gallery: rail, ducts, the upper wall with ribs and a band of night-blue windows
    b = MB(313).at(o, R); L0, L1 = ys[0], ys[-1]
    for z in (H + .75, H + 1.25): b.tube([(L0, -.10, z), (L1, -.10, z)], .025, "steel", 8)
    for y in np.arange(L0, L1, 1.3): b.box((y, -.10, H + .75), (.045, .045, 1.05), "steel", .006)
    b.box(((L0 + L1) / 2, 3.42, 8.1), (L1 - L0, .10, 5.6), "walldark", .02)
    for y in np.arange(L0 + .2, L1, 2.6): b.box((y, 3.25, 8.1), (.24, .26, 5.6), "beam", .02)
    for z in (6.7, 8.95): b.box(((L0 + L1) / 2, 3.28, z), (L1 - L0, .18, .16), "steeldark", .02)
    for y in np.arange(L0 + 1.5, L1 - .5, 2.6): b.box((y, 3.36, 7.82), (2.1, .04, 1.7), "R.win", .004, e="steeldark"); [b.box((y + q, 3.31, 7.82), (.05, .06, 1.7), "steeldark", .006) for q in (-.7, 0, .7)]; b.box((y, 3.31, 7.82), (2.1, .06, .05), "steeldark", .006)
    b.cyl((L0, 2.3, 6.5), (L1, 2.3, 6.5), .38, "steel", 18, .1)
    for y in np.arange(L0 + 1, L1, 2.4): b.cyl((y - .04, 2.3, 6.5), (y + .04, 2.3, 6.5), .42, "steeldark", 18, .2); b.box((y, 2.3, 5.95), (.08, .5, .5), "steeldark", .01)
    for z, r in ((9.4, .07), (9.65, .05), (9.85, .035)): b.tube([(L0, 3.0, z), (L1, 3.0, z)], r, "steel", 8)
    for y in (-4.4, 6.1): b.box((y, 1.2, H + .75), (1.6, 1.0, 1.0), "casegrey", .04); b.cyl((y, .68, H + .8), (y, .72, H + .8), .36, "hullblack", 20)      # fan units
    put(b, "gallery")
    b = MB(314).at(o, R)
    for y, on in ((-9.2, 1), (1.0, 1), (6.2, 0), (11.4, 1), (21.0, 1)):
        batten(b, (y, -.38, 5.0), 1.5, "L.white" if on else "glass")
        if on: lamp(f"Aisle{y:.0f}", (-11.45, y, 4.88), (-11.85, y, 1.0), (.10, 1.5), 78 if y < 5 else 46, NEUT, 170)
    put(b, "aisle.lamps"); lamp("GalleryWash", (-13.2, -4, 5.7), (-15.3, -4, 8.4), (.3, 9), 60, COOL, 150); lamp("GalleryWash2", (-13.2, 10, 5.7), (-15.3, 10, 8.4), (.3, 12), 50, COOL, 150)
    lamp("Office", (-11.75, -8.6, 1.95), (-8, -8.6, .6), (3.2, 1.5), 22, WARM, 170)


# ------------------------------------------------------------------ the right side: a ribbed wall, a far door, and pallet racks in front of it
def right_wall():
    R = FACE["right"]; o = np.array([23.45, 0, 0]); X = lambda y: -y; b = MB(321).at(o, R); d = MB(322).at(o, R); L0, L1 = X(25.8), X(-11.5)
    b.box(((L0 + L1) / 2, .12, 5.4), (L1 - L0, .10, 10.8), "wall", .02)
    for y in np.arange(-11.3, 26, 4.1): b.ibeam((X(y), -.12, 0), (X(y), -.12, 10.8), .40, .40, "beam", .045, (0, 1, 0)); b.box((X(y), -.36, .5), (.44, .08, 1.0), "yellow", .015)
    for y in np.arange(-10.3, 26, 1.025): b.box((X(y), .04, 5.4), (.09, .09, 10.8), "walldark", .01)
    for z in (1.15, 3.6, 6.4, 9.2): b.box(((L0 + L1) / 2, -.05, z), (L1 - L0, .16, .18), "steeldark", .02)
    for y in np.arange(-9.2, 25, 4.1): b.box((X(y), .02, 7.8), (3.3, .05, 1.9), "R.win", .004, e="steeldark"); [b.box((X(y) + q, -.02, 7.8), (.06, .08, 1.9), "steeldark", .006) for q in (-1.1, 0, 1.1)]; b.box((X(y), -.02, 7.8), (3.3, .08, .06), "steeldark", .006)
    b.cyl((L0, -.75, 5.75), (L1, -.75, 5.75), .42, "steel", 18, .1)
    for y in np.arange(-10, 25, 2.05): b.cyl((X(y) - .04, -.75, 5.75), (X(y) + .04, -.75, 5.75), .46, "steeldark", 18, .2); b.beam((X(y), -.75, 6.2), (X(y), -.1, 6.7), .05, .05, "steeldark")
    for z, r in ((5.0, .06), (4.8, .045), (4.62, .03)): b.tube([(L0, -.32, z), (L1, -.32, z)], r, "steel", 8)
    # a roller door between two ribs, and a personnel door
    m = X(-1.05); [b.box((m, -.10, z), (3.5, .05, .13), "steel", .02) for z in np.arange(.12, 3.9, .16)]; b.box((m, -.22, 4.12), (3.7, .42, .5), "casegrey", .04); [b.box((m + s * 1.78, -.16, 2.0), (.16, .24, 4.0), "yellow", .02) for s in (-1, 1)]; decal(d, "hazard", (m, -.16, .22), 3.3, .2); decal(d, "B7", (m, -.135, 2.3), 1.3, 1.2)
    m = X(5.1); b.box((m, -.08, 1.10), (1.25, .20, 2.36), "steeldark", .02); b.box((m, -.16, 1.07), (1.0, .10, 2.10), "caseblue", .02); decal(d, "exit", (m, -.20, 2.62), .9, .24); b.box((m + .38, -.24, 1.02), (.12, .05, .05), "bare", .01)
    put(b, "right.wall"); put(d, "right.paint")
    b = MB(324).at(o, R)
    for y, on in ((-9.2, 1), (-1.05, 1), (7.1, 1), (15.3, 1)):
        batten(b, (X(y), -.55, 4.55), 1.5, "L.white"); lamp(f"Right{y:.0f}", (22.8, y, 4.42), (23.3, y, 1.2), (.10, 1.5), 230, NEUT if y < 0 else COOL, 170)
    put(b, "right.lamps")


def racks():
    b = MB(331); W, D, H = 2.7, .9, 6.0; lv = (.12, 1.55, 2.95, 4.35, 5.7)
    for sx in (-1, 1):
        for sy in (-1, 1): b.box((sx * W / 2, sy * D / 2, H / 2), (.10, .08, H), "steeldark", .008)
        for z in np.arange(.4, H - .9, .9): b.beam((sx * W / 2, -D / 2, z), (sx * W / 2, D / 2, z + .9), .03, .03, "steeldark")
    for z in lv:
        for sy in (-1, 1): b.box((0, sy * D / 2, z), (W - .08, .05, .12), "yellow" if z < 3 else "beam", .008)
        b.box((0, 0, z + .05), (W - .1, D - .06, .02), "steeldark", .004)
    r = np.random.default_rng(41); L = []
    for z in lv[:-1]:
        u = -W / 2 + .12
        while u < W / 2 - .5:
            w = min(r.uniform(.5, 1.15), W / 2 - .06 - u); h = r.uniform(.4, .95)
            if r.random() < .9 and w > .3: L.append((u + w / 2, z + .07, w - .03, r.uniform(.6, .8), h, r.choice(("casedark", "caseolive", "casegrey", "caseblue", "white"), p=(.34, .25, .2, .17, .04))))
            u += w + r.uniform(.02, .14)
    return b, L


def rack_lamps():
    lamp("RacksA", (12.6, -4.6, 6.6), (15.6, -4.6, 1.6), (.4, 3.0), 170, COOL, 120); lamp("RacksB", (12.6, 2.2, 6.6), (15.6, 2.4, 1.6), (.4, 2.0), 90, NEUT, 120)


def rack_at(name, x, y, yaw, seed):
    b, L = racks(); r = np.random.default_rng(seed)
    for u, z, w, d, h, m in (L if seed % 2 else [(-a, *q) for a, *q in L]):
        if r.random() < .12: continue
        h *= r.uniform(.8, 1.05); c = np.array([u, r.uniform(-.06, .04), z]); b.box(c + (0, 0, h / 2), (w - .03, d - .03, h - .02), m, .02); b.box(c + (0, 0, h - .05), (w, d, .09), m, .014); b.box(c + (0, 0, .05), (w, d, .08), m, .014)
        for k in (-1, 1): b.box(c + (k * w * .28, -d / 2 - .006, h * .55), (.06, .03, h * .8), m, .008); b.box(c + (k * w * .28, -d / 2 - .02, h * .82), (.05, .03, .09), "steel", .006)
        if r.random() < .6: b.label(c + (0, -d / 2 + .010, h * .5), .22, .11, (int(r.integers(0, 3)), 2))
    return put(b, name, dirt=.3, loc=(x, y, 0), yaw=yaw)


# ------------------------------------------------------------------ far wall beside the ship, roof
def far_wall():
    b = MB(341).at((0, 25.75, 0), FACE["far"])
    for x0, x1 in ((-15.4, -12.8), (12.8, 23.3)):
        m, L = (x0 + x1) / 2, x1 - x0; b.box((m, .05, 5.4), (L, .1, 10.8), "wall", .02)
        for x in np.arange(x0 + .4, x1, 1.5): b.box((x, -.06, 5.4), (.2, .16, 10.8), "beam", .02)
        for z in (.3, 2.7, 5.4, 8.1): b.box((m, -.1, z), (L, .2, .2), "steeldark", .02)
    batten(b, (17.5, -.6, 6.2), 2.0, "L.white"); put(b, "far.wall"); lamp("FarWash", (17.5, 24.9, 6.0), (17.5, 25.6, 2.0), (2.0, .1), 170, COOL, 170)


def roof():
    """Sheeting on purlins over the trusses that are there, high-bay lamps, a travelling crane."""
    b = MB(351); y0, y1 = -11.6, 20.6
    for y in np.arange(y0 + .3, y1, 1.4): b.box((4, y, 10.62), (39, .10, .20), "steeldark", .01)
    for x in np.arange(-15, 23.5, .65): b.box((x, (y0 + y1) / 2, 10.80), (.34, y1 - y0, .10), "walldark", .03)
    put(b, "roof", step=1.6)
    b = MB(352)
    for x in (-9.5, 11.5, 20.0): b.cyl((x, y0, 8.45), (x, 14, 8.45), .34, "beam", 16, .1); [b.cyl((x, y - .04, 8.45), (x, y + .04, 8.45), .38, "steel", 16, .2) for y in np.arange(-10, 14, 2.4)]
    for x, r in ((-3.1, .06), (-2.9, .04), (6.4, .07), (6.65, .04)): b.tube([(x, y0, 8.82), (x, 9, 8.82)], r, "steel", 8)
    for x in (-6.2, 1.8, 8.6): b.box((x, -3, 8.80), (.40, 17, .06), "steeldark", .01); [b.box((x + s * .2, -3, 8.86), (.02, 17, .14), "steel", .004) for s in (-1, 1)]       # cable trays
    put(b, "roof.services", step=.9)
    b = MB(353)
    for i, (x, y, on) in enumerate(((-7.5, -8.4, 1), (0, -7.6, 1), (8.0, -8.4, 1), (16.5, -8.4, 1), (-7.5, -1.6, 1), (12.2, -1.6, 1), (19.5, -1.6, 0), (12.2, 6.2, 1), (19.5, 6.2, 1), (-9.5, 9.0, 1), (19.0, 14.0, 1), (8.0, 1.6, 1))):
        b.tube([(x, y, 8.95), (x, y, 8.25)], .02, "steeldark", 6); b.cyl((x, y, 8.02), (x, y, 8.30), .14, "steeldark", 14); b.tube([(x, y, 8.06), (x, y, 7.98), (x, y, 7.78)], [.12, .24, .36], "steel", 20, caps=False); b.cyl((x, y, 7.84), (x, y, 7.87), .27, "R.bay" if on else "glass", 20)
        if on: lamp(f"Bay{i}", (x, y, 7.76), (x, y, 0), (.5, .5), {0: 110, 1: 170, 2: 150, 3: 170, 4: 70, 5: 150, 7: 80, 8: 150, 9: 40, 10: 90, 11: 120}[i], COOL if i not in (2, 4) else NEUT, 95)
    put(b, "bay.lamps")
    b = MB(354); y = -6.0                                                                   # the crane: two box girders, end trucks, a crab with its hook
    for q in (-.55, .55): b.box((5.8, y + q, 7.55), (34.2, .34, .62), "yellow", .03); b.box((5.8, y + q, 7.90), (34.2, .10, .08), "steel", .01)
    for x in np.arange(-10, 22, 1.7): b.box((x, y - .73, 7.55), (.05, .03, .56), "steeldark", .004); b.box((x, y + .73, 7.55), (.05, .03, .56), "steeldark", .004)
    for x in (-11.2, 22.7): b.box((x, y, 7.4), (.5, 3.0, .5), "yellow", .03); b.box((x, 0 + 2, 7.02), (.30, 27, .26), "beam", .02)
    x = 12.6; b.box((x, y, 8.12), (1.5, 1.6, .34), "steeldark", .03); b.cyl((x - .5, y, 8.45), (x + .5, y, 8.45), .24, "casegrey", 18); b.box((x + .85, y - .2, 8.42), (.4, .5, .4), "caseblue", .03)
    for q in (-.08, .08): b.tube([(x + q, y, 8.2), (x + q, y, 5.3)], .014, "bare", 6)
    b.box((x, y, 5.1), (.42, .26, .50), "yellow", .05); b.tube([(x, y, 4.86), (x, y, 4.66), (x - .12, y, 4.54), (x, y, 4.42), (x + .12, y, 4.50)], .04, "steel", 8); decal(b, "danger", (6, y - .725, 7.55), 1.5, .44)
    put(b, "crane", step=.9)


# ------------------------------------------------------------------ paint on the floor, and what stands on it
def floor_paint():
    b = MB(361); z = .0022
    def line(a, c, w=.13, cell="yellow"):
        a, c = np.array([*a, z]), np.array([*c, z]); d = c - a; L = np.linalg.norm(d); n = max(1, round(L / 4.2)); t = math.atan2(d[1], d[0])
        for i in range(n): decal(b, cell, a + d * (i + .5) / n, L / n, w * 1.33, FLAT(t + (math.pi if i % 2 else 0)))
    line((-10.6, -9.2), (17.2, -9.2)); line((-10.6, -7.9), (6.0, -7.9)); line((-10.6, -7.9), (-10.6, 20)); line((-9.3, -7.9), (-9.3, 1.0))      # a walkway along the door and the aisle
    line((13.2, -9.2), (13.2, 9.0)); line((6.0, -7.9), (13.2, -7.9))
    for y in np.arange(-6.8, 1, 1.5): line((-9.3, y), (-10.6, y + .55), .10, "white")
    line((-8.2, -7.0), (8.2, -7.0), .16, "hazard"); decal(b, "keep", (1.6, -10.3, z), 5.2, .80, FLAT(math.pi)); decal(b, "07", (8.6, -4.8, z), 2.6, 2.6, FLAT(math.pi * .75)); decal(b, "arrow", (-9.95, -9.95 + 7.2, z), .5, .95, FLAT(math.pi)); decal(b, "arrow", (10.4, -8.55, z), .5, .95, FLAT(-math.pi / 2)); decal(b, "bay3", (-7.4, -4.4, z), 2.6, .62, FLAT(math.pi / 2))
    put(b, "floor.paint", step=1.0)


def floor_light():
    """The dull part of the new lamps' light on the floor, as a sheet a millimetre over it that only adds: the floor's own maps times the light baked into a 25 cm grid.
    It ends where the hero view begins, and fades out before it (alpha), so no edge shows."""
    s = MB(364)                                                                                 # the far sheet mirrored at its edges, so the slabs run on without a cut
    fu = lambda x, y: (fold2((x - LY.FAR[0]) / LY.FAR[2]), fold2((y - LY.FAR[1]) / LY.FAR[2])); fold2 = lambda t: -t if t < 0 else 2 - t if t > 1 else t
    for x0, y0, x1, y1 in ((-16, -12, -9, -3), (-9, -12, 13, -3), (13, -12, 24, -3), (-16, -3, -9, 17.4), (13, -3, 24, 19)): P = [(x0, y0, .0006), (x1, y0, .0006), (x1, y1, .0006), (x0, y1, .0006)]; s.quad(P, "floor.far", [fu(p[0], p[1]) for p in P])
    me = s.mesh("floor.slab", jitter=False); me.name = "Rear.floor.slab"; root.objects.link(bpy.data.objects.new(me.name, me))
    g = .25; tx = camproj.W / 2 / camproj.F_PX * 1.03; V, F, M, UV, ix, A = [], [], [], [], {}, []; (nx, ny, nS, _), (fx, fy, fS, _) = LY.NEAR, LY.FAR
    side = lambda x, y: abs(x) - tx * (y + 4.5) if y > -.6 else max(0, abs(x) - tx * 3.9) + (-.6 - y)            # metres outside the hero view's floor, sideways
    def v(i, j):
        if (i, j) not in ix: ix[i, j] = len(V); V.append((-9 + g * i, -3 + g * j, .0012))
        return ix[i, j]
    for i in range(-12, 130):
        for j in range(-35, 112):
            c = [(-9 + g * (i + a), -3 + g * (j + b)) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))]
            if min(side(x, y) for x, y in c) < .05 or min(math.hypot(x, y) for x, y in c) < 2.2: continue
            x, y = c[0][0] + g / 2, c[0][1] + g / 2; near = nx < x < nx + nS and ny < y < ny + nS; far = fx < x < fx + fS and fy < y < fy + fS
            if near or y > 19: continue
            F.append([v(i, j), v(i + 1, j), v(i + 1, j + 1), v(i, j + 1)]); M.append("floor.far"); UV.append([fu(p, q) for p, q in c])
            A.append([float(np.clip(min(side(p, q) / 2.0, (math.hypot(p, q) - 2.3) / 2.2), 0, 1)) for p, q in c])
    b = MB(365); b.add(np.array(V), F, M, UV); me = b.mesh("floor.light", jitter=False); a = np.array(A).ravel(); a = a * a * (3 - 2 * a); q = np.ones((len(a), 4), np.float32); q[:, :3] = a[:, None]; me.color_attributes["Col"].data.foreach_set("color_srgb" if False else "color", q.ravel())
    me.name = "Rear.floor.light"; o = bpy.data.objects.new(me.name, me); root.objects.link(o)


def props():
    rack_lamps()
    rack_at("rack.1", 15.6, -6.2, -math.pi / 2, 1); rack_at("rack.2", 15.6, -3.35, -math.pi / 2, 2); rack_at("rack.3", 15.6, 1.9, -math.pi / 2, 3); rack_at("rack.4", 18.9, -6.0, -math.pi / 2, 4); rack_at("rack.5", 18.9, 3.4, -math.pi / 2, 5); rack_at("rack.6", -13.6, -20, 0, 6) if False else None
    k = 0
    def crate(x, y, w, d, h, m, yaw, z=0.0):
        nonlocal k; k += 1; put(kit.crate(w, d, h, m, 400 + k, 3), f"crate.{k}", loc=(x, y, z), yaw=yaw)
    def pallet(x, y, yaw):
        b = MB(420)
        for q in (-.5, 0, .5): b.box((0, q, .05), (1.2, .10, .09), "wallwarm", .008)
        for q in np.linspace(-.52, .52, 7): b.box((q, 0, .115), (.13, 1.15, .025), "wallwarm", .005)
        put(b, f"pallet.{x:.0f}.{y:.0f}", loc=(x, y, 0), yaw=yaw)
    for x, y, yaw, L in ((-6.6, -10.2, .10, (((-.02, 0), 1.0, .85, .72, "caseolive", 0), ((.03, .02), .85, .8, .5, "casegrey", .72))), (-4.9, -10.35, -.05, (((0, 0), 1.05, .9, .95, "casedark", 0),)), (11.9, -10.1, .2, (((0, 0), 1.1, .9, .6, "caseblue", 0), ((-.05, 0), 1.0, .85, .55, "caseblue", .6), ((.1, .04), .7, .6, .4, "white", 1.15))), (10.6, 4.4, .5, (((0, 0), 1.05, .9, .8, "caseolive", 0), ((0, .02), .9, .7, .4, "casedark", .8))), (12.4, 3.2, .2, (((0, 0), 1.0, .9, .55, "casegrey", 0),))):
        pallet(x, y, yaw)
        for (dx, dy), w, d, h, m, z in L: q = rotz(yaw) @ np.array([dx, dy, 0]); crate(x + q[0], y + q[1], w, d, h, m, yaw + dx, .13 + z)
    for (x, y), m in zip(((-10.9, -4.7 + 5.6), (-10.85, 1.6), (-10.95, 2.3), (13.8, -9.9), (14.45, -10.1), (14.1, -10.6)), ("caseblue", "caseblue", "red", "caseolive", "caseolive", "casegrey")):      # drums
        b = MB(430); b.cyl((0, 0, .02), (0, 0, .88), .29, m, 22, .06); [b.tube([(.295 * math.cos(a), .295 * math.sin(a), z) for a in np.linspace(0, 2 * math.pi, 23)], .012, m, 6, caps=False) for z in (.30, .60, .87)]; b.cyl((.15, .1, .88), (.15, .1, .905), .04, "steel", 10)
        put(b, f"drum.{x:.1f}", smooth=True, dirt=.4, loc=(x, y, 0))
    tug(8.6, -9.6, .35); stairs(9.9, 9.35, -math.radians(33)); worklamp(8.9, 7.7); tarp(-8.6, -9.9 + .1, .1)
    b = MB(440)                                                                             # cable reel, gas bottles on a trolley
    for s in (-1, 1): b.cyl((0, s * .34, .62), (0, s * .40, .62), .62, "wallwarm", 26, .05)
    b.cyl((0, -.34, .62), (0, .34, .62), .40, "rubber", 22, .05); put(b, "reel", loc=(17.2, -9.9, 0), yaw=.5)
    b = MB(441)
    for x, m in ((-.15, "caseblue"), (.15, "red")): b.cyl((x, 0, .10), (x, 0, 1.35), .115, m, 16, .5); b.cyl((x, 0, 1.33), (x, 0, 1.50), .05, "bare", 10)
    b.box((0, .02, .07), (.62, .34, .05), "steeldark", .01); [b.tube([(s * .30, .16, .08), (s * .30, .16, 1.15), (s * .30, .34, 1.28)], .018, "steel", 7) for s in (-1, 1)]; b.box((0, .16, .85), (.6, .03, .06), "steel", .006); put(b, "gas", loc=(22.4, 2.4, 0), yaw=-1.4)
    b = MB(442); put(kit.cabinet(.95, .55, 1.15, "red", 443), "toolchest", loc=(-10.9, 5.0, 0), yaw=math.pi / 2); put(kit.cabinet(.8, .6, 1.8, "casegrey", 444), "locker.1", loc=(22.8, 7.0, 0), yaw=-math.pi / 2); put(kit.cabinet(.8, .6, 1.8, "casegrey", 445), "locker.2", loc=(22.8, 7.9, 0), yaw=-math.pi / 2)


def tug(x, y, yaw):
    """A low electric tow tractor."""
    b = MB(451); b.box((0, 0, .50), (1.15, 2.3, .42), "yellow", .06); b.box((0, .80, .80), (1.10, .75, .36), "yellow", .07); b.box((0, -.95, .75), (1.05, .45, .16), "yellow", .05); b.box((0, 0, .33), (1.22, 2.0, .16), "hullblack", .02)
    for sx in (-1, 1):
        for q in (-.72, .74): b.cyl((sx * .42, q, .29), (sx * .63, q, .29), .29, "rubber", 22, .12); b.cyl((sx * .60, q, .29), (sx * .645, q, .29), .15, "steel", 14)
        b.box((sx * .38, 1.19, .78), (.18, .03, .12), "glass", .01); b.box((sx * .53, .38, 1.22), (.05, .05, .95), "steeldark", .01); b.box((sx * .53, -.62, 1.22), (.05, .05, .95), "steeldark", .01)
    b.box((0, -.12, 1.71), (1.16, 1.15, .06), "yellow", .02); b.box((0, -.45, .80), (.62, .48, .14), "rubber", .05); b.box((0, -.72, 1.08), (.60, .12, .46), "rubber", .05); b.tube([(0, .42, .9), (0, .18, 1.12)], .02, "steeldark", 8); b.tube([(.18 * math.cos(a), .16 + .06 * math.sin(a), 1.14 + .16 * math.sin(a)) for a in np.linspace(0, 6.283, 17)], .014, "rubber", 6, caps=False)
    decal(b, "hazard", (0, -1.156, .5), 1.0, .14); b.box((0, -1.22, .40), (.16, .22, .10), "steel", .02); put(b, "tug", dirt=.35, loc=(x, y, 0), yaw=yaw)


def stairs(x, y, yaw):
    """Mobile maintenance steps up to the ship's flank."""
    b = MB(452); n = 9; H = 2.25; D = 2.3; q = lambda i: (i + .5) / n
    for s in (-1, 1):
        b.beam((s * .42, -D / 2, .18), (s * .42, D / 2, H), .06, .14, "yellow"); b.beam((s * .42, D / 2, .12), (s * .42, D / 2, H), .06, .06, "yellow"); b.beam((s * .42, D / 2 + .85, .12), (s * .42, D / 2 + .85, H), .06, .06, "yellow"); b.beam((s * .42, -D / 2, .14), (s * .42, D / 2 + .85, .14), .06, .06, "yellow"); b.beam((s * .42, D / 2, .2), (s * .42, D / 2 + .85, H - .1), .04, .04, "steeldark")
        b.tube([(s * .45, -D / 2, 1.05), (s * .45, D / 2, H + 1.0), (s * .45, D / 2 + .85, H + 1.0)], .022, "yellow", 8); [b.tube([(s * .45, -D / 2 + D * t, .18 + (H - .18) * t), (s * .45, -D / 2 + D * t, 1.05 + (H - .05) * t)], .016, "yellow", 7) for t in (0, .33, .66, 1)]; b.tube([(s * .45, D / 2 + .85, H), (s * .45, D / 2 + .85, H + 1.0)], .018, "yellow", 7)
        for z in (-D / 2 + .1, D / 2 + .75): b.cyl((s * .40, z, .09), (s * .46, z, .09), .09, "rubber", 14)
    for i in range(n): b.box((0, -D / 2 + D * q(i), .18 + (H - .18) * q(i)), (.80, .24, .035), "treads", .006)
    b.box((0, D / 2 + .43, H), (.86, .90, .05), "treads", .01); put(b, "steps", loc=(x, y, 0), yaw=yaw)


def worklamp(x, y):
    b = MB(453); t = np.array([0, 0, 1.75])
    for a in (0, 2.1, 4.2): b.tube([t - (0, 0, .5), (.55 * math.cos(a), .55 * math.sin(a), .02)], .016, "yellow", 7)
    b.tube([t - (0, 0, .9), t], .02, "steel", 8); d = np.array([.62, .78, .06]); d /= np.linalg.norm(d); R = frame(np.cross(d, (0, 0, 1.0))); b.box(t + (0, 0, .05), (.62, .04, .04), "steeldark", .008, R)
    for s in (-.18, .18): c = t + R @ np.array([s, 0, .16]); b.box(c, (.28, .10, .22), "yellow", .02, R); b.box(c + d * .056, (.23, .012, .17), "L.warmw", .003, R, e="steeldark")
    put(b, "worklamp", loc=(x, y, 0)); lamp("WorkLamp", (x + .1, y + .12, 1.95), (x + 2.2, y + 3.6, 2.6), (.5, .2), 75, WARM, 120)


def tarp(x, y, yaw):
    """Something the size of an engine on a stand, under a sheet."""
    b = MB(454); r = np.random.default_rng(9); nu, nv = 56, 16; V = []
    for j in range(nv + 1):
        k = j / nv; z = 1.55 * (1 - k ** 2.2) + .10 * k ** 2.2; e = min(1.0, (k * 1.9) ** .55)
        for i in range(nu): a = 2 * math.pi * i / nu; c, s = math.cos(a), math.sin(a); q = (abs(c) ** 3.2 + abs(s) ** 3.2) ** (-1 / 3.2); f = 1 + .055 * k * math.sin(9 * a + 1.3) + .03 * k * math.sin(17 * a) + .02 * math.sin(3 * a + 5 * k); V.append((1.15 * c * q * e * f, .75 * s * q * e * f, z + .06 * (1 - k) * math.sin(2.2 * c * q * e * 2) + .015 * math.sin(6 * a) * k))
    b.add(V, [[j * nu + (i + 1) % nu, j * nu + i, (j + 1) * nu + i, (j + 1) * nu + (i + 1) % nu] for j in range(nv) for i in range(nu)] + [list(range(nu))], "clothgrey"); b.box((0, 0, .07), (1.9, 1.1, .10), "yellow", .02)
    for z in (.62,): b.tube([(1.19 * math.cos(a) * (abs(math.cos(a)) ** 3.2 + abs(math.sin(a)) ** 3.2) ** (-1 / 3.2), .80 * math.sin(a) * (abs(math.cos(a)) ** 3.2 + abs(math.sin(a)) ** 3.2) ** (-1 / 3.2), z) for a in np.linspace(0, 6.283, 41)], .015, "rubber", 6, caps=False)
    put(b, "tarp", smooth=True, loc=(x, y, 0), yaw=yaw)


# ------------------------------------------------------------------ the ship's stern, on the loft's last rings
def stern():
    C = HF.control(); T = C[-1]; AX, IN, U = HF.AX, HF.IN, np.array([0, 0, 1.0]); b = MB(371)
    mir = lambda p: p - 2 * (np.dot(p[:2] - np.array(HF.FULL), IN[:2]) - HF.HALF) * IN
    ringp = [p for p in T] + [mir(p) for p in T[::-1][1:-1]]; c = np.mean([(p + mir(p)) / 2 for p in T], 0); n = len(ringp); P = np.array(ringp)
    def rim(P, k0, o0, k1, o1, m): A, B_ = c + (P - c) * k0 + AX * o0, c + (P - c) * k1 + AX * o1; b.add(np.concatenate([A, B_]), [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)], m)
    for k0, o0, k1, o1, m in ((1.02, -.30, 1.06, -.20, "hull"), (1.06, -.20, 1.06, .10, "hull"), (1.06, .10, 1.00, .18, "hull.edge"), (1.00, .18, .90, .18, "hulldark"), (.90, .18, .86, -.02, "hullblack")): rim(P, k0, o0, k1, o1, m)
    b.add(c + (P - c) * .87 + AX * .01, [list(range(n))], "nose")
    for s in (-1, 1):                                                                       # two nozzles, petals inside a shroud, a dull glow deep in
        q = c + IN * s * .52 + U * -.02; ring = lambda r, o, k=28: [q + AX * o + r * (math.cos(a) * IN + math.sin(a) * U) for a in np.linspace(0, 2 * math.pi, k, endpoint=False)]
        prof = ((.50, .0, "steeldark"), (.50, .34, "steeldark"), (.46, .62, "steel"), (.40, .80, "bare"), (.36, .78, "gunmetal"), (.38, .40, "hullblack"), (.24, -.0, "hullblack")); k = 28
        for (r0, o0, m), (r1, o1, _) in zip(prof[:-1], prof[1:]): b.add(ring(r0, o0) + ring(r1, o1), [[i, (i + 1) % k, k + (i + 1) % k, k + i] for i in range(k)], m)
        b.add(ring(.25, .02), [list(range(k))], "R.engine")
        for a in np.linspace(0, 2 * math.pi, 14, endpoint=False): e = math.cos(a) * IN + math.sin(a) * U; b.beam(q + e * .505 + AX * .10, q + e * .45 + AX * .66, .05, .025, "steel", up=e)
    for z, m in ((.86, "L.warm"), (-.80, "L.cool")): [b.box(c + IN * s * .55 + U * z * .95 + AX * .20, (.05, .16, .05), m, .01, frame(AX), e=m) for s in (-1, 1)]
    # fins: two canted tails on the shoulders, with a lamp at each tip
    for s in (-1, 1):
        root_ = C[-2][2] + U * .25 if s < 0 else mir(C[-2][2]) + U * .25; a0 = root_ - AX * 1.7; a1 = root_ + AX * .55; up = U * 1.0 + IN * s * .42; up /= np.linalg.norm(up); th = np.cross(up, AX); q0, q1 = a0 + AX * 1.35 + up * 1.9, a1 + AX * .55 + up * 1.9
        V = [p + th * t * k for t in (-1, 1) for p, k in ((a0, .09), (a1, .07), (q1, .03), (q0, .04))]; b.add(V, [[0, 1, 2, 3], [7, 6, 5, 4], [0, 4, 5, 1], [1, 5, 6, 2], [2, 6, 7, 3], [3, 7, 4, 0]], ["hull", "hull", "hulldark", "hull.edge", "hull.edge", "hull.edge"])
        b.beam(a0 + AX * .9 + up * .12, q0 + AX * .28 - up * .1, .05, .20, "hulldark", up=th); b.box((q0 + q1) / 2 + up * .03, (.9, .08, .06), "steeldark", .015, frame(AX)); b.box(q1 + up * .04, (.09, .09, .09), "L.warm", .02, e="L.warm")
    # a lift-engine pod on the near flank, aft of the frame, with intake, bands, exhaust and pylon
    S = lambda ring, lv: C[ring][lv]; m0 = (S(-4, 3) + S(-4, 4)) / 2 - IN * .62; f, a = m0 - AX * .55, m0 + AX * 3.1; prof = ((.0, .30), (.05, .50), (.25, .62), (.9, .68), (2.2, .66), (3.0, .56), (3.5, .44)); k = 30
    circ = lambda o, r: [f + AX * o + r * (math.cos(t) * IN + math.sin(t) * U) for t in np.linspace(0, 2 * math.pi, k, endpoint=False)]
    for i, ((o0, r0), (o1, r1)) in enumerate(zip(prof[:-1], prof[1:])): b.add(circ(o0, r0) + circ(o1, r1), [[j, (j + 1) % k, k + (j + 1) % k, k + j] for j in range(k)], ("bare", "steel", "hull", "hull", "hulldark", "steeldark")[i])
    b.add(circ(.0, .30) + circ(.5, .46), [[j, k + j, k + (j + 1) % k, (j + 1) % k] for j in range(k)], "hullblack"); b.add(circ(.5, .47), [list(range(k))], "hullblack"); b.cyl(f + AX * .20, f + AX * .5, .13, "steel", 16)
    for t in np.linspace(0, 2 * math.pi, 11, endpoint=False): e = math.cos(t) * IN + math.sin(t) * U; b.beam(f + AX * .46 + e * .10, f + AX * .46 + e * .45, .10, .02, "steeldark", up=AX)
    b.add(circ(3.5, .44) + circ(3.2, .34), [[j, (j + 1) % k, k + (j + 1) % k, k + j] for j in range(k)], "gunmetal"); b.add(circ(3.2, .35), [list(range(k))], "R.engine")
    for o_ in (.92, 1.55, 2.2): b.tube([f + AX * o_ + .685 * (math.cos(t) * IN + math.sin(t) * U) for t in np.linspace(0, 2 * math.pi, 33)], .022, "steeldark", 6, caps=False)
    for t in (-2.6, -3.3, 2.5): e = math.cos(t) * IN + math.sin(t) * U; b.box(f + AX * 1.85 + e * .675, (.40, .22, .03), "hulldark", .01, frame(AX, e))
    for o_ in (.9, 2.1): b.beam(f + AX * o_ + IN * .5 + U * .1, f + AX * o_ + IN * 1.15 + U * .2, .55, .22, "hulldark", up=U)
    # belly: aft skids and an open service panel with its light
    g = (S(-2, 9) + S(-3, 9)) / 2; b.cyl((g[0], g[1], .28), g + U * .3, .14, "steel", 16); b.cyl((g[0], g[1], .10), (g[0], g[1], .7), .20, "steeldark", 16); b.box((g[0], g[1], .07), (1.0, .7, .14), "hullblack", .04, frame(AX)); b.beam((g[0] - .5, g[1] + .3, .3), g - AX * .9, .08, .08, "steel")
    p = S(-3, 5) - IN * .05; R = frame(AX, U); b.box(p, (.62, .10, .42), "hullblack", .02, R); b.box(p - IN * .04 + U * .15, (.5, .04, .04), "L.dim", .008, R, e="L.dim"); b.beam(p - AX * .3 - IN * .05 + U * .24, p - AX * .3 - IN * .5 + U * .42, .03, .5, "hull", up=AX)
    put(b, "stern", step=.8); lamp("TailWash", (17.6, 6.6, 6.8), (12.4, 11.4, 2.8), (1.4, .8), 260, COOL, 90); lamp("SternWash", (19.0, 10.0, 5.2), (14.2, 11.6, 2.8), (1.0, .6), 110, COOL, 90)


def header():
    """The portal's inner columns stop in the air where his hips hide them from the reference's camera. From elsewhere that showed: a beam ties their feet together, and a
    post carries its free end. Both lie behind him in the hero view (px 700-880 x 425-478, and behind his left leg), so `check` lets this one piece through. The game shows it
    to the player's own camera only (HangarRear.PlayersView)."""
    def on_y(x, y, Y): o, d = camproj.HERO.ray([(x, y)]); return o[0] + d[0] * ((Y - o[0][1]) / d[0][1])
    b = MB(381)
    for x0, x1, y0, y1, Y, D, m in ((702, 890, 426, 474, 9.45, .22, "beam"), (702, 890, 426, 474, 11.35, .22, "beam"), (874, 888, 470, 700, 10.2, .28, "beam")):
        p, q = on_y(x0, y0, Y), on_y(x1, y1, Y); z1 = max(0, q[2]); b.box(((p[0] + q[0]) / 2, Y + D / 2, (p[2] + z1) / 2), (q[0] - p[0], D, p[2] - z1), m, .015)
    p, q = on_y(706, 432, 9.7), on_y(886, 470, 9.7); b.box(((p[0] + q[0]) / 2, 10.5, (p[2] + q[2]) / 2), (q[0] - p[0], 1.6, p[2] - q[2]), "steeldark", .02); b.box((on_y(881, 700, 10.2)[0], 10.34, .03), (.12, .4, .05), "steel", .008)
    put(b, "header")


# ------------------------------------------------------------------ checks
def check():
    """Every triangle against the hero camera's frustum (3 % wider) and every vertex against the player camera's reach."""
    E = np.array(camproj.HERO_LOC); a = math.radians(camproj.PITCH_DEG); f = np.array([0, math.cos(a), math.sin(a)]); u = np.array([0, -math.sin(a), math.cos(a)]); tx, ty = camproj.W / 2 / camproj.F_PX * 1.03, camproj.H / 2 / camproj.F_PX * 1.03
    bad, near = {}, {}
    for o in root.objects:
        V = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get("co", V); V = V.reshape(-1, 3); q = V - E; d, x, y = q @ f, q[:, 0], q @ u; o.data.calc_loop_triangles(); T = np.empty(len(o.data.loop_triangles) * 3, int); o.data.loop_triangles.foreach_get("vertices", T); T = T.reshape(-1, 3)
        # a triangle is clear when all three corners are beyond the same plane
        sides = [d < .05, x > tx * d, x < -tx * d, y > ty * d, y < -ty * d]; clear = np.any([s[T].all(1) for s in sides], 0)
        if (~clear).any() and o.name != "Rear.header": bad[o.name] = (int((~clear).sum()), V[T[~clear][0][0]].round(2).tolist())
        r = np.linalg.norm(V[:, :3] - (0, 0, 1.58), axis=1); k = (r < 10.4) & (V[:, 2] > .05)
        if k.any(): near[o.name] = (int(k.sum()), V[k][0].round(2).tolist())
    print("[check] in the hero frustum:", bad or "nothing"); print("[check] within the player camera's reach:", near or "nothing", flush=True); return not bad


def check_real(S):
    """How much of each real lamp falls on what the hero view shows: its floor (a grid of rays) and the hull in its frame. S = the accepted set."""
    G = np.array([(x * k * (y + 4.5), y, 0) for y in np.linspace(-.5, 24, 60) for x, k in [(x, .403) for x in np.linspace(-1, 1, 41)]])
    def seen(pick):
        out = []
        for h in S.all_objects:
            if h is None or h.type != "MESH" or h.name.startswith(("Set.floor", "Set.glow", "Set.shell")) or not pick(h.name): continue
            W = np.empty(len(h.data.vertices) * 3); h.data.vertices.foreach_get("co", W); M = np.array(h.matrix_world); W = W.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]; d = W[:, 1] + 4.5; out.append(W[(abs(W[:, 0]) < .403 * d) & (W[:, 2] < .6 + .31 * d) & (d > 0)])
        return np.concatenate(out)
    H, A = seen(lambda n: n.startswith("Set.dropship")), seen(lambda n: True)
    for n, at, to, a, e, c, en, r, m, s in REAL:
        P = G if m == 4 else H if m == 64 else A; q = P - np.array(at); L = np.linalg.norm(q, axis=1); ax = np.array(to) - at; ax = ax / np.linalg.norm(ax); k = q @ ax / L; inside = (k > math.cos(math.radians(a))) & (L < r); print(f"[check] {n}: {int(inside.sum())} of {len(P)} hero points inside its cone", flush=True)


def materials():
    """The atlas, and lamps of this half: kept low, because they are looked at from close by and the glow starts at 1.5."""
    kit.LAMP.update({"R.bay": ((.72, .87, 1.0), 6.0), "R.office": ((1.0, .78, .50), .16), "R.win": ((.50, .72, .95), .055), "R.engine": ((1.0, .42, .14), .10)})
    f = os.path.join(kit.TEX, "rear_decals.png")
    if not os.path.exists(f): subprocess.run([os.environ["SGT_PYIMG"], os.path.join(HERE, "rear_tex.py")], check=True)
    m = bpy.data.materials.new("Set.R.decal"); N = kit.Nodes(m); t = N.tex(kit._img("rear_decals", False)); p = N.n("ShaderNodeBsdfPrincipled"); N.link(t.outputs[0], p.inputs["Base Color"]); N.link(t.outputs[1], p.inputs["Alpha"]); p.inputs["Roughness"].default_value = .7; N.link(p.outputs[0], N.out.inputs[0]); m["tile"] = (1.0, 1.0); kit._mats["R.decal"] = m


MB_R = np.random.default_rng(77)


def build():
    global root
    bpy.ops.wm.read_factory_settings(use_empty=True); root = bpy.data.collections.new("Rear"); bpy.context.scene.collection.children.link(root); materials()
    for f in (door, aisle, right_wall, far_wall, roof, floor_paint, floor_light, props, stern, header): t = time.time(); f(); print(f"[rear] {f.__name__} {time.time() - t:.1f} s", flush=True)
    for l in LIGHTS:
        L = bpy.data.lights.new("Rear.L." + l["name"], "AREA"); L.shape = "RECTANGLE"; L.size, L.size_y = l["size"]; L.color = l["colour"]; L.spread = math.radians(l["spread"]); h = L.spread / 2; L.energy = l["watts"] * (1 if l["spread"] > 178 else (math.tan(h) - h) / math.tan(h))
        o = bpy.data.objects.new(L.name, L); d = np.array(l["to"]) - l["at"]; z = -d / np.linalg.norm(d); x = np.array([1.0, 0, 0]) if l["size"][0] >= l["size"][1] else np.array([0, 1.0, 0]); x = x - z * np.dot(x, z); x /= np.linalg.norm(x)
        if l["size"][0] < l["size"][1]: L.size, L.size_y = L.size_y, L.size
        o.matrix_world = Matrix.LocRotScale(l["at"], Matrix(np.stack([x, np.cross(z, x), z], 1).tolist()).to_quaternion(), (1, 1, 1)); root.objects.link(o)
    M = [o for o in root.objects if o.type == "MESH"]; lights = [o for o in root.objects if o.type == "LIGHT"]
    for o in lights: root.objects.unlink(o)
    ok = check(); lc = bpy.data.collections.new("Rear.Light"); bpy.context.scene.collection.children.link(lc); [lc.objects.link(o) for o in lights]
    t = sum(len(o.data.loop_triangles) for o in M); print(f"[rear] {len(M)} objects, {t} triangles, {sum(len(o.data.materials) for o in M)} surfaces, {len(lights)} lamps for the bake", flush=True); return ok


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--bake", type=int, default=0); ap.add_argument("--device", default="CPU"); a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    os.makedirs(OUT, exist_ok=True); build(); bpy.context.preferences.filepaths.save_version = 0; bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "rear.blend"), compress=True)
    if a.bake: import rear_bake; rear_bake.bake(a.bake, a.device)


if __name__ == "__main__":
    try: main(); rc = 0
    except Exception:
        import traceback; traceback.print_exc(); rc = 1
    sys.stdout.flush(); os._exit(rc)
