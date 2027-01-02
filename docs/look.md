# How it should look, sound and move

Jeff, after finishing the first raid (2026-12-26): "Felt cartoonish but I'm going for more photorealistic (focus on this!). Not just the look
of the models but the sound effects and movement." This page says what that means here. It wins over older notes about style.

Later the same evening, shown the new station: "For the look the setting wasn't the biggest issue. It was the units." **Soldiers come first.**

**The year is about 2060** [Jeff, 2026-12-27]. After a morning with version eight: "We also lost the sci-fi feel. Feels like a present-day combat game
not a futuristic one." Of three directions Jeff chose A, [pictures/future_a.webp](pictures/future_a.webp): the same dusty, worn, photographed world, but
things in it are made in 2060. When in doubt, look at that picture.

**The test.** Put a frame, with the HUD off, beside footage of a real place filmed from a drone or a mast at the same height and hour. Whatever gives
the game away first is the next thing to mend. The same for sound with the eyes shut, and for movement with the picture blurred.

## Look

- **A real place somebody built, used and let weather.** Precast concrete, painted steel, chain-link, gravel, mud, tyre marks, stains under
  every drip and round every door. Things are the size, thickness and wear of real things. Nothing is clean, nothing is one colour.
- **The future is in the shapes, and seen from play height.** Every large thing and every soldier says 2060 by outline alone at 15 to 40 m: an aircraft
  with tilting ducted fans, a radar dome, closed vehicles without a driver's window, sealed composite doors, moulded crates. A thing that could stand in
  a photograph of today needs a reason. Still no trim: no glowing strips, no hexagon emblems, no orange edges, no colour coding of props. A light is there
  because somebody needed to see by it: few of them, small, white or sodium.
- **Colour comes from the light.** Muted, close together, most of the picture in the middle greys. No purple shadows, no cyan pools, no coloured fill.
  One sun or one sky, and what bounces off the ground. That is one map worked out while the site loads (`Bounce`): what lies in the sun throws its own colour on
  what stands beside it. The engine's ways cost too much at 4K: SSIL 3.9 ms, SDFGI 3.2 to 4.6, VoxelGI 2.6 and it forgets that roofs open.
- **From above, shadows tell the shapes.** The sun is a disc (0.7 degrees): sharp at the boots, soft at the head, half a millisecond. A man keeps an edge of light towards
  sun and sky, warm and a little wider on ours, cold and thin on theirs; seen for itself it is too strong. The ground keeps its grain to 60 m. Roofs have big dark
  shapes on them. A room whose roof is off is told from the yard and from the next by its light: a pool under each lamp, shade behind partitions and lockers, day at
  windows and open doors, a little from the map table and the consoles while there is power (`RoomGlow`, a map like `Bounce`; it is worked out again when a door moves).
- **Wind** blows one way everywhere (`Drift.Wind`): gusts lay the scrub over, a few thin veils of dust go by, a windsock hangs at the relay.
- **Materials from scans or photographs** wherever we have one with a free licence; the repeat must not be seen from play height. Rough things are rough:
  most of the ground hardly shines.
- **Edges and seams**: contact shadows, dirt where a wall meets the ground, broken outlines. Straight lines sag a little.
- **Soldiers** are people in cloth, 1.8 m, in real camouflage or plain field colours, with fitted hard composite armour over it (chest, shoulders, thighs,
  shins), a helmet with a dark visor one sees a little way into, some raised so that faces are seen, a slim pack along the spine with a short aerial, and
  a compact closed rifle. All of it scratched, dusty and held on by something. The two sides are two armies of the same age: told apart by helmet,
  outline and shade at 30 m (the guards by a pale plate over the crown), and by the HUD, never by bright paint.
- **Camera** behaves like one: a real lens, slight softness, exposure that holds still, no outlines or glow on things in the world. Depth of field only in action shots
  (`ShotFocus`, 0.5 ms), never from above.
- **A shot** is one frame of light and a flat wisp, and nothing stays in the air: few rounds burn, and those are a short streak for one to three frames. What it
  hits gives its own dust and chips that fall. Who shot at whom is for the HUD to say. Everything is to hold from two metres (`--film-shots`): a flash is torn threads of
  burning gas ahead of the bore, never a star or cotton, and for that one frame lights his face, his hands and the nearest wall; a hole is as large as a hole.
- **A hit man** bleeds a breath of dark mist at his back for a fifth of a second, if blood is on, and no more.
- **A blast** is light for two frames, then dust: a body of its own (`DustCloud`) that goes by the way the air goes, so it runs along a corridor, out at an open door and never
  through a wall. Half of it is gone after one to two seconds, for one has to see whom it was for. In the open the ground goes up in fingers; a floor gives chips only.
- **Gas is not smoke** [Jeff]: shin-deep on the floor, creeping out from a small hissing can, faintly yellow-green, higher in corners and door frames. A man in it is seen.
- **The air of a room** has a little dust in it: the sun falling in by a window or an open door is seen at first glance, the glow about a lamp
  hardly. A room without sun stays clear. None in the open: tried, it greys the yard and draws no shafts. It is the engine's volumetric fog, kept to the rooms (`RoomAir`): 0.3 ms at 4K, 0.6 to 1.0 with four views.
- **Smoke, gas and dust are lit from one side**: bright towards the sun, a lamp or a flash, dark away from it, with a bright rim against the light. How much they hide does not hang on it.
- What the player must know (marks on the ground, lines, names) is thin, sparing and plainly laid over the picture, never pretending to be part of it.
- **The grid** is light on the ground: its thin lines make whatever lies there a little brighter, and in a dark room every mark is dim. A hex without lines is not free,
  unless the option "Grid" has them off.
  Blue border: he can still fire from there; brass: he only gets there; both faint along a wall. Shields stand along their edge
  and never turn to the viewer; a bar on the ground says the same edge when one is seen edge-on, and is all the neighbouring hexes have. Both are filled by the quarters that side hides of him; solid is full cover, amber flanked.
  Yellow and red wash: he would be noticed. Green tiles in a way out: from there he still gets away this turn; where a guard would see him they are only a frame, round the wash. `GridView` holds all of it, `Marks.ShowGrid` draws it: 0.7 ms at 4K.
- **The one outline**: of ours and of enemies in sight, where a thing hides them from the camera, thin and dim, and nothing of it in the open.
- **Marks stay**: the last 144 holes, 16 scorches, 600 footprints in soft ground, 320 chips under the walls. Nobody unseen leaves a print.
- **A hit stands still** for 60 ms, one that ends somebody for 130 (`Effects.HitStop`), once for a burst.

## Sound

- Weapons of 2060 are still weapons: a tighter, drier report, no beams and no zaps.
- Recordings, not synthesis, wherever we have one with a free licence. A shot is a crack, a body and a tail that belongs to the place: dry indoors, long
  and slapping between walls, dull and late from far away. Louder than anything else, and rare.
- In an action shot the ear is at the lens (`Sound.ListenAt`): a rifle at two metres is 7 dB louder than at twenty, and brighter.
- Steps have weight, cloth, webbing and grit, and never the same twice. Quiet is the normal state: wind, a generator, a loose sheet of metal.
- No game noises for things in the world. The interface makes hardly any sound.

## Movement

- From motion capture wherever there is a clip. Weight shifts before a step, starts and stops take time, no two people move in time with each other.
- Nobody is drawn going faster than people go, whatever the battle speed: 3.2 m/s at the most, 1.8 sneaking, 1.6 for a guard who suspects nothing,
  3.5 for one who knows; with Space held up to 6. The clock waits for them, so ticks may last longer on the screen (`Playback.ClockRate`).
- Feet stay where they are put. Nothing goes through anything.
- Trained people move economically: weapon low, head turning before the body, short rushes from cover to cover. Getting hit is sudden and ugly, not theatrical.

## What stays

It must be playable: who, where and which way he faces has to be read at a glance from play height. And it has to run at 60 frames a second at 4K on
an RTX 3050: rendering smaller and scaling up well is allowed and gives room for light. As it is: 0.55 of the size, FSR 1, smoothed over several frames (TAA);
FSR 2 costs 5 ms more. A fight is to stay under 14 ms, so that what comes next has room. Dear and easily overlooked: a shader that asks for the engine's
normals (everything is painted twice, 2 ms; `mark_project` reads them off the depth), `discard` in a big surface, one mesh for the whole yard, shadows further than the
picture goes. The card has 6 GB, and the desktop holds over two of them.
