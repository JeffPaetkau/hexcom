"""Everything from the pictures to the head's inputs, in order (about 4 minutes; Blender not needed).

  "$SGT_PYIMG" -I scripts/parts/scanhead/run.py [--from fit]
then "$SGT_PYIMG" -I scripts/assemble.py --rebuild head
"""
import os, subprocess, sys, time
HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
SRC = os.path.join(PROJECT, "assets", "ai", "ict_facekit")
URL, COMMIT = "https://github.com/ICT-VGL/ICT-FaceKit.git", "da5f95a607f5e6b37755b38d3385d7f2853732e5"
STEPS = ["ict", "fit", "refine", "bake", "finish", "place", "hair", "game"]

if __name__ == "__main__":
    if not os.path.isdir(SRC):
        subprocess.run(["git", "clone", "-q", URL, SRC], check=True)
        subprocess.run(["git", "-C", SRC, "checkout", "-q", COMMIT], check=True)
    first = sys.argv[sys.argv.index("--from") + 1] if "--from" in sys.argv else STEPS[0]
    for s in STEPS[STEPS.index(first):]:
        t = time.time()
        r = subprocess.run([sys.executable, "-I", os.path.join(HERE, s + ".py")], cwd=PROJECT, capture_output=True, text=True, encoding="utf-8", errors="replace")
        out = [l for l in r.stdout.splitlines() if l.strip()]
        print(f"[scanhead] {s} {time.time() - t:.0f} s {out[-1][:160] if out else ''}", flush=True)
        if r.returncode:
            sys.exit(r.stderr[-3000:])
