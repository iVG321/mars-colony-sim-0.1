namespace MarsColony.Economy;

/// <summary>
/// What a colony of one size needs to stand still for a sol: how many of each building, at what duty, and every flow through them. Solved from
/// the flows alone (no map, no clock, nobody walking): the crew's needs, then the machines that meet them, then what those machines need, round
/// after round until nothing moves. Existing capacity runs first (cheapest running cost), then the cheapest new building or Earth, whichever costs
/// less all in. Given buildings (the start) and free kits (the start pad) are used before anything is bought.
/// </summary>
public sealed class Bom
{
    public sealed record Line(string Kind, int Count, int Given, int FreeKits, double Duty, string For);
    public sealed record Issue(string Level, string Text, string? Kind, string? Res);

    readonly Catalog c; readonly Prices p;
    public int Crew { get; }
    /// <summary>Cheapest: Earth or Mars, whichever costs less all in. MarsFirst: Earth only for what nothing here makes.</summary>
    public bool MarsFirst { get; }
    /// <summary>AsLanded: only what stands at the start, nothing built or bought beyond Earth's stores, the outside air of the landing season (the runner check).</summary>
    public bool AsLanded { get; }
    readonly Dictionary<Conv, double> floor = new();          // duty a converter keeps for a by-product someone else is starved of (slag for bricks)
    readonly Dictionary<string, double> byNeed = new(StringComparer.Ordinal);
    public Dictionary<string, int> Count { get; } = new(StringComparer.Ordinal);
    readonly Dictionary<Conv, double> duty = new();
    readonly Dictionary<string, string> why = new(StringComparer.Ordinal);
    public Dictionary<string, double> Import { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> Short { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> Used { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> Made { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> Vented { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> Piles { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> PowerByFamily { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> CrewHours { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> HeaterKw { get; } = new(StringComparer.Ordinal);
    public List<(string Source, string Kind, double KgSol, double FullKgSol)> O2 { get; } = new();
    public List<Issue> Issues { get; } = new();
    public double LoadKw, FirmKw, BatteryNeedKwh, BatteryHaveKwh, CrewAvailH, LockCycles, LocksNeeded, LockCapacity, EarthKgWindow, EarthMsWindow, KitKgNew, KitMsNew, GroundM2, SparesKgSol;

    public double Duty(Conv cv) => duty.GetValueOrDefault(cv);
    int N(string k) => Count.GetValueOrDefault(k);

    public Bom(Catalog c, Prices p, int crew, bool marsFirst, bool asLanded = false)
    {
        this.c = c; this.p = p; Crew = crew; MarsFirst = marsFirst; AsLanded = asLanded;
        foreach (var u in c.Units.Values) if (u.Given > 0) { Count[u.Kind] = u.Given; why[u.Kind] = "at the start"; }
        Settle();
        for (int pass = 0; pass < 6 && Trim(); pass++) Settle();
        Tally();
    }

    void Settle()
    {
        for (int round = 0; round < 400; round++)
        {
            var before = Count.ToDictionary(x => x.Key, x => x.Value);
            var dutyBefore = duty.ToDictionary(x => x.Key, x => x.Value);
            Step();
            if (round > 20 && before.Count == Count.Count && before.All(x => Count.GetValueOrDefault(x.Key) == x.Value)
                && duty.All(x => Math.Abs(x.Value - dutyBefore.GetValueOrDefault(x.Key)) < 1e-10)) break;
        }
    }

    /// <summary>The early rounds buy for flows that settle lower: send back what was bought and stands idle, beyond the start's own.</summary>
    bool Trim()
    {
        bool any = false;
        foreach (var u in c.Units.Values)
        {
            int k = N(u.Kind);
            if (k <= u.Given || u.Bunks > 0 || u.Airlock || u.StorageKwh > 0 || u.FirmKw > 0 || !u.Convs.Any(cv => cv.Role is "make" or "drain")) continue;
            double most = u.Convs.Where(cv => cv.Role is "make" or "drain").Max(cv => Duty(cv) / cv.MaxDuty);
            int keep = Math.Max(u.Given, (int)Math.Ceiling(k * most - 1e-6));
            if (most * k < 1e-4) keep = u.Given;
            if (keep < k) { Count[u.Kind] = keep; any = true; }
        }
        return any;
    }

    IEnumerable<(Unit U, Conv C)> All() => c.Units.Values.SelectMany(u => u.Convs.Select(cv => (u, cv)));

    /// <summary>Every flow a sol with what stands now. skip: converters left out (the ones being set).</summary>
    (Dictionary<string, double> Made, Dictionary<string, double> Used) Flows(Func<Conv, bool>? skip = null)
    {
        var made = new Dictionary<string, double>(StringComparer.Ordinal); var used = new Dictionary<string, double>(StringComparer.Ordinal);
        void M(string r, double v) => made[r] = made.GetValueOrDefault(r) + v;
        void U(string r, double v) => used[r] = used.GetValueOrDefault(r) + v;
        var b = c.Body; double n = Crew, s = c.SolS;
        U("o2", b.O2 * s * n); U("water_clean", b.Water * s * n); U("food", b.Food * s * n);
        M("co2", b.Co2 * s * n); M("water_dirty", b.DirtyWater * s * n); M("waste", b.Solids * s * n);
        foreach (var u in c.Units.Values)
        {
            int k = N(u.Kind); if (k == 0) continue;
            if (u.Room) { U("o2", k * u.VolumeM3 * u.LeakPerSol * c.CabinO2Kg); U("n2", k * u.VolumeM3 * u.LeakPerSol * c.CabinN2Kg); }
            foreach (var cv in u.Convs)
            {
                if (skip != null && skip(cv)) continue;
                double d = Duty(cv) * k;
                foreach (var (r, v) in cv.In) if (r != "power") U(r, v * d);
                foreach (var (r, v) in cv.Out) M(r, v * d);
            }
            double sp = Prices.SparesPerSol(c, u, Duty, GenShare(u)) * k;
            U("spares", sp); M("scrap", sp);                     // a repair's worn parts go to the scrap bin
            int bought = Math.Max(0, k - u.Given);
            foreach (var (r, kg) in u.Def.Cost.Local) U(r, kg * bought / c.HorizonSols);   // Mars materials to build it, spread over the horizon
        }
        // each finished lock cycle lets out the vestibule's gas at the pump-down pressure
        var lk = c.Units.Values.FirstOrDefault(u => u.Airlock);
        if (lk != null && LockCycles > 0)
        {
            var sp = lk.Def.Special!;
            double share = sp.Need("vestibule_m3") * Math.Min(1, sp.Need("pump_down_kpa") / c.CabinKpa);
            U("o2", LockCycles * share * c.CabinO2Kg); U("n2", LockCycles * share * c.CabinN2Kg);
        }
        foreach (var (r, v) in Import) M(r, v);
        return (made, used);
    }

    double GenShare(Unit u) => u.GenPeakKw > 0 ? u.GenAvgKwh / (u.GenPeakKw * c.HoursPerSol) : 0;

    /// <summary>Running cost of one more unit of output from a converter that already stands (its kit is paid).</summary>
    double Running(Unit u, Conv cv, string res) => p.Rows.FirstOrDefault(r => r.Kind == u.Kind && r.Conv == cv.Name && r.Res == res) is { } row ? row.Price - row.Earth : 0;
    double AllIn(Unit u, Conv cv, string res) => p.Rows.FirstOrDefault(r => r.Kind == u.Kind && r.Conv == cv.Name && r.Res == res) is { } row
        ? (FreeKit(u) ? row.Price - row.Earth : row.Price) : double.PositiveInfinity;
    bool FreeKit(Unit u) => N(u.Kind) < u.Given + u.GivenKits;

    /// <summary>Few enough seats that this crew can fill them: four people can't run a hall for six.</summary>
    bool Staffed(Unit u) => u.OperateSeats <= Crew;
    /// <summary>What covering this need with a kind costs a sol: whole buildings, however idle, and the running of what is needed. A price per kg
    /// alone picks the biggest plant there is for the smallest colony.</summary>
    double Bill(Unit u, double need, double each, double running) =>
        need * running + (FreeKit(u) ? 0 : Math.Ceiling(need / each - 1e-9) * p.Capex(u) / c.HorizonSols);

    void Add(Unit u, int more, string forWhat)
    {
        if (AsLanded) return;
        // a free kit is priced free: only the free ones go at that price, the next round prices the rest
        if (FreeKit(u)) more = Math.Min(more, u.Given + u.GivenKits - N(u.Kind));
        Count[u.Kind] = N(u.Kind) + more;
        if (!why.TryGetValue(u.Kind, out var was)) why[u.Kind] = forWhat;
        else if (!was.Contains(forWhat, StringComparison.Ordinal)) why[u.Kind] = was == "at the start" ? was + ", more for " + forWhat : was + "; " + forWhat;
    }

    void Step()
    {
        // always-on loads (cabin systems, lock electronics): all or nothing, and on
        foreach (var (_, cv) in All()) if (cv.Role == "load") duty[cv] = 1;
        // homes first: a bunk for everyone
        int bunks = c.Units.Values.Sum(u => u.Bunks * N(u.Kind));
        if (bunks < Crew)
        {
            var home = c.Units.Values.Where(u => u.Bunks > 0 && (u.Orderable || FreeKit(u))).OrderBy(u => Bill(u, Crew - bunks, u.Bunks, p.Rows.First(r => r.Kind == u.Kind && r.Res == "bunks").Power)).FirstOrDefault();
            if (home != null) Add(home, (int)Math.Ceiling((Crew - bunks) / (double)home.Bunks), "bunks");
            else Short["bunks"] = Crew - bunks;
        }

        // what must be taken away (cabin CO2, dirty water): the drains run until it is gone
        foreach (string r in c.DrainTargets)
        {
            bool Drains(Conv cv) => cv.In.ContainsKey(r) && (cv.Role == "drain" || cv.In.Keys.Count(k => k != "power") == 1);
            var (made, used) = Flows(Drains);
            double excess = made.GetValueOrDefault(r) - used.GetValueOrDefault(r);
            (excess, _) = Fill(r, excess, All().Where(x => Drains(x.C)).ToList(), x => x.C.In[r], x => Running(x.U, x.C, x.C.Role == "drain" ? "removed:" + r : x.C.Main!));
            if (excess > 1e-9)
            {
                // more drains: the cheapest kind that has one (crew quarters carry a CO2 scrubber rack)
                var more = All().Where(x => Drains(x.C) && Staffed(x.U) && (x.U.Orderable || FreeKit(x.U))).OrderBy(x => Bill(x.U, excess, x.C.In[r] * x.C.MaxDuty, Running(x.U, x.C, x.C.Role == "drain" ? "removed:" + r : x.C.Main!))).FirstOrDefault();
                if (more.U != null) { Add(more.U, Math.Max(1, (int)Math.Ceiling(excess / (more.C.In[r] * more.C.MaxDuty) - 1e-9)), "taking away " + Word(r)); continue; }
            }
            Short.Remove("drain:" + r);
            if (excess > 1e-9) Short["drain:" + r] = excess;
        }

        // everything a converter makes as its main output, and what only Earth sells. Earth's cargo is shared: what costs most to make here flies first
        byNeed.Clear();
        var mains = All().Where(x => x.C.Role == "make").Select(x => x.C.Main!).Distinct().Where(r => !c.DrainTargets.Contains(r)).ToList();
        double cargo = c.CargoPerWindowKg / c.WindowSols;
        double Ratio(string r) => c.EarthSells.TryGetValue(r, out var e)
            ? All().Where(x => x.C.Role == "make" && x.C.Main == r && x.U.Orderable).Select(x => AllIn(x.U, x.C, r)).DefaultIfEmpty(double.PositiveInfinity).Min() / e.MsPerKg : 0;
        foreach (var r in mains.Concat(c.EarthSells.Keys.Where(k => !mains.Contains(k))).OrderByDescending(Ratio).ThenBy(r => r, StringComparer.Ordinal))
        {
            bool Makes(Conv cv) => cv.Role == "make" && cv.Main == r && !cv.In.ContainsKey(r);
            Import.Remove(r);
            var (made, used) = Flows(Makes);
            double need = used.GetValueOrDefault(r) - made.GetValueOrDefault(r);
            var makers = All().Where(x => Makes(x.C)).ToList();
            (need, var avail) = Fill(r, need, makers, x => x.C.Out[r], x => Running(x.U, x.C, r));
            Short.Remove(r);
            if (need <= 1e-7) continue;
            // more: Earth (while its ships have room), or the cheapest new building that can run
            double earth = c.EarthSells.TryGetValue(r, out var e) ? e.MsPerKg : double.PositiveInfinity;
            var fresh = makers.Where(x => (x.U.Orderable || FreeKit(x.U)) && Staffed(x.U) && FreshDuty(x.U, x.C, avail) > 1e-9)
                .OrderBy(x => Bill(x.U, need, x.C.Out[r] * FreshDuty(x.U, x.C, avail), Running(x.U, x.C, r))).FirstOrDefault();
            bool earthFirst = double.IsFinite(earth) && (fresh.U == null || (!MarsFirst && earth * need < Bill(fresh.U, need, fresh.C.Out[r] * FreshDuty(fresh.U, fresh.C, avail), Running(fresh.U, fresh.C, r))));
            if (AsLanded && double.IsFinite(earth)) { Import[r] = need; continue; }
            if (earthFirst && cargo > 1e-9)
            {
                double fly = Math.Min(need, cargo);
                Import[r] = fly; cargo -= fly; need -= fly;
                if (need <= 1e-9) continue;
            }
            if (fresh.U != null)
            {
                double each = fresh.C.Out[r] * FreshDuty(fresh.U, fresh.C, avail);
                Add(fresh.U, Math.Max(1, (int)Math.Ceiling(need / each - 1e-9)), "making " + Word(r));
                continue;
            }
            // nothing more can run: a maker starved of a by-product (bricks wait on slag) asks for that by-product
            var starved = makers.Where(x => x.U.Orderable || N(x.U.Kind) > 0).OrderBy(x => AllIn(x.U, x.C, r)).FirstOrDefault();
            if (starved.U != null)
                foreach (var (b, v) in starved.C.In)
                    if (avail.ContainsKey(b)) byNeed[b] = byNeed.GetValueOrDefault(b) + need * v / starved.C.Out[r];
            Short[r] = need;
        }
        // by-products asked for: run (or build) what makes them beside its main output
        foreach (var (b, want) in byNeed)
        {
            double left = want;
            foreach (var x in All().Where(x => x.C.Role == "make" && x.C.Out.ContainsKey(b) && x.C.Main != b).OrderBy(x => N(x.U.Kind) > 0 ? 0 : 1).ThenBy(x => x.U.MsEstimate))
            {
                if (left <= 1e-9) break;
                int k = N(x.U.Kind);
                double head = k * (x.C.MaxDuty - Math.Max(Duty(x.C), floor.GetValueOrDefault(x.C))) * x.C.Out[b];
                if (head <= 1e-9 && (x.U.Orderable || FreeKit(x.U))) { Add(x.U, Math.Max(1, (int)Math.Ceiling(left / (x.C.MaxDuty * x.C.Out[b]) - 1e-9)), Word(b) + " for " + string.Join(", ", Short.Keys.Where(k => !k.StartsWith("drain:", StringComparison.Ordinal)).Select(Word))); k = N(x.U.Kind); head = k * (x.C.MaxDuty - Math.Max(Duty(x.C), floor.GetValueOrDefault(x.C))) * x.C.Out[b]; }
                if (k == 0 || head <= 1e-9) continue;
                double add = Math.Min(left, head);
                floor[x.C] = Math.Max(Duty(x.C), floor.GetValueOrDefault(x.C)) + add / (x.C.Out[b] * k);
                duty[x.C] = floor[x.C];
                left -= add;
            }
        }

        // power: the load now against steady supply, then batteries for the sources that need them
        LoadKw = PowerLoadKw();
        FirmKw = c.Units.Values.Sum(u => u.FirmKw * N(u.Kind));
        if (FirmKw < LoadKw - 1e-9)
        {
            var src = c.Units.Values.Where(u => u.FirmKw > 0 && (u.Orderable || FreeKit(u)))
                .OrderBy(u => Bill(u, LoadKw - FirmKw, u.FirmKw, 0) + Math.Ceiling((LoadKw - FirmKw) / u.FirmKw) * u.BattKwhPerUnit * p.BatteryMsPerKwh / c.HorizonSols).FirstOrDefault();
            if (src != null) Add(src, Math.Max(1, (int)Math.Ceiling((LoadKw - FirmKw) / src.FirmKw - 1e-9)), "power");
        }
        // airlocks: enough suitports for the cycles, the cheapest port first (a Mars-made hall once there are parts and bricks)
        if (LockCycles > LockCapacity + 1e-9)
        {
            var lk = c.Units.Values.Where(u => u.Airlock && (u.Orderable || FreeKit(u))).OrderBy(u => (FreeKit(u) ? 0 : p.Capex(u)) / u.LockPorts).FirstOrDefault();
            if (lk != null) Add(lk, (int)Math.Ceiling((LockCycles - LockCapacity) / PerLock(lk) - 1e-9), "suitports");
        }
        BatteryNeedKwh = c.Units.Values.Sum(u => u.BattKwhPerUnit * N(u.Kind));
        BatteryHaveKwh = c.Units.Values.Sum(u => u.StorageKwh * N(u.Kind));
        if (BatteryHaveKwh < BatteryNeedKwh - 1e-9)
        {
            var bank = c.Units.Values.Where(u => u.StorageKwh > 0 && (u.Orderable || FreeKit(u))).OrderBy(u => u.MsEstimate / u.StorageKwh).FirstOrDefault();
            if (bank != null) Add(bank, (int)Math.Ceiling((BatteryNeedKwh - BatteryHaveKwh) / bank.StorageKwh - 1e-9), "night storage");
        }
    }

    /// <summary>The most a converter can run, held by the inputs nothing makes on purpose (scrap, slag, bottled O2, the crew's dirty water).</summary>
    double MaxDutyFor(Unit u, Conv cv, string res, Dictionary<string, double>? avail = null)
    {
        double d = cv.MaxDuty;
        if (avail == null) return d;
        foreach (var (r, v) in cv.In)
            if (r != "power" && avail.TryGetValue(r, out var a)) d = Math.Min(d, Math.Max(0, a) / (v * Math.Max(1, N(u.Kind))));
        return d;
    }

    /// <summary>The duty a new building of this kind could run at, held by the by-products left over.</summary>
    double FreshDuty(Unit u, Conv cv, Dictionary<string, double> avail)
    {
        double d = cv.MaxDuty;
        foreach (var (r, v) in cv.In) if (r != "power" && avail.TryGetValue(r, out var a)) d = Math.Min(d, Math.Max(0, a) / v);
        return d;
    }

    /// <summary>Set the duties of these converters, cheapest running cost first, to cover the need (never under a by-product floor).
    /// Returns what is left, and what is left of the inputs nothing makes on purpose.</summary>
    (double Need, Dictionary<string, double> Avail) Fill(string r, double need, List<(Unit U, Conv C)> who, Func<(Unit U, Conv C), double> per, Func<(Unit U, Conv C), double> cost)
    {
        var byproduct = new HashSet<string>(who.SelectMany(x => x.C.In.Keys).Where(k => k != "power" && k != r && !c.DrainTargets.Contains(k)
            && !All().Any(y => y.C.Role == "make" && y.C.Main == k && (!AsLanded || N(y.U.Kind) > 0)) && !c.EarthSells.ContainsKey(k)), StringComparer.Ordinal);
        // as landed, a resource only an unbuilt plant makes on purpose (bottled O2 before any O2 maker stands) is a by-product too: its users
        // (the O2 feed) run on what the standing plants give off, as in the runner
        var (made, used) = Flows(cv => who.Any(x => x.C == cv));
        var avail = byproduct.ToDictionary(k => k, k => made.GetValueOrDefault(k) - used.GetValueOrDefault(k), StringComparer.Ordinal);
        // what must be taken away anyway (cabin CO2, dirty water): a maker may take it before the drains do, never more than is made
        foreach (var k in who.SelectMany(x => x.C.In.Keys).Where(c.DrainTargets.Contains).Distinct().Where(k => k != r).ToList())
        {
            double drained = All().Where(y => y.C.Role == "drain" && y.C.In.ContainsKey(k) && !who.Any(x => x.C == y.C)).Sum(y => y.C.In[k] * Duty(y.C) * N(y.U.Kind));
            avail[k] = made.GetValueOrDefault(k) - used.GetValueOrDefault(k) + drained;
            byproduct.Add(k);
        }
        foreach (var x in who.OrderBy(cost))
        {
            int k = N(x.U.Kind);
            double most = MaxDutyFor(x.U, x.C, r, avail);
            double d = k == 0 ? 0 : Math.Max(floor.GetValueOrDefault(x.C), need <= 0 ? 0 : Math.Min(most, need / (per(x) * k)));
            duty[x.C] = d;
            need -= d * per(x) * k;
            foreach (var b in byproduct) if (x.C.In.TryGetValue(b, out var v)) avail[b] -= v * d * k;
        }
        return (need, avail);
    }

    string Word(string r) => c.Data.Resources.TryGetValue(r, out var d) ? d.Name.ToLowerInvariant() : r;

    double PowerLoadKw()
    {
        HeaterKw.Clear(); PowerByFamily.Clear();
        double h = c.HoursPerSol, total = 0;
        int bunks = Math.Max(1, c.Units.Values.Sum(u => u.Bunks * N(u.Kind)));
        void Add(string fam, double kw) { PowerByFamily[fam] = PowerByFamily.GetValueOrDefault(fam) + kw; total += kw; }
        LockCycles = 0;
        foreach (var u in c.Units.Values)
        {
            int k = N(u.Kind); if (k == 0) continue;
            double conv = u.Convs.Sum(cv => cv.PowerKwh * Duty(cv)) / h;
            Add(u.Def.Family, (conv + u.PlaceKwh / h) * k);
            if (u.Room && u.UA > 0)
            {
                // the heater through the coldest sol: walls out, machines and bodies in
                double gains = u.Convs.Sum(cv => cv.PowerKwh * Duty(cv) * cv.HeatShare) / h + u.PlaceKwh / h + (u.Bunks > 0 ? Crew * u.Bunks / (double)bunks / k * c.Data.Crew.Need("heat_w") / 1000 : 0);
                double heat = (AsLanded ? c.StartOutsideK : c.WorstOutsideK).Select(t => Math.Clamp(u.UA * (c.ComfortK - MarsColony.Sim.Rates.WallsSeeK(t, c.GroundMeanK, u.Damp)) / 1000 - gains, 0, u.HeaterMaxKw)).Average();
                HeaterKw[u.Kind] = heat * k;
                Add("heating", heat * k);
            }
            // outdoor plants: their crew go out through a lock and back each shift
            if (!u.Room && u.OperateSeats > 0)
                LockCycles += 2 * u.OperateSeats * k * u.Convs.Where(cv => cv.Operated).Select(cv => Duty(cv) / cv.MaxDuty).DefaultIfEmpty(0).Max();
        }
        // idle crew take a chore outside now and then (crew.json chore_share after each indoor stay of inside_stay_h): two cycles each
        double busy = WorkHours();
        double idle = Math.Max(0, Crew * c.DayShare * h - busy) * 3600 / c.SolS * 24;   // local hours, as the crew's day runs
        LockCycles += 2 * idle / c.Data.Crew.Need("inside_stay_h") * c.Data.Crew.Need("chore_share");
        var locks = c.Units.Values.Where(u => u.Airlock).ToList();
        if (locks.Count > 0)
        {
            LockCapacity = locks.Sum(u => N(u.Kind) * PerLock(u));
            LocksNeeded = locks.Sum(u => N(u.Kind));
            var lk = locks.FirstOrDefault(u => N(u.Kind) > 0) ?? locks[0];   // a cycle costs its pump for the cycle (every lock kind's pump and cycle are alike)
            Add("life_support", LockCycles * lk.LockPumpKw * lk.LockCycleMin / 60 / h);
        }
        return total;
    }

    /// <summary>Lock cycles a sol one lock of this kind can run: every suitport at once, through the crew's day.</summary>
    double PerLock(Unit u) => c.DayShare * c.HoursPerSol * 60 / u.LockCycleMin * u.LockPorts;

    /// <summary>Crew hours a sol the work takes: plant seats by day and repairs.</summary>
    double WorkHours()
    {
        double h = 0;
        foreach (var u in c.Units.Values)
        {
            int k = N(u.Kind); if (k == 0) continue;
            double op = u.Convs.Where(cv => cv.Operated).Select(cv => Duty(cv) / cv.MaxDuty).DefaultIfEmpty(0).Max();
            h += u.OperateSeats * op * c.DayShare * c.HoursPerSol * k + Prices.RepairHoursPerSol(c, u, Duty, GenShare(u)) * k;
        }
        return h;
    }

    void Tally()
    {
        var (made, used) = Flows();
        foreach (var (r, v) in made) Made[r] = v;
        foreach (var (r, v) in used) Used[r] = v;
        double h = c.HoursPerSol;
        SparesKgSol = used.GetValueOrDefault("spares");
        // vents: what each converter lets out, and the tops of tanks nobody draws
        foreach (var u in c.Units.Values)
        {
            int k = N(u.Kind); if (k == 0) continue;
            foreach (var cv in u.Convs) foreach (var (r, v) in cv.Vent) Vented[r] = Vented.GetValueOrDefault(r) + v * Duty(cv) * k;
        }
        foreach (var r in made.Keys.Union(used.Keys))
        {
            double extra = made.GetValueOrDefault(r) - used.GetValueOrDefault(r);
            if (extra <= 1e-6 || r is "o2" or "n2" or "co2" or "water_dirty" or "water_clean") continue;
            if (c.ReliefOnly.Contains(r)) Vented[r] = Vented.GetValueOrDefault(r) + extra;
            else Piles[r] = extra;
        }
        // crew time
        CrewAvailH = Crew * c.DayShare * h;
        foreach (var u in c.Units.Values)
        {
            int k = N(u.Kind); if (k == 0) continue;
            double op = u.Convs.Where(cv => cv.Operated).Select(cv => Duty(cv) / cv.MaxDuty).DefaultIfEmpty(0).Max();
            if (u.OperateSeats > 0) CrewHours["run " + u.Def.Name] = u.OperateSeats * op * c.DayShare * h * k;
            CrewHours["repairs"] = CrewHours.GetValueOrDefault("repairs") + Prices.RepairHoursPerSol(c, u, Duty, GenShare(u)) * k;
            GroundM2 += u.AreaM2 * k;
            int bought = Math.Max(0, k - u.Given - u.GivenKits);
            KitKgNew += bought * u.Def.Cost.KitKg; KitMsNew += bought * u.MsEstimate;
        }
        CrewHours["build (spread over the horizon)"] = c.Units.Values.Sum(u => Math.Max(0, N(u.Kind) - u.Given) * u.Def.Cost.CrewHours) / c.HorizonSols;
        // Earth: what it flies every window, and what that costs
        foreach (var (r, v) in Import) { EarthKgWindow += v * c.WindowSols; EarthMsWindow += v * c.WindowSols * c.EarthSells[r].MsPerKg; }
        // O2: every source, what it gives at this size and what it could give
        foreach (var u in c.Units.Values)
            foreach (var cv in u.Convs)
            {
                double full = cv.Out.GetValueOrDefault("o2") + cv.Out.GetValueOrDefault("o2_bottled");
                if (full <= 0 || cv.In.ContainsKey("o2_bottled")) continue;
                O2.Add((cv.Name, u.Kind, full * Duty(cv) * N(u.Kind), full * cv.MaxDuty));
            }
        Problems();
    }

    void Problems()
    {
        string Name(string r) => c.Data.Resources.TryGetValue(r, out var d) ? d.Name : r;
        foreach (var (r, v) in Short)
        {
            if (r.StartsWith("drain:", StringComparison.Ordinal))
            {
                string rr = r[6..];
                var only = c.Units.Values.Where(u => u.Convs.Any(cv => cv.In.ContainsKey(rr) && (cv.Role == "drain" || cv.In.Keys.Count(k => k != "power") == 1))).ToList();
                Issues.Add(new("bad", $"{Name(rr)} piles up {v:0.#} kg a sol: only {string.Join(", ", only.Select(u => u.Def.Name))} take{(only.Count == 1 ? "s" : "")} it away, and {(only.All(u => !u.Orderable) ? "Earth sells none" : "too few can be had")}", only.FirstOrDefault()?.Kind, rr));
            }
            else
            {
                var makers = c.Units.Values.Where(u => u.Convs.Any(cv => cv.Role == "make" && cv.Main == r)).ToList();
                string text = makers.Count == 0 ? $"Nothing can make {Name(r)}: {v:0.#} a sol short (a dead end)"
                    : makers.All(u => !u.Orderable && !FreeKit(u)) ? $"{Name(r)} {v:0.#} a sol short: only {string.Join(", ", makers.Select(u => u.Def.Name))} make{(makers.Count == 1 ? "s" : "")} it, and Earth sells no more of {(makers.Count == 1 ? "it" : "them")}"
                    : $"{Name(r)} {v:0.#} a sol short: its makers are starved of their inputs";
                if (c.EarthSells.ContainsKey(r)) text += "; Earth's ships are full";
                Issues.Add(new("bad", text, makers.FirstOrDefault()?.Kind, r));
            }
        }
        foreach (var (r, v) in Import)
        {
            bool maker = c.Units.Values.Any(u => u.Convs.Any(cv => cv.Role == "make" && cv.Main == r));
            Issues.Add(new(maker ? "warn" : "bad", maker ? $"{Name(r)}: Earth is cheaper than making it here ({v:0.#} kg a sol from Earth)" : $"{Name(r)} only comes from Earth: {v:0.#} kg a sol, {v * c.WindowSols:#,0} kg a window. Nothing on Mars makes it", null, r));
        }
        foreach (var u in c.Units.Values)
            if (!u.Orderable && N(u.Kind) > u.Given + u.GivenKits)
                Issues.Add(new("bad", $"Needs {N(u.Kind)} {u.Def.Name}, has {u.Given}: Earth does not sell its kit and Mars can't make it", u.Kind, null));
        var lockU = c.Units.Values.FirstOrDefault(u => u.Airlock);
        if (lockU != null && LockCycles > LockCapacity + 1e-9)
            Issues.Add(new("bad", $"{LockCycles:0} airlock cycles a sol, its {LocksNeeded:0} airlock{(LocksNeeded == 1 ? "" : "s")} run {LockCapacity:0}: nobody can build another", lockU.Kind, null));
        double crewH = CrewHours.Values.Sum();
        if (crewH > CrewAvailH * 1.0001) Issues.Add(new("bad", $"Crew can't keep up: {crewH:0} work hours a sol needed, {CrewAvailH:0} awake ({crewH / CrewAvailH:P0})", null, null));
        if (EarthKgWindow > c.CargoPerWindowKg) Issues.Add(new("bad", $"Earth can't fly it: {EarthKgWindow / 1000:#,0.#} t a window wanted, the fleet carries {c.CargoPerWindowKg / 1000:0} t", null, null));
        foreach (var (r, v) in Piles) Issues.Add(new("warn", $"{Name(r)} piles up unused: {v:0.##} kg a sol", null, r));
        foreach (var (r, v) in Vented) if (r is "o2" or "o2_bottled" && v > 1e-6) Issues.Add(new("warn", $"O₂ vented: {v:0.##} kg a sol goes out of relief valves", null, r));
        if (BatteryNeedKwh > BatteryHaveKwh + 1e-6) Issues.Add(new("bad", $"Night storage short: {BatteryNeedKwh:0} kWh needed, {BatteryHaveKwh:0} kWh", null, "power"));
    }

    public IEnumerable<Line> Lines() => Count.Where(x => x.Value > 0).OrderBy(x => c.Units[x.Key].Def.Family, StringComparer.Ordinal).ThenBy(x => x.Key, StringComparer.Ordinal)
        .Select(x =>
        {
            var u = c.Units[x.Key];
            double d = u.Convs.Where(cv => cv.Role is "make" or "drain").Select(cv => Duty(cv) / cv.MaxDuty).DefaultIfEmpty(u.FirmKw > 0 ? Math.Min(1, LoadKw / Math.Max(1e-9, FirmKw)) : 1).Max();
            return new Line(x.Key, x.Value, Math.Min(x.Value, u.Given), Math.Min(Math.Max(0, x.Value - u.Given), u.GivenKits), d, why.GetValueOrDefault(x.Key, ""));
        });
}
