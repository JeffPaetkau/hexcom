# Sound

`tools/sound/make.py` writes every file here: `make.py rifle_body wind` makes only those, `--sheet folder` draws spectrograms, and the same script always makes the same
files. How loud each is in the game, and what it is put together with, is in `game/scripts/fx/SoundTable.cs`; what the place does to it is in `Sound.cs`, and what he hears whom one sees with in `Sound.Within.cs`.

## Cut from recordings (`recorded.py`, `quiet.py`, `ears.py`)

All of it CC0 (public domain), fetched in December 2026. The recordings themselves are not in the repository: 640 MB, looked for in `HEXCOM_SOUND_MATERIAL` or in `material/sound`
beside the worktrees.

From opengameart.org:

| recording | by | used for |
|---|---|---|
| [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library) ("Prepared SFX Library") | Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney | all shots, cracks, far shots, the open ground's answer, iron on iron, the grenade (shotguns slowed down) |
| [Walking on snow-covered gravel, 42 steps](https://opengameart.org/content/42-snow-and-gravel-footsteps) | Corsica_S on freesound (28661, 28662), cut by Iwan Gabovitch | steps on dirt, crouched steps, grit, small things that fly off |
| [25 steps with steel-tipped soles on concrete](https://opengameart.org/content/metal-footsteps-on-concrete) | Thimras | steps on concrete (dulled to rubber) and on metal |
| [8 steps: gravel, leaves, mud, stone, wood](https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud) | TinyWorlds | weight and knocks |

From freesound.org:

| recording | by | used for |
|---|---|---|
| [AR15 M4 hardware, magazine, movement](https://freesound.org/people/jackthemurray/sounds/393732/) | jackthemurray | reload, dry fire, the rifle's action, the pistol's slide, a dropped rifle, a hand on it, the butt in the shoulder; slowed, plate on plate |
| [Cloth Movement, Jacket](https://freesound.org/people/Nox_Sound/sounds/555307/), [Clothes movements](https://freesound.org/people/xkeril/sounds/788342/) | Nox_Sound, xkeril | all cloth |
| [Single Rock hit Dirt](https://freesound.org/people/worthahep88/sounds/319222/), [Gravel Impacts and Falls](https://freesound.org/people/lolamadeus/sounds/179341/) | worthahep88, lolamadeus | rounds in earth and concrete, earth coming down after a grenade; slowed, the weight of a man |
| [chisel3](https://freesound.org/people/spukkin/sounds/70877/) | spukkin | rounds on concrete; slowed, a can on the ground |
| [Window small smash](https://freesound.org/people/kyles/sounds/452668/), [Glass Shatter 1](https://freesound.org/people/Greg_Surr/sounds/554565/) | kyles, Greg_Surr | glass |
| [Big Heavy Metal Exterior Door](https://freesound.org/people/deleted_user_7146007/sounds/383830/), [School door with metal latch](https://freesound.org/people/timonunderwater/sounds/532787/) | a closed account, timonunderwater | doors; a body on steel; the still room, from the colour of the silence round them |
| [Brass casing onto concrete](https://freesound.org/people/GrayJoy/sounds/210102/) | GrayJoy | brass |
| [Distant Explosion](https://freesound.org/people/VanEngelen/sounds/784660/) | VanEngelen | the grenade far off |
| [Male Grunts](https://freesound.org/people/Kodack/sounds/256603/), [Injured Grunts](https://freesound.org/people/trettfilms/sounds/128227/), [male_hurt7](https://freesound.org/people/micahlg/sounds/413183/) | Kodack, trettfilms, micahlg | men who are hurt, who struggle, who cough; the breath, air in the shape of their throats |
| [Foley Radio Gibberish](https://freesound.org/people/jamesrodavidson/sounds/192363/) | jamesrodavidson | the guards' radio, the call begun and cut off, the officer's round |
| [Unintelligible Radio Chatter](https://freesound.org/people/unfa/sounds/245660/) | unfa | our radio. **The author asks that the voice be neither cloned nor used to train a model: do neither** |
| [Walkie-talkie end of transmission](https://freesound.org/people/LukaCafuka/sounds/760245/) | LukaCafuka | the click before and after |
| [High Winds Through Bare Trees](https://freesound.org/people/lakewoodsound/sounds/719095/), [Field ambience 01](https://freesound.org/people/szelestamas/sounds/620099/) | lakewoodsound, szelestamas | wind, and the grass about him in it; run fast, the air of the transport's fans |
| [Diesel Power Generator](https://freesound.org/people/qubodup/sounds/189896/) | qubodup | generator |
| [Distant Helicopter Passes By](https://freesound.org/people/Filmscore/sounds/823082/) | Filmscore | run fast, the transport's fans |

Two more lie in the same folder and are **not** to be used here: 191661 (qubodup, a voice) is CC BY 4.0, not CC0; 481931 (craigsmith, kit rattling) comes from the same film library as `local/`.

Our rifle is an AR-15 and a Savage in .300 Blackout, cut short: light, hard and dry. The guards' is an AK-47 and an SKS, slower and deeper. The long rifle is a Mosin-Nagant, a Tikka and an
Arisaka; the submachine gun a PPSh and a Carl Gustav; the silenced pistol a Walther and a Bersa with everything above a dull clap taken off. What the rules still call energy weapons sound as
rifles do. Takes of several guns are coloured alike, so that they are one gun.

## Only on this machine (`local/`, `film.py`)

Cut from the Sunset Editorial and Red film libraries kept at USC Cinema, transferred by Craig Smith, put up at the Internet Archive by Jason Scott as CC0. No page shows that the studios gave
the films' sounds away, so **nothing cut from them goes into git**: `local/` is ignored. The game plays what is in it instead of what has the same name here, and without it plays what is here.
To get it: the raw files in `archive_org/` beside the other recordings (which ones: `docs/sound_wanted.md`, set A), then `make.py`; or copy the folder. A game built with the folder
there carries the sounds in it, so take it out before giving a build away.

Only what nothing cleaner replaces is left there:

| sound | from | without the folder |
|---|---|---|
| a grenade near by | five blasts behind our own front | the front alone, of slowed shotguns |
| steel hit | a shooting gallery's plates | our own strike, and a made ring |
| ricochets | rifle ricochets | made |
| a shout across the yard | men's single shouts, one syllable each | made |
| siren | one cranked by hand | made |
| breath after a run | a man lifting something heavy, between his grunts | air through a throat |

## Still made from nothing (`cues.py`, `place.py`, `loops.py`)

The hum of the fence and its spark, the alarm panel, loose roofing, the mesh fence, the interface's switch, the transport coming in (`drop_ship`, never heard yet), the bed under a fight, the
echoes of yard and room. In part: a soldier's breath, the hiss of gas and smoke, the ring of a steel stair. And, where `local/` is missing, what the table above says.

A recording takes the place of any of them without a change to the code: put it here as `name_1.ogg`, `name_2.ogg` and so on, by the names in `SoundTable.cs`, or in `local/` if it may not be given away. Mono for what
stands in a place, stereo for `tail_yard`, `tail_open`, `tail_room`, `wind`, `grass` and `room_tone`.
