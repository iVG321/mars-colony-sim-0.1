# Early loop: journal

Branch `task/m1-early-loop` (from origin/main 5ba6f98). Goal: the first 20 sols of a normal start have a rhythm: worry, decide, see it
pay off. Shots are in `E:\Claudia Local Sandbox\early-loop-shots`.

## What the branch adds

| Item | Commit | What |
|---|---|---|
| 1 Orbital depot | 19dd5df | `earth.json` depot: 3 spares crates, 1 food pallet, 2 buffer gas, 4 solar tile kits, 1 battery bank kit (11 drops). One drop is paid now and lands by the pad 2.5 sols later. Amber chips on the Earth tab, with the stock count running down. |
| 2 Goals | 1317c59 | 10 goals for sols 0-60, no deadlines; missed only on a death. A goal paid is a toast and HALE-9's line for a quarter sol, never a pause. The Goals tab marks the next three. |
| 3 Dust storm | 2c93bc3 | `events.json`: one storm, its start drawn in sols 12.0-12.5 (seeded), 3 sols of warning, 1 sol ramp, 3 at the peak (20% sunlight), 2 clearing. One insolation scalar on sunlight before the solver; outside work holds under 50%; more dust on the panels. Goal "Everyone alive through the dust storm". |
| 4 Hints | f22cc30 | `hints.json` and `Advice/DeckHints.cs`: storm the battery will not carry, spares short, bunks for a crew ship, the next goal's building, a depot kit landed, MS to spend. Every hint has a button (`place:KIND` or `depot:ITEM`). |
| 5 Storm check | 3fd5f55, 0461047 | The runner reports the worst inside the storm. Life support never cut, nobody dies. |
| Verify fixes | b7e9880 | From the play below. |

## The headless checks (runner, sols 0-25)

| Start | Battery lowest in the storm | O₂ lowest | CO₂ highest | Coldest home | Cut | Deaths |
|---|---|---|---|---|---|---|
| Idle (nothing placed) | 100% | 19.19 kPa | 0.401 kPa | 20.0 °C | none | 0 |
| `--follow-hints` (presses the top hint every 6 h) | 54.7% | 19.20 | 0.400 | 20.0 | industry | 0 |
| Industry placed by hand, no hints | 76.6% | 19.20 | 0.400 | 20.0 | industry | 0 |

The hint bot's sols: tiles placed 0-0.75, digger 1.0, smelter 1.25, quarters 1.5, workshop 1.75; tiles goal 1.01, first night 1.01,
quarters 2.60, dig 3.24, smelter 4.54, first steel 9.16, storm 18.17. It buys four tile kits at sols 2-3 and a battery bank at 9.25 (the
storm warning), and places them as they land.

Scale: 1000 crew, bench 0.479 ms/tick (main 0.477), 0.513 inside the storm (twice the cut records). In the game at 1000 crew mid-storm:
60 fps at 1x and 10x, console refresh 1.4 ms.

## The verify play

Normal start from the main menu, mouse only (a click driver and screenshots), to sol 25. **Not all at 1x**: a sol is about 25 real
minutes at 1x, so sols 0-25 would take about 10 hours. I played 1x for the placing at sol 0, the capsule landing and the storm's first
noon, and 10x between, with pauses to read. Times below are the top strip's clock.

| Strip time | Moment | Verdict |
|---|---|---|
| Sol 0 08:02 | The first screen: Critical "8 deaths ahead: the forecast loses them within 150 sols" and "First ship lands crowded sol 112... Build crew quarters" with **no button**. | Worry, but nothing doable on the line that asks for it. Fixed: the row has "Place crew quarters" and HALE-9 speaks for it (shot 07). |
| Sol 0 08:04 | "Next goal: Stand up the four solar tiles (+6 MS) · 4 kits wait on the pad" ▸ Place solar tile. Four clicks on the hint and four on the ground. | Good: always a next. |
| Sol 0 08:04 | Digger ghost: "too close to T1 base, needs 20 m (has 20 m)". | Papercut (rounding in the clearance message). Not fixed. |
| Sol 0 08:05 | Quarters snapped to the east dock, placed. **"8 deaths ahead" is gone**; air clocks move out to sols 140-150. | The loop's best moment: worry, decide, payoff in one click. |
| Sol 0 09:32 | Smelter and workshop placed from the hints. Then nothing left to place. | **Nothing to aim at** until the first goal pays (an hour or so of sim time). |
| Sol 0 13:59 | Tiles goal paid: HALE-9 "Goal met... Earth pays +6 MS, 6 to spend at the orbital depot". Needs: "6 MS to spend" ▸ Buy solar tile kit · 5 MS. Bought: toast "Drop bought... lands by the cargo pad sol 2.9" (shot 09). | Good. The toast had raw sim sols (fixed: strip clock). |
| Sol 0 17:29 | "All quiet: no shortfall and no deaths in the next 150 sols. Next goal: Everyone through the first night". | **Nothing to aim at**: a passive goal. |
| Sol 1 09:22 | First-night goal paid (+4). Strip battery "lowest 66%": the first night's dip, seen ahead. Bought a second tile kit. | The first-night beat is weak: the Kilopower carries the night, the battery never gets close to a floor. |
| Sol 1 15:53 | AutoSlow dropped 10x to 1x: "Crew quarters -23 °C, warming up". Again at sol 2 08:24: "Workshop -89 °C". | False alarms: nobody is in either room. Fixed: a notice. |
| Sol 2 22:49 | Missed the first capsule's descent. "Capsule: lands sol 2.9" fell at the strip's Sol 3 06:12: the Earth tab counted sim sols, the strip counts days from midnight. | Confusing. Fixed: depot and storm times are strip clock times. |
| Sol 4 01:16 | Watched the second capsule land at 1x (shots 11, 12). It is above the camera for most of its 30 min descent and shows for the last minute or two. | It lands, the crate is on the pad, the hint "2 solar tile kits on the pad" ▸ Place solar tile appears. The descent reads poorly at this zoom. |
| Sol 4-7 | Placed three delivered tiles from the hint. Smelter goal paid (+10). The spend hint keeps offering tile kits. | Fine. |
| Sol 8 13:06 | Steel stalled at 0 kg/sol, the only line "21 MS to spend". | **Nothing to aim at**, and nothing worth spending on (tile kits do not matter while the Kilopower carries everything). |
| Sol 9 13:29 | Storm warned: "Dust storm in 2.9 sols... Forecast: battery lowest 78%... life support holds, nobody harmed". The spend hint switched to a battery bank by itself; first steel paid (+12). Bought the battery bank (lands sol 11.9). | The warning lands 3 sols ahead with the outlook. HALE-9 showed the spend line, not the storm (fixed: the storm notice wins at Notice). |
| Sol 12 09:04 | Battery bank capsule down; placed two banks (the start's and the drop's) from the hint before the outside hold. | Good: decide, see it land. |
| Sol 12 12:08 | Storm rising. Warning hint "battery to 34%; industry cut at the floor; a drop lands in 2.5 sols, before the storm" ▸ Buy solar tile kit. | Two problems. The drop would land mid-storm (fixed: no depot offer once a drop cannot beat the storm). The two new banks start empty, so the battery's share fell and industry was cut at its 50% floor: more storage looked worse. Not fixed (a rule question, below). |
| Sol 13 11:30 | Brown sky, 75 W/m², banks built, forecast lowest 46% (shot 16). | The storm reads. |
| Sol 15 12:24 | Peak: 112 of 150 kWh, outside work held, 12 dusty-panel labels "cleaning waits for crew" over the row (shot 17). | Label clutter; wording fixed ("holds until the dust storm eases"). |
| Sol 18 12:34 | "Goal met: Everyone alive through the dust storm. Earth pays +10 MS, 47 to spend" (shot 18). Goals 8/10. | The payoff. The toast was missed by timing in the play; shot 20 shows a goal toast from a separate run. |
| Sol 18-25 | Calm. Only line: "47 MS to spend". Next goal "Eight on Mars" pays at sol 52. | **Nothing to aim at and nothing worth spending on** for 7 sols. Ivo asked for calm after the storm; this is calm with no next. |
| Sol 25 10:38 | 4 alive, 0 dead, battery full, 47 MS unspent (shot 19). | |

## Open questions for Ivo

1. **The bunks beat comes at sol 2, not sols 15-20.** At sol 0 the 150-sol forecast already shows the sol-52 ship landing crowded.
   Ivo, 2026-12-19: the red "8 deaths ahead" at sol 0 was a phantom alarm. Fixed (5028509): forecast harms are graded by lead time
   (`hints.json` alarm_*_within_sols: a notice beyond 20 sols, a warning inside 20, critical inside 5), and the crowded-ship row carries
   the deaths ("8 deaths by sol 117") with its Place crew quarters button. Shots 22-alarm-sol-0.01 and 22-alarm-sol-100.
2. **The first night has no teeth.** The Kilopower carries the night (battery lowest 66-71%, floors never reached).
3. **New battery banks start empty.** Ivo, 2026-12-19: they arrive half charged. Done (cfcd10c, spine battery.arrival_charge 0.5):
   the hint bot's storm lowest is now 76.5% (was 54.7%), industry still cut briefly at the peak.
4. **Sols 18-25 have no next.** Goals after the storm are passive (sol 52, sol 60). A goal for the post-storm stretch (the metal shop,
   a grow module) would give it one.
5. **Ivo's autosave from main cannot load on this branch** (save format 10). Continue is greyed out until a new game is saved.

## Not fixed (noted)

- Clearance message rounding: "needs 20 m (has 20 m)".
- The capsule's descent is above the camera for most of its 30 minutes.
- Twelve "dusty" labels over the panels during the storm.
- The Earth tab's "arrives sol 52" and other fleet sols still count sim sols (older rows than this branch).

## After the main merge (airlocks, ground, stock clocks)

Ivo, 2026-12-19: after placing the tiles and crew quarters, what needs you still showed button-less rows ("Buffer gas runs out",
"8 deaths by sol 150", "Air runs out", "Water recycler breaks") and an amber O2 pill; beat 5 is hints with buttons only.

- A forecast clock with no button further off than `alarm_warning_within_sols` (20) is no row at all: air, water, food, battery,
  heat, part breaks, main's ground and stock clocks (buffer gas). Its strip cell still shows it, calm. Inside 20 sols it comes back as
  a warning. The amber O2 pill was main's buffer gas row at Warning on the o2 cell.
- Deaths that far off are no row either; the crew cell reads "safe 149 sols" and its tip still counts them. The "8 deaths by sol
  150" after quarters was the forecast's edge: the water recycler breaking with no spares at sol 139, CO2 after it.
- The first ship shows one sol in one row: "First ship arrives sol 52, no bunks: 8 deaths by sol 117 [Place crew quarters]" while
  it flies, "First ship parked in orbit, 22 sols of supplies: ..." once parked. The bunks hint and the parked row fold into it; it
  is never quieter than either (Warning inside 10 sols of arrival, Critical under 10 sols of supplies).
- Runner `--needs-at sol[,sol...]` prints HALE-9's line and every row of what needs you on the game's 150-sol forecast.

Checks: `--check-build` DONE, `--check-saves 20 --sols 100` DONE, sol-100 runs on start_4crew and start_tight: 0 deaths, ledgers
balanced. Shot 23-needs-after-quarters: one row (Place regolith digger), O2 calm.
