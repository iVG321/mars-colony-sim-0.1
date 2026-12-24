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

## Step 3: drawing with the mouse (`GameSession.Route.cs`, `VehicleLayer.cs`, `DeckVehicles.cs`)
- Click puts a point down, drag draws a line. Right click takes the last step back (a click's point, or the last `route_undo_m` of a drag)
  and never puts the tool away; Esc does. Double click, or a click (or letting go) on the base, sends the rover.
- "On the base" is within `route_base_m` (12 m) of one of its buildings: 4 m was too hard to hit from high up.
- The line is red over ground the rover goes round; the pointer says so, with distance, time and battery left.
- Card: Survey (one click sends it round the nearest hint; a loop it could not be back from in time is only drawn), Draw route, Come home,
  Follow, Keep surveying. Come home also turns Keep surveying off, or it would be out again within the hour.
- Cheap: plans run off the frame, a line's mesh is built only when that line changes, and `groundline.gdshader` keeps lines at least 3 px
  wide from far out without rebuilding them. The rover's leg used to be rebuilt at every snapshot.
- Script steps: `dclick:TARGET`; card buttons by `deck:survey`, `deck:keepsurvey`.
- Ivo's two saves of 23 December (format 37) load; the rover stuck on its way home in one of them drives home and parks.
- Pictures: `docs/shots/scout-routes`.

## Checks at the end
- Hint bot to sol 300, both starts, with and without Keep surveying: 0 deaths, ledgers balanced. Build check and save check pass.
- Not from this job, seen on main too: the plain normal start runs out of spare parts late in the run, and a scrubber then stays broken
  (CO2 up to 3.7 kPa on main, 2.9 here). Nobody dies, but a player could meet it.
- Not measured: frame times in a big colony with a route on screen.
