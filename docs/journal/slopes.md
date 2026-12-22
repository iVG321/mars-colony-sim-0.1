# Building on slopes (12-22, vehicles design step 4)

Why: past the base the map had craters, ridges and dunes, and none of it mattered to a builder: everything stood on one flat 150 m plate and
anything off it was refused. The old game's rule was: gentle slopes are levelled for you and the cost is shown, steep ones are refused.
This brings that over, and pulls the hills in to 40 m from the base so a player meets them.

## What a player gets
- **Placing**: contour lines every 0.5 m (heavier every 2 m), amber where it slopes, red where nothing can stand. The ghost stands at the level
  it will get, with squares for what is dug off (amber) and filled in (blue), and one line: "fits here once the ground is levelled:
  2.8 m³ to move, 0.9 more crew-hours".
- **Building**: the crew put stakes round the ground, dig it level (the hill changes shape as they go), then build. Levelling needs no kit, so it
  starts while the crates are still on their way. Rocks up to 2.5 m on the spot are broken up and count as work.
- **Rows**: a building close to another at nearly the same height takes its level, so a solar row makes one terrace and not a staircase.
- **Rooms**: docked rooms share one floor. A chain of rooms into a hill cuts a trench: on seed 3 the first habitat past the flat costs 0.2
  crew-hours, the second 30, the third 147, then the ground is too far from the floor. The land pushes back on long straight bases.
- **Moving**: walkers slow down uphill, rovers lean with the ground and pay for the grade in battery (their drive maths had that already).
- **Taking a building down** leaves its levelled ground where it was. Building there again is free.

## Where the numbers come from
Old game (`reference/old-data`, terrain.slopes): walk below 30°, building below 15°, 0.75 m³ of soil a crew-hour, 2.5 m the deepest cut, the
Tobler walking rule. Rover limits stay in `vehicles.json`. New, all in `data/world.json` with a source or marked as a guess: rock clearing 0.5 m³ a
crew-hour, 30° banks (angle of repose), a 1.5 m shoulder, terraces within 4 m and 0.5 m. **Levers**: `flat_margin` (150 → 40 m: how soon the hills
start), `level_rate` (3 m³/h was tried: slopes cost nothing and stopped mattering), `pad_max_relief`.

## How it works
- `World/Land.cs`: the baked map with the levelled pads laid over it; one owner of "how high is the ground here". Recut when the layout changes, nothing per tick.
- A building keeps its floor height and its levelling work (save format 22; older saves are refused). The map itself is still never saved.
- The sim, the ghost, the runner and the view all ask the same check, so the ghost never promises what the sim refuses.
- The view rebuilds only the terrain chunks a pad touches, on worker threads, in six steps as the ground is dug.

## HALE-9 check
Nothing here touches air, power or life support. The start stays on flat ground, so the first sols play as before. Levelling is crew time outside:
a big cut early costs hours the base may need, and the card says how many before you click. Work outside still stops for storms, flares and night.

## Checked (headless, on the final sim code)
- HALE-9's hints followed to sol 300: normal start and tight start, nobody dead, ledgers balanced.
- Build check and save check (saves every 20 sols to 60) pass. Seed 3 to sol 14 with a turbine, a digger, a battery and tiles on slopes: nobody dead.
- 1000 crew: 2.4 to 2.6 ms a tick against 2.0 to 2.4 on main on the same box; the two overlap from run to run.
- On 8 seeds 85 to 98% of the ground out to 200 m can take a 12 m room, at a price.
- Clicked through in the running game with scripted mouse clicks, on a software renderer at 1 to 2 frames a second. **Not checked**: how smooth it is on a
  real graphics card, with 1000 colonists above all.

## Rough edges
- A walker's way is picked by distance, not by climb: they will walk over a hill they could go round.
- Every pressurised room must join the base, so there is no second block on its own terrace yet.
- Where a docked room needs more dug off than filled in, the extra soil just vanishes: no heap, no regolith in stock.
- The bot builds only on the flat, so the sol 300 runs say slopes broke nothing, not that a hillside colony balances.
- No machine levels ground yet. A blade on a rover is the natural upgrade (`level_rate`). Tracks and roads are their own step.
- There is no ship landing pad: the old game had none either, ships still set down on the clear ground by the cargo pad.
