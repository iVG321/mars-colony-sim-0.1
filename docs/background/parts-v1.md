# Parts v1: every building as a list of generic parts (2026-12-15)

Main at 4d0ed7d7. Report only: no game code or data changed. Diagram: [parts-grid.html](parts-grid.html) (open it in a browser; hover a row). Evidence for the rebuild: `docs/reviews/2026-12-15-rot-audit.md` on branch task/rot-audit.

## The parts list

**14 generic parts and 2 truly special pieces.** Each part carries a priority tag (life support > homes > food > industry > research, held in data).

| # | Part | One line |
|---|---|---|
| 1 | **Converter** | Turns inputs into outputs at a rate, by a named rate law. Covers recipes, standing loads, crops, scrubbers, plants, and the workshop and lab queues. |
| 2 | **Generator** | Makes power from sun, wind or fission. Fade, ramp and dust are its numbers. |
| 3 | **Store** | Holds one resource: tanks, piles, shelves, holds, cargo beds, and battery charge. |
| 4 | **Conduit** *(new)* | Carries resources between nets: cables, pipes, tubes, gas lines, hookups, the charger pad, the ice pipe. |
| 5 | **Air volume** | A pressurised volume with a leak. Joins a pool through hatches, or keeps its own air. |
| 6 | **Heat** | Thermal mass, walls, heater, radiator and freeze guard. |
| 7 | **Shield** | Areal mass against radiation: shell, mound, berm, piles, whipple. |
| 8 | **Place** *(was Bunks)* | Serves a crew need: sleep, mess, rec, wash, exercise, heal, shelter, vehicle seat. |
| 9 | **Work seat** *(was Crew slot)* | Wants crew hours: operate, tend, research, repair, drive. |
| 10 | **Wear** | Service life, breakdowns, spares per repair, chores, retire and recycle. |
| 11 | **Footprint** | Size; inside, outside or in a slot; clearances; site needs (ice sheet, slope); ports. |
| 12 | **Build** | Crates, local steel/brick/regolith, crew hours, unlock node, upgrade path; can assemble a vehicle. |
| 13 | **Sensor** *(new)* | Reads a value, raises an alarm, trips its host. Safety always beats the pecking order. |
| 14 | **Drive** *(was a special)* | Moves a vehicle: speed, energy per metre, range, reserve, driver, capabilities. |
| S1 | *Airlock cycle* | Truly special: a pump-down/vent/repressurise state machine that moves crew across the pressure line. |
| S2 | *Vehicle trip jobs* | Truly special: route planning, ice survey scans, digging pits, haul trips. |

**Fit:** 104 kinds checked: the 83 buildable kinds in `scenario_p0.json` `build`, plus the lander, habitat H1, colony map rooms, suit, 6 vehicles and 9 links.

- **97 fit the parts cleanly.**
  - 44 of them run on their data today.
  - 53 fit, but have a C# rule that decides for them today. That rule moves into the part's data or into the solver.
- **7 need a special:** the airlock and the 6 vehicles.

### What happened to the starting guess

| Guess | Verdict | Why |
|---|---|---|
| Converter | **kept**, widened | 57 kinds. Standing loads (a room's fans and lights, the comms mast) are converters with power in and heat out. The workshop's 44 recipes and the lab's experiments are a multi-recipe converter. |
| Power source (incl. battery) | **split** | The generator stays. The battery is a **Store** of charge. While power and charge are one part, every system keeps its own battery line (ten today, see below). As a store, the solver alone sets its reserve. |
| Store | **kept** | 45 kinds. Outpost parts already do this through `grid_role` (`OutpostPart.cs`). |
| Air volume | **kept** | Healthy simulator. Plant air (`own_air`, 10 kPa) is a field, not a new part. |
| Bunks | **widened into Place** | Bunks, mess, rec, medbay beds, wash, gym, the storm shelter and a pressurised rover's seats are one idea: a spot that serves a crew need. Earth's bunk count reads the sleep places. |
| Crew slot | **kept as Work seat** | Tending, research, workshop and driving are all crew hours a building wants. Build crew stays in Build. |
| Heat | **kept**, takes thermal | Walls (`wall_u` × `wall_area`) are heat loss, so thermal insulation moves here from Shield. |
| Shield (radiation/thermal) | **narrowed** to radiation | Every room has one (shell + mound + piles, `SimShielding.cs:56-61`). |
| Wear | **kept** | |
| Footprint | **kept** | |
| Kit/build cost | **kept as Build**, takes tiers | Upgrades (`upgrade`, `rank_with`) and `assembles` (vehicle kits) are build paths. |
| Specials: vehicle drive | **made a part (Drive)** | Speed, battery, range and capabilities are already data (`VehicleKind.cs`). The trip planning is the special. |
| Specials: airlock cycle | **kept special** | 571 lines of cycle state (`SimAirlock.cs`). No other kind moves crew across a pressure line. |
| Specials: reactor core | **killed** | Kilopower and fission plant are Generator (fade, ramp) + Heat (radiator cap) + Shield + Wear (service life) + Footprint (clearance). `Kilopower.cs` is 191 lines of numbers. Trips are events. |
| (missing) | **Conduit added** | The flow solver needs edges. Links are containers already. Their behaviour (carries, rating, loss, per-metre cost) is one part. |
| (missing) | **Sensor added** | Safety trips (H2, O2-high cut-out, freeze guard) must not be traded off by priority, so they cannot live in the solver. 33 kinds carry one. |

Merges I tried and rejected:
- **Sensor into a Converter control field.** A trip would then look like a want, and the solver could outbid it.
- **Footprint and Build into one "Site" part.** Build feeds the steel budget once a sol, while Footprint is read only at placement.

Either merge brings the count to 13 if Ivo prefers it.

---

## 1. Method

- **Data:** every entry in `data/devices.json`, with `extends` resolved, and every `build.*` entry in `scenario_p0.json`.
- **Generic C#:** the module classes registered by `[ModuleType]` (`sim-core/Modules/ModuleFactory.cs`), and every `is <Class>` type switch outside the readouts.
- **Named C#:** every string literal in `sim-core/` that names a kind or type. Advice and bot lines (`Readouts/`, `Playtest/`) are counted separately.

How each grid cell is marked:
- ● The part covers what the kind does from its data numbers. A physics class may run the law, but no C# rule decides for it.
- ◆ The part covers it, but today a C# rule makes the call: a gate, keep line, hold, count or ordering. That rule moves into the part's data or into the solver.
- ★ Truly special.

## 2. Building × part grid

Columns:

| Code | Part | Code | Part | Code | Part |
|---|---|---|---|---|---|
| CV | Converter | AV | Air volume | WS | Work seat |
| GN | Generator | HT | Heat | WR | Wear |
| ST | Store | SH | Shield | FP | Footprint |
| CD | Conduit | PL | Place | BD | Build |
| | | | | SN | Sensor |
| | | | | DR | Drive |
| | | | | SP | Special |

"Adv." counts the advice and bot lines that name the kind. There are 303 in all, and every one is a rule that knows a kind by name.

| Kind | CV | GN | ST | CD | AV | HT | SH | PL | WS | WR | FP | BD | SN | DR | SP | Fit | Advice/bot refs |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| **Air** | | | | | | | | | | | | | | | | | |
| `co2_scrubber` | ◆ |  |  |  |  | ● |  |  |  | ● |  | ● | ● |  |  | fits, C# rule moves | 15 |
| `co2_scrubber_mk2` | ● |  |  |  |  |  |  |  |  | ● |  | ◆ |  |  |  | fits, C# rule moves |  |
| `air_plant` | ● |  |  |  |  |  |  |  |  |  | ● | ● | ● |  |  | fits, data today | 1 |
| `oxygen_plant_pilot` | ● |  |  |  |  |  |  |  |  |  | ● | ● | ● |  |  | fits, data today |  |
| `oxygen_plant` | ◆ |  |  |  |  |  |  |  |  | ● | ● | ● | ● |  |  | fits, C# rule moves | 16 |
| `oxygen_plant_mk2` | ● |  |  |  |  |  |  |  |  |  |  | ◆ |  |  |  | fits, C# rule moves |  |
| `oxygen_works` | ● |  |  |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, data today | 1 |
| `atmosphere_processor` | ◆ |  | ● |  |  | ● |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 2 |
| `atmosphere_processor_mk2` | ● |  |  |  |  | ● |  |  |  |  |  | ◆ |  |  |  | fits, C# rule moves |  |
| `gas_works` | ● |  |  |  |  | ● |  |  |  |  | ● | ● |  |  |  | fits, data today | 1 |
| `sabatier` | ◆ |  | ● |  |  |  |  |  |  |  | ● | ● | ● |  |  | fits, C# rule moves |  |
| `heater` |  |  |  |  |  | ◆ |  |  |  | ● |  | ● | ● |  |  | fits, C# rule moves | 4 |
| `cabin_radiator` |  |  |  |  |  | ● |  |  |  |  | ● | ◆ |  |  |  | fits, C# rule moves | 2 |
| `radiator_field` |  |  |  |  |  | ● |  |  |  |  | ● | ◆ |  |  |  | fits, C# rule moves | 1 |
| `airlock` | ● |  | ● |  | ● | ● |  |  | ● |  | ● | ● | ● |  | ★ | needs a special | 14 |
| **Water** | | | | | | | | | | | | | | | | | |
| `water_recycler` | ● |  | ● |  |  |  |  |  |  | ● |  | ● | ● |  |  | fits, data today | 2 |
| `water_recovery` | ● |  | ● |  |  | ● |  |  |  |  | ● | ● | ● |  |  | fits, data today | 7 |
| `water_works` | ● |  | ● |  |  | ● |  |  |  |  | ● | ● | ● |  |  | fits, data today | 4 |
| `water_tank_farm` | ◆ |  | ● |  |  | ● |  |  |  |  | ● | ● | ● |  |  | fits, C# rule moves | 10 |
| `water_cistern` |  |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, data today | 2 |
| `ice_melter` | ◆ |  |  |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 1 |
| **Power** | | | | | | | | | | | | | | | | | |
| `solar_tile` |  | ● |  |  |  |  |  |  |  | ● | ● | ● |  |  |  | fits, data today | 5 |
| `regolith_panel` |  | ● |  |  |  |  |  |  |  | ● | ● | ◆ |  |  |  | fits, C# rule moves | 4 |
| `solar_array` |  | ● |  |  |  |  |  |  |  | ● | ● | ◆ |  |  |  | fits, C# rule moves | 6 |
| `presupply_array` |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  |  | fits, data today |  |
| `wind_turbine` |  | ● |  |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, data today | 2 |
| `wind_turbine_mk2` |  | ● |  |  |  |  |  |  |  |  |  | ◆ |  |  |  | fits, C# rule moves |  |
| `wind_plant` |  | ● |  |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, data today | 1 |
| `kilopower` |  | ◆ |  |  |  | ● | ◆ |  |  | ● | ◆ | ◆ |  |  |  | fits, C# rule moves | 8 |
| `fission_plant` |  | ◆ |  |  |  | ◆ | ● |  |  | ● | ◆ | ◆ |  |  |  | fits, C# rule moves | 7 |
| `reactor_radiator` |  |  |  |  |  | ◆ |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves |  |
| `regolith_wall` |  |  |  |  |  |  | ● |  |  |  | ● | ● |  |  |  | fits, data today | 2 |
| `battery_bank` |  |  | ◆ |  |  |  |  |  |  | ● | ◆ | ● |  |  |  | fits, C# rule moves | 7 |
| `battery_bank_mk2` |  |  | ● |  |  |  |  |  |  |  |  | ◆ |  |  |  | fits, C# rule moves |  |
| `battery_hall` |  |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, data today | 3 |
| `rover_charger` |  |  |  | ◆ |  |  |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 2 |
| **Food** | | | | | | | | | | | | | | | | | |
| `salad_shelf` | ◆ |  | ● |  |  |  |  |  | ● |  |  | ● | ● |  |  | fits, C# rule moves | 5 |
| `grow_module` | ◆ |  | ● | ● | ● | ● | ● |  | ● |  | ◆ | ● | ● |  |  | fits, C# rule moves | 3 |
| `grow_module_large` | ◆ |  | ● | ● | ◆ | ● | ● |  | ● |  | ● | ◆ | ● |  |  | fits, C# rule moves | 4 |
| `grow_bay` | ◆ |  | ● | ● | ◆ | ● | ● |  | ● |  | ● | ◆ | ● |  |  | fits, C# rule moves | 3 |
| `farm_hall` | ◆ |  | ● | ● | ◆ | ● | ● |  | ● |  | ● | ◆ | ● |  |  | fits, C# rule moves | 4 |
| `algae_tanks` | ◆ |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 3 |
| `protein_plant` | ◆ |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 3 |
| `food_works` | ◆ |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 8 |
| **Industry** | | | | | | | | | | | | | | | | | |
| `workshop` | ◆ |  | ◆ |  | ● | ● | ● |  | ● |  | ● | ● | ● |  |  | fits, C# rule moves | 17 |
| `supply_works` | ◆ |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 1 |
| `polymer_plant` | ◆ |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 1 |
| `polymer_works` | ◆ |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 1 |
| `regolith_smelter` | ◆ |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 6 |
| `metal_shop` | ◆ |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, C# rule moves | 2 |
| `brick_press` | ● |  | ● |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, data today | 1 |
| `science_lab` | ◆ |  |  |  | ● | ● | ● |  | ● |  | ● | ● | ● |  |  | fits, C# rule moves | 9 |
| `comms_mast` | ● |  |  |  |  |  |  |  |  |  | ● | ● |  |  |  | fits, data today |  |
| **Homes** | | | | | | | | | | | | | | | | | |
| `colony_base` | ● |  | ● |  | ● | ● | ● | ● |  |  | ● | ● | ● |  |  | fits, data today | 1 |
| `lander` | ● | ● |  | ● | ● | ● | ● |  |  |  | ● | ● | ● |  |  | fits, data today |  |
| `habitat_h1` | ● | ● | ● |  | ● | ● | ● | ● |  |  | ● | ● | ● |  |  | fits, data today |  |
| `habitat_probe` | ● |  |  |  | ● | ● | ● | ◆ |  |  | ● | ● | ● |  |  | fits, C# rule moves | 1 |
| `habitat_8` | ● |  |  |  | ● | ● | ● | ◆ |  |  | ● | ● | ● |  |  | fits, C# rule moves | 1 |
| `habitat_inflatable` | ● |  |  |  | ● | ● | ● | ◆ |  |  | ● | ● | ● |  |  | fits, C# rule moves | 1 |
| `habitat_hall` | ● |  |  |  | ● | ● | ● | ◆ |  |  | ● | ● | ● |  |  | fits, C# rule moves | 1 |
| `habitat_vault` | ● |  |  |  | ● | ● | ● | ◆ |  |  | ● | ● | ● |  |  | fits, C# rule moves | 1 |
| `medbay` | ● |  |  |  | ● | ● | ● | ● |  |  | ● | ● | ● |  |  | fits, data today |  |
| `wash_station` | ● |  |  |  | ● | ● | ● | ● |  |  | ● | ● | ● |  |  | fits, data today | 1 |
| `gym` | ● |  |  |  | ● | ● | ● | ● |  |  | ● | ● | ● |  |  | fits, data today |  |
| `hub_small` | ● |  |  |  | ● | ● | ● | ● |  |  | ● | ● | ● |  |  | fits, data today |  |
| `storm_bunker` | ● |  | ● |  | ● | ● | ● | ◆ |  |  | ● | ● |  |  |  | fits, C# rule moves |  |
| `passage` | ● |  |  |  | ● | ● | ● |  |  |  | ● | ● | ● |  |  | fits, data today |  |
| `corridor` | ● |  |  |  | ● | ● | ● |  |  |  | ● | ● | ● |  |  | fits, data today | 2 |
| `tube_joint` |  |  |  | ● |  |  |  |  |  |  | ● | ● |  |  |  | fits, data today | 1 |
| `pressure_shell` |  |  |  |  | ● |  |  |  |  |  |  | ● |  |  |  | fits, data today |  |
| **Mining** | | | | | | | | | | | | | | | | | |
| `ice_drill` | ● |  | ● |  |  |  |  |  |  |  | ◆ | ● |  |  |  | fits, C# rule moves | 41 |
| `outpost_solar` |  | ● |  |  |  |  |  |  |  |  |  | ● |  |  |  | fits, data today |  |
| `outpost_battery` |  |  | ● |  |  |  |  |  |  |  |  | ● |  |  |  | fits, data today |  |
| `outpost_wind` |  | ● |  |  |  |  |  |  |  |  |  | ● |  |  |  | fits, data today |  |
| `outpost_ice_store` |  |  | ● |  |  |  |  |  |  |  |  | ● |  |  |  | fits, data today |  |
| `ice_mine` | ● |  | ● |  |  |  |  |  |  | ● | ◆ | ● |  |  |  | fits, C# rule moves | 13 |
| `ice_mine_mk2` | ● |  | ● |  |  |  |  |  |  | ● | ◆ | ● |  |  |  | fits, C# rule moves | 8 |
| `ice_well` | ● |  | ● |  |  |  |  |  |  | ● | ◆ | ● |  |  |  | fits, C# rule moves | 13 |
| `ice_pipeline` |  |  |  | ◆ |  | ● |  |  |  | ● | ● | ◆ |  |  |  | fits, C# rule moves | 11 |
| `mine_ice_bin` |  |  | ● |  |  |  |  |  |  |  |  |  |  |  |  | fits, data today |  |
| `mine_spoil_heap` |  |  | ● |  |  |  |  |  |  |  |  |  |  |  |  | fits, data today |  |
| `well_tank` |  |  | ● |  |  |  |  |  |  |  |  |  |  |  |  | fits, data today |  |
| **Vehicles** | | | | | | | | | | | | | | | | | |
| `rover_kit` |  |  |  |  |  |  |  |  |  |  | ● | ◆ |  |  |  | fits, C# rule moves |  |
| `crew_rover_kit` |  |  |  |  |  |  |  |  |  |  | ● | ◆ |  |  |  | fits, C# rule moves | 2 |
| `survey_rover_kit` |  |  |  |  |  |  |  |  |  |  | ● | ◆ |  |  |  | fits, C# rule moves |  |
| `hauler_kit` |  |  |  |  |  |  |  |  |  |  | ● | ◆ |  |  |  | fits, C# rule moves |  |
| `pressurised_rover_kit` |  |  |  |  |  |  |  |  |  |  | ● | ◆ |  |  |  | fits, C# rule moves |  |
| `regolith_excavator` |  |  |  |  |  |  |  |  |  |  | ● | ◆ |  |  |  | fits, C# rule moves | 1 |
| `rover_frame` | ● |  | ● |  |  |  |  |  | ● | ● |  |  |  | ● | ★ | needs a special |  |
| `crew_rover` | ● |  | ● |  |  |  |  |  | ● | ● |  |  |  | ● | ★ | needs a special |  |
| `pressurised_rover` |  |  | ● |  | ● | ● |  | ● | ● |  |  |  |  | ● | ★ | needs a special |  |
| `survey_rover` |  |  | ● |  |  |  |  |  |  |  |  |  |  | ● | ★ | needs a special |  |
| `hauler` |  |  | ● |  |  |  |  |  |  |  |  |  |  | ● | ★ | needs a special |  |
| `regolith_digger` | ● |  | ● |  |  |  |  |  |  | ● |  |  |  | ● | ★ | needs a special |  |
| `suit` | ● |  | ● |  | ● | ● |  |  |  | ● |  |  | ● |  |  | fits, data today | 2 |
| **Links** | | | | | | | | | | | | | | | | | |
| `tube_links` |  |  |  | ● | ● |  |  |  |  |  |  |  |  |  |  | fits, data today |  |
| `power_cable` |  |  |  | ● |  |  |  |  |  |  |  |  |  |  |  | fits, data today |  |
| `ground_cable` |  |  |  | ● |  |  |  |  |  |  |  |  |  |  |  | fits, data today | 1 |
| `hv_ground_cable` |  |  |  | ● |  |  |  |  |  |  |  |  |  |  |  | fits, data today |  |
| `reactor_feeder` |  |  |  | ● |  |  |  |  |  |  |  |  |  |  |  | fits, data today |  |
| `steel_hv_line` |  |  |  | ● |  |  |  |  |  |  |  | ● |  |  |  | fits, data today |  |
| `water_pipe` |  |  |  | ● |  |  |  |  |  |  |  |  |  |  |  | fits, data today |  |
| `gas_line` |  |  |  | ● |  |  |  |  |  |  |  |  |  |  |  | fits, data today |  |
| `heat_loop` |  |  |  | ● |  |  |  |  |  |  |  |  |  |  |  | fits, data today |  |

## 3. What each kind really does

The C# column lists files under `sim-core/`. Line numbers are on main 4d0ed7d7.

| Kind | What it really does | C# behind it (sim-core/) |
|---|---|---|
| `co2_scrubber` | Base submodule: takes CO2 out of the cabin at its rating, 10% standby. Life tier. Breaks and waits for a spare. Earth counts its rating as room for new crew. | Scrubber.cs; Sim.cs:785; SimArrivals.cs:132, 259 (rating counted); SimPlantRepair.cs:11 |
| `co2_scrubber_mk2` | Refit tier 2 in place: 6.6 kg a sol on 500 W. | SimDeviceTiers.cs:124 (refit), :194 (retire) |
| `air_plant` | Tier-3 outdoor scrubber: 60 kg a sol on 3.5 kW. Ranks with the scrubbers. | data only (generic co2_scrubber type) |
| `oxygen_plant_pilot` | Small CO2-to-O2 plant (half rate). Switches on a band on the cabin's O2. | OxygenPlant.cs |
| `oxygen_plant` | CO2 electrolysis to O2, 14 kWh/kg, CO vented. Runs on a band on inspired O2. Asks spare power when the O2 store runs short. Earth counts it at full rating, switched on or not. | OxygenPlant.cs; Sim.cs:783-784; SimSparePower.cs:88; SimArrivals.cs:133 |
| `oxygen_plant_mk2` | Refit: double rate, 9 kWh/kg. | SimDeviceTiers.cs:124 |
| `oxygen_works` | Tier-3 O2 plant: 2.5 kg/h at 7 kWh/kg. | data only |
| `atmosphere_processor` | Compresses Mars air into buffer gas cylinders on spare power. Rate capped by its own radiator. Own battery line 60%, may draw the battery to 30%. | AtmosphereProcessor.cs; SimAtmosphere.cs:66 (gate); Sim.cs:792 (asks first) |
| `atmosphere_processor_mk2` | Refit: 2 kW, twice the radiator. | SimDeviceTiers.cs:124 |
| `gas_works` | Tier-3 buffer gas plant, 12 kW. | data only (atmosphere_processor type) |
| `sabatier` | CO2 + water to O2 + methane on spare power. Own line 60%. O2 to the cabin below 130 Pa, else to the store. Keeps a 450 kg water reserve. H2 alarm and trip. | SabatierPlant.cs; SimSabatier.cs:51 (gate), :57 (O2 route); SimCover.cs:40; SimGasSafety.cs:130 |
| `heater` | Room heater on a band (19.5-22 C). Life tier on the cabin cold clock, occupied rooms first. Breaks. | HeatDevices.cs; SimPowerRoles.cs:49, 122, 140; SimWinterHeat.cs:31; SimMothball.cs:93 |
| `cabin_radiator` | Pumped radiator, 24 m2, rejects cabin heat above 22 C for 250 W. Its site pulls life-support crew first. | SimCabinRadiator.cs:22; SimCrews (site_crew, blocking) |
| `radiator_field` | Tier-3 radiator, 288 m2, 3 kW. | SimCabinRadiator.cs:22 |
| `airlock` | Chamber + 4 suitports. Pump-down, vent and repressurise cycles. Gas lost to outside goes on the ledgers. Crew queue at ports. Own heater. | SimAirlock.cs:268, 314, 507 (571 lines); AirlockUnit.cs; SimLeaks.cs:177 |
| `water_recycler` | Lander/base distiller: 2 kg batches, 93.5% back, brine tray dries at 0.2 kg/h. The tray caps clean water at ~71 kg a sol. | WaterRecycler.cs; SimWaterLoop.cs:425, 502, 532 |
| `water_recovery` | Outdoor distiller 3.4 kg/h with brine tank and dryer. Freeze heater on a band; harm clock freeze. | WaterRecycler.cs:42; SimWaterLoop.cs:369, 612 |
| `water_works` | Tier-3 distiller, 82 kg/h, own radiator. | data only (water_recovery type) |
| `water_tank_farm` | 1,000 kg clean + 250 kg dirty, insulated and bermed. Freeze heater. Pumps move water at its own private lines (clean under 150 kg -> 200; dirty over 100 -> 60). | WaterUnits.cs:44-48, 234 |
| `water_cistern` | Passive 1,000 kg clean water store. | data only (probe) |
| `ice_melter` | Melts pile ice into the dirty tank. Stops at 90% dirty fill; then the rover stops digging. | SimProcessMachines.cs:204 (dirty_fill_max); SimRoverFetch.cs:86 |
| `solar_tile` | 10 m2 panel, 1,075 W rated. Dust; cleaning chore. | SolarTile.cs; SimPanelCleaning |
| `regolith_panel` | Mars-made panel: Earth cell pack + regolith frame carried from the heap. Cover 0.75. | SimRegolithPanels.cs:43, 102 |
| `solar_array` | 500 m2 block. Its site takes regolith-panel cell packs off the shelf. | SimSolarArray.cs:7, 25 |
| `presupply_array` | Map-placed 440 m2 array, landed before the crew. | SolarTile.cs |
| `wind_turbine` | Wind curve: cut-in 3, rated 16, cut-out 40 m/s. | GenericGenerator.cs (data only) |
| `wind_turbine_mk2` | Refit to a 30 m steel tower. | SimDeviceTiers.cs:124 |
| `wind_plant` | Tier-3 wind, 22 m rotor, 50 m hub. | GenericGenerator.cs |
| `kilopower` | 40 kW fission: fades, 6 h ramp, 10-year life, trips. Waste heat to its radiator. Crew clearance dose check; plans its own regolith walls. | Kilopower.cs:157; Sim.cs:1454-1477 (clearance); SimKilopowerWalls.cs:19; SimIncidents.cs:192 |
| `fission_plant` | 500 kW fission, emplaced shield, 50 m clearance. Output capped by the radiator panels standing. Plans and lays its panels. | SimFissionPlant.cs:20, 71, 83; Kilopower.cs |
| `reactor_radiator` | 120 m2 panel; its plant counts it. | SimFissionPlant.cs:103 |
| `regolith_wall` | Wall segment that cuts the kilopower's dose. Bricks optional. | RegolithWall.cs; SimKilopowerWalls.cs:6 |
| `battery_bank` | 50 kWh, 10 kW in/out, 90% round trip. Clearance from air intakes. Every system reads its % for its own line. | BatteryBank.cs; Sim.cs:1454; SimPowerGates.cs:10 |
| `battery_bank_mk2` | Refit: 100 kWh. | SimDeviceTiers.cs:124 |
| `battery_hall` | Tier-3 battery, 1 MWh. | data only (battery_bank type) |
| `rover_charger` | Pad that charges a docked vehicle, 3 kW. Own line 50%. Jumps the spare queue when clean water is short. | SimpleDevices.cs:37; SimRover.cs:472; SimCover.cs:43 |
| `salad_shelf` | Grow shelf in a room slot: crop, lights, 6-sol cycle, 0.25 h/sol tending, dies after 5 sols starved. | Greenhouse.cs:180, 220, 247; SimFoodStack.cs:95, 196 |
| `grow_module` | 20 m2 LED greenhouse room, 15-sol cycle, 1 h/sol tending. Cut-outs and O2-high alarm required. Lamps on a 50% line, dimmed by cabin heat. May be placed only with 5.4 kW of panels standing. | SimGreenhouse.cs:74, 135-142; SimPowerNeeds.cs:10; SimFoodStack.cs:29 (hookups) |
| `grow_module_large` | Sunlit glazed greenhouse with its own plant air at 10 kPa. Walls from local bricks. | SimPlantAir.cs:14, 42; SimGreenhouse.cs |
| `grow_bay` | 60 m2, 12 shelf slots + a bioreactor slot. Needs water recovery standing. | SimGreenhouse.cs; SimFoodStack.cs:109 |
| `farm_hall` | 400 m2 hall, 8 seats, 20 beds. Plant air filled slowly. | SimPlantAir.cs:27 |
| `algae_tanks` | Spirulina from CO2 + water, 4 kW. Makes while the pantry holds under 30 sols. | SimProcessMachines.cs:217 (keep_sols); SimPowerGates.cs:49 |
| `protein_plant` | Gas-fed bacterial protein + fat, 19 kW. Keep line 30 sols. Spare line 60%. | SimProcessMachines.cs:217; SimPowerGates.cs:49-75 |
| `food_works` | Tier-3 protein works, 138 kW. | SimProcessMachines.cs:217; SimPowerGates.cs:49-75 |
| `workshop` | 2 seats. Queue of 44 recipes (spares into parts, kits, items) by rank, with holds for earlier and for saving. Repairs; shelf targets; hull patches. | SimWorkshop.cs:105, 111, 123, 159, 233; SimWorkshopItems.cs:86; SimHullPatch.cs:34 |
| `supply_works` | Consumables from waste + polymer. Takes polymer before the workshop under 30 sols of supplies. Keep 60 sols. | SimProcessMachines.cs:424 (first_call), :217 |
| `polymer_plant` | CO2 + water to polymer + O2. Keep 25 kg. Spare line 60%. | SimProcessMachines.cs:217; SimPowerGates.cs:49 |
| `polymer_works` | Tier-3 polymer, keep 100 kg. | SimProcessMachines.cs:217 |
| `regolith_smelter` | Regolith to iron + slag + O2. Spare line 60%, held for the night. | SimPowerGates.cs:49, 56, 75 |
| `metal_shop` | Iron to steel. | SimPowerGates.cs:49 |
| `brick_press` | Regolith to bricks; stops at a full stack. | SimProcessMachines.cs:255 |
| `science_lab` | 1 seat. Experiments draw water, give research points and tech unlocks. Bench runs only with battery >= 50%, stops at 40%: a 10th battery line. | ScienceLab.cs:155, 285; SimTechMap.cs:35 |
| `comms_mast` | Draws 300 W, heat out. Nothing else. | data only (probe) |
| `colony_base` | Hub room holding the base's life support (battery, scrubber, recycler, compressor, condensers, O2 generator). Anchors shared air. Mess. Whipple shield. | ProgressionRules.cs:19; SimMapRoles.cs:28 |
| `lander` | Starting cabin: 8 kW reactor, heat exchanger, command. Hookup feeder. Temporary base. | Reactor.cs; SimGround.cs:58 |
| `habitat_h1` | Map habitat: 4 bunks, roof array and battery, lights, fan, water lines. | data only |
| `habitat_probe` | 4 bunks + mess. | SimMapRoles.cs:89, 100; SimArrivals.cs:124, 234 |
| `habitat_8` | 8 bunks. | SimArrivals.cs:124, 234 |
| `habitat_inflatable` | 32 bunks + mess; shell in the kit. | Sim.cs:1432; SimArrivals.cs:124 |
| `habitat_hall` | 64 bunks + mess; Mars-steel barrel (steel node). | SimArrivals.cs:124; SimWorkshop.cs:159 (saves steel) |
| `habitat_vault` | 128 bunks + mess under 2 m of regolith. | SimShielding.cs:60; SimWorkshop.cs:159 |
| `medbay` | 4 beds counted as bunks. Equipment draws power. Heals nobody: no C# reads it. | none |
| `wash_station` | 2 seats; hygiene need 1 h a sol; 5.4 kg/h of water to the dirty tank. | SimCrewNeeds.cs (data driven) |
| `gym` | Map room: exercise need 2 h a sol. | SimCrewNeeds.cs (data only) |
| `hub_small` | Map junction room with rec space. | data only |
| `storm_bunker` | Buried pod for 4 crew, 72 h: sealed loop (O2 charge, CO2 absorber, water), regolith cages. Stay starts on a solar storm. | StormBunker.cs:76, 105; SimBunker.cs:56, 110 |
| `passage` | Small pressurised link room. | data only |
| `corridor` | Pressurised corridor between modules. | data only |
| `tube_joint` | 4-way joint for tubes; a node, no hatch. | SimTubes.cs:114; SimTubeReach.cs:93 |
| `pressure_shell` | Item: a 20 m3 shell for buildings or vehicles; 20 spares at the workshop. | Sim.cs:1426 |
| `ice_drill` | Drills ground ice on a deposit, 9.6 kW. Fitted parts (solar, battery, wind, ice store) make its own small grid. | SimOutpostGrid.cs:184; SimIceUnderDrills.cs:16 |
| `outpost_solar` | Fitted part, grid_role solar. | OutpostPart.cs |
| `outpost_battery` | Fitted part, grid_role store. | OutpostPart.cs |
| `outpost_wind` | Fitted part, grid_role generator. | OutpostPart.cs |
| `outpost_ice_store` | Fitted hold for 1 t of ice. | OutpostPart.cs; SimOutpostGrid.cs:68 |
| `ice_mine` | Open pit on a mapped ice sheet: ice + spoil into bins and a heap. Wears. | SimIceMine.cs:63, 206, 291 |
| `ice_mine_mk2` | Bigger pit, 3 bins. | SimIceMine.cs:206 |
| `ice_well` | Melts ground ice in place into a well tank. | SimIceMine.cs:206 |
| `ice_pipeline` | Pump + laid pipe (4 kg steel a metre), trace heating, freezes and thaws. Takes steel from the pile directly, outside the workshop. | SimIceMine.cs:109, 126, 206 |
| `mine_ice_bin` | Fitted hold, 3 t ice. | OutpostPart.cs |
| `mine_spoil_heap` | Fitted hold, 20 t regolith. | OutpostPart.cs |
| `well_tank` | Fitted hold, 2 t dirty water. | OutpostPart.cs |
| `rover_kit` | Kit the crew assemble into a rover frame. | SimRoverKit.cs:9 |
| `crew_rover_kit` | Kit -> crew rover. | SimRoverKit.cs:9 |
| `survey_rover_kit` | Kit -> survey rover. | SimRoverKit.cs:9 |
| `hauler_kit` | Kit -> hauler. | SimRoverKit.cs:9 |
| `pressurised_rover_kit` | Kit -> pressurised rover. | SimRoverKit.cs:9 |
| `regolith_excavator` | Kit -> driverless regolith digger. | SimRoverKit.cs:9 |
| `rover_frame` | Crewed rover: battery, O2 and water tanks, drill. Digs ice, hauls, builds, tows, taxis. | SimRover.cs (1,714 lines):470, 605, 760; SimRoverFetch.cs; SimRoverHaul.cs |
| `crew_rover` | Crewed rover with a blade: plows, hauls, tows. | SimRover.cs; SimVehicleDig.cs |
| `pressurised_rover` | Crewed, own cabin air and heat; survey, taxi, tow. | SimVehicleCabin.cs:96; SimRover.cs |
| `survey_rover` | Driverless: scans for ice. | SimVehicles.cs:281 (SurveyJob) |
| `hauler` | Driverless: 5 t of ice or regolith per haul. | SimVehicles.cs:343 (HaulJob) |
| `regolith_digger` | Driverless: digs pits to a 15 t stock target. | SimVehicleDig.cs |
| `suit` | Wearable: O2 tank, regulator, swing bed, fan, battery pack, sublimator, purge valve, leak. | SimSuitLife.cs:92 |
| `tube_links` | Pressurised tube: air, power, water. | SimTubes.cs |
| `power_cable` | Power. | SimCables.cs |
| `ground_cable` | 6 kW rating, line loss. | SimCablePower.cs |
| `hv_ground_cable` | 30 kW at 1 kV. | SimCablePower.cs |
| `reactor_feeder` | Prelaid 10 kW feeder. | SimFeeder.cs |
| `steel_hv_line` | 30 kW line of Mars steel, 1 kg a metre. | SimCablePower.cs |
| `water_pipe` | Clean and dirty water nets. | SimTopology.cs |
| `gas_line` | Buffer gas and O2 reserve nets. | SimTopology.cs |
| `heat_loop` | Heat net. | SimTopology.cs |

## 4. What does not fit

**New parts needed** (already in the list above):

| Proposed part | What it does | Kinds that need it |
|---|---|---|
| **Conduit** | Carries a resource between two nets or plugs, with a rating (max flow), a loss (line resistance, leak) and a per-metre build cost. The solver's edges. | 9 links, `tube_joint`, `rover_charger` (grid to a docked vehicle), the lander's and greenhouses' hookups (`SimFoodStack.cs:29`, `SimFeeder.cs`), `ice_pipeline` |
| **Sensor** | A reading with an alarm band and a trip band. Its action is to alarm, cut its host, or vent. It names the harm clock it guards. Never traded by priority. | 33 kinds: greenhouse cut-outs and O2-high alarm, Sabatier H2 trip (`SimGasSafety.cs:130`), freeze guards on outdoor water units, every room's sensor array, life support's harm clocks (`SimPowerRoles.cs` reads `harm_clock`) |
| **Drive** | Moves a container: speed, rolling resistance, drive efficiency, hotel power, range, reserve share, driver (crew or none), capabilities. | 6 vehicles |

**Truly special:**

| Special | Why it cannot be generic | Where |
|---|---|---|
| **Airlock cycle** | It is a state machine of crew and gas together. Each step decides who stands where at what pressure: queue at a port, pump down, vent, open the hatch, repressurise. The gas it loses goes to the ledgers. The parts underneath are generic: chamber = Air volume, pump = Converter, heater = Heat, crew time = Work seat. The cycle itself is not a flow. | `SimAirlock.cs` (571 lines):268, 314, 507; `AirlockUnit.cs`; `SimLeaks.cs:177` |
| **Vehicle trip jobs** | Route planning (Dubins turns, lanes), ice survey scans, pit digging, haul trips and build assists are plans over time and space, not rates. A trip posts its wants (charge, a driver's hours, cargo room) to the solver like any part, but choosing the trip stays code. | `SimRover.cs` (1,714 lines), `SimVehicles.cs` (465), `SimVehicleDig.cs`, `SimRoverLane.cs`, `Dubins.cs` |

**Rate laws are not parts.** Each Converter and Generator picks a law by name from a short list that stays in code:
- electrolysis, sorbent bed, compression and separation
- batch distillation, photosynthesis, fixed-ratio recipe, deposit dig
- solar, wind curve, fission with fade
- resistive heat, radiator, wall conduction

These are today's physics classes (healthy, they stay). The engine knows the parts and this list. It never knows a kind.

## 5. Fields per part, and the rules each one replaces

Every part has `priority` (a class from the data-held order, defaulting from its building) and `id`/`container` (where it lives in the container tree). Fields marked *solver* are written by the solver, not by data.

| Part | Fields in data | Decision rules it replaces (rot audit 1b, `sim-core/`) |
|---|---|---|
| Converter | `recipes[]` {inputs, outputs, `law`, `rate_max`, `power_w`, `batch_kg` or `cycle_h`, residue}; `control` {`band`: reading, on_below, off_at \| `keep`: store, kg or sols \| `cycle` \| `queue`}; `standby_w`; `heat_to` | Spare queue `Sim.cs:763-788`, `SimCover.cs:36`. Gates `SimPowerGates.cs:49, 56, 75`, `SimAtmosphere.cs:66`, `SimSabatier.cs:51`. Lamps `SimGreenhouse.cs:74, 142`. Lab bench `ScienceLab.cs:285`. Keep lines `SimProcessMachines.cs:217`. `first_call` `:424`. Dirty fill `:204`. Workshop queue `SimWorkshop.cs:105`. Bench jobs to the bottom `SimModuleHooks.cs:43` |
| Generator | `source` (solar \| wind \| fission \| reactor); law numbers (area, cell, cover; rotor, cp, curve; rated, fade, ramp, life); `waste_heat_ratio` | Greenhouse placement gate `SimPowerNeeds.cs:10`. Radiator cap counting `SimFissionPlant.cs:83` (becomes a Heat limit) |
| Store | `resource`, `capacity`, `start`, `net`; for charge: `charge_w`, `discharge_w`, `round_trip`; `losses`; `reserve` *(solver)* | **All ten battery lines:** `SimPowerGates.cs:19-24`, `SimRover.cs:472`, `ScienceLab.cs:285`, `SimPowerRestore.cs:13, 47`, `SimArrivals.cs:162`, `display.heated_room_battery_floor`. Tank-farm pump lines `WaterUnits.cs:44-48`. Shelf targets `SimWorkshopItems.cs:86`. Sabatier `water_reserve` |
| Conduit | `carries[]`, `rating`, `loss_per_m`, `per_m` {material, kg}, `ends` (plugs) | Charger queue jump `SimCover.cs:43`. The ice pipe's own steel draw `SimIceMine.cs:126`, which becomes a Build want |
| Air volume | `volume`, `leak`, `pressurised`, `pool` (hatches) or `own_air` {pressure, fill rate} | "Shut a room" `SimMothball.cs:176` becomes a priority (an empty room's parts drop to the bottom) |
| Heat | `heat_capacity`; `envelope` {wall_area, wall_u, ground}; `heater` {w, on_below, off_at}; `radiator` {area, emissivity, sink}; `freeze_k` | Heater ranking by clocks `SimPowerRoles.cs:49-140` (kept as tags: life support, occupied, empty). Heated-room advice `ProblemsReadout.cs:496, 159-167` |
| Shield | `areal_kg_m2` (shell), `mound_m`, `berm`, `takes_piles`, `whipple` | none; healthy |
| Place | `kind` (sleep, mess, rec, wash, exercise, heal, shelter, seat), `count`, `need` {hours a sol, block}, `use` {water, power} | Earth's room count `SimArrivals.cs:118, 124, 234, 274, 308`. Bot bunk rules `StrategyBot.cs:62`, `GrowthPlayer.cs:416`. Homes advice. **Unbuilt kits stop counting by design:** a Place exists only in a built container |
| Work seat | `seats`, `job` (operate, tend, research, repair, drive), `hours_per_sol`, `power_w`, `water_kg_h`, `skill` | `BlocksColony` `SimColonists.cs:1406`. `ShiftHelp` `:1447`. Site crew and blocking (`SimCrews`) |
| Wear | `service_life_h`, `breakdown`, `spares_per_repair`, `repair_h`, `chore` {kind, every, consumable}, `retire` {recycle kg}, `family` | Repairs keep a spare `SimWorkshop.cs:111-112`. Waits `SimPlantRepair.cs:47`. Retire rule `SimDeviceTiers.cs:194`. "Upgrade N" buttons spending the last spares |
| Footprint | `w`, `d` or `radius`; `where` (inside, outside, slot: `fits`); `clearance` {crew_m, intake_m, kinds}; `site` {deposit, sheet, max_slope}; `ports` | none; placement is not a colony decision. The greenhouse power gate leaves (see Generator) |
| Build | `kits`, `earth_kg`; `local` {steel, brick, regolith kg}; `made_here` {inputs, work_h}; `crew_h`, `crew_min`; `unlock`; `requires`; `upgrade` {to, family}; `assembles` | **The steel allocator:** `HeldForEarlier` `SimWorkshop.cs:123`, `HeldForSaving` `:159`, `WithinReach` `:233`. Pipe steel `SimIceMine.cs:126`. Unbuilt kits counted `SimArrivals.cs:124, 234` |
| Sensor | `reading`, `alarm` band, `trip` band, `action` (alarm, cut host, vent), `harm_clock`, `power_w` | Trips spread over `SimGasSafety.cs`, greenhouse cut-outs, and the life-support gate check `SimPowerGates.cs:137`. Collected here; never inside the solver |
| Drive | `speed`, `crr`, `drive_eta`, `hotel_w`, `range_m`, `reserve_share`, `driver`, `capabilities[]` | Rover charge line `SimRover.cs:470`. `VehicleWaitsForCharge` `Sim.cs:795` (charging becomes a Store want with a priority) |

Rules that stay:
- `RankPowerNow` (`SimPowerRoles.cs:243`): life support > occupied heat > empty rooms. It was rated healthy, and it becomes the tags' default order.
- `SimDeviceTiers.cs:254`: tier capacity.

Of the rot audit's decision points, only the advice rows' own buttons have no part to move to. They read the solver's record instead of deciding.

## 6. Cost at 1000 crew

- **One array per part type.** At load, each part type gets one array of plain numbers (struct of arrays), indexed by part id. A tick steps each type in one loop, with no per-kind classes, dictionaries or `_d.Number(key + ".x")` reads at run time. That last point matters: the generic path would be slower than today's special classes if it looked data up by string every tick.
- **Size.** A 1000 colony has about 2,000 power requests today (HOW-IT-WORKS, perf-power-dispatch). Parts would be roughly 5,000-8,000 rows across all types, which is a few arrays of a few thousand numbers.
- **Every tick:** power, air, heat and water flows, as now. The power solve keeps the `PowerRequestList` prefix sums (O(n), already 9% of the 1000 tick). The priority tags are static, so the order is sorted when the base changes, not every tick. The ten battery-line checks go.
- **Once a sol:** the budget (steel, spares, polymer, crew hours, bunks, one battery reserve) is a greedy walk over a few hundred wants in priority order. That is O(n log n), well under 1 ms a sol, which is about 0.001 ms a tick.
- **Readouts:** the per-tick Needs-you check (`CheckNominal` → `ProblemsReadout.Build`) was 26% of the 1000 tick and 42% of the 200 tick. Rows that read the solver's record of who was cut instead of re-deriving it should cost less. That is a likely saving, not measured.
- **Measured today:** 14 ms a tick at 1000 crew (scratch data, 2026-12-01), and 1.68 ms a tick at 22 crew in the 1000-sol batch. Re-measure after each system moves.

## 7. Found on the way

- **A tenth battery line.** The science lab bench runs only from 50% charge and stops at 40% (`ScienceLab.cs:285`, `bench_start_soc`/`bench_stop_soc`). The rot audit counted nine.
- **The medbay heals nobody.** No C# reads it. Its 4 beds are bunks (`provides: bunks`), so Earth counts it as a home.
- **The comms mast does nothing** but draw 300 W. It is a data probe.
- **Two vehicle engines.** The crewed rover runs on `SimRover.cs` (1,714 lines) and its own charge rule. The driverless units run on `SimVehicles.cs` (465). One Drive part means one engine.
- **The parts idea already works in two places.**
  - Outpost parts (`OutpostPart.cs`, `grid_role`: solar, store, generator, hold) form their own small power grid (`SimOutpostGrid.cs:184`).
  - The data-only probes need no C# of their own: hamster wheel, water cistern, gym, comms mast, sintering probe. They run on the generic machine, store and need paths.
- **A store with private pump rules.** The water tank farm moves water at its own lines: clean under 150 kg refills to 200, dirty over 100 drains to 60 (`WaterUnits.cs:44-48`). That is another rule no one else sees.
- **Advice knows kinds by name.** 303 lines in `Readouts/` and `Playtest/` name a kind. The ice drill alone has 41, the workshop 17, the O2 plant 16. Each is a rule that a parts engine makes unnecessary.

## 8. Open questions for Ivo

1. Is the battery one store with one reserve the solver sets, and do the rovers' and rooms' own packs count toward it?
2. Where do rover charging, research and spare-part making sit in the order: below industry, or with it?
3. Should priority be per part (a greenhouse's heater = homes, its lamps = food) rather than per building?
4. Should safety trips (H2, O2-high, freeze) always win over the pecking order, even life support?
5. The medbay heals nobody and counts as 4 bunks: keep it as bunks for now, or make healing a real Place later?
6. The comms mast only draws 300 W: cut it, or give it a job (uplink, forecasts)?
7. Should we fold the crewed rover's own engine into the driverless fleet's, under one Drive part? It is the biggest single job.
8. Is a short named list of physics laws in code (electrolysis, solar, wind, fission, photosynthesis…) fine under "the engine only knows parts"?
