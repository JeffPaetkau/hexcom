# How it should look, sound and move

Jeff, after finishing the first raid (2026-12-26): "Felt cartoonish but I'm going for more photorealistic (focus on this!). Not just the look
of the models but the sound effects and movement." This page says what that means here. It wins over older notes about style.

Later the same evening, shown the new station: "For the look the setting wasn't the biggest issue. It was the units." **Soldiers come first.**

**The test.** Put a frame, with the HUD off, beside footage of a real place filmed from a drone or a mast at the same height and hour. Whatever gives
the game away first is the next thing to mend. The same for sound with the eyes shut, and for movement with the picture blurred.

## Look

- **A real place somebody built, used and let weather.** Precast concrete, painted steel, chain-link, gravel, mud, tyre marks, stains under
  every drip and round every door. Things are the size, thickness and wear of real things. Nothing is clean, nothing is one colour.
- **Science fiction by what things are, not by trim.** No glowing strips, no hexagon emblems, no orange edges, no colour coding of props. A light is there
  because somebody needed to see by it: few of them, small, white or sodium.
- **Colour comes from the light.** Muted, close together, most of the picture in the middle greys. No purple shadows, no cyan pools, no coloured fill.
  One sun or one sky, and what bounces off the ground.
- **Materials from scans or photographs** wherever we have one with a free licence; the repeat must not be seen from play height. Rough things are rough:
  most of the ground hardly shines.
- **Edges and seams**: contact shadows, dirt where a wall meets the ground, broken outlines. Straight lines sag a little.
- **Soldiers** are people in cloth and webbing, 1.8 m, in real camouflage or plain field colours. Sides are told apart by the HUD, not by paint: kit may differ
  in cut and shade as two real armies' does.
- **Camera** behaves like one: a real lens, slight softness, exposure that holds still, no outlines or glow on things in the world.
- What the player must know (marks on the ground, lines, names) is thin, sparing and plainly laid over the picture, never pretending to be part of it.

## Sound

- Recordings, not synthesis, wherever we have one with a free licence. A shot is a crack, a body and a tail that belongs to the place: dry indoors, long
  and slapping between walls, dull and late from far away. Louder than anything else, and rare.
- Steps have weight, cloth, webbing and grit, and never the same twice. Quiet is the normal state: wind, a generator, a loose sheet of metal.
- No game noises for things in the world. The interface makes hardly any sound.

## Movement

- From motion capture wherever there is a clip. Weight shifts before a step, starts and stops take time, no two people move in time with each other.
- Nobody is drawn going faster than people go, whatever the battle speed: 3.2 m/s at the most, 1.8 crouched, 1.6 for a guard who suspects nothing,
  3.5 for one who knows; with Space held up to 6. The clock waits for them, so ticks may last longer on the screen (`Playback.ClockRate`).
- Feet stay where they are put. Nothing goes through anything.
- Trained people move economically: weapon low, head turning before the body, short rushes from cover to cover. Getting hit is sudden and ugly, not theatrical.

## What stays

It must be playable: who, where and which way he faces has to be read at a glance from play height. And it has to run at 60 frames a second at 4K on
an RTX 3050: rendering smaller and scaling up well is allowed and gives room for light. As it is: 0.55 of the size, FSR 1, smoothed over several frames (TAA);
FSR 2 costs 5 ms more. The card has 6 GB, and the desktop holds over two of them.
