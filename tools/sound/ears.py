"""
What only the man himself hears, for whoever sees with him: his breath, his hands on the rifle, the weapon coming up to his shoulder; and what a room sounds like
when nothing is going on in it.

Nobody whose recording may be given away breathes on it. So the breath is air through a throat: noise in the shape that the men who cry out in hurt give it, with
nothing of their voices left, and with the hollows an open mouth has. film.py has a man really out of breath, for this machine only.
"""
from quiet import *
from loops import loop, round_lfo


@functools.lru_cache(None)
def throat(man):
    """The colour of one man's open mouth, held: what the shape of his cries comes to on the average."""
    number, at, seconds = CRIES[(9, 6, 10, 1)[man % 4]]
    x = groan(number, at, seconds, 0.92)
    _, _, s = signal.stft(x, SR, nperseg=2048, noverlap=1536)
    c = np.fft.irfft(np.log(np.mean(np.abs(s), 1) + 1e-7))
    c[40:-39] = 0
    return np.exp(np.fft.rfft(c).real)


def air(rng, man, points, hollows, low, high):
    """
    Air drawn or let go along a curve. It is never even: it flutters, and where more of it goes it is brighter.
    hollows: hertz, how sharp and how much of each.
    """
    seconds = points[-1][0]
    n = int(seconds * SR)
    x = rng.standard_normal(n + 4096)
    shape = throat(man)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    x = np.fft.irfft(np.fft.rfft(x) * np.interp(f, np.linspace(0, SR / 2, len(shape)), shape), len(x))[2048:2048 + n]
    x = unit(x)
    y = 0.35 * x
    for hz, sharp, much in hollows:
        y += much * unit(signal.lfilter(*signal.iirpeak(hz * rng.uniform(0.93, 1.07), sharp, SR), x))
    y = lp(hp(y, low, 2), high, 2)
    much = swell(n, [(a / seconds, b) for a, b in points])
    flutter = 1 + 0.28 * np.clip(lp(rng.standard_normal(n), 14) * 30, -1, 1)
    bright = hp(y, 1800, 1)
    return unit((y + 0.7 * bright * much) * much ** 1.4 * flutter)


MOUTH_OUT, MOUTH_IN = [(1280, 3.5, 0.9), (2700, 4, 0.35), (3350, 5, 0.25)], [(1780, 4, 0.8), (3300, 4, 0.4)]
NOSE_OUT, NOSE_IN = [(620, 2.0, 0.8), (1250, 3, 0.3)], [(980, 2.0, 0.6), (2300, 2.5, 0.5)]


@takes('breath_in', 8, -30)
def breath_in(rng, i):
    n = rng.uniform(0.95, 1.35)
    return fade(air(rng, i, [(0, 0), (0.35 * n, 0.7), (0.75 * n, 1), (n, 0)], NOSE_IN, 260, 4200), 0.12, 0.05)


@takes('breath_out', 8, -30)
def breath_out(rng, i):
    n = rng.uniform(1.1, 1.7)
    return fade(air(rng, i, [(0, 0), (0.18 * n, 1), (0.45 * n, 0.55), (n, 0)], NOSE_OUT, 180, 3000), 0.3, 0.03)


@takes('pant_in', 8, -28)
def pant_in(rng, i):
    n = rng.uniform(0.34, 0.5)
    return fade(air(rng, i, [(0, 0), (0.5 * n, 0.8), (0.8 * n, 1), (n, 0)], MOUTH_IN, 380, 6500), 0.06, 0.03)


@takes('pant_out', 8, -28)
def pant_out(rng, i):
    n = rng.uniform(0.38, 0.6)
    return fade(air(rng, i, [(0, 0), (0.15 * n, 1), (0.5 * n, 0.6), (n, 0)], MOUTH_OUT, 260, 5200), 0.12, 0.012)


@takes('breath_hurt', 8, -28)
def breath_hurt(rng, i):
    """Let go in two or three pieces, held between them because it hurts, and a little of his voice comes with it."""
    y, at = silence(1.6), 0.0
    for k in range(2 + i % 2):
        n = rng.uniform(0.16, 0.34)
        put(y, air(rng, i, [(0, 0), (0.12 * n, 1), (0.6 * n, 0.5), (n, 0)], MOUTH_OUT, 260, 5200), at, 0.8 ** k)
        if k == i % 2:
            moan = lp(groan(*CRIES[(9, 6, 10, 1, 11, 4, 8, 2)[i]], rng.uniform(0.68, 0.78)), 750, 3)[:int((n + 0.1) * SR)]
            put(y, unit(moan * np.hanning(len(moan)) ** 0.7), at + 0.01, 0.30)
        at += n + rng.uniform(0.05, 0.14)
    return fade(y[:int((at + 0.1) * SR)], 0.12, 0.008)


@takes('handling', 10, -30)
def handling(rng, i):
    """A hand finds another place on the rifle: a finger on the housing, the sling's swivel, a glove. Small, and never the same twice."""
    y = silence(0.75)
    put(y, cloth(rng, 0.45), 0, 0.35)
    put(y, lp(handled(*pick(rng, TOUCHES)), 5200), rng.uniform(0.05, 0.15), rng.uniform(0.5, 0.9))
    if i % 2:
        put(y, lp(pitch(handled(*pick(rng, TOUCHES)), rng.uniform(0.75, 0.95)), 4000), rng.uniform(0.22, 0.42), rng.uniform(0.35, 0.7))
    return fade(y, 0.2)


@takes('stock', 7, -28)
def stock(rng, i):
    """The weapon comes up: a sleeve, the butt set in the shoulder, and what is loose on it settling."""
    y = silence(0.7)
    put(y, cloth(rng, 0.5), 0, 0.8)
    put(y, lp(heavy(rng, 1.25), 700), 0.24, 0.35)
    put(y, lp(handled(*pick(rng, TOUCHES)), 4500), 0.25, 0.5)
    put(y, hard(rng), rng.uniform(0.27, 0.34), 0.22)
    return fade(y, 0.18)


@loop('grass', -24)
def grass(rng):
    """What the wind does close by, for an ear among it: dry stalks, without the weight of the wind itself. It is what is gone as soon as there is a roof."""
    b = read(free(620099))[int(20 * SR):][:int(27 * SR)]
    return closed(np.stack([lp(hp(b[:, c], 1100, 2), 9000) for c in range(2)], 1), 3.0)


@loop('room_tone', -24)
def room_tone(rng):
    """
    A hall with nobody in it: the colour of the half second before the school door moves and of the second and a half after the steel one has shut, held for as long as is
    wanted. Two of them that do not know of each other, so that it stands round the head.
    """
    seconds, shape = 23, 0
    for number, (a, b) in STILL.items():
        x = hp(mono(read(free(number)))[int(a * SR):int(b * SR)], 35, 2)
        f, p = signal.welch(x, SR, nperseg=8192)
        # Only the colour: what whistled in it there would whistle on for ever here.
        p = 10 ** (signal.medfilt(np.log10(p + 1e-20), 61))
        shape = shape + np.sqrt(p / p.sum())
    n = int(seconds * SR)
    want = np.interp(np.fft.rfftfreq(n, 1 / SR), f, shape)
    want *= np.interp(np.log2(np.maximum(np.fft.rfftfreq(n, 1 / SR), 1)), [0, 5, 6.5, 11, 14.5], [0, 0.4, 1, 1, 0.2])
    out = []
    for _ in range(2):
        x = np.fft.irfft(np.fft.rfft(rng.standard_normal(n)) * want, n)
        out.append(unit(x) * round_lfo(rng, seconds, (1, 2, 3, 5), 0.75, 1.0))
    return np.stack(out, 1)
