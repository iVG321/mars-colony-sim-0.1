# Play finds, 28 December 2026

Thirteen finds from Ivo's play (20, 22 to 27, 29 to 34). The save format stays 39.

## Rules (22, 23, 27, 29, 32)

- Nobody walks into a room that is still opening, or stays in one. Its builders go home till the hatches open.
- The steel the workshop keeps back (60 kg) gives way when beams are marked first, as it did for a site that waits. When it holds steel back, the card says so: "keeping 60 kg back".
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

## Looks (33, 34)

- The strips on a colonist's card change as a whole: green, yellow, red, then a slow red flash. Lines per need in console.json `led.needs`. Dark lamps hint at the colour of their stretch. Twelve to fourteen lamps, not the mock-up's sixteen: the console is lower than the drawing.

![Well, not so well, and in trouble](../shots/play-finds-28-dec/led-strips.png)

- Shadows near the top of the screen went out while panning. They reached 1.24 times the camera's distance and faded from 80% of that; the ground at the top is 1.46 times away. The reach now follows from the farthest ground in the picture, and the fade lies past it. In a flat view the first three maps stay close by and the last takes the rest, up to ten times the distance looked at.

![Before, now](../shots/play-finds-28-dec/shadows.png)

Shimmer of thin shadows at 1x around 11:00 (middle value of the spread of their darkness): 0.35% before and 0.39% now in the isometric view, 0.21% and 0.28% in a flat one. Frame time was not measured: another game was running.

## Checks

- To sol 300 with the hints: normal, tight and beginner start, and the normal start on seed 7: 0 deaths. Build check and save check pass. `tools/gate.ps1` itself does not start on this PC (scripts are switched off), so its parts were run by hand.
- The tight start still stands at 0% battery around sol 30, as on main; at sol 60 and 90 it has 13% and 51% (main 0% and 18%).
- Ivo's save of sol 10.8: 30 sols, all four alive, saves and loads again.
- 1,000 people: 1.67 ms a tick, main 1.68, taken in turns on a busy PC. Counting free hands takes 0.08 ms.

## Left open

- A colony loaded and still paused can say on the Power tab that something rests at a full battery. It is gone with the first tick.
- Any number of storage yards can be marked, and each holds as much as before: store room is free now.
- The offer "Who gets a robot?" shows three machines at most, and the brick press comes first in it.
