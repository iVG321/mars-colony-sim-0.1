# Late oxygen, the tight start and the look ahead (12-22)

What still killed a colony after sol 300: oxygen on the normal start, power and then CO2 on the tight one, and behind both of them food, then water.

## Why
- **Normal start, O2.** The base and three crew quarters make 17 kg of O2 a day flat out, twenty people breathe 16.8, and wear and leaks take the rest.
  Everyone lands with the ship of sol 400 and the air slips about 3 kPa in 20 sols, because the rooms and tanks hold it up. HALE-9 looked at
  the air machines only once a death was inside its forecast. The spare oxygen unit lay in its crate from sol 0 and nothing named it.
- **The bot is shorter-sighted than the player.** It reads a 10-sol forecast (`--horizon` in the gate is only its report). The game reads 150.
- **Big colonies.** The look ahead was chosen once, at the load: over 50 crew 2 sols, else 150, and it kept that as the colony grew.
- **Tight start.** Short nights offered whatever the depot had that the account could pay, a 5 MS tile first, so 60 MS for the reactor never came
  together. The lab stood idle from about sol 60 with 55 MS or more of paid experiments nobody mentioned.
- **Food.** Twenty people eat 12.7 kg a sol and one greenhouse grows under one. The next ship after sol 400 lands about sol 830, the depot's one pallet was
  never restocked, and the deaths ahead named only that pallet. The grow kits lay on the pad and HALE-9 never offered them (playtest 12-22: all 20 starved at sol 514).
- **Water.** Nothing named the ice drill either. It lies on the pad on the normal start, and the tight start has none and could not buy one.

## What changed
| Item | From | What it does now |
|---|---|---|
| Air ahead | old fleet: "each wave's scrubber flies a ship ahead"; row new | `AirAhead` in `Advice/DeckDoom.cs`: machines against heads, here and on crew ships within 60 sols (`hints.json air_lead_sols`), 10% to spare. No forecast, so it is the same for 1000 crew. Homes in crates count for the ships behind them |
| Air from Earth | old founding cargo and catalogue prices (oxygen plant 12 MS, scrubber 10) | The sol-250 ship carries an oxygen unit and an amine scrubber for the sol-400 crew. Both are in the catalogue and at the depot (20 and 16 MS), restocked by the ships |
| Saving | new | With a reactor at the depot or within 70 sols, short nights save for it instead of buying tiles. Order: air, power when the nights are short, bunks, leads |
| Idle lab | new | While something is being saved for, HALE-9 offers the best paid experiment. Each pays once |
| Look ahead | new | `spine.json forecast`: 7,500 crew-sols a run, 150 sols at most, worked out each time. 200 crew see 37 sols, 1000 see 7. Routine runs take at most 0.3 of one core |
| Second smelter | old: a site that waits long for metal gets one more smelter | At the depot from the ship of sol 120 (32 MS). Offered when the sites want over 40 sols of steel. Old rule was a Mars-made one; here the kit is the Earth core |
| Food | old protein plant (12 kg a sol for 19 kW, catalogue 20 MS) | The depot sells one from the ship of sol 250 (36 MS), HALE-9 leads to it after the reactor. Each ship tops up one food pallet |
| Food or water running out | new | `hints.json stock_kinds`: the row offers the first building that makes it and is not there yet, then the depot's crate. The depot has one ice drill (11 MS) and one melter (7 MS), and the sol-250 ship brings one of each |
| Food and water of a big colony | as the spares clock | A short forecast is carried on at its own rate, with the cargo of ships on the way, and said from 60 sols ahead (`stock_lead_sols`) |
| The bot's spots | bug | `Spots.Find` ignored the ground, so the sim refused the site and the bot pressed the same button for tens of sols |
| Food card "0 kg (> 150 sols)" | bug | One greenhouse kept the store a few grams above nothing, so the clock never fired. Under half a day of everyone's need now counts as out (`spine.json out_days`) |
| "O2 tank empty" while the cabin is fine | bug | The bottled feeds only top the cabin up. No row while every room holds 95% of its target (`cabin_top_share`) |
| Bunk hint sells an inflatable while a ship brings quarters | bug | It names the ship and its sol when what is on its way covers the crew |
| Saving for bunks | lever | From 150 sols ahead, was 125: else the protein plant took the money for the sol-400 crew's home |
| Mars-made buildings | bug | HALE-9 offers the next one only when the last is up, since the steel in the stores is spoken for |

## HALE-9
- **O2**: 19.2 kPa in every room to sol 780 on both starts (13.7 and falling at 440 before). An oxygen unit adds 4.4 kg a sol for 2.5 kW.
- **CO2**: 0.40 kPa throughout. An amine scrubber takes 6.6 kg a day for 0.5 kW.
- **Pressure**: 56.9 kPa, unchanged. The buffer gas stays at its 450 kg.
- **Temperature**: homes 20 C. The protein plant's heat goes to Mars through its own radiators.
- **Water**: the protein plant drinks 12 kg a sol, so the store falls 13 to 16 a sol with twenty people. It stops at the food band's floor, long before
  the crew's share. Drill and melter bring up to 85 a sol and turn that round.
- **Power**: the plant draws 19 kW of the reactor's 40 and is cut before the homes.

## Results
Hint bot, the first button every six hours, a 10-sol forecast.

| | main 807e024 | here |
|---|---|---|
| Normal, sol 440 | 20 of 20, O2 13.7 kPa and falling | 20 of 20, O2 19.2 |
| Normal, sol 780 | playtest: 20 starved at sol 514 | 20 of 20, food 3.2 t, water 3.7 t |
| Tight, sol 360 | 16 of 16 dead of CO2 | 16 of 16 |
| Tight, sol 780 | - | 20 of 20, food 1.1 t, water 3.7 t |
| Reactor stands | sol 204 / never | about sol 125 / 126 |

1000 crew: 0.25 ms a tick, the same as main (three runs each, taken in turns). One look ahead of 7 sols at 1000 crew takes 2.9 s on a background thread.
`--check-build` and `--check-saves` pass, the ledgers balance every tick. Save format stays 19: new depot lines go at the end.

## Left
- At sol 700 the 150-sol look ahead shows no deaths on either start. Past that nothing was run. The food hangs on one protein plant, and the ship of about sol 830
  brings only what the player orders.
- The reactor comes about 80 sols earlier on the normal start, because experiments now pay for it. That is a pacing change to judge by playing.
- On the tight start the battery still touches empty round sol 100, before the reactor. Nobody died of it, there is little to spare.
- The tight start's twenty people sit on food that only just holds (about 1.1 t, falling under 1 kg a sol).
- After the reactor the bot spends on tiles nobody needs. The fission plant is never reached: 100 MS for the core.
- 3 to 8 spots south of the base stay out of the rovers' reach, not touched.
- **Hint code.** `DeckHints.cs` and `DeckDoom.cs` now hold air, power, homes, leads, food and water as separate rules that each decide what to save for. It works, but the
  next need should not be a seventh rule: turn them into one list of needs (what, by when, what makes it, what it costs) with one savings order.
