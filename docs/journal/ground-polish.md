# Ground polish (25 Dec 2026)

Ivo: "fix the dice and the floating platform. Also it is okay to slowdown the footpath wear. It should tAke a lot longer than 6 weeks to max out the wear." And: "Shall we go looking at that
curiosity pic again for the small stones?" Branch task/ground-polish, from PR 98's head (66ee003), main (7ba7882, with PRs 98 to 101) merged in before the platform. Pictures: `docs/shots/ground-polish`.

## 1. Stones
- **Shape**: `Stones.Flake` instead of `Chip`: a ragged outline, a nearly level top round a middle of its own, one broken corner, edges a little worn. Most lie flat (`lie.tall`, `tall_steep`), with the
  ground's slope, up to 42% of their height in the sand. 3 triangles a corner (the old chips 3 less 2), so the reaches are shorter: 20 / 38 / 105 m for grit, chips, stones.
- **Skin**: `rock_skin.gdshaderinc`, numbers in `data/stones.json` `skin`. The surface is many small broken faces of two sizes, each leaning its own way with a tone of its own, finer across the beds than
  along them, dust on what looks up. A stone's foot ends in a ragged line of sand. First tried: steps cut from noise; they read as contour lines on a map.
- **The same skin** on the map's own rocks (`pebble.gdshader`) and the slabs on the knobs (`slab.gdshader`, which looked like dotted paving tiles). The cubes that lay for stones at the buried rooms'
  banks and round the slag heap are flakes too (`KitParts.Stone`).
- **Crumbs**: a bigger stone lies among bits of its own (`crumbs`): every size's patch finds the same big ones from their own numbers.
- **Colour**: the bedrock's pale dusty brown, three near tones, no dark grey or orange ones.

## 2. Footpaths
Only thresholds in `data/marks.json` changed (`boots.stages`): trodden 1,500 to 5,000 walks, worn 6,000 to 50,000, old 20,000 to 300,000. Up to the footpath (300) as before. No save change; the stage is
worked out from the walks a save already has, so old saves load and keep their paths, but one that was at its last stage shows less wear now. Vehicles untouched.

| measured | walks on the busiest path | before | now |
|---|---|---|---|
| 1,000 people, sol 45 | 18,985 (420 a sol) | last stage at sol 47 | first small patch of rock |
| the same, sol 120 / 335 / 710 | counts scaled up | - | worn / more rock / last stage |
| 4 to 16 people (hint bot), sol 30 / 60 | 411 / 1,090 | footpath | the same |
| the same, sol 300 | 6,784 | worn, with rock | trodden |

It goes by the logarithm between stages, so ten times the walks is not ten times the wear; the wear does not look at how fast the walks come. dev_1000crew starves by sol 90 (nobody resupplies it), so
the pictures after sol 45 are the sol 45 colony with its counts multiplied.

## 3. Platform
Main's grating (PR 99) had legs of one length, so on falling ground its feet hung in the air. `PadFooting.cs` makes each platform its own footing for the ground under it: a leg to the soil at every corner
and joint with a plate, braces on long legs, steps with a yellow edge where it goes down more than 0.32 m, wind-blown sand along the edges and round the plates (none on ground steeper than sand can lie), a
soft contact shadow (`contact_shade.gdshader`). People stand on the deck, not in it (`LockLayer.PadTop`). Numbers: `suitport_pad.footing` in `data/inside.json`. Made once and again only when its ground
changes: 14 platforms of the 1,000-people colony took 75 to 100 ms at load. Drawn to 130 m.

## Frame times
`dev_1000crew` save, 1,000 people, 1920x1080, nothing else running, each pair one after the other in the same worktree (branch / main 7ba7882), ms a frame. The PC drifts about 2% between pairs.

| camera | pair 1 | pair 2 | pair 3 (final) |
|---|---|---|---|
| walking height, open plain | 5.41 / 5.13 | 5.39 / 5.27 | 5.51 / 5.33 |
| 30 (`--look` distance) | 4.30 / 4.28 | 4.29 / 4.28 | 4.36 / 4.34 |
| 120 | 6.61 / 6.62 | 6.65 / 6.61 | 6.74 / 6.73 |
| 316 (150 m) | 7.21 / 7.12 | 7.18 / 7.13 | 7.31 / 7.23 |
| 1,050 (500 m) | 7.50 / 7.43 | 7.52 / 7.43 | 7.65 / 7.56 |
| 2,500 (1,200 m) | 10.70 / 10.75 | 10.75 / 10.71 | 10.92 / 10.90 |
| at a platform | 4.48 / 4.35 | 4.39 / 4.31 | 4.48 / 4.40 |

Level within about 1% from 30 up; 2 to 5% (0.1 to 0.3 ms) slower at walking height and at a platform.

## Known
- The ground between the stones is grittier and redder than Curiosity's sand (Ivo wants the grit), so our stones stand out less than in the photo. Close up a big stone is still a mesh of 27 triangles.
- With 1,000 people a path is trodden after two weeks: that many boots do that. Only the late stages are slow.
- The hull of the buried rooms' banks is still the old streaky soil.
- `tools/gate.ps1` is the check; this repo has no separate core suite.
