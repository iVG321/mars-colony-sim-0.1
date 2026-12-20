# The scout rover (12-20, vehicles design step 3)

Ivo's calls (thread "Build the scout rover", 12-20, and the design doc /mnt/project-files/vehicles/vehicles-design.md): a vehicle is a
building on wheels; rows in plain arrays from day one (try it with 5 rovers and 2 pads); the driver's seat is an ordinary work seat;
trips are wants; charging is an ordinary demand in the life support band; generic save, routes rebuilt on load; no separate rover brain;
life support never depends on a rover. The normal way is a drawn survey route with a live cost card and a dashed range ring; select and
right click drives it anywhere. Ground radar maps a strip either side of the tracks (about 80% sure plus a tonnage guess; a survey on
foot makes it exact). Dense rocks: a coarse shared grid plus a few metres of fine look-ahead. Never tighter than 16 m; three-point turns,
no pivots. Nothing hard-coded; adding a vehicle is data only.

## Quarry (old repo)
- Rules only: 16 m Dubins arcs, the pad lane, energy by grade, gameplay slowdown 6, 3 kW pads, 20 kWh scout battery.
- Rot left behind: one-rover code made general later (driver double-booked), its own trip planner copying bedtime/battery rules,
  private charging gates, whole-map A* per rover, hand-kept saves.

## What it does
- `data/vehicles.json`: shared rules + kinds made of parts (FORMAT.md "Vehicles"). `scout_rover` (drive, 20 kWh battery, a seat, ground
  radar) and `utility_buggy` (drive, 8 kWh, a seat, no radar), the second one only to prove a new kind is data only.
- `data/buildings/vehicles.json`: `charging_pad` (6 x 30 m: bay + lane, 3 kW post).
- Sim (`src/Sim/Vehicles.cs`, `Drive.cs`): per-vehicle arrays; a leg is planned once when it starts (from saved start numbers, so a load
  plans the same leg) and the vehicle's place is read off it each tick. Planner: the coarse grid (8 m cells, closed when >15% blocked) gives
  a corridor (a shared distance field for pads, an A* for one-off points), the vehicle weaves along it by scoring 9 arcs over 14 m of
  fine 2 m cells; stuck (boxed in, or 60 m without progress) shuts the coarse cells ahead for that leg and takes its own way round; a pad is
  approached by staging 1.5 turn radii out, a Dubins arc onto the lane mouth, then straight in; off a pad it backs straight out.
- Crew: a waiting trip is a drive job in PickJob (Drive bit of the priorities); the driver walks to the vehicle's door, boards (Riding,
  not drawn), and gets off where it parks. Trips start by day only; a parked-out vehicle drives home at its driver's bedtime.
- Battery: the pad's demand (kind 10) puts the grant x sqrt(round trip) in; driving takes path energy / sqrt(round trip). Own ledger
  checked every tick (`vehicle energy ledger off by`). It turns home when the way back would spend the reserve.
- Radar: its own bit grid on the surveyed geometry; a deposit whose shape shows there is "radar found" (80%, a tonnage guess off by up
  to 35%, fixed per game). Tracks: a point every 4 m in a ring buffer (60k points), drawn as faint ruts.
- View: `VehicleLayer` (a model from the parts: battery deck, seat, radar mast only with a radar), the card, T = draw route (click or
  drag; Enter sends; Backspace; Esc), right click = drive there, H = come home, F = follow. The route card is worked out off the frame.
- Runner: `--drive` (a bot sends each vehicle a loop round the nearest hint every morning), `--drive-check SOL` (save + load mid-trip,
  both run an hour, must stay equal).

## Numbers
- Real numbers give 22 km out and back on a charge (900 kg, Crr 0.15, 70%, 0.12 kW aux): daylight (1-4 km) is the real limit. Asked Ivo.
- Planning a 2-3 km leg: 30-80 ms (one long one 180 ms), once per leg, on a worker thread. The vehicle waits `plan_ticks` (3) ticks "planning the route",
  then takes the answer; the sim thread only waits if it is still not in (fast-forward runs). Same numbers in, same leg out: still deterministic.
  Driving maps are made on a worker at start and relayout; the distance-field cache lock no longer covers the Dijkstra.
- Worst tick at 10x (runner `--pace-ms 100`), dev_24crew, 5 rovers sent at once: 1.6 ms (was 170-190 ms).
- 1000 bench: 2.6 -> 2.8 ms/tick (250 more pads in the copies); 4crew and tight 100 sols with daily trips: 0 deaths.

## Not done / next
- Rovers on more vehicles than pads: the extras park and charge only when a pad is free as they come home (no swap job yet).
- Pads are placed by the scenario; the build menu can place them but pads off the flat zone wait for step 4.
