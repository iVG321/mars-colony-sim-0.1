# Tonight's small finds (12-23)

Eight things Ivo ran into while playing on 12-23, or that turned up next to them.

- **Roofs** are on until R takes them off, from the opening straight into play. They no longer come off by themselves when the camera is close. R is kept in the
  player's settings (`settings.cfg`, not the save); `--roofs on|off` still decides for one run. Ivo, 20:40: "roofs are still off by default on this build btw".
- **F3** is kept over a restart and sits on a dark plate (`FrameLine.cs`): fps, what a frame costs the processor and the graphics card, how much of the screen's time
  is left, ms a tick; the engineer's numbers small under it. The two costs are measured only while it is shown. Vsync has a switch in Settings, on by default.
- **F1** is checked line by line against the keys the game listens to. New: Placing, Vehicles, F3, V, Alt + wheel for tilt.
- **Turning keys** stand by the pointer while a building is in hand (`TurnHint.cs`). Ctrl + wheel turned it already, nobody was told.
- **Signs** (`SignBoards.cs`, `signs.gdshader`): one draw for every board, the faces painted once with the console's own lettering. The distance on a reactor's sign is
  the ground its fence encloses (`clearance.all`), not the longer distance to rooms. One sign of every reactor says BEWARE TRIANGLE (Ivo, 22:00).
- **The Earth half has a name** (`build_cost.earth_part`, FORMAT.md). A regolith panel needs "a solar cell pack from Earth and 150 kg of regolith from your digger".
  The names are Claude's.
- **Sun and shadows** are turned every frame between two ticks (`WorldLayer.Turn`), colours still once a snapshot. The sky's directions are global shader numbers: as
  the sky material's own they would have its reflections baked again every frame.
- **Boot prints** come back with a save, from a small file beside it (`slot1.prints`, at most 94 KB; `PrintLayer`). The save format is untouched. No file, a broken one or
  one of another save: clean ground, nothing said.

Not checked: the graphics card numbers on a real card, and whether evening shadows look smooth at 60 fps there.

Pictures: docs/shots/small-finds.
