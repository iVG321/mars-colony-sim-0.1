# Regolith bags that look like a dug-in shelter (24 Dec, branch task/bags-look on task/ground-pass-2)

View only: no rule, number, cost or save format changed. Target: `cli-mailbox/refs/bags-look`. Pictures: `docs/shots/bags-look`.

## What it is

- **Sacks on the roof only** (`Models.Bags.cs`, `bags.gdshader`), how they lie: last section. They stay off whatever stands on the roof; under a pipe or a panel's edge one goes in pressed flat. Off with the roof.
- **A bank of dug soil against the walls** (`View/Banks.cs`), drawn with the ground's own shader (last section), stones in it, a few sacks at its foot.
- All sizes and colours are in `data/bags.json`; how high the soil gets per kind in `upgrades.json`, look `bags`.

## The hard part: it reaches outside the footprint

Solved without a rule change. The line round the wall is tested step by step, and the bank runs out (a slope, not a cliff) before docked rooms, passages, doors, hatches in use, cables, cabinets, pipes and rover yards. Between two buildings 1 m stays free. Whoever the sim walks through it is drawn walking round its foot (`Banks.Aside`); the sim is not told.
A result of that: the workshop has nearly no bank on its door side.

## Stages and roofs off

The bank comes up in ten steps in the first half of the work (`bank_first`), the sacks go on in the second half. Roofs off: the bank drops to `cut_m` before the walls that are cut open and stays as it is elsewhere.

## Checked

- Build, `tools/gate.ps1`: all four ok, both starts to sol 300. There is no separate core suite in this repo; the gate is the check.
- Looked at: all seven kinds, roofs on and off, turned buildings, real jobs at 11, 15, 48 and 73 percent, night.

## Open

- Nobody was seen walking along a bank in a picture; crew at work stand at its foot as they should.
- Quitting within a few seconds of a start sometimes crashes in `Models.BakeLight` (its background task calls back into an engine that is gone). Older code, not touched here.
- `--upgrades ID` now draws one upgrade everywhere, for pictures.

## Sacks stacked neatly (25 Dec)

Ivo: "pretty close but they don't stack as neatly as on the reference".

- **Laid like bricks.** Every sack 0.80 x 0.60 x 0.26 m, 5% uneven, 1.5 degrees askew (`data/bags.json`). Each row half a sack over from the one under it, half sacks at the ends, so both ends and the
  bottom are straight lines. Barrel roof: three flat courses up each side (`side`), then an odd number of rows over the top in one shallow arch, the first of them the wall's coping. Flat roofs: two
  courses over the whole roof (`edge`); of the lower one only what shows is made. Drum: rings as before, with the new sack.
- **The sack** is a sewn pillow now: flat on top, upright where it is pressed against the next, ends thin and hanging a little. Gathers at the seams and creases out of the corners in `bags.gdshader`.
- The workshop's sacks lay 10 cm deep in its roof: its model is 2.6 m high, its header says 2.5. `top` 2.6 in `upgrades.json`. The quarters' lowest course is 8 cm higher, clear of the windows.
- **The banks have a shader of their own** (`TerrainLayer.BankMaterial`): the same `ground.gdshader` with `BANK` defined, so the plain is not asked on every pixel whether it is a bank. What sets
  something on the ground's material for light, weather or an overlay goes through `TerrainLayer.Soils`, or the banks miss it. Same seed, before and after: under 30 of 1.4 million pixels differ by more than 6 of 255, scattered over the plain.

Frame times, 1,000 people, 1920x1080, ms (Ivo was not playing; middle of the runs):

| camera | before (bcbdbbb) | now | now, bags on every building |
|---|---|---|---|
| 40 m | not taken | 5.5 | 5.8 (the old sacks: 5.8) |
| 150 m | 8.4 | 8.3 | 8.3 |
| 500 m | 8.6 | 8.5 | 8.5 |
| 1,200 m | 11.5 | 10.9 | 10.9 |

Different from the target: no column of sacks turned crosswise at each end (ours are half sacks); no tufts at the corners; the wall's sacks a little slimmer. The fan on the workshop sits level with the
sacks round it. `turned-quarters.jpg` and `base_t3.jpg` still show the old sacks.
While a roof is being covered a sack fills out where it lies; let down from above it came through the solar panel (`stage-1` to `stage-3`: a real job at sol 6, 8 and 10).

Checked: `tools/gate.ps1`, all four ok, both starts to sol 300 with nobody dead. No file under `src` changed, save format 37.

# The cheap bedrock merged in (25 Dec)

`task/ground-pass-2` (217cd83) is merged: the plain, open rock (`BEDROCK`) and the banks (`BANK`) each have their own build of `ground.gdshader`; `TerrainLayer.Soils` is all three. The rock's pictures are the
same pixel for pixel as on `task/ground-pass-2`; quarters, workshop, tall bases and the inflatable looked at, sacks and banks unchanged.

Frame times, 1,000 people (no bags), 1920x1080, nothing else running, run in turn twice, ms:

| camera | main 1f4f10e | this branch before (3d8a8fe) | this branch now |
|---|---|---|---|
| 150 m | 8.30 / 8.25 | 8.3 | 7.84 / 7.87 |
| 500 m | 8.13 / 8.14 | 8.5 | 7.65 / 7.66 |
| 1,200 m | 9.82 / 9.82 | 10.9 | 9.62 / 9.69 |

Bags on every building were not timed again. The gate's result on this commit is in the job's report.

# Banks at 1,000 people (review, 25 Dec)

With bags on all 250 homes of a `--crew 1000` colony every bank was made in full at once (stones and all): 12.8 s and 2.8 GB of garbage on the cloud machine, and every change to the base asked every bank
about every building and cable again (0.34 s). Now only the coarse soil is made for every bank; the fine soil, stones and sacks are made for those near the camera, one a frame (`Banks.Follow`), and
`Near` asks a square grid. A bagging job's step only re-heaps its own bank. Measured there after: 0.5 s and 170 MB. Close up the picture is the same.
