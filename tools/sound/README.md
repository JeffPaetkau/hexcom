# Making and checking the sound

- `make.py [names] [--sheet folder]` makes the files, prints their loudness and draws them. Its head says what it needs.
- `test.sh out.wav [film.avi]` has the game itself play the sounds of a raid, a minute and a half, into a file: steps, a far shot, a firefight, a man hit, a grenade near and far, the alarm, the
  same from indoors, a pistol and a knife nobody is to hear, gas, three falls, and silence round them. What happens when is printed. The place in it is the real outpost, so walls, distance and echoes are as in play. No window, unless a film is
  asked for, and that one is drawn on a desktop nobody sees (`tools/unseen.py`). Takes two or three minutes: without a display the sound runs slower than the clock, and the game waits for it.
- `film.py` cuts what may not be given away, into `game/assets/sound/local/`; ask `make.py` for it as `local/name`.
