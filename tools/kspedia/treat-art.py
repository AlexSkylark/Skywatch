"""Treats the KSPedia page photographs into one look.

Reads Art/sources/<prefab>.jpg (1600 px wide) and writes Art/<prefab>-art.png (800 x 600): crop to 4:3,
level, duotone from deep night through blue-green to muted parchment, darker and softer heading band and
middle picture area. Sources, licences and crops: see the KSPedia spec.

Usage: python tools/kspedia/treat-art.py   (needs Pillow and NumPy)
"""
import os
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, 'Art', 'sources')
OUT = os.path.join(HERE, 'Art')

# Crop boxes on the 1600-wide sources (left, top, right, bottom), all 4:3. invert: photographic negative.
PAGES = {
    'skywatch-discovery':     dict(box=(178, 0, 1600, 1067)),
    'skywatch-magnitude':     dict(box=(89, 0, 1511, 1067)),
    'skywatch-sky':           dict(box=(178, 0, 1600, 1067)),
    'skywatch-survey':        dict(box=(100, 290, 1500, 1340), invert=True),
    'skywatch-moons':         dict(box=(0, 0, 1600, 1200), hi=99.9),
    'skywatch-observe-study': dict(box=(89, 0, 1511, 1067)),
    'skywatch-rewards':       dict(box=(100, 160, 1513, 1220)),
    'skywatch-observatory':   dict(box=(40, 44, 1468, 1115)),
}

# Duotone ramp: deep night -> window blue-green -> muted parchment.
STOPS = [(0.0, (5, 13, 17)), (0.55, (34, 66, 70)), (1.0, (196, 182, 142))]
PEAK = 0.62        # 99th percentile of the toned luminance
GAMMA = 1.25

def ramp(l):
    out = np.zeros(l.shape + (3,))
    for (p0, c0), (p1, c1) in zip(STOPS, STOPS[1:]):
        m = (l >= p0) & (l <= p1)
        t = ((l - p0) / (p1 - p0))[m][:, None]
        out[m] = np.array(c0) * (1 - t) + np.array(c1) * t
    return out

def quiet_mask(w, h):
    y, x = np.mgrid[0:h, 0:w].astype(float)
    # heading band, about 720x120 at the top left, feathered
    band = np.clip(np.minimum((860 - x) / 180, (230 - y) / 140), 0, 1) ** 1.5
    # middle picture area, soft ellipse
    ell = np.clip(1 - (((x - w / 2) / (w * 0.42)) ** 2 + ((y - h * 0.52) / (h * 0.36)) ** 2), 0, 1)
    ell = ell ** 0.6
    return 1 - 0.4 * band - 0.35 * ell * (1 - band)

def treat(name, box, invert=False, hi=99.5):
    im = Image.open(os.path.join(SRC, name + '.jpg')).convert('L').crop(box).resize((800, 600), Image.LANCZOS)
    a = np.asarray(im).astype(float) / 255
    if invert:
        a = 1 - a
    lo, hi = np.percentile(a, 1), np.percentile(a, hi)
    a = np.clip((a - lo) / max(hi - lo, 1e-3), 0, 1) ** GAMMA
    a = a * (PEAK / max(np.percentile(a, 99), 1e-3)) if np.percentile(a, 99) > PEAK else a
    a = np.clip(a, 0, 1)
    # less detail in the quiet zones: blend toward a blurred copy
    blur = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.2))).astype(float) / 255
    m = quiet_mask(800, 600)
    calm = (1 - m) / 0.4
    a = a * (1 - calm.clip(0, 1) * 0.6) + blur * (calm.clip(0, 1) * 0.6)
    a = a * m
    rgb = ramp(np.clip(a, 0, 1))
    Image.fromarray(rgb.clip(0, 255).astype(np.uint8)).save(os.path.join(OUT, name + '-art.png'))

for name, p in PAGES.items():
    treat(name, **p)
    print('ok', name)
