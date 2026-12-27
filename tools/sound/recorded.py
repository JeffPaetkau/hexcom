"""
What is cut from recordings rather than made: shots, their answers, steps, hands on steel. Where there is no recording of a thing it is put together from pieces of
others, and where not even that will do it stays made (cues.py, place.py). Read last, so that what is here stands in for what has the same name there.

The recordings are not in the repository (330 MB). They are looked for in HEXCOM_SOUND_MATERIAL, or in material/sound beside the worktrees; game/assets/sound/SOURCES.md
says where they come from.
"""
import functools
import os
import subprocess

from synth import *
from cues import cue

HOME = os.environ.get('HEXCOM_SOUND_MATERIAL') or os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'material', 'sound'))
GUNS = 'firearms/out/Prepared SFX Library/'
SNOW = 'gravel/out/Corsica_S-Walking_in_Snow/Corsica_S-Walking_on_snow_covered_gravel_'


@functools.lru_cache(None)
def read(name):
    if not os.path.isdir(HOME):
        raise SystemExit(f'No recordings in {HOME}: this sound cannot be made. Name others to make only those.')
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', os.path.join(HOME, name), '-ar', str(SR), '-ac', '2', '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    return np.frombuffer(raw, 'f4').reshape(-1, 2).astype(float)


def mono(x):
    """The better of the two microphones. The sum of both would take out of a shot whatever reached them half a wave apart."""
    return x[:, np.argmax(np.max(np.abs(x), 0))]


def cut(name, at, seconds, before=0.0012):
    """From the instant it begins, looked for just around the time given, so that every take of a thing starts alike."""
    x = read(name)
    a, b = int((at - 0.03) * SR), int((at + 0.05) * SR)
    m = np.max(np.abs(x[a:b]), 1)
    first = a + int(np.argmax(m > 0.12 * m.max())) - int(before * SR)
    return x[max(first, 0):first + int(seconds * SR)].copy()


def pitch(x, rate):
    """Played faster or slower, as a tape is."""
    n = int(len(x) / rate)
    dark = lp(x, 0.45 * SR / rate, 4) if rate > 1.02 else x
    return np.interp(np.arange(n) * rate, np.arange(len(x)), dark)


def pick(rng, things):
    return things[int(rng.integers(len(things)))]


# ---- places and sparks: made -----------------------------------------------------------------------------------------------------------

def early(rng, y, count, first, last, dark):
    """Ground, kerbs and walls close by, each a little duller than the last."""
    out = y.copy()
    for at in np.sort(rng.uniform(first, last, count)):
        part = lp(y, dark * rng.uniform(0.4, 1))
        put(out, part, at, rng.choice([-1, 1]) * 0.55 * np.exp(-at / last * 1.8) * rng.uniform(0.4, 1))
    return out


def answer(rng, seconds, dark, bottom, walls, lumps):
    """Two ears of what comes back from a place: single walls first, then all of it at once, each later part duller."""
    n = int(seconds * SR)
    out = []
    at = np.sort(rng.uniform(0.05, seconds * 0.45, walls))
    gains = np.exp(-at / seconds * 4) * rng.uniform(0.4, 1, walls)
    beat = np.interp(np.linspace(0, 1, n), np.linspace(0, 1, 40), 1 + lumps * rng.uniform(-1, 1, 40))
    for _ in range(2):
        wash = rng.standard_normal(n) * decay(n, seconds * 1.05, 0.03, 0.75) * beat
        ir = unit(sweep(wash, glide(seconds, dark, bottom, 5 / seconds), 0.6)) * 0.8
        for a, g in zip(at, gains):
            k = 700
            tap = lp(rng.standard_normal(k) * np.hanning(k), dark * 0.45, 3)
            put(ir, unit(tap), a + rng.uniform(-0.004, 0.004), g * 0.8)
        out.append(hp(ir, 60))
    return out


def discharge(rng, seconds, drive, low):
    y = silence(seconds)
    put(y, friedlander(0.22), 0, 1.0)
    for at in np.cumsum(rng.exponential(0.0035, 14)):                                       # the arc breaks and strikes again
        put(y, friedlander(rng.uniform(0.06, 0.2)), at, rng.choice([-1, 1]) * np.exp(-at * 45) * rng.uniform(0.3, 0.9))
    air = hp(white(rng, seconds), 1200) * decay(seconds * SR, seconds * 0.35, 0.0002)
    put(y, unit(air), 0, 0.5)
    put(y, thud(rng, low, 0.07), 0.001, 0.75)
    return fade(fold(unit(early(rng, y, 10, 0.004, 0.05, 6000)), drive), 0.06)


# ---- shots -----------------------------------------------------------------------------------------------------------------------------

# Close by the muzzle, one round at a time: where in the file each begins.
AK = [('AK-47/C_28P.wav', t) for t in (0.61, 3.26, 6.02, 9.16)]
SKS = [('SKS/U_14P.wav', t) for t in (3.58, 6.75, 10.21, 13.29, 16.78)]
MOSIN = [('Mosin Nagant/M_21P.wav', t) for t in (1.03, 5.02, 9.16, 14.14)]
BOLT = [('Tikka/W_29P.wav', 0.58), ('Tikka/W_29P.wav', 5.66), ('Arisaka/E_25P.wav', 0.52), ('Arisaka/E_25P.wav', 4.03)]
PPSH = [('PPSh/P_30P.wav', t) for t in (0.97, 4.39, 8.24, 11.42, 15.09)]
SWEDE = [('Carl Gustav M45/G_31P.wav', t) for t in (0.31, 3.50, 6.73)]
SHOTGUN = [('Nova/O_21P.wav', 0.43), ('Nova/O_21P.wav', 3.47), ('Model 12/K_22P.wav', 0.84), ('Model 12/K_22P.wav', 7.45), ('Mossberg/N_30P.wav', 1.70), ('Mossberg/N_30P.wav', 4.96)]
SMALL = [('Ruger Mark III/R_35P.wav', 0.48), ('Ruger Mark III/R_35P.wav', 4.48), ('Ruger Single Six/S_14P.wav', 0.67), ('Ruger Single Six/S_14P.wav', 5.45)]

# Down the range: the round goes by first, then the blast arrives, then everything round about answers for three seconds.
DOWN = [('AK-47/C_31P.wav', 0.34), ('AK-47/C_31P.wav', 4.40), ('SKS/U_19P.wav', 2.61), ('SKS/U_19P.wav', 8.02), ('SKS/U_19P.wav', 12.79), ('AR-15/D_24P.wav', 0.55), ('AR-15/D_24P.wav', 3.91)]
DOWN_HEAVY = [('Mosin Nagant/M_26P.wav', t) for t in (1.14, 6.10, 10.74)] + [('Tikka/W_24P.wav', 0.75), ('Arisaka/E_18P.wav', 4.49)]


def bands(x):
    """The colour of a shot in half octaves, dB."""
    f = np.fft.rfftfreq(1 << 15, 1 / SR)
    p = np.abs(np.fft.rfft(x, 1 << 15)) ** 2
    mid = 40 * 2 ** (np.arange(18) / 2)
    return mid, np.array([10 * np.log10(np.mean(p[(f > m / 1.19) & (f < m * 1.19)]) + 1e-12) for m in mid])


@functools.lru_cache(None)
def family(which):
    """
    Several guns of a kind, coloured alike: one soldier's rifle, not another one with every round. Only the shot: from 0.14 s on it is the place where it was recorded
    that is heard, and the game answers with its own.
    """
    takes = [hp(mono(cut(GUNS + f, t, 0.5)), 45, 2) for f, t in {'rifle': AK + SKS, 'marksman': MOSIN + BOLT, 'smg': PPSH + SWEDE}[which]]
    takes = [x / np.sqrt(np.sum(x ** 2)) for x in takes]
    colours = [bands(x)[1] for x in takes]
    mid, wanted = bands(takes[0])[0], np.mean(colours, 0)
    out = []
    for x, colour in zip(takes, colours):
        gain = np.clip(wanted - colour, -7, 7) * 0.8
        n = 1 << 15
        f = np.maximum(np.fft.rfftfreq(n, 1 / SR), 1)
        curve = 10 ** (np.interp(np.log2(f), np.log2(mid), gain) / 20)
        # Shortest answer that has this colour, so nothing is heard before the shot.
        log = np.fft.irfft(np.log(curve), n)
        log[1:n // 2] *= 2
        log[n // 2 + 1:] = 0
        out.append(unit(np.fft.irfft(np.fft.rfft(x, n) * np.exp(np.fft.rfft(log)), n)[:len(x)]))
    return out


def body(which, take, seconds, drive, deep=0.55):
    x = family(which)[take][:int(seconds * SR)]
    # What small microphones do not catch is felt in the chest: the same shot an octave and more down, below everything else.
    low = lp(pitch(family(which)[take], 0.45), 240, 3)[:len(x)]
    # And they stood it better than an ear would: a little is squeezed, or it is all edge and no weight.
    return fade(fold(unit(x + deep * unit(low)), drive), seconds * 0.6)


def takes(name, count, lufs, quality=4):
    """Like @cue, for what is cut in order rather than thrown: the function is told which take it makes."""
    def keep(f):
        turn = iter(range(10 ** 6))
        cue(name, count, lufs, quality)(lambda rng: f(rng, next(turn)))
        return f
    return keep


@takes('rifle_body', 9, -18, 5)
def rifle_body(rng, i):
    return body('rifle', i, 0.14, 2.2)


@takes('marksman_body', 8, -17, 5)
def marksman_body(rng, i):
    return body('marksman', i, 0.145, 2.8, 0.75)


@takes('smg_body', 8, -20, 5)
def smg_body(rng, i):
    return body('smg', i, 0.12, 1.8, 0.35)


def going_by(which, i, seconds):
    f, t = which[i % len(which)]
    x = mono(cut(GUNS + f, t, seconds))
    return fade(hp(x, 700, 2), seconds * 0.6)


@takes('rifle_crack', 7, -19)
def rifle_crack(rng, i):
    return going_by(DOWN, i, 0.028)


@takes('marksman_crack', 5, -18)
def marksman_crack(rng, i):
    return going_by(DOWN_HEAVY, i, 0.03)


@takes('round_passing', 7, -18)
def round_passing(rng, i):
    """The same from close by, with the air closing behind it."""
    y = silence(0.3)
    put(y, unit(going_by(DOWN, i, 0.028)), 0)
    whip = sweep(white(rng, 0.2), (5200, 900), 1.2, 'band') * decay(0.2 * SR, 0.12, 0.004)
    put(y, unit(whip), 0.002, 0.16)
    return fade(y, 0.06)


def returning(f, t, start, seconds, dark=None):
    """What came back to the microphones after a shot, and none of the shot."""
    x = cut(GUNS + f, t, start + seconds + 0.01)[int(start * SR):]
    x = np.stack([hp(c, 70, 3) for c in x.T], 1)
    if dark:
        x = np.stack([lp(c, dark) for c in x.T], 1)
    k = int(0.03 * SR)
    x[:k] *= (np.sin(np.linspace(0, np.pi / 2, k)) ** 2)[:, None]
    return np.stack([fade(c, seconds * 0.35) for c in x.T], 1)


@takes('tail_open', 7, -22)
def tail_open(rng, i):
    return returning(*DOWN[i], 0.12 if i < 5 else 0.09, 3.0)


@takes('tail_yard', 6, -20)
def tail_yard(rng, i):
    """The first second of it, and walls: this yard's are made, and rung by a recorded shot."""
    shot = family('rifle')[i][:int(0.12 * SR)]
    near = np.stack([signal.fftconvolve(shot, ir)[:int(1.1 * SR)] for ir in answer(rng, 1.1, 3600, 600, 8, 0.35)], 1)
    real = returning(*DOWN[i], 0.10, 1.1)[:len(near)]
    y = near / np.max(np.abs(near)) + 1.3 * real[:len(near)] / np.max(np.abs(real))
    return np.stack([fade(c, 0.5, 0.012) for c in y.T], 1)


@takes('tail_room', 6, -17)
def tail_room(rng, i):
    n = int(0.45 * SR)
    shot = family('rifle')[i + 2][:int(0.12 * SR)]
    y = []
    for _ in range(2):
        ir = early(rng, np.concatenate([[0.0], rng.standard_normal(n - 1) * decay(n - 1, 0.34, 0.002)]), 6, 0.004, 0.03, 6000)
        y.append(hp(signal.fftconvolve(shot, sweep(ir, (8000, 1500)))[:n], 120))
    return np.stack([fade(unit(c), 0.2, 0.001) for c in y], 1)


@takes('slap', 7, -20)
def slap(rng, i):
    return fade(lp(hp(family('rifle')[i][:int(0.12 * SR)], 120), 2300), 0.06)


@takes('shot_far', 7, -20)
def shot_far(rng, i):
    """The same shots as down the range, with the air of another hundred metres taken off the top."""
    f, t = DOWN[i]
    x = hp(mono(cut(GUNS + f, t, 2.8)), 55)
    near, rest = lp(x, 650, 2), lp(x, 1100)
    # At that distance the blast is not much louder than what follows it.
    k = int(0.1 * SR)
    y = rest * 2.2
    y[:k] = near[:k] * 0.55 + y[:k] * np.linspace(0, 1, k)
    return fade(y, 1.2)


# ---- hands on steel ----------------------------------------------------------------------------------------------------------------------

# A pump worked, a bolt drawn, a drum knocked home: small, between the shots.
HANDS = [('Model 12/K_22P.wav', 3.25, 0.16), ('Model 12/K_22P.wav', 4.19, 0.17), ('Model 12/K_22P.wav', 4.69, 0.2), ('Model 12/K_17P.wav', 3.07, 0.14), ('Model 12/K_17P.wav', 3.91, 0.15),
         ('PPSh/P_18P.wav', 9.40, 0.12), ('PPSh/P_18P.wav', 27.62, 0.2), ('PPSh/P_18P.wav', 29.70, 0.12)]


@functools.lru_cache(None)
def hand(i):
    f, t, seconds = HANDS[i % len(HANDS)]
    a = int(t * SR)
    x = hp(mono(read(GUNS + f)[a:a + int(seconds * SR)]), 260, 3)
    return unit(fade(x, 0.03, 0.004))


def steel(rng, rate=1.0, which=None):
    """The whole of a movement: it slides, and then it stops."""
    return pitch(hand(int(rng.integers(len(HANDS))) if which is None else which), rate * rng.uniform(0.95, 1.05))


def clank(rng, rate=1.0, which=None, seconds=0.09):
    """Only where it stops: steel on steel."""
    x = hand(int(rng.integers(len(HANDS))) if which is None else which)
    e = np.sqrt(lp(x ** 2, 400).clip(0))
    top = int(np.argmax(e))
    start = top - int(np.argmax(e[top::-1] < 0.25 * e[top]))
    x = np.concatenate([x[max(0, start - 40):], silence(0.03)])[:int(seconds * rate * SR)]
    x = pitch(x, rate * rng.uniform(0.95, 1.05))
    return unit(fade(x, 0.6 * len(x) / SR, 0.0005))


@takes('rifle_works', 8, -26)
def rifle_works(rng, i):
    """Bolt back and home."""
    y = silence(0.2)
    put(y, clank(rng, 1.5, i, 0.03), 0.006, 0.6)
    put(y, clank(rng, 1.25, i + 3, 0.06), 0.058 * rng.uniform(0.94, 1.06), 1.0)
    return fade(y, 0.04)


for _name, _rate in (('marksman', 1.0), ('smg', 1.5)):
    takes(f'{_name}_works', 6, -26)(lambda rng, i, rate=_rate: fade(np.concatenate([clank(rng, rate, i, 0.05), clank(rng, rate * 0.85, i + 2, 0.07)]), 0.03))


@takes('reload', 5, -20)
def reload(rng, i):
    y = silence(1.7)
    put(y, clank(rng, 1.7, i + 5, 0.04), 0.02, 0.45)                              # the catch
    put(y, steel(rng, 0.95, i), 0.10, 0.35)                                                 # out it comes
    put(y, rustle(rng, 0.5), 0.28, 0.22)                                                    # the pouch
    put(y, clank(rng, 1.3, i + 6, 0.05), 0.82, 0.35)                                              # on to the lip
    put(y, clank(rng, 0.8, i + 1, 0.12), 0.94, 1.0)                                               # home
    put(y, thud(rng, 190, 0.03), 0.95, 0.3)
    put(y, steel(rng, 1.05, i + 3), 1.28, 0.75)                                             # bolt back
    put(y, clank(rng, 1.0, i + 4), 1.46, 0.95)                                              # and forward
    return fade(y, 0.08)


@takes('dry_fire', 3, -26)
def dry_fire(rng, i):
    return fade(np.concatenate([clank(rng, 1.9, i, 0.05), silence(0.02)]), 0.03)


# ---- boots ----------------------------------------------------------------------------------------------------------------------------------

GRAVEL = [f'{SNOW}{i:02d}.flac' for i in range(1, 19)] + [f'{SNOW}and_ice_{i:02d}.flac' for i in range(1, 25)]
TAPS = [f'metal/out/metal_steps_{i:02d}.wav' for i in range(1, 26)]
KNOCKS = ['steps/out/wood01.ogg', 'steps/out/wood02.ogg', 'steps/out/wood03.ogg', 'steps/out/stone01.ogg']
LEAVES = ['steps/out/leaves01.ogg', 'steps/out/leaves02.ogg']


@functools.lru_cache(None)
def piece(name, low=80):
    """A whole small recording, started where it starts, with the rumble and the hiss under it taken down."""
    x = hp(mono(read(name)), low, 3)
    e = np.sqrt(lp(x ** 2, 60).clip(0))
    first = int(np.argmax(e > 0.12 * e.max()))
    x, e = x[max(0, first - 300):], e[max(0, first - 300):]
    floor = np.percentile(e, 12)
    return unit(fade(x * np.clip((e - floor) / (2.5 * floor + 1e-9), 0.05, 1), 0.06, 0.003))


def knock(rng, rate):
    """Weight on something hollow."""
    x = lp(pitch(piece(pick(rng, KNOCKS), 40), rate * rng.uniform(0.92, 1.08)), 1400)
    return unit(x * decay(len(x), 0.075 / rate ** 0.7, 0.001))


def grit(rng, seconds, rate=1.0):
    x = pitch(piece(pick(rng, GRAVEL)), rate * rng.uniform(0.9, 1.1))
    return fade(unit(hp(x, 900)[:int(seconds * SR)]), min(seconds, len(x) / SR) * 0.4)


def rustle(rng, seconds):
    """Cloth and webbing out of dry leaves: slower, and with the crackle taken off."""
    y = silence(seconds)
    for at in (0.0, seconds * rng.uniform(0.35, 0.55)):
        x = pitch(piece(pick(rng, LEAVES), 200), rng.uniform(0.5, 0.72))
        put(y, unit(lp(x, 3600)) * np.hanning(len(x)) ** 0.7, at, rng.uniform(0.5, 1))
    return fade(unit(y), seconds * 0.3)


@takes('step_dirt', 16, -24)
def step_dirt(rng, i):
    x = piece(GRAVEL[(i * 5 + 1) % len(GRAVEL)])[:int(0.45 * SR)]
    y = np.concatenate([lp(x, 6500), silence(0.03)])
    put(y, knock(rng, 0.6)[:int(0.12 * SR)], 0.01, 0.3)
    return fade(y, 0.12)


@takes('step_concrete', 14, -24)
def step_concrete(rng, i):
    """The heels recorded had steel on them. A rubber sole is what is left of that below two kilohertz, with sand under it."""
    y = silence(0.36)
    tap = pitch(piece(TAPS[(i * 3) % len(TAPS)], 60), rng.uniform(0.8, 0.95))
    put(y, unit(lp(tap, 1900)), 0, 0.8)
    put(y, pitch(piece('steps/out/stone01.ogg', 60), rng.uniform(0.85, 1.15)), 0, 0.45)
    put(y, grit(rng, 0.2), 0.03, 0.30)
    return fade(y, 0.1)


def step_plate(rng):
    """A stair or a deck of steel giving under a boot. Made: nobody recorded one."""
    return unit(ring(rng, 0.45, plate(rng, rng.uniform(170, 215), 12, 0.22, 0.8, 0.8), 0.015))


@takes('step_metal', 12, -23)
def step_metal(rng, i):
    y = silence(0.5)
    put(y, pitch(piece(TAPS[(i * 2 + 1) % len(TAPS)], 60), rng.uniform(0.7, 0.85)), 0, 0.8)
    put(y, step_plate(rng), 0.002, 0.35)
    put(y, knock(rng, 0.8), 0, 0.4)
    return fade(y, 0.12)


@takes('crouch_step', 12, -28)
def crouch_step(rng, i):
    """Set down slowly: the same ground without the knock."""
    x = pitch(piece(GRAVEL[(i * 7 + 3) % len(GRAVEL)]), rng.uniform(0.7, 0.85))[:int(0.5 * SR)]
    return fade(lp(x, 3200) * swell(len(x), [(0, 0.1), (0.3, 1), (1, 0.7)]), 0.15, 0.02)


@takes('webbing', 12, -30)
def webbing(rng, i):
    y = rustle(rng, rng.uniform(0.24, 0.42))
    if i % 2:
        put(y, clank(rng, 1.6, None, 0.04), rng.uniform(0.03, 0.15), rng.uniform(0.1, 0.35))
    return fade(y, 0.05)


@takes('body_fall', 6, -19)
def body_fall(rng, i):
    """Knees, then the rest of him, then what he carried."""
    y = silence(1.1)
    for at, rate, much in ((0.04, 0.62, 0.6), (0.27, 0.42, 1.0), (0.40, 0.55, 0.5)):
        put(y, knock(rng, rate), at * rng.uniform(0.9, 1.12), much)
    put(y, rustle(rng, 0.6), 0.02, 0.35)
    put(y, grit(rng, 0.4, 0.8), 0.28, 0.3)
    put(y, clank(rng, 0.9), rng.uniform(0.3, 0.42), 0.35)
    put(y, clank(rng, 1.3), rng.uniform(0.45, 0.6), 0.15)
    return fade(y, 0.2)


@takes('vault', 5, -23)
def vault(rng, i):
    y = silence(1.0)
    put(y, knock(rng, 0.9), 0.0, 0.4)
    put(y, rustle(rng, 0.5), 0.05, 0.5)
    put(y, clank(rng, 1.4), 0.2, 0.12)
    for at in (0.55, 0.61):
        put(y, step_concrete(rng, int(rng.integers(20))), at, 0.8)
    put(y, knock(rng, 0.6), 0.55, 0.6)
    return fade(y, 0.12)


# ---- what is hit: put together from pieces ---------------------------------------------------------------------------------------------------

def rubble(rng, seconds, much, low=700):
    """Bits coming down, out of boots on ice and gravel."""
    y = silence(seconds)
    for _ in range(int(much)):
        at = rng.beta(1.1, 3) * seconds * 0.9
        x = piece(pick(rng, GRAVEL))
        a = int(rng.uniform(0, max(1, len(x) - 0.12 * SR)))
        bit = hp(x[a:a + int(rng.uniform(0.03, 0.1) * SR)], low)
        put(y, fade(unit(pitch(bit, rng.uniform(0.8, 1.5))), 0.02, 0.002), at, rng.uniform(0.1, 0.7) * np.exp(-2.6 * at / seconds))
    return y


def strike(rng, hard):
    """The instant of it: the front of a small round, all edge."""
    f, t = pick(rng, SMALL)
    return unit(hp(mono(cut(GUNS + f, t, 0.03)), hard) * decay(int(0.03 * SR), 0.018))


@takes('hit_concrete', 8, -19)
def hit_concrete(rng, i):
    y = silence(0.75)
    put(y, strike(rng, 900), 0, 0.8)
    put(y, pitch(piece('steps/out/stone01.ogg', 60), rng.uniform(0.7, 1.1)), 0, 0.8)
    put(y, rubble(rng, 0.7, 22, 1100), 0.02, 0.35)
    return fade(fold(y, 1.3), 0.2)


@takes('hit_dirt', 8, -20)
def hit_dirt(rng, i):
    y = silence(0.7)
    put(y, lp(strike(rng, 250), 2500), 0, 0.6)
    put(y, knock(rng, 0.55), 0, 0.9)
    put(y, pitch(piece('steps/out/mud02.ogg', 100), rng.uniform(0.7, 1.0)), 0.004, 0.5)
    put(y, lp(rubble(rng, 0.65, 26, 400), 4200), 0.03, 0.35)
    return fade(y, 0.2)


@takes('hit_metal', 8, -18)
def hit_metal(rng, i):
    y = silence(0.9)
    put(y, strike(rng, 1200), 0, 0.8)
    put(y, clank(rng, 0.6, i, 0.16), 0, 0.7)
    put(y, unit(ring(rng, 0.8, plate(rng, rng.uniform(300, 700), 18, rng.uniform(0.15, 0.35), 1.0, 0.84), 0.015)), 0, 0.4)
    return fade(fold(y, 1.3), 0.25)


@takes('hit_wood', 6, -20)
def hit_wood(rng, i):
    y = silence(0.5)
    put(y, strike(rng, 700), 0, 0.5)
    put(y, pitch(piece(KNOCKS[i % 3], 60), rng.uniform(1.0, 1.4)), 0, 1.0)
    put(y, rubble(rng, 0.4, 7, 900), 0.02, 0.3)
    return fade(y, 0.15)


@takes('hit_body', 7, -21)
def hit_body(rng, i):
    y = silence(0.4)
    put(y, knock(rng, 0.6), 0, 1.0)
    put(y, lp(strike(rng, 200), 1300), 0, 0.5)
    put(y, pitch(piece('steps/out/mud02.ogg', 100), rng.uniform(0.6, 0.8)), 0.002, 0.3)
    put(y, rustle(rng, 0.3), 0.01, 0.12)
    return fade(y, 0.12)


@takes('hit_armour', 7, -18)
def hit_armour(rng, i):
    y = silence(0.45)
    put(y, strike(rng, 900), 0, 0.7)
    put(y, clank(rng, 0.7, i), 0, 0.5)
    put(y, knock(rng, 0.7), 0, 0.9)
    put(y, rustle(rng, 0.3), 0.01, 0.06)
    return fade(y, 0.12)


@takes('grenade_body', 6, -10, 5)
def grenade_body(rng, i):
    """Three shotguns, slowed until they are something else, and the ground giving under them."""
    y = silence(0.9)
    for k, (rate, much, drive) in enumerate(((0.62, 0.8, 2.5), (0.40, 1.0, 3.5), (0.27, 0.8, 3.0))):
        f, t = SHOTGUN[(i + k * 2) % len(SHOTGUN)]
        put(y, fold(unit(pitch(fade(hp(mono(cut(GUNS + f, t, 0.13)), 40), 0.06), rate * rng.uniform(0.95, 1.05))), drive), 0.0008 * k, much)
    put(y, thud(rng, 58, 0.35), 0.002, 1.1)
    return fade(fold(unit(y), 2.2), 0.4)


@takes('grenade_earth', 5, -24)
def grenade_earth(rng, i):
    y = silence(2.8)
    put(y, rubble(rng, 2.6, 260, 500), 0.12, 0.7)
    for _ in range(14):
        put(y, knock(rng, rng.uniform(0.5, 1.0)), 0.4 + rng.exponential(0.45), rng.uniform(0.06, 0.35))
    return fade(y[:int(2.8 * SR)], 0.5)


@takes('grenade_far', 5, -20)
def grenade_far(rng, i):
    """From a hundred metres: the heaviest rifles as heard down the range, at less than half their speed, and what the land gave back with them."""
    f, t = DOWN_HEAVY[i]
    x = pitch(hp(mono(cut(GUNS + f, t, 1.5)), 60), 0.45)
    k = int(0.12 * SR)
    y = lp(x, 900) * 2.0
    y[:k] = lp(x, 420, 3)[:k] * 0.7 + y[:k] * np.linspace(0, 1, k) ** 2
    return fade(y, 1.6, 0.003)


@takes('grenade_throw', 4, -26)
def grenade_throw(rng, i):
    y = silence(0.6)
    put(y, clank(rng, 1.8, i, 0.04), 0, 0.35)
    put(y, rustle(rng, 0.45), 0.05, 0.9)
    return fade(y, 0.1)


# ---- men -------------------------------------------------------------------------------------------------------------------------------------

GROANS = 'freesound/256603__kodack__male-grunts.wav'


def groan(at, seconds, rate):
    x = hp(mono(read(GROANS))[int(at * SR):int((at + seconds) * SR)], 110, 3)
    return fade(pitch(x, rate), 0.16, 0.01)


@takes('hurt', 6, -20)
def hurt(rng, i):
    """Three of them from one man, and again as if from a heavier one."""
    return groan((0.28, 3.63, 6.98)[i % 3], 0.62, (1.04, 0.92)[i // 3])


@takes('hurt_last', 3, -21)
def hurt_last(rng, i):
    return groan((0.28, 3.63, 6.98)[i], 0.70, 0.83)


# ---- doors ------------------------------------------------------------------------------------------------------------------------------------

@takes('door_open', 4, -22)
def door_open(rng, i):
    y = silence(1.3)
    put(y, steel(rng, 0.9, i), 0.0, 0.8)
    put(y, clank(rng, 0.6, i + 2, 0.15), 0.13, 0.9)
    k = int(0.6 * SR)
    groan = sweep(tilt(rng, 0.6, 2), 260 + 90 * lp(white(rng, 0.6), 5)[:k] * 20, 9, 'band')[:k] * swell(k, [(0, 0), (0.2, 1), (0.7, 0.6), (1, 0)])
    put(y, unit(groan), 0.25, 0.16)
    return fade(y, 0.15)


@takes('door_shut', 4, -19)
def door_shut(rng, i):
    y = silence(1.0)
    put(y, knock(rng, 0.35), 0.0, 1.0)
    put(y, clank(rng, 0.45, i, 0.2), 0.004, 0.6)
    put(y, step_plate(rng), 0.0, 0.25)
    put(y, clank(rng, 0.8, i + 3), 0.09, 0.5)
    return fade(y, 0.3)


@takes('data_core', 2, -24)
def data_core(rng, i):
    """Two catches, a plug pulled, the thing out of its slides and into a bag."""
    y = silence(1.8)
    for at, rate, much in ((0.02, 1.3, 0.7), (0.27, 1.25, 0.8), (0.58, 1.8, 0.5), (0.78, 0.8, 0.5)):
        put(y, clank(rng, rate), at, much)
    put(y, knock(rng, 0.8), 1.08, 0.5)
    put(y, rustle(rng, 0.55), 1.12, 0.45)
    return fade(y, 0.15)


# ---- energy: still made, on the front of a real report -------------------------------------------------------------------------------------------

def loose(rng, seconds, drive, low, rate):
    f, t = pick(rng, SMALL)
    y = 0.7 * discharge(rng, seconds, drive, low)
    put(y, unit(pitch(hp(mono(cut(GUNS + f, t, 0.12)), 60), rate)), 0, 1.0)
    return fade(y, seconds * 0.4)


cue('energy_carbine', 6, -16)(lambda rng: loose(rng, 0.26, 2.0, 170, 0.8))
cue('energy_rifle', 5, -14)(lambda rng: loose(rng, 0.42, 2.6, 110, 0.55))
