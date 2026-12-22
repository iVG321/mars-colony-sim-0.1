# Where the sounds come from

Every file here is made by `tools/sound/make_sounds.py`: filtered noise, struck-metal modes and tuned tones, computed from nothing. No recordings, no samples, no generated-audio service, so there is no third-party licence. They are the project's own.

- Change a sound: edit its function, run `python tools/sound/make_sounds.py <name>`, listen, start the game. Godot imports nothing here (`.gdignore`); the game reads the files itself.
- Check them: `python tools/sound/make_sounds.py --check` (peaks, levels, loop seams).
- Which building or event plays what, how loud and how often: `data/sounds.json`.
- To bring in a recording: CC0 only, and add a line here with the file, its author, its page and its licence.
