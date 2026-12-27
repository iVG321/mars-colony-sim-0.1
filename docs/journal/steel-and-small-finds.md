# Steel and small finds (2026-12-27)

Branch `task/steel-and-small-finds`, from main 4f2034f. Save format 37 as before. Pictures: `docs/shots/steel-and-small-finds`.

- **Smelter 1 kg/h** (was 0.4) on 6.75 kW, `min_load` 0.16: the same yield and energy a kilo, and the same least power (1.1 kW). Hint bot, normal start,
  sols 28 to 42: 2.7 -> 5.8 kg of steel a sol. `metal_more_sols` 40 -> 16 (the same steel). New `lead_power_any`: the smelter draws more than
  `lead_power_free_kw` now, and HALE-9 would have waited for a reactor before offering a second one. The steelworks is "four smelters in one".
- **Making before building** (`spine.json make_for_sites`): while a site waits for parts, bricks, polymer or steel and there is no load of it in store, one
  person makes it before anybody starts on other building work. At most one maker for every four people (`crew_each`): with two of four at benches the common room
  took ten sols longer. Life support, repairs, "Build first", named people and worker numbers go before it. `Industry.cs PickMaker`, looked up once a tick at most.
  From Ivo's sol 19 with a second deck placed at sol 30, by sol 45: 6.5 kg of parts before, 40 after. In the plain bot run of sols 28 to 42 **no site waits
  for parts**, so the rule never starts there and parts stay at about 1.1 a sol.
- **Regolith bags last**: work with a `work_as` band under construction's goes behind every other site and behind the plants' seats, unless marked or bumped.
- **Earth shop**: groups as in the Build tab, a key with how many lines are below, sold out lines say "bought, lands sol 27" or "back on sol 120".
- **Build card**: "Lands today 17:36" in place of "No kit here" once one is bought.
- **Capsules**: a card, and open ground for them (view only: the sim's spot, else the nearest free one clear of buildings, heaps, lamps, masts, landers). Words and
  how long it stands: `earth.json depot`.
- **Robot card**: "fine alone until 19:54" (`slow_h` after the last visit), and a night shift key. With a kit it is one person up at night who takes the visits as they
  come due and does other work in between: 80 minutes of visits between 22:00 and 06:00 in six sols, 0 without.
- **Album**: "The first tile we put up"; the colony's seed picks among the sides that score within `angle_slack` of the best, and which line it starts with.

Weak: with few good sides two colonies can still get the same one (two of three first days did). Parts are still slow while nothing waits for them.
