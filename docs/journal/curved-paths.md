# Curved footpaths (26 Dec 2026)

Ivo: "they look way too straight to me. ... Real people really curve their paths and walk in a random way no the exact same line." Branch task/curved-paths, from 2c3c3a7. Pictures: `docs/shots/curved-paths`.

## What it does
- `World/WalkLine.cs` bends a way that `Sim/Nav.cs` has worked out as straight legs. **The land's drift**: slow, smooth noise from the map's seed that pushes a spot the same way for everybody, so feet
  still wear one path and each path has a shape of its own. **The walk's own stray** on top, from who goes and when they set off. Both are nothing at the two ends. Corners are walked round in an arc.
- The bent way is only more corners on the walk (32 at most, as before). Time, wear, prints and the figure all read that one line, and a save already holds the corners: **no save change**, and a walk
  saved half way goes on along the same curve.
- Where a wall, a rock or steep ground is in the way the bend eases back to the straight way, which is known to be clear.
- Outside, the view no longer shifts a person to a side of their own (`motions.json` lane_m, indoors only now): the stray does that, and the wear is under their feet.
- The yard's lamps stand beside ways bent by the same rule (`game/View/YardPlan.cs`), or people would walk into them.

## Numbers (`data/world.json`, walks)
bend 3 m, bend_scale 13 m, stray 0.35 m, door 2.5 m, ease 9 m, step 1.3 m. They are in no save, so any save loads under any of them. stray stays under `vehicles.json` look_boot_aside_m (0.45 m):
wider, and one path would wear as several.

| the same 300 walks | straight | bend 1.5 | bend 3 |
|---|---|---|---|
| metres walked | 1 | +0.7% | +2.2% |
| the most any one grew | - | 4% | 6.5% |
| in a building | 0 | 0 | 0 |

Wear over 80 sols on one base from bare ground (8 people): 56,071 passes on main, 57,245 here; the busiest spot 1,106 and 1,199. The pace is the same.

## How the pictures were made
One save of main's at sol 60 with all its wear wiped, then 80 sols under each build's own sim: same base, same sol, same light, each picture's wear its own.
