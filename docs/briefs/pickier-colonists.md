# Brief: pickier colonists

Two jobs, two branches, two reviews. Do part A, stop for review and merge, then do part B.

**Start only when the food and soil job (save format 37) is merged into main.** Branch off the newest main each time.

- Part A, `task/moods-that-bite`, save format 38: Ivo's need curve and mood bands.
- Part B, `task/upgrade-button`, save format 39: stages, the big button, what each stage wants and opens.

Everything under "Ivo" is his own words and is decided. Everything else is Claude's suggestion: numbers are starting guesses that go in `data/`, and if one plays badly, change it and say so.

## Ivo's words (12-23)

- "unlock colonist demands as the base scales up, so upgrading the base tier comes with pickier colonists ... the requirements for metres per squared space will need to go up by some function"
- "all needs affecting an aggregate function from 0 to 100% ... Then we take bands like from 0-25% - unhappy, 25-50% moderate, 50-75% good and 75-100% excellent and we give debuffs for each band. For example 0-25% the colonist efficiency will drop to 50% while he's at work and also he'd be slacking or frequently have a mental break so he will be off work for a day or two (like calling in sick in work)."
- "the individual needs bar should be exponential or at least quadratic. The lower you go the worse it gets faster. So when one needs is very low, it pulls the average a lot lower"
- "base tier capabilities should be higher as tiers and size goes up. For example bigger base would include better facilities and tech"
- "And more volume which will have knock on effects"
- "Yes to a big button but grayed out initially. Once the upgrade is available is should lit up but still be the player decision whether he's ready. Think a little anno style where you choose when to upgrade to next level, but next level brings you more picky colonists so it needs preparation"

## Part A: moods that bite

Today (`src/Sim/People.cs`, `data/people.json`): once an hour `PeopleStep` adds each need's straight-line pull to `mood_neutral`. `SpiritSpeed` turns mood into 60 to 120% speed, but only on building sites and lab benches. `BadDays` gives a sol off after 2 sols under 30%.

1. **Need curve.** Needs are food, water, rest, comfort, company, clean. Each leaves a share `1 - w * (1 - need)^2`. Multiply the shares; that is where the mood heads. Do not average: in an average, one need at 10% barely shows.
   - `w`: 1 for food, water and rest; 0.8 for comfort and clean; 0.7 for company.
   - Check: all six at 60% gives 40%, at 80% gives 81%. Five at 90% and food at 10% gives 18%.
   - Traits scale how much a need takes off, as they scale the pulls now. Keep every share between 0 and 1.
   - Events stay as points on top: storm, grief, goals, fresh food, a workout, calls home, births, rations.
   - The colonist card still says what pulls each person down, and by how much.
2. **Bands**, in data: 0-25 unhappy, 25-50 moderate, 50-75 good, 75-100 excellent. Work speed 50 / 80 / 100 / 115%. Only the 50% is Ivo's number. A band changes only once mood is 3 points past the edge, so nobody flickers. The band is saved per person.
   - These replace the words and lines `low`, `so_so`, `fine`, `happy`. Look at everything that reads them (births, HALE-9, the cards).
   - Tired and unhappy: the slower of the two counts, as now.
3. **Slacking is how the lost speed looks, not a second penalty.** In the lower two bands people now and then stop, lean or chat for the share of the shift they lose. Average output must match the band's speed.
4. **Factories feel it.** `src/Sim/Industry.cs` uses `WorkSpeed` for plants and `SpiritSpeed` only for labs. Plants should use the band speed too.
5. **Life support never slows.** Repairs, patching and the plants that make air and water ignore mood.
6. **Breaks.** Under 25% for 2 sols gives 1 or 2 sols off (the seeded generator picks). Keep the existing limits: at most a quarter of the crew at once, a rest between breaks, nobody mid-errand.

Done when a neglected colony visibly slacks and stays off work, a well-run one sits in good or excellent, and both starts reach sol 300 with nobody dead. If a normal colony spirals, soften the weights first and report it.

## Part B: the big button

The stage is the colony's highest base tier: `base_t1` Outpost, `base_t2` Base, `base_t3` Settlement. Town (a tier 4) is a later job. Base upgrades exist already (`upgrades` in the building header, `src/Advice/DeckUpgrade.cs`, `data/buildings/life_support.json`). The button replaces today's upgrade lever for the base only.

1. **Wants per stage**, in data:

| | Outpost | Base | Settlement |
|---|---|---|---|
| Air volume a head (`roomy_m3`) | 40 m3 | 52 | 68 |
| Washing | wash station | wash block | wash block |
| Company | common room | lounge | lounge |
| Workouts | none needed | gym hall | gym hall |

   - The volume rule is 40 x 1.3 per stage. Count the whole site's living volume per person, not only their own home.
   - A want raises the bar inside an existing need. Example: with only a wash station in the Base stage, clean tops out at 0.6. Missing workouts cap comfort. Never add another need: each one multiplies everybody down.
   - New wants fade in over 30 sols after an upgrade.
2. **Grey button** on the base card, with a checklist: people (12 for Base, 40 for Settlement), 10 sols with the colony's mood in good or better, the building parts and polymer, and the buffer gas for the new air.
   - The player **sets material aside** for the upgrade, and nothing else may take it. In bot runs the steel rack is near empty all the time, so a plain "in store" check might never pass.
   - Once lit it stays lit.
3. **Lit button**: what the next people will expect beside what the colony has now, and where the colony's mood would head once the wants are in. It warns and never blocks. There is no way back down.
4. **What a stage opens.** A node in `data/tech.json` may name a `stage` beside its `parents` (`src/Sim/Tech.cs`, `src/Data/Loader.cs`, `src/Advice/DeckTech.cs`). The lab still does the research.
   - Rooms the next stage wants open one stage early, or nobody could prepare. So wash block, lounge and gym hall are open in the Outpost stage.
   - Nothing buildable today moves behind a stage. Steel, polymer and gas plants never do.
   - No node needs a stage yet. Show it with a small one of your choice only if it adds something to play.
5. **Three rooms**, data only, beside the small ones in `data/buildings/leisure.json`: wash block (8 showers), lounge (16 seats), gym hall (6 spots). Mars-made from parts, bricks and polymer, scaled from the small ones. Reuse and enlarge the existing models.
6. **The base itself gets better.** T2 gets two showers of its own; T3 also gets six common room seats. Sick bay, kitchen and a second lab job come with later jobs.
7. **Volume has a price.** It already does: gas to fill, leaks, heat, steel. Show gas, heat and parts on the button's card before the press.

HALE-9 gets one line per stage, not a stream of warnings. His tone: "They have started using the word 'ensuite'. I have logged it as a symptom."

Done when you can play Outpost to Base with the button going grey, lit, pressed, and people asking for more afterwards, and the unprepared press hurts but does not kill.

Not in these jobs: bigger crew ships, clinic and illness, people going home, own rooms and flats, the fabrication works, tier 4.

## Rules

- Read `SOUL.md`, then `ARCHITECTURE.md`. Layer rules stay as they are. `reference/` is for numbers only.
- Nothing hard-coded: numbers live in `data/` with value, unit, status, source and note.
- It must scale to 1,000 colonists. Mood stays one pass an hour, nothing per tick. Time it with the 1,000-crew bench before and after, HALE-9's advice included.
- **No new tests.** Check by running the game and taking screenshots.
- Saves: bump `SaveFormat` in `src/Sim/Save.cs`, and say in your report that old saves stop loading if they do.
- HALE-9 check: say what the change does to air, water, food, power and warmth.
- Before review: `powershell -File tools/gate.ps1`. Normal start to sol 300, nobody dead. Tight start deaths are reported.
- Write `docs/journal/moods-that-bite.md` and `docs/journal/upgrade-button.md`: what changed, numbers, gaps. Push the branch. Do not merge.
- If the code disagrees with this brief, trust the code and say so in the report.
