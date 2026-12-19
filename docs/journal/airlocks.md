# Airlocks (task: port airlocks to 0.1, 12-19)

Numbers and design from the old game (old devices.json `airlock`: a suitport bank of 4, 0.15 m3 vestibules pumped to 10 kPa, 5 min a cycle,
12 m3 room, 100 W electronics), reality-checked against NASA. Old repo = quarry only.

## What was wrong
- 0.1's airlock ran **one cycle at a time**: 12 crossings an hour. The old lock had four suitports cycling at once.
- Its 1 kW pump (the old 4 m3 *chamber's* pump, not the suitports') ran nonstop with a queue, inside a 12 m3 room that loses 4.4 W/K and
  had no radiator: **115-121 C** in the lock at 50 crew (main, dev_50crew). Crew heat does not go to the lock (only homes), so it was all pump.
- dev_50crew on main: 14-20 of 50 crew standing in the lock at any moment by day.
- Economy view: "414 airlock cycles a sol need 3 airlocks, it has 1: nobody can build another" at 50 crew, 14 at 300.

## What is in
| | Kit airlock (Simple airlock) | Mars-built airlock |
|---|---|---|
| Suitports | 4 | 6 (both long sides) |
| Cycle | 5 min, 0.15 m3 to 10 kPa, ~18 g of cabin air lost | same |
| Pump | 0.1 kW per port cycling (derived below) | same |
| Electronics | 0.1 kW | 0.1 kW |
| Radiator | 2.5 m2 (sheds ~0.5 kW) | 3.5 m2 |
| Build | kit 1,200 kg (pad; Earth price is a carry-over) | 600 kg parts, 60 kg polymer, 1,200 kg bricks, 30 crew-hours |

- **Suitport bank** (src/Sim/Colony.cs): up to `suitports` cycles at once, per-port progress oldest first, so tickets still finish in order.
  Pump want = ports cycling x pump_kw. Gas loss per finished cycle as before.
- **Which lock** (src/Sim/Walk.cs `PickLock`): the site's lock with the least time all told: walk to it + whole cycles queued ahead over its
  ports + walk on to the goal. Off locks only if all are off. Standing at a lock: use it. Only loops when a site has 2+ locks.
- **Docking**: crew quarters got hatches on both long sides (`docks` n, s), so a lock docks on any quarters, not only the far end of the chain.
  The lock's outer door now faces away from the room it docks on (Model.AOutX/Y), not away from the base.
- **Build menu**: both in the habitat group. Pad kits: one more kit airlock on start_4crew, dev_24crew and dev_50crew.
- **Card**: "Suitports: 2 of 4 cycling, 0 waiting behind them, 5 min a cycle; 3,437 cycles since landing" (LockSnap). Runner prints a lock line
  with colonist-hours waited for a free port.
- **Economy view**: capacity = sum of every lock's ports; buys the cheapest port (free pad kit first, then the Mars-built lock).

## Reality check
- NASA suitport work (Constellation / MMSEV; Gernhardt, NTRS 20220005714): pre-EVA under 30 min against hours on the ISS; only the vestibule
  is pumped down.
- ISS Quest crewlock (~5.6 m3): 1-1.5 kW depress pump, ~45 min of recovery, still ~0.45 kg of air dumped a cycle (NTRS 20080013418, UMD ENAE 697
  airlocks lecture). A suitport dumps ~18 g, 25x less.
- Pump: 0.15 m3 from 56.5 kPa to 10 kPa and back into the cabin = V(p0 - p1 - p1 ln(p0/p1)) = 4.4 kJ isothermal; at 25% (assumption) over a
  2.5 min pump-down ~0.12 kW, so 0.1 kW a port.
- Prebreathe left out (assumption): the 56.5 kPa / 34% O2 cabin is NASA's exploration atmosphere, chosen to keep it short.

## HALE-9 check
- Pressure: each cycle takes 0.15 m3 of cabin air down to 10 kPa and vents what is left: ~18 g. At 50 crew ~375 cycles a sol = ~7 kg of air a
  sol (~2.3 kg O2, ~4.6 kg buffer gas). Cabin held 19.2 / 37.3 kPa all run; buffer gas full (1,680 kg) at sol 60 on dev_50crew.
- Temperature: the lock room now sits at 20 C (was 115-121 C). Pumps are 10x smaller and the radiator sheds the rest.
- How the crew notice: the lock's card (suitports cycling / waiting), the colonist card "In the airlock, waiting for a cycle", the runner's
  waited-hours line. A switched-off lock: crew use another one; if all are off they still queue at one (as before: "Stuck: the airlock is
  switched off").
- Power: the pumps are life support; 4 ports x 0.1 kW at most, against 1 kW nonstop before.

## Before / after
- dev_50crew (+ pad kits placed), 60 sols: main 14-20 crew waiting in the lock by day, room 115-121 C; branch 1-3 waiting, 0.4 min average wait
  a cycle, room 20 C. 0 deaths both.
- dev_50crew + a second kit lock on q6's south hatch, 270 sols: 50 -> 58 crew, 0 deaths; base lock 89,609 cycles (0.2 min average wait),
  second lock 17,648 (no wait). Next walls: food (Earth only without grow modules, ~sol 375), spares (~sol 410 at 58 crew).
- dev_24crew (+ kits placed) 300 sols, 4-crew and tight starts 100 sols: 0 deaths, ledgers balance. Saves pass (4-crew, dev_24crew with a lock site).
- Economy view: no airlock rows to 1000 crew (100 crew: 2 kit locks; 1000: 2 kit + 7 Mars-built).
- 1000 bench (cloud, noisy): main 1.20-1.78 ms/tick, branch 1.39-1.81: the same within noise (one lock per site never loops).

## Shots (software GL: colours brown)
airlocks/a-second-lock.png (a second lock docked on the quarters' north hatch, its card), airlocks/b-ghost-build-menu.png (build menu habitat
group with both locks, green ghost on a side hatch), airlocks/c-mars-airlock-model.png (the Mars-built lock: the vessel's T3 look).

## Left out / for later
- Earth catalogue price for the kit airlock (earth.json is the early-loop job's): until then kits come only on pads.
- No chamber for tools and samples (old 4 m3 chamber), no manual cycle on power loss, no seal wear (old seals model).
- The 4-crew start with quarters placed forecasts 8-12 deaths within 150 sols (CO2 and spares as ships land): the same on main, not airlocks.
