"""Every sound heard once. Each maker takes a random generator, so asking again gives another take of the same thing."""
from synth import *

CUES = {}


def cue(name, takes, lufs, group='world', quality=4):
    """lufs is the loudness of the loudest 0.4 s. What is quiet in the game is turned down there, not here."""
    def keep(f):
        CUES[name] = (f, takes, lufs, quality)
        return f
    return keep


# ---- guns ------------------------------------------------------------------------------------------------------------------------

def shot(rng, crack, blast, blast_dark, thump, thump_hz, clack, tail, tail_dark, seconds, tail_level):
    """A kinetic round: the snap of the air, the gas, the shove, the works of the gun, and the yard answering."""
    n = seconds
    y = silence(n)

    # The snap: a pressure step and a few milliseconds of everything above the voice.
    snap = hp(white(rng, 0.03), 1800) * decay(0.03 * SR, crack, 0.0001)
    step = np.zeros(int(0.002 * SR))
    step[:int(0.00025 * SR)] = 1
    step[int(0.00025 * SR):int(0.0006 * SR)] = -0.7
    put(y, snap, 0, 0.8)
    put(y, hp(np.pad(step, (0, 400)), 300), 0, 2.2)

    # The gas: noise that darkens as it spreads.
    gas = white(rng, blast * 1.6)
    gas = sweep(gas, glide(blast * 1.6, 9000, blast_dark, 38), 0.9) * decay(len(gas), blast, 0.0004)
    put(y, fold(gas / np.max(np.abs(gas)) * 1.0, 2.6), 0.0004, 1.0)
    throat = bp(white(rng, blast), 380, 1300) * decay(blast * SR, blast * 0.6, 0.0005)
    put(y, throat / np.max(np.abs(throat)), 0.0006, 0.85)

    # The shove.
    body = osc(glide(thump, thump_hz * 3.2, thump_hz, 42)) * decay(thump * SR, thump, 0.0008)
    put(y, fold(body, 1.8), 0.0005, 0.72)

    # Bolt back, bolt home.
    for at, base, much in ((0.030, 1450, 0.10), (0.058, 980, 0.13)):
        c = ring(rng, 0.09, plate(rng, base, 9, 0.05), 0.02) + bp(white(rng, 0.09), 2500, 7000) * decay(0.09 * SR, 0.018) * 0.8
        put(y, c, at * rng.uniform(0.92, 1.08), much * clack)

    y = fold(y * 0.8, 1.5)
    return fade(hear(y, yard(rng, tail, tail_dark, level=tail_level), 0.55)[:int((n + tail * 0.8) * SR)], 0.12)


@cue('rifle', 6, -15)
def rifle(rng):
    return shot(rng, 0.014, 0.19, 420, 0.18, 62, 1.0, 1.0, 1900, 0.35, 0.42)


@cue('smg', 6, -17)
def smg(rng):
    return shot(rng, 0.010, 0.11, 750, 0.10, 95, 1.5, 0.55, 2600, 0.22, 0.30)


@cue('marksman', 4, -13, quality=5)
def marksman(rng):
    y = shot(rng, 0.022, 0.32, 260, 0.30, 44, 0.9, 2.2, 1500, 0.6, 0.75)
    # The round leaves faster than its sound and the far side of the valley says so.
    late = lp(white(rng, 0.5), 700) * decay(0.5 * SR, 0.45, 0.03)
    return put(y, late / np.max(np.abs(late)), 0.34, 0.16)


def zap(rng, seconds, top, bottom, rate, grit, sub, sub_hz, crackle, tail, wobble):
    """An energy round: air torn along a line. Several chirps slightly apart, so it is a tear and not a note."""
    n = int(seconds * SR)
    y = np.zeros(n)
    for i in range(5):
        k = rng.uniform(0.93, 1.07) * (1 + 0.5 * (i > 2))
        hz = glide(seconds, top * k, bottom * k, rate * rng.uniform(0.85, 1.15))
        hz = hz * (1 + wobble * np.sin(2 * np.pi * rng.uniform(70, 130) * t(seconds)))
        tone = osc(hz, 'saw', rng.uniform()) * decay(n, seconds * 1.25, 0.0008)
        y += tone * (0.22 if i < 3 else 0.13)
    y = sweep(y, glide(seconds, 11000, 500, rate * 0.55), 1.4)

    # The tear itself: noise through a falling band, broken up by the beat of the coils.
    tear = sweep(white(rng, seconds), glide(seconds, 7500, 900, rate * 0.7), 2.2, 'band') * decay(n, seconds * 0.9, 0.0006)
    tear *= 0.65 + 0.35 * signal.sawtooth(2 * np.pi * 118 * t(seconds) + rng.uniform(0, 6))
    y += tear / np.max(np.abs(tear)) * grit
    snap = hp(white(rng, 0.012), 3500) * decay(0.012 * SR, 0.008, 0.0001)
    put(y, snap / np.max(np.abs(snap)), 0, 0.7)
    low = osc(glide(0.2, sub_hz * 3, sub_hz, 30)) * decay(0.2 * SR, 0.17, 0.001)
    put(y, low, 0, sub)

    # Burnt air settling: sparse ticks.
    spit = np.zeros(n)
    for _ in range(int(crackle * seconds)):
        at = rng.uniform(0.03, 1) ** 1.6 * seconds * 0.9
        put(spit, bp(white(rng, 0.004), 3000, 9000) * decay(0.004 * SR, 0.003), at, rng.uniform(0.1, 0.5) * (1 - at / seconds))
    y += spit * 0.5
    y = fold(y, 1.3)
    return fade(hear(y, yard(rng, tail, 3200, first=0.012, level=0.25), 0.32)[:int((seconds + tail * 0.7) * SR)], 0.1)


@cue('energy_carbine', 6, -17)
def energy_carbine(rng):
    return zap(rng, 0.24, 3600, 230, 13, 0.85, 0.55, 78, 60, 0.5, 0.02)


@cue('energy_rifle', 4, -14, quality=5)
def energy_rifle(rng):
    y = zap(rng, 0.55, 5200, 130, 8, 1.0, 1.0, 48, 90, 1.1, 0.03)
    # A breath of charge before the world hears it.
    pre = sweep(white(rng, 0.045), (1200, 8000), 3, 'band') * np.linspace(0, 1, int(0.045 * SR)) ** 2
    return np.concatenate([pre / np.max(np.abs(pre)) * 0.22, y])


def clack(rng, base, fall, noise, seconds=0.12, dark=6500):
    y = ring(rng, seconds, plate(rng, base, 10, fall, 1.1, 0.78), 0.03)
    y = y / np.max(np.abs(y))
    c = bp(white(rng, seconds), 900, dark) * decay(seconds * SR, fall * 0.5, 0.0003)
    return y * (1 - noise) + c / np.max(np.abs(c)) * noise


@cue('reload', 3, -20)
def reload(rng):
    y = silence(1.45)
    put(y, clack(rng, 1700, 0.03, 0.6), 0.02, 0.5)                                          # the catch
    slide = bp(white(rng, 0.16), 1200, 5200) * swell(0.16 * SR, [(0, 0), (0.3, 1), (1, 0.1)])
    put(y, slide, 0.06, 0.07)                                                               # out it comes
    rustle = bp(white(rng, 0.35), 500, 3800) * swell(0.35 * SR, [(0, 0), (0.2, 0.7), (0.5, 0.3), (0.7, 1), (1, 0)])
    put(y, rustle, 0.32, 0.05)                                                              # the pouch
    put(y, slide[::-1], 0.70, 0.08)
    put(y, clack(rng, 620, 0.07, 0.5), 0.84, 1.0)                                           # home
    put(y, osc(glide(0.08, 190, 90, 40)) * decay(0.08 * SR, 0.06), 0.84, 0.7)
    put(y, clack(rng, 1250, 0.05, 0.55), 1.12, 0.75)                                        # bolt back
    put(y, clack(rng, 860, 0.06, 0.5), 1.21, 0.95)                                          # and forward
    return fade(hear(y, room(rng, 0.25, 4500), 0.25), 0.05)


@cue('dry_fire', 2, -26)
def dry_fire(rng):
    y = silence(0.15)
    put(y, clack(rng, 2100, 0.02, 0.6), 0.0, 0.8)
    put(y, clack(rng, 1300, 0.03, 0.5), 0.022, 0.5)
    return fade(y, 0.03)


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


@cue('round_passing', 4, -18)
def round_passing(rng):
    snap = hp(white(rng, 0.02), 2200) * decay(0.02 * SR, 0.010, 0.0001)
    y = silence(0.28)
    put(y, snap / np.max(np.abs(snap)), 0.01)
    whip = sweep(white(rng, 0.2), (5200, 900), 2.5, 'band') * decay(0.2 * SR, 0.14, 0.004)
    put(y, whip / np.max(np.abs(whip)), 0.012, 0.4)
    return fade(hear(y, yard(rng, 0.4, 3500, level=0.2), 0.3)[:int(0.5 * SR)], 0.06)


# ---- grenade ---------------------------------------------------------------------------------------------------------------------

@cue('grenade_throw', 3, -26)
def grenade_throw(rng):
    y = silence(0.5)
    put(y, clack(rng, 2600, 0.05, 0.4), 0.0, 0.35)
    whoosh = sweep(tilt(rng, 0.32, 3), np.concatenate([np.geomspace(300, 1500, int(0.16 * SR)), np.geomspace(1500, 400, int(0.16 * SR))]), 1.4, 'band')
    put(y, whoosh * np.hanning(len(whoosh)) / np.max(np.abs(whoosh)), 0.09, 0.9)
    return fade(y, 0.05)


@cue('grenade', 4, -11, quality=5)
def grenade(rng):
    n = 1.6
    y = silence(n)
    snap = hp(white(rng, 0.05), 900) * decay(0.05 * SR, 0.03, 0.0001)
    put(y, snap / np.max(np.abs(snap)), 0, 0.9)
    boom = sweep(tilt(rng, n, 2), glide(n, 7000, 110, 9), 0.8) * decay(n * SR, 1.1, 0.001, 0.8)
    put(y, fold(boom / np.max(np.abs(boom)), 3.2), 0.001, 1.1)
    push = osc(glide(0.9, 130, 31, 13)) * decay(0.9 * SR, 0.8, 0.002)
    put(y, fold(push, 2.2), 0.002, 1.2)
    crunch = bp(white(rng, 0.5), 250, 1600) * decay(0.5 * SR, 0.35, 0.004) * (0.5 + 0.5 * np.abs(lp(white(rng, 0.5), 60) * 8))
    put(y, crunch / np.max(np.abs(crunch)), 0.012, 0.6)
    y = fold(y, 1.6)
    y = hear(y, yard(rng, 2.6, 1100, first=0.03, walls=9, level=0.9), 0.55)
    rain = grains(rng, 2.0, 130, 0.5, 700, 6000, 1.2)                                       # what went up comes down
    y = put(y, rain, 0.45, 0.42)
    return fade(y[:int(3.4 * SR)], 0.5)


@cue('smoke_pop', 3, -24)
def smoke_pop(rng):
    n = 3.4
    y = silence(n)
    cap = osc(glide(0.16, 420, 120, 30)) * decay(0.16 * SR, 0.10, 0.001)                     # a cork, not a bang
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

@cue('hit_concrete', 6, -19)
def hit_concrete(rng):
    y = silence(0.55)
    knock = sweep(white(rng, 0.09), glide(0.09, 8000, 500, 60), 1) * decay(0.09 * SR, 0.05, 0.0002)
    put(y, knock / np.max(np.abs(knock)), 0, 1.0)
    put(y, ring(rng, 0.1, [(310, 1, 0.05), (540, 0.7, 0.04), (890, 0.5, 0.03), (1500, 0.4, 0.02)], 0.08), 0, 0.5)
    dust = bp(white(rng, 0.3), 1500, 6000) * decay(0.3 * SR, 0.2, 0.006)
    put(y, dust / np.max(np.abs(dust)), 0.005, 0.22)
    put(y, grains(rng, 0.5, 30, 0.5, 1200, 7000), 0.04, 0.5)
    return fade(hear(y, yard(rng, 0.5, 3000, level=0.2), 0.3)[:int(0.75 * SR)], 0.08)


@cue('hit_metal', 6, -18)
def hit_metal(rng):
    base = rng.uniform(420, 760)
    y = ring(rng, 0.8, plate(rng, base, 16, rng.uniform(0.35, 0.6), 1.0, 0.86), 0.01)
    y = y / np.max(np.abs(y)) * 0.75
    snap = hp(white(rng, 0.03), 2500) * decay(0.03 * SR, 0.015, 0.0001)
    put(y, snap / np.max(np.abs(snap)), 0, 0.9)
    put(y, osc(glide(0.07, 330, 140, 50)) * decay(0.07 * SR, 0.05), 0, 0.5)
    return fade(hear(fold(y, 1.4), yard(rng, 0.6, 3500, level=0.2), 0.3)[:int(1.0 * SR)], 0.15)


@cue('hit_dirt', 6, -20)
def hit_dirt(rng):
    y = silence(0.5)
    thud = osc(glide(0.12, 170, 65, 35)) * decay(0.12 * SR, 0.09, 0.001)
    put(y, thud, 0, 1.0)
    splat = sweep(white(rng, 0.14), glide(0.14, 3500, 260, 30), 0.8) * decay(0.14 * SR, 0.10, 0.0006)
    put(y, splat / np.max(np.abs(splat)), 0, 0.9)
    put(y, lp(grains(rng, 0.45, 90, 0.6, 400, 3000), 3500), 0.03, 0.6)
    return fade(outside(rng, y), 0.12)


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


@cue('hit_body', 5, -21)
def hit_body(rng):
    y = silence(0.3)
    thud = osc(glide(0.11, 210, 70, 38)) * decay(0.11 * SR, 0.085, 0.001)
    put(y, fold(thud, 1.6), 0, 1.0)
    slap = sweep(white(rng, 0.07), glide(0.07, 2600, 350, 50), 0.9) * decay(0.07 * SR, 0.045, 0.0004)
    put(y, slap / np.max(np.abs(slap)), 0, 0.75)
    cloth = bp(white(rng, 0.16), 700, 2600) * decay(0.16 * SR, 0.1, 0.012)
    put(y, cloth / np.max(np.abs(cloth)), 0.012, 0.2)
    return fade(outside(rng, y), 0.1)


@cue('hit_armour', 5, -18)
def hit_armour(rng):
    y = ring(rng, 0.4, plate(rng, rng.uniform(780, 1150), 12, 0.16, 1.0, 0.82), 0.02)
    y = y / np.max(np.abs(y)) * 0.6
    crack = hp(white(rng, 0.04), 1500) * decay(0.04 * SR, 0.022, 0.0001)
    put(y, crack / np.max(np.abs(crack)), 0, 0.9)
    put(y, fold(osc(glide(0.1, 240, 80, 40)) * decay(0.1 * SR, 0.08), 1.6), 0, 0.9)
    put(y, grains(rng, 0.3, 22, 0.4, 2000, 8000), 0.03, 0.35)
    return fade(outside(rng, y), 0.12)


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


@cue('hit_wood', 4, -20)
def hit_wood(rng):
    y = ring(rng, 0.3, [(230, 1, 0.07), (410, 0.8, 0.055), (720, 0.6, 0.04), (1230, 0.5, 0.025), (2100, 0.3, 0.015)], 0.07)
    y = y / np.max(np.abs(y)) * 0.8
    split = bp(white(rng, 0.05), 900, 6000) * decay(0.05 * SR, 0.03, 0.0002)
    put(y, split / np.max(np.abs(split)), 0, 0.8)
    put(y, grains(rng, 0.25, 26, 0.4, 900, 4000), 0.02, 0.45)
    return fade(outside(rng, y), 0.1)


# ---- feet and bodies -------------------------------------------------------------------------------------------------------------

def step(rng, heel_hz, heel, scrape, lo, hi, grit, grit_lo, grit_hi, seconds=0.32):
    """Heel, then the roll of the sole, then whatever was under it."""
    y = silence(seconds)
    h = osc(glide(0.07, heel_hz * 1.8, heel_hz, 45)) * decay(0.07 * SR, 0.055, 0.001)
    put(y, h, 0.004, heel)
    tap = bp(white(rng, 0.03), lo, hi) * decay(0.03 * SR, 0.02, 0.0006)
    put(y, tap / np.max(np.abs(tap)), 0.004, scrape)
    roll_at = rng.uniform(0.055, 0.085)
    roll = bp(white(rng, 0.11), lo * 1.1, hi * 0.9) * swell(0.11 * SR, [(0, 0), (0.25, 1), (0.6, 0.4), (1, 0)])
    put(y, roll / np.max(np.abs(roll)), roll_at, scrape * 0.42)
    if grit:
        put(y, grains(rng, 0.2, grit, 0.5, grit_lo, grit_hi, 1.0), 0.01, 0.55)
        put(y, grains(rng, 0.12, grit // 2, 0.4, grit_lo, grit_hi, 1.0), roll_at, 0.5)
    return y


@cue('step_dirt', 8, -24)
def step_dirt(rng):
    return fade(outside(rng, lp(step(rng, 78, 0.8, 0.5, 300, 2200, 46, 700, 4200), 5200), 0.15, 0.3), 0.08)


@cue('step_concrete', 8, -24)
def step_concrete(rng):
    y = step(rng, 105, 0.6, 0.75, 700, 4800, 12, 2500, 7000)
    put(y, ring(rng, 0.05, [(410, 1, 0.03), (860, 0.6, 0.02)], 0.1), 0.004, 0.3)
    return fade(hear(y, yard(rng, 0.35, 3200, 0.014, 4, 0.2), 0.25)[:int(0.45 * SR)], 0.08)


@cue('step_metal', 8, -23)
def step_metal(rng):
    y = step(rng, 120, 0.6, 0.6, 600, 4200, 6, 2500, 7000, 0.45)
    p = ring(rng, 0.45, plate(rng, rng.uniform(170, 215), 12, 0.28, 0.8, 0.8), 0.015)
    put(y, p / np.max(np.abs(p)), 0.004, 0.55)
    return fade(hear(y, room(rng, 0.4, 3500), 0.22)[:int(0.6 * SR)], 0.1)


@cue('crouch_step', 6, -28)
def crouch_step(rng):
    y = silence(0.38)
    press = bp(white(rng, 0.2), 250, 1700) * swell(0.2 * SR, [(0, 0), (0.35, 1), (1, 0)])
    put(y, press / np.max(np.abs(press)), 0.0, 0.7)
    put(y, lp(grains(rng, 0.26, 24, 0.5, 600, 3000, 1.0), 3500), 0.03, 0.7)
    cloth = bp(white(rng, 0.2), 900, 3200) * np.hanning(int(0.2 * SR))
    put(y, cloth / np.max(np.abs(cloth)), 0.12, 0.12)
    return fade(y, 0.06)


@cue('body_fall', 3, -19)
def body_fall(rng):
    y = silence(1.0)
    for at, hz, much in ((0.05, 95, 0.7), (0.30, 62, 1.0), (0.42, 80, 0.5)):
        at *= rng.uniform(0.92, 1.1)
        put(y, fold(osc(glide(0.16, hz * 2, hz, 30)) * decay(0.16 * SR, 0.13, 0.002), 1.6), at, much)
        slap = sweep(white(rng, 0.14), glide(0.14, 2200, 250, 28), 0.8) * decay(0.14 * SR, 0.09, 0.002)
        put(y, slap / np.max(np.abs(slap)), at, much * 0.5)
    for at in (0.31, 0.38, 0.52):                                                           # kit
        put(y, clack(rng, rng.uniform(900, 2000), 0.05, 0.5), at, 0.16)
    put(y, lp(grains(rng, 0.5, 60, 0.5, 500, 3000), 3500), 0.32, 0.5)
    return fade(outside(rng, y), 0.15)


@cue('vault', 3, -23)
def vault(rng):
    y = silence(0.9)
    put(y, step_concrete(rng), 0.0, 0.7)
    cloth = bp(white(rng, 0.4), 500, 2800) * swell(0.4 * SR, [(0, 0), (0.3, 1), (0.6, 0.4), (0.75, 0.8), (1, 0)])
    put(y, cloth / np.max(np.abs(cloth)), 0.12, 0.25)
    put(y, clack(rng, 1400, 0.04, 0.6), 0.22, 0.12)
    put(y, body_land(rng), 0.52, 1.0)
    return fade(y, 0.08)


def body_land(rng):
    y = silence(0.3)
    put(y, fold(osc(glide(0.12, 170, 72, 35)) * decay(0.12 * SR, 0.1, 0.001), 1.5), 0, 0.9)
    put(y, step_dirt(rng), 0.0, 0.8)
    put(y, step_dirt(rng), 0.05, 0.6)
    return y


@cue('cloth', 4, -30)
def cloth(rng):
    y = bp(white(rng, 0.45), 600, 3600) * swell(0.45 * SR, [(0, 0), (0.2, 0.8), (0.4, 0.25), (0.65, 1), (1, 0)])
    y *= 0.7 + 0.3 * lp(white(rng, 0.45), 40) * 10
    put(y, clack(rng, rng.uniform(1500, 2600), 0.03, 0.5), 0.2, 0.4)
    return fade(y, 0.05)


# ---- the place -------------------------------------------------------------------------------------------------------------------

def door(rng, opening):
    n = 1.05
    y = silence(n + 0.2)
    pneu = hp(white(rng, 0.3), 2600) * decay(0.3 * SR, 0.24, 0.006)
    put(y, pneu / np.max(np.abs(pneu)), 0.0 if opening else 0.86, 0.42)
    bend = [(0, 0.55), (0.18, 1), (0.8, 1), (1, 0.5)]
    hz = 118 * swell(0.8 * SR, bend) * (1 if opening else 0.86)
    motor = osc(hz, 'saw') * 0.6 + osc(hz * 2.007, 'saw') * 0.35 + osc(hz * 7.03, 'tri') * 0.16
    motor = lp(motor, 1700) * swell(0.8 * SR, [(0, 0), (0.08, 1), (0.9, 0.8), (1, 0)])
    slide = bp(tilt(rng, 0.8, 2), 180, 1900) * swell(0.8 * SR, [(0, 0), (0.1, 1), (0.9, 0.9), (1, 0)])
    put(y, motor, 0.1, 0.24)
    put(y, slide / np.max(np.abs(slide)), 0.1, 0.42)
    put(y, clack(rng, 420, 0.07, 0.5, 0.2, 3500), 0.06, 0.6)
    end = clack(rng, 240, 0.14, 0.4, 0.3, 3000)
    put(y, end, 0.88, 0.9)
    put(y, fold(osc(glide(0.16, 150, 58, 30)) * decay(0.16 * SR, 0.13), 1.5), 0.88, 0.9)
    return fade(hear(y, room(rng, 0.7, 3200), 0.3), 0.15)


@cue('door_open', 2, -20)
def door_open(rng):
    return door(rng, True)


@cue('door_shut', 2, -20)
def door_shut(rng):
    return door(rng, False)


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


@cue('data_core', 1, -19)
def data_core(rng):
    n = 1.8
    y = silence(n)
    put(y, clack(rng, 520, 0.08, 0.4), 0, 0.6)
    put(y, clack(rng, 760, 0.06, 0.5), 0.22, 0.5)
    down = 0
    for k in (1, 1.498, 2.004, 3.01):
        down = down + osc(glide(1.4, 392 * k, 98 * k, 2.2), 'tri', rng.uniform()) / k
    put(y, lp(down, 2600) * decay(1.4 * SR, 1.3, 0.04), 0.2, 0.3)
    air = hp(white(rng, 0.5), 3500) * decay(0.5 * SR, 0.4, 0.02)
    put(y, air / np.max(np.abs(air)), 0.24, 0.2)
    return fade(hear(y, room(rng, 1.0, 3800), 0.4), 0.3)


# ---- the interface and stings: stereo, dry-ish, and soft at the edges --------------------------------------------------------------

def wide(left, right=None):
    right = left if right is None else right
    n = max(len(left), len(right))
    return np.stack([np.pad(left, (0, n - len(left))), np.pad(right, (0, n - len(right)))], 1)


def hall(rng, y, seconds=1.6, dark=3500, wet=0.4):
    a, b = yard(rng, seconds, dark, 0.02, 3, 0.8), yard(rng, seconds, dark, 0.026, 3, 0.8)
    if y.ndim == 1:
        y = wide(y)
    n = len(y) + len(a)
    out = np.zeros((n, 2))
    out[:len(y)] = y
    out[:, 0] += wet * np.pad(signal.fftconvolve(y[:, 0], a), (0, 1))[:n]
    out[:, 1] += wet * np.pad(signal.fftconvolve(y[:, 1], b), (0, 1))[:n]
    return out


def fade2(y, out=0.05):
    y = y.copy()
    n = int(out * SR)
    y[-n:] *= (np.cos(np.linspace(0, np.pi / 2, n)) ** 2)[:, None]
    return y


def bell(rng, hz, seconds, soft=1.0):
    """Something between glass and wood, struck gently."""
    return ring(rng, seconds, [(hz, 1, seconds * 0.9), (hz * 2.0, 0.35 * soft, seconds * 0.5), (hz * 2.76, 0.22 * soft, seconds * 0.3),
                               (hz * 5.4, 0.12 * soft, seconds * 0.12)], 0.001)


def knock(rng, hz, seconds=0.06):
    y = ring(rng, seconds, [(hz, 1, seconds * 0.7), (hz * 1.62, 0.5, seconds * 0.45), (hz * 2.71, 0.3, seconds * 0.25)], 0.004)
    c = bp(white(rng, seconds), 1500, 7000) * decay(seconds * SR, 0.012, 0.0003)
    return y / np.max(np.abs(y)) + 0.35 * c / np.max(np.abs(c))


@cue('hover', 3, -26, quality=3)
def hover(rng):
    return fade2(wide(knock(rng, 1500, 0.035)), 0.01)


@cue('select', 2, -22, quality=3)
def select(rng):
    y = silence(0.22)
    put(y, knock(rng, 640), 0)
    put(y, bell(rng, 1280, 0.18, 0.6), 0.012, 0.3)
    return fade2(hall(rng, y, 0.4, 4000, 0.15)[:int(0.4 * SR)], 0.1)


@cue('confirm', 2, -20, quality=3)
def confirm(rng):
    y = silence(0.4)
    put(y, knock(rng, 420, 0.07), 0, 0.9)
    put(y, bell(rng, 587.3, 0.3, 0.7), 0.008, 0.35)
    put(y, bell(rng, 880.0, 0.32, 0.7), 0.062, 0.4)
    return fade2(hall(rng, y, 0.7, 3500, 0.25)[:int(0.8 * SR)], 0.2)


@cue('refuse', 2, -21, quality=3)
def refuse(rng):
    y = silence(0.3)
    for at in (0, 0.09):
        put(y, lp(knock(rng, 175, 0.08), 1400), at, 1.0)
        put(y, lp(osc(np.full(int(0.07 * SR), 138.0), 'saw') * decay(0.07 * SR, 0.07, 0.002), 900), at, 0.3)
    return fade2(hall(rng, y, 0.3, 2500, 0.12)[:int(0.45 * SR)], 0.1)


def breath(rng, seconds, lo, hi, peak):
    n = int(seconds * SR)
    hz = np.geomspace(lo, hi, n)
    e = swell(n, [(0, 0), (peak, 1), (1, 0)]) ** 2
    pair = [sweep(tilt(rng, seconds, 3), hz, 1.6, 'band') * e for _ in range(2)]
    m = max(np.max(np.abs(p)) for p in pair)
    return wide(pair[0] / m, pair[1] / m)


def chord(rng, notes, seconds, bright=1400, attack=0.06, shape='saw'):
    """A soft held chord: several players on each note, a little apart, opening and closing."""
    n = int(seconds * SR)
    out = np.zeros((n, 2))
    for hz in notes:
        for side in (0, 1):
            for _ in range(3):
                d = hz * 2 ** (rng.normal() * 5 / 1200)
                v = osc(d * (1 + 0.0016 * np.sin(2 * np.pi * rng.uniform(4, 5.5) * t(seconds) + rng.uniform(0, 6))), shape, rng.uniform())
                out[:, side] += v / len(notes) ** 0.6
    e = swell(n, [(0, 0), (min(attack / seconds, 0.9), 1), (0.55, 0.75), (1, 0)])
    for side in (0, 1):
        out[:, side] = sweep(out[:, side], bright * (0.35 + 0.65 * e), 0.7) * e
    return out / np.max(np.abs(out))


def put2(track, x, at, gain=1.0):
    if x.ndim == 1:
        x = wide(x)
    i = int(at * SR)
    n = min(len(x), len(track) - i)
    if n > 0:
        track[i:i + n] += x[:n] * gain
    return track


@cue('end_turn', 1, -21, quality=4)
def end_turn(rng):
    y = np.zeros((int(0.9 * SR), 2))
    put2(y, breath(rng, 0.55, 2600, 350, 0.25), 0, 0.5)
    put2(y, knock(rng, 300, 0.09), 0.0, 0.7)
    put2(y, bell(rng, 293.7, 0.7, 0.4), 0.16, 0.5)
    return fade2(hall(rng, y, 1.0, 2500, 0.3)[:int(1.4 * SR)], 0.5)


@cue('your_turn', 1, -19, quality=4)
def your_turn(rng):
    y = np.zeros((int(1.5 * SR), 2))
    put2(y, breath(rng, 0.5, 400, 3200, 0.85), 0, 0.3)
    put2(y, chord(rng, (146.8, 220.0, 293.7), 1.3, 1900, 0.32), 0.05, 0.5)
    put2(y, bell(rng, 587.3, 0.9, 0.6), 0.42, 0.42)
    put2(y, bell(rng, 880.0, 0.9, 0.6), 0.55, 0.34)
    return fade2(hall(rng, y, 1.4, 3500, 0.35)[:int(2.2 * SR)], 0.8)


@cue('their_turn', 1, -20, quality=4)
def their_turn(rng):
    y = np.zeros((int(1.4 * SR), 2))
    low = fold(osc(glide(0.6, 120, 49, 14)) * decay(0.6 * SR, 0.55, 0.003), 1.6)
    put2(y, low, 0.02, 0.8)
    put2(y, chord(rng, (73.4, 77.8, 110.0), 1.3, 700, 0.10), 0.0, 0.55)
    put2(y, breath(rng, 0.5, 1500, 260, 0.2), 0, 0.3)
    return fade2(hall(rng, y, 1.3, 1800, 0.35)[:int(2.0 * SR)], 0.8)


@cue('noticed', 2, -15, quality=5)
def noticed(rng):
    """They have seen somebody. A drawn breath, a cluster that will not resolve, and the floor going."""
    y = np.zeros((int(2.2 * SR), 2))
    draw = breath(rng, 0.42, 500, 5200, 0.96)
    put2(y, draw, 0, 0.45)
    hit = 0.40
    put2(y, fold(osc(glide(0.9, 165, 41, 12)) * decay(0.9 * SR, 0.8, 0.001), 2.0), hit, 1.0)
    put2(y, hp(white(rng, 0.05), 1500) * decay(0.05 * SR, 0.03, 0.0003), hit, 0.16)
    put2(y, chord(rng, (293.7, 311.1, 440.0, 466.2), 1.7, 3000, 0.015), hit, 0.62)
    put2(y, chord(rng, (73.4, 103.8), 1.7, 900, 0.02), hit, 0.5)
    put2(y, ring(rng, 1.2, plate(rng, 520, 14, 0.9, 0.9, 0.85), 0.01) * 0.25, hit, 0.6)
    return fade2(hall(rng, y, 1.8, 3000, 0.4)[:int(3.0 * SR)], 1.0)


@cue('reaction', 2, -17, quality=5)
def reaction(rng):
    """Time stops for a choice: everything is sucked down, two heartbeats, a held high edge."""
    y = np.zeros((int(1.9 * SR), 2))
    put2(y, breath(rng, 0.35, 6000, 220, 0.12), 0, 0.7)
    suck = osc(glide(0.4, 520, 70, 9), 'tri') * decay(0.4 * SR, 0.38, 0.004)
    put2(y, suck, 0, 0.45)
    for at, g in ((0.42, 1.0), (0.62, 0.7)):
        put2(y, fold(osc(glide(0.2, 105, 46, 28)) * decay(0.2 * SR, 0.18, 0.002), 1.7), at, g)
    edge = wide(bell(rng, 1174.7, 1.4, 0.5), bell(rng, 1180.5, 1.4, 0.5))
    put2(y, edge, 0.34, 0.26)
    return fade2(hall(rng, y, 1.4, 3800, 0.35)[:int(2.4 * SR)], 0.9)


@cue('objective', 1, -18, quality=5)
def objective(rng):
    y = np.zeros((int(2.6 * SR), 2))
    put2(y, chord(rng, (146.8, 220.0, 293.7, 370.0), 2.4, 2200, 0.25), 0, 0.5)
    for i, hz in enumerate((587.3, 740.0, 880.0)):
        put2(y, bell(rng, hz, 1.3, 0.7), 0.10 + i * 0.13, 0.36)
    put2(y, osc(np.full(int(1.2 * SR), 73.4)) * decay(1.2 * SR, 1.1, 0.02), 0.05, 0.4)
    return fade2(hall(rng, y, 1.8, 3800, 0.4)[:int(3.6 * SR)], 1.4)


@cue('victory', 1, -16, quality=5)
def victory(rng):
    y = np.zeros((int(7.5 * SR), 2))
    plan = ((0.0, (73.4, 146.8, 220.0, 293.7), 2.3), (1.9, (98.0, 146.8, 246.9, 293.7), 2.3), (3.7, (73.4, 146.8, 220.0, 293.7, 370.0, 440.0), 3.8))
    for at, notes, d in plan:
        put2(y, chord(rng, notes, d, 2300, 0.18), at, 0.55)
        put2(y, fold(osc(glide(0.7, 130, 55, 16)) * decay(0.7 * SR, 0.6, 0.002), 1.7), at, 0.5)
        drum = lp(white(rng, 0.4), 900) * decay(0.4 * SR, 0.3, 0.002)
        put2(y, drum / np.max(np.abs(drum)), at, 0.16)
    for i, hz in enumerate((440.0, 587.3, 740.0, 880.0)):
        put2(y, bell(rng, hz, 2.0, 0.7), 3.8 + i * 0.16, 0.24)
    return fade2(hall(rng, y, 2.4, 3600, 0.4)[:int(9.0 * SR)], 2.5)


@cue('defeat', 1, -17, quality=5)
def defeat(rng):
    y = np.zeros((int(7.0 * SR), 2))
    for at, notes, d in ((0.0, (73.4, 146.8, 174.6, 220.0), 2.6), (2.2, (58.3, 116.5, 174.6, 233.1), 2.6), (4.2, (55.0, 110.0, 164.8, 174.6), 2.8)):
        put2(y, chord(rng, notes, d, 1100, 0.35), at, 0.55)
        put2(y, osc(glide(1.4, 80, 36, 6)) * decay(1.4 * SR, 1.3, 0.01), at, 0.45)
    put2(y, bell(rng, 349.2, 2.4, 0.4), 0.3, 0.2)
    put2(y, bell(rng, 329.6, 2.6, 0.4), 4.3, 0.2)
    return fade2(hall(rng, y, 2.8, 2200, 0.5)[:int(8.6 * SR)], 2.5)
