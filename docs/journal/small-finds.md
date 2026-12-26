# Small finds (26 Dec 2026)

Branch task/small-finds-26-dec, from task/power-and-storm. Five things Ivo found while playing. View, Advice and data only; saves are as they were.
Pictures: docs/shots/small-finds.

1. **Roofs key (R): auto, on, off.** Auto is what it was: close up, the building in the middle opens by itself. On: every roof stays, however close. Off: all open. The key says which.
   A new or loaded game starts on auto. Words: data/console.json `roofs`. `--roofs auto|on|off`.
2. **Build menu arrows.** From 20 px wide to 34-50 by the row's width (data/console.json `build`), with the number of cards hidden on that side in amber. At 1890 px wide the row holds six wider cards instead of seven.
3. **Crew quarters by a date.** data/steps.json `due`, counted back from the landing of the next crew ship with too few free bunks: from 27 sols before it (sol 25 for the ship of sol 52) the quarters go before every other step,
   even with a busy crew or a weak battery; from 22 before it (sol 30), still not up, they are a warning at the top of his list, and a site nobody is at gets a "Send hands" button.
   Close and reopen were there already (DeckNight.cs), but closing was only offered in nights that run short. Now it is a row whenever a home stands empty and no ship is within `close_home_sols` (10). Reopening stays at `open_home_sols` (3).
4. **Far-off goals stay quiet.** A goal built of Mars materials is on his card, or "after that", only when the machines here can have the rest ready within `goal_reach_sols` (20, data/hale.json) at the pace of the sol ahead. It stands in the goal list all the same.
   This goes for every such goal, not only the tall turbine.
5. **Missing material.** A site's card and the build card say who makes it and how long that takes, with the words of the deck's upgrade card (DeckUpgrade.cs WhoMakes).

## Checks
tools/gate.ps1's steps by hand, 100 sols (as asked for this job; the script itself would pick 300): hint bot on the normal start, beginner, tight start: nobody dead on any. `--check-build` and `--check-saves 20 --sols 60` pass. Both projects build.
After those runs only words and the site card's rows changed; a 13-sol run and `--check-build` were done again.
Fresh colony: quarters placed sol 25, closed sol 26.5, opened again sol 49. Ivo's sol 19 save: placed 25, closed 26.75, opened 49 (before this branch: placed sol 32.5).

## Weak
- The offer to close the empty quarters is the first row of his list, not on his card: the next goal has the card.
- The pace is that of the sol ahead, so the number of sols moves: the tall turbine read 79 sols on sol 25 and 47 on sol 30.
- 1000 colonists were not timed again: the new rules read a few numbers for each open goal.
