# Night storm and smooth dusk (27 December 2026)

Ivo: "I really like how the daytime storm looks with the haze so it really breaks the immersion when it clears up", "adjust the dusk/dawn/night transition again so it's smooth", and of the wind effects: "It's just the lighting that needs to play well with them". View only: no rule, no save changed.

## A storm by night

- The haze stays, in a dim rust brown, 2.6 times as thick as the same storm's by day (dim haze hides less). Sky, fill light and night light turn brown with it; stars and moons go early in a storm. Colours and strengths: `NightStorm...` in `ViewStyle.cs`.
- A light storm counts for more in the dark (1 - (1 - depth)^1.5), or the blue wins: at depth 0.3 it already looks like a storm.
- Yard lamps get a soft halo 7 times as wide as their glow in clear air, windows a wider glow.
- No new dust. The wisps the ground already has light up where they cross a lamp's or a window's light (`dust_at` in yard_light.gdshader is the ground's own streaks: change one, change the other). They show low over the ground; walls keep still.
- All of it hangs on `murk`, which is 0 by day: noon has the same mean colours as before.

## Dusk and dawn

Filmed at 10x, mean brightness of the picture (0 to 1), same save, 110 m:

| | night | darkest moment | biggest step in one frame |
|---|---|---|---|
| clear, before | 0.178 | 0.110 | 0.012 |
| clear, after | 0.178 | 0.178 | 0.002 to 0.006 |
| storm, before | 0.125 | 0.103 | 0.006 |
| storm, after | 0.162 | 0.162 | 0.001 to 0.002 |

- The dip was real: the sun went out before the night light came up. They are two lights now and cross over (sun gone at -7 degrees, night light from 0). Only one ever throws shadows: the sun's fade out with it, the night light's come in over the next 4 degrees.
- At 1x there was a second fault: colours moved once a tick, a small jump every two thirds of a second. They move every frame now, the storm's depth too.
- The sky's reflections are drawn again only every few steps of the light, not every frame.

## Cost

Card time in ms, 1,000 people, 1080p, RX 6800, no other game running:

| | before | after |
|---|---|---|
| night storm, 46 m | 4.36 to 4.49 | 4.80 |
| noon storm, 46 m | 4.41 to 4.56 | 4.82 |
| mid dusk, 46 m | 4.41 | 4.82 |
| night storm, 400 m | 5.24 to 5.28 | 5.47 |
| noon storm, 400 m | 5.34 to 5.39 | 5.54 |
| mid dusk, 400 m | 5.16 | 5.42 |

One run of the final version. An earlier one, before the last change to the wisps, was level with main (4.52 against 4.49), and noon, where almost nothing changed, went up as much as night: part of the 0.1 to 0.4 ms may be noise. In a repeat, close up only, the final version took 4.5 again at a noon storm and at dusk, level with main at 4.5; other runs of that repeat had another program's game on the card and do not count.

## Weak

- Halos are discs before the ground, not real fog: close up at a low angle they look a little like balls.
- Helmet lamps and headlights have no halo of their own.
- The storm's depth was set by hand for the pictures; a storm of the game's own was not played through.

Pictures and clips: `docs/shots/night-storm`.
