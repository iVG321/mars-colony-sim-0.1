# Upgrades you can see (branch task/upgrades-you-can-see)

Job 3 of the queue. Every fitted upgrade was the same gold-banded box; now each of the twelve has a model of its own. SOUL line served: "a bit
proud of my little base". No rule, price or number changed, no save change, no new tests.

![The twelve upgrades](../shots/upgrades-you-can-see/upgrades.jpg)

![Everything fitted, from the ordinary playing distance](../shots/upgrades-you-can-see/base.jpg)

## What each one is

| Upgrade | What you see |
|---|---|
| Hard drive | A red finned motor with a fast fan on top, its shaft into the machine |
| Easy gears | An open green gearbox: a big brass wheel turning slowly against a small steel one |
| Loading arm | A yellow arm swinging between its bin and the machine |
| Furnace hood | Brick courses round the hot end, a foil cap strapped over them |
| Brine still | A copper pot still, white salt in a tray |
| Stacked bunks | A dormer with a row of lit windows; roof off, a violet-framed bed over every bunk |
| Second liner | Gold foil quilting, clear of the windows; roof off, foil along the walls |
| Bright lamps | Pink light bars over the beds; roof on, a row of pink roof lights |
| Manned control | A brick control room with a lit window, one more wing on the radiator |
| Dust-shedding film | Panels turn blue-green under a comb of gold wires |
| Deep scrubber beds | Two fat sea-green canisters |
| Quick seals | Lime seals round each suitport and the hatch, lime clamps round the joint |

## How it works

- `data/upgrades.json` has a `look` for each: which model, how fast it moves, and where it stands on each kind of building (`data/FORMAT.md`). A missing
  place or a wrong name stops the game at the start with a line that says which.
- The models are in `game/Models/Models.Upgrades.cs`; `game/View/UpgradeLayer.cs` draws them, one MultiMesh a part for all buildings of a kind.
- The crew put one up like a building (frame, panels, lamps) and take it down the same way. An upgrade for a whole kind shows on the building they fit it to,
  then on all of them.
- What moves does so only while its building runs, and stands still on pause.
- The playing view has the roofs off, so what sits on a room's roof has a smaller copy inside.

## What I chose

- The old game had no look for upgrades except a gold band on the better battery, so there was nothing to bring over.
- One colour a kind (red, brass and green, yellow, brick, copper, violet, gold, pink, blue-green, sea-green, lime), so they are told apart by colour as well as shape.
- Machines have their crew on the west side. Gear beside a machine stands on another side, so nobody stands in it.
- Rooms get nothing outside their walls, because another room may be docked there.

## Checked

- Both starts to sol 300, following the hints: 0 deaths, ledgers balanced every tick, no negative stock. Build check and save check pass.
- In the running game, from a save with eleven of the twelve fitted by real crew: roofs on and off, day and night, the arm and fan moving, a motor coming
  out. The twelfth, deep scrubber beds, was only looked at in pictures.
- 1000 colonists with every upgrade drawn on every building: 5.22 ms a frame against 5.18 without, 23 more draws. That colony has few machines, so
  it says little about hundreds of moving arms.

## Not there yet

- The upgrade card still shows words only, no picture of the thing.
- An arm swings by the clock, not by what the machine really takes in.
- The extra bunks are only drawn: nobody is put to bed in them.
- A tall base (third tier) hides a little of what stands on its roof behind the dish.

## Merging

Clean against main (ab3f9e4), `task/people-that-move` and `task/machines-that-move`. Those two do not go together by themselves: a conflict in `game/Main.cs`
(keep both sides), and then `Ride` is defined twice in `VehicleLayer`: a method from the first, a class from the second. Renaming the method (three lines in
`VehicleLayer.cs`, for example to `Sit`) is enough; all three branches were built together that way.

## Pictures

`--upgrades all` draws every building with all it can take (view only). `--thumb "smelter+hard_drive+furnace_hood"` shows chosen ones on one building, `!`
after the kind takes its roof off, `@40` shows them 40% fitted. `--upgrades all --frame-times upgrades` times them.

## Review (cloud), 12-23

- Workshop with the roof off: the motor and the gearbox stood against the near wall and only their tops showed. Moved into the room (`data/upgrades.json`).
- Checked on main with the moving people and dismantling: both starts to sol 300 with nobody dead, build and save checks pass. Upgrades vanish when
  their building starts coming apart.
