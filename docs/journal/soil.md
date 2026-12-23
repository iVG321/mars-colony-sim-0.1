# Food and soil: from red dust to black soil (12-23, cloud thread "Grow food from regolith to black soil")

Ivo, 12-23: "I think it should be an inevitable progression of the game, not a simple bonus you tick. We can add fertility system like Manor Lords
(simple soil efficiency multiplier) so when compost is mixed, you increase efficiency. The more waste it gets, the better the soil becomes until reaching
yields of black soil yields here on earth. But it will mean you have to work on the soil for years so we start from regolith (20% yield?) and finish with
fertile soil (100%?)." And: "grow racks but also give them a good stock of food initially ... at least a year of supplies per colonist. Also on colonist
arrival, more supplies like food will be delivered. I don't want the game to have proper greenhouses from the start ... It should be something earned but
also very high the self sufficiency list".

Everything below that is not in those words is Claude's suggestion, and a lever.

## What the player meets
1. **Landing.** 910 kg of food for four (330 in the base, 580 on the pad): a year. Every colonist who lands brings a 250 kg pallet (`earth.json seat_brings`).
2. **Racks.** The grow module opens at once: full yield, no soil, about one person's food. Its stems and leaves go to the waste bin.
3. **Composter** (new, kit on the pad). Toilet solids and leaves in, half as much compost out, the rest breathed off as CO2 and vapour. The heap waits for beds.
4. **Greenhouse**, earned: its node needs the composter and the 40 kW reactor, and its own research. Mars soil is full of perchlorate; the build
   takes 5 kW to bake it out and 150 kg of clean water to rinse it.
5. **Years.** A bed starts at 20% of its harvest. 14 kg of compost a m2 makes it 100%. Only half of what is dug in lasts, as in any soil, and a quarter of the crop's own leftovers. Roofs off, the soil goes from red
   dust to near black and the crop from pale sprouts to a full stand. The card has a SOIL column.
6. **A bigger greenhouse** later: take the old one down and its soil goes back on the heap for the next one's beds.

**WITHOUT EARTH** on the top strip: how many sols the food and the clean water would last if no ship ever came again, and which goes first. "For good" is the aim;
a goal pays for a whole Mars year.

## How it works
- `src/Sim/Soil.cs`: one number a bed building (kg of organic matter), in the mass ledger. Curve in `Laws/Crop.cs SoilShare`, numbers in `laws.json soil_*`.
- Fertility holds the crop's run, so light, water and CO2 fall with the harvest. Full soil is the harvest the greenhouses had before.
- One exponential a bed building a tick. The without-Earth number is measured once a sol.
- Save format 37.
- Look: `game/View/SoilLayer.cs` lays soil and crop over the beds (meshes in `Models.Crops.cs`), one MultiMesh a kind, hidden with the roofs on. The grow racks' potatoes are drawn there too.
  `leaf.gdshader` grows each plant from its own root; poor soil brings up fewer, smaller and paler ones. From 40 m a plant is a few big leaves (`SeenMesh.Range`), and no crop throws a shadow.
- `dev_food` shows the three stages side by side: raw greenhouse, fair grow bay, black farm hall.

## What the runs showed (12-23, on main 0d15a31)
Hint bot, both starts to sol 860: 0 deaths, ledgers balanced. The bed holds about 31% at sol 180, 51% at 300, 67% at 420, 80% at 540, 88% at 660 and 95% at about 765: a bit over one Mars year from raw to black. Without Earth is held down by clean water until the fission plant runs; after that nothing runs out.

The racks are no lead of HALE-9's on purpose. As the first lead they went up at sol 1.25, their lamps emptied the battery at night, and the tight start got its smelter at sol 124 instead of 4: no spares left at sol 390, the scrubber broken, 16 deaths forecast. The goal "Grow 100 kg of food on Mars" brings them up right after the smelter.

1000 crew: 1.7 to 1.8 ms a tick with and without the soil (cloud machine).
