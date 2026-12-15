# Mars Colony Sim 0.1

A Mars colony sim that scales to 1000+ colonists. A clean rebuild of the old game's core.

**Read [ARCHITECTURE.md](ARCHITECTURE.md) first.** It is the constitution: every change follows it.

## Layout

- `src/` one C# project per layer (Data, Laws, Plan, Snapshot, Solver, Sim, Forecast, Advice, Host, Runner).
- `game/` the Godot 4.7.2 Mono project (the View). Textures, shaders and build thumbnails in `game/art/`.
- `data/` new data: `spine.json` and the building format (`data/FORMAT.md`).
- `art/` concept art and the scripts that made it.
- `reference/` the old game's data and model code, as a read-only quarry.
- `docs/background/` why the rebuild: the rot audit and the parts inventory.

## Build

```
dotnet build MarsColony.sln
```

## Play

Double-click `play.bat` (it builds the view, imports on the first run, and starts Godot 4.7.2 Mono from its WinGet folder).
`play-tight.bat` is the tight-power start (3 panels, a 3 kWe Kilopower, three stand-in loads), and `play-1000.bat` is 1000 colonists on copied sites, to check the tick budget.

The screen is the mission control console from the old game: a top strip of real amounts with their forecast clocks, and a metal
console along the bottom (minimap, HALE-9's line, the selection card or the Colony / Needs you / Goals tabs, the hotkey grid).
Every word on it comes from Advice (`src/Advice/Deck.cs`), every number from a snapshot.

- Speed: the keycaps top left, or Space (pause) and 1-4 (1x, 3x, 6x, 10x). 1x is one 60 s tick per real second.
- Camera: WASD pan, Q/E turn, wheel zoom, right-drag tilt, middle-drag pan, Tab next preset; click or drag the minimap to look there. Roofs come off when you zoom in close; R pins them on or off.
- Click a building or a colonist: the console shows its why line, what it takes in and gives out, its band and parts. Levers: PgUp / PgDn band up / down (one band, Plan order), X switch off / on, M the full why card. Esc clears it.
- Nothing selected: C Colony (power, air, stores, crew), N Needs you (most urgent first; a click goes to the building; each row lights its number in the strip), G Goals (an empty slot until goals exist).
- Overlays: P power (what each building makes or draws), O air (each room's O2 and CO2). B Build is a disabled slot for now. F1 lists every key.
- F3 shows the measured costs (on by default with `--crew`): the sim thread's ms/tick, the view's fps and the console's refresh.

Switches go after the .bat, or after `--` on a Godot command line: `--tight`, `--crew N`, `--skip-to SOL`, `--speed 0-4`,
`--order bump:ID:+1,off:ID` (+1 = one band up, as Band up), `--select ID|crew:N`, `--cam base|wide|top|colony|block`, `--roofs on|off`, `--overlay power|air`, `--tab colony|needs|goals`, `--more`, `--perf on|off`, `--shot FILE` (saves a screenshot after `--frames N` frames, then quits).

## Run headless

```
dotnet run -c Release --project src/Runner -- --sols 100              # the 4-crew start: reports at 03:00 every 10 sols, forecast + why lines
dotnet run -c Release --project src/Runner -- --crew 1000 --bench 3000  # tick budget: 1000 colonists, ms/tick
dotnet run -c Release --project src/Runner -- --crew 1000 --sols 2 --every 1 --horizon 2
```

The run exits non-zero on a death; a broken ledger or a negative stock throws.

## Roadmap

**Milestone 1:** 4 crew, power, air and water only. Solver, forecast and why card, visible in Godot with the real models. It must be boringly correct and better to play than the old 4-crew start. The old game stays playable until then.
