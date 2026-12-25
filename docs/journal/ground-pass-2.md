# Stones and cracked bedrock (branch task/ground-pass-2, 24 Dec)

On top of task/real-tracks. View only: no land, height, rule or save change (format stays 37). Numbers: `data/stones.json`. Pictures: `docs/shots/ground-pass-2`.

## Stones: meshes, not the ground's shader
Tried by looking: the shader's stones (three sizes, reworked twice before this) stay soft lumps with a smeared shade, and every pixel of the plain pays for them, also where none lie. Real meshes beside them
are sharp, take the sun as the big rocks do and cost nothing where the ground is bare. So **no stone is in `ground.gdshader` any more**.

- `game/View/LooseStones.cs`: four sizes, grit (1.3 cm) to cobbles (45 cm), each in square patches round the camera with a reach of its own. A place has the same stones every time (map seed); nothing tiles.
- Where: drifts along the wind, clumps in them, flecks in those; and skirts of bits round broken blocks and the map's own rocks. Bare dust between.
- `Stones.Chip`: a flat-faced chip of 3 to 6 corners (7 to 16 triangles). Each stone is turned, squeezed, skewed and leant on its own.
- They sit on the near ground mesh's own triangles (`OnMesh`), not on the smooth land: a finger-high stone would sink or float. If `ChunkMesh` cuts its squares another way, change it there too.
- Shadow: `stone_shade.gdshader` lays the same chip flat along the sun and takes the sun away in `light()` (the tread's trick), so it is gone at night, in haze and in a building's shadow.
- Swept: a stone goes as a whole where the ground is worn (`wear_far`), and thins out in the scuffed yard (`base_map`, `wear_zone`). `stones.gdshaderinc` is shared by stone and shadow.
- Cheap far off: the stones of a patch are sorted by how long they last, so `VisibleInstanceCount` leaves out those too far to see.

## Bedrock
- `game/View/Bedrock.cs`: a few flat slabs per square km on open level ground, and an apron round each of the map's own rock knobs, which are now cracked rock themselves instead of smooth mounds. From the
  map's seed, a look only: nothing in placement, walking or height knows of it.
- Carried by the ground mesh: UV.x below 0 is how far inside a slab a corner is (above 0 it was the skirt's haze already). Plain ground pays one comparison, no texture read.
- Drawn with the haul road's own `bedrock()`: 1.7 m slabs, dark grime in the cracks, sand by the hollows, whole slabs standing out at the edge, thin beds along the long breaks. No bright rims on the
  cracks: a crack is dark, a slab's height is what catches the light, and it throws a thin shadow on what lies lower.
- Loose stones lie thick along a slab's edge and thin on it. A levelled pad covers it.

## The repeat Ivo circled
It was in the four ground pictures: pebbles painted into them, the same heaps every 7 m. They are gone; their mean colours stay (so the brown is the same), with one generated grain over them
(`tools/ground/grain.py`, no crumb stands out), once fine and once four times as big for the middle zoom. The ground needs 1 to 5 texture reads for this now, it was up to 12.

## Traps
- `PROJECTION_MATRIX[1][1]` is negative in the vertex shader: `abs()`.
- A shadow's foot must lie on the ground too, else its triangles dive under it and nothing shows.

## Cost
Triangles seen at 1600x900 in the start base (a count, not a time). Before: 0.93M close, 0.87M middle, 1.17M at 300 m. Now: 1.42M close, 1.92M middle, 2.04M default, 1.85M at 300 m, 0.98M far. So up to about twice
the triangles near the ground, against fewer texture reads and no stone work per pixel. **Frame times are still to do**: Ivo was gaming, so nothing was timed and "no slower than main" is not shown yet. Measure
the middle view first. If it is slower: `reach_m` and `per_m2` of chips and stones in `data/stones.json` are the levers.

## Choices and known differences
- The yard round the base is swept, so the default view has fewer stones by the buildings than before.
- No boxwork ridges standing up: the slabs are flat, as asked; height is only drawn, up to 5 cm.
- Under a long low shadow, or right at the camera, the chips are plainly low-poly, as the big rocks are.
- Cobbles and slabs are a look only: people and rovers walk through them.

## Checked
`tools/gate.ps1`: passes; both starts reach sol 300 with 0 deaths, build check and save check fine. `dev_1000crew` opens and draws without errors.

# Second look round (25 Dec, after Ivo saw the pictures: "yeah grit back please!")
Pictures side by side, before left: `docs/shots/ground-pass-2/look2-*.jpg`.

1. **Grit.** `ground_grain.png` is now a picture of slopes, tone and crumbs (every crumb has a number; the shader shows only those above a level that changes from place to place, so one picture
   is thick here, bare there and never the same heap twice). Laid at 5, 13 and 34 m a side, each where its crumbs are a few pixels big, so the ground stays rough to about 150 m. Under it shallow
   dips of two sizes and small wind ripples in smooth dust. Levers: `grain` in `data/stones.json`. The drifts the stones lie in now come from a 256 x 256 table of random numbers the shader
   reads as well (`LooseStones.Field`, `field()`/`stony()` in the shader; change both together): the grit is thickest where the stones are. So the drifts lie elsewhere than in the first pictures.
2. **Dust in the cracks** (what Ivo saw in Curiosity's pictures). `lay_rock()` in `ground.gdshader`, the same for open bedrock, the knobs, the haul road and the footpaths: the rock has a height
   (slabs leaning each its own way, flaked ledges, cracks), the wind's dust has a level, as water would. What lies under it is a smooth floor in the colour of the sand around, what stands out is
   rough bare rock with a step, and throws a shadow away from the sun. The level wanders, so one crack is full here, half full there. No crack is painted any more. The haul road changed with
   it, for the better: its slabs have height and shade now, and the footpaths' patches a clean edge. Levers: `bedrock` in `data/stones.json` (`sand`, `high_m`), `crust_sand`, `crust_high_m` in
   `data/marks.json`.
3. **Bedrock** no longer reads as concrete: cracks a hairline here and a hand wide there, whole slabs under or half under the dust, ledges flaked off their tops, chips along the broken edges, a
   tone close to the ground around it. Loose slab meshes on the flat rock were tried: they look like tiles somebody laid there, so there are none (`flat` 0).
4. **The knob** has a real broken outline: a fifth size of loose stone, `slabs` in `data/stones.json` (`Stones.Slab`, `LooseStones.Slab`, `slab.gdshader`), lies only on open bedrock where it is
   steep, nearly level and all the same way round, so a slope breaks into ledges with real sides and the sun's own shadows. Height, walking and building know nothing of it. 19 triangles
   a slab. (In the shadow pass `VIEW_MATRIX` is the sun's: the slabs shrink by the distance to `MAIN_CAM_INV_VIEW_MATRIX`.)
5. **Middle zoom**: where the stones get too small to draw, the ground takes the tone they have together (`from_afar`): a stony drift darker and greyer, bare dust paler. The grit's third size carries
   the roughness there. From high up both fade: they read as smudges there.
6. **Triangles**: reaches about halved, and the stones laid in smaller patches (a patch was drawn whole as soon as its nearest edge was near). Seen at 1600x900, start base, before the stones were
   meshes / after the first pass / now: close 0.93M / 1.42M / 0.92M, middle 0.87M / 1.92M / 0.84M, default - / 2.04M / 0.99M, 300 m 1.17M / 1.85M / 0.79M, far - / 0.98M / 0.98M. More draws for it: 74 to 149.
   What it costs per pixel now: 1 to 3 grit sizes at two texture reads each and about 15 noises close in; on open rock close in five times `rock_at`. **Not timed: Ivo was playing.** First levers: the
   shadow read in `grit()`, `reach_m`.

The numbers in the first part of this file (reaches, `tone`, `broad`, `grime`, triangle counts, "no boxwork") are the first pass's; `data/stones.json` is what counts.

Checked (25 Dec): `tools/gate.ps1` passes, both starts reach sol 300 with 0 deaths, build and save check fine; `dev_1000crew` opens and draws, no shader errors. When a picture run quits early
`Models.BakeLight` can still crash on the way out: older code, seen on the first pass's build too.

# Bedrock made cheap (25 Dec, second job)

- **What cost:** not the rock's pixels (about 1% of the plain, 0.26 ms at 1,200 m) but its lines in the ground's shader. With the rock switched off by a condition no pixel meets the frame was still 0.9 ms
  slower than with the lines cut out: the card sets every pixel of the plain up for the longest path. Leaving out single parts of the rock (its shade, its chips, its shattered bits) won nothing.
- **What was done:** the triangles with open rock are a surface of their own in each ground chunk (`TerrainLayer.Parted`), drawn with the same `ground.gdshader` and `BEDROCK` defined. Whatever is set on
  the ground's material goes to all of `TerrainLayer.Soils`. The pictures are the same pixel for pixel.
- **Default zoom:** the rock's height and shade faded where a pixel is 5 to 15 cm, which is just where the default camera stands, so only pale flat patches were left. Open rock keeps them to 18 to 50 cm now
  (`bedrock.seen_m_a_pixel` in `data/stones.json`); only rock pixels pay. Close up nothing changed. Roads and paths keep the old fade: their rock is in the plain's shader.
- **Rock in roads and paths** stands higher (`crust_high_m` 0.03 to 0.05 m, a look only): shaded breaks and ledges, clean edges, no pixel steps.
- Pictures, before left: `docs/shots/ground-pass-2/cheap-*.jpg`.

Frame times, `dev_1000crew` save (1,000 people), 1920x1080, nothing else running, main 1f4f10e and this branch (4cd05c6) run in turn twice, middles in ms (the
same camera on both):

| camera | main | this branch before (c484e25) | this branch now |
|---|---|---|---|
| 150 m | 8.04 / 8.10 | 8.3 | 7.78 / 7.76 |
| 500 m | 8.13 / 8.14 | 8.5 | 7.64 / 7.65 |
| 1,200 m | 9.76 / 9.77 | 10.90 | 9.64 / 9.62 |

Known: rock in roads and paths still loses its shade from the middle zoom on (25 m: fine; 60 m: a pale strip a few pixels wide).
Checked: `tools/gate.ps1` on 4cd05c6 passes, both starts reach sol 300 with 0 deaths, build and save check fine. There is no separate core suite in this repo; the gate is the check.
