# Shorter days (branch task/shorter-sols)

Ivo, 2026-12-23: "is there a simple way of shortening the real life time compared to game time in terms of sols without impacting the movement
speed of colonist, so the whole place doesn't look like ant colony even at 1x speed"; "make the night 2x so it doesn't feel like the game
suddenly goes faster abruptly"; "Keep it 2x from midnight to 6am".

## What is in

- `data/clock.json`: 90 game seconds a real second at 1x (was a constant of 60 in GameSession.cs), and the night: 00:00 to 06:00, 2x on top of
  the picked speed, 4 real seconds to quicken and to slow. Read by `Host/LiveColony.cs`; the sim never sees it.
- The ease is a pure function of the hour (`ClockDef.Night`), so a save loaded at 03:00 runs at once as it should. It slows inside the night,
  to be back at the picked speed at 06:00, when the day crew get up.
- An alarm (or a ship coming down) that slows the game to 1x holds the faster night off: 1x is then really 1x, till morning or till the player
  picks a speed. 3x at night runs at 6x, so an alarm slows that too.
- On the strip: a moon and "2×" under the time while it is on; the pointer on the clock says how fast it runs now and how long a sol is.
- Kept as it looked on screen: walking (0.06 to 0.04 m/s), rovers (`gameplay_slowdown` 6 to 9, their dust and sound), the airlock cycle
  (5 to 7.5 min, a real change in the sim: people queue longer), idle stays in a room (0.5 to 0.75 h), ships and capsules coming down (21 and 45 min), dust devils (now in the player's
  seconds). Legs go by the ground covered and machines by the player's seconds: nothing to change there.
- No save format change (37).

- Two distances stood for a walk's time and shrank with the speed: lunch at home (`lunch_home_m` 25 to 17) and walking to a field building
  (`ride_beyond_m` 800 to 530; past it a rover takes them).
- `clock.json`'s `_with` line lists everything to change along with the 90.

![the clock at night](shorter-sols/clock.png)

## Runs

The hint bot to sol 300, seeds default, 1, 2, 3, main (83cd3b0) against this branch. Nobody died in any of the 16. Means of four:

| | normal, main | normal, now | tight, main | tight, now |
|---|---|---|---|---|
| at a plant, h a head a sol | 11.1 | 10.4 | 9.6 | 9.0 |
| building | 0.48 | 0.46 | 0.87 | 0.89 |
| walking | 1.35 | 2.02 | 1.45 | 2.01 |
| waiting for or in an airlock | 0.40 | 0.66 | 0.36 | 0.60 |
| off duty indoors | 1.69 | 1.71 | 2.40 | 2.30 |
| 2,000 kg of steel made by sol | 207 | 222 | 188 | 199 |
| steel in the racks at sol 300, kg | 3,500 | 2,790 | 5,950 | 4,870 |
| goals met | 36.3 | 35.0 | 34.5 | 34.3 |

- They cover the same ground a sol as before and take half as long again over it. The time comes out of work at the plants (about 7%).
- The steelworks on the normal start: sols 175, 264, 150, 152 on main, 257, 152, 158, 247 now. It swings that much on main too (seed 5 never
  raised it by sol 300). What decides it: whether its last 150 kg of building parts arrive before the next big site asks for parts as well.
- With lunch still at 25 m, two of six seeds never raised it by sol 300. That is what the 17 m is for.
- The bermed vault goal, met by three of four seeds on main around sol 270 to 300, now falls after sol 300.
- Outpost scenario, 40 sols: 2,620 kg of water home against 3,030. Rovers drive a third less a sol.

If the days should give more work again: `cycle_min` back to 5 is the biggest single lever (the suitports then look half as quick again), then
the smelter's own rate.

## What it costs

1,000 people (dev_1000crew) at 10x, the game's own debug build without a picture:

| | ticks a second | ms a tick | sim thread busy | view's work a frame |
|---|---|---|---|---|
| as it was (60 s clock), afternoon | 10 | 0.72 | 1.8% | 1.6 ms |
| now, afternoon | 15 | 0.67 to 0.99 | 2.4 to 3.7% | 1.5 ms |
| now, at night | 30 | 0.26 to 0.30 | 4% | 1.4 ms |

The night's ticks are cheap: nearly everybody is asleep. The clock held 20x throughout. Not measured: the same with the picture on the
graphics card, as Ivo was playing at the time.

## Checked

- The live clock against the wall: 1.00x by day, 2.00x at night, about four seconds from one to the other at 1x and at 10x, back at 1.00x at
  06:00, never a step backwards.
- A walker as drawn (`--walk-probe`): 3.6 m a real second, 3.9 on trodden ground.
- A flare's warning at 3x at 01:30 (6x): slowed to a true 1x, still 1x after a pause, 6x again on key 2.
- Build check, save check, outpost bot.
- New for scripts: `clock` in `--press` prints the time and how fast it runs.
- Review fix: the legs' drawn stride followed the pace through the night's ease (up to five jumps at 10x); it now changes once, half way.
