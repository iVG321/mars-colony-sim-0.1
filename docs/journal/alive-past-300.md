# Alive past sol 300 (12-21)

The fix list from the sol 300 playthrough (`playtests/2026-12-21-sol300/report.md` in the project files): what killed, stranded or misled a
player before sol 300. Rule for the job: look at how the old game solved it first, move it over if it has it.

| Item | From | What it does now |
|---|---|---|
| Doom row | new: the old game had no colony forecast | `Advice/DeckDoom.cs`. "N deaths by sol X: not enough power", the chain behind it, a button that answers it. Never left out; warning inside 60 sols, critical inside 10 (`hints.json doom_*`). The forecast counts nights the battery cannot carry and keeps the cause of death |
| Homes and power on offer | new | One `HomeOffer` and one `PowerOffer`: they look at the kit on hand, the drop in the air, the depot, the next ship. A home that would sink the nights waits for power, unless people have nowhere to go. Every kind that feeds the power net is found from data |
| Shut-down homes | old "Shut down room" | Off and empty: no heat, no bunks, no repairs. People move to free bunks. HALE-9 offers it when the nights run short and the other buildings can carry everyone's air |
| Warmth false alarm | new | Only a room somebody sleeps or stands in can alarm |
| New quarters read as an alarm | new (Ivo's own game, 12-21) | A finished home on its way to warm says "built and warming up, ready for crew in about 10 h" in green, on its card and label only. If it does not get the power it is a notice that says so. The coldest-room number leaves empty homes out; a lived-in cold room stays critical |
| Bump on homes | new | Offered only where it moves something, the greyed button says why |
| Rest | old `needs.sleep`, `schedule.need_net` | `Sim/Rest.cs`. Tired at 30%: to bed whatever the hour. Under 60% rest they work slower, down to 60% speed. Not moved: morale and tired mistakes |
| Freezing at work | new | Warmth under 60% in a freezing room with a warmer home: they leave for bed |
| Polymer | old `polymer_plant`, `polymer_works` | The plant at its old 0.1 kg/h on Mars air (it shared the scrubbers' CO2 and got 5% of a day). The works: ten plants in one, 31 kW |
| Vault | old `habitat_vault` steel per bunk | 560 kg of parts (was 2,500). HALE-9 leads to it once half its materials lie ready |
| Spares before parts | old "machines the spares first" | `spine.json parts.waits_for`: under 120 kg of spares the steel goes to the lathe |
| Rover pads | new: the old pads already belonged to one vehicle | Two pads at the start. A pad whose rover is out is not free. A stuck rover tries again at first light |
| Samples | old `samples_per_survey_stop`, `samples_per_dig_trip` | One per orbital hint scanned, ice or not, one per load of dug ground. The message says how far the next hint is; scanned rings go grey |
| Tight start | new | Real industry kits for the three stand-in loads, crew quarters, three wind turbines, two spares, the battery out of the vault's way |
| "86954408264700 sols" | new | A clock past 2,000 sols is not shown |

## Why everyone hit 0% rest
Beds are on the homes band, cut at 20% of the battery. A bunk without power counted as a night awake, so every short night took rest off
everybody and it took 75% of the bed's power just to break even. Now a dark bunk is a night on the floor: rest climbs to 55% at most.

## Tried and dropped
The smelter and the brick press at their old full rates (2.5 and 5 times these): they drain the battery to the industry floor by dusk and the
night then cuts the homes. They want the bigger reactors first.

## HALE-9
- The first version of "shut down crew quarters" ran the air out: the vault makes no O2, it lives off bottled O2 and the quarters'
  generators. It now asks whether the rest can make the O2 and scrub the CO2 of everyone here and of every ship under 125 sols out. When
  the air machines are too small for the heads, the doom row names that, not power.
- Polymer plant: Mars CO2 in, so it no longer takes cabin CO2. Its O2 stays in its own tank, vented over 90%. Water floor for industry unchanged.

## Saves
Format 18. Format 17 saves do not load: the polymer works is one more kit kind, and every kit kind is a store on the cargo pad.

