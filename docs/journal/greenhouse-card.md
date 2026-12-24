# The greenhouse card says what grows (12-24, branch task/small-fixes-greenhouse, from main 364fb1a)

Find: the greenhouse card said Running while nothing grew. Still so on the new main. Its pumps, its valve and the digging in of compost turn day and night, and
"running" meant "any machine turns". With the battery low it was worse the other way: "Off: the battery is low, so research waits" at noon, while the sun grew the crop.

## What the player sees now
- **Growing / Barely growing / Not growing**, for every building with a crop (greenhouse, grow bay, farm hall, grow module). The line says how much food a day, by
  the sun or its lamps, and what holds it (short of power, worn, too few workers, its soil), two of them at most.
- At night with no spare power: "Nothing grows in the dark. Its lamps wait for power to spare, or for the sun." Grey, not amber: that is an ordinary night.
- No clean water: "Nothing grows, it waits for clean water". Amber.
- Fill lights that wait for spare power are no shortage any more: no "Low power" tag, no row in what needs you, no dark tint, not counted under "Short of power".
- The card said "Priority: research", because its fill lights wait there. It says food now, and Priority down works.
- Its windows are dim at night while the lamps wait, and bright when they burn.
- Other plants (smelter, algae tanks...) are "Idle" when only their valve runs.
- A calm state ("Idle", "Not growing") has a grey chip. Green is for work done.

## How
- `PartRunSnap.Crop` (data law "crop") and `CutSnap.Spare` (a crop's lamps in a lower band than their building, short of power) come from the sim's snapshot.
  Nothing saved changed: format 37.
- `src/Advice/DeckCrop.cs`: `Why.Crop` (state, tone, line) and `Why.Makes` (does a plant do what it is there for).
- `BuildingLayer.GrowLight`: the windows.

## Left alone
- HALE-9's power hints and the forecast still count the fill lights with research: a colony whose only dark thing is its fill lights can still read "research waits".
- "Makes in a day" is the rate of this moment, so a sunlit bed reads high at noon and nothing at night.

## Checked
- Hint bot to sol 300 (seed 20261220): normal start 16 of 16 alive, tight start 16 of 16 alive, ledgers balanced. Build check and save check pass.
- The card hour by hour over a sol on `dev_food` (short of power), on the same colony with power to spare, on black soil, and with the clean water at its reserve.
- In the game: the card by day and by night, the windows dark, lit and at noon. The full food store was not reached in a run, so "Nothing grows, food store full" is unseen.
