# Low walls on cut-open rooms, and the suitport cut open (12-24, 12-25)

The brief (project Claude, for Ivo): with the roofs off every cut-open room keeps a low strip of its real outer wall, 0.5 to 0.75 m, with a clean thin dark cut on top and a finished foot; the suitport gets an inside; its platform becomes open grating; the flicker on the atmosphere processor goes. View only: the save format stays 37.

## Low walls
- `data/inside.json` `sill_m` is 0.66 (was 0.26, of which 0.17 was a dark band: that was the black kerb). It sits just under the coloured stripe. `sill_line_m` is the thin line down the faces of the cut.
- Between the two skins lies a fill (`LowWall`), so one looks at a wall cut through and not into a trough. A docked hatch leaves a gap with a doorstep.
- `foot`: a steel channel with a lip and bolt plates round every cut room (`WallFoot`). It lies in the yard's light and stays.
- The quarters' round hull curves in under the deck, so plates of its own sheet with ribs stand in for its low wall.
- Buried rooms show their bank cut level instead (`SoilCut`). Soil shows only where soil is cut: barrels and lockers in there are dark on top like anywhere else.
- The suit hall and the metal shop have no entry in `inside.json` and keep the walls they had.

- Where a room stands right against a buried one, that one's bank used to lie over its floor. The shader now knows how wide the room at each side is (`BuildingLayer.OpenSides`, three bits a side) and leaves the bank out there (`next_door`).

## Suitport
- `Models.LockRoom.cs`: deck, mat, bench with boots, bottles, brushes, helmet shelf, panel, the emergency hatch from inside, dust heaps by the ports. Two lamps from `inside.json` (`suitport_shell`). The wall with the ports stays suit-high, or the hatches would hang in the air. The door to the room is drawn shut.
- The ports' lids are `LockLayer`'s (one mesh, drawn many times). They swing open for whoever climbs through.
- People walk from the door to their port and climb in, on the times the trip already had (`machines.json`: `walk_in`, `climb_in`, `wake`). Coming in runs backwards. With the roofs on nobody is drawn in there. At a suit hall it is as before.
- The platform: a frame on feet and one flat sheet with `grate.gdshader` (bars with depth, dust, scuffs, rust, prints; one tone far off). It lies on the highest ground under it, so the bank of the levelled ground no longer covers it.
- A power cable's box no longer stands before the ports, or inside a lock: `PowerLines.FreeWall` finds a free piece of the room's wall.
- The seals upgrade: clamps and hatch seal go with the hull when the lock is open.

## Flicker
- The atmosphere processor: the lid's top was level with the box's. Lid raised.
- A throwaway scan of every model looked for faces within 1.2 mm of each other. Three pairs moved apart: grow rooms' fill against their plates, the arches' feet against the channel, the quarters' corner ribs. The rest are edges where two shapes cross, and nothing on the big plants flickers when the camera moves by a hair.
- Found on the way: leaving the game seconds after the start could crash, a room's light was still being worked out. `StopBaking`.

## Traps
- `LockLayer.SetCutaway` has to hear about the roofs every frame, or the lids never show.
- The hull parts beside the lock that hang over the cut are lifted as a whole, or a black disc of each stays behind.

## Cost
`dev_1000crew`, roofs off, 1920x1080, no vsync, main and branch in turns with nothing else running: at 60 m 5.13 ms on main, 5.38 here; at 150 m 7.04 and 7.38 (all of it on the graphics card). The models take about half a second longer to build at the start (measured with three games starting at once).

## Pictures
`docs/shots/cutout-low-wall/`: before on the left, after on the right. `base`, `workshop`, `quarters` and `suitport` at three heights, `others-1..3` every other kind, `suitport-inside` both locks from several sides.

## Left as it is
- The inflatable's passage stops a little short of its drum, as before.
- The thin black lines in the cut soil of the buried rooms are their steel skin.
- 0.1 has no test suite; the checks are the two builds and `tools/gate.ps1`.
