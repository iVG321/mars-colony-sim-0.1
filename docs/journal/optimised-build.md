# The optimised build and the birth-check freeze (12-23)

From `task/findings-23-dec`, findings 4 and 5. Branch `task/optimised-build`, from main 95c8e24.

## Step 1: the game runs optimised code

`Directory.Build.props` sets `Optimize` for every project. The game is still a Debug build, because Godot runs nothing else from a project
folder; only the compiler's optimisation is on. For a debugger: `dotnet build game\MarsColony.View.csproj -p:Optimize=false`.

Measured headless on the game's own DLLs (`game/.godot/mono/temp/bin/Debug`), before and after side by side so both see the same machine.
Ivo's game was running, so no picture or graphics card timings.

| 1,000 people | Runs each | Before | After |
|---|---|---|---|
| Tick, 154 buildings (`dev_1000crew`), mean | 3 | 0.78 to 0.83 ms | 0.28 to 0.36 ms |
| Tick, 4,000 buildings (`--crew 1000`), mean | 3 | 4.8 to 5.0 ms | 1.4 to 1.6 ms |
| Tick, 4,000 buildings, one in a hundred is over | 3 | 10.3 to 11.8 ms | 3.4 to 3.9 ms |
| Forecast, 154 buildings | 2 | 6.4 s | 2.0 s |
| Forecast, 4,000 buildings | 2 | 45.5 to 45.8 s | 12.3 to 12.5 s |
| The birth check's freeze (`dev_1000crew`, sol 4.015) | 3 | 1.53 to 1.61 s | 0.47 to 0.49 s |

## Step 2: the birth check (next)

Plan: the check runs on another thread, as the forecast does. Its answer is taken at a fixed later game time, so every run gives the same
colony, and a save made in between carries the answer. The seat and landing checks go the same way.
