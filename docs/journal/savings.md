# What Mission Support is for (12-22)

HALE-9 sold the gym and the wash station on the tight start, and the money was then missing for the next crew's home. Nobody died, but four people landed
without bunks round sol 460 and 20 bad days followed. It gave no early warning, and it never offered a second water recycler.

## Why
- **Six rules, no list.** Air, power, homes, leads, food and "money to spend" each looked at the account in their own way. Comfort only looked at the first of
  them, the flare shelter at none, and food had no way to save at all.
- **The bunks were hidden by a vault that could never be finished.** The hints put a bermed vault down at sol 181. It takes 150 kg of polymer, and the tight start has no polymer
  plant. HALE-9 counted the site's 24 bunks as good as built, so from then on nobody was short of a bunk and nothing was saved. This was the bigger half of it:
  main went on to spend on buffer gas and food pallets at sol 300.
- **Water.** Four people send about 27 kg a sol to the dirty tank with a wash station, 15 without. The base's recycler cleans 84, so it is full at about 12 people,
  and nothing compared the two. The tight start could not buy a second one anywhere either.

## What changed
| Item | What it does now |
|---|---|
| One list | `Advice/DeckSaving.cs`: everything the colony has to buy, with its price and the sol it is due, in the order of `hints.json save_order`: air, water, power, food, bunks, shelter, leads, steel, comfort, spare |
| One question | `MayBuy`: a hint offers a drop only if all that stands above it can still be paid for by its sol, from what is left plus what Earth pays for certain (stay-alive goals, and the goals for crew already on their way) |
| No waiting | A storm on its way, spares for a repair and patch kits still ask nobody |
| Bunks | Every crew ship on its way counts, however far off. A home counts only once everything it is made of is here. 150 sols ahead there is a row: "The 4 crew of sol 400 have no bunks", with what is saved so far |
| Dead-end sites | A lead built from Mars materials that nothing here makes is no longer offered |
| Food | The protein plant is saved for from the start. While there is time, algae tanks and pallets are not bought out of its money |
| Water recycler | The check that weighs the air machines against the crew here and coming (60 sols ahead) now weighs the recyclers too. One that only the showers need counts as comfort, one the drinking water needs does not |
| Depot | One water recycler, 22 MS (1.8 times the catalogue's 12), one more with the sol-250 ship. My pick, a lever |

A new need is a word in `save_order` and a line in `SavingFor`, not a seventh rule.

## Results
Hint bot, sol 480, against main ea27a82. Nobody died in any of them.

| | Tight, main | Tight, here | Normal, main | Normal, here |
|---|---|---|---|---|
| Home for the sol-400 crew bought | never | sol 250 | sol 250 | the vault stands in time |
| Protein plant bought | sol 268 | sol 251 | sol 251 | sol 250 |
| Wash station bought | sol 129 | sol 154 | sol 5 | sol 28 |
| Second recycler | never | bought sol 271 | never offered | built from the pad, sol 60 |
| Bad days | 20 | 0 | 0 | 0 |
| Mood at sol 480 | .47 | .84 | .81 | .90 |
| Dirty water waiting (washing stops at 200 kg) | 198 kg at sol 420 | 5 kg at 480 | 204 kg at 480 | 6 kg at 480 |

1000 crew: working out HALE-9's rows takes 0.7 ms, as on main; the tick is untouched. `--check-build` and `--check-saves` pass, save format stays 23.

## Left
- The normal start washes about 23 sols later: the greenhouse and the first storm's battery go first. `save_order` and `comfort_keep_ms` are the levers.
- The tight start has no way to finish a vault before the next window, so HALE-9 says nothing of one there.
