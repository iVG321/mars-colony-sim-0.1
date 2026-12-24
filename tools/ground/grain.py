# Makes game/art/world/ground_grain.png: the plain's own grit, seen from above as one height (0.5 its mean), 7 m a side and joined at its edges. Crumbs of 1 to 4 cm
# and rough dust between, all from random numbers; no crumb stands out, so no repeat is seen. The stones are not in it: they are meshes (View/LooseStones.cs).
# Run from the repo's root: python tools/ground/grain.py
import numpy as np
from PIL import Image
N = 1024
rng = np.random.default_rng(20261224)
f = np.fft.fftfreq(N); q = np.sqrt(f[:, None] ** 2 + f[None] ** 2)
def rough(small, big):          # noise of these sizes only, in pixels
    a = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * (np.exp(-(q * small * 2) ** 2) - np.exp(-(q * big * 2) ** 2))).real
    return a / a.std()
crumbs = np.zeros((N, N))
for radius, count in ((1.0, 34000), (1.5, 14000), (2.1, 4000), (2.8, 900)):
    r = int(radius * 2) + 2; y, x = np.mgrid[-r:r + 1, -r:r + 1]
    for cx, cy, a, long_, tall in zip(rng.integers(0, N, count), rng.integers(0, N, count), rng.uniform(0, np.pi, count), rng.uniform(.6, 1, count), rng.uniform(.5, 1, count)):
        u, v = x * np.cos(a) + y * np.sin(a), (y * np.cos(a) - x * np.sin(a)) / long_
        d = np.maximum(np.abs(u) + .35 * np.abs(v), np.abs(v) + .25 * np.abs(u)) / radius      # a chip, not a ball
        bump = np.clip((1.25 - d) * 2.2, 0, 1) * tall * radius / 3
        ys, xs = np.ix_((cy + np.arange(-r, r + 1)) % N, (cx + np.arange(-r, r + 1)) % N)
        crumbs[ys, xs] = np.maximum(crumbs[ys, xs], bump)
h = crumbs / crumbs.std() * .6 + .6 * rough(1.2, 4) + .55 * rough(4, 16) + .3 * rough(16, 40)
h = np.tanh((h - np.median(h)) / h.std() / 2.4) * 2.4
h -= h.mean()
Image.fromarray((np.clip(.5 + h * .16, 0, 1) * 255 + .5).astype(np.uint8)).save('game/art/world/ground_grain.png')
print('mean', .5 + (h * .16).mean(), 'sd', (h * .16).std())
