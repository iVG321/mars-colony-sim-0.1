# Build card and console polish (2026-12-22)

Ivo asked for another pass on the UI, "the build card is a prime example". View layer only (`game/`); no sim, data or advice text changed.
SOUL line served: "the screen speaks human". Shots: `docs/shots/m1-ui-polish/`.

## What was wrong
- **Build tab**: 51 kinds, room for 32. At 1600x900 the row ran under the hotkeys and off the window: part of industry and all of power, water and research could not be clicked at all. Names were cut ("Crew quart…").
- **Earth tab**: 46 lines, 28 buttons, prices printed over names: unreadable, 18 lines unreachable.
- **Needs you**: the most urgent title ran under its own button; "+6 more" with most of the screen free above.
- Goals, Power and Jobs hid rows behind "+12 more". Hints ran under the hotkeys at 1280x720. The rover and every building without a picture showed a person's silhouette.

## What it is now
- **Build** (`View/Console/BuildMenu.cs`): group buttons ("Ready now" first), cards with the whole name, a picture and one state line, and a detail pane for the card under the mouse (cost against what is here, what is missing, the way out). While placing, the tab shrinks to that kind and what the ghost says.
- **Earth** (`EarthList.cs`): two shelves, depot and next launch; bright price = you can pay for it.
- **Needs you** (`NeedsList.cs`): titles and details wrap, warnings are tinted, every row whole while it fits.
- **The deck grows** for a tab as it did for a card (to 42% of the window, 45% of a small one). While a tab stays open it only grows, so a row that comes and goes does not make it jump. The Colony tab stays low.
- HALE-9's line has two lines. Long hovers wrap. Helpers for new panels are in `MetalPaint`: `Key`, `Wrap`, `Fit`, `FitSize`, `Tip`.
- 26 card pictures made with `--thumb`, framed closer than its default.

## Checked
- Gate steps by hand on Linux: runner and game build, build check, save check, hint bot to sol 300 on the normal and tight start: 0 deaths on both.
- 1000 crew, headless, two runs each: console refresh 0.97 to 1.61 ms before, 0.94 to 1.55 ms after (every 0.25 s): no change beyond the noise.
- Trial merges with PR 15 and with `task/m1-trouble`: clean, both build. PR 15's eight button rows fit at 1280x720.

## Left
- "Orbital depot (amber chips)" in `src/Advice/DeckEarth.cs` still names the old chips.
- The haul rover borrows the scout rover's picture.
- Checked with a stand-in font close to Bahnschrift: worth a look on Windows.

## Ready now, in groups (12-23)
Ivo: "the items in the ready now tab are all from different tabs lumped together. Maybe grade them better for visibility?"
- Each group stands on its own tinted plate under its name, in the order of the tabs. `BuildMenu.Plated` packs them side by side on the lowest set of shelves.
- Cards are as tall as the room allows: with the picture and state line, a lower one, or one slim line. At 1080p even one of every kit from Earth (36 ready) fits without the wheel. At 1280x720 the landing cargo still needs a notch or two.
- HALE-9's button names a kind (`place:KIND`): its card has a thin teal edge and the button's arrow, and it opens in the detail pane.
