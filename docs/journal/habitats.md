# Habitats (12-21, task/m1-habitats)

The habitat ladder for 0.1. The old repo was quarried for rules and numbers only (reference/old-data devices.json `habitat_inflatable`,
`habitat_hall`, `habitat_vault`, `passage`, `corridor`, `storm_bunker`, `regolith_wall`; constants `radiation.*`). Every kind is data
(`data/buildings/homes.json`); nothing about a tier is in code.

## What the old game had, and what came across
| old kind | old numbers | here |
|---|---|---|
| habitat_inflatable | 32 bunks in 240 m3 (7.5 m3 a bunk) | **Inflatable habitat**, tier 1: 6 bunks in 250 m3 |
| habitat_hall | 64 bunks in 500 m3 | dropped: tier 2 is now buried |
| habitat_vault | 128 bunks in 1150 m3 under a 2 m mound | **Bermed vault**, tier 2: 24 bunks in 928 m3 under 2.5 m |
| (none) | | **Mined gallery**, tier 3: 64 bunks 6 m down |
| (none) | | **Underground complex**, tier 4: 160 bunks 10 m down |
| passage / corridor | 4 m, 10 m3 | **Passage** (5 m fabric tube) and **Buried passage** (5 m brick culvert under 2.5 m) |
| storm_bunker | 4 seats, sealed loop | not a kind: every buried home is the storm shelter (dose below) |
| regolith_wall | a berm | not a kind: the cover is the home's `shield` part |

The old bunk counts were the obvious error: 7.5 to 9 m3 a bunk is a tent of bunks. NASA's minimum acceptable net habitable volume for
long stays is about 25 m3 a person.

## Headcounts
Each bunk gets 25 m3 of net habitable volume (NHV): sleep, hygiene, galley and common space. Work, farms and the gym are other buildings.
Pressurised volume = beds x 25 / NHV share. The ISS has 388 m3 habitable of 916 m3 pressurised (0.42). A home has fewer racks: 0.6 for
the kit inflatable, rising to 0.75 for the big complex, whose plant sits in its own rooms (assumption, a lever in the notes).

| tier | kind | bunks | pressurised m3 | m3 a bunk | NHV share | footprint m | soil over the crew | GCR dose mSv/yr | made | bunk price MS a bunk-sol | vs the tier below |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | T1 base (start) | 4 | 180 | 45 | | 11 x 5 | none (10 g/cm2 skin) | 253 | Earth | 0.0125 (not sold) | |
| 1 | Crew quarters (unchanged) | 4 | 120 | 30 | | 11 x 5 | none (10 g/cm2) | 253 | Earth kit 3.2 t | 0.00958 | |
| 1 | Inflatable habitat | 6 | 250 | 42 | 0.60 | 9 x 9 | none (5 g/cm2 fabric) | 242 | Earth kit 6 t | 0.00897 | 0.94x crew quarters |
| 2 | Bermed vault | 24 | 928 | 39 | 0.65 | 29 x 12 | 2.5 m (395 g/cm2) | 40.5 | Mars | 0.00455 | 0.51x |
| 3 | Mined gallery | 64 | 2285 | 36 | 0.70 | 24 x 28 | 6 m (910 g/cm2) | 2.9 | Mars | 0.00296 | 0.65x |
| 4 | Underground complex | 160 | 5330 | 33 | 0.75 | 36 x 32 | 10 m (1510 g/cm2) | 2.9 | Mars | 0.00190 | 0.64x |

Bunk price: `ECON_DEBUG=1 dotnet run -c Release --project tools/economy`, the "price bunks" rows (kit and Mars materials over the horizon,
the build crew-hours at a working hour's keep, and the bunks' and cabin systems' power, per bunk-sol). Each buried tier is 0.5 to 0.65x
the one below.

**1000 colonists**: seven complexes (1120 bunks) and six buried passages. `dev_1000crew` houses 1000 in 11 homes (1222 bunks) and 8 passages.

## Digging (build_cost dig_m3 / spoil_m3 / spoil_to)
Underground is crew time and spoil volume, not terrain. `dig_m3` adds `dig_m3 / crew.json dig_m3_per_crew_h` hours to the site's work.
20 m3 an hour is an assumption: Earth compact loaders move 30 to 60 m3/h, and the rate is taken at a third for Mars (RASSOR 2.0 is the
low-gravity excavator reference). Spoil, the ground not put back as cover, comes in from Mars (intake vent) as the work goes and lands in
the site's regolith stores (the tailings heap, the soil oven's heap). What they cannot hold is tipped on the spoil heap (the `spoil` vent).

| kind | ground moved | digging | spoil |
|---|---|---|---|
| Bermed vault | 2000 m3 (trench, then the same soil back over it) | 100 crew-h | none |
| Mined gallery | 2600 m3 | 130 crew-h | 3900 t |
| Underground complex | 6000 m3 | 300 crew-h | 9000 t |
| Buried passage | 120 m3 | 6 crew-h | none |

Mars materials (placeholders, scaled to the farm hall's vault): vault 2500 kg parts + 3000 kg bricks + 150 kg polymer + a 400 kg Earth
core (its steel barrel holds 56.5 - 14 kPa: hoop stress pr/t puts it at 1.1 mm of steel, 2.7 t over its arch). Gallery 2500 parts +
3000 bricks + 500 polymer (the gas-tight liner) + 600 kg core. Complex 4000 + 4000 + 700 + 900 kg core.

## Physics
- **Cover and pressure**: overburden pushes back on the 56.5 kPa cabin at rho g h, which is 14 kPa under 2.5 m, 33.5 kPa under 6 m and
  55.8 kPa under 10 m. That is why the deeper tiers need less structure a bunk: at 10 m the soil holds the cabin's air in.
- **Cosmic rays**: `laws.json gcr_curve_*`, from Curiosity's RAD (Hassler et al. 2014, Science 343): 232 mSv/yr on the surface (0.64 mSv
  a day), a build-up peak near 28 g/cm2, then falling to the curve's floor of about 3 mSv/yr past 560 g/cm2. Log-interpolated
  (src/Laws/Radiation.cs). Each colonist's dose builds up where they stand (the open ground's outside, the building's inside). The
  cards show it against the 600 mSv career limit (NASA-STD-3001 Vol. 1 Rev. B, `career_dose_limit_msv`); nothing acts on it yet.
- **Ground heat**: a buried room's walls see the ground, not the air: the year's mean outside temperature (about -70 C here) plus the
  outside swing damped by exp(-cover / skin depth). The skin depth sqrt(k P / (pi rho c)) is about 0.8 m over a Mars year
  (k 0.039, rho 1500, c 800), so at 2.5 m the swing is down to 4%. Buried homes lose 0.9 to 1.2 kW through their walls against the 20
  to 40 kW their crew, beds and plant make, so they carry surface radiators sized for a full crew asleep with every machine on.

## The sim (src/Sim/Homes.cs)
- Before this, every colonist's home was the site's first sleep place, and all body heat went into that room. Now each colonist has a bunk
  in one home on their site (`_bed`, `_bedSlot`, saved; save format 16). Newcomers take the first free bunk in layout order, and nobody is
  moved once housed. They sleep at their own home's bunks, eat at its galley (big homes: Walk.Spot's grid, the galley the first third),
  and their warmth reads the room they stand in.
- Body heat lands in the room the colonist stands in. An airlock's queue waits in the nearest room that is not an airlock: 77 crew
  queued in the 4 m lock of the 200-crew colony cooked it before that rule.
- A new room starts at what its walls see: the outside air on the surface, the ground under soil (about -70 C). A buried home's heater
  warms it over its structure's heat capacity in about two sols (a test gallery built at sol 5 in the 200-crew colony was at 21 C a
  sol later). No home takes a newcomer while its room is under the life support floor (`spine.json heat.life_support_floor_k`): until
  then they sleep crowded in the site's first home, so a move into a cold home cannot chill anyone.
- Per-tick cost: one pass over the colonists to count bodies per room (done again at the heat pose, so a loaded save heats as the
  unsaved run) and one over the places. `AssignBeds` only works for the bedless.

## HALE-9 check
- Every new volume has its pressure, O2, CO2 and water through the site's one air net and water nets (all pressurised rooms dock), and its
  own temperature (heat part). The 200-crew colony held O2 19.20 kPa and CO2 0.401 kPa for 60 sols.
- The alarms still trip: the room alarms loop over every volume (`Deck` cold and hot alarm lines), and O2 and CO2 read the site's net.
- Nothing vents into the cabin: the amine plants vent CO2 outside, spoil goes to the regolith stores or the spoil vent, and the O2 feeds
  take bottled O2 into the cabin, which is their job.
- Moving between homes cannot suffocate anyone: the air is one net per site, passages are pressurised rooms, and an undocked room cannot
  be placed. A colonist walking from home to home stays in the same air.

## Runs (Release, Windows)
| run | result |
|---|---|
| `--sols 60` (the 4-crew start) | 0 deaths, ledgers balanced, the sol-52 crew landed into the crew quarters' 4 bunks |
| `--scenario data/scenarios/dev_200crew.json --sols 60` | 0 deaths, 200 of 262 bunks, homes 20-24 C, doses 1.5-41.6 mSv by sol 60 (the vault 40 mSv a year, the deep homes 3) |
| `--scenario data/scenarios/dev_200crew.json --check-saves 5 --sols 15` | the loaded run equals the unsaved one |
| `--check-saves 20 --sols 100`, `--check-build`, `start_tight --sols 60` | pass |
| `--scenario data/scenarios/dev_1000crew.json --bench 6000` | 0.191 ms/tick, 1000 alive: at 10x (10 ticks a second) about 2 ms of sim a real second, 0.03 ms a 60 fps frame |
| the 200-crew colony with Mars materials stocked, a gallery site placed (scratch) | dug, spoil booked (3900 t: 60 t to the soil oven's heap, the rest tipped), built by sol 5, warm a sol later, ledgers balanced |
| `--crew 1000 --bench 3000` | 0.746 ms/tick (main 0.731) |

## Data levers
`crew.json dig_m3_per_crew_h`. In homes.json: each home's `seats`, `volume_m3` and the NHV share in its source note; `cover_m` and
`shell_g_cm2`; the cabin systems' W/m3 (3, 2 and 1.2: big halls light by the deck under one air handler); 30 W a bunk; the Mars
material masses and Earth core prices (earth.json `kit:habitat_*`); `dig_m3` and `spoil_m3`. In laws.json: `gcr_curve_*`,
`regolith_bulk_density`, `regolith_specific_heat`, `career_dose_limit_msv`.

## Gaps
- A new room's first air fill comes out of its built mass, as for every room in 0.1. A complex really needs about 2.3 t of N2 and
  1.3 t of O2 to fill.
- Spoil is not hauled: it lands straight in the site's regolith stores. There is no spoil heap building, and no digger speeds the digging.
- The view draws the deck at grade (no camera below ground). The cutaway's section band stands for the depth.
- No solar particle event yet, so the shelter role is the dose numbers. Dose has no health effect yet.
- The crew quarters' 3.2 t kit is light for 120 m3 (TransHab's 39 kg/m3 gives 4.7 t). Left unchanged.
- The buried homes' O2 comes from the colony's bottled O2. A small colony that builds a vault without an oxygen plant runs its air down
  (the forecast shows it).
- A 90-degree turned big home draws its bunk grid in its own frame, while the crew walk the world grid. Exact only at 0 and 180 degrees.
- `dev_50crew` dies of thirst at sol 10 on main too (the water recyclers' limit), unrelated to homes.

## Fixes before the merge (12-21, review findings)
- **The ladder is reachable from the normal start.** The base's only free hatch is its east one (the airlock has the west), and the
  Kilopower's 30 m keep-out from homes and the battery and solar row covered it. `start_4crew.json` now keeps the east line free: the
  solar row and the battery stand south (y -12), the Kilopower 50 m south-west (-30, -40), the icy patch north-east (34, 30), out of a
  vault's reach and its drill's 15 m keep-out. `--place-auto habitat_inflatable,habitat_vault` puts the inflatable on the base (10, 0) and
  the vault on its far hatch (29, 0); a vault alone docks on the base (20, 0). The depot sells the first rung before the next window
  (about sol 830): an inflatable kit (43 MS), the vault's Earth core (7 MS) and two passage kits (4 MS), at its 1.8x of the catalogue.
- **HALE-9: a new home's warm-up froze the lived-in base.** A vault built in a 4-crew colony asked its 6 kW heater in the life support
  band (it starts at the ground's -70 C), took an equal share of a short battery and left the base at 6 C. An empty room under the life
  support floor (nobody standing in it, nobody's bed in it) now warms in the homes band; the floor is life support again once anyone is in
  it or once it is over the floor (HeatWear.PoseHeat, one more count in the colonist pass). Same run after: the base held 15.8 C at worst.
- **The dev colonies open settled.** Every reactor started cold on a 6 h ramp, so at 08:00 the 1000-crew colony cut 156 life support and
  homes demands. Scenario `running_h` (24 in dev_200crew and dev_1000crew) starts the generators past their ramp: 0 such cuts in 4 sols.
- `crew.json bunk_grid_seats` (9) replaces the `> 8` in Walk.Spot.
- Runner `--save-for item[,item]`: the hint player saves up for those depot lines and buys each as soon as it can.

| run (cloud, Release) | result |
|---|---|
| normal start, `--save-for` 4 solar tiles then the inflatable and the vault core, `--place-auto habitat_inflatable,habitat_vault --sols 60` | inflatable bought sol 18.75, standing by sol 25.8; the sol-52 crew sleep in it (4/6); 0 deaths, ledgers balanced; coldest lived-in room 18.2 C. The vault site has its core and waits for Mars bricks |
| the same start with the industry's output stocked (scratch: 3 t bricks, 3 t parts, 200 kg polymer), vault only | dug and built by sol ~20, 24 C, the sol-52 crew move in (4/24), 0 deaths |
| `--check-saves 20 --sols 100`, `dev_200crew --check-saves 5 --sols 15`, `--check-build`, `start_tight --sols 60`, `--sols 100`, `dev_200crew --sols 60` | pass, 0 deaths |
| `dev_1000crew --bench 3000` | 0.373 ms/tick (branch before these fixes 0.431, same box) |

Gap the run shows: the vault's 2.5 t parts, 3 t bricks and 150 kg polymer do not come in 60 sols at 4 crew (78 kg of parts by sol 60,
no bricks; one polymer plant makes 150 kg in about 125 sols). The vault is a sol 100+ building for a small colony unless the industry
speeds up. An empty home also costs its full night heat (an inflatable about 3.5 kW at -90 C), so the first rung wants more power first.
