# Where it stands (2026-12-27, night)

One raid is playable from briefing to debrief: `play.cmd`. Four equal trainees against equal guards; "Specialists" in the briefing keeps the old
squads. 274 rules tests pass. At 4K on Jeff's PC it holds 58 to 60 fps in both cameras; the graphics card uses 11 to 16 of 16.7 ms, tightest
indoors from behind the soldier. When time is short, scenery gives way before soldiers.

**What Jeff said after finishing the raid (2026-12-26, evening, Normal).** Difficulty about right: keep it there. The confusion over who is where
and who knows what feels like a real operation: do not explain it away. Too cartoonish in look, sound and movement: **photorealism is the focus**, see
[look.md](look.md), and **the soldiers matter more than the setting**. Different speeds and abilities, or a loadout screen, come later.
Time must be felt to pass when others act unseen.

**New since then, not yet judged by Jeff**
- The station from scans; both armies in cloth and real kit with one service rifle; eleven faces.
- Movement from recordings (walk, run, limp, falls, idling); trained aim and ready positions. Drawn speed is capped at human pace.
- Gunfire and steps from recordings, with distance, walls and echo. No stings, music off.
- A sober screen with a mission clock that runs on while others act unseen.
- The camera behind the active soldier (M; the free one is the default). A guard not in sight now is a veil in the shape of a soldier.

**How hard it is.** On Normal a bot wins 77 of 160 raids with trainees (83 in the version Jeff finished) and loses 2.95 of 4 soldiers a raid.
Easy and Hard with trainees: 116 and 32 of 160. The bot compares versions; it does not say how hard the game is for a person.

**Known and left**
- The climb over a high wall kicks a leg out sideways; the throw and the sideways fall are calculated, not recorded.
- Loading: the briefing answers after about 3 s and the raid can begin after about 11 on a busy PC (14 the first time after a new build: how the clothes hang is
  then kept in `user://worn`). The longest standstill meanwhile is about half a second.
- At 4K a few frames of 33 ms and more with the game idle: between the card and the screen, cause not found.
- Voices and radio, wind, generator, explosion, doors, bullet hits, glass and cloth are still made by formula. Real ones need new downloads.
- No person has listened to the sound or tried the camera behind the soldier for a whole raid.
- On overwatch, the player is not told why no shot was offered at somebody who crossed the arc.

**Waiting for Jeff's word**
- A real health bar on every guard in sight.
- Morgan's files on GitHub. They are in `game/assets/soldiers/morgan` on Jeff's PC only (the repository is public; git ignores them). Without
  them he is a plain figure; `art/characters/tactical/morgan.sh` makes them again.
- Whether one guard firing at two of ours in a round felt unfair (reactions allow it; about 3 % of guards' rounds with a shot).
- Overwatch suggesting to hold while the raid is a secret; the gate as the hard way in; about 19 rounds a raid.

**Ways back** (git tags): `before-photoreal` is the version Jeff finished; `before-peeking` and `before-open-ground` are older layouts and rules.
`tonight-joined-1`, `-2` and so on are the stages of the night of 26 December (on Jeff's PC).

**The play-test tool** is on branch `play` (`tools/play`): it plays a raid in text with only what the screen tells. Worth more than any number
of bot matches. Merge the build into it before each round.
