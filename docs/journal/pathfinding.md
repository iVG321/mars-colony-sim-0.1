# Pathfinding (12-19)

Ivo hand-played main 176e198: colonists walked straight through buildings, and jumped about on a right-click order.

## Quarry (old repo `sim-core/Colonists/Pathfinder.cs`, ~690 lines)
Grid A* per colonist with F buckets, region labels (no search to an unreachable goal), incremental re-blocking, wear discounts
(desire paths), slope costs, `[ThreadStatic]` fill stack, string pulling by line of sight, `Grow` (footprints by a body's clearance).
Taken: 8-way steps without corner cutting, grown footprints, nearest free cell, corners by line of sight.
Not taken: per-colonist A*, the class's shape, statics (ARCHITECTURE 5), wear and slopes (0.1 has no terrain yet: parked with terrain).

## What 0.1 does now (`src/Sim/Nav.cs`)
- Outside: one grid per site (box round its buildings + `nav_margin_m`, cells `nav_cell_m`, footprints grown by `nav_body_m`), and one
  distance field per standing spot, made the first time anyone walks there, kept for everyone (ARCHITECTURE 6: shared maps to common
  places). A leg with a clear straight line (checked against the real footprints, `nav_pass_m`) costs one check and no field.
  A relayout keeps the grid and fields of every site whose footprints did not change.
- Inside: rooms joined where footprints meet (`nav_dock_gap_m`); a walk between rooms goes door to door.
- A leg is still one leg (one think at its end): its corners live in `_cVia` (16 per colonist), time = real length / speed, the snapshot
  carries them (`CrewMemberSnap.Via`), and `CrewMemberSnap.Walked` is the one formula for where a walker is (sim and view).
- No way round: the old straight line (never a stuck colonist).
- The order line of a picked colonist follows the route.

## Right-click stutter
The view draws up to a tick ahead of the newest snapshot; an order was taken at the tick's start, so a walk cut there pulled the colonist
back up to a tick of walking (3.6 m at 0.06 m/s) on every click. Orders are now taken at the tick's end (`Orders.cs`).

## Numbers
- 1000 bench (3000 ticks): main 0.86-0.93 ms/tick, branch 0.97-1.19 (noisy cloud box); fields ~0.24 ms each, ~11 per site, made once.
- start_4crew, start_tight to sol 100: 0 deaths, ledgers balanced, needs as main. Saves: format 11 (older saves refused).
