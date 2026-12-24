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

## Step 2: keep surveying (`ColonyPlan.cs` KeepSurveyOrder, `Vehicles.cs` SurveyDue)
- A standing order in the plan, looked at every `survey_look_h`: a radar rover home with nothing to do goes round the nearest orbital hint
  not yet settled, the same loop HALE-9's button takes (410 loops on 30 maps: all through, home by dark with the reserve).
- **No save change**: the plan already saves its standing orders by name, so format 37 stays, old saves load, and this repo's older
  builds ignore the line.
- A rover whose last survey was cut short or left points out takes the next hint first, so one bad hint cannot hold it up.
- 14 sols on 4 maps: 9 to 14 trips, all hints settled, all home, all alive; saved mid-trip and run on, equal.
- Runner: `--keep-survey SOL,VEHICLE`.
