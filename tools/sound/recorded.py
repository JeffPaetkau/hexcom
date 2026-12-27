"""
What is cut from recordings rather than made: shots, their answers, steps, hands on steel, cloth, glass, doors, wind. Where there is no recording of a thing it is put together from pieces of
others, and where not even that will do it stays made (cues.py, place.py). Read last, so that what is here stands in for what has the same name there.

The recordings are not in the repository (640 MB, and the film library). They are looked for in HEXCOM_SOUND_MATERIAL, or in material/sound beside the worktrees; game/assets/sound/SOURCES.md
says where they come from.
"""
import functools
import glob
import os
import subprocess

from synth import *
from cues import cue
from loops import loop

HOME = os.environ.get('HEXCOM_SOUND_MATERIAL') or os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'material', 'sound'))
GUNS = 'firearms/out/Prepared SFX Library/'
SNOW = 'gravel/out/Corsica_S-Walking_in_Snow/Corsica_S-Walking_on_snow_covered_gravel_'


@functools.lru_cache(None)
def read(name):
    if not os.path.isdir(HOME):
        raise SystemExit(f'No recordings in {HOME}: this sound cannot be made. Name others to make only those.')
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', os.path.join(HOME, name), '-ar', str(SR), '-ac', '2', '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    return np.frombuffer(raw, 'f4').reshape(-1, 2).astype(float)


def free(number):
    """One of the Freesound recordings, by its number there."""
    found = glob.glob(os.path.join(HOME, 'freesound', f'{number}__*'))
    if not found:
        raise SystemExit(f'No Freesound recording {number} in {HOME}.')
    return 'freesound/' + os.path.basename(found[0])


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


def span(name, a, b, low=60):
    """A stretch of a recording, one channel."""
    return hp(mono(read(name))[int(a * SR):int(b * SR)], low, 3)


def hushed(x, noise, most=16, over=1.6):
    """The hiss of the film taken down, by what it is where nothing else is heard."""
    n = 1024
    _, _, q = signal.stft(noise, SR, nperseg=n, noverlap=768)
    _, _, s = signal.stft(x, SR, nperseg=n, noverlap=768)
    floor = np.mean(np.abs(q) ** 2, 1)[:, None] * over
    gain = np.maximum(1 - floor / (np.abs(s) ** 2 + 1e-12), 0)
    gain = signal.convolve2d(gain, np.ones((3, 5)) / 15, 'same')                            # no twittering
    _, y = signal.istft(s * np.maximum(gain, 10 ** (-most / 20)), SR, nperseg=n, noverlap=768)
    return y[:len(x)]


def falling(x, quick, slow, rest):
    """The fall that the film held up: most of it at once, the rest slowly."""
    at = np.arange(len(x)) / SR
    return x * ((1 - rest) * np.exp(-at / quick) + rest * np.exp(-at / slow))


def closed(x, over):
    """A loop: its end laid over its beginning, both at equal power, for neither knows the other's waves."""
    k = int(over * SR)
    y = x[:-k].copy()
    w = np.linspace(0, np.pi / 2, k)
    shape = (np.sin(w), np.cos(w)) if x.ndim == 1 else (np.sin(w)[:, None], np.cos(w)[:, None])
    y[:k] = x[:k] * shape[0] + x[-k:] * shape[1]
    return y


def meeting(x, over, most):
    """A loop of something that turns: cut where the end is most like the beginning, so that no stroke is lost or doubled."""
    k, reach = int(over * SR), int(most * SR)
    tail = x[-k - reach:]
    at = int(np.argmax(signal.correlate(tail, x[:k], 'valid', 'fft')))
    x = x[:len(x) - len(tail) + at + k]
    w = np.linspace(0, 1, k)
    y = x[:-k].copy()
    y[:k] = x[:k] * w + x[-k:] * (1 - w)
    return y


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


# ---- shots -----------------------------------------------------------------------------------------------------------------------------

# Close by the muzzle, one round at a time: where in the file each begins.
AK = [('AK-47/C_28P.wav', t) for t in (0.61, 3.26, 6.02, 9.16)]
SKS = [('SKS/U_14P.wav', t) for t in (3.58, 6.75, 10.21, 13.29, 16.78)]
MOSIN = [('Mosin Nagant/M_21P.wav', t) for t in (1.03, 5.02, 9.16, 14.14)]
BOLT = [('Tikka/W_29P.wav', 0.58), ('Tikka/W_29P.wav', 5.66), ('Arisaka/E_25P.wav', 0.52), ('Arisaka/E_25P.wav', 4.03)]
PPSH = [('PPSh/P_30P.wav', t) for t in (0.97, 4.39, 8.24, 11.42, 15.09)]
SWEDE = [('Carl Gustav M45/G_31P.wav', t) for t in (0.31, 3.50, 6.73)]
SHOTGUN = [('Nova/O_21P.wav', 0.43), ('Nova/O_21P.wav', 3.47), ('Model 12/K_22P.wav', 0.84), ('Model 12/K_22P.wav', 7.45), ('Mossberg/N_30P.wav', 1.70), ('Mossberg/N_30P.wav', 4.96)]
LIGHT = [('AR-15/D_32P.wav', 0.70), ('AR-15/D_32P.wav', 5.64), ('Savage 10 .300 Blackout/T_27P.wav', 0.95), ('Savage 10 .300 Blackout/T_27P.wav', 4.96)]
PISTOLS = [('Walther PPQ/X_39P.wav', t) for t in (1.40, 6.44, 10.66)] + [('Bersa/F_47P.wav', t) for t in (0.33, 4.40)]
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
    takes = [hp(mono(cut(GUNS + f, t, 0.5)), 45, 2) for f, t in {'light': LIGHT, 'rifle': AK + SKS, 'pistol': PISTOLS, 'marksman': MOSIN + BOLT, 'smg': PPSH + SWEDE}[which]]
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


@takes('rifle_body', 8, -18, 5)
def rifle_body(rng, i):
    """Ours: a light round out of a short closed gun. Hard, dry, and over before the other side's has properly begun."""
    x = hp(pitch(family('light')[i % 4], (1.0, 1.07)[i // 4]), 85)[:int(0.10 * SR)]
    low = lp(pitch(family('light')[i % 4], 0.6), 300, 3)[:len(x)]
    y = fold(unit(unit(x) + 0.35 * unit(hp(x, 1900)) + 0.4 * unit(low)), 2.8)
    return fade(y * np.exp(-np.maximum(np.arange(len(y)) / SR - 0.012, 0) / 0.026), 0.04)


@takes('guard_body', 9, -18, 5)
def guard_body(rng, i):
    """Theirs: older, heavier, slower. It barks, and one feels it."""
    y = body('rifle', i, 0.16, 2.4, 0.95)
    return fade(pitch(np.concatenate([y, silence(0.02)]), 0.88), 0.10)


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


# The rifle handled for its own sake, a microphone's length away: what one hears, from when, for how long.
RIFLE = 393732
OUT, IN = [(8.21, 0.30), (6.80, 0.42)], [(5.42, 0.32), (17.99, 0.40), (6.86, 0.40)]
HOME_BOLT, DRAWN = [(4.985, 0.32), (9.18, 0.40), (13.985, 0.30)], [(0.99, 0.62), (16.14, 0.62)]
CLICKS = [(3.060, 0.14), (4.612, 0.16), (15.080, 0.15)]


def handled(at, seconds, low=170, number=RIFLE):
    x = hp(mono(read(free(number)))[int(at * SR):int((at + seconds) * SR)], low, 3)
    return unit(fade(x, seconds * 0.4, 0.002))


@takes('rifle_works', 8, -26)
def rifle_works(rng, i):
    """The bolt inside a closed housing: short, and with little of the top left."""
    at, seconds = [(4.985, 0.06), (9.18, 0.06), (13.985, 0.06), (15.08, 0.05)][i % 4]
    y = silence(0.12)
    put(y, pitch(handled(at, seconds), rng.uniform(1.5, 1.7)), 0.004, 0.5)
    put(y, pitch(handled(at, seconds), rng.uniform(1.15, 1.3)), 0.034, 1.0)
    return fade(lp(y, 5200), 0.03)


@takes('guard_works', 8, -26)
def guard_works(rng, i):
    """An open bolt, back and home, with some play in it."""
    y = silence(0.24)
    put(y, clank(rng, 1.3, i, 0.04), 0.008, 0.6)
    put(y, pitch(handled(1.375, 0.12), rng.uniform(0.85, 0.95)), 0.072 * rng.uniform(0.94, 1.06), 0.8)
    put(y, clank(rng, 1.0, i + 3, 0.07), 0.080 * rng.uniform(0.94, 1.06), 0.7)
    return fade(lp(y, 6000), 0.05)


for _name, _rate in (('marksman', 1.0), ('smg', 1.5)):
    takes(f'{_name}_works', 6, -26)(lambda rng, i, rate=_rate: fade(np.concatenate([clank(rng, rate, i, 0.05), clank(rng, rate * 0.85, i + 2, 0.07)]), 0.03))


@takes('reload', 6, -20)
def reload(rng, i):
    """The catch and the magazine out, a hand at the pouch, the other one in, and the bolt let go or drawn."""
    y = silence(2.1)
    put(y, handled(*OUT[i % 2]), 0.02, 0.55)
    put(y, cloth(rng, 0.55), 0.38, 0.12)
    put(y, hard(rng), rng.uniform(0.5, 0.7), 0.12)
    put(y, handled(*pick(rng, CLICKS)), rng.uniform(0.83, 0.88), 0.14)                      # on to the lip
    put(y, handled(*IN[i % 3]), 0.93, 0.85)
    if i % 2:
        put(y, handled(*DRAWN[i // 2 % 2]), 1.42, 0.8)
    else:
        put(y, handled(*HOME_BOLT[i // 2]), 1.55, 0.9)
    return fade(y, 0.2)


@takes('dry_fire', 3, -26)
def dry_fire(rng, i):
    return handled(*CLICKS[i])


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


JACKET, WALKING = 555307, 788342
MOVES = [(0.22, 0.62), (1.80, 0.78), (3.42, 0.52), (4.64, 0.44), (12.85, 0.80)]             # an arm, a turn, a tug
LONG = [(8.25, 3.8), (14.40, 2.4)]


def cloth(rng, seconds):
    """A jacket being moved in, or trousers walked in, for so long."""
    kind = rng.uniform()
    if kind < 0.4:
        at, long_ = pick(rng, MOVES)
        x = read(free(JACKET))[int(at * SR):int((at + long_) * SR)]
    elif kind < 0.7:
        at, long_ = pick(rng, LONG)
        at += rng.uniform(0, max(0, long_ - seconds * 1.1))
        x = read(free(JACKET))[int(at * SR):int((at + seconds * 1.1) * SR)]
    else:
        at = 8.30 + 0.5567 * int(rng.integers(66))                                          # one swing of a leg
        x = read(free(WALKING))[int(at * SR):int((at + max(0.56, seconds * 1.1)) * SR)]
    x = pitch(hp(mono(x), 170, 3), rng.uniform(0.86, 1.08))
    x = np.concatenate([x, silence(max(0, seconds - len(x) / SR))])[:int(seconds * SR)]
    return unit(x * np.hanning(len(x)) ** 0.4)


TOUCHES = [(10.770, 0.09), (11.050, 0.13), (12.545, 0.08), (12.640, 0.09), (12.960, 0.10), (13.115, 0.09), (13.440, 0.12), (14.765, 0.09), (17.870, 0.08), (18.295, 0.10), (6.575, 0.07), (0.765, 0.12)]


def hard(rng):
    """Two hard plates of what armour is made of, touching: small things of the rifle, much larger."""
    y = lp(pitch(handled(*pick(rng, TOUCHES)), rng.uniform(0.48, 0.66)), 2600)
    return unit(y * decay(len(y), 0.12, 0.0008))


def heavy(rng, rate):
    """Weight on the ground: a stone dropped on earth, slowed until it is a man."""
    x = hp(mono(cut(free(319222), 0.28, 0.16)), 45)
    x = pitch(fade(x, 0.1), rate * rng.uniform(0.93, 1.08))
    y = lp(unit(x), 1500)
    put(y, knock(rng, rate), 0, 0.5)
    return unit(y)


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
    return fade(cloth(rng, rng.uniform(0.26, 0.46)), 0.08)


@takes('plates', 10, -28)
def plates(rng, i):
    """What he wears that is stiff, and the buckles that hold it."""
    y = silence(0.30)
    put(y, hard(rng), 0.0, 1.0)
    if i % 2:
        put(y, hard(rng), rng.uniform(0.05, 0.12), rng.uniform(0.3, 0.6))
    if i % 3 == 0:
        put(y, handled(*pick(rng, CLICKS)), rng.uniform(0.02, 0.10), 0.12)
    put(y, cloth(rng, 0.25), 0, 0.16)
    return fade(y, 0.08)


@takes('body_fall', 6, -19)
def body_fall(rng, i):
    """Knees, then the rest of him, then what he carried: for where nobody says how he fell."""
    y = silence(1.2)
    put(y, heavy(rng, 0.62), 0.04, 0.5)
    put(y, heavy(rng, 0.42), 0.27 * rng.uniform(0.92, 1.1), 1.0)
    put(y, cloth(rng, 0.6), 0.02, 0.12)
    put(y, hard(rng), 0.28, 0.35)
    put(y, grit(rng, 0.4, 0.8), 0.28, 0.3)
    put(y, pitch(handled(*pick(rng, HOME_BOLT)), 0.75), rng.uniform(0.36, 0.46), 0.3)
    put(y, hard(rng), rng.uniform(0.48, 0.62), 0.2)
    return fade(y, 0.25)


@takes('vault', 5, -23)
def vault(rng, i):
    y = silence(1.0)
    put(y, knock(rng, 0.9), 0.0, 0.4)
    put(y, cloth(rng, 0.5), 0.05, 0.22)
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


GRAVELLED = [(0.445, 0.85), (2.355, 0.70), (11.340, 1.20), (3.975, 0.50)]                   # a stone thrown on gravel, and what it stirs


def thrown(i, seconds, low):
    at, long_ = GRAVELLED[i % 4]
    x = mono(cut(free(179341), at + 0.02, min(seconds, long_)))
    return unit(fade(hp(x, low, 3), min(seconds, long_) * 0.4))


@takes('hit_concrete', 9, -19)
def hit_concrete(rng, i):
    """The round, stone struck with steel, and chips coming down."""
    y = silence(0.9)
    put(y, strike(rng, 900), 0, 0.8)
    stone = hp(mono(read(free(70877)))[:int(0.12 * SR)], 500)
    put(y, unit(pitch(stone * decay(len(stone), 0.07), rng.uniform(0.75, 1.15))), 0, 0.30)
    put(y, pitch(thrown(i, 0.8, 300), rng.uniform(0.85, 1.2)), 0, 0.8)
    put(y, pitch(piece('steps/out/stone01.ogg', 60), rng.uniform(0.7, 1.1)), 0, 0.5)
    put(y, rubble(rng, 0.7, 12, 1100), 0.03, 0.25)
    return fade(fold(y, 1.3), 0.25)


@takes('hit_dirt', 9, -20)
def hit_dirt(rng, i):
    y = silence(0.8)
    put(y, lp(strike(rng, 250), 2500), 0, 0.5)
    put(y, unit(hp(pitch(mono(cut(free(319222), 0.28, 0.16)), rng.uniform(0.75, 1.25)), 60)), 0, 0.9)
    if i % 2:
        put(y, lp(unit(hp(pitch(mono(cut(free(319222), 0.84, 0.16)), rng.uniform(0.6, 0.9)), 100)), 4500), 0.004, 0.4)
    put(y, knock(rng, 0.55), 0, 0.5)
    put(y, lp(pitch(thrown(i, 0.7, 250), rng.uniform(0.6, 0.85)), 4500), 0.006, 0.4)
    put(y, lp(rubble(rng, 0.65, 16, 400), 4200), 0.03, 0.25)
    return fade(y, 0.25)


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
    put(y, cloth(rng, 0.3), 0.01, 0.04)
    return fade(y, 0.12)


@takes('hit_armour', 7, -18)
def hit_armour(rng, i):
    """A plate that holds: it cracks like a dish, and the man behind it gives."""
    y = silence(0.5)
    put(y, strike(rng, 900), 0, 0.7)
    put(y, hard(rng), 0, 0.8)
    put(y, clank(rng, 0.7, i), 0, 0.3)
    put(y, heavy(rng, 0.8), 0, 0.8)
    put(y, cloth(rng, 0.3), 0.01, 0.03)
    return fade(y, 0.15)


# Where a pane goes, and for how long it comes down.
SMASHES = [(6.555, 1.10), (7.895, 0.75), (10.940, 1.45), (12.345, 1.20), (13.560, 1.45), (15.140, 1.60), (0.055, 1.30), (3.345, 1.25)]


@takes('glass_break', 6, -16)
def glass_break(rng, i):
    """A window with everything in it: one pane goes, the next with it, and a third is still falling."""
    y = silence(2.4)
    for k, (late, much) in enumerate(((0, 1.0), (rng.uniform(0.03, 0.07), 0.5), (rng.uniform(0.35, 0.6), 0.28))):
        at, seconds = SMASHES[(i + 3 * k) % len(SMASHES)]
        x = hp(mono(cut(free(452668), at, seconds)), 110 if k == 0 else 600, 3)
        put(y, unit(pitch(fade(x, seconds * 0.35), rng.uniform(0.88, 1.04))), late, much)
    x = hp(mono(read(free(554565))), 400, 3)
    put(y, unit(pitch(x, rng.uniform(0.8, 1.0))), 0.01, 0.55)
    return fade(y, 0.7)


@takes('hit_glass', 8, -21)
def hit_glass(rng, i):
    """A hole in it, and a little of it falling."""
    y = silence(0.8)
    put(y, strike(rng, 1500), 0, 0.4)
    x = hp(mono(read(free(554565))), 500, 3)[int(0.012 * SR):]
    put(y, falling(unit(pitch(x, rng.uniform(1.0, 1.4))), 0.06, 0.4, 0.4), 0, 0.8)
    at, seconds = SMASHES[i]
    put(y, falling(unit(hp(mono(cut(free(452668), at, 0.7)), 900, 3)), 0.05, 0.4, 0.4), 0.003, 0.5)
    return fade(y, 0.35)


@takes('grenade_body', 6, -10, 5)
def grenade_body(rng, i):
    """Three shotguns, slowed until they are something else, and the ground giving under them."""
    y = silence(0.9)
    for k, (rate, much, drive) in enumerate(((0.62, 0.8, 2.5), (0.40, 1.0, 3.5), (0.27, 0.8, 3.0))):
        f, t = SHOTGUN[(i + k * 2) % len(SHOTGUN)]
        put(y, fold(unit(pitch(fade(hp(mono(cut(GUNS + f, t, 0.13)), 40), 0.06), rate * rng.uniform(0.95, 1.05))), drive), 0.0008 * k, much)
    put(y, thud(rng, 58, 0.35), 0.002, 1.1)
    return fade(fold(unit(y), 2.2), 0.4)


@takes('grenade_earth', 6, -24)
def grenade_earth(rng, i):
    """Gravel by the shovelful, slowed so that there is earth in it, and the clods one by one."""
    y = silence(3.0)
    for k, late in enumerate((0.0, 0.35, 0.9)):
        at, seconds = ((4.75, 1.6), (6.85, 1.7), (9.0, 1.9), (11.42, 1.3))[(i + k) % 4]
        x = hushed(span(free(179341), at, at + seconds, 150), span(free(179341), 10.4, 10.75, 150), 10)
        put(y, unit(pitch(x, rng.uniform(0.58, 0.85))) , late, (1.0, 0.7, 0.4)[k])
    put(y, rubble(rng, 2.6, 90, 500), 0.1, 0.45)
    for _ in range(16):
        put(y, heavy(rng, rng.uniform(0.6, 1.2)), 0.3 + rng.exponential(0.5), rng.uniform(0.06, 0.35))
    y = y[:int(3.0 * SR)]
    return fade(y * swell(len(y), [(0, 0.5), (0.08, 1), (0.4, 0.8), (1, 0)]), 0.6, 0.02)


@takes('grenade_far', 6, -20)
def grenade_far(rng, i):
    """
    An explosion somebody really heard from far off, at different speeds; and in every other take the heaviest rifles as heard down the range, at less than half
    theirs, for the land to answer in another way each time.
    """
    rate = (0.84, 1.0, 0.76, 0.92, 1.08, 0.70)[i]
    x = hushed(span(free(784660), 2.34, 7.4, 34), span(free(784660), 0.3, 2.2, 34), 14)
    y = fade(pitch(x, rate), 2.2 / rate, 0.002)
    if i % 2:
        f, t = DOWN_HEAVY[i // 2]
        z = lp(pitch(hp(mono(cut(GUNS + f, t, 1.5)), 60), 0.45), 700)
        put(y, unit(z) * swell(len(z), [(0, 0), (0.05, 1), (1, 0.4)]), 0.02, 0.4 * np.max(np.abs(y)))
    return fade(y, 1.5, 0.002)


@takes('grenade_throw', 4, -26)
def grenade_throw(rng, i):
    y = silence(0.6)
    put(y, clank(rng, 1.8, i, 0.04), 0, 0.35)
    put(y, cloth(rng, 0.45), 0.05, 0.9)
    return fade(y, 0.1)


# ---- men -------------------------------------------------------------------------------------------------------------------------------------

KODACK, TRETT, MICAH = 256603, 128227, 413183
CRIES = [(TRETT, 0.03, 0.38), (TRETT, 1.18, 0.50), (TRETT, 2.18, 0.44), (TRETT, 4.15, 0.42), (TRETT, 5.57, 0.44), (TRETT, 7.07, 0.46), (TRETT, 8.75, 0.52), (TRETT, 9.83, 0.42), (TRETT, 10.45, 0.44),
         (KODACK, 0.28, 0.62), (KODACK, 3.63, 0.62), (KODACK, 6.98, 0.62), (MICAH, 0.03, 0.62)]


def groan(number, at, seconds, rate):
    x = hp(mono(read(free(number)))[int(at * SR):int((at + seconds) * SR)], 120, 3)
    return fade(pitch(x, rate), 0.14, 0.006)


@takes('hurt', 13, -20)
def hurt(rng, i):
    return groan(*CRIES[i], rng.uniform(0.92, 1.03))


@takes('hurt_last', 7, -21)
def hurt_last(rng, i):
    """The same men, and the breath going out of them."""
    y = groan(*CRIES[(9, 6, 10, 1, 11, 4, 8)[i]], rng.uniform(0.76, 0.84))
    return falling(y, 0.25, 0.9, 0.5)


# ---- doors ------------------------------------------------------------------------------------------------------------------------------------

BIG_DOOR, SCHOOL_DOOR = 383830, 532787
STILL = {BIG_DOOR: (8.6, 10.2), SCHOOL_DOOR: (5.0, 5.4)}


def leaf(number, at, seconds, low, most=16):
    x = hushed(span(free(number), at, at + seconds, low), span(free(number), *STILL[number], low), most)
    return unit(fade(x, seconds * 0.35, 0.002))


@takes('door_open', 4, -22)
def door_open(rng, i):
    """The latch, and then the leaf coming away from its frame and dragging a little."""
    y = silence(1.7)
    put(y, leaf(*((SCHOOL_DOOR, 1.83, 0.45), (BIG_DOOR, 2.34, 0.40), (SCHOOL_DOOR, 4.06, 0.40), (BIG_DOOR, 11.64, 0.45))[i], 90), 0, 1.0)
    drags = leaf(BIG_DOOR, *((13.90, 0.55), (14.50, 0.60), (3.33, 0.75), (13.45, 0.95))[i], 200)
    put(y, drags * np.hanning(len(drags)) ** 0.5, 0.32, 0.22)
    put(y, pitch(thrown(i, 0.4, 700), 0.7), 0.5, 0.05)
    return fade(y, 0.4, 0.002)


@takes('door_shut', 4, -19)
def door_shut(rng, i):
    """The tongue touches, and then all the weight of it is home."""
    number, at, seconds = ((BIG_DOOR, 6.47, 1.2), (SCHOOL_DOOR, 9.10, 0.65), (BIG_DOOR, 20.28, 1.3), (SCHOOL_DOOR, 4.06, 0.5))[i]
    x = leaf(number, at, seconds, 40, 12)
    x -= 0.55 * lp(x, 95)                                                                  # a phone and a small speaker have to hear a door too
    y = silence(1.4)
    put(y, unit(x), 0, 1.0)
    if number == SCHOOL_DOOR:                                                               # lighter than ours: the big one's boom goes under it
        put(y, lp(leaf(BIG_DOOR, 20.46, 0.9, 40, 12), 500), 0.10 if i == 1 else 0.0, 0.7)
    return fade(y, 0.45, 0.002)


@takes('data_core', 2, -24)
def data_core(rng, i):
    """Two catches, a plug pulled, the thing out of its slides and into a bag."""
    y = silence(1.8)
    for at, rate, much in ((0.02, 1.3, 0.7), (0.27, 1.25, 0.8), (0.58, 1.8, 0.5), (0.78, 0.8, 0.5)):
        put(y, clank(rng, rate), at, much)
    put(y, knock(rng, 0.8), 1.08, 0.5)
    put(y, cloth(rng, 0.55), 1.12, 0.2)
    return fade(y, 0.15)


# ---- the place ------------------------------------------------------------------------------------------------------------------------------------

@takes('case_drop', 6, -32)
def case_drop(rng, i):
    at = (0.065, 2.335, 4.105, 5.455, 7.615, 9.935)[i]
    x = hp(mono(cut(free(210102), at, 0.85)), 1800, 4)
    return fade(x, 0.4)


SQUELCH = 760245


@takes('radio_key', 3, -28)
def radio_key(rng, i):
    a, b = ((0.015, 0.075), (0.25, 0.32), (0.015, 0.33))[i]
    return fade(span(free(SQUELCH), a, b, 260), 0.02, 0.002)


def spoken(name, a, b, least, most, low=150):
    """Stretches of talk from one dip of the voice to another, each beginning somewhere else."""
    x = span(name, a, b, low)
    step = int(0.01 * SR)
    e = lp(np.abs(x), 8)[::step]
    dips = [0] + [int(d) for d in signal.argrelmin(e, order=10)[0] if e[d] < 0.6 * np.median(e)] + [len(e) - 1]
    out, last = [], -99
    for k, start in enumerate(dips):
        ends = [d for d in dips[k + 1:] if least <= (d - start) / 100 <= most]
        if ends and start - last > 30:
            out.append(x[start * step:ends[(k * 2) % len(ends)] * step])
            last = start
    return out


def on_the_set(rng, talk, lo, hi, drive, even):
    """A small speaker turned up too far: it evens him out, and lets the hiss up between his words. Pressed before he speaks, let go after."""
    talk = np.concatenate([silence(0.08), fade(talk, 0.03, 0.01), silence(0.05)])
    talk = talk / (np.sqrt(lp(talk ** 2, 9).clip(0)) + even * np.std(talk))
    y = bp(fold(bp(talk, lo, hi, 4) + 0.05 * white(rng, len(talk) / SR + 0.01)[:len(talk)], drive), lo, hi, 3)
    click = span(free(SQUELCH), 0.015, 0.075, 300)
    top = np.max(np.abs(y))
    put(y, fade(unit(click), 0.02), 0, 0.5 * top)
    put(y, fade(unit(click), 0.01), len(y) / SR - 0.062, 0.7 * top)
    return fade(y, 0.008, 0.002)


@functools.lru_cache(None)
def said(whose):
    if whose == 'theirs':
        air = span(free(192363), 0.95, 1.30, 150)
        all_ = spoken(free(192363), 1.25, 4.10, 0.8, 2.4) + spoken(free(192363), 4.78, 5.95, 0.7, 2.4) + spoken(free(192363), 8.35, 18.80, 0.9, 2.4)
        return [hushed(y, air, 14, 2.2) for y in all_]
    return [y for a, b in ((0.98, 4.10), (5.30, 8.70), (9.10, 11.75), (12.50, 18.25), (19.20, 21.65), (22.30, 28.80)) for y in spoken(free(245660), a, b, 0.7, 1.9, 300)]


@takes('radio_theirs', 14, -22, 3)
def radio_theirs(rng, i):
    """Somebody talking nonsense into a set, and he sounds like a man reporting. Three men, by how fast he is played."""
    all_ = said('theirs')
    return on_the_set(rng, pitch(all_[i % len(all_)], (0.92, 0.84, 1.0)[(i + i // len(all_)) % 3 if len(all_) % 3 == 0 else i % 3]), 380, 2900, 1.5, 1.6)


@takes('radio_ours', 8, -22, 3)
def radio_ours(rng, i):
    """A better set, and so little of the voice left that nobody could say what was said. The one who recorded it asks that the voice be neither cloned nor used to train anything."""
    all_ = said('ours')
    return on_the_set(rng, pitch(all_[(i * 2) % len(all_)], rng.uniform(0.9, 1.0)), 420, 3600, 1.4, 0.35)


# ---- what goes on -----------------------------------------------------------------------------------------------------------------------------------

@loop('wind', -16)
def wind(rng):
    """High wind with nothing in its way but bare branches, and over it, lower, what it does to dry grass."""
    n = int(32 * SR)
    a, b = read(free(719095))[int(5 * SR):][:n], read(free(620099))[int(66 * SR):][:n]
    out = [hp(a[:, c], 105, 3) + 2.4 * lp(hp(b[:, c], 260, 3), 8000) for c in range(2)]
    return closed(np.stack(out, 1), 3.0)


@loop('generator', -18)
def generator(rng):
    x = hp(mono(read(free(189896)))[int(6 * SR):int(17.5 * SR)], 45)
    return meeting(x, 0.25, 0.6)


@loop('drop_ship_idle', -16)
def drop_ship_idle(rng):
    """Fans in ducts, turning over: a helicopter's beat run so fast that it is a hum with a flutter in it, and wind run as fast for the air they move."""
    beat = pitch(hp(mono(read(free(823082)))[int(5 * SR):int(27 * SR)], 50, 3), 2.8)
    air = pitch(hp(mono(read(free(719095)))[int(2 * SR):int(34 * SR)], 110, 3), 4.0)
    n = min(len(beat), len(air))
    y = unit(beat[:n] / (np.sqrt(lp(beat[:n] ** 2, 0.4).clip(0)) + 1e-4)) + 0.7 * unit(air[:n])
    return closed(y, 1.0)
