# Worker numbers and job slots (12-22)

Ivo, 12-22: Manor Lords' "assignment of workers to buildings. Every workable building has a field in its card that you can assign different number if people to work in that building."
Then: "adjust seats in every workable building to fit our colony size so colonist have something to do", and "We can always fine tune the productivity curves and slots later."
He also picked "Yes, big farms need workers". The slot counts, the half speed and the curve below are Claude's first guesses, to tune.

## What the player does
- A building's card: − , "3 of 8", + , Auto. Under it how well the building is looked after, and who works there by name.
- The Workers tab (U): every workplace on one list with the same keys, and how many free hands are left.
- Everything starts on Auto: crew come and go by themselves, the most urgent work first. Nobody has to click to stay alive.
- Set a number and the colony picks who (whoever is free and lives nearest). They stay with it: they leave for meals, bed, a wash, danger and a life support repair, nothing else. Nobody else comes to help.
- Right click still names somebody for a place. Named people count towards the number. 0 empties a building.

## The two sorts of building
- Plants stop with nobody there. One worker of two makes 62%, not half (`spine.json` work.curve).
- Farms, and whatever keeps people alive, slow down and never stop. They run on how well they were looked after over the last couple of sols (`_oCare`, src/Sim/Staff.cs), so nights and lunch cost nothing. With nobody at all they end at `empty_run`, half for most. A storm or a flare that keeps the crew in does not count against them.
- On Auto, crew go to such a building in earnest when its care falls under 70% and stay to 95%. The rest of the time only hands with nothing better to do go there.

## Slots
| Building | Before | Now | With nobody |
|---|---|---|---|
| Regolith digger, ice drill | 1 | 1 | stops |
| Smelter, polymer plant, brick press | 1 | 2 | stops |
| Workshop | 2 | 2 | stops |
| Metal shop | 2 | 4 | stops |
| Polymer works | 1 | 6 | stops |
| Science lab | 1 | 2 (each adds their own hours) | stops |
| Greenhouse / grow bay / farm hall | for show | 2 / 4 / 8 | half |
| Algae tanks / protein plant / food works | none / none / for show | 1 / 2 / 6 | half |
| Oxygen works, gas works | none | 4 each | half |
| Air plant | none | 2 | 60% |
| Soil oven | none | 1 | half |
| Fission plant | none | 6 | half |

Automatic, no slots: starter grow module, oxygen unit and plant, CO2 scrubber, atmosphere processor, water recycler, melter, tanks, small reactors, solar, wind.

## Also changed
- Lunch is eaten at work when home is over 25 m off (`crew.json` lunch_home_m). At game pace the walk home for it took a quarter of the shift.
- Save format 25. Older saves are refused.

## Tools
Runner: `--workers` prints who works where, `--staff sol,building,count` sets a number.
