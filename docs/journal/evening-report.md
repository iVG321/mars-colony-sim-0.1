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

- **Sol 300, nobody dead**: start_4crew (seeds 20261220, 7 and 2) and start_tight (seeds 20261220 and 7). The two main starts ran once more on the finished report code, also with 0 deaths. After that only one line in Survey.cs changed, for speed.
- **No line came back within a week** in 1,500 printed evenings of those five runs. They were made before the last wording edits; the loader check holds for any wording. (The Runner's `--evenings` prints them.)
- **1000 people**: 0.143 ms a tick before and 0.148 after (means of three alternating runs of 20,000 ticks each on a quiet machine), and 0.140 for both on another seed over 40,000 ticks. Any difference is about the size of the spread between runs. The report itself is worked out once a sol: 0.3 ms at 1000 people, about 5 ms the first time.
- **Saves**: same format. Save and load at sol 2 gives the same colony. `--check-build` passes.
- **On screen** (1920x1080 and 1280x720): the busy, dull and worried evenings, "Good night", the worry's button, the list under the report, a hole in the hull taking the card, a lesson waiting its turn, and the report gone by the next morning if nobody reads it.
- **The evening after a death** was staged (one person starved on purpose, in a scratch copy) to see the card: ![After a death](evening-report/after-a-death.jpg)

## Known limits

- The log in older saves does not say who did things, so the first evening after loading one may name nobody.
- One dry line is all there is on 30% to 67% of evenings, most on the calmest runs. That is the brief, but it may feel like a lot. The wording and most of the thresholds are in `data/evening.json`.
- "Everybody is content" is the most common good line on a calm run. The words change; the news does not.
- While red trouble holds the card, the report waits. If the trouble lasts until morning, that evening has no report.

## Review changes (before the merge into main with the one-card fixes)
- Just after a load the report waits for the forecast. Made without it, it missed the battery warning, and the warning then pushed it off the card.
- 14 more dry lines (27 in all), so one comes back after 27 sols at the soonest.
- The next goal is named on a sol one was met, else every third sol (`goal_every_sols`), not the same one night after night.
- Three worry lines reworded: they promised a button or a fix before noon, which a storm does not have.
