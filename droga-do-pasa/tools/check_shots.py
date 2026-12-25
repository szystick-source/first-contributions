#!/usr/bin/env python3
"""Kryterium 6: zrzuty mają jedną paletę (32 kolory) i równe piksele (okno = całkowite skalowanie 480x270)."""
import sys
from PIL import Image

PAL = ["07060d","0e0d1a","151530","1d1f45","26305c","334373","44598c","5c74a6","8399bf","b4c3dc","e8eef5","3a1030",
       "7a1a5a","d4207f","ff5fb4","4a2a10","8a4e1c","d98a1e","ffc23d","fff0a8","0b3a3d","0f6e6e","12b5a8","5ff0dc",
       "3b1f1a","6e3b2a","a8644a","d4946e","f0c4a0","5a0e14","a8202a","e8584a"]
PALSET = {tuple(int(h[i:i+2], 16) for i in (0, 2, 4)) for h in PAL}

def near(c):
    return min(PALSET, key=lambda p: sum((a-b)**2 for a, b in zip(p, c)))

ok = True
for path in sys.argv[1:]:
    im = Image.open(path).convert("RGB")
    cols = {c for _, c in im.getcolors(1 << 20)}
    off = [c for c in cols if c not in PALSET]
    maxerr = max((max(abs(a-b) for a, b in zip(c, near(c))) for c in off), default=0)
    line = f"{path}: {im.size[0]}x{im.size[1]} kolorów={len(cols)} spoza palety={len(off)} (maks. odchyłka {maxerr})"
    if maxerr > 2:
        ok = False
    # równe piksele: obraz okna musi składać się z bloków k x k
    w, h = im.size
    k = w // 480
    if k >= 1 and w == 480 * k and h == 270 * k and k > 1:
        px = im.load()
        bad = 0
        for by in range(0, h, k):
            for bx in range(0, w, k):
                c = px[bx, by]
                for dy in range(k):
                    for dx in range(k):
                        if px[bx+dx, by+dy] != c:
                            bad += 1
        line += f" skala={k}x bloków niejednolitych={bad}"
        if bad:
            ok = False
    print(line)
print("SHOTS_RESULT:", "PASS" if ok else "FAIL")
sys.exit(0 if ok else 1)
