# Moving day (12-22)

Ivo, 12-22: "Move everything still worth having from the old game into mars-colony-sim-0.1."
Rules, numbers, models and sources come over; the old code's shape does not. Sources: `reference/old-data`, `reference/old-view`, the retired repo read-only.

The table was checked against the code on main at `1f9077d`. "Part N" is where it comes over; a part's own section below says what it became.

## The table: buildings and machines

| Old | Here | |
|---|---|---|
| Lander, lander command, presupply array | in 0.1 | The base stands at sol 0 and crew land by ship |
| Colony base T1 | in 0.1 | `base_t1` |
| Colony base T2, T3 | moved, part 2 | In-place upgrade, on tech nodes b2 and b3 |
| Habitat H1, habitat 8, hall | leaving behind | 0.1 has its own home ladder, agreed with Ivo |
| Inflatable, vault, storm bunker | in 0.1 | |
| Passage | in 0.1 | `passage`, `passage_buried` |
| Corridor, 4-way joint | in 0.1 | The passage does both: a tube with a hatch on each of its four sides, so it carries on, turns and forks by itself |
| Small hub | moved, part 2 | As the common room |
| Airlock, its lock pump, heater, electronics, equaliser, suitport bank | in 0.1 | One airlock special does the cycle; the inner parts were plumbing |
| Solar tile | in 0.1 | |
| Regolith panel, solar array block | moved, part 3 | |
| Battery bank | in 0.1 | |
| Battery bank mk2 | moved, part 2 | A small machine's upgrade in place |
| Battery hall | moved, part 3 | |
| Kilopower, fission plant, reactor radiator | in 0.1 | |
| Wind turbine, tall turbine | in 0.1 | |
| Wind plant | moved, part 3 | |
| Cabin radiator | leaving behind | 0.1's rooms shed heat by themselves (Heat part); no colony has yet been too warm because of a missing radiator |
| Radiator field | moved, part 3 | As the big sister of the reactor radiator: that is what limits the fission plant here |
| Power cable | in 0.1 | |
| High-voltage cable, steel HV line, reactor feeder | leaving behind | One base is one power net here, with no wires to lay and no losses: a cable would change nothing (part 3) |
| Oxygen plant, pilot plant, oxygen works | in 0.1 | |
| Oxygen plant mk2 | in 0.1 | `oxygen_plant` over `oxygen_unit` is that step |
| CO2 scrubber, air plant | in 0.1 | |
| CO2 scrubber mk2 | in 0.1 | The amine scrubber is that rung |
| Atmosphere processor, gas works, tank farm | in 0.1 | |
| Atmosphere processor mk2 | moved, part 2 | Upgrade in place |
| Processor radiator panel, Sabatier, O2 generator, condenser, dehumidifier, valves, filters, compressor, gas analyser, sensors, alarms | leaving behind | Plumbing for the old engine: the base and the recycler do these jobs as converters |
| Heater, heat exchanger | leaving behind | Every room has its own Heat part |
| Water recycler, tank farm, ice drill, ice melter, dig site | in 0.1 | |
| Water recovery unit, water cistern | leaving behind | Two more small recyclers beside the one we have |
| Water works | moved, part 4 | |
| Ice well, its tank, outpost solar, battery, wind, ice store | on the ice outpost branch | |
| Ice pipeline | in 0.1, part 6 | Water pipeline: a pump house beside an ice well |
| Ice mine, mk2, ice bin, spoil heap | leaving behind | Not a real choice next to the well: the dig site, haul rover and soil oven already are the open pit (part 6) |
| Salad shelf | leaving behind | The starter grow module is that step |
| Grow module, grow bay, farm hall, algae, protein plant, food works | in 0.1 | Lamps, pumps, coils and feeds were plumbing |
| Smelter, metal shop, polymer plant and works, brick press, digger, workshop | in 0.1 | |
| Supply works | moved, part 4 | It made filters and nutrients, which 0.1 does not have. It comes over as the big workshop: see part 4 |
| Sintering plant, algae bioreactor, habitat probe, cistern | leaving behind | Test pieces that never had a job |
| Science lab, wash station, gym | in 0.1 | |
| Medbay | leaving behind | Until something can be treated |
| Regolith wall | in 0.1 | Homes are bermed or buried here |
| Comms mast | leaving behind | It drew 300 W and did nothing. A building without a job is clutter; see part 7 for what it could do |
| HAL's humble hamster wheel | moved, part 7 | |

## The table: vehicles

| Old | Here | |
|---|---|---|
| Survey rover, crew rover (2 seats), charger | in 0.1 | Scout rover, haul rover, charging pad |
| Hauler | on the ice outpost branch | Driverless |
| Crew rover with 4 seats and blade | in 0.1, part 6 | |
| Pressurised rover | in 0.1, part 6 | Its cabin has no air of its own: options in part 6 |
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
| Schedule groups | moved, part 5 | As a night shift, on the worker numbers |
| Needs, morale, births, traits | in 0.1 | People |
| Outlook (the view, busy rooms) | moved, part 2 | The view only |
| Street tool | moved, part 2 | |
| Terrain shelter from radiation | leaving behind | Whole-crew doses here come from flares and homes; a rim that hides 5% of the sky would be a number nobody can feel |
| Mothball | moved, part 5 | "Close up" on a room's card |
| Stockpiles | moved, part 5 | The storage yard |
| Water standard, food standard | moved, part 5 | |
| Hunger, diet | in 0.1 | |
| Suit tanks and packs, EVA O2 | leaving behind | 0.1 has walks outside with the outside hold; suit gas per person is plumbing at 1000 crew |
| Random breakdowns, failure cards | leaving behind | Wear does that job |
| Leaks and punctures, patch kits, Whipple panels | in 0.1, but the panels leaving behind | Holes and patches are in (Hull); panels need holes to be a daily worry first |
| Dust storms, repeat storms, flares | in 0.1 | |
| Storm preparation list and report | moved, part 7 | The last column of the Colony tab round a storm |
| Storm's daylight pick | leaving behind | The Power tab's order does it |
| Rehearsal | in 0.1 | The forecast |
| Power groups and roles | in 0.1 | Bands and bumps |
| Worn paths | on the ice outpost branch | |
| Ice map, survey, prospecting | in 0.1 | |
| Device tiers: upgrade in place, retire | moved, part 2 | Retire is Take down |
| Tier rule | in use | Every rung this job adds is priced by it |
| Early survival, drama, detectors, networks, RNG offsets | leaving behind | Old engine |
| Dev colony | in 0.1 | Scenarios |
| Colony log | moved, part 7 | Not on Ivo's list: what happened, by sol. Made on 12-22, waits for a part it fits |
| Dust devils | moved, part 7 | Not on Ivo's list either: a small thing with charm |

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

---

## Part 3: big power (22 December)

Serves SOUL: "the reward is calm". The moment the player notices: one hall in place of a yard full of battery banks, and a reactor that stops being held back after two placements instead of eight.

**Came over** (all of it data on parts that already existed)
- **Regolith solar panel**: a 6 kg cell pack from Earth, glass and frame cast from the digger's regolith. Three quarters of a tile's power for a fifth of its Earth weight.
- **Solar array block**: 500 m2 on 26 x 22 m, wiped down in 1.5 hours instead of tile by tile.
- **Wind plant**: a 44 m rotor on a 50 m mast, all Mars-made. Best at night and in dust storms.
- **Battery hall**: 1,000 kWh in one hall. Cells from Earth, hall from Mars steel.
- **Radiator field**: does the work of four radiator panels for the fission plant. HALE-9 offers it when four or more are missing and the steel parts are in the racks, a single panel otherwise.

**Changed on the way**
- The radiator field cooled the cabin in the old game. Rooms here carry their own radiators, so it serves the reactor.
- "8 of 8 radiator panels" now counts a field as four.
- The solar tile's text said 2 kW at a clear noon. The game gives about half that (sunlight there is under 600 W/m2), so it now says up to about 1 kW.

**Stayed behind:** the high-voltage cable. All buildings of one base share one power net here with no wires to lay and no losses, so a cable would be a chore that changes nothing. It is worth another look once the ice outpost has its own power.

**HALE-9 check.** None of these touch air or water. A battery hall changes how long a night or a storm can last, and the forecast reads it like any other battery. The wind plant and the array wear and get dusty like their smaller kin, and the same rows say so.

**Tier rule, per unit against the step below:** regolith panel 0.44 of a tile's price, array 0.4 of the panel's, battery hall 0.45 of the new-cells bank's; radiator field 0.58 of the steel and 0.56 of the hours; wind plant about 0.55 of the tall turbine's materials and hours (measured: it gave 3.1 times the power over three sols).

**Found by the gate, fixed here:** on the tight start HALE-9 told the player to lay out the second deck with nothing on site making polymer, and the site then held 420 kg of parts for the rest of the run. A goal's building is now offered only when each of its materials has a maker; if the maker's kit waits on the pad, that comes first. The save check tested "a building's parts changed" on the battery bank, which part 2's upgrade rule now refuses even earlier; it uses the kilopower reactor instead.

`--bench 3000` on 1000 crew: 0.157 ms a tick before, 0.160 after.

**Guesses:** every price, all building hours, how the hall's weight splits between Earth and Mars, the regolith a panel takes, the wind plant's efficiency. The radiator field's pumps draw nothing yet.

---

## Part 4: big colony plants (22 December)

Serves SOUL: "1000 colonists is the top requirement" and "never a spreadsheet": one building to look after in place of twenty-four. The moment the player notices: dirty water stops piling up when a big ship lands, and spares stop being the thing that holds everything up.

**Came over** (data on parts that already existed, plus one new model)
- **Water works**: cleans what 24 water recyclers would, on about two thirds of their power, and dries the brine too, so 99.4% comes back. Four workers, as the oxygen works.
- **Supply works**: spares, building parts and patch kits, the output of four metal shops with eight workers in place of sixteen. The old one made filters and nutrients, which 0.1 does not have.

The table turned up no other colony-size plant that 0.1 lacks: oxygen works, gas works, air plant, polymer works, food works and farm hall were here already.

**Where they are opened:** the water works on the tech map's "Ice mine T2", which had nothing to give until now and now has a research price (10 lab hours, 2 samples). The supply works with the metal shop.

**HALE-9 check.** A water works that stands still for want of workers stops cleaning water for everyone. It is on the life support line, so it is staffed first, and running out of clean water shows in the forecast as before. HALE-9 now also offers it when more people are coming than the recyclers can keep up with. It vents about half a kilo of brine an hour at full run, which leaves the water count and is in the ledger.

**Guesses:** how both split between parts, bricks and polymer, their hours, workers, wear, and every rate of the supply works.

---

## Part 5: running a crowd (22 December)

Serves SOUL: "never a spreadsheet" and "reward the player with calm". The moment the player notices: the shop's lights are on at three in the morning, and an empty home stops eating power.

**Came over**
- **Night shift** (`Staff.cs`, `Rhythm.cs`): one On/Off button on the card of any plant that stands still without people. As many again as its worker number work it at night, up at 18:00 and to bed at 10:00, with their own breakfast, lunch and dinner. The colony picks who. Nobody sets hours for single colonists.
- **Close up a room** (`Mothball.cs`): everyone moves out, a pump puts its O2 and buffer gas back in the tanks, the hatches shut, and it goes cold and draws nothing. Opening it fills and warms it first, then people go back in. For homes, the gym, the wash station and the common room.
- **Storage yard**: racks for steel, parts, bricks, polymer and spares, put where the player wants them.
- **How they live**: two small rows on the Colony tab. Wash seldom, daily or often; meals small, full or big.

**Different from the old game**
- Two shifts of 16 waking hours cover the whole day between them, so there is no evening shift.
- Farms, works that keep people alive and the reactor have no night button: they run day and night already, by how well they are looked after.
- The old washing standard was kilos of water a head. Here it is how often people go for a wash, which needs a wash station.
- Small meals cost mood, not health.

**HALE-9 check.** A room cannot be closed while somebody who sleeps there would find no bunk elsewhere, while it is the first home, or while people walk through it to get somewhere; the button says why. Its O2 and buffer gas are kept, not lost. With full gas tanks the rest of the air stays in the room, and the card says so. Closing a home also stops its air machines, which the forecast sees like any other change. Eating less also means less CO2 and less waste water, from the same food figure, so the books balance.

**Measured** (40 crew, 4 sols, every book balanced): crew quarters closed in about 5 hours and drew nothing after that; opened again in about 13 hours, most of it warming up from -64 C; three people at the metal shop at every hour outside the two shared meal times.

Closing a home with four people in it: all four had a bunk elsewhere within a quarter of an hour, and a run saved halfway through closing and opening goes on exactly like the unsaved one. Eight sols on each meal size: 0.48, 0.64 and 0.74 kg of food a head a sol, mood 0.57, 0.64 and 0.70.

**Speed**, 1000 crew, `--bench 3000`: 0.158 and 0.161 ms a tick before (part 4), 0.156 and 0.183 after; the last one was a noisy run.

**Still rough:** food kept in a closed home stays in the colony's count and can still be eaten, as if somebody had carried it out.

**Guesses:** the pump's power and time, how much mood the meals move, how often they wash at each step, what the yard holds.

---

## Part 7: small stuff with charm (22 December, before part 6: the outpost was not on main yet)

Serves SOUL: "barely survived and a bit proud". The moment the player notices: the sky clears, and the console says how low the battery got.

**Came over**
- **Colony log** (`Log.cs`, `DeckLog.cs`; key Y): who landed, was born and died, what was built, learned and paid for, every storm, flare, hole and breakdown, by sol. The last 300 lines.
- **Storm list and storm report** (`StormReport.cs`, `DeckStorm.cs`): from HALE-9's warning the Colony tab's last column says what is ready: battery, panels, rovers, outside repairs, the forecast. For three sols after the sky clears it says what the storm cost. The report also stays in the Log.
- **HAL's humble hamster wheel**: clean water in, oxygen out, enough for one colonist and a quarter, 3 MS.
- **Dust devils** on the plains on clear afternoons, up to six a sol. A look only: they touch nothing.

**Different from the old game**
- The wheel made 0.4 kg of O2 an hour from a 9 kg kit. That would beat every oxygen plant in the game, so it is a ninth of that, in a 40 kg kit.
- The storm list only reads what is there. The old one also changed what the machines did.

**Stayed behind: the comms mast.** In the old game it did nothing. Options, if Ivo wants one: a longer flare warning, a farther reach for rovers, or a small Mission Support income. Each is a new rule, not a move.

**HALE-9 check.** The wheel is an O2 generator like the base's: it stops at the cabin's O2 target, uses 1.2 kg of clean water a sol at full run and sends its hydrogen outside. No hint offers it. The log, the lists and the dust devils change nothing in the colony.

**Guesses:** the wheel's size, price and kit; how often dust devils come.

**1000 colonists** (dev_1000crew, 3000 ticks, ms a tick, two runs each): 0.158 / 0.161 before part 5, 0.156 / 0.183 after it, 0.163 / 0.175 after part 7 and the outpost merge.

## Part 6: vehicles and far ice (22 December)

Serves SOUL: "pressure is physical", "the reward is calm". The moment the player notices: four people climb onto one rover for the wreck, and later the water comes home by itself.

**Came over**
- **Riders** (`Riders.cs`): a vehicle with more than one seat takes people along when there is work at the other end: a known site, or an outpost too far to walk to. Everyone aboard works there. At most half the people of a base go in one vehicle, and the driver waits an hour at most.
- **Crew rover**: four seats, a trailer for a tonne, and the blade. A kit from Earth (24 MS) with its own charging pad.
- **The blade**: whenever a building site has two hours or more of levelling to do, the idle rover goes there, levels it as fast as twelve people, and goes straight on to the next site. Seen in play: 7.4 hours of levelling gone in under one hour, five sites in one outing.
- **Pressurised rover**: four seats behind glass, ground radar, 8 km/h, and it drives after dark. Built from Mars steel. Its driver still comes home to bed.
- **Water pipeline**: a pump house beside an ice well, on the well's own power. What the well makes arrives in the base's tanks. Its cost grows with the distance: 1.3 t of steel a km.

**Different from the old game**
- The old pipe took 4 kg of steel a metre and warmed it all day. In 0.1 a well makes 10 kg/h, so that warming would have cost as much as the drilling. The pipe is now a standard thin 1 inch one (derived), warmed only while it carries, and drained in between (assumption).
- The old blade was a mode the player switched. Here it needs no orders.

**Stayed behind: the open-pit ice mine.** The dig site, the haul rover and the soil oven already are the open pit. A bigger one would do the well's job with more driving. If Ivo wants it: a bigger dig site as an upgrade of the present one, for soil and steel rather than for ice.

**For Ivo: a real cabin in the pressurised rover.** Now the cabin is a look, its heat and its night driving. A flare still sends it home, and its people still count as outside for radiation. Its own air would be an air volume that moves, and ARCHITECTURE.md ties air volumes to buildings. Options: (a) leave it so; (b) one number in data for how much radiation the cabin stops; (c) a moving air volume, which needs a change to ARCHITECTURE.md.

**HALE-9 check.** Riders breathe from their suits, which the vehicle tops up as it does the driver's; a trip still starts only when battery and daylight allow it. The pipeline takes nothing from the base and adds water to it. When the well makes little, the pump house says how many kg/h come home, not a warning. When the outpost is short of power, the well's own pool heater comes first. No hint offers any of the four yet; they are on the tech map and in the build menu.

**Rough**
- The pipe's steel leaves the stock at the base; nobody is seen carrying it. A pipe over 1 km needs a storage yard, because one steel rack holds 1 t.
- One picture stands for all rovers on their cards.

**Guesses:** the blade's twelve people and 6 kW, both pads' costs, the 24 MS, the pressurised rover's power draw and towing, the pump house's materials.

**1000 colonists:** 0.163 / 0.160 ms a tick.

**See it:** scenario `dev_outpost.json`. Both rovers stand on their pads. Place an ice well on the ice, a pump house beside it, and send the crew rover to the wreck.

## Review of parts 1-4 (22 December, on top of the ice outpost)

Merged with main at `e157bf0` (save format 27). The conflicts are resolved as in `ee0785f`.

**Fixed in review**
- **Upgrading the base locked most of the tech map.** Three nodes are lit by the T1 base; once a T2 base stood in its place only "land" stayed lit (55 kinds locked). An upgraded building now counts as everything it was built over (`Sim/Tech.cs`).
- **Taking down an upgraded unit** gave back the upgrade only and lost the first kit. It now returns both (`Sim/Build.cs`).

**Seen, not changed**
- Hint bot to sol 400: 32 of 39 goals on the normal start, 30 on the tight one, nobody dead.
- The ice sheet goal is met about sol 6-7 and all five sites by sol 150, so neither fills the late game.
- "The first child born on Mars" did not happen on either run by sol 400.

**For the later parts:** parts 1-4 are on main as format 27, so parts 5-7 need format 28.

## Review of parts 5-7 (22 December, on top of the reviewed 1-4)

Save format 28. Merged on Ivo's "Yes merge if clean".

**Fixed in review**
- **Closing a room** could leave people without a bunk after a save and a load: the refused order was only tried again after a load, against uncounted bunks (`Sim/Mothball.cs`).
- **The night shift key and the living standard rows had no name** in a narrow column: the name now takes the line above the keys (`View/Console/DeckBody.cs`).
- **"Water runs dry" / "food runs out"** measured one home site's store against the whole crew's need. The probe now reads each site per head (`Sim/ColonySnap.cs`).
- **A pipeline site waiting for steel said "too far to walk"**: a far site with nothing left to take out now names what is short (`Advice/Why.cs`).

**The pressurised rover's cabin** (option b above; the reviewing session's pick, Ivo can change it): `cabin_g_cm2` 1, a rover pressure vessel as Wilson and Anderson take it (NASA, NTRS 20060046504; read from a search summary, the site was not reachable). 88% of a flare's dose gets in while it drives. Cosmic rays are unchanged.

**Seen, not changed**
- A 1 km pipe is about 1.8 t of steel with its 200 kg of parts. One fully staffed smelter makes about 10 kg a sol, so it takes about 180 sols of one, or 60 of three.
