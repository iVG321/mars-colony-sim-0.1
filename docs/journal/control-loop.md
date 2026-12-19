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
