# Tech tree in the dust (12-26)

Ivo, after starting the soil test: "that screen SCARES ME!", "it should really start with 1 node to unlock for you and the rest hidden behind a fog filter",
"it will be a wide tree! But we should start simple so a rookie doesn't get overwhelmed". And for the opener: "the hale-9 prompts me to do a simple soil experiment and the
colonist takes a sample and analyzes it in the lab". Later, on the empty side: "maybe some extra info here about whats running now or what's already done? Be creative".

- The page (`game/View/TechMap.cs`, `TechMap.Lab.cs`, `dust_map.gdshader`) draws `data/tech.json` `tree`: 28 boxes, each one lab job. A box is Dust until all of its `after` are
  known; then the dust opens round it. The page fits what is known, so it starts close in on one box and ends at the whole tree.
- What the crew landed with has no box. Research no longer waits for its building tier, only for the tree; buildings still wait for their tier (the panel says so where nothing makes the material).
- Research finished in an old save stays finished, whatever stands before it. Save format stays 37: the errand and "done once" of repeatable experiments are marks in `_tMade`.
- The walk: `src/Sim/Fetch.cs`. The player names who goes or HALE-9 picks who is free. By day only, not in a storm or a flare. Whoever is called off is replaced.
- Beside it: the bench now (who has the job, time left) and the lab notebook. Day and name in the notebook come from the colony's log, so results older than the log's 500 lines have neither.
- `Deck.Toward`: when HALE-9 wants something out in the dust, he presses the box on the way to it.

Suggestions of Claude's, not Ivo's: the order of the boxes, their names, all the lines and notes.
