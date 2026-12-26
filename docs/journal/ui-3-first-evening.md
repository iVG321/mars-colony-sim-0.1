# The first evening (branch task/ui-3-first-evening, part 3 of the UI job)

26 Dec 2026, built on task/ui-2-crew. A newbie loved the looks but got lost in "what to build next". Now HALE-9 has one pinned order for a new
colony, the build menu says what is true, and buildings open in tiers. The save format stays as it was. Pictures: `docs/shots/ui-3`.

## How it works

- **The order** is `data/steps.json`: 13 steps, each with its button and one line of why. `src/Advice/DeckSteps.cs` judges them like Earth's goals and puts
  them first, so the card, the lit key of the build menu, the tech map's mark and the hint bot all follow one list. Nothing about it is saved: done is read off
  the colony. It is never a lock: a step that cannot be done now (dark, a storm, the smelter's dirt not dug yet) lets the next one speak. Over after `until_sol` 60.
- **The core sample**: two people walk to the pale icy patch beside the base ("core:PATCH", an ordinary go-here order). Standing there as long as a survey
  takes brings in the first core of that patch: a rock sample. The lab's new experiment `E-10` Ice core test uses one.
- **The first survey** always goes over that patch and on to a hint with real ice under it (`Scouting.SurveyLoop`). Later ones are honest odds again.
- **Tiers** are `data/tech.json` `tiers` and `kind_needs`. A tier opens when the one below stands and has made something, and stays open. What opened is kept
  as `tier:GROUP:N` in the list of nodes made here (`_tMade`), which old saves have already; a standing building of a tier opens it too, so an old save keeps
  what it has. The tech map draws its lines as before, but a kind on a tier no longer waits for them. Research works as before.
- **The build menu** (`BuildMenu.cs`, chips in `Hud.cs`): READY NOW holds what can go up, then the kits on the pad that wait, dimmed, with what for. Later tiers
  fold into one slim key. What stands has a tick and "1 running" ("1 here" while nobody works it). It opens on the group with the step in it.
- **One thing glows**: HALE-9's key goes dark while the menu lights the same thing, and while something is in the player's hand. Trouble stays lit.
- **Lessons** all wait for a moment now (`when`), and only show while the card has nothing to press.
- **A plant with an empty bin** says "Waiting for steel, the regolith smelter makes it" (`Why.Starved`), not "waiting for crew".

## Decided on the way

- There are no 16 dusty panels at the start: 12 stand, 4 wait on the pad. Step 1 is putting those up.
- The landed Kilopower does not open Power 3, nor the landed airlock Habitat 2. Power 2 and Vehicles 2 are open from the start. Industry 3 opens with the
  first bricks or polymer. Habitat 2 opens with crew quarters or a passage, and on sol 25 whatever stands: the first flare comes from sol 30.
- The listed steps do not wait for a reactor (hints.json `lead_power_share`): the workshop came on sol 13 because of it. Short nights still hold them.
- The slag heap is not in the menu before a smelter stands. It keeps 1 m from digger, smelter, steelworks and brick press; from everything else as before.
- The test player (`Spots.cs`) leaves the ports free where the next home could dock: with the new order it had walled in the crew quarters.

## Weak

- The tight start has no ice drill or melter on its pad. Those two steps are passed over. Water 2 and Air 2 open on sol 25 there (see below).
- At night the core step makes room for the ice drill, so the drill may stand before the core is tested. It is an order, not a lock.
- The smelter waits for 1,500 kg of dirt, so the workshop is mostly asked for before it.
- On the tight start HALE-9 has the lab research machine upgrades because a goal asks for one, then offers none while nothing is in trouble (see below).
- "Find the rich ice deposit" still comes back nearly every sol until it is found, as before.

## The tight start's food and upgrades (26 Dec, later that night)

The first 300-sol runs of this branch ended the tight start with 2.8 t of food against 3.6 t on main, and no upgrade fitted. Both sides run again on three seeds:

| Tight start, sol 300 | Food, t | Crew | Goals of 49 | Upgrades fitted | MS spent on buffer gas |
|---|---|---|---|---|---|
| main, seeds 1, 2, 3 | 3.6, 2.7, 2.6 | 16, 12, 12 | 35, 32, 32 | 3, 0, 0 | 60, 60, 60 |
| this branch before | 2.8, 2.6, 3.1 | 16, 16, 16 | 33, 34, 33 | 0, 1, 0 | 126, 126, 104 |
| this branch now | 3.6, 3.6, 3.6 | 16, 16, 16 | 33, 33, 33 | 0, 0, 0 | 82, 82, 82 |

(Seed 1 is the default map.) Normal start, default map: main 36 goals, 3.5 t; before 36, 3.6 t; now 38, 3.5 t. Nobody died in any run.

**Food: two faults of the tiers, both fixed.**
- **The lab fell silent (from sol 5).** HALE-9 named the lab's paid experiments only while he saved for something. On main that was the wash station. Its tier is shut here, so nothing was
  saved for: 59 MS earned by sol 20 against 97, 70 and 64 on main's three seeds, and one food pallet fewer by sol 60 on every seed. Now he offers a one-time experiment with nothing to save for too (`DeckHints.cs`).
- **Two tiers that could not open (from sol 16).** Air 2 waited for an oxygen unit and Water 2 for a melter; the tight start lands neither. Its atmosphere processor stayed in the crate, so buffer
  gas was bought from Earth with the food money, and no second water recycler could be had: 200 kg of dirty water stood at sol 300. Both now open on sol 25 whatever stands (`by_sol`), as
  Habitat 2 did already. 25 is that same number, not a tuned one. The first evening is as it was.

**Upgrades: main's seed 1 was luck, nothing changed.** Its steelworks waited for parts from sol 137 to past 228, and that wait is what made HALE-9 offer a hard drive on sol 151. Main's
seeds 2 and 3 fit none by sol 300. Here the steelworks stands by sols 155 to 170, so nothing is in trouble and he offers none: his rule since the upgrades (docs/journal/upgrades.md).
The two goals seed 1 has more on main are the two for upgrades. Open, for Ivo: may he offer one just because the goal asks and the parts lie spare?

## Recipes

- A save at a sol: the runner's `--follow-hints --sols 6.3 --save-to X.mcsave`, then the game with `--saves DIR --load X`.
- The core button in a script: `deck:core:ice-near`. `deck:tab:build` opens the menu.
