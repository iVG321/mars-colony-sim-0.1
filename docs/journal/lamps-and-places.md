# Lamps and places (26 December 2026)

Ivo on the bars: "more oldschool with a faint backlight that lights them up from the inside", longer sideways, and "Make sure they light up and dim down slowly like an old bulb light".
On the Workers tab: "a nice big icon with clear visual indication as to whether that spot is taken or not", in "the rugged rubber button UI style". On sites: "i wish I could set colonists on
construction sites the same way i can in the digger now", "maybe hauling and working could be alternated within the same job?" and "So i know if want one person working on it longer or 2/3/4
people for faster job".

## Bars
- `LedBoard` lies over a panel that draws its own rows; `LedMeter` is the same for a panel made of nodes. One texture sheet, one draw per lamp. Sizes and inks: console.json `led`, `lamp`.
- Each lamp has its own warmth (`bulb`: 0.25 s up, 0.6 s down, redder while cool). It runs on real time, so a paused game still fades. At rest nothing is redrawn.

## Places
- `Deck.WorkersAt` (DeckSeats.cs) lists a building's places, `SeatBoard` draws them. Up to 4 stand in one row with names, more in two rows; the panel grows wider, never taller.
- Click a free place: pick who. Right click: close it, or let its person go. A small plus on a face: they are here by their own choice and the place can still be given.
- A machine with a robotics kit has no places: its card shows the last visit.

## Building sites
- A site has the same places, 4 at most (`site_places` in crew.json; more where the cost asks for more). On auto nothing changed: as many builders as the cost says, and others carry.
- Once the player sets a number or names somebody, the site is its own people's alone until it stands. They fetch and build by turns. With nothing to fetch they help elsewhere and come back.
- Everyone past the cost's crew builds at 60% (`site_crowd_share`): one person is the thrifty choice, four the fast one.
- The number and the names sit in the plan's own lists under `site:` and the building's id, so the save format did not change.

## Measured, a smelter from sol 3 of a real save (4 people)
| builders | sols | |
|---|---|---|
| auto | 3.1 | up to 3 people at once, all 4 had a hand in it |
| 1 | 4.2 | nobody else, all the way |
| 2 | 2.2 | the other two dig meanwhile |
| 3 | 3.8 | too few left to dig: it waits for regolith |
| 4 | 3.8 | the same |

So more is not always faster: the smelter eats 1,500 kg of regolith and somebody has to dig it. The card says what is still short.
