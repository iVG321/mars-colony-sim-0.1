# Stock levels and the plant card (2026-12-27)

Ivo: "decide how much overstock you want from each building", then "make it colony wide so you don't have to run around clicking things. Also per item", then "a proper UI for
each building with a proper glyph art ... big rubber buttons ... old school led strips".

- **One level an item for the whole colony** (`spine.json store_targets keep`, `KeepOrder` in the plan). It replaces `fill_to_kg`; there is no second system. While the player has
  set none it follows the head count. Under 90% of it (`make_first call_below`) one person is sent to make more, even while others build, with at most one maker for every four
  people. Life support, repairs, Build first, named people and worker numbers go before it. At the level the plant stops.
- **What sites lack is made on top**, and so is what a short product needs of it. What the shops make for the shelf never takes the steel a site waits for (`Stocks.cs KeptBack`).
- Levels for four people (Claude's numbers): parts 60 kg, steel 150, spares 200, polymer 40, bricks 200, patch kits 2. Steel began at 60: in 42 sols the smelter then stood still
  with the parts rack full, and the colony had 62 kg of steel where main had 145. Regolith, ice, water, slag and oxygen have no level: raw, or life support.
- **Make this first** (`MakeFirstOrder`): before what sites wait for, and the rest of its plant stands back while it is short and has what it takes.
- **Save format 38.** A 37 save opens with every level on auto (`Save.cs OldestFormat`). Ivo's sol 26 colony over 12 sols: 14.5 kg of parts a sol, 12 before.
- **The card** (`Advice/DeckStock.cs`, `View/Console/ItemBoard.cs`, sizes in `console.json items`): a tile for every recipe, or for everything that comes out where there is only one
  (the smelter: steel, oxygen, slag). Homes, gyms and labs keep their old card. It took the place of "In a day"; power moved to the condition column.
- **Pictures**: Ivo's three sheets are in `tools/items`, `cut.py` cuts them into `game/art/items`. `resources.json picture` names an item's. So far they show on the plant card only,
  not in the top bar, on sites or in the Earth shop. Twelve of the 33 are for things the game does not have yet.
- **HALE-9 and a shop at rest**: the stores never fill past the level now, so everything bigger than the level (tall turbine, 300 kg of parts) dropped off his list and the colony stood
  still from about sol 180, with a flat battery in the second storm. He now counts what a resting shop could make within `goal_reach_sols` (`DeckUpgrade.cs CountsKg`,
  `hale.json resting_pace_share`). A site placed that way takes the rest as it is made.
  The tech map's leads look further ahead (`hints.json lead_reach_sols`): the bermed vault's bricks are 90 sols from one press, and waiting at the level gets them no nearer.
