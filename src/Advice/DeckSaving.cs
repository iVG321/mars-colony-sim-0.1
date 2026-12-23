using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// What Mission Support is for: one list of what the colony has to buy, in the order of data/hints.json save_order, each line with its price and
/// the sol it has to be paid by. Every hint that could wait asks this list before it offers to spend (MayBuy): a thing further down
/// the order is bought only with what the things above it leave over. A new need is a line in Wants and a word in save_order, never a rule of its
/// own. What cannot wait asks nobody: a storm on its way, a repair without spares, a hole without a patch kit.
/// </summary>
public static partial class Deck
{
    /// <summary>One thing to buy: what for (a word of save_order), the depot line (null: Earth sells nothing that answers it), and the sol its
    /// price has to be there (now, or later for one the known income still helps to pay).</summary>
    sealed record Want(string For, DepotSnap? Line, double BySol)
    {
        /// <summary>For bunks: the crew ship that finds too few, and how many of its people have none.</summary>
        public ShipSnap? Ship { get; init; }
        public int Short { get; init; }
    }

    /// <summary>The account against the list.</summary>
    sealed class Purse(ColonySnapshot s, GameData data, IReadOnlyList<Want> wants)
    {
        public IReadOnlyList<Want> Wants => wants;

        /// <summary>The first thing the money is not there for yet.</summary>
        public Want? Unpaid => wants.FirstOrDefault(w => w.BySol <= s.Sol && w.Line is { } l && l.Price > s.Earth!.MsHeld);

        /// <summary>May this much go to that purpose now? Yes when all that stands above it in save_order can still be paid by its sol, out of what is
        /// left and what Earth pays for certain till then (the goals for staying alive and for the crew on their way). Comfort and the glacier's well leave hints.json comfort_keep_ms on top.</summary>
        public bool MayBuy(string purpose, double price)
        {
            if (s.Earth is not { } e) return false;
            int rank = data.Hints.SaveRank(purpose);
            var above = wants.Where(w => w.Line != null && data.Hints.SaveRank(w.For) < rank).ToList();
            double left = e.MsHeld - price - (purpose is "comfort" or "glacier" ? data.Hints.ComfortKeepMs : 0);
            return left > -1e-9 && above.All(w => left + SureIncome(s, data, w.BySol) - above.Where(x => x.BySol <= w.BySol).Sum(x => x.Line!.Price) > -1e-9);
        }
    }

    /// <summary>What Earth will pay by that sol if nobody dies: the open goals that only ask for that, or for the crew who are on their way.</summary>
    static double SureIncome(ColonySnapshot s, GameData data, double bySol)
    {
        if (bySol <= s.Sol) return 0;
        int crew = s.Crew.Alive + s.Earth!.Ships.Where(x => x.State != ShipState.Down && x.LandSol <= bySol).Sum(x => x.Seats);
        return data.Earth.Goals.Where(d => (d.AliveAtSol > s.Sol && d.AliveAtSol <= bySol || d.CrewAtLeast > 0 && d.CrewAtLeast <= crew)
            && s.Earth.Goals.Any(g => g.Id == d.Id && g.State == GoalState.Open)).Sum(d => d.Pays);
    }

    /// <summary>The list now. A depot line stands on it once, under the first purpose that asks for it.</summary>
    static Purse SavingFor(ColonySnapshot s, ForecastSnapshot? f, GameData data, Dictionary<string, StoreSnap> st, IEnumerable<Want?> machines, bool shortNights)
    {
        var list = new List<Want?>(machines);
        // the power source that ends short nights: a home would only sink them deeper
        if (shortNights && LeadAtDepot(s, data, st, k => data.Buildings[k].IsPowerSource) is { } power) list.Add(new Want("power", power, s.Sol));
        foreach (var (res, _) in data.Hints.StockKinds) list.Add(StockWant(s, f, data, st, res));
        list.Add(BunksWanted(s, data, st));
        foreach (var line in LeadsAtDepot(s, data, st, far: true)) list.Add(new Want("leads", line, InReach(s, data, line) ? s.Sol : line.NextSol));
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return new Purse(s, data, list.Where(w => w != null).Select(w => w!).OrderBy(w => data.Hints.SaveRank(w.For)).Where(w => w.Line == null || seen.Add(w.Line.Item)).ToList());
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
        double free = e.BunksFree + BunksFilling(s);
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

    /// <summary>A Mars material this building takes more of than there is, and that nothing standing or being raised here makes: its site would wait for good.
    /// Null: none, or the thing is on its way.</summary>
    static string? NoMaker(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, BuildingDef d) => d.Cost.Local
        .Where(l => (st.TryGetValue(l.Key, out var x) ? x.Level : 0) < l.Value && !s.Buildings.Any(b => b.Work is not { Down: true } && data.Buildings.TryGetValue(b.Kind, out var m) && Makes(m, l.Key)))
        .Select(l => l.Key).FirstOrDefault();
}
