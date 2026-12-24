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
