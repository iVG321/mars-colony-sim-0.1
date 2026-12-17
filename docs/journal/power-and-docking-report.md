# Power and docking: report

Branch `task/m1-power-and-docking`, from origin/main ae9bf10 with `task/m1-handplay-1` merged in. Not merged.
This work covers gaps 1, 2, 4 and 5 of [handplay-1-report.md](handplay-1-report.md).

| Commit | Item |
|---|---|
| `f291a4a` | 1. Night power lever: a Power tab, and the forecast's floor hit shown before it happens |
| `5d80eb1` | 2. A confirm before any power source goes, quoting a what-if forecast |
| `9aa43f1` | 3. Docking: snap from the port, "must dock" shown first, free ports marked |
| `b008d70` | README |

## Not verified in play

**The mouse-only run to sol 15 was not done.** Ivo was gaming, so the run was dropped on his call. Nothing in this report
shows 0 deaths to sol 15 or a night saved with the bump lever. **The in-game frame time at 1000 colonists was not
measured either.** The only measures are the headless ones below. The two screenshots come from a screenshot run with
flags (`--tab power --skip-to 1.6`, `--ghost crew_quarters,7,1`). They check that the UI draws correctly, but they are
not evidence from play.

Headless gates, all passing: `--check-build` (placement refusals, sites, cancel and take-down), `--check-saves 20
--sols 40`, `--crew 1000 --bench 3000` (0.51 ms/tick mean, p99 0.79 ms, 3,500 buildings), and `--crew 1000 --sols 2
--horizon 2` (the forecast with the new floor tracking, ledgers balanced). I wrote no new tests.

## 1. Night power lever

![Power tab](power-and-docking/01-power-tab.jpg)

- I added no second priority system. The bands stay the spine's locked order, and the one-band bump is still the only
  lever. Band up and Band down (PgUp / PgDn) were already on every building card.
- A new **Power** tab in the console has one column per band, top first. Each column shows:
  - the band's battery floor from `spine.json` (for example "20%, 10 kWh"), with a hover on the floor;
  - **Floor ahead**: when the forecast first brings the battery down to that floor, and which buildings it cuts then;
  - the buildings drawing power in that band (where a bump has left them), cut ones first, with ▲ or ▼ if bumped.
    Hovering a row gives the reason for the cut. Clicking a row opens the building's card, where the bump buttons are.
- The forecast records, for each band, the first tick in which the solver cuts power at that band's floor, and who it
  cuts. It reads this from the solver's own cut record (`Probe.FloorBands`, `Colony.FloorCutIds`), so there is no
  second formula. It costs one pass over that tick's cuts per forecast tick.
- Needs you warns ahead of time, within the next sol: "Battery at the homes floor 02:10: cuts Crew quarters, T1 base;
  bump a building down on its card, or switch one off". Clicking the row opens the first building it cuts. A floor that
  is already hit is left out, because the existing cut rows already show it.

## 2. A confirm before a power source goes

- Taking down, or switching off, any building with a generator part or a store of power (`BuildingDef.IsPowerSource`)
  now opens one confirm card. Which buildings ask is read from their PARTS, not from a list of kinds.
- The card quotes a what-if forecast: a copy of the colony with that building switched off, run ahead
  `spine.json confirm.power_source_check_sols` (2 sols). The copy is taken between two ticks on the sim thread and run on
  a pool thread. The card first shows "Running the forecast without it…" and fills in when the forecast is back.
- The words compare against the forecast as it stands: what the building gives now, "battery empty in N h (time)", the
  band floors that come sooner and whom they cut, any new cold harm, and deaths. The card is outlined in warning or
  critical colours when that applies. Esc or Cancel closes it.
- **Not seen in game yet.** It builds, but I haven't opened the card on a Kilopower.

## 3. Docking

![Quarters ghost and the port mark](power-and-docking/02-quarters-port-mark.jpg)
![Close-up: the green mark on the base's east port](power-and-docking/03-port-mark-close.jpg)

- **The rule was not the bug, and my hand-play report was wrong about it.** I tested every dock spot on the 4-crew
  start against `Placement.Check`. Crew quarters fit the base's free east port at (11, 0), 31.5 m from the Kilopower.
  The west port has the airlock on it. The same holds turned 180°.
- **What failed in play was the ghost.** It only snapped within 3 m of the new room's centre, which for the quarters is
  5.5 m past the port. Pointing at the port gave an undocked ghost, and the check then named the worst ring ("too close
  to Kilopower reactor, needs 30 m (has 21 m)", [handplay entry 7](handplay-1/08-quarters-port-in-kilopower-zone.jpg))
  rather than the missing dock.
- **The fix, which Ivo chose: the ghost only, and the reactor keep-out stays at 30 m.**
  - An undocked room now says "must dock to a port: bring it to a green port mark and it snaps on" before any ring
    problem.
  - Snapping reaches 6 m, measured to the port or to the room's centre, whichever is nearer.
  - While a room is being placed, every port that would take it (turned as it is) has a green mark on the ground
    (`Placement.FreeDocks`). The marks are recounted only when the layout, the kind or the turn changes, so 1000
    colonists cost nothing per frame. If no port takes it: "no port is free for it turned this way: R turns it".
- The pinned ghost in the screenshot doesn't snap, because pinned ghosts never do. **Snapping by pointing, and placing
  the quarters on the first try from the start, are not checked in play.**

## Still to do

1. The mouse-only run from `play.bat` at 1x to sol 15 with 0 deaths, including one night saved with the bump lever.
2. Open the confirm on the Kilopower and on a solar tile in game, and read its words with the forecast back.
3. Measure frame time with `play-1000.bat` (F3) and the Power tab open, against the 5 ms limit.
