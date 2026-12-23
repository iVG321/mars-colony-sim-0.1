# Machines that move (branch task/machines-that-move)

Job 2 of the queue: digger, smelter glow, workshop arms, airlock doors, wind turbines, rover wheels and suspension, dust. SOUL line served:
"The reward is calm. Watch the base grow and your design hum." View only: `src/` is untouched, no save change, no new tests.

![A digger and a smelter at work, suits letting go of the airlock, the melt running, a crew rover under way](../shots/machines-that-move/machines.jpg)

## How it works

- A model may have **loose parts** (`Hinge` in `game/Models/Models.cs`): each has a name, a place it turns about, and maybe another loose part it sits on. Ropes and rams stretch between two parts.
- `data/machines.json` says how each named part moves over the machine's cycle, what makes it run (a converter by name, the wind, or a colonist at work), and what flies off it. A wrong name stops the game at the start with a line that says which.
- `game/View/Machines.cs` poses them. A machine moves **only while the sim runs it**, gets going and winds down over a moment, and stands still on pause. Two of a kind are never in step. A machine out of view is not posed.
- `game/View/VehicleLayer.Ride.cs` is how rovers ride, from the `vehicles` block of the same file.

## What moves

- **Digger:** the boom swings, the bucket drops, drags, lifts full and dumps; ropes and drum follow; dust where it bites and where it dumps.
- **Smelter:** the melt glows only while it runs and cools to a dark crust after; the skip climbs and tips; it pours with sparks; the bar on the bench cools.
- **Workshop:** the lathe turns and its carriage travels; two arms weld and hand over at the bench; the crucible glows.
- **Wind turbines:** speed from the power they really make. **Hamster wheel:** turns while somebody is in it.
- **Airlock:** the room door opens and shuts at the start of a trip, a puff of gas as a suit lets go, a cover flips down over the empty port, a lamp a port (green ready, amber going, red empty).
- **Rovers:** each wheel stands on the ground on its own arm and spring; the body squats, dips and leans; wheels steer into the bend; the trailer is towed by its eye and cuts the corner. Dust by the metre, by real speed, and less of it on a beaten track.

## What I chose

- The old game only span its turbine rotor, so there was nothing to bring over but the tip speed.
- A trailer was part of the rover's body and swung round with it like a plank. It is its own thing now.
- On screen a rover goes about ten times its real speed, because the clock runs fast. So the ride's numbers are set by eye (levers), except the dust, which goes by the real speed.
- Wheels never turn faster than 3 a second on screen: quicker they seem to stand or run backwards.
- Paint and dirt on rovers used to be worked out from where they stood, so it would swim as they drove. It sticks to them now.
- A smelter's smoke went by its idlest line, and a relief valve that stood shut held it back. It goes by the busiest now.

## Checked

- Both starts to sol 300: 0 deaths, ledgers balanced every tick, no negative stock. Build check and save check pass.
- Cost: 1000 colonists with 80 diggers and smelters beside them, all running: 0.4 ms of game code a frame, no change in the frame (3.70 ms against 3.69 with the machines held still). In the plain 1000 colony, which has none of these machines, nothing.
- Looked at in the game: digger, smelter, workshop, airlock and turbines worked by real crew on real saves; rovers in `dev_outpost`; card pictures and half-built sites.

## Not there yet

- Metal shop, supply works, brick press, ice drill and the greenhouses' fans still stand still.
- A parked rover's trailer stays at the angle it stopped at.

## Merging

Clean against main (ab3f9e4). With `task/people-that-move` one conflict, in `game/Main.cs`: both add a line where the data files are opened and a switch; keep both.

## Pictures

`--machines run` makes every machine run, for pictures only. `--frame-times machines` times them. Rovers:
`--scenario dev_outpost --skip-to 1.0 --drive "crew-1:-20,-40;40,-40" --then-skip 1.012 --select veh:crew-1`, then `key:F;key:1` in `--press` to follow it.
