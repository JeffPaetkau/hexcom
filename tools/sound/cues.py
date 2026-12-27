"""Every sound heard once. Each maker takes a random generator, so asking again gives another take of the same thing."""
from synth import *

CUES = {}


def cue(name, takes, lufs, quality=4):
    """lufs is the loudness of the loudest 0.4 s. What is quiet in the game is turned down there, not here."""
    def keep(f):
        CUES[name] = (f, takes, lufs, quality)
        return f
    return keep


# ---- hands --------------------------------------------------------------------------------------------------------------------------

def clack(rng, base, fall, noise, seconds=0.12, dark=6500):
    y = ring(rng, seconds, plate(rng, base, 10, fall, 1.1, 0.78), 0.03)
    y = y / np.max(np.abs(y))
    c = bp(white(rng, seconds), 900, dark) * decay(seconds * SR, fall * 0.5, 0.0003)
    return y * (1 - noise) + c / np.max(np.abs(c)) * noise


@cue('ricochet', 5, -20)
def ricochet(rng):
    n = 0.6
    top = rng.uniform(3200, 4600)
    hz = glide(n, top, top * rng.uniform(0.32, 0.5), rng.uniform(3, 6)) * (1 + 0.012 * np.sin(2 * np.pi * rng.uniform(28, 55) * t(n)))
    whine = (osc(hz) + 0.35 * osc(hz * 2.01) + 0.2 * osc(hz * 2.97)) * swell(n * SR, [(0, 0), (0.06, 1), (0.35, 0.4), (1, 0)])
    breath = sweep(white(rng, n), hz, 7, 'band') * swell(n * SR, [(0, 0.2), (0.08, 1), (0.4, 0.35), (1, 0)])
    y = whine * 0.45 + breath / np.max(np.abs(breath)) * 0.8
    put(y, clack(rng, 1900, 0.04, 0.6), 0, 0.8)
    return fade(hear(y, yard(rng, 0.8, 3000, level=0.35), 0.4)[:int(1.1 * SR)], 0.1)


# ---- what is hit -----------------------------------------------------------------------------------------------------------------


@cue('hit_field', 4, -19)
def hit_field(rng):
    n = 0.75
    hum = 0
    for k in (1, 1.5, 2.02, 3.01, 4.5):
        hum = hum + osc(glide(n, 260 * k, 108 * k, 7) * (1 + 0.01 * np.sin(2 * np.pi * 31 * t(n))), 'saw', rng.uniform()) / k
    hum = sweep(hum, glide(n, 6500, 380, 5), 2.2) * decay(n * SR, 0.6, 0.002)
    buzz = (white(rng, n) * (signal.square(2 * np.pi * 100 * t(n), 0.2) > 0)).astype(float)
    buzz = sweep(buzz, glide(n, 5000, 1100, 6), 2.5, 'band') * decay(n * SR, 0.45, 0.001)
    y = hum / np.max(np.abs(hum)) * 0.8 + buzz / np.max(np.abs(buzz)) * 0.55
    return fade(hear(y, yard(rng, 0.7, 3000, level=0.2), 0.3)[:int(1.1 * SR)], 0.15)


# ---- the place -------------------------------------------------------------------------------------------------------------------

@cue('alarm_panel', 2, -20)
def alarm_panel(rng):
    y = silence(0.8)
    put(y, clack(rng, 700, 0.06, 0.5), 0, 0.8)
    for i in range(3):
        n = 0.09
        b = (osc(np.full(int(n * SR), 990.0), 'saw') + osc(np.full(int(n * SR), 996.0), 'saw')) * swell(n * SR, [(0, 0), (0.08, 1), (0.8, 0.9), (1, 0)])
        put(y, bp(fold(b, 2), 700, 3600), 0.16 + i * 0.15, 0.35)
    return fade(hear(y, room(rng, 0.5, 4000), 0.35), 0.1)


@cue('shout', 4, -19)
def shout(rng):
    """A bark across a yard: no word in it, only a voice raised."""
    d = rng.uniform(0.24, 0.36)
    base = rng.uniform(165, 215)
    hz = base * swell(d * SR, [(0, 0.82), (0.25, 1.18), (0.6, 1.08), (1, 0.72)]) * (1 + 0.012 * lp(white(rng, d), 40) * 14)
    src = osc(hz, 'saw') + 0.35 * hp(white(rng, d), 1500)
    y = 0
    for f, q, g in ((rng.uniform(620, 760), 5, 1.0), (rng.uniform(1150, 1500), 7, 0.75), (2550, 9, 0.42), (3400, 10, 0.22)):
        y = y + g * signal.lfilter(*signal.iirpeak(f, q, SR), src)
    y = fold(y / np.max(np.abs(y)), 2.2) * swell(d * SR, [(0, 0), (0.08, 1), (0.6, 0.85), (1, 0)])
    y = lp(y, 3800)
    return fade(hear(y, yard(rng, 1.1, 2000, 0.02, 7, 0.6), 0.75)[:int(1.2 * SR)], 0.2)


@cue('drop_ship', 1, -14, quality=4)
def drop_ship(rng):
    n = 7.0
    up = swell(n * SR, [(0, 0), (0.45, 0.6), (0.62, 1), (0.8, 0.85), (1, 0.35)]) ** 1.4
    roar = sweep(tilt(rng, n, 4), 180 + 1500 * up, 0.8)
    roar = roar / np.std(roar) * up
    wash = bp(white(rng, n), 900, 5200) * up ** 2.2
    wash = wash / np.std(wash) * 0.28 * np.max(up)
    whine = osc(620 + 520 * lp(up, 2) + 6 * np.sin(2 * np.pi * 5 * t(n))) + 0.5 * osc(1.503 * (620 + 520 * lp(up, 2)))
    beat = 1 + 0.35 * np.sin(2 * np.pi * np.cumsum(17 + 6 * up) / SR)
    y = fold((roar * beat * 0.33 + wash * up + whine * up * 0.05) * 0.8, 1.5)
    return fade(hear(y, yard(rng, 1.8, 1300, 0.03, 7, 0.6), 0.35)[:int(7.4 * SR)], 1.2, 0.3)
