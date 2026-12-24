# Real tracks and worn paths (24 Dec)

Ivo, 24 Dec: "It should take YEARS for a full packed road to appear for a regular route", and for storms "after dust storm you can put the dust layer to 95%".
Target: `docs/art-target/ground-wear-seven-stages.png`. Pictures: `docs/shots/real-tracks`. Branch `task/real-tracks`.

## How it works
- The sim keeps ways as strings of spots on the line really taken (`src/Sim/WornGround.cs`): a wheel spot every 2 m, a boot spot every 1.5 m. A pass near a spot adds to it, else it starts a new one.
- The more a way is used the further it reaches (0.7 m, up to 2 m after some 20 passes) and other widths join it. Without that a real route, whose lines differ by a few metres each trip, stayed a braid of faint tracks: 6 passes after 100 sols on the outpost's route, 25 with it.
- Layers: passes (years), ruts (half in 60 sols), loose dust (half in 12 sols), the wind's dust (one number for the colony, a storm takes it to 0.95).
- It is a look. Grades, speeds and the planner still go by the tonnes in Roads.cs.
- The view bakes the spots into 32 m tiles off the main thread (`game/View/WearBake.cs`, `WearLayer.cs`), read by `ground.gdshader`. Only where somebody went. The last trips' tread lies on top (`TyreMarks.cs`), boot prints too (`PrintLayer.cs`).
- Numbers: `data/vehicles.json` (`look_`, `dust_`: what the ground remembers) and `data/marks.json` (how it is drawn).

## Choices made without Ivo
- "Several vehicles share it" is three different vehicles. A route of fewer stops at the road.
- The save format stays 37. The new fields are optional, so older saves load and get their ways from the tracks and cells they have. A save made by this build is not promised to open in an older build.
- At most 50,000 spots: the faintest and oldest go first.
- The made-up fans of tracks at the pads, the flat ribbons and the random dark ovals round the yard are gone: only real marks are left. The broad scuffing of the yard stays.
- A trailer follows in the rover's own track, no line of its own.
- Boot prints are lit like the tread. A storm buries those that are there for good.

## Costs
- 1,000 people: 0.29 ms a tick, main 0.20 (three alternating runs, on the sim's thread). It was 0.60 before the search got a packed index: measure `--bench 1500` on `dev_1000crew` after touching `WearLook`.
- Frame times (`--frame-times fair`, 1,000 people, 1920x1080, no vehicles in that colony), branch against main: 150 m 5.6 / 5.8 ms, 500 m 7.8 / 8.3 ms, 1,200 m 7.4 / 8.1 ms. Not measured with many vehicles driving.

## Known
- A single pass is only faint from 900 m.
- The outpost bot (`dev_outpost --outpost`) lets its crew run out of air on sol 186, so real pictures stop before that; sol 300 and later have made-up counts.
- Godot prints an AccessViolation when it quits after a screenshot now and then. Main does too.
