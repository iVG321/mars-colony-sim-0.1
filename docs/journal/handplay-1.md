# Hand-play 1: the first sols of the 4-crew start, mouse only

Branch `task/m1-handplay-1` from origin/main ae9bf10. Launched with `play.bat`, played by mouse from screenshots
(plus Space for pause and R for rotate), no dev switches. Tags: **CAN'T** = I wanted to do X and couldn't;
**WHY?** = I didn't know what was happening or why; **DEAD** = nothing to do, no reason shown; **FEELS WRONG** = a bot
would call it "works" but in hand it is wrong; **FIXED** = a UI papercut fixed on this branch (own commit).

## Sol 0

**1. FIXED: the game window did not fit the screen.** The saved setting was "Window 1920 × 1080". On a 1080p
screen with a taskbar the game centred that window in the 1040 px usable area. The title bar went off the top and the
bottom 20 px went under the taskbar. That cut the top strip (the sol clock is half gone), the minimap's
Power/Air/Fit buttons, and the last rows and buttons of every console card. Fixed: a window as big as the usable
screen opens maximized (commit "Window: a saved window as big as the screen opens maximized").
![](handplay-1/02-first-look.jpg) ![](handplay-1/04-crew-card-cut.jpg) ![](handplay-1/05-settings-window.jpg)

**2. FIXED: the New game screen said "Both start at sol 0, 06:00".** Runs start at 08:00 (`laws.json` start_hour).
The hint now reads the hour from the data.
![](handplay-1/01-new-game.jpg)

**3. WHY? 8 deaths ahead, with 4 crew.** The first thing I see is a red "4 · 8 deaths ahead". Hovering it gives
"Deaths in the forecast 8" and nothing about who or when. Needs you explains it (the first ship lands crowded on sol
112, CO₂ over the danger line sol 115), but its row is cut at "8 crew on 4 bunks…". The actual advice is only in the
tooltip: "Build crew quarters (bunks, a CO₂ scrubber rack, an O₂ generator) before then".
![](handplay-1/03-needs-you-row-cut.jpg)

**4. WHY? CABIN CO₂ · ALERT at 0.03 kPa.** The CO₂ chip is outlined as an alert while the cabin reads 0.03 kPa.
The hover only says "Highest room CO₂ 0.03 kPa". I guess the alert is the sol-115 forecast, but nothing says so.
![](handplay-1/10-co2-alert-no-why.jpg)

**5. Build menu: card lines are cut.** "Regolith smelter, 1 kit on the pad, 0/150…" and "Metal shop, 1 kit on the
pad, 0/30…" are cut mid-number. Six of the industry cards have no picture.
![](handplay-1/11-build-cards-cut.jpg)

**6. Placing the grow module felt good.** The green ghost says "fits here" and a click places a site. But the site
then says "waiting: crew busy (0% built)" while the crew card says the colonist is "Off duty: no colony work for them
now (place a site, or give an order)". Busy or off duty? (game paused at the time)
![](handplay-1/12-grow-site-crew-busy.jpg)

**7. CAN'T: crew quarters cannot be placed from the start layout.** The advice says build crew quarters. The quarters
"must dock to a port of the base", and nothing shows where the ports are. I tried about ten spots. The ghost snaps to
the hab's north-east end and to the airlock end, and both say "too close to Kilopower reactor, needs 30 m (has 21 m)"
and "(has 19.8 m)". The east end is boxed in by the solar row and my grow site. Every port I could find is inside
the Kilopower's clearance, so the forecast's one piece of advice cannot be followed. I found no verb to move the
reactor.
![](handplay-1/06-quarters-must-dock.jpg) ![](handplay-1/08-quarters-port-in-kilopower-zone.jpg)
![](handplay-1/09-quarters-west-port-also-blocked.jpg)

**8. Ghost labels overlap site labels.** The "Crew quarters / on top of Grow module" ghost text is drawn over the
"Grow module: waiting…" site label, and neither can be read.
![](handplay-1/07-ghost-label-overlap.jpg)

**9. Good: the crew build the grow module on their own.** Four suited figures carry the crates from the pad and the
site counts up ("being built, 54%"). Done by mid-afternoon on sol 0. The Jobs grid (Build / Haul / Operate / Repair /
Dig, 1–3) reads like RimWorld's work tab.
![](handplay-1/14-jobs-grid.jpg)

**10. CAN'T: the grow module's O₂ goes to waste.** Its card says "Cabin O2 (vented) 0.82 kg/d". It stands alone, so
the oxygen it makes is vented, and I found no way to pipe it into the base (no pipe or tube verb, and it cannot dock).
![](handplay-1/16-grow-module-o2-vented.jpg)

**11. WHY? Earth says the first ship lands sol 52; Needs you says the first ship lands crowded on sol 112.** Two
"first ships". Also: 0 MS held, launch window on sol 665, so the Earth catalogue is all shop and no money.
![](handplay-1/13-earth-fleet-sol52.jpg) ![](handplay-1/30-goals-tab.jpg)

**12. WHY? The T1 base card says "Water recycler 98% · 16 sols".** If that is a countdown to a breakdown, nothing in
Needs you says so. The card is also very dense (two "+1 more" hidden rows).
![](handplay-1/17-t1-base-card.jpg)

**13. FIXED: the clock said "Sol 0 01:51" the first night.** The sol number counted elapsed sols from the 08:00 start,
so it only turned over at 08:00. It now turns over at local midnight (the save slot line too).
![](handplay-1/18-sol0-at-0151.jpg)

## Sol 1–2: I moved the Kilopower and lost everyone

**14. FEELS WRONG: "Take down" on the main reactor is one click, with no warning and no cost shown.** The only way
to free the ports for crew quarters (entry 7) is to take the Kilopower down and place it again, since there is no
"move". The tooltip says only "The crew take it apart; its kit goes back to the cargo pad". It does not say that
the 5.7 kW stops at once, that the kit is 6,600 kg, or that rebuilding takes many crew-hours. I clicked it at 10:00
on sol 1. The power stopped at once and there was no cancel.
![](handplay-1/15-kilopower-take-down.jpg) ![](handplay-1/19-take-down-no-confirm.jpg)

**15. FIXED: the teardown said "waiting: crew busy (0% built)".** It now says "(0% taken down)".

**16. Good: the forecast reacts at once.** As soon as the reactor stopped: "BATTERY · ALERT empty in 0.4 sols",
"COLDEST ROOM · ALERT harm in 0.5 sols", 12 deaths ahead.
![](handplay-1/20-teardown-forecast-reacts.jpg)

**17. CAN'T: the new reactor site cannot be built at night because it needs the power it would make.** The site
said "waiting: power, industry band (6% built)": the builders' tools need 2 kW. "Band up" fixed that while the sun
was up (the band verb and its tooltip work well), but then the battery ran dry and the site stopped at 21%. There is
no emergency or hand-tool way to keep building, and no estimate of how long the site has left.
![](handplay-1/21-reactor-site-needs-power.jpg) ![](handplay-1/22-band-up-works.jpg)

**18. DEAD: from 17:45 on sol 1 there was nothing I could do.** Needs you listed "Battery empty", "Cold harm", "T1
base (Beds) off", and the world labels explained every cut ("T1 base: −2 °C, heater 0.0 of 4.2 kW, power cut: not
enough power for the life support band"). None of them offered a way out: no shedding order, no emergency power, no
"everyone into one room".
![](handplay-1/23-night-no-way-out.jpg) ![](handplay-1/24-night-cuts-explained.jpg) ![](handplay-1/25-night-freeze.jpg)

**19. FEELS WRONG: the crew were locked out by the airlock.** Bram Holm stood outside all night: "In the airlock,
waiting for a cycle (coming in)", while "Simple airlock (Lock electronics) off". A real airlock can be cycled by
hand. All four bodies lay outside the airlock on sol 2.
![](handplay-1/26-locked-out-airlock-off.jpg) ![](handplay-1/27-dawn-minus15.jpg)

**20. CAN'T: I could not read why they died.** "4 colonists dead: the why card of each one says where and how", but
clicking a body selects nothing and clicking the row does nothing. The strip reads "0 alive · 4 dead · 8 deaths
ahead", and there is no end-of-run screen.
![](handplay-1/28-all-dead-sol2.jpg) ![](handplay-1/29-bodies-not-clickable.jpg)

## Run 2 (sol 0–3): a careful start

**21. FIXED: three labels I checked in-game.** The New game hint says 08:00, the clock turns over at midnight, and
teardowns say "taken down". Needs-you rows use the full width, so the advice is no longer cut.
![](handplay-1/32-new-game-0800-fixed.jpg) ![](handplay-1/39-sol2-at-0127-fixed.jpg) ![](handplay-1/40-needs-you-full-width-fixed.jpg) ![](handplay-1/45-taken-down-label-fixed.jpg)

**22. WHY? The CO₂ ALERT comes from the forecast, not the reading.** The tile shows 0.40 kPa, which is the scrubber's own
target ("idle at target"). The alert vanished as soon as I placed a crew quarters site, because the forecast's danger
on sol 115 went away. The tile never says "in 115 sols" the way the O₂ tile does.
![](handplay-1/33-co2-tile-no-why.jpg) ![](handplay-1/34-co2-alert-is-scrubber-target.jpg) ![](handplay-1/47-all-quiet-after-quarters-site.jpg)

**23. Good: the regolith goal paid 6 MS by sol 1.** But it was met silently, with no notice. The 6 MS can only be spent
on a launch on sol 665.
![](handplay-1/37-goal-met-silently.jpg) ![](handplay-1/38-earth-launch-sol665.jpg)

**24. CAN'T: there is no radiator to build.** The world label says "Simple airlock: 25 °C, no radiator to shed its heat".
![](handplay-1/36-airlock-no-radiator.jpg)

**25. FEELS WRONG: Operate at 1 does not keep anyone at the digger.** Ada stays on building. A right-click order works
("go to Regolith digger (your order)"), but only for one turn. Then the smelter stalls for hours at 86% waiting for
regolith while Needs you says "Nothing needs you". The Jobs headers have no tooltips. A "keep this seat manned" verb is
missing.
![](handplay-1/41-operate-1-still-building.jpg) ![](handplay-1/42-order-to-digger-works.jpg) ![](handplay-1/48-smelter-stalls-nothing-needs-you.jpg)

**26. Found the way around entry 7, but nothing points to it.** I docked the workshop to the base's east port, took
down a solar tile that was in the way, and then crew quarters docked to the workshop's far port, 30 m from the
Kilopower. Rotated the other way, it was 29.2 m from the 30 m clearance.
![](handplay-1/43-quarters-dock-workshop-tile-blocks.jpg) ![](handplay-1/44-quarters-29m-of-30.jpg) ![](handplay-1/46-quarters-fit-via-workshop.jpg)

## Run 2, continued (sol 3–6): the base grows, then the night catches it

**27. FIXED and seen: a long build-card badge now fits.** "Metal shop 0/300 kg building parts" shows in full.
![](handplay-1/49-badge-fits-fixed.jpg)

**28. Power overlay: labels stack into an unreadable pile around the base.** Six solar tiles, two battery banks, the
workshop, the T1 base and the airlock all print their own line on top of each other. The single "0.00 kW" tags read
right now.
![](handplay-1/50-power-overlay-labels-stack.jpg)

**29. FEELS WRONG: a priority change waits for the current job, and nothing says so.** I set Ada's Build to "never".
Her card shows Build "–", yet she keeps "Building Workshop … this job until it is done". Then she hauls kit. With
Operate at 1 she still never goes to the digger, which says "waiting: crew (0 of 1 at the seat)". A right-click order
works, and the card says plainly "Your order is next: after the load in their hands is put down". But the "Next:" line
under it still names the smelter site.
![](handplay-1/51-build-never-still-building.jpg) ![](handplay-1/52-digger-waits-crew-operate1-hauls.jpg)

**30. WHY? A half-built workshop raised COLDEST ROOM · ALERT at −44 °C.** The workshop was a 48% site with nobody
inside, but its "heater at its full 2.0 kW, still cold: too small for the night" took the top line. When it was done
it stayed on alert at 5 °C, still empty.
![](handplay-1/53-half-built-workshop-cold-alert.jpg)

**31. FIXED: the "Needs you · 1" tab count was stale while something was selected.** The chip said "Nothing needs
you" right above it. The tabs stay up with a selection, but only the no-selection path refreshed their labels.
![](handplay-1/54-stale-needs-you-count.jpg)

**32. WHY? "Heater too small for the night" while the room was warming.** The new crew quarters read 6 °C with "heater
at its full 2.9 kW, still cold: too small for the night". The heat column shows 2.9 + 1.3 kW in and 2.2 kW out
through the walls. An hour later it was at 19 °C. It was warming up from cold after being built. The heater was never
too small.
![](handplay-1/55-quarters-cold-heat-adds-up-warm.jpg) ![](handplay-1/56-quarters-warmed-anyway.jpg)

**33. DEAD: the smelter is finally built, and it cannot run.** On sol 5 at 16:26, the digger, the smelter and the
workshop's scrap crucible all wait on "power (battery under the industry floor)". The battery is at 45%. The battery
tile shows charge, kWh and forecast, but not the floor's value, and nothing says how to raise it. In three sols the
colony has made 0 kg of steel.
![](handplay-1/57-industry-floor-not-shown.jpg)

**34. The night catches up: sol 6 dawn, the battery at its 20% floor, homes and food cut.** The crew quarters (4.4 kW)
and an empty workshop (2 kW heater) doubled the night draw. The forecast said "All quiet… no deaths in 150 sols" when
I placed both. At dawn: crew quarters off ("its share was under its minimum load"), grow module off, heaters
throttled, and the crew tile lost its "safe". The only lever I found was Switch off on the empty workshop, but Ada was
inside "running a plant" while every plant there read 0 kW.
![](handplay-1/58-sol6-dawn-power-cuts.jpg)

**35. Workshop card: the state column cuts plant names.** "Spares lat… 0.00 kW of 1.50 kW" and "Spares lat… 0 kg/d
of 67.5 kg/d" look like the same row twice. The same happens to "Parts benc…", "Scrap cruc…" and "Heater (co…".
Not fixed: the five-column card has no room, and it needs a layout change, not a label.

I stopped at sol 6 07:06 (paused) when Ivo started using the desktop, so the mouse would not get in the way.
