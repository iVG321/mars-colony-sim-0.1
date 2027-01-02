using MarsColony.Sim;
using MarsColony.Snapshot;

namespace MarsColony.Forecast;

/// <summary>
/// Clocks for air, water, food, the battery, the homes' temperature and the first part to break: copy the colony and step the copy
/// with the very same tick (solver, wear and repairs included) until each clock runs out or the horizon ends. No second formula anywhere.
/// </summary>
public static class Forecaster
{
    /// <summary>Copies the colony now; the returned job runs the copy ahead and may run on any thread (the copy shares nothing that changes).
    /// With crew seats on the next window's manifest it runs a second copy with them landed now: Earth's word on booking them.</summary>
    public static Func<ForecastSnapshot> Prepare(Colony colony, double horizonSols, double co2DangerKpa, double seatHorizonSols = 0, double crewSolsCap = 0)
    {
        var copy = colony.CloneAhead();
        int seats = seatHorizonSols > 0 ? colony.ManifestSeats : 0;
        var seatJob = seats > 0 ? PrepareSeats(colony, seats, seatHorizonSols, co2DangerKpa, crewSolsCap) : null;
        return () =>
        {
            var f = RunCopy(copy, horizonSols, co2DangerKpa);
            if (seatJob == null) return f;
            var (ok, why) = seatJob();
            return f.WithSeats(seats, ok, why);
        };
    }

    /// <summary>Earth books crew seats only if the colony could take them now: free built bunks, then a copy with them landed now, run
    /// ahead with the same tick (ships on the way land in it too), with no clock running out and no death. The why line names the first
    /// clock that would ("seat held: food runs out sol 210 with 8 crew"). The same check as a crew ship's landing (PrepareLanding).</summary>
    public static Func<(bool Ok, string Why)> PrepareSeats(Colony colony, int seats, double horizonSols, double co2DangerKpa, double crewSolsCap = 0)
        => PrepareRoom(colony, seats, c => c.LandSeatsForCheck(seats), horizonSols, co2DangerKpa, crewSolsCap, "seat held", "seats booked");

    /// <summary>Whether a crew ship's crew can land now: the seats' check (free bunks, then a copy with them landed that runs out of
    /// nothing), its why line the ship's while it waits in orbit ("waits: CO2 over the danger line sol 186 with 12 crew").</summary>
    public static Func<(bool Ok, string Why)> PrepareLanding(Colony colony, int ship, double horizonSols, double co2DangerKpa, double crewSolsCap = 0)
        => PrepareRoom(colony, colony.ShipSeats(ship), c => c.LandShipForCheck(ship), horizonSols, co2DangerKpa, crewSolsCap, "waits", "lands");

    /// <summary>Whether the colony could keep one more child: the same check, with every baby already on the way landed too.</summary>
    public static Func<(bool Ok, string Why)> PrepareBirth(Colony colony, double horizonSols, double co2DangerKpa, double crewSolsCap = 0)
    {
        int heads = colony.BirthHeads;
        return PrepareRoom(colony, 1, c => c.LandSeatsForCheck(heads), horizonSols, co2DangerKpa, crewSolsCap, "no baby now", "room for a baby");
    }

    /// <summary>The one room check: bunks, then the copy. Its horizon shrinks so crew x sols stays under the cap (a big colony's check
    /// stays cheap).</summary>
    static Func<(bool Ok, string Why)> PrepareRoom(Colony colony, int more, Action<Colony> land, double horizonSols, double co2DangerKpa, double crewSolsCap,
        string no, string yes)
    {
        string? room = colony.SeatRoom(more);
        if (room != null) { string w = $"{no}: {room}"; return () => (false, w); }
        var copy = colony.CloneAhead();
        land(copy);
        if (crewSolsCap > 0) horizonSols = Math.Min(horizonSols, crewSolsCap / Math.Max(1, copy.AliveCount));
        return () =>
        {
            var f = RunCopy(copy, horizonSols, co2DangerKpa);
            int crew = copy.AliveCount + f.DeathsAhead;   // everyone the copy had to keep: them, and the ships on the way that landed in it
            double at(double s) => Math.Floor(f.StartSol + s);
            var first = new (double? Sols, string What)[]
            {
                (f.FoodSols, "food runs out"), (f.WaterSols, "clean water runs dry"), (f.AirSols, f.AirWhat ?? "the air fails"),
                (f.DeathSols, "someone dies"),
            }.Where(c => c.Sols != null).OrderBy(c => c.Sols).FirstOrDefault();
            if (first.Sols is { } t)
                return (false, $"{no}: {first.What} sol {at(t):0} with {crew} crew");
            return (true, $"{yes}: {crew} crew housed and fed past sol {at(f.HorizonSols):0}");
        };
    }

    /// <summary>What-if: the colony with these buildings switched off (power sources taken down or turned off), run ahead on a copy with the
    /// same tick. The confirm before the player does it quotes this.</summary>
    public static Func<ForecastSnapshot> PrepareWithout(Colony colony, IReadOnlyList<string> buildingIds, double horizonSols, double co2DangerKpa)
    {
        var copy = colony.CloneAhead();
        foreach (var id in buildingIds) copy.SwitchOffForCheck(id);
        return () => RunCopy(copy, horizonSols, co2DangerKpa);
    }

    /// <summary>The colony as it is, a few sols ahead and no more: the quick answer to a flip of the power switch.</summary>
    public static Func<ForecastSnapshot> PrepareLook(Colony colony, double horizonSols, double co2DangerKpa)
    {
        var copy = colony.CloneAhead();
        return () => RunCopy(copy, horizonSols, co2DangerKpa);
    }

    static ForecastSnapshot RunCopy(Colony copy, double horizonSols, double co2DangerKpa)
    {
        double nearSols = copy.NearNightsSols; string mode = copy.PowerModeId;
        double start = copy.TimeS, sol = copy.SolS, startHour = copy.LocalHour;
        var bandNames = copy.BandNames;
        var floorAt = new double?[bandNames.Count];
        var floorCut = new List<string>?[bandNames.Count];
        int floorSeen = 0;
        long ticks = (long)Math.Ceiling(horizonSols * sol / copy.TickS);
        int dead0 = copy.Dead;
        double hypoxia = copy.HypoxiaKpa, outDays = copy.OutDays;   // a store a trickle keeps just above nothing is out all the same
        double? air = null, water = null, food = null, battery = null, temp = null, brk = null, death = null;
        string? airWhat = null, airCell = null, tempWhat = null, brkPart = null, brkId = null;
        bool brkNoSpares = false;
        var p0 = copy.Probe();
        var ground0 = copy.DugGround();
        var groundOutAt = new double?[ground0.Count];
        var stocks = copy.ClockedStocks();
        var stock0 = stocks.Select(x => copy.MinStockKg(x.Res)).ToArray();
        var stockOutAt = new double?[stocks.Count];
        double? spares = null; double sparesEnd = p0.SparesKg;
        double coldS = 0;
        var lows = new List<(double, double)> { (0, p0.MinBatteryFrac) };   // each new lowest of the battery, for "lowest 62% tonight" within any stretch of the run
        double minBat = p0.MinBatteryFrac, minK = p0.MinHomeK, maxK = p0.MaxHomeK;
        int broken0 = p0.Broken;
        var brokenAtStart = p0.Broken > 0 ? new HashSet<(string, string)>(copy.BrokenNow().Select(x => (x.Part, x.BuildingId))) : new HashSet<(string, string)>();
        double cold = copy.ColdHarmK, hot = copy.HotHarmK;
        // through a dust storm: its worst moments (the same probe, read only while the copy's sky is dark)
        // the nights: per sol ahead, whether the battery floor cut the homes band or life support in it, and the lowest battery (what a death ahead is
        // really about: a colony that cannot pay for its nights dies of whatever gives out first)
        int soles = (int)Math.Ceiling(horizonSols) + 1, homeBand = copy.HomesBand;
        var shortNight = new bool[soles]; var nightMin = new double[soles]; Array.Fill(nightMin, 1.0);
        double tonight = 1; bool dark = false, dawned = false;   // the first night of the run, up to its sunrise
        var made = new double[copy.ResourceIds.Count]; var used = new double[made.Length]; double breathed = 0, tallied = 0;   // the first sol's flows
        double[] ranS = Array.Empty<double>(); double ranOverS = 0;   // how hard every wear part runs, over the whole run
        double sparesUsed = 0, sparesMade0 = copy.SparesMadeKg;   // repairs come one at a time: their mean over the whole run
        double lowJ = 0, lowS = 0;   // the energy the bands under the homes take in the near nights and days (what a home could take from them)
        int darkMask = (1 << (homeBand + 1)) - 1;
        bool stormSeen = false; double stMinBat = 1, stMinBatAt = 0, stMinO2 = double.NaN, stMaxCo2 = double.NaN, stMinK = double.NaN; int stFloor = 0, stDead = 0; double fedJ = 0, fedS = 0, shortJ = 0, shortS = 0;   // in the storm: what air and homes took while nothing was cut, and what they still got while something was
        var night = new NightWatch(copy);
        for (long t = 0; t < ticks; t++)
        {
            int deadBefore = copy.Dead;
            copy.Step();
            var p = copy.Probe();
            double sols = (copy.TimeS - start) / sol;
            night.Look(copy, sols, p.MinBatteryFrac);
            if (copy.StormOn)
            {
                stormSeen = true;
                if (p.MinBatteryFrac < stMinBat) { stMinBat = p.MinBatteryFrac; stMinBatAt = sols; }
                stFloor |= p.FloorBands; { var (gotW, cut) = copy.PowerDownTo(homeBand); if (cut) { shortJ += gotW * copy.TickS; shortS += copy.TickS; } else { fedJ += gotW * copy.TickS; fedS += copy.TickS; } }
                stMinO2 = double.IsNaN(stMinO2) ? p.MinO2Kpa : Math.Min(stMinO2, p.MinO2Kpa);
                stMaxCo2 = double.IsNaN(stMaxCo2) ? p.MaxCo2Kpa : Math.Max(stMaxCo2, p.MaxCo2Kpa);
                if (!double.IsNaN(p.MinHomeK)) stMinK = double.IsNaN(stMinK) ? p.MinHomeK : Math.Min(stMinK, p.MinHomeK);
                stDead += copy.Dead - deadBefore;
            }
            if (air == null && p.MinO2Kpa < hypoxia) { air = sols; airWhat = "O2 under the hypoxia line"; airCell = "o2"; }
            if (air == null && p.MaxCo2Kpa > co2DangerKpa) { air = sols; airWhat = "CO2 over the danger line"; airCell = "co2"; }
            if (water == null && p.MinCleanWaterKg <= copy.CrewDaysKg("water_kg_d", outDays)) water = sols;
            if (food == null && p.MinFoodKg <= copy.CrewDaysKg("food_kg_d", outDays)) food = sols;
            if (battery == null && p.MinBatteryFrac <= 1e-9) battery = sols;
            if (p.MinBatteryFrac < lows[^1].Item2 - 1e-4) { if (lows.Count > 1 && sols - lows[^1].Item1 < 0.021) lows[^1] = (sols, p.MinBatteryFrac); else lows.Add((sols, p.MinBatteryFrac)); }
            minBat = Math.Min(minBat, p.MinBatteryFrac);
            if (sols <= 1 + 1e-9) { copy.Tally(made, used, ref breathed); tallied = sols; }
            sparesUsed += copy.SparesFetchedKg;
            copy.AddWearRuns(ref ranS, ref ranOverS);
            if (!dawned)
            {
                if (!copy.SunUp) { dark = true; tonight = Math.Min(tonight, p.MinBatteryFrac); }
                else dawned = dark;
            }
            if (sols <= nearSols) { lowJ += copy.PowerUnderBand(homeBand) * copy.TickS; lowS += copy.TickS; }
            int solAt = Math.Min(soles - 1, (int)sols);
            nightMin[solAt] = Math.Min(nightMin[solAt], p.MinBatteryFrac);
            if ((p.FloorBands & darkMask) != 0 || p.MinBatteryFrac <= 1e-9) shortNight[solAt] = true;
            if ((p.FloorBands & ~floorSeen) != 0)
                for (int b = 0; b < floorAt.Length; b++)
                    if ((p.FloorBands & (1 << b)) != 0 && (floorSeen & (1 << b)) == 0 && copy.MayDraw(b))   // a band the power switch gives no battery at all runs into nothing
                    {
                        floorSeen |= 1 << b; floorAt[b] = sols; floorCut[b] = copy.FloorCutIds(b);
                    }
            if (!double.IsNaN(p.MinHomeK)) { minK = double.IsNaN(minK) ? p.MinHomeK : Math.Min(minK, p.MinHomeK); maxK = double.IsNaN(maxK) ? p.MaxHomeK : Math.Max(maxK, p.MaxHomeK); }
            coldS = p.MinHomeK < cold ? coldS + copy.TickS : 0;   // somebody walks into the hab that stood empty: its heater has it warm in minutes, and that harms nobody
            if (temp == null && coldS >= 3600) { temp = sols; tempWhat = "a home under the cold harm line"; }
            if (temp == null && p.MaxHomeK > hot) { temp = sols; tempWhat = "a home over the heat harm line"; }
            if (death == null && copy.Dead > dead0) death = sols;
            for (int g = 0; g < ground0.Count; g++)
                if (groundOutAt[g] == null && ground0[g].LeftKg > 1e-6 && copy.GroundLeftKg(ground0[g].Patch) <= 1e-6) groundOutAt[g] = sols;
            for (int k = 0; k < stocks.Count; k++)
                if (stockOutAt[k] == null && stock0[k] > 1e-6 && copy.MinStockKg(stocks[k].Res) <= 1e-6) stockOutAt[k] = sols;
            sparesEnd = p.SparesKg;
            if (spares == null && p.RepairKg > 0 && p.SparesKg < p.RepairKg && p0.SparesKg >= p0.RepairKg) spares = sols;
            if (brk == null && p.Broken > broken0)
            {
                // a part broke ahead: name the first one that was not broken at the start
                foreach (var (part, id, noSpares) in copy.BrokenNow())
                {
                    if (brokenAtStart.Contains((part, id))) continue;
                    brk = sols; brkPart = part; brkId = id; brkNoSpares = noSpares;
                    break;
                }
            }
            // runs the whole horizon: the spares trend wants its end
        }
        // the first death: what most of them die of, the nights up to it that ran short, a life support part broken with no spares before it
        int nights = Math.Max(1, (int)Math.Ceiling(Math.Min(horizonSols, death ?? horizonSols)));
        int shortNights = shortNight.Take(nights).Count(x => x);
        int near = Math.Min(soles, Math.Max(1, (int)Math.Ceiling(Math.Min(nearSols, horizonSols))));
        // a break carried through: the first harm clock that falls at or after it (what the broken part leads to)
        var harms = new[] { (air, airWhat), (water, "clean water runs dry"), (food, "food runs out"), (temp, tempWhat), (death, "first death") };
        (double?, string?) After(double from)
        {
            double? th = null; string? tw = null;
            foreach (var (at, what) in harms)
                if (at is { } x && x >= from && (th == null || x < th)) { th = x; tw = what; }
            return (th, tw);
        }
        double? then = null; string? thenWhat = null;
        if (brk is { } bAt) (then, thenWhat) = After(bAt);
        // a crew ship that lands crowded ahead (its supplies out, no room for its crew), and what it leads to
        var crowd = copy.FirstCrowdedLanding(start);
        double? crowdAt = crowd is { } cr ? (cr.AtS - start) / sol : null;
        var (crowdThen, crowdThenWhat) = crowdAt is { } ca ? After(ca) : (null, null);
        // a dug patch running out: inside the horizon if it emptied there, else its dig rate in the run carried on (the soonest patch)
        string? groundName = null; double? groundOut = null; bool groundIn = false;
        var ground1 = copy.DugGround();
        for (int g = 0; g < ground0.Count && g < ground1.Count; g++)
        {
            double rate = (ground1[g].DugKg - ground0[g].DugKg) / horizonSols;
            double? outAt = ground0[g].LeftKg <= 1e-6 ? 0 : groundOutAt[g] ?? (rate > 0 ? horizonSols + ground1[g].LeftKg / rate : null);
            if (outAt is { } o && (groundOut == null || o < groundOut)) { groundOut = o; groundName = ground0[g].Name; groundIn = o <= horizonSols; }
        }
        // a clocked stock (buffer gas...) running out: inside the horizon if it emptied there, else the run's net draw carried on
        var stockOuts = new List<StockOutSnap>();
        var trends = new List<StockTrendSnap>();
        for (int k = 0; k < stocks.Count; k++)
        {
            if (double.IsNaN(stock0[k])) continue;
            double end = copy.MinStockKg(stocks[k].Res), rate = (stock0[k] - end - copy.NewRoomsTookKg(stocks[k].Res)) / horizonSols;   // a new room's fill is paid once, not every sol
            double? outAt = stock0[k] <= 1e-6 ? 0 : stockOutAt[k] ?? (rate > 1e-9 ? horizonSols + end / rate : null);
            trends.Add(new StockTrendSnap(stocks[k].Id, -rate, outAt <= 2 * horizonSols ? outAt : null));
            if (outAt is not { } o || o > 2 * horizonSols) continue;
            var rd = stocks[k].Def;
            stockOuts.Add(new StockOutSnap(rd.RunsOut, rd.RunsOutThen, rd.RunsOutCell.Length > 0 ? rd.RunsOutCell : rd.Cell, o, o <= horizonSols, stock0[k]) { Resource = stocks[k].Id });
        }
        stockOuts.Sort((a, b) => a.Sols.CompareTo(b.Sols));
        var hits = new List<FloorHitSnap>();
        for (int b = 0; b < floorAt.Length; b++)
            if (floorAt[b] is { } at) hits.Add(new FloorHitSnap(bandNames[b], at, floorCut[b]!));
        var pEnd = copy.Probe();
        return new ForecastSnapshot
        {
            PowerMode = mode, LowestBy = lows, Night = night.Picture(),
            StormSeen = stormSeen, StormMinBatteryFrac = stMinBat, StormMinBatterySols = stMinBatAt, StormMinO2Kpa = stMinO2, StormMaxCo2Kpa = stMaxCo2,
            StormMinHomeK = stMinK, StormDeaths = stDead, StormLackJ = fedS > 0 ? Math.Max(0, fedJ / fedS * shortS - shortJ) : 0,   // not what they ask: a cold heater asks for all it can take, every tick
            StormFloorBands = Enumerable.Range(0, bandNames.Count).Where(b => (stFloor & (1 << b)) != 0).Select(b => bandNames[b]).ToList(),
            FloorHits = hits, StartLocalHour = startHour,
            StartSol = start / sol, BreakThenSols = then, BreakThenWhat = thenWhat,
            CrowdedShip = crowd?.Ship, CrowdedSols = crowdAt, CrowdedNote = crowd?.Note, CrowdedThenSols = crowdThen, CrowdedThenWhat = crowdThenWhat,
            HorizonSols = horizonSols,
            AirSols = air, AirWhat = airWhat, AirCell = airCell, WaterSols = water, FoodSols = food,
            WaterEndKg = pEnd.MinCleanWaterKg, WaterFallKgSol = (p0.MinCleanWaterKg - pEnd.MinCleanWaterKg) / horizonSols, FoodEndKg = pEnd.MinFoodKg, FoodFallKgSol = (p0.MinFoodKg - pEnd.MinFoodKg) / horizonSols, BatteryEmptySols = battery,
            BatteryMinFrac = minBat, NightMinBatteryFrac = dawned ? tonight : null,
            SolFlows = copy.ResourceIds.Select((id, r) => (id, r)).ToDictionary(x => x.id, x => x.id == copy.SparesId
                ? new SolFlowSnap((copy.SparesMadeKg - sparesMade0) / horizonSols, sparesUsed / horizonSols) : new SolFlowSnap(made[x.r] / Math.Max(tallied, 1e-9), used[x.r] / Math.Max(tallied, 1e-9)), StringComparer.Ordinal),
            BreathedKgSol = breathed / Math.Max(tallied, 1e-9),
            DeathCause = copy.Dead > dead0 ? copy.MainDeathCause(start) : DeathCause.None, NightsAhead = nights, ShortNights = shortNights,
            NearNights = near, NearLowBandsW = lowS > 0 ? lowJ / lowS : 0, NearShortNights = shortNight.Take(near).Count(x => x), NearMinBatteryFrac = nightMin.Take(near).Min(), DeathsAhead = copy.Dead - dead0, DeathSols = death,
            TempSols = temp, TempWhat = tempWhat, MinHomeK = minK, MaxHomeK = maxK,
            BreakSols = brk, BreakPart = brkPart, BreakBuildingId = brkId, BreakNoSpares = brkNoSpares,
            SparesOutSols = spares ?? (p0.RepairKg > 0 && p0.SparesKg < p0.RepairKg ? 0 : null),
            SparesLastSols = copy.SparesMadeKg - sparesMade0 <= 1e-6 && copy.SparesLastSols(ranS, ranOverS) is { } last ? horizonSols + last : null,
            SparesStartKg = p0.SparesKg, SparesEndKg = sparesEnd, SparesRepairKg = p0.RepairKg,
            StockOuts = stockOuts, StockTrends = trends,
            GroundName = groundName, GroundOutSols = groundOut, GroundOutInHorizon = groundIn,
        };
    }

    /// <summary>The run's first night, looked at every so often while the sun is down: averages of who wants what. Done after that night, so a long run pays
    /// for a few dozen looks.</summary>
    sealed class NightWatch
    {
        const double EveryS = 1800;
        readonly Dictionary<(string, bool), (double Want, double Got)> _draws = new();
        readonly Dictionary<string, double> _makers = new(StringComparer.Ordinal);
        double _from = double.NaN, _to = double.NaN, _next, _startFrac, _endFrac, _made;
        double _dusk = double.NaN;
        bool _light;
        int _looks;

        public NightWatch(Colony c) => _startFrac = c.Probe().MinBatteryFrac;

        public void Look(Colony c, double sols, double frac)
        {
            if (!double.IsNaN(_to) && !double.IsNaN(_dusk)) return;
            bool down = c.SunDown;
            if (down && _light && double.IsNaN(_dusk)) _dusk = frac;
            _light = !down;
            if (!double.IsNaN(_to)) return;
            if (!down)
            {
                if (!double.IsNaN(_from)) { _to = sols; _endFrac = frac; } else _startFrac = frac;
                return;
            }
            if (double.IsNaN(_from)) _from = sols;
            _endFrac = frac;
            if (c.TimeS < _next) return;
            _next = c.TimeS + EveryS; _looks++;
            _made += c.GenerationW;
            foreach (var d in c.PowerDraws()) { var x = _draws.GetValueOrDefault((d.BuildingId, d.Heating)); _draws[(d.BuildingId, d.Heating)] = (x.Want + d.WantW, x.Got + d.GotW); }
            foreach (var (id, w) in c.PowerMade()) _makers[id] = _makers.GetValueOrDefault(id) + w;
        }

        public NightSnap? Picture()
        {
            if (_looks == 0 || double.IsNaN(_to)) return null;
            double n = _looks;
            var draws = _draws.Select(x => new PowerDrawSnap(x.Key.Item1, x.Key.Item2, x.Value.Want / n, x.Value.Got / n)).ToList();
            return new NightSnap(_from, _to, draws.Sum(x => x.WantW), _made / n, _startFrac, _endFrac, draws, _makers.Select(x => (x.Key, x.Value / n)).ToList()) { DuskFrac = double.IsNaN(_dusk) ? _endFrac : _dusk };
        }
    }
}
