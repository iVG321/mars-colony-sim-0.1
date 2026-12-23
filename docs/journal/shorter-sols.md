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
  (5 to 7.5 min), idle stays in a room (0.5 to 0.75 h), ships and capsules coming down (21 and 45 min), dust devils (now in the player's
  seconds). Legs go by the ground covered and machines by the player's seconds: nothing to change there.
- No save format change (37).

## Runs

`--workers` on the runner now also prints what a sol goes on, hours a head. Results: below, once the runs are in.
