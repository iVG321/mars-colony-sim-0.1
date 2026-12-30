using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// What the colony needs: ONE list, in the order of data/hints.json save_order. Each need says what it is for, the sol it has to be answered by, what
/// answers it (a depot line with its price, or a row whose button raises what is here already) and what it wants of the Mars materials. Air, water,
/// power, food, bunks, shelter, leads, steel, the line to Earth, comfort, a glacier, an upgrade and money to spare are all entries of it. The hints
/// (DeckHints.cs), the deaths ahead (DeckDoom.cs) and every offer that could wait read this list, and one purse decides what may be spent:
/// a need further down is met only with what the ones above it leave over (MayBuy for Mission Support, Spare for Mars materials). A new need is one
/// entry in NeedList and a word in save_order, never a rule of its own. What cannot wait asks nobody: a storm on its way, a repair without
/// spares, a hole without a patch kit.
/// </summary>
public static partial class Deck
{
    /// <summary>One need: what for (a word of save_order), the depot line that answers it (null: nothing to pay for, or Earth sells nothing that does), and
    /// the sol its price has to be there (now, or later for one the known income still helps to pay).</summary>
    sealed record Want(string For, DepotSnap? Line, double BySol)
    {
        /// <summary>The row slot it speaks in (Hints): its purpose, but for washing water, which is saved for as a comfort and said with the water.</summary>
        public string Row { get; init; } = For;
        /// <summary>What the player reads and presses, once the whole list is known. Null: it only keeps the money (its row is another's).</summary>
        public Func<Purse, IEnumerable<Need>>? Say { get; init; }
        /// <summary>The Mars materials it waits for (kg by resource): what stands below it leaves them alone.</summary>
        public IReadOnlyDictionary<string, double>? Local { get; init; }
        /// <summary>For bunks: the crew ship that finds too few, and how many of its people have none.</summary>
        public ShipSnap? Ship { get; init; }
        public int Short { get; init; }
    }

    /// <summary>The account and the stores against the list.</summary>
    sealed class Purse
    {
        readonly ColonySnapshot s; readonly GameData data; readonly Dictionary<string, StoreSnap> st;
        /// <summary>Every need, in save_order.</summary>
        public readonly IReadOnlyList<Want> All;
        /// <summary>Those with something to pay for. A depot line stands here once, under the first need that asks for it.</summary>
        public readonly IReadOnlyList<Want> Wants;

        public Purse(Look at, IEnumerable<Want> needs)
        {
            (s, data, st) = (at.S, at.Data, at.Stock);
            All = needs.OrderBy(w => data.Hints.SaveRank(w.For)).ToList();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            Wants = All.Where(w => w.Line != null ? seen.Add(w.Line.Item) : w.Ship != null).ToList();
        }

        /// <summary>The first thing the money is not there for yet.</summary>
        public Want? Unpaid => Wants.FirstOrDefault(w => w.BySol <= s.Sol && w.Line is { } l && l.Price > s.Earth!.MsHeld);

        /// <summary>May this much go to that purpose now? Yes when all that stands above it in save_order can still be paid by its sol, out of what is
        /// left and what Earth pays for certain till then (the goals for staying alive and for the crew on their way). Comfort and the glacier's well leave hints.json comfort_keep_ms on top.</summary>
        public bool MayBuy(string purpose, double price)
        {
            if (s.Earth is not { } e || s.Sol < data.Carry.ShopFromSol) return false;
            int rank = data.Hints.SaveRank(purpose);
            var above = Wants.Where(w => w.Line != null && data.Hints.SaveRank(w.For) < rank).ToList();
            double left = e.MsHeld - price - (purpose is "comfort" or "glacier" ? data.Hints.ComfortKeepMs : 0);
            return left > -1e-9 && above.All(w => left + SureIncome(s, data, w.BySol) - above.Where(x => x.BySol <= w.BySol).Sum(x => x.Line!.Price) > -1e-9);
        }

        /// <summary>What of a Mars material is free for that purpose (kg): the stores, less what the building sites still lack and what the needs above it wait for.</summary>
        public double Spare(string purpose, string res)
        {
            double kg = (st.TryGetValue(res, out var x) ? x.Level : 0) - SitesLeaveKg(data, res);
            foreach (var b in s.Buildings) if (b.Work is { Down: false } w) foreach (var m in w.Materials) if (m.Resource == res) kg -= Math.Max(0, m.NeedKg - m.HaveKg - m.CarriedKg);
            int rank = data.Hints.SaveRank(purpose);
            foreach (var w in All) if (w.Local != null && data.Hints.SaveRank(w.For) < rank) kg -= w.Local.GetValueOrDefault(res);
            return kg;
        }
    }

    /// <summary>One look at the colony that every need reads: the stores, what stands, what is being raised, and the few ways to word an offer.</summary>
    sealed class Look
    {
        public readonly ColonySnapshot S; public readonly ForecastSnapshot? F; public readonly GameData Data;
        public readonly Dictionary<string, StoreSnap> Stock;
        /// <summary>Standing or raised, per kind; and the sites still being raised (their kits are spoken for).</summary>
        public readonly Dictionary<string, int> Placed = new(StringComparer.Ordinal), Raising = new(StringComparer.Ordinal);
        public readonly bool ShortNights;

        public Look(ColonySnapshot s, ForecastSnapshot? f, GameData data)
        {
            (S, F, Data, Stock, ShortNights) = (s, f, data, Stores(s), NightsShort(f, data));
            foreach (var b in s.Buildings)
            {
                if (b.Work is { Down: true }) continue;
                Placed[b.Kind] = Placed.GetValueOrDefault(b.Kind) + 1;
                if (b.Work != null) Raising[b.Kind] = Raising.GetValueOrDefault(b.Kind) + 1;
            }
        }

        public int Kits(string kind) => KitsWaiting(S, Data, Stock, kind);
        public bool KitWaits(string kind) => Kits(kind) > 0;
        public string Name(string kind) => Data.Buildings.TryGetValue(kind, out var d) ? d.Name : kind;
        public double Has(string res) => Stock.TryGetValue(res, out var x) ? x.Level : 0;

        public DepotSnap? Buyable(IEnumerable<string> items) => S.Earth is not { } e ? null
            : items.Select(i => e.Depot.FirstOrDefault(d => d.Item == i)).FirstOrDefault(d => d != null && DepotRefusal(S, Data, d) == null
                && !(d.Item.StartsWith("kit:", StringComparison.Ordinal) && S.Tech is { } tk && tk.Locks.TryGetValue(d.Item[4..], out var dl) && (!dl.NeedsResearch || dl.Kit)));
        public Need Buy(string title, string detail, Tone tone, DepotSnap d, string cell) => new(title, detail, tone, cell, null)
            { Verb = string.Format(Inv, "Buy {0} · {1}", d.Label.ToLowerInvariant(), S.Earth!.Money(d.Price)), Press = "depot:" + d.Item };
        public Need Place(string title, string detail, Tone tone, string kind, string cell) => new(title, detail, tone, cell, null)
            { Verb = "Place " + Low(Name(kind)), Press = "place:" + kind };
    }

    /// <summary>What Earth will pay by that sol if nobody dies: the open goals that only ask for that, or for the crew who are on their way.</summary>
    static double SureIncome(ColonySnapshot s, GameData data, double bySol)
    {
        if (bySol <= s.Sol) return 0;
        int crew = s.Crew.Alive + s.Earth!.Ships.Where(x => x.State != ShipState.Down && x.LandSol <= bySol).Sum(x => x.Seats);
        return data.Earth.Goals.Where(d => (d.AliveAtSol > s.Sol && d.AliveAtSol <= bySol || d.CrewAtLeast > 0 && d.CrewAtLeast <= crew)
            && s.Earth.Goals.Any(g => g.Id == d.Id && g.State == GoalState.Open)).Sum(d => d.Pays);
    }

    /// <summary>The list now: every need there is, each with its own rule below.</summary>
    static Purse NeedList(Look at)
    {
        var (s, f, data, st) = (at.S, at.F, at.Data, at.Stock);
        var all = new List<Want?>();
        // the machines that must keep pace with the crew: the air's first, whichever falls behind sooner, then the water's
        var ahead = data.Hints.AirKinds.Keys.Select(k => (Key: k, At: MachineAhead(s, data, st, k))).Where(x => x.At != null).ToList();
        var air = ahead.Where(x => x.Key != Dirty).Select(x => x.At).MinBy(x => x!.Value.InSols);
        all.Add(AirNeed(at, air));
        all.Add(WaterNeed(at, ahead.FirstOrDefault(x => x.Key == Dirty).At));
        all.Add(PowerNeed(at));
        foreach (var (res, _) in data.Hints.StockKinds) all.Add(StockWant(s, f, data, st, res));   // its row is the store's own clock (Deck.Needs, SupplyOffer)
        all.Add(GasNeed(at));
        all.Add(SparesNeed(at));
        all.Add(BunksNeed(at));
        all.Add(ShelterNeed(at));
        all.Add(BagsNeed(at));
        all.AddRange(LeadNeeds(at));
        all.Add(SteelNeed(at) ?? PartsNeed(at));
        all.Add(LinkNeed(at));
        // what makes life better waits until nothing threatens it
        bool calm = !at.ShortNights && air?.Save == null && !DoomAhead(f);
        all.Add(ComfortNeed(at, calm));
        all.Add(GlacierNeed(at, calm));
        all.Add(UpgradeNeed(at));
        all.Add(SpendNeed(at));
        return new Purse(at, all.Where(w => w != null).Select(w => w!));
    }

    static IEnumerable<Need> One(Need? n) => n == null ? Array.Empty<Need>() : new[] { n };

    /// <summary>More people than the air machines carry, here or on their way.</summary>
    static Want? AirNeed(Look at, (Need Row, Want? Save, double InSols)? air)
        => air is not { } a ? null : (a.Save ?? new Want("air", null, at.S.Sol)) with { Say = _ => One(a.Row) };

    /// <summary>The same for the water: a recycler only the showers need waits its turn behind what keeps people alive, and for the nights to hold.</summary>
    static Want? WaterNeed(Look at, (Need Row, Want? Save, double InSols)? water)
        => water is not { } w ? null : (w.Save ?? new Want("water", null, at.S.Sol)) with
        {
            Row = "water",
            Say = purse => w.Save?.For == "comfort" && at.ShortNights ? One(null)
                : One(w.Row.Press?.StartsWith("depot:", StringComparison.Ordinal) == true && !purse.MayBuy(w.Save!.For, w.Save.Line!.Price)
                    ? w.Row with { Press = null, Verb = null, Detail = w.Row.Detail + ", but the money is kept for what comes first" } : w.Row),
        };

    /// <summary>A new room stands and waits for buffer gas (DeckGas.cs): a home's is saved for, any other room's comes out of what is left over.</summary>
    static Want? GasNeed(Look at)
        => GasWait(at.S, at.F, at.Data, at.Stock) is not { } gw ? null : (gw.Save ?? new Want("gas", null, at.S.Sol)) with
        {
            Row = "gas",
            Say = purse => One(gw.Row.Press?.StartsWith("depot:", StringComparison.Ordinal) == true
                && !purse.MayBuy(gw.Save?.For ?? "comfort", at.S.Earth!.Depot.First(d => "depot:" + d.Item == gw.Row.Press).Price)
                ? gw.Row with { Press = null, Verb = null } : gw.Row),
        };

    /// <summary>Nights the battery cannot carry: more power, from the pad first, else the depot (nothing to press: the doom row and the battery's say it).
    /// The money goes to the source that ends them: a home would only sink them deeper.</summary>
    static Want? PowerNeed(Look at)
    {
        if (!at.ShortNights) return null;
        var (s, f, data, st) = (at.S, at.F!, at.Data, at.Stock);
        return new Want("power", LeadAtDepot(s, data, st, k => data.Buildings[k].IsPowerSource), s.Sol)
        {
            Say = _ => One(PowerOffer(s, data, st) is { Press: not null } po
                ? po.On(new Need("The nights run short of power", string.Format(Inv, "the battery gets too low for the homes on {0} of the next {1} nights", f.NearShortNights, f.NearNights), Tone.Warning, "battery", null) { Of = "power" }) : null)
                .Concat(One(CloseHome(s, f, data) is { } close ? close with { Of = "power" } : null)),
        };
    }

    /// <summary>Bunks for a crew ship still far off: bought once what comes before them is paid for, said with its ship, its sol and what is saved till then.</summary>
    static Want? BunksNeed(Look at)
    {
        var (s, f) = (at.S, at.F);
        if (BunksWanted(s, at.Data, at.Stock) is not { Ship: { } far } bunks) return null;
        return bunks with
        {
            Say = purse =>
            {
                if (bunks.BySol > s.Sol || !BedsDue(s, f, at.Data, at.Stock, far)) return One(null);
                string title = string.Format(Inv, bunks.Short < far.Seats ? "{0} of the {1} crew of sol {2:0} have no bunk" : "The {1} crew of sol {2:0} have no bunks", bunks.Short, far.Seats, far.LandSol);
                if (bunks.Line is { } home && DepotRefusal(s, at.Data, home) == null && purse.MayBuy("bunks", home.Price))
                    return One(at.Buy(title, "nothing here or in flight adds one in time", Tone.Notice, home, "crew"));
                if (f?.CrowdedShip == far.Label) return One(null);   // its own row speaks for it (one row, one sol)
                return One(new Need(title, "nothing here or in flight adds one in time; " + (bunks.Line is { } l ? string.Format(Inv, "saving for the {0}, {1} of {2}", l.Label.ToLowerInvariant(), s.Earth!.Money(Math.Min(s.Earth.MsHeld, l.Price)), s.Earth.Money(l.Price))
                    : "the depot has no home kit left"), Tone.Notice, "crew", null));
            },
        };
    }

    /// <summary>A shelter from the next flare (DeckTrouble.cs).</summary>
    static Want? ShelterNeed(Look at)
        => ShelterHint(at.S, at.Data, at.Stock) is not { } sh ? null : (sh.Save ?? new Want("shelter", null, at.S.Sol)) with
            { Say = purse => One(sh.Save == null || purse.MayBuy("shelter", sh.Save.Line!.Price) ? sh.Row : null) };

    /// <summary>The tech map leads (hints.json unlock_leads): the kits to put money by for, and, as one more entry, the next step to each.</summary>
    static IEnumerable<Want> LeadNeeds(Look at)
    {
        var s = at.S;
        foreach (var line in LeadsAtDepot(s, at.Data, at.Stock, far: true)) yield return new Want("leads", line, InReach(s, at.Data, line) ? s.Sol : line.NextSol);
        // what an open lead is built of, while something here makes it: upgrades leave that alone (Purse.Spare)
        foreach (var k in at.Data.Hints.LeadBuilds)
            if (at.Data.Buildings[k] is { Cost.Local.Count: > 0 } d && at.Placed.GetValueOrDefault(k) == 0 && s.Tech is { AllOpen: false } t && !t.Locks.ContainsKey(k) && NoMaker(s, at.Data, at.Stock, d) == null)
                yield return new Want("leads", null, s.Sol) { Local = d.Cost.Local };
        yield return new Want("leads", null, s.Sol) { Say = purse => LeadSteps(at, purse) };
    }

    /// <summary>While a lead is locked, one step down its chain (Hints' Add turns the place into the parent's kit, the research or the tech map);
    /// research that waits on samples also sends a radar vehicle out for them. Open, it is put in the hand or bought.</summary>
    static IEnumerable<Need> LeadSteps(Look at, Purse purse)
    {
        var (s, f, data, st, h, e) = (at.S, at.F, at.Data, at.Stock, at.Data.Hints, at.S.Earth);
        if (s.Tech is not { AllOpen: false } tl) yield break;
        foreach (var kind in h.UnlockLeads)
        {
            if (!LeadDue(at, kind)) continue;
            var ld = data.Buildings[kind];
            if (tl.Locks.TryGetValue(kind, out var lk))
            {
                var node = tl.Node(lk.Node);
                if (node != null && data.Tech.NeedsResearch(ld) && node.Research is not (LabWhy.Done or LabWhy.Running) && tl.Samples + tl.SamplesAboard < node.Samples
                    && SurveyVehicle(s, data) is { } v)
                    yield return new Need($"{node.Label}: {tl.Samples} of {Plural(node.Samples, "sample")}",
                        "a rover brings one home per hint it scans, a hauler one per dig load", Tone.Notice, "goals", null)
                        { Verb = $"Send {Low(v.Name)} to survey", Press = "survey:" + v.Id, Of = "lead:" + kind, Far = true };
                yield return at.Place($"{ld.Name}: {LockShort(tl, lk, data)}", "on the tech map (K)", Tone.Notice, kind, "goals") with { Of = "lead:" + kind, Far = true };
            }
            else if (h.LeadBuilds.Contains(kind) && at.Placed.GetValueOrDefault(kind) == 0)
            {
                // one built from Mars materials: what is missing and nothing makes yet first, then the site once a good part of it lies ready
                // (hints.json lead_ready_share: a site takes the rest as it is made)
                if (ld.Cost.Local.Count > 0)
                {
                    if (ld.IsHome && SinksBattery(s, f, data, kind)) continue;
                    var maker = ld.Cost.Local.Where(l => at.Has(l.Key) < l.Value && !at.Placed.Keys.Any(k => Makes(data.Buildings[k], l.Key)))
                        .Select(l => (Res: l.Key, Kg: l.Value, Kind: data.Buildings.Keys.FirstOrDefault(k => Makes(data.Buildings[k], l.Key) && at.KitWaits(k)))).FirstOrDefault(x => x.Kind != null);
                    if (maker.Kind != null)
                        yield return at.Place($"{ld.Name}: nothing makes {Why.Res(s.Labels, maker.Res)} yet", string.Format(Inv, "it takes {0:0} kg; {1} waits on the pad", maker.Kg, AKit(data, maker.Kind)), Tone.Notice, maker.Kind, "goals") with { Of = "lead:" + kind, Far = true };
                    if (NoMaker(s, data, st, ld) != null) continue;   // its site would wait for good, and hold up what its kit cost
                    double all = ld.Cost.Local.Sum(l => l.Value), have = ld.Cost.Local.Sum(l => CountsKg(s, data, st, l.Key, l.Value, h.LeadReachSols));
                    if (have < h.LeadReadyShare * all) continue;
                }
                if (ld.Cost.KitKg <= 0) yield return at.Place($"{ld.Name} is open", "built from Mars materials: a good part of them lies ready, or is soon made", Tone.Notice, kind, "goals");
                else if (at.KitWaits(kind)) yield return at.Place($"{ld.Name} is open", $"its {ld.KitWord} waits on the pad", Tone.Notice, kind, "goals");
                else if (at.Buyable(new[] { "kit:" + kind }) is { } d && purse.MayBuy(purse.Wants.FirstOrDefault(w => w.Line == d)?.For ?? "leads", d.Price)) yield return at.Buy($"{ld.Name} is open", $"the orbital depot sells its {ld.KitWord}", Tone.Notice, d, "goals");
            }
        }
    }

    /// <summary>A lead's time has come: the reactors carry it, and its kit is here or near.</summary>
    static bool LeadDue(Look at, string kind)
    {
        var (s, data) = (at.S, at.Data);
        if (!data.Buildings.TryGetValue(kind, out var ld) || !PowerFor(at, ld)) return false;
        // a kit Earth sends only once researched: no lead while none is at the depot or near it
        var line = s.Earth?.Depot.FirstOrDefault(d => d.Item == "kit:" + kind);
        if (data.Tech.KitNeedsResearch(ld) && !(line != null && InReach(s, data, line))) return false;
        return !(line is { Left: 0, NextSol: >= 0 } && !InReach(s, data, line) && !at.KitWaits(kind));   // a ship far off brings the first: later
    }

    /// <summary>The reactors here carry this plant (hints.json lead_power_share). Homes and power sources ask elsewhere.</summary>
    static bool PowerFor(Look at, BuildingDef d)
    {
        if (d.IsHome || d.IsPowerSource || at.Data.Hints.LeadPowerAny.Contains(d.Id)) return true;
        double kw = d.Parts.Where(p => p.Type == PartType.Converter).Sum(p => p.In.Where(x => x.Resource == "power").Sum(x => x.PerSecond)) / 1000;
        double firm = at.S.Buildings.Where(b => b.Work == null && !b.Off && at.Data.Buildings.ContainsKey(b.Kind)).Sum(b => at.Data.Buildings[b.Kind].Parts
            .Where(p => p.Type == PartType.Generator && p.Law is not ("solar" or "wind")).Sum(p => p.Get("rated_kw", 0)));
        return kw <= at.Data.Hints.LeadPowerShare * firm || kw < at.Data.Hints.LeadPowerFreeKw;
    }

    /// <summary>A Mars-made kind that can be started: a good part of its materials lies ready (hints.json lead_ready_share) and something here makes the rest,
    /// which its site takes as it comes. Its kit, if it has one, is here.</summary>
    static bool CanStart(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, string kind)
        => CanRaise(s, data, st, kind) || data.Buildings.TryGetValue(kind, out var d) && d.Buildable && d.Cost.Local.Count > 0
            && !s.Buildings.Any(b => b.Kind == kind && b.Work is { Down: false }) && (d.Cost.KitKg <= 0 || KitsWaiting(s, data, st, kind) > 0) && NoMaker(s, data, st, d) == null
            && d.Cost.Local.Sum(l => CountsKg(s, data, st, l.Key, l.Value)) >= data.Hints.LeadReadyShare * d.Cost.Local.Sum(l => l.Value);

    /// <summary>The steel is there and the bench sets the pace of a site: a bigger shop (hints.json parts_kinds).</summary>
    static Want? PartsNeed(Look at)
    {
        var (s, data, h) = (at.S, at.Data, at.Data.Hints);
        if (at.ShortNights || h.PartsKinds.Any(k => at.Raising.GetValueOrDefault(k) > 0)) return null;
        if (Lacking(at).FirstOrDefault(l => h.BenchGoods.Contains(l.Good) && l.Root == l.Good && l.Sols > h.SlowSols) is not { } lack) return null;
        if (h.PartsKinds.FirstOrDefault(k => at.Placed.GetValueOrDefault(k) == 0 && Makes(data.Buildings[k], lack.Good) && CanStart(s, data, at.Stock, k)) is not { } kind) return null;
        return new Want("steel", null, s.Sol)
        {
            Say = _ => One(at.Place("The steel lies there, the workshop can't keep up", InSols("the {0} wants {1:0} kg of {3} more, {2:0} sols of work round the clock", lack.Site, lack.Kg, lack.Sols, Why.Res(s.Labels, lack.Good)), Tone.Notice, kind, "industry")),
        };
    }

    /// <summary>The sites want more steel than the smelters make in a long while: one more smelter, or a steelworks.</summary>
    static Want? SteelNeed(Look at)
    {
        var (s, data, h) = (at.S, at.Data, at.Data.Hints);
        var kinds = h.MetalKinds.Where(k => PowerFor(at, data.Buildings[k])).ToList();
        if (at.ShortNights || !h.MetalKinds.Any(k => at.Placed.GetValueOrDefault(k) > 0) || h.MetalKinds.Any(k => at.Raising.GetValueOrDefault(k) > 0)) return null;
        var (wantKg, kgS) = SteelShort(at);
        if (kgS <= 0 || wantKg / (kgS * s.SolS) is var sols && sols <= h.MetalMoreSols) return null;
        return new Want("steel", null, s.Sol)
        {
            Say = purse => One(KindOffer(s, data, at.Stock, kinds) is { Press: { } mp } more && (!mp.StartsWith("depot:", StringComparison.Ordinal) || purse.MayBuy("steel", s.Earth!.Depot.First(d => d.Item == mp[6..]).Price))
                ? more.On(new Need("Building sites wait for steel", InSols("they want {0:0} kg more, {1:0} sols of the {2}'s work round the clock", wantKg, sols, KindWord(data, h.MetalKinds.First(k => at.Placed.GetValueOrDefault(k) > 0))), Tone.Notice, "industry", null)) : null),
        };
    }

    /// <summary>The steel (hints.json metal_wants) the sites lack past what is in store (kg), and what the smelters that run make of it (kg a second, flat out).</summary>
    static (double WantKg, double MadeKgS) SteelShort(Look at)
    {
        var h = at.Data.Hints;
        double wantKg = 0, kgS = 0;
        foreach (var b in at.S.Buildings)
        {
            if (b.Work is { Down: false } w) foreach (var x in w.Materials) if (h.MetalWants.Contains(x.Resource)) wantKg += Math.Max(0, x.NeedKg - x.HaveKg - x.CarriedKg);
            if (b.Work == null && !b.Off && h.MetalKinds.Contains(b.Kind)) foreach (var p in b.Parts) foreach (var o in p.Out) if (h.MetalWants.Contains(o.Item1)) kgS += o.Item2;
        }
        foreach (var res in h.MetalWants) wantKg -= at.Has(res);
        return (wantKg, kgS);
    }

    /// <summary>Results or calls that wait for a better dish (DeckLink.cs).</summary>
    static Want? LinkNeed(Look at)
        => (LinkWant(at.S, at.Data, at.Stock) ?? new Want("link", null, at.S.Sol)) with { Say = purse => One(LinkHint(at.S, at.Data, at.Stock, purse)) };

    /// <summary>Somewhere to wash or work out once that is the crew's biggest grumble.</summary>
    static Want? ComfortNeed(Look at, bool calm)
    {
        if (Comfort(at.S, at.Data, at.Stock) is not { } co) return null;
        return new Want("comfort", co.Line, at.S.Sol)
        {
            Say = purse =>
            {
                if (!calm) return One(null);
                string title = $"On the crew's minds: {ColonyCause(at.S)}", name = KindWord(at.Data, co.Kind);
                if (co.Line == null) return One(at.Place(title, $"{AKit(at.Data, co.Kind)} waits on the pad", Tone.Notice, co.Kind, "crew"));
                return One(DepotRefusal(at.S, at.Data, co.Line) == null && purse.MayBuy("comfort", co.Line.Price) ? at.Buy(title, $"a {name} would ease it; the depot sells the kit", Tone.Notice, co.Line, "crew") : null);
            },
        };
    }

    /// <summary>A glacier the crew have found, once water is worth the drive: the well, from the pad or the depot.</summary>
    static Want? GlacierNeed(Look at, bool calm)
    {
        if (Glacier(at.S, at.Data, at.Stock) is not { } ic) return null;
        return new Want("glacier", at.ShortNights ? null : ic.Line, at.S.Sol)
        {
            Say = purse =>
            {
                if (!calm) return One(null);
                string name = Low(ic.Well.Name);
                if (ic.Line == null) return One(at.Place(ic.Title, $"an {name} on it, with panels beside it, gives water for as long as anyone lives here", Tone.Notice, ic.Well.Id, "water"));
                return One(DepotRefusal(at.S, at.Data, ic.Line) == null && purse.MayBuy("glacier", ic.Line.Price) ? at.Buy(ic.Title, $"the depot sells an {name}; it wants panels beside it too", Tone.Notice, ic.Line, "water") : null);
            },
        };
    }

    /// <summary>Mission Support to spend: a depot drop worth having, with what nothing on the list needs.</summary>
    static Want? SpendNeed(Look at)
    {
        var (s, h) = (at.S, at.Data.Hints);
        if (s.Earth is not { } e || e.MsHeld < h.SpendFromMs) return null;
        return new Want("spare", null, s.Sol)
        {
            Say = purse =>
            {
                // a storm still ahead that a drop beats down: its picks first, and the line says so
                var storming = s.Storms.FirstOrDefault(x => x.Phase == StormPhase.Warned && s.Sol + e.DropSols < x.StartSol);
                // a room or a deck the tanks cannot fill: the money's best use is the tank that does it, else the biggest there is
                var (gas, whose) = GasTip(s, at.Data);
                var tanks = gas > 0 ? e.Depot.Where(x => x.Resource == "n2_bottled").OrderBy(x => x.Kg < gas).ThenBy(x => x.Kg < gas ? -x.Kg : x.Kg).Select(x => x.Item).ToList() : new List<string>();
                var picks = tanks.Concat(h.DepotPick);
                return One(at.Buyable(storming != null ? h.DepotPickStorm.Concat(picks) : picks) is { } d && purse.MayBuy("spare", d.Price)
                    ? at.Buy(e.Money(e.MsHeld) + " to spend",
                        tanks.Contains(d.Item) ? string.Format(Inv, "{0} will want {1:0} kg more buffer gas than the tanks can spare. {2} brings {3:0}", whose, gas, d.Label, d.Kg)
                        : string.Format(Inv, "{0} from the orbital depot lands {1}{2}; {3} left", d.Label, SolClock(s, s.Sol + e.DropSols),
                            storming != null && h.DepotPickStorm.Contains(d.Item) ? $", before the {storming.Label.ToLowerInvariant()}" : "", d.Left), Tone.Good, d, "ms") with { Once = true } : null);
            },
        };
    }

    /// <summary>Food or clean water running out ahead: the first building that makes it, none of which stands, that
    /// the depot has or is about to get. Due hints.json stock_lead_sols before the store is dry.</summary>
    static Want? StockWant(ColonySnapshot s, ForecastSnapshot? f, GameData data, Dictionary<string, StoreSnap> st, string res)
    {
        if (s.Earth is not { } e || StockOutSols(s, f, data, res).Sols is not { } sols) return null;
        var none = data.Hints.StockKinds[res].Where(k => !s.Buildings.Any(b => b.Kind == k && b.Work is not { Down: true })).ToList();
        if (none.Any(k => KitsWaiting(s, data, st, k) > 0 || e.Drops.Any(x => !x.Down && x.Item == "kit:" + k))) return null;   // one is here or on its way down
        return none.Where(k => s.Tech?.Locks.ContainsKey(k) != true).Select(k => e.Depot.FirstOrDefault(d => d.Item == "kit:" + k && InReach(s, data, d))).FirstOrDefault(d => d != null)
            is { } line ? new Want("food", line, s.Sol + Math.Max(0, sols - data.Hints.StockLeadSols)) : null;
    }

    /// <summary>When a store of the crew's runs dry: inside the forecast, or, past a short one's end (a big colony's sees a few sols), its last sols carried on at the
    /// rate they fell with the cargo of the ships on the way (Carried), as far as hints.json stock_lead_sols. Null: not in sight.</summary>
    static (double? Sols, bool Carried) StockOutSols(ColonySnapshot s, ForecastSnapshot? f, GameData data, string res)
    {
        if (f == null) return (null, false);
        var (at, endKg, fall) = res == "food" ? (f.FoodSols, f.FoodEndKg, f.FoodFallKgSol) : (f.WaterSols, f.WaterEndKg, f.WaterFallKgSol);
        if (at != null || fall <= 1e-9) return (at, at == null);
        double x = f.HorizonSols + endKg / fall;
        foreach (var sh in s.Earth?.Ships.Where(z => z.State != ShipState.Down && !z.CargoDown).OrderBy(z => z.LandSol) ?? Enumerable.Empty<ShipSnap>())
            if (sh.LandSol - f.StartSol is var land && land > f.HorizonSols && land <= x) x += sh.Cargo.Where(c => c.Resource == res).Sum(c => c.Kg) / fall;
        return (x <= data.Hints.StockLeadSols ? x : null, true);
    }

    /// <summary>At the depot now, or on a ship that gets there within hints.json save_ahead_sols.</summary>
    static bool InReach(ColonySnapshot s, GameData data, DepotSnap d) => d.Left > 0 || d.NextSol >= 0 && d.NextSol - s.Sol <= data.Hints.SaveAheadSols;

    /// <summary>A home being raised that is sure to stand: all it is made of is here. One that waits for Mars materials may wait for good, so its
    /// bunks are promised to nobody (12-22: a vault site with no polymer plant hid four people without bunks for 200 sols).</summary>
    static bool SureHome(BuildingSnap b, GameData data) => b.Work is { Down: false } w && data.Buildings.TryGetValue(b.Kind, out var d) && d.IsHome
        && w.Materials.All(x => x.IsKit || x.Piped || x.HaveKg + x.CarriedKg + x.SourceKg >= x.NeedKg - 1e-6);

    /// <summary>The first crew ship on its way or parked that will find too few bunks: what stands, is sure to stand, lies in kits, drops from the depot or
    /// lands with a ship no later than it. However far off: the money is due hints.json home_saving_sols before it lands (a depot drop and the
    /// building of it take their part of that), till then it only keeps what could wait from being spent. Null: everyone has a bunk.</summary>
    static Want? BunksWanted(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st)
    {
        if (s.Earth is not { } e) return null;
        var h = data.Hints;
        double Beds(string kind) => data.Buildings.TryGetValue(kind, out var d) ? d.Parts.Where(p => p.Serves == "sleep").Sum(p => p.Get("seats", 0)) : 0;
        double free = e.BunksFree + BunksFilling(s) + ClosedHomes(s).Sum(b => b.Beds);   // one closed up opens in hours
        foreach (var d in e.Drops) if (!d.Down && d.Item.StartsWith("kit:", StringComparison.Ordinal) && h.HomeKinds.Contains(d.Item[4..])) free += Beds(d.Item[4..]);
        foreach (var b in s.Buildings) if (SureHome(b, data)) free += Beds(b.Kind);
        foreach (var kind in h.HomeKinds) if (data.Buildings[kind].Cost.Local.Count == 0) free += KitsWaiting(s, data, st, kind) * Beds(kind);
        foreach (var ship in e.Ships.Where(x => x.State != ShipState.Down).OrderBy(x => x.LandSol))
        {
            if (!ship.CargoDown) foreach (var c in ship.Cargo) if (c.Item.StartsWith("kit:", StringComparison.Ordinal) && h.HomeKinds.Contains(c.Item[4..])) free += c.Count * Beds(c.Item[4..]);
            free -= ship.Seats;
            if (free >= 0) continue;
            var line = h.HomeKinds.Where(k => data.Buildings[k].Cost.Local.Count == 0).Select(k => e.Depot.FirstOrDefault(d => d.Item == "kit:" + k && d.Left > 0)).FirstOrDefault(d => d != null);
            return new Want("bunks", line, ship.LandSol - s.Sol <= h.HomeSavingSols ? s.Sol : ship.LandSol - h.BunksLeadSols) { Ship = ship, Short = (int)Math.Min(ship.Seats, -free) };
        }
        return null;
    }

    /// <summary>The leads HALE-9 builds (hints.json lead_builds) of those asked for, in order, that are open on the tech map (or wait only for their
    /// research), not placed, with no kit here or in the air, and whose kit lies at the depot or comes with a ship within save_ahead_sols; far: one that grows food (stock_kinds) also with a ship further off.</summary>
    static IEnumerable<DepotSnap> LeadsAtDepot(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, bool far = false)
    {
        if (s.Earth is not { } e || s.Tech is not { AllOpen: false } t) yield break;
        foreach (var k in data.Hints.LeadBuilds)
        {
            bool locked = t.Locks.TryGetValue(k, out var lk);
            if (locked && lk is not { NeedsResearch: true, Kit: true } || s.Buildings.Any(b => b.Kind == k && b.Work is not { Down: true }) || KitsWaiting(s, data, st, k) > 0) continue;
            string item = "kit:" + k;
            if (e.Drops.Any(x => !x.Down && x.Item == item) || NoMaker(s, data, st, data.Buildings[k]) != null) continue;
            if (e.Depot.FirstOrDefault(d => d.Item == item) is { } line
                && (InReach(s, data, line) || far && line.NextSol >= 0 && data.Hints.StockKinds.TryGetValue("food", out var grows) && grows.Contains(k))) yield return line;
        }
    }

    /// <summary>The first of those that is of the kind asked for, or null.</summary>
    static DepotSnap? LeadAtDepot(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, Func<string, bool> of) => LeadsAtDepot(s, data, st).FirstOrDefault(d => of(d.Item[4..]));

    static bool Makes(BuildingDef d, string res) => d.Parts.Any(p => p.Type == PartType.Converter && p.Out.Any(q => q.Resource == res));

    /// <summary>What a building is still short of though something here makes all of it: it can be laid out now, and the crew carry the rest over as it comes. The everyday
    /// word for the scarcest ("dirt"). Null: it lacks nothing, or something nobody here makes.</summary>
    public static string? ComesLater(ColonySnapshot s, GameData data, BuildingDef d)
    {
        if (d.Cost.Local.Count == 0) return null;
        var st = Stores(s);
        double Has(string res) => st.TryGetValue(res, out var x) ? x.Level : 0;
        var l = d.Cost.Local.Where(x => Has(x.Key) < x.Value).OrderBy(x => Has(x.Key) / x.Value).FirstOrDefault();
        if (l.Key == null || NoMaker(s, data, st, d) != null) return null;
        return s.Labels.TryGetValue(l.Key, out var w) && w.Plain.Length > 0 ? w.Plain : Why.Res(s.Labels, l.Key);
    }

    /// <summary>What building sites and upgrades leave of it in store: the spares the next repairs need (spine sites_leave_kg).</summary>
    static double SitesLeaveKg(GameData data, string res) => data.Spine.StoreTargets.TryGetValue(res, out var t) ? t.SitesLeaveKg : 0;

    /// <summary>A Mars material this building takes more of than there is, and that nothing standing or being raised here makes: its site would wait for good.
    /// Null: none, or the thing is on its way.</summary>
    static string? NoMaker(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, BuildingDef d) => d.Cost.Local
        .Where(l => (st.TryGetValue(l.Key, out var x) ? x.Level : 0) < l.Value && !s.Buildings.Any(b => b.Work is not { Down: true } && data.Buildings.TryGetValue(b.Kind, out var m) && Makes(m, l.Key)))
        .Select(l => l.Key).FirstOrDefault();
}
