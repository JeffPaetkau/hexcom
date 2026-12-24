"""run_c.py <script under scripts/> -- args : that script as it is, only load_part("head") and load_part("shirt") go to the round 4 trial parts."""
import os, sys, runpy
S = r"E:\hexcom\art\characters\sgt_morgan\scripts"
for p in ("parts", "stages", "godot", "", r"parts\scanhead_c"): sys.path.insert(0, os.path.join(S, p))
import common as C
import table
table.PARTS['shirt']['cull'] = False        # it takes only 34 triangles, deep in the folds of the scarf; kept whole
_l = C.load_part
C.load_part = lambda part, rig=None: _l({"head": "head_c4", "shirt": "shirt_c"}.get(part, part), rig)
f = os.path.join(S, os.environ["RUN_C"]); sys.argv[0] = f
runpy.run_path(f, run_name="__main__")
