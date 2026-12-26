# Many at once (branch task/ui-4-many, part 4 of the UI job)

26 Dec 2026, built on task/ui-3-first-evening. Ivo had queued about 25 solar panels with 4 kits on the pad and had to call them off one by one. Now the
hand counts the kits, and what was laid out by mistake goes with one box or one key. No sim rule and no save format changed. Pictures: `docs/shots/ui-4`.

## How it works

- **Kits in the hand** (`Deck.KitsLeft` in `src/Advice/DeckMany.cs`): the kits on the pad less those that waiting sites already claim. The number stands by the
  pointer. Shift and a click lays the next one while there is a kit, then stops. The build menu's chips count the same way ("4 on the pad, 2 to spare").
- **A row** (`src/Host/Row.cs`): drag with a building in the hand. As close as the rings let them, 40 at most, taken spots left out. It may go past the kits, and
  says so before the button is let go. Every piece is an ordinary place order. Tubes still draw a street.
- **Picking many** (`game/GameSession.Many.cs`): a double click or "Select all similar" takes all of that kind in the picture, sites and standing ones apart. Shift and a
  click adds one or takes it out. A box takes buildings when nobody is in it. X, Del and PgUp/PgDn go to all of them.
- **Cancel sites**: the key, then a red box over the sites, or one click. Shift keeps it in the hand.
- **Undo** (Ctrl+Z): the last 30 placings and callings-off, newest first. Not saved. A site laid out again starts over.
- **Copy** (Ctrl+C): the same kind in the hand, turned the same way.
- **The pad** follows the mockup for nothing picked, a building, a person and a rover.
- **One label for a field**: waiting sites of one kind within `field_gap_m` (hints.json, 12 m) of each other share one: "9 × Solar tile, 5 without kit".

## Decided on the way

- Placing with no free kit is refused for a click, also without Shift: planning past the kits is what the drag is for. Kinds that need no kit are not limited.
- Switching off or taking down several power sources or homes asks once, with the forecast without all of them. Rooms come down one at a time.
- Previous and next person left the pad for the mockup's keys; `,` and `.` still do it.
- Next trouble goes to things with a place. When the trouble has none (water recycling short), it opens HALE-9's list.
- A click script's target is now right at any interface scale (`Main.cs` `InWindow`).

## Weak

- "Without them the forecast sees no new harm" looks 2 sols ahead, the same as for a single building. Harm that comes later is not named there.
- The numbers on the card of several buildings are the first one's, and the card says so.
- Undo does not take back a dismantling or a switch.
- "Select all similar" means in the picture, not in the whole colony.

## Checks (26 Dec)

- Build clean. Build check and save check pass. HALE-9's bot on the normal and the tight start to sol 300: nobody died, ledgers balance.
- 1,000 people (`dev_1000crew`, 1600x900, one run, nothing else running): the view's own work per frame is 1.0 to 1.2 ms with nothing picked, with a field of 21 sites
  and with 50 buildings picked. Whole frames 17 to 21 ms, set by how much is in the picture and capped at 60 a second. Main was not timed beside it.
- Looked at in 1280x720, 1600x900 and 1920x1080, and at 125 and 150 % interface scale.
