# Free pass, part 1: the picture (12-22)

Ivo: "it need massive amounts of polish pretty much everywhere, including the graphics", "everything is jagged right now and almost no lights on
buildings at night ... I want something that feels alive", and on the old game's footprints: "it gave the colony soul".

SOUL lines it serves: "a bit proud of my little base" and "The reward is calm. Watch the base grow and your design hum."

The engine is untouched. One sim addition: the foot map (`src/Sim/Footpaths.cs`, save format 29), a picture that changes no rule.

## What the player notices, and when

| When | What |
|---|---|
| The first second | Smooth edges (4x MSAA), the old game's sky back (butterscotch day, blue sunset, stars and both moons), rust ground with pale dust and dark sand in it |
| The first walk outside | People walk instead of sliding, each in their own colours, and leave boot prints, left and right |
| The first evening | The light goes gold, then rooms light up as people come home and go dim when they sleep. Beacons blink. Helmet lamps cross the yard |
| The first building site | Sparks where someone welds. A finished plant lets off gas while it runs and stops when it stops. The hamster wheel turns while it runs |
| Sol 2 to 5 | The yard round the base is scuffed; a line shows where they always walk |
| Sol 20 and on | That line is a path. Later it is a road |

## How it is done, so it stays cheap

- **Lights are not lights.** Windows, lit rooms, floodlit walls and lamps are emission in one shader (`parts.gdshader`), driven by each building's
  own state: `r` is power and whether anyone awake is inside. The light on the ground is one texture for the whole base (`BaseSheet`), baked on a
  worker when a room changes. The old real lights per room (small colonies only) are gone. The cost does not grow with the base.
- **Detail without meshes.** Panel seams, rivets, dust, streaks, earth banks and the stencilled numbers come from the model's own metres in the
  shader. No model gained a triangle. It fades by pixel size before it can shimmer.
- **People** are still one mesh per part for everyone; `crew.gdshader` swings the limbs.
- **Boot prints** are a ring of 6,000, view only. What lasts is the sim's 1 m foot map, which takes over as they fade.
- **Dust, vapour, sparks** (`FxLayer`) are one pool of 900, only near where the camera looks. They stand still on pause.

## Fixed on the way

- A loaded, paused game showed the whole plain as worn road until time ran: the wear map was switched on before it had arrived.
- `play.bat` imports pictures whenever one is newer than the last import, not only on the first run (the black boxes after a pull).
- Toasts lie under HALE-9's lesson, the keys window and the confirm card; with the menu open they sit at the foot of the screen.
- Goal names wrap where there is height for it instead of being cut. The timing text over 50 colonists is gone (F3 shows it).

## Numbers that are my picks

The foot map's `foot_*` rules in `data/vehicles.json` (prints after 4 walks, a path after 28, a road after 280) and everything in `ViewStyle`.

## Second round: towards the painted pictures

Ivo picked the painted menu pictures as the target for the real models (12-22, 19:49, "Sounds good"). They are kept in `docs/art-target/`.

- `MeshMerge` gives every box and cylinder the place of its edges, and real bevels to anything cabinet sized. `parts.gdshader` uses that for
  whole panels per wall, bolted frames, paint worn to primer at the edges, rust runs and grime. No textures.
- Soil caps and banks are soil now (they were smooth brown) and slide out into a bank. Flickering ends on the greenhouses are fixed.
- The science lab drew as a plain grey box: its model was never plugged in. It is now.
- Rovers have seats, a roll cage, rocker arms and wheels with cleats; rovers and wrecks share the buildings' paint and dust.
- Every card picture is taken from the real model with one camera and light: `tools/thumbs.sh GODOT OUT`. Ten painted pictures and two toy ones
  that nothing used have left the game folder.

## Checks

- Both starts to sol 300, following the hints: 0 deaths, ledgers balanced. Build check and save check pass.
- 1000 colonists, simulation: 2.0 ms/tick on this branch, 2.0-2.8 on main, in turn on the same slow cloud machine. No extra cost.
- On Penka (RX 6800, about 1080p) before the third round: 340 fps against main's 454 on a normal colony, 43 against 50 with 1000 crew.

New switches for pictures: `--no-hud`, `--then-skip SOL`, `--tick-rate R`, `--drive ID:x,y;x,y`, `--look X,Y,DIST,YAW,PITCH,FOV`, and `--speed N` with `--load` and `--shot`.

## Third round: what the graphics card showed

- Rovers were some 140 loose parts each, every one drawn again for each shadow. `BuildingLayer.Weather` bakes the plain parts of a loose model
  into one mesh.
- All 1000 colonists were drawn whole, wherever they were. `CrewLayer` now writes only who can be seen: not under a roof, not a pixel or two
  far off. 8.9 to 4.4 million triangles in the 1000 crew view, same picture. The bevels were never the cost (0.3 %).
- `PerfLine` prints draws and triangles, so this can be checked without the card.
- Heads: the indoor figure's head lay on the floor at its feet (its mesh was centred on nothing). It sits on the collar now.
- Weather stays outdoors: no rust or grime on floors and furniture. Port hatches have a steel collar, a pale door and a porthole.
- Each vehicle has its own card picture, and a pad that comes with a vehicle shows the vehicle.

## Fourth round: 1000 colonists again

Penka still measured 42 fps with 1000 colonists. Counted this time before touching anything (`--press "wait:4;count"` lists what the triangles
belong to): 11.4 million seen and 20.8 million in shadows, nearly all of it buildings and the suits hanging on the airlocks. Godot culls a
MultiMesh whole, so with one base in view all 250 were drawn, once more for each of the four shadow maps.

`SeenMesh` sends only the copies the camera can see, or whose shadow it can. Buildings, airlock suits and colonists use it. 32.2 to 7.1 million
triangles in the `play-1000.bat` view, the same picture.

## The first ten minutes

- Title screen: no window in the middle. The start base at dusk on the right, the name and plain words on the left. Continue comes first when
  there is a save; without one, Continue and Load are not shown. The pause menu keeps its window.
- A new colony opens with a 12 second shot (`Opening.cs`): the base close and low at first light, then up and round to the playing view
  while the morning comes up and the roof comes off, three lines of text. The clock
  runs under it, any key or click ends it. Map rings, names and the console wait for it. `--play --opening` shows it.
- HALE-9 opened every game with "First ship arrives sol 52, no bunks: 8 deaths by sol 117". While that is only a plan it now says who comes, when,
  and what they need. It turns back into the loud line at the same point as before; the strip's crew tip counts the deaths all along.
- "5 need you" reads "5 to look at" while nothing in the list is a warning. The scouting tip waits for HALE-9's lessons to end.
- `CameraRig` moves before `GameSession` draws (`ProcessPriority`), so `SeenMesh` picks for where the camera is, not where it was a frame ago.

## The ground (PR 31)

- `ground_regolith_sparse_03.jpg` had one big boulder painted flat into it: a dark blob every 7 m, the "faint repeat pattern". The rocky picture had
  grey ghosts of the same stones. All four are cleaned, have no broad light and dark of their own, and repeat only every 7 m instead of 3.5.
- Loose stones and rocks are cut blocks with hard edges, dust on top and bare rock on the sides (`Stones.cs`), where they were smooth balls. They
  lie in drifts, mostly small with a few big, and with broken bits round every bigger rock.
- Wind ripples in the thick sand (`ground.gdshader`), never on trodden ground.
- Lighter to draw: a pebble is about 15 triangles, was 48; the smallest stop at 400 m; rocks under 0.9 m use the pebble's shape; the metre squares of
  levelled ground stop at 450 m. A wide lens brings all of that nearer (`TerrainLayer.Ranges`).

## 1000 colonists: a fast and a slow spell

Penka runs the 1000 crew view at 46 to 50 fps, then at 100 to 150 for a while with nothing changed. So a single row of `--frame-times` proves
nothing: `why` pointed at the ground material, and the next run took it back. `--frame-times fair` goes round a short list eight times and gives the
middle of each; with `--gpu-profile` before the `--` it lists every pass of the card, also those Godot's own print leaves out (its passes added up to
13 ms of a 20 ms frame). Not solved yet.

## Bugs from Ivo's play, 12-22 evening: how colonists walk and wait

- They walked backwards: `CrewLayer.Place` turned every figure half round. The visor, hands, helmet lamps, carried crates and weld sparks all sit
  on the figure's +z, so now they lead.
- Steps are 1.6 m outside and 1.15 m indoors (were 0.75), with a float between: a little over two a second at 1x. At 3x, 6x and 10x the legs draw one
  step for every 3, 5 or 9. How fast they really move is unchanged. Every walk is a whole number of steps, and a print lies under the foot that made it.
- They keep facing the way they came (it was a fixed angle per person), turn over a moment, and only wave their hands at real work. Waiting is
  looking round, shifting weight, and now and then reading the wrist, each in their own time (`crew.gdshader`).
- The green target ring goes once they stand on it. Boot prints are filled soles, not outlines. The painted gravel has no more black crescents.

## Suitports you can follow

Ivo, 12-22: "Oh i love the suit port definitely! It's just that the game doesn't really show you this."

- A cycle is now something to watch (`LockLayer.Suited`, on the sim's own cycle time): the suit takes its wearer's colour, the lamps come on, it
  unclips, steps down to the pad, and leaves its ring bare until they are back. Coming in is the same backwards. The sim's lock is untouched. When
  the game runs so fast that a whole cycle falls between two snapshots, the ring is only filled or emptied.
- A suit with nobody in it: grey bands, dark visor, no lamps, head down, arms and knees slack (`limp` in `crew.gdshader`).
- The landing, steps and rails are gone from the side door, because nobody uses it. It is a red emergency hatch with its ladder folded away.
- HALE-9 explains it once, when somebody first climbs into a suit. `lessons.json` has a `when` for lessons that wait for their moment instead of
  standing in the row of first lessons. It is one more word in `Loader.cs` and `Deck.Now` for each new moment.
- The airlock's card has a line on it, and how many ports are in use, who waits and how long a trip through takes.

## Closer to the paintings, step 1: people, rooms, building sites

Side by side with `docs/art-target/` the worst gap was indoors: blank boxes, and people with no faces.

- **People** (`Models.Crew.cs`, `crew.gdshader`): one mesh a figure, with a painted face (it blinks), five hair styles, beards, overalls with a
  zip, pockets and patches, suits with pleats and dust. Anybody under 26 px tall, and every shadow, uses a lighter version of the same figure.
- **Rooms** (`Models.Furniture.cs`): chairs, laid tables, a galley, desks, lockers, bunks, showers. A surface of 0.12 is a screen, and
  `parts.gdshader` draws what it shows (a graph, bars, a plan or text), each with its own number.
- **Who sits where** (`Rooms.cs`): models list their chairs, beds and desks (`Model.Places`); the view hands them out and walks people over. View
  only: the sim still has its few standing spots. Somebody asleep with no free bed on this deck is on another deck, and not drawn.
- **Building sites.** Ivo, 12-23: "look at this wallpaper on the ground though". A site was the finished building squashed flat. Now nothing is
  stretched: the model stands at its real size and the shader decides which of it is there. Pad, stakes and strings first; to 50% the frame (ribs
  and stringers on a 1.2 m grid, worked out from any model, so no kind needs its own); to 95% the panels, in primer when new, earth last; then the
  lights and the number. Taking down is the same backwards, and an upgrade's sheets go over the old ones. It is a second build of
  `parts.gdshader` (`#define SITE`), so finished buildings do not pay for the `discard`. Builders stand at the edge being worked on (`Rooms.Yards`).
- **Boot prints** multiply the ground, as wheel tracks do, once per spot (stencil 8). Lit prints glowed in the solar panels' shadow (Ivo, 12-22).
- To look at a stage: `--thumb crew_quarters@25`, or `thumb:KIND@50` in a `--press` script.
- Cost at sol 300, same view: 1.05 million triangles seen (was 0.99), shadows the same, no more draws. Not timed on a real card yet.

## Closer to the paintings, step 2: rovers, crates, machines

- **The kit's sheet metal** (`Models.Kit.cs`): the coloured stripes that ran round everything read as toy plastic. A hull is now plain sheets
  between dark frames (`HullFrames`), with a slim band in its category's colour, framed windows, and something on its roof (`RoofGear`).
- **Rovers** (`Models.Rovers.cs`): one form per rover in the data, built from its size. Suspension arms, cleated wheels that turn with the
  distance driven, guard plates, lamps, and suited people in the seats. The load is drawn on the bed: soil, a water bladder or crates.
- **Machines** (`Models.Works.cs`): digger, smelter, polymer plant, press, recycler, ice drill, melter, tanks, soil oven, metal shop, oxygen units and
  the solar tile stand on steel beds with tanks, pipes, louvres and hoppers. The helpers (`Bed`, `Pipe`, `Tank`, `Louvres` ...) are there for the next one.
- **Buried homes**: one smooth heap of soil with a lit door in it, instead of stacked slabs.
- **Roofs off**: the crew quarters' front hatch stayed up and hung in the air like a wheel (playtest, 12-23). It goes with the roof now, and a
  low-walled landing shows the way in. Anything taller than a cut wall has to be marked `roof: true`.
- Every menu picture was taken again from these models.
- The dig site, storage yard, slag bay and pump house followed on 12-23. A colour with `HullLook.Matte` and nearly black sheds the dust (slag).

## From the picky playtest, 12-23

- **A ship lands in front of you** (`ShipLayer.cs`). At sol 120 four people used to appear from nowhere. In the last 14 game minutes (data
  `ship_descent_min`) a ship now comes down on its engines, leaning in from the empty side of the plain, slower and slower, its exhaust driving
  dust out over the ground. The game slows down for it (the auto-slow setting), says who and what is aboard, and Z puts it in the picture. All
  of it follows from the landing time and the clock, like the drop capsules. The snapshot says where a ship is heading (`ComingDown`); the sim
  still picks the spot as it lands, by the same rule.
  The ship and its cargo always come down on time; only its crew wait in orbit for beds. HALE-9 called that "First ship parked in orbit"
  with the lander standing on the ground; the row now says it is the crew who wait.
- **The ice field** was a white square with hexagons that glowed blue at night. It is paler dust now with islands of bare ice in it, sunk a
  little, cracked, dust lying on them. The field's straight edges only thin the islands out. The edge you may build inside still shows
  while you place a drill.
- **Night**: a third more light from the sky, so panels, crates and rovers can be made out away from the lamps.
- **The black cable** from the power yard ended in nothing. It has the dust's colour and runs into a cabinet on the wall.
- **Doors nobody has docked to** showed as black holes under their hatch with the roof on. They have a closed leaf.
- Crew on the floor at 02:00: gone since the furnished rooms, everybody lies in a bunk.
