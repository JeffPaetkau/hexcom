# Where it stands (2 January 2027, 0:30 AM)

**The game close to classic XCOM 2 is playable from briefing to debrief**: `play.cmd`. What it is: [design.md](design.md). Jeff has not seen it yet.
The game before it (his own eyes, initiative, walking by hand) and this file as it was then are on tag `tonight-joined-14h`.

**Version fifteen-b (2 January 2027, 0:30 AM, tag `tonight-joined-15b`)**
- Our turn and theirs, free switching, 100 AP each; whoever one sees all see; half and full cover with shields; guards unaware, suspicious or alerted, each for himself; the squad begins hidden.
- Camera from above (Q E, middle mouse, W A S D, wheel; C and F roofs). Left click chooses, right click goes. Grid, blue and yellow border, red and yellow ground where he would be noticed.
- Action shots (every kill of ours, two shots in five) with who fires, the chance and what came of it; an option switches them off. Soldiers take cover, step out to shoot and go back.
- Sharp sun shadows, light thrown back by the ground, an edge of light on soldiers, new roofs.
- Checked on master: `tools/check.sh` 16 of 16; drawn: a whole raid with seed 12 (won, no fault), the action-shot test 14 of 14. At 4K in a firefight no frame over 38 ms after the loading.

**Known, from two raids played by hand on fifteen (both won, five of ours down); all being mended for 15c**
- Guards shoot out of turn and no card says so: four of the five casualties. Somebody only suspicious answers with an aimed shot.
- Chances that are not true: an ambush on somebody who stops early (100 %, hit the rock); a first shot through glass (86 %, can only break it).
- The station is too passive: after a man down most posts calm down again, the siren came in round 17. A suspicious guard may stand still for five rounds.
- No warning at a doorway nobody has looked into. "Nobody we know of would notice" with a guard in plain view.
- Running saves 3 points in 39 and costs the next turn's aim. Orders have to wait while one of ours walks. Containers hide the chosen man.
- The brown puff over the squad as a raid starts is still there (its cure was not in, though reported). A grenade indoors gets an action shot of the roof, with nobody in it.
- Sandbags and bare rooms look cheap in action shots (Site builder). Nobody has listened to the sound.

**The new game, measured on 2 January 2027** (branch `xcom-rules`: team turns, shared sight, three states of a guard, cover, a station that does not calm down after a loss. 200 raids by the careful bot, trainees, Normal; a figure for
all of them is good to 7 points, one for a single way in to 14)

| | |
|---|---|
| Won | 58 %: by the gap 68, over the rear wall 62, by the pad 76, by the gate 26 |
| Rounds | 22 on average, nine raids in ten are over after 30; three of the 200 were still undecided after 40 |
| Shots at ours a round, once the fight is on | 0.9 (0.6 in their turn, 0.3 out of it); more than three in 3 rounds of 100 |
| Guards who fire in an enemy phase, once the fight is on | 0.5; none in 56 %, one in 34 %, more in 9 % |
| Guards alerted 0, 1, 2, 3, 4, 5 rounds after the first shot | 3.2, 4.5, 6.0, 7.2, 7.4, 7.5 |
| Alarm | in 168 raids, 92 of them won, in round 8 on average; without it 24 of 32 |
| Down at the end | 2.5 of ours, 4.4 of theirs |

   *The gate is the bot's doing.* In all 50 of its raids (of the 200 on 1 January) nobody had noticed anything before the bot itself opened fire, in 42 of them in
   round 3, on the sentry from about 20 m; in the five lost ones that were read it then went in by the gate one by one against men who were waiting. On all six nights worked out a crouching soldier has
   a way that nobody would notice, if he judges rightly where each will look a turn ahead: within reach of the sentry with a knife in round 3 to 6, inside the fence in round 3 to 6, at the core in round 7 to 10, about as by the other ways. So nothing was changed there. What the gate is worth to
   somebody who goes quietly has not been measured: the bot cannot do it.

**To be judged by Jeff**
- All numbers marked [trial] in design.md: cover 20 and 40, noticing at 12 and 25 m, shared sight 40 m.
- Another hour for the raid: night under floodlights (`--air night`), as a picture so far.
- How often action shots come. Whether the silenced pistol is too good (`QuietRules.DeadlyMetres`, 15).

**What Jeff said that still holds**
- After finishing the raid on 26 December: difficulty about right; the confusion feels like a real operation, do not explain it away; too cartoonish, **photorealism is the focus**, soldiers before the setting; time
  must be felt to pass. Different speeds and abilities, or a loadout screen, come later.
- 27 and 28 December: a real health bar on every guard in sight; kills shown at once, less theatrical; quiet kills wanted; nobody walks through anybody; running must not be easier than fighting; the exact year does
  not matter, the feel of science fiction does. Test windows disturb them on every screen.

**Known from before and left**
- Loading: the briefing answers after about 3 s, the raid can begin after 11 to 13. Morgan's thin aerial comes and goes at 14 m.
- Sound is cut from recordings. Real explosion, steel, ricochets, shouts and siren only where `game/assets/sound/local` is (Jeff's PC); list in `game/assets/sound/SOURCES.md`.
- Voices: Chatterbox in `E:/hexcom-wt/material/voice`, 32 lines; waits for Jeff's ear.

**Ways back** (git tags): `tonight-joined-14h` the old direction at its best; `before-photoreal` the version Jeff finished.
