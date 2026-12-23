# One trouble, one row (12-23)

A dark base filled "Needs you" with 18 to 24 rows, nearly all of them the same thing: no power. The list named every room that got cold and every machine
that waited, and never the cause. When the spares ran out nothing laid the way out of it as one plan, and HALE-9 counted "12 deaths by sol 148" at a player who was doing
what HALE-9 had asked.

## What changed
| Item | What it does now |
|---|---|
| Cause | A row says where it comes from as it is made (`Need.Of`), by the solver's reason and never by its words. `Advice/DeckFold.cs` makes the rows of one cause one row: what it is, its button, more steps, and what follows from it counted on a line that opens ("2 cold rooms, 8 buildings waiting, no line to Earth") |
| No power | Named by its root: the source switched off or broken, the storm that is on, the storm ahead, not enough sources, or plants that wait for the sun every night (that one is calm and stands last) |
| No spares | One plan: the crate that buys time, then digger, smelter, brick press before the slag heap is full, workshop (`hints.json spares_route`). It comes up when spares run out within 120 sols (`spares_plan_sols`), and only shows what still lacks |
| Far deaths | Past 60 sols a death is a job with a date: "More CO₂ scrubbing for 12 people before sol 150. Nobody is in danger yet." Nearer it is still a count, and red when it should be |
| Battery | One that is full now and empties in the storm ahead says so |
| Ordinary days | A plant that waits for steel, scrap or a worker is on its card, not in the list (`quiet_bands`) |
| Upgrades | HALE-9 offers each upgrade once, not once a building |
| Tags | From three buildings on with one trouble (`tag_crowd`), one tag at the base speaks for all. Pointing at a building still shows its own |
| Tech map | A chain's name stands over its own column: FOOD no longer lies on SCIENCE |

The words are in `data/hints.json` (`cause_words`, `follows`, `doom_far`, `tag_words`). A row that should fold only needs its `Of`; a cause without words of its own speaks through its first row.
The hint bot presses steps too (`Deck.Flat`). No save format change.

## Checked
One save of a dark base on sol 10: 10 rows on main, 3 now. `Deck.Needs` at 1000 crew: 13 ms a look, 11 before. PR 50 did not slow the long runs: 300 sols took 630 s before it and 627 s after, side by side.
