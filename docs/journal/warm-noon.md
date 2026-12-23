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

## The battery box

Ivo: "can we puyt the battery percentage on the main row and the actual 25 out of 50 kwh in the hover card please".

- The box says "50%". The hover card keeps "Holds 25.0 of 50.0 kWh"; its "Charge" line is gone.
- The small text beside it says how low the coming night takes the battery: "20% by dawn". It was "lowest 20%", the lowest of all 150 sols ahead,
  which stays in the hover card. The forecast notes one more number for it (`NightMinBatteryFrac`); nothing new is saved.
- A night that leaves the battery full says nothing. "Empty in 17 sols" and "storm empties it" come first, as before.
- The strip drops small texts when the window is too narrow. At 1920 this one now stays: "0 kg in the racks" goes before it ("steel rack full" does
  not). At 1280 no calm cell has room for its words.

Picture: `docs/shots/warm-noon/battery-box.png`.

## Where is my O₂?

Ivo: "i couldnt figure out where to see my o2 storage in KG. Only cabin o2 pressure is visible".

- The CABIN O₂ hover has "O₂ in tanks 0 kg of 40 kg", O₂ made and O₂ breathed, and a sentence under them:
  "Empty is normal: the generators make what the crew breathe" only when the tanks are empty, the making covers the breathing and the forecast
  sees no trouble. When the tanks give the rest, or the air runs out, it says so and how long the air lasts. When CO₂ is what runs out first it gives no time for
  the O₂ (review: "the air lasts past 2 sols" under CABIN O₂ read as the O₂ ending).
- The Colony tab, Stores: "O₂ in tanks" beside the buffer gas (`cell` in `resources.json`, renamed from "Bottled O2"). The column has five lines, so
  clean and dirty water share one, "Water (dirty) 615 (0) kg". With a composter its row is the sixth and under "+1 more", as before.
- Made and used, a sol: water, food, buffer gas and spare parts too. They are the forecast's first sol (`SolFlows`), so they stand still; for spare parts
  the mean of the whole run. Spare parts say how much the pads can hold. Power has kW made and used in its own hover, kWh in the battery's.
- Hovers show up to 14 rows (8): the spare parts one was losing its last ones.
- Resources with a tank and still no row there: the ice and rock in dug soil (on the dig site's own card). Airtime has the Earth link cell.
- The forecast at 1,000 people takes as long as before (2.0 s against 2.1). Saves from before load.

Picture: `docs/shots/warm-noon/o2-hover.png`.
