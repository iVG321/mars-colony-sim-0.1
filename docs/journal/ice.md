# Ice and water supply (task/m1-ice, 12-19)

Ported from the old game as numbers and design only (old repo = quarry). No vehicles yet.

## What is in
- Ground patches as data (`data/ground.json`, scenario site `ground`): one fixed patch of shallow icy ground east of the base. A building with `sits_on` must stand wholly inside a patch of that kind; the ghost says why when it doesn't.
- Ice drill (2.4 kW, one crew seat by day, 100 kg/h icy soil in, 7 kg/h ice out, tailings vented) -> ice bin 500 kg.
- Ice melter (0.58 kW, 3.5 kg/h ice -> 3.465 kg/h clean water). 0.149 kWh/kg melt (483.5 kJ/kg from -80 C, 90 % heat use) + pump; the old game's 0.49 kWh/kg included purification we don't need for shallow ice going to clean water. Sized so the ice bin carries the melter through the night.
- Second water recycler (life support band) and a water tank farm (1,000 kg clean, 250 kg dirty).
- Spine `fill_to_frac_by_band`: food/industry/research-band makers stop at 90 % of the clean tanks, so landed Earth water and the base recycler always have room (HALE-9: nothing starves the base recycler, dirty water never piles silently).
- Assumptions marked in data: ice share 7 % (Phoenix/SWIM range), deposit finite but not counted down yet (~50 t of water).

## Numbers (tools/economy)
Before (main 5ba6f98): 22 crew imports 18.5 kg/sol clean water; 50 crew "Dirty water piles up 101 kg a sol" and "Clean water 90 a sol short"; 300 crew 1,341 short.
After: no water rows at any crew size up to 1000. 50 crew runs 1 drill, 1 melter, 2 recyclers; 1000 crew 4 drills, 5 melters, 13 recyclers.

## Runs (Release runner)
- start_4crew and start_tight to sol 100: 0 deaths, ledgers balance, no negative stock.
- dev_24crew (24 crew, grows to 28 at sol 125) with the chain placed: 150 sols, 0 deaths, clean water held at its 90 % line (4,590 kg), dirty 0.1 kg. Without the chain all 24 die of thirst by sol ~50.
- Carry-overs seen at 24+ crew, not water: buffer gas runs out ~sol 150, spares run low, airlock room runs hot.
- 1000 bench: +~0.05 ms/tick. That is the cost of one more resource (every resource gets a net on every site, used or not); a dummy resource on main costs the same. Follow-up idea: skip nets with no store and no demand.
