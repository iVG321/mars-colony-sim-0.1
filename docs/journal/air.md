# Air chain (task: port the air chain to 0.1, 12-19)

Ported from the old game as numbers and design only (old repo = quarry). Tiered: each tier is cheaper per kg than the one below.

## What is in (data/buildings/air.json)
| Building | Tier | Makes | Power | Per unit | Build | Source |
|---|---|---|---|---|---|---|
| Oxygen unit | O2 T1 | 4.40 kg O2 a sol | 2.51 kW | 14 kWh/kg | kit 500 kg | old oxygen_plant_b; MOXIE (Hecht 2022) |
| Oxygen plant (double stack) | O2 T2 | 8.81 kg a sol | 3.21 kW | 9 kWh/kg | kit 700 kg | old oxygen_plant_mk2 (tier staircase) |
| Oxygen works | O2 T3 | 61.6 kg a sol | 17.5 kW | 7 kWh/kg | Mars-made: 700 parts, 1500 bricks, 60 polymer | old oxygen_works; MOXIE PI 2023 |
| Atmosphere processor | buffer T1 | 2.65 kg N2+Ar a sol at full run | 1 kW, spare power | 9.3 kWh/kg | kit 150 kg | old thin-air model (old game 9.4) |
| Gas works | buffer T3 | 26 kg a sol at full run | 6 kW, spare power | 5.7 kWh/kg | Mars-made: 600 parts, 800 bricks, 40 polymer | old gas_works (resized from 12 kW) |
| CO2 scrubber (amine) | CO2 T2 | 6.58 kg CO2 a day | 0.5 kW | 0.076 kW per kg/day (rack: 0.21) | kit 250 kg | old co2_scrubber_mk2; Collins solid amine |
| Air plant | CO2 T3 | 60 kg CO2 a day | 3.5 kW | 0.058 kW per kg/day | Mars-made: 500 parts, 600 bricks, 80 polymer | old air_plant (submarine amine plant) |
| Gas tank farm | store | 400 kg bottled O2, 300 kg buffer gas, with feed and valve | none | | kit 400 kg | old gas_tank_farm |

Laws (src/Laws): `co2_electrolysis` (2 CO2 -> 2 CO + O2, NIST enthalpies, efficiency per tier) and `air_separation`
(isothermal compression of 636 Pa air to 350 kPa over the compressor's efficiency, plus the CO2's sublimation heat over the
refrigerator's COP; NSSDC composition). Numbers in data/laws.json.

## How the O2 reaches the cabin (Ivo: nothing leaks freely into the cabin)
Maker -> its own O2 tank (bottled O2, one net with the base's reserve and the tank farm) -> its own O2 feed (life support, no power)
-> cabin, only while the cabin is under 19.2 kPa O2. The makers sit in the **homes** band (they fill tanks, they do not breathe for
anyone) and stop at 80% of the colony's O2 tanks (spine `o2_bottled fill_to_frac_by_band`), under the relief valves' 90%.
Why homes, not life support: with them in life support, a 4-crew grid with every air building standing gave the makers an equal
share against the heaters and the crew froze on sol 1. In homes, heaters, radiator pumps, scrubbers and the habitat O2 generators
go first and the tanks carry the cabin.
Buffer gas: the processor and gas works fill their own cylinders on spare power (research band); each carries a buffer valve (life
support) so the base's 1 kg/h valve is not the only door (it capped diluent at ~270 crew).

## Forecast and why
- Generic run-out clock: `resources.json runs_out / runs_out_then / runs_out_cell` on any stock. Buffer gas first:
  "Buffer gas runs out in about 50 sols, sol 70 at this rate: the cabin loses diluent with every leak and airlock cycle: build an
  atmosphere processor". Ships landing inside the run count (it only extrapolates the net draw past the run).
- Makers' why lines are the generic ones: "Oxygen stack at 26%, battery under homes floor", "Separation train off, battery under
  research floor", "eased to its targets: O2 feed 12%".

## Before / after
- Runner, dev_24crew with the ice chain (main f166152): habitat O2 generators 86-99%, CO2 racks 85% at 24 crew (each quarters'
  generator and rack only cover its own four bunks, so the margin is the base's 4 crew); the first crowded landing (28 on 24 bunks)
  suffocates everyone by sol ~180.
- After, same run plus 2 oxygen units, 2 double stacks, 3 amine scrubbers, 2 processors, a tank farm: 300 sols, 32 crew on 24 bunks,
  0 deaths, O2 19.2 kPa, CO2 0.40, buffer gas full (1,080 kg). Next walls there: spares (~sol 330), food (no grow modules placed).
- dev_50crew (new: 12 quarters, 9 Kilopowers, oxygen works + gas works + air plant standing): 260 sols, 50 -> 58 crew, 0 deaths;
  the oxygen works gives 30 of 43 kg O2 a sol at 55%, the air plant half the CO2. Next walls: spares ~sol 290, food ~sol 345.
- Economy view: before, "Buffer gas only comes from Earth" at every crew size, "Cabin diluent short" from 300 crew, "O2 vented" up
  to 511 kg a sol. After: no air rows to 1000 crew. The next wall it shows is **airlocks**: 3 needed at 50 crew, 1 stands, none
  buildable (the airlock has no build menu entry).
- 4-crew and tight starts to sol 100: 0 deaths, ledgers balance. Saves and build checks pass.

## Scale
Converters and stores only, nothing per colonist. 1000 bench (cloud, slower than Penka): main 0.97-0.98 ms/tick, branch
1.04-1.06 (+~7%). The cost is the five new kit resources: every resource gets a net on each of the bench's 250 sites (the ice job
saw the same per resource). The follow-up "skip nets with no store and no demand" would win back more than this.

## Models
Old air pass (reference/old-view/Models.Air.cs) copied into game/Models/Models.Air.cs, body only, baked once per look and
footprint: oxygen unit (single and twin), oxygen works, atmosphere processor (stack skid), gas works, air plant. New clean
placeholders: the amine scrubber's outdoor box, the gas tank farm's cylinder row. The cloud shot (software GL: colours brown)
is air/01-air-row-software-gl.jpg.

## Left out / for later
- Earth catalogue prices for the new kits (earth.json is the early-loop job's; 5 lines after it merges): until then the kits
  come only on pads (start_4crew gets one oxygen unit and one processor).
- No tier-2 atmosphere processor (old two-train upgrade): two tiers are enough for buffer gas.
- The crew quarters' O2 generator is 3.4 kg/day, its note says "twice the draw of its four bunks" but four crew draw 3.36.

## Buffer gas you can read (12-23)

Ivo, in play: the processor ran, its card said 0 kg, and nothing said how much the colony had or how far a filling room was. Every tank is on
one pipe and new gas goes where there is most space, so a processor's own bottle says nothing about the colony.

- A small building's HOLDS shows "Colony total" under its own tank (any pooled resource).
- The CABIN O₂ hover has the buffer gas in the tanks and its trend from the forecast (`StockTrends`).
- A room taking air (`RefillSnap`: a mended hole, a closed room opened) has an AIR GOING IN column: filled %, time left, each gas still to go in, and
  what the tanks are short of. Its map tag says "Filling with air, 33%" instead of "Hull holed".
- Empty tanks do not stall a refill: the rooms next door give the rest (checked with no buffer gas at the start: open after 8.7 h, against 5.4 h).
