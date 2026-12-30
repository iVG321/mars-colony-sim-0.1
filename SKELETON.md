# The 20-sol skeleton (30 December)

A rough, throwaway version of the plan, to play from landing until the first dust storm has passed. Never merged. Saves from before the skeleton do not load. Saves from the first skeleton (6407e61) do. For the four solar kits and the right order of steps, start a new game (normal start).

## What to look at first
1. **Sol 1, HALE-9's list (N): "Decide what comes first".** Industry, people or the lab. It changes the order of his steps. You can place anything else whatever you pick.
2. **Place the digger and the smelter, then watch the ground between them.** Somebody loads an orange cart and pushes it over. Click the smelter: TRAYS on its card fill and empty ("Dirt in front 185 of 600 kg").
3. **Click a person.** "Hours outside 5.3 of 6". The *Push on* key keeps them out longer. Look at them the next day.
4. **Build the wash station and the crew quarters**, and see 6 hours become 8, then 10.
5. **The storm** (sol 12.5 to 18). Everything that makes things rests, to save the battery. That is five quiet sols: is that right, or dull?

## Changed in the second pass
- **Slag goes out before it jams.** With the tray 90% full, the next person looking for work takes a load away, ahead of the building sites. Nobody is called off a job for it, so a busy crew still gets a jam, for hours and not for sols. The slag tray holds 600 kg (was 900).
- **Four solar kits again (was 10).** See "Power" below.
- **Lab first** keeps one person at the bench all day, and offers the crew quarters only after the smelter.
- **Loads:** nobody walks for less than 70% of a load. Only when water is nearly out is ice fetched by the armful.
- **HALE-9** offers a free lab bench straight away, and no longer sends you to "Martian soil", which leads nowhere useful now.
- **Plain reasons:** "waiting for tomorrow (nobody has hours left outside)", "They had their 6 hours outside today", "Only 12 kg so far, a load is 18 kg". The day after a push he says "Everybody pays for yesterday" as a quiet line. Before, it was a TROUBLE card about sleep that hid the next step.
- The lab's card says Running while somebody works there. It said Idle.

## Power: why I had needed 10 kits
HALE-9 offered the oxygen unit around sol 7. It takes 62 kWh a sol, against about 95 for the smelter, and the smelter and the hab already give four people their oxygen. The ten kits paid for it without saying so. The unit is now offered after the workshop, and four kits are enough. Power is tight, as it should be: the smelter gets 80 to 145 kWh a sol before the storm, and wants 166.

## What works
- **Carrying.** Dirt, slag, steel, ice, beams, bricks, plastic and glass are carried. A machine uses only what lies in its own tray. A cart holds 300 kg. A loaded person is slower on fresh ground than on a worn path.
- **Who carries what** is decided in one place: ice when water is short, then building sites, then feeding machines, then clearing away.
- **Jams.** A machine with a full output tray stops and says so. Switch: `"jams"` in `data/carry.json`.
- **Machines run themselves** at full speed. The workshop and the lab still need a person.
- **The chain:** digger, smelter (1.5 t of dirt in its base), workshop (100 kg of your own steel, and Martian steel researched).
- **Hours outside:** 8 on the landing sols, then 6, 8 or 10. They come in by themselves. Pushed people are slower and grumpier the next day.
- **Research:** Martian steel 20 h, Safe water 18 h, Something green 22 h, Plastic 28 h, Storms and flares 24 h. One person at the bench. Setting up the lab takes 20 hours of work.
- **Why it waits** is on the card and in HALE-9's list: "Regolith smelter: waits for dirt. 1800 kg lies ready, nobody has brought it."

## What the bot got (sol each thing stood)
Nobody died, no stock went below zero and the books balanced in all three, to sol 21.

| Began with | digger | lab | smelter | wash | quarters | ice drill + melter | workshop | grow module |
|---|---|---|---|---|---|---|---|---|
| Industry | 2.0 | 3.1 | 5.1 | 5.1 | 7.0 | 10.0 | 11.1 | 18.3 |
| People | 3.2 | 6.0 | 6.0 | 3.0 | 4.0 | 11.1 | 12.3 | 19.4 |
| Lab | 2.2 | 3.0 | 5.0 | 4.1 | 6.4 | 8.3 | 12.4 | 10.3 |
| Paper plan | | | 6 to 8 | | | 10 to 15 | 11 to 14 | |

- **The smelter is earlier than on paper** because its kit lies on the pad and four people get it up quickly.
- **Each way is best at something.** Industry: the workshop. People: shower on sol 3, real beds on sol 4. Lab: ice and water on sol 8, the grow module on sol 10, a plastic plant on sol 15. Its workshop came on sol 12.4, earlier than the 14 you aimed at. In other runs of nearly the same build it was 13.2 and 14.2: it depends on whether the last 25 kg of steel is made before the storm.
- **Power sets the pace, not carrying.** The smelter wants 6.75 kW and rests whenever the battery is below 66%. It makes 12 to 20 kg of steel on a sol before the storm.
- The bot is not a good player. It never presses *Push on*.

## Rough or missing
- The cart is made of boxes. The trays are only numbers on the card; nothing lies in front of the machines.
- On sol 2 people have used up their 6 hours by noon. HALE-9 says so and offers *Push everybody on*. With no lab yet there is nothing to do inside.
- About one trip outside in twelve is shorter than 45 minutes: a job begun just before lunch, or the walk to the next building to eat. None come from the hours limit.
- The battery goes down to 33% in the storm. The crew quarters' own systems can cut out for a while there; the bot lost nobody.
- During the storm people have little to do.
- The card shows "Waiting: regolith" in one spot and "dirt" in another.
- HALE-9 still warns about far-off things (CO2 for 12 people, spares by sol 118) in between.
- The workshop, plastic and storm shelter have hardly been played; plastic and the shelter usually come after sol 20.
- Only the normal start was tried. The gate to sol 300 was not run, and nothing past sol 21 was looked at.

## My guesses (nobody to ask)
**Things I added to your plan**
- The oxygen unit comes after the workshop in HALE-9's order. You can place it earlier; it costs steel.
- **An empty machine gets its first load before the building sites.** Strictly in your order, the new smelter stood empty for three sols because there was always a site to build. Switch: `"empty_first"`.
- The robotics kits are off the pad, since the machines need nobody now.
- The ice core no longer has to go through the lab.

**Hours**
- The hab's own bunks are landing bunks. Only the crew quarters count as an own bed; people move there by themselves once it is warm.
- Only time in a suit counts, not riding in a rover. The count starts again when they get up.
- *Push on* gives up to 4 hours more. Each hour too many costs 8% speed and some mood the next day, 5 hours at most.
- Without a push, people finish the job in their hands first and can run over by an hour or two. That costs nothing up to 2.5 hours.
- An order you give a person yourself also goes past the hours. A load already on the cart is brought first.

**Carrying**
- A full load of steel is 25 kg, not 300, or nothing would move for weeks. A machine about to run dry takes 70% of a load.
- A digger with a full dirt tray is resting, not an alarm. A smelter stops when either its steel or its slag tray is full.
- Slag with nowhere to go is tipped at the digger.

**Research**
- The old boxes sit behind Martian steel and are otherwise as they were.

All numbers are in `data/carry.json`, `data/tech.json` and `data/steps.json`.

## Architecture shortcuts (do not copy)
- Trays are a second record beside the solver's stores. The shared stock stays the books; a tray only limits what a machine may use, outside the solver's own rules.
- Carts move shares between trays without the solver knowing.
- `self_run` in `data/carry.json` overrides the seats in the building data.
- The choice of industry, people or lab is kept as a standing order in the plan.
- The code names dirt, ice and slag, and the hab's name, directly.
- All of this applies to every start, not only the normal one.

## Checks
- Played like a newcomer: only HALE-9's buttons, all three ways to sol 5, and industry first from sol 11 into the storm. That was through the text door, which shows the game's own words, with looks at the screen on sols 2, 3, 4 and 13.
- *Push on* tried: 12 hours outside instead of about 8, and four slower people the next day.
- Builds and starts. Saves load back the same and run on the same (checked to sol 14). Three saves made with 6407e61 (sols 3, 9 and 13) load and ran on for six to ten sols with everybody alive.
- Looked at in the running game: a cart being pushed, trays part full, the waiting lines, the three-way choice.
- Jams, with a tiny slag tray (340 kg): one jam of 11 hours in 21 sols. With the real tray the bot never got one.
