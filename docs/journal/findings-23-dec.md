# Findings, 23 December

Findings only: no code or data changed. Main at 69cec9b, so without the branches that wait for review.

**How:** the hint-following bot played both starts to sol 300, plus three more maps of the normal start to sol 260. Nobody died in any of the five. I looked at sols 0, 3, 40, 150 and 299 in the game. This is a bot pressing HALE-9's buttons, not a person playing. Points from the hand-play report of this morning are not repeated.

# Part 1: the game, worst first

## 1. The science lab stands empty for 80 sols, and the game stands still with it

On the normal start research stops around sol 40 and starts again around sol 120. All four maps did it.

- The lab began experiment E-7 on sol 39.75. By sol 101 it had done 0.0 of its 14 hours. Before that, "Steel" stood at 4.1 of 12 hours from sol 11 to past sol 30.
- With workers on Auto the lab got **0.00 of its 2 people** on sol 101, while 1.3 people a day had no workplace.
- Most next steps then say "needs ... researched". From sol 61 to 101 the bot found **3** things to press. At 10x those 40 sols take 1 h 40 min of real time.
- One worker put on the lab by hand at sol 41: E-7 is done by sol 51, and the same stretch has **23** things to press.
- "Needs you" never mentions it. The only sign is a small amber chip: "LAB: E-7 0%, paused, nobody at the bench".

Likely cause: research is the last band, and on Auto the free hands do not reach it.

![Sol 40: the chip says paused, the list says research](../shots/findings-23-dec/lab-stuck-sol-40.jpg)

## 2. Nothing ever grows in the greenhouse

The beds are bare brown soil at sols 40, 150 and 299, while its card says "Running, food 1.0 kg a day". It looks broken, and it is the one green thing a Mars base should have. No crop is drawn in any growing building: `Models.Food.cs` says the crop meshes were left out when it was moved over from the old game. The model pass branch does not add them either.

![Sol 150: running, one worker, no plants](../shots/findings-23-dec/greenhouse-bare.jpg)

## 3. After about sol 140 there is no pressure left, and the tight start is no longer tight

- Once the 40 kW reactor runs (sol 120 to 140) the battery is at 100% in every report from sol 160 to 300, on both starts.
- At sol 150 the two starts look alike and have about the same power, crew and food. The menu promises "Something is always dark" for the tight one.
- At sol 299 HALE-9 says on both: "All quiet. I see no trouble in the next 150 sols." The lab is idle and out of samples. The next launch window is sol 665.
- From sol 200 to 240 the normal start had 4 things to press.

| Normal, sol 150 | Tight, sol 150 |
|---|---|
| ![](../shots/findings-23-dec/wide-sol-150-normal.jpg) | ![](../shots/findings-23-dec/wide-sol-150-tight.jpg) |

## 4. Meteoroids keep hitting the same room

Seventeen strikes in five runs: nine holed the wash station, four the crew quarters, two the gym, two the common room. In both sol-300 runs it was the wash station every time (7 of 7). On the tight start the wash station was hit on sols 120, 169, 218 and 279, with the same 8-hour repair each time. By the fourth it is a chore, not a scare.

Likely cause: a strike skips the first home, buried rooms and any room that joins two others. In a chain of rooms that leaves only the ends.

## 5. 1,000 colonists: a crowd with nothing to do on an empty plain

- 88 of 1,000 are working at 13:00. Almost 300 walk about outside in suits with nowhere to go.
- From above, the colony is one row of identical brown squares and two rows of identical machines.
- It is a test colony, but it is the only picture of the 1,000 there is.

![1,000 colonists from above](../shots/findings-23-dec/1000-crew-wide.jpg)
![At mid zoom: people on bare ground](../shots/findings-23-dec/1000-crew-idle-outside.jpg)

## 6. The screen contradicts itself

- "Short of power: 1 building", in amber, beside a 100% battery, 24 kW to spare and "Nothing needs you".
- "The battery runs low at night" has the button "Run E-5 in the lab". It earns money for a panel, but it reads like a mistake, and the lab itself uses power.
- "Steel 20 kg a sol, regolith heap full" sounds like a fault. It is good news: there is plenty of dirt.

![Sol 299](../shots/findings-23-dec/sol-299-short-of-power.jpg)

## 7. The tech map's columns and colours do not match

- Wind stands under SCIENCE, not POWER. The Science lab stands under a column with no name.
- "Open" boxes have a white edge that the legend does not list.
- Experiments are still called E-1 to E-7, with no word on what they are.

![Tech map, sol 0](../shots/findings-23-dec/tech-map-sol-0.jpg)

## 8. Smaller things

- "The yellow rings: 12 spots that might hold ice" shows on sol 0 with no ring in view. The rings are far outside the first camera.
- With the crew at work the base is a large bare green floor with furniture along the edges.

**Good, keep:** the opening, the night lighting, the storm's colour, the wheel tracks, and people eating together at the table.

# Part 2: speed with 1,000 colonists

Measured on this PC (Radeon RX 6800, 12 threads, window 1920 x 1017, vsync off), in a throwaway copy with a frame logger. Two colonies: **A** is `dev_1000crew` (154 buildings), **B** is `--crew 1000` (4,000 buildings, the heaviest case).

## Tick cost: healthy

| | Headless, mean | p99 | Worst | In the game |
|---|---|---|---|---|
| A | 0.2 ms | 0.7 ms | 450 ms (the birth check below) | about 0.9 ms |
| B | 1.3 ms | 2.2 ms | 5.9 ms | 4.2 ms |

10x needs 10 ticks a second, and the game keeps up on both.

## What spikes, worst first

| Spike | How big | How often | Likely cause |
|---|---|---|---|
| **The colony freezes, the picture runs on** | 1.8 s in the game, 0.45 s headless | At a birth check: up to once in 10 sols | The check runs a forecast on the sim thread, inside one tick. Ship landings and booked seats use the same way; I did not time those |
| **Placing a building** | A: 35 to 73 ms. B: 260 to 270 ms. A 12-crew colony: about 30 ms | Every time | All buildings, pipes and cables are drawn anew when the layout changes (the "new snapshot" step: 236 to 251 ms of it on B) |
| **Autosave** | 24 to 37 ms, one frame. Up to 84 ms when an album photo falls beside it | Once a sol (2.5 min at 10x) | The file is written on another thread, but a frame still waits. Gone with the autosave off |
| **Album photo** | 20 to 25 ms, one or two frames | Each photo | The picture is framed and drawn inside a normal frame. `--frame-times` switches the album off, so it never shows this |
| **Console refresh** | A: 1 ms. B: 7 ms, up to 16 | 4 times a second | Every word and hint is worked out again each time. On B this is most of the frames over 16.7 ms: 27 in 40 s at 1x, 51 at 10x |

Zooming, picking a building and changing tabs cause no spike of their own.

**Average speed:** about 190 fps on both colonies. B seen whole falls to **50 fps**: the graphics card needs 19 of the 20 ms.

## The cheapest win: the game runs unoptimised code

`play.bat` makes a Debug build. The headless runner and its tick numbers use Release. I turned on only the compiler's optimisation in the copy, colony B at 10x:

| | As played now | Optimised |
|---|---|---|
| Tick | 4.2 ms | 1.4 ms |
| Forecast | 46 s | 12 s |
| Frames over 16.7 ms | 1.3 a second | 0.5 a second |

The long forecast matters: for those 46 s the top bar only says "running". One run each, so take the numbers as rough. It should be one line in the project file, but I have not tested it beyond these runs.

## Not covered

No hand play with a mouse, no sound, no 1,000-colonist colony grown from a real start (none exists), and no other graphics card.
