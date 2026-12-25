#!/usr/bin/env python3
"""Tworzy sztuczne zdjęcia i filmiki udające iPhone'a. Żadne nie jest prawdziwe.

  generuj_zdjecia.py KATALOG            mały zestaw (ok. 90 zdjęć HEIC/JPG, filmiki, przypadki trudne)
  generuj_zdjecia.py KATALOG --probki   maleńkie pliki dla testów
  generuj_zdjecia.py KATALOG --duzo N   N zdjęć 12 Mpx do pomiaru szybkości
Wymaga: pillow, pillow-heif, piexif, numpy, ffmpeg.
"""
import datetime as dt, io, os, random, subprocess, sys
import numpy as np, piexif, pillow_heif
from PIL import Image, ImageDraw, ImageFilter
pillow_heif.register_heif_opener()

SKY = {'zima': [(150,175,205),(226,232,238)], 'wiosna': [(110,170,220),(225,238,232)], 'lato': [(50,130,210),(250,222,170)], 'jesien': [(120,120,150),(246,190,130)], 'noc': [(14,20,48),(70,60,110)]}
LAND = {'zima': (225,232,240), 'wiosna': (96,150,70), 'lato': (74,120,60), 'jesien': (170,96,40), 'noc': (18,26,40)}

def season(m): return 'zima' if m in (12,1,2) else 'wiosna' if m < 6 else 'lato' if m < 9 else 'jesien'

def scene(w, h, month, r):
    s = 'noc' if r.random() < .12 else season(month)
    a, b = (np.array(c, float) for c in SKY[s]); hz = h * r.uniform(.45, .68)
    y = np.linspace(0, 1, h)[:, None, None] ** .8
    img = Image.fromarray(np.broadcast_to(a * (1 - y) + b * y, (h, w, 3)).astype('uint8')); d = ImageDraw.Draw(img, 'RGBA')
    sx, sy, sr = r.uniform(.15, .85) * w, r.uniform(.12, .5) * hz, min(w, h) * r.uniform(.03, .07)
    glow = Image.new('RGBA', img.size); g = ImageDraw.Draw(glow)
    for k in range(7, 0, -1): g.ellipse((sx-sr*k, sy-sr*k, sx+sr*k, sy+sr*k), fill=(255, 244, 205, 16 + (7-k)*5))
    img.paste(glow, (0, 0), glow); d.ellipse((sx-sr, sy-sr, sx+sr, sy+sr), fill=(255, 250, 228))
    land = np.array(LAND[s], float); x = np.linspace(0, 1, 90)
    layers = r.randint(3, 5)
    for l in range(layers):
        t = (l + 1) / layers; base = hz - (1 - t) * h * .16; amp = h * .17 * (1 - t * .6)
        rough = .55 * (1 - t) + .1
        ys = base - amp * (np.sin(x * r.uniform(3, 9) + r.random() * 6) * .6 + np.sin(x * r.uniform(14, 28) + r.random() * 6) * .25 * rough + np.array([r.random() for _ in x]) * .3 * rough)
        c = land * (t * .85) + b * (1 - t * .85)
        d.polygon([(0, h)] + list(zip(x * w, ys)) + [(w, h)], fill=tuple(int(v) for v in c))
    kind = r.choice(['jezioro', 'jezioro', 'laka', 'domek', 'zagiel', 'drzewa'])
    if kind in ('jezioro', 'zagiel'):
        top = int(hz + h * .04); mirror = img.crop((0, max(0, 2*top-h), w, top)).transpose(Image.FLIP_TOP_BOTTOM).resize((w, h-top)).filter(ImageFilter.GaussianBlur(w/300))
        img.paste(Image.blend(mirror, Image.new('RGB', mirror.size, (40, 80, 110)), .32), (0, top)); d = ImageDraw.Draw(img, 'RGBA')
        for _ in range(60):
            yy = r.uniform(top, h); ww = w * r.uniform(.02, .12) * (yy-top+20) / (h-top); xx = r.uniform(0, w); d.line((xx, yy, xx+ww, yy), fill=(255, 255, 255, 50), width=max(1, h//500))
    u = h * .01
    if kind == 'zagiel':
        for _ in range(r.randint(1, 3)):
            bx, by, k = r.uniform(.15, .85)*w, hz+h*r.uniform(.08, .22), r.uniform(7, 16)*u
            d.polygon([(bx, by-k*2), (bx, by-k*.2), (bx+k*.9, by-k*.2)], fill=(250, 248, 240)); d.polygon([(bx-k*.8, by), (bx+k*1.1, by), (bx+k*.7, by+k*.3), (bx-k*.5, by+k*.3)], fill=(150, 40, 40))
    if kind == 'domek':
        bx, by, k = r.uniform(.2, .65)*w, hz+h*.17, 13*u
        d.rectangle((bx, by-k, bx+k*1.6, by), fill=r.choice([(190, 60, 50), (240, 225, 190), (70, 100, 130)])); d.polygon([(bx-k*.2, by-k), (bx+k*.8, by-k*1.9), (bx+k*1.8, by-k)], fill=(70, 45, 40)); d.rectangle((bx+k*.3, by-k*.7, bx+k*.7, by-k*.3), fill=(255, 220, 130))
    if kind in ('drzewa', 'laka', 'domek'):
        for _ in range(r.randint(4, 16)):
            bx, by = r.uniform(0, 1)*w, hz+h*r.uniform(.08, .4); k = (by/h)*12*u
            c = tuple(int(v*r.uniform(.5, .8)) for v in land) if s != 'zima' else (60, 90, 80)
            d.rectangle((bx-k*.06, by-k*.5, bx+k*.06, by), fill=(60, 40, 30))
            for q in range(3): d.polygon([(bx-k*(.5-q*.1), by-k*(.3+q*.4)), (bx+k*(.5-q*.1), by-k*(.3+q*.4)), (bx, by-k*(1.1+q*.4))], fill=c)
    if r.random() < .6:  # ludzie
        n = r.randint(1, 4); bx = r.uniform(.2, .7)*w
        for q in range(n):
            k = r.uniform(9, 15)*u; px, py = bx+q*k*.75, h*r.uniform(.84, .9)
            d.ellipse((px-k*.16, py-k*1.25, px+k*.16, py-k*.92), fill=(225, 180, 150)); d.rounded_rectangle((px-k*.22, py-k*.92, px+k*.22, py-k*.3), k*.12, fill=r.choice([(230, 70, 60), (250, 200, 60), (50, 90, 160), (240, 240, 240), (60, 140, 110)])); d.rectangle((px-k*.16, py-k*.32, px-k*.02, py+k*.15), fill=(45, 50, 70)); d.rectangle((px+k*.02, py-k*.32, px+k*.16, py+k*.15), fill=(45, 50, 70))
    n = np.random.default_rng(r.randrange(1 << 30)).normal(0, 3.2, (h, w, 1))
    return Image.fromarray(np.clip(np.asarray(img, float) + n, 0, 255).astype('uint8'))

def exif(t, w, h, orientation=1):
    s = t.strftime('%Y:%m:%d %H:%M:%S').encode()
    return piexif.dump({'0th': {piexif.ImageIFD.Make: b'Apple', piexif.ImageIFD.Model: b'iPhone 13', piexif.ImageIFD.Orientation: orientation, piexif.ImageIFD.DateTime: s},
                        'Exif': {piexif.ExifIFD.DateTimeOriginal: s, piexif.ExifIFD.DateTimeDigitized: s, piexif.ExifIFD.PixelXDimension: w, piexif.ExifIFD.PixelYDimension: h}})

def save(img, path, t, orientation=1):
    im = img
    if orientation == 6: im = img.transpose(Image.ROTATE_90)
    if orientation == 3: im = img.transpose(Image.ROTATE_180)
    if orientation == 8: im = img.transpose(Image.ROTATE_270)
    im.save(path, quality=80, exif=exif(t, *im.size, orientation))
    old = dt.datetime(2024, 5, 1).timestamp(); os.utime(path, (old, old))  # data kopiowania, nie zrobienia

def film(path, frame, t, sec, rotate=0):
    p = path + '.png'; frame = frame.transpose(Image.ROTATE_90) if rotate else frame; frame.save(p); w, h = frame.size
    cmd = ['ffmpeg', '-y', '-v', 'error', '-loop', '1', '-i', p, '-f', 'lavfi', '-i', 'sine=frequency=440:sample_rate=44100', '-t', str(sec), '-vf', f"zoompan=z='1+on/900':d=1:s={w}x{h}:fps=30,format=yuv420p", '-c:v', 'libx265', '-x265-params', 'log-level=error', '-tag:v', 'hvc1', '-preset', 'ultrafast', '-c:a', 'aac', '-movflags', 'use_metadata_tags', '-metadata', 'com.apple.quicktime.creationdate=' + t.strftime('%Y-%m-%dT%H:%M:%S+0200'), path if not rotate else path + '.t.mov']
    subprocess.run(cmd, check=True)
    if rotate:
        subprocess.run(['ffmpeg', '-y', '-v', 'error', '-display_rotation', str(rotate), '-i', path + '.t.mov', '-c', 'copy', '-movflags', 'use_metadata_tags', '-map_metadata', '0', path], check=True); os.remove(path + '.t.mov')
    os.remove(p)

def small(out):
    r = random.Random(11); n = 1000; os.makedirs(out + '/Wakacje', exist_ok=True)
    plan = [(2021, 6, 5), (2021, 7, 9), (2021, 12, 4), (2022, 2, 3), (2022, 5, 7), (2022, 8, 11), (2022, 10, 5), (2023, 1, 4), (2023, 4, 6), (2023, 7, 12), (2023, 8, 8), (2023, 9, 1), (2024, 3, 5), (2024, 4, 6)]
    for y, m, k in plan:
        days = sorted(r.uniform(0, 27) for _ in range(k))
        for x in days:
            t = dt.datetime(y, m, 1, 8) + dt.timedelta(days=x); n += 1
            portrait = r.random() < .35; w, h = (1512, 2016) if portrait else (2016, 1512)
            img = scene(w, h, m, r); heic = r.random() < .7
            sub = 'Wakacje/' if m in (7, 8) else ''
            save(img, f"{out}/{sub}IMG_{n}.{'HEIC' if heic else 'JPG'}", t, r.choice([1, 6]) if portrait else r.choice([1, 1, 3]))
    film(f'{out}/IMG_2001.MOV', scene(1280, 720, 7, r), dt.datetime(2023, 7, 14, 18, 20), 6)
    film(f'{out}/IMG_2002.MOV', scene(720, 1280, 8, r), dt.datetime(2022, 8, 9, 12, 0), 8, rotate=-90)
    save(scene(2016, 1512, 4, r), f'{out}/IMG_2003.HEIC', dt.datetime(2024, 4, 20, 10)); film(f'{out}/IMG_2003.MOV', scene(960, 720, 4, r), dt.datetime(2024, 4, 20, 10), 3)
    t = dt.datetime(2024, 3, 12).timestamp()
    with open(f'{out}/uszkodzone.jpg', 'wb') as f: f.write(b'\xff\xd8\xff\xe0 to nie jest zdjecie')
    os.utime(f'{out}/uszkodzone.jpg', (t, t)); open(f'{out}/notatki.txt', 'w').write('to nie zdjęcie')

def many(out, count):
    """Kilkanaście prawdziwie zakodowanych zdjęć 12 Mpx, powielonych z inną datą w EXIF."""
    r = random.Random(5); base = []
    for k in range(12):
        portrait = k % 3 == 0; w, h = (3024, 4032) if portrait else (4032, 3024)
        img = scene(w // 2, h // 2, k + 1, r).resize((w, h)); b = io.BytesIO()
        mark = dt.datetime(2000, 1, 1); img.save(b, 'HEIF' if k % 2 else 'JPEG', quality=60, exif=exif(mark, w, h)); base.append(('HEIC' if k % 2 else 'JPG', b.getvalue()))
    os.makedirs(out, exist_ok=True); start = dt.datetime(2017, 1, 1)
    for i in range(count):
        t = start + dt.timedelta(minutes=i * 8 * 365.25 * 1440 / count); ext, data = base[(i * 7) % 12]
        with open(f'{out}/IMG_{i:05}.{ext}', 'wb') as f: f.write(data.replace(b'2000:01:01 00:00:00', t.strftime('%Y:%m:%d %H:%M:%S').encode()) + b'\0' * (i % 997))

def samples(out):
    img = Image.new('RGB', (240, 320), (0, 0, 255)); img.paste((255, 0, 0), (0, 0, 120, 160)); t = dt.datetime(2023, 7, 14, 18, 20)
    save(img, out + '/pion.HEIC', t, 6)
    with open(out + '/ogon.HEIC', 'wb') as f: f.write(open(out + '/pion.HEIC', 'rb').read() + b'\0' * 77)
    film(out + '/film.MOV', img, dt.datetime(2023, 7, 14, 23, 50), 1, rotate=-90)

if __name__ == '__main__':
    os.makedirs(sys.argv[1], exist_ok=True)
    if '--probki' in sys.argv: samples(sys.argv[1]); sys.exit()
    many(sys.argv[1], int(sys.argv[3])) if '--duzo' in sys.argv else small(sys.argv[1])
