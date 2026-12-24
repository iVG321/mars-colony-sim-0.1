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
