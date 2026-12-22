# Sound (12-22)

The game was silent. Now it hums, and the hum means something (SOUL: "Watch the base grow and your design hum").

**What the player notices first:** cut the power and the room goes quiet. The fans wind down, the hum stops, only the wind behind the wall is left.

- **Outside is dull and quiet, inside is warm.** Thin air carries little treble, so everything outdoors goes through a low-pass; a room has its own hum, which needs power.
- **A machine is heard only while it runs**, by how hard it runs, closer when the camera is closer. Walls muffle it until you zoom in. All machines are tuned to D and A, so a running base sits in one chord.
- **One voice per kind of machine**, however many there are, at most 9 at once. The cost is one pass over the buildings ten times a second: 0.05 ms a frame with 4 crew, 0.15 ms with 1000 (headless, cloud).
- **HALE-9's signals:** soft plucked notes with an echo, all in one key: a warning steps down, good news climbs, an alarm rocks between two notes. A warning at most every 30 s; an alarm left standing comes back twice, quieter, then stops. A loaded game's old troubles stay silent.
- **Time:** paused, the world drops back. At speed, events thin out. Boots only up close, at 1x and 3x, and a long walk fades back.
- **Settings > Sound:** four sliders and a mute.

**Where:** `data/sounds.json` (what plays when, all levels), `game/View/Sound/` (SoundBook reads the data, SoundDesk mixes, SoundScene listens to the snapshot), `tools/sound/make_sounds.py` (makes the files). Nothing in `src/`, no save change.

**Check it without ears:** `--sound-log` prints what is heard each second; `--record-sound FILE.wav` saves everything heard until quit. Both work with Godot's `--headless`.

**After Ivo's first listen (12-22):** "it sounds really nice". The first storm sounded like a lander's engine and he liked it as one, so that roar is now the ship landing, started early enough that its legs touch when the ship's do, at any speed. The storm is new: mellow, with soft hisses drifting by. HALE-9's chimes were too harsh and are new too; three voices are in the script (`VOICE`) until he picks one.

**Open:** his pick of the chimes. No music. A hole in the first base cannot happen, so its hiss is only heard once there are other rooms.
