# Building upgrades (12-23)

Ivo: "playtests found sols ~134-400 dull. Steel and parts pile up and there is nothing left to decide. An upgrade should make the player stop and choose."

## What the old game had
Only in-place tiers (a mk2 over a mk1, 30-80 kg of steel, 4-12 crew-hours). The slots, the local trades and the global ones were notes, never built, and `reference/old-data`
holds no numbers for them. So the effects and prices here are suggestions, and each entry's `note` says so. One rule came over: an upgrade may come near a real limit, never past it.

## How it works
- `data/upgrades.json`, one entry each (format: `data/FORMAT.md`). The slots are in a building's header.
- Fitting is a building site on the building's own spot. The loader makes a job kind for every upgrade and host, so carrying, working, cancelling and saving are the ones sites
  already had. The building runs on while they work.
- Done, the model compiles that building with its parts changed. Nothing is looked up in a tick.
- Taken out, all its material comes back. One for a whole kind stays.
- The give and the cost on the card are worked out from the change itself, so the words cannot drift from what happens.

## The twelve
| | Goes on | Gives | Costs |
|---|---|---|---|
| Hard drive | plants, digger, drill | +40% made | +80% power, −40% running hours between repairs |
| Easy gears | the same (not with a hard drive) | ×2.2 hours between repairs, −30% power | −20% made |
| Loading arm | plants with workers | one worker fewer | −20% made, +0.8 kW |
| Furnace hood | smelter, brick press | −30% power | twice the work and half as many spares again in every repair |
| Brine still | recycler, base | 60% of the brine back as water | recycler power +50%, wears faster |
| Stacked bunks | homes | +50% bunks | less room each, cabin power +50% |
| Second liner | homes (not with stacked bunks) | −40% heat lost | less room |
| Bright lamps | greenhouses | +60% lamp light | +60% lamp power, one more worker |
| Manned control | kilopower, 40 kW reactor | +25% power | a worker at the desk, or it falls under what it gave before |
| Dust-shedding film | all panels, once | dust settles 60% slower | its parts |
| Deep scrubber beds | all CO2 scrubbers, once | +60% hours between repairs | its parts |
| Quick seals | all airlocks, once | 40% less time in the lock | its parts |

Slots: homes 1 (T3 base and vault 2), plants 2-3, smelter and reactors 4. Research "Machine upgrades" (after Steel) opens the first nine; the first one fitted opens "Fine engineering", the
last three. Goals: the first upgrade, then three at work.

## One list of needs
DeckHints and DeckDoom each kept rules for what the money goes to first. They are one list now (`src/Advice/DeckNeeds.cs`), in one order (hints.json `save_order`). Committed first, by
itself: four bot runs to sol 400 printed the same log as main, line for line, apart from how long they took.

## When HALE-9 speaks
He offers an upgrade when it answers a trouble the colony has (`helps`) and worsens none (`not_in`). What the runs taught:
- The wait that matters is a site's. He looks at what the sites lack, and follows it back: parts wait on steel, so the smelter is slow, not the workshop.
- That one may use parts the site lacks as well. He used to save them all for the site, and so never offered what would have ended its wait.
- He never slows a plant a site waits for, and names an upgrade for a colony-wide shortage once, not at every machine.

## Two ways to die, both found by the runs, both fixed
- **Heat, from an upgrade.** A hard-driven workshop makes 10 kW of heat in 20 m3 and its radiator sheds 5. It showed at sol 397 on seed 5, once there was steel enough to run everything at
  once: two dead. The drive now brings a radiator indoors (`with` in the data), and any set of upgrades that would overheat a room is refused when the data loads.
- **Cold, on main too.** A flare sent all sixteen people into the best shielded room, a vault finished hours before and still at −58 °C (seed 3). A shelter must be warm now, as a bunk
  already had to be. Upgrades only moved the vault to that evening; it can happen on main to anyone who finishes a home just before a flare.

Also fixed: a radiator panel's card never said what it cools (the line sat inside a comment).

## Is it less dull? Somewhat, on the normal start. Not on the tight one.
Hint bot, sols 130-400. "Quiet" is every gap of over 20 sols with nothing pressed, added up.

| Normal start | Vault up, main | Vault up, now | Quiet sols, main | Quiet sols, now |
|---|---|---|---|---|
| seed 1 | not by 400 | 285 | 183 | 89 |
| seed 2 | 318 | 277 | 130 | 67 |
| seed 3 | not by 400 | 291 | 118 | 134 |
| seed 5 | 315 | 277 | 44 | 66 |

- **Better:** the vault comes 40 sols sooner or more, and there is something to weigh at sols 125-140 and again at 280-330.
- **Not better:** sols 170-245 are still mostly waiting for steel. Two of four seeds are no less quiet, and the longest gap in any normal run was 59 sols (seed 4; no main run to compare).
- **Tight start:** quiet sols went from 179 to 182 and from 150 to 165 (seeds 1, 2). No polymer plant by 400 there, so the whole-colony upgrades cannot be paid for.
- **My own play (seed 4, sols 130-300, on earlier prices; the bot did the chores, I chose the upgrades):** the choice was real, and I got it wrong. A loading arm on the plant everything waited for cost
  me time. The vault came at 273 to 298, or not by 300, depending on what I fitted and when.
- **Fitting everything is a mistake, as it should be.** Made to fit all kinds, seeds 1 and 2 had no vault by sol 400.

## Checks
- `tools/gate.ps1` passes. The runner's `upgrades:` report line and a goal's note were added after it; they built and ran.
- Sol 400, nobody dead: normal seeds 1-6, tight seeds 1-3. HALE-9 offers only five of the twelve in those, so the other seven were ordered by hand on normal seeds 1, 2, 5, 6: nobody dead.
- 1000 crew, 3000 ticks, four runs each in turn: 1.051-1.073 ms/tick on main, 1.051-1.072 here.
- Saves: loaded equal to the unsaved run, with upgrades fitted, half fitted and coming out. Save format 32 on the branch, 34 once merged after the photo album (33).
- `--fit SOL,BUILDING OR KIND,UPGRADE[,off]` and `--night` order these headless. No new tests.

## Open
- On the normal start HALE-9's first three are always hard drives (workshop, smelter, polymer plant). The 40 kW reactor leaves power to spare, so +80% power hardly hurts. The tight start never picks
  one. If it feels automatic, raise its wear or its parts first.
- Slots rarely bind: the smelter has 4 and three fit at once at most, a reactor has 4 and one upgrade.
- All numbers are suggestions, marked so in the data.
- Merging with today's main conflicts in `BuildingLayer.cs` and `DeckCards.cs`.

![A home's card](../shots/upgrades/home-card.png)
![The metal shop with two fitted](../shots/upgrades/metal-shop-card.png)
![HALE-9 offers one](../shots/upgrades/hale-offer.png)

## Review and merge with main (12-23)
Merged with the buffer gas squeeze and docking. The gas rules are one more entry of the needs list. Fixed in review:
- The base card lost its Upgrades button (seven keys in room for six). The tier key now says "Next tier".
- The view rebuilt every frame while an upgrade was being fitted, once joined with main's building layer.
- HALE-9's upgrade check took 174 ms a refresh at 1000 crew, now 16 ms.

On the combined code: both starts to sol 400 with nobody dead; the tight start fitted two upgrades. Save and load equal with fits, half fitted, and a base going up a tier with bunks in it.
