using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>The Power card: what went wrong in one line, who makes and who wants how much side by side, and what helps, with buttons. The columns by
/// priority stand under it (Bands).</summary>
public sealed record PowerCard(string Line, Tone Tone, IReadOnlyList<DeckColumn> Sides, IReadOnlyList<Need> Helps, IReadOnlyList<DeckColumn> Bands, PowerSwitch Switch);

/// <summary>
/// What happened to the power, read off the last tick while somebody goes without, else off the forecast's next night (Forecaster). It decides nothing:
/// the numbers are the solver's, the words and lines are data/hints.json power_card_*. Rows of one kind are one row, so a big colony's card is as long
/// as a small one's.
/// </summary>
public static partial class Deck
{
    /// <summary>What everyone goes without now, for want of power (W).</summary>
    public static double PowerLackW(ColonySnapshot s) => s.PowerDraws.Sum(d => Math.Max(0, d.WantW - d.GotW));

    /// <summary>Is this moment the story (somebody goes without), or the night ahead?</summary>
    static bool ShortNow(ColonySnapshot s, GameData data) => PowerLackW(s) > data.Hints.PowerCardLeastW && (s.Cuts.Any(c => RealCut(s, c)) || !s.Cuts.Any(OfPower));

    /// <summary>Somebody really goes without: not a machine that is only starting up, or waits for its steel, while the battery is well over what is kept back from it.</summary>
    static bool RealCut(ColonySnapshot s, CutSnap c)
    {
        if (!OfPower(c)) return false;
        int band = Array.IndexOf(s.Bands, c.Band);
        return c.Band == "life_support" || c.Reason == CutWhy.StoreRate || c.Cause == CutWhy.StoreRate || band < 0 || band >= s.BandFloors.Length || s.BatteryFrac <= s.BandFloors[band] + 0.1;
    }

    public static PowerCard PowerNow(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var w = data.Hints.PowerCardWords;
        var all = f;
        f = AsSwitched(s, f);   // right after the switch was turned the long forecast is still the old place's
        bool now = ShortNow(s, data) || f?.Night == null;
        var night = now ? null : f!.Night!;
        var draws = night?.Draws ?? s.PowerDraws;
        double wants = night?.WantW ?? draws.Sum(d => d.WantW), makes = night?.MadeW ?? s.GenerationW;
        var (line, tone) = NightLine(s, f, data, now, wants, makes);
        var sides = new[]
        {
            new DeckColumn(Said(w["made"], ("when", now ? "NOW" : w["tonight"]), ("kw", Kw0(makes))), Makers(s, f, data, night)) { Key = "made" },
            new DeckColumn(Said(w["used"], ("when", now ? "NOW" : w["tonight"]), ("kw", Kw0(wants))), Users(s, data, draws, now)) { Key = "used" },
        };
        return new PowerCard(line, tone, sides, Helps(s, f, data, now), Power(s, f, data), Switch(s, all, data));
    }

    static string Kw0(double w) => (w / 1000).ToString("0.0", Inv);

    static (string, Tone) NightLine(ColonySnapshot s, ForecastSnapshot? f, GameData data, bool now, double wants, double makes)
    {
        var w = data.Hints.PowerCardWords;
        (string, string) W = ("wants", Kw0(wants)), M = ("makes", Kw0(makes));
        string Pct(double x) => (x * 100).ToString("0", Inv);
        if (now && ShortNow(s, data))
        {
            string head = Said(w["now_short"], W, M) + " ";
            var dark = s.Cuts.Where(c => RealCut(s, c)).Select(c => c.Band).Distinct(StringComparer.Ordinal).ToList();
            if (dark.Contains("life_support")) return (head + w["now_dry"], Tone.Critical);
            // the band that matters most tells the time: the plants may have waited since noon
            string? top = dark.OrderBy(b => Array.IndexOf(s.Bands, b)).FirstOrDefault();
            var tone = top != null ? BandTone(top) : Tone.Notice;
            return top != null && s.PowerCutSince.TryGetValue(top, out double since) && !double.IsInfinity(since)
                ? (head + Said(w["now_until"], ("until", SolClock(s, since)), ("pct", Pct(s.BatteryFrac)), ("bands", OfPriority(s, dark))), tone)
                : s.Cuts.Any(c => OfPower(c) && c.Band == top && (c.Reason == CutWhy.StoreRate || c.Cause == CutWhy.StoreRate))
                ? (head + $"The battery has more, but can't give it any faster, so {OfPriority(s, dark)} waits.", tone)
                : (head + Said(w["now_floor"], ("pct", Pct(s.BatteryFrac)), ("bands", OfPriority(s, dark))), tone);
        }
        if (now) return (Said(w["now"], W, M), Tone.Calm);
        var night = f!.Night!;
        var hits = f.FloorHits.Where(x => x.Sols >= night.FromSols && x.Sols <= night.ToSols && x.Cut.Count > 0).OrderBy(x => x.Sols).ToList();
        if (hits.Count > 0)
            return (Said(w["tonight_until"], W, M, ("until", ClockAt(s, f, hits[0].Sols)), ("bands", OfPriority(s, hits.Select(x => x.Band)))), hits.Select(x => BandTone(x.Band)).Max());
        return makes >= wants ? (Said(w["tonight_spare"], W, M), Tone.Good) : (Said(w["tonight_holds"], W, M, ("pct", Pct(night.EndFrac))), Tone.Calm);
    }

    /// <summary>A battery: what goes in or out of it now, and does the charge last the night (the Power tab's own answer, its sentence in the hover).</summary>
    static IEnumerable<DeckRow> BankRows(ColonySnapshot s, ForecastSnapshot? f, GameData data, BuildingSnap bank)
    {
        var w = data.Hints.PowerCardWords;
        if (s.BatteryCapacityJ <= 0) yield break;
        // power runs into it as a use and out of it as a source: the flow of the building is the other way round from the store's
        double inW = -bank.Flows.Where(x => x.Resource == "power").Sum(x => x.PerS), least = data.Hints.PowerCardLeastW;
        yield return Math.Abs(inW) < least ? new DeckRow(w[s.BatteryFrac > 0.99 ? "bank_full" : "bank_still"], "") : new DeckRow(w[inW > 0 ? "bank_in" : "bank_out"], Kw1(Math.Abs(inW)), inW > 0 ? Tone.Good : Tone.Calm, w["bank_tip"]);
        if (f?.Night is not { } night) { yield return new DeckRow(w["bank_night"], w["bank_wait"]); yield break; }
        var hit = f.FloorHits.Where(x => x.Sols >= night.FromSols && x.Sols <= night.ToSols && x.Cut.Count > 0).OrderBy(x => x.Sols).FirstOrDefault();
        var (line, tone) = NightLine(s, f, data, false, night.WantW, night.MadeW);
        yield return hit != null ? new DeckRow(w["bank_night"], Said(w["bank_no"], ("until", ClockAt(s, f, hit.Sols))), tone, line)
            : new DeckRow(w["bank_night"], Said(w[night.EndFrac < data.Hints.PowerCardJustFrac ? "bank_just" : "bank_yes"], ("pct", (night.EndFrac * 100).ToString("0", Inv))), night.EndFrac < data.Hints.PowerCardJustFrac ? Tone.Notice : Tone.Good, line);
    }

    /// <summary>The kinds that went up within the last sol (the log's own entries), by name.</summary>
    static HashSet<string> NewKinds(ColonySnapshot s) => s.Log.Where(l => l.Kind == LogKind.Built && s.Sol - l.Sol <= 1).Select(l => l.What).ToHashSet(StringComparer.Ordinal);

    /// <summary>Who makes it, biggest first, a kind on one line; then the battery.</summary>
    static List<DeckRow> Makers(ColonySnapshot s, ForecastSnapshot? f, GameData data, NightSnap? night)
    {
        var w = data.Hints.PowerCardWords;
        var fresh = NewKinds(s);
        IEnumerable<(string Id, double W)> made = night?.Makers ?? s.Buildings.Where(b => b.Work == null && !b.OwnGrid && data.Buildings.TryGetValue(b.Kind, out var d) && d.Parts.Any(p => p.Type == PartType.Generator))
            .Select(b => (b.Id, b.Flows.Where(x => x.Resource == "power" && x.Part == "Generator").Sum(x => x.PerS)));
        var groups = Grouped(s, data, made.Select(m => (m.Id, false, m.W, m.W)));
        var rows = groups.OrderByDescending(g => g.Want).ThenByDescending(g => g.N).Take(data.Hints.PowerCardRows)
            .Select(g => new DeckRow(New(g, fresh, w) + g.Name, g.Want > 1 ? Kw0(g.Want) : w["sun"], Tone.Calm, NewTip(g, fresh, w), g.Pick)).ToList();
        if (s.BatteryCapacityJ > 0)
            rows.Add(new DeckRow(w["floor"], string.Format(Inv, "{0:0} of {1:0} kWh", s.BatteryFrac * s.BatteryCapacityJ / 3.6e6, s.BatteryCapacityJ / 3.6e6), s.BatteryFrac <= s.BandFloors[HomesAt(s)] + 1e-3 ? Tone.Warning : Tone.Calm,
                "Everything stored, in every building with a battery") { Bar = s.BatteryFrac, Meter = Meter.Level });
        return rows;
    }

    /// <summary>Who wants it, biggest first, a kind on one line and its heating on another; one that goes without says what it asked for.</summary>
    static List<DeckRow> Users(ColonySnapshot s, GameData data, IReadOnlyList<PowerDrawSnap> draws, bool now)
    {
        var w = data.Hints.PowerCardWords;
        var fresh = NewKinds(s);
        var groups = Grouped(s, data, draws.Select(d => (d.BuildingId, d.Heating, d.WantW, d.GotW))).OrderByDescending(g => g.Want).ToList();
        double most = groups.Count > 0 ? Math.Max(1, groups[0].Want) : 1, least = data.Hints.PowerCardLeastW;
        int show = groups.Count <= data.Hints.PowerCardRows + 1 ? groups.Count : data.Hints.PowerCardRows;
        var rows = groups.Take(show).Select(g => Row(New(g, fresh, w) + (g.Heating ? Said(w["heating"], ("name", g.Name)) : g.Name), g.Want, g.Got, NewTip(g, fresh, w), g.Pick)).ToList();
        if (groups.Count > show) rows.Add(Row(Said(w["small"], ("n", (groups.Count - show).ToString(Inv))), groups.Skip(show).Sum(g => g.Want), groups.Skip(show).Sum(g => g.Got),
            string.Join("\n", groups.Skip(show).Select(g => $"{(g.Heating ? Said(w["heating"], ("name", g.Name)) : g.Name)}: {Kw1(g.Want)}")), null));
        return rows;

        DeckRow Row(string name, double want, double got, string tip, string? pick)
        {
            bool cut = now && want - got > least;
            return new DeckRow(name, cut ? Said(w["got"], ("got", Kw0(got)), ("want", Kw0(want))) : Kw0(want), cut ? Tone.Warning : Tone.Calm, tip, pick) { Bar = Math.Min(1, want / most) };
        }
    }

    readonly record struct PowerGroup(string Name, string KindName, bool Heating, int N, double Want, double Got, string Pick);

    /// <summary>The same kind on one line, its heaters apart.</summary>
    static List<PowerGroup> Grouped(ColonySnapshot s, GameData data, IEnumerable<(string Id, bool Heating, double Want, double Got)> of)
    {
        var byId = new Dictionary<string, BuildingSnap>(s.Buildings.Count, StringComparer.Ordinal);
        foreach (var b in s.Buildings) byId[b.Id] = b;
        var sums = new Dictionary<(string, bool), PowerGroup>();
        foreach (var (id, heating, want, got) in of)
        {
            if (!byId.TryGetValue(id, out var b)) continue;   // stands only in the forecast
            string kind = data.Buildings.TryGetValue(b.Kind, out var d) ? d.Name : b.Name;
            var g = sums.GetValueOrDefault((b.Kind, heating), new PowerGroup(b.Name, kind, heating, 0, 0, 0, b.Id));
            sums[(b.Kind, heating)] = g with { N = g.N + 1, Want = g.Want + want, Got = g.Got + got };
        }
        return sums.Values.Select(g => g.N > 1 ? g with { Name = Said(data.Hints.PowerCardWords["many"], ("name", g.KindName), ("n", g.N.ToString(Inv))) } : g).ToList();
    }

    static string New(PowerGroup g, HashSet<string> fresh, IReadOnlyDictionary<string, string> w) => fresh.Contains(g.KindName) ? w["new"] : "";
    static string NewTip(PowerGroup g, HashSet<string> fresh, IReadOnlyDictionary<string, string> w) => fresh.Contains(g.KindName) ? w["new_tip"] : "";

    // ---- what helps -----------------------------------------------------------------------------------------------

    /// <summary>What to do about it, nearest first: what is half built or lies on the pad, then what can go without, then what Earth sells. Empty while the
    /// nights hold.</summary>
    static List<Need> Helps(ColonySnapshot s, ForecastSnapshot? f, GameData data, bool now)
    {
        var rows = new List<Need>();
        bool runsShort = ShortNow(s, data) || f?.Night is { } n && f.FloorHits.Any(x => x.Sols <= n.ToSols && x.Cut.Count > 0) || NightsShort(f, data);
        if (!runsShort) return rows;
        var (h, w, st) = (data.Hints, data.Hints.PowerCardWords, Stores(s));
        Need Row(string title, string detail, string? verb, string? press, string? building = null) => new(title, detail, Tone.Notice, "power", building) { Verb = verb, Press = press };

        foreach (var kind in h.PowerKinds)
        {
            if (s.Buildings.Where(b => b.Kind == kind && b.Work is { Down: false }).MaxBy(b => b.Work!.Done) is { } site)
                rows.Add(Row(Said(w["site"], ("kind", KindWord(data, kind))), Said(w["site_do"], ("pct", Math.Floor(site.Work!.Done * 100).ToString("0", Inv))), "Show it", "pick:" + site.Id));
            else if (CanRaise(s, data, st, kind))
                rows.Add(Row(Said(w["here"], ("kind", KindWord(data, kind))), w["here_do"], "Place " + KindWord(data, kind), "place:" + kind));
        }

        if (CloseHome(s, f, data) is { } close) rows.Add(close);

        // the biggest thing nobody dies without, and the biggest that goes dark no sooner than the homes: what they want through the night
        var draws = (f?.Night?.Draws ?? s.PowerDraws).Where(d => !d.Heating && d.WantW > h.PowerCardLeastW * 4).ToDictionary(d => d.BuildingId, d => d.WantW, StringComparer.Ordinal);
        BuildingSnap? Biggest(params string[] bands) => s.Buildings.Where(b => b.Work == null && !b.Off && b.Beds == 0 && b.Switchable && bands.Contains(b.BumpedBand ?? b.Band) && draws.ContainsKey(b.Id)).MaxBy(b => draws[b.Id]);
        // the battery's steps put the plants to rest by themselves: a switch helps only when the dark gets as far as the homes
        bool deep = s.Cuts.Where(OfPower).Any(c => BandTone(c.Band) >= Tone.Warning) || f?.Night is { } dark && f.FloorHits.Any(x => x.Sols <= dark.ToSols && x.Cut.Count > 0 && BandTone(x.Band) >= Tone.Warning) || NightsShort(f, data);
        if (deep && Biggest("industry", "research") is { } off)
            rows.Add(Row(Said(w["off"], ("kind", Low(off.Name)), ("kw", Kw0(draws[off.Id]))), w["off_do"], "Switch it off", "switch:" + off.Id));
        if (deep && Biggest("homes", "food") is { } down && down.CanBumpDown(s))
            rows.Add(Row(Said(w["down"], ("kind", Low(down.Name)), ("kw", Kw0(draws[down.Id]))), w["down_do"], "Move it down", "bump:" + down.Id));

        var kinds = h.PowerKinds.Concat(data.Buildings.Values.Where(d => d.MakesPower && d.Buildable && !d.OwnGrid && !d.Pressurised && !h.PowerKinds.Contains(d.Id)).OrderByDescending(d => d.Cost.KitKg).Select(d => d.Id))
            .Where(k => !CanRaise(s, data, st, k)).ToList();
        if (KindOffer(s, data, st, kinds) is { } earth) rows.Add(Row(w["earth"], Cap(earth.Words), earth.Verb, earth.Press));
        return rows;
    }

    static bool CanBumpDown(this BuildingSnap b, ColonySnapshot s) => Array.IndexOf(s.Bands, b.BumpedBand ?? b.Band) is >= 0 and var i && i < s.Bands.Length - 1;

    // ---- a home nobody needs ----------------------------------------------------------------------------------------

    /// <summary>Homes the player closed up: their bunks are hours away, not gone.</summary>
    static IEnumerable<BuildingSnap> ClosedHomes(ColonySnapshot s)
        => s.Buildings.Where(b => b.Work == null && !b.Off && b.Beds > 0 && b.Room is { Stage: RoomStage.Leaving or RoomStage.Pumping or RoomStage.Closed, Then: ComingApart.No });

    /// <summary>Bunks on their way: homes filling for the first time and closed ones being opened again.</summary>
    static int BunksComing(ColonySnapshot s) => BunksFilling(s) + s.Buildings.Where(b => b.Room is { Stage: RoomStage.Opening, New: false }).Sum(b => b.Beds);

    /// <summary>Is a home here, closed up or filling with air, that beds this ship's crew and those landing before it? Then no new home is asked for.</summary>
    static bool ShutHomeBeds(ColonySnapshot s, ShipSnap ship)
    {
        int shut = ClosedHomes(s).Sum(b => b.Beds) + BunksComing(s);
        return shut > 0 && s.Earth is { } e && e.BunksFree + shut >= e.Ships.Where(x => x.State != ShipState.Down && x.LandSol <= ship.LandSol).Sum(x => x.Seats);
    }

    /// <summary>The home nobody needs now (SpareHome), what closing it up saves, and the ship it has to be open again for. Null: none.</summary>
    static Need? CloseHome(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        if (SpareHome(s, data) is not { } home) return null;
        var w = data.Hints.PowerCardWords;
        string kind = Low(home.Name);
        double saves = (f?.Night?.Draws ?? s.PowerDraws).Where(d => d.BuildingId == home.Id).Sum(d => d.WantW);
        if (saves < 1) saves = s.HomeNightW.GetValueOrDefault(home.Kind);
        var ship = s.Earth!.Ships.Where(x => x.State == ShipState.Flying && x.Seats > 0).OrderBy(x => x.LandSol).FirstOrDefault();
        string until = ship != null && s.Earth.BunksFree - home.Beds < ship.Seats ? ". " + Said(w["home_ship"], ("sol", ship.LandSol.ToString("0", Inv))) : "";
        bool room = RoomLever(home) is { Can: true };
        return new Need(Said(w[home.BedsTaken == 0 ? "home" : "home_few"], ("kind", kind)), Said(w["home_do"], ("kw", Kw0(saves))) + until, Tone.Notice, "power", null)
            { Verb = (room ? "Close up the " : "Shut down the ") + kind, Press = (room ? "room:" : "switch:") + home.Id };
    }

    /// <summary>A crew ship is hours from needing the bunks of a home that is closed up: open it now. Null: not yet, or bunks enough.</summary>
    static Need? OpenHome(ColonySnapshot s, GameData data)
    {
        if (s.Earth is not { } e || ClosedHomes(s).MaxBy(b => b.Beds) is not { } home) return null;
        var ship = e.Ships.Where(x => x.Seats > 0 && (x.State == ShipState.Parked || x.State == ShipState.Flying && x.LandSol - s.Sol <= data.Hints.OpenHomeSols)).OrderBy(x => x.LandSol).FirstOrDefault();
        if (ship == null || e.BunksFree + BunksComing(s) >= ship.Seats) return null;
        var w = data.Hints.PowerCardWords; string kind = Low(home.Name);
        return new Need(Said(w["open"], ("ship", ship.Label.ToLowerInvariant()), ("seats", ship.Seats.ToString(Inv)), ("sol", ship.LandSol.ToString("0", Inv)), ("kind", kind)), w["open_do"], Tone.Warning, "crew", null)
            { Verb = "Open up the " + kind, Press = "room:" + home.Id, Of = "bunks" };
    }

    // ---- while placing ------------------------------------------------------------------------------------------------

    /// <summary>One line while a building is in the hand: the night cannot carry it, with everything already on its way counted (its sites' draw, their
    /// turbines and batteries). "" when it can, or before the forecast knows the night.</summary>
    public static string NightWords(ColonySnapshot s, ForecastSnapshot? f, GameData data, string kind)
    {
        if (f?.Night is not { } night || !data.Buildings.TryGetValue(kind, out var def) || def.IsPowerSource || def.OwnGrid) return "";
        var w = data.Hints.PowerCardWords;
        double wants = NightDrawW(s, data, night, kind);
        if (wants < data.Hints.PowerCardLeastW * 2) return "";
        double lack = night.WantW - night.MadeW + wants, capJ = s.BatteryCapacityJ, keep = s.BandFloors[HomesAt(s)];
        foreach (var b in s.Buildings)
        {
            if (b.Work is not { Down: false } || b.OwnGrid || !data.Buildings.TryGetValue(b.Kind, out var on)) continue;
            lack += NightDrawW(s, data, night, b.Kind) - s.NightMadeW.GetValueOrDefault(b.Kind);
            capJ += on.Parts.Where(p => p.Type == PartType.Store && p.Resource == "power").Sum(p => p.Get("capacity_kwh", 0)) * 3.6e6;
        }
        double haveJ = Math.Max(0, night.DuskFrac - keep) * capJ, nightS = s.NightH / 24 * s.SolS;
        if (lack <= 0 || lack * nightS <= haveJ) return "";
        if (haveJ <= 0 || (lack - wants) * nightS > haveJ) return Said(w["place_dry"], ("kw", Kw0(wants)));
        return Said(w["place_short"], ("kw", Kw0(lack)), ("hours", (haveJ / lack / 3600).ToString("0", Inv)));
    }

    /// <summary>What one more of a kind wants through a night (W): as one that stands does, else its walls' heat and the machines that run by themselves.
    /// The air and water machines are left out: they work by how many people there are, not by how many machines.</summary>
    static double NightDrawW(ColonySnapshot s, GameData data, NightSnap night, string kind)
    {
        var ids = s.Buildings.Where(b => b.Kind == kind && b.Work == null && !b.Off && b.Room is null or { Stage: RoomStage.InUse }).Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        if (ids.Count > 0) return night.Draws.Where(d => ids.Contains(d.BuildingId)).Sum(d => d.WantW) / ids.Count;
        var def = data.Buildings[kind];
        bool crewed = def.Parts.Any(p => p.Type == PartType.WorkSeat && p.Serves == "operate");
        double machines = crewed ? 0 : def.Parts.Where(p => p.Type == PartType.Converter && p.Law != "in_use" && !p.In.Concat(p.Out).Any(x => x.Resource is "o2" or "co2" or Dirty)).Sum(p => p.In.Where(x => x.Resource == "power").Sum(x => x.PerSecond));
        return s.NightWallW.GetValueOrDefault(kind) + machines;
    }
}
