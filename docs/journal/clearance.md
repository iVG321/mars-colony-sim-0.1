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

# Power away from the homes (2026-12-22, later)

Ivo: "the battery, solar and kilopower seem a bit too close to the base? We should really try to emphasize the safety perimeter that a real mars
colony would keep. Maybe slightly closer for gameplay purposes, but not right beside the habs".

SOUL line: "Watch the base grow and your design hum." The colony now reads as three places: homes, a power yard, and a reactor out on its own.

## What changed

- Panels and batteries keep 20 m from any room. Reactors keep 80 m (Kilopower), 100 m (40 kW) and 120 m (500 kW) from rooms, and 20 m from
  everything but their own radiators and other reactors. The numbers are picks by eye, not Ivo's.
- NASA baselines put a surface reactor about 1 km from the crew (Mars DRA 5.0, NTRS 20220004670), so that it needs less shield. 80 m is about
  a twelfth of that. The build card says so.
- Warning posts stand round each reactor. A dashed line shows its perimeter while placing it, or while placing a room near one.
- Cables run on the ground from each power source to the nearest thing already wired and on to a room. Drawn only: nobody builds them, nothing cuts them.
- All starts moved to match. The bot builds the yard outwards, so it does not box the base in.
- No save format change. A power source that stood close in an old save stays there.
- The landing row moved west of the power yard, and a ship skips a landing spot with something built on it. (Ships stood among the panels, and one on
  top of a Kilopower.)
- 1,000 crew: about 2.2 to 2.5 ms a tick against 1.9 before. The copies stand 140 m apart instead of 90, so the map and the walks are bigger.
- Ivo's first crew quarters landed on the starting solar row ("Crew quarters on top of Solar tile"). Now every hatch of the base is free on both starts, for
  the quarters and then the grow module, the lab and a second airlock in any order. The yard went to y -46 and the cargo pad to x -20 for it.
- The ghost is a light tint with bright edges, everything in its way lights up amber, and a room shows its own hatches in blue (why a workshop fits
  either way round).

# Docking a room feels obvious (2026-12-23)

A playtest called docking guesswork: squares in four colours, tiny from far off, and a red ghost that said "on top of T1 base".

- A room jumps onto the free hatch nearest the mouse, measured on screen (110 px) or on the ground (12 m), so pointing at a roof works too. It turns
  to fit; R goes round the turns that fit that hatch and no others.
- Green alone means "it goes here": every free hatch is a green square with an arrow over it, both bigger from far off, the one in use filled in.
- Away from a hatch the room is white, being carried: "bring it to a green square and it snaps on". Red is for what cannot be helped.
- A panel or battery pointed too near the base slides to the end of a row within 25 m. Outdoor ghosts have more colour, so a flat panel shows.
