"""Shared by build_hangar.py (Blender) and textures.py (plain Python): the paints, the floor's slab layout, pixel-to-world on the floor."""
import os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SCR = os.path.dirname(HERE)
if SCR not in sys.path: sys.path.insert(0, SCR)
from eval import camproj
CAM = camproj.HERO


def fl(x, y, z=0.0):
    return CAM.floor_point([(x, y)], z)[0]


# name: linear albedo, roughness, metallic, grime 0..1, wear 0..1, tile m (or (u, v)), style, texture px
PAINT = {
    "caseblue":  ((.046, .058, .070), .52, 0, .55, .42, 1.2, "case", 1024),
    "casedark":  ((.021, .025, .030), .54, 0, .45, .36, 1.2, "case", 1024),
    "casegrey":  ((.062, .058, .050), .58, 0, .65, .42, 1.2, "case", 1024),
    "caseolive": ((.034, .034, .025), .55, 0, .60, .55, 1.2, "case", 1024),
    "red":       ((.105, .015, .013), .45, 0, .60, .70, .9, "case", 512),
    "yellow":    ((.230, .140, .036), .50, 0, .60, .60, .9, "case", 512),
    "white":     ((.300, .305, .300), .60, 0, .75, .50, 1.2, "case", 512),
    "steel":     ((.085, .094, .108), .42, .5, .65, .55, 1.4, "steel", 1024),
    "steeldark": ((.022, .025, .030), .45, .3, .60, .40, 1.8, "steel", 1024),
    "beam":      ((.044, .050, .060), .50, .2, .70, .45, 2.4, "steel", 1024),
    "wall":      ((.080, .085, .090), .72, 0, .75, .15, 4.0, "wall", 1024),
    "wallwarm":  ((.200, .185, .165), .75, 0, .75, .15, 4.0, "wall", 1024),
    "walldark":  ((.016, .019, .023), .65, 0, .65, .20, 3.6, "wall", 1024),
    "hullblack": ((.008, .009, .010), .45, 0, .40, .35, 1.6, "steel", 512),
    "grip":      ((.110, .118, .160), .40, .35, .60, .50, .8, "steel", 512),
    "treads":    ((.052, .056, .070), .48, .25, .60, .55, .8, "steel", 512),
    "bare":      ((.270, .280, .300), .36, .9, .60, .25, 1.0, "steel", 512),
    "rubber":    ((.011, .011, .012), .70, 0, .35, 0, .8, "cloth", 512),
    "cloth":     ((.040, .036, .028), .92, 0, .45, 0, .6, "cloth", 512),
    "clothgrey": ((.040, .044, .050), .92, 0, .45, 0, .6, "cloth", 512),
    "clothdark": ((.014, .015, .017), .92, 0, .40, 0, .6, "cloth", 512),
    "gold":      ((.058, .043, .024), .33, .10, .60, .45, .7, "case", 512),
    "helm":      ((.012, .012, .012), .34, .10, .55, .50, .7, "case", 512),
    "gunmetal":  ((.015, .015, .017), .38, .5, .45, .55, .6, "steel", 512),
}
# the dropship's skin is one 8 x 4 m sheet (X, Z) shared by three tones: a base-colour factor on the same maps
HULL_TILE = (8.0, 4.0)
HULL = {"hull": (1.0, 1.0, 1.0), "hulldark": (.42, .45, .50), "nose": (.17, .19, .22)}
EDGED = {k for k, v in PAINT.items() if v[4] > 0} | set(HULL)

# ------------------------------------------------------------------ floor: irregular slabs between long joints (reference pixels)
LONG = [   # joints that cross the whole bay, near to far; kind: edge = steel lips, joint = plain, hair = slabs butted together, a broken line only in the floor's texture
    ([(-60, 838), (187, 857), (350, 865), (640, 858), (900, 852), (1125, 848), (1500, 893), (1900, 938)], "hair"),
    ([(-60, 799), (420, 801), (650, 799), (792, 803), (1230, 808), (1672, 814), (1900, 817)], "edge"),
    ([(-60, 780), (300, 777), (632, 770), (840, 777), (1672, 772), (1900, 772)], "joint"),
    ([(-60, 751), (560, 748), (985, 748), (1672, 744), (1900, 744)], "edge"),
    ([(-60, 727), (640, 727), (1000, 724), (1672, 721), (1900, 721)], "edge"),
    ([(-60, 707), (900, 706), (1900, 705)], "joint")]
CROSS = [  # (points, kind)
    ([(-60, 860), (25, 852), (600, 805)], "edge"), ([(187, 857), (350, 865)], "edge"),
    ([(300, 962), (408, 938), (633, 903)], "edge"), ([(633, 903), (900, 868), (1125, 848)], "hair"),
    ([(1125, 848), (1283, 812)], "grate"), ([(1283, 812), (1442, 790), (1550, 772)], "edge"), ([(1550, 772), (1640, 745)], "joint"),
    ([(600, 804), (888, 779)], "joint"), ([(980, 748), (1130, 723)], "edge"), ([(1130, 723), (1240, 706)], "joint"),
    ([(690, 774), (800, 748)], "joint"), ([(1330, 758), (1672, 757)], "edge"), ([(1210, 775), (1330, 758)], "joint"), ([(420, 779), (560, 749)], "joint"),
    ([(1420, 744), (1500, 722)], "joint"), ([(700, 748), (760, 726)], "joint")]
SEAMS = LONG + CROSS
NEAR = (-2.4, -1.7, 5.0, 3072)      # x0, y0, side, px: the slab he stands on and around, 1.6 mm a pixel
FAR = (-9.0, -3.0, 22.0, 4096)      # everything else the camera sees, 5.4 mm a pixel


def seams_world():
    """All joints as world polylines; the long ones run on to the walls, and plain joints close the slabs the camera does not see."""
    out = []
    for i, (pts, k) in enumerate(SEAMS):
        s = np.array([fl(*p)[:2] for p in pts])
        if i < len(LONG): s = np.concatenate([[(-15.0, s[0, 1])], s, [(23.0, s[-1, 1])]])
        out.append((s, k))
    for a, b in (((-15, -2.6), (23, -2.6)), ((-15, -5.0), (23, -5.0)), ((-15, -8.4), (23, -8.4)), ((-15, 15.2), (23, 15.2)), ((-5.6, -12), (-5.1, 15.2)), ((-3.3, -5), (-3.3, 1.9)), ((3.9, -8.4), (3.3, 1.3)), ((5.8, -5), (6.6, 12)), ((9.6, -8.4), (9.1, 15.2)), ((.6, -8.4), (.6, -2.6)), ((-1.7, -5.0), (-1.7, -2.6)), ((14, -12), (13.4, 15.2)), ((1.6, 9.9), (1.9, 15.2)), ((-2.5, 9.9), (-2.4, 15.2))):
        out.append((np.array([a, b], float), "joint"))
    return out
