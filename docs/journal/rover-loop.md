# The rover doom loop (2026-12-23, task/rover-loop)

Ivo: "also it got stuck in a doom loop", then "haha now hes stuck in a different place". Save: `cli-mailbox/refs/ivo-slot1-rover-stuck.mcsave`.

## Cause (measured, before any change)
- One leg, planned once: a load loops the same way. Not the turn-for-home rule, not the shorter sols.
- 5 points, 280 m of line: a 1,215 m leg, 802 gear changes, 792 m of them one metre forward and one metre back at (-17, 123).
- The 5th point lay in a rock patch. The planner drives a pretend rover; `InsideTurn` flipped on and off each metre, 60 m of that counted as
  stuck, 13 tries. **The root: failed tries stayed in the route**, so the real rover drove them all.
- 300 random drawn routes on main: about a third shuffled, 40% ringed, worst 1,661 gear changes.
- Second bug: a leg planned again mid-trip (anything built, the nightly grading of worn ground) began the whole route from point 1.

## What changed (`Drive.cs`, `Vehicles.cs`)
- The points are one line to follow (`Line`, `Follow`), forwards only. Corners are rounded at the turn radius.
- A failed try is cut out of the route (`Builder.CutTo`). Backing up only comes from a search (`Search`) that prices it: `back_cost`, `gear_change_m`.
- A point in the rocks moves to open ground within the radar strip (`DriveMap.Spot`), else it is left out. One already gone by is not gone back to
  (`Seen`, `route_pass_m`). A tightest circle back to the same pose is cut out (`RingAt`, `ring_factor`); wider drawn loops are driven.
- No way home from the last point: that point is given up, not the trip (`Retreat`).
- The run onto the pad's lane is looked for from `dock_look_m` out.
- `ReplanLeg` keeps the points still ahead. A save whose leg is planned another way now goes on from where the vehicle stands. Save format stays 37.
- The card says when points are left out, on the way and after.

## Checks
See the end of this file.
