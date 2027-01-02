# Hexcom

Turn-based sci-fi squad tactics on a hex grid, in Godot 4.7 and C#. There is one mission so far: four soldiers raid a relay station, take its
data core and get out. [summary.md](summary.md) is the plan and what was learned on the way; [docs/design.md](docs/design.md) is how it plays.

## Playing

Double-click `play.cmd`: it builds, imports what is new and starts the raid. By hand: Godot 4.7.2 .NET is needed (WinGet: `GodotEngine.GodotEngine.Mono`; it is not on the PATH). Build, let Godot import what is new, and run:

```powershell
$godot = "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
dotnet build Hexcom.sln --nologo -v q
& $godot --headless --path game --import
& $godot --path game
```

It opens fullscreen on the primary monitor, on a briefing. The seed is printed; `-- --seed 11` plays that battle again.

| Control | Does |
|---|---|
| Left click on the ground | *from above:* walk there at once |
| Left click on an enemy, or Tab | aim at him; Space or a second click fires |
| Left click on a door, the core, a panel or the generator switch beside him | use it |
| Right click | back out of what is being aimed; *from above,* otherwise turn to face the cursor |
| 1 2 3, or the bar | the weapon's modes: snap, standard, aimed or burst |
| 4, 5 | overwatch, ambush (also V, B) |
| K, P | knife, silenced pistol |
| 6, 7, N | grenade, smoke, gas (also G, T). With a shut door in reach it goes in there, and the door is pulled shut: the same key again is an ordinary throw, a third time puts it away. *Seen with him:* left and right is where to, up and down how far (a metre for a degree), the wheel flat or high, a click throws; with one of ours in the ring the first click asks. The line in red ends at what is in the way. Hold Ctrl for the whole table |
| Shift, held with one of them in hand | it still lands where the cursor was, and the cursor now chooses the place to throw it from: whether it clears from there, and a click goes there with it in hand |
| 8, 9 | reload, stand or crouch (also R, C) |
| 0 | call it in |
| X | the thing in reach: door, core, panel, switch, way out |
| Space | confirm, or take the suggested answer; held while things happen, hurries them (a walk becomes a run) |
| Backspace | end the turn; while he is still walking, as soon as he is there |
| Ctrl | show everything that is known |
| Z | how far he can shoot and see, from here or from the end of the move pointed at: a tap switches it, or hold it |
| L | the log |
| Mouse | *seen with him:* he looks, 35 degrees up and down and as far round as his head goes; beyond that his body comes along, a point for 15 degrees, but never while he watches a sector. What is under the dot in the middle is what a click means: an enemy, a door, the core, the place for a grenade |
| Alt | *seen with him:* the pointer, in the middle of the bar. Tapped it stays until something is chosen, a click goes into the picture (which does nothing else), Alt is tapped again or W, A, S or D pressed; held it is there for as long. Pages, questions and the others' turns have it by themselves |
| W, S, A, D | *seen with him:* he walks where he looks, back, or aside to the left or right, two keys together between them, for as long as the key is held: he stops where it is let go, when there is something to see or when the points run out. The mouse turns him on the way. A door, a low wall or a ladder asks for a second press |
| Q and E, held | *seen with him:* look round the corner on his left or right, 3 points, or in at the shut door before him, opened a crack, 6 points; let go he is back. The wheel is how far; at a door the other of the two shuts it, X opens it |
| Wheel, or H | *seen with him:* crouch, walk or run |
| O, Shift+O | the next in the order of play, or the one before, as if pointed at |
| Tab, during a question | the next answer, as if pointed at; Space gives it |
| W A S D, arrows, screen edges, middle drag | *from above:* pan |
| Q and E, right drag; wheel | *from above:* turn the camera; zoom |
| Home, F | back to the soldier |
| M | from above to plan with a click, or back to his eyes: a tap changes it and is remembered (also in the options), held it shows the other view for as long |
| | *With him,* which is how it begins: when his turn ends his picture shrinks to its quarter and all four of yours are seen while others act, each with only what he sees himself; whoever is up next, or is asked for a reaction, has the whole screen. The camera sits behind his head and the mouse looks for him; how fast is in the options. Only what he sees himself is in the picture |
| F11 | window or fullscreen |
| Escape | back out, or the menu: options, controls, restart, quit, credits |

## Layout

`rules/Hexcom.Rules` is the game without the picture: it never refers to Godot, and its tests are beside it. `game/scripts` draws and plays it:
`battle` puts a raid together, `site` is the outpost, `soldiers` the figures, `fx` marks, effects and sound, `hud` the interface.
[docs/api.md](docs/api.md) is what the rules offer.

```bash
dotnet test rules/Hexcom.Rules.Tests --nologo
```

## Pictures and bots

Every change to what is seen is checked with a picture. `run.sh` draws muted on a desktop nobody sees (`tools/unseen.py`), not at all while somebody plays, and gives up after some seconds:

```bash
bash run.sh 60 --scenario firefight --shot E:/somewhere/out.png      # one moment, one picture
bash run.sh 280 --auto --seed 11 --shot-every 1 --shots E:/somewhere # a bot plays, a picture each second
bash run.sh 110 headless --auto --seed 11                            # a whole match in seconds, no window
bash run.sh 75 --scenario firefight --auto --size 4k --measure       # frame times and hitches; --trials finds what costs them, --stalls (with --auto --read 6: a raid from the briefing) says what was in every frame over 25 ms, and how long the loading took
bash run.sh 60 --scenario shot --seed 3 --hand-test                  # made-up mouse and keys through a turn; `--free-test --doors --peek --throws`: grenades aimed by the hand (or headless, in about four minutes; there only with --camera-watch are shots shown and checked); with --scenario round: a grenade past a corner; with --behind-test: seeing with the soldier; with --step-test instead: walking him by keys (and --over: over walls and through doors), with --ride-test: how evenly the picture moves while he walks (drawn only; --ride-every with --fixed-fps 60: each frame of it, cut round his head), with --four-test: the four views, with --keys-test: the pointer by Alt, and everything by key, with --keys-test: the pointer by Alt, and everything by key
bash run.sh 88 --scenario start --behind --no-hud --size 4k --settle 3 --focus -0.2,-8.2 --yaw 277 --air-test --shots E:/somewhere   # what light in the air costs, one view and four, whoever is up standing there; fire after --air-test: with somebody shooting; --other x,z: one of theirs stands there
bash run.sh 125 headless --free-test --doors --skip-briefing --seed 7 --shots E:/somewhere            # walked by hand through doorways and past corners, he and the lens in every frame (--each-frame prints them); it opens the doors and places the squad itself, so with --skip-briefing
HEXCOM_FIRST=1 bash run.sh 118 --free-test --doors --friends --skip-briefing --seed 7 --shots E:/somewhere   # past one's own people in a corridor and a doorway, standing and kneeling, drawn; with --narrow: where one has to make room; --from-ahead: pictures from beyond the friend, for looking and not for measuring. --measure takes no pictures, for the frames of a real clock
bash run.sh 60 --auto --scenario firefight --sound-check             # what is playing, printed; nothing is heard
bash tools/sound/test.sh shots/raid.wav                                 # a minute of a raid to listen to; --with-him: what one of ours hears
bash run.sh 60 res://scenes/GridDemo.tscn --views yard,hall,dark --shot E:/somewhere/grid   # the grid on the ground with staged people; --size 3840x2160, --time, --slide 8
bash run.sh 40 --quit-test briefing                                  # leaves at a bad moment, for a clean end: briefing, or with --skip-briefing: menu or close
```

Moments for `--scenario`: `start contact shot aiming burst overwatch watching remembered grenade smoke reaction firefight inside indoors core debrief account ago round ambush within power short lost heard stranger signs lean vault barrier window wounded bled spent second` (the last three with `--film-vaults`: pictures of him going over it; `--film-ducks`: of whoever ducks). `--film-shots` with `--scenario shot --fixed-fps 60`: shots and what they hit, frame by frame, into `--shots`. `--unseen-test` with `--scenario shot --fixed-fps 60 --headless`: whether anything drawn or heard of a shot leads back to somebody unseen. More flags: `--at-round N`,
`--shot-when "Being watched?"` (the picture waits for a label), `--tip see` (a tip by its name, for a picture), `--read N` (with `--auto`: through the briefing, begun N seconds after it is ready), `--careful`, `--switch`, `--behind` (see with the soldier), `--camera-watch` (with it: how it moved, frame by frame; best `headless --fixed-fps 60`),
`--look slate` (the proposed screen of about 2060, playable; `visor`: the other one, a picture only; `now,slate`: a picture of each in one start), `--smoke-first` (bots that creep, cut the power, throw smoke), `--smoke x,z` (a cloud for a picture; with `--as-gas` gas, at the feet of whoever is up), `--skip-briefing`, `--way gap|gate|rear|pad`, `--again N` (try again N times), `--difficulty easy|normal|hard`, `--force trainees|specialists`, `--no-hud` (nothing but the place and the people), `--rigid` (kit that does not swing, cloth without new folds), `--msaa` (edges as they were before, to compare), `--reach a|b|c` (how the walking range is drawn), `--range` (as if Z had been pressed), `--speed N`, `--rounds N`, `--size 1080|4k`, `--hover x,z`, `--focus x,z`, `--yaw`, `--pitch`, `--zoom`.
