# What is in this version

18 sols, four people, one storm. A throwaway version, never merged. Start it with `play.bat`. It saves in its own folder ("Mars Colony Sim SKELETON 18c").

**Footprints and storm dust (2 Jan). Only how it looks; saves and rules are untouched.**

- **Footprints stay as you zoom out.** They used to vanish within two notches of the wheel. Now they are all there from close by and get fainter and softer with each notch, over about eight, and the worn path under them is what is left. Far off a print is never drawn thinner than three pixels, only paler, so it does not flicker.
- **Dust in the storm, slightly more of it.** Thin pale snakes of dust run low over the ground, bend round the buildings and light up when they cross a lamp's light. Gusts come and go. A thin veil blows off the edges of the roofs; it is faint on purpose. The old streaks are still there under it. All of it goes the storm's own way, grows with the storm and stands still on pause.
- **Left out:** dust off crates and machines. They stand well inside their pads, and the veil hung in the air beside them. Rocks do not bend the snakes, only what you built does.
- **Cost:** 5.7 to 6.0 ms a frame in his storm scene, on this PC with nothing else running (60 a second needs 16.7). Not timed with a big base.
- How far the prints reach is `print` in `data/marks.json`.

**One power switch instead of the storm card (2 Jan). Your old saves open, in Auto; no new save format.**

- **HALE-9 no longer asks what the storm battery pays for.** The card, its popup and the picks behind it are gone. Whatever older parts of this file say about choosing that is history.
- **The switch is on the Power tab, for the whole base, all game long:**

| | draws on the battery | down to |
|---|---|---|
| Saving | life support, rooms with their heating, growing food | your own steps (33 and 50%) |
| Auto | everything, each to its own step | 75 / 66 / 50 / 33 / 0, untouched |
| Push | everything | 10%; under that only life support |

- **Under it stands how long the battery lasts:** "The battery lasts till sol 15, 06:10", or "does not run out through the storm" with its lowest. A flip gets its answer from a short look ahead (5 sols, or to the end of a storm you know of) while the long forecast runs. A storm nobody has told you about is never given away.
- **HALE-9 states it:** "At this rate we're dark on sol 17". His button only opens the Power tab, and the switch glows while he says it. He says it round a storm, and at any time on Push.
- **The lever on a card counts in every place.** Move it or the switch and a machine that may draw now is called back to at once; before, it waited half an hour. The card says how far it goes: "One priority up: it runs the battery down to 50%."
- "Idle hands" still offers the dark workshop or lab, now as one priority up.
- **All of it is data:** `battery.modes` in `data/spine.json`, beside your numbers. The solver is still the only thing that cuts.

*The storm, played once in each place (industry, same map)*

| | battery lowest | coldest home | without power, of 96 h | steel by sol 20 | hurt |
|---|---|---|---|---|---|
| Saving | 80% | 20 °C | smelter 87, lab 68, workshop 38, drill, melter and digger 11 | 327 kg | nobody |
| Auto | 66% | 20 °C | lab 42, smelter 32, drill 14, melter and digger 12, workshop 0 (the bot moved it up) | 335 kg | nobody |
| Push | 10% (sol 15, 06:00) | 20 °C | lab 23, workshop 9, drill, melter and digger 5, smelter 2 | 358 kg | nobody |

"Without power" counts any hour one of them got less than half of what it asked for. Life support was never cut. Push from sol 1 to sol 60: nobody hurt, lowest 10%.

- **Push is a real risk, but not by itself:** the reactor carries the air, so nobody is hurt while it runs. With the reactor switched off on the storm's third day, life support goes dark after 5 hours on Push, 12 on Auto and 14 on Saving, and with nobody helping the first die after about two sols. On Push HALE-9 had warned two sols before.
- **The workshop one priority up, on Auto:** with steel to work on it ran 50 hours in the storm instead of 25, and made 85 kg of beams instead of 33. Where the steel runs out first it gains almost nothing.

*Chosen by Claude*

- In Saving the ice drill and the melter wait too: they make water, they don't grow food. One priority up brings them back.
- On Push the battery charges first only under 10%, or the machines would wait at your 40%.
- On Push "dark" means down to 10%: the machines stop there. The rooms go on while the reactor makes enough.
- In a storm the workshop makes up to 100 kg of beams past its usual level if its lever is up or the switch is on Push.

*Checked:* the switch and the lever with real mouse input at 1920 x 1080, the switch at 1280 x 720 too; HALE-9's button; seven saves open and save the same, yours from sols 1, 8, 11 and 13 and one from the middle of the storm with a choice made; four ways of playing to sol 20, the normal and the tight start to sol 300 on Auto, nobody dead.

*Weak spots:* on Saving and Auto this storm is still soft: 20 °C everywhere. In the first seconds after loading, the line says "Working it out". Frame times were not taken and `tools/gate.ps1` was not run.

**The research page in five lanes (2 Jan). Same 40 boxes, needs and hours; your old saves open.**

- **Five lanes:** water, air and gas, metal and building, power and signal, food and people. Each has its colour and the sign the build menu already uses. Nine boxes sit one row lower, and a box never moves: the page no longer zooms.
- **The plate beside the picture says how a box stands:** the time it takes, percent and a bar while it runs, what it lacks ("need 1" under a rock, water, an ice core), a tick on a darker plate when done. It reads without colour.
- **The frame says what kind of work it is:** thin for a test of up to 4 hours (flask), chunky for a longer study (book), round corners for what runs by itself (hourglass).
- **Picking a box lights the way to it.** What is still to do on that way has a frame in its lane's colour. A need in another lane is a small sign under the box; a click on it picks that box.
- The side panel has the picture, the lane and small displays for time, rocks and water. Frames, keys and glass are the ones from the building cards; the page's own frame wears as the science lab does.
- **All of it is data:** `lanes` and `tree` in `data/tech.json` (lane, place, colour, picture), sizes in `data/console.json` under `research`. Places and colours are Claude's, after the drawing.
- **Seven pictures are still to paint.** Until then a line sketch stands there. Save a square PNG as `game/art/research/` plus `bottle`, `binder`, `film`, `panels`, `wind_log`, `trays` or `storms`, and it is used at the next start.
- *Checked:* picking, starting a job, a shape in the dust and a need sign with real mouse input; sol 1, 8, 11, 18 and 75; a job that finishes while the page is open; 1600 x 900 and 1920 x 1080. Five saves open and save the same, and the four runs to sol 20 came out as before.
- *Weak spots:* at 1280 x 720 the letters are small. Fifteen boxes use the building's photo on orange ground, which looks different from the painted icons. Water works, Robot haulers and Air plant were only seen as later boxes or shapes in the dust.

**Storm dust, the black sand, moving a digger (night of 1 to 2 Jan). Your old saves open; all of it is for every colony.**

*The reactor in the storm*

- **Its dust is sixteen times slower:** `dust_loss_per_sol` 0.08 to 0.005 in `data/buildings/power.json`. One brushing in the whole storm is enough; if nobody ever goes, 74% of its power is left. (Target from your task, the number is Claude's.) The solar panels' dust is as it was.
- "Dust chokes" is said only under 60%; before that the card just says how much dust there is. Under a clear sky people wipe it by themselves, like a panel.
- **The storm is soft now.** Your battery steps are untouched and nothing else was changed to make up for it. How it should bite is yours to pick.

*The black sand*

- **The yellow line is the rule:** a digger whose middle is inside it gets the rich rate, in old saves too. The card gives the line's own width, about 43 m; it said 60.
- **The ghost says what a spot gives:** 4.8 kg of iron sand an hour on black sand, 2.4 on ordinary dirt. Ordinary dirt is amber once black sand is known, and still allowed. The line stays on the ground while you place or move a digger.

*Moving a digger*

- **The two halves know each other.** Call off the new site (or Ctrl+Z) while the old digger is still coming down and it stands again; call off the packing up and the new site goes too.
- **Another spot:** a key on the new site's card, until its crates are there. A rover on its way turns to the new place. Levelling already done is left behind.
- **No dead "No digger to spare":** the card says where the digger is, being packed up or in its crates on the haul rover, with a button that helps.
- Crates no site wants any more come off the trailer at home, by night and in a storm too.
- **In the save:** one more text mark in a list that was there already. No new format, old saves open.

*Far work*

- **Everything farther than 100 m from every room is a ride** (`ride_from_m` in `data/carry.json`): kits, builders, later shifts and loads already were; repairs with their spares are now. The rover waits and brings everybody home. Digger, drill and smelter run by themselves, so nobody has a shift out there.
- On foot only when no rover can go, and the card says why. Still on foot: a look you send somebody to take yourself ("Check").

*Dig site and ice well*

- **Their button comes only with their kit.** Until then the card says what the thing is for and what is missing. Without a kit a click was refused, but dragging laid out a site that waited forever.
- Kits for the dig site and the soil oven are sold nowhere, and the build menu still lists both. Left alone: that is a design talk with you.

*The blotchy card and the hidden corners*

- **The blank plate on a card is calm metal** at every width. Dust lies along its edges, most at the foot. The blotches were one small dust sheet laid side by side over the whole plate. A panel at 93% is a little dusty; before, any panel waiting to be wiped looked filthy.
- **A picked solar panel has its yellow frame on its own leaning edge,** and it shows over its neighbours and through the storm. On the ground it seemed to hold the next panel too. Other buildings keep their frame on the ground.

*Checked*

- Four ways to sol 20 on the final build: nobody dead. Lowest battery in the storm 50 to 66%, coldest home 20 degrees, life support never cut. In the dark first the science lab (1.2 to 2.8 sols in all), then the workshop (up to 1.3). 179 to 209 kg of steel by sol 13. The bot brushed the reactor once in the whole storm.
- Normal start to sol 300: nobody dead, lowest battery in the storm 64%, lowest ever 45% (sol 125).
- Tight start to sol 300: nobody dead. The battery is empty at times from sol 2.9 and in the storm, life support cut for 1 hour of 96.
- Three of your saves and one of the bot's open, play on, and save and load the same.
- A cancelled move at every stage, on a save with the black sand found: nobody there yet, half packed, on the rover, at the new spot, another spot before and during the drive.
- At 150 to 170 m: builders, later shifts, kit, loads and two repairs all rode and came home together.
- The plate clean, fully dusty and fully worn, at 1600, 1920 and 2560 wide.

*Weak spots*

- Crates coming off the trailer while a storm blows were not tried by themselves.
- `tools/gate.ps1` was not run; the same runs were made by hand.
- Frame times were not taken, because you were playing.

**Rovers, the battery and clearer cards (1 Jan, late night). Your old saves open; all of it is for every colony.**

*People and rovers*

- **People climb out where they work.** They unload, carry the crates and build on foot beside the rover, then climb back in and drive home. The same when loading. Levelling with the blade is done from the seat. On foot, suit air and tiredness count as on foot.
- **One rule for all rides:** a job outside more than 100 m away takes a rover (`ride_from_m` in `data/carry.json`; it replaces 90, 70 and 100 m). It covers kits, building, test holes, ice, dirt, sand and slag. Two who go to the same place go together and the rover waits for them.
- **On foot only when no rover can go,** and the card says why: storm, dark, flat battery, none free.
- **Why two walked back to the ice drill:** once the whole kit lay there, the old rule said "whoever is free walks". Now they drive out again after the night, a meal or for air. (Claude's choice, where they could also have stayed.)
- **"Unloading (0 kg left)" was only words.** The trailer was empty and they were building. The card says so now.
- Left as it was: outposts past 530 m keep their own rule. (Repairs at a far machine ride too since 2 Jan.)
- **Rovers pull away and brake.** 1.7 s to full speed at 1x, a loaded haul rover 3.8 s, and they stop where they change between forward and back (`pull_away_s`, `brake_s` in `data/vehicles.json`). It is in the planned drive itself, so the picture and the saves agree. (Claude's choice and numbers.)
- **The second trip follows the first one's tracks** and leaves them only on the last stretch (`trail_cost`). The more trips took a line, the stronger it pulls.
- **They back round when the way lies behind them,** instead of driving a wide loop (`turn_back_deg`, 80 degrees). The 16 m circle stays.
- Surveys still go over new ground, in a loop.

*The battery*

- **Your steps are back:** Low 75%, Normal 66%, High 50%, Essential 33%. The reactor stays at 7 kW.
- **The storm no longer bites.** What you choose for the storm runs the battery down only to the food step, 50%, and then rests. Before it went to about 10%.
- Two ways to give it teeth back, for you to pick from: (a) in a storm your choice may go below its step, to a floor of its own such as 10%; (b) a longer or darker storm (`hold_sols`, `peak_insolation` in `data/events.json`).
- Tuned around the lower steps and not changed back: the storm itself (sol 14, two sols at its worst, 5% of the sun, 20 times the dust), ice drill and melter in the Normal group, building work in the Essential group.

*Cards*

- **Priority is a gear lever:** a notch and a lamp for each level, an amber knob to click or drag. PgUp and PgDn move the same one. A level it cannot have is a screw that says why. Life support is locked at Critical.
- **An upgrade's hover is numbers:** a line for each change, by how much, what it was and what it becomes, and the price in the same form. They are worked out from this building and `upgrades.json`.
- **The wind turbine's card shows night, day, a whole sol and a dust storm.** The small one: 1.1 kW at 02:00, 0.18 at 14:00, 14 kWh a sol, 31 in a storm. The tall one 37 and 82, the wind plant 117 and 257.
- **The lab's results wait on HALE-9's card until you read them,** also in the save: what was found, what it costs, the way out with its button. Which of three causes hid the salty core from you is not known (the card's time ran out, the tech map was open, or a save was loaded in between); all three are closed.
- **Ice tags stand only over their own ground.** Spots that had left the screen kept their old place and hung over the proven ice.
- **Sliders can be dragged,** and at 1600 x 900 the cards fit without scrolling. At 1280 x 720 some still scroll.

*Checked*

- Every new switch, slider and the lever pressed with real mouse input.
- Four ways to sol 20 on the final rules: nobody dead. First 25 kg of steel on sol 2.9 to 6.0, 179 to 209 kg by sol 13 (185 to 230 before the rovers pulled away slowly). Lowest battery in the storm 50 to 66%.
- Normal start to sol 300: nobody dead. Lowest battery in the storm 50%, lowest ever 34% (sol 211). First 25 kg of steel on sol 3.3, 179 kg by sol 13. In the storm the science lab goes dark first (sol 13.5, 1.7 sols in all), then the workshop (13.9, half a sol). Nobody cold, life support never cut.
- Tight start to sol 300: nobody dead. The battery is empty at times from sol 2.9 and in the storm, life support was cut for 1 hour of 96, first 25 kg of steel on sol 22.9.
- Your two saves (sol 8 and sol 11) open, play on, and save and load the same; a save made while a rover drives as well.
- 12 round trips to the ice on your map: all arrive, and a route is planned in about 1 ms instead of 14.

*Weak spots*

- A rover that sets off from the cargo pad for its own pad still drives a wide circle now and then; out of eleven trips, one.
- If something is placed while a rover drives, it stops at once and pulls away again.
- About 5% less steel by sol 20, because the rovers take longer.
- How the rovers' pulling away looks at 5x and 10x was checked by numbers (no jolt over 1% of top speed in a second), not by eye.
- Frame times were not taken, because you were playing.

**Slower reactor and new controls (1 Jan, night). Your old saves open and keep their full reactor; the new look and the Check keys are for every colony.**

*The reactor takes three sols*

- **Its very first start comes in thirds:** a third on sol 0, two thirds on sol 1, full about noon on sol 2.
- **Each next step follows a check.** A step takes 6 hours, then the metal settles for 12, then somebody looks at it. HALE-9 asks for it in the morning; the key is on the reactor's own card too.
- **Nobody goes:** it takes the step by itself a sol later. A forgotten check costs time, never the power. (Claude's choice: a reactor stuck for good would be a trap.)
- **A check beats the other steps on HALE-9's list,** even when everybody is busy building: it is a third of the power for an hour of one person. (Claude's choice, found with the bot: before, the second check came half a sol late.)
- **Every later start takes 6 hours,** as before, after the wings for example.
- **Only colonies started from now on,** and not the tight start. A second Kilopower in such a colony warms up slowly as well.
- Numbers: `first_*` in `data/buildings/power.json`; who gets it: `reactor_first_start` in the scenario. The save format is the same.
- Checked: seven runs to sol 20 (four ways, three other maps), nobody dead. Full power on sol 2 in all of them, the main hab never under 18 °C, the battery never under 65% in those sols. First 25 kg of steel on sol 2.8 to 3.8; 5.9 on the way that builds its smelter last (5.0 before). Your two saves open at 7.0 kW.

*Check, outside HALE-9's card*

- **Check on every building's card:** one person goes, looks and tells you how it is.
- **Check-up at the bottom right, under Clean panels:** sends people to everything that waits for a look: air, water and battery on the first day, the reactor later. It glows while something waits. With nothing waiting it is the same round again.
- HALE-9's button, Check and Check-up do the same thing: whoever presses first, the others know.
- **The Photo key made room for it.** The album is still on F2 and in the Log tab. (Claude's choice: the six places were full.)

*Frames*

- **One heavy frame for the whole card,** after the chunky picture: 5 pixels everywhere, cut corners with a bolted bracket, one small notch a panel, hazard paint in one corner of the picture only, where there are no numbers.
- **The numbers kept their room:** the metal took it from the margins.
- **It wears with its building.** Clean steel down to 85% condition, then scratches and rust, well worn once the crew want to mend it. Mars dust on it when the building is dusty. The buildings in the world look as before.
- People, rovers and ice have the same frame, always clean.
- Sizes: `card` in `data/console.json`.

*Switches*

- **On and off is a switch** with a lamp: POWER ON, POWER OFF. It shows how it is now; the key X still works. Before, the key said what a press would do.
- **The night shift is a switch** under the moon.
- **Washing and meals are sliders** with three stops: click a stop.
- **The state of a building is a round lamp** in a ring.
- The stock level kept its minus and plus, with the new metal. It has no highest level a slider could end at.

**Sols 6 to 20 (1 Jan, evening). New colonies get all of this. Your old saves open and keep the machines they landed with.**

*Two diggers*

- **The landing brings two diggers and no ice drill.** It is one machine: a bucket on dirt, a drill on ice. Set a digger down on proven ice and it stands there as the drill. Both on dirt means no water.
- **Moving one:** TAKE DOWN on its card, then "Move it", then click the new spot. Packing up, hauling and setting up is about a sol. The crate goes by rover when the spot is far.
- **Ordinary dirt gives half:** 2.4 kg of iron sand an hour. A smelter eats 4.5, so two diggers a smelter.
- **HALE-9 warns** when every digger is on dirt, none is left in its crate and the water has about 13 sols to go. Once the ice is proven his step offers "Move a digger there".
- **The tight start keeps the old rules** (one digger at 4.8). With half the iron it runs out of spare parts around sol 190 and all twelve die, one digger or two. It needs something else to live on first; yours to decide.
- A colony from before keeps its own ice drill crate and its 4.8 everywhere (`data/old_diggers.json`).
- Checked: four ways to sol 20, and two more with both diggers on dirt first and one moved later: nobody dead. Normal start to sol 300: nobody dead. The first 25 kg of steel comes on sol 2.8 to 4.9, the drill stands on sol 4.3 to 8.2.

*Black sand*

- **A second hunt, with the ice hunt's own code.** Orbit shows a dark patch 110 to 210 m out. People go by rover and make test holes: warmer, colder. About 4 holes settle it. Right click aims the next ones, and autocast works as on ice.
- **Three patches a map,** shown one after the other. Each is black sand 6 times in 10, and one at least always is. Three holes with nothing in them: "Only dark rock", and the next patch is on the map.
- **A digger on it gives 4.8** and the haul rover brings the iron sand home. It does not run out.
- **It keeps out of the ice's way:** it has its own standing order, nobody goes by themselves while the ice still needs people, and HALE-9 mentions it only once the ice is proven. The picture from orbit comes with the mast (below).
- Checked: four ways and three other maps to sol 20, nobody dead. The sand is found about two sols after the picture, and one map had two patches of rock first.

*The ice core goes through the lab*

- **The drill waits for the lab's test of the core, 4 hours.** The trips don't wait: the holes go on with or without a lab. The last hole's core rides home with whoever drilled it.
- **No lab yet:** "The drill waits till a lab has tested the ice core, and there is no lab yet", with a button for the lab.
- **Somebody takes the seat by themselves** as soon as there is a pair of hands, by day, indoors first. Without that one map built for ten sols with the core beside an empty chair.
- **HALE-9 offers a digger to the black sand only once a drill stands.** You can still do it yourself.
- **A bug found on the way, in every colony:** a building whose crate weighed 399.99999999999994 of 400 kg was never finished. An ice drill stood at 97% for ten sols. Fixed.
- Checked: seven runs to sol 20, nobody dead. The drill stands on sol 5 to 10 (4 to 8 before the lab's test), water never under 189 kg.

*The comms mast*

- **Its crate lies on the pad from the landing:** 700 kg, 8 hours of work. It needs no lab first.
- **The picture from orbit comes a sol after it stands,** with the dark patch on it. So the black sand hunt starts with the mast.
- **Word from home** is a new bar on everybody's card, "From home". With the base's own dish they get text messages and it stays half full. The mast brings video letters, and it fills in a few sols.
- **From sol 7 nobody gets past "content" without it** (mood stops at 74%). With it "in high spirits" is possible again. Numbers: `home_*` in `data/people.json`.
- HALE-9 lists the mast from sol 5, after the holes in the ice. It is one step among the others.
- Checked: seven runs to sol 20, nobody dead. The mast stands on sol 5 to 14.

*The research page*

- **The next two rows can be read:** the name, what it opens and what that is good for. Behind that is fog.
- **Short tests at the bench:** ice core 4 h, where does the heat go 3 h, Martian soil 4 h, a bottle of Mars air 3 h, first brick 3 h.
- **Some run by themselves for sols, two at most at a time:** two panels (2 sols), listening to the reactor (2), wind log (3), two trays (2 h to set up and 20 kg of water, then 7 sols). Nobody's hands needed, no seat taken.
- **Martian steel blocks nothing any more** and HALE-9 no longer asks for its 14 hours. The hours of the others are in `data/tech.json`, all between 8 and 18.
- **These now wait for their test:** the furnace hood for the heat test, the brick press for the first brick, the glass furnace for the glass study.
- **A digger of our own,** 10 hours after the heat test: 90 kg steel and 40 kg beams, 14 hours to build. It digs dirt or black sand, not ice, and can't be packed up. It is a second machine on purpose, so that it can never stand in for the ice drill.
- **Your old saves** keep what they could already build: no test takes anything away.
- HALE-9 lists the tests as steps among the others; the bot's four ways each pick their own.
- Checked: seven runs to sol 20, nobody dead. First 25 kg of steel on sol 2.8 to 5.0, the drill on sol 4.2 to 10.2, water never under 201 kg. One more run built the home-made digger: studied from sol 6, standing by sol 24.

*Bad news from the lab*

- **Six tests can turn out badly,** drawn once when a colony starts, from its map, and kept in its save. Nothing is drawn again and nothing is helped along. Studies never fail.

| Test | How often | What it means | The way out |
|---|---|---|---|
| Ice core | 10% nearly pure | the drill needs a tenth of the hours | |
| | 35% clean | 4% of the ice lost | |
| | 30% a bit salty | 12% lost | |
| | 25% salty | a quarter to half lost | it still works; ice in another spot is better 3 times in 4, and the drill can be moved |
| Martian soil | 30% | the trays need twice the water | |
| Two panels | 10% | a dusty spot: panels lose 1% a sol, not 0.2 | wiping, and the clean cells |
| Wind log | 25% | a turbine gives a fifth | panels and batteries |
| Two trays | 25% yellow | 2 hours and 50 kg of water more, no second week | |
| First brick | 25% cracks | 3 hours more at the bench | |

- **The dust and the calm are there from the first day;** the test only tells you why.
- **The ice is drawn for every spot by itself.** The drill's card says what it loses ("Ice here"). A map has one or two spots with ice, so sometimes there is no second one.
- The lab's words and the notebook's lines change with it. Percentages and words: `luck` in `data/tech.json`.
- **Only colonies started from now on.** Your saves, and a colony started on today's earlier versions, draw nothing and stay as they are.
- Checked: over 40,000 maps every share came out within 1 point, and the second spot was better 75% of the time. Seven ordinary runs to sol 20, four with every test at its worst and two at its best: nobody dead.

*Wheels and the heat pipe*

- **Where a rover drives over it, the pipe goes into the ground,** in a filled trench with a collar at each end. Everywhere else it stays as it was.
- It happens when a rover sets out on a way that crosses, and a loaded game puts the trenches back where the tracks are. When the tracks have faded and you load again, the pipe is whole.
- Only a picture, old saves too. Seen in your sol 13 save with the scout rover sent across.

*Played by hand, sols 0 to 12*

- By HALE-9's list, through the text door, one building or study at a time. First steel on sol 2 to 3 (46 kg by the evening of sol 3), ice found on sol 3, the core in on sol 6, the drill running on sol 8, water 275 kg at its lowest.
- The mast went up on sol 4 to 5, the dark patch showed on sol 6, black sand on sol 8. The digger was moved there on sol 10 and dug 4.8 an hour on sol 11.
- **Found and fixed:** HALE-9 asked for 14 more holes in a second patch of ice while the drill already stood. Now it only speaks of a second spot when the first is salty. The lab said "the lab is on it" when it had refused a job. The stones on the dark patch had black rings, and machines there were darkened with the ground.

**The reactor warms the base (1 Jan). Your saves open and get the pipe too.**

- **A heat pipe stands from day 1,** from the Kilopower to the base. It warms the main hab and every room joined to it by a hatch or a passage. A room that stands apart stays on its electric heater, and so does one shut off for a hole, with whatever lies behind it.
- **What it carries:** at 7 kW the reactor throws away 23.3 kW. The 90 m of pipe lose 2.7, so 20.6 reach the base. Your six rooms take about 3 on average, so there is room for roughly 25 more. What nobody takes leaves by the radiator.
- **The electric heaters are the backup.** They take over by themselves when the pipe is cold (wings being fitted, reactor off or broken) or has too little. Life support rooms come first, as before.
- **Cards:** the reactor's has "Heat for the base" and "Heat left over", a room's has "Warmed by the reactor". HALE-9 speaks only when the heaters had to take over, and offers the switch if you turned the reactor off.
- **The wings' tile counts the heat:** 86 kWh to cover in your sol 13 save, 30 of it heat. It said 56.

**What it does to your sol 13 save,** played on by itself through the storm (sols 14 to 18), before and after:

| | Before | After |
|---|---|---|
| Electric heat, a night | 38 to 50 kWh | 0 |
| Electric heat, a whole sol | 57 to 102 kWh | 0 |
| Lowest battery in the storm, saving it | 29% | 50% |
| with warm rooms | 10% | 50% |
| with the workshop | 18% | 50% |
| with the smelters running | 4% | 10% |
| Steel a sol, before the storm | 16 to 20 kg | 24 to 27 kg |
| Steel a sol, in the storm | 0 | 2 to 7 kg (smelters running: 13 to 16) |
| Steel a sol, after it | 27 to 29 kg | 37 kg, till the store is full on sol 20 |

- **It gets soft.** Saving the battery, warm rooms and the workshop now end the same: 20 °C everywhere, battery at half. Only running the smelters still costs something. Dirt on the walls saves no power on a joined room, so HALE-9 does not offer it there. Nothing was retuned.
- **Reactor off in the storm,** from 22:00 on its second night till the sky cleared, every room joined: nobody died. The coldest home got down to 8 °C (7 with the smelters running first). The cold was announced 35 hours ahead, 11 with the smelters running.

**What I chose, and why**

- 30 W lost a metre, a guess for two insulated lines. `pipe_w_m` in `data/buildings/power.json`.
- Every Kilopower brings its own pipe, a second one too. The bigger reactors have none.
- A room takes no more from the pipe than its electric heater could give, so a new room warms up as fast as before, without the battery.
- Empty rooms still cool down at night, though it saves nothing now.
- The pipe lies half in the ground like the cable, goes right into it where rovers cross, and runs under what you build on top of it.
- Saves: the format number is the same. A save made from now on does not open in an older copy of the game.

**Checked:** three bots to sol 20, two ways to sol 300: nobody dead. Saves and the solver. 1,000 people: 0.45 ms a tick, before 0.46 to 0.49.

**The tight start's thirst was a bug, now fixed (18m.3).** Seven of eight died on sol 99. Not washing: showers took 2 kg a sol more at most. Four people stood at the cargo pad from sol 37 on, waiting for beams for a glass furnace. 68 kg of beams lay on the pad and about 30 in a machine's tray. Each tick the four were given 40 kg, which left less on the pad than in the tray, so the game decided the place to fetch beams was the tray, gave nobody anything and put it all back. That was 60 suit hours a sol instead of about 15, and a suit boils off 0.45 kg of water an hour. The rule is from 30 December; the pipe only moved the run onto it. Now whoever stood there when the load was asked for gets it (Build.cs, _atLoad). No number was changed.

| tight start | before the pipe | pipe | pipe, fixed |
|---|---|---|---|
| dead by sol 100 | 0 | 7 | 0 |
| water at sol 100, usual map (kg) | 1024 | 0 | 995 |
| water at sol 100, maps 1 / 2 / 3 (kg) | 968 / 1035 / 1012 | 867 / 629 / 452 | 977 / 939 / 992 |
| dead by sol 300 | 12 | not run | 0 |

Normal start and its industry way to sol 300: nobody dead. Still open on the tight start: at sol 300 the spares are gone, a CO2 scrubber is at 2%, and the forecast says the air goes bad in 10 sols. Left alone, for Ivo to know: suits may boil off the base's water down to 15 kg for everybody together (suit_keep_kg), which is two kilos each for eight people.

**A rover over the pipe:** sent across it on Ivo's save, it drove straight over without stopping or going round. In the picture its wheels cut through the top of the pipe (28 cm above the ground) instead of climbing it. Only a picture fault, and fixed since: see "Wheels and the heat pipe" above.

**Weak:** frame time was not measured. Not seen on screen: a room that stands apart, a pipe with too little heat.

**Fixes from your evening of 31 Dec. Your saves open in it.**

*People and rest*

- **A night in a landing bunk now makes up for about eight hours outside.** Your own bed adds two, a shower a little more: about ten together. Past eight hours a day every hour costs double.
- **More than that runs people down day by day.** At 10 hours on bunks the first one collapses on day 7. At 12 hours by your order somebody is at 73% on the second morning, 51% on the third, and collapses that day. If you keep sending them out they die on the sixth day, three days after the collapse. HALE-9 warns three times on the way: getting tired, collapsed, being worked to death. Nobody dies of tiredness unless you order them out.
- **Tired and free means they lie down by themselves,** by day too, in their bunk or on a bench. Your "rest meter doesn't move" was people sitting at the table, which gave nothing.
- **Suits are serviced at the bench in the hab's corner,** with the suit lying on it. Seals are mended there too. The workshop's bench is faster once it stands.
- **The crew tab keeps its trays.** Where there is room for words, "rest 30%" stands small beside the name: amber under 50%, red under 20%. The day off is on the card of whoever you pick, and at the end of every row in an opened tray or a search.
- **KEEP AN EYE ON shows tired people from under 40% rest.** It used to be about 25%, so Chen at 30% never showed. After a normal day of eight or nine hours outside people stand at 60 to 80%, so an ordinary evening shows nobody.
- **One small face in the CREW display up top.** It goes by whoever is worst off, never by an average: calm, amber (keep an eye on them) or red (help now). Beside it a sign for the trouble and how many have it. It reads the same list as the trays, so the two always agree. A click opens the crew tab, hovering says who it is. With 1,000 people it costs a tenth of a millisecond a look.

*Loads*

- **Picking up and putting down take time,** at both ends, for carts and for crates: 4 minutes for the lightest, 5 for 100 kg or more, about 3 real seconds at 1x. They kneel at it, and the load changes place at the end. I tried up to 10 minutes: the workshop then came half a sol later or more. At 5 the openings stay as they were. Four people spend about 1 to 3 hours a sol on it, all together.
- **Far loads go by rover,** urgent ones too. When the machine at the other end is about to run dry the rover leaves with 100 kg instead of 200. A rover that is busy or charging is waited for.
- **On foot only when no rover can go** (storm, flare, dark, flat with nothing charging it, no rover, no way there) and there is clean water for less than 5 sols. Their line then says why: "Bringing 100 kg of ice to the ice melter, on foot: too dark for the rover". Goods other than ice are walked far only while you have no rover at all. All numbers: `data/carry.json`.

*Buttons*

- **A small round arrow in the corner** of every key that a right click sets going by itself: dim is "it can", lit is "it does". On the ice, on the rovers and on HALE-9's own key. Right click works there while he talks, too.
- The ice key always says "Drill holes" now. Stopping is its own key, "Call it off". The rover's key says "Look for ice". Its second key "Keep going" is gone: it was the same thing twice.

*HALE-9*

- **"What first?" is gone.** What you place is the choice. HALE-9 follows the way you are furthest along with, and of two that are equal the one you began first. So doing what he says never turns his order round, and placing something else can.
- **He puts no battery forward for short nights any more,** nor once a storm is on: a battery makes no power. Before a storm "What helps?" still shows one beside dirt and panels.

*The reactor*

- **Radiator wings, a first upgrade for the Kilopower.** 7 kW becomes 8.5, day and night, for 20 kg of steel, 10 kg of beams and 8 hours of work. No Earth parts, no research. It is the first tile on the reactor's card. In your sol 8 save, played on by itself, it can be paid on the morning of sol 10.
- **The catch: the reactor is off while they work on it,** then takes 6 hours back to full power. The tile says so before you press: about 5 hours off, 8 hours for the battery and panels to cover (56 kWh), and what the battery holds now. In that save it went cold at 08:30 and was back at full power by 21:00. A meal in between lets it warm up and go cold again. Taking them out stops it too.
- **Against panels:** 1.5 kW is about 37 kWh a sol, as much as seven framed panels in sun, for the steel their frames take (about 30 kg). But it comes all at once, it works at night and in the storm, and it costs you the evening.
- **With manned control it stops at 10 kW,** what this type of reactor is built for. Manned control itself is unchanged: alone it still gives a quarter more, on top of the wings only what is left up to 10.
- Looks: manned control's wing, twice, behind the reactor. The tile's picture is the big reactor's radiator.
- **Upgrades may take steel out of the tray in front of the workshop,** when the whole load lies there. The tile said "28 kg here", yet the crew waited two and a half sols, because all of it lay in that tray. Never dirt: my first version let the big bag jobs empty the brick press's tray, and a 300-sol run ended with 12 dead. That is gone.
- HALE-9 does not bring the wings up by himself.

*Rooms and rover*

- **Doors between rooms are shut while one side has no safe air.** A small lamp by the door is red till it is safe, then green. The same for a room that loses its air later: the door shuts when the room is shut off. While a hole still leaks and the room is open, the door is drawn open, because it is.
- **The rover's card** has a row "Air in their suits" with the hours of whoever has least. The small tank is no longer amber or red as long as they could walk home with an hour in hand.

**Checked:** four bots to sol 20 (three openings and your pace), two ways to sol 300, the tight start to sol 100: nobody dead. Copies of both your saves open and play on: in your sol 3 save Chen goes from 30% to 73% the next morning, and 100% the one after. By hand from sol 0 to 5: people wake up with 81-100, 87-100, 83-98, 78-100 and 100% rest. Frame time in your sol 3 save, with your own game open beside it: 10.7 to 11.2 ms, before 10.3 to 11.1. One of three passes ran at 17 to 23 ms while something else used the graphics card.

**Checked again after the loads, the face and the tired line:** the same bots, sol 300 twice and the tight start to sol 100, nobody dead, and not one far load walked in the four 20-sol games. Water never got under about 235 kg and then climbed. Your sol 8 save plays on: Chen finishes the walk they had begun, after that the rover brings the ice (sols 10 and 13), water 259 to 514 kg by sol 15. The words for a walked load were seen only by raising the water line on purpose.

**Checked for the wings:** bought and built in the copy of your sol 8 save, on sol 10, and the reactor made 8.5 kW after it. That game then ran on by itself through the storm to sol 20, all four alive. Bots to sol 20, two ways to sol 300, the tight start to sol 100, saves and the solver again: nobody dead. The bots never buy the wings.

**Weak:** on sol 5 of the hand game the battery was down to its last third, which is kept for life support, so the shower and the new quarters stood without power that morning. I had built six things and no panel. HALE-9 had said on sol 2 that it would come. Not seen on screen: the round arrow on HALE-9's own key, and the green lamp by an open door. The red face was not seen either, only calm and amber. In a small window (1280 wide) two people in one tray leave little room for what they do.

**Rooms that fit together (31 Dec, evening). Start a new game to get them.**

- **Rooms stand side by side.** Every room is built on steps of 3 m with a door spot in the middle of each step. Where two spots meet there is a door by itself: three neighbours, three doors, and people walk straight through.
- **Same step, not same size.** Main Hab, command decks and crew quarters 12 x 6, lab, workshop and gym 6 x 3, wash station 3 x 3, common room 6 x 6, passage 6 x 3. Each keeps its own shell, height and colour, with a dark collar on the seam.
- **No room flat against another without a door,** and no crack nobody fits through (1.2 m at least). Such a spot is refused, and the ghost says why. Corner to corner is fine.
- **A room can still go.** Its neighbours' doors close to plain wall.
- **One wall to the outside.** A room that would leave itself or a neighbour without one says so while you place it ("Careful: it boxes in the workshop ... its goods come in through the airlock"). You may build it all the same. The ghost, where one door spot gives a choice, and the bot take the way that keeps a wall open. This is a proposal: two pictures to compare, tight and middle.
- **Big homes have the dark collar too,** and their earth stops upright at the wall of a room beside them. It used to lie inside the hab.
- **Beds on the second and third deck never stand across a door.** The hab's own furniture is spread out, with a bench, plants, crates and a bookshelf made from pieces we had.
- **Older saves open with their old rooms,** also for what is built in them later. Checked with three.

**The storm: what is short, and three ways to help (31 Dec, night)**

- **HALE-9 no longer counts batteries for you.** Before the storm he says "The dust storm is 76 kWh short". That is what air and warm rooms will go without.
- **"What helps?"** opens a page with a battery, dirt on a wall and a panel side by side: what each gives in the storm and what it costs. Or nothing.
- **A battery takes 20 kg of beams, not 10.**
- Measured with idle people and warm rooms (the whole storm wants about 216 kWh):

| | In the storm | Costs |
|---|---|---|
| Battery | 50 kWh, once | 20 kg of beams |
| Panel | 1.3 kWh, but about 5 kWh every sunny sol | 4 kg of beams |
| Dirt on the main hab | 32 kWh | two people, half a day, no beams |
| Dirt on crew quarters / lab / workshop | 24 / 13 / 10.5 kWh | the same |

**What I chose, and why**

- 20 kg for a battery: at 10 kg it beat dirt and panels every time. It still gives the most, but now it costs the beams of something else.
- The steps "second, third, fourth battery" are gone from HALE-9's list. How many you build is up to you.
- The power system itself is not redesigned; that is yours to design first.

- The airlock stays 4 x 3: only its inner end and its two long sides join rooms. Its outer end must stay free, as before.
- No 3 m passage: a 6 x 3 one laid sideways bridges 3 m.
- Inflatable, bunker, vault, gallery, complex and suit hall keep one door in the middle of a side; bunker, vault, gallery and complex went onto the 3 m steps in size.
- The rooms hold more air but are better insulated, so a room costs the heat it did before. With the old walls the bigger rooms emptied the storm battery.
- Furniture stands between the door spots; what would stand in a door goes when that door opens.
- The big test bases (200 people and more) keep the old rooms.

**Weak or not checked:** in the hand game the drill was not up by sol 21 (7 of 14 holes) and the gym was bought but not placed, for want of buffer gas. The build check still fails its one old line. The layout that keeps a wall open is only a proposal.

**Checked:** four bots to sol 20 and the tight start to sol 100, nobody dead; normal start to sol 300, nobody dead; three other maps to sol 20; saves (three old ones keep their old rooms); the solver. A new game by hand, industry first, sol 0 to 21, seven rooms, through the storm with warm rooms: the battery was empty for about a sol, nobody died. Second and third deck with every upgrade, the big homes and the airlock's south side looked at on screen. Frame times (1920x1080, quiet PC): new game 4.6 ms (216 fps), a base with every room 4.8 ms (210 fps).

**Last round (31 Dec, a third new game on a new map, industry first, pressing only what HALE-9 offers, sol 0 to 20: nobody hurt, no button refused)**

- **HALE-9 no longer goes quiet after the storm.** It said "Nothing is wrong" while a room stood half built. Now it says what is going on.
- **A hood, beds or a table say what they wait for** ("Waiting: beams, 3 kg here"). For days it was the same sentence.
- **No false promise:** the lab no longer offers a hood for the smelter; you can fit it without the lab.
- **The power tab** no longer says a full battery is being saved.
- **Clearer words** on the rover, stock, ship and store cards ("Slag: 408 kg of Infinity t" is gone), and the Goals tab no longer says "All of them met" too early.

**Before that (31 Dec, a second new game by hand on another map, lab first and as sloppy as I could, sol 0 to 23: no crash, nobody stuck, nobody hurt)**

- **Idle people rest.** With nothing to do they walked round the machines in a suit, up to 5 hours a day, and came home tired. Now it is one short round a day, and only when rested.
- **"Send 4 people" to dusty panels:** they go from panel to panel until all are clean. It was one panel each.
- **Auto drilling on another ice** moves them there. It used to call the drilling off.
- **Words:** people who build a far site from the rover say "building", not "aboard" for five hours. A study with no lab says there is no lab.
- **Checked again:** four bots to sol 30 and the badly playing ones on other maps, both starts to sol 100, wild bots, saves (also in the middle of a rover trip), the solver, your three saves. The full gate to sol 300 has not been run.

**New for tonight's new game (31 Dec, played by hand from sol 0 to 19, plus ten bot runs on nine maps)**

- **Every hole is a new hole.** People who got off the rover, or began a second hole, drilled where they stood: about every second hole was a wasted one, and on some maps all of them, for ever. Now they walk to the next spot. The ice drill is up between sol 5 and 11. On an unlucky map 7 of 16 holes are still dry: aim with a right click near the bright dots.
- **People tire out in turns.** On sol 3 three of the four used to lie down together. Now one rests while the others go on.
- **A workshop lit for the storm has work till the end.** It stopped at 100 kg of beams and everybody stood about on sol 15. It now makes up to 100 kg more while you pay for it.
- **Nobody leaves the reactor half brushed for dinner.**
- **Two crashes are gone.** With two diggers, two people loading at once lost a load and the game stopped. The other came from placing things at an unlucky moment.
- **Words:** "after that" names what is still to come, the storm counts down in hours on its last day, and a day off is called that.
- **Saving with people aboard, drilling or in the storm:** each save, loaded again, goes on exactly like the game that was never saved.
- **Checked on this version:** four bots to sol 30, the normal and the tight start to sol 100, three wild bots to sol 40 (they press anything, and their people die), the save check, the solver check, your three saves. **Not run:** the full gate to sol 300. Its build check fails one line, "a sol later all three stand": it expects three buildings up in one sol, and here people carry and build slower. Frame times were not measured again.

**New: suits and the rover**

- **A suit holds 8 hours of air.** People turn round in time to walk home, and it fills up indoors in half an hour from the base's oxygen. The card shows what is left. It is a range for each trip; there is no limit a day.
- **After 40 hours outside a suit wants an hour at the workshop's bench.** Dust from outside also wears the airlock's seals. People do both by themselves; a storm makes both come sooner.
- **Far loads go by rover.** What lies over 70 m from the machine that wants it (the ice) goes on the haul rover with a driver, up to 600 kg at once. Near things are still carried.
- **To the ice holes by rover.** When the ice is over 100 m out, two people drive there together in the scout, drill beside it and come home. That is up to two holes each a trip; on foot it is one. Meanwhile the scout can't survey. The ice's card says whether they ride or walk.
- **In a new game the first ice is at least 150 m out** (Ivo, 31 Dec), so people always ride. Most of it lies 155 to 210 m away. On foot one hole a trip still works when no rover is free. The number is `near_ride_min` in data/world.json; your saves keep their ice where it was.
- **If the rover is out or charging, they wait for it till 12:00 (new, 31 Dec), then they walk.** The card says so. The haul rover takes two people to the ice as well. Your order for the holes goes before a survey nobody has come to drive.
- **Worn-out people go in at once (new).** They used to stand by the site in a suit for up to an hour, which tired them further. The bot's lowest storm battery rose from 10 to 24% to about 24 to 38%.
- **An empty battery 14 sols off is no longer announced on sol 2.** You hear of it with its reason, the storm.
- **The storm battery is a scare, not a trap (checked).** From your sol 13 save: with every alarm ignored it is at 0% for about a sol, a room freezes, nobody dies, and it refills after the storm. With the reactor brushed it is 3% at its lowest and 47% that evening.
- **Frame times** (1920x1080, quiet PC, RX 6800): a new game 4.9 ms (203 fps), a storm save 5.5 ms (181 fps).
- **Every rover has a small oxygen tank.** Riders' suits fill up from it, and an hour on the seat tires a quarter as much as an hour on foot. It fills again on the pad.

- **Sols 0 to 7:** what you place first is what you go for: industry, people or the lab. Machines run by themselves, people carry and build. Suits tire them.
- **The ice hunt:** the rover finds the ice, people drill 14 holes. Right click a button and it goes on by itself.
- **Sols 8 to 13:** the storm is known and beams are short. A battery, a panel, spring beds, the ice drill or dirt against the walls: four people can't do it all.
- **Sols 14 to 18:** the storm. Every few hours: who brushes the reactor, what gets the battery, which room gets dirt, who goes out before they go stir-crazy.
- **Idle hands:** when two or more stand about, HALE-9 says who. "Find them something" shows what they could do, with the gain and the price of each.

- **Sols 7 to 14 are a race now, and you can see it (new):** the first card says when the storm empties the battery, "sol 16 03:26". Every battery, panel and dirt wall moves that hour later. From your sol 11 save I moved it from sol 16 07:46 to sol 17 21:37 with two batteries, spring beds, one dirt wall and one panel. When people stand about, "Find them something" now offers panels too, if there are beams.
- **Who rides, how far, how much air (new):** the tag on the ice says "0 of 14 holes, 185 m, by rover". The crew list says "6 h air" in front of what each one outside does. No card to open.

- **Your sol 11 save:** see "Your save, played into the storm" below. Press "What helps?" first, everything else after it.

**Good first moves**

1. Press what HALE-9 says first: check-ups, dusty panels, digger. Then place what you want first: smelter, shower or lab.
2. Smelter by sol 2, workshop by sol 4 to 6. Nothing is built without beams.
3. Shower and beds before sol 4 if you like your people awake.
4. Right click "Drill holes", then right click the ground near the brightest dots.
5. From sol 8: press "What helps?". Dirt against the main hab needs no beams, a battery needs 20 kg.
6. In the storm brush the reactor before it falls under 60%. "Bench and lab" gives people work, "The smelters" empty the battery in a few hours.

What each way ends up with (the bot, sol 20):

| | Best at | Pays with |
|---|---|---|
| Industry | steel, all 16 panels | tired up to 67%, mood 0.59 |
| People | small things in the rooms, mood, water | little steel, 2 studies |
| Lab | 5 studies, rest, mood | little beams and steel to spare, idle on sol 17 |

---

# Suits, haul rover, balance (31 December, branch task/skeleton-18-suits)

Numbers are in data/carry.json ("suits", "rover"). Every choice I made:

**Suits**

- **They turn round** when the air left is the walk home plus 0.4 h. This holds for your own orders too: a standing order goes on after the fill, a one-off order is dropped. Somebody with a load puts it down first, and nobody sets off with a cart they have not the air for.
- **An empty suit harms nobody.** It should not happen; it did not in the last runs.
- **Filling** costs 0.04 kg of oxygen per hour of air and 150 W. (It was twice that at first, and one run had empty tanks by sol 18. Now all four have oxygen left on sol 30.) This is on top of breathing, which was in the books already. Without power, or with empty tanks, it goes on at a third of the pace or slower, so a power cut can't lock people in.
- **Service** is an hour in the workshop, an hour and a half at home without one. They go when they are indoors with nothing in their hands and no order of yours. Put off, the suit uses up to 60% more air and tires up to 30% more.
- **Seals** want an hour after about 60 people have come in (four times sooner in a full storm). Put off, each airlock cycle loses up to four times the air.
- There was no daily hour limit left to replace: 18b had tiredness instead. Tiredness and suit water stay as they were.

**Rover**

- It takes loads of 200 kg or more. By night, in a storm or with a low battery people walk instead, and also when the machine is about to run dry. What is aboard stays in the colony's books, like a cart's load.
- Kits still go by the old rule (200 kg, 90 m).
- Work beside the rover now tires 70% of normal. It was free before.
- The tank holds 0.3 kg, about seven hours of one suit. The scout has it too. When tank and suits run low the rover drives home.
- **Riding to the holes** works from the same button and the same right click. The scout goes first, the haul rover if the scout is out (one seat, so one person rides and the other walks). They start a second hole only if it can be done, with the drive home, before dark. The first to finish waits in the seat for the other. By night, in a storm, with a low battery or with no rover at home they walk, as before. If they have to leave the rover out there, somebody fetches it later.
- Suits within 40 m of their rover fill up from its tank.
- The haul rover used to stand at the ice drill till dusk, waiting for the last kilos. Now a trip takes under two hours. The ice in its trailer is white.
- Only ice is far enough to go by rover in these openings. The iron lies near the base.

**Balance**

- Storm dust wears suits and seals faster, which gives people indoors something to do.
- The lab draws more: 0.7 kW standing (was 0.5) and 1.4 kW at the bench (was 1.0).

The bot, four openings to sol 20, nobody dead:

| | Lowest battery, sols 15-19 | Idle hours, sols 15-19 |
|---|---|---|
| Industry first | 10% | 1 (38 before) |
| People first | 32% | 0 (25 before) |
| Lab first | 21% (36% before) | 8 (25 before) |
| At your pace | 5% | 1 |

- **Why people stood about in the storm: a false alarm.** There was real work, the bench and the lab. But HALE-9 warned of "Cold harm" whenever the main hab cooled down at night, when everybody sleeps in the quarters and nobody is in it. "Warm the rooms" then put out bench and lab. Now he warns only of cold that somebody sits in for an hour.
- **Bench and lab can be lit together** ("Light both"). Before, giving idle people one of them took the other away.
- **While the storm clears (its last sol) people wipe panels again.** They used to wait for a clear sky.
- **Lab first is no longer the mild one.** Working through the storm costs battery. At your pace the battery is nearly empty on sol 18; nobody dies, but that is close.
- Idle hours no longer count a day off you gave. Runs differ by several hours and percent after any small change. These numbers have the ice at its new distance.
- An earlier try with a hungrier lab (0.9 and 1.6 kW) emptied the battery in the run at your pace, so I went back halfway.

**Your saves:** the three copies I had (sol 11, sol 11, sol 3) open and run on for half a sol in the text version. Suits start full, rover tanks too.

---

# The first 18 sols, second pass (31 December, branch task/skeleton-18-pass2)

A throwaway version to play, not to merge. It saves in its own folder ("Mars Colony Sim SKELETON 18b"). Start it with `play.bat`.

You played to sol 11 and said the pressure fizzled out once everything was built. This pass is about that. What changed, in order, with every choice I made and why:

## 1. Tiredness

- **Any rest counts now, hour by hour.** The old version lowered it once a day at wake-up, so resting by day did nothing. In bed counts fully, a day off or "Go inside" 80%, a meal or an idle hour 25%. Work at a bench indoors neither tires nor rests.
- **Day off** button on every person's card (and for a group). It lasts till the next morning. Given after 19:00 it covers all of tomorrow. Any other order ends it. Only a broken life support machine calls them out.
- **One number: Rest,** 100% fresh, 5% worn out. "Tired" is gone from the card. I kept "Rest" because every other bar on the card is bad when low.
- **Mood follows the same day.** It was a real bug: tiredness moved the arrow on the card but never the mood itself. It weighs from 65% rest down.
- **HALE-9 warns at 28% rest,** with the Day off button on his line. Near 5% (everybody has a limit of their own) they stay in, and only your own order sends them out. The "Send 2 people" buttons no longer pick worn-out people.
- An hour in a suit now takes 3.6% (was 2.8%), because rest comes back faster than before.

## 2. The ice hunt without the clicking

- **Right click a button and it goes on by itself,** with its lamp burning round the edge: "Drill holes" on the ice's card, "Survey" and "Send rover" on the rover's. HALE-9's own button takes the right click too. Right click again to stop. The rover stops by itself once it has found the ice near the base.
- **An order is taken at any hour.** Too late today means they go at first light, and the card says so. The same for the rover. If nobody is free or rested, the next two who are go.
- **The number is said everywhere:** "2 of 14 holes" on the card, on HALE-9's line, and where the ice drill is refused.
- **Every hole tells you something.** The ice is thickest at one hidden place in the circle, another place in every game. A hole in clean ice counts for three, frost for two, a little frost for one, dust for nothing. A dot on the ground marks every hole, brighter with more ice. With the ice's card open, right click the ground in the circle and the next holes go there. Someone who reads the dots needs about half the holes. Left alone, people work outwards from the middle and need about as many as before. That keeps the luck, and gives the clicks you still make a reason.
- Worn-out people are never sent, and going on by itself needs 35% rest. If you send somebody yourself they go.

## 3. Small things for the people

Made of the workshop's own beams, one per room, no slot, one job for one or two people. Through the upgrade system, so they show on the room's card, go up like a small site, and can come out again.

| Thing | Room | What it does | Beams |
|---|---|---|---|
| Spring beds | crew quarters, base | a night takes off a fifth more tiredness | 10 kg |
| Suit drying rack | airlock | an hour outside tires 18% less, suits use 30% less water | 6 kg |
| Long table | base | every meal takes off some tiredness; they all go and eat there | 8 kg |
| Hot stones | wash station | every wash takes off tiredness; the showers draw three times the power | 8 kg |
| Table football | common room | an evening there takes off tiredness | 6 kg |

- **Each also lifts everybody's mood** a little ("nice things in the rooms" on their card). In the run at your pace tiredness fell from 60-80% to under 30% within three sols of the first ones, and mood rose from 0.5 to 0.7.
- **Beams, not steel.** I had two of them cost plain steel first. The workshop ate the steel before the site got any and the beds stood at 0% for 12 sols. Beams also make it a real choice: 38 kg for all five is most of ten solar panels on frames, just before the storm.
- **HALE-9 offers them from sol 6 to 8,** and the common room from sol 10 (was 18). The people's way brings them forward.
- They are left out of Earth's "upgrades fitted" goal: nobody on Earth pays for a table.
- All five are seen with the roof open.

## 4. A storm that tests you

Before, the reactor and the turbine carried the base through the storm and nothing had to be given up.

- **Dust chokes the reactor.** Its radiator silts up slowly, to about three quarters over the whole storm (since 2 Jan; it was a third in a sol). Somebody can walk out there and brush it off, about three hours with the way there and back; once is enough. HALE-9 asks and names who: "Send Bram". You decide who pays.
- **An hour out in the storm tires more than twice as much** (2.2 times). That is why rest matters before it: whoever comes in worn out has nobody to send. Left alone, people go by themselves only when it is under 60%, and only someone with 40% rest or more.
- **5% of the sun at the peak** (was 15%).
- **Dirt against the walls** (new, sol 8 on). The digger's leftover dirt had no use. 600 kg and half a day in suits, and a room loses a fifth less heat. There is dirt for about two or three of the four rooms. It goes through the upgrade system, like the small things. The big regolith bags would take 11 to 18 tons.
- **"The workshop" as a choice for the battery** (new). Before, it only came with the smelters, which ate the battery in under an hour while everybody slept. One bench needs about 2.5 kW by day and turns the steel that lies there into beams. The card says how many hours the battery would last with the smelters.
- **Shut in by the storm** was already in the game, weak and the same for all. Now each person has their own: indoors it grows for three sols, hours outside take it off. So a rested crew that sits inside pays with its mood, and one that goes out pays with rest.
- **A cold bed is a bad bed.** Under 14 °C a night takes off 40% of what it would. So a storm without warm rooms is paid for in tired people, and those can't go and brush.
- That is the whole circle: battery, warm rooms, rested people, reactor, battery. (The choice what the battery pays for is now the power switch.)

What I saw in runs to sol 20:

| Run | Battery at its lowest | People at their worst |
|---|---|---|
| industry first | 28% | tired up to 67%, mood 0.59 |
| people first | 35% | tired up to 42%, mood 0.72 |
| lab first | 37% | tired up to 20%, mood 0.75 |
| your pace | 3% | tired up to 93%, mood 0.42 |
| careless | 10% | tired up to 85%, mood 0.20 |
| your sol 11 save, played by me | 10% on sols 17 and 18 | nobody hurt, 46% again by the afternoon of sol 18 |
| people first, played by me | 10% on sol 16, where I stopped | one worn out |
| **your own sol 11 save, nothing pressed at all** | **0% on sols 17 and 18** | all four alive, 85% again by sol 21 |

Nobody died in any of them. The smelter and the digger stand still for about three sols in every run.

## 5. The haul rover works

- **A kit of 200 kg or more for a site over 90 m from the main hab goes on the haul rover** (data/carry.json "rover"). A driver packs it at the pad, drives out, unloads and starts building. Once the kit is there, others walk out and help, which they could not do for the far outposts this comes from.
- In the first 18 sols that is the ice drill. It stands about a sol earlier than before (sol 8 instead of 9 in the industry run) and three crates are not walked 150 m any more.
- Lighter or nearer things stay with people and carts, so the carrying you liked does not disappear. The ice, the steel and the dirt are as before.
- In a storm the rover stays home, so a kit that is not out there by sol 14 waits till sol 18.
- The build menu says it before you place: "131 m out: the haul rover takes the kit".

## 6. Small ones

- **Goods go in at the workshop's outside wall.** Whoever brings steel or fetches beams stays in the suit and tips the cart there, by the trays. No cart in the airlock or the living rooms any more. The same holds for every machine room with trays. From one room to another people still carry indoors, because a trip outside for that would be silly.
- In your save the workshop has rooms docked on all four sides, so it has no outside wall. Then the goods go in at the nook at its corner, the nearest open ground within 3 m. Only a workshop with nothing open that near still gets its goods through the airlock.
- **Beams are called beams again**, in the stores, on the trays, in the goal and in what HALE-9 says. The building made of them is still the "Framed solar panel": that is what it looks like, and it is a different thing from the good.
- **The workshop says why it stands still.** Under its mark it never says "made enough". Your case now reads: "Beams, 37 of 50 kg: waiting for power. The battery is at 48%, and under 50% it is kept for what matters more." The status word is "Waiting for power" instead of "Resting", also on the map. After loading it says "about to start".

## 7. Then I played it at your pace

What was dull or unclear, and what I did about it:

- **Two days of "nothing to do".** By sol 3 all four are worn out, and they stood about till they had slept it off. Now whoever is worn out lies down in the daytime too and is back after about a sol. The bench indoors still gets them first.
- **HALE-9 said it three times** (worn out, tired, low spirits). Now once, with names, and the button places what helps: the crew quarters or the wash station, if they still lie on the pad.
- **"Cold harm in 8 sols: a home under the cold harm line"** had no reason. It now says that it is the storm, and what helps: one battery more, or one room less to keep warm.
- **A study that runs** shows how far it is and why it is paused. Before, the card repeated the advice to start it.
- **"Goal: panels" has a button** as soon as beams for a panel lie there.
- **The storm asks more of the reactor.** Before, a brushed reactor made 6.6 kW and homes with life support wanted 6.5, so once the machines rested nobody lost anything more. Dust now settles about twice as fast (`dust_loss_per_sol` in data/buildings/power.json). Nobody wipes solar panels in the middle of the storm any more: it was work for nothing.
- **"Send Bram" at ten in the evening did nothing till the morning.** He slept on it while the reactor fell to a third. Your word now gets them out of bed, and the order ends when the reactor is clean, so they go back to sleep.
- **The cold warning has a button**, "Place a battery", while a battery still lies on the pad. If one is laid out already, it says so.
- **An empty battery** no longer asks what it should pay for. It says that only a clean reactor helps now.
- **Everybody wears out at a limit of their own**, so not all four drop on the same evening. HALE-9 never sends the last one to bed. Nobody is called tired or worn out who works at 95% or more.
- **Sols 8 to 13 had stretches where HALE-9 offered nothing to press.** Two reasons, both fixed:
  - A free lab bench took the only place for "what next", so the last ice hole and the drill were never spoken of while water fell. The ice has its own line now until drill and melter stand.
  - When beams run short he now says who has the steel, with a button. "Spare parts eat the steel: Beams first" (a breakdown then finds fewer parts). "Ice or steel: Rest the ice drill" (from 320 kg of water; under 160 kg he asks for it back). With both taken, the people opening got 16 panels instead of 12 and four small things between sols 10 and 14.
- **No cold warning before the storm is announced.** On sol 7 the top line was "cold harm in 8 sols" with no reason.
- **The small things say what they do.** When spring beds or the drying rack are finished, HALE-9 says what is different now. A person's card shows "A night gives +30%", so you see what a real bed, spring beds and a shower are worth.
- **Steel trips are worth the walk:** 30 kg and more, not 10.
- **The haul rover's trailer shows the kit's crates**, not a heap of dirt.

**Then people first, by hand, from sol 0:**

- **The first thing a new colony heard was "First death by sol 49: the water runs out".** It pushed the check-ups and "what comes first?" aside. What runs out more than 25 sols off now stays quiet till sol 10.
- **"Steel wants a smelter" and "Workshop. Place it." had no button,** though both lay on the pad. They have one now.
- **"13 of 14 holes" for two and a half sols.** People went out, both holes were dust, and nobody said so. HALE-9 now says what the last hole was, and after dust they go back to where the ice was good.
- **"People first: then nobody wears out" was not true.** It now says that a night gives back twice as much.
- **In the storm** he no longer asks for a second digger, and the cold warning names only what can still help.

## Your saves

Your sol 11 save loads, in the game and in the text version, checked on the copy with this last version. With nothing pressed the battery is empty on sols 17 and 18, nobody dies, and by sol 21 it is at 85%. Your real save folder was not touched: this version has its own ("Mars Colony Sim SKELETON 18b"), so the save has to be copied over to be played here.

## Your save, played into the storm (sol 11 to 18)

I pressed what a newcomer would press. What was wrong on that road, and is fixed:

- **Whoever brushed the reactor went home for dinner half way,** through the storm, and walked back to finish. Now they finish first.
- **The second battery never got built.** It wants 10 kg of beams at once (20 now), and panels behind it took them 4 kg at a time. Beams for a battery now wait in the rack for it, and so do beams for whatever you mark "Build first". In your save it now stands before the storm. HALE-9 also says when it waits for beams, and how many.
- **Bad advice.** A second smelter two sols before the storm. "More power" from panels with no sun. "What comes first: industry, people or the lab?" on sol 15, because your save is older than that question. All gone.
- **"Cold harm" named warm rooms as the cure and had no button.** Now it has. Pressed on sol 15 it moved the harm from 1.2 to 2.3 sols off.
- **Dirt walls could be ordered with too little dirt** and stood half done, because the digger rests in the storm. Now the button says so.
- Smaller: what happens if you ignore the battery question, what the last 10% is for, why the lab stands still, what an upgrade waits for.

## Idle hands are a choice

On sol 16 in the lab game four people had nothing to do. 142 kg of steel lay there, the bench was dark, and the sites wanted 23 kg of beams. The battery had 41%. Nobody told the player.

- **HALE-9 now names who stands about, from the storm warning on.** One card puts the choices side by side: brush the reactor (+kW, a quarter of somebody's rest), light the workshop (beams, about 12% of the battery a day), study (the same price), a small thing for a room (beams a panel would take), dirt against a wall, or a day off.
- **Nothing in it is new.** All of these were orders already, on six different cards. That is why it is a card and not a rule: doing nothing stays allowed, and costs mood as before.
- **It shows the price later too.** I lit the bench and ignored the brush: the reactor fell to 23% by the next morning.
- "Warm rooms" now says that people will have little to do by day. That choice was where most idle hours came from.
- Lab first, sols 16 to 18: from 51 idle hours to 24, and all 16 panels get built (13 before). People first got no better: 23 before, 26 now.

## Checks, and what is weak

- Five ways played by the bot to sol 20: industry, people and lab first, your pace, careless. Nobody dead, nothing out of the books. The save checks pass. One of them had been testing nothing since the reactor went from 8 to 7 kW in the first skeleton; it works again.
- A real right click on "Survey" and on "Drill holes" lights the lamp and it goes on by itself (tried with real mouse input). The haul rover with a kit on it was looked at in a picture.
- **Weak: lab first is still the easiest storm.** Its battery never fell under 37%. It has more to do now, but nothing there really hurts.
- **Weak: sol 17 still has idle hours.** 17 to 25 of about 45 in the bot's industry, people and lab games. In industry a good part of that is worn-out people lying down. When I played people first there was a decision about every eight hours, but in "warm rooms" three people still stood about on sol 16.
- **Weak: only one opening played by hand from the start,** people first, up to sol 16, and your save from sol 11 to 18. The rest is the bot, which obeys at once.
- The numbers of the storm (dust, 5% sun, how fast people go stir-crazy) are tuned by me, not measured on Mars.
- With nothing pressed the storm kills nobody by sol 21. Whether that is the right hardness is yours to say.

---

# Before that: the first 18 sols (30 December, branch task/skeleton-18-chain)

Where this part and the one above disagree, the one above is right.

A throwaway version to play, not to merge. It saves in its own folder ("Mars Colony Sim SKELETON 18"), so your other saves are safe. Start it with `play.bat`, then New game, Normal start.

## What the game is now

There is always more to do than four people can manage. Machines run by themselves. You decide what the people do first, and what waits.

Two lines that never wait for each other:

- **Steel:** digger, smelter, workshop. The workshop makes frames. 16 packs of solar cells lie on the pad without frames, so every 4 kg of frames is one more solar panel.
- **Water:** the rover finds the ice, people drill 14 test holes on foot, then the ice drill and melter come out of their boxes.

And two smaller ones: **comfort** (shower, then own beds) and **the lab** (one question at a time). All four share only the four people and the power.

Each thing waits for one thing:

| Thing | Waits for |
|---|---|
| Smelter | 200 kg of dirt from the digger |
| Workshop | 40 kg of steel |
| Solar panel | 4 kg of frames |
| Battery | 20 kg of frames |
| Ice drill | 14 holes in the ice |
| Hood on the smelter | the lab's first steel study (and 10 kg of frames) |

## How the 18 sols go

- **Sol 0-1:** check-ups, digger, then smelter, shower or lab. HALE-9's order follows what you place.
- **Sol 1-5:** smelter, beds, lab, workshop. Everybody gets tired around sol 4. The rover looks for ice.
- **Sol 5-10:** first panels, holes in the ice, a second battery, a second smelter if you want one.
- **Sol 9-12:** drill and melter. Water had been falling every sol; now it climbs.
- **Sol 12-14:** last batteries and panels. HALE-9 asks what the battery should pay for.
- **Sol 14-18:** the storm, 15% sunlight. The power switch says what may draw on the battery.

## Good first moves

1. Send three people to the check-ups and one to the dusty panels. Place the digger.
2. Shower and beds first is the calmest first game.
3. Place smelter and shower, and send the rover to look for ice.
4. Workshop as soon as you can. Beds before sol 4.
5. From sol 3 send two people to the ice each morning, unless something else matters more. That is the choice.
6. Two extra batteries before sol 14.

Key N opens the rest of HALE-9's list, with the goal and what it still lacks.

## What I changed, and why

**Steel**
- The digger is sized to one smelter: 20 kg of dirt an hour gives 4.8 kg of iron sand and 15.2 kg of leftover dirt. One smelter eats 4.5 kg of sand. If you add a smelter, sand runs short, and that is your own doing.
- Smelter: 4.5 kg of iron sand becomes 1.5 kg of steel, 0.43 kg of oxygen and 2.57 kg of slag. The card says that the steam is split again, so the hydrogen comes back and the oxygen is yours.
- Splitting off the iron sand did not make the start worse, so it stays. The leftover dirt weighs down the solar panels (50 kg each). What nobody needs goes back in the pit.
- The smelter's base takes 200 kg of dirt instead of 1,500.
- The workshop keeps 120 kg of spare parts, not 200. It was quietly turning half the steel into spares, and that alone caused a dull stretch of four sols.

**Water**
- Suits cool themselves by boiling water off: 0.45 kg an hour. NASA gives about 3.6 kg a spacewalk; the hours per spacewalk are my division (8 h). Before this the recycler gave nearly everything back, and a drill was pointless.
- The landing water is 330 kg instead of 600.
- No lock and no date on the drill. The holes take 3 hours each, so the effort sets the time.
- The lab no longer has to check the first ice core. That would have tied the water line to the lab.

**People**
- No limit on hours outside. A night in a landing bunk makes up for about eight hours in a suit, a bed of their own and a shower for about ten. More than that runs them down day by day. Tired people work up to 40% slower and grow grumpy. Worn out, they stay in.
- Without a shower they feel dirty from sol 3 on, and it gets worse for days.

**Storm**
- Sol 14 to 18, known from sol 8. The question about the battery comes back every sol.
- People wipe panels and go on building near the base during the storm. Before, they sat inside.
- The drill and melter counted as life support and emptied the battery without asking. Now they are your choice.

**Dropped or moved after sol 18:** common room, gas, oxygen unit, plastic, glass, greenhouse, buying from Earth, the limit on outside hours, regolith bags as a goal.

## What the bot got

The sol each thing stood. The bot does what HALE-9 says at once, so you will be slower.

| | Industry | People | Lab |
|---|---|---|---|
| Shower | 1.4 | 1.4 | 2.4 |
| Beds | 2.4 | 2.1 | 4.4 |
| Lab | 3.3 | 3.3 | 1.4 |
| Smelter | 1.5 | 2.4 | 2.1 |
| Workshop | 4.1 | 5.1 | 4.2 |
| First panel | 5.4 | 6.3 | 5.5 |
| 16th panel | 13.3 | 13.6 | 14.1 |
| Second smelter | 8.0 | 9.0 | 8.4 |
| Ice drill | 9.1 | 9.4 | 9.3 |
| Extra batteries | 8.2, 10.4, 14.0 | 8.3, 11.4, 14.3 | 9.0, 11.4, 15.1 |
| Lab studies started by sol 18 | 2 | 3 | 5 |
| Lowest battery in the storm | 10% | 46% | 46% |
| Longest stretch with nothing finished or to decide | 0.7 sols | 0.7 sols | 0.9 sols |

All three: nobody dead, no negative stock, books balanced every tick, saves load back the same (checked at sol 10 and 20).

**Machines standing still, hours up to sol 18** (the two smelters and the two diggers are counted together):

| | Industry | People | Lab |
|---|---|---|---|
| Smelter: no power, or resting | 403 | 373 | 366 |
| Digger: no power, or resting | 290 | 198 | 189 |
| Workshop: nobody at the bench | 202 | 180 | 220 |
| Workshop: no steel | 40 | 26 | 26 |
| Lab: nobody at the bench | 330 | 317 | 295 |

Machines rest mostly at night, to save the battery. The workshop and the lab stand still because all four people are busy elsewhere. That is the pinned idea working.

## The extra checks

**Is there more to do than four people can do?** On most sols yes: the crew is fully busy and 2 to 8 jobs wait at any time by day (building sites, benches, carrying, ice holes, dusty panels, tired people). You choose with HALE-9's list, "build first" and seats. The sols where it is not true, in hours idle out of about 45:

| Sol | Industry | People | Lab | Why |
|---|---|---|---|---|
| 0 | 6 | 6 | 6 | the first evening, few sites yet |
| 3-5 | 3, 15, 3 | 6, 10, 13 | 0, 2, 6 | tired people inside, no bench to sit at yet |
| 15-17 | 27, 32, 21 | 10, 13, 7 | 14, 20, 3 | the storm, too little power for the benches |

I fixed part of it: ice holes fill sols 3 to 8, and panel wiping and building go on in the storm. Industry's idle storm is its own bill: it spent the battery on the first night. It is still the weakest part.

**Playing badly on purpose** (no shower, no spare battery, everything on the works; it never got a drill either). It builds faster at first: 16 panels by sol 11. Then the crew sits at 40 to 85% tired from sol 3 to 11, mood is 0.50 on sol 18 instead of about 0.73, and the battery hits 10% in the storm, so beds, workshop and lab go dark. Nobody dies and it can go on. Warnings on the list at sol 7: worn out, everybody tired, water runs dry. At sol 15: battery, water.

**How long the landing water lasts without a drill:** 32 sols in the bot's run. On busy days it falls by about 25 kg a sol. HALE-9 gives the number from sol 2 and warns again under 80 kg. With 15 kg left the suits run dry: people tire twice as fast, get thirsty and come in by themselves. Nobody had died by sol 48. Only your own order keeps somebody out past that point.

**Drill and melter in the storm:** they draw about 3 kW. The battery's low is 21% with them on and 44% with nothing on. They bring about 85 kg more water over the storm.

## Weak, or not checked

- No person has played it. The bot obeys at once.
- The three openings end up close together by sol 14. The order and the feeling differ, the result hardly does.
- Nobody dies by sol 20, however badly it is played. The bad games I ran were slow and grumpy, not deadly.
- The bot's drill stands at sol 9, a little before your 10 to 12. A person should land in that window.
- The digger stands 40 m from the base so carrying shows, but I only saw that in still pictures.
- 14 holes means about seven clicks on "Send 2 people". It may feel repetitive.
- After sol 18 everything opens at once. I did not tune that.
- I did not run the merge gate (this never merges) and did not measure frame times.
- Suit water, tiredness, dirt and storm dust are tuned by me, not measured on Mars.

## Pictures

Not in git, in this checkout:
- `scratch/s18/shots/out/f8.png` sol 8, the goal and the storm warning
- `scratch/s18/shots/out/f14b.png` sol 14, the storm's question
- `scratch/s18/shots/out/s15b.png` sol 15, inside the storm (taken a few versions earlier, same look)

## Architecture shortcuts (do not copy)

- Tiredness, suit water and trays live in `src/Sim/Carry.cs`, beside the solver, not in it.
- What two lab studies do is read by id in code (`node:suits`, `node:cells`).
- Where the power switch stands is kept as a standing order in the plan. A storm choice in an older save is still there and nothing reads it.
- The hole count is a text mark in the save (`hole:K:N`).
- Some kinds and goods are named in code: `regolith_panel`, `beams`, `iron_sand`, `workshop`, `smelter`.
- Advice hides Earth's shop and the later hints until sol 18 by data, not by a rule of the game.
- The bot has ways to play badly (`--way bad`, `worse`, `dry`, `rooms`) written into it.

## Where the ideas come from

- Factorio: give production a purpose early ([FFF 241](https://factorio.com/blog/post/fff-241), [FFF 284](https://cf-www.factorio.com/blog/post/fff-284)). Hence the solar cells without frames.
- Frostpunk: the storm as the test you prepare for ([PC Gamer](https://www.pcgamer.com/frostpunk-developers-on-hope-misery-and-the-ultimately-terrifying-book-of-laws), [Inven Global](https://www.invenglobal.com/articles/6528/igc-2018-empathize-with-numbers-the-process-of-frostpunk-scenario-writing)). Hence a choice every sol of the storm.
- Suit water: [NASA paper 20120004284](https://ntrs.nasa.gov/api/citations/20120004284/downloads/20120004284.pdf). I read it through search results, not in full.
