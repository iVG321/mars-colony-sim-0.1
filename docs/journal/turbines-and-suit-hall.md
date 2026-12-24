# Turbines for thin air, and a suit hall (branch task/turbines-suithall, 24 Dec 2026)

Ivo: "Something for the progression list - bigger suitports. ... Also the wind turbines model seems a bit optimized for Earth atmosphere. ...
More spokes or even vertical axis spiral turbines? It just looks off to me". And: "Currently we only have 1" (kind of suitport).

Serves "Watch the base grow and your design hum" (SOUL.md). Noticed: the first turbine that goes up, and the morning rush at the door of a big base.

## Turbines (looks only, no power number changed)

- Models.Wind.cs. The kit turbine (`wind_turbine`) has its own model name now, `wind_spiral`: three wide sails wound round an upright shaft on a
  short guyed mast. It sweeps the same area as the disc its numbers came with (14 m wide, 26 m tall), worked out from `rotor_radius_m`.
- The tall turbine and the wind plant keep the model `wind_turbine`: six broad blades (they were three thin planks), a gearless head, and a lattice
  tower instead of a tube; the data had called it a lattice all along. The wind plant shares it because it is the same family, only bigger.
- The turning axis and pace: data/machines.json `wind_spiral` (about y, 0.6 of a disc's pace: such sails run slower against the wind).

## Suit hall (`suit_hall`, data/buildings/life_support.json)

| | Kit airlock | Mars-built airlock | Suit hall |
|---|---|---|---|
| Suitports | 4 | 6 | 12 |
| Footprint | 4 x 3 m | 4 x 3 m | 6 x 9 m |
| Build | kit 1,200 kg | 600 kg parts, 60 polymer, 1,200 bricks, 30 h | 1,000 kg parts, 100 polymer, 2,000 bricks, 50 h |
| Opens with | landing | Steel | Metal shop |

- Each step up the ladder costs a little less per port, but the hall is a real room: 115 m3 to fill with air and up to 3.6 kW to keep warm.
- Cost, size and the box on the map are Claude's choice (levers).
- Sim: one change, in `Walk.Spot`: at a bank of more than six ports people walk to its whole width instead of the middle metre. Smaller locks as before.
- View: `"waiting_room": 1` in the special makes a lock a hall: people wait inside it, and its roof comes off like any room's. LockLayer's changes are
  small because task/night-lights touches that file too (it adds one method, `Doors`, right before `Build`; so does this branch, `Hang`: keep both).
- Quick seals fit it too.
- The menu pictures of all three locks now have suits on their ports (LockLayer.Hang).

## Checked

- 200 people, one lock, the first 4 sols (dev_200crew, the lock swapped, the pads moved 2 m out to make room), average wait for a free port per trip:
  kit airlock 107 min, Mars-built airlock 14.9 min, suit hall 0.2 min.
- 200 people with their old kit airlock build a hall from stores on a home's side hatch (6 sols, `--place-auto suit_hall`): it stands after about
  three sols, then takes two trips in three; the wait at the old lock falls from 111 minutes a trip to about 5. Nobody dead.
- Hint bot to sol 300 on both starts: nobody dead. Build check and save check pass. No save format change.
- In the game: both turbine kinds turning, morning rush at the hall, roofs off, its card, the build menu.
- Not measured: frame times (Ivo was playing).

## Open

- HALE-9 does not suggest the hall. A queue makes it suggest quick seals, as before.
- The hint bot never gets big enough to need the hall, so no run from a landing has built one.

## Recipes

- Runner copied elsewhere needs `data/` in a folder above it.
- Pictures of a kind by itself: `--play --skip-to 0.11 --speed 0 --thumb suit_hall` (`suit_hall!` with the roof off, `@30` as a site, `+quick_seals`).
