# Where it stands (2026-12-27, morning)

One raid is playable from briefing to debrief: `play.cmd`. Four equal trainees against equal guards; "Specialists" in the briefing keeps the old
squads. 274 rules tests pass. At 4K on Jeff's PC it holds 60 fps in both cameras; the graphics card uses 10 to 16 of 16.7 ms, tightest indoors from
behind the soldier, where the picture is drawn a little coarser (0.50 for 0.55) after some seconds at 55 to 58. When time is short, scenery gives way
before soldiers.

**What Jeff said after finishing the raid (2026-12-26, evening, Normal).** Difficulty about right: keep it there. The confusion over who is where
and who knows what feels like a real operation: do not explain it away. Too cartoonish in look, sound and movement: **photorealism is the focus**, see
[look.md](look.md), and **the soldiers matter more than the setting**. Different speeds and abilities, or a loadout screen, come later.
Time must be felt to pass when others act unseen.

**Version ten (27 December, 1:20 PM, tag `tonight-joined-10`), not yet judged by Jeff**
- The camera behind the soldier (M) is locked 60 cm behind his head: the player sees what he sees. The pointer at the picture's edge turns his head up to
  60 degrees, free; the right click turns his body. The free camera is still the default.
- The station of about 2060: transport with ducted fans, radar dome, closed vehicles, server cells.
- Falls worked out from the man's own pose and speed; no line in the air after a shot, a flat short muzzle smoke, impacts in the colour of what is hit.
- At 4K 53 to 60 fps in a firefight and 58 to 60 inside with the PC busy; the first broken window costs a third of a second (mended in the next).

**Version nine (noon, `tonight-joined-9b`), not yet judged by Jeff**
- Icons, a coloured briefing, health bars, the way out as a marked area with its reason in words; door and window frames stand when walls are down.
- "Screen: Plain / Slate" in Options: the slate is the screen of 2060, a proposal; plain is the default until Jeff chooses.
- Guards who know of him lose a man less easily; one reaction shot between a man's turns; he turns to the door he opens; End turn is remembered while he walks.
- Recordings for wind, doors, glass, cloth, reloads, radio; a different rifle for each side.

**Coming**: ten-b: who shot at whom, nothing that tells an unseen shooter's place. Eleven: quiet kills (knife, silenced pistol, gas), guards who know only what they
can know, men who go round each other, rooms with ceilings and lamps. Then the armour and rifles of 2060. **Open**: running still beats fighting (a bot that only
runs wins 57 of 160 on Normal, the careful one 90); what was tried is in design.md under Running once branch `rules` is merged.

**New since then, not yet judged by Jeff**
- The station from scans; both armies in cloth and real kit with one service rifle; eleven faces.
- Movement from recordings (walk, run, limp, idling); trained aim and ready positions. Drawn speed is capped at human pace.
- Gunfire and steps from recordings, with distance, walls and echo. No stings, music off.
- A sober screen with a mission clock that runs on while others act unseen.
- Quiet ways, in the rules only (branch `quiet`): knife, silenced pistol, gas, and time to stop a guard who has just seen one of us. Each has a switch in
  `RuleBook.Quiet`. See "Quiet ways" in [api.md](api.md).
- Seeing with the active soldier, tight behind his head and locked (M; the free camera is the default). A guard not in sight now is a veil in the shape of a soldier.
- Version nine: icons and health bars; the briefing with the station's picture; one reaction shot between turns; ways out on the map; a field of view of
  240 degrees; recordings for wind, doors, glass and cloth. The free camera goes to whoever is up after End turn, whatever the hand did before.
  End turn pressed while his last order is still shown counts when that is over, unless somebody new has come in sight.

**How hard it is.** On Normal a bot wins 81 of 160 raids with trainees (83 in the version Jeff finished) and loses 2.8 of 4 soldiers a raid.
Easy and Hard with trainees: 115 and 22 of 160. The bot compares versions; it does not say how hard the game is for a person.

**Known and left**
- The climb and the throw are worked out by hand, not recorded (no clip shows them). Falls are worked out from the weight of a body: `Collapse.cs`.
- Loading: the briefing answers after about 3 s and the raid can begin after 11 to 13 (14 the first time after a new build: how the clothes hang is
  then kept in `user://worn`). The longest standstill meanwhile is half a second, seldom one; 0.3 was the aim. It is the engine taking in what the other
  thread has just made, the ground last: putting the outpost in piece by piece did not shorten it.
- Standing still, a man may be up to 14 cm inside what he crouches against (the water tank).
- Whoever is watched is off the free picture in 3 % of frames.
- Morgan's thin aerial comes and goes at 14 m, where he changes his level of detail; lying on a wall the vest stands off a man's back and shows the
  ground through. The other changes of level (9 and 25 m) cannot be seen, standing or walking.
- At 4K a few frames of 33 ms and more with the game idle: between the card and the screen, cause not found. In a whole raid the longest is 70 ms, when
  the first round begins; the 135 ms in `--measure` runs are the measuring's own (a scenario taken up in the middle, a memory clean-up at the end).
- Nearly everything heard is cut from recordings and in git. Real only where `game/assets/sound/local` is (Jeff's PC; the studios' consent is not certain): the near explosion's roar, struck
  steel, ricochets, shouts, the siren. What is still made: `game/assets/sound/SOURCES.md`.
- No person has listened to the sound or played a whole raid seeing with the soldier.
- On overwatch, the player is not told why no shot was offered at somebody who crossed the arc.

**Jeff's word, 27 December**
- Yes: a real health bar on every guard in sight; one reaction shot between a man's turns, both sides; Morgan's light model on GitHub.
- Left to us: a grenade at 45 AP instead of 30, on trial. Not decided: which camera is the default (free until then).
- The sober screen took too much away: the briefing "all grey", "No icons in HUD?". Both come back, in a photographic manner.
- Test windows disturb Jeff on every screen: draw with `tools/unseen.py`, on a desktop nobody sees, one run at a time, in the order they came.
- "We also lost the sci-fi feel": the setting is about 2060 now, see [look.md](look.md) and its picture. Soldiers, station and HUD are being remade so.
- The camera behind the soldier: "tight behind his head and locked so player can't directly control the camera. The player sees what the unit sees."
- Wanted: quiet kills (knife, suppressed shot, gas through a door); nobody walks through anybody; enemies in the open not lost so easily; running must not be
  easier than fighting; kills less theatrical. Easy is right for a training mission, too easy for the main story.

**Open**
- Whether the silenced pistol is too good: in two raids played by hand it was fired three times at guards
  who suspected nothing or had just been startled (68 to 85%), and each time the man went down unheard. `QuietRules.DeadlyMetres` (15) is the number to turn.
- Overwatch suggesting to hold while the raid is a secret; the gate as the hard way in; about 19 rounds a raid.

**Ways back** (git tags): `before-photoreal` is the version Jeff finished; `before-peeking` and `before-open-ground` are older layouts and rules.
`tonight-joined-1`, `-2` and so on are the stages of the night of 26 December (on Jeff's PC).

**The play-test tool** is on branch `play` (`tools/play`): it plays a raid in text with only what the screen tells. Worth more than any number
of bot matches. Merge the build into it before each round.
