# Two bots

Ivo, 28 December 2026: "replace the old bots completely and rewrite them with new code, to check only things quickly, as a bot ... but the handplay bot will be a longer session and you will run it at targeted systems."

- **The quick bot** (`src/Runner/QuickBot.cs`) runs on every merge, from `tools/gate.ps1`. It does not think. `--play` takes HALE-9's advice, `--wild SEED` presses anything.
- **The handplay bot** is a model that plays at the text door, sent after one system at a time. Run it when a system was built or changed, not on every merge. The rest of this page is about it.

What it stands on:

- `src/Runner/Door.cs`: the words of the real screens (Advice/Deck) and the real presses, one command per request.
- `src/Runner/DoorChecks.cs`: looks over the player's shoulder and writes what no player should ever see to `checks.txt`. The quick bot uses it too.
- `src/Runner/Pace.cs`: speeds, pauses and boring bits, from the orders and the clock, not from what the player says. `pace.txt` and `pace.svg` (a column a sol: tall is dense, short is empty).
- `BRIEF.md`: who the player is, with four blanks.

## A run

Pick per run: the system, the goal, where it ends, the model and the effort. **Start with Sonnet on low effort**: what matters should be plain to see. Go up only when a run misses something it had on its screen. Haiku reasoned too badly (28 December).

1. Build, and copy the build OUTSIDE the repo so the player cannot read the source by accident:

       dotnet build src/Runner -c Release
       mkdir -p /srv/hand/game /srv/hand/play /srv/hand/notes
       cp -r src/Runner/bin/Release/net8.0 /srv/hand/game/bin && cp -r data /srv/hand/game/data

2. Open the door, in the background. A new colony from sol 0; or from a COPY of a save, with `--door-load COPY.mcsave`:

       dotnet /srv/hand/game/bin/MarsColony.Runner.dll --door 7101 --door-dir /srv/hand/notes &
       echo 'curl -s --noproxy 127.0.0.1 --data-binary "$*" http://127.0.0.1:7101/' > /srv/hand/play/game

3. Fill the blanks of `BRIEF.md`. For example: SYSTEM "crew needs: sleep, food, company, washing, mood"; GOAL "the second deck as early as you can"; END "sol 30, or 150 commands"; FOLDER "/srv/hand/play". Never put a known bug in it.
4. Start one agent with that text (Agent tool: `general-purpose`, `model: sonnet`, `effort: low`). It gets nothing else.
5. When it is done, close the door: `bash /srv/hand/play/game quit`. That also writes `pace.txt` and `pace.svg`.
6. Read `report.md` and `complaints.md` in its folder, `pace.txt` and `checks.txt` in the notes. Try every bug again on a fresh door before you believe it.
7. The report for Ivo starts with the boring bits, then the system (works / broken / cheese), then the rest, with the strip as a picture.

## Reading the numbers

- A boring bit is more than a sol without an order that changes the colony; sending people about does not count as one. **Real wait**: for most of it the screens offered nothing new to start. **Skipped ahead**: they did, and the player waited all the same. Only the first is the game's fault.
- The speeds are a model's guess at what a person would do. The game keeps the same count of the real player beside each save, `slot2.pace.json` (`src/Host/PaceLog.cs`), so the two can be laid side by side.
- A pause has no minutes, only the orders given in it: a model's thinking time is not a person's.
- `todo` lists what the player has not looked at yet. Players mostly ignore it; different goals find more.
- Raw ids such as `exp:E-4` in the tech list are the door's wording, not the game's.

Not at the door: pictures, camera, routes other than the Survey key, taking down many at once, the evening report and the lessons. The forecast is six hours old at most, in the game one.
