# Upgrade tiles (31 December 2026)

Ivo: "I want the upgrades folded next to the building card with their own glyphs instead of text", and they stay visible so the player can see ahead. Models that change with an upgrade come later.

- Data: `Deck.Tiles` (src/Advice/DeckTiles.cs) makes a tile of every upgrade in data/upgrades.json that fits the building, the next tier first. Nothing is written per building.
- View: `UpgradeBoard` (the tiles), `UpgradePlate` (the plate over the open one). Sizes and colours: data/console.json "upgrades". The old UpgradeCard is gone.
- Pictures: game/art/upgrades/ID.png, cut from Ivo's sheets. An upgrade without one has its name on the tile. suit_rack, long_table, spring_beds, dirt_bank, sauna and table_football have pictures but no upgrade here yet.
- States: green lights fitted, blue filling while the crew fit it, orange while it comes out, dim when it cannot go on now, a padlock when it waits for research. Amber edge: its plate is open.
- With several buildings picked there are no tiles: pick one alone, as before.
- In a small window two lists share one panel, and a plant with many goods leaves its photo out. The workshop's Condition list has no room beside five goods and the tiles; it is under Details.

Pictures: docs/shots/upgrade-tiles/.
