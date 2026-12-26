# Rocks that sit in the ground (branch task/rocks)

Ivo, 26 December 2026, on a picture of 18:21: "this is low sun at half 6 pm, everything looks incredible apart from the way the stones are lit... Something is missing... Maybe a cheap
visual trick, I don't know? Ambient occlusion?" On the paint-over: "yes that's it! that was missing". On a boulder: "that's a nice rock by the way, it's just the texture". And: "make
sure we stay efficient though. Needs to work at different zoom levels and has to survive pop in in the act of zooming. Needs to be cheap to cover the whole visible play area and
change with sun angle".

A look only: no stone moved, nothing in the sim, nothing in the save.

## What was wrong

- **Their shadows went out before the light did.** The stones' shadows lay along the real sun and stopped when it stood about 1 degree high. The scene's light never stands lower than
  about 14 degrees and burns on until the real sun is some way under the horizon. At 18:21 the sun is at -0.5: buildings threw long shadows, the stones none at all. Now both follow the
  one light (`light_way`, WorldLayer).
- **No contact.** SSAO hardly touches what the sun lights (0.15), and its 1.8 m is too coarse for a stone.
- **One light from all sides.** A stone's sides got the same blue evening sky as its top, so it looked lilac on red ground.
- **Boulders:** no broken face was bigger than on a stone of 34 cm radius, so a big rock had hundreds of little ones: scales in the light, camouflage in the shade.

## What there is now (data/stones.json, `seat` and `boulders`)

- **The seam:** a ring round each stone's foot, dark at the stone and gone half a radius further out (`seam.gdshader`). It is there without sun. It leans away from a low light.
- **The foot:** the lowest of the stone gets little of the sky, and has some of the soil's colour on it.
- **The ground's light:** what looks sideways or down sees the ground, not the sky. It gets the light the ground really throws back at that hour, in the soil's own colour
  (`seat.gdshaderinc`). Nothing about it is set by the clock: it follows from the light.
- **By the light of the hour** (`by_light`): the dark is what is missing of the *sky's* light, so it shows most by a low sun. In full at dusk, 0.45 at noon and at night, 0.35 in a storm.
  At full strength at noon, or at 0.7 in a storm, every little stone had an inked outline. Grit under 5 cm has no seam at all (`seam_from_m`). Stones under 6 pixels of radius have less of it for the same reason (`seam_px`).
- **Far off:** the picture of all stones (FarStones) is looked up once more, moved away from the light by as far as that stands low: seam and shadow in one. The map's own rocks are in
  that picture now too, for the shade about their feet. Near seam and far seam trade places over the same pixel sizes as before (0.10 to 0.26 m a pixel). From about 600 m up there is
  less and less of it, or the plain turns spotty.
- **Boulders** wider than 0.45 m of radius have a skin of their own (`boulder_skin`): one broken pattern about as big as the rock, so a few long cracks; layers right through it; edges
  chipped here and there; dust on what looks up. The shapes are the same. One broken face has one tone now, where each of its triangles had one.

## What it costs

A stone, its shadow and its seam are one piece now (one mesh of three parts) where stone and shadow were two, and the shadow shares its corners (15 where it had 63). The map's rocks
have their seams as pieces of their own, and only as near as a seam can be seen.

**Frame times at 1,000 people are still to be measured.** Another game was drawing on the same card during the only run of the new build (26 December), so its averages count for
nothing. For what it is worth, its first pass, before the numbers began to jump, against the old build's first pass, in ms a frame:

| view | 20 m | 60 m | 150 m | 500 m | 1,200 m |
|---|---|---|---|---|---|
| before | 4.0 | 5.8 | 4.9 | 6.3 | 7.7 |
| after | 4.0 | 5.7 | 4.9 | 6.7 | 7.9 |

To be done again with every game closed; over about 0.5 ms it does not go in. 500 m is the one to look at.

## Pictures

`docs/shots/rocks`, before on the left: `day.jpg` (dawn, noon, dusk, night), `pile-dusk.jpg`, `boulders.jpg`, `far-dusk.jpg` (330 m and 1,000 m), `zoom.mp4` (dusk, boots to the whole
map). `storm.jpg` is after only.
Frame to frame the zoom never jumps by more than 1.03 times its neighbours (1.04 before).

## Weak

- At dawn, with the real sun some 5 degrees up, the stones' shadows are shorter than they were: they are as long as the buildings' now (a light at 14 degrees), and no longer.
- The seam is one soft ring, not the outline of the stone's own foot: on a large flat slab it is a little too round.

## Thought through, not built

- The seam in the shadow's own piece: each spot of ground takes one shadow only (stencil), so where two stones lie close one's seam would cut a bright rim into the other's shadow.
