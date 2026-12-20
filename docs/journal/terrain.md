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

# Step 2: scouting fog, survey, deposits (branch claude/project-thread-o87rsa-fog, stacked on step 1)

## Quarry
- Came over as they were (namespace only): old `sim-core/World/IceField.cs` (shallow ground ice field: warped noise, richer on crater floors
  and pole-facing slopes, none on rock) and `Deposits.cs` (icy soil patches, buried ice lenses, the one rich ice sheet on the ice
  crater's floor, orbital hints with a 150 m error and false hints). Data: old `scenario_p0.json` `deposits` block, sources kept, in
  `data/world.json`; fog numbers from the old `world.fog_*` / `survey_cell_m`.
- Rewritten for 0.1: `src/World/Scouting.cs` (deposits and hints in sim metres, the two families, honest odds, the fog grids' geometry),
  `src/Sim/Survey.cs` (the bits as colony state, walking explores, standing surveys), `game/View/ScoutLayer.cs` (the old FogView sheet
  and IceMapView texture, plus hint rings and labels). Not taken: the rover's scan/expedition code (step 3).

## What it does
- Two families as the design says: icy soil patches show as "icy regolith"; buried ice lenses and the rich sheet as "buried glacier".
  The scenario's own near ice patch (ground.json) stays known and dug as before: life support never waits on scouting. The old scouted
  patch is off (`deposits.scouted_count` 0).
- Hints with honest odds: each hint shows one of four signal strengths. Real hints draw it from `hint_signal_real`, false ones from
  `hint_signal_false`; the label is Bayes over the expected counts (9 real, 6 false): ice? 24 / 45 / 65 / 83%.
- Fog: explored bits (50 m) and surveyed bits (20 m) in the save (format 13). Start: 300 m explored, 120 m surveyed round the hub.
  A colonist outside explores 60 m round them whenever they cross a cell edge.
- Survey without rovers: right-click a colonist onto the ground (the old "go here"). Out there they stand at least `fog.survey_time` (1 h)
  and map 60 m round the spot; a deposit whose shape shows in a newly mapped cell is found (toast + label with % ice, depth, tonnes).
  The card says "Surveying for ice here: NN%".
- Long walks: a walk with an end off the site's grid plans on a one-off grid on the map's 2 m cells (box round both ends + 60 m,
  `crew.nav_far_margin_m`), rocks, rims, steep ground and buildings blocked. Legs keep up to 32 corners (was 16); routes to 1.4 km
  hints use up to ~18. Crew off the flat zone stand on the terrain's height in the view.
- View: fog sheet (old fog.gdshader), dashed hint rings with "ice? NN%" (then "NN% mapped", "dry", or hidden once found), found
  deposit labels, V toggles the ice view (the ground shader's old ice map: mapped ground's water share).
- Runner: `--scout N` sends N colonists round the hints by day (a check, not a test); `--save-to FILE` writes the colony at the end,
  and the game's `--load` now keeps the command line's view switches (`--look`, `--shot`, `--ice`).

## Numbers (cloud box)
- Bake incl. deposits: ~1.0-1.3 s (deposits add ~0.1 s), 27 MB + nothing per tick.
- 1000 bench, 600 ticks, alternated with step 1: step 1 1.11-1.33 ms/tick, step 2 1.05-1.17 (noise; one bool read per colonist a tick).
- start_4crew 100 sols with 2 scouts: all 8 deposits found by sol 36, 0 deaths. start_tight seed 99 with 2 scouts: 0 deaths.
  Seed 7, 9 sols: 4 found; seed 99, 9 sols: 0 found (the near hints were false). Saves: --check-saves pass, a scouted save loads in the game.
- Pre-existing, same on step 1: start_4crew at sol 100 forecasts the CO2 scrubber breaking (~20 sols) with no repairs drawn.
