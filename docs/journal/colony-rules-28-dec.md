# Colony rules, 28 December 2026

Ten rules from Ivo's play (36, 44, 47, 49, 51, 54, 57, 59, 69, 71, 74a). The save format stays 39.

## What changed

- **A new room opens empty (47).** Left over from the last fix: the builder of a new airlock walked in through its own shut hatches. Nobody is inside a room that isn't open now. Frost is white rime in corners and along walls, furniture stays clear.
- **The battery first, under 40% (51).** `battery.charge_first` in spine.json: under 40% the battery charges before industry and research get power, till it is at 45%. Life support, homes and food go before it. A building site's tools count as industry, so they wait too; not at a power source, whose tools go first of all. It was 50% at first: see "Why 40%".
- **Water for the crew (49).** `keep_per_person_kg`: industry leaves 100 kg of clean water a person, crops and research 50 (the farms' fill lights ask in the research band: at 100 the farm halls of the 200-person start stayed dark for good). It replaces the shares of the tanks. A plant set to High counts like crops. The card says the number.
- **Taking a battery down (69).** It stores until the work is done, and "Keep it" calls the work off. Tanks do the same. A generator stops giving power at once. A room is still emptied before the work begins.
- **A named worker helps out (36)** while their machine has nothing to do or no power, and is called back within minutes when it has.
- **Empty rooms cool down (54, 71).** 13 °C at night, 18 °C when the crew get up. Switched off: 5 °C. Neither counts as cold. Not for a room with a night shift, a bed in use, or the first home.
- **Rooms wall to wall (59).** Between two pressurised rooms no gap is asked for. The 3 m before an airlock's outer door stay clear (Claude's choice). A hatch the room in the hand can't use is grey and says why.
- **Polymer at 60% (57).** 0.17 kg/h on 3.7 kW; the source is in the data note. The plant's card says in how many sols the second deck has its polymer, what goes into its panels counted in (`deck_waits_on`, hints.json).
- **50 kg of glass (44)**, and the polymer plant right after the press and the first beams in HALE-9's list.
- **100 kg of spares (74a).** While nobody makes any, HALE-9 says how many sols they last: 72 at the landing. The forecast works it out from how hard every part runs. A warning from 30 sols on. Nothing slows down for it.

![Frost in a cold room](../shots/colony-rules-28-dec/frost-in-a-cold-room.jpg)
![Grey hatches and the reason](../shots/colony-rules-28-dec/grey-hatches.jpg)

## Found on the way

A robotics kit fitted to a machine that stood without power left it marked as dark for good: nobody visited it, and after a day it stopped. On main too, where the tight start made hardly any steel because of it. Mended.

## Why 40%

The mark was half a battery at first. A base short of power never got there. Its homes and kitchens draw the battery down to about a third every night, and a small surplus by day wins back only part of the way to half. So industry and the lab waited every day: no steel, no research, the 40 kW reactor two months late, and then no spares for the CO2 scrubber. On Penka 12 people died of it. In the cloud the same code got through on the usual map with an empty spares shelf, and lost 12 on map 7. Exceptions (spares first, scrap first, smelter first) only bought time, and are out again.

The mark now stands a little over the homes' step (33%), so the day has only a little to win back. Tight start, looked at every 10 sols, one run each, no exceptions:

| charges first under | 40 kW reactor stands by | sols with under one repair's spares |
|---|---|---|
| never | 131 | none |
| 35% | 131 | none |
| 40% | 131 | none |
| 50% | 181 | about 171 to 191 |
| main | 151 | 201 to the end |

(The "never" and 35% runs still had the spares exception; 35% without it ran the same.) Ivo's stuck colony (sol 23, 20% at 08:00): at 16:48 the same day the battery is at 58% (54% at a 35% mark, 63% at 50%, 42% without the rule), next morning at 45%. The smelter makes as much steel as before.

## The runs

Quick bot to sol 300 on the final rules, in the cloud:

| | dead | 40 kW reactor |
|---|---|---|
| normal | 0 | sol 131 |
| normal, map 7 | 0 | sol 131 |
| tight | 0 | sol 126 |
| tight, map 7 | 0 | sol 158 |
| tight, map 3 (before the last water number) | 0 | sol 166 |
| for comparison: half a battery and the spares exception, tight, map 7 | **12** | sol 277 |

Ivo's slot 2 (sol 32), 30 sols on, nobody at the keys: all alive, 8 people after the ship, battery 96 to 100% at dusk.

The opening on the normal start, against main at 5e84034: smelter and brick press as before (5.4, 6.5), polymer plant sol 7.3 (main 40.0), glass furnace 25.4 (20.2), second deck 71.2 (64.1). The second deck is not late for polymer: the bot does the longer list first.

## Weak spots

- 200 people hold less than 100 kg of clean water each in the mid-game tanks (15.5 t): industry there waits for more tanks once its stocks run low. The card now says so: "the tanks fill to 13,950 kg. It needs more tanks."
- Cool rooms save little battery: their heaters are barely bigger than what the walls lose at night.
- The polymer works (tier 2, 42%) uses more power a kilo than the small plant now. Its numbers were left alone.
