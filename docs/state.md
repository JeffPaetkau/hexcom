# Where it stands (1 January 2027, 10:40 PM)

**The game close to classic XCOM 2 is playable from briefing to debrief**: `play.cmd`. What it is: [design.md](design.md). Jeff has not seen it yet.
The game before it (his own eyes, initiative, walking by hand) and this file as it was then are on tag `tonight-joined-14h`.

**Version fifteen (tag `tonight-joined-15`)**
- Our turn and theirs, free switching, 100 AP each; whoever one sees all see; half and full cover with shields; guards unaware, suspicious or alerted, each for himself; the squad begins hidden.
- Camera from above (Q E, middle mouse, W A S D, wheel; C and F roofs). Left click chooses, right click goes. Grid, blue and yellow border, red and yellow ground where he would be noticed.
- Action shots (every kill of ours, two shots in five), an option switches them off. Soldiers take cover, step out to shoot and go back.
- Sharp sun shadows, light thrown back by the ground, an edge of light on soldiers, new roofs.
- Checked: `tools/check.sh` 16 of 16 on the branch, 14 of 16 on master with the computer busy (444 rules tests, 7 hand tests, 3 raids by mouse, 3 by the bot); a drawn raid with seed 21 in two pieces.
  The two: *camera*, a house opens and shuts again for 0.03 s when the pointer goes to and fro over it, in 2 of 4 runs, not mended; *briefing*, all steps passed but the engine reported a texture made twice
  at the start, once in 4 runs, only ever seen without a picture, cause not known.
- At 4K in a firefight 60 frames a second in 18 of 20 readings; card 14.3 ms on average, 16.7 at worst.

**Known**
- A man in cover at a shut door may stick through it with back and pack; rifles up to 15 cm into slanting walls (being mended on `xcom-soldiers`).
- During an action shot nothing says hit or miss (being added on `xcom-hud`).
- Two single hitches of 141 and 66 ms in a firefight at 4K, cause not found.
- Nobody has listened to it.

**The new game, measured on 2 January 2027** (branch `xcom-rules`: team turns, shared sight, three states of a guard, cover, a station that does not calm down after a loss. 200 raids by the careful bot, trainees, Normal; a figure for
all of them is good to 7 points, one for a single way in to 14)

| | |
|---|---|
| Won | 52 % with the cheaper run and guards who run less (xcom-rules 044f78a0): by the gap 70, over the rear wall 48, by the pad 72, by the gate 18. Before that 58 %: 68, 62, 76 and 26. The rows below are from before |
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
