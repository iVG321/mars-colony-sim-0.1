# Reference (read-only quarry)

Copied from the old game (repo iVG321/mars-colony-sim, main at 4d0ed7d7) on 2026-12-15. Nothing here is built or loaded.

- `old-data/`: the old JSON. A source of numbers and NASA/paper sources (each number's `note`). Its shape carries old C# rules, so do not load it or copy its structure.
- `old-view/`: the old game's procedural 3D models (`Models.*.cs`), terrain, sky, ground, fog, materials (`ViewStyle`, `HullLook`), crew faces, HUD metal paint and glyphs. Port a file into `game/` when the View needs it, rewritten to read snapshots.

The textures, shaders and thumbnails themselves are already live in `game/art/`; concept art and its tools are in `art/`.
