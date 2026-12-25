# One console (branch task/ui-1-console, part 1 of the UI job)

Ivo, 25 Dec 2026, on the pictures: "Perfect". On the old strip: "the entire top strip MOVES as the values change". View and words only: no rule changed,
the save format stays as it was. Pictures: `docs/shots/ui-1-console`.

## How it works

- `data/console.json` holds the sizes: strip heights by the window's height, each display's widest reading, HALE-9's corner, everyday words for the search.
  Read by `game/View/Console/ConsoleLook.cs`.
- **Top strip** (`TopStrip.cs`): a display is as wide as its widest reading, so nothing moves. Too narrow a window goes to a tighter look, and then leaves displays
  out, by the window's size only, never by a value. O2, CO2 and N2 share one display. The hover card is the last thing in the Hud, so it is over everything.
- **HALE-9** (`HaleCard.cs`): the top right corner, one size. A lesson, the evening report or his list grows it downward.
- **Bottom strip** (`ConsoleDeck.cs`): one height for all tabs. `DeckBody` shows the tabs, `PickCard` the card of whatever is picked, `KeyPad` the pad.
  What the two card keys and the pad hold for each kind of thing is in one place: `Hud.Pad.cs`.
- **Build** (`BuildMenu.cs`): one row of keys, only those on screen exist. `BuildCard` floats over the strip for the key under the mouse, else for the one HALE-9 asks for.
  Search: every word typed must fit; name first, then everyday words, group, description. A letter typed there is no order and does not steer.
- **Advice**: a `DeckCard` has `Panels`; "IN A DAY" is a table of takes and makes (`DeckRow.Mid`). Without Earth, Earth link and Forecast stand in the Colony tab
  (EARTH AND AHEAD); `Deck.QuietNeeds` lets HALE-9 speak when Without Earth is under `quiet_low_sols` (8, `hints.json`).
- **Camera** (`data/camera.json`): keys ramp up in 0.2 s and glide out in 0.25 s; the mouse drag stays 1:1.

## Decided on the way

- Select similar takes what is on the screen. Switch off and priority go to all of them; taking down and power sources stay one at a time.
- Copy puts the kind in the hand, turned the same way. A built-up building copies its lowest tier.
- With nothing picked only Photo is on the pad: the other five come in part 4.
- The Crew tab has two page keys, Workplaces (U) and Job order (J).
- Upgrades opens with the next tier first; the old "Next tier" button is gone.
- The number of dead is only in the crew's hover and with HALE-9. A storm or flare takes the sun display's label until the weather display of part 2.
- "The base" stays where it means the colony; "T1 base" is Main Hab, T2 and T3 are Second deck and Third deck. Ids are unchanged.

## Known

- A bigger interface scale is held back where the window is too small for it (`data/console.json` window.least, 1280x660): 1280x720 stays at 100 %, 1600x900 goes to 125 % at most. 1920x1080 takes 150 %.
- The tech map has no key of its own on the console before a science lab stands: K, or a locked kind in Build.
