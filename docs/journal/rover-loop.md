# The rover doom loop (2026-12-23, task/rover-loop)

Ivo: "also it got stuck in a doom loop", then "haha now hes stuck in a different place". Save: `cli-mailbox/refs/ivo-slot1-rover-stuck.mcsave`.

## Cause (measured, before any change)
- One leg, planned once: a load loops the same way. Not the turn-for-home rule, not the shorter sols.
- 5 points, 280 m of line: a 1,215 m leg, 802 gear changes, 792 m of them one metre forward and one metre back at (-17, 123).
- The 5th point lay in a rock patch. The planner drives a pretend rover; `InsideTurn` flipped on and off each metre, 60 m of that counted as
  stuck, 13 tries. **The root: failed tries stayed in the route**, so the real rover drove them all.
- 150 random drawn routes on main (normal start): 46 shuffled on the spot, worst 1,661 gear changes.
- Second bug: a leg planned again mid-trip (anything built, the nightly grading of worn ground) began the whole route from point 1.

## What changed (`Drive.cs`, `Vehicles.cs`)
- The points are one line to follow (`Line`, `Follow`), forwards only. Corners are rounded at the turn radius.
- A failed try is cut out of the route (`Builder.CutTo`). Backing up only comes from a search (`Search`) that prices it: `back_cost`, `gear_change_m`.
- A point in the rocks moves to open ground within the radar strip (`DriveMap.Spot`), else it is left out. One already gone by is not gone back to
  (`Seen`, `route_pass_m`). A tightest circle back to the same pose is cut out (`RingAt`, `ring_factor`); wider drawn loops are driven.
- No way home from the last point: that point is given up, not the trip (`Retreat`).
- The run onto the pad's lane is looked for from `dock_look_m` out. The shunting search ends on a clear Dubins curve wherever one shows.
- Ivo: "the rover doesn't need to follow 100% exact trajectory, some error is fine": no shunting to get closer to a point the radar has seen.
- Something built on or beside a standing vehicle: it leaves that berth first (`Leave`). Something built on the pad's staging spot: a nearer one.
- `ReplanLeg` keeps the points still ahead. A save whose leg is planned another way now goes on from where the vehicle stands. Save format stays 37.
- The card says when points are left out, on the way and after.

## Checks (headless, save format 37)
- Ivo's save: the leg 1,215 m to 287 m, gear changes 802 to 2. Loaded mid-trip, the rover goes on from where it stood and is home in 21 ticks.
- 960 random drawn routes (zigzags, curls, points by the base, hairpins, far; scout and haul rover, both starts): all end on the pad. Three have
  one short turn between rocks (4 to 6 gear changes). Main on 150 of the same kind: 46 shuffled, up to 1,661 gear changes.
- 269 trips in running colonies with 240 buildings put down mid-drive (4 seeds, 30 sols): all that ended, ended on the pad.
- Build check, save check, a save with two vehicles driving: equal an hour on.
- Hint bot with a daily rover trip to sol 300, normal and tight start: 0 deaths, ledgers balanced, no trip that could not get through.
- Picture: `docs/shots/rover-loop/before-after.jpg`.

## Open
- Planning a leg takes 15 to 25 ms on average, 0.5 s at worst (10 and 0.14 on main), off the sim's thread. At 10x the longest may hold a tick.
- A loop drawn wider than `ring_factor` tightest circles is driven as drawn. A line scribbled over itself still makes a tangle, driven once.
- The scout route tool (undo, finishing with the mouse, the Survey button) is the next job.
