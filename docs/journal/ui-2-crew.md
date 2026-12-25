# Crew, weather, ice tags (branch task/ui-2-crew, part 2 of the UI job)

Ivo, 25 Dec 2026: "the storm is here and i don't see the weather anywhere on the hud", and on the blue rings: "we've outgrown this style a while
ago and now it just sticks out". View and words only: no rule changed, the save format stays as it was. Pictures: `docs/shots/ui-2-crew`,
`docs/shots/crew-layouts`.

## How it works

- **Crew tab** (`CrewPage.cs`, words in `src/Advice/DeckCrew.cs`): People (opens first), Workplaces (U), Job order (J). The CREW display on the top
  strip opens it. Up to `plates_most` (24) everybody has a plate (`RubberKey.Person.cs`): face, name, doing, where and until when, mood. Worst off
  first. Past 24 a list with one thin row a person; only the
  rows on screen are drawn. Search goes by the start of a name. First click picks, second goes there.
- Unhappy is a low mood or a need running short, with the reason in amber. In danger (short of air, water or food, freezing, sick) is red.
  Free: no job, indoors, grown up, not sick.
- **Faces** (`Portraits.cs`): one small room for all of them; the last 72 small pictures are kept.
- **Weather** (`Deck.Sky`, `WeatherTip` in `DeckStorm.cs`; `TopStrip.cs`): in place of the sun, always with the temperature outside. One width: made
  for the longest word and count in `data/console.json` "weather". A flare goes before a storm, a storm before the hour. Haze and clouds have a sign
  and a colour in data; `Deck.Sky` has to say `hazy` or `cloudy` once the simulation has them.
- **Ice tags** (`IceTags.cs` places and draws them, `ScoutLayer.cs` says which there are and draws the ground, words in `DeckIce.cs`): full drop
  surveyed, hollow drop and `?` radar only, amber nobody has looked. They keep off each other, the buildings, the map's words, both strips and
  HALE-9; one with no room shows its dot alone. The outline is the patch's own shape, walked once, the first time it is hovered.
- The great ice sheet is `rich_name` ("Rich deposit"): on its tag, its card, in the news line, the goal and HALE-9's words. No tonnes.

## Decided on the way

- The search area of a spot is a soft amber shade: on hover, for all spots while a route is drawn and in the ice view, and for the one under the
  pointer while somebody is picked.
- In the tightest look of the top strip the count stands over the word ("in 3 sols" over STORM) and the speed keys are narrower. The weather never
  goes, so at 1280x720 with 150 % scale water and food do; at 1280x720 with 100 % everything now fits.
- A flare lights the crew display, as before; the weather has its own colour and no alarm frame.

## The page for many people: since built another way, see `ui-2b-crew-page.md`

Three layouts were tried in the real game at 12, 200 and 1,000 people: a lamp board, the line, the open base. The code is in commit 430b43b
(`CrewBoard.cs`, `--crew-layout A|B|C`, `--crew-mix N`) and was taken out after. **In those pictures what people do, where and how they feel is made
up**: in the dev colonies nearly everybody is the same. "Your own people" is the first four there. Marking your own needs a place in the save, and
the save has none yet: that is a question for Ivo with the pick.

## Known

- Two rows of plates (more people than fit in one) leave out where somebody is and until when: the strip has no height for it. Their card has it.
- A job with a long name is cut on a plate at 125 % scale and up.
- 1,000 people were looked at, not timed: Ivo was playing.
