# Regolith bags, and work through a solar flare (branch task/regolith-bags)

Ivo, 2026-12-24: regolith should be needed by a lot more than the smelter; bags for radiation as an upgrade to buildings, so that people can work on through a solar storm.

Built on `task/inside-look-rooms` (the roofs-off look), merged in up to e28ac06, and origin/main 39fe387: merge that branch first. Save format stays 37.

## What it does

- **Regolith bags**, a building upgrade: 30 cm of sacked regolith up the walls and over the roof of a base (all three tiers), crew quarters, an inflatable, a workshop or a science lab. Regolith and work only:
  no parts, no polymer, nothing from Earth, no research, no upgrade slot.
- **Against a flare** 6.3% gets in instead of 30%. **Against cosmic rays nothing**: 257 mSv a year instead of 253 (thin cover makes showers of its own). The card and HALE-9 say so: bags are for storms, metres of soil for every day.
- **Warmth**: the soil counts on walls and roof, not under the floor.
- **Work through a flare**: a crewed room that lets in at most 10% (`events.json` `work_share`) works on, deep rooms as well as bagged ones. In the others work stops at the warning and people go to the best cover.
  Life support, homes and food work and the player's own orders go on everywhere. Once the flare is on nobody sets out for another building but for better cover, or for those jobs.
  Whoever sits it out in a covered workplace takes a free bench there.
- The building's card has one line, "In a flare: work goes on / work stops". HALE-9 offers the bags from the first flare forecast on, once a digger stands, the smallest uncovered workplace first, one job at a time.
- A base that gets another deck loses its bags; a job to lay them again starts at once with the old regolith lying there.

## Numbers

| | all of it | from the heap | measured, normal start |
|---|---|---|---|
| workshop | 18 t | 4.5 t | under 2 sols with a full heap, 4 with a poor one (at 5.9 t) |
| science lab | 24 t | 5.9 t | 4 sols with a full heap, about 10 from what one digger brings |
| crew quarters | 43 t | 10.7 t | |
| T1 base | 72 t | 18 t | 32 sols |

**The heap share is the number made smaller.** One digger with one shift leaves about 0.6 t a sol for the bags, so all 72 t of a T1 base would be 120 sols. The crew carry a quarter from the heap and shovel up the rest beside
the wall (ordinary digging hours). The job asks after all other work, so nothing waits for it; it is the digger that sets the pace, not the four people. More diggers, faster bags. `heap_share` in upgrades.json.

## Checked

- To sol 300 with nobody dead and every ledger balanced: normal start, tight start, seeds 3, 11 and 5. The hint bot bags the workshop, the lab and the crew quarters by itself.
- First 20 sols of the tight start: the run prints the same as without the branch, but for the count of locked kinds (112, was 110).
- The same flare (sol 70, normal start) with and without bags: 33 crew-hours off work instead of 44, and the worst dose 0.33 mSv instead of 1.58.
- One flare followed person by person (four people, workshop and lab bagged): at the warning the two outside come in, all four take benches in the workshop and the lab and work till it is over, then go home to bed.
  Someone ordered to a spot outside at its height goes, comes back and takes a bench again.
- Against the old rule more hours are lost in a flare (70 instead of 39 at sol 165): thin rooms did not stop before, and people took up to 3 mSv for it, now 0.33.
- 1,000 people: 1.4 to 1.5 ms a tick with and without; a flare over 1,000 crew plays out the same.
- Take the bags out, cancel halfway, strip a bagged workshop, step a bagged base up, save and load halfway through a bagging job, build check.
- Not timed: frames (Ivo was playing). 130 (workshop) to 1,300 (T3) sacks of 18 triangles, one draw per kind.

## Review, 12-24

- Added: a crewed room that a flare has stopped says so on its line ("stopped for the solar flare: its walls are too thin to work behind"), where it said it was waiting for crew.
- Seen beside main, same three starts: the first flare now costs 21 to 29 crew-hours off work (main: 0 to 10) for the same dose, since no home is better than a bare workshop. Upgrade goals are met about 60 to 90 sols sooner, because the bags count.

## How the look works

`game/Models/Models.Bags.cs` lays sacks in courses along the hull given in the data and asks the building's own model whether something is in the way of each; if so it tries two half ones. `bags.gdshader` collapses a sack
to its middle when it is not laid yet, or when its wall is cut away with the roofs off. `UpgradeLayer.Docked` tells it how wide the neighbours are, so that no sack stands inside a room docked wall to wall.

## Open

- The workshop and the lab are mostly door, windows and kit, so a good part of their walls shows between the sacks. The physics counts the whole room as covered.
- Fitting bags counts towards Earth's two upgrade goals ("Fit an upgrade to a building", 10 MS). Left so; one line to change if it is too easy.
- The card's little portrait shows the building without its bags (as with every upgrade).
- Only these seven kinds. A metal shop, food works or a gym needs `fits`, a `shield` part and its hull numbers.

## Pictures

`docs/shots/regolith-bags`: every kind with roofs on and off and one half laid; a colony; the workshop at work in a flare; turned buildings; HALE-9's card and the building's.
Recipe: `--play --scenario start_4crew --thumb base_t1!+regolith_bags@45` (`!` roof off, `@` percent laid).
