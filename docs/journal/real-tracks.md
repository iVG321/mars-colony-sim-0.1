# Real tracks and worn paths (24 Dec)

Ivo, 24 Dec: "It should take YEARS for a full packed road to appear for a regular route", and for storms "after dust storm you can put the dust layer to 95%".
Target: `docs/art-target/ground-wear-seven-stages.png`. Pictures: `docs/shots/real-tracks`. Branch `task/real-tracks`.

## How it works
- The sim keeps ways as strings of spots on the line really taken (`src/Sim/WornGround.cs`): a wheel spot every 2 m, a boot spot every 1.5 m. A pass near a spot adds to it, else it starts a new one.
- The more a way is used the further it reaches (0.7 m, up to 2 m after some 20 passes) and other widths join it. Without that a real route, whose lines differ by a few metres each trip, stayed a braid of faint tracks: 6 passes after 100 sols on the outpost's route, 25 with it.
- Layers: passes (years), ruts (half in 60 sols), loose dust (half in 12 sols), the wind's dust (one number for the colony, a storm takes it to 0.95).
- It is a look. Grades, speeds and the planner still go by the tonnes in Roads.cs.
- The view bakes the spots into 32 m tiles off the main thread (`game/View/WearBake.cs`, `WearLayer.cs`), read by `ground.gdshader`. Only where somebody went. The last trips' tread lies on top (`TyreMarks.cs`), boot prints too (`PrintLayer.cs`).
- Numbers: `data/vehicles.json` (`look_`, `dust_`: what the ground remembers) and `data/marks.json` (how it is drawn).

## The second pass (24 Dec, evening)
- Paths have rules of their own (`boots` in `data/marks.json`: width, tone, depth, prints, scuff by stage) and a picture of their own for the tiles near the camera, so `ground.gdshader` cuts their edge ragged close in. No banks anywhere, also not under a storm's dust.
- The lasting single prints are laid by `WearBake.Prints` and drawn with `PrintLayer`'s material. They must hang under PrintLayer: the ground's own node stands 2 km off.
- Stones and gravel go as a whole where the ground is worn (`worn_at`, `pebble.gdshader`).
- Pressed ground has its own grain, lit by the soft light (`crumbs`). It must be taken about its mean where it goes into the height: a step at the edge draws black dots there.
- Lanes end within `edge_m`; the old bell-shaped tail made every road's edge a smear.

## Last touches (24 Dec, night)
Ivo on the cracks: "it reads more mojave desert floor than martian cracks". Mud = even cells with bright rims; rock = straight breaks, sharp corners, flat slabs at slightly different heights.
- `bedrock` / `slabs` in `ground.gdshader`: long kinked breaks that run one way and die out, short slanted ones snapping off between them, a three times finer copy where the rock is shattered, a height a slab. The sand has a level, so a low slab goes under and a high one stands clear. Same rock on the haul road and in the path (`crust_m`, `path_crust_m`, `crust_high_m`). `cell_edge` (cells) is no longer used for it.
- The three stray prints Ivo circled were drawn, not walked: each spot of a path laid its first print on the left, toe forward, so a spot with one print made a one-sided row. Drawn prints are walks now (`WearBake.Prints`): left and right foot at a stride.
- Where people's real steps still lie (`PrintLayer`, the last 6,000) they take the place of the drawn walks (`RealSteps`).
- Prints soften with age: the real ones by their place in the ring (`crisp_n`, `worn_n`), the drawn ones by which walk they belong to. Uneven depth, bars and edges in prints and in the wheels' tread.
- Frame times of this: **not measured** (a game was running on the PC). The rock is worked out three times a pixel close in, only where it is bare: time a screen full of old haul road too.

## Last look (24 Dec, late)
Ivo on the old path: "its 90% there, the rock should be visible in long broken out patches more with sand in the ridges", and on the prints "there are still some singular steps".
- (Rock in the path: replaced since, see "The path's rock" below.) **Rock in an old path**: every boot spot says how wide the rock lies open there and how far off the middle (`WearBake.RockOf`, slow noise over the ground), and the spots between them make long patches that taper out. Baked into the near picture's "late" channel, 0.5 at the patch's edge. Numbers: `boots.rock_*` in `data/marks.json`.
- **Which way a path runs** (its breaks ran along it at first, its patches do now): each tile keeps which way its paths run, in 16 parts of a half turn, in the four upper bits of `wear_where`'s g (`WearLayer.Runs`). So a coarse tile's number is `r + mod(g, 16) * 256`, also in `pebble.gdshader`. One direction a tile: where paths cross, the busier one's.
- **Sand** (road and path, one formula): it lies by the hollows: whole cover, then drifts along the breaks, then grains in the cracks; it stays in most cracks on open rock too. A hard edge is left only where a slab stands higher than `crust_thins`. `crust_sand` and `crust_thins` in `layers`.
- **Newest drawn walk** goes down the middle, crisp, left and right; older ones are soft and lie along both edges, out of step with it.
- **Stages 5 to 7 have no drawn prints** (`walks` 0). They fade out between 300 and 1,500 passes.
- **Real steps** are kept with their sol: whole for `print.hold_sols` (0.7), gone by `print.gone_sols` (4). The `.prints` file is `MCPRINT2`; an older one is not read, so a save from before starts without single steps.
- Checked with a made-up `.prints` file beside a save: three walks by an old path, 0, 2.5 and 5 sols old: crisp, faint, gone.
- Frame times: **still to do** (Dota was running).

## The path's rock (24 Dec, after the last look)
The project's Claude on stages 6 and 7: the long cracks with short side cracks looked like twigs, and stage 6 had lost its rock. The haul road and the prints were good and are as they were.
- **The road's own rock** in a path, at 0.46 m against 0.65 (`path_crust_m`). Its long breaks cross the path aslant (`path_crust_turn_deg`, from the tile's direction), so none runs down the middle whichever way a path goes. Less of it is shattered (`path_whole`): the shattered bits were the herringbone.
- **Only the patches stretch along the path**: noise in the shader, `rock_long_m` by `rock_wide_m`, taken along the path. `WearBake.RockOf` says how far the rock is out at a spot: most in the middle, sand along both edges. The patches used to come from the spots alone (one each 1.5 m), and whether a stretch had any was luck.
- **How much, by stage**: `rock` of a boot stage (0 to the fifth, then 0.73 and 0.95: at 0.5 rock and sand are even in the middle before the sand's drifts, so 0.73 is a few small patches and 0.95 about half). `rock_uneven`: how much one stretch differs from the next.
- To judge it look at more than one place: `--look -64.5,-59,8,0,80` and `-65,-63.5,7,0,80` on a staged save. What is right in one was twice too much or too little in the other.
- Frame times: **still to do**, for this too (Ivo was playing).
- Review, on ways worn day after day by the sim's own rules: the tread of a week's trips lay over a busy road as two lanes again, and everybody's real steps over an old path (made-up counts alone never show it). On packed ground both are faint now, a tread gone in a sol (`packed_*` in `data/marks.json`); `tyre.gdshader` looks between the wheels, which stays rough until it is a road.
- Review: close in, the edge of the rock stood in steps (the grains of sand in it are 1.4 cm squares). In a path they count for less and the edge is softer, with a thin shade along it, and one slab differs a little more from the next. The haul road is untouched.

## Choices made without Ivo
- "Several vehicles share it" is three different vehicles. A route of fewer stops at the road.
- The save format stays 37. The new fields are optional, so older saves load and get their ways from the tracks and cells they have. A save made by this build is not promised to open in an older build.
- At most 50,000 spots: the faintest and oldest go first.
- The made-up fans of tracks at the pads, the flat ribbons and the random dark ovals round the yard are gone: only real marks are left. The broad scuffing of the yard stays.
- A trailer follows in the rover's own track, no line of its own.
- Boot prints are lit like the tread. A storm buries those that are there for good.

## Costs
- 1,000 people: 0.29 ms a tick, main 0.20 (three alternating runs, on the sim's thread). It was 0.60 before the search got a packed index: measure `--bench 1500` on `dev_1000crew` after touching `WearLook`.
- Frame times after the second pass (1,000 people, 1920x1080, no vehicles in that colony, ms a frame, middle of 3 to 7 rounds), main / first pass / second pass: 150 m 5.8 / 5.7 / 6.2, 500 m 8.4 / 7.8 (measured earlier) / 8.5, 1,200 m 8.0 / 7.4 / 8.2; close in on a driven route (30 m) 3.3 / - / 3.3. **So the second pass is 2 to 7% slower than main, and the brief wants it no slower.** Not solved: cutting the crumbs' slope, the path block, the stones' look-up and the cracks' slope out of the shader, one by one and all together, won nothing at 1,200 m. Try next: the first pass's `ground.gdshader` on today's code, on a PC with nothing else running (another game was on when that was tried, so those numbers do not count). Not measured with many vehicles driving.

## Known
- A single pass is only faint from 900 m.
- The outpost bot (`dev_outpost --outpost --seed 7`) lets its crew run out of air on sol 186 (plain main at 7bda126 does the same: 32 deaths of hypoxia, the first at sol 186.42), so real pictures stop before that; sol 300 and later have made-up counts.
- Godot prints an AccessViolation when it quits after a screenshot now and then. Main does too.
