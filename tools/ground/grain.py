# Makes game/art/world/ground_grain.png: the plain's own grit, seen from above, joined at its edges. Red and green: how steep it is to the east and to the south (0.5 flat, 0 and 1 a rise
# of 1.5 to 1). Blue: its tone (0.5 the mean). Alpha: 0 in the dust, on a crumb the crumb's own number: the shader leaves out all below a level of its own, so the same picture is thick
# with crumbs in one place and bare in the next and no heap is seen twice. The stones are not in it: they are meshes (View/LooseStones.cs).
# Run from the repo's root: python tools/ground/grain.py
import numpy as np
from PIL import Image
N = 1024
rng = np.random.default_rng(20261224)
f = np.fft.fftfreq(N); q = np.sqrt(f[:, None] ** 2 + f[None] ** 2)
def rough(small, big):          # noise of these sizes only, in pixels
    a = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * (np.exp(-(q * small * 2) ** 2) - np.exp(-(q * big * 2) ** 2))).real
    return a / a.std()
dust = .16 * rough(.7, 3) + .30 * rough(3, 9) + .5 * rough(9, 30)      # heights in pixels
high = np.zeros((N, N)); own = np.zeros((N, N)); tone = np.zeros((N, N))
many = 30000
radii = np.sort(.95 * (1 - rng.uniform(0, 1, many) * (1 - (.95 / 6.5) ** 2.1)) ** (-1 / 2.1))     # many small, few big
for radius in radii:
    r = int(radius * 1.5) + 2; y, x = np.mgrid[-r:r + 1, -r:r + 1].astype(float)
    x += rng.uniform(-.5, .5); y += rng.uniform(-.5, .5)
    corners = rng.integers(4, 7); a = (np.arange(corners) + rng.uniform(-.35, .35, corners)) * 2 * np.pi / corners + rng.uniform(0, 7)
    side = np.min([(rng.uniform(.65, 1.1) * radius - x * np.cos(k) - y * np.sin(k)) * rng.uniform(.9, 2.2) for k in a], axis=0)      # flat sides, some steep
    lean, to = rng.uniform(.05, .45), rng.uniform(0, 7)
    top = radius * rng.uniform(.4, .8) + lean * (x * np.cos(to) + y * np.sin(to))                                              # a flat top, aslant
    chip = np.minimum(side, top)
    cx, cy = rng.integers(0, N, 2); at = np.ix_((cy + np.arange(-r, r + 1)) % N, (cx + np.arange(-r, r + 1)) % N)
    on = chip > high[at] + .05
    high[at] = np.where(on, chip, high[at]); own[at] = np.where(on, rng.uniform(.3, 1), own[at]); tone[at] = np.where(on, rng.normal(.03, .13), tone[at])
def blur(a, s): return np.fft.ifft2(np.fft.fft2(a) * np.exp(-2 * (np.pi * q * s) ** 2)).real
h = blur(dust + high, .45)
east = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2; south = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2
crumb = high > .05
b = np.where(crumb, tone, .035 * rough(.6, 2) + .03 * rough(3, 12) - .10 * blur(crumb * 1., 1.6))      # the dust at a crumb's foot is in its shade
b -= b.mean()
out = np.dstack([.5 + east / 3, .5 + south / 3, .5 + b, own])
print('covered', crumb.mean(), 'steep', east.std(), 'tone', b.std())
Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA').save('game/art/world/ground_grain.png')
