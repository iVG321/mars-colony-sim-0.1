# Solver leftovers (12-25)

Branch `task/solver-leftovers`, from main 7ba7882. Part 1 below, then part 2 (trying to break it), the older twin, and the gate. No open questions.

**The bug.** A converter's run could only fall from pass to pass. What a converter held back by another input gave back never reached
those already cut in the first pass, so power stood unused beside machines short of it.

**The fix.** A band is settled before the next one is asked. Inside it everyone's share rises together; when a net runs dry, those on it
stop there and the others rise on. That is the same as offering the leftovers again until nobody can use more, in one go. The rules of
ARCHITECTURE.md section 4 stand as they were: bands, floors, discharge limits, equal share, min_load, no lookahead. The recorded cuts are
read off the final shares. No save format change.

**min_load.** Who ends furthest under its min_load goes off first, and the rest share again; before, all who were under went off at once.
Then those switched off are asked once more, and come back when what is left would run them. Among machines as far under, the one that
throttles least goes first, then the one that wants most, then the largest, then the youngest (see "The older one wins" below).

## The cases (throwaway program, not in the repo)

10 power, 0.1 water; A needs 10 power and 1 water, B 10 power.

| Case | Before | After |
|---|---|---|
| Same band | A 0.10, B 0.50, 4 unused | A 0.10, B 0.90, 0 unused |
| A one band higher | A 0.10, B 0, 9 unused | A 0.10, B 0.90, 0 unused |
| Same band, min_load 0.6 | both 0, 10 unused | A 0, B 1.00, 0 unused |
| Three bands (B held by a third input, C lowest) | 0.10, 0, 0, 9 unused | 0.10, 0.50, 0.40, 0 unused |
| Two scarce inputs, one band (12 power) | C 0.60, 2.67 unused | C 0.87, 0 unused |

60,000 random colonies: nothing drawn over a floor or limit, nobody cut by a net that still had some, equal shares held, no converter
got less than before where there is no min_load, and shuffled demands gave the same answer and the same reasons every time.

## Tick cost (ms, mean of 3,000 ticks, 3 runs each, no game open)

| 1,000 people | Before | After |
|---|---|---|
| `--crew 1000` | 1.27 to 1.27 | 1.28 to 1.32 |
| `dev_1000crew` | 0.29 to 0.33 | 0.27 to 0.30 |
| `--crew 1000`, floors raised so about 230 demands are cut every tick (build before the last speed-up) | 1.36 | 1.31 to 1.46 |

Worst made-up case for the solver alone (2,000 converters, half with min_load, 1,800 cuts): 0.09 to 0.28 ms.

## The colonies at sol 300 (hint bot), main -> branch

Nobody died, ledgers balanced every tick, 16 of 16 people in all of them.

| | Normal | Normal, seed 7 | Normal, seed 3 | Tight |
|---|---|---|---|---|
| Lowest battery | 20.0% -> 20.0% | 19.2% -> 18.7% | 20.0% -> 20.0% | 0% -> 0% |
| Ticks with the battery under 1% | 0 -> 0 | 0 -> 0 | 0 -> 0 | 18,388 -> 20,485 (of 443,877) |
| Food (kg) | 3,506 -> 3,501 | 3,539 -> 3,536 | 3,509 -> 3,493 | 3,634 -> 3,634 |
| Clean water (kg) | 3,194 -> 3,198 | 4,085 -> 4,081 | 4,115 -> 4,092 | 2,946 -> 3,039 |
| Steel (kg) | 1,233 -> 1,257 | 1,630 -> 1,819 | 2,661 -> 1,282 | 1,864 -> 2,294 |
| Bricks (kg) | 1,533 -> 1,547 | 3,000 -> 3,000 | 1,126 -> 618 | 3,000 -> 2,888 |
| Building parts (kg) | 72 -> 62 | 500 -> 500 | 337 -> 14 | 385 -> 500 |
| Spares (kg) | 200 -> 200 | 200 -> 200 | 200 -> 200 | 200 -> 161 |

Read steel, bricks and parts with care: a change in the last decimal alone moves the bot to press other buttons. Two builds of this branch
that differ only in rounding ended seed 3 with 3,052 and 1,282 kg of steel (and the same normal, seed 7 and tight numbers).

# Part 2: trying to break it (12-25)

`--check-solver [N] [--seed S]` in the runner (`src/Sim/SolverCheck.cs`) throws random problems at the solver and checks only its rules. A
failure prints its seed and the smallest case that still does it; a solver that never answers is stopped after 20 s and its seed named. It
is one line in `tools/gate.ps1` (100,000 problems, fixed seeds, 10 s). Today's gate line fails on main's solver and on every step between.

## What broke, and the fix

The check grew on the way: the first three seeds need `SolverCheck.cs` as of 7151969.

| Found with | What happened | Fixed |
|---|---|---|
| seeds 660, 957 | A machine with an input of 0 lost its cut on another net. The net gave more than it held and `Settle` threw, which closes the game. Part 1's fault | 13d4fdf |
| seeds 1190, 2898, 3271 | Rounding left on a drained net counted as a supply and decided who ran: the answer hung on the order of the asks | 665fde1 |
| seed 131023 | A machine stayed off for min_load though what was left would run it | 477c097 |
| reading | Each band could take a grain of rounding too much, and grains add up over bands | 64ad7e6 |
| seeds 21, 22 | A NaN min_load hung part 1's solver; a NaN ask spread to its net; an ask under 0 was "granted", power out of nothing (main too). Such a number now counts as nothing and is counted, and the runner fails a run that had one | c7b0453 |
| reading | A NaN passed every ledger check as balanced (each asked "is the error too large?", which is false for NaN) | 252a071 |
| the colonies, seed 1202 | A 50 W dish, a wash station and a gym counted as equals because all are all-or-nothing: when they could not all run, none did | 79c2544 |

**Can `Settle`'s exception still be reached?** Not that I can find, and there is a reason: all bands of a net together may overdraw it by one
part in 10^13, summing even thousands of asks loses less than that again, and the exception starts at one part in 10^12. The exception stays.

**Are 8 passes enough?** On main the old solver never hit the limit in 100,000 problems (3 at most without it), but it settled on wrong
answers: 19,805 of them broke a rule. The new one has no limit. Every share-out after the first follows a machine going off or coming back,
and none comes back twice, so it ends. Worst made: 655 share-outs. 1,000 machines all short in one band on 40 nets: 214, about 10 ms (rough,
a game was open). A chain over 1,000 *separate* nets with 1,000 different min_loads took 1 s; no colony is like that. In play: 8 at most.

About 9 million random problems in all, the last 3.3 million of them on the final solver with seeds not used before: nothing more found.
No timings of part 2: Ivo's game was open the whole time.

## What the sim hands it

Orders and layout changes are taken before the question is posed, or after the answer is used up, never between. A site's last room cannot be
closed, holed or taken down, so its air volume cannot reach 0. The second call (`Preview` in Build.cs) poses and solves afresh.
In the runs below no number that is no amount ever reached the solver.

## Nasty colonies (throwaway bot, not in the repo)

A bot that switches all power or water off and on, closes, strips, places and cancels buildings, sends storms, flares and holes, moves
people, and saves and loads all the time. Beside it: storms back to back on an empty battery, a lost reactor, no water, 1,000 people with no
reactors and empty batteries (896 died). 4 to 1,000 people, 31 runs. The colony's own question was put through the same rule check every
40 to 500 ticks: every rule held, ledgers balanced, and every save made in a shortage loaded back equal and ran on equal.

## Ticks with a machine cut though 5% of its ask was left on all its nets

Hint bot, 300 sols, 443,877 ticks. "Left" is after everybody's final share, for its band; not counted when it is less than its min_load needs.

| | Normal, main | Normal, branch | Tight, main | Tight, branch |
|---|---|---|---|---|
| **Any machine** | **3,726** | **0** | **11,247** | **222** |
| Keep-alive | 3,495 | 0 | 8,131 | 0 |
| Compressor and cold box | 3,452 | 0 | 8,058 | 0 |
| Bench | 2,245 | 0 | 1,788 | 0 |
| Drag bucket | 469 | 0 | 3,605 | 0 |
| Scrap crucible | 2,327 | 0 | 3,241 | 0 |
| Crew quarters | 28 | 0 | 726 | 222 |

(Before the older twin rule: with it the 222 are 0.) The Scrap crucible's other ticks (57,314 and 51,811 on main) are right: some scrap was left, less than its min_load needs.

## The older one wins

The 222 were two identical crew quarters with power for only one: both stayed dark. Ivo: "Older one wins i guess. At least one will be
working". Now 0 wrongly cut ticks on both starts (hint bot, 300 sols), and in 219 ticks of the tight start one quarters runs while another
does not.

- **Age is read off the building's id** (`Model.CAge`), so it needs nothing new in the save and is the same after a load and in any list
  order. What the start brought is oldest; all of that is one age, so the scenario's order decides. Then the count at the end of a placed
  building's id: it is saved, only goes up, and now also skips the names the start used, so no id comes twice. That is the order they were
  *placed* in, not finished in. A building made bigger keeps its id, so its age. Two alike machines inside one building: as data/ lists them.
- Only twins: same want, same min_load, as large. Between machines that differ, the old rules decide first.
- Both solver calls get the same ages. The check has the rule too: the older twin never runs worse than the younger, and nobody at all is
  off any more while what is left would run it. It fails on a solver that prefers the younger or sends twins off together.
- **1,000 people.** One twin at a time meant 750 share-outs and 40 ms in the worst tick (`--crew 1000`, no reactors, empty batteries).
  Halving finds how many must go, and those that fit come back together: 1.6 ms. Rough figures, a game was open.

`--check-saves` on the tight start ends with one FAIL ("refused when a building's parts change"): that check edits the 8 kW reactor, and the
tight start has the small one. The saves themselves pass there, saved at sol 90 in a storm. The gate uses the normal start.

# The gate picks its own length (12-25)

Ivo: the solver check only when the solver code is touched; 100 sols for graphics, UI and everyday jobs, 300 when the solver, the sim rules
or the balance numbers change. `tools/gate.ps1` looks at what changed since the branch left origin/main, uncommitted and new files too,
and prints its choice and why. `-Sols N` wins. When git cannot say, it runs everything at 300.

- 100 sols is a list of what cannot move a run: `game/`, `docs/`, `art/`, `reference/`, `tools/`, notes, and the view-only data files by name.
  Everything else is 300, so a new view-only data file has to be added to the list to count as one.
- All of `src/` is 300, the cards and hints in `src/Advice` too: the bot presses the hints' buttons. So is `data/hale.json`, which has the
  numbers that pick the next goal beside the words.
