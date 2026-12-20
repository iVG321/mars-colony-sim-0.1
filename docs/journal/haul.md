# Crewed hauling and digging (12-20, vehicles design step 5 + the dig-near half)

Ivo's calls (thread "Add crewed hauling and digging", 12-20, design doc /mnt/project-files/vehicles/vehicles-design.md): scout, then haul,
then dig after the first few sols. Hauling starts crewed (a driver, a rover, a trailer; it costs colonist time); driverless haulers are
step 8. Near-base icy regolith (a few to 30% ice) is dug and the dirt hauled to a melter at base; most of it (~70% or more) is rock and
ends on a tailings pile. A dig site in the field needs only a minimal rule: gentle slope over a found deposit, the slope limit a data
lever (levelled pads stay step 4). Vehicles are data rows, abilities are parts, nothing hard-coded; a new vehicle is data only. Trips and
hauls are wants and jobs through the solver, no separate rover brain. Life support never depends on a vehicle. Fix the gap from step 3:
more rovers than pads left the spares uncharged. Rodwell outposts (step 6) are not in this job.

## Quarry (old repo)
- Rules only: RASSOR-style bucket drums (250 kg/h class, ~1 kW), hauler 1 t loads, loading/tipping times, 15 deg dig limit (IPEx),
  charging pads 3 kW, the old "spoil pile" and tailings idea.
- Rot left behind: driverless digger with its own trip loop, haul legs as a private planner, ice only by rover, hand-kept fetch state.

## What it does
- `dig_site` (data/buildings/water.json, 6 x 6 m, kit 300 kg): `own_grid` (its own solar mat 20 m2 + 10 kWh battery, never on the base
  nets), `digs: icy_regolith` (placed with its centre on a found deposit, slope under `terrain.slopes.dig_max` = 15 deg), bucket drums
  250 kg/h nominal, re-split by the deposit's real ice share (`deposit_split`), into two `haul_out` spoil bins (1 t soil ice, 3 t soil rock).
  It runs on its own; no crew seat.
- `soil_oven` (base, 4 x 3 m, kit 400 kg): ice screen 30 kg/h soil ice -> ice (1.26 kW), spoil kiln 70 kg/h soil rock -> regolith
  (1 kW), a 60 t tailings heap. The ice goes to the existing melter chain.
- `haul_rover` (data/vehicles.json): drive part, 30 kWh battery, driver seat, and a `cargo` store part (1000 kg, trailer 250 kg, loads
  1000 kg/h, tips 2000 kg/h). Starts parked beside the pad in the three scenarios. Its driving mass counts the trailer and the load.
- Haul trips (src/Sim/Haul.cs): wants like the scout trips. By day a hauler picks the fullest pickup with at least half a load, its driver
  is a drive job, it drives out (legs planned off the tick as before), loads through an ordinary demand (kind 11, "Loading", building
  band), drives to the base building that takes the soil, tips by room, heads home. Leftover aboard (oven full) rides along and goes
  straight to the drop next time.
- Pad swap: a parked vehicle under 90% gets a pad whose vehicle is idle and 98%+; that one parks. One swap a site at a time.
- Ledgers: cargo aboard is in the mass total; a haul ledger (loaded - tipped = aboard) is checked every tick.
- View: dig site and soil oven models, a trailer with a soil load that fills with cargo, card rows "Trailer" and "Haul".
- Save format 15 (cargo, haul stages, dig sites digging map deposits). Old saves are refused by name.
- Runner: `--dig` (bot places the oven at sol 0 and a dig site on the first found icy regolith, logs every haul and a per-sol line,
  saves and reloads mid-haul).

## Numbers (start_4crew, --scout 2 --dig)
- Deposit found sol 4.25, 722 m out, 5% ice. First load sol 5.4. 15 loads tipped by sol 30, tailings 20 t, the oven's ice bin fills
  (the melter is the limit, so some ice waits in the trailer). 0 deaths, every ledger balanced, saves mid-haul load back equal.
- dev_24crew 40 sols: 17 loads, 0 deaths. start_tight 60 sols: dig site built, but the oven stalls at 32% built (tight start has no
  power for the industry band; same on main).
- 1000 bench: 1.27/1.46 vs main 1.30/1.13 ms a tick: noise. 0.11 ms a tick at 4 crew with the hauler running.

## New levers (all in data)
`terrain.slopes.dig_max` (15 deg), `rules.haul_trigger` (0.5), `rules.haul_spot_m` (6), `rules.haul_wait_h` (2), `rules.swap_below_frac`
(0.9), `rules.swap_full_frac` (0.98), the dig site's drums/solar/battery/bins, the oven's screen/kiln rates, the hauler's cargo part.

## HALE-9
Pressure, O2, CO2, temperature: no change. Water: extra ice into the melter is a bonus; life support never waits on a hauler (the near
patch and drill stay).

## Known gaps
- The dig site has no wear or dust cleaning yet; its solar mat dusts down forever.
- Tight start can't power the soil oven.
- The hauler stops where a free coarse cell is, which can be 20 m from a field site with rocks round it.
- The trailer is drawn rigid behind the rover; pad crates are not hauled (capsules land on the pad already).
- Cloud shots (OpenGL) draw kit models flat brown; on Penka's Vulkan they have colour.
