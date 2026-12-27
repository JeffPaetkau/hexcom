# Where it stands (2026-12-26, midday)

One raid is playable from briefing to debrief: `play.cmd`. 256 rules tests pass. At 4K on Jeff's PC it runs at 59 fps on average, 46 to 52 in
the first seconds; graphics time is nearly used up (15 to 16 of 16.7 ms), so anything added must be saved elsewhere.

**For Jeff to judge** (all marked [ours] in design.md): overwatch suggests holding while the raid is a secret; the gate as the hard way in;
Normal's difficulty; about 16 rounds a raid, longer than the 8 to 14 aimed at; smoke; which of the three reach styles in the options.

**How hard it is.** A bot wins 83 / 71 / 31 % on Easy / Normal / Hard (112 raids each); by the gate on Hard about one in nine. A play-tester who
thinks won 4 of 6 on the first builds and 3 of 8 since. The bot compares versions; it does not say how hard the game is for a person.

**Known and left**
- Nobody has listened to the sound: only levels, timing and spectra were measured. `bash tools/sound/test.sh out.wav` writes a minute of it to listen to.
- A real mouse has not been tried; everything was clicked with made-up events. Most worth trying: right button held, Escape, let go, resume.
- One frame of 30 to 65 ms as the first turn opens, and single ones of 50 to 86 ms in a big fight.
- On overwatch, the player is not told why no shot was offered at somebody who crossed the arc.
- Crossing the yard from the gate under overwatch is what loses that raid: look at the cover there, not at the guards' aim or the relief.
- The third trooper's head never appears: only two are off duty.

**After Jeff's first evening with it (2026-12-26).** Low walls are vaulted and not walked through; somebody alert knows of a man within 4 m all
round him; the siren dies away; Morgan is the real model. His files are in `game/assets/soldiers/morgan` on Jeff's PC only (git ignores them: the
repository is public and Jeff has not said they may be published); without them he is the plain figure. `art/characters/tactical/morgan.sh` makes
them again.

Waiting for Jeff's word: a real health bar on every guard in sight; Morgan's files on GitHub.

**The morning of 2026-12-26, after more of Jeff's play.** Grenade and smoke are grey without the points. Z shows how far a soldier can shoot and
see. A guard once recognised and now out of sight is always one faded figure. Jeff: "Movement seems about right. Seeing seems too short", so the
yard, pad and gate were opened up (git tag `before-open-ground` is the old layout). Outdoors a line within 50 m went from 21 to 26 % for
men who did not choose their spots against each other. The bot now wins 59 % on Normal instead of 69 (160 raids each). Then, at Jeff's word ("do both"): the **free turn** at the end of a move towards one newly
seen guard (106 of 160 won), and **peeking** past corners and low walls (83 of 160; git tag `before-peeking`). Most of that drop is the guards
choosing corners; if Jeff finds it too hard, make them do so less and leave the player's peeking alone. For the bot, peeking hardly changed how much is
seen (45 % of guards who come up on a move are gone at its end). Shins and feet still clip into walls in tight places while leaning.

**Jeff finished the raid (2026-12-26, evening, Normal).** Difficulty about right: keep it there. The confusion over who is where and who knows what
feels like a real operation: do not explain it away. Too cartoonish in look, sound and movement: **photorealism is the focus**, see [look.md](look.md).
Different speeds and abilities come later: the raid is to be fought by equal trainees first. Time must be felt to pass when others act unseen. On
trial: the camera behind the active soldier (key M, or the options; the free one is still the default), so that the player sees about what he sees.

**The play-test tool** is on branch `play` (`tools/play`): it plays a raid in text with only what the screen tells. Worth more than any number
of bot matches. Merge the build into it before each round.
