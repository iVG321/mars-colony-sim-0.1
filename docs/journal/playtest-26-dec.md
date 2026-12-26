# Six fixes from the playtest of 26 Dec (branch task/playtest-26-dec)

1. **Build first.** All sites are one queue: what the player marked with "Build first" (F), the last pressed on top, then "Priority up", then the oldest. Power bands no longer order it. Repairs of an equal or higher band still go first. A marked site ranks as a home (`spine.json` `band_of.build_first`), so work seats of life support still beat it. Power for tools and materials still go by band. Sites a rover has to serve are not in the queue. The tags say "Nr 2 · Oxygen unit 0%" once there is more than one site.
2. **Atmosphere processor** is Air 1, open from the start. Air 2 opens from any Air 1 maker that has run. So Air 3 can open without an oxygen unit, but it still needs the lab and Mars-made material.
3. **Orders in the dark wait for first light.** Found: Survey, a drawn route, drive there (right click), Send a rover to a site, Clean panels. A survey or a trip to a known site that is too late today waits for the morning too. "Stay home" (H) calls it off. Left alone: HALE-9's core button is not offered at night (the order of the steps is still being decided).
4. **Build cards**: `waits` in a building's header (FORMAT.md). Amber: it does nothing until that is here. Green: it works at once, and where it comes in the chain. The line goes once one of `until` is here.
5. **Loading**: the sim still hands the load over at the start and takes `crate_load_min`. The snapshot says when they are done (`LoadedS`); until `lift_s` before that the view has them on their knees with empty hands.
6. **Money** is written by the pattern in `resources.json` (`"$#M"`), the first step's reason no longer blames a full battery.

Saves: format 37 as before. New: a standing line per marked site, and `_vDawn`, which a save may lack.
