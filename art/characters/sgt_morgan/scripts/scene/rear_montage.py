"""rear_montage.py out.png cols width a.png b.png ...   tiles pictures with their names."""
import os, sys
from PIL import Image, ImageDraw, ImageFont
out, cols, w = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]); im = [Image.open(f).convert("RGB") for f in sys.argv[4:]]; h = round(w * im[0].height / im[0].width); f = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", max(14, w // 32))
S = Image.new("RGB", (cols * w, -(-len(im) // cols) * h))
for i, (a, n) in enumerate(zip(im, sys.argv[4:])): S.paste(a.resize((w, h), Image.LANCZOS), (i % cols * w, i // cols * h)); ImageDraw.Draw(S).text((i % cols * w + 8, i // cols * h + 6), os.path.basename(n)[:-4], fill=(255, 210, 90), font=f)
S.save(out)
