# Building upgrades (12-23)

Ivo: "playtests found sols ~134-400 dull. Steel and parts pile up and there is nothing left to decide. An upgrade should make the player stop and choose."

## What the old game had
Only in-place tiers (a mk2 over a mk1, 30-80 kg of steel, 4-12 crew-hours). The slots, the local trades and the global ones were notes, never built, and `reference/old-data`
holds no numbers for them. So the effects and prices here are suggestions, and each entry's `note` says so. One rule came over: an upgrade may come near a real limit, never past it.

## How it works
- `data/upgrades.json`, one entry each (format: `data/FORMAT.md`). The slots are in a building's header.
- Fitting is a building site on the building's own spot. The loader makes a job kind for every upgrade and host, so carrying, working, cancelling and saving are the ones sites
  already had. The building runs on while they work.
- Done, the model compiles that building with its parts changed. Nothing is looked up in a tick.
- Taken out, all its material comes back. One for a whole kind stays.
- The give and the cost on the card are worked out from the change itself, so the words cannot drift from what happens.
