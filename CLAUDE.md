Read SOUL.md first: what the game should feel like. Then read ARCHITECTURE.md before any change. Layer rules are enforced by Directory.Build.targets: do not loosen them without Ivo's OK.
`reference/` is a read-only quarry: take numbers and sources from it, never its shape or rules. Same for the old `mars-colony-sim` repo: never build in it.

- Features Ivo can play come first. Done = it builds, runs and works in-game; check it by running the game (screenshots).
- Buildings, vehicles, costs and rules live in `data/`, never in code.
- Must scale to 1000+ colonists with all their buildings: cheap per tick, check early.
- No new tests unless Ivo asks, and then only for real breakage (crashes, broken ledgers, negative stock, deaths in normal play, saves not loading, bugs he hit). Never byte, golden, balance, layout, wording or count tests.
- Never change a number Ivo gave to make a check or the balance come out: ask him.

Before a merge, run `powershell -File tools/gate.ps1` (a minute or two for graphics and UI, three to four for the rest): the quick bot (src/Runner/QuickBot.cs) must reach sol 300 on the normal start with nobody dead, sol 100 when nothing that can move a run changed. The gate picks the length itself and says why; `-Sols N` wins. The tight start only pushes the systems: its deaths are reported, not a failure. A death that is "the same on main" is still a bug: report it, never wave it through.
