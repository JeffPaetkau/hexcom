"""Everything that goes on: made round, so the end runs into the start with nothing to hear. All stereo except what stands in a place."""
from synth import *
from cues import bell, chord, plate

LOOPS = {}


def loop(name, lufs, quality=3):
    def keep(f):
        LOOPS[name] = (f, lufs, quality)
        return f
    return keep


def round_band(rng, seconds, centre, octaves, slope=0):
    """Endless noise in a band with soft shoulders."""
    n = int(seconds * SR)
    f = np.maximum(np.fft.rfftfreq(n, 1 / SR), 1)
    shape = np.exp(-0.5 * (np.log2(f / centre) / octaves) ** 2) * (f / centre) ** (-slope / 6.02)
    x = np.fft.irfft(np.fft.rfft(rng.standard_normal(n)) * shape, n)
    return x / np.std(x)


def round_lfo(rng, seconds, parts, low=0.0, high=1.0):
    """A slow wandering between low and high that meets itself at the end."""
    x = t(seconds) / seconds
    y = sum(rng.uniform(0.4, 1) / k ** 0.5 * np.sin(2 * np.pi * (k * x + rng.uniform())) for k in parts)
    y = (y - y.min()) / (y.max() - y.min())
    return low + (high - low) * y


@loop('wind', -16)
def wind(rng):
    n = 24.0
    out = []
    gust = round_lfo(rng, n, (1, 2, 3, 5), 0.25, 1.0)
    for side in range(2):
        g = 0.75 * gust + 0.25 * round_lfo(rng, n, (2, 3, 4, 7), 0.2, 1.0)
        y = round_band(rng, n, 160, 1.2, 2) * (0.5 + 0.3 * g)
        y += round_band(rng, n, 420, 0.8) * g ** 1.6 * 0.42
        y += round_band(rng, n, 950, 0.45) * g ** 3 * 0.16                                  # a wire somewhere
        y += round_band(rng, n, 3200, 0.8) * g ** 2 * 0.05                                  # grit
        out.append(y)
    return np.stack(out, 1)


@loop('generator', -18)
def generator(rng):
    n = 6.0
    x = t(n)
    y = np.zeros(len(x))
    for k, g in ((1, 0.5), (2, 1.0), (3, 0.35), (4, 0.55), (6, 0.3), (8, 0.16), (12, 0.12), (17, 0.05)):
        y += g * np.sin(2 * np.pi * 50 * k * x + rng.uniform(0, 6)) * (1 + 0.12 * np.sin(2 * np.pi * rng.integers(1, 6) * x / n * 2 + rng.uniform(0, 6)))
    beat = 0.5 + 0.5 * np.sin(2 * np.pi * 25 * x)
    y += round_band(rng, n, 210, 1.0) * (0.25 + 0.5 * beat ** 4) * 0.8
    y += round_band(rng, n, 1500, 0.8) * (0.3 + 0.7 * beat ** 6) * 0.16
    whine = np.sin(2 * np.pi * 1183 * x) * 0.02 + np.sin(2 * np.pi * 2366 * x) * 0.01
    return hear_round(fold(y * 0.35, 1.3) + whine, room(rng, 0.4, 2500), 0.25)


@loop('alarm_siren', -16)
def alarm_siren(rng):
    n = 4.8                                                                                 # two rises and falls
    x = t(n)
    turn = 0.5 - 0.5 * np.cos(2 * np.pi * x / 2.4)
    hz = 330 + 300 * turn ** 0.8
    hz *= np.round(np.sum(hz) / SR) / (np.sum(hz) / SR)                                     # whole turns, so it closes
    y = osc(hz, 'saw') * 0.7 + osc(hz * 2, 'saw') * 0.25
    y += np.roll(y, int(0.011 * SR)) * 0.5
    big = np.tile(y, 3)
    big = fold(sum(g * signal.lfilter(*signal.iirpeak(f, q, SR), big) for f, q, g in ((640, 2.2, 1), (1350, 3, 0.8), (2500, 3, 0.45))), 2.4)
    y = lp(big, 4200)[len(y):2 * len(y)]
    return hear_round(hp(np.tile(y, 2), 260)[len(y):], yard(rng, 2.4, 1500, 0.06, 9, 0.9), 0.6)


@loop('field_hum', -20)
def field_hum(rng):
    n = 5.0
    x = t(n)
    y = sum(g * signal.sawtooth(2 * np.pi * f * x + rng.uniform(0, 6)) for f, g in ((100, 0.5), (100.4, 0.5), (200.2, 0.3), (301, 0.2)))
    y = np.tile(y, 2)
    y = lp(y, 950)[len(x):]
    fizz = round_band(rng, n, 5200, 0.6) * (0.4 + 0.6 * (signal.sawtooth(2 * np.pi * 100 * x) > 0.3)) * round_lfo(rng, n, (1, 3, 4), 0.4, 1)
    return y * 0.5 + fizz * 0.07 + np.sin(2 * np.pi * 50 * x) * 0.25


@loop('drop_ship_idle', -16)
def drop_ship_idle(rng):
    n = 6.0
    x = t(n)
    beat = 1 + 0.35 * np.sin(2 * np.pi * 17 * x)
    y = round_band(rng, n, 95, 1.1, 1) * beat * 0.8 + round_band(rng, n, 520, 1.0) * 0.28 + round_band(rng, n, 2600, 0.9) * 0.10
    y += (np.sin(2 * np.pi * 905 * x) + 0.5 * np.sin(2 * np.pi * 1361 * x)) * 0.035
    return fold(y * 0.5, 1.4)


# ---- music -----------------------------------------------------------------------------------------------------------------------
# Sixteen bars of four at 80 beats a minute: 48 seconds. Two layers of one piece, heard together or alone. In D, and never quite minor.

BEAT = 0.75
BARS = 16
LENGTH = BARS * 4 * BEAT
ROOTS = [36.71, 36.71, 34.65, 36.71]            # four bars each: D, D, C sharp, D


def stereo_round(track, x, at, gain=1.0, pan=0.0):
    a, b = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
    if x.ndim == 1:
        x = np.stack([x * a, x * b], 1) * 1.2
    for side in (0, 1):
        put_round(track[:, side], x[:, side], at % LENGTH, gain)


def round_hp(track, hz):
    """Take away what small speakers only choke on, without breaking the loop."""
    n = len(track)
    f = np.fft.rfftfreq(n, 1 / SR)
    g = (f / hz) ** 3 / np.sqrt(1 + (f / hz) ** 6)
    return np.stack([np.fft.irfft(np.fft.rfft(c) * g, n) for c in track.T], 1)


def in_hall(rng, track, seconds, dark, wet):
    out = np.empty_like(track)
    for side in (0, 1):
        out[:, side] = hear_round(track[:, side], yard(rng, seconds, dark, 0.03, 4, 0.9), wet)
    return out


def held(rng, notes, seconds, shape, bright, moving):
    """A long note by several players whose filter breathes; faded so that neighbours cross."""
    n = int(seconds * SR)
    out = np.zeros((n, 2))
    x = t(seconds)
    e = np.sin(np.linspace(0, np.pi, n)) ** 0.7
    for hz in notes:
        for side in (0, 1):
            v = sum(osc(np.full(n, hz * 2 ** (rng.normal() * 6 / 1200)), shape, rng.uniform()) for _ in range(3))
            cut = bright * (0.55 + 0.45 * np.sin(2 * np.pi * moving * x + rng.uniform(0, 6)))
            out[:, side] += sweep(v, cut, 1.1)
    return out * e[:, None] / (len(notes) * 3)


@loop('music_calm', -18, quality=4)
def music_calm(rng):
    track = np.zeros((int(LENGTH * SR), 2))
    for i, root in enumerate(ROOTS):
        at = i * 4 * 4 * BEAT
        stereo_round(track, held(rng, (root, root * 2, root * 2), 15.5, 'saw', 420, 0.09), at - 1.6, 1.0)
        fifth = root * (3 if i != 2 else 2 ** (18 / 12))
        stereo_round(track, held(rng, (fifth * 2, root * 8 * (1 if i % 2 else 9 / 8)), 14.5, 'saw', 1150, 0.05), at - 1.0, 0.62)
    # Air that has a pitch if you wait for it.
    for i in range(6):
        d = 10.0
        hz = (587.3, 659.3, 440.0, 622.3, 587.3, 880.0)[i]
        pair = np.stack([sweep(tilt(rng, d, 3), np.full(int(d * SR), hz * k), 14, 'band') for k in (1, 1.004)], 1)
        pair *= np.hanning(len(pair))[:, None] ** 1.3 / np.std(pair)
        stereo_round(track, pair, i * 8 * BEAT * 1.333, 0.085)
    # A few notes, far apart, that never make a tune.
    dry = np.zeros_like(track)
    for bar, beat, hz, g, pan in ((0, 2, 293.7, 0.5, -0.4), (2, 1, 440.0, 0.35, 0.5), (3, 3.5, 329.6, 0.4, 0.1), (6, 0, 293.7, 0.5, 0.4), (6, 2.5, 466.2, 0.3, -0.5),
                                  (9, 1, 277.2, 0.5, -0.2), (10, 3, 415.3, 0.35, 0.5), (12, 2, 293.7, 0.5, 0.3), (14, 1.5, 440.0, 0.35, -0.5), (15, 2, 220.0, 0.45, 0.0)):
        stereo_round(dry, lp(bell(rng, hz, 3.0, 0.5), 2400), (bar * 4 + beat) * BEAT, g * 0.75, pan)
    # A slow pulse under the floor, every other bar.
    for bar in range(0, BARS, 2):
        for beat, g in ((0, 1.0), (0.75, 0.55)):
            stereo_round(dry, osc(glide(0.5, 72, 38, 14)) * decay(0.5 * SR, 0.45, 0.006), (bar * 4 + beat) * BEAT, 0.38 * g)
    return round_hp(in_hall(rng, track, 2.5, 2600, 0.25) + in_hall(rng, dry, 3.5, 2800, 0.8), 48)


@loop('music_combat', -16, quality=4)
def music_combat(rng):
    drums = np.zeros((int(LENGTH * SR), 2))
    bass = np.zeros_like(drums)
    high = np.zeros_like(drums)

    def low_drum(g):
        y = fold(osc(glide(0.45, 150, 44, 26)) * decay(0.45 * SR, 0.38, 0.001), 2.2)
        skin = lp(white(rng, 0.1), 1400) * decay(0.1 * SR, 0.05, 0.0005)
        return put(y, skin / np.max(np.abs(skin)), 0, 0.35) * g

    def tom(hz, g):
        y = osc(glide(0.35, hz * 1.7, hz, 24)) * decay(0.35 * SR, 0.28, 0.001)
        skin = bp(white(rng, 0.08), 300, 2600) * decay(0.08 * SR, 0.05, 0.0005)
        return put(fold(y, 1.6), skin / np.max(np.abs(skin)), 0, 0.3) * g

    def tick(g, dark):
        y = bp(white(rng, 0.06), dark, dark * 2.4) * decay(0.06 * SR, 0.03 + 0.02 * rng.uniform(), 0.0005)
        return y / np.max(np.abs(y)) * g

    kick = (0, 1.5, 2.75, 4, 5.5, 6.5)                                                      # in half beats, over a bar of eight
    toms = {3: (92, 0.5), 7: (110, 0.6), 7.5: (82, 0.7)}
    for bar in range(BARS):
        at = bar * 4 * BEAT
        busy = bar % 4 == 3
        for h in kick:
            stereo_round(drums, low_drum(1.0 if h in (0, 4) else 0.7), at + h * BEAT / 2, 0.50)
        for h, (hz, g) in toms.items():
            if h == 3 or bar % 2:
                stereo_round(drums, tom(hz, g), at + h * BEAT / 2, 0.55, rng.uniform(-0.5, 0.5))
        if busy:
            for i, h in enumerate(np.arange(5, 8, 0.5)):
                stereo_round(drums, tom(130 - 9 * i, 0.35 + 0.07 * i), at + h * BEAT / 2, 0.55, -0.6 + 0.24 * i)
        for i in range(16):                                                                 # sixteenths, leaning on the third
            g = (0.5, 0.18, 0.3, 0.22)[i % 4] * rng.uniform(0.8, 1.15)
            stereo_round(drums, tick(g, 4200 if i % 4 else 3000), at + i * BEAT / 4 + rng.normal() * 0.002, 0.42, 0.35 * (-1) ** i)
        if bar % 2 == 0:
            metal = ring(rng, 1.6, plate(rng, 310, 14, 1.2, 0.9, 0.86), 0.01)
            stereo_round(drums, metal / np.max(np.abs(metal)), at + 1 * BEAT, 0.16, 0.4 if bar % 4 else -0.4)

        # The bass keeps running: root, root, octave, and the note next door.
        root = ROOTS[bar // 4]
        steps = (1, 1, 2, 1, 1, 2 ** (1 / 12), 1, 2, 1, 1, 2, 1, 2 ** (3 / 12), 1, 2 ** (1 / 12), 1)
        for i, k in enumerate(steps):
            d = BEAT / 4 * 0.92
            hz = np.full(int(d * SR), root * 2 * k)
            v = osc(hz, 'saw', rng.uniform()) + osc(hz * 1.006, 'saw', rng.uniform()) + 0.6 * osc(hz / 2, 'tri')
            open_ = 420 + 1100 * (0.5 - 0.5 * np.cos(2 * np.pi * (bar % 4 + i / 16) / 4)) * (1.3 if i % 4 == 0 else 0.8)
            v = sweep(v, glide(d, open_ * 2.2, open_ * 0.7, 18), 1.8) * decay(len(hz), d * 2.2, 0.002)
            stereo_round(bass, fold(fade(v, 0.008) * 0.5, 1.6), at + i * BEAT / 4, 0.33 * (1.0 if i % 4 == 0 else 0.75))

    # Strings that lean on each other, rising through each four bars.
    for i in range(4):
        root = ROOTS[i]
        at = i * 16 * BEAT
        notes = (root * 8, root * 8 * 2 ** (1 / 12), root * 12) if i != 3 else (root * 8, root * 8 * 2 ** (3 / 12), root * 16 * 2 ** (1 / 12))
        d = 16 * BEAT
        n = int(d * SR)
        climb = np.linspace(0, 1, n) ** 1.7
        shiver = 0.6 + 0.4 * (signal.sawtooth(2 * np.pi * t(d) / (BEAT / 4), 0.2) * -0.5 + 0.5)
        for hz in notes:
            for side in (0, 1):
                v = sum(osc(np.full(n, hz * 2 ** (rng.normal() * 7 / 1200)), 'saw', rng.uniform()) for _ in range(2))
                v = hp(sweep(v, 700 + 2600 * climb, 0.8), 220) * climb * shiver
                put_round(high[:, side], fade(v, 0.05), at, 0.105)
    mix = in_hall(rng, drums, 1.4, 2400, 0.32) + bass + in_hall(rng, high, 2.2, 3500, 0.5)
    return round_hp(mix, 42)
