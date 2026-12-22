# Ice outpost and roads (12-22)

The far ice well, water hauling, worn tracks and the driverless hauler. Serves SOUL.md's "The reward is calm": a job that takes a driver's
days at first ends as a machine going back and forth on a road the colony wore itself.

**The moment you notice it:** the first time the tank trailer comes home with nobody in the seat.

## See it quickly
`play.bat --scenario dev_outpost`: 24 crew, the ice sheet already found, both kits on the pad. Place the ice well (Build, water) inside the blue
deposit, about 1.1 km out, then run at 10x. Not a play start.

![The site: the driver brought the kit](outpost/1-site.jpg)
![Being built](outpost/2-building.jpg)
![The well](outpost/3-well.jpg)
![The way, worn into a track](outpost/4-track.jpg)
![The driverless hauler with a tank of water](outpost/5-driverless.jpg)

## What it does
- **Ice well.** Stands on the buried ice sheet. Its own solar mats and battery melt a pool deep in the ice and pump about 120 kg of clean water a
  sol into its tank. Research it on the tech map (10 lab hours, 2 samples), then the kit comes from Earth or the depot.
- **Field work.** Nobody walks 1.2 km in a suit. A driver loads the kit on the haul rover's trailer, drives out, builds, and is home before
  dark; the next morning they go again. The well stands after 4 to 5 sols. The same trips wipe its panels, bring spares and take it down.
- **Hauling.** When the tank holds half a load, a rover fetches it. It leaves the last tenth of the base's tanks free, so the recycler never stops.
- **Worn ground.** Every pass packs the ground: wheel prints, then a track, then a road. Worn ground is faster and takes less battery, so
  the next trip takes the same line. Ground nobody drives for 10 sols starts to blow over.
- **Driverless hauler.** Comes with its own pad. It only goes where a track leads, so a driver has to wear one first; its card says so while it
  waits. It then takes hauls before the driven rovers do. It drives on through a flare and stops for a dust storm.

## Fixed on the way
- **No vehicle could reach the ice sheet** on 11 of 12 maps: the gaps in its crater's rim were too narrow and too steep. The gaps are now ramps. The
  rest of each map is unchanged.
- **Rovers got stuck at the foot of those ramps** (40 of 422 legs over 40 maps). A stuck vehicle now shunts back and forth until it is lined up:
  0 of 1,072 legs over 100 maps.
- **A vehicle pad could be placed with its open end against a wall.** The ghost now says so and asks you to turn it. This also holds for charging pads,
  and for buildings placed in front of one.
- Wheel marks glowed at night.

## Checked
| | |
|---|---|
| Outpost, 4 maps, 70 sols | well up sol 4 to 5; the driverless hauler's first load home between sols 29 and 38; nobody dead |
| Saves in the middle of each kind of trip | load back equal, and still equal an hour on |
| A dust storm and a flare during it | fine |
| Taking down the pad and the well mid-trip | fine, after fixing a pad that never finished |
| Dig site chain | works as on main |
| 1000 crew | 0.906 ms a tick, main 0.888 |
GATE_ROWS

## HALE-9's check
| | Pressure, O2 | CO2 | Temperature | Water | How you find out |
|---|---|---|---|---|---|
| Ice well | - | - | - | about +120 kg a sol, and life support never waits for it | its card and label; slowing at dusk is normal and raises no row |
| Field trips | suits, as any outside work | - | - | - | the site's line: who is on the way, or why nobody is |
| Driverless hauler | - | - | - | - | "Not out" on its card, with the reason |

## Where the numbers come from
Sourced: the energy to melt and pump (0.63 kWh a kg, from the old game's well), the sheet's depth and thickness, fading tracks (Mars rover tracks
seen from orbit). **Guesses:** the kits' masses and prices (14 and 18 MS on a ship, 25 and 32 at the depot), the crew-hours, the hauler's speed,
the tonnes that make a track or a road, and how much faster a road is.

## Left open
- One well more than covers 24 crew: the base's tanks were full by about sol 70, the hauling stopped and the track began to fade. It is meant for bigger colonies.
- A road takes about 40 round trips, so on this route you will rarely see one with a single well.
- HALE-9 does not suggest the well. A new hint that spends Mission Support can starve a colony much later, so I left that for you to decide.
