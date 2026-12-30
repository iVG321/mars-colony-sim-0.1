# The 20-sol skeleton (30 December)

A rough, throwaway version of the plan, to play from landing until the first dust storm has passed. Never merged. Old saves do not load: start a new game (normal start).

## What to look at first
1. **Sol 1, HALE-9's list (N): "Decide what comes first".** Industry, people or the lab. It changes the order of his steps. You can place anything else whatever you pick.
2. **Place the digger and the smelter, then watch the ground between them.** Somebody loads an orange cart and pushes it over. Click the smelter: TRAYS on its card fill and empty ("Dirt in front 185 of 600 kg").
3. **Click a person.** "Hours outside 5.3 of 6". The *Push on* key keeps them out longer. Look at them the next day.
4. **Build the wash station and the crew quarters**, and see 6 hours become 8, then 10.
5. **The storm** (sol 12.5 to 18). Everything that makes things rests, to save the battery. That is five quiet sols: is that right, or dull?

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
| Industry | 2.1 | 3.2 | 5.1 | 5.2 | 7.0 | 10.4 | 11.4 | not by 21 |
| People | 3.2 | 5.4 | 5.3 | 3.1 | 4.0 | 11.1 | 13.0 | not by 21 |
| Lab | 2.2 | 3.1 | 6.3 | 4.1 | 5.2 | 10.3 | 18.4 | 18.1 |
| Paper plan | | | 6 to 8 | | | 10 to 15 | 11 to 14 | |

- **The smelter is earlier than on paper** because its kit lies on the pad and four people get it up quickly.
- **Lab first gets its workshop only after the storm.** The smelter starts a sol later, so the 100 kg of steel is not ready when the storm stops the furnace. That is a real price for that choice, or too hard: your call.
- **Power is what sets the pace, not carrying.** The smelter wants 6.75 kW and rests whenever the battery is below 66%. It makes about 20 kg of steel on a good sol.
- The bot is not a good player. It never presses *Push on*.

## Rough or missing
- The cart is made of boxes. The trays are only numbers on the card; nothing lies in front of the machines.
- Slag is cleared last. If you keep building without a pause, a jam can stand for sols.
- During the storm people have little to do.
- The card shows "Waiting: regolith" in one spot and "dirt" in another.
- HALE-9 still warns about far-off things (CO2 for 12 people, spares by sol 118) in between.
- The workshop, plastic and storm shelter have hardly been played; plastic and the shelter usually come after sol 20.
- Only the normal start was tried. The gate to sol 300 was not run, and nothing past sol 21 was looked at.

## My guesses (nobody to ask)
**Things I added to your plan**
- Six more solar kits on the landing pad (10, was 4). With 4, the workshop came at sol 12 in one way and sol 18 to 19 in the other two.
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
- A full load of steel is 25 kg, not 300, or nothing would move for weeks. Running dry, a machine takes less than a full load.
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
- *Push on* tried: 12 hours outside instead of about 8, and four slower people the next day.
- Builds and starts. Saves load back the same and run on the same (checked to sol 18).
- Looked at in the running game: a cart being pushed, trays part full, the waiting lines, the three-way choice.
- Jams: with a tiny slag tray the furnace stops at once. In that test it stood for two sols, because people kept building (clearing comes last). In normal play slag is carried off in time.
