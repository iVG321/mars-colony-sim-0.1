# Sound (12-22)

The game was silent. Now it hums, and the hum means something (SOUL: "Watch the base grow and your design hum").

**What the player notices first:** cut the power and the room goes quiet. The fans wind down, the hum stops, only the wind behind the wall is left.

- **Outside is dull and quiet, inside is warm.** Thin air carries little treble, so everything outdoors goes through a low-pass; a room has its own hum, which needs power.
- **A machine is heard only while it runs**, by how hard it runs, closer when the camera is closer. Walls muffle it until you zoom in. All machines are tuned to D and A, so a running base sits in one chord.
- **One voice per kind of machine**, however many there are, at most 9 at once. The cost is one pass over the buildings ten times a second: 0.05 ms a frame with 4 crew, 0.15 ms with 1000 (headless, cloud).
- **HALE-9's signals:** soft notes with an echo, all in one key: a glass bowl for news and calm notices, a plucked tine for trouble. A warning steps down, good news climbs, an alarm rocks between two notes. A warning at most every 30 s; an alarm left standing comes back twice, quieter, then stops. A loaded game's old troubles stay silent.
- **Time:** paused, the world drops back. At speed, events thin out. Boots only up close, at 1x and 3x, and a long walk fades back.
- **Settings > Sound:** four sliders and a mute, and a **Fine balance**: ten groups (calm wind, storm, room hum, machines and so on; `groups` in the data), 0 to 150% of the game's own level, each with a Play button that lets you hear it whether or not it is happening. While the page is open the world is as loud as in play, not hushed as under the other menus. "Copy my values" puts it all in one line on the clipboard.
- **To make a player's balance the game's own:** a slider at v % is 40 x log10(v / 100) dB on every sound of its group. Work that into the `db` values and raise `standard` by one; saved sliders made for the old levels then go back to 100% by themselves.

**Where:** `data/sounds.json` (what plays when, all levels), `game/View/Sound/` (SoundBook reads the data, SoundDesk mixes, SoundScene listens to the snapshot), `tools/sound/make_sounds.py` (makes the files), `tools/sound/cut_recordings.py` (cuts the real tools). Nothing in `src/`, no save change.

**Check it without ears:** `--sound-log` prints what is heard each second; `--record-sound FILE.wav` saves everything heard until quit. Both work with Godot's `--headless`.

**After Ivo's first listen (12-22):** "it sounds really nice". The first storm sounded like a lander's engine and he liked it as one, so that roar is now the ship landing, started early enough that its legs touch when the ship's do, at any speed. The storm is new: mellow, with soft hisses drifting by. HALE-9's chimes were too harsh and are new too.

**After his second (12-22):** of three chime voices "I think 1 or 2. Third sample has some high frequency overtones". So glass (2) carries news and the tine (1) trouble, a split he can overrule, and the flute is gone. Every sound was then measured for ringing over 1.8 kHz, and the ones that had it were softened: the tine's glint, clicks, breakdowns, the leak's whistle, the workshop's hammer and ratchet, the puncture.

He also asked for a balance he can set himself and send ("so I can feel the balance myself and tell you the exact values"): the fine balance. His one worry was the calm wind, so it starts 3 dB lower.

**One by one (12-22, late):** he went through the sounds with the Play buttons and sent his balance; it is the game's own now (`standard` 2, everything at 100%). Rover: "It doesn't really sound like a vehicle", because it was one flat loop. Of four versions he took the heavy one with softer gravel. It now follows the vehicle's speed: it starts low and slow, pulls away, and comes to rest (`slow_pitch`, `swing_s`, `full_m_s`). For a sound he does not like: a few clearly different ones in one file, he picks by ear.

The building site was "more like a phone vibration than a tool", and the next try "as if heard through a tube": a few clean resonances always sound like a pipe, and the outside low-pass at 1500 Hz took what was left. With dozens of uneven partials and a higher cut-off (`open`) "the drill is now a proper drill but the rest I couldn't make out", so the site is the drill alone, in uneven bursts.

**The building site, for real (12-22, night):** Ivo fetched two CC0 packs by hand (the sites turn automated visits away) and heard three sites made of them: "they all sound good. It will just depend on the taste of how they are played". So no loop: 24 recordings of a hammer, a drill, a ratchet and dragged metal, and the game plays them. Each site with crew at work takes one job after another, with a pause of 4 to 14 s; more people shorten it (`busy`). Early work is mostly hammer and dragging, late work mostly drill and ratchet, by how far the build is. Never the same recording twice in a row, no two sites in step, three jobs at once at most. Fast time makes the pauses longer, not the jobs faster. All of it is `site_work` in `data/sounds.json`; it has its own slider, Building sites.

**Out of the tube (12-23):** "in the second one were back in the tube?" He was right, for the third time, and it was the path, not the samples. Godot's "12 dB" low-pass at that resonance took 6 dB off at a third of its cut-off and 14 dB before reaching it, and squeezing the recordings to one loudness turned the ratchet's clicks to mush. His fix: "instead of using a complex filter for muffling just give it a gentle eq over 1k hz", "-3db/octave should be good no?". So there is no low-pass left anywhere: the outside loses 3 dB an octave over 1 kHz, walls take 6, and distance and walls are mostly level (`outside_db_oct`, `walls_db_oct` and the rest in `mix`). It is two soft shelves, since Godot's ten-band EQ is up to 4 dB off with every band at zero. Levels were set again so that wind, storm, rover and machines are as loud as in the balance he sent; boots in dust got duller grains. Measured in the running game, the tools now lose what the slope takes and nothing else. Lesson: compare what the game plays with the raw file, never only with my own cut of it.

**Open:** the packs' authors for the credits. No music. A hole in the first base cannot happen, so its hiss is only heard once there are other rooms.
