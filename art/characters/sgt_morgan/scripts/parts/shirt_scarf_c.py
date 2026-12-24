"""TRIAL (2026-12-24, round 4): the scarf standing open as drawn, on a copy. shirt_scarf.py with other numbers; the accepted scarf is not touched.

  "$SGT_BLENDER" -b --python scripts/parts/shirt_scarf_c.py [-- --head head_c4]      cache/parts/{shirt,<head>,carrier}.blend -> cache/parts/shirt_c.blend

Against the drawing (hero view, its pixels) the accepted scarf's front edge lay 6 to 7 px too high, and it hugged the neck where the drawn collar stands
15 to 25 mm off it, with a thick rolled edge and its inside showing at his right and behind his left jaw.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import shirt_mat as SM  # noqa: E402
import shirt_scarf as SF  # noqa: E402

SF.RIM_Z = [(-180, 1649), (-150, 1649), (-120, 1641), (-95, 1623), (-70, 1601), (-45, 1578), (-25, 1558), (-8, 1552), (8, 1557), (22, 1573), (35, 1588), (45, 1601), (68, 1633), (90, 1646), (120, 1654), (150, 1653)]
SF.GAP = [(-180, 6), (-140, 10), (-90, 19), (-60, 19), (-30, 15), (0, 12), (20, 14), (45, 23), (65, 22), (90, 19), (130, 9)]
SF.ROLL = [(-180, 17), (-90, 21), (-40, 23), (0, 23), (50, 22), (90, 20)]
SF.BELLY = [(-180, 28), (-120, 28), (-90, 29), (-60, 29), (-30, 30), (0, 32), (30, 31), (60, 31), (90, 34), (120, 32)]
# the edge is a roll of its own: a crease follows it, 12 mm down (pixels of the drawing), and the roll above the crease stands proud
SF.LINES = SF.LINES + [([(766, 160), (775, 165), (786, 167), (798, 164.5), (809, 159), (820, 152), (832, 144), (843, 135)], -9, 3.6), ([(757, 150), (761, 157), (767, 163)], -6, 3.6)]
KNIT = SM.knit


def knit(mat, **kw):
    """The accepted knit; the sewn line under the edge out (it read as a shirt's hem), the roll itself rubbed paler, its underside dark."""
    KNIT(mat, **kw)
    nt = mat.node_tree
    for n in nt.nodes:
        if n.type == "MATH" and n.operation == "ADD" and not n.inputs[0].is_linked and abs(n.inputs[0].default_value - 20.0) < 1e-6:
            n.inputs[0].default_value = -200.0
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    src = p.inputs["Base Color"].links[0].from_socket
    at = nt.nodes.new("ShaderNodeAttribute")
    at.attribute_name = "rim"
    mp = nt.nodes.new("ShaderNodeValToRGB")
    mp.color_ramp.interpolation = "B_SPLINE"
    e = mp.color_ramp.elements
    for x, v in LIP[1:-1]:
        q = e.new(x / 40)
        q.color = (v, v, v, 1)
    e[0].position, e[-1].position = LIP[0][0] / 40, LIP[-1][0] / 40
    e[0].color, e[-1].color = ((x, x, x, 1) for x in (LIP[0][1], LIP[-1][1]))
    sc, ml = nt.nodes.new("ShaderNodeMath"), nt.nodes.new("ShaderNodeVectorMath")
    sc.operation, ml.operation, sc.inputs[1].default_value = "DIVIDE", "MULTIPLY", 40.0
    nt.links.new(at.outputs["Fac"], sc.inputs[0])
    nt.links.new(sc.outputs[0], mp.inputs[0])
    nt.links.new(src, ml.inputs[0])
    nt.links.new(mp.outputs[0], ml.inputs[1])
    up = nt.nodes.new("ShaderNodeVectorMath")
    up.operation = "SCALE"
    up.inputs["Scale"].default_value = 1 / LIP[-1][1]
    nt.links.new(ml.outputs[0], up.inputs[0])
    nt.links.new(up.outputs[0], p.inputs["Base Color"])
    return mat


LIP = [(0, .85), (5, .97), (10, .93), (15, .43), (19, .43), (28, .52), (39, .52)]      # colour times this (over the last), by mm from the edge
SM.knit = knit


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for a in args:
        if "=" in a:
            k, v = a.split("=", 1)
            setattr(SF, k, json.loads(v))
    head = args[args.index("--head") + 1] if "--head" in args else "head_c4"
    dst = args[args.index("--part") + 1] if "--part" in args else "shirt_c"
    if dst in ("shirt", "shirt_before_scarf"):
        sys.exit("this trial does not write the accepted shirt")
    if SF.build("shirt", dst, head) is None:
        sys.exit(1)


if __name__ == "__main__":
    main()
