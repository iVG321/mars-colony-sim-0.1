# Tyre marks in front of the rover pads (branch task/tyre-marks)

Ivo, 2026-12-24: "I meant the rover charging pad to have some tyre marks decals Infront of it so we don't rely solely on the shader to make the area
darker", and "fake some depth on those marks with alpha channel or something".

View only: no rule reads them, nothing is saved (format stays 37). All numbers are in `data/marks.json`.

## What it does

- Every pad a vehicle parks on (any building whose special is `vehicle_dock`) has strips of pressed tread running up to its slabs: bunched in the lane,
  swinging out left and right where vehicles turn, dying away over the plain. Each pad mirrors, shifts and bends the list of ways its own way.
- 7 of the 10 ways are there from day one, all of them once the vehicle that lives there has driven 6 km.
- No marks within half a metre of another building or a rock, and none while the pad is being built.
- The dark rectangle on the lanes is gone. It had two sources: `BaseSheet` drew the shade and scuffing of a building over the whole 30 m footprint
  (now 5 % of it, `lane_dark`), and `TerrainLayer` tinted a levelled lane as turned soil even where hardly any was moved. Deep cuts still show.

## How it works

- `game/View/TyreMarks.cs` presses two treads (the rovers' own chevron lugs, and blocks) as heights and turns them into one small texture:
  slope across, slope along, baked shade, and alpha for the crumbled edge. No picture files.
- The strips are one mesh a pad, laid on the ground on a worker when the layout, the ground or a pad's use changes. About 3,500 triangles a pad.
- `art/shaders/tyre.gdshader` only multiplies the ground, like `track.gdshader`, so frost, dust and stones stay the ground's own. In `light()` it
  compares what the pressed slope gets of sun and sky with what flat ground gets, so the depth turns with the sun and real shadows count.
- The newest print is drawn first and keeps its spot (stencil 7, shared with the wheels' own tracks), so older ones and fresh tracks lie under it.

## Choices made

- Lit strips, not Godot decals: decals cannot follow a curve with a repeating tread, and they would land on the rovers' wheels too.
- The real wheel tracks out on the plain are as they were. Beside the new prints they look flatter; giving them the same tread is a small step if Ivo wants it.
- No parallax, as asked. `ground.gdshader` is untouched.

## Checked

- Pictures: `docs/shots/tyre-marks/` (left before, right after; top close up, bottom from the normal camera), and a colony after 25 sols of driving.
- Also looked at: night, a pad turned 40 degrees, four pads side by side, a building in the way of the curves, 1,000 people (that colony has no pads).
- Hint bot to sol 300 on both starts: nobody dead, ledgers balanced. Build check and save check pass.

## Open

- Stones of the ground still show through the prints close up: only `ground.gdshader` could press them flat.
- Frame times on a real card were not measured. `--frame-times` has a step "no tyre marks" for it.
- Cost with 100 pads in the 1,000-colonist colony (cloud, software drawing, 24 Dec): laid on a worker in 0.44 s, about 2,550 triangles a pad,
  one draw a pad, 22 ms to hand the meshes to the card the first time. A pad whose strips did not change now keeps its mesh, so a later change
  to the colony costs 1.6 ms there instead of those 22.

## Recipes

- `--seed 7 --skip-to 0.17` noon, `0.40` dusk, `0.955` dawn; `--look -20,38,12,40,30` close, `--look -24,30,62,25,42` normal.
- Driven colony: Runner `--sols 25 --drive --seed 7 --save-to DIR/slot3.mcsave`, then the game with `--saves DIR --load slot3`.
