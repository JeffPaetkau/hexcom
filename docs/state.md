# Where it stands (2026-12-27, morning)

One raid is playable from briefing to debrief: `play.cmd`. Four equal trainees against equal guards; "Specialists" in the briefing keeps the old
squads. 274 rules tests pass. At 4K on Jeff's PC it holds 60 fps in both cameras; the graphics card uses 10 to 16 of 16.7 ms, tightest indoors from
behind the soldier, where the picture is drawn a little coarser (0.50 for 0.55) after some seconds at 55 to 58. When time is short, scenery gives way
before soldiers.

**What Jeff said after finishing the raid (2026-12-26, evening, Normal).** Difficulty about right: keep it there. The confusion over who is where
and who knows what feels like a real operation: do not explain it away. Too cartoonish in look, sound and movement: **photorealism is the focus**, see
[look.md](look.md), and **the soldiers matter more than the setting**. Different speeds and abilities, or a loadout screen, come later.
Time must be felt to pass when others act unseen.

**New since then, not yet judged by Jeff**
- The station from scans; both armies in cloth and real kit with one service rifle; eleven faces.
- Movement from recordings (walk, run, limp, falls, idling); trained aim and ready positions. Drawn speed is capped at human pace.
- Gunfire and steps from recordings, with distance, walls and echo. No stings, music off.
- A sober screen with a mission clock that runs on while others act unseen.
- Quiet ways, in the rules only (branch `quiet`): knife, silenced pistol, gas, and time to stop a guard who has just seen one of us. Each has a switch in
  `RuleBook.Quiet`. The picture, the panel and the sound do not show them yet: see "Quiet ways" in [api.md](api.md).
- The camera behind the active soldier (M; the free one is the default). A guard not in sight now is a veil in the shape of a soldier.

**How hard it is.** On Normal a bot wins 81 of 160 raids with trainees (83 in the version Jeff finished) and loses 2.8 of 4 soldiers a raid.
Easy and Hard with trainees: 115 and 22 of 160. The bot compares versions; it does not say how hard the game is for a person.

**Known and left**
- The climb, the throw and the sideways fall are worked out by hand, not recorded (no clip shows them).
- Loading: the briefing answers after about 3 s and the raid can begin after 11 to 13 (14 the first time after a new build: how the clothes hang is
  then kept in `user://worn`). The longest standstill meanwhile is half a second, seldom one; 0.3 was the aim. It is the engine taking in what the other
  thread has just made, the ground last: putting the outpost in piece by piece did not shorten it.
- Standing still, a man may be up to 14 cm inside what he crouches against (the water tank).
- The camera behind him loses him for up to half a second behind a rock or a corner he stands right against, while it goes round; whoever is watched is
  off the free picture in 3 % of frames.
- Swinging kit and folding cloth are off (`--lively`): too dear at 4K. The camouflage on the green army's knees is drawn out, seen only from near.
- At 4K a few frames of 33 ms and more with the game idle: between the card and the screen, cause not found. In a whole raid the longest is 70 ms, when
  the first round begins; the 135 ms in `--measure` runs are the measuring's own (a scenario taken up in the middle, a memory clean-up at the end).
- Voices and radio, wind, generator, explosion, doors, bullet hits, glass and cloth are still made by formula. Real ones need new downloads.
- No person has listened to the sound or tried the camera behind the soldier for a whole raid.
- On overwatch, the player is not told why no shot was offered at somebody who crossed the arc.

**Waiting for Jeff's word**
- A real health bar on every guard in sight.
- Morgan's files on GitHub. They are in `game/assets/soldiers/morgan` on Jeff's PC only (the repository is public; git ignores them). Without
  them he is a plain figure; `art/characters/tactical/morgan.sh` makes them again.
- Whether a frag at 45 points (it was 30) is right: on trial since 27 December. (One shot out of turn a man: settled, yes.)
- Whether the silenced pistol is too good: in two raids played by hand it was fired three times at guards
  who suspected nothing or had just been startled (68 to 85%), and each time the man went down unheard. `QuietRules.DeadlyMetres` (15) is the number to turn.
- Overwatch suggesting to hold while the raid is a secret; the gate as the hard way in; about 19 rounds a raid.

**Ways back** (git tags): `before-photoreal` is the version Jeff finished; `before-peeking` and `before-open-ground` are older layouts and rules.
`tonight-joined-1`, `-2` and so on are the stages of the night of 26 December (on Jeff's PC).

**The play-test tool** is on branch `play` (`tools/play`): it plays a raid in text with only what the screen tells. Worth more than any number
of bot matches. Merge the build into it before each round.
