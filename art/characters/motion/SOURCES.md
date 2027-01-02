# Recorded movement: where it comes from

What the soldiers do with their legs, hips, shoulders and heads is taken from recordings of people. `extract.py` reads the recordings below and writes
`game/assets/soldiers/motion/motion.json` (strides, starts, stops, standing, ducking, kneeling) and `throws.json`. The recordings themselves are not in the repository.

    <venv python> -I extract.py          # writes motion.json, says what it found
    <venv python> -I stick.py out.png file.bvh from to [frames] [bearing]     # the recording itself as a stick figure, to compare with

## Credits

**Carnegie Mellon University Motion Capture Database** (`cmu`, `cmu_stand` below). Free for use in research and commercial projects.
> The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217.

As BVH files by Bruce Hahne (cgspeed.com), "free for use in research and commercial projects worldwide"; copies from
https://github.com/meshula/cmu-mocap (`data/<subject>/<subject>_<trial>.bvh`).

**100STYLE** (`*_ID` below), CC BY 4.0, https://creativecommons.org/licenses/by/4.0/ .
> Ian Mason, Sebastian Starke, Taku Komura: Real-Time Style Modelling of Human Locomotion via Feature-Wise Transformations and Local Motion Phases (2022).
> https://www.ianxmason.com/100style/ . Changed: cut into single strides, starts and stops, scaled to our skeleton, averages taken out.

## Fetched on 26 December 2026

With Jeff's yes to about 25 clips of this kind from this place, into `E:/hexcom-wt/material/mocap/cmu` (outside every repository). All CMU, terms as above.

| Trial | What it is in the CMU index | Bytes | Used for |
|---|---|---|---|
| 127_05 | run to quick stop | 296071 | looked at, not used |
| 127_25 | run jump over | 179741 | looked at, not used |
| 127_33 | run over | 159863 | looked at, not used |
| 131_01 | start walk stop | 755317 | looked at, not used |
| 136_09 | walk crouched | 858754 | crouched walk |
| 139_02 | shifting weight | 705155 | waiting |
| 139_07 | poking around on the ground | 388409 | going down and getting up |
| 139_29 | sneaking | 1598157 | crouched walk |
| 143_02 | run to stop | 161812 | jog |
| 143_03 | start to run | 184528 | looked at, not used |
| 143_32 | walk | 588420 | walk |
| 16_17 | walk, 90-degree left turn | 390154 | looked at, not used |
| 16_35 | run/jog | 125846 | jog |
| 16_55 | run | 140622 | run |
| 35_17 | run/jog | 129702 | jog |
| 40_07 | climb, step over, jump over stepstool | 5201549 | getting over something |
| 69_16 | turn in place | 845153 | how head, chest and hips share a turn |
| 77_01 | looking around | 836011 | crouched, going down |
| 77_09 | duck to avoid flying object | 762500 | ducking from a hit or a near miss |
| 77_10 | careful run | 529460 | jog |
| 77_14 | careful creeping | 761466 | crouched walk |
| 77_28 | careful walk | 2235587 | walk |
| 90_16 | fall on face | 551121 | no longer used: how long a fall takes was compared with it |
| 90_17 | banana peel slip | 458962 | looked at, not used |
| 90_18 | rug pull fall | 301072 | no longer used, the same |

## Fetched for the throw

With Jeff's yes to 15 files, into `E:/hexcom-wt/material/mocap/cmu_throws` (outside every repository). All CMU, terms as above. What they are is said here as they look, not as the index has it.

    <venv python> -I extract.py throws   # writes throws.json alone: `THROWS` in there says from when to when, and which way it goes

| Trial | What is in it | Bytes | Used for |
|---|---|---|---|
| 111_33 | a throw with a step through | 1568927 | looked at, not used: the second best for far |
| 113_24 | a throw with a step through | 842904 | looked at, not used: slow |
| 124_01 | baseball pitch | 491121 | **throwing far, with a step** (2.78 to 4.35 s, leaves the hand at 3.63) |
| 124_02 | baseball pitch | 997741 | looked at, not used: lower arm, same step |
| 124_12 | underhand throws | 1121207 | **throwing underhand** (0.35 to 2.05 s, leaves the hand at 1.32) |
| 124_13 | underhand pitch | 657464 | looked at, not used: a whole turn of the arm |
| 141_10 | a loose throw | 390087 | looked at, not used |
| 141_11 | a loose throw | 527003 | looked at, not used |
| 143_20 | a throw with the left hand | 496267 | looked at, not used |
| 143_22 | throws with the left hand | 827960 | looked at, not used |
| 15_12 | many things one after the other, a throw among them | 6866829 | **throwing half far and from the knee** (26.55 to 28.25 s, leaves the hand at 27.42) |
| 33_01 | throwing and catching a ball | 2051400 | looked at, not used: both boots side by side, out of the wrist |
| 33_02 | throwing and catching a ball | 984730 | looked at, not used |
| 34_01 | throwing and catching a ball | 2044414 | looked at, not used |
| 34_02 | throwing and catching a ball | 980416 | looked at, not used |

Taken: hips, chest, head and both arms, each by where it points. Made by hand in `Throwing.cs`: the grenade out of its pouch, the pin, the way back to the rifle and where the boots go; less than recorded there: how far he
turns away and bends after it, and the step; more: he leans back and his arm goes higher, since a ball is thrown flat and a grenade is not.

## Already on this PC

People waiting (`idle` in motion.json): CMU 137_28, 137_41, 111_28, 113_21, 18_08, 40_10, 40_11, 82_08, and 139_02 from above.

Getting over something (`over`): the order and what the trunk does besides from CMU 40_07, one step up, over and down, 48.5 to 51.3 s; where hands, knees and boots go is worked
out for the height of the thing in `Crossings.cs`. Of the recording its push and pause also time the ladder. Reaching down (order of chest and hips): 139_07.
Going down is not recorded: a man shot falls as a limp body does, worked out in `Collapse.cs` from the pose and speed he had.
Limping (`limp`): LimpLeft_ID, LimpRight_ID, DragLeftLeg_ID and DragRightLeg_ID of 100STYLE, in `100style_idle` below.

In `E:/hexcom/art/characters/sgt_morgan/assets/mocap`: CMU 35_01 and 82_08 (walk), 111_28, 137_41, 140_06, 18_08 (standing); 100STYLE `*_ID` takes (single
strides, most starts and stops, one stretch of standing). `motion.json` names the take each piece came from.

Subject 143 and the trials 77_09, 77_10 and 77_14 were filmed at 60 frames a second although their files say 120; `extract.py` puts that right.

## Mixamo (not in git)

Fourteen recordings from Adobe Mixamo lie outside the repository (`E:/hexcom-wt/material/mocap/mixamo`, terms in SOURCE.txt there). They may be used in the game but not given away on their own, and this repository is public: neither they nor motion taken from them are committed. `fbx_joints.py` and `mixamo.py` make `game/assets/soldiers/motion/local/reload.json` from the three reloads; without it the reload made by hand (`Actions.Reload`) is played.
