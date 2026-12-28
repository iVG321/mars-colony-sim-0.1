# Play finds, 28 December 2026

Sixteen finds from Ivo's play (20, 22 to 27, 29 to 34, 41 to 43). The save format stays 39.

## Rules (22, 23, 27, 29, 32, 41, 43)

- Nobody walks into a room that is still opening, or stays in one. Its builders go home till the hatches open.
- No steel is kept back any more (43; 23 had only loosened the rule). The shops left the first 60 kg on the rack for building; now the stock levels alone decide what is made. What a building site waits for still goes to the site first, and nobody walks over for less than two hours of work. The beams tile says why it stands still: "Low steel: smelter off".
- Whoever only fills an open place leaves a machine that has stood an hour without power, and nobody is called to it till it could have run for half an hour (`dark_leave_h`, `dark_back_h`). Named places, orders, life support and machines on a grid of their own stay as they were.
- The robotics kit fits the brick press too, Earth's and the Mars-made one.
- Priorities have names: Critical, Essential, High, Normal, Low (`band_names` in spine.json). Battery steps are now 0, 33, 50, 66 and 75%. The card says how far down the battery a building runs.
- The storage yard is a marked spot like the slag heap: free, no work, goods stacked on the ground (`stacks` in its data). A yard an older save was still building gives its 60 kg of beams back, a finished one goes on.

![The marked yard](../shots/play-finds-28-dec/yard.png)

## HALE-9, cards and words (20, 24, 25, 26, 30, 31)

- "Resting" only when a machine stands still. One that goes on with less says "Slow, 63%", and under it "Saving the battery (until it is at 71%)".
- "Off duty" is for their own time. In work hours it says "Nothing to do", and why. FREE HANDS by the goals always shows how many, a click goes to them. Meals, evenings and nights do not count.
- The opening list (steps.json): the grow module is off it. After smelter and robots come brick press, first beams, glass furnace, crew quarters. "First beams" is a new kind of step (`make`): its button is the same as First on the card. The press opens with the first beams or spares, so on a fresh start the beams are asked for first.
- Earth's goal "Grow 100 kg of food" asked for the same grow module an hour later. It waits now till the list is through. Food that runs short has its own row, as before.
- A slag heap says what lies here and what the colony has. A store shows kilos until there is a tonne.
- No scrap to melt is no shortage: no tag, no warning.

## Looks (33, 34, 42)

- The strips on a colonist's card change as a whole: green, yellow, red, then a slow red flash. Lines per need in console.json `led.needs`. Dark lamps hint at the colour of their stretch. Twelve to fourteen lamps, not the mock-up's sixteen: the console is lower than the drawing.

![Well, not so well, and in trouble](../shots/play-finds-28-dec/led-strips.png)

- Shadows near the top of the screen went out while panning. They reached 1.24 times the camera's distance and faded from 80% of that; the ground at the top is 1.46 times away. The reach now follows from the farthest ground in the picture, and the fade lies past it. In a flat view the first three maps stay close by and the last takes the rest, up to ten times the distance looked at.

![Before, now](../shots/play-finds-28-dec/shadows.png)

Shimmer of thin shadows at 1x around 11:00 (middle value of the spread of their darkness): 0.35% before and 0.39% now in the isometric view, 0.21% and 0.28% in a flat one. Frame time was not measured: another game was running.

- A lamp in a night storm is never brighter than on a clear night, less what the dust takes. The lamps are drawn over the finished picture, and that had the bright haze in it already: a mast turned the haze up as if it were ground. Now a lamp gets its clear-night light as a share of what is seen there (`veil`, `ground_clear`), blowing streaks dim it, and halos and glow are wide but faint. The haze is as it was.

![Clear night, storm before, storm now](../shots/play-finds-28-dec/storm-lamps.png)

Brightness (0 to 255) of what is lit on a clear night, same spot and hour, the storm at its peak:

| | clear | storm before | storm now |
|---|---|---|---|
| by the pad, mean | 122 | 134 | 80 |
| by the pad, brightest | 236 | 250 | 194 |
| beside the pad, worst spot | 46 | 243 | 64 (the haze) |
| yard, share brighter than when clear | | 40% | 0.6% |

## Checks

- To sol 300 with the hints: normal, tight and beginner start, and the normal start on seed 7: 0 deaths. Build check and save check pass. All of them on the finished rules, with 41 and 43 in. `tools/gate.ps1` itself does not start on this PC (scripts are switched off), so its parts were run by hand.
- The tight start still stands at 0% battery around sol 30, as on main; at sol 60 and 90 it has 29% and 53% (main 0% and 18%).
- Ivo's save of sol 10.8: 30 sols, all four alive, saves and loads again.
- 1,000 people: 1.67 ms a tick, main 1.68, taken in turns on a busy PC. Counting free hands takes 0.08 ms. With find 41: 1.60 ms, one run.
- Find 41 on Ivo's save: people stood 6.8 hours in 60 at a press without power, now 2.0 in 72.
- Find 43, kilos of steel / beams / spares, before and now:

| sol | normal before | normal now | tight before | tight now |
|---|---|---|---|---|
| 10 | 4 / 49 / 360 | 3 / 49 / 362 | 0 / 17 / 166 | 0 / 8 / 174 |
| 15 | 50 / 60 / 360 | 50 / 60 / 362 | 3 / 43 / 286 | 2 / 28 / 300 |
| 20 | 63 / 60 / 360 | 64 / 60 / 362 | 9 / 60 / 286 | 0 / 53 / 300 |
| 25 | 67 / 6 / 360 | 67 / 6 / 362 | 26 / 26 / 286 | 11 / 26 / 300 |
| 30 | 16 / 8 / 400 | 16 / 8 / 402 | 2 / 58 / 326 | 4 / 41 / 340 |
| 40 | 4 / 37 / 360 | 7 / 38 / 362 | 64 / 60 / 286 | 51 / 60 / 300 |

## Left open

- A colony loaded and still paused can say on the Power tab that something rests at a full battery. It is gone with the first tick.
- Any number of storage yards can be marked, and each holds as much as before: store room is free now.
- The offer "Who gets a robot?" shows three machines at most, and the brick press comes first in it.
- With the 60 kg rule went its other half: under 120 kg of spares the lathe used to take even the steel a building site waits for. Now the site comes first there too. A colony short of both spares and steel, with a big site waiting, could wait long for a repair part. The four long runs had 80 kg (tight start, day one) or 127 kg and more at each look, every 30 sols, and nobody died.
- By day the lamps in a storm are as they were: there they still turn the haze up a little.
- A press that ran out of power in a storm starts about an hour later in the morning.
