# The crew page, LED meters and backlight (branch task/ui-2-crew, part 2b of the UI job)

25 Dec 2026. View and words only: no rule changed, the save format stays as it was. Pictures and films: `docs/shots/ui-2b` (the films are animated
WebP: open them in a browser). It replaces the plates and the list of `ui-2-crew.md`.

## How it works

- **Drawers** (`CrewDrawers.cs`): HELP NOW, KEEP AN EYE ON, AT WORK, OFF DUTY, ASLEEP, each with its own rows. Which drawers, rows and troubles
  there are, their words, limits and order: `data/console.json` "crew", read by `CrewRules.cs`. A person stands in one place only, the worst trouble
  first. The words about a person come from `src/Advice/DeckCrew.cs` (`Soul`, `Ailment`, `Ill`).
- The same page at 4 and at 1,000 people. With few, a face has its name beside it, and with very few what they do. With many, a row ends in +N,
  which opens the list (`CrewPage.cs`); BACK or Esc closes it.
- **Order**: the drawer that needs you goes first. A drawer has to beat its neighbour by 20 % and 2 people for half a game hour before they swap;
  nothing swaps under the mouse. The latch bolts a drawer in place, dragging moves and bolts it. Bolts and order made by hand are kept in the
  settings, not in the save.
- **Motion**: springs, one per face and drawer. A drawer's place is chained to its neighbours' widths of this moment, so nothing overlaps. A face in
  flight aims at the moving place. Shorter at 5x and 10x. Nothing moves when the page opens and nothing runs while it is closed.
- **Faces** (`FaceSheet.cs`): one sheet for everybody, made in the background, drawn as one picture.
- **PEOPLE, WORKPLACES, JOB ORDER, SEARCH** stand in the plate to the right of LOG; in a small window as signs. `/` searches people on any page
  of the Crew tab.
- **LED meters** (`LedMeter.cs`) replace every thin bar of the console. **Backlight** is on the sunk displays (`SunkDisplay`).
- The strip is 25 px taller and has one height for every tab. The weather has one width for all its words.

## Decided on the way

- Stores and raw amounts keep the calm colour: a full tank of slag is not good news, so it is not green.
- Sick and lying down is amber, sick and outside is red. A career dose over the limit is not a trouble here: it never goes away.
- Repair takes cleaning, patching and fetching spares too; run takes tending, checks and surveys.
- "Cosmic rays" is "Rays" on a person's card, so the meters stand in one line.

## For the next one

- Press steps: `hold:X,Y`, `move:X,Y`, `letgo` drag something. `--frame-times crew` times the page against the log tab.
- At 1,000 people, 1920x1080: log tab 5.13 ms a frame, crew page 5.17 ms; at top speed 5.21 and 5.26 ms.
- **The red alarm film and picture are staged**: three people were given low air or cold by a temporary change that is not in the code.

## Known

- Colony still scrolls at 1280x720, and Build cuts the longest names.
- In a big wave (everybody gets up) faces fly over the row names for a moment.
- In the first seconds after loading 1,000 people some faces are still blank, until the sheet is done.
- HELP NOW was never seen filled by the simulation itself at 200 people, only staged.
