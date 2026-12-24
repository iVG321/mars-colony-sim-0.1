# Storm wind (branch task/storm-wind, 2026-12-24)

Ivo: the wind builds up with a dust storm, for all the turbines; the number is ours to tune. The turbines' normal output is untouched. The small
tier 0 turbine and the new wind plant shape are not part of this.

## What it does

- `peak_wind` 1.3 in data/events.json, on the first storm; the repeats take it from there, so it is one number. A lever and a guess: Hartwick et al.
  2023 supports only the direction. 1 switches it off; under 1 the loader refuses.
- `Storm.cs`: `StormDepth` (0 to 1 and back, the ramp the sunlight and the panel dust already followed) now drives sunlight, dust and wind.
  `WindMastAt(t)` is the one place that asks for the wind at a time: the tick, the forecast's copy (it runs the tick) and the Power card's
  figure for a new turbine (`NightMadeW`) all use it. A repeat storm nobody has been told of is left out.
- `NightMadeW` now looks at the actual hours of the night the forecast looks at (this one while it is dark, else the next).
- A repeat storm gets the same peak wind however dark it is: its own depth counts, not its `peak_insolation`.
- Rated and cut-out speeds are as they were. At 1.3 no turbine reaches its rated speed (hub wind at 02:00: 14.1, 14.8 and 15.8 m/s).
- Rotors already turned with the cube root of their power. In a storm the spiral ran into the screen's limit (0.8 turns a second), because the limit
  did not count its slower gearing; now it does. Turns a second at 02:00, clear and at the peak: spiral 0.47 and 0.61, tall 0.61 and 0.80, wind plant
  0.42 and 0.55 (worked out from the rule and the measured power).
- The turbine's card says it from the storm's warning until the sky is clear: "A storm takes the sun and brings the wind. The turbines have waited
  for this. The panels have not." (data/hale.json, card `storm_wind`).
- No blurb was wrong: the wind plant's and the tech map's "strongest at night and in dust storms" only now came true.
- No new state; the save format stays 37.

## Measured (scratch probe, a colony with one of each)

| kW | clear 12:00 | clear 02:00 | clear sol | peak 12:00 | peak 02:00 | peak sol |
|---|---|---|---|---|---|---|
| Spiral | 0.21 | 1.12 | 0.58 | 0.46 | 2.47 | 1.27 |
| Tall | 0.54 | 2.94 | 1.52 | 1.19 | 6.46 | 3.33 |
| Wind plant | 1.69 | 9.17 | 4.74 | 3.73 | 20.15 | 10.41 |

A night in the storm (sol 14), spiral / tall / plant: the card 1.84 / 4.83 / 15.08, the forecast 1.87 / 4.90 / 15.28, what came 1.88 / 4.93 / 15.38 kW.

The first storm with the hint bot, battery at 03:00, against the same run with `peak_wind` 1:

| sol | 11 | 12 | 13 | 14 | 15 | 16 | 17 | 18 |
|---|---|---|---|---|---|---|---|---|
| tight, 1.0 | 20% | 20% | 20% | 20% | 20% | 20% | 20% | 20% |
| tight, 1.3 | 20% | 21% | 29% | 29% | 29% | 24% | 20% | 20% |
| normal, both | 90% | 87% | 94% | 94% | 94% | 95% | 90% | 87% |

The tight start has three turbines up by then: 6.3 kW at 03:00 becomes 10.2, so the bands above the floor get their power. The bot has no turbine on
the normal start before the storm, so nothing changes there.

![The tall turbine at the storm's peak, sol 14, with its card](storm-wind/turbine-in-the-storm.jpg)

## Checked

- tools/gate.ps1: both starts reach sol 300 with 0 deaths, build check and save check pass. A save made by main at sol 14, in the storm, loads and
  runs on.
- Card and rotor in the running game.

## Open

- `peak_wind` 1.3 is to be tuned by play.
- Frame times not measured (Ivo was playing). The sim's cost is one short sum over the storms a tick.
- On the normal start HALE-9 does not say that wind helps until a turbine stands; the build menu and the tech map do.
