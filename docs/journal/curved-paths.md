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

## Round the big stones
Ivo: "it would be great for colonists to avoid big rocks so the paths get natural wavy look as well. We already have the scatter in place."
- Where every loose stone lies moved out of the view as it was, into `World/StoneField.cs`: one rule by the map's seed, read by the view and by the walks. All 7.1 million stones from 10 cm radius up, on two
  maps, were compared one by one with main's: place, size, shape and turn are the same to the bit. Nothing new in a save.
- A stone from **0.3 m radius** (walks.stone) is walked round with **0.35 m** (walks.beside) from its edge to the middle of the way; smaller ones are stepped over. The bent way is pushed aside over 3 m and more before and
  behind it, to the side with the least to give, and the walk's own stray is less there. Stones with under 1.4 m between them are one lump with one side, or people slalom through it.
- A wish, never a wall: a stone is not in what blocks a way, so nothing that could be reached before is cut off. Levelled ground has no stones. A way of over about 130 m is in pieces too long to go round
  stones and ignores them.
- `stones.json` can move a run now, so `tools/gate.ps1` no longer counts it as looks only.

| the same walks | main | curves | curves and stones |
|---|---|---|---|
| Ivo's save: share of the way over a big stone | 2.5% | 2.2% | 0.3% |
| Ivo's save: metres walked | 1 | +2.0% | +2.9% |
| base at sol 60: share over a big stone | 0.7% | 0.7% | 0.01% |
| base at sol 60: metres walked | 1 | +2.2% | +2.2% |

ms a tick at `--crew 1000 --bench 1500`, mean of five rounds in turns (Ivo's game was open): **main 1.55, curves 1.62, curves and stones 1.67**.
Mean walk on Ivo's save over 60 sols: 1,255 s on main, 1,286 s here (+2.5%).

Checks: normal and tight start to sol 300 with nobody dead, `--check-build`, `--check-saves`; Ivo's two saves load and run.
Weak: a stone right at a door or a work place can still be clipped, as the last 2.5 m are walked straight. The view leaves stones out where the ground is worn or scuffed, so close to the airlock somebody may step round one that is not drawn.
Pictures 8 to 12: a copy of Ivo's save with its wear wiped, then 60 sols under each build.

## Review, same day
- **One way there, another back** (Ivo's game on main: two paths to the ice drill). The way was worked out from whoever set off, and ties and corners fall differently from the two ends.
  A way between two buildings is now worked out from one end and turned round for the other (`Nav.Outside`). On Ivo's sol 3 save, walks over 40 m and their way back:
  90% lay within 15.7 m of each other on main, within 0.4 m now. Paths already worn stay until they fade.
- A well worn path is up to 25% quicker to walk (`vehicles.json` walk_road_gain, was 0.15), a third per stage.
- The map's rocks are sorted beside the load for the big stones, and the walls a bent way is checked against reach as far as a stone can push it.
- The loose stones were compared one by one with main's own code on four maps: 12.6 million, none moved.
