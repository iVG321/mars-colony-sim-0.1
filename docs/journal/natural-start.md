# Natural ground round the start base (12-23/24)

Why: Ivo drew a red line round the start on his map view: a flat square stamped into natural land, contours hugging its edges. Earlier the same
day: "the terrain should be kind of in the way as well. Boulders, cliffs, rocks."

## What a player gets (new colonies only)
- The land runs through the base. No square, no height 0: the contours cross it, with the hills made low near it and back to full size about 170 m out.
- The starting buildings stand on levelled pads, as anything the crew builds does. Docked rooms share a floor, a row of tiles is one terrace.
- Boulders and three or four small outcrops lie among the buildings. Rocks up to 2.5 m cost crew-hours to clear; bigger ones and outcrops stay,
  so a bent passage has a reason. Nothing big within 11 m of a starting building.
- Big boulders have a finer shape, power cables go round rocks, and ground that was nearly level shows less of a dug patch.
- A ship no longer sets down on a big rock.

## Old saves keep their land
The map is never saved, only its seed. The top bit of the saved seed (`WorldMap.NaturalStart`) now says "natural land"; every new colony sets it.
Seeds have always been drawn below that bit, so an old save has it clear and is baked exactly as before (`WorldMap.PressFlat`). Save format stays 37.
Trap: a save draws its land again from `data/world.json` `start` and from the start scenario's outer box. Changing those numbers, or a scenario change that
moves its outermost buildings, moves the ground under colonies made before the change. Moving things inside the box is safe.

## Levers: `data/world.json` `start`
`gentle_share` 0.3 (how hilly the base is), `gentle_fade` 170 m, `rocks_per_area`, `big_share`, `outcrops_per_area` and the clear distances. All are picks, not Ivo's.

## Checked
- HALE-9's hints to sol 300: normal start (two maps), tight start: nobody dead. Build check and save check pass.
- Saves made on main at sol 12, 40 and 60 (three maps): height, ground kind, slope and rubble of every cell the same as on main. One opened in the game.
- First rooms on six maps: science lab and workshop 0.1 to 0.5 crew-hours of levelling as a rule, crew quarters 2 to 7 (11 at the worst dock).
- Rovers: 40 sols of routes on one map, all back on their pads.
- 1,000 crew: `dev_1000crew` 0.24 to 0.30 ms a tick (main 0.31 to 0.36): rocks made each walk's route dearer, so the search for its corners was rewritten
  (`Nav.Outside`). The copied `--crew 1000` stress run 2.0 to 2.3 ms (main 1.7 to 1.9). Map bake about as before.

## Not checked
- Frame rate on a real graphics card.
- A long base grown by hand up a slope: the bot builds where levelling is cheap.
