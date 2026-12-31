# Data format

New data starts here, in the new shape. Old numbers and NASA sources are in `reference/old-data/`: copy a number across with its source note when a building needs it. Do not copy old fields that carry rules (keep lines, gates, advice keys, inspector rows).

## spine.json

The solver's rules: band order, battery floors, `battery.charge_first` (under this share the battery charges before the named bands get what is being made), `min_load` default, bump size, store targets. A store target's `keep_per_person_kg` { band: kg }: what stays in the stores for each person here, out of that band's reach. A store target's `waits_for` { `resource`, `kg` }: makers of this resource stand still while the site holds
under that much of the other one (parts wait for spares). `batch_h`: a feed that only trickles in; crew are sent to a plant for it once that many hours of work lie there. See the file's own notes.
A store target's `keep` { `kg`, `per_person_kg`, `most_kg`, `step_kg`, `least_kg`, `piece_kg` } is the item's stock level for the whole colony while the player has set none: the most of `kg` and so
much a person, up to `most_kg`; `step_kg` is one press of + or −, under `least_kg` it cannot be set, `piece_kg` shows it in pieces. Its makers go up to the level, and past it only for what sites lack.
`make_first`: the items somebody is sent to make before other building work, the first in the list first: one maker for every `crew_each` people, when a site has none or the stock is under `call_below` of its level. `waits_near`: the amount another maker waits for (`waits_for`) never stands above this share of that item's level, so a low level holds nobody up.

## clock.json

How many game seconds go by in a real one at 1x, and the small hours that go by faster (`night_*`). Only the pace of play: the sim never reads it. `_with` lists the numbers elsewhere that keep their look on screen only if they change along with it.

## motions.json

How people move (view only): the clips, the ways of walking and what they do at each kind of work. Its own `_` lines explain every key. Read by `game/View/Motions.cs`; a wrong name stops the game at the start with a line that says which. `docs/journal/people-that-move.md`.

## sounds.json

What the game sounds like (view only): the mix, each sound's files, level and least gap, and which building, vehicle, log line or need plays which. A new building is silent until it has a line under `buildings`. `groups` are the sliders of Settings > Sound > Fine balance. The files are in `game/sound` (see its SOURCES.md).

## Buildings: one file per family, `data/buildings/<family>.json`

Each building is a **HEADER** and a list of **PARTS** (ARCHITECTURE.md section 2).

```json
{
  "solar_tile": {
    "header": {
      "name": "Solar tile",
      "footprint": [2, 2],
      "clearance": 0,
      "ports": ["power"],
      "build_cost": { "crates": 1, "crew_hours": 2 },
      "unlock": "land",
      "model": "solar_tile",
      "source": "where the numbers came from"
    },
    "parts": [
      { "part": "generator", "law": "solar", "rated_kw": 1.0 },
      { "part": "wear", "life_run_h": 60000, "spares_kg": 20, "repair_h": 2 }
    ]
  }
}
```

- The **header** is for placing, building and drawing. The solver never reads it.

Header fields for placing and building (all optional except `name`, `footprint`, `model`):

| field | meaning |
|---|---|
| `clearance` | The ring in metres no other footprint may enter, measured edge to edge. A number, or `{ "all": m, "rooms": m, "homes": m, "same": m, "row": {...} }`: `all` against anything, `rooms` against any pressurised room (two pressurised rooms keep none between them, they only may not overlap, and the ground before an airlock's outer door stays clear, `all` deep; the strip people and a rover use along a wall), `homes` against pressurised homes (the base, habitats), `same` against its own kind. Two buildings keep the larger of their two rings. `row` (`{ "group": "solar", "side": 0.5, "end": 3 }`) is for what stands in rows (panels, battery banks, heaps): two kinds of one group turned the same way keep `side` between neighbours in a row and `end` between rows instead, and the ghost falls into line with a row near it. How wide the usual rings are: see "How far apart" below. The ghost tints the ground its neighbours keep free, goes red and names the blocker ("too close to Wind turbine: move it 5 m off (needs 80 m)"). |
| `docks` | Ports where it may touch another building: `["e", "w"]` (sides of the footprint). Two buildings may touch only where both dock; nowhere else. `{ "every_m": 3, "sides": ["n", "e"] }`: a door spot in the middle of each 3 m step along those sides; where two meet there is a door. A hatch at an angle is `{ "at": [x, y], "faces_deg": n }`: metres from the middle, and the way it looks (clockwise, 0 = north). |
| `bend_of` | This kind is a bent piece of that one: it takes its price, parts and kit from there and has no menu entry of its own. |
| `build_cost` | `kit_kg` (the Earth kit's mass, crated on the pad), `crates` (how many crates it comes in), any `<resource>_kg` (a Mars material by its mass resource: `regolith_kg`, `beams_kg`, `bricks_kg`...), `crew_hours` (the work at the site), `crew` (seats at the site), `power_kw` (tools while building). Underground kinds add `dig_m3` (ground moved: crew time at `crew.json dig_m3_per_crew_h` on top of `crew_hours`), `spoil_m3` (what is left once the cover is back on, at most `dig_m3`) and `spoil_to` (the mass resource it becomes, `regolith`: it goes into the site's stores of it as the work goes, at `laws.json regolith_bulk_density`, and what they cannot hold is tipped on the spoil heap, the `spoil` vent). With neither a kit nor a material the kind cannot be built or taken down. `earth_part`: what the Earth kit is called when the rest of the building is made on Mars ("solar cell pack", for the regolith panel); without it the kit is simply the building's kit. |
| `build_note` | Where the cost and ring numbers came from. |
| `menu` | Build-menu group (`food`, `power`, ...). No menu: not in the build menu. |
| `blurb` | One line for the build menu card. |
| `waits` | `{ "say", "until": [...], "works" }`: the line on its build menu card about what it needs from the rest of the colony before it is any use, shown until one of `until` is here (a resource in store, or a kind that stands). `works: true`: it is of use at once and the line says where it comes in the chain, so it is not a warning. |
| `marked` | `true`: a spot the player marks, not a building raised (the slag heap): placed and cleared at once, free. A heap of what has no limit goes to the newest one first. |
| `pile` | `{ "resource", "at": [x, y], "max_r_m", "density_kg_m3" }`: a heap of what it stores, drawn there and growing with the amount up to that radius. |
| `card_note` | A line its card always says, standing or going up, after what it is doing ("It stands on its own..."). For what looks like a room but docks to nothing. |
| `unlock` | Its tech map node (`data/tech.json` `nodes`): placed and ordered from Earth only while that node is open; built from Mars-made material (tech.json `mars_made`) only once it is researched. `none`: on no node (stand-ins and kinds with no `menu`). A kind in the build menu must name a node. |
| `sits_on` | A ground kind from `data/ground.json` (`icy_soil`): the whole footprint must stand inside a patch of it, or the ghost goes red ("must stand on shallow icy ground"). |
| `own_grid` | `true`: the building stands alone in the field. Each of its resources gets a net of its own (its own solar, battery and stores), so it never joins the base's nets and the base never feeds it. Its crew (if any) walk the far-walk grid. |
| `digs` | A deposit family from `data/world.json` (`icy_regolith`, `buried_glacier`: a converter with `intake_buried_glacier_kg_h` takes ice from it): it must be placed with its centre on a found (surveyed or radar-mapped) deposit of that family, on ground no steeper than `terrain.slopes.dig_max`. A converter input `intake_<family>` digs that deposit, which counts down like a ground patch. |
| `deposit_split` | `{ "water": "<resource>", "rest": "<resource>" }`: a digging converter's outputs are re-split by the deposit's own ice fraction, so a 5% patch makes 5% `water` and 95% `rest` whatever the data's nominal numbers say. |

**How far apart** (levers, picked by eye in the game's camera; the notes say where a real rule stands behind one). Small skids keep 3 m from anything
and 4 m from a room (two people in suits pass, a hand cart too). Gas tanks keep 6 m from a room: a rover's lane
(`vehicles.json`: 2.6 m wide and 1.5 m off a wall each side). Panels stand 0.5 m apart in a row with 3 m between rows to walk along and clean them. The power yard, panels
and batteries, keeps 20 m from every room: far past the 10 ft (3 m) fire codes on Earth ask round outdoor batteries (NFPA 855) and ground arrays (IFC
1204), less than the 100 ft (30 m) NFPA 855 calls remote. Reactors stand alone: 80 m from any room for the Kilopower, 100 m for the 40 kW, 120 m for the
500 kW, and 20 m of fenced ground round them (`all`) where only their own kind and radiators go. NASA's baseline is about 1 km from the habitat, for a
light shield and under 5 rem a year there (NTRS 20220004670, 20210000387); a twelfth of it still fits on the screen. Hot or noisy
plants keep 8 to 12 m from rooms and 10 to 25 m from homes. A building that already stood too close in a save stays where it is.

A placed building is a **site**: it stands in the layout as under way, with a store for its kit and one for each Mars material, and work seats. Each store is filled in the construction band from where that resource is kept at the site (the pad for a kit; for a material a standing building that stores it, outdoors first), one cart load a trip and never a walk for less than a load (or what is still missing); the work goes only as far as the scarcest of them lets it. Crew carry the kit from the pad (`crew.json` `carry_kg` a trip, `crate_load_min` to load), then work the seats; tools draw `power_kw` in the construction band. Taking a building apart is `spine.json` `construction.teardown_share` of the build work when its kit is kept (back on the pad), or `salvage.json` when it is stripped (see Salvage below). A room is emptied and pumped out first; the base, an airlock and a room that is the only way to another stay. In a scenario, a building with a kits store (the cargo pad) may carry `"kits": { "<kind>": count }`: that many kits of each kind, crated on it at sol 0.
- A **part** names one of the 12 parts and carries only numbers and a law name. A part may give its own `band` (default: the building's family band) and, for a converter, its own `min_load`; `past_level` 1: it runs on over its product's stock level (scrap melted back).
- No behaviour flags. If a building seems to need a rule, it is a solver rule in `spine.json` or a new law, and Ivo decides which.

## Ground: `data/ground.json` and a site's `ground`

Kinds of ground (shallow icy soil...) with a name and their numbers. A scenario's site lists its patches: `"ground": [{ "id", "kind", "x", "y", "w", "d" }]`,
rectangles in metres from the site's origin; copies of a site for scale bring their own. The view draws them; the placement rule reads them for `sits_on`.
A kind with `depth_m` and `soil_density_kg_m3` is finite: a patch holds w x d x depth x density of soil. A converter of a `sits_on` building whose
input is `intake_<that kind>` digs the patch it stands on; the patch counts down as it runs, its want is held to what is left (why: "dug out"),
its card shows what is left in its main product's terms, and the forecast names the sol it runs out.

## Heat and wear parts

- **heat** (one per pressurised room, required with an `air_volume`): `wall_u` (W/m²K) and `wall_m2` lose heat to the outside air
  (`laws.json` outside_* curve, day and night, summer and winter). A building whose **shield** part has `cover_m` of soil has that soil in
  series with its walls (`regolith_conductivity`), and its walls see the ground, not the air: the year's mean outside temperature plus the
  outside swing damped by exp(-cover / skin depth) (`regolith_conductivity`, `regolith_bulk_density`, `regolith_specific_heat`, one Mars year).
  `heat_capacity_mj_k` sets how fast the room's own temperature moves. `heater_kw` is the room heater: up to `spine.json heat.life_support_floor_k`
  it asks in the **life support** band (`band_of.heating`), from there to `comfort_floor_k` in the **homes** band (`comfort_heat`). An empty
  room still under the life support floor (nobody in it, nobody's bed in it: a home just built, warming up from the ground) asks all of
  it in the homes band, so its warm-up never takes a lived-in room's life support heat. A room that is empty at night cools to
  `empty_night_k` and is at `empty_night_ready_k` again when the crew get up; one switched off is only held at `off_floor_k`.
  `radiator_m2`, `emissivity`, `loop_approach_k` and `pump_kw` are the room's radiator: it sheds heat over `cool_above_k` (Stefan-Boltzmann
  to `radiator_sink_k`), its pump asks in the life support band (`cooling`). Every machine's power lands in its room as heat,
  times the converter's `heat_share` (default 1; an electrolyser keeps `efficiency` as chemistry, so its heat_share is 1 - efficiency),
  plus `crew.json heat_w` a body.
- **shield** (habitats, optional, one per building): `cover_m` (soil over the crew, m) and `shell_g_cm2` (the hull and fittings' own mass).
  The cosmic ray dose inside is read off `laws.json gcr_curve_g_cm2` / `gcr_curve_msv_yr` (log-interpolated, Curiosity's RAD) at
  cover x `regolith_bulk_density` / 10 + shell g/cm²; a building with no shield part is the open ground. The cards show it against
  `career_dose_limit_msv`, and each colonist's dose builds up where they are. The heat part's walls read `cover_m` (above).
- **Homes**: every building with a `place` that `serves: "sleep"` is a home; its `seats` are its bunks. Each colonist has a bunk in one
  home on their site (newcomers take the first free one in layout order), sleeps and eats there, and their warmth reads the room they
  stand in. A home holds its own life support for its bunks (a CO2 converter; an O2 converter or an `o2_bottled` feed): the air is one
  net per site, so a home short of either runs the site's air down for everyone.
- **Rooms people use in their own time**: a `place` that `serves: "wash"` or `"exercise"`, with `seats` (spots), `session_h` and
  `body_heat_kw` (what a body there gives off over a resting one). `of` names a converter with `"law": "in_use"`: what the use costs with
  every spot taken, run as far as they are. People go after a meal or off duty when they want one, never while a life support repair waits.
- On a **generator**, `thermal_ratio` (thermal / electric), `radiator_m2`, `emissivity` and `loop_k` give a machine radiator: the output
  is held to what the radiator can shed (the why line says "radiator undersized"). Waste heat leaves to the sky, not into a room.
- **heat** with `serves` (a building kind) and `reach_m`: a radiator panel. Each one standing within `reach_m` (edge to edge) of a building of
  that kind adds what it sheds to that building's own radiator: the nearest that still has heat to lose, else the nearest. It may only be
  placed within reach of one. Worked out when the layout changes, never per tick. A plant whose `radiator_m2` is 0 runs on panels alone.
- **wear**: `life_run_h` (hours at full run from new to broken), `spares_kg` (a repair takes them from the site's pad store of `spares`),
  `repair_h` (crew time at the seat), `of` (the converter it wears; none = every machine of the building). Condition falls with the run
  share; under `spine.json wear.worn_below` the output falls toward `worn_output_at_zero` and a repair is posted; at zero it is off.
  A finished repair sets it to new; the spares leave as scrap. Nothing latches: a job is open exactly while the part is worn.
- On a **store** of `power`, `arrival_charge` is the share of its capacity it holds when the building goes up during play (none: `spine.json
  battery.arrival_charge`). A home may carry a generator and a store of power too (the crew quarters' roof): it stays a home, not a power source.
- **joined** (any part): `"joined": 1` marks a part a building got after saves of it were out there. A save from before is read without it, then gets
  the part, with batteries at the site's charge of the moment, so the save format stays. Put it after the kind's older parts of the same sort
  (stores and generators are kept by their place in line); the next such change is `4` (3: beams, panels and glass, 12-27). A change without it refuses the old saves, as before.
  A **resource** takes `joined` too (resources.json): it stands after the older ones, so the save still counts them right. A colony from before gets what
  its start brings of it now (the pad's `"start": { "robotics_kg": 200 }`), set down on its pad through the mass ledger.
  A scenario's **starting building** takes `joined` as well: the land is drawn round the starting buildings, so a colony from before is drawn without it.
- **was**, **was_till** (a resource, or a named part): the name it had in saves from before that round. `"was": "parts", "was_till": 3` on `beams`: what an
  older colony holds of parts is beams now, kilo for kilo. The older things keep their place in line.
- **before** in a `build_cost` (or an upgrade's): `{ "round": 3, "parts_kg": 300 }`, what it cost till that round. A site or a fitting under way in an older save
  counts what it has by the old price, then goes on at today's; what it no longer needs goes back to the stores.
- **sites_leave_kg** on a stock target (spine.json `store_targets`): building sites never take the last of it (spares kept for repairs).
- On a solar **generator**, `dust_loss_per_sol` takes output; under `wear.clean_below` a cleaning job (`clean_h`, no spares) is posted.
- **sensor** with `"law": "hatch"` on a room: a hole in its hull (events.json `hull_strikes`) empties it of people and shuts its hatches, and only
  rooms with one can be holed. A shut room's air is on nets of its own till it is patched and refilled; its machines stay on the site's. The
  refill is a demand in the homes band: gas from the tanks first, then the rooms next door down to events.json `refill_o2_floor_kpa`.
- A scenario's pad gets spares with `"start": { "spares_kg": N }` on its building.
- Hull patch kits: the pad's `patch_kit` store (`"start": { "patch_kit_kg": 2 }` is four). One mends one hole.
- A scenario's `"goal_counts": { "tiles": 16 }` sets how many of its building a goal of earth.json asks for there, by goal id, where the start has another number of them standing.
- A scenario's `"running_h": N` (default 0) opens the colony as if it had run N hours: every generator standing at the start is that far into its life, so a reactor is past its ramp at the first tick (the dev colonies use it so they open settled).

## A start part way through (a scenario's `underway`)

`start_midgame200.json` opens two Mars years in. Everything below is written into the state once, when the colony is made (`src/Sim/Underway.cs`): no
rule reads it afterwards, and a save holds nothing new. Names that do not exist are refused with words.

- `"seed": N` on the scenario: always that map (it wins over a drawn one), for a start whose dig sites stand on real deposits.
- On a building: `"built": 0.35` makes it a site with that share of its materials there and of its work done; `"condition": 0.2` sets its wear parts;
  `"fits": ["regolith_bags"]` puts upgrades of upgrades.json on it. Nothing checks here that an upgrade suits its building: look at its card.
- `underway.sol`: the sol it opens on. The clock starts there, so storms, flares, ships and launch windows of the sols before are over.
- `researched` (tech.json nodes), `experiments` (done, their points kept), `samples` (in the lab).
- `made_kg` by resource, `goals_met` (earth.json ids), `sites_done` (expeditions.json ids): the checklist so far. A goal the state already meets
  counts as met too. None of them pays: that MS was spent long ago.
- `people`: per need (`food water rest comfort company clean fit mood`) a from-to range, everyone somewhere in it. `landed_until` and
  `landed_curve`: when they came, as a share of the time so far (a curve over 1: most of them lately), four to a ship.
- `worn`, `dust`: from-to ranges for the wear parts and the panels. `walked`: times somebody went from the nearest lock to each building outside.
- `orders`: the player's own standing orders on the first tick: `night` (a plant's night shift), `survey` (a rover keeps surveying), `lab` (a job as
  tech.json has it, `node:air` or `exp:E-9`).

## people.json: who they are and how they feel

Needs settle and moods follow once an hour, in bulk (`src/Sim/People.cs`). `*_low` / `*_high`: what an empty or a full need does to where a
mood is heading; `*_settle_sols`, `*_fade_sols`: how fast. `traits`: `weights` on the pulls (food, water, rest, comfort, company, clean,
storm), a standing `mood`, `clash` (never both), `down_only` (weighs only what pulls down), `from_earth` (never on the Mars-born). `births`
and what follows it: children (`src/Sim/Births.cs`). hints.json `comfort` says what HALE-9 offers for the crew's biggest grumble.

## Plants (industry)

- **work_seat** `"serves": "operate"`: a plant's crew seat, `seats` colonists. Its converters run only with crew at it, in proportion
  (one of two seats filled: 62%, by the curve). `of` names the one converter it runs; none = every converter of the building. A converter it does not
  run (a relief valve) runs on its own. One operate seat part per building. Crew take a plant's seat when its band is the best work
  going and it has its inputs; they leave it at night. `"work": "dig"` files the seat under dig in the crew's work priorities
  (the regolith digger); none = operate.
  `curve`: the power the crew share is raised to (none = `spine.json` `work.curve`; 1 = straight). `of` may be a list of converters.
  `empty_run` (0 up to 1) makes it a building that is looked after instead: it never stops, it runs at `empty_run` + (1 - `empty_run`) x its
  care, which follows the crew at it over `spine.json` `work.care_fade_sols` (src/Sim/Staff.cs). It may sit on a generator's building too.
  The player's worker number (`StaffOrder` in the plan) says how many are kept at a seat; none = auto.
- A plant's output store full (`fill_to` reached, or no room) holds it back; with no store for an output at its site it does not run.
  The why line says which: "off: slag heap full", "waiting: crew (0 of 1 at the seat)", "waiting: steel (steel rack empty)",
  "waiting: power, industry band".
- A converter's inputs and outputs must balance by mass (vents and intakes included); an `intake_*` input takes from outside the colony
  (regolith dug, Mars air), a `vent_*` output leaves it (dross, volatiles, relief O2). Both are in the mass ledger.
- Repairs put the worn parts in the site's `scrap` store (the pad holds a bin) for the scrap crucible; with none they leave as scrap.

## Crops (the food ladder)

A converter with `"law": "crop"` is a canopy: `area_m2` under `ppfd_umol` (umol/m2/s) makes dry biomass at `rue_g_mol` (g per mol of PAR),
split by `harvest_index` into food and residue; `compost_share` of the residue is composted back in the beds (it returns the CO2 and water it
was grown from), `humus_share` of it stays in the beds as soil (needs a `soil` part, below), the rest goes to the waste bin. Photosynthesis as CO2 + H2O -> CH2O + O2 (laws.json `biomass_molar_mass`): Mars CO2 in through
its intake, clean water in, O2 into the building's own `o2_bottled` tank (give it a store and a relief valve, as every O2 maker). The light:
- `led_efficacy_umol_j` only: LED racks; their power is the input (area x PPFD / efficacy) and they run whenever they get it (the grow module).
- `glazing` only: sunlit beds, no power. Each tick the run is held to the sun on the ground x laws `sun_par_per_w` x glazing, as a share of
  `ppfd_umol` (why: "waiting: sun (dark)", "at 40%: the sun through its glass"). A dust storm dims it like a solar panel.
- both: fill LEDs that light only the gap the sun leaves under `ppfd_umol` (why: "off: the sun lights the crop"). Give them their own `band`
  (the ladder puts them in research: spare power).
A new crop building is data only: a header, a sunlit and/or LED crop part, a keep-alive converter (power in, nothing out), an O2 tank and valve.

**Soil** (food and soil, 12-23). A converter with `"law": "soil"` (`area_m2`, `mix_kg_m2_sol`, `keeps`) gives the building beds: it digs `compost` into them (`keeps` of it lasts, the rest is breathed off) until
they hold laws `soil_full_kg_m2`, and every crop part of the building then runs at most as far as its soil lets it, from laws `soil_raw_share` with
nothing in it to 1 at full. A crop building without one (the grow module) uses no soil. `"start": { "soil_kg": 150 }` on a placed building is what
the beds hold at the start. Taken down, a building's soil goes back to its site as compost. The composter makes `compost` from `waste`.
`earth.json`: `seat_brings` is what every colonist lands with (cargo lines and counts); `quiet` is how the "without Earth" number is measured; goals can ask
for `soil` (the best bed's share) and `quiet_sols`. `lessons.json` `when`: the moment a lesson waits for
(listed in the file); `first`: over after `until_sol`; `verb`, `press`: a button on the card and the console key it presses.

**The first ice core** (`"core": true` on one experiment of `tech.json`): the first core pulled near the base goes to the lab, the experiment starts by itself when it is in, and the ice is proven when it is done.
A running experiment is finished first; research is put aside and goes on after. While a core is in the base, an experiment with a `fetch` needs nobody outside. State: marks in the save's list
(`icecore:DEPOSIT:h|i:WHO`, `aside:SECONDS:JOB`), no new save field.

**What to build next** (`steps.json`; `core_walk_m`: how far anybody walks out for an ice core): `steps`, in order: `place` a kind (`count` of them, or as many as the goal `count_goal` asks for) or `do`: `check` (somebody walks to each
of `stops`: a `kind` of building, `what` they check there, and `said`, what they read there), `clean` (wipe the dusty panels), `survey` (ice near the base: the rover's radar, then a core on foot, till a drill has
ground to stand on), `test` (experiment `exp`; one with a `fetch` sends somebody out first), `robot` (the robotics kits in store get a machine each: its button opens the card that lays the machines side by side); `label`, `verb` (its button), `why` (one line, 45 letters); `after_core`: waits while an ice core is on its way through the lab. Over after `until_sol`; passed over once `passed_after` later steps are done.
A scenario with `ice_hunt` starts with no ice patch by the base: its first ice lies under some of the circles of `world.json` `deposits.near_*`. `panel_dust`: how much light its solar panels let through on landing.

**HALE-9's evening report** (`evening.json`): `events`, `good`, `next` are tried in their order; `when` is `log:KIND` (a line of the colony log) or a fact the
loader names (`bad_day`, `up_two`, `up_one`, `battery`, `content`, `all_in`, `all_runs`, `ship`, `sky`, `goal`). `plain`: nothing light beside it. `small`: ordinary work,
no news by itself. Every list needs more lines than `week_sols`, and no line may stand twice.

## Air chain laws and run-out clocks

- A converter with `"law": "co2_electrolysis"` takes `o2_kg_h` and `efficiency`: Mars CO2 in (an intake), bottled O2 out to its
  building's tank, CO vented, power from laws.json `co_to_co2_enthalpy` over the efficiency. `"law": "air_separation"` takes
  `power_kw`, `compressor_efficiency`, `separation_cop`, `delivery_kpa`: Mars air in, buffer gas (`n2_bottled`) out, the spent air
  vented (laws.json `mars_air_*`, `air_intake_k`, `co2_sublimation_heat`).
- In `resources.json`, `piece_kg` and `pieces`: something that comes in whole pieces is told by the piece everywhere ("2 robotics kits", not 200 kg).
- In `earth.json` `catalogue`, `not_sold`: true flies only with the ships that name it; it has no line in the shop.
- In `resources.json`, `picture`: its picture, `game/art/items/NAME.png`, cut from the sheets in `tools/items` by `cut.py`. No such file: a plain crate is drawn.
- In `resources.json`, `plain`: the short everyday word on a small key ("dirt" for regolith: "Place now, dirt comes later").
- In `resources.json`, `from` says who makes a Mars material ("your digger"): the build card's "150 kg of regolith from your digger".
- In `resources.json`, the `unit` of a `points` store is how an amount is written, `#` for the number: `"$#M"` makes 12 "$12M" everywhere the player reads it.
- In `resources.json`, `runs_out` (words, "buffer gas runs out"), `runs_out_then` (what follows) and `runs_out_cell` (the strip cell
  its row points at) put a forecast clock on that stock at the site holding least of it; Needs you shows it within twice the horizon.

## The tech map: `data/tech.json`

Nodes (`label`, `parents`, `lit_by` kinds, `research` { `lab_hours`, `samples`,
`for_kits`, `name` (what the lab works on: "Taller wind turbines"), `does` (what the work is) }, `words`), ordered parents first on load (a cycle or an unknown parent is refused). A node is **open** when its parents are all lit, **lit**
when it is open and a kind whose header `unlock` names it (or a `lit_by` kind) stands, **researched** after its lab job, **made on Mars**
once a kind of it built from `mars_made` material stands. Nodes say what may be built; the player never sees them as such.
`for_kits: true` on a node's research: Earth sells and ships that node's kits only once it is researched (the reactors); without it an Earth
kit never waits for research.
`tiers`: by group, a list from tier 1 up, each with `kinds`; `from` (one of these stands; `ran`: and has run), `made` (something of each was made here, `a|b` either),
`by_sol` (open from then whatever stands). A kind on a tier does not wait for its node's parents. `kind_needs`: what one kind asks for besides, `from` and `made`.
`experiments`: `lab_hours`, `water_kg` (clean water drawn over the run), `water_lost_kg` (burned and vented; the rest goes back to the
dirty tank), `points` (paid once its result is home, see The line to Earth; `lab.points_to_ms` Mission Support each), `requires` (kinds that must stand or nodes that
must be lit), `requires_kind` (hidden while that kind is not in the data). Levers: `samples` (start, per radar find, per survey find, per survey stop, per dig trip),
`lab.floor_sols` (an experiment that would leave the clean water under that many sols of the crew's drinking is refused at its start).
`tree`: the page the player sees, one box per thing the lab can find out, by its job (`node:ID` for a node's research, `exp:ID` for an experiment): `label`, `at` (column from 0,
row from 1 at the bottom, 8 by 6), `after` (jobs that must be known first; until then the lab refuses it and the page shows a shape in the dust), `line` (one or two plain sentences),
`found` (what is known once it is done), `note` (the lab notebook's line). Every node with research and every experiment needs one box; boxes stand after what they follow.
`fetch` with an experiment's `"fetch": { "kg": 2 }`: it starts outside. Somebody walks `walk_m` out from the lab, at least `clear_m` from any wall, between the `hours`, scoops for as
long as a survey takes and carries it in; the bench waits. How far the errand is stands in the save's list of marks (`fetch:E-1:g:2`), no new save field.
A scenario's `"tech": "open"` starts with every node open and researched (the dev colonies).

The lab's parts are converters with the laws `lab_bench` (the bench: runs while a job runs, crewed through an operate seat `of` it),
`lab_draw` (clean water to dirty) and `lab_burn` (clean water to a vent); they sit in the research band, under the spine's research
reserve floor on the clean water. A new node is data only: add it here and name it in the headers' `unlock`.

## Upgrades: `data/upgrades.json`
Mars-made parts the crew carry to a standing building and fit. A new one is an entry here and nothing else. (An in-place step to another building is
a header's `upgrades`, above: the two do not mix.)

| Field | What it is |
|---|---|
| `label`, `blurb` | Its name, and the line the card shows |
| `scope` | `building`: one building's own, in one of its header `slots`; it must have `gives` and `costs`, and it comes out again. `kind`: fitted once, at any building of the kind, then all of them have it; no `costs`, no slot, it stays |
| `fits` | The building kinds it goes on. Every change must find its part on each of them, or the data is refused |
| `group` | A building takes one of a group at most (a fast gearbox or a slow one) |
| `unlock` | Its tech map node. Its materials are Mars-made, so the node is researched first |
| `build_cost` | As a building's, with Mars materials only (no `kit_kg`) |
| `gives`, `costs` | The changes, below |
| `with` | Changes that come along where the building has the part, and are left out where it has none (no `says`): the bigger radiator of a machine that stands indoors. A room must be able to shed the heat of everything in it running at once, with any set of upgrades that go together, or the data is refused (`Colony.CheckUpgradeHeat`) |
| `helps`, `not_in` | The troubles HALE-9 offers it for, and those it would make worse: `power`, `steel`, `slow` (a site waits long on what this building makes), `water`, `food`, `bunks`, `wear`, `spares`, `hands`, `dust`, `queue` (when each holds: `src/Advice/DeckUpgrades.cs`, levers in hints.json `upgrade_from_sol`, `slow_sols`, `often_worn_sols`, `hands_share`, `queue_wait_min`) |
| `look` | What it looks like, read by the view alone. `model`: a name in `game/Models/Models.Upgrades.cs`. `per_min`: how often a minute its moving part goes round while the building runs. `on`: for every kind in `fits`, where it stands in the building's own frame: `x` (along its width), `z` (toward its front), `y` (up), m; `turn`, degrees; `size`, a factor. `roof` 1: it stands on the roof and goes with it; then `in_x`, `in_y`, `in_z`, `in_turn`, `in_size` say where it shows with the roof off. The hood, liner, bunks, control room, film and seals read sizes of their own there too |
| `hale` | HALE-9's line; `{building}` is the building's name |
| `slot` | 0: it takes none of the building's `slots` (left out: 1) |
| `work_as` | The family whose band its fitting job asks in (`research`: after everything else) |
| `covers` | It is laid over the whole room instead of fitted in a spot (regolith bags): `with` (the material), `thick_m`, `heap_share` (what part of it the crew carry from the heap; the rest they shovel up beside the wall), `crew_hours_t` (hours to fill, lift and lay a tonne). No `build_cost` of materials: the loader works out the tonnes for every kind from its walls and roof (heat `wall_m2` less the footprint) and laws `regolith_bulk_density`. The kind needs a `shield` part; `thick_m` counts on it as mass against radiation and, by laws `regolith_conductivity`, as warmth on walls and roof. When the building steps up a tier it comes off, and a job to lay it again starts with the old material lying there. Look `bags`: sacks on the roof and a bank of dug soil against the walls. Per kind the hull they follow: a box (`half_x`, `half_z`, `lie` of its leaning edge, `decks`, `step`), a barrel (`barrel_r`, `axis_y`, `from_x`, `to_x`, `sacks_from`: the height the sacks start at, `bank_z`: how far out the bank's inner line lies) or a drum (`drum_r`, `top`, `cap`: how much higher its middle is); `bank`: how high the soil gets (m), `clear_x`, `clear_z`, `clear_r`: a spot it stays off. How sacks and soil look is in `data/bags.json` (view only). Windows, hatches and fittings stay clear by themselves. A covering does not count towards goals that ask for fitted upgrades |
| `rounds` | A robotics kit: the machine runs without crew at `speed` of its full rate, day and night, while somebody drops by: `every_h` a visit is due (`visit_min` of work), from `slow_h` without one it slows, at `stop_h` it stands still. The clock runs only while it has work. Every kind in `fits` needs an operate `work_seat` with no `empty_run`; worker numbers, night shifts and named seats do not apply while it is on. In its words: `{speed}` `{every_h}` `{slow_h}` `{stop_h}` |
| `from_earth` | Its parts were made on Earth (a resource nobody here makes): no goal counts it, and with none in store the card offers to move one from another machine |
| `hale_home` | HALE-9's line where people live but do not work |

In the words of a covering these are worked out per kind from the physics: `{flare_now}` `{flare_then}` `{flare_times}` (a flare's dose that gets in), `{dose_now}` `{dose_then}` (cosmic rays, mSv a year), `{heat_kept}`, `{thick_cm}`.
Which rooms work on through a flare: `work_share` in `data/events.json` `solar_flares` (at most this share gets in). Life support, homes and food work goes on anyway.

A change: `part` (a part's type, or `special`) and `of` (its name, `serves`, `of` or `law`; left out: every part of that type), then what happens to it:

- `times`: a number by its key, multiplied. Two keys are not numbers of the part: `flow` (all a converter takes and makes, power apart, so mass stays in balance) and `power`.
- `add`: a number by its key, added to (`seats`; a sleep place's `room_m3`, what stands in the way of living there: the air stays as it is).
- `shift`: `{ from, to, share }`, that share of one output goes to another (brine to clean water).
- `put`: a whole part the building did not have (no store, no air volume).
- `shows`: a number to say only, where one change is both the give and the cost.
- `says`: the words after the number. The number itself is worked out from the change, so the card cannot say something else than what happens.

## Salvage: `data/salvage.json`

What comes back when a building is stripped instead of packed up. Mars materials and fitted upgrades come back whole either way; the rules below are for the Earth kit.

| Key | What |
|---|---|
| `work_share` | Crew hours to strip, as a share of the build hours |
| `spares_share`, `spares_most` | Spares = the `spares_kg` of its wear parts x the life left in them x this share, at most this share of the kit's mass |
| `kit` | Shares of the rest of the kit by material (steel, scrap). What is left is junk and leaves through the `scrap` vent |
| `kit_by_kind` | The same for one kind, in place of `kit` |
| `never` | Kinds that never come down |
| `dirt` | Materials the card does not warn about when they do not fit |
| `outgrown` | HALE-9's offer: a small kind in a row's `old` is outgrown when one machine of another kind makes `times` as much of everything in `makes`, `keep` others stay (`from`: only what is made out of that resource counts; remelted scrap is no new steel), and stripping gives `from_kg` that fits in the stores. `hale` is the line ({building}, {big}). No big kind is named, so a new plant counts by itself |

`src/Data/Salvage.cs` holds the one sum; the sim pays it out and the card quotes it.
`gone` lists building materials that never come back (a greenhouse's rinse water).

## The line to Earth (comms)
`"no_limit": true` on a mass resource (slag): it is heaped on open ground, so no store of it is ever full. Its store parts give no `capacity_kg`,
and the snapshot shows the capacity as infinite.

A resource of `"kind": "data"` (`airtime`) counts gigabytes: a store of it is `capacity_gb`, a rate `airtime_gb_sol`. It weighs nothing and is
in no ledger. A dish is a building (`data/buildings/comms.json`; the base's roof dish in `life_support.json`) with two converters and a small
airtime store: one of law `receiver` (`min_load` 1: while it runs the dish hears Earth) and one of law `radio` or `laser` (power in, airtime
out). On the transmitter: `flare_warn_h` (how long before a flare Earth's word reaches this dish) and `blind_below` (the share of clear-sky
sunlight its beam needs; a laser's). A new dish is data only.
`earth.json` `link`: the Sun's blackouts (`first_sun_sol` is the middle of the first, then every `windows.period_days`; `sun_days`), when HALE-9
speaks and warns of one, a person's calls home (`call_gb` a sol), how fast people get used to more or fewer, `down_after_h` (no dish has heard
Earth for this long: orders wait), and the two orbits for the light delay. No `link`: every order gets through.
`tech.json` experiments: `result_gb` (its result pays when that much has been sent), `samples` (rover samples used up), `repeat` (can be done
again). `people.json` `home_low`, `home_high`: the mood of few and many calls. `hints.json` `link_*`: when HALE-9 offers a better dish.
`spine.json` `band_of`: `lab_results` and `calls_home` rank the two users of airtime.

## Airlocks (special)

A building's `"special": { "kind": "airlock", ... }` makes it a lock: `suitports` (cycles that run at once), `pump_kw` (per port, drawn
for the whole cycle while that port cycles), `cycle_min`, `vestibule_m3` and `pump_down_kpa` (each finished cycle loses the vestibule's
gas left at that pressure). A colonist going in or out takes the lock of their site that gets them there soonest (the walk to it, the
whole cycles queued ahead of them over its ports, the walk on); one already standing at a lock uses it. A pressurised kind docks on a
free hatch (`docks`), so a new lock goes on the end or side hatch of a room. `"waiting_room": 1` (view only): the lock is a hall people wait
in, and its roof comes off with the others; without it the queue is drawn in the room it docks on.


## Vehicles: `data/vehicles.json` (vehicles design step 3)

A vehicle is a building on wheels. Two blocks:
- `rules`: numbers every vehicle shares (value objects like crew.json): `min_turn_radius_m` (16, Ivo: no kind may turn tighter),
  `gameplay_slowdown` (vehicles move this many times slower than their real speed, as in the old game), the driving grid
  (`coarse_cell_m`, `coarse_block_share`, `field_cache`, `plan_ticks`: the ticks a vehicle waits while its leg is planned off the sim thread), the look-ahead weave (`step_m`, `arc_count`, `pursuit_m`, `arrive_m`, `route_pass_m`,
  `ring_factor`, `stuck_m`, `stuck_replans`, the shunting search (`shunt_ahead_m`, `shunt_back_m`, `shunt_states`, `shunt_leg_states`, `back_cost`, `gear_change_m`), `dock_look_m`, `max_leg_m`, `building_clear_m`), trips (`reserve_frac`, `home_detour`, `dark_margin_h`,
  `dark_sun_deg`), what a moving vehicle maps (`explore_m`, `radar_confidence`, `radar_tonnage_error`), tracks (`track_spacing_m`,
  `track_max_points`), the route tool (`route_point_spacing_m`, `route_max_points`) and `park_spacing_m`.
- `kinds`: one entry per vehicle kind, a header (`name`, `model`, `footprint`, `blurb`) and `parts` exactly like a building's. What it can
  do is the parts it carries, never its name:
  - `{ "kind": "drive", "speed_m_s", "reverse_speed_m_s", "turn_radius_m", "max_slope_deg", "mass_kg", "rolling_resistance",
    "drive_efficiency", "aux_kw", "look_ahead_m", "half_width_m" }` (required): how it moves and what a metre costs
    (m g (Crr ds + climb) / efficiency + aux for the time).
  - `{ "kind": "store", "resource": "power", "capacity_kwh", "charge_kw", "discharge_kw", "round_trip" }`: its battery. None: it never
    runs flat.
  - `{ "kind": "work_seat", "serves": "drive", "seats": 1, "work": "drive" }`: the driver's seat, filled like a plant seat by a colonist
    who does drive work. None: it drives itself.
  - `{ "kind": "sensor", "law": "ground_radar", "strip_m" }`: maps a strip either side of its tracks for ice.

A pad is any building whose `special` is `{ "kind": "vehicle_dock", "charge_kw", "bay_m" }`: its footprint is the bay (the far `bay_m`)
and the straight lane in (nothing may be built on it). It charges the vehicle on its bay through an ordinary demand in
`spine.band_of.rover_charging`. A scenario's `"vehicles": [{ "kind", "id", "pad", "site"? }]` puts vehicles on pads at the start (more
vehicles than pads park in a row beside the first pad). A new vehicle kind is a new entry in `kinds` and nothing else.
- `"yard_m"` on the special: clear ground in front of the bay's open end; nothing may be placed there, and the pad may not face a wall.
- `"brings": "<vehicle kind>"` on the special: the vehicle comes in the pad's kit. It stands on the pad when the pad is built and goes back in
  the crate when the pad is taken down (the teardown waits for it to come home).
- `rules.shunt_ahead_m`, `shunt_states`: a planned leg that gets stuck with its corridor open shunts back and forth onto it (hybrid A*).

### Hauling (vehicles design step 5)
- A vehicle part `{ "kind": "store", "resource": "cargo", "capacity_kg", "load_kg_h", "unload_kg_h", "trailer_kg"? }` makes it a hauler:
  it carries any mass resources up to `capacity_kg`, and the trailer plus the load add to its driving mass (a full trailer costs more energy a metre).
- A building store with `"haul_out": true` is a pickup: what piles there waits for a hauler instead of walking anywhere. Loading is an
  ordinary demand ("Loading", building band) from the pile into the parked hauler at `load_kg_h`; tipping fills the drop's stores at
  `unload_kg_h`, never past their room.
- Haul trips are wants like any trip: by day, a hauler with a driver free goes to the fullest pickup whose pile is at least
  `rules.haul_trigger` of a load, loads until full, empty or `haul_wait_h`, drives to the base building that takes those resources and tips.
  It stops `haul_spot_m` beside a building on the side facing home. A hauler still carrying `haul_trigger` of a load goes straight to a drop.
- Pad swap: a vehicle parked off-pad below `swap_below_frac` charge takes a pad whose vehicle is idle and at least `swap_full_frac` charged;
  that one parks. One swap a site at a time.
- One kind of load at a time (water, or soil, or a kit). Tipping stops at `rules.haul_fill_frac` of the base's room, so the recycler keeps some.

### Field work: sites too far to walk (ice outpost)
An `own_grid` building more than `rules.ride_beyond_m` from the base's home is reached by vehicle only. A driver takes a rover with a cargo
part: loads what the site still needs at the pad (kit, building materials, spares), drives out, unloads, and works there (levels, builds, wipes
panels, repairs, takes down) until it is time to be home before dark. A trip needs `field_work_min_h` of working time left out there. While a
trailer fills from a pickup the driver does the jobs waiting there. Orders the player gives by hand still send people on foot.

A header `"power_reach_m"` on an `own_grid` building lets power kinds (sources, batteries) stand within that distance of it, out of the base's reach: they
join its grid, not the base's, and do not extend where the base may build. The layout keeps which building each feeds (`Field`).
The special `{ "kind": "melt_pool", "pool_kg", "loss_kw", "pool_area_m2", "depth_scale_m" }` gives a building a pool melted in ice: it loses `loss_kw`, freezes when its
melt heat is gone, and starts frozen. A part with `"keeps": 1` heats it; the other parts run only while it is liquid, and give
1 / (1 + depth / `depth_scale_m`) of their rate as it sinks.

### Worn ground (ice outpost)
Wheels and boots (`wear_foot_t` a walk, booked once when it sets off; walkers up to `walk_road_gain` faster) wear the ground on a `wear_cell_m` grid, in tonnes driven over a cell. Once a sol, at `wear_grade_h`, cells are graded: prints
(`wear_prints_t`), a compacted track (`wear_track_t`), a road (`wear_road_t`). Each grade gives a third of `road_gain` more speed and range, and
the planner prefers it. (Round the base boots also leave a finer picture on a `foot_cell_m` grid, prints, paths and roads by `foot_prints_n`, `foot_path_n`,
`foot_road_n` walks; it changes no rule.) Cells unused for `wear_fade_grace_sols` lose their wear by `wear_fade_per_sol` a sol. Saved.
A drive part with `"needs_track": 1` hauls by itself only where ground of `track_stage` leads from its pad to the pickup, with no gap over
`track_gap_m` (the first `track_yard_m` from the pad are free), and keeps to it (`offtrack_cost`). It has no `work_seat`, drives on through a
flare, stops for a dust storm, and picks hauls before the driven ones. `"at_night": 1` keeps it driving in the dark; a cargo part's own `"haul_trigger"` overrides the rule.
- Cargo aboard is in the mass ledger; loaded minus tipped must equal what rides in trailers every tick.

## inside.json

How a room looks with its roof off, cut open where the camera looks in and lit by its own lamps (view only). `version` picks one of `versions`, which say how much of the roof stays; the rest is what stays of a cut wall (`sill_m`, a low strip of the real wall; `sill_line_m`, the thin dark line along its top; `foot`, the steel channel it stands in), `frame_m`, the dark band along the cut of the roof, and the strength of the lamps. `rooms` lists the kinds cut open besides the first base, by model name (the buried homes as `storm_bunker`, `habitat_vault`, `habitat_gallery`, `habitat_complex`, the airlocks as `suitport_shell`): two `lamps` (`x`, `z`, `len` in metres from the room's middle, `power`), `wall` for the strip along its back wall, an optional `colour`, `dust` and `dust_from_x`; a kind without an entry keeps its waist-high walls. `suitport_pad` is the dust and the prints on the grating before the suitports. `room_fill` is the light these rooms get from the side one looks in at. Its own `_` lines explain every key. Read by `game/View/Inside.cs`; a missing key stops the game at the start with a line that says which. `--inside A` draws the other version. `docs/journal/inside-look.md`, `docs/journal/inside-look-rooms.md`, `docs/journal/cutout-low-wall.md`.

## machines.json

How machines, rovers and airlocks move (view only): which loose part of a model turns, slides or glows over its cycle, and which converter has to run for it. `airlock` also has the steps of a trip through a suitport as shares of the lock's cycle: `walk_in`, `climb_in` and `wake` are seen where the lock is cut open. Its own `_` lines explain every key. Read by `game/View/Machines.cs`; a wrong name stops the game at the start with a line that says which. `docs/journal/machines-that-move.md`.
