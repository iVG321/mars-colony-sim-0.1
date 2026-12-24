# Lights round the base at night (branch task/night-lights)

Ivo, 2026-12-24: "the night looks good now. It'd be nice to have some lights around the base like we do on antarctica".

View only: no rule reads them, nothing is saved (format stays 37), nobody builds or pays for them. All numbers are in `data/lights.json`.

## What it does

- **Marker lamps**, a metre high, every 9 m beside the ways from each airlock to the depot, the rover pads, each row of panels and the other
  buildings within 85 m on foot. Never on a wall, cable, pipe, wheel track, a rover's turning ground or a trodden path.
- **A flood mast** at each depot (cargo pad, storage yard) and one where the ships land. Yards within 24 m of each other share one.
- **On at dusk** one after another from the airlock outward, off at dawn. A dark dust storm lights them at noon too.
- **In a blackout** (the battery at its floor, the net stops the `homes` band) they stutter out from the far end home, and the crates on the pad go
  dark with the mast. The base's own windows stay lit: the last of the battery is kept for life support.
- The reactor (it keeps more than 15 m clear) and anything beyond 85 m stand in the dark on purpose.

## How it works

- `game/View/YardPlan.cs`: pure geometry on a worker. One metre grid, a search from the doors toward each place, ways join where that is no real detour,
  corners pulled straight, lamps beside them. Asked again when the layout changes, a ship lands or leaves, and once a sol (new trodden paths).
- `game/View/YardLights.cs`: posts, light and glow, a MultiMesh each. No real lights: `yard_light.gdshader` multiplies what is already on the screen
  inside each lamp's reach, by the depth picture, so ground, crates and people are lit alike and black stays black.
- Its strength goes with the square of the dark, or the pools burn out in a storm at noon.
- `parts.gdshader` got `floodlit`: the crates' own glow follows the yard's power.

## Checked

- How well the ways match the feet: share of the planned ways on ground the crew really trod: 85 % at sol 40, 95 % at sol 60 (saves of the hint bot).
- Night at 1,000 people, 1920x1080: 6.18 ms a frame with them, 6.09 without (measured with 31 lamps; it has 74 since each row of panels got its own way).
- The plan at 1,000 people: 23 ms on the worker (950 before the search went toward the place), 13 ms at 24 people.
- Hint bot to sol 300 on both starts: nobody dead. Build check and save check pass.

## Open

- At 1,000 people the lamps are hard to tell from all the helmet lamps, and the far end of the home row (over 85 m from an airlock's door on foot) has none.
- Along the edges of crates close to a lamp faint marks can be seen from very near (the surface's direction is read from the depth picture).
- No sound for the mast or the going out.

## Pictures and recipes

`docs/shots/night-lights/`: first base from the default view, walking height, 24 people, blackout, a storm at noon.

- Night: `--skip-to 0.62 --speed 0`. Walking height: `--skip-to 0.55 --no-hud --look -14,-5,12,40,7`. Dusk: `--skip-to 0.40 --speed 2`, from 17:51.
- Storm at noon: `--scenario start_4crew --skip-to 15.1667`.
- Blackout: a copy of the start without its Kilopower and with the battery at 0.35 (`--scenario` with a whole path), `--skip-to 0.8`.
- What they cost: `--frame-times yard` at night.
