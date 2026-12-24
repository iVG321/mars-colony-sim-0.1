# Regolith bags that look like a dug-in shelter (24 Dec, branch task/bags-look on task/ground-pass-2)

View only: no rule, number, cost or save format changed. Target: `cli-mailbox/refs/bags-look`. Pictures: `docs/shots/bags-look`.

## What it is

- **Sacks on the roof only** (`Models.Bags.cs`, `bags.gdshader`): three courses round the edge, rows over the rest. They stay off whatever stands on the roof; under a pipe or a panel's edge one goes in pressed flat. Off with the roof.
- **A bank of dug soil against the walls** (`View/Banks.cs`), drawn with the ground's own material (`ground.gdshader`, UV.y = 2), stones in it, a few sacks at its foot.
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

- **Frame times: not measured** (Ivo was playing). To do: all upgrades at 1,200 m with 1,000 people, about 1 ms was the old figure.
- Nobody was seen walking along a bank in a picture; crew at work stand at its foot as they should.
- Quitting within a few seconds of a start sometimes crashes in `Models.BakeLight` (its background task calls back into an engine that is gone). Older code, not touched here.
- `--upgrades ID` now draws one upgrade everywhere, for pictures.
