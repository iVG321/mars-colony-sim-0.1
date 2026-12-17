# Hand-play 1: report

I played two runs of the normal 4-crew start using only the mouse and the screenshots. Run 1 ended with every
colonist dead on sol 2. Run 2 reached sol 6 at dawn, still alive but hitting its power limit. I stopped there because
Ivo needed the desktop. The full log, 35 entries, is in [handplay-1.md](handplay-1.md).

## Top 10 gaps, ranked by how much they block play

| # | Gap | Screenshot | Old-game system or verb that fills it |
|---|---|---|---|
| 1 | **The night power wall, with no lever.** Each room I add brings a heater, and the night load soon outruns the 100 kWh battery. The forecast said "All quiet" when I placed the quarters and the workshop. At the floor, the game cuts homes and food by itself. In run 1 the result was a power cut, a dead airlock and four deaths. | [58](handplay-1/58-sol6-dawn-power-cuts.jpg), [23](handplay-1/23-night-no-way-out.jpg), [26](handplay-1/26-locked-out-airlock-off.jpg) | **Power priorities** (`sim-core/Power/Priorities.cs`, the `set_priority` command: a per-device order the player sets, with the battery charge as one of the entries) and **mothball rooms** (life support first, then mothball an empty room). |
| 2 | **Crew quarters cannot dock from the start layout.** Every base port is inside the Kilopower's 30 m clearance. The only way in is to dock the workshop, take down a solar tile, and then dock to the workshop's port. Nothing points to that route. | [08](handplay-1/08-quarters-port-in-kilopower-zone.jpg), [44](handplay-1/44-quarters-29m-of-30.jpg), [46](handplay-1/46-quarters-fit-via-workshop.jpg) | **Cables** (`game/Main.Cables.cs`): power travels from a reactor placed far away, so the clearance doesn't crowd the habitat. Also free hatches (ceiling-200). |
| 3 | **There is no way to keep a seat manned.** Setting Operate to 1 doesn't send anyone to the digger, and a right-click order covers one turn only. The smelter sat waiting for regolith for hours while Needs you said "Nothing needs you". | [41](handplay-1/41-operate-1-still-building.jpg), [52](handplay-1/52-digger-waits-crew-operate1-hauls.jpg), [48](handplay-1/48-smelter-stalls-nothing-needs-you.jpg) | **Crews panel** (`CrewsPanel`, C key: crews with their own work hours) and the **seat ladder** from fleets-babies, which fills operate seats first. |
| 4 | **Industry is held back by a battery floor you can't see.** The smelter, digger and crucible all wait on "battery under the industry floor". The battery tile doesn't show the floor's value, and nothing says how to change it. By sol 6 the colony had made 0 kg of steel. | [57](handplay-1/57-industry-floor-not-shown.jpg) | **Power priorities** again: in the old game, a device ranked above "battery charge" runs before the battery tops up. |
| 5 | **Taking down the main reactor is one click.** There's no confirm, no cost shown, and no warning that power stops at once. The run-1 deaths started there. | [19](handplay-1/19-take-down-no-confirm.jpg), [15](handplay-1/15-kilopower-take-down.jpg) | I found no old-game equivalent. The fix is a confirm that quotes the forecast ("battery empty in 0.4 sols"). |
| 6 | **You can't learn why the crew died.** The bodies can't be clicked and there's no end screen. The autosave keeps the dead state. | [28](handplay-1/28-all-dead-sol2.jpg), [29](handplay-1/29-bodies-not-clickable.jpg), [31](handplay-1/31-autosave-after-deaths.jpg) | **End screen** (`EndScreen.cs`, M3 Spec 3) and **event log** (`EventLogPanel`). |
| 7 | **Alerts that send you the wrong way.** The CO₂ alert comes from a forecast 115 sols out, but the tile shows only today's reading. A half-built, empty workshop raises a cold alert. A room still warming up after it's built says its heater is "too small for the night". | [33](handplay-1/33-co2-tile-no-why.jpg), [53](handplay-1/53-half-built-workshop-cold-alert.jpg), [55](handplay-1/55-quarters-cold-heat-adds-up-warm.jpg) | **Alert feed + critical watch** (`AlertFeed`, `CriticalWatch`): staged alerts showing time to harm, and only for rooms people use. |
| 8 | **Goals are met silently, and the money buys nothing in reach.** Three goals paid 26 MS by sol 5 with no notice. The next launch is sol 665. | [37](handplay-1/37-goal-met-silently.jpg), [38](handplay-1/38-earth-launch-sol665.jpg) | **HALE-9 announcement** banner (`Announcement.cs`), **first-sols checklist** (`FirstSolsBlock`), and the old cargo schedule (M1 Earth review: cargo on schedule). |
| 9 | **A priority change silently waits for the current job.** After I set Build to "never", Ada's card shows "–" but she keeps building "until it is done", and the "Next:" line contradicts the order. | [51](handplay-1/51-build-never-still-building.jpg), [42](handplay-1/42-order-to-digger-works.jpg) | **Work table** (`WorkTablePanel`, T key): each row shows the colonist's explained last choice next to their priorities. |
| 10 | **Missing builds for the problems the game names.** "No radiator to shed its heat" has no radiator to build. A second battery has no kit until the first ship lands. The grow module's O₂ is vented because nothing connects it. | [36](handplay-1/36-airlock-no-radiator.jpg), [16](handplay-1/16-grow-module-o2-vented.jpg) | **Radiator kit** (opus-play-6) and **device tiers** (battery packs and kit targets). |

## Fixed on this branch (one commit each, labels and clipping only)

- `ef4d729` A saved window as big as the screen opens maximised.
- `a5dbce0` The New game hint shows 08:00, taken from `laws.json` start_hour.
- `3a8fdee` The clock and save slots turn over the sol at local midnight.
- `379165c` A site coming down says "taken down", not "built".
- `1dc690a` The power overlay shows "0.00 kW", not "-0.00 kW".
- `ea71893` Needs-you rows that fit in one column use the full width.
- `7c2e438` An overflowing console column wraps into an empty neighbour. This is partial: once the MET column fills, Goals hides "+4 more" again.
- `f3aa87d` A kit waiting on Mars material shows the material line.
- `6b9d221` The pause menu sol matches the top strip.
- `32031d3` A long build-card badge drops one font size before it is cut. Seen working.
- `5790984` The "Needs you · N" tab count stays current while something is selected.

Every fix builds (`game/MarsColony.View.csproj`, 0 errors). I saw each one in-game except `6b9d221` and `5790984`,
which went in while the game was running and need a restart to see. I didn't run the Core suite: no
sim code changed except `src/Advice` wording.

Not fixed, because it needs a layout change: the workshop card's state column cuts plant names, so two rows read
"Spares lat…" (entry 35). Also not fixed: power-overlay labels stack around the base (entry 28).
