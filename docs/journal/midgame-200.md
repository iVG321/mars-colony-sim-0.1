# A start in the middle of the game: 200 people (12-25)

Ivo wanted a start to see the crew page with a colony in full work: 200 people, mid game and not the end. `play-200.bat` opens it.

## What is there
- Sol 1345, two Mars years in, the same season as sol 7. The first four landed at sol 0, most of the 200 in the last years.
- 155 buildings. The Main Hab with its four-port airlock first, the fabric rooms round it, then the bermed vaults and mined galleries to the east, all joined by passages. 232 bunks.
- The yard south west: smelter, two steelworks, brick presses, supply works, metal shop, polymer, two diggers, two soil ovens. Water and gas south, farm halls north, panels north west, ten surface reactors far north. Ice drills on two patches east, two dig sites 290 m out on real icy regolith.
- Six sites under way: a farm hall, a vault, an oxygen works, an array block, a battery hall, a tall turbine. Some worn parts. Two rovers on surveys, two haulers on ice.
- Still ahead: the 500 kW reactor, the laser link, fine engineering, driverless haulers. The lab is on the air plant.

## How it is made
- Everything is in `data/scenarios/start_midgame200.json`. What the colony has behind it is its `underway` block (FORMAT.md), written into the state once when the colony is made (`src/Sim/Underway.cs`). No save change, no rule changed: the normal start's save after 30 sols is the same, byte for byte.
- The clock opens at sol 1345 because the constructor sets it before anything reads it. Storms, flares, ships and launch windows before that are over.
- The map is fixed (seed 7), since the dig sites must stand on ice. Deposits are placed round the base's middle: move many buildings and they move too.

## Found on the way (not fixed: these are rules)
- **A hauler's driver can wait at the soil oven for ever.** Once the regolith heaps are full the oven only takes a trickle, and `HaulWork` (Haul.cs, HaulTip) starts to give up only when nothing at all moved in a tick. The driver sits there day and night and goes to 60% speed from no sleep. Here the heaps fill after about 65 sols with nobody building. The start has a second oven and steelworks to put that off.
- **A queue at the old airlock.** People pick a lock when they set off (`PickLock`), do not count who else is walking there, and stay once they are in line. With 200 people about 20 stood at the four-port airlock at bedtime while the suit halls had room. A third suit hall on the yard side about halves it; over 100 sols a cycle there still waits 4 minutes on average, in the suit halls none.
- **Carrying comes in one wave.** Site work wins a tie with plants, so some 150 people carry at 10:00 on the first morning and are done by noon.
