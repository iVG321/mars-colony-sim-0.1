# Free rotation (branch task/free-rotation)

Ivo: "boxy square looking colonies ... break up the pattern". Buildings now stand at any angle, and passages bend. No save change (format 37), no new tests.

![A colony where nothing stands on one grid](../shots/free-rotation/colony.jpg)

![The same colony with the roofs off](../shots/free-rotation/inside.jpg)

![A street drawn as a curve, before it is laid](../shots/free-rotation/street.jpg)

## How it plays

- **Any building:** Q and E turn it a step (`turn_step`, 10 degrees), R a quarter turn, Ctrl + wheel does steps too.
- **By itself** it takes the turn of a neighbour within 3 m (`line_up_reach`). With no neighbour that close, and at least 10 m from the base's middle,
  it faces the base (`face_reach`). A turn by hand or holding Ctrl overrules both.
- **On a hatch** a room takes the hatch's angle. Q and E bend a passage left or right there, R flips the bend.
- **Dragging a street** lays straight and bent tubes along the line. Straight drags stay straight, an L gives a square corner from a side hatch, a curve
  gives a curve. It goes round what is in the way, at most one piece off the line.
- A bent passage uses the ordinary passage kit. There is no second kit to order, and the menu shows one passage.

All the numbers are levers in `data/world.json`.

## How it works

- **One turned shape**, `TurnedBox` (`src/Data`), the old game's oriented rectangle. Spacing, walking, driving and levelled ground all measure with it.
  Turns are clockwise degrees; x is east, y north.
- **Hatches** are a point and a direction (`DockPoint`), so a kind can have one at any angle: `{ "at": [x, y], "faces_deg": n }` in `data/buildings/`. Two
  hatches join when they face each other (`Placement.HatchTurns`).
- **The bend** (`passage_bend`, `passage_buried_bend`) turns 30 degrees. `bend_of` names the straight kind, and it takes that kind's price, parts and kit from there.
  It is symmetric: turned half round, it bends the other way, so one piece does both.
- **The street planner** (`src/Host/Street.cs`) looks three pieces ahead and pays for distance from the drawn line. `street_bend_cost` is what a bend or corner
  costs: higher gives straighter streets.
- **The model** is the straight tube wrapped round an arc (`MeshMerge.Bent`), so a change to the straight one changes the bent one too.
- **Saves** already kept a turn for every building and a kind by name, which is why the format did not have to change.
- Turned walls that touch may overlap by a millimetre (`TurnedEps`), because positions get rounded.

## Checked

- The four runs of `tools/gate.ps1`, started by hand on the final code, after merging main at 95c8e24: both starts to sol 300 following the hints with 0 deaths, ledgers balanced
  every tick, no negative stock; build check and save check pass.
- Old saves: one made by plain main (83cd3b0) at sol 25 loads, looks right and runs on with all four alive. Formats 30 and 34 are refused, as on main.
- `data/scenarios/dev_turned.json` (20 crew, 25 passages, 12 different turns): 40 sols, 0 deaths; 20 more from the start after six
  reactors were added to light and warm it, 0 deaths.
- The rover, kit and timing checks below ran before that last merge (main at 83cd3b0), the walking check before it and for one sol after it.
- Walking there for 2 sols: 40,149 indoor samples, 1,313 of them inside a bend, none outside a room; 19,031 outdoor samples, none inside a wall.
- Rovers there: 8 routes in 4 sols, both back on their pads.
- A bend built from a kit takes 400 kg and offers the same 400 kg back when taken down.
- 1000 colonists (`--bench 600`, twice): 0.259 and 0.248 ms a tick, main 0.264 and 0.248. No difference. A street plan takes under 1 ms there.
- In the running game: curved streets with roofs on and off, the buried bend, Q and E on a hatch, a drawn curve, building sites, the card.

## Not there yet

- **Frame time at 1000 colonists was not measured:** Ivo was playing, so a timing would have meant nothing.
- Wall shadows on passage floors have a saw-toothed edge up close, on straight tubes too. It is the shadow map, not the model.
- The frame round a selected bend, and its levelled ground, is a rectangle and not the curved shape.
- The card's picture of a bent passage shows the straight one.
- The bots do not turn buildings, so the sol 300 runs show that nothing broke. They do not test a turned colony that long.

## Review, 23 Dec

- Fixed: with the roofs off, a straight passage (surface or buried) now has a way through its side wall where something is docked (`BuildingLayer.OpenSides`).
- `dev_turned` run to sol 300 following the hints, with the rovers driving: 32 alive, 0 deaths, ledgers balanced.
- 1000 colonists (`--crew 1000 --bench 600`, twice): 2.12 and 2.10 ms a tick, main 2.06 and 2.16.
- The minimap still draws each building as an upright box.

## For the next session

- `override.cfg` did not move the test window: runs opened at x 152 on the middle monitor, whatever it or `--position` said. The cause was not found.
  What worked was starting the game on a separate, invisible Windows desktop (`CreateDesktop`, then `STARTUPINFO.lpDesktop`). Screenshots come out as usual.
- Click scripts have `dragon:TARGET`, which moves a held drag on frame by frame, for drawing curves.
- Write scenario positions with 9 decimals. Rows of panels at an angle fail the spacing check when rounded by hand.

## Merging

Clean against main at 95c8e24 (shorter sols). Checked again after it: the four gate runs, dev_turned for 20 sols, the walking check for a sol, the old save and the turned colony in the game.
