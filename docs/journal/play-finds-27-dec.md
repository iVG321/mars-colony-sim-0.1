# Play finds, 27 December 2026

Thirteen finds from Ivo's play. The save format stays 39.

![Site, person, battery and capsule cards](../shots/play-finds-27-dec/cards.png)

## Who works where (12 to 17)

- An "Anyone" place is kept filled by whoever is spare. A place you gave to somebody stays theirs, an order still goes first, and only worn or broken life support takes them off it. An Anyone place is left while its machine has nothing to do.
- What a site waits for is dug first. Nobody walks out for a handful of work, nobody stands at a machine beside the one they relieve, and nobody goes out before breakfast.
- The tag says how much is still to dig, the place says who fills it for now.

Four starts with nobody touching anything after the first orders, sol on which the smelter stands:

| | main | now |
|---|---|---|
| digger, lab, smelter on AUTO | 3.36 | 2.36 |
| ordered in the evening | 2.38 | 2.25 |
| all four on the site | 4.13 | 2.46 |
| four places at the site | 2.35 | 2.28 |

Trips to the site to build: 39 before, 16 now (first row). Trips out before breakfast: 21 before, 0 now.

## Cards (3, 9, 10, 11, 18)

- A face opens that person's card and moves the camera, on every card and on the Crew tab.
- Only the button buys. A depot order can be taken back for 6 hours (`take_back_h` in earth.json), the money comes back. HALE-9 says a thing to buy once, and a right click clears a row. What is cleared is not saved: after a load he says it once more.
- A landed kit has a Place it key.
- The battery's card is as wide as its rows and says in, out and whether it lasts the night.

## Looks (5, 19)

- Menu, new game and loaded game stay black until the ground and stones in view are there, 8 seconds at most (`curtain_most_s` in display.json). Here it took 1.8 s at the first start and about 0.6 s after that. The opening shot waits for it. The menu's ground is built again on the way back: keeping a second whole ground in memory saves too little.
- The light poles' shadows: a pole is 4 cm thick and a point of the shadow map about as big or bigger, so the shadow fell between the points and went out, every third picture or so. A stouter post that is never seen throws it now (`shade_m` in lights.json). The four shadow maps also share the ground in the picture instead of the air before it.

![The same marker over ten pictures: before, now](../shots/play-finds-27-dec/pole-shadow.png)

How much the marker's shadow changes from picture to picture (spread of its darkness): 59% before, 13% now. It still swells by about one point of the map. A map of 8192 instead of 4096 takes it to 8%, but costs 0.44 ms a frame and makes every shadow crisper, so it is not in.

## Checks

- Gate: normal, tight and beginner to sol 300, 0 deaths; build check and save check pass.
- 1,000 people: 1.39 ms a tick (main 1.41). The new shadow shares cost 0.13 ms a frame.

## Fix at the merge

With a night shift on, a day worker whose hours were done left a two-seat machine for the empty seat and came straight back, over and over (on a colony of four with the smelter and digger at night: 59 bursts in 3 sols, none after). Somebody relieved is now left free till bed.
