# Spring clean (12-22)

The engine (`src/`) smaller by taking out what nothing needs. Nothing the player sees or does changes, no rule or number changes, the save format stays 28.

Start: main 2c66495, 25,839 lines of C# in `src/` (Sim 12,559, Advice 4,206, World 2,721, Data 1,968, Runner 1,464, Snapshot 1,122, Host 645, Solver 338, Plan 313, Laws 260, Forecast 243).

How it was found: a scan of the whole solution (view, runner and economy tool included) for code nothing reaches and for values that are set and never read, then a search for the same run of code written twice, then each find read by hand.

## The list, biggest first

| # | What | Kind | Lines, roughly |
|---|---|---|---|
| 1 | World: the old game's "keep clear" list (`GroundKeep`, pieces, a bearing to avoid). 0.1 always hands it an empty list; the flat zone does that job from `world.json` | one-off path a data-driven one covers | 110 |
| 2 | World: the deposit raster, rubble lookups, `ITerrainFeature` and the list of all features, and other members nothing reads | dead code | 95 |
| 3 | Snapshot: about 45 fields that are filled every snapshot and read by nobody, with the code that works them out | unused fields | 75 |
| 4 | World: `Smooth` written five times, `Draw` and `Direction` twice | written twice | 25 |
| 5 | Sim, Host, Plan, Forecast, Data, Advice: methods nobody calls, values set and never read | dead code | 45 |
| 6 | Parameters that are never used or only ever get one value | dead code | 15 |
| 7 | Nav: blocking the cells under the buildings, once for the base's grid and once for a far walk's | written twice | 10 |
| 8 | Small repeats: the sol clock, a leg's length, the count of standing buildings for a goal, boarding a vehicle, the cell at a pad's lane, the random number step, reading a file's numbers | written twice | 40 |
| 9 | Placement: finding the spots where two hatches meet, for the marks and for the snap | written twice | 5 |
| 10 | Colony's scratch: arrays and numbers from data set by hand in both constructors, past `Scratch()` | scratch fields | 5 |

## What came of it

`src/` went from 25,839 to 25,501 lines (World 2,721 → 2,501, Sim 12,559 → 12,508, Snapshot 1,122 → 1,085, Data 1,968 → 1,954, the rest a few lines each). Item 6 saves almost no lines; it takes arguments away that did nothing.

**World carried most of it.** That layer came over from the old game with its map tools and start layout. The other layers were written for 0.1 and hold little that is unused.

**Check a branch that is not merged yet before calling something unread.** `BuildingSnap.Run` had no reader on main, but the graphics branch lights buildings by it. It went out and came back in. `CrewSnap.MinWarm` also came back: nobody reads it, but taking it out clashes with a line that branch changes.

**Check.** 15 headless games on the old and the new build, both starts to sol 300 on seed 7 among them: the logs match line for line apart from timings, and the saves match byte for byte apart from the save time. `tools/gate.ps1` passes, with nobody dead on either start. 1000 crew: 7.46 ms a tick against 7.50 before (medians of six runs each), so the same. 0.1 has no test project; the runner's build and save checks stand in for a core suite.

## Left alone, and why

- **`RelayoutHomes` is never called** (`Sim/Homes.cs`), nor what it calls in `Flare.cs` and `Hull.cs`. It looks like dead code but it is a missing call: when a building is taken down, the list of rooms with a hole keeps the old building numbers. Take a building down while a room has a hole and the game can crash (`IndexOutOfRangeException` in `Colony.RoomPa`). It happens on main 2c66495 too. **Fixed at merge time:** the relayout now remaps holes, closed-up rooms and flare shelters, and `RelayoutHomes` is gone.
- **Colony's scratch arrays** used in a single method (`_fillRate`, `_drainRate`, `_kitClaim`, `_groundRate`, `_homeHeads`, `_volFree` and a few more). They could be local, but then every tick makes new arrays. None of the scratch fields is unused.
- **Three checks for `"cargo_pad"` and one for `"workshop"`.** Data has no field that says the same thing. A new field for one building each would be more code, not less.
- **Saved fields nobody reads** (such as `_labNoteSol`), enum members nobody uses, and the order records: they are part of the save format.
- **Driving forward and in reverse** (`Drive.cs`) look alike. One method for both needs a six-argument function passed in, which is harder to read.
- **Keys in `data/` nothing reads**, since this job was `src/` only. In `world.json`: `terrain.ground.keep` (5 numbers), `terrain.ground.showcase_avoid_cos`, `deposits.field_cell`. In `vehicles.json`: `model` and `blurb`. Unread before this job too: `icy_soil.ice_share` in `ground.json`, `co_molar_mass` and `mars_air_co2_frac` in `laws.json`.

## At merge time

Main had moved on to the new graphics, whose view reads `VehicleDef.Id`, `VehicleDef.Model` and `VehicleSnap.Model`, so those three stayed (the game did not build without them). The runner-only check did not see this: build the game too before calling something unread.
