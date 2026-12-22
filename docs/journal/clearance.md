# Proper space between buildings (2026-12-22)

Ivo: "the cramped solar panels between buildings and also the general rule for placing buildings too close to each other. There has to be a
clearance rule depending on the building so that you can't really place buildings side by side."

SOUL line: "Watch the base grow and your design hum." The player notices it the first time they place a solar tile.

## What changed

- The rule was there, but its numbers were tiny (panels 0.5 m, nearly everything else 2 m). `clearance` in the data now also knows `rooms` (any
  pressurised room it does not dock to) and `row` (panels). The numbers and why: `data/FORMAT.md`, "How far apart".
- Panels stand in rows: 0.5 m to the side, 3 m between rows (battery banks and slag heaps line up too, 3 m apart). The ghost falls into line with a row within 2 m; further off it is free, so a field
  need not be a grid.
- While placing, the ground the neighbours keep free is tinted. A refusal says how far to move: "too close to Simple airlock: move it 4 m off (needs 6 m)".
- The starts' solar row and battery moved south, so a room still fits on the base's south hatch. The dev colonies moved to fit too.
- The runner's bot carries on the panel rows, and puts plants further out so the next room finds a hatch. (With plants 15 m from homes and close in, the
  base was boxed in by sol 2 and no crew quarters fitted: a plant's `homes` ring costs the player room to grow.)
- Every model was measured against its footprint. The soil oven's heap lay 1.2 m outside; it is on the skid now. Left as they are: turbine
  blades (overhead), soil banks (up to 1.2 m), the lab's outdoor instruments (1.1 m), hatches that reach into the room they dock to.
- No save format change. The rule is asked only of what is placed new: a building that stood too close stays.
