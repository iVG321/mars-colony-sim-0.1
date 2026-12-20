# Terrain and the World layer (12-20, vehicles design step 1)

Ivo's design (/mnt/project-files/vehicles/vehicles-design.md, decided 12-19/20): the map matters, random seed per start, port the old
terrain rather than reinvent it, dense rocks so rovers can't drive straight, keep the start build zone flat (no pads yet).

## Quarry (old repo `sim-core/World/`, quiet since 12-10: solid)
- Came over as they were (namespace and the data reader only): `Terrain.cs` (craters, ridges, dunes, patterned ground, the bake),
  `Ground.cs` (obstacles: rims with gaps, pits, boulder halos and blotches, loose boulders, outcrops, ripples, polygons),
  `Relief.cs` (fBm plain with MOLA's Hurst exponent, eroded scarps with ramps, talus and rock fields).
  Two small edits, both marked "0.1": the flat build zone counts as kept ground in `Ground.Kept` and in `Relief`'s keep distance.
- The data reader (`src/World/DataSet.cs`) is a small copy of the old DataSet with the same calls, so the generators read the old
  data block unchanged (`data/world.json` = old `scenario_p0.json` terrain block, sources and statuses kept).
- Rewritten for 0.1: `WorldMap.cs` (the frame between the sim's metres and the generators' map frame, the bake onto a 2 m grid, the flat
  zone, the queries), Nav reading blocked cells, the placement check, `game/View/TerrainLayer.cs` (the old TerrainView minus pads, wear and
  ice: chunks, three levels of detail, skirts, rocks as MultiMesh; heights from the sim's baked grid).
- Not taken: SimGround's levelled pads (design step 4), SimWear and the wear shader inputs (step 7), the old Pathfinder.

## What it does
- A colony's map = (seed, data/world.json, the scenario's sites). Baked once in `SitePlan.Bake` (Create and Load), shared by every copy
  (forecasts), never changed. Save format 12 holds `_worldSeed` only.
- Seed: a new game from the menu draws a random one; `--seed N` (game and runner) fixes it; headless runs and benches without `--seed`
  use `world.default_seed`, so they repeat.
- Flat build zone: the box round every site's buildings and ground patches + `world.flat_margin` (150 m). Height 0, nothing generated;
  the land fades in over `terrain.zone_margin`. Building outside it: refused, "off the flat build ground: levelled pads come later"
  (or the rock/rim/slope reason) until pads come.
- Dense rocks (Ivo 12-20): loose boulders 40 -> 2500 per km2, boulder blotches 0.5 -> 6 per km2 (60-160 each), rock fields 6% -> 12%.
  About 35k boulders and 40k rubble cells on a 4 km map; 4-6% of cells blocked for walking.
- Nav: a site's walking grid takes the map's blocked cells (boulders >= 1.2 m, rims, pits, outcrops, rubble, ground over 30 deg) and its
  line-of-sight checks walk them too. On the flat zone nothing is blocked, so starts cost what they did.

## Numbers (cloud box, 4 cores)
- Bake: ~0.9-1.2 s, 27 MB (2000 x 2000 cells: height, kind, slope, rubble). Old docs said ~120 ms on Penka.
- 1000 bench, 600 ticks: main 0.985-1.113 ms/tick, branch 1.022-1.079 (noise). Nothing per tick.
- start_4crew / start_tight to sol 100, seeds default, 7, 99, 123456, 42: 0 deaths, ledgers balanced. Saves load (also on seed 99).
- View: 256 chunks, ~110k rocks; built in ~0.7 s.
