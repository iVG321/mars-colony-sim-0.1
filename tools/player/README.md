# A player that thinks

Ivo, 28 December 2026: "I want you to run a bit with reasoning that does live decisions just like I do."

- `src/Runner/Door.cs` is a text seat in the game: the words of the real screens (Advice/Deck) and the real presses, one command per request. While time passes it keeps a film strip of what somebody watching would have seen.
- `src/Runner/DoorChecks.cs` looks over the player's shoulder every ten minutes of game time and writes what no player should ever see to `checks.txt`.
- `BRIEF.md` is who the player is. It gets a goal and an end point with it, never a list of known bugs.

Run it from a build copied OUTSIDE the repo, so the player cannot read the source by accident:

    dotnet build src/Runner -c Release
    cp -r src/Runner/bin/Release/net8.0 /srv/main/bin && cp -r data /srv/main/data
    dotnet /srv/main/bin/MarsColony.Runner.dll --door 7101 --door-dir /srv/notes/p1 [--door-load SAVE]
    echo 'curl -s --noproxy 127.0.0.1 --data-binary "$*" http://127.0.0.1:7101/' > /srv/play/p1/game

Then a Sonnet agent with BRIEF.md, its own folder and one goal. Reproduce its bugs on a fresh door before believing them.

`todo` lists what the player has not looked at yet in this colony (tabs, cards, hovers, hatches, machines running and stopped, day and night), made from the game's own data. Two Sonnet runs on 28 December mostly ignored it and left about 45 to 50 things unseen, so give different players different goals and do not count on the list. Raw ids such as `exp:E-4` in the tech list are the seat's wording, not the game's.

Known gaps of the seat: no pictures, no camera, routes only by the Survey key, no dismantling of many at once, the forecast is refreshed every six hours instead of every hour, evening report and lessons are not shown.
