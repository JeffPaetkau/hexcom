# Sound

`tools/sound/make.py` writes every file here: `make.py rifle_body wind` makes only those, `--sheet folder` draws spectrograms, and the same script always makes the same
files. How loud each is in the game, and what it is put together with, is in `game/scripts/fx/SoundTable.cs`; what the place does to it is in `Sound.cs`.

## Cut from recordings (`recorded.py`)

All of it CC0 (public domain), fetched in December 2026 from opengameart.org unless it says otherwise. Not in the repository: 330 MB, looked for in `HEXCOM_SOUND_MATERIAL` or in `material/sound` beside
the worktrees.

| recording | by | used for |
|---|---|---|
| [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library) ("Prepared SFX Library") | Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney | all shots, cracks, far shots, the open ground's answer, hands on steel, reloads, doors, the grenade (shotguns slowed down) and the grenade far off (rifles slowed down) |
| [Walking on snow-covered gravel, 42 steps](https://opengameart.org/content/42-snow-and-gravel-footsteps) | Corsica_S on freesound (28661, 28662), cut by Iwan Gabovitch | steps on dirt, crouched steps, grit, everything that falls or flies off |
| [25 steps with steel-tipped soles on concrete](https://opengameart.org/content/metal-footsteps-on-concrete) | Thimras | steps on concrete (dulled to rubber) and on metal |
| [8 steps: gravel, leaves, mud, stone, wood](https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud) | TinyWorlds | weight, knocks, cloth and webbing (leaves, slowed) |
| [Male Grunts](https://freesound.org/people/Kodack/sounds/256603/) | Kodack, freesound, CC0 | men who are hurt |

The rifle is an AK-47 and an SKS, coloured alike so that nine takes are one gun; the long rifle a Mosin-Nagant, a Tikka and an Arisaka; the submachine gun a PPSh and a Carl Gustav.

## Only on this machine (`local/`, `film.py`)

Cut from 57 files of the Internet Archive: the Sunset Editorial and Red film libraries kept at USC Cinema, transferred by Craig Smith, put up by Jason Scott as CC0; and one reading in
Esperanto for LibriVox by Roberto Kingsley, public domain. No page shows that the studios gave the films' sounds away, so **nothing cut from them goes into git**: `local/` is ignored.
The game plays what is in it instead of what has the same name here, and without it plays what is here.
To get it: the raw files in `archive_org/` beside the other recordings (which ones: `docs/sound_wanted.md`, set A), then `make.py`; or copy the folder. A game built with the folder
there carries the sounds in it, so take it out before giving a build away.

| sound | from |
|---|---|
| explosions, near, far, and the earth coming down | five blasts behind our own front; a bombardment; falling rock and dirt |
| steel hit, ricochets | a shooting gallery's plates; rifle ricochets |
| glass hit, a window broken | small and medium glass, many takes; a large pane |
| doors | metal cabinet, metal slam, sliding door, handle, latch |
| hurt, hurt for the last time, shouts | men's grunts, moans and single shouts, one syllable each |
| the guards' radio | the Esperanto, cut into scraps, mixed, a third of them backwards, through a small set |
| siren | one cranked by hand |

## Still made from nothing (`cues.py`, `place.py`, `loops.py`)

Wind, generator, fence hum, drop ship, loose roofing, mesh fence, our own radio, smoke grenade, cooling, alarm panel, brass on the ground, the spark of energy weapons, room echoes, the bed
under a fight. And, where `local/` is missing: siren, the guards' radio, the shout, glass, ricochet, the ring of struck metal.

A recording takes the place of any of them without a change to the code: put it here as `name_1.ogg`, `name_2.ogg` and so on, by the names in `SoundTable.cs`, or in `local/` if it may not be given away. Mono for what
stands in a place, stereo for `tail_yard`, `tail_open`, `tail_room` and `wind`.
