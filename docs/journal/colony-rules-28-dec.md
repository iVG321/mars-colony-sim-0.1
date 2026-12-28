# Colony rules, 28 December 2026

Ten rules from Ivo's play (36, 44, 47, 49, 51, 54, 57, 59, 69, 71, 74a). The save format stays 39.

## What changed

- **A new room opens empty (47).** Left over from the last fix: the builder of a new airlock walked in through its own shut hatches. Nobody is inside a room that isn't open now. Frost is white rime in corners and along walls, furniture stays clear.
- **The battery first, under half (51).** `battery.charge_first` in spine.json: under 50% the battery charges before industry and research get power, till it is at 55%. Life support, homes and food go before it. The crew's building tools count as industry, so they wait too.
- **Water for the crew (49).** `keep_per_person_kg`: industry and research leave 100 kg of clean water a person, crops 50. It replaces the shares of the tanks. A plant set to High counts like crops. The card says the number.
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

## The runs

Quick bot to sol 300, against main at 5e84034:

| | main | now |
|---|---|---|
| normal: deaths | 0 | 0 |
| smelter, brick press up | 5.4, 6.5 | 5.4, 6.5 |
| polymer plant, glass furnace up | 40.0, 20.2 | 7.3, 25.4 |
| second deck up | 64.1 | 71.2 |
| lowest battery, first 30 sols | 50% | 64% |
| seed 7: deaths | 0 | 0 |
| tight: deaths | 0 | **12**, CO2, from sol 169 |

The second deck is not late for polymer (all of it there by sol 30). The bot does the longer list first, builds the tall turbine later, and that turbine takes the steel.

## Weak spots

- **The tight start dies of the battery rule.** That base wants 25 kW and makes 10. The battery never gets to half, so industry never runs: no reactor, no spares, and the scrubber breaks. With `charge_first.under` at 0 and all else the same nobody is dead at sol 210 and the 40 kW reactor stands at sol 126. The spares line below was the first way out; it is not enough.
- "Beams first" stays on till the beams are at their level. The lathe no longer waits behind a bench the battery keeps dark, once spares are low.
- 200 people hold less than 100 kg of clean water each in the mid-game tanks (15.5 t): industry and labs there wait for more tanks.
- Cool rooms save little battery: their heaters are barely bigger than what the walls lose at night.
- The polymer works (tier 2, 42%) uses more power a kilo than the small plant now. Its numbers were left alone.

## After: the spares line

While fewer than three repairs' worth of spares are left (120 kg), the shop's spares line gets its power right after life support and the homes, before the battery charges (`low_first` in spine.json, spares). Nothing else in the shop moves up. Under half a battery it runs on what is being made and draws nothing out. The card says why. If the player wants beams first but the battery keeps the beam bench dark, the lathe goes ahead.

It works, but the tight start still dies: the smelter waits for the battery too, so there is no steel to cut spares from. To sol 300, tight start:

| | dead | first |
|---|---|---|
| main | 0 | |
| the battery rule, no spares line | 12 | sol 169 |
| with the spares line | 12 | sol 169 |
| tried only: the shop's scrap crucible goes first too | 12 | sol 206 |
| tried only: crucible and smelter go first too | 12 | sol 244 |

More steel only buys time. What that base lacks is power. The normal start: 0 dead at sol 300. Ivo's slot 2, 30 sols on: 0 dead, spares never under 160 kg, so the rule had nothing to do.
