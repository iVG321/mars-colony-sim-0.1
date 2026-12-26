# The ground at every height (branch task/camera-and-scatter, second group of commits)

Ivo, 26 December 2026: "i want more detail in the ground as we go higher with the camera zoom. Not just the ripples… but also the rest of the ground scatter and textures"; "fake the
scatter detail a bit by baking it in the texture so at zoom out you still see detail"; "aim for 60hz worst case with 1000 colonists AND the ground". The ripples stay as they are.

## What was wrong

A stone was drawn only as far as the camera stood at about 50 m (stones) or 120 m (cobbles), and lay evenly. From higher up nothing of them was left but a faint tone, and that faded too.

## What there is now

- **Families** (`families`, `rocks` in `data/stones.json`): a few big stones, some middling, many small, together, further along the wind than across it. The biggest are broken blocks up to
  1.7 m across. Stones and cobbles are drawn nearly three times as far off, with their shadows. The single stones with crumbs of their own are fewer for it: close up the grit and
  chips are as they were, but bigger stones now lie in heaps. After Ivo's picture of clustered scree, 26 December.
- **Far stones** (`game/View/FarStones.cs`, `from_far`): every one of those stones from 11 cm radius up, in its own place, pressed into one picture of the whole plain, 8,192 pixels a side,
  half a metre each. It holds shape and no light: how much of the ground they cover, how high they stand. The ground's shader lights it by the sun of the moment, raises its contrast as
  it shrinks (or the stones melt into one tone), and leaves out worn ways, pads, yards and open bedrock as they are now. It comes in between 0.10 and 0.26 m a pixel, while the real
  stones thin out one by one.
- **Gravel and clean dust** (`lag`, `bare`): where that picture is thick the ground is dark gravel, where it is empty clean pale dust. Half strength up to about 800 m, full from
  2,000 m.
- **For weaker cards**: `detail.pick` low, middle or high: how far the stones are drawn, and how fine the picture is (5, 21 or 85 MB).

## How it is made

A thread of the lowest priority sets out as soon as the land is built, while the models still load, from the base outwards; the camera's place decides what is next. A 250 m square takes it 42 ms, the whole plain 11 s. At most
one square (350 KB) goes to the card a frame, none after a frame longer than 20 ms. A square not there yet shows the ground without it and comes in over 1.5 s. Nothing is saved, another colony makes its own.

What was asked and done differently:

- **One picture of the whole map, no finer tiles and no stamps.** Real stones reach up to where half a metre a pixel is sharp, so nothing is needed between.
- **The processor makes it, not the card**: the stones' places come from the same seeded numbers as the real ones, which live there. The card only copies.
- **Fogged ground too, last.** The fog lets 40% of the ground through, so its stones do show.
- **No start in the menu.** The loading of the models (9 s) is long enough for the ground about the base.

## Numbers

RX 6800 at its default settings, 1080p, 1,000 people. Before is main's ground with this branch's frame pacing.

Card time at full clock (panning, capped at 240 a second), middle and slowest 1%:

| view | before | now | card MHz before, now |
|---|---|---|---|
| 46 m, the opening | 4.0 ms (4.5) | 4.4 ms (5.0) | 2,224, 2,196 |
| 80 m | 4.3 (5.6) | 5.1 (6.3) | 2,253, 2,248 |
| 140 m, five notches out | 3.6 (4.5) | 4.3 (5.4) | 2,216, 2,235 |
| 220 m | 3.3 (4.7) | 4.0 (5.7) | 2,106, 2,190 |
| 400 m | 3.2 (4.5) | 3.9 (5.4) | 2,098, 2,225 |
| 800 m | 2.7 (5.0) | 3.0 (9.6, the card dozing off) | 1,837, 1,730 |
| 2,500 m, all the way out | 2.7 (5.0) | 2.8 (7.6, the same) | 1,888, 1,811 |

Frames with the game's own pacing (120 a second while the view moves). The middle frame is 8.3 ms everywhere; the slowest 1%, in ms (legs of 3 s, so 1% is three or four frames):

| | before | now | now, dust storm at night |
|---|---|---|---|
| panning at 46 m | 15.9 | 16.4 | 15.5 |
| panning at 140 m | 13.7 | 14.8 | 15.2 |
| panning at 400 m | 11.4 | 16.6 | 16.0 |
| panning at 1,000 m | 13.0 | 13.3 | 13.0 |
| panning at 2,500 m | 11.8 | 10.5 | 13.5 |
| zooming 46 m to 2,500 m and back, five times | 15.9 to 17.5, mean 16.7 | 15.1 to 18.7, mean 16.6 | 15.8 to 19.6, mean 16.9 |

- **At the 60 Hz line, not safely under it, while zooming.** Card and processor take 5 and 3 ms in most of those frames: they wait for the screen. Some are the ground's near meshes, 5 ms of the
  processor each; they came two a frame, up to 12 ms, and come one a frame now. The storm runs were made just before the last change of tones.
- **The bake running**: panning at 140 m in the first seconds, slowest 1% 19.7, 15.1, 17.6 ms, then 15.5 once it is done; without it 18.0, 16.3, 13.6, 14.6. No clear difference from the noise.
- **Opening**: the models load in 9.2 s with it, 9.1 s without. The whole plain is there 19 s after the ground is built, some 6 to 8 s after the picture opens, the ground about the base first.
- **Memory of the card**: 85 MB at high.
- **Flicker** (slow zooms and pans on film at 100 to 2,000 m, the move taken out): what is left is 7 to 22% of the picture's contrast, before 8 to 23%. In grey levels it is up to half as much
  again at 200 and 400 m, as there are more stones to see.

## What is weak

- From 1,000 m up single heaps can read as dots on the pale dust. `lag`, `lag_seen` and `keep` in `from_far` turn it.
- The ground past the map's edge has no far stones.
- Pictures: `docs/shots/feel/ground-*`. Film and timing scripts were scratch.
