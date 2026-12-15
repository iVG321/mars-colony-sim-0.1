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
- A **part** names one of the 12 parts and carries only numbers and a law name. A part may give its own `band` (default: the building's family band) and, for a converter, its own `min_load`.
- No behaviour flags. If a building seems to need a rule, it is a solver rule in `spine.json` or a new law, and Ivo decides which.
