# Clean-up, 28 December

24 small finds from Ivo's play and the handplay bot, one commit each (the number leads the commit message): what the cards, tags and HALE-9 say,
two rules, and a few drawings. Save format stays 39.

What behaves differently, not only reads differently:

- A site's home is its oldest room with bunks, by id. Before, a second deck moved the base down the layout and the crew quarters took its role.
- Only a big flare (events.json `big_power`) sends people to the best covered room. Under it they come in and stay where they live.
- Cells that come with a battery upgrade arrive as charged as a new battery's.
- The renamed buildings (Oxygen plant, double; Atmosphere processor, double; CO2 scrubber) changed their display names only: no save key holds them.

Levers added: hints.json `ready_within_sols`, `close_home_new_sols`, `power_card_just_frac`; events.json `big_power`.

Still open: the quick bot's ENDLESS SUIT notes. There is no suit clock in the sim yet (find 21), so nothing sends a person in before their next meal
or sleep.
