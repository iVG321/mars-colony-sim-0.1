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
