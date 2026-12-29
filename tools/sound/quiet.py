"""
What is done so that nobody hears it, and how a man comes down: a knife, a silenced pistol, gas and what it does, and a fall in its parts. All of it put together
out of the same recordings as the rest.
"""
from recorded import *


def breath_of(rng, x, dark=5200):
    """The same throat with no voice in it: the shape of the sound stays, what sang in it is replaced by air."""
    n, hop = 512, 128
    _, _, s = signal.stft(x, SR, nperseg=n, noverlap=n - hop)
    log = np.log(np.abs(s) + 1e-7)
    c = np.fft.irfft(log, axis=0)
    c[36:-35] = 0                                                                           # the throat, without the strings
    shape = np.exp(np.fft.rfft(c, axis=0).real)
    _, _, air = signal.stft(rng.standard_normal(len(x)), SR, nperseg=n, noverlap=n - hop)
    _, y = signal.istft(air[:, :shape.shape[1]] / (np.abs(air[:, :shape.shape[1]]).mean() + 1e-9) * shape, SR, nperseg=n, noverlap=n - hop)
    return unit(lp(y[:len(x)], dark))


def effort(rng, i, rate, dark=900):
    """Through closed teeth, or a hand."""
    x = groan(*CRIES[i % len(CRIES)], rate)
    return unit(lp(unit(x), dark, 3) + 0.25 * breath_of(rng, x, 2600))


# ---- the pistol --------------------------------------------------------------------------------------------------------------------------------

@takes('quiet_pistol', 8, -20, 5)
def quiet_pistol(rng, i):
    """What a can leaves of a nine millimetre: a dull clap, the gas let out slowly behind it, and the slide, which used to be lost in it."""
    f, t = PISTOLS[i % len(PISTOLS)]
    x = mono(cut(GUNS + f, t, 0.16))
    s = np.arange(len(x)) / SR
    clap = lp(hp(x, 110), 750, 2) * np.exp(-s / 0.016)
    gas = bp(x, 1300, 5200) * np.exp(-np.maximum(s - 0.006, 0) / 0.030) * np.clip(s / 0.004, 0.05, 1)
    y = silence(0.24)
    put(y, unit(clap), 0, 1.0)
    put(y, unit(gas), 0.002, 0.42)
    at, seconds = HOME_BOLT[i % 3]
    put(y, pitch(handled(at, 0.05, 500), 1.7), 0.018, 0.12)
    put(y, pitch(handled(at, 0.10, 400), rng.uniform(1.25, 1.4)), 0.052 * rng.uniform(0.95, 1.05), 0.19)
    return fade(lp(y, 6500), 0.08)


# ---- the knife --------------------------------------------------------------------------------------------------------------------------------

@takes('knife', 5, -24)
def knife(rng, i):
    """Over at once: a sleeve, a hand over a mouth, and somebody leaning on somebody."""
    y = silence(1.0)
    at, seconds = MOVES[(3, 1, 2, 3, 0)[i]]
    rush = hp(mono(read(free(JACKET)))[int(at * SR):int((at + seconds) * SR)], 150, 3)
    put(y, unit(fade(pitch(rush, rng.uniform(1.0, 1.2)), 0.1, 0.02)), 0, 0.9)
    late = 0.20 if i != 1 else 0.30
    put(y, heavy(rng, 0.9), late, 0.45)
    put(y, hard(rng), late + 0.01, 0.18)
    put(y, effort(rng, (9, 1, 6, 11, 8)[i], rng.uniform(0.80, 0.9), 700)[:int(0.32 * SR)], late + 0.03, 0.32)
    put(y, cloth(rng, 0.45), late + 0.2, 0.4)
    return fade(y, 0.25)


@takes('struggle', 5, -22)
def struggle(rng, i):
    """He was awake to it. Cloth, boots looking for hold, two men breathing hard, and no word."""
    n = 2.1
    y = silence(n)
    at = 0.0
    while at < n - 0.5:
        put(y, cloth(rng, rng.uniform(0.25, 0.5)), at, rng.uniform(0.5, 1.0))
        at += rng.uniform(0.14, 0.30)
    for at in np.sort(rng.uniform(0.1, n - 0.5, 5)):
        put(y, lp(grit(rng, rng.uniform(0.15, 0.35), rng.uniform(0.75, 1.0)), 5000), at, rng.uniform(0.2, 0.45))
        put(y, heavy(rng, rng.uniform(0.8, 1.2)), at + 0.02, rng.uniform(0.15, 0.4))
    for at in rng.uniform(0.05, n - 0.5, 4):
        put(y, hard(rng), at, rng.uniform(0.15, 0.35))
    for k, at in enumerate((rng.uniform(0.08, 0.2), rng.uniform(0.75, 0.95), rng.uniform(1.35, 1.5))):
        x = effort(rng, i * 3 + k, (0.95, 0.80)[k % 2] * rng.uniform(0.95, 1.05), (1100, 650)[k % 2])
        put(y, x, at, (0.45, 0.5, 0.35)[k])
    return fade(y, 0.35, 0.02)


@takes('laid_down', 5, -25)
def laid_down(rng, i):
    """Held under the arms and let down: he drags a little, and there is no thud, only weight arriving."""
    y = silence(1.7)
    put(y, cloth(rng, 0.9) , 0.0, 0.8)
    put(y, lp(grit(rng, 0.5, 0.7), 3000), 0.25, 0.25)
    soft = lp(heavy(rng, 0.36), 260, 3)
    put(y, unit(soft * swell(len(soft), [(0, 0), (0.25, 1), (1, 0)])), 0.70, 0.7)
    put(y, cloth(rng, 0.5), 0.72, 0.6)
    put(y, hard(rng), rng.uniform(0.80, 0.90), 0.14)
    put(y, lp(heavy(rng, 0.8), 500), rng.uniform(1.02, 1.12), 0.25)                          # an arm
    put(y, cloth(rng, 0.4), 1.15, 0.25)
    return fade(y, 0.4, 0.05)


# ---- gas -------------------------------------------------------------------------------------------------------------------------------------

def canister(rng, i, seconds, bright, bang=1.0):
    """
    A cap going, dull; the can jumping on the ground with it; and then what is in it coming out. That last is made, for nobody recorded one: air through a hole is noise,
    loudest at first and sinking as the pressure does, with the can's own hollow in it.
    """
    f, t = SHOTGUN[(i * 2 + 1) % len(SHOTGUN)]
    pop = lp(pitch(fade(hp(mono(cut(GUNS + f, t, 0.10)), 60), 0.06), rng.uniform(0.72, 0.85)), 900)
    y = silence(seconds)
    n = int(seconds * SR)
    out = sweep(white(rng, seconds + 0.01)[:n], glide(seconds, 8200 * bright, 2600 * bright, 0.9), 0.7)
    out = hp(out, 700) + 0.5 * signal.lfilter(*signal.iirpeak(1150 * rng.uniform(0.9, 1.1), 6, SR), out)
    out *= swell(n, [(0, 0), (0.02, 1), (0.25, 0.62), (0.7, 0.25), (1, 0)]) * (1 + 0.25 * np.clip(lp(white(rng, seconds + 0.01)[:n], 9) * 25, -1, 1))
    put(y, unit(out), 0.015, 0.30)
    put(y, unit(pop), 0, bang)
    can = hp(mono(read(free(70877))), 600)
    for at, much in ((0.05, 0.16), (rng.uniform(0.28, 0.36), 0.14), (rng.uniform(0.5, 0.6), 0.09), (rng.uniform(0.68, 0.76), 0.05)):
        put(y, unit(pitch(can * decay(len(can), 0.18), rng.uniform(0.42, 0.52))), at, much)
        put(y, heavy(rng, 1.3), at, much)
    return fade(y, 0.5)


@takes('gas_pop', 4, -22)
def gas_pop(rng, i):
    """No bang: a ring pulled off, the can on the floor, and a hiss that has little to do and all the time for it."""
    return canister(rng, i, 5.0, 1.0, 0.10)


@takes('smoke_pop', 3, -24)
def smoke_pop(rng, i):
    """The same can with thicker stuff in it."""
    return canister(rng, i + 1, 3.2, 0.62)


@takes('cough', 12, -20)
def cough(rng, i):
    """
    Four men who cannot stop. A cough is the front of a cry with the voice taken out of it: shut, burst open, and closed again; two or three on one breath, each weaker,
    and between two bouts the air going in with a rasp.
    """
    man = i % 4
    rate = (1.0, 0.88, 1.08, 0.94)[man]
    mine = ((9, 10, 11), (1, 6, 8), (0, 2, 4), (3, 5, 7))[man]
    y = silence(2.6)
    at, bouts = 0.0, 1 + (i // 4) % 2
    for bout in range(bouts):
        for k in range(int(rng.integers(2, 4))):
            number, a, b = CRIES[mine[int(rng.integers(3))]]
            x = groan(number, a, min(b, 0.42), rate * (1.12 - 0.05 * k) * rng.uniform(0.97, 1.03))
            s = np.arange(len(x)) / SR
            burst = breath_of(rng, x, 6500) * np.exp(-s / 0.055)
            voiced = unit(bp(x, 220, 2600)) * np.exp(-np.maximum(s - 0.05, 0) / 0.07) * np.clip(s / 0.03, 0, 1)
            one = unit(hp(burst, 320)) + 0.55 * voiced
            put(y, fade(unit(one), 0.12, 0.002), at, 0.9 ** k * rng.uniform(0.8, 1.0) * (1 - 0.2 * bout))
            at += rng.uniform(0.24, 0.36)
        if bout + 1 < bouts:
            number, a, b = CRIES[mine[0]]
            x = breath_of(rng, groan(number, a, b, 0.8), 4200)[::-1]
            put(y, unit(bp(x, 700, 3800)) * np.hanning(len(x)), at - 0.05, 0.22)
            at += 0.42
    return fade(y[:int(min(2.6, at + 0.35) * SR)], 0.15)


# ---- a man coming down, in parts ------------------------------------------------------------------------------------------------------------------
# What of him lands is one file and what it lands on another, so that a body that falls by itself can call for each part as it arrives.

@takes('land_knees', 7, -22)
def land_knees(rng, i):
    """Two caps of something hard, never quite together."""
    y = silence(0.4)
    for at, much in ((0.0, 1.0), (rng.uniform(0.03, 0.08), rng.uniform(0.5, 0.8))):
        put(y, heavy(rng, 0.95), at, 0.7 * much)
        put(y, hard(rng), at, 0.6 * much)
    put(y, cloth(rng, 0.3), 0, 0.08)
    return fade(y, 0.1)


@takes('land_trunk', 9, -19)
def land_trunk(rng, i):
    """Back, shoulder or chest: most of him, in a plate carrier."""
    y = silence(0.8)
    put(y, heavy(rng, rng.uniform(0.38, 0.46)), 0, 1.0)
    put(y, heavy(rng, rng.uniform(0.6, 0.75)), rng.uniform(0.012, 0.035), 0.5)
    slap = hp(mono(read(free(JACKET)))[int(17.545 * SR):int(17.80 * SR)], 140, 3)
    put(y, unit(fade(pitch(slap, rng.uniform(0.75, 0.95)), 0.1)), 0, 0.35)
    put(y, hard(rng), 0.004, 0.45)
    put(y, hard(rng), rng.uniform(0.05, 0.11), 0.2)
    put(y, cloth(rng, 0.5), 0.02, 0.07)
    return fade(y, 0.2)


@takes('land_limb', 8, -24)
def land_limb(rng, i):
    """An arm or a leg: it slaps, and lies."""
    y = silence(0.4)
    slap = hp(mono(read(free(JACKET)))[int(17.545 * SR):int(17.75 * SR)], 180, 3)
    put(y, unit(fade(pitch(slap, rng.uniform(0.9, 1.2)), 0.08)), 0, 0.8)
    put(y, heavy(rng, rng.uniform(1.0, 1.3)), 0, 0.55)
    if i % 2:
        put(y, hard(rng), 0, 0.35)
    return fade(y, 0.12)


@takes('land_gun', 8, -21)
def land_gun(rng, i):
    """The rifle: its whole length, one end and then the other, and what is loose in it."""
    y = silence(0.8)
    at = 0.0
    for k in range(3):
        a, seconds = pick(rng, HOME_BOLT + [(6.94, 0.22), (11.09, 0.25), (9.18, 0.2)])
        put(y, lp(pitch(handled(a, min(seconds, 0.22)), rng.uniform(0.62, 0.78)), 5000), at, (1.0, 0.7, 0.3)[k])
        put(y, heavy(rng, 1.4), at, (0.5, 0.35, 0.1)[k])
        at += rng.uniform(0.07, 0.13) * (1 - 0.2 * k)
    put(y, handled(*pick(rng, CLICKS)), rng.uniform(0.02, 0.2), 0.2)
    return fade(y, 0.25)


@takes('under_earth', 9, -25)
def under_earth(rng, i):
    y = silence(0.7)
    put(y, lp(pitch(piece(GRAVEL[(i * 5 + 2) % len(GRAVEL)]), rng.uniform(0.6, 0.8)), 4200)[:int(0.6 * SR)], 0, 0.8)
    put(y, lp(pitch(thrown(i, 0.6, 250), rng.uniform(0.55, 0.75)), 3500), 0, 0.5)
    put(y, rubble(rng, 0.6, 8, 900), 0.06, 0.2)
    return fade(y, 0.25)


@takes('under_concrete', 7, -24)
def under_concrete(rng, i):
    """Hard ground gives nothing back but the edge of what lands on it, and the sand between."""
    y = silence(0.45)
    put(y, pitch(piece('steps/out/stone01.ogg', 60), rng.uniform(0.6, 0.85)), 0, 0.9)
    put(y, unit(lp(pitch(piece(TAPS[(i * 3) % len(TAPS)], 60), rng.uniform(0.6, 0.75)), 2400)), 0, 0.6)
    put(y, grit(rng, 0.25, 1.1), 0.02, 0.30)
    return fade(y, 0.15)


@takes('under_steel', 7, -21)
def under_steel(rng, i):
    """A deck or a stair taking all of a man at once: it booms, and what is bolted to it rattles."""
    y = silence(1.1)
    put(y, unit(hp(lp(pitch(leaf(BIG_DOOR, (6.66, 20.46)[i % 2], 0.7, 45, 12), rng.uniform(1.1, 1.6)), 1800), 110)), 0, 0.6)
    put(y, pitch(piece(TAPS[(i * 2 + 1) % len(TAPS)], 60), rng.uniform(0.5, 0.62)), 0, 0.9)
    put(y, step_plate(rng), 0.002, 0.45)
    for _ in range(3):
        put(y, clank(rng, rng.uniform(0.9, 1.4), None, 0.06), rng.uniform(0.04, 0.3), rng.uniform(0.05, 0.16))
    return fade(y, 0.4)


# ---- who sees us and what he does about it -----------------------------------------------------------------------------------------------------------

@takes('gasp', 5, -26)
def gasp(rng, i):
    """Air drawn in and kept. What follows it is nothing."""
    number, a, b = CRIES[(9, 1, 6, 10, 3)[i]]
    x = breath_of(rng, groan(number, a, b, rng.uniform(0.95, 1.1)), 5600)[::-1]
    y = unit(bp(x, 600, 5200)) * swell(len(x), [(0, 0.05), (0.55, 0.6), (0.85, 1), (1, 0)])
    return fade(np.concatenate([y, silence(0.05)]), 0.05, 0.03)


def handset(rng, i):
    """Off the belt: cloth, a clip, and the button."""
    y = silence(0.62)
    put(y, cloth(rng, 0.4), 0, 0.30)
    put(y, handled(*CLICKS[i % 3], 600), 0.10, 0.35)
    put(y, fade(unit(span(free(SQUELCH), 0.015, 0.33, 260)), 0.05, 0.002), 0.34, 0.5)
    return y


def word(i, seconds, rate, whose='theirs'):
    all_ = said(whose)
    return pitch(all_[i % len(all_)], rate)[:int(seconds * SR)]


@takes('call_begun', 6, -24, 3)
def call_begun(rng, i):
    """The set comes off his belt, squelches, and he has begun a word."""
    talk = word(i * 3 + 1, rng.uniform(0.34, 0.5), (0.92, 0.84, 1.0)[i % 3])
    return np.concatenate([handset(rng, i), 0.8 * unit(on_the_set(rng, talk, 380, 2900, 1.5, 1.6)) * 0.35])


@takes('call_cut', 5, -24, 3)
def call_cut(rng, i):
    """The same voice, and it stops where no word ends. The button is still down: the channel lies open for a moment, and then it is not."""
    talk = word(i * 3 + 1, 0.9, (0.92, 0.84, 1.0)[i % 3])[int(0.3 * SR):int((0.52 + 0.05 * i) * SR)]
    talk = talk / (np.sqrt(lp(talk ** 2, 9).clip(0)) + 1.6 * np.std(talk))
    talk = unit(bp(fold(bp(talk, 380, 2900, 4), 1.5), 380, 2900, 3))
    talk[-int(0.004 * SR):] *= np.linspace(1, 0, int(0.004 * SR))
    open_ = unit(bp(white(rng, 0.75), 500, 3000, 3)) * swell(int(0.75 * SR), [(0, 0.8), (0.2, 1), (1, 0.9)])
    y = np.concatenate([talk, 0.16 * open_[:int(rng.uniform(0.45, 0.7) * SR)], silence(0.1)])
    put(y, unit(span(free(SQUELCH), 0.25, 0.32, 260)), len(y) / SR - 0.11, 0.45)
    return fade(y, 0.02, 0.004)


@takes('lever', 3, -24)
def lever(rng, i):
    """The alarm's handle let go before it was down: its spring takes it back."""
    y = silence(0.5)
    put(y, clank(rng, 1.25, i, 0.08), 0, 1.0)
    put(y, clank(rng, 1.5, i + 2, 0.05), rng.uniform(0.05, 0.07), 0.4)
    put(y, lp(heavy(rng, 1.6), 900), 0, 0.3)
    return fade(y, 0.2)


@takes('holster', 6, -28)
def holster(rng, i):
    """A press stud, and cloth that something is drawn out of or pushed into."""
    y = silence(0.75)
    stud = lp(handled(*CLICKS[i % 3], 900), 6000)
    put(y, unit(pitch(stud, rng.uniform(1.3, 1.5))[:int(0.05 * SR)]), 0.02, 0.8)
    put(y, cloth(rng, 0.42), 0.08, 0.7)
    put(y, lp(handled(*pick(rng, TOUCHES)), 3800), rng.uniform(0.36, 0.44), 0.4)
    return fade(y, 0.2)


def round_of(rng, i, who):
    """Voices one after the other on one channel: (which, how long, how fast, how loud, the pause after it)."""
    out = []
    for k, seconds, rate, loud, wait in who:
        out += [loud * unit(on_the_set(rng, lp(word(k, seconds, rate), 2400), 380, 2500, 1.2, 1.9)), silence(wait * rng.uniform(0.85, 1.15))]
    return np.concatenate(out)


@takes('roll_call', 4, -26, 3)
def roll_call(rng, i):
    """The officer goes through his men, and has done it a hundred times: a name, a word back, a name, a word back."""
    his, (one, two) = 0.80, ((0.98, 0.88), (0.9, 1.04), (1.02, 0.86), (0.88, 0.96))[i]
    return round_of(rng, i, [(i * 4, 0.62, his, 0.8, 0.5), (i * 4 + 5, 0.24, one, 0.55, 0.9), (i * 4 + 2, 0.55, his, 0.8, 0.6), (i * 4 + 7, 0.26, two, 0.5, 0.2)])


@takes('roll_call_missed', 3, -26, 3)
def roll_call_missed(rng, i):
    """One answers. The next is called, and called again, and the channel stays empty."""
    his = 0.80
    return round_of(rng, i, [(i * 4 + 1, 0.6, his, 0.75, 0.5), (i * 4 + 6, 0.24, 0.95, 0.5, 0.8), (i * 4 + 3, 0.5, his, 0.8, 1.7), (i * 4 + 3, 0.5, his * 1.03, 1.0, 1.4)])


@takes('go_and_see', 3, -25, 3)
def go_and_see(rng, i):
    return round_of(rng, i, [(i * 4 + 2, 1.15, 0.82, 0.9, 0.4), (i * 4 + 5, 0.22, 0.98, 0.55, 0.1)])
