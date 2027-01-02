# Where it stands (2 January 2027, 1:50 PM)

**The game close to classic XCOM 2 is playable from briefing to debrief**: `play.cmd`. What it is: [design.md](design.md). Jeff played 15f on 2 January 2027: "Overall much closer to the game I want to build." On Easy, "about right in that context" (a first mission with recruits). Next, by their choice: make this one raid really good.
The game before it (his own eyes, initiative, walking by hand) and this file as it was then are on tag `tonight-joined-14h`.

**New in fifteen-i (2 January 2027, 1:50 PM, tag `tonight-joined-15i`)**: mends from Jeff's raid with 15h (Easy, rear wall, won in round 10).
- Q and E, Page Up and Page Down the other way round.
- The view stays with whoever was sent off with his last points until he has arrived; Tab, F1 to F4 or a click asks for another meanwhile.
- **Whoever watches is drawn looking along his cone.** Beside a wall he turned his back or shoulder to it; the rules had him right. In one raid 8 of 11 were drawn wrong, now none (`--hand-test --wall-watch`; the stand-in figures of
  the other headless tests cannot show it).
- **An open door is its frame and its slid leaves, not the gap**: through the gap it is the floor behind that is meant. Before, a click there shut the door.
- A shot through a thin wall within a house says "Through the inside wall: half the damage", not the name of the building.
- **Reloading from recordings**: the magazine is drawn, falls and stays, a new one comes from the pouch. The movement is in `game/assets/soldiers/motion/local/reload.json`, from Mixamo, so not in git: copied by hand into each
  checkout the game is built from; without it the movement made by hand plays. A hand is on the door before it moves.
- Checked on master: `tools/check.sh` 28 of 28, no second tries; a whole raid drawn, seed 20493, lost in round 13 (the bot; four down, two of theirs), no fault, a picture of each of its 23 action shots looked at. Reloading seen on film from near by, not in that raid.

**New in fifteen-h (2 January 2027, 1:05 PM, tag `tonight-joined-15h`)**: the larger wishes from Jeff's first raid.
- **Guards use the points they have**: the three in ten who froze at the first sight of ours are gone. Who sees one of ours in his own turn stops and plans again: shoots, gets behind cover or out of the line, or calls. One who
  expected nobody stares for 20 points first, so at a door from 1 to 3 m ours still fires first. In 200 raids nobody ended a turn in plain sight with points for anything better (before: 227 times).
- **Cover by quarters**, by the share of the side that is hidden: 10, 20, 30, 40 points. Shields fill by quarters. A door, shut or open, is no cover; the card says when a hex is in front of one.
- **Doors at arm's length**; going there and opening, taking, switching is one order with one price. So is "Go and leave", once the core is ours. Hexes one can still leave from this turn are light green, the top line gives the turns,
  ending the turn asks once if somebody could leave.
- **Throws from recordings** of people (15 CMU clips, SOURCES.md): far, half far, underhand, from the knee. Hands keep off furniture, boots stand on indoor floors.
- **First sight is a flight** there and back along his line of sight, with a line between the two and words; where no way is clear, a cut. No grenade cut for somebody behind a wall.
- **Each raid played is logged** in `user://raids`, the newest ten.
- Won by the careful bot: Easy 69 of 100 (15f: 68; theirs shoot seven points worse there, nothing else), Normal 72 of 200, 36 % (15f: 51 %; by the gap 40, rear wall 38, pad 56, gate 10), Hard 5 of 37.
- Checked on master: `tools/check.sh` 27 of 27, no second tries; a whole raid drawn, seed 21, won in round 22, two out and two down, no fault, its 24 action shots looked at. At 4K mostly 55 to 60 frames a second with other runs going on, two dips to 50.

**New in fifteen-g (2 January 2027, 11:45 AM, tag `tonight-joined-15g`)**: mends from Jeff's first raid.
- Tilt without the middle button: Page Up and Page Down, or Alt and the mouse; Home sets it back; Q and E leave it. A middle button that drops out for a moment goes on.
- The grid at half strength, with an option: off, faint, normal, strong.
- Stance first, pace with it: 9 crouches or stands up, held it shows how far one would get; H walks or runs, standing only; crouching he sneaks.
- A way out holds only hexes one can leave from (the border took in half of hexes that did not count); one step outside, the button says so. Who carries the core cannot choose to run.
- Shields stand along their edge of the hex, never turn to the viewer, and have a bar on the ground.
- Checked on master: `tools/check.sh` 25 of 25, no second tries. It now has a check for broken shaders, which only a drawn run finds. A whole raid drawn, seed 733, won in round 31, two out and two down, no fault; 23 of its action shots looked at. 4K not measured.

**New in fifteen-f (2 January 2027, 9:50 AM, tag `tonight-joined-15f`)**
- **Their radio overheard**: after the alarm or once the core is out, one line at the end of their turn with what was ordered (close this way out, follow them from there), if one of ours has a set or is near one, or within earshot. No places, no answers.
  The ways out show the metres to walk and "they were sent here".
- **Power cut first has its price**: all suspicious at once and warier for good, lamps, one goes to look at the core, relief after 5 rounds instead of 10. Won by the careful bot 30 % with it, 38 % without (80 raids each).
- Every hit in an action shot is seen, head and shoulders, or there is no cut. Smoke does not show through walls. Cards: why one hit will not do, who hears him running by, gas behind a door. No "shoot?" while all four are hidden,
  unless the man was set to overwatch or ambush.
- 51 % of 200 raids won by the careful bot. Checked on master: `tools/check.sh` 21 of 21, no second tries. A whole raid (seed 733) drawn and looked at on the branch, not on master: that run was stopped for Jeff to play.

**New in fifteen-e (2 January 2027, 8:15 AM, tag `tonight-joined-15e`)**: small mends. No black gap between jacket and trousers (new in 15d); the pane broken with the butt, its lower edge swept clear, then the climb; nobody
raises his muzzle when he turns beside a wall unless it would hit; falls that do not end on knees and face; the briefing page holds 60 frames a second once loaded. Checked on master: `tools/check.sh` 19 of 19, no second tries;
a whole raid drawn, seed 21, won in round 22, two out and two down, no fault, its 24 action shots looked at.

**New in fifteen-d (2 January 2027, 7:15 AM, tag `tonight-joined-15d`)**
- **A hunted way out**: lifting the core silences the relay. Who is at his post, by a panel or in the building knows that it is gone, not who has it; he says so, the ways out are manned by what was heard last, two follow
  the trail. The card and the briefing say so beforehand. With the power cut first the relay is silent already, and nobody notices.
- **Warnings**: the worst line stands on top and is never cut; no green tick over a room nobody has looked into; "may still fire" without a number for who may have points, nothing for who has spent them before our eyes;
  where a guard looks next, if somebody has watched his beat.
- **Damage as the card says it** (534 of 534 hits): cover costs the chance only; half the damage only through something light with the man wholly behind it.
- Gas and grenades in at a shut door he stands at, pointing anywhere into the room. A window is broken and climbed as one order (X). Who takes the core walks by himself. Overwatch is shown to go on.
- From near by: the knife, its failure as a struggle, the core lifted with both hands, the silenced pistol. Hands fitted to all eight weapons, seven ways of kneeling, gloves of 10,000 triangles.
- Guards with visor, lamp at the temple, pale plate over the crown; new coat; cloth that bends cleanly. Blasts that fill rooms and go out by the doors. The mast and the windsock become see-through.
- Checked on master: `tools/check.sh` 19 of 19, no second tries; a whole raid drawn, seed 12, won in round 28, no fault, its 20 action shots looked at. At 4K in a firefight 58 to 60 frames a second, card about 11 ms.

**Since fifteen-c (2:55 AM)**
- Our turn and theirs, free switching, 100 AP each, the next man may be sent while one walks; whoever one sees all see; half and full cover with shields; guards unaware, suspicious or alerted, each for himself.
- Camera from above (Q E, middle mouse, W A S D, wheel; C and F roofs; O looks at whom the card names). Left click chooses, right click goes. Grid, blue and yellow border, red and yellow ground where he would be
  noticed, an arrow for the way each known guard looks. What stands before the chosen man becomes see-through.
- **Warned beforehand**: who can shoot back, with the chance; who sees it; a room nobody has looked into; half seen.
- **Chances are true**: for where he stands when the shot lands; 0 through glass for a single round; a man whose line is gone holds his fire.
- **The station reacts**: after a man down nobody calms down, two are sent and two more, the alarm about two rounds later. Only suspicious: a snap shot back at most. Guards go to see what they suspect.
- Running costs two thirds of walking, is heard 12 m and allows no aimed shot; who carries the core does not run [ours: otherwise running without fighting wins 35 of 60].
- Action shots with who fires, the chance and what came of it; he is to be seen in 97 to 98 of 100 frames. An option switches them off.
- Their turn: 0.8 to 1.8 s when only known guards walk their beat, 3 to 12 s when something happens.
- Checked on master: `tools/check.sh` 19 of 19; a whole raid drawn, seed 12, won in round 15, no fault. 200 raids watched for anybody knowing what he cannot (`HEXCOM_NIGHTS=1-50`): none.
- At 4K in a firefight 58 to 60 frames a second in 19 of 20 readings, card 10.2 to 12.5 ms on average; single frames of 117 and 57 ms, one of 92 ms around the first door.

- **`tonight-joined-15c2`, 5 AM**: whoever came into or went out of sight under the pointer stood there as a white shell for a third of a second, most of all in an action shot; mended, drawing only. Checked on master: all 17
  hand, cut and bot jobs; the two long jobs of the rules tests ran out of time twice on the overloaded computer, but no rules file differs from 15c, where they passed.

**Known, for 15h**
- Rarely (5 times in 183 raids) a guard still runs up to one of ours and has no points left for a shot. The gate is the weak way in.
- Three doors cannot be opened from beside the frame on one side: front and west door of the command block from inside, north door of the barracks from outside.
- Going to a window, or throwing in at a door, from further off is not one order yet. A throw beside a wall looks tight.
- Still made by hand: being hit; recordings for it are on this computer (material/mocap, those from Mixamo never on GitHub). Reloading while walking was measured, not looked at.
- Somebody in a doorway stands a third of a metre behind the line of the wall, so along the wall he is hidden and a shot does half; to Jeff he looked as if he stood in the open doorway.
- Action shots come as often as they should but have to be much better (Jeff).

**Known since 15f**
- In some action shots of a miss the man shot at is hidden or tiny; the rule covers only hits. 4K not measured again for 15f.
- The first five seconds of the briefing are slow at 4K, about 24 frames a second. Beside a wall without cover somebody standing can still hold the rifle upright.
- Raids by the careful bot can be long: 28 rounds (seed 12), 37 (seed 733); 21 on average.
- Runs of frames of 34 ms in drawn raids, with the card at 5 to 9 ms: cause not known, to be measured on a quiet computer. Single frames up to 84 ms in play.
- Three tests of the minds failed once on a joined state and never again; cause not known.
- The gate by stealth: to the sentry yes, with patience and luck; beyond it nobody has tried. Not seen in a played raid: a knife stroke that succeeds, "Holds fire", the clock in an ambush. Jeff on the sound: "fine for now", they were not attending to it.

**The new game, measured on 2 January 2027** (branch `xcom-rules`: team turns, shared sight, three states of a guard, cover, a station that does not calm down after a loss. 200 raids by the careful bot, trainees, Normal; a figure for
all of them is good to 7 points, one for a single way in to 14)

| | |
|---|---|
| Won | 51 % with 15f (102 of 200: gap 64, rear wall 44, pad 74, gate 22). 52 % on the joined state before it (104 of 200, xcom 03dea207: they hunt whoever has the core, and a round goes through light cover at full worth if any of him shows): by the gap 68, over the rear wall 46, by the pad 72, by the gate 22. In 21 rounds on average. The rows below are from before both |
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
