# Control loop: journal

Branch `task/m1-control-loop`. Goal: a normal game at 1x, mouse only, and Ivo always knows what is selected, what he can do with it,
and that his orders landed.

## Step 0: the old game's selection and command cues

Read only, from `E:\Claudia Local Sandbox\mars-colony-sim\game` (paths below are under it) and `reference/old-view` in 0.1.
"In 0.1" is what main had at c02c118, before this branch.

| Old cue | Where | In 0.1 |
|---|---|---|
| Ground ring under the selected colonist (torus 0.45-0.6 m, accent at 0.9 alpha) | `View/ColonistView.cs:63, 95-114, 340-366` | partial: a thin square frame under them (`GameSession.cs:837-848`) |
| Fainter ring under the colonist under the pointer | `View/ColonistView.cs:63-64, 122, 343`; `Main.cs:663` | no |
| A ring on every member of a group | `View/ColonistView.cs:73, 344-356`; `Main.Selection.cs:77` | no: one frame under the first and an "N colonists" tag (`GameSession.cs:826-835`) |
| Footprint band round the selected building (0.45 m wide, 0.3 m out) | `View/PointerFeedback.cs:3-56, 76-102` | partial: a thin square frame (`GameSession.cs:858-873`) |
| Fainter band round the building under the pointer, bright when the selected colonist can work it | `View/PointerFeedback.cs:52-56, 74`; `Main.Pointer.cs:131` | no |
| Drag box: faint fill and a 2 px edge | `View/BoxSelect.cs:3-30`; `Main.Selection.cs:35-41` | yes (`View/BoxMarquee.cs`) |
| Shift drag adds to the group, shift click toggles one colonist | `Main.Selection.cs:50-60` | no |
| Click on empty ground clears | `Main.Selection.cs:227-240` | yes (`GameSession.cs:810-812`) |
| Pointer intent cursor at 10 Hz: move ring, action diamond, build, select, no-go | `Main.Pointer.cs:106-250` | no |
| A no-go's reason beside the pointer after 0.4 s | `Main.Pointer.cs:113, 137-150` | no |
| Refused order: red ring at the spot, the reason by the pointer, refuse cursor | `Main.Orders.cs:41-60`; `View/ColonistView.cs:295` | partial: a toast only ("Right click a building...") |
| Order flash: a green ring that shrinks and fades in 0.8 s at the spot | `View/ColonistView.cs:60-61, 293` | partial: a teal square for 1.5 s (`GameSession.cs:752-753`) |
| Order ring at the spot while the order is live, with "queued until back inside" / "suspended" | `View/ColonistView.cs:215-252` | no |
| Dotted line from the walking colonist to their order's spot | `View/ColonistView.cs:254-291` | no |
| Hover tooltip by the cursor: name and status, two lines | `Main.UnitTooltip.cs:3-60` | no: only the selected colonist has a name tag |
| Hover line when several things are stacked under the pointer | `Main.Picking.cs:9-13, 75-77` | no |
| Stop order: card button and X | `Main.cs:523, 740`; `Main.Orders.cs:308` | no |
| Group card | `Main.Selection.cs:12, 78` | yes (`Deck.Group`) |
| End screen: why chain, who else died, what was left, Look / Restart | `View/EndScreen.cs:3-89` | no |

What is ported, rewritten to the 0.1 rules (view reads snapshots, words from Advice, orders through Plan): rings, hover band and tag,
shift box, the intent label (words instead of cursor pictures), the flash, live order lines, Stop order on the card, the end screen.
Not ported: the stacked-pick hover line (0.1 picks the smallest footprint) and the box being off at far zoom (the grid keeps it cheap).

## Log: moments I was unsure what was selected or whether an order took

The verify on 19 Dec: `play.bat`, Normal start from the menu, 1x, mouse only (the speed keycaps clicked to pass time),
sol 0 08:00 to sol 2 21:15; then a Tight power start from the menu, run to the end screen. Shots are in
`E:\Claudia Local Sandbox\control-loop-shots` (named by step: 03 hover, 04 select, 05/06 go here, 07 group box,
09-13 build site and haul order, 14-16 rest, 18-25 seat, 21/22 priority, 30-48 death run and end screen).

Sure it took (no doubt at the time):
- Go here (05/06): toast, green ring at the spot, dashed line, card YOUR ORDER "waiting", then "live".
- Rest (15/16): hover said "Rest in T1 base", toast, ring round the base, line, card "Go inside and rest · live", later "Rest · done".
- Seat (18-20): hover "Work at Regolith digger", toast, ring, card "Seat at Regolith digger · back at their next look", then "at it".
  The hover on the same plant after that said "Ada Abara has a seat at Regolith digger already" in red.
- Seat held for 2 sols (24/25): at it 09:43, 14:44, 10:48, 15:48, 20:55; asleep at night; "on the way" after dinner.
  Plant card "Seats manned 1 of 1"; regolith 345 to 1790 kg.
- Priority (22): the cell flashed gold, toast "Bram Holm: dig first; they look again at their work now".
- Death run (46/47): end screen at sol 2 01:42, "HALE-9: crew lost on sol 2", four rows with sol, place and cause.
  Main menu (48) went back to the menu with Continue on the autosave.

Unsure moments:
- 07 group box: one of the three rings sat under the base wall; only the "3 colonists" tag and the card told me how many I had.
- 08 the Build keycap (bottom right): my first click only raised its tooltip, the menu did not open. The Build tab in the console did.
- 08 and 21: opening the Build or Jobs tab dropped my selection without a word (the 3-colonist group, then Ada). I boxed them
  again after placing the site. Fixed in 499299e: a tab opens over the selection, a gold hint names what is still picked.
  The dead Build keycap was the same bug: it cleared a single pick but not a group, so the group card stayed up.
- 11 site hover: the hover tag "Regolith digger site 0%" sat on top of the site's own label; both were unreadable.
- 12/13 group haul order: the toast said three took it, but the group card marked only Chen "your order"; Bram and Dara showed
  plain "loading the cart" / "hauling kit". Their order waited behind the load in hand and was taken a moment later.
  Fixed in 1ea30c3: crew lists say "your order next" while an order waits, "seat" for a seat.
- 14 go here never ended: Ada stood at her spot five hours, through lunch, card still "live". Fixed in 1ea30c3:
  a go-here ends when its stay is up (about an hour), with a "go to the spot, done" toast.
- 23 I clicked Ada at the digger at dusk and got the digger. The card said so plainly, but I meant her. Fixed in e86de68:
  a colonist within 30 px of the click wins over the building they stand at.
- 33 I clicked the grey block (the dummy lab) and nothing happened, no card, no word. Open: stand-in loads cannot be picked.
- 44 death run: switching off the small Kilopower (the last heat source, battery empty) asked "Without it the forecast sees no
  new cut in the next 2 sols". True for power bands, but the crew froze nine hours later. Fixed in 0340e80: it lists the deaths
  inside its 2-sol window and the cold line when it comes sooner ("under the cold harm line sol 2 00:22 (with it: sol 2 05:45)").
- 47 three of four died "in Simple airlock" with "their home's air at -14 °C": the place is right (they went to the airlock),
  the line reads oddly. Left as is.

## Round 2 (after merging main 4f52e30), verified in play at 1x, shots 50-82

Ivo's five, each its own commit, then a Normal start at 1x, mouse only, sol 0 08:00 to 19:13:
- e84adbd: clicking the building still picked under a tab kept the tab up, so the card never came. A click on a thing now
  always opens its card, and the gold "still selected" line is clickable. Checked on the Kilopower (53-57) and on the
  digger site (70-72).
- e86de68: a colonist within 30 px of the click wins over the building under them; the ground search grows with camera
  distance. Checked by clicking 24 px off Ada at the digger site: Ada picked (74).
- e30a823: the pointer's order words flip left (or up) at the screen edge. Checked: "Go here" at the right edge (65), "Carry
  kit to Regolith digger" (69) and the red "Ada Abara has a seat at Regolith digger already" (80), all on screen.
- 3354d58: a picked colonist behind a wall or roof keeps a faint ring drawn through it. Checked: Bram inside the hab with the
  roof on (60), Ada the same at dusk (78).
- 3262032: each snapshot carries how many orders it holds; the console redraws the moment that moves. Checked: 0.12 s after a
  go-here the card already showed "Your order · waiting" with the toast (62); same for the seat order (80).
- A refused order (76): red words at the pointer, a red ring on the cargo pad, toast "Can't: no site needs kit from the pad now".
- An assigned seat left empty says why on the plant card: "Ada Abara · seat · on the way" (81), "seat · at a meal" (82).

Unsure moments:
- 63 the Fit key moved the camera to empty ground away from the base; the minimap click brought me back. Not looked into.
- 69 the hover tag over a site still sits on the site's own label and runs off the right edge there (3D labels, not
  clamped). Still open.
