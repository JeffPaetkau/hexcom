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
| Left click on one of ours or his picture, F1 to F4, Tab, Shift+Tab | choose him, the next, the one before; twice: the camera goes to him too |
| Right click on the ground | send him there |
| Right click on a shut door, the core, a panel or the generator switch | use it; if it is further off he goes there first, for one price |
| Right click on a hex of a way out, once the core is yours | asks: go and leave, or only go there |
| Left click on an enemy or his head in the row | aim at him; Space or a second click fires, Tab is the next one |
| Right click while aiming | back out of it |
| 1 2 3, or the bar | the weapon's modes: snap, standard, aimed or burst |
| 4, 5 | overwatch, ambush (also V, B). While nobody knows of the squad the game does not stop to ask about a shot when a guard walks into view: for a surprise shot, set one of these beforehand. Whether to get down before he sees one of ours is still asked |
| K, P | knife, silenced pistol |
| 6, 7, N | grenade, smoke, gas (also G, T), and a left click throws. With a shut door in reach it goes in there, and the door is pulled shut: the same key again is an ordinary throw, a third time puts it away. The line in red ends at what is in the way |
| Shift, held with one of them in hand | it still lands where the cursor was, and the cursor now chooses the place to throw it from: whether it clears from there, and a click goes there with it in hand |
| 8 (or R) | reload |
| 9 | crouch or stand up, for points. Held, or with the pointer on its button, it only shows how far he would get then |
| 0 | call it in |
| X | the thing in reach: door, core, panel, switch, way out |
| Space | confirm, or take the suggested answer; held while things happen, hurries them (a walk becomes a run) |
| Backspace, or End turn | end the turn for all four; while anybody can still do something it asks once more |
| Ctrl | show everything that is known |
| Z | how far he can shoot and see, from here or from the end of the move pointed at: a tap switches it, or hold it |
| L | the log |
| H | standing: walk or run. Crouching he sneaks, and there is no other pace; with the core he walks |
| Tab, during a question | the next answer, as if pointed at; Space gives it |
| W A S D, arrows, screen edges | push the camera (Shift: faster) |
| Q, E | turn it an eighth of a circle; held it goes on |
| Page Up, Page Down | tilt it while held: the camera goes up and looks down more steeply, or comes down and looks flatter |
| Alt held, and the mouse moved | turns and tilts it freely, without a click; the middle button held does the same |
| Wheel | nearer and further, from 8 to 45 metres: the nearer, the flatter it looks |
| Home, or a double click on the ground | back to whoever is chosen, and to the usual tilt |
| C, F, or the wheel with Ctrl | all roofs off, and on again: then a house opens where one of ours or the pointer is in it, or somebody behind it |
| Space, Escape or a click during an action shot | back to the camera from above at once. Two shots in five, every kill of ours and grenades among people are cut to; to whoever is first seen it flies, by the one who sees him, and back, and any key ends that; *Action shots* in the options switches it off |
| F11 | window or fullscreen |
| Escape | back out, or the menu: options, controls, restart, quit, credits |

## Layout

`rules/Hexcom.Rules` is the game without the picture: it never refers to Godot, and its tests are beside it. `game/scripts` draws and plays it:
`battle` puts a raid together, `site` is the outpost, `soldiers` the figures, `fx` marks, effects and sound, `hud` the interface.
[docs/api.md](docs/api.md) is what the rules offer.

```bash
bash tools/check.sh                       # everything in under ten minutes: rules, hand tests and three bot raids; also: rules, hands, cuts or auto, and shaders, which draws and waits for the card: nothing else compiles them
dotnet test rules/Hexcom.Rules.Tests --nologo
```

## Pictures and bots

Every change to what is seen is checked with a picture. `run.sh` draws muted on a desktop nobody sees (`tools/unseen.py`), not at all while somebody plays, and gives up after some seconds:

```bash
bash run.sh 60 --scenario firefight --shot E:/somewhere/out.png      # one moment, one picture
bash run.sh 280 --auto --seed 11 --shot-every 1 --shots E:/somewhere # a bot plays, a picture each second
bash run.sh 110 headless --auto --seed 11                            # a whole match in seconds, no window
bash run.sh 75 --scenario firefight --auto --size 4k --measure       # frame times and hitches; --frames adds every single frame, --trials finds what costs them, --stalls (with --auto --read 6: a raid from the briefing) says what was in every frame over 25 ms, and how long the loading took
bash run.sh 400 headless --hand-test --skip-briefing --seed 11        # a turn and then a whole raid by made-up mouse and keys, each answer checked; --turn-only: the turn alone; with --scenario round or knife: a grenade past a corner, the knife
bash tools/lead.sh start NAME --seed 733 --way pad                     # a raid played from outside by words, mouse and keys behind them: then bash tools/lead.sh NAME "key F1" "at 20,-29" say; its orders are kept, and the next start goes on from there; drawn 90: for so many seconds, read 10 in place of a skipped briefing (--read 10), and with HEXCOM_FPS=30 before it "film NAME 40 2" makes a film of even steps
bash run.sh 400 headless --auto --timed --way pad --seed 733           # as long as it takes a player, without drawing; after each of their turns how long it was and for what
bash run.sh 110 --camera-test --skip-briefing --seed 7 --shots E:/somewhere   # the camera by made-up keys, measured in every frame, and orders by the two buttons (also headless)
bash run.sh 110 --auto --action --scenario firefight --seed 7 --shots E:/somewhere   # every shot from near by, with pictures of each and a line that says what it is of
bash run.sh 100 --cut-test --scenario shot --seed 3   # what hands can do during an action shot: nothing but end it
bash run.sh 60 --auto --scenario firefight --sound-check             # what is playing, printed; nothing is heard
bash tools/sound/test.sh shots/raid.wav                                 # a minute of a raid to listen to; --with-him: what one of ours hears; --near: shots and blasts from 2 to 40 m through the lens of an action shot
bash run.sh 60 res://scenes/GridDemo.tscn --views yard,hall,dark --shot E:/somewhere/grid   # the grid on the ground with staged people; --size 3840x2160, --time, --slide 8
bash run.sh 40 --quit-test briefing                                  # leaves at a bad moment, for a clean end: briefing, or with --skip-briefing: menu or close
```

Moments for `--scenario`: `start contact shot pressed aiming burst overwatch watching remembered grenade smoke reaction firefight inside indoors lifting gassed overheard tower core debrief account ago round ambush within power short lost heard stranger signs lean vault barrier window wounded bled spent second` (the last three with `--film-vaults`: pictures of him going over it; `--film-ducks`: of whoever ducks). `--film-shots` with `--scenario shot --seed 1 --fixed-fps 60`: every effect from two to six metres, in the sun and indoors, frame by frame into `--shots`, and what it cost the card; `--only muzzle,blast` for some of them. `--unseen-test` with `--scenario shot --fixed-fps 60 --headless`: whether anything drawn or heard of a shot leads back to somebody unseen. More flags: `--at-round N`,
`--shot-when "Being watched?"` (the picture waits for a label), `--tip see` (a tip by its name, for a picture), `--raid-log FOLDER` (the raid in words, as every raid somebody plays is told in `user://raids`, the newest ten), `--read N` (with `--auto`: through the briefing, begun N seconds after it is ready), `--careful`, `--switch`,
`--smoke-first` (bots that creep, cut the power, throw smoke), `--smoke x,z` (a cloud for a picture; with `--as-gas` gas, at the feet of whoever is up), `--skip-briefing`, `--way gap|gate|rear|pad`, `--again N` (try again N times), `--difficulty easy|normal|hard`, `--force trainees|specialists`, `--air late|night` (two other hours, to look at; or any setting of sun and air: `Tries.cs`), `--no-hud` (nothing but the place and the people), `--rigid` (kit that does not swing, cloth without new folds), `--msaa` (edges as they were before, to compare), `--range` (as if Z had been pressed), `--speed N`, `--rounds N`, `--size 1080|4k`, `--hover x,z`, `--focus x,z`, `--yaw`, `--pitch`, `--zoom`.
