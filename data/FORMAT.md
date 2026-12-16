# Data format

New data starts here, in the new shape. Old numbers and NASA sources are in `reference/old-data/`: copy a number across with its source note when a building needs it. Do not copy old fields that carry rules (keep lines, gates, advice keys, inspector rows).

## spine.json

The solver's rules: band order, battery floors, `min_load` default, bump size, store targets. See the file's own notes.

## Buildings: one file per family, `data/buildings/<family>.json`

Each building is a **HEADER** and a list of **PARTS** (ARCHITECTURE.md section 2).

```json
{
  "solar_tile": {
    "header": {
      "name": "Solar tile",
      "footprint": [2, 2],
      "clearance": 0,
      "ports": ["power"],
      "build_cost": { "crates": 1, "crew_hours": 2 },
      "unlock": "start",
      "model": "solar_tile",
      "source": "where the numbers came from"
    },
    "parts": [
      { "part": "generator", "law": "solar", "rated_kw": 1.0 },
      { "part": "wear", "life_sols": 3000 }
    ]
  }
}
```

- The **header** is for placing, building and drawing. The solver never reads it.

Header fields for placing and building (all optional except `name`, `footprint`, `model`):

| field | meaning |
|---|---|
| `clearance` | The ring in metres no other footprint may enter, measured edge to edge. A number, or `{ "all": m, "homes": m, "same": m }`: `all` against anything, `homes` against pressurised homes (the base, habitats), `same` against its own kind. Two buildings keep the larger of their two rings. The ghost goes red and names the blocker ("too close to Wind turbine, needs 80 m"). |
| `docks` | Ports where it may touch another building: `["e", "w"]` (sides of the footprint). Two buildings may touch only where both dock; nowhere else. |
| `build_cost` | `kit_kg` (the kit's mass, crated on the pad), `crates` (how many crates it comes in), `crew_hours` (the work at the site), `crew` (seats at the site), `power_kw` (tools while building). With no `kit_kg` the kind cannot be built or taken down. |
| `build_note` | Where the cost and ring numbers came from. |
| `menu` | Build-menu group (`food`, `power`, ...). No menu: not in the build menu. |
| `blurb` | One line for the build menu card. |
| `unlock` | `start` = in the menu from sol 0. |

A placed building is a **site**: it stands in the layout as under way, with a kit store and work seats. Crew carry the kit from the pad (`crew.json` `carry_kg` a trip, `crate_load_min` to load), then work the seats; tools draw `power_kw` in the construction band. Taking down is `spine.json` `construction.teardown_share` of the build work and puts the kit back on the pad. Pressurised kinds and homes cannot be taken down. In a scenario, a building with a kits store (the cargo pad) may carry `"kits": { "<kind>": count }`: that many kits of each kind, crated on it at sol 0.
- A **part** names one of the 12 parts and carries only numbers and a law name. A part may give its own `band` (default: the building's family band) and, for a converter, its own `min_load`.
- No behaviour flags. If a building seems to need a rule, it is a solver rule in `spine.json` or a new law, and Ivo decides which.
