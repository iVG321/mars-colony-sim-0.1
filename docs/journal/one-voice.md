# One voice: goals, needs and HALE-9's one card

Branch `task/one-voice`. It carries PR 72 (the tech map) merged in, because the card and its rows build on it.

## What was wrong
On sol 0 the Goals tab said solar tiles, while HALE-9's line and the top "Needs you" row said crew quarters for a ship 52 sols away,
with a greenhouse and a vault below that nobody can build for a hundred sols. Two lists, two buttons.

One plain bug was behind part of it: the hint for "the next goal that is a building" compared with the count in earth.json (10 tiles), not
with what the goal asks for on this start (16, through goal_counts). On the normal start it thought the tiles were done and pointed at the next goal.

## The plan
1. HALE-9's words and levers as data: `data/hale.json`.
2. Advice: one current goal, joined with the row about the same thing; far-off rows wait; people rows say who and where; one card record.
3. Sim: no new work in a room that is dangerously cold, except what mends it.
4. View: the card top right, the console lower, the full list opens from the card.

## What was built

**One current goal** (`DeckGoals.cs`). Every open goal is judged: Do (there is a button), Going (the crew are on it), Wait, Later. The first Do is the
goal that counts, unless the crew already have more than `busy_sols` of work. The row about the same thing and the goal are one row that also
shows the pay. Goals further than `goals_ahead` (14) down the list never speak.

**Things far ahead wait.** Beds for a ship show when their goal is next, or when the time left nears build time + `beds_margin_sols`. A kit home put up
at sol 19 stood empty and cost heat every night until 52. The greenhouse and the vault are rows only when they are the current step.
"Needs research A first" is on the tech map and in the Build tab only.

**No hidden list.** The bot of `--follow-hints` presses what `Deck.Speak` gives the player, nothing else. No early lead turned out to be needed.

**HALE-9's card** (`DeckVoice.cs` makes it, `HaleCard.cs` draws it). Order: something happening this minute (`Need.Now`: a hole, people freezing or short of
breath), then the deaths ahead, then the first loud row with a button, then a goal just paid, the goal or another thing to do, the goal that is under way, a calm
line. The words are in `data/hale.json`. The foot counts the rest and opens the list (N). The console lost his line and the Needs you tab.

**A place for the evening report.** `HaleTalk` is anything he says that is not about the state now. Lessons use it. Real trouble takes the card from it
and gives it back. The report should be one more `HaleTalk` (see `Hud.Refresh`, `Lesson.Now`).

**People** (`DeckWho.cs`). Name, place, temperature, why the heater does not do it, what happens if you do nothing. The button shows the worst off, each
click the next one. Red only with nowhere warmer to go, under an order of the player, or below `chill_red_level`.

**No work in a dangerously cold room** (`HeldCold`, Industry.cs). Work that can wait is not started under the cold harm line. Not held: repairs, the life
support band, a seat the player gave somebody, and the spares bench while there are too few spares for one repair.

## Found on the way, and mended
- "Shut the quarters down" and "switch them back on" took turns every half sol for 20 sols (main does it too). The O₂ row now counts a home that is
  switched off as there, until `close_home_sols` before the ship.
- Three holes in the hull, and he spoke of buffer gas. That is why `Need.Now` exists.
- "T1 base (Buffer valve) waiting" and one more like it are now one row: "Buffer gas: none left", with the button.
- Seed 2: the rover was sent to the outcrop 143 times. It parked 22 m off and `reach_m` was 20. Now 25.
- "8 deaths by sol 27" with four people here counted the crew of a ship on its way. It says "First death by sol 27".

## Traps
- An "of the state" row without a button must still say who, where, why. Stage the disaster and read the card: `--trouble`, a switched-off base,
  thinner walls in a scratch copy of the data.
- The runner in a scratch folder needs `data/` beside it, and must be copied after the build, not before.
