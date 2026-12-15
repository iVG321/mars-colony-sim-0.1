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

Open `game/` in Godot 4.7.2 .NET to run the View.

## Run headless

```
dotnet run -c Release --project src/Runner -- --sols 100              # the 4-crew start: reports at 03:00 every 10 sols, forecast + why lines
dotnet run -c Release --project src/Runner -- --crew 1000 --bench 3000  # tick budget: 1000 colonists, ms/tick
dotnet run -c Release --project src/Runner -- --crew 1000 --sols 2 --every 1 --horizon 2
```

The run exits non-zero on a death; a broken ledger or a negative stock throws.

## Roadmap

**Milestone 1:** 4 crew, power, air and water only. Solver, forecast and why card, visible in Godot with the real models. It must be boringly correct and better to play than the old 4-crew start. The old game stays playable until then.
