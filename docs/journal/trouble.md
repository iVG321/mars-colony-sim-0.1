# Trouble (12-22)

Dust storms that come back, solar flares, hull punctures. Numbers and sources from the old game, none of its shape. All of it in
`data/events.json`; code in `src/Sim/Storm.cs`, `Flare.cs`, `Hull.cs`, `Trouble.cs`, `src/Laws/Leak.cs`, `src/Advice/DeckTrouble.cs`.

## See each one quickly
| | Command |
|---|---|
| Storm | `play.bat --skip-to 20.2 --trouble storm` (warned at once, hits 3 sols later) |
| Flare | `play.bat --skip-to 2.2 --trouble flare` (hits in an hour) |
| Hole | `play.bat --scenario dev_24crew --skip-to 1.2 --trouble puncture` (at once; the start base has no room that can be holed, so a workshop, lab or quarters must stand) |

`--load autosave --trouble puncture` works on your own colony. Headless: `--trouble storm|flare|puncture,SOL`, any number of times; the run prints
a line for what each event cost. Give it a few seconds at 1x: HALE-9's rows come with her next look.

## What it does
- **Storms.** The first one is unchanged. Each later one starts 70-160 sols after the last cleared, sunlight down to 11-37%, 3-10 sols at the
  worst. Same 3 sols of warning, same rows.
- **Flares.** 60 minutes of warning. People outside come in, rovers turn for home, outside work holds until the all clear. Whoever has a clearly
  better covered room within reach sits it out there. Your orders still go, with a row that says what they cost and a "Call them in" button.
  Seven hours later it is over.
- **Holes.** Air blows out, everybody leaves the room, its hatches shut (2-4 minutes). Someone takes a kit from the pad and patches it from outside
  (1.5 h), it cures (2 h), fills from the next room and opens: about 4 hours. No kit: the room stays shut and safe, and HALE-9 offers to buy some.

![People in the radiation shelter, nobody outside](trouble/flare-sheltering.jpg)
![Alarm: air blows out of the lab, its hatches are shut](trouble/puncture-1-alarm.jpg)
![Patching from outside](trouble/puncture-2-patching.jpg)
![Open again](trouble/puncture-3-open-again.jpg)

## The hard bit: one room out of a shared air net
Inside ARCHITECTURE.md, no rule bent. A room gets a `sensor` part, law `hatch`: a safety trip that cuts its own host. Shut is a fact of the
layout (`LayoutEntry.Shut`), so the model compiled from it gives that room's O2, N2 and CO2 nets of their own and no doors. The solver, the
ledgers and the walkers need no special case. Its machines stay on the colony's pipes and cables: a holed home does not take its scrubber
away from the people who left it. Rooms that are the only way between two others are never hit, nor the first home, nor anything under soil.

## What came from where
| From the old game | New here |
|---|---|
| Storm gaps, depths, lengths | - |
| Flare: first at sol 30-50 at half strength, mean gap 150, 60 min of warning, shape, 30x the ground's dose rate, one in 13 ten times stronger, the shielding curve, 1,000 mSv for sickness | Who shelters where, rovers turning, the "Call them in" button |
| Radiation shelter: 28.8 m3 for four, half a metre of soil | Its price, its kit split, that it is only a flare room (nobody sleeps there) |
| Strikes: from sol 60, gap by hull area, at least 8 sols apart, 6-20 mm | The reference hull is 100 m2 (was 60): our rooms are bigger |
| Orifice law and its 0.8 coefficient; kit 0.5 kg from 0.5 kg of polymer, 1 h at the workshop; 1.5 h outside; 2 h cure; four kits at the start, keep two | Patch cures on the wall, not before; the bleed valve; hatches |
| Dropped: random breakdowns (wear does that), storms kept clear of landings, mild and severe sickness as health | Five goals: storms 2-4 (+15 MS each), the first flare (+20) and the first hole (+10) |

**Guesses:** the hatch time, the patch and cure hours (placeholders in the old game too), the 25 mm bleed valve and its 15.5 kPa O2 floor, the 10 g/cm2 of a plain room's walls, the shelter's
kit mass and work hours, every Mission Support price and reward, the 0.2 kW patch bench.

## No spoilers
The forecast runs on `CloneAhead`: a copy that has dropped any drawn event nobody has been told of, and draws no more. One seed; each kind of event
reads its own numbered draws from it, so building more rooms never moves a storm.

## HALE-9 check
| | Pressure, O2 | CO2 | Temperature | Water | How you find out |
|---|---|---|---|---|---|
| Storm | none | none | homes follow the battery | recyclers follow the battery | 3 sols before |
| Flare | none | none | none | none | 60 minutes before |
| Hole | drops for the whole base until the hatches shut, then again as the room refills | the room's own goes out with its air; its scrubber keeps serving the rest | the room keeps its heater | none | at once; red while someone is still inside |

## Runs
Hint bot, normal start, sol 400, eight map seeds: nobody died, ledgers balanced every tick, all 26 holes patched. `tools/gate.ps1` passes.
What each event cost on the default seed:

| Sol | Event | Cost |
|---|---|---|
| 12-18 | Storm (the first) | battery down to 35%, homes stay at 20 C |
| 36 | Flare, half strength | 0.8 mSv each (2.6 outside), 10 crew-hours |
| 119-126 | Storm | battery down to 49% |
| 153 | Hole in the lab, 12 mm | 17.5 kg of air, colony O2 down to 18.2 kPa, lab shut 3.8 h |
| 166 | Flare | 0.2-1.7 mSv (5.3 outside), 39 crew-hours |
| 207-214 | Storm | nothing: the surface reactor carries it |
| 235 | Hole in the lab, 9.4 mm | 16.4 kg, 18.9 kPa, 3.8 h |
| 265 | Flare | 0.005-1.3 mSv, 110 crew-hours |
| 358-368 | Storm | nothing |
| 375 | Flare | 0.005 mSv, 95 crew-hours |
| 383 | Hole in the lab, 8.5 mm | 15.3 kg, 18.9 kPa, 3.8 h |

The worst on the other seeds: a ten times flare at sol 85 (2-16 mSv, 53 outside); an 18.9 mm hole in crew quarters (82 kg of air); colony O2 down
to 15.5 kPa, the refill's floor, after three of the big quarters holes. Quarters are shut 4-5 hours.

1000 colonists (`--bench 3000`, three runs each, side by side): 0.142-0.147 ms a tick before, 0.144-0.148 after. The bench has no event in it; a
4-sol run with three holes and a flare took 16.1-16.4 s against 16.1-16.4 s without. At that size the airlocks are a queue: 130 people were still
outside when the flare hit (half strength; the worst of them took 0.5 mSv).

## Bugs these runs found in this work
- **The shelter hint starved the colony.** 18 MS for a shelter left the bot short of the 60 MS surface reactor at sol 200; all 16 starved around
  sol 378 on all five seeds tried. The first flare now pays 20, the shelter costs 15.
- **A shut home counted as no bunks.** For the four hours a home was holed HALE-9 said the next ship had nowhere to sleep and sold a 43 MS house.
  On seed 33 that again cost the reactor, and all 16 people. A shut home's bunks now count.
- **A right click on a holed lab gave a seat, not a patch**, and the patcher could be taken off your own order. Both fixed: right click says "Patch the hole".

## Still rough, or not from here
- **The economy has one narrow gate.** Without the surface reactor by about sol 350 the food runs out near sol 378 and everybody dies. Before this
  work the bot reached it with 2 MS to spare. Any player who spends 5-20 MS elsewhere before sol 200 is in that trap, and HALE-9's "nights run
  short" row makes it worse: it sells 5 MS tiles that keep you from ever saving 60. Worth its own job.
- Rovers get stuck on the way home ("could not get through") with or without a flare. In a flare the driver then walks: up to the full outdoor dose.
- An ordinary flare is mild by design (5 mSv outside, 1.6 behind plain walls). The shelter matters for the rare big one (53 and 16).
- "Life support cut" in the storm lines after sol 200 is the base's O2 feed waiting for bottled O2, not the storm. It shows on calm sols too.
- The tight start has no patch kits (its file was off limits). HALE-9 offers them at sol 50.
- The first hole can only hit a workshop, a lab or quarters at the end of a row, so a base that is all vaults never gets one.
- Flares have no look of their own in the sky.
- `Spots.Find` in the runner now asks the map too. Outside the brief, but the bot kept picking a rocky spot the sim then refused.
