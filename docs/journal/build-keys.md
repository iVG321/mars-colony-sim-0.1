# Rubber keys for the console (12-24)

Ivo: "Can you keep the flat rectangular rubber button look from the original more?", "the animation needs to be smooth and the lighting also very satisfying to click between". Target picture and his other words: the job of 24 Dec (cli-mailbox/refs/build-keys).

## The pieces (game/View/Console, any panel can use them)
- `WornMetal`: endless worn metal, made in sheets of 512 px, each from its own place, so nothing stretches or repeats. `Plate`, `Edge`, `Screw`.
- `MetalStrip`: a strip of that metal with wells in it. `AddKey` a key and its lamp lights the metal round it (one layer that adds light, over everything).
- `RubberKey`: the pad, its lamp, its motion and its thunk. `Latches`: stays down until let up; off: comes up with the mouse. It redraws only while it moves.
- `KeyRow`: a strip of latching keys, one down. The tabs (`Heavy`) and the build groups.
- `Signs`: art/signs/NAME.svg, white, drawn at the size they are shown at. A new building group needs a sign with its name, or gets `other`.

## The feel
- Acts on the press, not the release. Down 73 ms (top) and 60 ms (groups), up 120, lamp cools 260 a little redder, flash struck at the lock and gone after about 200.
- `Glide`: leaves with the speed it has, arrives at rest, so changing direction halfway does not jump.
- Sound: one recording, thunk at 0 and click at 0.070 s, at two pitches; the travel times above follow from that. key_a / key_b / key_c, picked in data/sounds.json. Made by tools/sound/make_sounds.py.
- Keys pressed with the keyboard thunk too. A tab that goes up or down by itself (something picked, let go) is silent.

## Looking at it
- `--write-movie DIR/f.png --fixed-fps 60` saves every frame and the sound; `gap:N` in a --press script puts N frames between steps (fast clicks).
