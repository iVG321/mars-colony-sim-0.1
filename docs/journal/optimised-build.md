# The optimised build and the birth-check freeze (12-23)

From `task/findings-23-dec`, findings 4 and 5. Branch `task/optimised-build`, from main 95c8e24. No open steps.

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

## Step 2: the birth check no longer freezes the colony

The check asks a forecast on a copy whether the colony could keep one more. It ran inside one tick. Now Earth is asked 3 hours ahead
(`earth.json` `check_ahead_h`), the copy runs on another thread, and the answer is taken at a game time fixed when it was asked. A ship's
landing and the seats on the manifest used the same way, so they went along (`src/Sim/Checks.cs`, `ColonyHost.AskEarth`).

`dev_1000crew` at 10x across the check (sol 4.015), longest time the colony stood still:

| | Longest stand-still |
|---|---|
| Main | 1,449 ms |
| Optimised build only | 433 ms |
| Both | 86 ms: no stop at all, the ticks themselves are 67 ms apart at 10x |

In the game itself (headless), the clock read every 0.27 s: main shows 08:21 twice and then runs on, this branch never stops.

- **Same colony every run.** An answer that is ready early waits. One that is late holds the colony up until it is there: 3 hours are 12 real
  seconds at 10x by day and 6 at night, against about half a second of work (the 4,000-building colony: about 3, worked out from its forecast).
- **Saves.** The format stays 37, and a save made by main loads. A save made while Earth is thinking carries the answer. The job that
  writes the file waits for it, not the game.
- **Changed for the player:** a ship in orbit whose bunks have just come free lands up to 3 hours later ("waiting for Earth's word"). A ship
  on time lands on time, as its question goes out before it arrives.
- **Runs without a clock** (the runner, `--skip-to`) still wait at the answer: they get there faster than the copy does.

## Checked

- Both starts with the hint-following bot to sol 300: 16 of 16 alive, nobody dead. Two more maps (seed 2 normal, seed 3 tight) were still running at this commit.
- The gate's build check and save check. `gate.ps1` itself did not run: this PC blocks scripts, so its four commands were run by hand.
- Saves made in the middle of a birth check (1,000 people) and of a landing check (24 and 50): the loaded run equals the one that never saved.
- The seat check at a launch, with a window moved to sol 10 in a copy of the data and the seat count changed twice while Earth was thinking:
  the same words and the same launch as main.
- One picture of the 1,000-person colony in the game.

## Open

- Frame times on the graphics card were not measured: Ivo was playing.
- With 1,000 people the check still looks only 1.8 sols ahead (`check_crew_sols`). That cap was there to keep the freeze short. It can go up
  now, if `check_ahead_h` leaves the time.
- The unattended test colonies `dev_24crew` and `dev_50crew` lose everybody (by sol 49 and sol 15). The same on main, not looked into.
