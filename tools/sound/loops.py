"""Everything that goes on: made round, so the end runs into the start with nothing to hear. All stereo except what stands in a place."""
from synth import *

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
        y += round_band(rng, n, 950, 0.45) * g ** 3 * 0.07                                  # a wire somewhere
        y += round_band(rng, n, 3200, 0.8) * g ** 2 * 0.05                                  # grit
        out.append(y)
    return np.stack(out, 1)


@loop('generator', -18)
def generator(rng):
    """A four-cylinder diesel at fifteen hundred turns, made of its own firings: no two cylinders alike, and none quite regular."""
    n = 8.0
    y = np.zeros(int(n * SR))
    voice = [(rng.uniform(0.7, 1.2), rng.uniform(62, 95), rng.uniform(1100, 2300)) for _ in range(4)]
    fires = int(n * 50)
    for i in range(fires):
        much, hz, clatter = voice[i % 4]
        much *= 1 + rng.normal() * 0.12
        at = (i + rng.normal() * 0.025) / 50
        put_round(y, thud(rng, hz, 0.026), at, much)
        put_round(y, unit(bp(white(rng, 0.02), clatter * 0.6, clatter * 1.8)) * decay(0.02 * SR, 0.012), at + 0.002, 0.16 * much)
    fan = round_band(rng, n, 900, 1.0) * 0.05 + round_band(rng, n, 240, 0.9) * 0.10
    y = fold(y * 0.45, 1.4) + fan
    return hear_round(y, room(rng, 0.3, 1800), 0.35)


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


@loop('field_hum', -26)
def field_hum(rng):
    """A transformer behind its cover: the mains and its double, iron buzzing a little, and nothing that sings."""
    n = 5.0
    x = t(n)
    y = sum(g * np.sin(2 * np.pi * f * x + rng.uniform(0, 6)) for f, g in ((50, 0.15), (100, 1.0), (200, 0.45), (300, 0.22), (400, 0.10), (600, 0.05)))
    y *= 1 + 0.08 * round_lfo(rng, n, (1, 2, 3), -1, 1)
    return y + round_band(rng, n, 700, 1.0) * 0.03


@loop('drop_ship_idle', -16)
def drop_ship_idle(rng):
    n = 6.0
    x = t(n)
    beat = 1 + 0.35 * np.sin(2 * np.pi * 17 * x)
    y = round_band(rng, n, 95, 1.1, 1) * beat * 0.8 + round_band(rng, n, 520, 1.0) * 0.28 + round_band(rng, n, 2600, 0.9) * 0.10
    y += (np.sin(2 * np.pi * 905 * x) + 0.5 * np.sin(2 * np.pi * 1361 * x)) * 0.035
    return fold(y * 0.5, 1.4)


@loop('fight_bed', -24)
def fight_bed(rng):
    """All the music there is: pressure in the ears, with no note to follow. Off unless somebody asks for it."""
    n = 32.0
    out = []
    swell_ = round_lfo(rng, n, (1, 2, 3), 0.35, 1.0)
    for _ in range(2):
        y = round_band(rng, n, 55, 0.35) * swell_ + round_band(rng, n, 110, 0.25) * 0.35 * round_lfo(rng, n, (1, 3, 4), 0.1, 1.0)
        out.append(y + round_band(rng, n, 300, 0.5) * 0.05 * swell_)
    return np.stack(out, 1)
