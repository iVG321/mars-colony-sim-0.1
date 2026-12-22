# People (12-22)

Needs, moods, traits, a wash station, a gym, bad days, children; and the hull puncture fixes. Numbers in `data/people.json` (each says which
old number it came from), `data/buildings/leisure.json`, `data/events.json`. Code: `src/Sim/People.cs`, `Leisure.cs`, `Births.cs`, `Hull.cs`,
`src/Advice/DeckPeople.cs`.

## See each one quickly
Click anyone: the MOOD column on their card. The colony's mood is in the Colony tab (C) and the tip of CREW in the top strip.

| | From `people-wt`: `play.bat --saves "..\people-demo-saves" --load` ... |
|---|---|
| Somebody in the gym | `gym --select crew:8` |
| Somebody washing, content crew | `wash --select crew:6` |
| Fed up, with a bad day coming | `unhappy --select crew:24` |
| A bad day | `unhappy --select crew:28` |
| A child | `child --select crew:24` |
| A hole during a flare | `hole-in-a-flare`, then pick someone and right click the far crew quarters |

The saves are made by the runner. `unhappy` is staged (two crew ships landing on 24 bunks), and so is `child` (a short pregnancy). In your own game: HALE-9 offers the
wash station around sol 5.

![Happy](people/happy.jpg)
![Unhappy, with reasons](people/unhappy.jpg)
![In the gym](people/gym.jpg)
![In the wash station](people/wash-station.jpg)
![A bad day](people/bad-day.jpg)
![A child with a parent](people/child.jpg)
![Your order in a flare, with its warning](people/patch-in-a-flare.jpg)

## What it does
- **Holes.** A patched room fills from the O2 and buffer gas tanks first, then from the rooms next door, never taking them under 17.5 kPa O2, over about
  5 hours. The row says what it costs the rest. In a flare nobody goes out to a room that is shut and empty; yours to overrule, with the dose
  in the warning. The refill is now a demand the solver serves, and "shut" is kept once. No rule change was needed.
- **Moods.** Company, comfort and cleanness beside food, water and rest. A mood follows over about 5 sols. It changes how fast people build and
  research (60% to 120%). Tired and low do not add up: the slower counts. Repairs and life support never slow.
- **Traits.** One or two each from the seed. All eight old ones are in, and each changes a number on the card.
- **Wash station and gym.** People walk there after a meal or off duty. A wash is 2.7 kg of clean water to the dirty tank and back through the
  recycler; an hour's workout burns O2 and food and gives off CO2, water and heat. Both give way when water is short or the air is stale.
- **Bad days.** Two sols fed up, then a sol off work, then they go back a little better. The card and HALE-9 say it is coming. Life support repairs
  and your orders still come first.
- **Children.** Only while the crew are content, a bunk is spare (crew ships on the way have theirs kept) and a forecast with one more mouth
  runs out of nothing. HALE-9 knows 259 sols ahead. A child lives with a parent, eats, drinks and breathes, and works from 200 sols on.

**No medbay.** Nothing in 0.1 today can be treated: no injuries, and no flare in the table is strong enough to make anyone sick.

## Where the numbers come from
**From the old game:** need pulls, storm fever, grief, traits, the bad day, the wash water standard, exercise's burn rates, the building
sizes, and the births block. **Most mood numbers were placeholders there and still are.** Pregnancy length and conception chance have real sources.

**New here, all guesses:** a mood settles in 5 sols (8 before); cleanness (the old game had only a water ration); a mood's effect on speed;
grief adding up over several deaths; prices of the two kits (5 and 7 MS on a ship, 9 and 13 at the depot); a bunk held 60 sols for a baby.

## HALE-9's check
| | Pressure, O2 | CO2 | Temperature | Water | How you find out |
|---|---|---|---|---|---|
| Refill | the rest of the base down to 17.5 kPa O2 at worst | room by room as before | - | - | the hole's row, from the start of the refill |
| Moods, bad days | - | - | - | - | card, Colony tab, a blue row; never red |
| Wash station | 27 m3 more to fill | - | the showers' heat, its own radiator | 2.7 kg a wash; stops under 5 sols of water or with the dirty tank half full | its card says why it is empty |
| Gym (24 people) | about 1.1 kg more O2 a sol | about 1.5 kg more; stops over 0.8 kPa | 0.48 kW a head | sweat, back through the recycler | its card |
| A child | as one more adult, from birth | same | same | same | "expecting" row, the forecast, and a row if there is no bunk 60 sols before |

## Runs
`tools/gate.ps1` passes (both starts, sol 300, nobody dead). To sol 400 with the hint player:

| Start | Deaths | Bad days | Children | Mood at sol 0, 100, 200, 300, 400 |
|---|---|---|---|---|
| Normal | 0 | 0 | 0 | .53 .86 .90 .87 .86 |
| Normal, seed 2 | 0 | 0 | 0 | .53 .72 .90 .86 .85 |
| Normal, seed 3 | 0 | 0 | 0 | .53 .81 .89 .87 .85 |
| Tight | 0 | 0 | 0 | .53 .59 .85 .83 .81 |

The lowest colony mood after the first weeks was .58 to .76, around sols 100-120, in a dust storm. Bad days came only in staged or neglected colonies: 8 bunkless
people had 8 between them in 14 sols. `--bench 3000` on dev_1000crew: 0.160-0.162 ms a tick before, 0.156-0.160 after.

Births were seen only with shortened numbers (a 4 day pregnancy, an 8 sol childhood): born, housed, grown up, at work, ledgers balanced, saves fine.

## Still rough
- A well-run colony is content all the time. Storms, crowding and deaths move it, little else does.
- Nobody had a child in the sol 400 runs. The bunks were full about half the time, and with 8 to 16 people the chance is roughly one pregnancy in 100 sols.
  Then it takes 259 sols. If you want children sooner, `trying_share` and `gestation_days` are the two numbers.
- A big hole still takes the room out for long when the tanks run dry: 66 hours in the worst run.
- A child eats as much as an adult, and in an evacuation walks outside in a suit like one. Somebody expecting works as before.
- HALE-9 offers a gym for loneliness; it helps only when two go at once.
