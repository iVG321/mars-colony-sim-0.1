# Camera feel and frame pacing (branch task/camera-and-scatter)

Ivo, 26 December 2026: "some weird stutter when i hold the middle mouse button and drag the camera around"; the keys are smooth but "a tiny bit too heavy"; "I don't usually like vsync
because it adds input delay"; "can we add v-sync off option in the menu and a global cap of 240hz".

All numbers: RX 6800 at its default settings (checked before every run, never changed), 1080p, a 60 Hz screen, a scripted hand, on a desktop nobody sees.

## The stutter: proven, two causes on top of each other

1. **The card dozes.** At 60 frames a second it runs at about 650 MHz, and a frame takes it 12 to 16 ms instead of 4. With the engine's frame queue of 2 it also ran dry between frames, so
   frames **began** 8 and 25 ms apart in turns. They were still **shown** evenly: 420 frames in 7.0 s, one for each refresh.
2. **The drag took that unevenness on.** The engine evens out the time step, so held keys moved the camera evenly (0.2% uneven). The drag moved it by whatever the hand had done since
   the last frame began: 1.2 m, 4.0 m, 1.2 m, 4.0 m under a steady hand (97% uneven).

Not a cause: the pointer crossing the console (the drag goes on), hover, ice tags, stone patches streaming in (processor 1 to 3 ms a frame).

## What changed

- **Drag**: each frame's movement of the hand is spread over 67 ms (`pan_even_s`, `data/camera.json`). 97% to 2% uneven, nothing lost, 25 ms behind the hand.
- **Frame queue 3, images 4** (`project.godot`): the card never runs dry, so it wakes in the first moments of a move (it took 2 to 4 s) and stays awake.
- **Vsync is off as the game comes.** While the player moves the view: 2 frames for each refresh (120 a second); 1.5 s after, the monitor's own rate (`data/display.json`).
  Vsync on is in the settings menu. The choice is saved under a new name: the old one was written as "on" with any other setting, picked or not, so everybody starts at off once.
- **Never more than 240 a second**, in menus too, vsync on or off. Only `--frame-times` lifts it. F3 says vsync and the cap in force.
- **Keys**: ramp 0.2 to 0.155 s, glide 0.25 to 0.195 s (22% quicker).

## The choices, 1,000 people, dragging at 46 m

Handed over: from reading the mouse to giving the frame to the card, the part of the delay that can be read. With vsync the frame then waits in a queue too (estimated one or two
refreshes more, not measured).

| | frames a second | slowest 1% | handed over | card MHz | watts | hot spot |
|---|---|---|---|---|---|---|
| vsync, as before | 59 | 30.1 ms | 20.9 ms | 730 | 54 | 54 °C |
| vsync, capped at 59 | 59 | 17.1 | 4.0 | 690 | 55 | 55 °C |
| off, 60 | 60 | 16.8 | 4.6 | 700 | 56 | 55 °C |
| **off, 120 moving (now)** | 120 | 12.0 to 13.5 | 3.4 | 1,350 | 95 | 58 °C |
| off, 180 | 180 | 6.8 | 3.0 | 2,000 | 152 | 67 °C |
| off, 240 | 215 | 7.0 | 4.3 | 2,200 | 178 | 74 °C |
| **at rest (now)** | 60 | 17.9 | 3.7 | 840 | 59 | 55 °C |

The first row is with the old queue, the others with the new one. Legs were 5 to 9 s, so temperatures are not settled ones. 4 people: 85 W moving, 52 W at rest.

- **Mailbox is not to be had**: AMD's Vulkan driver does not offer it (Godot says so and falls back to vsync). Through Direct3D 12 it is accepted but runs at 57 a second on the dozing
  card, worse than Vulkan. Adaptive is the same as vsync here.
- **Tearing** cannot be judged from here. In a window or maximised, Windows puts the picture together itself and there should be none; fullscreen may show some.
