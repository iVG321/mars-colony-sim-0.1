# Right-click hop and slow orders (12-20)

Ivo, after 5 min at 1x: on a right-click the colonist jumps backwards for a moment, then takes the order late, even when idle.
The pathfinding job's fix (orders taken at the tick's end) treated the symptom.

## The cause (measured, not guessed)

`LiveColony` hands the view a snapshot plus a clock: the snapshot's time, plus real time since it was published, at most one tick.
An order is taken the moment it arrives (mid-tick, no step) and a fresh snapshot is published, and that publish reset the clock to the
tick's start. So every walking colonist was drawn back by the part of the tick already shown (up to 3.6 m at 1x), then popped forward
again when the tick landed. Then the order itself waited for the colonist's think at the tick's end, so the turn came up to a real second
(one tick at 1x) after the click.

A probe that reads the view's clock every 16 ms like the game does (24 crew, 1x, orders at 0.38, 0.63 and 0.87 of a tick):

| | before | after |
|---|---|---|
| view clock on an order | went back 22-52 sim s | never goes back |
| colonist on the click | hopped back 1.35 / 2.23 / 3.10 m, then forward | no backward step |
| order to new walk on screen | 400-1000 ms | next frame (16 ms) |
| frame-to-frame pops over 4 frames' walk, 26 s | 25 | 5, all airlock pass-throughs |

The same in the real game under xvfb (`--walk-probe`, about 3 fps there): 6 orders at 1x and 4 at 10x, every new walk on the next
frame, biggest step backwards 0.00 m.

The old game ran the sim on the main thread, drew one short tick behind (about 6 ticks a real second at 1x) and applied orders at once,
so it never extrapolated past what it knew. Here a tick is a whole real second at 1x, so a tick-sized wait or reset shows.

## The fix

- **One clock (Host).** A snapshot is published with the sim thread's own pacing phase (its owed part of a tick). An order, a pause or a
  change of speed republishes without resetting it. A pause holds the phase, and an overloaded frame drops whole ticks, never the phase.
  An order wakes the sim thread at once instead of after its nap of up to 15 ms. `LiveColony.Now` gives the snapshot and its time together.
- **Orders at the moment they were given (Plan, Sim).** `CrewOrder`, `GoOrder`, `RestOrder` and `StopOrder` carry `AtS`, the time on the
  colonist's walk the view drew them at. `CrewOrderTaken` runs any think they had due before that moment, then takes the order right
  there: the walk is cut where they stood on screen, and the new route starts there. The snapshot published straight after shows it. No
  `AtS` (the runner, scripts) keeps the old rule (by the tick's end), so headless runs are unchanged.
- **Walks seen late (View).** The view draws up to a tick past the snapshot. A colonist who arrives inside that tick and sets off again
  starts the new walk at their arrival time, so drawn on the sim clock they popped forward up to 3.6 m. `CrewLayer.WalkTime` now plays a
  walk seen late from its start, at most 3x quicker, until it meets the sim clock. That costs two doubles and a flag per colonist.

## Camera (Ivo, same session)

- The old game drew sim y as +z and its isometric view sat at yaw 45°. 0.1 draws y as -z, so 45° here was a quarter turn off.
  The isometric preset is now yaw 135° (shots: `right-click/iso-start.png`). This is the old view's corner. 0.1's y flip makes it
  the old picture mirrored left to right.
- In the isometric view Q and E turn a quarter at a tap, so it stays square (`right-click/iso-after-q.png`). Other views still turn smoothly.
- The right button no longer turns or tilts the camera. As in the old game it gives orders only, and middle-drag pans.

## Cost

1000 colonists: 1.07 ms/tick mean (main was 1.0-1.3 on the noisy cloud). The sim's per-tick work is unchanged. The view adds one pass over
the crew per frame. 4 crew, 60 sols, 2 scouts: 0 deaths, ledgers balanced. Save checks pass (format 13, unchanged).
