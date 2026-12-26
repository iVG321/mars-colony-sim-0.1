# The ground at every height (branch task/camera-and-scatter, second group of commits)

Ivo, 26 December 2026: "i want more detail in the ground as we go higher with the camera zoom. Not just the ripples… but also the rest of the ground scatter and textures"; "fake the
scatter detail a bit by baking it in the texture so at zoom out you still see detail"; "aim for 60hz worst case with 1000 colonists AND the ground". The ripples stay as they are.

## What was wrong

A stone was drawn only as far as the camera stood at about 50 m (stones) or 120 m (cobbles), and lay evenly. From higher up nothing of them was left but a faint tone, and that faded too.

## What there is now

- **Families** (`families`, `rocks` in `data/stones.json`): a few big stones, some middling, many small, together, further along the wind than across it. The biggest are broken blocks up to
  1.7 m across. Stones and cobbles are drawn two and a half times as far off, with their shadows.
- **Far stones** (`game/View/FarStones.cs`, `from_far`): every one of those stones from 11 cm radius up, in its own place, pressed into one picture of the whole plain, 8,192 pixels a side,
  half a metre each. It holds shape and no light: how much of the ground they cover, how high they stand. The ground's shader lights it by the sun of the moment, raises its contrast as
  it shrinks (or the stones melt into one tone), and leaves out worn ways, pads, yards and open bedrock as they are now. It comes in between 0.10 and 0.26 m a pixel, while the real
  stones thin out one by one.
- **Gravel and clean dust** (`lag`, `bare`): where that picture is thick the ground is dark gravel, where it is empty clean pale dust. Faint at 140 m, full from about 1,300 m.
- **For weaker cards**: `detail.pick` low, middle or high: how far the stones are drawn, and how fine the picture is (5, 21 or 85 MB).

## How it is made

A thread of the lowest priority sets out as soon as the land is built, while the models still load, from the base outwards; the camera's place decides what is next. A 250 m square takes it 42 ms. At most
one square (350 KB) goes to the card a frame, none after a frame longer than 20 ms. A square not there yet shows the ground without it and comes in over 1.5 s. Nothing is saved, another colony makes its own.

What was asked and done differently:

- **One picture of the whole map, no finer tiles and no stamps.** Real stones reach up to where half a metre a pixel is sharp, so nothing is needed between.
- **The processor makes it, not the card**: the stones' places come from the same seeded numbers as the real ones, which live there. The card only copies.
- **Fogged ground too, last.** The fog lets 40% of the ground through, so its stones do show.
- **No start in the menu.** The loading of the models (9 s) is long enough for the ground about the base.
