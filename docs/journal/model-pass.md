# Model pass (branch task/model-pass)

Job 4 of the queue: every building closer to the painted pictures in `docs/art-target`plainest first. SOUL line served: "a bit proud of my little
base". View only: no rulepricenumber or save change.

New models are in `game/Models/Models.Painted.cs`. Each keeps the plan and size its data gives it.

## Done

| Building | Was | Is |
|---|---|---|
| Kilopower reactor | A blank white wall on a sled | The painting: a footed drumheat pipes round itan umbrella radiator of 24 m² (the data's number) |
| Lander | A plain drum with a stair | The painting: a twelve-sided capsule on four splayed legsflank tanksa ring of windows that light at nighthatch and ladder. Five draws instead of some sixty |
| Cargo pad | A brown square and a lamp | Locked steel plankinga raila hoist with its hook over the cratesa lamp on a mast |
| Charging pad | A brown square with yellow dashes | Fired slabs with wheel tracks and stopsa charger with its lead on a boomsmall markers down the lane |
| Storm bunkervault | A mound with a plain box in it | The painting: a white many-sided portal between hazard platesa wheel on the doora look-out on the crownribbed radiators |
| Galleryunderground complex | A flat box with a rim | One big bank of soil: a lift housetwo portalsrows of glass sun pipes that light up with the roomsventsradiators |
| All machine beds | Mud brown: the dust drowned them | The dust is thrown against wallsnot over decksso steel beds are dark steel (one line in `parts.gdshader`) |
| 40 kW reactor | The same blank walltwice | The kilopower grown: a bigger drum behind a bank of soiltwo umbrellas on its mast |
| Radiator wallradiator field | Dark planks | Framed bays of heat pipes between braced postsa hot header; the field has a pump house with fanspumps and a roller door |
| Battery bank | A white box with doors | The front open on racked cells between copper barseach with its light; screenbreakerfins and a fan |
| CO2 scrubber | Two gold cylinders | The painting: a tall cabinet with a grilletwo drawers and a fat bent duct |
| Gas tanks | Four cylinders on the ground | Bottles two high in a frameoxygen in yellow and buffer gas in tealvalves and a regulator |
| Water tanks | Two drums in a heap of soil | The painting: four balls on braced legsjoined over their topsa lit level gauge |
| Algae tanks | A shed with green panes | Glass columns of glowing green culture in a framea harvest drum and pump |
| Fission plant | An open steel frame over a flat ring | A white head with its drum drives in the bank of spoilfour Brayton engines on cradlescoolant mains east and westthe yellow gantry over ittransformer and control cabin |
| Inflatable habitat | A plain drum with a coloured lid | Cloth bulging between webbing and hoopscargo strapsround portsa hard end capan air pack and bottles outside. Its bunks lie along the wall now (their ends stood out through it) |
| Passage | A smooth half pipe | Cloth between hard hoopsbolted end collarsstrapsportsa cable tray |
| Buried passage | A bank cut off flat at both ends | Soil sloping out all rounda brick arch at each enda vent |
| Workshop | A white barrel with three grey blocks in it | The painting: a square bolted boa roller door with its rampthe orange crane on its cornertrunks. Inside a lathea bench with a vice and a drillthe crucibleshelves of parts |
| Science lab | The same white barrel | The painting: the square boa mast with camera drum and disha weather postthe sample table with its traysa rack of cores. A fume hood inside |
| Wash station | The same white barrel | The square box with high frosted lightswater pipes up its wallsthe warm-water tank strapped down on its roof |
| Gym | The same white barrel | After pressure_shell.png: lapped shells under orange strapstwo extractor fans on its back |
| Common room | The same white barrel | The square box with a wide glass lantern over the tablebig windowsa dishplanters of rocks by the hatch |
| Base1 to 3 | A smooth white blocktwo and three times as tall | A long box with cut corners and a glazed brow like a control tower's; ribshatchesgrilles and panels down its sides. Each added deck stands a step back with a walkway and rail round it |
| Atmosphere processor | A grey crate among loose parts | The painting: a white cabinet open on three gas bottles under a row of screensa filter tower's grillea radiator grillethe vent |
| Supply works | Brown slabs on sticks | A long hall: white sheetssaw-tooth lights that shine at nighttwo furnaces under hoods with stacksmills with screensa gantry with a load on itspares in crates |
| Ice pipeline pump house | A box with a brown lid | A small cut-cornered house with a hatch and a warm windowthe pump and its finned motorthe lagged line going into the ground |
| Slag heap | A brown hill between low walls | After regolith_wall.png: rough blocks in steel brackets with bags along the top; the slag is black glassred where the last ladle wentthe ladle tipped beside it |
| Grow module | The same white barrel | The strapped shell with long slots of violet rack light down both sidesthe feed tank and a fan box on its back |
| Greenhousegrow bayfarm hall | Blank white ends on a brown roll | Windowsribsgrilles and a big fan in both endsstruts along the bank; the farm hall's roof is soiland its gantry no longer sticks out through it |
| Metal shop | An open frame on a brown floor | A back wall of white sheets and glassa slab floorthe furnace's stacka lamp |
| Battery hall | A brown shed over dark slots | A white container against a bank of soilfive open racks of lit cellsfans and finsthe inverter with its screen |
| Ice well | Four postsa drum and a plain tank | A braced derrick with its stringthe hose druma pump housethe tank in ribs and straps with a catwalka filling arm |
| Crew quarters | A smooth drum with a blue slab on it | Real solar panesorange straps with ratchetspipes in clipsan equipment box with a screena ladder |
| Menu pictures | Floors and beds stuck out under round hulls | A finished building's picture leaves its inside outas the game does with the roof on |
| Airlocks | roof coolerstringers and clips along the hullflasks strapped to the flanks; red hatch and suitports kept |
| Storage yard | slab floora two-shelf rack half under a tarpaulinbeams on trestlestrunksstrapped bricksa flask cagedrums and an orange hoist |
| Water works | bolted shed with two strapped stills on its rooffilter flask rackblue condenser coilbanded clean tank (`Models.Plants.cs`) |
| Air plant | blower house with a big fan that turns while it runscolumns with caged ladders and railed decksplate exchangeramine vessel |
| Oxygen works | two rows of foil hot boxes with glowing stacksintake house with a turning fan and filter towercradled oxygen balls |
| Gas works | louvred intake towertwo strapped compressor trains with orange motorstall cold box with gold cold headsmembrane rack |
| Protein plant | fermenters with the broth lit behind glasselectrolyser shedcoiled fat reactordryer and cyclone |
| Food works | long hall with roller door and roof coolerstwo tall fermenters with decks and a bridgecolour-coded pipe rackspray tower |

## Next

In this order: Solar arraythe rest beside the paintings. Then checks.

The square rooms share `CabinHull` in `game/Models/Models.Cabins.cs`: a box with cut corners over the same low walls and doors as every other room. What a
room hangs outside its walls belongs to its roofso it goes away with the roof.
