# People that move (12-23)

Ivo: "I want something that feels alive". Colonists walk, carry, hammer, drill, kneel, sit, talk, drink, sleep, wash and exercise with real clips,
and go from one to the next over a fraction of a second. They were swung by a few sine waves in the shader before.

![](../shots/people-that-move.jpg)

**The clips** are Quaternius' Universal Animation Library 1 and 2 (both CC0, Ivo's pick of 24 Oct), the free Standard editions from OpenGameArt.
`tools/motions/bake.py` puts all 82 of them (not the root motion ones) into `game/art/crew/clips.bin`, 600 KB, no mesh. The old game had no
animation to take over: its people were swung the same way.

**The figures are still ours.** A clip is stored as how far each joint is turned from standing, so `game/View/Motions.cs` can lay it on the suit and
on the indoor figure at load, with their own arm and leg lengths. It puts the lowest foot or knee on the ground, seats people on the chairs' height,
brings the library's wide stance in by 8 degrees, and lays a fallen suit on its pack. The result is one picture per figure, a row per frame.

**Who does what** is `data/motions.json`: the clips (with small bends, a tool, a mix of two walks), how each kind of walking looks, and for each thing
a colonist does a few acts drawn by weight. `game/View/Acting.cs` keeps two clips and a number between them per person. Nothing of it is in `src/`;
no save change.

**Tools** (hammer, drill, spanner, tablet, mug, brush) are on the figure's one mesh; the shader folds away all but the one in use. Sparks fly only
from a drill at work, at its tip. A carried crate sits between the hands.

**Steps:** a foot slides if the step is not the clip's own. `--clips DIR` prints the clip's step on our figures; `step_m` follows it. At the 3.6 m of
screen a second Ivo chose, that is a floating lope of 2.2 m outside (was 1.6) and a brisk 1.4 m indoors (was 1.15). The last metres to a chair are a stroll.

**Cost, 1000 colonists, Penka, vsync off, `--cam block`, in turn with main:** 221 and 215 fps against 223 and 220. Same draws, same triangles.

## Review fixes (12-23)

- HALE-9's portraits use `portrait` (the figure as modelled): the idle clip stood them with bent knees and arms out, for good.
- A fade is hurried along when something else is wanted already, so nobody slides a few steps in their sleeping pose.
- The library's sources and licences: `game/art/crew/SOURCES.md`.

## My picks

- Pedalling, washing and drinking are not in the library as they were needed (`Consume` holds a hand out, the bike is missing). Drinking and washing are
  poses with a bend, one fading into the next; the feet on the bike are solved onto the pedals.
- Limbs move at one pace at every game speed; at 10x they would only flicker. On pause they hold still.
- `IndoorSpot.Saddle`: a gym's bike is not a place to run on.

## For pictures

- `--clips DIR`: every clip on both figures, six moments each, and out.
- `look:doing:Washing,7` in a `--press` script: the first who does that; `look:doing:carry` whoever carries something.

## Not yet

- Hammer blows are not timed to the sound of them.
- People still cross tables and chairs on their way through a room: the sim's indoor walks are straight lines. It shows more now that they walk well.
- No stairs or ladder for the upper bunk: they swing over in 0.9 s.

## A place of their own (12-23)

Ivo saw people inside each other and under solar panels, a site at 92% with nobody at it, everybody moving in time, and a suitport entered backwards.

- **Where they stand.** `src/Data/StandRing.cs` is the line 0.8 m out round a footprint and which of it is open (no other building near). The sim ends
  a walk on open ground there; `game/View/Stands.cs` then gives each person their own bit of it, past the foot of a soil bank, or of the free floor
  indoors. Builders keep to where the work is and to the sides the starting camera sees; from 95% they finish a room from inside, if a hatch is open.
- **In the sim:** a spot inside a neighbouring building moved to open ground, and `work_side` (header) has people wipe and build a solar tile from its
  low edge. Each spot also has to lie on the same open side as the middle one, where all walks there end: two haulers used to cut through a docked room.
  The rest is view only. No save change.
- **Walking together:** each holds back up to 2.6 m and keeps up to 0.3 m to a side (motions.json `behind_m`, `lane_m`), and still arrives on time.
- **Speeds** are 1, 2, 5, 10 (clock.json). From 2x the walks have a `fast` line: a step of 3.9 m outside, the extra length spent in the air.
- **Cost, 1000 colonists, cloud machine:** the crew part of a frame 0.97 ms against main's 0.90, with other work running.
