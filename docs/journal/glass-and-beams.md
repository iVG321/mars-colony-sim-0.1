# Glass, beams and panels: the numbers (2026-12-27)

Built, save format 39: see "What was built" at the end. Ivo, 27 December: "we have panels, beams and windows as a requirement for the new habitats. Maybe the colony starts with a small
supply of glass panels so the first 50 sols is not hindered ... the glass chain is probably next after steel to start early." Domes: "a big job for later".
Everything else here is Claude's suggestion. The amounts are levers unless a source is named. Read from `task/steel-and-small-finds` (smelter 1 kg/h).

## In short
- **Building parts go away.** Beams (steel) and panels (steel with a plastic core) take their place, one for one, in every Mars-made building.
- **Glass** starts at a small furnace beside the smelter. It melts **slag**: the smelter has already pulled out most of the iron, and iron is what makes glass black.
- **A home needs beams, panels and glass.** Kits from Earth bring their own windows.
- **120 kg of glass lands with the crew**: the second deck's window (40) and the third deck's two (80). Nothing before the first buried home waits for the furnace.
- **The panels cost no extra plastic.** They hold plastic the homes already asked for loose.
- **What runs short:** plastic at 4 people, a second furnace's worth of steel at 50, bricks from 200 on. Glass never does, until domes.

## Recipes

| Where | In | Out | Power | At work | |
|---|---|---|---|---|---|
| Workshop, beam bench | 2.1 kg/h steel | 2 kg/h beams, 0.1 scrap | 1.5 kW | 1 of its 2 | replaces the parts bench (1 kg/h) |
| Workshop, panel bench | 0.85 steel, 0.15 polymer | 1 kg/h panels | 1 kW | 1 of its 2 | new |
| Metal shop | twice both | twice both | twice both | 4 | its parts line |
| Supply works | eight times both | eight times both | 0.9 of the power a kg | 8 | its parts hall |
| **Glass furnace** (new) | 0.525 kg/h slag | 0.5 kg/h glass, 0.025 vented | 2.5 kW, `min_load` 0.4 | 1 | 40 kg beams, 150 kg bricks, 16 crew-hours, no Earth kit |

- **Beams** 0.75 kWh/kg: hot rolling on Earth takes about 0.6 (2.0 to 2.4 GJ/t for flat products), a small shop a bit more (assumption). 5% goes to scrap.
- **Panels**, 15% polymer: two 0.6 mm steel skins (9.4 kg/m2) on 50 mm of polyethylene foam at 35 kg/m3 (1.75 kg/m2) is 16%. Derived.
- **Glass** 5 kWh/kg: big electric furnaces are quoted at 0.85 to 0.95 kWh/kg (a patent and an EU project), theory about 0.7. A tiny one that also
  anneals thick panes: five times that (assumption).
- **Clear glass from dirt is real, with a catch.** Glass from lunar simulants with the iron pulled out by magnets let through over 80% of light above 450 nm
  (University of Edinburgh work). The limit quoted for clear is under 0.1% iron oxide. Our slag still holds about two fifths of the soil's iron, so the furnace
  has a magnet stage and throws the dark grains back on the heap. That is generous. A faint green tint would be honest. No source here for Mars soil.
- **A window is 40 kg**: a round one 56 cm across, two 25 mm pressure panes as on the ISS Cupola (ESA) and two 10 mm covers. At 56.5 kPa one pane carries about
  9 MPa and holds the cabin alone.

One furnace gives about 6 kg in a 12 h shift, so **a window a week**. One smelter leaves about 11 kg of slag a kilo of steel, almost twenty times what the furnace eats.

## What each building costs (kg)
Regolith, Earth cores, digging and crew-hours stay. "Steel in all" and "polymer in all" count what is inside the panels.

### Homes and rooms
| | Today: parts + polymer | Beams | Panels | Glass | Polymer, direct | Bricks | Steel in all | Polymer in all |
|---|---|---|---|---|---|---|---|---|
| Second deck | 100 + 20 | 60 | 40 | 40 | 8 |  | 94 | 14 |
| Third deck | 560 + 150 | 280 | 280 | 80 | 108 |  | 518 | 150 |
| Bermed vault | 560 + 150 | 560 | 560 | 160 | 66 | 3000 | 1036 | 150 |
| Mined gallery | 2500 + 500 | 2500 | 2500 | 400 | 125 | 3000 | 4625 | 500 |
| Underground complex | 4000 + 700 | 4000 | 4000 | 1200 | 100 | 4000 | 7400 | 700 |
| Mars-built airlock | 600 + 60 | 360 | 240 | 20 | 24 | 1200 | 564 | 60 |
| Suit hall | 1000 + 100 | 600 | 400 | 80 | 40 | 2000 | 940 | 100 |
| Buried passage | 100 + 30 | 50 | 50 |  | 22 | 1200 | 92 | 30 |
| Farm hall | 2500 + 80 | 2000 | 500 | 900 | 5 | 4000 | 2425 | 80 |

- The second deck drops from 20 to 14 kg of polymer, because polymer is what it waits for (below).
- **Buried homes take twice the steel of today** (Ivo, 27 December: picked over today's amounts). The vault's own note puts its barrel at 2.7 t; it was cut to 560 kg when a smelter made 0.4 kg/h.
- **Their glass is light wells** (Ivo, 27 December: picked over no windows underground): a pane at the surface, a mirrored tube with a bend in it, so daylight comes down and radiation does not.
  Vault 4 of 40 kg, gallery 10, complex 30 with the hall's skylight.
- **Farm hall**: 60 m2 of 6 mm panes along its crown. Its glazing was described and never paid for. The greenhouse and the grow bay are Earth kits.
- Kits (quarters, inflatable, gym, common room, wash station, lab) do not change.

### Plants and power
| | Today: parts + polymer | Beams | Panels | Glass | Polymer, direct | Bricks | Steel in all | Polymer in all |
|---|---|---|---|---|---|---|---|---|
| Air plant | 500 + 80 | 400 | 100 |  | 65 | 600 | 485 | 80 |
| Driverless hauler | 500 + 0 | 500 |  |  |  |  | 2000 | 0 |
| Battery hall | 800 + 0 | 800 |  |  |  |  | 800 | 0 |
| Fission plant | 1000 + 0 | 1000 |  |  |  |  | 1000 | 0 |
| Food works | 2500 + 100 | 2000 | 500 |  | 25 | 1500 | 2425 | 100 |
| Buffer gas plant | 1500 + 80 | 1200 | 300 |  | 35 | 2000 | 1455 | 80 |
| Gas works | 600 + 40 | 480 | 120 |  | 22 | 800 | 582 | 40 |
| Water pipeline | 200 + 0 | 200 |  |  |  |  | 500 | 0 |
| Metal shop | 150 + 0 | 150 |  |  |  | 600 | 150 | 0 |
| Oxygen works | 700 + 60 | 560 | 140 |  | 39 | 1500 | 679 | 60 |
| Polymer works | 400 + 20 | 400 |  |  | 20 |  | 400 | 20 |
| Pressurised rover | 900 + 100 | 900 |  |  | 100 |  | 3100 | 100 |
| Radiator field | 1400 + 0 | 1400 |  |  |  |  | 1400 | 0 |
| Reactor radiator panel | 600 + 0 | 600 |  |  |  |  | 600 | 0 |
| Solar array block | 100 + 0 | 100 |  |  |  |  | 100 | 0 |
| Steelworks | 250 + 0 | 250 |  |  |  | 1200 | 250 | 0 |
| Storage yard | 60 + 0 | 60 |  |  |  |  | 60 | 0 |
| Supply works | 1000 + 80 | 800 | 200 |  | 50 | 1500 | 970 | 80 |
| Water works | 1200 + 60 | 960 | 240 |  | 24 | 1500 | 1164 | 60 |
| Wind plant | 470 + 45 | 470 |  |  | 45 |  | 470 | 45 |
| Tall wind turbine | 300 + 0 | 300 |  |  |  |  | 300 | 0 |

### Upgrades
Machine bits take **spare parts** instead: hard drive 45, easy gears 25, loading arm 70, Mars-made robotics 60, manned control 80. Never under the 120 kg kept for repairs.
Frames and boxes take **beams**: furnace hood 20, brine still 30, stacked bunks 30, bright lamps 35, dust film 60, deep beds 80. Skins take **panels**: second liner 20, quick seals 50
(their loose polymer drops by what the panels hold).

## The first 50 sols
Measured on Ivo's own colony from sol 26 (headless, the player placing a press and a polymer plant at sols 26 and 30, one run each):

| | Measured |
|---|---|
| Smelter with a robotics kit | 6 to 13 kg of steel a sol (the hint bot without his kits: about 5) |
| Building parts | 6 to 12 kg a sol |
| Bricks | about 16 a sol |
| **Polymer** | **0.75 a sol**, though the plant could make 2.5: it wants two people and seldom has them |
| Polymer if the plant ran on alone at half speed | 1.2 a sol, but about a quarter less steel: both want the same power |

So the second deck waits for **plastic**. 20 kg at 0.75 a sol is 27 sols; 14 kg is 19. With the plant standing at sol 30, plastic is there at sol 49 instead of 57, and the deck
about 3 sols later: **sol 52**, at the edge of the goal. Its 94 kg of steel takes 7 to 16 sols and is not the wait, *unless a tall turbine (300 kg) stands in the queue first*,
as it does in his save. Deck 2 also stays shut until a wash station, gym, common room, inflatable or shelter stands.

**Fix for the plastic:** let the robotics kit fit the polymer plant too. By the kit's 70% that is up to 1.7 kg a sol, 14 kg in 8 to 10 sols. It follows his automation ladder
(by hand, then a kit), adds no rule, and makes the choice of where the two kits go harder. Computed, not run.

Order at his pace (estimate): smelter sol 5, press about 27, **glass furnace about sol 40**, first own window about a week later. A player who puts the press down early has glass by sol 25.
It opens like the press does: a smelter stands, and steel and bricks were made here.

The first buried home (one smelter, one press, one polymer plant):

| Vault | Needs | Sols, one machine |
|---|---|---|
| Steel | 1,036 kg (today 560) | 80 to 170 |
| Bricks | 3,000 kg | 125 to 190 |
| Polymer | 150 kg | 200 by hand, 90 with a kit |
| Glass | 160 kg | 27 |

Twice the steel is not what holds the vault up; bricks and plastic are.

## At 4, 50, 200 and 1,000 people
What a head costs comes from `start_midgame200.json`: every Mars-made building in it, priced as above, over 200 people. That is 148 kg of beams, 65 of panels, 31 of glass, 324 of
bricks and 15 of polymer. The colony grows by half every launch window (759 sols; assumption). Spares from every building's wear at that size (200 people: 40 kg a sol; 50: 10; 1,000: 200).
Averages: building comes in bursts, so a colony wants two or three times this for a while.

| kg a sol | 50 people | 200 people | 1,000 people |
|---|---|---|---|
| Beams | 5 | 20 | 98 |
| Panels | 2 | 9 | 43 |
| Glass | 1 | 4 | 21 |
| Bricks | 11 | 43 | 213 |
| Polymer | 0.5 | 2 | 10 |
| Spare parts | 10 | 40 | 200 |
| **Steel for all of it** | **18** | **72** | **360** |
| Power, averaged over the sol | 7 kW | 22 kW | 108 kW |

Machines for that, one 12 h shift, full crews:

| Machine (a shift) | 50 | 200 | 1,000 |
|---|---|---|---|
| Steel | 2 smelters (12) or 1 steelworks (48) | 2 steelworks | 8 steelworks |
| Polymer | 1 plant (1.2) | 2 plants, or 1 works (12) | 1 works |
| Glass furnace (6) | 1 | 1 | 4 |
| Brick press (24) | 1 | 2 | **9** |
| Crew at them | about 9 | about 21 | 76 |

At 4 people a "per head" rate means nothing: the table above (first 50 sols) is that case.

What runs short first:
- **4 people: plastic,** then hands.
- **50: steel.** One smelter gives 12, the colony wants 18. This is where the steelworks belongs.
- **200: nothing,** if two steelworks are staffed. Real crews filled two or three of six places (`bigger-plants.md`), so expect to feel steel.
- **1,000: bricks.** There is no big brick works, so it takes nine small presses. Steel is next. Not part of this job.

**Do beams and panels eat the steel?** Partly. At 200 people building takes about 27 kg a sol and repairs 45. With today's home prices building takes 22. The real steel eater is the dome.

## Domes and the flare alarm: on the list, not now
A 20 m dome is about 80 t of glass (Claude's sum, 5 cm thick): 37 years of one small furnace. A dome therefore comes with a big glassworks, at least 5 kg/h
(about one Mars year for one dome, round the clock). Nothing here has to change for it: same glass, same beams.

## What was built
Everything in the tables above, plus:
- **Old colonies open** (formats 37 and 38). `was` / `was_till` in the data give a good or a bench its old name, `before` in a cost its old price: parts in racks, on sites and
  in half-done fittings are beams, kilo for kilo. What a site no longer needs goes back to the stores. The 120 kg of glass is set down on the pad.
- **Stock levels**: beams 60 kg, panels 20, glass 40 for a crew of four, growing with the head count. Sites leave 120 kg of spares for repairs.
- **HALE-9** leads to the glass furnace once the tech map opens it: without one, no vault is ever offered, since nothing makes its glass. He names the missing polymer behind missing panels.
- **The robotics kit fits the polymer plant.**
- **Glass from Earth**: a 40 kg crate, two at the depot of a new colony, one more with each ship.
- **Normal start: 20 solar tiles standing**, four more crated (Ivo, 27 December: "We need at least 10kw of solar then pre-deployed don't we"; eight more is Claude's number).
- **Looks**: the furnace has a model; the vault got four glass domes. The gallery and the complex already had theirs.

Traps:
- The land is drawn round the starting buildings. The eight new tiles carry `joined: 3`, so an older colony's ground stays where it was. Leave that out and the ground moves under a save.
- The depot saves its stock by place in the list. New lines go last.
- An upgrade makes a changed copy of a building's parts: whatever a part gains (`was` this time) has to be copied in `Upgrades.cs`, or saves with that upgrade are refused.

## Sources
Glass: [Edinburgh, glass from lunar simulant](https://www.pure.ed.ac.uk/ws/files/206118332/215._Bromiley.pdf), [Cupola windows, ESA](https://www.esa.int/Science_Exploration/Human_and_Robotic_Exploration/Node-3_Cupola/Cupola),
[electric furnace patent](https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/7027481), [EU electric tank, 0.9 kWh/kg](https://cordis.europa.eu/project/id/IN.-00090-91).
Rolling: [energy of steelmaking, OSTI 769469](https://www.osti.gov/servlets/purl/769469). Read as search summaries, not in full.
