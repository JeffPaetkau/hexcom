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


@cue('cooling', 3, -23)
def cooling(rng):
    n = 1.7
    hiss = sweep(white(rng, n), glide(n, 9500, 3200, 1.6), 1.1, 'band') * decay(n * SR, 1.6, 0.03)
    air = hp(white(rng, n), 5200) * decay(n * SR, 0.8, 0.02) * 0.35
    y = hiss / np.max(np.abs(hiss)) + air
    for _ in range(9):                                                                      # metal shrinking
        at = 0.25 + rng.uniform(0, 1) ** 0.8 * 1.3
        put(y, ring(rng, 0.05, [(rng.uniform(2600, 5200), 1, 0.03), (rng.uniform(5200, 8000), 0.5, 0.02)]), at, 0.16 * rng.uniform(0.4, 1))
    valve = clack(rng, 900, 0.04, 0.5)
    put(y, valve, 0, 0.5)
    return fade(hear(y, room(rng, 0.3), 0.15), 0.1)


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


# ---- grenade ---------------------------------------------------------------------------------------------------------------------


@cue('smoke_pop', 3, -24)
def smoke_pop(rng):
    n = 3.4
    y = silence(n)
    cap = thud(rng, 120 * 1.25, 0.10)                     # a cork, not a bang
    put(y, cap, 0, 0.8)
    puff = sweep(white(rng, 0.3), glide(0.3, 3200, 350, 14), 0.8) * decay(0.3 * SR, 0.16, 0.002)
    put(y, puff / np.max(np.abs(puff)), 0.002, 0.7)
    m = int((n - 0.1) * SR)
    hiss = bp(white(rng, n - 0.1), 1300, 6500, 1)[:m]
    flutter = lp(white(rng, n - 0.1), 22)[:m]
    flutter = 0.8 + 0.25 * flutter / np.max(np.abs(flutter))
    hiss = hiss / np.max(np.abs(hiss)) * flutter * swell(m, [(0, 0.0), (0.04, 1.0), (0.25, 0.7), (0.6, 0.3), (1, 0.0)])
    put(y, hiss, 0.05, 0.55)
    breath_ = bp(tilt(rng, n - 0.1, 3), 160, 900)[:m] * swell(m, [(0, 0.0), (0.08, 1.0), (0.5, 0.35), (1, 0.0)])
    put(y, breath_ / np.max(np.abs(breath_)), 0.05, 0.4)
    return fade(outside(rng, y, 0.2)[:int(n * SR)], 0.4)


# ---- what is hit -----------------------------------------------------------------------------------------------------------------


@cue('hit_glass', 5, -21)
def hit_glass(rng):
    modes = [(rng.uniform(1900, 9500), rng.uniform(0.3, 1), rng.uniform(0.04, 0.18)) for _ in range(12)]
    y = ring(rng, 0.5, modes)
    y = y / np.max(np.abs(y)) * 0.7
    tick = hp(white(rng, 0.02), 3000) * decay(0.02 * SR, 0.012, 0.0001)
    put(y, tick / np.max(np.abs(tick)), 0, 0.8)
    put(y, ring(rng, 0.12, [(420, 1, 0.07), (690, 0.6, 0.05)], 0.05), 0, 0.35)
    for _ in range(7):
        put(y, ring(rng, 0.06, [(rng.uniform(4000, 11000), 1, 0.04)]), rng.uniform(0.03, 0.35), rng.uniform(0.05, 0.2))
    return fade(outside(rng, y), 0.12)


@cue('glass_break', 4, -16)
def glass_break(rng):
    y = silence(1.5)
    crash = hp(white(rng, 0.25), 1800) * decay(0.25 * SR, 0.16, 0.0004)
    put(y, crash / np.max(np.abs(crash)), 0, 0.9)
    put(y, ring(rng, 0.2, [(350, 1, 0.1), (610, 0.7, 0.08), (980, 0.5, 0.06)], 0.05), 0, 0.5)
    for i in range(95):                                                                     # pieces, thick then thin
        at = rng.exponential(0.22)
        if at > 1.35:
            continue
        hz = np.exp(rng.uniform(np.log(2200), np.log(12000)))
        put(y, ring(rng, 0.16, [(hz, 1, rng.uniform(0.03, 0.14)), (hz * rng.uniform(1.3, 1.8), 0.5, 0.05)]), at, rng.uniform(0.06, 0.4) * np.exp(-at * 1.2))
    return fade(hear(y, yard(rng, 0.6, 5000, level=0.2), 0.25)[:int(1.7 * SR)], 0.15)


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


def radio(rng, seconds, low, high, syllables, rate):
    """Somebody on the net, too thin and too broken to be words: a carrier opening, murmur in the shape of speech, a carrier closing."""
    n = int(seconds * SR)
    x = t(seconds)
    buzz = osc(rate * (1 + 0.05 * lp(white(rng, seconds), 6) * 30 * 0.3), 'saw') * 0.8 + white(rng, seconds) * 0.35
    talk = np.zeros(n)
    at = 0.09
    while at < seconds - 0.2:
        d = rng.uniform(*syllables)
        k = min(int(d * SR), n - int(at * SR) - 1)
        if k < 200:
            break
        i = int(at * SR)
        bit = buzz[i:i + k]
        f1, f2 = rng.uniform(380, 780), rng.uniform(1100, 2300)
        s = signal.lfilter(*signal.iirpeak(f1, 4, SR), bit) + 0.8 * signal.lfilter(*signal.iirpeak(f2, 6, SR), bit)
        if rng.uniform() < 0.3:
            s = bp(white(rng, k / SR), 1800, 3300)[:k] * 0.4
        s = s[:k]
        talk[i:i + len(s)] += s * np.hanning(len(s)) ** 0.6 * rng.uniform(0.5, 1)
        at += d * rng.uniform(0.9, 1.15) + (rng.uniform(0.05, 0.12) if rng.uniform() < 0.25 else 0)
    talk = talk / np.max(np.abs(talk))
    bed = white(rng, seconds) * 0.05
    y = bp(fold(talk * 1.1 + bed, 4), low, high, 3)
    y = np.round(y * 40) / 40
    gate = swell(n, [(0, 1), (0.98, 1), (1, 0)])
    y = bp(y, low, high) * gate
    burst = bp(white(rng, 0.07), low, high) * decay(0.07 * SR, 0.06, 0.001)
    put(y, burst / np.max(np.abs(burst)), 0, 0.55)
    put(y, burst[::-1] / np.max(np.abs(burst)), seconds - 0.09, 0.7)
    put(y, clack(rng, 2200, 0.012, 0.5, 0.03), 0, 0.4)
    return fade(y, 0.01)


@cue('radio_ours', 5, -22, quality=3)
def radio_ours(rng):
    return radio(rng, rng.uniform(0.55, 1.0), 450, 3100, (0.07, 0.16), np.full(1, rng.uniform(120, 150)))


@cue('radio_theirs', 5, -22, quality=3)
def radio_theirs(rng):
    return radio(rng, rng.uniform(0.6, 1.15), 600, 2400, (0.06, 0.13), np.full(1, rng.uniform(88, 112)))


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
