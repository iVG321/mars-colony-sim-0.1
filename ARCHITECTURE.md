# Architecture

The rules every change follows. Small, boring, obvious. Decided by Ivo on 2026-12-15, after the old game's decision rot (see `docs/background/`). If a change needs to break a rule here, stop and ask Ivo first. Do not work around it.

## 1. Layers

Each layer is one C# project. The project references enforce the arrows: a layer that is not on the list cannot even see the other one. `Directory.Build.targets` fails the build if someone adds a forbidden reference.

| Layer | Job | May reference |
|---|---|---|
| **Data** | Building definitions: a **HEADER** (footprint, clearances, ports, build cost, unlock node, 3D model; the solver never reads it) and **PARTS**. Plus `spine.json`. | nothing |
| **Laws** | A short, named list of physics (solar, electrolysis, fission...). Pure functions: numbers in, numbers out. | nothing |
| **World** | The map: terrain generators (craters, ridges, dunes, boulders, outcrops, scarps, rubble), later fog cells and deposits. Pure functions of (seed, `data/world.json`), baked once when a colony is made or loaded; nothing per tick. Saves store the seed (plus fog/survey bits, dug amounts and the level each building's ground was dug to), never the baked map. `Land` lays those levelled pads over it, recut only when the layout changes. Approved by Ivo 2026-12-20. | Data |
| **Plan** | Player orders, bumps, band order. The only place intent lives. | Data |
| **Snapshot** | Read-only pictures of the colony, the forecast and the cut record. | Data |
| **Solver** | Dumb. Runs once per tick. The **only** thing that cuts. | Data |
| **Sim** | Owns the state and runs the tick phases. | Data, Laws, Plan, Solver, Snapshot, World |
| **Forecast** | Runs the same solver ahead on a copy. There is no second formula anywhere. | Data, Sim, Snapshot |
| **Advice** | Why cards and advice. Read-only: it cannot reference anything that writes. | Data, Snapshot |
| **Host** | The one door. Hands out snapshots, takes orders. | Data, Plan, Snapshot, Sim, Forecast, World |
| **View** (Godot, `game/`) | Reads snapshots, sends orders to Plan. Draws the map. | Data, Plan, Snapshot, Advice, Host, World |
| **Runner** | Headless runs: bots, tick budget, why lines. | Data, Plan, Snapshot, Advice, Host, World |

## 2. Parts

Every building is a HEADER plus a list of these 12 parts:

Converter, Generator, Store, Conduit (the solver's edges: cables, pipes, tubes), Air volume, Heat, Shield, Place (sleep, mess, wash, heal...), Work seat, Wear, Sensor (safety trips), Drive.

- A **construction site** is a temporary Store with a target plus a Work seat. The solver fills it like anything else. There is no build allocator.
- **Specials** are fenced: the airlock cycle and vehicle trips. They post wants to the solver and never cut.

## 3. Tick

`inputs -> solve -> apply -> observe`. Nothing runs outside a phase. Code order never decides who wins.

## 4. Solver rules

- Per resource: sum supply, sum demand, fill by **priority bands**: life support (locked on top), then homes, food, industry, research.
- Equal share within a band. Record who got cut, by how much, and why. No lookahead.
- The player can bump one building up or down **one** band. Priority is per part; the bump moves the whole building.
- **Safety trips beat everything**, life support included. A sensor only cuts its host and raises an alarm. It never asks for power.
- Each converter has `min_load`: 0 throttles fully, 0.4 runs at 40-100% or is off, 1 is all or nothing.
- When machines alike in everything cannot all run, the older building's does (Ivo, 2026-12-25). Age comes from the building's id, never from the order of a list.
- The battery is one Store with a reserve floor per band. Emergency packs are not part of it.
- Old "keep lines" become plain store targets, filled by priority.
- Rover charging is life support, spares are industry, research is at the bottom.
- **All spine rules live in `data/spine.json`**: band order, floors, what the power switch of the base makes of them (`battery.modes`), `min_load`, bump size, store targets. The economy view reads the same file. Ivo changes rules while testing by editing numbers. The only hard-coded rule: life support is on top.

## 5. State

Plain arrays per part type. One owner per field. Generic saves. No statics, no hidden latches, no pending flags.

## 6. Colonists

- Every colonist is a permanent person: always a body and a position, a name and their own needs. Never spawned or despawned.
- Needs are bulk arrays. A new need (hygiene, fitness...) is an extra column.
- Cost control: a staggered rethink every few seconds, shared path and flow maps to common places, cheap but honest off-screen walking (real travel time, no teleports).
- No separate story crew. Everyone is named and clickable (Prison Architect feel); stories come out of the machine through the why card.

## 7. Guards

- **1000 colonists** with all their buildings is the top requirement. Check the tick budget early and often.
- **Rot watch:** 3 fixes in one area means stop and rethink with Ivo.
- Quick bot batch, main vs branch, before merges (once bots exist).
- Tests only for real breakage: crashes, broken ledgers, negative stock, saves not loading. Never golden, byte, balance or wording tests.
