# Roofs that go by themselves (26 December 2026, `task/auto-roofs`)

Ivo: "somewhere along the way we lost the automatic roofs off for when you zoom in on a building. That was a nice touch and i kinda miss that". The old game took every room's roof off closer in than 150 m across. View only: nothing in the sim, nothing in a save.

**What it does.** Zoomed in, the roof of the building in the middle of the screen fades away and the room under it comes in its place. Zoom out or move on and it comes back. Its neighbours keep their roofs. R still takes all of them off and puts them back.

**The numbers** (`by_itself` in `data/inside.json`; the game's rules never read that file, so old saves load as before):

| | |
|---|---|
| opens / closes at | 38 m / 45 m of camera distance. A new game starts at 46 m, roofs on; two notches of the wheel open the base |
| fade | 0.45 s |
| settle | 0.12 s: a building one only passes over stays shut |
| reach | 3 m beside a building still counts |
| hold | the next building must be nearer by 1.5 m, so the line between two rooms never flickers |
| height | the middle is taken 2 m up, so a tall room in front wins over the one behind it |

**How.** A layer draws all buildings of a kind as one mesh list, so one of them cannot lose its roof alone. The parts of the open building that come or go with a roof are left out of their lists (`SeenMesh.Leave`) and drawn by `View/Roofs.cs`, one copy each, from the same numbers: machines, lights, frost and wear go on. Parts that show either way stay where they are. Only what fades is drawn with the dithering version of its shader (`FADE`), so no other roof pays for it. Roof and room use opposite halves of one pattern: a true cross-fade, with no low wall jumping out from under a hull that is still there.

**What follows each building:** crew (drawn and picked by where they stand), furniture, crops, bags of regolith and upgrades on the roof, the bank of soil at its walls, the lids of the suitports, roof windows and lamps, shadows. The album's hidden camera puts every roof on for its picture. The start menu and the opening film's roofs are as before. `--roofs on` keeps them all on for a picture.

**Chosen on the way.** Passages and airlocks open too, like any room. Building sites do not. Taking a photo or pausing changes nothing.

**Weak.** A small room right behind a big one opens but stays hidden behind it, as with R. While it fades one can see the dots if one freezes the picture. Frame times were not taken: Ivo was playing.

Pictures: `docs/shots/roofs`.
