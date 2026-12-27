"""The small sounds of a place somebody works in, and what is left of the interface."""
from synth import *
from cues import cue, clack


@cue('tick', 3, -34)
def tick(rng):
    """The one sound of the interface: a worn switch."""
    y = silence(0.06)
    put(y, clack(rng, 1900, 0.008, 0.85, 0.04, 5000), 0.0, 1.0)
    put(y, thud(rng, 420, 0.012), 0.0, 0.5)
    return fade(lp(y, 6000), 0.02)


@cue('radio_key', 4, -28)
def radio_key(rng):
    """A set keyed and let go: a click, a breath of carrier, a click."""
    n = rng.uniform(0.16, 0.24)
    y = bp(white(rng, n), 500, 3000, 3) * swell(int(n * SR), [(0, 0), (0.04, 1), (0.8, 0.8), (1, 0.6)]) * 0.35
    put(y, clack(rng, 2300, 0.006, 0.7, 0.02), 0, 0.5)
    put(y, bp(white(rng, 0.05), 600, 2800) * decay(0.05 * SR, 0.03, 0.0005), n - 0.06, 1.0)
    return fade(y, 0.01)


@cue('case_drop', 6, -32)
def case_drop(rng):
    """Brass on something hard, two or three times."""
    y = silence(0.5)
    at, much = 0.0, 1.0
    hz = rng.uniform(4300, 6200)
    for _ in range(rng.integers(2, 5)):
        put(y, ring(rng, 0.09, [(hz, 1, 0.05), (hz * 1.63, 0.6, 0.035), (hz * 2.3, 0.3, 0.02)], 0.02), at, much)
        at += rng.uniform(0.05, 0.13)
        much *= rng.uniform(0.3, 0.6)
    return fade(y, 0.05)


@cue('sheet', 6, -24)
def sheet(rng):
    """A sheet of roofing that has lost a screw, lifting and settling in the wind."""
    y = silence(1.6)
    at = 0.05
    for _ in range(rng.integers(1, 4)):
        body = ring(rng, 0.8, plate(rng, rng.uniform(95, 150), 18, rng.uniform(0.25, 0.45), 0.9, 0.84), 0.03)
        put(y, unit(body) * 0.6, at, rng.uniform(0.3, 1))
        put(y, unit(bp(white(rng, 0.05), 400, 3500) * decay(0.05 * SR, 0.025)), at, rng.uniform(0.2, 0.5))
        at += rng.uniform(0.12, 0.5)
    return fade(lp(y, 4200), 0.3)


@cue('chain_link', 5, -30)
def chain_link(rng):
    """A mesh fence leaning on its posts."""
    y = silence(1.3)
    for _ in range(26):
        hz = rng.uniform(1400, 4200)
        put(y, ring(rng, 0.12, [(hz, 1, 0.05), (hz * 1.41, 0.5, 0.03)]), rng.beta(2, 3) * 1.1, rng.uniform(0.05, 0.4))
    return fade(y, 0.2)
