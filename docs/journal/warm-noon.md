# A slightly warmer midday (branch task/warm-noon)

Ivo, 2026-12-23: "can we make the game ever so slightly warmer in colour during mid day when the sun is up. It seems nice and red at dusk and
dawn but somehow mid day is washed out."

## What washed it out

Tried one at a time at 12:00 with the same camera (saturation of open ground, and of a white crate, where low is white):

| | ground | crate |
|---|---|---|
| as it was | 0.68 | 0.26 |
| no haze | 0.76 | 0.25 |
| dusk's sun colour | 0.72 | 0.30 |
| half the sky's fill | 0.69 | 0.29 |
| dusk's blue fill | 0.63 | 0.14 |

The haze: by day it has the pale colour of the horizon, and it lies over the ground like milk even close by. At dusk its colour is dark.

## What changed

- Half the haze under a high sun (`ViewStyle.NoonHaze`), and a sun a touch warmer (`NoonSun`). Ground 0.75, crate 0.28.
- Both follow `_high` in `WorldLayer`: 0 with a low sun, 1 once it is above 26 degrees, and gone once a storm has taken half the light.
- The fill, the ground shader and the grade are untouched, so the shade stays as cool against the light as it was.

Pictures, before and after (`docs/shots/warm-noon/`): `midday.jpg`, `morning.jpg` (09:00, changes as much as noon), `dusk.jpg` (17:30, the same),
`storm.jpg` (the same). At 16:45 about a third of the change is in. Dawn (06:30) is the same.
