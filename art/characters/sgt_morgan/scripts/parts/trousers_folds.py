"""The trousers' folds, authored one by one (round 15, 2026-12-22; trousers.md section 12): curved ridges with a cloth
profile laid on the cut's smooth shell, traced from the drawing's lower legs and thighs. No Blender import at the top;
arrays in mm, rest frame.

A fold is a line on one leg's shell, given as points (theta, z, height): theta in degrees round the leg's bone axis
(trousers.leg_angles: 0 = front, +90 = outward, -90 = medial, running on past 180 round the back), z the rest height, and
the fold's height there (0 at the ends, so every fold starts and dies out). Its cross-section is a ROLL by default: a long
slope above (`up`), a crisp rounded crest, a short steep underside (`dn`), and a dug shadow line under it (`dig`), with the
crest pushed down along the cloth by `droop` x its height, so a deep fold hangs over the next one. up = dn, dig = 0,
droop = 0 is a plain drag fold; a negative height a valley.

The lines' front parts were traced on ref/reference_full.png and carried to the rest shell through the hero camera and the
posed legs (scratch tool, trousers.md section 12); the backs, which the drawing does not show, continue them.
"""
import numpy as np

ROLL = {"up": 19.0, "dn": 5.5, "dig": 0.85, "droop": 0.6, "round": 0.25}
SAG = {"up": 17.0, "dn": 9.0, "dig": 0.35, "droop": 0.35, "round": 0.2}
DRAG = {"up": 9.0, "dn": 7.0, "dig": 0.25, "droop": 0.0, "round": 0.0}
NIP = {"up": 7.0, "dn": 4.0, "dig": 0.55, "droop": 0.25, "round": 0.0}         # a small hard crease
SWELL = {"up": 26.0, "dn": 24.0, "dig": 0.0, "droop": 0.0, "round": 1.0}      # fullness, no crease of its own

# (leg, style, overrides, [(theta, z, height), ...])
FOLDS = [
    # ---- right leg over the boot. Drawn outline: a notch at y 765, then ONE loose bulge down to y 799 on the inside, broken by
    # a black diagonal; on the outside two small bulges. Few folds, hard breaks, clean planes between them (round 18).
    ("R", SWELL, {}, [(-34, 198, 0), (-64, 197, 8), (-104, 193, 12), (-150, 190, 10), (-205, 192, 7), (-262, 194, 0)]),
    ("R", ROLL, {"up": 26.0}, [(0, 272, 0), (-12, 279, 7), (-24, 287, 13), (-43, 295, 16), (-79, 296, 15), (-112, 288, 13), (-138, 274, 11),
                               (-170, 254, 9), (-204, 236, 0)]),
    ("R", ROLL, {"up": 18.0}, [(168, 246, 0), (138, 268, 8), (105, 275, 12), (75, 270, 13), (56, 268, 15), (40, 273, 13), (27, 273, 6), (16, 268, 0)]),
    ("R", DRAG, {"up": 11.0, "dn": 6.0, "dig": 0.5}, [(-6, 272, 0), (-24, 262, 9), (-46, 246, 12), (-74, 232, 9), (-106, 222, 0)]),
    ("R", ROLL, {"up": 17.0}, [(112, 236, 0), (80, 227, 8), (45, 226, 13), (22, 222, 12), (-12, 220, 12), (-44, 217, 13), (-84, 208, 9), (-120, 196, 6),
                               (-150, 186, 0)]),
    ("R", SWELL, {"up": 14.0, "dn": 14.0}, [(34, 246, 0), (14, 247, 6), (-8, 247, 6), (-24, 245, 0)]),
    ("R", ROLL, {"up": 15.0}, [(-168, 226, 0), (-196, 214, 8), (-228, 206, 10), (-262, 202, 8), (-284, 206, 0)]),
    # the hem in separate lumps with splits between them
    ("R", ROLL, {"up": 13.0, "dig": 0.4}, [(-22, 186, 0), (-36, 183, 9), (-54, 174, 10), (-70, 168, 6), (-84, 170, 0)]),
    ("R", ROLL, {"up": 12.0, "dig": 0.4}, [(-76, 184, 0), (-98, 178, 6), (-128, 168, 8), (-160, 162, 5), (-190, 166, 0)]),
    ("R", ROLL, {"up": 13.0, "dig": 0.4}, [(38, 196, 0), (52, 190, 10), (74, 180, 10), (100, 172, 7), (128, 170, 0)]),
    ("R", ROLL, {"up": 12.0, "dig": 0.4}, [(-200, 178, 0), (-228, 170, 7), (-256, 166, 5), (-280, 170, 0)]),
    ("R", DRAG, {"up": 5.0, "dn": 5.0, "dig": 0.0}, [(-70, 152, -5), (-72, 170, -8), (-66, 190, -7), (-54, 206, 0)]),
    ("R", DRAG, {"up": 5.0, "dn": 5.0, "dig": 0.0}, [(92, 150, -4), (96, 170, -7), (90, 188, 0)]),
    ("R", DRAG, {"up": 7.0, "dn": 5.0}, [(-60, 214, 0), (-72, 196, 7), (-92, 184, 7), (-116, 180, 0)]),
    # creases across the rolls
    ("R", DRAG, {"up": 7.0, "dn": 5.0}, [(-60, 226, 0), (-70, 246, 8), (-90, 266, 8), (-104, 284, 0)]),
    ("R", DRAG, {"up": 7.0, "dn": 5.0}, [(56, 228, 0), (66, 244, 7), (86, 262, 0)]),
    # the shin: fullness under the knee, three long pulls from the knee's inside, hard creases where they meet the first roll
    ("R", SWELL, {"up": 58.0, "dn": 62.0}, [(-22, 414, 0), (-58, 406, 6), (-96, 400, 10), (-140, 396, 9), (-178, 398, 0)]),
    ("R", DRAG, {"up": 15.0, "dn": 9.0}, [(-92, 424, 0), (-100, 382, 9), (-112, 338, 11), (-132, 302, 0)]),
    ("R", DRAG, {"up": 13.0, "dn": 7.0}, [(-26, 372, 0), (-48, 346, 7), (-76, 324, 9), (-108, 310, 0)]),
    ("R", DRAG, {"up": 12.0, "dn": 7.0}, [(-58, 434, 0), (-66, 396, 7), (-68, 356, 6), (-60, 326, 0)]),
    ("R", DRAG, {"up": 8.0, "dn": 5.0}, [(-30, 330, 0), (-50, 318, 6), (-78, 314, 7), (-100, 318, 0)]),
    ("R", DRAG, {"up": 9.0, "dn": 6.0}, [(-88, 356, 0), (-106, 346, 6), (-124, 330, 7), (-140, 308, 0)]),
    ("R", DRAG, {"up": 15.0, "dn": 9.0}, [(120, 360, 0), (142, 330, 7), (168, 300, 8), (196, 276, 0)]),

    # ---- left leg over the boot. Drawn: inside two bulges with a notch at y 791, outside nearly one, y 768 to 801
    ("L", SWELL, {}, [(34, 198, 0), (62, 196, 9), (100, 192, 12), (146, 190, 9), (196, 192, 0)]),
    ("L", ROLL, {"up": 26.0}, [(-188, 268, 0), (-160, 285, 9), (-122, 300, 13), (-95, 302, 14), (-72, 298, 15), (-34, 288, 15), (-14, 278, 9), (0, 268, 0)]),
    ("L", ROLL, {"up": 13.0, "dig": 0.4}, [(-124, 258, 0), (-84, 254, 8), (-45, 248, 11), (-20, 246, 6), (-6, 258, 0)]),
    ("L", ROLL, {"up": 19.0}, [(16, 275, 0), (30, 271, 10), (45, 262, 16), (61, 253, 14), (80, 244, 10), (102, 236, 5), (122, 236, 0)]),
    ("L", ROLL, {"up": 24.0}, [(56, 306, 0), (74, 304, 8), (96, 302, 12), (128, 292, 11), (160, 276, 10), (190, 254, 6), (214, 238, 0)]),
    ("L", ROLL, {"up": 18.0}, [(-196, 226, 0), (-164, 226, 8), (-130, 227, 13), (-89, 224, 16), (-53, 219, 14), (-20, 216, 11), (-3, 212, 9), (14, 216, 10),
                               (38, 222, 12), (60, 225, 11), (82, 220, 8), (112, 208, 5), (140, 198, 0)]),
    ("L", ROLL, {"up": 15.0}, [(124, 238, 0), (150, 226, 7), (182, 212, 10), (214, 203, 9), (240, 202, 0)]),
    ("L", DRAG, {"up": 10.0, "dn": 6.0, "dig": 0.5}, [(24, 208, 0), (40, 200, 10), (62, 188, 13), (84, 178, 9), (104, 176, 0)]),
    ("L", ROLL, {"up": 12.0, "dig": 0.4}, [(-128, 178, 0), (-104, 178, 6), (-80, 176, 11), (-60, 172, 11), (-42, 178, 7), (-30, 188, 0)]),
    ("L", ROLL, {"up": 12.0, "dig": 0.4}, [(84, 184, 0), (106, 174, 7), (134, 166, 7), (164, 164, 0)]),
    ("L", ROLL, {"up": 12.0, "dig": 0.4}, [(152, 180, 0), (178, 172, 7), (204, 168, 6), (232, 172, 0)]),
    ("L", DRAG, {"up": 5.0, "dn": 5.0, "dig": 0.0}, [(-100, 150, -4), (-98, 170, -7), (-90, 188, -5), (-84, 202, 0)]),
    ("L", DRAG, {"up": 5.0, "dn": 5.0, "dig": 0.0}, [(96, 150, -5), (92, 168, -8), (80, 184, 0)]),
    ("L", SWELL, {"up": 14.0, "dn": 14.0}, [(-24, 240, 0), (-6, 240, 6), (14, 240, 6), (28, 240, 0)]),
    ("L", DRAG, {"up": 7.0, "dn": 5.0}, [(64, 228, 0), (74, 240, 7), (92, 258, 8), (104, 284, 0)]),
    ("L", DRAG, {"up": 7.0, "dn": 5.0}, [(-58, 228, 0), (-70, 242, 7), (-90, 264, 8), (-102, 286, 0)]),
    # the shin
    ("L", SWELL, {"up": 58.0, "dn": 55.0}, [(-30, 410, 0), (-66, 404, 5), (-104, 398, 7), (-150, 396, 6), (-184, 398, 0)]),
    ("L", DRAG, {"up": 14.0, "dn": 9.0}, [(-58, 428, 0), (-62, 388, 8), (-68, 350, 10), (-86, 314, 0)]),
    ("L", DRAG, {"up": 13.0, "dn": 8.0}, [(40, 396, 0), (48, 358, 10), (54, 318, 10), (46, 284, 0)]),
    ("L", DRAG, {"up": 11.0, "dn": 6.0}, [(-20, 352, 0), (-40, 336, 7), (-66, 322, 8), (-94, 318, 0)]),
    ("L", DRAG, {"up": 9.0, "dn": 6.0}, [(-96, 384, 0), (-88, 352, 6), (-94, 326, 7), (-108, 308, 0)]),
    ("L", DRAG, {"up": 8.0, "dn": 5.0}, [(34, 334, 0), (46, 308, 7), (62, 288, 8), (86, 276, 0)]),
    ("L", DRAG, {"up": 14.0, "dn": 9.0}, [(-112, 372, 0), (-136, 344, 7), (-164, 316, 8), (-190, 292, 0)]),

    # ---- behind the knees: the cloth's slack in two or three soft folds across the hollow, unlike on the two legs
    ("R", SAG, {"up": 17.0, "dn": 12.0}, [(-100, 524, 0), (-135, 508, 13), (-175, 498, 18), (-215, 508, 12), (-244, 520, 0)]),
    ("R", SAG, {"up": 14.0, "dn": 10.0}, [(-112, 474, 0), (-150, 460, 13), (-188, 454, 14), (-228, 466, 0)]),
    ("R", SAG, {"up": 17.0, "dn": 13.0}, [(-126, 562, 0), (-165, 546, 12), (-205, 548, 13), (-240, 564, 0)]),
    ("R", SAG, {"up": 17.0, "dn": 13.0}, [(-128, 426, 0), (-168, 406, 10), (-206, 384, 12), (-236, 354, 0)]),
    ("L", SAG, {"up": 18.0, "dn": 12.0}, [(104, 532, 0), (140, 514, 13), (178, 502, 18), (214, 510, 13), (248, 528, 0)]),
    ("L", SAG, {"up": 14.0, "dn": 10.0}, [(126, 482, 0), (165, 464, 14), (200, 460, 14), (238, 476, 0)]),
    ("L", SAG, {"up": 17.0, "dn": 13.0}, [(122, 438, 0), (150, 412, 10), (182, 388, 12), (216, 370, 0)]),

    # ---- the bands over the pads: close-fitting, small hard creases running in to the inside of the knee (round 19)
    ("R", NIP, {}, [(-20, 674, 0), (-36, 658, 5), (-54, 642, 7), (-76, 630, 0)]),
    ("R", NIP, {}, [(-42, 684, 0), (-58, 664, 6), (-80, 646, 9), (-106, 638, 0)]),
    ("R", NIP, {}, [(-30, 640, 0), (-50, 624, 7), (-74, 606, 9), (-98, 594, 0)]),
    ("R", NIP, {}, [(-58, 606, 0), (-78, 590, 8), (-98, 576, 9), (-120, 570, 0)]),
    ("R", NIP, {}, [(-84, 622, 0), (-102, 607, 9), (-124, 598, 8), (-148, 600, 0)]),
    ("R", NIP, {}, [(30, 662, 0), (19, 641, 4), (23, 618, 0)]),
    ("R", NIP, {}, [(50, 678, 0), (62, 653, 5), (80, 637, 6), (104, 630, 0)]),
    ("L", NIP, {}, [(-28, 637, 0), (-46, 622, 6), (-66, 608, 8), (-90, 601, 0)]),
    ("L", NIP, {}, [(-50, 613, 0), (-70, 596, 8), (-90, 582, 9), (-112, 574, 0)]),
    ("L", NIP, {}, [(-72, 628, 0), (-92, 611, 8), (-114, 600, 0)]),
    ("L", NIP, {}, [(17, 639, 0), (30, 624, 7), (46, 606, 9), (65, 594, 0)]),
    ("L", NIP, {}, [(34, 641, 0), (48, 626, 8), (66, 612, 9), (90, 604, 0)]),
    ("L", NIP, {}, [(60, 599, 0), (78, 588, 8), (98, 582, 7), (120, 584, 0)]),
    ("L", NIP, {}, [(1, 632, 0), (-6, 613, 4), (-17, 598, 0)]),

    # ---- between and over the straps, and the thighs' long pulls from the crotch toward the hip and the knee
    ("R", ROLL, {"up": 14.0, "dn": 6.0}, [(-4, 756, 0), (-30, 752, 7), (-58, 760, 11), (-90, 764, 10), (-126, 756, 0)]),
    ("R", DRAG, {"up": 9.0, "dn": 6.0}, [(24, 738, 0), (6, 748, 7), (-18, 760, 8), (-40, 770, 0)]),
    ("R", ROLL, {"up": 18.0, "dn": 7.0}, [(-16, 812, 0), (-40, 814, 10), (-62, 824, 14), (-82, 834, 12), (-100, 842, 0)]),
    ("R", DRAG, {"up": 15.0, "dn": 8.0}, [(8, 846, 0), (-18, 846, 10), (-40, 842, 13), (-62, 844, 9), (-80, 852, 0)]),
    ("R", DRAG, {"up": 11.0, "dn": 7.0}, [(36, 832, 0), (18, 842, 7), (-4, 862, 9), (-28, 876, 8), (-50, 880, 0)]),
    ("R", DRAG, {"up": 10.0, "dn": 6.0}, [(32, 868, 0), (12, 874, 7), (-10, 882, 8), (-34, 886, 0)]),
    ("L", DRAG, {"up": 14.0, "dn": 8.0}, [(-90, 812, 0), (-78, 778, 9), (-66, 740, 12), (-62, 698, 0)]),
    ("L", ROLL, {"up": 18.0, "dn": 7.0}, [(-102, 838, 0), (-84, 818, 11), (-66, 794, 13), (-44, 768, 9), (-22, 748, 0)]),
    ("L", DRAG, {"up": 12.0, "dn": 7.0}, [(-92, 852, 0), (-72, 838, 9), (-46, 816, 11), (-12, 790, 0)]),
    ("L", DRAG, {"up": 11.0, "dn": 7.0}, [(-84, 870, 0), (-60, 862, 8), (-32, 848, 9), (0, 836, 0)]),
    ("L", DRAG, {"up": 9.0, "dn": 6.0}, [(-100, 760, 0), (-86, 734, 8), (-70, 712, 8), (-50, 694, 0)]),
    ("L", DRAG, {"up": 9.0, "dn": 6.0}, [(-40, 742, 0), (-20, 724, 7), (4, 714, 7), (28, 712, 0)]),
    # ---- the front of the hips ("F": x and z in mm)
    ("F", DRAG, {"up": 12.0, "dn": 7.0}, [(-6, 872, 0), (-30, 884, 10), (-62, 894, 13), (-100, 896, 9), (-134, 890, 0)]),
    ("F", DRAG, {"up": 11.0, "dn": 6.0}, [(-10, 886, 0), (-30, 908, 9), (-60, 928, 11), (-98, 940, 7), (-130, 944, 0)]),
    ("F", DRAG, {"up": 9.0, "dn": 6.0}, [(-8, 900, 0), (-20, 928, 7), (-40, 956, 8), (-64, 980, 0)]),
    ("F", DRAG, {"up": 12.0, "dn": 7.0}, [(6, 872, 0), (30, 882, 10), (62, 888, 13), (100, 884, 9), (130, 872, 0)]),
    ("F", DRAG, {"up": 11.0, "dn": 6.0}, [(10, 886, 0), (32, 904, 9), (62, 918, 11), (102, 924, 7), (132, 922, 0)]),
    ("F", DRAG, {"up": 9.0, "dn": 6.0}, [(10, 902, 0), (24, 932, 7), (46, 960, 8), (68, 986, 0)]),
    # ---- under the seat: the slack hanging from the buttocks in long shallow smiles
    ("R", SAG, {"up": 26.0, "dn": 15.0}, [(-104, 830, 0), (-136, 806, 10), (-172, 798, 14), (-208, 810, 10), (-240, 840, 0)]),
    ("R", SAG, {"up": 20.0, "dn": 14.0}, [(-118, 780, 0), (-150, 756, 9), (-184, 748, 11), (-218, 756, 0)]),
    ("R", SAG, {"up": 18.0, "dn": 14.0}, [(-122, 696, 0), (-160, 672, 8), (-196, 664, 9), (-230, 674, 0)]),
    ("L", SAG, {"up": 26.0, "dn": 15.0}, [(-100, 836, 0), (-134, 812, 10), (-170, 800, 14), (-206, 806, 10), (-242, 832, 0)]),
    ("L", SAG, {"up": 19.0, "dn": 14.0}, [(-112, 788, 0), (-146, 766, 8), (-180, 752, 11), (-226, 750, 0)]),
    ("L", SAG, {"up": 18.0, "dn": 14.0}, [(130, 706, 0), (166, 680, 9), (200, 668, 8), (232, 678, 0)]),
]


# The knee sleeve (dark Cordura, drawn round and under the pad): its outline as (theta, z), the lower edge the drawing's
# truncated V where the shin's cloth is bound over it (hero y 712-716), the upper under the thigh cloth's sag.
SLEEVE = {         # round 18: 12 mm lower at the V and 22 at the top, with the pads (armour round 18: 28 mm lower)
    "R": {"low": [(112, 498), (84, 462), (56, 430), (41, 391), (32, 383), (-14, 379), (-37, 400), (-67, 439), (-100, 466), (-128, 498)],
          "top": [(-128, 498), (-102, 530), (-71, 552), (-46, 570), (-20, 588), (10, 594), (40, 590), (75, 568), (102, 530), (112, 498)]},
    "L": {"low": [(-118, 485), (-95, 446), (-67, 425), (-37, 395), (-17, 368), (26, 371), (44, 389), (58, 419), (80, 460), (112, 504)],
          "top": [(112, 504), (98, 534), (66, 554), (42, 572), (20, 591), (-10, 595), (-40, 583), (-70, 564), (-100, 528), (-118, 485)]},
}
# The hem's front tab over the laces (tab15): centre and half width (deg), top and bottom (rest z), how far it stands off
TABS = {"R": {"theta": 9.0, "half": 23.0, "top": 205.0, "bottom": 160.0, "off": 9.0, "skew": 1.4, "flare": -3.0},
        "L": {"theta": 8.0, "half": 27.0, "top": 203.0, "bottom": 160.0, "off": 9.0, "skew": -1.4, "flare": -3.2}}
# Studs on the bands (theta, mm over the sleeve's upper edge)
STUDS = {"R": [(46, 9), (4, 9), (-34, 11), (38, 82)], "L": [(-38, 10), (2, 9), (40, 11), (-22, 38)]}
# Seams as (leg, points, width, height, stitch rows): the shin's front panel (drawn), the in- and outseams, the hem's tab
SEAMS = [
    ("F", [(2, 1040), (1, 1000), (-1, 950), (0, 905), (1, 880), (0, 852)], 8.0, 1.5, (-2.6, 2.6)),          # the fly and the centre seam
    ("F", [(36, 1040), (36, 985), (34, 940), (25, 908), (3, 892)], 3.0, 0.7, (0.0,)),                        # the fly's J of stitching
    ("F", [(0, 866), (-20, 860), (-42, 842), (-60, 816)], 6.0, 1.2, (-1.8, 1.8)),                            # the gusset
    ("F", [(0, 866), (20, 860), (42, 842), (60, 816)], 6.0, 1.2, (-1.8, 1.8)),
    ("R", [(38, 386), (36, 325), (36, 273), (25, 222), (26, 172)], 4.2, 0.9, (-1.2, 1.2)),
    ("R", [(-15, 379), (-14, 327), (-8, 275), (-20, 242), (-14, 206), (-10, 172)], 4.2, 0.9, (-1.2, 1.2)),
    ("L", [(-18, 368), (-13, 332), (-8, 288), (-10, 263), (-21, 230), (-18, 204), (-17, 172)], 4.2, 0.9, (-1.2, 1.2)),
    ("L", [(27, 371), (29, 337), (29, 296), (27, 260), (27, 229), (34, 204), (32, 172)], 4.2, 0.9, (-1.2, 1.2)),
    ("R", [(-92, 818), (-95, 760), (-98, 660), (-104, 560)], 5.0, 0.9, (-1.5, 1.5)),
    ("L", [(-92, 818), (-95, 760), (-98, 660), (-104, 560)], 5.0, 0.9, (-1.5, 1.5)),
    ("R", [(-128, 495), (-112, 420), (-104, 330), (-102, 250), (-100, 160)], 5.0, 0.9, (-1.5, 1.5)),
    ("L", [(-118, 485), (-108, 420), (-102, 330), (-100, 250), (-98, 160)], 5.0, 0.9, (-1.5, 1.5)),
    ("R", [(128, 700), (124, 600), (118, 480), (116, 380), (114, 280), (112, 160)], 5.0, 0.9, (-1.5, 1.5)),
    ("L", [(128, 700), (124, 600), (118, 480), (116, 380), (114, 280), (112, 160)], 5.0, 0.9, (-1.5, 1.5)),
]


def in_sleeve(leg, th, z, grow=0.0):
    """Signed-ish depth (mm, > 0 inside) of (theta, z) in the knee sleeve's outline."""
    low, top = np.array(SLEEVE[leg]["low"], float), np.array(SLEEVE[leg]["top"], float)
    lo, to = low[np.argsort(low[:, 0])], top[np.argsort(top[:, 0])]
    zl, zt = np.interp(th, lo[:, 0], lo[:, 1]), np.interp(th, to[:, 0], to[:, 1])
    d = np.minimum(z - zl, zt - z)
    return np.where((th < lo[0, 0]) | (th > lo[-1, 0]), -50.0, d) + grow


def spline(P, step=3.0, scale=None):
    """Catmull-Rom through the rows of P (theta, z, height), resampled about every `step` mm (theta x scale = mm)."""
    P = np.asarray(P, float)
    Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    k = np.array([scale or 1.3, 1.0])
    out = []
    for i in range(1, len(Q) - 2):
        a, b, c, d = Q[i - 1:i + 3]
        n = max(2, int(np.linalg.norm((c - b)[:2] * k) / step))
        t = np.arange(n)[:, None] / n
        out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    out.append(P[-1:])
    R = np.vstack(out)
    lo, hi = min(0.0, P[:, 2].min()), max(0.0, P[:, 2].max())
    R[:, 2] = np.clip(R[:, 2], lo, hi)
    return R


def polyline(P, step=3.0, scale=1.3):
    """The rows of P joined by straight runs (theta x scale = mm), the corners eased over a few mm."""
    P = np.asarray(P, float)
    L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P[:, :2], axis=0) * [scale, 1.0], axis=1))])
    t = np.linspace(0, L[-1], max(3, int(L[-1] / step)))
    return _along(np.column_stack([np.interp(t, L, P[:, i]) for i in range(P.shape[1])]), 0.9)


def crest(x, rnd=0.0):
    """The fold's cross-section by x = distance / width, 1 at 0. rnd 0: two flat flanks meeting in a narrow crest and breaking
    sharply into the cloth at their feet, as woven cloth creases (round 18; a bell curve reads as leather); rnd 1: a full
    convex roll."""
    a = np.abs(x) / 1.7
    soft = 0.09
    flank = 1.0 - (np.sqrt(a * a + soft ** 2) - soft)
    sharp = 0.5 * (flank + np.sqrt(flank ** 2 + 0.05 ** 2)) - 0.0006
    full = np.exp(-np.abs(x / 1.35) ** 2.7)
    return np.maximum(sharp, 0.0) * (1 - rnd) + full * rnd


def value_noise(P, wave, seed):
    """Smooth 3-D value noise in -1..1 at points P (mm), wavelength `wave` mm."""
    rng = np.random.default_rng(seed)
    G = rng.uniform(-1, 1, (32, 32, 32))
    Q = np.asarray(P, float) / wave + 1000.0
    I = np.floor(Q).astype(int)
    f = Q - I
    f = f * f * (3 - 2 * f)
    out = np.zeros(len(Q))
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = ((f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2]))
                out += w * G[(I[:, 0] + dx) % 32, (I[:, 1] + dy) % 32, (I[:, 2] + dz) % 32]
    return out


def crumple(V, N, z_lo=130.0):
    """The cloth's own crumple under the folds: ridged noise (creases, not lumps) of about a millimetre at two sizes, less
    at the waistband. Returns the displacement along N (mm)."""
    r = lambda w, s: 1.0 - 2.0 * np.sqrt(value_noise(V * np.array([1.0, 1.0, 1.35]), w, s) ** 2 + 0.002)   # noqa: E731
    h = 0.55 * (r(58.0, 21) - 0.5) * (0.5 + 0.5 * value_noise(V, 120.0, 22))
    return N * (h * (1.0 - 0.7 * np.clip((V[:, 2] - 1000.0) / 40.0, 0, 1)))[:, None]


def small_folds(seed=5):
    """The little creases between the big folds: short, shallow, crossing them at an angle, a few in the stack, the backs
    of the knees and the crotch. Seeded, so a rebuild repeats them."""
    rng = np.random.default_rng(seed)
    out = []
    for leg in "RL":
        for z0, z1, th0, th1, n, a0, a1 in ((172, 310, -180, 180, 26, 2.4, 5.0), (300, 440, -170, 170, 9, 2.0, 3.6),
                                            (450, 560, 110, 250, 6, 2.0, 3.6), (580, 700, -170, -50, 7, 2.0, 4.0),
                                            (690, 890, -170, 170, 24, 2.2, 4.8)):
            for _ in range(n):
                th, z, L = rng.uniform(th0, th1), rng.uniform(z0, z1), rng.uniform(28, 70)
                tilt = np.radians(rng.normal(0, 34))
                A = rng.uniform(a0, a1) * (1 if rng.random() < 0.7 else -0.8)
                w = rng.uniform(3.4, 5.2)
                bow = rng.uniform(-7, 7)
                dth, dz = np.cos(tilt) * L / 2 / 1.35, np.sin(tilt) * L / 2
                out.append((leg, DRAG, {"up": w * 1.4, "dn": w}, [(th - dth, z - dz, 0), (th, z + bow, A), (th + dth, z + dz, 0)]))
    return out


def _along(A, sigma):
    """The rows of A smoothed along the line (sigma in samples), ends held."""
    n = int(3 * sigma)
    k = np.exp(-0.5 * (np.arange(-n, n + 1) / sigma) ** 2)
    B = np.pad(np.asarray(A, float), ((n, n), (0, 0)), mode="edge")
    return np.column_stack([np.convolve(B[:, i], k / k.sum(), "valid") for i in range(B.shape[1])])


def displacement(V, N, on_shell, folds, amount=1.0):
    """The folds' displacement (mm) of the shell's vertices V with smooth normals N. on_shell(leg, theta, z) gives the
    point of the shell there and its normal (or None). Returns (D, h): the displacement and the summed fold height."""
    # the lines wander a little and their heights breathe, so no fold is a drawn curve swept evenly
    wob = value_noise(V, 46.0, 11) * 2.6 + value_noise(V, 21.0, 12) * 1.1
    gain = 1.0 + 0.16 * value_noise(V, 60.0, 13)
    D = np.zeros_like(V)
    H = np.zeros(len(V))
    for leg, style, over, pts in folds:
        st = dict(style, **over)
        S = spline(pts)
        P, Nq, A = [], [], []
        for th, z, a in S:
            r = on_shell(leg, th, z)
            if r is not None:
                P.append(r[0]); Nq.append(r[1]); A.append(a)
        if len(P) < 3:
            continue
        P, Nq, A = np.array(P), _along(np.array(Nq), 6.0), np.array(A)
        T = _along(np.gradient(P, axis=0), 4.0)
        T /= np.maximum(np.linalg.norm(T, axis=1), 1e-9)[:, None]
        U = np.cross(Nq, T)
        U /= np.maximum(np.linalg.norm(U, axis=1), 1e-9)[:, None]
        Nq /= np.maximum(np.linalg.norm(Nq, axis=1), 1e-9)[:, None]
        if U[:, 2].mean() < 0:
            U = -U
        reach = 2.6 * max(st["up"], st["dn"])
        lo, hi = P.min(0) - reach, P.max(0) + reach
        cand = np.nonzero(((V > lo) & (V < hi)).all(1))[0]
        if not len(cand):
            continue
        d2 = ((V[cand][:, None, :] - P[None]) ** 2).sum(2)
        j = d2.argmin(1)
        ok = (d2[np.arange(len(cand)), j] < reach ** 2) & ((N[cand] * Nq[j]).sum(1) > 0.0)
        cand, j = cand[ok], j[ok]
        # the foot of each vertex on the line, between the samples (nearest-sample steps scored the slopes with fine streaks)
        w = V[cand] - P[j]
        gap = np.linalg.norm(np.gradient(P, axis=0), axis=1)
        f = np.clip(np.arange(len(P))[j] + (w * T[j]).sum(1) / np.maximum(gap[j], 1e-6), 0, len(P) - 1.001)
        k = f.astype(int)
        t = (f - k)[:, None]
        mix = lambda X: X[k] * (1 - t) + X[k + 1] * t   # noqa: E731
        Pj, Uj, Nj, Aj = mix(P), mix(U), mix(Nq), mix(A[:, None])[:, 0]
        w = V[cand] - Pj
        d = (w * Uj).sum(1)
        along = np.sqrt(np.maximum((w ** 2).sum(1) - d ** 2 - ((w * Nj).sum(1)) ** 2, 0.0))
        fade = np.exp(-(along / 8.0) ** 2)                    # past the line's ends
        d = d + wob[cand] * min(1.0, st["up"] / 12.0)
        # the height along the line, smoothed over neighbours by the noise's gain
        a = Aj * gain[cand] * fade * amount
        prof = np.where(d >= 0, crest(d / st["up"], st["round"]), crest(d / st["dn"], st["round"]))
        dig = st["dig"] * crest((d + 2.1 * st["dn"]) / (1.1 * st["dn"]))
        D[cand] += N[cand] * (a * (prof - dig))[:, None] - Uj * (st["droop"] * np.maximum(a, 0) * prof)[:, None]
        H[cand] += a * (prof - dig)
    return D, H
