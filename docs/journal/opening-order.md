# The opening order (26 December 2026)

Ivo played the first sols, then pinned the order: check-ups, clean panels, oxygen unit, buffer gas plant, wind turbine,
second battery, digger, lab, workshop, survey for ice, ice drill and melter, smelter. The grow module and the crew
quarters after that stand as they were till he has played there. A plain skeleton: no story in it yet.

**HALE-9 follows the colony** (`data/steps.json`, `src/Advice/DeckSteps.cs`)
- He ticks off what stands, in whatever order. A step with two later ones done was passed over: it goes to the end, and
  check-ups and cleaning are dropped.
- He asks for nothing new while everybody has a job (`HandsFull`): at a machine, in the rover, sent somewhere, or wanted at a site.
- While a step only waits for material, he moves on and says what waits ("The smelter waits: 296 of 1,500 kg").
- `after`: a step that waits for another one (the melter for the ice).

**First jobs.** Three check-ups, one person each: kept as `check:KIND` beside the tech map's marks, so the save format is the same.
The panels start at 65% (`panel_dust`), and the crew leave that dust alone for a sol, till the player sends somebody
(`clean_first_order_sols`).

**The first ice** (`ice_hunt` in the scenario, `deposits.near_*` in `data/world.json`). Three circles 110 to 240 m out, one or two real.
The rover's radar says which. A core pulled on foot proves it, and a patch a drill can stand on appears. Old saves keep the patch
they had: a colony remembers whether it hunts (`_iceHunt`), and the old patch stays in the scenario file because the land is drawn round it.

**Tutorial cards** (`data/lessons.json`): `stands:KIND` tells one when the first of a building stands, in the same order.

**A bug this found.** Somebody sent to a building with nothing to do there never came back, and wore themselves out. They come back now.

**The lab.** The soil test (`E-1`, the tech tree's first box) is the step right after the lab. While the smelter waits for dirt or goes up,
Earth's buildings and the grow module wait too: their builders came off the digger.

**Ivo's pace, and the bots** (`src/Runner/PlayerBot.cs`). His save has the smelter standing on sol 5.4, and he likes that pace. The old hint bot
pressed four times a sol and never touched the crew, so its digger stood empty and its smelter came on sol 7 to 8. The keen one (`--follow-hints`) now looks
every hour for the first 15 sols, marks the next step's site "Build first" and seats one person at the machine whose heap the next step waits for:
smelter sol 4.4 to 5.0. The beginner (`--beginner`, in the gate too) does none of that and sometimes presses the wrong thing: sol 8.1.
The battery's low in the first storm: 28% keen, 22% beginner (one run each).

**Cards at that pace.** The building cards come in the order of the steps. `rises:KIND` tells one while a building goes up: the smelter's long wait has its own.

**From his first new colony** (26 December, evening). `Deck.ErrandDoing` is the one place that says what somebody sent out is doing; the crew list and the
person's card both read it, and somebody on the player's order counts as at work. A site shows one share of its whole job (`WorkSnap.Done`), levelling included.

## Ice spots you can pick (26 December 2026)

Ivo: "Would be nice if it is its own selectable object and a clear path forward, for example a 'take sample' button on its card." And, after sending one person by right click: "nothing happens? Where do i click". It had worked, an hour later, without a word.

- Ids: `ice:K` a find (its deposit), `ice:hN` an orbital hint. A picked hint turns into its find when the radar finds it. Picked last: a person, a rover, a building there wins. A second click on the same ground picks nothing.
- One rule for HALE-9's button and the card: `CoreNo` (why nobody can go for a core now) and `SurveyVehicle`. The card is `Deck.Ice`, its key `Deck.NextOnIce`.
- A core counts anywhere in the circle orbit drew round the ice, not only within 60 m of its middle.
- Click scripts: the step `picked` prints what is picked, its card and the ids there are.

## The first ice core goes to the lab (26 December 2026)

Ivo: "i think they will want to take it straight to the lab in case space worms or something". And: "once the science lab got built its asking me for another sample which we just did".

- `Sim/IceCore.cs`: whoever pulled the core carries it in and sits down with it. The old experiment `E-10` is the check. Until it is done the find stays a radar find, so no patch and no drill.
- Only the first one. Ice proven in an older save stays proven, and such a colony is never asked for soil from outside either.
- `Advice/DeckCore.cs` `CoreAt` is the one source of its words: the ice's card, HALE-9's step, the news.
- The order of the opening holds: the smelter's step (`after_core`) and Earth's buildings wait while the lab looks, so the drill comes first. Keen bot: core sol 2.0, clean 2.9, drill 3.0, smelter stands 4.5.
- Ivo on placing the smelter with too little dirt: allowed, but the key looked refused. `Deck.ComesLater` says what is still being made here; the key, the build menu and the step read it. HALE-9 offers it early only once every step before it is placed.
