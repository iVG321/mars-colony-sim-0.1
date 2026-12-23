# Where the sounds come from

Two kinds. The building site's tools (`site_*.ogg`) are recordings of real ones, listed below. Everything else is made by `tools/sound/make_sounds.py`: filtered noise, struck-metal modes and tuned tones, computed from nothing, with no samples and no generated-audio service, so it is the project's own.

## Recordings

| Files | Pack | Page | Licence |
| --- | --- | --- | --- |
| `site_hammer_*`, `site_drag_*`, `site_drill_*`, `site_ratchet_*` | 68 Workshop Sounds | https://opengameart.org/content/68-workshop-sounds | CC0 (read on the page by Ivo, 12-22) |

Also at hand and CC0, nothing used from it yet: 100 CC0 metal and wood SFX, https://opengameart.org/content/100-cc0-metal-and-wood-sfx. The authors' names are on those pages; they still have to be copied in here (the site turns automated visits away). CC0 does not ask for it, the credits should have them all the same.

`python tools/sound/cut_recordings.py FOLDER` cuts them out of the unpacked pack again: which recording, from where to where, is the table at its top.

## Working on them

- Change a sound: edit its function, run `python tools/sound/make_sounds.py <name>`, listen, start the game. Godot imports nothing here (`.gdignore`); the game reads the files itself.
- Check them: `python tools/sound/make_sounds.py --check` (peaks, levels, loop seams).
- Which building or event plays what, how loud and how often: `data/sounds.json`.
- To bring in a recording: CC0 only, and cut it with `cut_recordings.py` and add a line above with the file, its author, its page and its licence.
