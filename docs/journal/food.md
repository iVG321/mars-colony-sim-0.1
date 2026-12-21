# The food ladder (12-21, cloud thread "Port the food ladder from the old game")

Ported from the old game's food chain as rules and numbers only (old repo = quarry; reference/old-data/devices.json and
constants.json greenhouse.*, reference/old-view/Models.Food.cs). Branch claude/project-thread-8mnw9d on main 3fdd055.

## What the old game had, and what came across
| old kind | what it was | here |
|---|---|---|
| salad_shelf | 2 m2 LED sub-module inside H1 | left out: 0.1 has no sub-modules |
| grow_module | T1 LED module, potatoes | kept, moved onto the crop law (0.54 -> 0.44 kg food/sol) |
| grow_module_large | T2 sunlit vault 40 m2, 8x5 | **Greenhouse** |
| grow_bay | T3 sunlit vault 60 m2, 8x9 | **Grow bay** |
| farm_hall | T4 Mars-made 400 m2 low vault, 24x20 | **Farm hall** (parts, bricks, polymer + 600 kg Earth core) |
| algae_bioreactor | sub-module probe | left out (sub-module) |
| algae_tanks | 4 kW spirulina shed | **Algae tanks** |
| protein_plant | 19.25 kW bacterial protein + fat | **Protein plant** |
| food_works | 137.5 kW, Mars-made from steel | **Food works** (parts, bricks, polymer + 800 kg Earth core) |

Old rules not carried: diet variety / protein ceiling (one food resource here), harvest cycles and tending as growth
(tending stays cosmetic), canopy ramp and wilting, plant air at 10 kPa with its own leak, crop cold/freeze, cut-outs,
needs_device gating (grow bay needed a running grow module), nutrient store. Each is a candidate for later, not needed to play.

## The crop law (src/Laws/Crop.cs, Rates.CropFlows, data/FORMAT.md "Crops")
- Biomass = area x PPFD x RUE (1.2 g/mol, old greenhouse.rue, Ivo 2026-11-15); harvest index splits food and residue.
- Photosynthesis as CO2 + H2O -> CH2O + O2: per kg biomass 1.466 kg Mars CO2 (intake) + 0.600 kg water in, 1.066 kg O2 out,
  into the building's own O2 tank (relief valve on its top), never the cabin.
- compost_share 0.9 (old nutrient_recovery): residue composted in the beds gives back its CO2 and water, so only food and 10%
  of the residue leave. Without it the farm hall filled the 500 kg waste bin in a few hundred sols and stopped.
- Light: LEDs (power in), sunlit (no power; run = sun x 2.05 umol/J x glazing 0.5 / 800 umol each tick, dust storms dim it),
  or fill LEDs (run = the gap under 300 umol, research band = spare power). The per-tick cost is one multiply per crop converter.

## Numbers (dev_food, a sol averaged, start season, 45 N)
- Grow module 0.45 kg food/sol for 2.2 kW (about 0.7 colonist).
- Greenhouse sun alone 0.29 kg/sol, grow bay 0.43, farm hall 2.85 (about 4.6 colonists); fill LEDs add up to 1.2 / 1.9 / 12 kg/sol at full.
- Algae tanks 0.71 kg/sol for 4 kW; protein plant 12 kg/sol for 19.25 kW (~19 colonists); food works 120 kg/sol for 137.5 kW.
- Reality check: Wheeler et al. (NASA BPC) best wheat ~24 g/m2/day edible; RUE 1.2 g/mol sits under the 1.6 ceiling; the
  greenhouse's sunlit ~7 g/m2/day edible through half-transmitting glazing. Solein-style protein: secondary sources put
  electrolysis at 18-30 kWh per kg of biomass; the plant's 40 kWh/kg and the works' 27 kWh/kg bracket it.

## HALE-9
- Found: dev_food (all plants on a 4-crew grid) drank the clean tanks to zero by sol 30 and all four crew died of thirst
  (the food band had no water floor). Fix: spine water_clean reserve_floor food 0.1. After: 60 sols, 0 deaths.
- Crop O2 goes to bottled tanks and reaches the cabin only through the base's O2 feed (to 19.2 kPa), so the cabin alarms
  read the same; CO2 comes from Mars air, not the cabin.

## Runs
- start_4crew 60 sols: 0 deaths, ledgers balance (same as main; the start has no food building standing).
- start_4crew 200 sols: 8 deaths, the same as main 3fdd055 (no player builds quarters before the second ship).
- dev_food 60 sols: 0 deaths, ledgers balance.
- 1000 bench (Release, cloud): three food buildings a copied site instead of the dummy grow room: 1.8-2.4 ms/tick;
  sunlit crops vs LED crops of the same count: within noise.

## Look
Shots in docs/shots/m1-food (Penka, real GPU). Game: `play.bat --scenario dev_food` stands the whole ladder up.

## Play check, headless (12-21)

Ivo asked whether it had been played. A mouse play on Penka was not possible (Godot ignores background clicks), so the check ran headless on the normal 4-crew start.

- Find 1: the normal start could not get a greenhouse at all. No kit on the pad, nothing in the orbital depot, and the next window lands about sol 830. Fix: the depot sells one greenhouse kit (22 MS) and one algae tanks kit (11 MS), levers in data/earth.json.
- Find 2: even with the kit, the greenhouse waited forever on 400 kg of bricks: 4 crew never staff the brick press. Fix: greenhouse and grow bay berms are bagged regolith from the digger (400 / 600 kg) instead of bricks. The farm hall keeps its bricks (it is the Mars-made late build).
- Result: start_4crew with the hint-following bot, greenhouse placed at the start, kit bought sol 1.5 (price set to 1 for the run): capsule down sol 4.0, built by sol 5, sunlit beds 43-47% at 13:00, fill lights 29% at 08:00, about 0.28 kg food a sol, 60 sols 0 deaths, ledgers balanced.
- At the real 22 MS the hint bot never saves up for it (it spends every MS on tiles and spares); a player who skips a couple of drops has it by about sol 10-20.
- Still seen: the fill lights stop on the research-band water floor in the storm (HALE-9 line), as noted above.
