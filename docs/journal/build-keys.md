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

## One height (Ivo, 24 Dec)
"Make sure the height of the bottom strip doesn't jump up and down between buttons like it does now."
- `DeckBody.HighFor(width)` is the only thing that sets the height: the tabs, the build groups and the kits a normal start has on its pad (`BuildMenu.StartKits`), nothing that is on screen. 283 px at 1280x720, 327 at 1600x900, 287 at 1920x1080 (Build was 318, 331 and 286).
- Everything longer scrolls: `ScrollBox` round what is laid out whole (columns, Power, the shop's list of ships, the build detail), `DeckBar` beside what counts rows (Jobs, Workers, Earth, build cards). Wheel, drag or a click on the track.
- Build cards take the tallest size that fits, so few kinds get bigger pictures instead of an empty strip.
- While placing, the console stays as high as it is; it used to shrink.

## Metal to the right edge
- The tabs' strip is as wide as the console. `KeyRow.Lay(..., more)` takes the wells of whatever else stands in it; `DeckBody.Arrange` puts the goals, the lab and the hint there.
- Can be pressed: a rubber key that comes up again (Goals, LAB, and "... still selected", in gold). Only tells: `SunkDisplay`. The display keeps its width whatever it says, so nothing beside it moves.
- Two lines where one does not fit; what is cut is in the hover.

## Final checks (24 Dec)

- `tools/gate.ps1` passes (exit 0). This repo has no core test suite; the gate's build check and save check stand in for it.
- One height, final code: real clicks through 8 tabs and 8 groups, two hovers, then the base, an airlock, a colonist, a rover, placing and after placing. 24 pictures at each size. Console top and height never change: 283 px at 1280x720, 327 at 1600x900, 287 at 1920 wide (that test window is 1061 px tall inside).
- The first 1920 run of this check was worthless: the scripted clicks missed the keys. The script now fails when two pictures show the same screen.
- Clicks filmed at 60 frames a second, ordinary and fast: no jump, the light travels, the metal stays still.
- Pictures, clips and the three clunks: `docs/shots/build-keys/`. `key_b` is the one in the game; change it in `data/sounds.json`.

## Review (24 Dec)
- With the interface scaled up in a small window (125% at 1280x720, 150% at 1600x900) the one height filled the whole screen. It now stops at 45% of the window (`ConsoleDeck.Relayout`) and the rest scrolls. Sizes at 100% did not change.
- There the keys squeeze too (`KeyRow.Lay`): signs go first, then the letters shrink; the goals and lab keys stand aside when they would cover a tab.
- Hints and the gold "still selected" key no longer cut their words at 1280 with the lab key beside them. The whole gold sentence is in the hover.
- `wheel:` in a --press script lets the wheel go again; before, no click after it arrived.
- Console refresh with 1,000 people: no slower than main.

Open: at 1280 wide a long lab job name is cut with dots. While a lab job runs, the hint gives up its place at 1280 and 1600 wide. Three scripted runs on a cloud machine crashed while closing, after the last picture; it could not be repeated on purpose.
