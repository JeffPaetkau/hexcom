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

ROLL = {"up": 19.0, "dn": 8.0, "dig": 0.75, "droop": 0.6, "round": 0.3}
SAG = {"up": 17.0, "dn": 12.0, "dig": 0.15, "droop": 0.3, "round": 0.6}
DRAG = {"up": 9.0, "dn": 9.0, "dig": 0.0, "droop": 0.0, "round": 0.0}

# (leg, style, overrides, [(theta, z, height), ...])
FOLDS = [
    # ---- right leg, the stack over the boot. Drawn: roll 1's lip y 750-760, roll 2's 779-783, the hem roll 786-798. The
    # rolls are not rings: each starts on one side, crosses, and dies into the next at the back.
    ("R", ROLL, {"up": 24.0}, [(-1, 274, 0), (-12, 280, 6), (-24, 287, 11), (-43, 294, 15), (-79, 294, 13), (-121, 285, 12),
                               (-143, 274, 10), (-172, 256, 11), (-200, 238, 6), (-222, 226, 0)]),
    ("R", ROLL, {"up": 18.0}, [(168, 246, 0), (138, 268, 8), (105, 274, 12), (75, 268, 12), (56, 268, 14), (40, 272, 13), (26, 271, 6),
                               (14, 268, 0)]),
    ("R", ROLL, {"up": 19.0}, [(112, 236, 0), (80, 226, 8), (45, 225, 12), (24, 222, 11), (-12, 220, 11), (-50, 219, 13), (-100, 210, 11),
                               (-138, 201, 11), (-172, 192, 10), (-205, 190, 4), (-222, 192, 0)]),
    ("R", ROLL, {"up": 15.0}, [(-168, 226, 0), (-196, 214, 8), (-228, 206, 11), (-262, 202, 8), (-284, 206, 0)]),
    ("R", ROLL, {"up": 13.0, "dn": 8.5}, [(112, 170, 0), (85, 182, 6), (45, 189, 7), (28, 187, 6), (6, 184, 4), (-15, 182, 1), (-32, 179, 4), (-50, 176, 7),
                                          (-87, 173, 6), (-135, 169, 5), (-165, 163, 4), (-185, 161, 0)]),
    ("R", ROLL, {"up": 14.0, "dn": 8.5}, [(-160, 176, 0), (-190, 168, 4), (-225, 166, 6), (-262, 172, 4), (-282, 176, 0)]),
    # the tie between the first two rolls, from the panel's edge down and round to the inside
    ("R", DRAG, {"up": 10.0, "dn": 8.0}, [(-8, 271, 0), (-24, 262, 7), (-46, 248, 9), (-75, 235, 7), (-104, 224, 0)]),
    ("R", DRAG, {"up": 13.0, "dn": 13.0}, [(32, 246, 0), (14, 247, 6), (-8, 247, 6), (-26, 244, 0)]),
    ("R", DRAG, {"up": 7.0, "dn": 5.0}, [(-18, 206, 0), (-34, 199, 6), (-56, 189, 7), (-90, 178, 0)]),
    # the slot over the hem's front tab
    ("R", DRAG, {"up": 4.0, "dn": 4.0}, [(52, 206, 0), (40, 209, -7), (10, 208, -9), (-10, 205, -7), (-22, 202, 0)]),
    # creases across the rolls: where the pushed-up cloth breaks sideways, so no roll runs round like a ring
    ("R", DRAG, {"up": 6.0, "dn": 6.0}, [(-24, 160, -4), (-22, 178, -9), (-21, 194, -7), (-20, 206, 0)]),
    ("R", DRAG, {"up": 8.0, "dn": 5.0}, [(-56, 226, 0), (-66, 243, 7), (-84, 262, 7), (-98, 280, 0)]),
    ("R", DRAG, {"up": 7.0, "dn": 5.0}, [(-108, 212, 0), (-116, 232, 7), (-134, 252, 6), (-146, 262, 0)]),
    ("R", DRAG, {"up": 6.0, "dn": 5.0}, [(-68, 158, 0), (-60, 172, 6), (-74, 194, 0)]),
    ("R", DRAG, {"up": 6.0, "dn": 5.0}, [(-118, 156, 0), (-106, 172, 6), (-112, 194, 0)]),
    ("R", DRAG, {"up": 7.0, "dn": 5.0}, [(58, 228, 0), (66, 244, 6), (84, 262, 0)]),
    # the shin: the pulls from the knee's inside down to the first roll
    ("R", DRAG, {"up": 14.0, "dn": 16.0}, [(-88, 418, 0), (-98, 375, 9), (-112, 332, 11), (-134, 298, 0)]),
    # the shin's fullness on the inside: wide under the knee, falling in to the first roll (drawn: 79 px at the knee, 62 at the notch)
    ("R", DRAG, {"up": 58.0, "dn": 62.0}, [(-22, 420, 0), (-58, 412, 6), (-96, 404, 10), (-140, 400, 9), (-178, 402, 0)]),
    ("R", DRAG, {"up": 16.0, "dn": 11.0}, [(-28, 376, 0), (-50, 347, 5), (-76, 322, 7), (-104, 306, 0)]),
    ("R", DRAG, {"up": 15.0, "dn": 15.0}, [(-50, 425, 0), (-64, 388, 6), (-68, 348, 5), (-60, 315, 0)]),
    ("R", DRAG, {"up": 15.0, "dn": 12.0}, [(120, 360, 0), (142, 330, 7), (168, 300, 8), (196, 276, 0)]),

    # ---- left leg (drawn lips y 749-757 inside and 758-768 outside, 775-783, then the hem's rolls 785-800)
    ("L", ROLL, {"up": 24.0}, [(-188, 268, 0), (-160, 285, 9), (-122, 300, 14), (-95, 301, 15), (-72, 297, 15), (-34, 287, 14), (-14, 278, 8),
                               (0, 270, 0)]),
    ("L", ROLL, {"up": 12.0, "dn": 7.0, "dig": 0.3}, [(-124, 258, 0), (-84, 254, 7), (-45, 248, 9), (-20, 246, 5), (-6, 256, 0)]),
    ("L", ROLL, {"up": 19.0, "dig": 0.6}, [(18, 274, 0), (31, 270, 9), (45, 262, 15), (61, 253, 12), (80, 243, 9), (102, 236, 4), (122, 236, 0)]),
    ("L", ROLL, {"up": 25.0}, [(56, 306, 0), (74, 304, 7), (96, 302, 11), (128, 292, 11), (160, 276, 11), (190, 254, 7), (214, 238, 0)]),
    ("L", ROLL, {"up": 18.0}, [(-196, 226, 0), (-164, 226, 8), (-130, 227, 13), (-89, 224, 15), (-53, 219, 13), (-20, 216, 11), (-3, 212, 8),
                               (14, 216, 9), (38, 222, 12), (60, 226, 11), (78, 225, 13), (110, 218, 9), (140, 206, 7), (164, 198, 0)]),
    ("L", ROLL, {"up": 15.0}, [(124, 238, 0), (150, 226, 8), (182, 212, 11), (214, 203, 9), (240, 202, 0)]),
    ("L", ROLL, {"up": 13.0, "dn": 8.5}, [(-168, 176, 0), (-138, 174, 4), (-105, 176, 5), (-81, 179, 6), (-62, 177, 6), (-44, 180, 4),
                                          (-26, 186, 0)]),
    ("L", ROLL, {"up": 12.0, "dn": 8.5}, [(2, 205, 0), (22, 204, 4), (41, 195, 8), (65, 185, 8), (85, 176, 6), (115, 169, 4), (140, 168, 0)]),
    ("L", ROLL, {"up": 13.0, "dn": 8.5}, [(126, 182, 0), (152, 174, 6), (184, 166, 6), (212, 168, 0)]),
    ("L", DRAG, {"up": 9.0, "dn": 6.0}, [(-22, 204, 0), (0, 203, 5), (20, 205, 5), (34, 203, 0)]),
    ("L", DRAG, {"up": 14.0, "dn": 14.0}, [(-24, 238, 0), (-6, 238, 6), (14, 238, 6), (28, 238, 0)]),
    ("L", DRAG, {"up": 4.0, "dn": 4.0}, [(-28, 203, 0), (-14, 207, -7), (4, 210, -9), (24, 211, -8), (42, 206, 0)]),
    # the hem's front tab stands between two dark hollows
    ("L", DRAG, {"up": 6.0, "dn": 6.0}, [(-30, 158, -4), (-29, 176, -9), (-27, 196, -7), (-24, 208, 0)]),
    ("L", DRAG, {"up": 5.0, "dn": 5.0}, [(45, 160, -4), (43, 176, -8), (41, 188, -5), (40, 198, 0)]),
    ("L", DRAG, {"up": 8.0, "dn": 5.0}, [(66, 228, 0), (74, 238, 6), (92, 256, 7), (104, 282, 0)]),
    ("L", DRAG, {"up": 7.0, "dn": 5.0}, [(-60, 226, 0), (-70, 240, 6), (-90, 262, 7), (-100, 284, 0)]),
    ("L", DRAG, {"up": 6.0, "dn": 5.0}, [(62, 164, 0), (56, 182, 6), (68, 204, 0)]),
    ("L", DRAG, {"up": 6.0, "dn": 5.0}, [(-90, 158, 0), (-78, 174, 6), (-86, 198, 0)]),
    ("L", DRAG, {"up": 6.0, "dn": 5.0}, [(108, 158, 0), (100, 174, 6), (110, 196, 0)]),
    # the shin: two long pulls, inside and outside
    ("L", DRAG, {"up": 58.0, "dn": 55.0}, [(-30, 415, 0), (-66, 410, 5), (-104, 404, 7), (-150, 402, 6), (-184, 404, 0)]),
    ("L", DRAG, {"up": 15.0, "dn": 17.0}, [(-58, 428, 0), (-60, 385, 7), (-66, 347, 9), (-86, 312, 0)]),
    ("L", DRAG, {"up": 14.0, "dn": 14.0}, [(40, 400, 0), (47, 358, 9), (52, 318, 9), (44, 282, 0)]),
    ("L", DRAG, {"up": 15.0, "dn": 11.0}, [(-20, 356, 0), (-40, 338, 5), (-66, 322, 6), (-94, 318, 0)]),
    ("L", DRAG, {"up": 15.0, "dn": 12.0}, [(-112, 372, 0), (-136, 344, 7), (-164, 316, 8), (-190, 292, 0)]),

    # ---- behind the knees: the cloth's slack in two or three soft folds across the hollow, unlike on the two legs
    ("R", SAG, {"up": 17.0, "dn": 12.0}, [(-100, 524, 0), (-135, 508, 13), (-175, 498, 18), (-215, 508, 12), (-244, 520, 0)]),
    ("R", SAG, {"up": 14.0, "dn": 10.0}, [(-112, 474, 0), (-150, 460, 13), (-188, 454, 14), (-228, 466, 0)]),
    ("R", SAG, {"up": 17.0, "dn": 13.0}, [(-126, 562, 0), (-165, 546, 12), (-205, 548, 13), (-240, 564, 0)]),
    ("R", SAG, {"up": 17.0, "dn": 13.0}, [(-128, 426, 0), (-168, 406, 10), (-206, 384, 12), (-236, 354, 0)]),
    ("L", SAG, {"up": 18.0, "dn": 12.0}, [(104, 532, 0), (140, 514, 13), (178, 502, 18), (214, 510, 13), (248, 528, 0)]),
    ("L", SAG, {"up": 14.0, "dn": 10.0}, [(126, 482, 0), (165, 464, 14), (200, 460, 14), (238, 476, 0)]),
    ("L", SAG, {"up": 17.0, "dn": 13.0}, [(122, 438, 0), (150, 412, 10), (182, 388, 12), (216, 370, 0)]),

    # ---- above the knee pads: the thigh cloth sagging onto the sleeve, pulled to the inside (drawn y 580-625)
    ("R", ROLL, {"up": 19.0, "dn": 9.0}, [(-30, 612, 0), (-46, 602, 12), (-71, 586, 20), (-100, 572, 20), (-132, 570, 13), (-160, 584, 0)]),
    ("R", DRAG, {"up": 11.0, "dn": 9.0}, [(-30, 644, 0), (-48, 636, 10), (-72, 616, 16), (-98, 594, 12), (-118, 586, 0)]),
    ("R", DRAG, {"up": 11.0, "dn": 9.0}, [(-14, 632, 0), (-40, 656, 10), (-68, 662, 13), (-100, 640, 0)]),
    ("R", SAG, {"up": 16.0, "dn": 10.0}, [(24, 634, 0), (55, 624, 12), (88, 618, 14), (124, 628, 0)]),
    ("L", ROLL, {"up": 19.0, "dn": 9.0}, [(6, 634, 0), (24, 624, 10), (42, 606, 20), (66, 590, 21), (100, 584, 16), (140, 592, 0)]),
    ("L", DRAG, {"up": 11.0, "dn": 9.0}, [(12, 666, 0), (30, 650, 12), (52, 628, 16), (80, 616, 12), (106, 616, 0)]),
    ("L", DRAG, {"up": 14.0, "dn": 11.0}, [(-42, 638, 0), (-66, 620, 13), (-84, 596, 17), (-104, 578, 13), (-132, 572, 0)]),
    ("L", DRAG, {"up": 12.0, "dn": 10.0}, [(-30, 664, 0), (-54, 654, 9), (-82, 640, 12), (-112, 636, 0)]),

    # the tan band over the pad: two deep loose folds across it, sagging over the sleeve's edge
    ("R", ROLL, {"up": 16.0, "dn": 9.0, "dig": 0.8}, [(72, 636, 0), (44, 632, 8), (10, 626, 12), (-28, 624, 14), (-62, 616, 14), (-94, 604, 11),
                                                      (-124, 600, 0)]),
    ("R", ROLL, {"up": 14.0, "dn": 8.0, "dig": 0.8}, [(48, 676, 0), (18, 668, 8), (-22, 658, 13), (-58, 656, 12), (-98, 662, 0)]),
    ("R", DRAG, {"up": 9.0, "dn": 7.0}, [(30, 690, 0), (12, 678, 6), (-4, 654, 8), (-10, 632, 0)]),
    ("L", ROLL, {"up": 13.0, "dn": 9.0, "dig": 0.8}, [(-84, 616, 0), (-52, 622, 9), (-16, 626, 12), (20, 626, 14), (54, 618, 13), (92, 604, 10),
                                                      (124, 600, 0)]),
    ("L", DRAG, {"up": 9.0, "dn": 7.0}, [(-34, 646, 0), (-22, 634, 7), (-2, 622, 8), (18, 616, 0)]),
    # ---- the front of the hips ("F": x and z in mm): creases fanning from the crotch to the hips and under the belt
    ("F", DRAG, {"up": 9.0, "dn": 7.0}, [(-10, 858, 0), (-34, 868, 11), (-66, 874, 13), (-104, 872, 8), (-134, 864, 0)]),
    ("F", DRAG, {"up": 10.0, "dn": 7.0}, [(-12, 866, 0), (-32, 886, 10), (-62, 904, 12), (-100, 918, 8), (-130, 924, 0)]),
    ("F", DRAG, {"up": 9.0, "dn": 6.0}, [(-10, 876, 0), (-22, 902, 7), (-42, 928, 8), (-66, 954, 0)]),
    ("F", DRAG, {"up": 9.0, "dn": 7.0}, [(8, 856, 0), (32, 864, 11), (64, 868, 13), (102, 862, 8), (130, 850, 0)]),
    ("F", DRAG, {"up": 10.0, "dn": 7.0}, [(12, 866, 0), (34, 882, 10), (66, 896, 12), (104, 904, 7), (132, 904, 0)]),
    ("F", DRAG, {"up": 9.0, "dn": 6.0}, [(12, 878, 0), (26, 906, 7), (48, 934, 7), (70, 960, 0)]),
    # ---- the thighs: the cloth pushed up between and over the straps
    ("R", SAG, {"up": 15.0, "dn": 12.0}, [(0, 760, 0), (-30, 756, 10), (-60, 764, 14), (-94, 770, 12), (-134, 764, 0)]),
    ("R", DRAG, {"up": 12.0, "dn": 11.0}, [(-8, 700, 0), (-40, 706, 12), (-72, 700, 14), (-112, 690, 0)]),
    ("L", DRAG, {"up": 14.0, "dn": 14.0}, [(-88, 786, 0), (-74, 758, 12), (-62, 726, 14), (-62, 694, 0)]),
    ("L", SAG, {"up": 13.0, "dn": 10.0}, [(-40, 738, 0), (-10, 730, 12), (22, 736, 12), (54, 746, 0)]),
    # ---- the crotch: pull lines from the inside seam to the hip pockets
    ("R", ROLL, {"up": 18.0, "dn": 11.0, "dig": 0.5}, [(-20, 782, 0), (-42, 793, 13), (-60, 808, 20), (-80, 822, 17), (-102, 834, 0)]),
    ("R", DRAG, {"up": 13.0, "dn": 11.0}, [(-4, 848, 0), (-26, 842, 12), (-42, 833, 16), (-60, 826, 12), (-80, 838, 0)]),
    ("R", DRAG, {"up": 14.0, "dn": 12.0}, [(12, 872, 0), (-12, 872, 10), (-30, 868, 13), (-54, 852, 0)]),
    ("L", ROLL, {"up": 18.0, "dn": 11.0, "dig": 0.5}, [(-102, 834, 0), (-84, 816, 16), (-66, 792, 18), (-44, 764, 12), (-22, 744, 0)]),
    ("L", DRAG, {"up": 13.0, "dn": 11.0}, [(-90, 842, 0), (-72, 828, 13), (-46, 806, 14), (-14, 782, 0)]),
    ("L", DRAG, {"up": 14.0, "dn": 12.0}, [(-66, 854, 0), (-40, 846, 12), (-14, 836, 10), (16, 828, 0)]),
    # ---- more of the thighs' own creases: short, crisp, leaning toward the knee's inside and the hip pocket
    ("R", DRAG, {"up": 10.0, "dn": 7.0}, [(18, 690, 0), (4, 676, 8), (-16, 664, 9), (-38, 660, 0)]),
    ("R", DRAG, {"up": 9.0, "dn": 6.0}, [(-10, 744, 0), (-28, 738, 8), (-52, 728, 9), (-80, 716, 0)]),
    ("R", DRAG, {"up": 10.0, "dn": 7.0}, [(34, 800, 0), (14, 812, 8), (-10, 818, 9), (-34, 812, 0)]),
    ("R", DRAG, {"up": 9.0, "dn": 7.0}, [(40, 746, 0), (22, 734, 8), (0, 728, 8), (-20, 732, 0)]),
    ("L", DRAG, {"up": 10.0, "dn": 7.0}, [(-14, 690, 0), (4, 678, 8), (26, 676, 9), (48, 684, 0)]),
    ("L", DRAG, {"up": 9.0, "dn": 6.0}, [(-96, 742, 0), (-80, 724, 9), (-58, 700, 10), (-40, 676, 0)]),
    ("L", DRAG, {"up": 10.0, "dn": 7.0}, [(-58, 780, 0), (-38, 770, 9), (-14, 770, 9), (8, 780, 0)]),
    ("L", DRAG, {"up": 9.0, "dn": 6.0}, [(-106, 700, 0), (-88, 680, 9), (-66, 662, 8), (-46, 654, 0)]),
    # and of the shins'
    ("R", DRAG, {"up": 7.0, "dn": 5.0}, [(-46, 402, 0), (-68, 384, 5), (-92, 356, 6), (-106, 330, 0)]),
    ("R", DRAG, {"up": 6.0, "dn": 5.0}, [(-22, 330, 0), (-40, 318, 5), (-64, 312, 5), (-84, 316, 0)]),
    ("R", DRAG, {"up": 7.0, "dn": 5.0}, [(-36, 268, 0), (-62, 262, 6), (-90, 250, 7), (-118, 240, 0)]),
    ("L", DRAG, {"up": 7.0, "dn": 5.0}, [(-24, 366, 0), (-42, 356, 5), (-66, 350, 5), (-86, 356, 0)]),
    ("L", DRAG, {"up": 6.0, "dn": 5.0}, [(-30, 316, 0), (-50, 310, 5), (-74, 312, 6), (-96, 324, 0)]),
    ("L", DRAG, {"up": 7.0, "dn": 5.0}, [(34, 330, 0), (46, 306, 6), (62, 286, 7), (84, 274, 0)]),
    ("L", DRAG, {"up": 7.0, "dn": 5.0}, [(-20, 262, 0), (-46, 266, 5), (-72, 274, 6), (-94, 284, 0)]),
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
SLEEVE = {
    "R": {"low": [(112, 505), (84, 470), (56, 440), (41, 402), (32, 395), (-14, 391), (-37, 412), (-67, 449), (-100, 474), (-128, 505)],
          "top": [(-128, 505), (-102, 548), (-71, 572), (-46, 590), (-20, 608), (10, 615), (40, 610), (75, 588), (102, 548), (112, 505)]},
    "L": {"low": [(-118, 492), (-95, 455), (-67, 436), (-37, 407), (-17, 380), (26, 383), (44, 401), (58, 429), (80, 468), (112, 512)],
          "top": [(112, 512), (98, 552), (66, 574), (42, 592), (20, 612), (-10, 616), (-40, 604), (-70, 584), (-100, 545), (-118, 492)]},
}
# The hem's front tab over the laces (tab15): centre and half width (deg), top and bottom (rest z), how far it stands off
TABS = {"R": {"theta": 15.0, "half": 22.0, "top": 199.0, "bottom": 165.0, "off": 10.0, "skew": 1.0, "flare": 0.8},
        "L": {"theta": 8.0, "half": 28.0, "top": 196.0, "bottom": 163.0, "off": 10.0, "skew": -1.0, "flare": 0.8}}
# Seams as (leg, points, width, height, stitch rows): the shin's front panel (drawn), the in- and outseams, the hem's tab
SEAMS = [
    ("F", [(2, 1040), (1, 1000), (-1, 950), (0, 905), (1, 880), (0, 852)], 8.0, 1.5, (-2.6, 2.6)),          # the fly and the centre seam
    ("F", [(36, 1040), (36, 985), (34, 940), (25, 908), (3, 892)], 3.0, 0.7, (0.0,)),                        # the fly's J of stitching
    ("F", [(0, 866), (-20, 860), (-42, 842), (-60, 816)], 6.0, 1.2, (-1.8, 1.8)),                            # the gusset
    ("F", [(0, 866), (20, 860), (42, 842), (60, 816)], 6.0, 1.2, (-1.8, 1.8)),
    ("R", [(38, 398), (36, 325), (36, 273), (25, 222), (26, 172)], 6.0, 1.3, (-1.8, 1.8)),
    ("R", [(-15, 391), (-14, 327), (-8, 275), (-20, 242), (-14, 206), (-10, 172)], 6.0, 1.3, (-1.8, 1.8)),
    ("L", [(-18, 379), (-13, 332), (-8, 288), (-10, 263), (-21, 230), (-18, 204), (-17, 172)], 6.0, 1.3, (-1.8, 1.8)),
    ("L", [(27, 383), (29, 337), (29, 296), (27, 260), (27, 229), (34, 204), (32, 172)], 6.0, 1.3, (-1.8, 1.8)),
    ("R", [(-92, 818), (-95, 760), (-98, 660), (-104, 560)], 8.0, 1.2, (-2.4, 2.4)),
    ("L", [(-92, 818), (-95, 760), (-98, 660), (-104, 560)], 8.0, 1.2, (-2.4, 2.4)),
    ("R", [(-128, 495), (-112, 420), (-104, 330), (-102, 250), (-100, 160)], 8.0, 1.2, (-2.4, 2.4)),
    ("L", [(-118, 485), (-108, 420), (-102, 330), (-100, 250), (-98, 160)], 8.0, 1.2, (-2.4, 2.4)),
    ("R", [(128, 700), (124, 600), (118, 480), (116, 380), (114, 280), (112, 160)], 8.0, 1.2, (-2.4, 2.4)),
    ("L", [(128, 700), (124, 600), (118, 480), (116, 380), (114, 280), (112, 160)], 8.0, 1.2, (-2.4, 2.4)),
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
    """The fold's cross-section by x = distance / width, 1 at 0. rnd 0: a crisp crest with concave slopes (a drag fold
    under tension); rnd 1: a full convex roll that meets the cloth in a crease (cloth stacked by its own weight)."""
    e = 0.06
    sharp = np.exp(-((x * x + e) ** 0.72 - e ** 0.72) * 1.15)
    full = np.exp(-np.abs(x / 1.35) ** 2.7)
    return sharp * (1 - rnd) + full * rnd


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
    r = lambda w, s: 1.0 - 2.0 * np.sqrt(value_noise(V * np.array([1.0, 1.0, 1.35]), w, s) ** 2 + 0.004)   # noqa: E731
    h = (1.7 + 1.1 * np.clip((430.0 - V[:, 2]) / 80.0, 0, 1)) * (r(46.0, 21) - 0.5) * (0.6 + 0.4 * value_noise(V, 120.0, 22)) + 1.0 * (r(22.0, 23) - 0.5) * (0.5 + 0.5 * value_noise(V, 90.0, 24))
    return N * (h * (1.0 - 0.7 * np.clip((V[:, 2] - 1000.0) / 40.0, 0, 1)))[:, None]


def small_folds(seed=5):
    """The little creases between the big folds: short, shallow, crossing them at an angle, a few in the stack, the backs
    of the knees and the crotch. Seeded, so a rebuild repeats them."""
    rng = np.random.default_rng(seed)
    out = []
    for leg in "RL":
        for z0, z1, th0, th1, n, a0, a1 in ((172, 310, -180, 180, 58, 2.4, 5.0), (300, 440, -170, 170, 24, 1.8, 4.2),
                                            (450, 560, 110, 250, 7, 1.5, 3.0), (570, 700, -170, 170, 24, 1.8, 4.2),
                                            (690, 890, -170, 170, 44, 2.0, 5.0)):
            for _ in range(n):
                th, z, L = rng.uniform(th0, th1), rng.uniform(z0, z1), rng.uniform(28, 70)
                tilt = np.radians(rng.normal(0, 34))
                A = rng.uniform(a0, a1) * (1 if rng.random() < 0.7 else -0.8)
                w = rng.uniform(3.8, 6.5)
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
    wob = value_noise(V, 46.0, 11) * 2.6 + value_noise(V, 19.0, 12) * 0.9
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
        reach = 3.2 * max(st["up"], st["dn"])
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
