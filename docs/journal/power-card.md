# The power squeeze and the Power card (2026-12-23)

Ivo: "ive just ran out of power on sol 5 with the workshop and crew quarters built. I installed all solar and I paused the game to figure out
what went wrong but the power card is not very helpful", then "okay the power squeeze is SEVERE".

![before, after](../shots/power-card/before-after.jpg)

## Cause (his sol 5, played again)
- At 05:00 the base made 6.7 kW and wanted 10 to 12.5. Heating is a third of that. Empty crew quarters took 3.6 kW.
- HALE-9 never offered to close them: any crew ship within 150 sols counted as needing the bunks, and the first ship (sol 52) always is.
- The quarters' roof panel and the base's battery were only drawn, not there.

## Numbers
- Starter Kilopower 6.7 -> 8 kW. Ivo: "6kw isn't it too small for initial reactor?" The 8 was Claude's pick after runs.
- Normal start: 16 solar tiles, about 11 kW at noon. Ivo: "earth would have sent at least 10kw worth of solar for four plus the 8kw reactor".
  12 standing and 4 in crates is Claude's split. The tight start keeps its 3 kW and 3 + 4 tiles.
- Crew quarters: 10 m2 of panel and 5 kWh, from the old game, so both are real. The pack arrives empty; closed quarters still make power.
- The base: 10 kWh (Claude's pick), on all three tiers.
- With every landing kit up the battery stands at about 85% at 05:00. Without the bank and the turbine about 62%. The hint bot dips to 21%.

## The card (`Deck.PowerNow` in `DeckNight.cs`, `PowerPanel.cs`)
- One line of HALE-9's: what happened, or what tonight will bring. All words in `hints.json` `power_card_words`.
- Who makes and who wants, now if power is short, else tonight's average off the forecast. Heating has its own line. Cut buildings show got of wanted.
- What helps, in order: sites and kits already here, an empty home to close, what nobody dies without, what can go down a step, Earth.
- Homes: `close_home_sols` (10) and `open_home_sols` (3). A closed home counts as bunks for a ship ahead; HALE-9 says when to open it.
- Placing a building says so when the night cannot carry it, with what is already on its way counted.
- The top strip shows a shortage as a minus: what is wanted and not given.
- Priority columns stay below; on a small window they are behind a button.

## Saves
Format stays 37. A part marked `joined` is missing from older saves and is added on load, its battery at the colony's own charge
(`data/FORMAT.md`). A state field marked `[SaveMayLack]` may be missing too: so far only since when a band has been cut.

## Checks
Both starts to sol 300, following the hints: nobody dead. Two saves made with the old build load, ledgers balance. 1,000 crew: 2.0 to 2.8 ms a
tick before, 2.5 to 2.6 after (with a third more buildings, the extra tiles). The card costs 8 to 10 ms a look at 1,000 crew, only while open.
