"""The bench: noise, filters, bodies that ring, rooms that answer, and meters. Everything is numpy arrays at 44.1 kHz."""
import numpy as np
from numba import njit
from scipy import signal

SR = 44100


def t(seconds):
    return np.arange(int(seconds * SR)) / SR


def silence(seconds):
    return np.zeros(int(seconds * SR))


def white(rng, seconds):
    return rng.standard_normal(int(seconds * SR))


def tilt(rng, seconds, slope):
    """Noise whose power falls by `slope` dB an octave; made in the frequency domain, so it also loops."""
    n = int(seconds * SR)
    f = np.fft.rfftfreq(n, 1 / SR)
    f[0] = f[1]
    s = np.fft.rfft(rng.standard_normal(n)) * (np.maximum(f, 20) / 1000) ** (-slope / 6.02)
    s[0] = 0
    x = np.fft.irfft(s, n)
    return x / np.std(x)


def lp(x, hz, order=2):
    return signal.sosfilt(signal.butter(order, min(hz, SR * 0.45), 'low', fs=SR, output='sos'), x)


def hp(x, hz, order=2):
    return signal.sosfilt(signal.butter(order, hz, 'high', fs=SR, output='sos'), x)


def bp(x, lo, hi, order=2):
    return signal.sosfilt(signal.butter(order, [lo, min(hi, SR * 0.45)], 'band', fs=SR, output='sos'), x)


@njit(cache=False)
def _svf(x, hz, q, mode):
    low = band = 0.0
    out = np.empty_like(x)
    for i in range(len(x)):
        g = np.tan(np.pi * min(hz[i], 20000.0) / 44100.0)
        k = 1.0 / q
        h = (x[i] - (k + g) * band - low) / (1 + g * (k + g))
        b = g * h + band
        l = g * b + low
        band = g * h + b
        low = g * b + l
        out[i] = l if mode == 0 else (b if mode == 1 else h)
    return out


def sweep(x, hz, q=0.8, mode='low'):
    """A filter whose cutoff moves: hz is an array, or a pair to glide between."""
    if isinstance(hz, tuple):
        hz = np.geomspace(hz[0], hz[1], len(x))
    return _svf(np.asarray(x, float), np.asarray(hz, float), q, {'low': 0, 'band': 1, 'high': 2}[mode])


def decay(n, seconds, attack=0.0005, power=1.0):
    """Rise in `attack`, then fall by 43 dB in `seconds`: about when it is lost under everything else."""
    n = int(n)
    x = np.arange(n) / SR
    e = np.exp(-5.0 * (x / seconds) ** power)
    a = max(int(attack * SR), 1)
    e[:a] *= np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    return e


def swell(n, points):
    """An envelope through (share of the length, level) points, rounded."""
    xs, ys = zip(*points)
    e = np.interp(np.linspace(0, 1, int(n)), xs, ys)
    return e


def osc(hz, shape='sine', phase=0.0):
    """A tone following an array of frequencies."""
    p = np.cumsum(hz) / SR + phase
    if shape == 'sine':
        return np.sin(2 * np.pi * p)
    p = p % 1.0
    if shape == 'saw':
        dt = np.asarray(hz) / SR
        y = 2 * p - 1
        low, high = p < dt, p > 1 - dt
        a = p[low] / dt[low]
        y[low] -= a + a - a * a - 1
        b = (p[high] - 1) / dt[high]
        y[high] -= b * b + b + b + 1
        return y
    if shape == 'tri':
        return 4 * np.abs(p - 0.5) - 1
    raise ValueError(shape)


def glide(seconds, a, b, rate=None):
    """Frequencies from a to b: evenly in pitch, or quickly at first when a rate is given."""
    n = int(seconds * SR)
    if rate is None:
        return np.geomspace(a, b, n)
    return b + (a - b) * np.exp(-rate * np.arange(n) / SR)


def ring(rng, seconds, modes, wobble=0.01):
    """A struck body: (hz, level, seconds to fall 60 dB) each, slightly different every time."""
    x = t(seconds)
    y = np.zeros(len(x))
    for hz, level, fall in modes:
        hz *= 1 + rng.normal() * wobble
        y += level * (1 + rng.normal() * 0.15) * np.exp(-6.91 * x / fall) * np.sin(2 * np.pi * hz * x + rng.uniform(0, 0.6))
    a = int(0.0004 * SR)
    y[:a] *= np.linspace(0, 1, a)
    return y


def plate(rng, base, count, fall, spread=1.0, bright=0.8):
    """Modes of something like a sheet of metal: dense and out of tune, the high ones dying first."""
    modes = []
    for i in range(count):
        hz = base * (1 + 0.62 * i * spread + 0.33 * rng.uniform(0, 1) * i ** 0.6)
        if hz > 15000:
            break
        modes.append((hz, bright ** i * rng.uniform(0.5, 1), fall / (1 + 0.22 * i)))
    return modes


def put(track, x, at, gain=1.0):
    """Mix x into track, at seconds; what runs over the end is dropped."""
    i = int(at * SR)
    if i < 0:
        x = x[-i:]
        i = 0
    n = min(len(x), len(track) - i)
    if n > 0:
        track[i:i + n] += x[:n] * gain
    return track


def put_round(track, x, at, gain=1.0):
    """The same on a loop: what runs over the end comes back at the start."""
    idx = (int(at * SR) + np.arange(len(x))) % len(track)
    np.add.at(track, idx, x * gain)
    return track


def grains(rng, seconds, count, falls, lo, hi, when=1.5):
    """Falling grit: many tiny knocks, thick at first."""
    y = silence(seconds)
    for _ in range(count):
        at = seconds * rng.uniform(0, 1) ** when * 0.95
        n = rng.uniform(0.002, 0.012)
        g = white(rng, n * 3) * decay(n * 3 * SR, n)
        c = np.exp(rng.uniform(np.log(lo), np.log(hi)))
        put(y, bp(g, c * 0.7, c * 1.5), at, falls * rng.uniform(0.2, 1) ** 2 * (1 - at / seconds))
    return y


def unit(x):
    return x / (np.max(np.abs(x)) + 1e-9)


def friedlander(ms, seconds=0.03):
    """The pressure of a blast: up at once, down through nothing, and a long shallow pull after it."""
    x = t(seconds) * 1000 / ms
    return (1 - x) * np.exp(-x)


def thud(rng, hz, seconds, octaves=0.7):
    """Weight without a note: a knock of low noise."""
    n = int(max(seconds * 2.2, 0.06) * SR)
    f = np.maximum(np.fft.rfftfreq(n, 1 / SR), 1)
    y = np.fft.irfft(np.fft.rfft(rng.standard_normal(n)) * np.exp(-0.5 * (np.log2(f / hz) / octaves) ** 2), n)
    return unit(y * decay(n, seconds, 0.0015))


def fold(x, drive):
    """Soft clipping: the thickness of something too loud."""
    return np.tanh(x * drive) / np.tanh(drive)


def yard(rng, seconds=1.4, dark=2200, first=0.018, walls=7, level=0.5):
    """The answer of an open yard: the walls one by one, then a low wash of everything behind them."""
    n = int(seconds * SR)
    ir = np.zeros(n)
    at = first
    for i in range(walls):
        tap = lp(rng.standard_normal(200) * np.hanning(200), dark * 1.6 / (1 + i * 0.15))
        tap /= np.sqrt(np.sum(tap ** 2)) + 1e-9
        put(ir, tap, at, 0.42 * 0.80 ** i * rng.choice([-1, 1]))
        at += rng.uniform(0.012, 0.045)
    wash = rng.standard_normal(n) * decay(n, seconds, 0.05)
    wash = sweep(wash, (dark * 1.4, dark * 0.25))
    wash /= np.sqrt(np.sum(wash ** 2)) + 1e-9
    ir = ir * 0.6 + wash * level * 1.4
    return ir


def room(rng, seconds=0.5, dark=5000, level=0.5):
    """The answer of a small hard room."""
    n = int(seconds * SR)
    ir = rng.standard_normal(n) * decay(n, seconds, 0.003)
    ir = sweep(ir, (dark, dark * 0.4))
    ir = hp(ir, 180)
    return ir / (np.sqrt(np.sum(ir ** 2)) + 1e-9) * level


def hear(x, ir, wet=1.0, tail=True):
    y = signal.fftconvolve(x, ir)
    out = y if tail else y[:len(x)]
    out = out * wet
    out[:len(x)] += x
    return out


def hear_round(x, ir, wet=1.0):
    """A room for a loop: the tail of the end is heard at the start."""
    n = len(x)
    padded = np.zeros(n)
    idx = np.arange(len(ir)) % n
    np.add.at(padded, idx, ir)
    return x + wet * np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(padded), n)


def outside(rng, x, much=0.22, seconds=0.4):
    """A little of the yard round something small, so it does not sound glued to the ear."""
    y = hear(x, yard(rng, seconds, 2800, 0.013, 5, 0.25), much)
    return y[:len(x) + int(seconds * 0.5 * SR)]


def fade(x, out=0.02, into=0.0):
    x = x.copy()
    o = int(out * SR)
    if o:
        x[-o:] *= np.cos(np.linspace(0, np.pi / 2, o)) ** 2
    i = int(into * SR)
    if i:
        x[:i] *= np.sin(np.linspace(0, np.pi / 2, i)) ** 2
    return x


# ---- meters ----------------------------------------------------------------------------------------------------------------------

_K1 = np.array([[1.53512485958697, -2.69169618940638, 1.19839281085285, 1.0, -1.69065929318241, 0.73248077421585]])
_K2 = np.array([[1.0, -2.0, 1.0, 1.0, -1.99004745483398, 0.99007225036621]])


def loudness(x, momentary=False):
    """LUFS after BS.1770: gated over the whole, or the loudest 0.4 s for things too short for that."""
    x = np.atleast_2d(x if x.ndim == 1 else x.T)
    y = np.array([signal.sosfilt(_K2, signal.sosfilt(_K1, signal.resample_poly(c, 160, 147))) for c in x])
    block, hop = int(0.4 * 48000), int(0.1 * 48000)
    if y.shape[1] < block:
        y = np.pad(y, ((0, 0), (0, block - y.shape[1])))
    power = np.array([np.sum(np.mean(y[:, i:i + block] ** 2, axis=1)) for i in range(0, y.shape[1] - block + 1, hop)])
    levels = -0.691 + 10 * np.log10(power + 1e-12)
    if momentary:
        return float(np.max(levels))
    keep = power[levels > -70]
    gate = -0.691 + 10 * np.log10(np.mean(keep) + 1e-12) - 10
    return float(-0.691 + 10 * np.log10(np.mean(power[(levels > -70) & (levels > gate)]) + 1e-12))


def true_peak(x):
    return float(np.max(np.abs(signal.resample_poly(x, 4, 1, axis=0))))


@njit(cache=False)
def _limit(peaks, ceiling, release):
    gain = np.empty(len(peaks))
    g = 1.0
    for i in range(len(peaks)):
        want = ceiling / peaks[i] if peaks[i] > ceiling else 1.0
        g = want if want < g else g + (1.0 - g) * release if g + (1.0 - g) * release < want else want
        gain[i] = g
    return gain


def level(x, lufs, momentary, ceiling_db=-1.5):
    """Bring to a loudness and hold the peaks under the ceiling with a short look-ahead limiter."""
    ceiling = 10 ** (ceiling_db / 20)
    for _ in range(4):
        x = x * 10 ** ((lufs - loudness(x, momentary)) / 20)
        env = np.abs(x) if x.ndim == 1 else np.max(np.abs(x), axis=1)
        ahead = int(0.0015 * SR)
        from scipy.ndimage import maximum_filter1d, uniform_filter1d
        held = maximum_filter1d(env, 2 * ahead + 1)
        gain = uniform_filter1d(_limit(held, ceiling * 0.97, 1 - np.exp(-1 / (0.06 * SR))), ahead)
        x = x * (gain if x.ndim == 1 else gain[:, None])
    p = true_peak(x)
    return x * min(1.0, ceiling / p)
