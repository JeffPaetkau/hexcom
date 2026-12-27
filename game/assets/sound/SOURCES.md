# Sound

`tools/sound/make.py` writes every file here: `make.py rifle_body wind` makes only those, `--sheet folder` draws spectrograms, and the same script always makes the same
files. How loud each is in the game, and what it is put together with, is in `game/scripts/fx/SoundTable.cs`; what the place does to it is in `Sound.cs`.

## Cut from recordings (`recorded.py`)

All of it CC0 (public domain), fetched from opengameart.org in December 2026. Not in the repository: 330 MB, looked for in `HEXCOM_SOUND_MATERIAL` or in `material/sound` beside
the worktrees.

| recording | by | used for |
|---|---|---|
| [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library) ("Prepared SFX Library") | as given on its OpenGameArt page | all shots, cracks, far shots, the open ground's answer, hands on steel, reloads, doors, the grenade (shotguns slowed down) |
| [Walking on snow-covered gravel, 42 steps](https://opengameart.org/content/42-snow-and-gravel-footsteps) | Corsica_S on freesound (28661, 28662), cut by Iwan Gabovitch | steps on dirt, crouched steps, grit, everything that falls or flies off |
| [25 steps with steel-tipped soles on concrete](https://opengameart.org/content/metal-footsteps-on-concrete) | as given on its OpenGameArt page | steps on concrete (dulled to rubber) and on metal |
| [8 steps: gravel, leaves, mud, stone, wood](https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud) | as given on its OpenGameArt page | weight, knocks, cloth and webbing (leaves, slowed) |

The rifle is an AK-47 and an SKS, coloured alike so that nine takes are one gun; the long rifle a Mosin-Nagant, a Tikka and an Arisaka; the submachine gun a PPSh and a Carl Gustav.

## Still made from nothing (`cues.py`, `place.py`, `loops.py`)

Wind, generator, siren, fence hum, drop ship, loose roofing, mesh fence, radio voices and the shout, glass, ricochet, smoke grenade, cooling, alarm panel, brass on the ground, the spark of
energy weapons, the ring of struck metal, room echoes, the bed under a fight.

A recording takes the place of any of them without a change to the code: put it in `rec/` here as `name_1.ogg`, `name_2.ogg` and so on, by the names in `SoundTable.cs`. Mono for what
stands in a place, stereo for `tail_yard`, `tail_open`, `tail_room` and `wind`.
