# The mid game power ladder (12-21)

Why: the sol-300 hand-play died of power. The depot sold out by sol 24, the next launch a player can fill leaves at sol 665, and the only
reactor in the game was the starter unit, which nobody sold. Ivo's numbers: 40 kW for tier 2, about 500 kW for tier 3. Everything else
below is a lever, picked here.

## What a player gets
| | Built from | Gives | Opens |
|---|---|---|---|
| Tall wind turbine | 300 kg of parts (Mars steel through the workshop's parts bench) | about 3 kW on a usual night, 0.5 kW at noon | Wind researched: 6 lab hours, 1 sample |
| Surface reactor | a 6.6 t kit, 2 t of regolith for its berm | 40 kW, day and night, 6 h to start | Reactor 40 kW researched: 8 lab hours; then 60 MS at the depot or 45 on a launch |
| Fission plant | a 7 t core, 1 t of parts, a 90 m3 hole | 0 to 500 kW, by its panels, 24 h to start | Reactor 500 kW researched: 16 lab hours, 2 samples; then 100 MS at the depot or 70 on a launch |
| Reactor radiator panel | 600 kg of parts | 63 kW more from a fission plant within 40 m; eight for all 500 | the same research |

Numbers come from the old game (`reference/old-data/devices.json`: wind_turbine_mk2, kilopower, fission_plant, reactor_radiator), except the
turbine's 300 kg (the old 900 kg was a guess for an Earth refit; NASA's Mars turbine study gives about 60 W/kg) and the prices.

## How the reactors are sold
- **The depot restocks**: each ship of a window leaves a few things there as it passes (`earth.json depot.restock`). Small power and spares with
  every ship, a surface reactor with the ships of sols 120, 250 and 400, the first fission core with the ship of sol 400.
- **Research first**: `"for_kits": true` on a tech node's research means Earth sells its kits only once it is researched. Before, an Earth kit never waited.
- **Paying for it**: Earth's goals stopped at sol 60. Fourteen more run to a whole Mars year (steel, the tall turbine, everyone
  alive at 100, 150, 200, 300, 400 and 669, twelve, sixteen and twenty on Mars, each reactor), 245 MS in all.
- **Saving**: HALE-9 stops saying "spend it" 70 sols before the reactor reaches the depot and shows how much is saved instead.

## Rules added (both general, both data)
- A heat part may `serve` another kind (the panels). The plant's cap is the sum of its panels, worked out when the layout changes. Nothing per tick.
- A panel must stand within its `reach_m` of a plant, or the ghost is red with the reason.

## Safety (HALE-9)
Reactors keep 50 m from homes, shed their waste heat or are held back, ramp up from cold, and wear. Switching one off, or losing it, drops
the colony to the starter reactor, the battery and the bands: industry and research stop first, life support last.

## Results with PR 11 and PR 12 in (headless, HALE-9's hints followed)
- Normal start to sol 440: 20 of 20 alive, nobody dead, battery full. Turbine sol 74, reactor sol 204 (Mission Support goes to bunks first now).
  O2 slips from about sol 400 with 20 crew (13.7 kPa at 440); HALE-9 asks for a second oxygen unit at sol 438, which is late.
- Tight start to sol 365: 16 of 16 past sol 350, then all 16 die of CO2 with the battery empty. It researched the reactor but spent its Mission
  Support on tiles, batteries and spares and never held the 60.
- 1000 crew: 0.46 ms a tick.

## Results before those two
- Normal start: tall turbine running sol 73, reactor bought sol 150 and running sol 154, battery full from then on.
- With crew quarters placed at sol 251, 16 of 16 alive past sol 440. Without them everyone is lost at sol 332: the third ship's crew land with
  no bunks and the CO2 climbs. That is the bunks hint, fixed in its own job, not power.
- The reactor lost at sol 265 with 16 crew: nobody dead 80 sols later, rooms at 12 to 13 C, battery down to about 20% and 9% at the end.
- Fission: core bought sol 400 (only if the lab experiments are run, else 28 of 100 MS), plant standing sol 450. On one smelter its eight panels
  take hundreds of sols. Three panels give 189 kW, eight give 500.
- 1000 crew on two fission plants, 16 panels and 10 starter units: about 0.5 ms a tick (0.77 before, with 150 small units).

## Rough edges
- Old saves do not load: a new kit is a new resource, and a save fits only the layout of stores it was made with. The load screen says so.
- A reactor that stops and starts again comes back at full power: the ramp counts from when it was built (as before).
- The tall turbine shares the small one's model, bigger. The old lattice tower is not ported.
- Radiator panels do not wear or gather dust. Power past what the colony draws is simply lost.
- The depot drops a 7 t core in one capsule. A real one would be a cargo lander.
- `kilopower` moved to the Power node, so the starter unit no longer lights the 40 kW node by itself. The thorium node is still empty.
