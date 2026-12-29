# Mars Colony Sim 0.1

A Mars colony sim that scales to 1000+ colonists. A clean rebuild of the old game's core.

**Read [SOUL.md](SOUL.md) first:** what the game should feel like. Then [ARCHITECTURE.md](ARCHITECTURE.md): the constitution, every change follows it.

## Layout

- `src/` one C# project per layer (Data, Laws, Plan, Snapshot, Solver, Sim, Forecast, Advice, Host, Runner).
- `game/` the Godot 4.7.2 Mono project (the View). Textures, shaders and build thumbnails in `game/art/`.
- `data/` new data: `spine.json` and the building format (`data/FORMAT.md`).
- `art/` concept art and the scripts that made it.
- `reference/` the old game's data and model code, as a read-only quarry.
- `docs/background/` why the rebuild: the rot audit and the parts inventory.

## Economy view

Double-click `economy-view.bat`: it reads `data/` as it is now and opens one offline page (`.economy/economy.html`) for balancing on a diagram
instead of guessing from runs. Its numbers come from the sim's own rate functions (`src/Sim/Rates.cs`: converters, sun, wind, fission, walls,
the crew body), so it cannot drift from the game. The tool is `tools/economy` (a dev tool that only reads; nothing in the game depends on it;
its view settings are in `tools/economy/economy.json`).

Double-click `timeline-view.bat` for the colony timeline (`.economy/timeline.html`): sols 0 to 100 of what gets built, opens and runs, every value changeable on the page.
Nothing changed there is written to `data/`. The build order is `tools/economy/timeline-plan.json`, the quick estimate `tools/economy/timeline.js`. The slower start on the same page (a design try-out, not in the game) has its work, air, power, orders and rough mood in `tools/economy/timeline-slow.json`. Its lab boxes come from the tech map: `node tools/economy/take-map.js <the map's data.js>` puts a new map in.

Double-click `tech-map-view.bat` for the draft of the new tech map (`tools/tech-map/index.html`): a plan to push around, not what the game does today.
Both pages remember your changes in your browser, and save them to a file or load one.

- Crew slider 4 to 1000: the steady-state colony at that size (how many of each building, how busy), solved from the flows: crew needs,
  then the machines that meet them, then what those machines need. The start's buildings and pad kits are free.
- **Get it**: Cheapest (Earth or Mars, whichever costs less all in, Earth's ships capped at the fleet's cargo a window), Mars first,
  or As landed (only the start, the check against the headless runner).
- **Whole tree**: every way to make each thing, tiers side by side, what this colony runs lit; green/red % = a tier up is cheaper/dearer per unit.
- **Price per unit** in MS all in: the kit over a launch window, power, crew time (a colonist's keep per working hour), inputs, spares.
- **O₂ sources**: each plant's kg a sol against the crew's 0.86 kg each. **Problems**: dead ends, piles, vented O₂, crew or Earth over capacity.
- Change a number in `data/` and run it again: purple "was" marks and the Problems tab list what moved.

## Build

```
dotnet build MarsColony.sln
```

## Play

Double-click `play.bat` (it builds the view, imports on the first run, and starts Godot 4.7.2 Mono from its WinGet folder).
It opens on the main menu: **New game** (Normal start or Tight power start), **Continue** (the newest save), **Load**, **Settings**, **Quit**.
`play-200.bat` opens in the middle of the game: 200 people at sol 1345, with work for everybody. `play-tight.bat` starts the tight-power start straight away (3 panels, a 3 kWe Kilopower, three stand-in loads), and `play-1000.bat` is 1000
colonists on copied sites, to check the tick budget.

- **Esc** in a game (with nothing selected) is the pause menu: Resume, Save, Load, Settings, Quit to menu.
- **Saves**: three slots and an autosave once a sol, in the game's user folder (`%APPDATA%\Godot\app_userdata\Mars Colony Sim 0.1\saves`).
  A loaded game starts paused. A save from another save format (one from format 37 opens, with every stock level on auto), or with another building or part layout (kinds, stores, parts), is listed with the reason and cannot be loaded. Changed numbers in `spine.json` or the building files do not stop a load: the save takes the data as it is now.
- **Settings** (kept in `settings.cfg` beside the saves): display (fullscreen as it comes, maximized, window; F11 or Alt + Enter flips it for now), window size, UI scale, auto-slow on warnings
  (a new warning or critical row in Needs you drops 5x and 10x to 1x; on by default), volume (a placeholder: no sounds yet).

The screen is one mission control console in worn metal. The top strip shows real amounts, each display one fixed width; hover one for its forecast. Its last display is the weather: the sky (clear, storm, flare, and how long) and the temperature outside.
Its right corner is HALE-9's: the worst trouble, else the current goal with its pay, else one calm line, with the key that does it; N opens the rest
of his list under it. The bottom strip is one height whatever is open: the map with its overlay keys, then the tabs (Colony, Power, Goals, Earth,
Build, Crew, Log) or the card of what is picked (picture, name, state, two keys, three panels), and right the pad: six things that can be done with what
is picked, and Roofs, Camera and Ice view. In Build, `/` searches all kinds by name or everyday word. Sizes and words: `data/console.json`.
The Crew tab opens on its people, worst off first, with filters and `/` to search: a plate each up to 24, a list past that. Click one to pick them, again to go there.
Ice stands on the map as small tags: a full drop is surveyed, a hollow one with `?` only radar has seen, amber nobody has looked at. Hover one for its outline and a card.
Every word on it comes from Advice (`src/Advice/Deck.cs`), every number from a snapshot.

- Speed: the keycaps top left, or Space (pause) and 1-4 (1x, 2x, 5x, 10x: `speeds` in data/clock.json). 1x is 90 game seconds a real second and the small hours (00:00 to 06:00) run twice as fast on top of the picked speed, eased in and out (a moon and
  "2×" under the time): a sol lasts about 14.4 minutes at 1x. All of it is in `data/clock.json`; an alarm that slows the game holds the faster night off.
- **Tech map** (K, or the LAB chip at the right of the tabs, which shows the lab's job and its time left): the nodes of `data/tech.json`, lit
  (amber, from Earth), open (teal), researched (green), dark (dim); click a node for its buildings, its research and the Research button;
  the experiments with Start. Build menu chips the map still holds back are dim with "needs X lit" / "needs X researched"; a click opens
  the map on that node. The science lab runs one job at a time; experiments burn clean water (never under the floor) and pay points, as
  Mission Support, when they finish. The dev colonies start with every node open.
- Camera: WASD pan, Q/E turn, wheel zoom, right-drag tilt, middle-drag pan, Tab next preset; click or drag the minimap to look there. Close up, the roof of the building in the middle of the screen goes by itself (`by_itself` in data/inside.json); R goes round auto, on (they all stay) and off (all open).
- Click a building or a colonist: the console shows its why line, what it takes in and gives out, its band and parts. Levers: PgUp / PgDn band up / down (one band, Plan order), X switch off / on, M the full why card. Esc clears it. Taking down or switching off a power source (a generator part or a power store) asks first, quoting the forecast without it.
- **The crew**: each colonist lives a day: bed from 22:00 to 06:00, three meals at the home's table (06:30, 12:00, 18:30, each one a few
  minutes off the others), colony work between (build, haul kit, run a plant, repair, dig), and when there is none they rest or move
  about the room, now and then a chore outside. They walk at a game pace (crew.json `walk_speed_m_s`, a lever): a walk across the base
  takes seconds at 1x. A colonist's card says what they do, why ("Ordered by you: build Grow module", "Colony work: Grow module needs its
  kit carried", "Off duty: no colony work"), their needs, what is next (the open site, the next meal, bed) and their work levels.
  A building's or site's card lists who works there and who is on the way, by name.
- **Commands**: drag a box round colonists to pick several. With crew picked, right click a building, a site or the cargo pad: "do this now"
  (build the site, carry a load for it, run the plant, fix the part, tend it, or just go there), one job, then back to their own day; the
  solver still decides what the job gets. I: go inside and rest. F: the camera follows them. J: the Jobs tab, every colonist's level for
  build, haul, operate, repair and dig (1 first, 2 normal, 3 last, – never; click steps, right click steps back, a column's head steps the
  whole column).
- Nothing selected: C Colony (power, air, stores, crew), N HALE-9's list on his card (most urgent first; a click goes to the building, or to the people it is about one after another; each row lights its number in the strip; "Battery at the homes floor 02:10: cuts ..." before a floor is hit), Power (the bands top first, each with its battery floor from spine.json, the forecast's first hit of it and whom it cuts, the buildings drawing in it; a click opens the building's card for Band up / down), G Goals (what Earth pays for, each goal's progress, the Mission Support account), L Earth (the next launch's manifest and the fleet).
- Overlays: P power (what each building makes or draws), O air (each room's temperature, O2 and CO2). F1 lists every key.
- **Vehicles** (`data/vehicles.json`): the scout rover starts on its charging pad. Click it: its card shows battery, driver and reach.
  T draws a survey route (click or drag points out from the base; the card shows distance, hours, battery left and back by dark, the
  planned path drawn green or red; Enter sends, Backspace takes a point off, Esc cancels). A colonist who does drive work walks out and
  takes the seat. Its ground radar maps a strip either side of its tracks: finds show as "?" with how sure it is until surveyed on foot.
  Right click with it picked: drive there and wait. H: come home. F: follow. Tracks stay as faint ruts.
- **Ice outpost** (journal `docs/journal/outpost.md`): a buried glacier lies 0.5 to 1.7 km out. Once it is found and the lab has researched the well
  (tech map, Heated ice well), place an ice well on it and ordinary panels, a battery or a small reactor within 25 m of it. It is too far to walk: a driver
  takes it all out on the haul rover, and then fetches the water, about 100 kg a sol. Without power its pool freezes after two sols and melts again
  when power is back. Wheels and boots wear the way into a track, then a road, which is faster. The driverless hauler (Mars steel, after the metal shop) follows it day and
  night. Quick look: `play.bat --scenario dev_outpost`. Headless:
  `dotnet run -c Release --project src/Runner -- --scenario data/scenarios/dev_outpost.json --sols 40 --outpost`.
- **The line to Earth** (journal `docs/journal/comms.md`): gigabytes a sol. The base's roof dish sends little, a comms mast much more, a laser link
  the most but not through dust. Lab results pay once they are home, calls home lift moods, a good dish hears of flares hours earlier, and with
  no line no order reaches Earth. The Sun silences it for two weeks every 26 months.
- **Power card** (journal `docs/journal/power-card.md`): what went wrong or what tonight brings, who makes and who wants power, and what helps,
  with buttons. HALE-9 offers to close an empty home and says when to open it for a ship.
- **Power ladder** (journal `docs/journal/power-ladder.md`): the starter Kilopower (8 kW), the tall wind turbine (300 kg of parts cut from
  Mars steel, about 3 kW at night), the 40 kW surface reactor (researched here, bought from the depot or a launch) and the fission plant
  (a core from Earth, Mars-made piping; 63 kW for each Mars-made radiator panel by it, 500 kW with eight).
- **Heat and wear**: every pressurised room has its own temperature (walls lose heat to the day-night outside air; machines, crew and the
  heater bring it in; a radiator sheds it). Heat to the life support floor (12 °C) is life support, to 20 °C is homes: on a short night the
  homes band is cut first. Machines wear with run hours; a worn part posts a repair, a colonist fetches spares from the pad and fixes it.
  No spares: it keeps wearing and breaks, and the forecast says when. Panels dust up and get cleaned. The strip shows the coldest room and
  the spares; a room's card has a HEAT column, a building's card its parts' condition and sols to break.
- **Build**: B opens the Build tab (kinds by group, with how many kits are on the pad). Pick one: its ghost follows the mouse on a 0.5 m grid, green where it fits, red with the reason ("too close to T1 base, needs 60 m"); R turns it, a click places a site, Shift+click keeps placing, right-click or Esc stops. Docking kinds (rooms, the airlock) snap to a port within 6 m of the port or of the spot; while a room is being placed every free port that would take it has a green mark, and an undocked room says "must dock" before any ring. Crew carry the crates from the cargo pad, then work the site; it rises as it is built. Select a site: its why line says what it waits on; Cancel site returns the kit. Select a finished building: Dismantle (Delete) shows two ways, keep its kit or strip it for steel and spares, with what comes back. Rooms are emptied first; the base and airlocks stay.
- **Slopes** (journal `docs/journal/slopes.md`): flat ground ends about 40 m round the base. While you place something the ground shows contour
  lines, amber where it slopes and red where nothing can stand. The ghost stands at the level it will get, shows what is dug off (amber) and
  filled in (blue), and says what that costs in crew-hours; too steep is refused with the reason. The crew stake the ground out, clear its
  rocks and level it, before the kit is there if need be. Rooms that dock share one floor, so a row of them running into a hill gets dear fast.
- **Industry**: dirt in, spares out. The pad carries the Earth cores of the chain. Regolith digger (dirt to its heap) → regolith smelter
  (steel, slag to its heap, O2 to its own tank, vented; its lining is 1.5 t of the digger's regolith) → workshop (docks to the base: spares,
  beams and panels from steel, worn parts back to steel at 60%). The glass furnace melts slag into glass for windows; 120 kg of glass lands with the crew. The brick press works the slag heap down into bricks; a slag heap is all
  bricks. The polymer plant makes polymer from the cabin's CO2 and clean water (never under the CO2 target, never under a quarter of the
  water). The metal shop takes its Earth core plus beams and bricks. Each plant needs a colonist at its seat; its why line says what it
  waits on ("off: slag heap full", "waiting: crew", "waiting: steel (steel rack empty)"). The strip's INDUSTRY cell shows the steel being
  made; the spares cell says when spares run out at this rate, or "never out" while the chain keeps up.
  The steelworks is the next step: four smelters' steel with six at work, on 20 kW, so it waits for the 40 kW reactor. It takes no Earth kit:
  parts, bricks and regolith. Its conveyor tips surplus slag, so slag stops nothing any more. The buffer gas plant does
  the same for air: ten gas works, twelve at work, on whatever power is spare (journal `docs/journal/bigger-plants.md`).
- **Earth** (`data/earth.json`): Earth is the clock. Goals (build a smelter, make 25 kg of steel, everyone alive at sol 100...) pay
  Mission Support (MS) once each, into an account on the cargo pad: a store like any other, with its own ledger. A launch window sends a
  split fleet: the founding one lands at sols 52, 120, 250 and 400 with crew, spares, food, water and kits; the next window launches about
  780 sols later. Before each launch, spend MS in the Earth tab (L): click a catalogue line to add it, right click to take it off (the MS
  comes back). Cargo lands as crates on the cargo pad; kits are hauled like the start crates. Seats are new colonists: they step down the
  lander's stair and walk in. Seats and landings take one check: free built bunks, then a copy of the colony with them landed that
  runs ahead (150 sols for seats, 30 for a landing) without running out of food, water or air and with nobody dying; otherwise the line
  says why ("seat held: food runs out sol 110 with 14 crew"). Cargo always lands on schedule. Crew with no room wait in orbit on the ship's
  supplies (60 sols, shown in Needs you and on its card); while they wait Earth launches nothing. When the supplies run out they land
  anyway, crowded: the forecast shows that ahead as a critical row ("First ship lands crowded sol 112, CO2 over the danger line sol 121").
  Bad air is a slope: past the hypoxia line or the CO2 danger line the crew's O2 need drains, faster the further past. Crew quarters
  (4 bunks, with their own scrubber and O2 generator) are the room the colony builds for them.
- **Homes** (`data/buildings/homes.json`, journal `docs/journal/habitats.md`): each colonist has a bunk in one home, sleeps and eats
  there. Tier 1 on the surface (the base, crew quarters, the 6-bunk inflatable from Earth), then Mars-made and buried: the bermed vault
  (24 bunks under 2.5 m of soil), the mined gallery (64, 6 m down) and the underground complex (160, 10 m down), each bunk cheaper than
  the tier below. Digging is crew time (`dig_m3`) and its spoil goes to the regolith heap. Soil cuts the cosmic ray dose (232 mSv a year
  on the surface, 40 under 2.5 m, 3 deeper) and its walls see the ground's steady year-mean, not the night air. Passages are 5 m tubes,
  on the surface or buried. With roofs off, a buried home shows its deck, bunks and galley inside a band of soil. Its card shows the bunks
  taken, its cover and dose. A colonist's card shows their home and dose so far. Shots: `docs/shots/m1-habitats`.
  `dotnet run -c Release --project src/Runner -- --scenario data/scenarios/dev_200crew.json --sols 60` runs 200 crew in the ladder.
- F3 shows the measured costs (on by default with `--crew`): the sim thread's ms/tick, the view's fps and the console's refresh.

Switches go after the .bat, or after `--` on a Godot command line. Any of `--play`, `--tight`, `--crew N`, `--skip-to SOL` or `--load SLOT`
(autosave, slot1-3) skips the menu, and so does `--shot` alone. `--screen start|new|load|settings|pause|pause-save|pause-load|pause-settings`
opens a menu screen (for shots), `--saves DIR` uses another save folder and settings file (test runs leave the real ones alone),
`--ui-scale X`, `--press "New game;Normal start;wait:60;esc;Save;Slot 1"` clicks menu buttons by their first words (a click script); in a game
it also takes `lclick:` / `rclick:` / `hover:` on `crew:N`, `building:ID` (a trailing `*` matches the start of an id) or a ground point `X,Y`,
`box:TARGET|TARGET` (a left drag), `wheel:N` (N wheel notches, + in), `key:B`, `deck:ID` (a console button by its id, such as `place:grow_module`), `look:TARGET[,DIST]`, `shot:NAME` (a screenshot into `--shots DIR`,
the run goes on) and `quit`. In a game: `--speed 0-4`,
`--order bump:ID:+1,off:ID` (+1 = one band up, as Band up), `--select ID|crew:N`, `--cam base|wide|top|colony|block`, `--roofs auto|on|off`, `--overlay power|air`, `--tab colony|needs|power|goals|earth`, `--manifest ITEM,COUNT;...` (bought after `--skip-to`), `--trouble storm|flare|puncture[,SOLS];...` (one on its way, after `--skip-to` or `--load`; with no SOLS a puncture comes at once, a flare or a storm after its warning), `--select ship:N` (a lander), `--more`, `--perf on|off`, `--tab build`, `--place KIND,X,Y[,ROT];...` (sites placed at the start), `--ghost KIND,X,Y[,ROT]` (a pinned ghost), `--look X,Y[,DIST]`, `--thumb KIND` (the model alone, for card pictures in `game/art/thumbs`), `--shot FILE` (saves a screenshot after `--frames N` frames, then quits).

## Run headless

```
dotnet run -c Release --project src/Runner -- --sols 100              # the 4-crew start: reports at 03:00 every 10 sols, forecast, heat, wear + why lines
dotnet run -c Release --project src/Runner -- --scenario data/scenarios/start_tight.json --sols 60 --hour 8   # tight start: the cold dawn and its why line
dotnet run -c Release --project src/Runner -- --crew 1000 --bench 3000  # tick budget: 1000 colonists, ms/tick
dotnet run -c Release --project src/Runner -- --crew 1000 --sols 2 --every 1 --horizon 2
dotnet run -c Release --project src/Runner -- --sols 3 --trace-sites --place grow_module,16,6 --place solar_tile,-7.5,-12   # sites from the pad, hour by hour
dotnet run -c Release --project src/Runner -- --build-run --sols 10 --place grow_module,16,6 --place workshop,8,0 --place regolith_digger,30,-25 --place smelter,22,-30   # when each site stands, waits at the pad, how full each plant's seat was by day (reads only the snapshot: the same file runs on main for a before/after)
dotnet run -c Release --project src/Runner -- --check-build   # placement refusals, sites built, cancel and take-down give the kit back
dotnet run -c Release --project src/Runner -- --sols 8 --every 1 --place-auto science_lab --lab 1.5,exp:E-1 --lab 3,node:steel   # the tech map: a lab job at a sol (node:ID researches, exp:ID runs an experiment, "1," cancels); the report's tech: line
dotnet run -c Release --project src/Runner -- --sols 345 --play --place-at 251,crew_quarters --off 265,surface_reactor   # a site placed at a sol; a building (id or kind) switched off at a sol: a reactor lost
dotnet run -c Release --project src/Runner -- --sols 60 --every 4 --manifest 40,seat,2 --manifest 40,food_pallet,1   # Earth: ships, goals, the manifest and Earth's word on its seats
```

The run exits non-zero on a death; a broken ledger or a negative stock throws.

```
dotnet run -c Release --project src/Runner -- --check-saves 20 --sols 100   # save at sol 20, load, run both to 100: equal state, ledgers, bad files refused
dotnet run -c Release --project src/Runner -- --check-solver 100000   # the solver's rules on random problems; other ones with --seed 5000000, one again with its own seed and 1
dotnet run -c Release --project src/Runner -- --play --sols 100    # the quick bot takes HALE-9's advice; at the end what it saw that no player should see. Fails on a death or a save that loads back different
dotnet run -c Release --project src/Runner -- --wild 7 --sols 40   # the quick bot presses anything, anywhere (7 is its seed): only a crash, a broken ledger or a bad save fails
dotnet run -c Release --project src/Runner -- --save-bench --crew 1000       # save file size, ms on the sim thread, write and load ms
```

A model that plays by hand, sent after one system at a time: `tools/player/README.md`.

Beside each save the game keeps how fast the colony was played, `slot2.pace.json`: per sol the real minutes and game hours at pause and at each speed (`src/Host/PaceLog.cs`). It is not part of the save.

Saves are generic (ARCHITECTURE.md section 5, `src/Sim/Save.cs`): every field of the colony is written by name unless it is `[NotSaved]`
(numbers from data, per-tick scratch), with the Plan (bumps, switches, waiting and standing orders) beside it. A new state field needs no
save code. Change `Colony.SaveFormat` when the layout or the meaning of a saved field changes.

## Roadmap

**Milestone 1:** 4 crew, power, air and water only. Solver, forecast and why card, visible in Godot with the real models. It must be boringly correct and better to play than the old 4-crew start. The old game stays playable until then.
