# Robotics kits (26 December 2026)

Ivo: "earth will have sent as a few robotics kits. We can choose (wisely?) where to use them. So we get a few upgrades that we can unlock but for the long run we still have to
manufacture them ourselves on mars." And before it: every first machine is manned; the next step runs alone, not at full speed, and somebody checks on it every few hours.

## What it is
- Two kits lie on the pad of a new colony (100 kg each), one more flies with the ship of sol 52. They are not for sale. All numbers are Claude's suggestions, in data.
- One fits a digger, an ice drill or a smelter. The machine then runs by itself at 70%, day and night. Whoever is free drops by every 6 hours for 20 minutes. From 12 hours without a visit
  it slows, at 24 it stops. A dust storm keeps people in, so it stops then too, about a sol later than a manned one.
- Moving it: half the fitting hours out, the fitting hours in (2 + 4 crew-hours). Nothing is lost, so no click can ruin a colony.
- "Mars-made robotics" does the same for 60 kg of steel and 60 kg of parts, after Machine upgrades.
- HALE-9 brings it up as a step after the smelter. His button opens a card with the machines side by side.

## How it works
- An upgrade like the others (`rounds` in upgrades.json, FORMAT.md). It writes its numbers onto the machine's operate seat; the model compiles them (`OAlone`, `OVisit*`).
- The clock since the last visit is the seat's care (`_oCare`, Staff.cs), so nothing new is saved. It runs only while the machine has work.
- A visit is due work for whoever looks for some (`PickPlant`), ranked right under life support: twenty minutes that keep a machine going for hours. No bookkeeping per person, so it costs
  nothing at 1,000 people.
- For the view and any list of workers: `BuildingSnap.Rounds` (null: a manned machine) and `SeatsToMan` (0 with a kit).

## Steel
- The first smelter's steel all went into spares: the rack read 0 for weeks. Now the shops leave 60 kg on the rack, unless there are fewer than 120 kg of spares (`drain_unless`).
- With steel trickling in, two people stood at the workshop all day for an hour of turning. They now go once two hours of work lie there (`batch_h`, steel and scrap).

## Measured on Ivo's sol 5 save, one run each
| | first 25 kg | steel a sol | battery, lowest |
|---|---|---|---|
| before | 12.0 sols | 3.2 kg | 47% |
| reserve only | 6.7 | 3.6 to 4.7 | 44% |
| and a kit on the smelter | 6.6 | 3.5 to 5.0 | 45% |
| and the four crated panels up | 4.8 | 5.4 to 7.3 | 49% |

So the kit frees two people at once, but steel only comes faster with power to match: the smelter works nights, and industry stops when the battery is half empty.

## Saves
The kits are a new resource, which used to refuse every older save. A resource can now be marked `joined`, as parts could: it stands after the older ones, and an older colony gets what its
start brings. The format stays 37. A ship already on its way in an older save has no kit aboard.
