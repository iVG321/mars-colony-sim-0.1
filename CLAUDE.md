Read SOUL.md first: what the game should feel like. Then read ARCHITECTURE.md before any change. Layer rules are enforced by Directory.Build.targets: do not loosen them without Ivo's OK.
`reference/` is a read-only quarry: take numbers and sources from it, never its shape or rules.
Before a merge, run `powershell -File tools/gate.ps1` (about 3 minutes): the hint-following bot must reach sol 300 with nobody dead. A death that is "the same on main" is still a bug: report it, never wave it through.
