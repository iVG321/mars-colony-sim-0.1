# HALE-9's evening report

Branch `task/evening-report`, on top of `task/one-voice` (c275c12), which was not in main yet. Ivo: "keep this passive aggressive hal but on the bright side".

SOUL lines it serves: "a bit proud of my little base" and "the screen speaks human". The player notices it at 22:00 of the first sol.

![A busy evening](evening-report/busy.jpg)
![A dull one](evening-report/dull.jpg)
![A worried one](evening-report/worried.jpg)

## What it does
- At 22:00 his one card (`HaleTalk`, as the lessons) says how the sol went, in four lines at most: somebody by name and what they did, one good thing, one
  worry, what is next. A sol with nothing in it gets one dry line.
- The worry is the row the card would speak of, in the same colour, with that row's own button. If the row goes, the button goes.
- "Good night" closes it, so does the worry's button. Unread it leaves at 06:00 after 25 real seconds at least, and never stays past 10:00.
- It never touches the clock and never opens anything over the world.
- Red trouble, or anything happening this minute, comes first: the report waits, and is made when that is over, if it is still night. A lesson
  waits behind the report. A warning that is not the report's own worry takes the card too, and gives it back.

## How
- **The log knows who** (`Log.cs`). A line about something somebody did carries them in the number it already had (index + 1). New lines: repaired, patched, found,
  brought home, and at most one a sol about ordinary work (serviced, swept, drove). No new saved field, the save format stays 37. The log keeps 500 lines, was 300.
- **The report is worked out once a sol from the log** (`DeckEvening.cs`), so nothing watches people during the sol, and a game loaded in the evening tells
  the same story. Only "steel is up" needs yesterday's numbers: the view keeps them, and says nothing of it in the first half sol after a load.
- **No line within a week**: every list in `data/evening.json` is longer than seven, the sol's number picks the line, and no line may stand in two
  lists. The loader refuses the file otherwise. Nobody has to remember what was said.
- To add something to say: one entry in `events`, `good` or `next` with `when` (`log:KIND` or a fact of `DeckEvening.Fact`) and eight lines.

## Voice
- Ivo's samples are in: "...has told everyone, twice", "So is ..., which I am told is related", "Someone should make the beds", "Nothing broke. I checked twice"
  (moved here from the calm lines of `hale.json`).
- No pronouns but "they". No jokes on a sol somebody died, for three sols no dry lines and no good news, and none about people in trouble.
- Old saves do not know who built what: those lines are left out, never "somebody".

## Checked
