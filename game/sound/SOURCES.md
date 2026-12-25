# Where the sounds come from

Two kinds. Tools, falls, latches and doors are recordings of real ones, listed below. Everything else is made by `tools/sound/make_sounds.py`: filtered noise, struck-metal modes and tuned tones, computed from nothing, with no samples and no generated-audio service, so it is the project's own.

## Recordings

| Files | Pack | Page | Licence |
| --- | --- | --- | --- |
| `site_*`, `bench_*`, `place_3`, `place_4`, parts of `broke_*` and `lock_*_4` | 68 Workshop Sounds | https://opengameart.org/content/68-workshop-sounds | CC0 (read on the page by Ivo, 12-22) |
| `place_1`, `place_2`, `place_5`, parts of `broke_*`, the latches and doors of `lock_*` | 100 CC0 metal and wood SFX | https://opengameart.org/content/100-cc0-metal-and-wood-sfx | CC0 (read on the page by Ivo, 12-22) |

| `deck_grab`, `deck_bolt`, `deck_free`, `deck_land`, `micro_bolt` | made for the game with Claude, picked by Ivo by ear, 12-25 | | our own |

The hiss in `lock_*` is made in code. The authors' names are on those pages; they still have to be copied in here (the site turns automated visits away). CC0 does not ask for it, the credits should have them all the same.

`python tools/sound/cut_recordings.py FOLDER` cuts them out of the two unpacked packs again: which recording, from where to where, is the tables at its top.

## Working on them

- Change a sound: edit its function, run `python tools/sound/make_sounds.py <name>`, listen, start the game. Godot imports nothing here (`.gdignore`); the game reads the files itself.
- Check them: `python tools/sound/make_sounds.py --check` (peaks, levels, loop seams).
- Which building or event plays what, how loud and how often: `data/sounds.json`.
- To bring in a recording: CC0 only, and cut it with `cut_recordings.py` and add a line above with the file, its author, its page and its licence.
