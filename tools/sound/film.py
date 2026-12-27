"""
What is cut from the film library of the Internet Archive (material/sound/archive_org). Whether the studios ever gave these sounds away is not certain, so nothing here
goes into the repository: it is written to game/assets/sound/local/, which git ignores, and the game plays it instead of what has the same name in the folder above.

Old film: flat at the top of every bang, and little above seven kilohertz. So what is hard and near keeps the front of our own recordings and takes from the film what
comes after it; and what is no more than dull or full of hiss is left out.
"""
from recorded import *
from recorded import grenade_body as near_blast

LOCAL, LOCAL_LOOPS = {}, {}
A = 'archive_org/'
SSE, RED = A + 'SSE_Library_', A + 'Red_Library_'
GRUNTS, CLIFF = SSE + 'VOICES/VOXEfrt_Man Grunts_CS_USC.wav', SSE + 'VOICES/VOXScrm_Man grunts and falls off cliff_CS_USC.wav'
GRUNTS2, MOANS = RED + 'Voices_Men_2/R19-16-Male Grunts.wav', RED + 'Voices_Men_1/R21-08-Man Moans.wav'
MEN, YELLS = RED + 'Voices_Men_2/R24-03-Several Men Shouting Individually.wav', RED + 'Voices_Men_2/R28-33-Man Long and Short Yells.wav'
TALE = A + 'multilingual_short_works_020_poetry_prose_1810_librivox/msw020_01_feino_perrault_rk_128kb.mp3'
PANES, PANE = SSE + 'GLASS/GLASBrk_Small & medium glass breaking; many takes_CS_USC.wav', SSE + 'GLASS/GLASCrsh_Large pane of glass breaks; dull; sweetener_CS_USC.wav'
GALLERY, WHINES = SSE + 'BULLETS/BLLTImpt_Shooting gallery; hitting metal targets_CS_USC.wav', SSE + 'BULLETS/BLLTRico_Rifle ricochets_CS_USC.wav'
SHELLING = SSE + 'GUNS/GUNCano_Bombardment with distant explosions; Good_CHS_USC.wav'
EARTH = SSE + 'DIRT_SAND/DIRTMvmt_Falling rock & dirt debris_CS_USC.wav'
CRANKED = SSE + 'ALARMS/ALRMSirn_Hand Cranked siren_CS_USC.wav'
BLASTS = [(SSE + 'EXPLOSIONS/EXPLReal_' + f + '.wav', t) for f, t in (
    ('Grenade explodes_CHS_USC', 0.05), ('Explosion with falling debris_CS_USC', 0.03), ('Dull explosion_CS_USC', 0.02),
    ('Hand grenade; 3 explosions_CHS_USC', 1.60), ('2 small muffled explosions_CS_USC', 3.76))]


def film(name, count, lufs, quality=4):
    """Like @takes, for the folder that stays here."""
    def keep(f):
        turn = iter(range(10 ** 6))
        LOCAL[name] = (lambda rng: f(rng, next(turn)), count, lufs, quality)
        return f
    return keep


def film_loop(name, lufs, quality=3):
    def keep(f):
        LOCAL_LOOPS[name] = (f, lufs, quality)
        return f
    return keep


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


# ---- explosions ----------------------------------------------------------------------------------------------------------------------

@film('grenade_body', 6, -10, 5)
def grenade_body(rng, i):
    """Our own front, which has an edge, and behind it the roar of a real one, given back the fall that the film held up."""
    f, t = BLASTS[i % len(BLASTS)]
    seconds = 1.75
    roar = span(f, t, t + seconds, 35)
    roar = pitch(np.concatenate([roar, silence(0.3)]), rng.uniform(0.88, 1.0))[:int(seconds * SR)]
    roar = falling(unit(roar), 0.13, 0.55, 0.36)
    y = silence(seconds)
    put(y, unit(near_blast(rng, i)), 0, 1.0)
    put(y, fade(roar, 0.6, 0.012), 0.004, 0.65)
    return fade(fold(unit(y), 1.4), 0.5)


@film('grenade_earth', 6, -24)
def grenade_earth(rng, i):
    """Earth and stones really falling, and a few of ours on top, since the film has lost their edge."""
    at = (0.70, 5.85, 10.75, 14.85, 18.45, 24.40)[i]
    x = hushed(span(EARTH, at, at + 2.7, 120), span(EARTH, 4.7, 5.7, 120), 11)
    x = unit(x) * swell(len(x), [(0, 0.3), (0.06, 1), (0.45, 0.8), (1, 0)])
    put(x, rubble(rng, 2.4, 120, 900), 0.1, 0.35)
    return fade(x, 0.6, 0.03)


@film('grenade_far', 6, -20)
def grenade_far(rng, i):
    at, seconds = ((4.64, 3.6), (8.66, 1.65), (10.81, 2.6), (30.79, 3.0), (36.25, 2.7), (39.08, 3.4))[i]
    x = span(SHELLING, at - 0.01, at + seconds, 32)
    return fade(x, seconds * 0.55, 0.004)


# ---- what is hit ---------------------------------------------------------------------------------------------------------------------

@film('hit_metal', 7, -18)
def hit_metal(rng, i):
    """A plate that a bullet really hit, left to ring; the instant itself is ours."""
    at = (1.62, 5.34, 12.88, 25.68, 27.03, 29.17, 30.66)[i]
    x = hushed(span(GALLERY, at - 0.01, at + 1.1, 420), span(GALLERY, 10.2, 10.9, 420), 18)
    x = falling(unit(x), 0.07, 0.40, 0.42)
    x[:int(0.02 * SR)] *= np.linspace(0.3, 1, int(0.02 * SR))                               # the gun that was fired at it
    y = silence(1.1)
    put(y, strike(rng, 900), 0, 1.0)
    put(y, clank(rng, 0.6, i, 0.16), 0, 0.5)
    put(y, pitch(x, rng.uniform(0.82, 1.02))[:len(y)], 0, 0.75)
    return fade(fold(y, 1.3), 0.35)


@film('ricochet', 8, -20)
def ricochet(rng, i):
    at, seconds = ((0.19, 1.0), (1.78, 1.25), (3.61, 1.3), (5.19, 1.3), (7.26, 0.36), (8.18, 0.85), (9.65, 1.1), (11.49, 1.2))[i]
    x = hushed(span(WHINES, at - 0.005, at + seconds, 380), span(WHINES, 12.7, 13.15, 380), 16)
    return fade(falling(x, 0.10, 0.7, 0.62), seconds * 0.45, 0.004)


# Where in the long recording each breaks: the small ones, and those with much to fall.
SMALL_PANES = (6.40, 8.95, 17.39, 23.14, 25.72, 28.01, 30.12, 32.44)
BIG_PANES = ((11.24, 34.64), (34.64, 0.37), (48.35, 3.26), (0.37, 48.35), (55.1, 11.24))


def shards(at, seconds):
    x = cut(PANES, at, seconds, 0.003)
    return hp(mono(x), 140, 3)


@film('hit_glass', 8, -21)
def hit_glass(rng, i):
    return fade(pitch(shards(SMALL_PANES[i], 0.8), rng.uniform(0.92, 1.05)), 0.3)


@film('glass_break', 5, -16)
def glass_break(rng, i):
    """A window: two panes' worth, a little lower than the bottles and tumblers they were, and the weight of a big one under them."""
    a, b = BIG_PANES[i]
    y = silence(2.3)
    put(y, unit(pitch(shards(a, 2.3), rng.uniform(0.80, 0.88))), 0, 0.9)
    put(y, unit(pitch(shards(b, 1.6), rng.uniform(0.88, 0.98))), rng.uniform(0.02, 0.05), 0.6)
    big = span(PANE, (5.51, 0.03)[i % 2], (7.5, 2.0)[i % 2], 90)
    put(y, unit(big) * np.exp(-np.arange(len(big)) / SR / 0.28), 0, 0.5)
    return fade(falling(y, 0.09, 1.1, 0.45), 0.7)


# ---- doors and hands -----------------------------------------------------------------------------------------------------------------

CABINET, LATCH = SSE + 'DOORS/DOORMetl_Elevator doors or large metal cabinet; latches_CS_USC.wav', SSE + 'DOORS/DOORHdwr_Short door latch_CS_USC.wav'
SLAM, SLIDER, HANDLE = RED + 'Doors/R09-01-Metal Door Slam.wav', RED + 'Doors/R18-37-Sliding Metal Door Closes.wav', RED + 'Doors/R09-83-Door Handle.wav'


@film('door_shut', 4, -19)
def door_shut(rng, i):
    """Steel in a steel frame, and the latch falling in: the slams have no top left, so the latch is laid over them from nearer by."""
    f, at, seconds, still = ((CABINET, 13.39, 0.85, (15.0, 15.3)), (SLAM, 1.0, 0.9, (2.4, 3.6)), (CABINET, 2.66, 0.8, (3.7, 4.4)), (SLIDER, 1.91, 1.1, (3.3, 3.8)))[i]
    x = falling(unit(hushed(span(f, at, at + seconds, 45), span(f, *still, 45), 14)), 0.10, 0.5, 0.45)
    y = silence(1.15)
    put(y, x, 0, 1.0)
    put(y, unit(span(LATCH, 0.315, 0.62, 300)), rng.uniform(0.055, 0.085), 0.42)
    return fade(y, 0.45, 0.002)


@film('door_open', 4, -22)
def door_open(rng, i):
    """The handle, the latch, and then the leaf moving."""
    y = silence(1.7)
    f, at, seconds, still = ((HANDLE, 1.50, 0.55, (4.4, 5.3)), (CABINET, 4.69, 0.45, (3.7, 4.4)), (HANDLE, 2.10, 0.50, (4.4, 5.3)), (CABINET, 15.52, 0.45, (16.2, 16.6)))[i]
    put(y, unit(hushed(span(f, at, at + seconds, 120), span(f, *still, 120), 14)), 0, 0.8)
    put(y, unit(span(LATCH, 0.085, 0.29, 300)), 0.02, 0.4)
    at = (7.68, 10.88, 16.72, 18.3)[i]
    leaf = unit(hushed(span(CABINET, at, at + 1.3, 90), span(CABINET, 3.7, 4.4, 90), 12))
    put(y, leaf * swell(len(leaf), [(0, 0.2), (0.15, 1), (0.7, 0.7), (1, 0)]), 0.28, 0.5)
    return fade(y, 0.3)


# ---- men -----------------------------------------------------------------------------------------------------------------------------

QUIET = {GRUNTS: (2.7, 3.3), GRUNTS2: (1.0, 1.8), CLIFF: (1.65, 1.95), MOANS: (1.6, 2.0), MEN: (1.4, 1.8), YELLS: (4.9, 6.0)}


def voice(name, a, b, low=90, most=18):
    q = QUIET[name]
    x = hushed(span(name, a - 0.02, b + 0.12, low), span(name, *q, low), most)
    return fade(x, 0.12, 0.012)


HURT = [(GRUNTS, 1.54, 1.72), (GRUNTS, 1.85, 2.12), (GRUNTS, 3.56, 3.80), (GRUNTS, 6.08, 6.30), (GRUNTS, 8.60, 8.80), (GRUNTS, 14.76, 15.05),
        (GRUNTS2, 0.35, 0.80), (GRUNTS2, 3.50, 3.78), (GRUNTS2, 7.16, 7.42), (GRUNTS2, 9.14, 9.40), (CLIFF, 2.02, 2.24), (CLIFF, 2.58, 2.95)]
LAST = [(GRUNTS, 14.04, 14.50), (GRUNTS, 7.26, 7.80), (GRUNTS2, 4.47, 5.05), (MOANS, 0.42, 1.10), (MOANS, 2.92, 4.00), (MOANS, 9.58, 10.60), (CLIFF, 0.74, 1.35)]


@film('hurt', 12, -20)
def hurt(rng, i):
    return voice(*HURT[i])


@film('hurt_last', 7, -21)
def hurt_last(rng, i):
    return voice(*LAST[i])


@film('shout', 8, -19)
def shout(rng, i):
    """One syllable of each, so that it is a voice raised across a yard and not a word of any language."""
    f, a, b = ((MEN, 1.92, 2.42), (MEN, 3.18, 3.62), (MEN, 4.42, 4.86), (MEN, 6.05, 6.50), (MEN, 7.53, 8.05), (MEN, 8.77, 9.20), (YELLS, 6.29, 6.62), (YELLS, 17.56, 17.82))[i]
    x = pitch(voice(f, a, b, 160), rng.uniform(0.86, 0.98))
    return fade(outside(rng, x, 0.3, 0.7), 0.25)


@functools.lru_cache(None)
def syllables():
    """The tale cut where the voice dips, between a tenth and a third of a second each: some fifteen hundred scraps of Esperanto."""
    x = span(TALE, 35, 540, 120)
    e = lp(np.abs(x), 22)
    step = int(0.005 * SR)
    e = e[::step]
    loud = np.percentile(e, 75)
    dips = signal.argrelmin(e, order=9)[0]
    out = []
    for a, b in zip(dips[:-1], dips[1:]):
        if 0.09 < (b - a) * step / SR < 0.32 and e[a:b].max() > loud:
            y = x[a * step:b * step]
            out.append(y / (np.sqrt(np.mean(y ** 2)) + 1e-9))
    return out


@film('radio_theirs', 16, -22, 3)
def radio_theirs(rng, i):
    """
    Talk that breathes and cannot be understood. Scraps from all over the tale, every third one backwards, in the groups and with the falling line of somebody
    reporting; one of four men by how fast the scraps run; then a small set turned up too far.
    """
    all_, man = syllables(), (0.80, 0.87, 0.94, 0.76)[i % 4]
    parts = []
    groups = 1 + i % 2
    for g in range(groups):
        count = int(rng.integers(3, 7)) if groups > 1 else int(rng.integers(5, 9))
        for k in range(count):
            s = pick(rng, all_)
            if rng.uniform() < 0.34:
                s = s[::-1]
            line = 1.07 - 0.13 * k / count - 0.03 * g                                       # down towards the end of what he says
            s = pitch(s, man * line * rng.uniform(0.98, 1.02))
            w = min(int(0.014 * SR), len(s) // 3)
            s = fade(s, w / SR, w / SR) * (1.0 if k else 1.25) * rng.uniform(0.75, 1.1)
            if parts and k:
                parts[-1][-w:] += s[:w]
                s = s[w:]
            parts.append(s)
        parts.append(silence(rng.uniform(0.10, 0.30)))
    talk = np.concatenate(parts[:-1])
    n = int(0.09 * SR)
    talk = np.concatenate([silence(0.09), talk, silence(0.07)])
    # The set evens him out, and lets the hiss up between his words.
    talk = talk / (np.sqrt(lp(talk ** 2, 9).clip(0)) + 0.35)
    air = white(rng, len(talk) / SR + 0.01)[:len(talk)]
    fades = 1 + 0.5 * np.clip(lp(white(rng, len(talk) / SR + 0.01)[:len(talk)], 5) * 30, -1, 1)
    y = bp(talk, 480, 2700, 4) + 0.10 * air * fades
    y = bp(fold(y, 3.2), 420, 2900, 3)
    burst = bp(white(rng, 0.09), 500, 3200) * decay(0.09 * SR, 0.07, 0.001)
    put(y, unit(burst), 0, 0.5 * np.max(np.abs(y)))
    put(y, unit(burst[::-1]), len(y) / SR - 0.09, 0.8 * np.max(np.abs(y)))
    return fade(y, 0.008, 0.002)


# ---- what goes on --------------------------------------------------------------------------------------------------------------------

@film_loop('alarm_siren', -16)
def alarm_siren(rng):
    """Turned by hand on a roof: it never holds quite one note. The hiss goes, and what the film took off the top is lifted a little."""
    x = span(CRANKED, 12.0, 34.5, 300)
    x = x + 0.8 * hp(x, 1500)
    return closed(x, 1.5)


