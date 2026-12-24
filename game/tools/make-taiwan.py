"""Makes game/taiwan.js: the picture of Taiwan behind the 3D title screen, as one small PNG.
  red   = height above the sea (square root, 255 = 3952 m)
  green = distance to the coast (128 = the coast, more = inland)
  blue  = how many villages (village / li) are nearby, which looks very much like the real city lights at night
Sources: elevation from the public "Terrain Tiles" (Mapzen/Tilezen, on AWS Open Data); coast and villages from the npm
package taiwan-atlas (MIT, made from Taiwan Ministry of the Interior open data).
Run:  npm pack taiwan-atlas && tar xzf taiwan-atlas-*.tgz   then   python3 game/tools/make-taiwan.py <folder with package/>
"""
import base64, io, json, math, os, sys, urllib.request
import numpy as np
from PIL import Image, ImageDraw
src = sys.argv[1]; here = os.path.dirname(os.path.abspath(__file__))
W0, E0, S0, N0 = 119.05, 122.1, 21.8, 25.4          # the picture's edges, in degrees
H = 420; W = round(H * (E0 - W0) * math.cos(math.radians(23.6)) / (N0 - S0)); K = 4
Z = 8; n = 2 ** Z
def tx(lon): return (lon + 180) / 360 * n
def ty(lat): r = math.radians(lat); return (1 - math.log(math.tan(r) + 1 / math.cos(r)) / math.pi) / 2 * n
x0, x1, y0, y1 = int(tx(W0)), int(tx(E0)), int(ty(N0)), int(ty(S0))
big = np.zeros(((y1 - y0 + 1) * 256, (x1 - x0 + 1) * 256), np.float32)
for x in range(x0, x1 + 1):
    for y in range(y0, y1 + 1):
        p = f'{src}/t_{Z}_{x}_{y}.png'
        if not os.path.exists(p): open(p, 'wb').write(urllib.request.urlopen(f'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{Z}/{x}/{y}.png').read())
        a = np.asarray(Image.open(p).convert('RGB')).astype(np.float32); big[(y - y0) * 256:(y - y0 + 1) * 256, (x - x0) * 256:(x - x0 + 1) * 256] = a[..., 0] * 256 + a[..., 1] + a[..., 2] / 256 - 32768
lons = W0 + (np.arange(W) + .5) / W * (E0 - W0); lats = N0 - (np.arange(H) + .5) / H * (N0 - S0)
px = np.array([(tx(l) - x0) * 256 - .5 for l in lons]); py = np.array([(ty(l) - y0) * 256 - .5 for l in lats])
ix, iy = np.floor(px).astype(int), np.floor(py).astype(int); fx, fy = (px - ix)[None, :], (py - iy)[:, None]
g = lambda a, b: big[np.ix_(np.clip(iy + a, 0, big.shape[0] - 1), np.clip(ix + b, 0, big.shape[1] - 1))]
height = (g(0, 0) * (1 - fx) + g(0, 1) * fx) * (1 - fy) + (g(1, 0) * (1 - fx) + g(1, 1) * fx) * fy

def polygons(file, key):
    t = json.load(open(f'{src}/package/{file}')); sx, sy = t['transform']['scale']; ox, oy = t['transform']['translate']; arcs = []
    for a in t['arcs']:
        x = y = 0; o = []
        for d in a: x += d[0]; y += d[1]; o.append((x * sx + ox, y * sy + oy))
        arcs.append(o)
    def ring(r):
        o = []
        for i in r: a = arcs[i] if i >= 0 else arcs[~i][::-1]; o += a[1:] if o else a
        return o
    for gm in t['objects'][key]['geometries']:
        if gm['type'] is None: continue
        ps = gm['arcs'] if gm['type'] == 'MultiPolygon' else [gm['arcs']]
        yield [[ring(r) for r in p] for p in ps]
pt = lambda q, k: ((q[0] - W0) / (E0 - W0) * W * k, (N0 - q[1]) / (N0 - S0) * H * k)
mask = Image.new('L', (W * K, H * K), 0); dr = ImageDraw.Draw(mask)
for ps in polygons('nation-10t.json', 'nation'):
    for p in ps: dr.polygon([pt(q, K) for q in p[0]], fill=255)
m = np.asarray(mask) > 127
def blur(a, r):
    k = np.exp(-.5 * (np.arange(-9, 10) / r) ** 2); k /= k.sum()
    a = np.apply_along_axis(lambda v: np.convolve(v, k, 'same'), 0, a); return np.apply_along_axis(lambda v: np.convolve(v, k, 'same'), 1, a)
# distance to the coast, in output pixels, up to R
R = 14
def dist(inside):
    d = np.where(inside, 1e9, 0.).astype(np.float32)
    im = d                                            # chamfer sweeps are plenty for a glow and a shoreline
    for _ in range(2):
        for i in range(1, im.shape[0]): im[i] = np.minimum(im[i], im[i - 1] + 1)
        for i in range(im.shape[0] - 2, -1, -1): im[i] = np.minimum(im[i], im[i + 1] + 1)
        for j in range(1, im.shape[1]): im[:, j] = np.minimum(im[:, j], np.minimum(im[:, j - 1] + 1, np.minimum(np.roll(im[:, j - 1], 1), np.roll(im[:, j - 1], -1)) + 1.414))
        for j in range(im.shape[1] - 2, -1, -1): im[:, j] = np.minimum(im[:, j], np.minimum(im[:, j + 1] + 1, np.minimum(np.roll(im[:, j + 1], 1), np.roll(im[:, j + 1], -1)) + 1.414))
    return im
sd = (dist(m) - dist(~m)) / K; sd = sd.reshape(H, K, W, K).mean((1, 3)); sd = np.where(np.abs(sd) > 2, blur(sd, 1.6), sd); G = np.clip(128 + sd / R * 127, 0, 255)
lit = np.zeros((H, W), np.float32); count = 0
for ps in polygons('villages-10t.json', 'villages'):
    r = max((p[0] for p in ps), key=len); q = pt((sum(a[0] for a in r) / len(r), sum(a[1] for a in r) / len(r)), 1); i, j = int(q[1]), int(q[0])
    if 0 <= i < H and 0 <= j < W: lit[i, j] += 1; count += 1
a = blur(lit, .7) * .7 + blur(lit, 2.4) * .8
B = np.clip(255 * (1 - np.exp(-a * 1.1)), 0, 255)
height = np.where(sd > -.5, np.maximum(height, 0), 0); RR = np.clip(np.sqrt(height / 3952) * 255, 0, 255); B = np.where(sd > -1, B, 0)
im = Image.fromarray(np.dstack([np.round(RR / 2) * 2, np.round(G / 4) * 4, np.round(B / 8) * 8]).clip(0, 255).astype(np.uint8)); f = io.BytesIO(); im.save(f, 'PNG', optimize=True)
print(W, H, 'villages', count, 'highest', round(float(height.max())), 'm, png', len(f.getvalue()), 'bytes')
if len(sys.argv) > 2: im.save(sys.argv[2])
open(os.path.join(here, '..', 'taiwan.js'), 'w').write('// Made by game/tools/make-taiwan.py (see there for what the colours mean and where the data comes from). Do not edit.\n'
  f'const TAIWAN = {{ west: {W0}, east: {E0}, south: {S0}, north: {N0}, w: {W}, h: {H}, png: \'data:image/png;base64,{base64.b64encode(f.getvalue()).decode()}\' }};\n')
