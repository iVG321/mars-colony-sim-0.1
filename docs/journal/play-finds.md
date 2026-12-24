# Small finds from the play (branch task/play-finds, 24 Dec 2026)

From `cli-mailbox/findings-play.md`, the finds marked main: 8, 9, 11, 12, 13. Off main 364fb1a. View and words only: no rule, no save format.
Pictures: `docs/shots/play-finds/` (the number of the find first).

- **13, Babies row** (Advice/DeckPeople.cs). Not shown until somebody has landed after the first crew. Every wording is short enough for the
  column now; the whole sentence is still in the hover.
- **12, the pad** (CrateLayer). A landing is about 200 crates and the pad draws 32, so it always looked full. The stack is now a share:
  full at `pad_stack_crates` in data/crew.json (200). Normal start: 32 drawn on sol 0, 17 on sol 30. A small delivery adds a crate or two.
- **11, the supply drop** (Models.Drop.cs, ShipLayer). A twelve-sided capsule: burnt heat shield, soot up its sides, four legs, a cargo door that
  is shut in the air and a ramp on the ground. Striped parachute with lines; its cloth lies beside the capsule for the sol it stands there. It
  slows down over the last metres. Drops land 2.5 m apart, so the capsule stays within 1.25 m of its middle; two cloths can overlap.
- **9, portraits** (View/Portraits.cs). A small viewport with a world of its own and three lamps; drawn once when somebody else is picked. Same
  figure, colours and number as in the world, so card and person match. A group's card keeps the plain silhouette. A child gets a full frame.
- **8, shower and bed** (View/CoverLayer.cs, cover.gdshader). While somebody washes, a pale curtain hangs across their shower and steam rises
  (FxLayer). A sleeper in a bed has a blanket; its shape follows how they lie (back, left, right: `Acting.Side`). Both wear a T-shirt and shorts
  instead of the overall (crew.gdshader; 32 added to the room's light in the custom data). They stand 10 cm further back in the shower, and
  `wash_arm` in data/motions.json keeps the arm in, or a hand came through the curtain.

Checked: build with 0 warnings; hint bot on both starts to sol 300, nobody dead; `--check-build`; `--check-saves 20 --sols 60`; pictures of each.

Left alone: at night with the roofs off the wash station and the crew quarters are far too bright (white walls near burnt out). That is their
own light, they are not lit like the first base yet. The beds' own blanket shows as a few specks at the edge of the new one, close up.
