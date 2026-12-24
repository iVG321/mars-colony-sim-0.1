# The inside look for the other rooms (branch task/inside-look-rooms, from main 143e874, 24 Dec 2026)

Job: every room a player builds should look, with its roof off, as the first base does since `task/inside-look` (version B: walls that face us cut to
the sill, the others standing, a strip of roof along the back, light of its own). View only: no rule, no save format.

## What is done

Crew quarters, common room, wash station, gym, workshop, lab, inflatable, storm bunker, the three buried homes, grow module, greenhouse, grow bay,
farm hall. Passages stay low on both sides, now as low as the sills beside them (0.27 m, were 0.68 m); with the roofs on they are as they were.

Not done: the airlock and suitport (another branch works on them), the bigger bases (`command_hub_2`, `command_hub_3`), the works
(metal shop, supply works and the other plants keep the look they had).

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

## Checked

See the end of the file; numbers from this PC while Ivo was playing on it, so no frame times.
