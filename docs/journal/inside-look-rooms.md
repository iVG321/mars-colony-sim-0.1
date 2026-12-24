# The inside look for the other rooms (branch task/inside-look-rooms, from main 143e874, 24 Dec 2026)

Job: every room a player builds should look, with its roof off, as the first base does since `task/inside-look` (version B: walls that face us cut to
the sill, the others standing, a strip of roof along the back, light of its own). View only: no rule, no save format.

## What is done

Crew quarters, common room, wash station, gym, workshop, lab, inflatable, storm bunker, the three buried homes, grow module, greenhouse, grow bay,
farm hall. Passages stay low on both sides, now as low as the sills beside them (0.27 m, were 0.68 m); with the roofs on they are as they were.

The bases with a second and a third deck too: one looks into the lowest deck, the ones over it are away with the roofs.

Not done: the airlock and suitport (another branch works on them), and the works (metal shop, supply works, the plants), which keep the look they had.

Pictures, before and after, one a room: `docs/shots/inside-look-rooms/`.

## How it works

- **Which rooms**: `data/inside.json`, `rooms`, by model name. No entry, no cut: the room keeps its waist-high walls. An entry says where its two lamps
  hang and how bright they are, the strip on the back wall, the light's colour, the dust. The buried homes share a model; `BuriedKind` names them.
- **One mesh a room**, as the first base has: `CutOpen` (game/Models/Models.CutRooms.cs) takes what the room's own builder made (`KitParts`), sorts the
  roof's parts (hull; what stands on it; what stands in the yard beside it), adds an inner skin, hatches, what hangs on the walls and small lights.
  The furniture is the builder's own, untouched, so seats and beds are where the sim's people sit and lie.
- **Three shapes** (`CutShape`, `room_shape` in parts.gdshader): a box with its roof leaning in; a barrel along x or z (round shoulders, or one flat arc
  over the farm hall); a drum. The end of a barrel is a wall to its very top. In a wall that curves in, a hatch stands in a frame of its own, which goes
  with that wall. Walls thicker than 0.6 m are banks of soil: no post at their corners, the bank is cut straight across.
- Roles in the mesh (CUSTOM0.w) are the first base's, plus YARD (8): what stands on the ground outside, always drawn, in the light of the day.
- `room_floor`: the crew quarters' deck lies 0.35 m higher than the others'.
- `room_fill` in inside.json: a soft light from the side one looks in at. Without it all that faces the camera is black. The first base has none.
- Crops in a cut room take the room's light too (`roomlit` in leaf.gdshader, SoilLayer).
- A building site shows floor and furniture by themselves (`ModelPart.OpenSite`), for the cut mesh cannot be built panel by panel.

To cut another room open: call `CutOpen` at the end of its builder with its hull's numbers, write a dresser, add its line to inside.json.

- **The soft shadows are worked out beside the game** (`BakeLight`, `LightOf`): done on the spot as before, every kind of room stopped the game for 1 to 4
  seconds the first time it was seen (18 kinds: some 25 s more to load). Now a room is lit without shadows for a moment, then they are there. The other
  rooms get a quarter of the first base's cells (`cells: 50_000`); no difference to be seen.

## Checked

- All kinds at noon from the south-west, on one chain of passages (a scenario of my own, 16 people). Six of them from the north-east and the south-east,
  five at night. Quarters and workshop as building sites at 50 and 97 % and without power. Quarters and bunker with every upgrade.
- First base: with the roofs on not one pixel differs from main; with them off only a person who walks. Other rooms, roofs on: the foot of the inflatable
  is a shade lighter, the quarters' skid lies 14 cm lower (it stood up through the deck when one looked in).
- Flicker (the camera moved by 2/100000, 900x600, 12/30/70 m): 80 to 850 pixels a room, all single pixels along hard edges, as on the first base (215 to
  294). Found and parted on the way: the greenhouse's sill, the rims of the plant beds (in main too), the lab's fume hood and drill cores (in main too).
- Clicks on six people, indoors and out: six right cards.
- Asleep at night in the base, the inflatable, the quarters and the vault: everybody lies in a bed that is drawn.
- Start and tight start to sol 300 with the hint bot: nobody dead; build check and save check pass. (Nothing outside game/ and data/inside.json changed.)

1000 people (dev_1000crew, roofs off, 1920x1080, one game at a time, no other game running), main and this branch in turns:

| view | main | here |
|---|---|---|
| the colony from 120 m | 4.67 ms a frame | 5.12 ms |
| its middle from 35 m | 3.73 ms | 4.00 ms |
| close over a home of 160 beds, 45 m | 4.10 ms | 5.29 ms |

From 120 m: 5.4 instead of 4.8 million triangles, 1035 instead of 996 draws.

## Known, not fixed

- Somebody in a passage right behind a standing end wall is hidden by it, as at the first base; their name still shows.
- At a cut bank of soil a small dark gap shows at the corner where a standing wall ends.
- What hung on a wall that is cut away is gone with it, so a wall lamp or a picture only shows from the other side.

## Review (24 Dec)

- The gallery's and the complex's lamps turned down in data/inside.json (12 to 8, 17 to 9): in the review's pictures they burned two white stripes across the beds.
- Timed on Penka's card (dev_1000crew, roofs off): from 120 m 4.7 ms a frame on main, 5.6 here; the middle from 35 m 4.4 and 5.4.
