# Two bots (28 December 2026)

Ivo: "let's replace the old bots completely and rewrite them with new code, to check only things quickly, as a bot. They should take minimal amount of time so we can run them on every merge but the handplay bot will be a longer session and you will run it at targeted systems."

- **Quick bot** (`src/Runner/QuickBot.cs`), in place of the hint bot and the beginner. It presses the keys of the text door, so it takes the way the game takes. Careful (`--play`): down HALE-9's whole list at each look, eight looks a sol in the first 15 sols, then one every second sol; one forecast a sol, on another thread. Wild (`--wild SEED`): any key on any card, any building anywhere.
- Time on a cloud machine with 4 cores: the old gate's three hint runs to sol 100 took 5 min 18 s side by side. The whole new gate, six runs side by side, takes 1 min 18 s to sol 100 and 3 min 28 s to sol 300.
- It fails on a death (not the wild one, not on the tight start), a crash, a broken ledger, negative stock, or a save that loads back different (tried every 10 sols). What DoorChecks sees is counted at the end and fails nothing, because some of it is known and waits for Ivo.
- Gone with the old bots: `--follow-hints`, `--beginner`, `--presses`, `--save-for`. Older notes in this folder still name them.
- **Handplay bot**: `tools/player/README.md`. One system per run, model and effort picked per run, from Sonnet on low.
- **Pace**: the handplay bot's speeds, pauses and boring bits come from the orders and the clock (`src/Runner/Pace.cs`). The game keeps the same count of the real player (`src/Host/PaceLog.cs`) in a file beside the save. Left out: menus, a window that is not in front, a pause with nobody at the mouse for five minutes (`data/clock.json`).
