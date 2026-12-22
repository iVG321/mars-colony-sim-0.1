# Moving day (12-22)

Ivo, 12-22: "Move everything still worth having from the old game into mars-colony-sim-0.1."
Rules, numbers, models and sources come over; the old code's shape does not. Sources: `reference/old-data`, `reference/old-view`, the retired repo read-only.

The table was checked against the code on main at `1f9077d`. "Part N" is where it comes over; a part's own section below says what it became.

## The table: buildings and machines

| Old | Here | |
|---|---|---|
| Lander, lander command, presupply array | in 0.1 | The base stands at sol 0 and crew land by ship |
| Colony base T1 | in 0.1 | `base_t1` |
| Colony base T2, T3 | moving, part 2 | In-place upgrade, on tech nodes b2 and b3 |
| Habitat H1, habitat 8, hall | leaving behind | 0.1 has its own home ladder, agreed with Ivo |
| Inflatable, vault, storm bunker | in 0.1 | |
| Passage | in 0.1 | `passage`, `passage_buried` |
| Corridor, 4-way joint | in 0.1 | The passage does both: a tube with a hatch on each of its four sides, so it carries on, turns and forks by itself |
| Small hub | moved, part 2 | As the common room |
| Airlock, its lock pump, heater, electronics, equaliser, suitport bank | in 0.1 | One airlock special does the cycle; the inner parts were plumbing |
| Solar tile | in 0.1 | |
| Regolith panel, solar array block | moving, part 3 | |
| Battery bank | in 0.1 | |
| Battery bank mk2 | moving, part 2 | A small machine's upgrade in place |
| Battery hall | moving, part 3 | |
| Kilopower, fission plant, reactor radiator | in 0.1 | |
| Wind turbine, tall turbine | in 0.1 | |
| Wind plant | moving, part 3 | |
| Cabin radiator | leaving behind | 0.1's rooms shed heat by themselves (Heat part); no colony has yet been too warm because of a missing radiator |
| Radiator field | moving, part 3 | As the big sister of the reactor radiator: that is what limits the fission plant here |
| Power cable | in 0.1 | |
| High-voltage cable, steel HV line, reactor feeder | moving, part 3 | One cable, not three |
| Oxygen plant, pilot plant, oxygen works | in 0.1 | |
| Oxygen plant mk2 | in 0.1 | `oxygen_plant` over `oxygen_unit` is that step |
| CO2 scrubber, air plant | in 0.1 | |
| CO2 scrubber mk2 | moving, part 2 | Upgrade in place |
| Atmosphere processor, gas works, tank farm | in 0.1 | |
| Atmosphere processor mk2 | moving, part 2 | Upgrade in place |
| Processor radiator panel, Sabatier, O2 generator, condenser, dehumidifier, valves, filters, compressor, gas analyser, sensors, alarms | leaving behind | Plumbing for the old engine: the base and the recycler do these jobs as converters |
| Heater, heat exchanger | leaving behind | Every room has its own Heat part |
| Water recycler, tank farm, ice drill, ice melter, dig site | in 0.1 | |
| Water recovery unit, water cistern | leaving behind | Two more small recyclers beside the one we have |
| Water works | moving, part 4 | |
| Ice well, its tank, outpost solar, battery, wind, ice store | on the ice outpost branch | |
| Ice pipeline | moving, part 6 | |
| Ice mine, mk2, ice bin, spoil heap | moving, part 6 | Only if it is a real choice next to the well |
| Salad shelf | leaving behind | The starter grow module is that step |
| Grow module, grow bay, farm hall, algae, protein plant, food works | in 0.1 | Lamps, pumps, coils and feeds were plumbing |
| Smelter, metal shop, polymer plant and works, brick press, digger, workshop | in 0.1 | |
| Supply works | moving, part 4 | It made filters and nutrients, which 0.1 does not have. It comes over as the big workshop: see part 4 |
| Sintering plant, algae bioreactor, habitat probe, cistern | leaving behind | Test pieces that never had a job |
| Science lab, wash station, gym | in 0.1 | |
| Medbay | leaving behind | Until something can be treated |
| Regolith wall | in 0.1 | Homes are bermed or buried here |
| Comms mast | moving, part 7 | |
| HAL's humble hamster wheel | moving, part 7 | |

## The table: vehicles

| Old | Here | |
|---|---|---|
| Survey rover, crew rover (2 seats), charger | in 0.1 | Scout rover, haul rover, charging pad |
| Hauler | on the ice outpost branch | Driverless |
| Crew rover with 4 seats and blade | moving, part 6 | |
| Pressurised rover | moving, part 6 | |
| Rover drill and its tanks | leaving behind | The dig site and the well fetch ice |
| Regolith digger | in 0.1 | A building |
| Cargo capsule | in 0.1 | The depot's drop |

## The table: systems

| Old | Here | |
|---|---|---|
| Goals from Earth | in 0.1 to sol 60, moving, part 1 for the rest | |
| Charter and its sol-60 report | leaving behind | One list of goals does it; the "alive at sol 60" goal is the report's heart |
| Expeditions | moving, part 1 | |
| Tutorial | moving, part 1 | |
| Tech map, science lab, uplinks | in 0.1 | Uplinks are the lab's research |
| Resupply, launch windows, depot, crew waves | in 0.1 | |
| Crews (five) | leaving behind | Worker numbers replace them |
| Schedule groups | moving, part 5 | As shifts, on the worker numbers |
| Needs, morale, births, traits | in 0.1 | People |
| Outlook (the view, busy rooms) | moving, part 2 | |
| Street tool | moving, part 2 | |
| Terrain shelter from radiation | leaving behind | Whole-crew doses here come from flares and homes; a rim that hides 5% of the sky would be a number nobody can feel |
| Mothball | moving, part 5 | |
| Stockpiles | moving, part 5 | |
| Water standard, food standard | moving, part 5 | |
| Hunger, diet | in 0.1 | |
| Suit tanks and packs, EVA O2 | leaving behind | 0.1 has walks outside with the outside hold; suit gas per person is plumbing at 1000 crew |
| Random breakdowns, failure cards | leaving behind | Wear does that job |
| Leaks and punctures, patch kits, Whipple panels | in 0.1, but the panels leaving behind | Holes and patches are in (Hull); panels need holes to be a daily worry first |
| Dust storms, repeat storms, flares | in 0.1 | |
| Storm preparation list and report | moving, part 7 | |
| Storm's daylight pick | leaving behind | The Power tab's order does it |
| Rehearsal | in 0.1 | The forecast |
| Power groups and roles | in 0.1 | Bands and bumps |
| Worn paths | on the ice outpost branch | |
| Ice map, survey, prospecting | in 0.1 | |
| Device tiers: upgrade in place, retire | moving, part 2 | |
| Tier rule | in use | Every rung this job adds is priced by it |
| Early survival, drama, detectors, networks, RNG offsets | leaving behind | Old engine |
| Dev colony | in 0.1 | Scenarios |
| Colony log | moving, part 7 | Not on Ivo's list: what happened, by sol. Made on 12-22, waits for a part it fits |
| Dust devils | moving, part 7 | Not on Ivo's list either: a small thing with charm |

---

## Part 1: reasons to keep playing (22 December)

Serves SOUL: "barely survived and a bit proud", "the reward is calm". The moment the player notices: a rover comes home from a wreck with 80 kg of spares on the evening the spares run low.

**Came over**
- **Known sites** (`data/expeditions.json`, `src/Sim/Expeditions.cs`): sky crane wreck, heat shield, backshell and parachute, iron meteorite, layered outcrop. A trip is the ordinary "drive there": the site only snaps the click, and the driver works on foot beside the rover until done or the drive home is due. Parts, samples and Mission Support count when the vehicle is home. Work can be split over trips.
- The sky crane is known from the landing; Earth's orbiter shows the others at sols 30, 60, 100 and 150, so the first half year always has a new place to go.
- A site is laid only where every crewed vehicle's own route planner gets through from its pad (twelve maps tried, no blocked trip). The coarse grid alone said yes to ground a rover could not turn on.
- **Goals from Earth**: 11 new ones, up to about sol 400: first site home, 100 kg of food grown here, the great ice sheet found, the bermed vault, all five sites, the first child, a protein plant, a farm hall, the mined gallery. No deadlines: a goal pays once, whenever.
- **HALE-9's first lessons** (`data/lessons.json`): ten short cards in a new game, one at a time. Each goes when the player has done it, or with Next; Skip all ends them; the settings menu brings them back. They live in the settings file, never in the save, and touch nothing in the run.

- **An orbital hint gone round with the radar now always gives an answer.** Before, a strip could just miss the ice inside the ring: the hint counted as scanned and nothing was found. On the default map that left the ice sheet goal with nowhere to send the rover.

**Stayed behind**
- The old goals' deadlines and the charter report; the old expedition planner, its seats and its slices.
- The old tutorial's locks (it held the clock): a lesson never stops the game.

**HALE-9 check.** Air, heat, water: a trip costs what any drive costs (a walk through the airlock, battery). No trip is offered while a storm or a flare is coming or deaths are forecast, or if less than an hour of work fits before the drive home in daylight. "Send a rover" says why not when it cannot.

**Guesses:** every pay in Mission Support; the parts each wreck holds (old levers, never measured); the hours of work; the sols the sites appear.

Checks: gate passed (sol 300, nobody dead, normal and tight start), `--bench 3000` on 1000 crew 0.157-0.163 ms a tick before, 0.151-0.153 after.

---

## Part 2: the shape of the base (22 December)

Serves SOUL: "reward organic layouts, never forbid grids". The moment the player notices: they drag a line past the base and a street appears, and later a second deck rises out of the roof their crew live under.

**Came over**
- **The street tool** (`src/Host/Street.cs`): with a passage in hand, hold the button and drag. A chain of tubes follows the path from the nearest free hatch, turning out of a tube's side hatch. Each tube is an ordinary order, checked like any other. The words over it say how many kits are on the pad.
- **Common room** (`common_room`, the old small hub): 5 x 5 m, a table for six, a hatch on every side. Crew short of company go there for an hour in their own time.
- **Upgrade in place** (building header `upgrades`): the next step is built over the standing building, which runs on meanwhile; finished, it takes its place with its people, stores, bunks and priority. From the card's Upgrade button or the build menu. Used by:
  - **T2 and T3 base**: a second and a third deck, 8 and 16 bunks. Mars-made parts and polymer, no kit.
  - **Battery bank (new cells)**: 50 to 100 kWh.
  - **Atmosphere processor (two trains)**: about 2.5 times the gas for twice the power.
- **The view from the windows** (`src/Data/Outlook.cs`): packed blocks cost their people some comfort, up to 0.3 of it with no view at all. The home's card shows the share open, the mood says "walls outside every window", and a building being placed warns when it shuts a home in. Buried homes have no windows and pay nothing.

**Changed on the way**
- The base grows **up**, not out (old T2 10 x 8 m, T3 14 x 10 m). Rooms dock on all four of its hatches; a wider base would have to push them away.
- Two passages may stand 1.2 m apart (was 2 m), or a street could not turn. Everything else still keeps 2 m from them.
- New goal from Earth: raise a second deck on the base.

**Stayed behind:** the 4-way joint and the corridor (the passage does both); streets at free angles (buildings here stand in quarter turns); how busy a room is with people walking through (nobody would feel it apart from the view); retiring small units for a plant (Take down gives the kit back already); the old double-stack oxygen plant and amine refit (0.1 has its own rungs).

**HALE-9 check.** An upgrade never stops the building under it. The new deck comes filled with air at the cabin's own pressures from the material that built it, so nobody's air gets thinner; its bigger heater, scrubber and recycler come with it. A common room is one more room to heat (about 1 kW at night) and to breathe in.

**Guesses:** what each deck takes to build, its racks and radiators; prices of the common room and the new cells; the weight of the view (0.3).
