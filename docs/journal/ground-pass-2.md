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
