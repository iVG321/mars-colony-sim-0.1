# The buffer gas squeeze (12-23)

Ivo, 12-23 00:40: "I was just thinking of mentioning bringing the buffer gas squeeze back!" And: "Hang on HOW does a room bring its own air?"

## What it does
- A new room stands empty behind shut hatches and fills from the colony's own tanks. It opens near cabin pressure, and only then do its bunks count.
  It is the old shut-room machinery (`LayoutEntry.Shut`, Mothball.cs, the refill in Hull.cs) with a `New` mark.
- About 0.43 kg of buffer gas and 0.25 kg of O2 for each m3: crew quarters 51 + 30 kg, a bermed vault about 400 + 235 kg.
- New rooms fill one at a time, oldest first. They never take buffer gas out of the rooms people live in, leave the tanks a reserve, and draw the
  cabin's O2 no lower than a floor (`people.json` new_room_keep_n2_kg, new_room_o2_floor_kpa).
- An upgrade (T1 to T2 base) is lived in, so it can't stand shut. Its extra air is piped in while it is built: buffer gas from the tanks, oxygen from
  the cabin as fast as the O2 machines make it good. The work goes on meanwhile; it opens only with the air in.
- The build card has "Air to fill it": what the room takes and what the tanks can spare, red when they can't.

## The ways out
Cylinders or a gas tank from the depot, an atmosphere processor (2.6 kg a sol) or a gas works (26), or "Close up" on a room that can wait: its air goes
back to the tanks. HALE-9 names them when a room waits longer than `hints.json` gas_wait_sols, and buys gas before the kit of a home the tanks can't fill.

## Numbers (all in data, all placeholders to tune)
Normal start 90 kg of buffer gas and 40 kg of O2, tight start 75 and 40. Depot: 4 cylinders, 2 more a ship, and a 150 kg gas tank (22 MS).
Save format 31.

## Good to know
- The base's O2 tank is empty for most of the game (the O2 feed prefers it to the generator). Anything that waits for a load of bottled O2 waits for
  good. The first version hauled an upgrade's oxygen in cylinders and hung on exactly that.
- The forecast leaves out what new rooms took from the tanks: a one-off is not a leak.
- On the tight start's second ship (sol 120, a dust storm, battery flat) four people sleep crowded in the base for about 8 sols: the spare quarters have
  their air but stand cold, and a cold home takes nobody. That is the old rule (an empty room's warm-up must not take lived-in rooms' heat). Warming it
  as life support was tried and taken out: with the scrubbers already short of power it adds load at the worst moment. The cure is power, not gas.
