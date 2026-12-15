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

- Speed: the buttons, or Space (pause) and 1-4 (1x, 3x, 6x, 10x). 1x is one 60 s tick per real second.
- Camera: WASD pan, Q/E turn, wheel zoom, right-drag tilt, middle-drag pan. Roofs come off when you zoom in close; R pins them on or off.
- Click a building or a colonist for its why card. On a building: Band up / Band down (one band, Plan order) and Switch off/on. Esc closes the card.
- The bottom left shows the sim thread's ms/tick and ms per frame, the view's fps, and the forecast's cost.

Switches go after the .bat, or after `--` on a Godot command line: `--tight`, `--crew N`, `--skip-to SOL`, `--speed 0-4`,
`--order bump:ID:+1,off:ID` (+1 = one band up, as Band up), `--select ID|crew:N`, `--cam base|wide|top|colony|block`, `--roofs on|off`, `--shot FILE` (saves a screenshot after `--frames N` frames, then quits).

## Run headless

```
dotnet run -c Release --project src/Runner -- --sols 100              # the 4-crew start: reports at 03:00 every 10 sols, forecast + why lines
dotnet run -c Release --project src/Runner -- --crew 1000 --bench 3000  # tick budget: 1000 colonists, ms/tick
dotnet run -c Release --project src/Runner -- --crew 1000 --sols 2 --every 1 --horizon 2
```

The run exits non-zero on a death; a broken ledger or a negative stock throws.

## Roadmap

**Milestone 1:** 4 crew, power, air and water only. Solver, forecast and why card, visible in Godot with the real models. It must be boringly correct and better to play than the old 4-crew start. The old game stays playable until then.
