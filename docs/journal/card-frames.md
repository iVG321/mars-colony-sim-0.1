# Card frames, wear and switches (2 January 2027)

Ivo saw the new borders, wear and switches in the test build and said "lgtm merge it". This is the interface part of task/skeleton-18-controls on main. No rule, number or save changed: everything is in src/Advice and game/, and `_frame` in data/console.json is how the frame looks.

- Frame: `CardMetal`, `WornMetal`. Scratches come from the worst machine in the building, dust from the building itself.
- Power is a switch, the night shift is a switch, Wash and Meals are sliders on the Colony tab (`SwitchPaint`). The crew's page is as it was.
- Priority is a lever on the card (`PriorityGate`, `DeckLever`). Click a notch or drag. A screw: it cannot go there. A padlock: it is fixed.
- Upgrades: the numbers it changes, on the hover and on the plate (`DeckEffects`).
- Check on a card sends somebody to look at that building; Check-up does the round HALE-9 asks for. Check-up has the place of the Photo key: the album is in the Log tab and on F2.
- In a small window a card that is too full has its picture behind the name.

Not here, because main has no rule for it: Saving / Auto / Push, the slow reactor start, the research lanes, trays.
