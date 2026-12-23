# The line to Earth (12-22)

Ivo, 12-22 20:29: "I'd like to have it mean something for the colony. Communication speed, uplink throughout a storm, bandwidth, all of this
should [m]atter". And at 20:45, on whether a dead link should stop ship orders: "Yeah it should. It's realistic and we can tie it into the game
mechanics". The numbers and the rest of the rules are suggestions, all levers in data.

Code: `src/Sim/Comms.cs`, `src/Laws/Link.cs`, `src/Snapshot/Link.cs`, `src/Advice/DeckLink.cs`, `game/Models/Models.Comms.cs`. Data:
`buildings/comms.json`, `earth.json` `link`, `resources.json` `airtime`. Format: `data/FORMAT.md`, "The line to Earth". Save format 30.

## What it does
One number: gigabytes a sol. It is in the strip (EARTH LINK), on a dish's card and on the Earth tab (the hover has the rest).

| Dish | GB a sol | Power | When it goes quiet |
|---|---|---|---|
| The base's roof dish | 0.6 | 0.05 kW, 0.15 sending | with the homes: a battery at its floor takes it down |
| Comms mast (8 MS by ship, 14 at the depot) | 11 | 0.15 kW, 1.35 sending | its receiver is on the life support line, so orders get out through a long storm; sending stops with the homes |
| Laser link (20 / 36 MS, research, comes with the third ship) | 140 | 0.6 kW, 3.1 sending | with the homes, and in dust: under 70% of clear-sky sunlight it is blind |

- **Lab results** pay when they are home. Experiments are 0.5 to 4 GB each: days on the roof dish, hours on a mast. A new standing
  experiment, sample scans (one rover sample, 10 GB, any number of times), needs a mast.
- **Calls home**: 0.1 GB a person a sol. Few calls pull moods down, the homesick most.
- **Orders**: with no dish hearing Earth, no ship order and no depot buy goes out. What is on its way still lands.
- **Flares**: with a mast Earth's word comes 3 h ahead (laser 4 h) in place of 1 h. Rovers turn for home then and none set out; the other outside
  work goes on until the usual hour. Driverless haulers keep going.
- **The Sun in the way**: two weeks of silence every 26 months, the first at sol 256 to 270. HALE-9 speaks of it 30 sols ahead and warns from 5.
- **Light delay** is on the card (4 to 21 minutes). Nothing shortens it.

## How it is built
Airtime is an ordinary resource made by an ordinary converter: the solver powers the dishes and shares the airtime (results and calls evenly).
Unused airtime fills a store of under an hour and the transmitter stops drawing. There is no second allocator. Per tick: one pass over the
dishes. The only thing per colonist is one mood term an hour.

## Where the numbers come from
- Roof dish: Perseverance gets well over a gigabit home a sol through the orbiters (IEEE Spectrum, "How NASA is adapting radios to a noisier Mars").
- Mast: MRO, a 3 m dish and 100 W, 0.5 to 4 Mb/s, about 6 at closest (JPL's MRO communications page; IEEE Spectrum, "Mars gets broadband connection").
- Laser: DSOC on Psyche, 25 Mb/s at 226 million km in April 2024 and 6.25 to 8.3 Mb/s near 390 million km that June (NASA JPL).
- Conjunction: about two weeks every two years (NASA, "What's Mars solar conjunction, and why does it matter").
- Placeholders: every mass, crew-hour and power draw, call sizes and result sizes.

## Left out, on purpose
- **A data rate that falls as Earth gets farther** (real: tenfold). It would move the one number all year for no choice of the player's.
- **Orders that arrive a light delay late.** Twenty minutes is under a tick's worth of attention, and a button that does nothing at first reads as a bug.
- **Aiming, relay satellites, a frequency plan.** A network simulator in a colony game.
- The old game's mast did nothing at all, so there was no rule to carry over.

## Checked
- Both starts, the hint-following bot, sol 300: nobody dead, through the first silence (sol 256 to 270). The mast is bought at sol 151 on the
  normal start and sol 99 on the tight one, so the bot treats it as mid game. The laser was not bought in either run.
- `--crew 1000 --bench 1000`, side by side with main, three pairs: mean 1.60-1.89 ms a tick before, 1.79-2.16 after.
- (`comms/` has the pictures; both use test data with an early silence.) The game window: strip, a mast's card, the Earth tab and HALE-9's rows in a silence, at 1600 and 1280 wide. In a narrow window the strip drops
  steel and spare parts first, then EARTH LINK.
