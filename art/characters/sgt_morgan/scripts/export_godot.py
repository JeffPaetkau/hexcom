"""Sgt. Morgan from the current part caches into the game folder, one command.

  "$SGT_PYIMG" -I scripts/export_godot.py                       everything whose inputs changed
  "$SGT_PYIMG" -I scripts/export_godot.py --parts gloves,shirt  only these are looked at (add --force to rebuild them regardless)
  ... --pose        no part work: skeleton, sockets, clips, .glb files only (a new hero_pose.json or sockets.json; seconds)
  ... --size 2048   smaller textures for a quick look       --jobs 2   bakes at a time (1: the card is shared; 3 fill its 6 GB)
  ... --adopt       no work: count these parts' bakes as current (part.py changed, but not for them)
  ... --dry         everything but the install; with SGT_GODOT_OUT set, in a folder of its own
  ... --no-godot    stop before the engine's import         --rollback put the previous export back

cache/parts/<part>.blend -> scripts/godot/part.py (decimate; cull and unwrap; bake) -> cache/godot/parts -> layout.py, finish.py (the last touch on the
textures; again whenever finish.py changed) -> figure.py (morgan.glb,
rifle.glb) and materials.py (textures, .tres, import settings) -> game/characters/morgan -> Godot --import.
A part is redone when its cache, its line in table.py or part.py changed; the log of each step is cache/godot/log/<part>.log.
What was in the game folder is kept in cache/godot/previous until the next export. Notes: export_godot.md.
"""
import argparse, concurrent.futures as cf, glob, hashlib, json, os, shutil, subprocess, sys, time

SCRIPTS = os.path.dirname(os.path.abspath(__file__)); PROJECT = os.path.dirname(SCRIPTS)
sys.path[:0] = [SCRIPTS, os.path.join(SCRIPTS, "godot")]
from lib import env  # noqa: E402
import finish, materials  # noqa: E402
from table import PARTS, OUT  # noqa: E402

GAME = os.path.normpath(os.path.join(PROJECT, "..", "..", "..", "game")); DEST = os.path.join(GAME, "characters", "morgan")
WORK = os.path.join(PROJECT, "cache", "godot"); LOG = os.path.join(WORK, "log"); STAGE = os.path.join(WORK, "game"); PREV = os.path.join(WORK, "previous")
T0 = time.time()


def say(*a):
    print(f"[export] {time.time() - T0:6.1f}", *a, flush=True)


def digest(*files, extra=""):
    h = hashlib.sha256(extra.encode())
    for f in files:
        with open(f, "rb") as fh:
            while b := fh.read(1 << 22):
                h.update(b)
    return h.hexdigest()[:20]


def blender(log, *args):
    t = time.time()
    with open(os.path.join(LOG, log + ".log"), "a", encoding="utf-8") as f:
        f.write(f"\n==== {time.ctime()} {' '.join(args)}\n"); f.flush()
        rc = env.run_blender(["-b", "--python", *args], stdout=f, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL).returncode
    if rc:
        raise SystemExit(f"[export] {' '.join(args)} failed ({rc}); see cache/godot/log/{log}.log")
    return round(time.time() - t, 1)


def godot_exe():
    e = os.environ.get("SGT_GODOT") or os.environ.get("GODOT")
    if e and os.path.exists(e):
        return e
    g = glob.glob(os.path.join(os.environ.get("LOCALAPPDATA", ""), "Microsoft", "WinGet", "Packages", "GodotEngine.GodotEngine.Mono*", "*", "*_console.exe"))
    return g[0] if g else None


def godot_import():
    g = godot_exe()
    if not g:
        say("no Godot found; run --import by hand"); return
    before = {f for f in glob.glob(os.path.join(GAME, "**", "*.uid"), recursive=True)}
    t = time.time()
    with open(os.path.join(LOG, "godot.log"), "w", encoding="utf-8") as f:
        subprocess.run([g, "--headless", "--path", GAME, "--import"], stdout=f, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL, timeout=3000)
    bad = [l.strip() for l in open(os.path.join(LOG, "godot.log"), encoding="utf-8", errors="replace") if "ERROR" in l]
    for u in {f for f in glob.glob(os.path.join(GAME, "**", "*.uid"), recursive=True)} - before:      # made by this import, not tracked
        os.remove(u)
    say(f"Godot import {time.time() - t:.0f} s;", f"{len(bad)} errors: {bad[:3]}" if bad else "no errors")


def install(src, dst):
    os.makedirs(dst, exist_ok=True)
    for f in ("morgan.glb", "rifle.glb", "morgan_motion.json"):
        if os.path.exists(os.path.join(src, f)):
            shutil.copyfile(os.path.join(src, f), os.path.join(dst, f + ".new")); os.replace(os.path.join(dst, f + ".new"), os.path.join(dst, f))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--parts", default=""); ap.add_argument("--force", action="store_true"); ap.add_argument("--pose", action="store_true"); ap.add_argument("--size", type=int, default=0)
    ap.add_argument("--jobs", type=int, default=1); ap.add_argument("--no-godot", action="store_true"); ap.add_argument("--rollback", action="store_true"); ap.add_argument("--adopt", action="store_true"); ap.add_argument("--dry", action="store_true")
    a = ap.parse_args()
    for d in (OUT, LOG, STAGE, PREV):
        os.makedirs(d, exist_ok=True)
    if a.rollback:
        for f in glob.glob(os.path.join(PREV, "**", "*.*"), recursive=True):
            shutil.copy2(f, os.path.join(DEST, os.path.relpath(f, PREV)))
        say("the previous export is back"); godot_import(); return
    record = os.path.join(OUT, "record.json"); rec = json.load(open(record)) if os.path.exists(record) else {}
    wanted = [p for p in a.parts.split(",") if p] or list(PARTS)
    if a.adopt:                                                    # the scripts changed in a way that does not touch these parts: count their bakes as current
        for p in wanted:
            rec.setdefault(p, {})["key"] = digest(os.path.join(PROJECT, "cache", "parts", p + ".blend"), os.path.join(SCRIPTS, "godot", "part.py"), extra=repr(sorted(PARTS[p].items())) + str(a.size))
        json.dump(rec, open(record, "w"), indent=1); say("counted as current:", ", ".join(wanted)); return
    if set(wanted) - set(PARTS):
        raise SystemExit(f"[export] no such part: {set(wanted) - set(PARTS)}; parts are {', '.join(PARTS)}")
    todo, keys = [], {}
    for p in ([] if a.pose else wanted):
        # near parts only shade this one: a change there does not count, --force does
        keys[p] = digest(os.path.join(PROJECT, "cache", "parts", p + ".blend"), os.path.join(SCRIPTS, "godot", "part.py"), extra=repr(sorted(PARTS[p].items())) + str(a.size))
        if a.force or rec.get(p, {}).get("key") != keys[p] or not os.path.exists(os.path.join(OUT, p + "_normal.png")):
            todo.append(p)
    say("to do:", ", ".join(todo) or "no parts")
    size = ["--size", str(a.size)] if a.size else []
    script = os.path.join(SCRIPTS, "godot", "part.py")
    with cf.ThreadPoolExecutor(4) as ex:
        list(ex.map(lambda p: blender(p, script, "--", p, "--geometry"), todo))
        list(ex.map(lambda p: blender(p, script, "--", p, "--unwrap"), todo))
    if todo:
        say("game meshes decimated and unwrapped")

    def bake(p):
        s = blender(p, script, "--", p, "--bake", *size)
        rec[p] = {**rec.get(p, {}), "key": keys[p], "seconds": s}; json.dump(rec, open(record, "w"), indent=1)
        say(p, "baked,", s, "s")
    with cf.ThreadPoolExecutor(max(1, a.jobs)) as ex:
        list(ex.map(bake, sorted(todo, key=lambda p: -PARTS[p]["tris"])))
    # the last touch: a part's finish depends on its bake and on finish.py, so tuning a look takes no bake
    looks = {p: digest(*(os.path.join(OUT, f"{p}_{c}.png") for c in ("base", "orm", "normal")), os.path.join(SCRIPTS, "godot", "finish.py")) for p in finish.FINISH if os.path.exists(os.path.join(OUT, p + "_normal.png"))}
    due = [p for p in looks if rec.get(p, {}).get("finish") != looks[p] or not os.path.exists(os.path.join(OUT, "finished", p + "_normal.png"))]
    if due:
        blender("layout", os.path.join(SCRIPTS, "godot", "layout.py"), "--", *due)
        with open(os.path.join(LOG, "finish.log"), "w", encoding="utf-8") as f:
            subprocess.run([sys.executable, "-I", os.path.join(SCRIPTS, "godot", "finish.py"), *due], stdout=f, stderr=subprocess.STDOUT, check=True)
        for p in due:
            rec.setdefault(p, {})["finish"] = looks[p]
        json.dump(rec, open(record, "w"), indent=1); say("finished:", ", ".join(due))
    say("figure.py", blender("figure", os.path.join(SCRIPTS, "godot", "figure.py"), "--", "--out", STAGE if not a.dry else os.path.join(OUT, "game")), "s")
    if a.dry:
        say("dry run: nothing installed"); return
    for f in glob.glob(os.path.join(DEST, "*.glb")) + glob.glob(os.path.join(DEST, "morgan_*.*")) + glob.glob(os.path.join(DEST, "materials", "*.tres")):
        if not f.endswith(".import"):
            t = os.path.join(PREV, os.path.relpath(f, DEST)); os.makedirs(os.path.dirname(t), exist_ok=True)
            if not os.path.exists(t) or os.path.getmtime(t) != os.path.getmtime(f):
                shutil.copy2(f, t)
    install(STAGE, DEST)
    materials.main(DEST, set(todo) if todo else set())
    if not a.no_godot:
        godot_import()
    say("done")


if __name__ == "__main__":
    main()
