# Where it stands (2026-12-27, morning)

One raid is playable from briefing to debrief: `play.cmd`. Four equal trainees against equal guards; "Specialists" in the briefing keeps the old
squads. 274 rules tests pass. At 4K on Jeff's PC it holds 60 fps in both cameras; the graphics card uses 10 to 16 of 16.7 ms, tightest indoors from
behind the soldier, where the picture is drawn a little coarser (0.50 for 0.55) after some seconds at 55 to 58. When time is short, scenery gives way
before soldiers.

**What Jeff said after finishing the raid (2026-12-26, evening, Normal).** Difficulty about right: keep it there. The confusion over who is where
and who knows what feels like a real operation: do not explain it away. Too cartoonish in look, sound and movement: **photorealism is the focus**, see
[look.md](look.md), and **the soldiers matter more than the setting**. Different speeds and abilities, or a loadout screen, come later.
Time must be felt to pass when others act unseen.

**Version eleven (28 December, 6 PM, tag `tonight-joined-11`), not yet judged by Jeff**
- His eyes are the default view (M: the map from above). W A S D, Q E and the wheel: steps, turns, pace; holding W walks until something happens. Doors, windows and low walls ask twice.
- Four views while others act; an unnoticed turn takes 1.2 s whatever was done; "no signal" for a man down. Every enemy is in the turn order, the unfound as Unknown; the dead leave it.
- Quiet kills (knife, silenced pistol, gas), guards who know only what they can know and call round, walk, run and crouch, the armour and helmets of the future, rooms with ceilings
  and lamps, gas on the floor, hearing with his ears, a last look at whoever is shot.
- 389 rules tests, all hand tests, eight raids without errors; 4K 56 to 60 frames a second. Loading about 6 s.
- **Known**: balance not final: on Normal the careful bot wins 43 %, the runner 26 % (aim 60 to 70 and 20). Ladders by key untried; the last look only staged; a man seen by one of
  ours may throw a shadow in another's view; "did not unpair geometries from light" in the log of drawn fights, cause unknown, picture right.

**Version fourteen-h (29 December, 11:20 PM, tag `tonight-joined-14h`)**: the grenade [Jeff: "Aiming/Throwing a grenade is unwieldy and the animation sucks"]
- **The throw** is new, built from nothing (no recording of ours is one): rifle on its sling, grenade from the kit, pin, wind-up from hips and shoulder, follow-through; overarm, underhand under 8 m and in at a door,
  from the knee. The hand is within a tenth of the speed of the arc. The grenade falls as things fall (it fell up to four times as fast): about 1.6 s in the air. Film `shots/throw_old_new.mp4`.
- **Aiming by the hand**: up and down is distance, a metre a degree; arc from the hand, ring, red and a word where it is blocked; the wheel flat or high; ours in the ring by name, then a second click; a small picture
  from above when the landing cannot be seen; the crack says what throwing in costs. It came down within 1 m of the ring's middle.
- 485 rules tests; raids 41, 21, 7 won; look 17, keys 23, step 18, four 21, free 24, doors 77, friends 17, peek 30, in-sight 4: no failure anywhere.
- Known: close behind a high wall only the small picture helps; a throw through a window not tried; the short toss leaves the hand flatter than its arc; leaning at a corner from the hips would bring the eye out 35 cm
  and not half a metre, so either the rules ask for less or one boot steps: a piece of work of its own.

**Version fourteen-g (29 December, 10:40 PM, tag `tonight-joined-14g`)**, from what Jeff said while playing fourteen-f
- **Peeking** [Jeff: "How do I peek out?"]: Q or E held. Round a corner 3 points, in at a shut door by a crack 6 points, heard 3 m; let go and he is back. From the crack X opens, the other key shuts, 6, 7, N
  throw in. Guards notice a crack from within 6 m if they look at it, within 3 m anyhow. Q and E no longer turn him in his own view; from above they turn the camera still.
- **"Might see him"** and never a halt for it [Jeff: "the warning is fine though maybe "would" should be "might". Shouldn't stop movement though."]: neither a man coming in sight nor one who notices stops him now.
  Shots, a grenade, a wound, the alarm and a question do. What a guard has noticed is said over his head.
- **Overwatch and ambush with the silenced pistol** [Jeff: "Can I do a silenced/pistol overwatch?"]: P, then 4 or 5; 10 points with the draw. To be judged: is it too strong?
- **Friendly fire** as decided: "May hit Morgan 33%" in the aiming panel, out of the chance to hit already; nobody fires by himself above a tenth. 200 raids: 109 won for 112.
- 482 rules tests; raids 41, 21, 7 won; look 17, keys 23, step 18, four 21, free 24, in-sight 4, friends 17 without a failure. Doors 1 of 77 (the lens 7 cm from a wall's end, as before).
  `--free-test --doors --peek` (both flags): 1 of 29 or 30 by seed: with 3 and 5 the guard was known before; drawn, seed 7, the lens comes back 12 to 16 cm beside where it was.
- Known: at a corner he steps out instead of bending from the hips; no rifle or hands to be seen from his eyes; shooting from a lean, throwing in from a crack and peeking crouched not tried in the game.

**Version fourteen-f (29 December, 6 PM, tag `tonight-joined-14f`)**
- **Door frames**: he is led round them from 1.5 m before and keeps his pace; opening is unchanged. An open door's frame no longer stops him.
- **Past one's own people** (`get-by`): 4 points, no question; in narrow places the friend makes room, a standing man leans over a kneeling one. The rules tell the picture beforehand on which side. Enemies stay solid.
- 450 rules tests; raids 41, 21, 7 won; look 17, keys 23, step 18, four 21, friends 17 without a failure. `--free-test` once 1 of 24 (87 % of his pace for a moment), then three times clean.
- `--free-test --doors` (needs nearly four minutes: give it 280) 3 of 77: twice the wanted stop because somebody came in sight, once the lens 7 cm from a wall's end.
- `--friends --narrow` 4 of 17, in passages of 0.95 and 1.1 m made for the test: bodies overlap up to 5 cm (forearms; shin and rifle), the lens at up to 4.4 m/s.
- Known: beside a friend he dips low in his stride (for the soldiers' builder). 200 raids by hand: 3 points fewer won than before, within chance.

**Version fourteen-e (29 December, 4:15 PM, tag `tonight-joined-14e`)**
- **His head keeps still** (`Soldier.Steady.cs`): up and down crouched 9.8 to 3.1 cm, walking 6.2-9.9 to 3.0-4.3, running 14 to 6.7, turning at 90 degrees a second 21.5 to 6.8. Two causes: uneven recordings,
  and in a turn his boots were planned straight ahead instead of on the curve. `--nodding` shows the old walk; film `shots/steady_head.mp4`.
- 436 rules tests, raids 41, 21, 7 won, look 17, keys 23, step 18, four 21, free 24, all without a failure: the late first step of fourteen-d was the busy computer.
- Known: while the mouse turns him his head still goes 110 to 210 pixels to and fro in the picture (the lens behind the turn? not looked into); walking backwards 4.5 cm.

**Version fourteen-d (29 December, 4 PM, tag `tonight-joined-14d`)**
- The lens keeps to the ground and to how tall he is; it no longer follows his head up and down. A sound marker goes once its place, or an enemy near it, is plainly seen.
- 436 rules tests pass; raids 41, 21, 7 won; look 17, keys 23, step 18, four 21 without a failure. `--free-test` 1 of 24 failed on a busy computer: the very first step of a start came after 230 ms (then
  67 ms); the same code alone had no failure. To be run once more on an idle computer.
- Measured, drawn: not the lens but his **head** jumps most: 6 to 10 cm walking, 12 to 22 while turning, 14 running (a man: 4 to 5, running 8 to 10), 80 to 300 pixels before the lens. Being steadied.
- **Door frames** ("It is moving around the doorframes that feels wrong"; opening is "straightfoward"): he learns of a frame only by touching it and is thrown up to 60 degrees aside, down to a third to
  three quarters of his pace. Branch `free-doors`: led round it from 1.5 m before.
- **Friendly fire, decided** [Jeff: "no but depending on how much he blocks risk of friendly fire"]: never refused; the share of the target a friend covers is the risk to him, shown by name. Branch
  `friend-in-line`, after `get-by`, before `peek`.
- Usage: 99% on Tuesday 5 January, 3 PM, a straight bar [Jeff].

**Jeff playing fourteen-c (29 December, from 3:20 PM)**
- "Walking is still jumpy. I think the camera might be following the head up and down with the stride." Right: `HeadCamera.Move` took his head's height. Mended on branch `steady-lens`, to be measured.
- "Squeezing by units in a tight hallway is awkward. Shouldn't be able to go through other units but should be able to get by them." By hand a friend was a solid circle of 0.55 m. Branch `get-by`: he makes
  room, 4 points, no question; enemies stay solid.
- "Smaller grid might help with that": not for walking by hand, which has none; half a metre stays the fallback for clicks and guards if straight lines look clumsy in narrow places.
- "Also getting by a crouched friendly. Feels like I should be able to step over or at least lean over": in `get-by`, a standing man leans over a crouched one.
- "Still showing the "voice" even though I know where the unit is": a sound marker stood two rounds whatever was seen since. Branch `heard-then-seen`: it goes when its place, or whoever made it, is seen.
  Noticing tests pass; not yet played or drawn.
- "Getting through doors is kinda akward": branch `free-doors`: one press opens and he walks on through while W is held; led to the middle of a doorway; before the throws.
- "Aiming/Throwing a grenade is unwieldy and the animation sucks": branch `throws` (aiming: up and down is the distance, about a metre a degree; arc from the hand; one line instead of the table) and the
  soldiers' builder (three throws anew).
- "Does friendly fire happen?", "Just took a real risky shot from behind my mate": blasts hurt all; a miss can hit whoever is near its line (not within 2 m of the shooter); a hit goes through a friend unharmed.
  **Asked Jeff**: a friend squarely in the way blocks the shot, over a crouched one it goes, close to the line is a real risk with its chance shown. Answered, see above.
- "Finding I'm wanting to 'peek' around a corner or through a door." Branch `peek`, after `get-by`: Q and E held lean left and right (the mouse turns him now); a shut door opened by a crack.

**Version fourteen-b (29 December, 1:40 PM, tag `tonight-joined-14b`), not yet judged by Jeff**
- A guard's shot out of turn lands where he is by then: by hand (W) as dangerous as by a click (gaps of 2, 4, 8 m: no shot, 50 %, 89 % both ways). A halt is as if he had clicked to that spot. A stop by the
  game itself does not halt him. A guard who let a shot go is asked once more if his chance has doubled. 200 raids, free: 61 % won, 7.9 hits (whole ways 54 %, 8.1).
- His stride is worked out afresh when he changes direction: no dip, no sliding foot. Figures are drawn on time instead of a frame late; even pace on uneven frames (the camera still wobbles there).
- **Known**: his boots nearly touch when he goes sideways; a leg snaps after a quick stop; the rare crash while loading in `Scans.Load` is mended (tag `tonight-joined-14c`), but `SiteView` and the clothes still make engine objects on worker threads (1.3 and 1 to 2.7 s if moved to the main one); a `--shot` of a scenario may show the dust of
  the warming up, a real game does not.

**Version fourteen (29 December, 12:45 PM, tag `tonight-joined-14`), not yet judged by Jeff**
- Free walking with W A S D: any direction, even speed (99 to 100 % of the mean, the lens over 90 % once under way), off after 0.08 s, stops 12 to 25 cm after letting go (57 cm at a run), points by the
  metre. `StrideOrder`, `HaltOrder`. A walk by hand is one order for the guards until he halts.
- Taken before it: tag `tonight-joined-13c`, a rare crash of the raid when smoke came near the core before anybody knew of trouble.
- **Known**: by hand a guard's shot out of turn lands on him as if he stood in the open (a 2 m gap: 95 % against no shot by a click). Mended on `free-shots` (cc94cc97, with a guard's second
  thought 071e658b, kept), its picture is being built. His head dips when he goes back crouched. "Uphill" is missing from the step card.
- **Next**, once walking feels right to Jeff: clicks on the map without hexes, then the guards' walking.

**Jeff on version thirteen (29 December, 11:20 AM)**: "much better. However movement still jerky. I think it is a fundamental issue of the hex being too big. Thoughts on making them significantly
smaller? Maybe lots smaller? We can then calculate AP based on actual distance moved over the turn. Also the buttons are now impossible to click. Not sure how we fix this. Might just have to rely on
keyboard."
- **Decided** (Jeff: "Yes let's try free movement"): no hexes in the player's walking, points by metres; the hexes stay underneath as the guards' map. Being built on branch `free-walk`.
- **Decided** (Jeff: "Do we need a grid at all?", then "perfect" to this order): the grid is no rule of the game, only a hidden tool of the computer (ways, the guards' choice of places, reach,
  remembered places, gas). Out of sight in this order: 1. his own walking; 2. a click on the map: he stops exactly there and goes straight; 3. guards plan on it and walk smooth straight lines.
- In their copy, tag `tonight-joined-13b`: a tap on Alt keeps the pointer; the keys large on the bar; every action has a key (new: H pace, O order of play). The real pointer untried.

**Version thirteen (29 December, 9:25 AM, tag `tonight-joined-13`), not yet judged by Jeff**
- Slopes beyond 15 m with standing tufts and stones instead of a painted picture that smeared; mesas in layers with ledges. Card +0.7 to 0.9 ms at 4K.
- Cloth with a weave and creases, the helmet cover as cloth with seams, finer camouflage, duller skin; the fine layer only within 4 to 5 m of the main camera.
- Even walking: the lens no longer follows the nod of his head (lowest speed at 15 degrees 61 to 83 % of the mean). Orders with W held go out earlier; the rules' work per step 9-12 to 1-3 ms.
- 414 rules tests; three raids, step and four-view tests in this copy; 4K 52 to 60 frames with four views (measured before the last merge, which adds no scenery).
- **Not shown**: no halt over 0.1 s could be brought back, before or after, so the cause of what Jeff felt as jerky is open. A candidate: in a narrow place the lens changes shoulder and nearly stands
  for 0.07 s (`HeadCamera.Move`).
- The sprint exists as a movement (`Soldier.Sprints`, off): no key, no rules. **Next**: shoulder pad speckled like stone, neck a little shiny.

**Twelve-b (29 December, 3:30 AM, tag `tonight-joined-12b`), not yet judged by Jeff**
- Balance: relief 11 rounds after the alarm on Easy, 9 on Normal and Hard, 4 more by the gate; walking 6.5 a metre; more than 12 m of running costs 20 points of the next turn, asked
  before and explained after; the core guard's round; Hard a little less sharp. Bot, careful / runner: Easy 80 / 29, Normal 54 / 23, Hard 17 / about 8.
- Throw in and shut lands behind the door (in twelve it could land beside the thrower); he faces where he aimed. Sunbeams to be seen; near hits no longer fill the picture.
- Controls pages and tips as things are now. 413 rules tests.
- 3:37 AM, tag `tonight-joined-12c`: the noise of smoke, dust and stains is read from a file and the engine's pictures are made on the main thread only. That was the place of the one
  crash seen in some hundred headless starts; 30 starts were clean since, which is no proof. Chips of a hit are flat and broken.
- **Known**: the bot hardly ever comes near enough for the knife with the new prices: watch whether Jeff does; walking 15 degrees off a hex direction is a little uneven.

**Version twelve (29 December, 2:20 AM, tag `tonight-joined-12`), not yet judged by Jeff**
- He walks where the mouse looks; a dot in the middle aims and picks; Alt gives the pointer. Even walking and turning, the lens over a wall and through a window behind him.
- The takedown from behind with the knife; small moments of men who wait; kneeling crouches.
- Throw in and shut (gas, grenade, smoke at a door in one order, 42 or 57 points); gas that comes out at a door is breathed; no endless door.
- Ground, stones and boulders for an eye at a man's height; the engine's fog in rooms, smoke and gas lit from one side.
- 402 rules tests, all hand tests, three raids in this copy; 4K 53 to 60 frames a second with four views, 58 to 60 with one.
- **Known**: the real mouse in a real window untried; stalls as the loading veil lifts (up to 0.5 s); sunbeams indoors too faint; dust of a near hit fills the picture;
  the lines round a door run over the bar; the controls pages speak of the old keys.
- **Balance, settled for now** (follows as a small update): careful bot 54 %, runner 22 % on Normal. The gate stays the hard way (33 %): men lost before the building decide it; four
  changes of post and cover were tried, none moved it beyond chance. The core guard gets a round that can be read. No more tuning against the bot; Jeff's raids say more.

**Jeff on version eleven, first evening (28 December), and what was agreed**
- "Walking is jerky", "turning is equally jerky", 60 degrees a turn "feels way too much": speed that builds up and dies away, corners rounded, 15 degrees a tap.
- **The mouse gives the direction; he walks where the camera looks.** Looking is free to 60 degrees either side and about 35 up and down; beyond that the body follows, 1 point for
  15 degrees, after a slight resistance. A dot in the middle aims and picks; Alt or any page gives the pointer back. This replaces the locked camera and Q/E as the main way to turn.
- Getting over a wall "works but is kinda awkward"; to be looked at again when walking is smooth.
- The knife kill in the raid has only a short gesture: the takedown from behind is still to come in.
- E: is a slow hard disk. While something large is copied to it, a write takes seconds: logs of runs go to C:, and stalls measured then count for nothing. Offered, not answered: the
  game on C:.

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

**Decided by Jeff on 27 December, afternoon; built in version eleven but for sprint, crawl and the voices**
1. *Moving by keys in the locked view*: W a step forward, A and D forward to the left and right, S back, Q and E turn a sixth. Holding W walks on; only
   shots, a grenade, a wound, the alarm or a question stop him, nobody who comes in sight or notices him [Jeff, 29 December]. The next step's place, price and danger show at his feet. "We'll try." Clicking stays in the free view.
2. *Paces*: today's walk (5 AP a metre) becomes the run, walking gets dearer (agreed). First guesses, AP a metre / heard from: sprint 3 / 20 m, run 5 / 12 m, walk 7 / 6 m,
   crouch 9 / 2.5 m, crawl 15 / 1 m. Sprint: no shots or reactions that turn, sees ahead only, a turn of rest after it, not with the core. Same for guards.
   Walk, run and crouch first, measured against the runner bot; then sprint; crawling last (its own movement, low eyes, a body over two hexes).
3. *Four views*: each of the four has a camera. The active one fills the screen; End turn shrinks it to its quarter and the enemy's turns play out in all four, seen or not;
   then the next one's view grows. A turn nobody sees or hears takes a short fixed time, with a key to hurry. A man down: his quarter goes dark. A reaction: his view grows.
   *The turn order shows every enemy*, the unfound ones as "Unknown" without name, role or place. A kill shows there at once, even if nobody saw it (Jeff; may change).
   *Whoever dies leaves the turn order in a short animation* (Jeff): his marker is struck through and drains of colour, folds away, and the others close up. Ours and theirs.
   The locked view becomes the main one, the free one a map for planning. First of all a measurement: four views at 4K.
4. *Chatterbox* (voices) may be downloaded: built-in or invented voices only. 5. Plain or Slate: Jeff is not sure; plain stays the default, both stay.
**After version eleven, for the look** (Jeff, 28 December; the exact year does not matter to them, the feel of science fiction and realism do)
   - *Light in the air*, agreed: soft beams with drifting dust at windows and open doors, following the sun, made cheaply; smoke and gas lit by sun and muzzle flash; not
     everywhere outdoors. Then measure Godot's true volumetric fog in one room with one view and with four (each camera pays for its own). Beams never hide whom the rules show.
   - A blind look found: men crouch too alike and stiffly, cloth and kit look waxy, ground and rocks blurred or stretched near the camera.
   - A trial of our squad without camouflage (branch `looks-plain`): Jeff chooses from two pairs of pictures.

**The new game, measured on 1 January 2027** (branch `xcom-rules`: team turns, shared sight, three states of a guard, cover. 200 raids by the careful bot, trainees, Normal; a figure for
all of them is good to 7 points, one for a single way in to 14)

   | | |
   |---|---|
   | Won | 57 %: by the gap 80, over the rear wall 70, by the pad 62, by the gate 16 |
   | Rounds | 22 on average, nine raids in ten are over after 29; four of the 200 were still undecided after 40 |
   | Shots at ours a round, once the fight is on | 0.9 (0.6 in their turn, 0.3 out of it); more than three in 3 rounds of 100 |
   | Guards who fire in an enemy phase, once the fight is on | 0.5; none in 58 %, one in 32 %, more in 10 % |
   | Guards alerted 0, 1, 2, 3, 4, 5 rounds after the first shot | 3.1, 4.0, 5.1, 5.9, 6.9, 7.3 |
   | Alarm | in 159 raids, 79 of them won; without it 35 of 41 |
   | Down at the end | 2.6 of ours, 4.4 of theirs |

   *The gate is the bot's doing.* In all 50 of its raids (the 200 before the last change to the guards) nobody had noticed anything before the bot itself opened fire, in 42 of them in
   round 3, on the sentry from about 20 m; in the five lost ones that were read it then went in by the gate one by one against men who were waiting. On all six nights worked out a crouching soldier has
   a way that nobody would notice, if he judges rightly where each will look a turn ahead: within reach of the sentry with a knife in round 3 to 6, inside the fence in round 3 to 6, at the core in round 7 to 10, about as by the other ways. So nothing was changed there. What the gate is worth to
   somebody who goes quietly has not been measured: the bot cannot do it.

   These figures cannot be compared with those from before 1 January. The older ones (points for a metre, the runner) are in the history of this file.
   *Four views at 4K* (branch `four`, `--four`): one view 71 to 76 frames a second, four 37, the active one always and the other three every third frame 70, every second 58.
   *Voices*: Chatterbox in `E:/hexcom-wt/material/voice` (`say.py`), 32 lines, its own voice made into four; waits for Jeff's ear. It is no longer maintained by its makers.

Order: 1 with walk, run and crouch, and the measurement for 3; then 3; then the rest of eleven. Also next: guards who keep points for a shot, a core guard who
answers smoke (two smokes and a run won a raid without a shot).

**Open**: running still beats fighting (a bot that only
runs wins 57 of 160 on Normal, the careful one 90); what was tried is in design.md under Running once branch `rules` is merged.

**New since then, not yet judged by Jeff**
- The station from scans; both armies in cloth and real kit with one service rifle; eleven faces.
- Movement from recordings (walk, run, limp, idling); trained aim and ready positions. Drawn speed is capped at human pace.
- Gunfire and steps from recordings, with distance, walls and echo. No stings, music off.
- A sober screen with a mission clock that runs on while others act unseen.
- Quiet ways, knife, silenced pistol, gas, time to stop a guard who has just seen one of us, and an officer who calls round and misses the silent. Each has a switch in
  `RuleBook.Quiet`. See "Quiet ways" in [api.md](api.md).
- Seeing with the active soldier, tight behind his head and locked (M; the free camera is the default). A guard not in sight now is a veil in the shape of a soldier.
- Version nine: icons and health bars; the briefing with the station's picture; one reaction shot between turns; ways out on the map; a field of view of
  240 degrees; recordings for wind, doors, glass and cloth. The free camera goes to whoever is up after End turn, whatever the hand did before.
  End turn pressed while his last order is still shown counts when that is over, unless somebody new has come in sight.

**How hard it is.** With trainees, from the update after twelve on, the careful bot wins 54 % on Normal, 80 % on Easy, 17 % on Hard; running straight in wins 23 % on Normal, 29 % on Easy, and won 8 % on
Hard before its guards were made a little less sharp.
The bot plays rooms better since 28 December, so older figures cannot be compared. The bot compares versions; it does not say how hard the game is for a person.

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
