# Solver leftovers (12-25)

Branch `task/solver-leftovers`, from main 7ba7882. One file changed: `src/Solver/Solver.cs`. No open steps.

**The bug.** A converter's run could only fall from pass to pass. What a converter held back by another input gave back never reached
those already cut in the first pass, so power stood unused beside machines short of it.

**The fix.** A band is settled before the next one is asked. Inside it everyone's share rises together; when a net runs dry, those on it
stop there and the others rise on. That is the same as offering the leftovers again until nobody can use more, in one go. The rules of
ARCHITECTURE.md section 4 stand as they were: bands, floors, discharge limits, equal share, min_load, no lookahead. The recorded cuts are
read off the final shares. No save format change.

**min_load.** Who ends furthest under its min_load goes off first, equals together, and the rest share again; before, all who were under
went off at once. At the end those switched off are asked once more. Still so: two *equal* machines that cannot both run and could not run
on half stay off both. Choosing one would make the answer depend on their order. What they leave goes to the next band.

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
