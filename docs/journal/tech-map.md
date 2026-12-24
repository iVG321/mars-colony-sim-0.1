# Tech map (12-21, task/m1-tech-map)

The tech map for 0.1, ported from the old game (`E:\Claudia Local Sandbox\mars-colony-sim`: docs/TECH-MAP.md, scenario_p0 `tech_map`,
devices.json `science_lab`, the experiments table, the RP and Mission Support rules). Rules only, no old code. Everything is data:
`data/tech.json` (nodes, experiments, samples, lab and fog levers), each building header's `unlock` (its node), and the lab's parts in
`data/buildings/research.json`. A new node is data only.

## How it works now
- **Stages** (old): Locked (dark) → Open → From Earth (lit) → Researched → Made on Mars. A node is open when all its parents are lit. It
  is lit when it is open and one of its kinds (or a `lit_by` kind) stands. Researched comes from a lab job. Made on Mars is set when the
  first kind of it built from Mars-made material (`mars_made`: parts, bricks, polymer) stands.
- **Gates**: a kind can be placed, and its kit put on a manifest or bought at the depot, only while its node is open. A kind built from
  Mars-made material also needs the node researched. Earth kits never wait for research (old rule).
- **The lab** (science_lab, 5 x 3 m pressurised room, kit on the 4-crew start's pad): Keep-alive 0.5 kW always; the Bench 1 kW, which
  runs only while a job runs and a colonist sits at its operate seat; the Wet bench (clean water to the dirty tank); the Fume hood (clean
  water to a vent outside). All in the research band, the last band served.
- **One job at a time** (Ivo 10-10): a node's research (bench hours, samples used up at the start) or an experiment (bench hours, clean
  water, points). An experiment's water flows through the wet bench and the hood at its own rate over its bench hours, so the solver
  meters it like any other converter and the mass ledger balances every tick. It pays its points **once, on completion** (Ivo 10-10),
  at `points_to_ms` Mission Support each.
- **Water floor** (Ivo 10-10: "research is a good place to burn the water", never the crew's): an experiment that would leave the clean
  water under max(`floor_sols` × the living crew's drinking, the spine's research reserve floor) is refused at its start. While it runs,
  the spine's research `reserve_floor` keeps the wet bench and hood off the last of the tanks: the job waits ("paused · clean water at
  the research floor"); it never drinks the crew.
- **Samples**: a deposit found on foot brings one in at once (the start's mapped disc does not count). A vehicle's radar find puts one
  aboard, handed in when it docks.
- **Cost**: per-tick work is one pass over the lab converters (one lab: three). The node states are rebuilt only when the layout or
  the research changes. Nothing is per colonist. 1000 crew bench: 0.79 ms/tick on the branch, 0.81 ms/tick on base aeaefc8.
- **View**: K or the LAB chip on HALE-9's line ("LAB · E-1 · 6% · 3.8 h left") opens the map. Click a node for its card (kinds, research,
  the Research button). The experiments list has Start buttons, the running job has Cancel. Locked build menu chips are dim with
  "🔒 needs X lit" / "needs X researched", and a click opens the map on that node. HALE-9's place-hints step down the chain: when the
  kind is locked behind an open node with a kit on the pad, the button places that one ("Place workshop (lights Workshop)"); otherwise
  it opens the map.
- **Dev colonies** (dev_24/50/200/1000crew, dev_food): `"tech": "open"`, every node open and researched. `--check-build` loads its
  scenario with the map open (it checks building, not the gates).

## Where the old repo and the notes disagree (the old repo won)
1. **Fog.** The notes asked for the map "including its fog". The old map has **no node fog**: "the whole map is visible from sol 1
   (Factorio-like)". Locked nodes are drawn dim (text alpha 0.55, dark fill), and only an experiment whose plant is not in the game
   (E-8, sintering plant) is hidden. Ported as is: locked nodes dim, E-8 hidden. The fog is a data lever, `fog.dark_steps_shown`: -1
   (default, the old map) shows every node; 1 turns nodes more than one dark step past the lit frontier into "?" boxes (shot 13).
   **Ivo's call.**
2. **What is open at start.** Hal: T1 base, inflatable, greenhouse and starter industry open at start. Old parents: the greenhouse
   needs Waterworks, Early solar, Atmosphere and Workshop lit; the smelter needs Regolith, Workshop, Waterworks and the Science lab
   lit. Kept the old parents. On the 4-crew start the kits are all on the pad, so it is a short build chain. Open from sol 0: base,
   inflatable, crew quarters, passages, airlock, scrubbers, recycler, ice drill and melter, dig site and soil oven, charging pad,
   battery, cables, water tanks, solar tiles, wind turbine, workshop, science lab, Kilopower (lit by the start's reactor), and the
   atmosphere processor and gas tanks. The chain: workshop (lights Workshop) → regolith digger (lights Regolith) → science lab (lights
   it) → smelter → steel → metal shop (needs Metal shop researched). The greenhouse opens after the atmosphere processor and the
   workshop stand. The hint bot met the smelter goal at sol 5.5. To open the greenhouse at start instead, set `gh`'s parents to
   `["ww", "sol"]`. To open the starter industry, move `smelter`'s header `unlock` to `ws`.
3. **Earned buildings** (Hal's list, matching the old map): vault and buried passage on Steel (mid game, Ivo 12-21); gallery, complex
   and metal shop on Metal shop; farm hall and grow bay on Greenhouses; algae and protein plant on Algae + protein; food works on Food
   works. Vault, gallery, complex, farm hall and food works are built from Mars-made material, so they also need the node researched.
4. **b2 / b3** (the old base upgrades) do not exist in 0.1. Their place in the chain is folded into their parents (b2 → Workshop and
   Waterworks, b3 → Steel).
5. **Atmosphere** is lit by its own kind (`atmosphere_processor`) as well as the O2 unit, O2 plant and polymer plant. Otherwise its
   children's kinds could never be placed and Atmosphere could never light (a deadlock the old map dodged with the base's own intake).
6. **Dig site and soil oven sit on Ice**, not Ice mine T2 (a future node in 0.1), so the water loop is not gated behind steel.
7. **The Mars-built airlock** sits on Land (research 6 h, no samples): the cheapest "research it, then build it from Mars material".

## What was dropped from the old lab (flag)
- The per-node bench power (Steel 3 kW). Every job draws the bench's 1 kW.
- The U-n lab upgrades (the second bench, bonuses), the 2-hour block rule and the latest-hour rule.
- The per-experiment discrete water draw at the start. The water now flows through converters over the run (same totals, metered by
  the solver, mass ledger exact).
- Experiment names: the old table's labels are kept as their ids (E-1 to E-8).

## Changed beside the map (flag)
- **spine.json** `water_clean.reserve_floor.research` 0.25 → 0.1. A quarter of capacity counted the cargo pad's empty 3000 kg lander
  tanks, so the floor sat over a 4-crew start's whole 650 kg and the lab never ran. The food band already keeps 0.1. The lab's start
  check uses the higher of this and floor_sols.
- **A crash on main**: loading a save and placing a building before the first tick (a paused loaded game) threw in
  `VehiclesRelayout` (the vehicle path array is not saved and was still empty). Fixed with a resize there. Found while shooting.
- `Colony.SaveFormat` 16 → 17 (tech state).

## Placeholders added (status in the data)
`samples.start` 0, `lab.floor_sols` 20 (old), every node's `lab_hours` and `samples` (old numbers where the old node existed), the
lab's room and parts (old science_lab module; the wet bench 8 kg/h and hood 6 kg/h are new and sized to the old E-3 and E-7 rates).

## Checks (12-21)
- `dotnet build MarsColony.sln` and the game project: clean.
- `--sols 100` (4-crew start): 0 deaths, ledgers balanced, no negative stock. `--follow-hints --sols 100`: 0 deaths.
- `--check-saves 20 --sols 100`: saves load, the loaded run equals the unsaved one. `--check-build`: all ok.
- Lab, `--lab` six experiments back to back on the 4-crew start: 80 points, clean water 648 → 483 kg, never at the floor, 0 deaths.
- Water floor, a scratch start with 330 kg clean water: E-3 (80 kg) refused at its start (floor 400 kg), E-2 (no water) ran and paid.
  Before the start check took the spine floor, a started E-3 waited at the research floor and the clean water fell only by the crew's
  drinking.
- HALE-9: the lab's power is the research band (cut first). Its water sits under the research reserve floor plus the start check. Its
  heat is its own room with its own heater. The hood vents outside (`vent_lab`, in the mass ledger's vented column), never into the
  cabin. The hardwired cold-room alarm tripped on the new lab's cold start in the game (shots 06-07).
- In game, normal 4-crew start (shots in `E:\Claudia Local Sandbox\tech-map-shots`): 01 the map at sol 0; 02 locked build chips;
  03 placing the lab; 04 the lab standing and lit; 05 E-1 started by its Start button; 06 the HUD lab line; 07 E-1 at 38%;
  07a the digger still locked (its click opened the map on Regolith); 07b E-1 done (6 points, 6 MS), Workshop lit, Regolith open;
  08 the build menu with the digger open (sol 1.6, staged with the runner and loaded); 09-11 the digger placed, built and digging;
  12 Regolith lit, Steel open; 13 the fog lever at 1 (an option, not the default).

## Review fixes before the merge (12-21 evening, Ivo: "Fix first and then merge")
The Penka review said merge, with three catches. Fixed:
1. **Samples were a hidden gate.** Every mid-game node needs samples, a start has none, and nothing said so (a hint bot got 0 in 200
   sols). Now HALE-9 leads there: `hints.json unlock_leads` (greenhouse, bermed vault) is walked in order; while a lead is locked its hint
   steps down the chain (place a dark parent's kit, then **"Research Steel in the lab (12 h, 2 samples)"**, which starts the job), and
   when its node's research wants more samples than are on hand and aboard, **"Steel: 0 of 2 samples · Send scout rover to survey"**.
   That button picks the rover and opens the route tool with a loop round the nearest orbital hint not yet settled (World
   `Scouting.SurveyLoop`, via `ColonyHost.SurveyLoop`; off the sim tick, button press only); the route card shows the cost and Enter
   sends it. Offered only to a radar vehicle at home with 3 h of daylight left (`survey_*` levers). The tech map's head line now says
   where samples come from, and the "not enough samples" words name the rover and T.
2. **Greenhouse behind the atmosphere processor with no hint.** The greenhouse is the first lead: "Greenhouse: needs Atmosphere +
   Workshop lit · Place atmosphere processor (lights Atmosphere)". Once open (`lead_builds`), it buys the depot kit (22 MS) and puts it
   in the hand; while it can't afford the kit, the generic "MS to spend" hint holds off so the account saves for it.
3. **Label-only research.** A node with no Mars-made kind now refuses research (`LabWhy.NoGain`, the Research button greyed with
   "nothing to gain: none of its buildings is made from Mars material yet"), so it never spends samples on a label.
- Also fixed in the view: the Needs-you tab drew a second-column row under a full-width first-column row when a row wrapped to two
  lines (the width was picked before the packing).
- Checks (cloud, Debug): `--follow-hints --sols 100` 0 deaths: atmosphere processor sol 1.25, science lab 1.5, rover sent sol 2, 3
  and 3.25, Steel research started sol 3.5 (2 samples, both from radar finds), done by sol 10; greenhouse kit bought sol 4.25, placed
  sol 6.75. `--sols 100` 0 deaths, `--check-saves 20 --sols 60` ok, `--check-build` ok. 1000 crew: 3.87 ms/tick on this branch vs
  3.89 ms/tick before the fixes on the same (slow cloud) box: unchanged. Shots: 01 the samples hint, 02 the loop on the route card,
  03 the research hint, 04 the map's samples line, 05 a label-only node greyed.
- Not done: no samples hint for colonies without a radar vehicle (foot surveys still bring samples, the map says so). Leads stop at the
  unlock for the vault (mid game, Ivo 12-21); nothing yet leads past Steel to Metal shop (3 samples).

## Made to make sense (12-24, Ivo 12-23: "im confused here", "nothing really prompt me to open this card at all so far after 11 sols. Also researching landing sounds a bit off")
- **Two signals a box.** Its line says how it stands (In the lab, Research first, Not built yet, In use, Researched, Made on Mars, Locked);
  a LAB tag says whether the lab can take it, full, or hollow while rock samples are short. The tag stays while the lab is busy. The legend
  shows only what is on the map, in the boxes' own words (`Deck.LookOf`, `LabTag`, `LegendWord`).
- **The card** leads with what research gives (each building, and what it takes that nothing here makes yet), its bench hours and samples,
  then what is there without it. A locked box says what to build to open it. A paused job says where everybody is and when it goes on.
- **HALE-9's marks** (`src/Advice/DeckTechPicks.cs`): at most two boxes. First what answers a trouble the colony has now (hints.json
  `research_for`, `research_why`; the same troubles as the upgrades), then what his leads (`unlock_leads`) wait for, with `lead_why`.
- **What brings the player here**: a lesson when the first lab stands (lessons.json `lab`, with a button), a calm row "The lab is idle" with
  the research as its button, and "No science lab yet" from `lab_from_sol` on when the nights hold and the kit is here.
- **Nothing to research on the boxes you land with** (Land, Life support, Ice, Power, Waterworks, Early solar, Science lab), nor on Algae +
  protein: all their kinds are kits. The Mars-built airlock moved from Land to Steel. A save whose lab runs a job the map no longer has frees
  the lab on load and says so (`Colony.FreeGoneJob`); save format stays 37.
- `research.name` says what the lab works on ("Taller wind turbines"), `does` what the work is. The experiments have short names from the
  old science-module spec.
- When neither marks research, he marks the first box right under a lead that the lab can take ("on the way to the greenhouse"), so the bench does
  not stand empty: with the 8 kW reactor a sol 11 colony had no trouble left for the lab to answer.
- **Found on the way: the smelter was called outgrown too early.** The metal shop's scrap furnace makes 1.2 kg/h of steel, three times the smelter's
  0.4, but only out of scrap. HALE-9 had the smelter stripped while the steelworks was still a site: no steel, no parts to finish it, no spares, and at
  sol 240 the scrubbers were worn out and 12 people died. `salvage.json` rows now have `from`: only steel made out of regolith counts.
- Not done: no research queue (one job at a time is Ivo's rule of 10-10); the lessons do not show in a loaded game, the idle row does.
