using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// HALE-9's hints: a few one-line hints fired by the situation, each with a button that does the thing: it puts a building in the
/// player's hand ("place:KIND") or buys a depot drop ("depot:ITEM"). A hint with nothing doable is never made (but for the full store row): that stays a notice.
/// Read from the snapshot, the forecast and data/hints.json only; recomputed per snapshot, a handful of passes over the buildings.
/// </summary>
public static partial class Deck
{
    /// <summary>What would ease the crew's biggest grumble (hints.json comfort): the first kind there are too few of, whose kit waits on the pad or lies at the
    /// depot, with that depot line (null: the kit is here). Null when nothing to be had now would.</summary>
    static (string Kind, DepotSnap? Line)? Comfort(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st)
    {
        if (!data.Hints.Comfort.TryGetValue(s.Crew.MoodCause.ToString().ToLowerInvariant(), out var kinds)) return null;
        foreach (var kind in kinds)
        {
            var def = data.Buildings[kind];
            double spots = def.Parts.Where(p => p.Type == PartType.Place).Sum(p => p.Get("seats", 0));
            int have = s.Buildings.Count(b => b.Kind == kind && b.Work is not { Down: true });
            if (!def.IsHome && have * spots * data.Hints.ComfortPerSpot >= s.Crew.Alive || s.Buildings.Any(b => b.Kind == kind && b.Work != null)) continue;
            if (KitsWaiting(s, data, st, kind) > 0) return (kind, null);
            if (def.IsHome || s.Earth is not { } e || e.Drops.Any(x => !x.Down && x.Item == "kit:" + kind) || s.Tech?.Locks.ContainsKey(kind) == true) continue;
            if (e.Depot.FirstOrDefault(d => d.Item == "kit:" + kind && d.Left > 0) is { } line) return (kind, line);
        }
        return null;
    }

    /// <summary>A found glacier and no well on it, while the clean water runs low (hints.json glacier_water_frac) and a rover here can carry the kit out.
    /// Line: the depot's well, which the savings list then holds the money for; null: the kit is here, or the tech map still locks it.</summary>
    static (BuildingDef Well, string Title, DepotSnap? Line)? Glacier(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st)
    {
        if (data.Buildings.Values.FirstOrDefault(d => d.Digs == "buried_glacier") is not { } well || s.Buildings.Any(b => b.Kind == well.Id && b.Work is not { Down: true })) return null;
        if (!st.TryGetValue("water_clean", out var w) || w.Capacity <= 0 || w.Level >= w.Capacity * data.Hints.GlacierWaterFrac) return null;
        if (!s.Vehicles.Any(v => v.HasSeat && v.CargoCapKg > 0)) return null;
        if (s.Crew.Alive < data.Hints.GlacierMinCrew) return null;   // the first crew have a base to stand up
        var home = s.Buildings.FirstOrDefault(b => b.Indoor);
        if (home == null || s.Scout?.Found.Where(x => x.Family == well.DigsFamily).OrderBy(x => (x.X - home.X) * (x.X - home.X) + (x.Y - home.Y) * (x.Y - home.Y)).FirstOrDefault() is not { } ice) return null;
        string title = string.Format(Inv, "Water at {0:0}%, and a glacier {1:0.0} km out", w.Level / w.Capacity * 100, Math.Sqrt((ice.X - home.X) * (ice.X - home.X) + (ice.Y - home.Y) * (ice.Y - home.Y)) / 1000);
        if (KitsWaiting(s, data, st, well.Id) > 0 || s.Tech?.Locks.ContainsKey(well.Id) == true) return (well, title, null);
        if (s.Earth is { } e && !e.Drops.Any(x => !x.Down && x.Item == "kit:" + well.Id) && e.Depot.FirstOrDefault(d => d.Item == "kit:" + well.Id && d.Left > 0) is { } line) return (well, title, line);
        return null;
    }

    /// <summary>The hints now, most pressing first: a storm the battery will not carry, spares running out, bunks for a crew ship ahead,
    /// the next goal's building, Mission Support to spend. Each press appears once.</summary>
    public static IReadOnlyList<Need> Hints(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var e = s.Earth;
        var h = data.Hints;
        var list = new List<Need>();
        var pressed = new HashSet<string>(StringComparer.Ordinal);
        bool shortNights = NightsShort(f, data);
        Purse? kept = null;
        var stNow = Stores(s);
        void Add(Need n)
        {
            // a kind the tech map still locks: the button opens the map at its node instead (Tech.cs, DeckTech.cs)
            if (n.Press is { } pr && pr.StartsWith("place:", StringComparison.Ordinal) && s.Tech is { } tm && tm.Locks.TryGetValue(pr[6..], out var lk))
            {
                // one step down the chain: a dark parent that is open, with a kit of its own on the pad, lights it; else the map on the node
                // (a parent with one of its kinds already placed lights when that stands: no second one for it)
                string? step = lk.NeedsResearch ? null : lk.DarkParents.Select(tm.Node).Where(p => p is { Stage: TechStage.Open } && !p.Kinds.Any(k => s.Buildings.Any(b => b.Kind == k.Kind && b.Work is not { Down: true })))
                    .SelectMany(p => p!.Kinds).Select(k => k.Kind).FirstOrDefault(k => !tm.Locks.ContainsKey(k) && KitWaits(k));
                // open but not researched: the button starts the research, or fetches the samples it waits for
                var rn = lk.NeedsResearch ? tm.Node(lk.Node) : null;
                var rover = rn is { Research: LabWhy.Samples } ? SurveyVehicle(s, data) : null;
                n = step != null
                    ? n with { Verb = $"Place {Name(step).ToLowerInvariant()} (lights {tm.Node(data.Tech.Nodes[data.Tech.NodeOf(step)].Id)?.Label})", Press = "place:" + step }
                    : rn is { Research: LabWhy.Ok }
                    ? n with { Verb = string.Format(Inv, "Research {0} in the lab ({1}{2})", rn.Label, Hours(rn.ResearchS), rn.Samples > 0 ? $", {Plural(rn.Samples, "sample")}" : ""), Press = "lab:node:" + rn.Id }
                    : rover != null
                    ? n with { Verb = $"Send the {rover.Name.ToLowerInvariant()} to survey (samples for {rn!.Label})", Press = "survey:" + rover.Id }
                    : n with { Verb = "Tech map: " + LockShort(tm, lk), Press = "tech:" + lk.Node };
            }
            else if (kept != null) { if (WithAir(s, data, stNow, kept, n) is { } withAir) n = withAir; else return; }   // a room fills from the tanks (DeckGas.cs)
            // the nights run short already: a goal's or a lead's building that draws power waits until there is more of it
            if (shortNights && n.Cell == "goals" && n.Press is { } gp && gp.StartsWith("place:", StringComparison.Ordinal) && data.Buildings.TryGetValue(gp[6..], out var gb)
                && !gb.IsHome && !gb.IsPowerSource && gb.DrawsPower) return;
            if (n.Press != null && pressed.Add(n.Press)) list.Add(n);
        }

        var st = stNow;
        // the machines that must keep pace with the crew: the air's first, whichever falls behind sooner, then the water's
        var ahead = h.AirKinds.Keys.Select(k => (Key: k, At: MachineAhead(s, data, st, k))).Where(x => x.At != null).ToList();
        var air = ahead.Where(x => x.Key != Dirty).Select(x => x.At).MinBy(x => x!.Value.InSols);
        var water = ahead.FirstOrDefault(x => x.Key == Dirty).At;
        var comfort = Comfort(s, data, st);
        var shelter = ShelterHint(s, data, st);
        var glacier = Glacier(s, data, st);
        var gasWait = GasWait(s, data, st);
        var purse = SavingFor(s, f, data, st, new[] { air?.Save, gasWait?.Save, water?.Save, shelter?.Save, comfort is { Line: { } cl } ? new Want("comfort", cl, s.Sol) : null, LinkWant(s, data, st),
            !shortNights && glacier is { Line: { } gl } ? new Want("glacier", gl, s.Sol) : null }, shortNights);
        kept = purse;
        var placed = new Dictionary<string, int>(StringComparer.Ordinal);   // standing or raised, per kind
        var raising = new Dictionary<string, int>(StringComparer.Ordinal);  // sites still being raised: their kits are spoken for
        foreach (var b in s.Buildings)
        {
            if (b.Work is { Down: true }) continue;
            placed[b.Kind] = placed.GetValueOrDefault(b.Kind) + 1;
            if (b.Work != null) raising[b.Kind] = raising.GetValueOrDefault(b.Kind) + 1;
        }
        int KitsWaiting(string kind) => Deck.KitsWaiting(s, data, st, kind);
        bool KitWaits(string kind) => KitsWaiting(kind) > 0;
        string Name(string kind) => data.Buildings.TryGetValue(kind, out var d) ? d.Name : kind;
        DepotSnap? Buyable(IEnumerable<string> items) => e == null ? null
            : items.Select(i => e.Depot.FirstOrDefault(d => d.Item == i)).FirstOrDefault(d => d != null && DepotRefusal(e, d) == null
                && !(d.Item.StartsWith("kit:", StringComparison.Ordinal) && s.Tech is { } tk && tk.Locks.TryGetValue(d.Item[4..], out var dl) && (!dl.NeedsResearch || dl.Kit)));
        Need Buy(string title, string detail, Tone tone, DepotSnap d, string cell) => new(title, detail, tone, cell, null)
            { Verb = string.Format(Inv, "Buy {0} · {1:0} {2}", d.Label.ToLowerInvariant(), d.Price, e!.Unit), Press = "depot:" + d.Item };
        Need Place(string title, string detail, Tone tone, string kind, string cell) => new(title, detail, tone, cell, null)
            { Verb = "Place " + Name(kind).ToLowerInvariant(), Press = "place:" + kind };

        // a storm the battery will not carry: panels or a battery bank before it, from the pad first, else the depot
        if (StormNow(s) is { Phase: StormPhase.Warned or StormPhase.Rising } storm && f is { StormSeen: true }
            && (f.StormMinBatteryFrac < h.StormBatteryFrac || f.StormFloorBands.Count > 0 || f.StormDeaths > 0))
        {
            string title = string.Format(Inv, "{0} {1}: battery to {2:0}%", storm.Label, SolClock(s, storm.StartSol), f.StormMinBatteryFrac * 100);
            string why = f.StormFloorBands.Count > 0 ? $"{string.Join(", ", f.StormFloorBands.Select(Why.Band))} cut at the floor through it; " : "";
            var tone = f.StormDeaths > 0 ? Tone.Critical : Tone.Warning;
            if (h.StormPlace.FirstOrDefault(KitWaits) is { } kind)
                Add(Place(title, why + $"a {Name(kind).ToLowerInvariant()} kit waits on the pad: build it before the storm", tone, kind, "battery"));
            else if (e != null && s.Sol + e.DropSols < storm.StartSol && Buyable(h.DepotPickStorm) is { } d)   // only a drop that beats the storm down
                Add(Buy(title, why + $"a drop lands {SolClock(s, s.Sol + e.DropSols)}, before the storm", tone, d, "battery"));
        }

        // more people than the air machines carry, here or on their way
        if (air is { } aa) { if (aa.Row.Press != null) Add(aa.Row); else list.Add(aa.Row); }
        // the same for the water: a recycler only the showers need waits its turn behind what keeps people alive, and for the nights to hold
        if (water is { } wa && (wa.Save?.For != "comfort" || !shortNights))
        {
            if (wa.Row.Press?.StartsWith("depot:", StringComparison.Ordinal) == true && !purse.MayBuy(wa.Save!.For, wa.Save.Line!.Price)) list.Add(wa.Row with { Press = null, Verb = null, Detail = wa.Row.Detail + ", but the money is kept for what comes first" });
            else if (wa.Row.Press != null) Add(wa.Row); else list.Add(wa.Row);
        }

        // a new room stands and waits for buffer gas: a home's is saved for, any other room's comes out of what is left over
        if (gasWait is { } gw)
        {
            if (gw.Row.Press?.StartsWith("depot:", StringComparison.Ordinal) == true && !purse.MayBuy(gw.Save?.For ?? "comfort", e!.Depot.First(d => "depot:" + d.Item == gw.Row.Press).Price))
                list.Add(gw.Row with { Press = null, Verb = null });
            else if (gw.Row.Press != null) Add(gw.Row); else list.Add(gw.Row);
        }

        // spares: a repair waits on them now, or the forecast runs them out soon
        if (e != null && e.Depot.FirstOrDefault(d => d.Item == "spares_crate") is { } crate && DepotRefusal(e, crate) == null)
        {
            bool waiting = s.Buildings.Any(b => b.Wear.Any(w => (w.Broken || w.Worn) && w.Repair is { } j && j.SparesHereKg + j.PadSparesKg < j.SparesNeedKg - 1e-6 && j.Fetching == 0));
            if (waiting) Add(Buy("A repair waits for spares", string.Format(Inv, "the pad has too few; a crate ({0:0} kg) lands in {1:0.0} sols", crate.Kg, e.DropSols), Tone.Warning, crate, "spares"));
            else if (f?.SparesOutAtRateSols is { } so && so < h.SparesShortSols)
                Add(Buy(string.Format(Inv, "Spares out in ~{0:0} sols", so), string.Format(Inv, "at the present wear; a crate ({0:0} kg) lands in {1:0.0} sols", crate.Kg, e.DropSols), Tone.Notice, crate, "spares"));
        }

        // a machine's by-product filling its stores (hints.json full_store): one row from the share on, with the button when there is
        // something to do and the reason when there is not. Its tone comes from the store's level alone, never from the machine's state
        // this tick: a full heap lets the furnace run in fits, and a tone that followed it slowed the game at every fit
        foreach (var (res, kinds) in h.FullStore)
        {
            if (!st.TryGetValue(res, out var fs) || fs.Capacity <= 0 || fs.Level < fs.Capacity * h.FullStoreShare) continue;
            var maker = s.Buildings.FirstOrDefault(b => b.Work == null && !b.Off && b.Parts.Any(p => p.Out.Any(o => o.Resource == res)));
            if (maker == null) continue;
            bool full = fs.Level >= fs.Capacity * h.FullStoreFullShare;
            var words = h.FullStoreWords;
            string store = Why.StoreName(s.Labels, res);
            string Say(string key, string kind = "", string what = "") => words[key].Replace("{store}", store).Replace("{maker}", maker.Name.ToLowerInvariant())
                .Replace("{pct}", (fs.Level / fs.Capacity * 100).ToString("0", Inv)).Replace("{kind}", Name(kind).ToLowerInvariant()).Replace("{what}", what);
            string title = Cap(Say(full ? "full" : "filling")), then = Say(full ? "full_then" : "filling_then");
            Tone tone = full ? Tone.Warning : Tone.Notice;
            string? offer = null, building = null, shortOf = null;
            foreach (var kind in kinds)
            {
                if (!data.Buildings.TryGetValue(kind, out var fd)) continue;
                if (raising.GetValueOrDefault(kind) > 0) { building = Say("building", kind); continue; }
                if (fd.Cost.KitKg > 0)
                {
                    if (placed.GetValueOrDefault(kind) == 0 && KitWaits(kind)) { offer = kind; break; }
                }
                else if (fd.Cost.Local.All(l => st.TryGetValue(l.Key, out var x) && x.Level >= l.Value)) { offer = kind; break; }
                else shortOf = Say("short", kind, string.Join(", ", fd.Cost.Local.Select(l =>
                    string.Format(Inv, "{0:0} kg of {1} ({2:0} now)", l.Value, Why.Res(s.Labels, l.Key), st.TryGetValue(l.Key, out var x) ? x.Level : 0))));
            }
            if (offer != null)
                Add(Place(title, $"{then}; {Say(data.Buildings[offer].Cost.KitKg > 0 ? "kit" : "materials")}", tone, offer, "industry") with { Lift = true });
            else
                list.Add(new Need(title, (building ?? shortOf) is { } why ? $"{then}; {why}" : then, tone, "industry", null) { Lift = true });
        }

        // a plant its radiator panels hold back: with none it makes nothing; with some, one more while the colony is short of power
        foreach (var b in s.Buildings)
        {
            if (b.Radiator is not { PanelsFull: > 0 } rp || rp.Panels >= rp.PanelsFull || b.Off) continue;
            if (rp.Panels > 0 && !s.Cuts.Any(c => c.Resource == "power")) continue;
            // the biggest whose work is still wanted and whose materials are in: a field in place of four panels
            var kinds = data.Buildings.Values.Where(d => d.NearKind == b.Kind).OrderBy(Area).ToList();
            if (kinds.Count == 0 || kinds.Any(d => raising.GetValueOrDefault(d.Id) > 0)) continue;
            var panel = kinds.LastOrDefault(d => Area(d) <= (rp.PanelsFull - rp.Panels) * Area(kinds[0]) + 1 && d.Cost.Local.All(l => st.TryGetValue(l.Key, out var x) && x.Level >= l.Value)) ?? kinds[0];
            static double Area(BuildingDef d) => d.Parts.First(p => p.Type == PartType.Heat).Get("radiator_m2", 0);
            Add(Place(string.Format(Inv, "{0}: {1} of {2} radiator panels", b.Name, rp.Panels, rp.PanelsFull),
                string.Format(Inv, "they hold it to {0:0} of {1:0} kW", rp.AllowedW / 1000, rp.RatedW / 1000), rp.Panels == 0 ? Tone.Warning : Tone.Notice, panel.Id, "power"));
            break;
        }

        // nights the battery cannot carry: more power, from the pad first, else the depot (nothing to press: the doom row and the battery's say it)
        if (shortNights && PowerOffer(s, data, st) is { Press: not null } po)
            Add(po.On(new Need("The nights run short of power", string.Format(Inv, "the battery hits the homes floor on {0} of the next {1} nights", f!.NearShortNights, f.NearNights), Tone.Warning, "battery", null)));

        // bunks for a crew ship ahead
        if (e != null && e.Ships.Where(x => x.State == ShipState.Flying && x.Seats > 0).OrderBy(x => x.LandSol).FirstOrDefault() is { } ship
            && ship.LandSol - s.Sol <= h.BunksLeadSols && e.BunksFree < ship.Seats
            && f?.CrowdedShip != ship.Label)   // a crowded landing ahead for this ship: its row speaks for it (one row, one sol)
        {
            double inSols = ship.LandSol - s.Sol;
            Add(HomeOffer(s, f, data, st, livesHang: true).On(new Need(string.Format(Inv, "{0} lands {1} crew sol {2:0}", ship.Label, ship.Seats, ship.LandSol),
                $"{Plural(e.BunksFree, "free bunk")}: it parks in orbit until there is room", inSols <= h.BunksLeadSols / 4 ? Tone.Warning : Tone.Notice, "crew", null)));
        }

        // babies: on the way, born, grown up; and one due soon with no bunk
        foreach (var n in BirthNeeds(s, f, data, st)) Add(n);

        // the next goal that is a building: put it in the hand
        if (e != null)
            foreach (var g in e.Goals)
            {
                if (g.State != GoalState.Open) continue;
                var def = data.Earth.Goals.FirstOrDefault(x => x.Id == g.Id);
                // a deposit to find: a radar vehicle out round the next orbital hint, once the goals before it that build something are met
                if (def?.Found != null && SurveyVehicle(s, data) is { } sv && !s.Vehicles.Any(v => v.Radar > 0 && v.Trip == VehicleTrip.Survey))
                {
                    Add(new Need(string.Format(Inv, "Next goal: {0} (+{1:0} {2})", g.Label, g.Pays, e.Unit), "each orbital hint its radar goes round is ice or not", Tone.Notice, "goals", null)
                        { Verb = $"Send {sv.Name.ToLowerInvariant()} to survey", Press = "survey:" + sv.Id });
                    break;
                }
                if (def == null || (def.Place ?? def.Built) is not { } kind || placed.GetValueOrDefault(kind) >= (def.Built == kind ? def.Count : 1)) continue;
                string from = KitWaits(kind) ? (KitsWaiting(kind) > 1 ? $"{KitsWaiting(kind)} kits wait on the pad" : "its kit waits on the pad")
                    : data.Buildings.TryGetValue(kind, out var bd) && bd.Cost.Local.Count > 0 && bd.Cost.KitKg <= 0 ? "built from Mars materials" : "";
                if (data.Buildings.TryGetValue(kind, out var gd) && gd.IsHome && SinksBattery(s, f, data, kind)) continue;   // a home the nights cannot pay for waits
                if (from.Length == 0) continue;   // nothing to build it from yet: no verb, no hint
                if (gd != null && gd.Cost.Local.Count > 0)   // nothing here makes one of its materials: a site would hold the others for good. The maker's kit first, if one waits
                {
                    if (NoMaker(s, data, st, gd) is { } lacks)
                    {
                        if (data.Buildings.Keys.FirstOrDefault(k => Makes(data.Buildings[k], lacks) && KitWaits(k)) is not { } maker) continue;
                        Add(Place(string.Format(Inv, "Next goal: {0} (+{1:0} {2})", g.Label, g.Pays, e.Unit), $"nothing makes {Why.Res(s.Labels, lacks)} yet; a {KindWord(data, maker)} kit waits on the pad", Tone.Notice, maker, "goals"));
                        break;
                    }
                }
                Add(Place(string.Format(Inv, "Next goal: {0} (+{1:0} {2})", g.Label, g.Pays, e.Unit), from, Tone.Notice, kind, "goals"));
                break;
            }

        // the tech map leads (hints.json unlock_leads): while a lead is locked, one step down its chain (the Add above turns the place
        // into the parent's kit, the research or the tech map); research that waits on samples also sends a radar vehicle out for them
        if (s.Tech is { AllOpen: false } tl)
            foreach (var kind in h.UnlockLeads)
            {
                if (!data.Buildings.TryGetValue(kind, out var ld)) continue;
                // a kit Earth sends only once researched: no lead while none is at the depot or near it
                var line = e?.Depot.FirstOrDefault(d => d.Item == "kit:" + kind);
                if (data.Tech.KitNeedsResearch(ld) && !(line != null && InReach(s, data, line))) continue;
                if (line is { Left: 0, NextSol: >= 0 } && !InReach(s, data, line) && !KitWaits(kind)) continue;   // a ship far off brings the first: later
                if (tl.Locks.TryGetValue(kind, out var lk))
                {
                    var node = tl.Node(lk.Node);
                    if (node != null && data.Tech.NeedsResearch(ld) && node.Research is not (LabWhy.Done or LabWhy.Running) && tl.Samples + tl.SamplesAboard < node.Samples
                        && SurveyVehicle(s, data) is { } v)
                        Add(new Need($"{node.Label}: {tl.Samples} of {Plural(node.Samples, "sample")}",
                            "a rover brings one home per hint it scans, a hauler one per dig load", Tone.Notice, "goals", null)
                            { Verb = $"Send {v.Name.ToLowerInvariant()} to survey", Press = "survey:" + v.Id });
                    Add(Place($"{ld.Name}: {LockShort(tl, lk)}", "on the tech map (K)", Tone.Notice, kind, "goals"));
                }
                else if (h.LeadBuilds.Contains(kind) && placed.GetValueOrDefault(kind) == 0)
                {
                    // one built from Mars materials: what is missing and nothing makes yet first, then the site once a good part of it lies ready
                    // (hints.json lead_ready_share: a site takes the rest as it is made)
                    if (ld.Cost.Local.Count > 0)
                    {
                        if (ld.IsHome && SinksBattery(s, f, data, kind)) continue;
                        var maker = ld.Cost.Local.Where(l => (st.TryGetValue(l.Key, out var x) ? x.Level : 0) < l.Value && !placed.Keys.Any(k => Makes(data.Buildings[k], l.Key)))
                            .Select(l => (Res: l.Key, Kg: l.Value, Kind: data.Buildings.Keys.FirstOrDefault(k => Makes(data.Buildings[k], l.Key) && KitWaits(k)))).FirstOrDefault(x => x.Kind != null);
                        if (maker.Kind != null)
                            Add(Place($"{ld.Name}: nothing makes {Why.Res(s.Labels, maker.Res)} yet", string.Format(Inv, "it takes {0:0} kg; a {1} kit waits on the pad", maker.Kg, KindWord(data, maker.Kind)), Tone.Notice, maker.Kind, "goals"));
                        if (NoMaker(s, data, st, ld) != null) continue;   // its site would wait for good, and hold up what its kit cost
                        double all = ld.Cost.Local.Sum(l => l.Value), have = ld.Cost.Local.Sum(l => Math.Min(l.Value, st.TryGetValue(l.Key, out var x) ? x.Level : 0));
                        if (have < h.LeadReadyShare * all) continue;
                    }
                    if (KitWaits(kind)) Add(Place($"{ld.Name} is open", "its kit waits on the pad", Tone.Notice, kind, "goals"));
                    else if (Buyable(new[] { "kit:" + kind }) is { } d && purse.MayBuy(purse.Wants.FirstOrDefault(w => w.Line == d)?.For ?? "leads", d.Price)) Add(Buy($"{ld.Name} is open", "the orbital depot sells its kit", Tone.Notice, d, "goals"));
                }
            }

        // a kit a depot drop brought, still on the pad: put it in the hand
        if (e != null)
            foreach (var d in e.Depot)
                if (d.Item.StartsWith("kit:", StringComparison.Ordinal) && d.Item[4..] is var kk && KitWaits(kk) && e.Drops.Any(x => x.Down && x.Item == d.Item)
                    && !(data.Buildings[kk].IsHome && SinksBattery(s, f, data, kk)))   // a home the nights cannot pay for waits
                    Add(Place($"{Plural(KitsWaiting(kk), Name(kk).ToLowerInvariant() + " kit")} on the pad", "a depot drop brought it: it does nothing until it is built", Tone.Notice, kk, "power"));

        // a power source's kit lying idle while the battery cuts anyone at night: free power
        if (!shortNights && f is { FloorHits.Count: > 0 } && PowerOffer(s, data, st) is { Press: { } pp } idle && pp.StartsWith("place:", StringComparison.Ordinal))
            Add(new Need($"{Cap(Name(pp[6..]).ToLowerInvariant())} kit on the pad", $"the battery cuts {Why.Band(f.FloorHits[^1].Band)} at night: it does nothing until it is built", Tone.Notice, "power", null) { Press = pp, Verb = idle.Verb });

        // an idle lab earns it: each experiment pays Earth's points once (tech.json), the best paid hour first
        if (purse.Unpaid is { Line: { } wanted } && Earns(s) is { } exp)
            Add(new Need(string.Format(Inv, "The lab is idle: {0} pays {1:0} {2}", exp.Label, exp.Points * s.Tech!.PointsToMs, e!.Unit),
                string.Format(Inv, "towards the {0}, {1:0} of {2:0} saved; {3}", wanted.Label.ToLowerInvariant(), e.MsHeld, wanted.Price,
                    exp.ResultGb > 0 && s.Link != null ? string.Format(Inv, "it pays once its {0} GB are home", Gb(exp.ResultGb)) : string.Format(Inv, "{0:0} kg of clean water used up", exp.LostKg)), Tone.Notice, "ms", null)
                { Verb = EarnVerb(exp), Press = "lab:exp:" + exp.Id });
        // bunks for a crew ship still far off: bought once what comes before them is paid for, said with its ship, its sol and what is saved till then
        if (purse.Wants.FirstOrDefault(w => w.For == "bunks" && w.BySol <= s.Sol) is { Ship: { } far } bunks)
        {
            string title = string.Format(Inv, bunks.Short < far.Seats ? "{0} of the {1} crew of sol {2:0} have no bunk" : "The {1} crew of sol {2:0} have no bunks", bunks.Short, far.Seats, far.LandSol);
            if (bunks.Line is { } home && DepotRefusal(e!, home) == null && purse.MayBuy("bunks", home.Price))
                Add(Buy(title, "nothing here or in flight adds one in time", Tone.Notice, home, "crew"));
            else if (f?.CrowdedShip != far.Label)   // else its own row speaks for it (one row, one sol)
                list.Add(new Need(title, "nothing here or in flight adds one in time; " + (bunks.Line is { } l ? string.Format(Inv, "saving for the {0}, {1:0} of {2:0} {3}", l.Label.ToLowerInvariant(), Math.Min(e!.MsHeld, l.Price), l.Price, e.Unit)
                    : "the depot has no home kit left"), Tone.Notice, "crew", null));
        }
        // the first of the rest that is not paid for, or that a ship has yet to bring to the depot (air, water and bunks have their own rows)
        if (purse.Wants.FirstOrDefault(w => w.For is not ("air" or "water" or "bunks" or "shelter" or "comfort") && w.Line is { } x && (x.Price > e!.MsHeld || x.Left <= 0)) is { Line: { } sf })
            Add(new Need(string.Format(Inv, e!.MsHeld >= sf.Price ? "{0}: {2:0} {3} ready" : "{0}: {1:0} of {2:0} {3} saved", sf.Label, e.MsHeld, sf.Price, e.Unit),
                e.MsHeld >= sf.Price && sf.Left <= 0 ? string.Format(Inv, "the ship of sol {0:0} brings it to the depot: keep the money for it", sf.NextSol)
                : sf.Left > 0 ? "it waits at the depot; goals met pay for it" : string.Format(Inv, "the ship of sol {0:0} brings it to the depot; goals met pay for it", sf.NextSol), Tone.Notice, "ms", null)
                { Verb = "See the depot", Press = "tab:earth" });
        // results or calls that wait for a better dish (DeckLink.cs)
        if (LinkHint(s, data, st, purse) is { } dish) Add(dish);
        // the sites want more steel than the smelters make in a long while: one more smelter
        if (!shortNights && h.MetalKinds.Any(k => placed.GetValueOrDefault(k) > 0) && !h.MetalKinds.Any(k => raising.GetValueOrDefault(k) > 0))
        {
            double wantKg = 0, kgS = 0;
            foreach (var b in s.Buildings)
            {
                if (b.Work is { Down: false } w) foreach (var x in w.Materials) if (h.MetalWants.Contains(x.Resource)) wantKg += Math.Max(0, x.NeedKg - x.HaveKg - x.CarriedKg);
                if (b.Work == null && !b.Off && h.MetalKinds.Contains(b.Kind)) foreach (var p in b.Parts) foreach (var o in p.Out) if (h.MetalWants.Contains(o.Item1)) kgS += o.Item2;
            }
            foreach (var res in h.MetalWants) if (st.TryGetValue(res, out var x)) wantKg -= x.Level;
            if (kgS > 0 && wantKg / (kgS * s.SolS) is var sols && sols > h.MetalMoreSols && KindOffer(s, data, st, h.MetalKinds) is { Press: { } mp } more
                && (!mp.StartsWith("depot:", StringComparison.Ordinal) || purse.MayBuy("steel", e!.Depot.First(d => d.Item == mp[6..]).Price)))
                Add(more.On(new Need("Building sites wait for steel", string.Format(Inv, "they want {0:0} kg more, {1:0} sols of the {2}s' work round the clock", wantKg, sols, KindWord(data, h.MetalKinds[0])), Tone.Notice, "industry", null)));
        }
        // a shelter from the next flare (DeckTrouble.cs), then comfort: somewhere to wash or work out once that is the crew's biggest grumble
        if (shelter is { } sh && (sh.Save == null || purse.MayBuy("shelter", sh.Save.Line!.Price))) Add(sh.Row);
        if (comfort is { } co && !shortNights && air?.Save == null && f is not { DeathsAhead: > 0 })
        {
            string title = $"On the crew's minds: {ColonyCause(s)}", name = KindWord(data, co.Kind);
            if (co.Line == null) Add(Place(title, $"a {name} kit waits on the pad", Tone.Notice, co.Kind, "crew"));
            else if (DepotRefusal(e!, co.Line) == null && purse.MayBuy("comfort", co.Line.Price)) Add(Buy(title, $"a {name} would ease it; the depot sells the kit", Tone.Notice, co.Line, "crew"));
        }
        // a known site a rover could work today (DeckSites.cs)
        if (SiteOffer(s, f, data) is { } site) Add(site);
        // a glacier the crew have found, once water is worth the drive: the well, from the pad or the depot
        if (glacier is { } ic && !shortNights && air?.Save == null && f is not { DeathsAhead: > 0 })
        {
            string name = ic.Well.Name.ToLowerInvariant();
            if (ic.Line == null) Add(Place(ic.Title, $"an {name} on it, with panels beside it, gives water for as long as anyone lives here", Tone.Notice, ic.Well.Id, "water"));
            else if (DepotRefusal(e!, ic.Line) == null && purse.MayBuy("glacier", ic.Line.Price)) Add(Buy(ic.Title, $"the depot sells an {name}; it wants panels beside it too", Tone.Notice, ic.Line, "water"));
        }
        // Mission Support to spend: a depot drop worth having, with what nothing on the list needs
        if (e != null && e.MsHeld >= h.SpendFromMs)
        {
            // a storm still ahead that a drop beats down: its picks first, and the line says so
            var storming = s.Storms.FirstOrDefault(x => x.Phase == StormPhase.Warned && s.Sol + e.DropSols < x.StartSol);
            if (Buyable(storming != null ? h.DepotPickStorm.Concat(h.DepotPick) : h.DepotPick) is { } d && !pressed.Contains("depot:" + d.Item) && purse.MayBuy("spare", d.Price))
                Add(Buy(string.Format(Inv, "{0:0} {1} to spend", e.MsHeld, e.Unit),
                    string.Format(Inv, "{0} from the orbital depot lands {1}{2}; {3} left", d.Label, SolClock(s, s.Sol + e.DropSols),
                        storming != null && h.DepotPickStorm.Contains(d.Item) ? $", before the {storming.Label.ToLowerInvariant()}" : "", d.Left), Tone.Good, d, "ms"));
        }
        return list;
    }
}
