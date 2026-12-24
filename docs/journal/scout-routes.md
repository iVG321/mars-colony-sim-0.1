# Scout routes (2026-12-24, task/scout-routes)

Ivo: "there is no automatic survey button and drawing a route is also clunky. Also if make a mistake, right clicking should undo last step
instead of cancelling the order and you having to start over again. Also you should be able to finish the route with the mouse"; "Tesla uses an
algorhythm in their self driving cars so it steers more like a human and finds the curves as it drives"; "the rover doesn't need to follow 100%
exact trajectory, some error is fine".

## Step 1: natural curves (`Drive.cs`, `vehicles.json` curve_m, line_slack_m)
- The planner finds the way as before (PR 67). Then each forward stretch is eased: a smoothing spline, the least bending within
  `line_slack_m` (9 m) of the planned line, never onto a rock, never tighter than the turn radius. Where it would, that part is held
  closer to the plan. Worn ground is left alone. Once per leg, off the sim's thread: about 3 ms.
- 120 hand-like routes a map: steering movement 4.3 to 1.2 full locks per 100 m, sudden wheel changes 24 to 3 a km, no metre on rocks,
  all home, the same points reached.
- Found on the way: on map seed 21 the rover never left its pad (0 of 8 directions, on main too). A boulder lies at the mouth of the pad's
  lane, so there was no way home and every trip was given up. It now stops backing before a rock, and may join the lane further in.
- The timing counters left in `RoutePlanner` by the loop fix are gone.
