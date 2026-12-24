# Standing still: how he moves, and why

Jeff's checkpoint (2026-12-23): "this scene with him just standing there. Moving. Not doing anything or going anywhere. Just a soldier
that has been told to stand still in place. Slight casual movement. Subtle shifts of weight. Slight adjustments to position. As if a real
guy is just standing there."

There is no clip. A Godot skeleton modifier works his pose out every frame from a handful of layers, so it never loops, his feet cannot
slide and his hands cannot leave the rifle. The code is `game/scripts/motion/`, the numbers `game/characters/morgan/morgan_standing.json`.

## Run, test, film

```bash
source cache/env.sh
GODOT="$LOCALAPPDATA/Microsoft/WinGet/Packages/GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64.exe"
cd ../../../game && dotnet build Hexcom.Game.csproj
"$GODOT" --path . res://scenes/Hangar.tscn                               # him; the wheel or the right button takes the camera, 8 gives it back
"$GODOT" --path . res://scenes/Hangar.tscn -- --shot x.png --view face --at 44 --still
"$GODOT" --headless --path . res://scenes/Hangar.tscn -- --record stand.csv --seconds 600     # ten minutes in about one
cd - && "$SGT_PYIMG" -I scripts/anim/check_standing.py stand.csv          # tests, and plots into renders/standing/
"$SGT_PYIMG" -I scripts/anim/plot_motion.py stand.csv --to 70             # speeds frame by frame: jerks, dead stops, moves that begin together
bash scripts/anim/film.sh                                                 # the film for Jeff's phone, from the real hangar
"$SGT_PYIMG" -I scripts/anim/check_film.py renders/standing/morgan_standing.mp4
```

`--seed N` is another man; `--plain` a bare floor that films about eight times faster; `--walk` the old rest, hero pose and walk.
The same seed gives the same movement, so a time names a pose. His clock starts when the hangar's black cover lifts.

Keys in the hangar: the wheel zooms (0.9 to 10 m), the right button orbits, WASD pans, F or Home comes back to him, 1 to 5 are views
round him, 6 his face, 8 the reference's own camera, F11 a window, Escape quits.

## The layers

| Layer | File | What it does |
|---|---|---|
| sway | `Wave.cs` (`Drift`) | The body rocks on its ankles as a pole: about 60 slow waves at unrelated frequencies with the measured spectrum. |
| weight | `Weight.cs` | Rests on one nearly straight leg, hips dropped on the other side, shoulders answering; swaps legs; small shifts; a lazy step now and then; the resting foot turns on its heel, rolls to its edge or knocks its toe; shoulders settle or roll. |
| breath | `Breath.cs` | Each breath its own length and depth; after some swaps a deep one, and the shoulders sink. |
| look | `Look.cs` | Mostly the distance, with short glances away. Eyes jump, head follows with about 70 %, chest and hips a little; the eyes stay on their mark while he sways. |
| hold | `Hold.cs` | The rifle rides on the chest a tenth of a second late with its own drift; he hitches it, and eases his fingers. |
| face | `Face.cs` | Blinks (tied to large gaze shifts), lids that follow the eyes, a resting face that is never quite still. |

`Turns.cs` lets only one of the larger movements run at a time. `Body.cs` holds the skeleton and the two-bone solver. `Standing.cs` puts it
together in one fixed order: feet, hips, legs, spine, neck, rifle, arms, fingers, eyes. Everything is a turn away from the hero pose
(the .glb's `Hero` clip), so a new hero pose or a new rifle needs no change here.

`Standing.Do("lean", "on the left leg")` makes him do a thing now; the `opening` list in the .json uses it to give the first minute a
glance, a step, a shift, a look at the camera and a hitch before chance takes over.

**Why not Godot's TwoBoneIK3D and LookAtModifier3D.** The hips' height depends on both knees, the rifle on the chest, the hands on the
rifle, the elbows on the wrists; as separate modifiers each would see the last one's answer too late. It is still an ordinary
`SkeletonModifier3D`: it lies over any animation and fades with `Influence`.

## Where the numbers come from

`measure_standing.py` and `stand_stats.json` (its `design` block), from 1.4 GB of free motion capture (`mocap_sources.json`), and
`literature.json`. Strong: sway, its spectrum, breathing, head turns' speed. Weak: relaxed weight shifts, because nobody has published
minutes of ordinary people standing about, nor anyone standing with a rifle; the free clips are short and acted. The two datasets under
CC BY 4.0 (Oslo Standstill, 100STYLE) are only measured from. If their data itself ever drives him, they need a credit.

Set by choice, not by data:
- Breathing moves the chest and shoulders about four times what a resting man's does: 3 to 5 pixels in a chest-up shot 900 lines high. At the reference's distance the real 0.9 mm is under a pixel.
- Weight swaps come about every 50 s and small shifts every 30 s, near the published total of 2.2 changes a minute.
- A shift overruns by 6 % and comes back (asked for in review); the mocap shows no clear overshoot.
- His feet are 47 cm apart in the hero pose, too wide to rest on either leg, so his first move (at 11 s) brings the left foot in 12 cm.
  `find_stances.py` finds such placements. He never goes back to the hero pose's own footing.

## What went wrong on the way, so it is not done again

- **Hips tied to the feet.** The hips' place comes from the line between the feet, so a quick step threw the hips along with it. They now
  take the foot's new place slowly (`FootPose.Borne`), and a lifted foot does not let them rise.
- **Both knees bent for good.** The first version kept the hero pose's wide footing; resting on one leg then bent the wrong knee.
- **The head went further than the hips** in a leg swap while the shoulders answered at once. They now answer once the hips are nearly there.
- **Quaternions**: Godot refuses one that is a rounding error too long; `Body.Solve` normalises at every joint.

## Not done

- Swinging gear: straps and pouches have no bones of their own.
- Relaxed weight shifts rest on thin data (above). Someone filming a friend standing about for ten minutes would settle more than any paper.
- Other states (alert, walk, aim, hurt) do not exist yet; the layers are meant for them, but only standing has used them.
