# UI pass over the whole game (12-22)

Ivo, 12-22: "we need to do a pass on the whole UI with the new Opus". The build menu, Earth shop and Needs you were done the night before (ui-polish.md); this pass is everything else.
The layout choices here are Claude's, not Ivo's decisions. Before and after shots: docs/shots/m1-ui-pass-2/.

## What was wrong
- Tech map: nodes on half slots covered each other's names, and every line crossed every other.
- Over the base: a sentence of solver words above each machine, on top of each other.
- Cards: up to thirty rows, the same number twice, internal ids, columns that said "nothing", a zero for every kit the pad could hold.
- Words from the code on screen: band, floor, cut, eased, lit, dark, target, tick.
- Goals: 21 met goals hid the 8 open ones. Jobs: a wall of 2s. Three blank keycaps.
- Help, menus, confirm and end screen each had their own look.

## What it is now
- `ConsoleWindow` (game/View/Console): one metal window with a title band and a close key. The tech map, full details, help, confirm, end screen and menus all sit in it.
- Tech map: a lane per chain (water, air, industry, science, food, power), no overlaps, faint lines; the picked or pointed at node's own links light up. "Can research" marks what the lab can start now. The science lab moved to its own lane (data/tech.json slot).
- Tags over the base (src/Advice/DeckTag.cs): two or three words on what holds a building up ("Low power", "Short of steel", "Cold, 9 °C"), on a small plate with a line down to it.
- Cards (src/Advice/DeckCards.cs): WORKERS, USES, MAKES, HOLDS, CONDITION. An empty column is not drawn. `DeckRow.Bar` draws a thin fill bar. The parts of a sum are in the hover, all numbers in Full details (M).
- WORKERS is the first column on purpose: the worker number goes there next.
- Colonist: now and next with the clock, body, mood, life, work in words.
- Goals: the next ones with progress bars, the last four met, the rest a count. Power: 1 to 5 in the order they get it, with bars. Jobs: first, normal, last, never.
- HALE-9's line says the first thing; the whole message is in its hover and in Needs you.
- Top strip: one number a cell, "!" where it said ALERT, no "safe" beside a warning.

## Rule for new words
Say what the player sees or can do. A solver word belongs in Full details, never on a card, a tag or HALE-9's line.

## Overlay chips (12-23)
Ivo, on a picture of the base with the air overlay on: "it looks so good apart from them tooltips sticking up".
- Air and Power overlays (src/Advice/DeckOverlay.cs): all well is a small chip on the roof, one per set of joined rooms for air, a number per building for power. Pointing at or picking a building gives its full numbers. Only trouble stands up as a label ("Cold, 7 °C", "Stuffy, CO₂ 1.1 kPa").
- Crowded chips shrink to their dot instead of climbing over each other.
- The look and the words are Claude's picks.
