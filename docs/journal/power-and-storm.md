# Battery steps, work in a storm, money up top, an earlier second deck (26 Dec 2026)

Branch task/power-and-storm. Pictures: `docs/shots/power-storm`.

## Battery steps
`spine.json` battery: under 75% the battery gives industry nothing, under 66% research, under 50% food, under 20% homes; life support may empty it. It is a limit on the battery only: sun, wind and reactor power
still reach every band, so machines work by day and rest by night.
- **No blinking.** A resting band starts again 5 points over its step (`resume_over`). A machine that went dark starts from sun or wind only once its whole power is there (`start_share` 1.0; at 0.6 the smelter
  still switched up to 41 times a sol). A field building on a battery of its own keeps the old 20%.
- **The spare O2 tank waits for spare power** (`store_targets` o2_bottled `spare_fill`): from 10 sols of everyone's oxygen in the tanks the O2 units ask in the last band, until it falls under 6. The base's own O2
  generator fills the cabin and is not touched. On Ivo's sol 19 save the unit took 2.5 kW all night to top up 20 sols of oxygen.
- **The comfort heater** makes up what a room is short of 20 C over 15 minutes (`comfort_catch_up_min`), not in one tick. That one minute at 1.3 kW threw a smelter running on the night's wind off, 25 times a night.
- Words: "Resting, battery under 75%", grey and calm. HALE-9 offers "Switch it off" only when the dark reaches homes or life support.

## Work in a storm
The storm held all outside work. Now only trips wait (rovers, far walks); near the base work goes on at 70% pace at the storm's peak (`outside_work_share`). A flare keeps everyone in, as before.

Ivo sent one person out and the others came too: no bug. Played again on main, the ordered person works alone while the hold lasts; when sunlight passed 50% the hold ended for all, and the rest came out by themselves
to wipe panels. It fell together with the order.

## Money
A cell beside steel and spares, off the Goals button. Hover: the next ship, the next goal that pays. Click: the Earth page. It lights for 1.8 s when it changes. At 1280x720 the strip has one tighter look, so every cell stays.

## Second deck
`base_t2`: 100 kg of parts and 20 kg of polymer (was 420 and 120). From Ivo's sol 19 autosave, played with only this in mind, it stands by sol 52 to 53; 200 and 50 would be about sol 65, for one polymer plant makes about
1.4 kg a sol. It still needs the brick press, the polymer plant and one wash station or common room first.

## Before and after (normal start, hint bot, 50 to 60 sols)
| | main | here |
|---|---|---|
| steel at sol 20 / 30 / 40 / 50 (kg) | 29 / 59 / 94 / 110 | 34 / 72 / 102 / 123 |
| lowest battery, mean of the nights | 21% | 45% |
| the four worst machines switch on and off, a sol | 45 | 12 |

Ivo's sol 19 save, 12 sols, nothing touched:
| | main | the steps alone | with the O2 rule |
|---|---|---|---|
| highest battery sol 20 / 21 / 22 / 23 | 48 / 46 / 43 / 52% | 58 / 65 / 65 / 71% | 61 / 74 / 82 / 83% |
| lowest battery, sols 20 to 23 | 27% | 45% | 46% |
| steel made by sol 23 / 30 (kg) | 11 / 60 | 11 / 55 | 17 / 56 |

The steel at sol 300 swings a lot from run to run; do not compare it.

## Known, and left
- The workshop's scrap crucible still starts and stops on every pinch of swarf late in a run (up to 106 times on one sol, battery full). It is not power, and older than this.
- "Rest" is by band, so a new industry building placed at 60% battery works only by day until the battery passes 80%.

## Checks (tools/gate.ps1's steps by hand)
Hint bot to sol 300 on the normal, beginner and tight starts: nobody dead on any. `--check-build` and `--check-saves 20 --sols 60` pass. 1000 colonists, 3 pairs back to back with a game open: 1.34 ms a tick on main,
1.36 here. No frame times taken.
