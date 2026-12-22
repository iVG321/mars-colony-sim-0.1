# Ice outpost and roads (12-22)

A reason to leave the base: find a glacier, build a small outpost on it, bring the water home, and watch the route turn into a road. Serves
SOUL.md's "The reward is calm": a job that takes a driver's days at first ends as a machine going back and forth on a road the colony wore itself.

**The moment you notice it:** the first time the tank comes home with nobody in the seat.

## See it quickly
`play.bat --scenario dev_outpost`: 24 crew, the glacier already found, the kits on the pad, Mars steel for the hauler. Build > Water > Ice well: the
camera goes to the glacier. Place it, put the 14 solar tiles and the battery beside it, build the driverless hauler's pad at the base, run at 10x.

![Before the click: how far, who takes it, what it needs](outpost/1-before-the-click.jpg)
![The well at work, its panels beside it](outpost/2-the-well.jpg)
![Water being loaded](outpost/3-loading.jpg)
![The route, worn into a road](outpost/4-the-road.jpg)
![The driverless hauler on it](outpost/5-driverless.jpg)

## What it does
- **Ice well.** Melts a pool in the ice sheet and pumps the water into its own 5 t tank. It has no power of its own: ordinary solar tiles, batteries,
  a turbine or a small reactor within 25 m join its grid. With 14 tiles it gives about 90 to 120 kg a sol. The pool sinks as water is taken, and the
  same power brings up less (98% after 1 m).
- **When its power fails** the pool cools. After about two sols it freezes and the well stops. It melts again by itself once power is back (28 kWh). The
  card counts the hours down, and a row in Needs you says it a day ahead.
- **Too far to walk.** The ghost says so before the click. A driver takes everything out on the haul rover, builds, wipes the panels, fits spares,
  and is home before dark. The well stands after 3 to 4 sols, all its power after 7 to 12.
- **Water home.** An ordinary haul job. The well's card says how much waits and when the next pickup is.
- **Tracks and roads.** Wheels and boots pack the ground: prints, a track, a road. A road is faster and takes less battery, so rovers take it by
  themselves. Walkers go up to 15% faster. A road never lets a rover climb past its limit. Unused ground blows over after 10 sols.
- **Driverless hauler.** 5 t, 3 km/h, no driver, day and night, built from Mars steel after the metal shop. It only follows driven ground. Its card says
  why it stands still: no track yet, charging, no room at the base, or it could not get through.
- **One hint.** From 8 people on, with clean water under half, HALE-9 points at the nearest found glacier. It uses the savings
  list: it never offers the kit with money kept for something else.

## Was it worth it?
Two maps to sol 150, 24 crew:

| | Map 1 | Map 2 |
|---|---|---|
| Water home | 7.7 t | 7.1 t |
| of it by the driverless hauler | 6.5 t | 5.5 t |
| Driver hours, building and tending | 119 | 83 |
| Driver hours, hauling | 49 | 41 |
| Power, all from its own panels | 1.24 kWh a kg | 1.33 kWh a kg |

About 45 to 57 kg of water per crew hour. The ice drill at the base gives about 7 kg of ice per hour at its controls. The well takes over twice the power
per kg, but none of it from the base. **For 24 crew it is more than they need:** the tanks were full around sol 125, hauling stopped and the road began to
fade. It pays for a colony that is growing.

## Checked
| | |
|---|---|
| tools/gate.ps1 | passes: normal and tight start to sol 300, nobody dead; build and save checks ok |
| Hint-following seeds 2, 3 and 5 to sol 400 | nobody dead |
| A flare and a storm timed on top of the building trips, 3 maps | nobody outside when a flare hit, nobody dead |
| Rover battery drained to 3% while driving out, and while loading | it trickles home the same day, driver fine |
| Power beside the well switched off for 3 sols | freezes after 2, back within half a sol of power |
| Saves in the middle of each kind of trip | load back equal, and still equal an hour on |
| dev_1000crew, bench | 0.20 ms a tick; main 0.19 |
| the same with five haulers and two pads | 0.21 ms a tick; main 0.20 |
| 1000 crew with the outpost, 30 sols | nobody dead |

Wear costs nothing per person and tick: a walk is booked once, when it sets off.

## HALE-9's check
| | Pressure, O2, CO2, temperature | Water | How you find out |
|---|---|---|---|
| Ice well | none: no room, not on the base's grid | a bonus; far water counts only once it is in the base's tanks | its card, its label, Needs you before it freezes |
| Trips | suits as in any outside work; the cab carries the driver | - | the ghost before the click, the site's line after it |
| Storm, flare, empty battery | nobody sets off in either; a flat rover trickles home | - | the storm and flare rows, the rover's card |
| Driverless hauler | none | tips to 90% of the tanks, so the recycler never stops | the reason on its card |

## From the old game, new, and guesses
- **Old game:** 0.63 kWh a kg, less as the pool sinks; the hauler (5 t, 3 km/h, 100 kWh, 2.5 t of steel and parts); the order prints, track, road, their fading
  and speed-ups; the ground shader that draws them. The well is a tenth of the old one's 100 kg/h.
- **New:** a well on ordinary power kinds, the freezing pool, one trip that serves the whole outpost.
- **Guesses:** kit masses, crew hours and prices (10 MS on a ship, 18 at the depot), the pool's size and heat loss, how fast the yield falls, and the
  tonnes that make a road. The old game's 250 rover passes would have taken most of a year here, so a road now takes about ten round trips.

## Fixed on the way
- No vehicle could reach the glacier on 11 of 12 maps: the gaps in its crater's rim were too narrow and steep. They are ramps now.
- Rovers got stuck at the foot of those ramps. A stuck vehicle now shunts until it is lined up (0 of 1,072 legs stuck over 100 maps).
- A vehicle pad could be placed with its open end against a wall. The ghost now asks you to turn it.

## Left open
- **The pipeline is not built.** I left it out: the four parts before it took the time.
- **No outpost has been played from a normal start.** The hint shows around sol 58 to 67 and leads to the research, but no hint-following run went on to
  build the well: its kit is offered only when nothing is being saved for. All outpost runs above start from `dev_outpost`, with the kits on the pad.
- With one well the road covers part of the route by sol 75 and thins again once the tanks are full.
- The driverless hauler is drawn as the rover with a trailer, not as its own model.

## Brought up to main (12-22, after PR 19, 20 and the worker numbers)
- Save format 26.
- The glacier hint is on HALE-9's savings list: `glacier` in `save_order` (data/hints.json), after comfort and before spare money, and it keeps `comfort_keep_ms` back as before.
- The ice well's card has a POOL column in the new card style. The well and the hauler pad have no work seat, so no worker number: they run by themselves, like the melter.
