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
MEN, YELLS = RED + 'Voices_Men_2/R24-03-Several Men Shouting Individually.wav', RED + 'Voices_Men_2/R28-33-Man Long and Short Yells.wav'
GALLERY, WHINES = SSE + 'BULLETS/BLLTImpt_Shooting gallery; hitting metal targets_CS_USC.wav', SSE + 'BULLETS/BLLTRico_Rifle ricochets_CS_USC.wav'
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


# ---- men -----------------------------------------------------------------------------------------------------------------------------

QUIET = {MEN: (1.4, 1.8), YELLS: (4.9, 6.0)}


def voice(name, a, b, low=90, most=18):
    q = QUIET[name]
    x = hushed(span(name, a - 0.02, b + 0.12, low), span(name, *q, low), most)
    return fade(x, 0.12, 0.012)


@film('shout', 8, -19)
def shout(rng, i):
    """One syllable of each, so that it is a voice raised across a yard and not a word of any language."""
    f, a, b = ((MEN, 1.92, 2.42), (MEN, 3.18, 3.62), (MEN, 4.42, 4.86), (MEN, 6.05, 6.50), (MEN, 7.53, 8.05), (MEN, 8.77, 9.20), (YELLS, 6.29, 6.62), (YELLS, 17.56, 17.82))[i]
    x = pitch(voice(f, a, b, 160), rng.uniform(0.86, 0.98))
    return fade(outside(rng, x, 0.3, 0.7), 0.25)


EFFORT = SSE + 'VOICES/VOXEfrt_Man Grunts_CS_USC.wav'


def blown(rng, a, b):
    """He lifts something heavy and pants between: only where there is no voice."""
    x = hushed(span(EFFORT, a - 0.02, b + 0.03, 170), span(EFFORT, 8.05, 8.5, 170), 20)
    return fade(pitch(x, rng.uniform(0.9, 1.0)), 0.09, 0.03)


@film('pant_out', 5, -28)
def pant_out(rng, i):
    return blown(rng, *((2.12, 2.44), (4.50, 4.73), (6.38, 6.61), (8.99, 9.40), (8.75, 8.96))[i])


@film('pant_in', 6, -28)
def pant_in(rng, i):
    return blown(rng, *((4.80, 5.03), (5.05, 5.29), (6.63, 6.94), (9.42, 9.62), (10.24, 10.57), (11.06, 11.21))[i])


# ---- what goes on --------------------------------------------------------------------------------------------------------------------

@film_loop('alarm_siren', -16)
def alarm_siren(rng):
    """Turned by hand on a roof: it never holds quite one note. The hiss goes, and what the film took off the top is lifted a little."""
    x = span(CRANKED, 12.0, 34.5, 300)
    x = x + 0.8 * hp(x, 1500)
    return closed(x, 1.5)
