"""
Makes every sound of the game into game/assets/sound, and a table and pictures to judge them by.

    <venv>/python.exe -I tools/sound/make.py [names...] [--sheet folder]

Needs numpy, scipy, numba and matplotlib (the venv under art/characters/sgt_morgan/assets/ai has them) and ffmpeg for the ogg files.
The same script always makes the same files. What film.py cuts is called local/name and stays out of git.
"""
import os
import subprocess
import sys
import tempfile
import zlib
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import numpy as np
from scipy.io import wavfile

from synth import SR, hp, level, loudness, true_peak
from cues import CUES
import place, recorded, quiet, ears  # noqa: F401: they put themselves on the list, the recorded over the made
from film import LOCAL, LOCAL_LOOPS
from loops import LOOPS

OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'game', 'assets', 'sound'))


def encode(x, path, quality):
    with tempfile.TemporaryDirectory() as d:
        wav = os.path.join(d, 'x.wav')
        wavfile.write(wav, SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', wav, '-c:a', 'libvorbis', '-q:a', str(quality), '-map_metadata', '-1',
                        '-fflags', '+bitexact', '-flags:a', '+bitexact', '-serial_offset', '1', path], check=True)


def clean(x):
    """No hum below hearing and no step at either end."""
    return np.stack([hp(c, 24) for c in x.T], 1) if x.ndim == 2 else hp(x, 24)


def main():
    args = sys.argv[1:]
    sheet = None
    if '--sheet' in args:
        i = args.index('--sheet')
        sheet = args[i + 1]
        del args[i:i + 2]
    os.makedirs(os.path.join(OUT, 'local'), exist_ok=True)

    rows, jobs = [], []
    here = [(name, name, OUT, c) for name, c in CUES.items()] + [(f'local/{name}', name, os.path.join(OUT, 'local'), c) for name, c in LOCAL.items()]
    for known, name, folder, (make, takes, lufs, quality) in here:
        if args and known not in args:
            continue
        for take in range(takes):
            rng = np.random.default_rng(zlib.crc32(f'{known}{take}'.encode()))
            x = level(clean(make(rng)), lufs, True)
            file = f'{name}_{take + 1}.ogg' if takes > 1 else f'{name}.ogg'
            jobs.append((x, os.path.join(folder, file), quality))
            rows.append((os.path.relpath(os.path.join(folder, file), OUT).replace('\\', '/'), x, loudness(x, True)))
    for name, (make, lufs, quality) in list(LOOPS.items()) + [(f'local/{name}', c) for name, c in LOCAL_LOOPS.items()]:
        if args and name not in args:
            continue
        x = level(make(np.random.default_rng(zlib.crc32(name.encode()))), lufs, False)
        # Where the end meets the start should be no rougher than anywhere else.
        m = x if x.ndim == 1 else x.mean(1)
        seam, usual = abs((m[0] - m[-1])), np.percentile(np.abs(np.diff(m)), 99.9)
        if seam > usual * 1.5:
            print(f'!! {name} does not close: {seam:.4f} against {usual:.4f}')
        jobs.append((x, os.path.join(OUT, f'{name}.ogg'), quality))
        rows.append((f'{name}.ogg', x, loudness(x)))

    with ThreadPoolExecutor(3) as pool:
        list(pool.map(lambda j: encode(*j), jobs))

    total = 0
    for file, x, l in rows:
        size = os.path.getsize(os.path.join(OUT, file))
        total += size
        m = x if x.ndim == 1 else x.mean(1)
        s = np.abs(np.fft.rfft(m)) ** 2
        f = np.fft.rfftfreq(len(m), 1 / SR)
        bands = [np.sum(s[(f >= a) & (f < b)]) for a, b in ((20, 120), (120, 500), (500, 2000), (2000, 6000), (6000, 20000))]
        share = ' '.join(f'{100 * b / sum(bands):3.0f}' for b in bands)
        print(f'{file:28s} {len(x) / SR:6.2f}s  {l:6.1f} LUFS  peak {20 * np.log10(true_peak(x)):5.1f} dB  bands% {share}  {size / 1024:6.1f} KB')
    print(f'{len(rows)} files, {total / 1e6:.2f} MB')
    if sheet:
        pictures(rows, sheet)


def pictures(rows, folder):
    import matplotlib
    matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    first = [r for r in rows if not r[0][:-4].split('_')[-1].isdigit() or r[0].endswith('_1.ogg')]
    os.makedirs(folder, exist_ok=True)
    for page in range(0, len(first), 20):
        fig, axes = plt.subplots(4, 5, figsize=(24, 15))
        for ax in axes.flat:
            ax.axis('off')
        for ax, (file, x, l) in zip(axes.flat, first[page:page + 20]):
            m = x if x.ndim == 1 else x.mean(1)
            m = m[:int(SR * 12)]
            ax.axis('on')
            ax.specgram(np.pad(m, (256, 512)) + 1e-9, NFFT=1024, noverlap=896 if len(m) < SR * 3 else 512, Fs=SR, cmap='magma', vmin=-130, vmax=-35)
            ax.set_yscale('symlog', linthresh=200)
            ax.set_ylim(30, 18000)
            ax.set_title(f'{file}  {l:.0f}', fontsize=11)
            w = ax.twinx()
            w.plot(np.arange(len(m)) / SR, m, color='cyan', lw=0.4, alpha=0.7)
            w.set_ylim(-1, 5)
            w.axis('off')
        fig.tight_layout()
        fig.savefig(os.path.join(folder, f'sound_{page // 20 + 1}.png'), dpi=60)
        plt.close(fig)


if __name__ == '__main__':
    main()
