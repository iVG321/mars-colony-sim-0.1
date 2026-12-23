# Dismantling: old buildings are worth something (12-23)

Ivo, 12-23: "Old buildings should be able to be dismantled and use as spares or material". Until now a teardown gave the whole kit back, nothing else, and rooms could not come down at all.

## What changed
| Item | What it does now |
|---|---|
| Two ways | **Keep the kit**: back in its crate, as before, so moving a building still works. **Strip it**: cut up for steel, scrap and spares; the kit is gone. Mars materials and fitted upgrades come back whole either way |
| The card | "Dismantle" (Del) shows both side by side: every kilogram, what has no room in the stores, the junk, the hours, and the forecast without it. Nothing happens before a yes |
| Worn | Spares come from the working parts times the life left in them. A broken part gives none |
| Rooms | Homes and other rooms come down too. The ordinary close-up runs first: people and bunks out, hatches shut, air back in the tanks. "Open up" calls it off until then |
| What stays | The base module, airlocks, a room that is the only way to another, a home whose people have no bunk elsewhere. The key says which |
| HALE-9 | One dry line when something makes three times as much as an old machine and the rest can carry everybody without it. One building at a time, and its button opens the card |

## The numbers (`data/salvage.json`, Claude's suggestions)
A smelter's 1,500 kg kit gives 296 kg of steel, 148 kg of scrap, 20 kg of spares and 1,036 kg of junk in 23 crew-hours. The old game gave half the mass back and found it too much.
A solar tile gives 6 kg of steel and 9 kg of spares.

## How it works
- `Data/Salvage.cs` is the only sum. `Sim/Dismantle.cs` pays it out, `Advice/DeckSalvage.cs` quotes it. Junk goes to the `scrap` vent, so the mass ledger closes.
- `LayoutEntry.Stripping` is a new value of the layout's state byte. A room waiting to be emptied is an order that stays in the plan (`DismantleOrder.Waiting`). So the save format is still 34.
- The wear of a building being stripped stays on the books, frozen: nobody mends it, and its spares follow from it.
- Runner: `--dismantle sol,ID or KIND[,keep]` prints the card and gives the order. The hint bot presses HALE-9's offer too.

## Open
- Packing a worn machine up and building it again makes it as good as new, for the hours. That was so before; the kit does not remember its wear.
- Steel only fits where there is a rack (a smelter holds 1,000 kg, a workshop 300). The card warns, but a big strip early on loses steel.
- Airlocks cannot come down.
