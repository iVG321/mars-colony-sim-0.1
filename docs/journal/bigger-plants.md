# Bigger plants: the steelworks and the buffer gas plant (12-23)

Ivo: "we need more steel and also a proper buffer gas plant. The gaps between tiers need to be large enough so as you scale up more and more jobs
are created along with the much higher output."

## What was wrong
From sol 130 on the reactor makes 50 kW and about 17 are used, the regolith heap is full, the bricks pile up, and the steel rack is empty for good:
one smelter makes 5 to 8 kg a sol. The gas works' 26 kg of buffer gas a sol is what 300 people lose to leaks and airlocks, so nothing is left for
new rooms.

## The two chains now

| | Makes | Power | At work | Built from |
|---|---|---|---|---|
| Smelter | 0.4 kg/h of steel | 2.7 kW, 6.75 kWh/kg | 2 | Earth kit, 1.5 t of regolith |
| **Steelworks** | 4 kg/h | 20 kW, 5 kWh/kg | 6 | 250 kg of parts, 1.2 t of bricks, 4 t of regolith |
| Atmosphere processor | 2.6 kg of gas a sol | 1 kW, 9.3 kWh/kg | - | Earth kit |
| Gas works | 26 kg a sol | 6 kW, 5.7 kWh/kg | 4 | 600 kg of parts, 800 of bricks, 40 of polymer |
| **Buffer gas plant** | 250 kg a sol | 48 kW, 4.8 kWh/kg | 12 | 1.5 t of parts, 2 t of bricks, 80 kg of polymer |

Ten times the output for three times the jobs, the step polymer already takes. Neither waits for a base tier. The numbers are suggestions (Claude's),
marked so in the data.

- **No Earth kit.** The old game had no second smelter: it built rows of 1 kg/h ones, from Mars material only, so this one is too. It also keeps old
  saves loading: a new kit would be a new material on every cargo pad, and a save made before it would be refused.
- **Slag.** A ten times bigger furnace fills a slag heap in days. The steelworks throws three fifths of its feed back dry, and its conveyor tips what is
  over 90% of the heaps' room into the pit. That is one rule in `spine.json` (`slag`), and it helps the small smelter too. `drain_vents_only` now holds
  back only what sends *all* it makes out of the colony; before, it would have held the brick press too, for the damp it drives off.
- **Digger.** One digger (60 kg/h) feeds one steelworks (50 kg/h). A second steelworks wants a second digger.

## HALE-9
- Leads to the steelworks as to the reactor and the vault, once the reactors here carry it (`hints.json` `lead_power_share`), and a goal waits likewise.
- When the steel lies there and the parts bench is the slow one, he says so and offers the metal shop or the supply works (`parts_kinds`).
- Offers the gas plant when a room waits for more gas than the depot has to sell. He may now offer a plant whose parts are still being made. Before,
  all of it had to lie in the racks at once, which hold 500 kg of parts, so he never offered even the gas works.
- "Slag heap full" is not said while a steelworks tips it.
- The spares plan and the steel goals count any plant that does the job. Before, once the outgrown smelter was stripped, he bought a new one, placed it
  and stripped it again (seen at sol 204).

![Steelworks](../shots/bigger-plants/steelworks.jpg)
![Buffer gas plant](../shots/bigger-plants/buffer-gas-plant.jpg)
