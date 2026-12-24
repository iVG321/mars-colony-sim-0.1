# The inside look (branch task/inside-look, 24 Dec 2026)

Job: the first base with its roof off should look as good as with it on (target: `cli-mailbox/refs/first-base-cutaway.jpg`), plus two
flicker bugs Ivo found on the cut walls and on building sites. View only: no rules, no save format.

## Step 1: flicker on the cut walls

Cause: faces in exactly the same plane. `KitParts.Face` (Models.Kit.cs) made panel, cap, stripe and end posts with the same outer face, and two
docked rooms both drew their wall in the footprint line. Now the end posts own the ends and stand proudest, the pieces between them each have
their own depth, and nothing passes the footprint line. The grow racks' lamp hoods shared their side faces with the tray above: narrower now.

Raising the camera's Near with the distance does **not** help (measured, same rooms at 25/50/100 m: 3893 changed pixels at Near 0.1, 3873 at
2.0). The depth buffer is fine; only faces in one plane fight. Near stays 0.1.

Check: paused, the camera moved by 2/100000 of its distance, four frames compared; what changes more than a shade is fighting.
dev_turned (14 rooms, docked and free, all turned), 12/25/50/100 m: 42,973 pixels before, 16,020 after, and what is left is the
speckle of thin leaves and frame edges. The other room kinds stood on one chain of passages at 20 degrees: clean.

## Step 2: flicker on building sites

Two causes. The round end of the crew quarters had two discs in one plane (Models.Habitat.cs), and a site drew its roofs-on hull and its
roofs-off walls together. Now a site is open until 95 % (`BuildingLayer.ClosedFrom`: frame, hull and what stands inside, never the cut walls) and
follows the roofs switch from there on, like a finished building. `--sites-at 0.97` draws every site that far, for pictures.
Crew quarters and workshop at 50, 90 and 97 %, roofs on and off, 12 to 90 m: no fighting.

(24 Dec, later) The same check found the last few on the first base: the leaf of a closed hatch against the sill, the scrubber rack's foot
against its posts, two cables where they cross, the yellow edge of the pad under the suits. All gone.

## Step 3: the first base cut open where the camera looks in

Pictures: `docs/shots/inside-look/` (before, A, B, a close-up, sleepers at night, beside the painting; one camera, 1600x900).

**How.** `Models.FirstBase` (Models.Room.cs) makes one mesh of the whole room: a copy of the hull, an inner skin, furniture, lamps. Every vertex
says which part it belongs to and which way its wall looks (CUSTOM0). The ROOM variant of parts.gdshader throws away what stands between the
camera and the room, by the camera's direction in the building's own frame, so any turn of the building or the camera works and nothing pops:
a wall sinks to its sill while it comes to face us. Cut edges are drawn as a dark band. With the roofs on the old parts are drawn as before.
The hull still throws its whole shadow, so no sun falls in; the light is the room's own: three lamps whose shadows are baked once into a small
3D texture, eight small spots, a little day through the windows. It dims with the building's power. People inside are lit by the same lamps
(crew.gdshader: the whole part of their own number is the light of their room).

**Settings**: `data/inside.json` (described in data/FORMAT.md). `version` is A or B; `--inside A` shows the other one for a picture.

**What I chose, for Ivo to change**
- B is the one finished and switched on. A (the whole roof stays) hides the galley, the racks and both cabins at the default camera: one sees
  the table and the couch, and sleepers never.
- B has no roof rim over the walls that are cut: it lay across the view and looked like it floated.
- The second water rack is a low brine still by the airlock. As a tall rack it hid the table.
- Two double bunks as cabins, four seats at the table, one at the desk; the couch seats two more, for the looks of it as well as the sim's.
- With the power off at night a faint blue light stays, or one could not find the people.

**Roofs on**: compared pixel by pixel with main. The one change is that the thin dark line round the hull at waist height is gone; it was the low
inside walls fighting with the hull. The four dark corner posts that stick out of the hull's corners were there before and are still there. They
look like a mistake; taking `p.PortWalls` out of `CommandHub` removes them, but the round hatches go with it.

**Checked**: camera all round in 20 degree steps and tilts from 15 degrees to straight down; a base turned by 345 degrees with passages docked;
power off by day and night; clicking people at the table, from behind and asleep in the bunks; `--upgrades all` (the still and the beds moved
to where the racks are now); base tiers 2 and 3 look as before.

**Left**: the other rooms still have their waist-high walls. The method is not tied to the base: a room needs a function like `FirstBase`.

**Cost** (dev_1000crew, roofs off, 1920x1080, middle of 8 rounds, main and then this branch): the base and the streets round it (90 m) 3.86 ms
and 3.95 ms a frame; the base filling the screen (16 m) 3.26 ms and 3.90 ms. Draw calls and triangles are the same.

**Runs** (Runner, hint bot): start_4crew and start_tight to sol 300, 0 deaths, ledgers balanced; build check and save check pass.

## Review fixes (24 Dec)

- Zoomed in under B, the lamp arms, roof frame and hanging lamps floated over the open room. B now leaves them out and keeps their light
  (`ceiling_fittings` in `data/inside.json`; A still draws them, its roof is there to hang them from).
- The four dark posts at the base's corners (roofs on) are gone: the low walls under the hull stop short of its cut corners. The round hatches stay.
- The amber lamp on the base's roof got a stem.
- The two missing `.uid` files are in.
- Known and left: people walk in straight lines through furniture, as before (6.5% of walking samples in the base inside something, 7.2% on main,
  rough boxes); a faint dotted light line on one dark cut edge at the airlock end, seen only close up.
