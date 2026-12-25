# A hatch dial over a room that is opening, and frost (branch task/room-opening-dial)

Ivo, 24 Dec 2026, picked A + C of three pictures: a hatch dial over the room instead of the word tag, and frost on the building that melts.
View and words only: no rule changed, the save format stays 37.

## How it works

- `src/Advice/DeckDial.cs`: what a room waits for (`WaitsFor`), as slices: which thing, its share, whether it stands still. A new thing to wait for is
  one more line there and one in `data/room_opening.json` (sign and colour). The sign in the middle: what stands still first, else what takes longest.
- `game/View/HatchDials.cs` draws them on WorldText's sheet, placed before the words. Two slices fill from the bottom and meet at the top (picture A);
  three or four fill clockwise from the top (the second picture; tried with made-up water and crew slices, taken out again).
- Dials closer than 0.9 of their size become one with a number: the average of each thing, still if any of them is.
- `BuildingLayer.ColdOf` packs the frost (or the first lights) into custom.r above the lights; `parts.gdshader` draws it: `iced_pane`, `iced_hull`, and
  the cut edge, walls, deck and windows with the roofs off. The ROOM build has no varying to spare (32 is the most), hence `life` with three in one.
- Every room that is cold gets frost, a closed one too. A room behind shut hatches has no lights on.
- A patched room (hull hole) opens on its pressure alone, so its dial is one whole ring of air.

## Numbers chosen (levers)

- `hints.json`: the heat slice is empty at -75 C; a slice slower than 48 h to go stands still.
- `room_opening.json`: 66 px close by, 46 far out; frost full at -45 C, gone at 10 C; the lights of a room just opened show by day for 25 s.

## Checked

- Against the two target pictures: cold, half way, no power, short of buffer gas, just opened; near, 600 m, 1,000 people. `docs/shots/room-opening-dial`.
- 1,000 people, 1920x1080, one room opening, main and here: 5.18 and 5.18 ms a frame from 120 m; 4.41 and 4.49 from 40 m, roofs off.

## Known

- On a white hull at noon the roof's ice is pale; low sun and roofs off show it best. A buried home shows only a little of it: it has hardly any hull.
- The hours are at the heat and air it gets this minute: they grow towards the evening.
- The dial lies over the line of news at the top of the screen when a room stands right under it.

## Recipes

A save with rooms on their way: close infl, gym, q3 and wash of `dev_turned` (StoreRoomOrder), open them again one after another from sol 7.8.
Without power: the same colony with three reactors. Without gas: 30 kg of buffer gas, no atmosphere processor, and two new rooms.
