"""Makes game/island.js: the made-up island behind the 3D title screen, as one small PNG. Nothing in it is a real place.
  red   = height above the sea (square root, 255 = the highest peak)
  green = distance to the coast (128 = the coast, more = inland)
  blue  = how built-up it is (city lights at night)
The land is raised along a bent mountain spine and then worn down by rivers (stream-power erosion), which is what makes
the valleys branch the way real ones do.   Run:  python3 game/tools/make-island.py [preview.png]
"""
import base64, io, math, os, sys
import numpy as np
from PIL import Image, ImageDraw
here = os.path.dirname(os.path.abspath(__file__)); W, H = 300, 380; rng = np.random.default_rng(11)

def blur(a, r):
    n = int(r * 3) + 1; k = np.exp(-.5 * (np.arange(-n, n + 1) / r) ** 2); k /= k.sum()
    p = np.pad(a, n, 'edge'); p = np.apply_along_axis(lambda v: np.convolve(v, k, 'valid'), 0, p); return np.apply_along_axis(lambda v: np.convolve(v, k, 'valid'), 1, p)
def noise(r): a = blur(rng.standard_normal((H, W)), r); return a / a.std()
def curve(pts, n=40, closed=False):
    p = np.array(pts, float); m = len(p); out = []
    for i in range(m if closed else m - 1):
        a, b, c, d = (p[(i + j) % m] if closed else p[min(max(i + j, 0), m - 1)] for j in (-1, 0, 1, 2))
        for t in np.arange(n) / n: out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out
def dist(inside):
    im = np.where(inside, 1e9, 0.).astype(np.float32)
    for _ in range(3):
        for i in range(1, im.shape[0]): im[i] = np.minimum(im[i], np.minimum(im[i - 1] + 1, np.minimum(np.roll(im[i - 1], 1), np.roll(im[i - 1], -1)) + 1.414))
        for i in range(im.shape[0] - 2, -1, -1): im[i] = np.minimum(im[i], np.minimum(im[i + 1] + 1, np.minimum(np.roll(im[i + 1], 1), np.roll(im[i + 1], -1)) + 1.414))
        for j in range(1, im.shape[1]): im[:, j] = np.minimum(im[:, j], im[:, j - 1] + 1)
        for j in range(im.shape[1] - 2, -1, -1): im[:, j] = np.minimum(im[:, j], im[:, j + 1] + 1)
    return im
# coast: broad in the north-west, a deep bay on the east side, a cape in the south-east, and a few islets
coast = [(48, 92), (70, 56), (104, 44), (138, 28), (172, 40), (190, 70), (206, 98), (200, 124), (178, 142), (184, 162), (214, 170), (244, 186), (262, 220), (258, 262), (270, 300), (252, 328), (224, 322), (196, 340), (160, 334), (134, 306), (100, 292), (86, 258), (94, 224), (74, 196), (46, 172), (34, 132)]
im = Image.new('L', (W, H), 0); d = ImageDraw.Draw(im); d.polygon([tuple(q) for q in curve(coast, 20, True)], fill=255)
for x, y, r in [(232, 118, 6), (246, 130, 3), (224, 134, 3), (48, 236, 7), (36, 250, 3), (60, 252, 3), (118, 340, 5), (30, 62, 4)]: d.ellipse([x - r, y - r * .8, x + r, y + r * .8], fill=255)
sd = dist(np.asarray(im) > 127) - dist(np.asarray(im) <= 127); sd = blur(sd, 1.2) + noise(5) * 2.2 + noise(2) * .7
land = sd > 0
# the mountains run down the middle and fork near the bay
yy, xx = np.mgrid[0:H, 0:W]
def ridge(pts, w): p = np.array(curve(pts, 24))[::2]; q = np.min((xx[..., None] - p[None, None, :, 0]) ** 2 + (yy[..., None] - p[None, None, :, 1]) ** 2, -1); return np.exp(-q / (w * w))
up = ridge([(130, 62), (146, 104), (138, 150), (150, 196), (182, 232), (206, 276)], 30) + .55 * ridge([(150, 196), (128, 236), (150, 288)], 20) + .35 * ridge([(182, 232), (226, 214)], 15)
up = up * np.clip(1 + .45 * noise(7) + .25 * noise(3), .15, None) + .02; up = np.where(land, up, 0)
z = np.where(land, up * .2 + rng.random((H, W)) * .05, 0.)
N = [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)]; L = [2 ** .5, 1, 2 ** .5, 1, 1, 2 ** .5, 1, 2 ** .5]; ids = np.arange(H * W).reshape(H, W)
for it in range(130):
    best, rec, ln = np.zeros((H, W)), ids.copy(), np.ones((H, W))
    for (dy, dx), l in zip(N, L):
        s = (z - np.roll(z, (-dy, -dx), (0, 1))) / l; m = s > best; best[m] = s[m]; rec[m] = np.roll(ids, (-dy, -dx), (0, 1))[m]; ln[m] = l
    order = np.argsort(z, axis=None); order = order[land.ravel()[order]]; rc = rec.ravel().tolist(); A = [1.] * (H * W); ol = order.tolist()
    for i in reversed(ol):
        if rc[i] != i: A[rc[i]] += A[i]
    f = (.050 * np.sqrt(np.array(A)) / ln.ravel()).tolist(); zz = (z + up * .012).ravel().tolist()
    for i in ol:
        j = rc[i]
        if j != i: zz[i] = (zz[i] + f[i] * zz[j]) / (1 + f[i])
    z = np.where(land, np.array(zz).reshape(H, W), 0); z = z * .985 + blur(z, .8) * .015
z = np.where(land, z, 0); z = z / np.percentile(z, 99.9); z = np.clip(z, 0, 1)
# towns grow on flat land near the coast, thickest round a few centres, thinning out up the valleys
flat = np.exp(-z * 18) * land; towns = [(72, 110, 1.1, 16), (62, 150, .8, 10), (92, 66, .6, 9), (188, 92, .6, 8), (178, 152, .7, 7), (242, 214, .6, 9), (250, 290, .8, 10), (206, 326, .5, 8), (150, 318, .5, 8), (104, 262, .9, 11), (90, 206, .5, 8)]
dens = sum(a * np.exp(-((xx - x) ** 2 + (yy - y) ** 2) / (2 * r * r)) for x, y, a, r in towns) + .10 * np.clip(noise(6), 0, 2)
spots = (rng.random((H, W)) < dens * flat * .55).astype(float); a = blur(spots, .7) * .8 + blur(spots, 2.4) * 1.0; B = np.clip(255 * (1 - np.exp(-a * 1.6)), 0, 255) * land
out = np.dstack([np.round(np.sqrt(z) * 127) * 2, np.round(np.clip(128 + sd / 14 * 127, 0, 255) / 4) * 4, np.round(B / 8) * 8]).clip(0, 255).astype(np.uint8)
img = Image.fromarray(out); f = io.BytesIO(); img.save(f, 'PNG', optimize=True); print(W, H, len(f.getvalue()), 'bytes')
if len(sys.argv) > 1:
    p = Image.new('RGB', (W * 3, H)); [p.paste(Image.merge('RGB', (c, c, c)), (W * i, 0)) for i, c in enumerate(img.split())]; p.save(sys.argv[1])
open(os.path.join(here, '..', 'island.js'), 'w').write('// Made by game/tools/make-island.py (see there for what the colours mean). An invented island. Do not edit.\n'
  f'const ISLAND = {{ w: {W}, h: {H}, png: \'data:image/png;base64,{base64.b64encode(f.getvalue()).decode()}\' }};\n')
