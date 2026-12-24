"""Check a finished film as a file: black frames, doubled frames, jumps, how it starts and ends, and whether a phone will take it.

  "$SGT_PYIMG" -I scripts/anim/check_film.py renders/standing/morgan_standing.mp4

Give it the raw .avi (film.sh with KEEP=1) to look for doubled frames.
"""
import json
import os
import subprocess
import sys

import numpy as np

film = sys.argv[1]
info = json.loads(subprocess.run(["ffprobe", "-v", "error", "-show_streams", "-show_format", "-of", "json", film], capture_output=True, text=True).stdout)
v = info["streams"][0]
mb = os.path.getsize(film) / 1e6
head = open(film, "rb").read(200000)
fast = 0 <= head.find(b"moov") < (head.find(b"mdat") if b"mdat" in head else 1 << 60)
print(f"{v['codec_name']} {v.get('profile')} level {v.get('level')} {v['pix_fmt']} {v['width']}x{v['height']} {v['r_frame_rate']} fps, "
      f"{float(info['format']['duration']):.2f} s, {mb:.1f} MB, faststart {fast}, streams {len(info['streams'])}")
W, H = 480, 270
raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", film, "-vf", f"scale={W}:{H}", "-f", "rawvideo", "-pix_fmt", "gray", "-"], capture_output=True).stdout
f = np.frombuffer(raw, np.uint8).reshape(-1, H, W).astype(np.float32)
mean = f.mean((1, 2))
step = np.abs(np.diff(f, axis=0)).mean((1, 2))
print(f"{len(f)} frames; brightness {mean.min():.1f} to {mean.max():.1f}; first five {np.round(mean[:5], 1)}; last five {np.round(mean[-5:], 1)}")
print("black frames:", np.flatnonzero(mean < 5).tolist() or "none")
print(f"change from frame to frame: least {step.min():.3f} at {step.argmin()}, median {np.median(step):.3f}, most {step.max():.3f} at {step.argmax()}")
# Compression copies still pictures from frame to frame, so only a film straight from Godot can prove a double.
print("doubled frames:" if film.endswith(".avi") else "nearly identical neighbours (check the raw film):", np.flatnonzero(step < (0.001 if film.endswith(".avi") else 0.02)).tolist() or "none")
local = np.array([np.median(step[max(0, i - 7):i + 8]) for i in range(len(step))])
odd = np.flatnonzero((step > 3 * local) & (step > 0.6))
print("jumps (over three times their neighbours):", [(int(i), round(float(step[i]), 2)) for i in odd] or "none")
