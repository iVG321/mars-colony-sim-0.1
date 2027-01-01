using MarsColony.Data;

namespace MarsColony.World;

/// <summary>One orbital hint as the player sees it, in sim metres (x east, y north): a fuzzy circle and the honest odds
/// that ice lies under it. DepositIndex is the deposit under it (an index into <see cref="Scouting.Deposits"/>),
/// or -1 for a false hint; the view never shows it until the ground is surveyed.</summary>
public sealed record HintSpot(int Id, double X, double Y, double RadiusM, double Odds, int DepositIndex)
{
    /// <summary>One of the "maybe" circles near the base, where a colony's first ice may be. Only a radar strip settles it, or somebody sent to stand there.</summary>
    public bool Near { get; init; }
}

/// <summary>What the first ice of a colony that has to look for it (scenario ice_hunt) is made of: the starting buildings it has to lie in reach of (sim metres), and what a
/// square metre of a drill's patch holds (data/ground.json).</summary>
/// FromM: none of it nearer to the middle of the base than this, 0: deposits.near_distance_min.
public sealed record NearIce(IReadOnlyList<SiteBox> Builds, double WaterKgPerM2, double WaterFraction, double FromM)
{
    /// <summary>Orbit marks dark patches too, for the black sand hunt.</summary>
    public bool Dark { get; init; }
}

/// <summary>One hidden water deposit in sim metres: its family as the design names it ("icy regolith" near, dug and hauled; "buried
/// glacier" far, a drill outpost later), the old generator's type, and the old record (map frame) for its shape.</summary>
public sealed record DepositSpot(double X, double Y, double RadiusM, string Family, string Type, double WaterFraction, double DepthM,
    double WaterKg, WaterDeposit Shape);

/// <summary>
/// Scouting (vehicles design step 2): the hidden deposits and orbital hints of one map, and the geometry of the two fog grids. A pure
/// function of the seed, the terrain and <c>data/world.json</c>, baked with the map; the explored and surveyed bits themselves are colony
/// state (Sim owns and saves them). Both grids run from the map's north-west corner: column east, row south, as the terrain's own frame.
/// </summary>
public sealed class Scouting
{
    public const string IcyRegolith = "icy regolith", BuriedGlacier = "buried glacier";
    /// <summary>The small patches near the base that an ice drill works (one patch each, once a core has proved it).</summary>
    public const string ShallowIce = "shallow ice";

    /// <summary>A dark patch seen from orbit: black sand, or only dark rock (Type). One patch for a digger each.</summary>
    public const string DarkGround = "dark patch", BlackSand = "black sand", DarkRock = "dark rock";

    readonly WorldMap _w;
    public DepositMap Map { get; }
    public IReadOnlyList<DepositSpot> Deposits { get; }
    public IReadOnlyList<HintSpot> Hints { get; }
    /// <summary>The odds a hint of each signal strength shows (weak to strong).</summary>
    public double[] SignalOdds { get; }

    public double ExploredCellM { get; }
    public double SurveyedCellM { get; }
    public int ExCols { get; }
    public int ExRows { get; }
    public int SvCols { get; }
    public int SvRows { get; }
    public double StartExploredM { get; }
    public double StartSurveyedM { get; }
    public double ColonistExploreM { get; }
    public double SurveyRadiusM { get; }
    public double SurveyTimeS { get; }
    /// <summary>The base hub (sim metres): distances and the start's reveal are from here.</summary>
    public double HubX { get; }
    public double HubY { get; }

    internal Scouting(DataSet d, WorldMap w, Terrain terrain, double hubX, double hubY, ulong seed, NearIce? near)
    {
        _w = w;
        (HubX, HubY) = (hubX, hubY);
        ExploredCellM = d.Number("fog.explored_cell", "m"); SurveyedCellM = d.Number("fog.surveyed_cell", "m");
        ExCols = (int)Math.Ceiling(w.WidthM / ExploredCellM); ExRows = (int)Math.Ceiling(w.DepthM / ExploredCellM);
        SvCols = (int)Math.Ceiling(w.WidthM / SurveyedCellM); SvRows = (int)Math.Ceiling(w.DepthM / SurveyedCellM);
        StartExploredM = d.Number("fog.start_explored", "m"); StartSurveyedM = d.Number("fog.start_surveyed", "m");
        ColonistExploreM = d.Number("fog.colonist_explore", "m");
        SurveyRadiusM = d.Number("fog.survey_radius", "m"); SurveyTimeS = d.Number("fog.survey_time", "s");

        // the old generators as they were: the ice field over the terrain, the deposits in it, the one rich sheet on the ice crater's floor
        ulong dSeed = seed + d.Get("rng_offsets.deposits").UInt64();
        var field = new IceField(IceFieldParams.FromData(d), dSeed * 0x9E3779B97F4A7C15UL, terrain);
        var p = DepositParams.FromData(d);
        Map = new DepositMap(terrain.World, p, w.MapX(hubX), w.MapY(hubY), dSeed, seed + d.Get("rng_offsets.scouted").UInt64(), field);
        double floorShare = d.Number("deposits.sheet_floor_share", "1");
        var ice = terrain.Ground.IceCrater;
        var craters = terrain.Ground.Craters.Where(c => !c.Pit).Select(c => (c.X, c.Y, c.RadiusM * floorShare)).ToList();
        Map.AddSheets(terrain.World, SheetParams.FromData(d), seed + d.Get("rng_offsets.sheets").UInt64(),
            ice == null ? null : (ice.X, ice.Y, ice.RadiusM * floorShare), craters);

        var deps = new List<DepositSpot>();
        foreach (var dep in Map.Deposits)
            deps.Add(new DepositSpot(w.SimX(dep.X), w.SimY(dep.Y), dep.RadiusM, dep.Type == DepositMap.IcySoil ? IcyRegolith : BuriedGlacier,
                dep.Type, dep.WaterFraction, dep.DepthM, dep.WaterKg, dep));
        Deposits = deps;

        // honest odds: each hint shows a signal strength drawn from the real or the false weights; the label is the chance a hint of
        // that strength is real, over the expected counts (Bayes), so across maps a "65%" hint is real about 65% of the time
        var real = Norm(d.Get("deposits.hint_signal_real").Numbers("1")); var fals = Norm(d.Get("deposits.hint_signal_false").Numbers("1"));
        if (real.Length != fals.Length || real.Length == 0) throw new DataException($"{d.File}: deposits.hint_signal_real and hint_signal_false need the same length.");
        var sp = SheetParams.FromData(d);
        double expectReal = (p.SoilCountMin + p.SoilCountMax + p.DenseCountMin + p.DenseCountMax + sp.CountMin + sp.CountMax) / 2.0;
        double expectFalse = p.FalseHints;
        SignalOdds = new double[real.Length];
        for (int b = 0; b < real.Length; b++)
            SignalOdds[b] = expectReal * real[b] / Math.Max(1e-12, expectReal * real[b] + expectFalse * fals[b]);
        var rng = new SplitMix64(seed + d.Get("rng_offsets.hints").UInt64());
        var hints = new List<HintSpot>();
        foreach (var h in Map.Hints)
        {
            var weights = h.DepositId is null ? fals : real;
            double u = rng.Uniform(0, 1), acc = 0;
            int b = weights.Length - 1;
            for (int k = 0; k < weights.Length; k++) { acc += weights[k]; if (u < acc) { b = k; break; } }
            int di = h.DepositId is int id ? deps.FindIndex(x => x.Shape.Id == id) : -1;
            hints.Add(new HintSpot(h.Id, w.SimX(h.X), w.SimY(h.Y), h.RadiusM, SignalOdds[b], di));
        }
        if (near != null) AddNear(d, near, seed, deps, hints);
        if (near is { Dark: true }) AddDark(d, near, seed, deps, hints);
        Hints = hints;
    }

    /// <summary>The size of a drill's patch on a find near the base (m), 0 where there are none.</summary>
    public double NearPatchW { get; private set; }
    public double NearPatchD { get; private set; }

    /// <summary>The first ice (Ivo, 2026-12-26: a white patch by the front door is "almost too convenient"): a few small circles round the base that orbit marks as maybes, one or
    /// two of them with ice under them, on ground a drill can stand on and the base's cables reach. Drawn after all the rest, from a stream of their own, so a map without them is as it was.</summary>
    void AddNear(DataSet d, NearIce near, ulong seed, List<DepositSpot> deps, List<HintSpot> hints)
    {
        double N(string k, string unit) => d.Number("deposits.near_" + k, unit);
        var rng = new SplitMix64(seed + d.Get("rng_offsets.near_ice").UInt64());
        int count = d.Get("deposits.near_count").Int32(), min = d.Get("deposits.near_real_min").Int32(), max = d.Get("deposits.near_real_max").Int32();
        int real = min + (int)Math.Min(max - min, Math.Floor(rng.Uniform(0, max - min + 1)));
        double from = near.FromM > 0 ? near.FromM : N("distance_min", "m"), to = N("distance_max", "m"), reach = N("reach", "m"), clear = N("clear", "m"), apart = N("apart", "deg") * Math.PI / 180;
        double core = N("radius", "m"), radius = N("hint_radius", "m"), error = N("hint_error", "m");
        (NearPatchW, NearPatchD) = (N("patch_w", "m"), N("patch_d", "m"));
        var weightsReal = Norm(d.Get("deposits.hint_signal_real").Numbers("1")); var weightsFalse = Norm(d.Get("deposits.hint_signal_false").Numbers("1"));
        double Gap(double x, double y) => near.Builds.Min(b => Math.Sqrt(Sq(Math.Max(0, Math.Max(b.X0 - x, x - b.X1))) + Sq(Math.Max(0, Math.Max(b.Y0 - y, y - b.Y1)))));
        static double Sq(double v) => v * v;
        var turns = new List<double>();
        var made = new List<HintSpot>();
        for (int k = 0; k < count; k++)
        {
            bool ice = k < real;
            // the best of the spots drawn: rocks and slopes count against it, and a spot on the same side of the base as another only when there is no other
            (double X, double Y, double A) best = default; double least = double.MaxValue;
            for (int t = 0; t < 400; t++)
            {
                double r = rng.Uniform(from, to), a = rng.Uniform(0, 2 * Math.PI), x = HubX + r * Math.Cos(a), y = HubY + r * Math.Sin(a), gap = Gap(x, y);
                double bad = Rough(x, y, NearPatchW, NearPatchD);
                if (gap > reach) bad += ice ? 100 + gap : 0;
                if (gap < clear) bad += 100 + clear - gap;
                foreach (double o in turns) if (Math.Abs(Math.IEEERemainder(a - o, 2 * Math.PI)) is var turn && turn < apart) bad += 10 * (1 + apart - turn);
                if (bad < least) (best, least) = ((x, y, a), bad);
                if (least <= 0) break;
            }
            turns.Add(best.A);
            int index = -1;
            if (ice)
            {
                var shape = new WaterDeposit(Map.Deposits.Count + 1, _w.MapX(best.X), _w.MapY(best.Y), core * 1.5 + 1, DepositMap.IcySoil, near.WaterFraction, 0, near.WaterKgPerM2 * NearPatchW * NearPatchD)
                    { ShapeSeed = rng.NextU64(), CoreM = core, Warp = 0.12 };
                Map.Add(shape);
                index = deps.Count;
                deps.Add(new DepositSpot(best.X, best.Y, shape.RadiusM, ShallowIce, shape.Type, shape.WaterFraction, shape.DepthM, shape.WaterKg, shape));
            }
            // orbit is off by a little, and shows a signal: honest odds, as the far hints have
            double off = error * Math.Sqrt(rng.Uniform(0, 1)), way = rng.Uniform(0, 2 * Math.PI), u = rng.Uniform(0, 1), acc = 0;
            var weights = ice ? weightsReal : weightsFalse;
            int b = weights.Length - 1;
            for (int q = 0; q < weights.Length; q++) { acc += weights[q]; if (u < acc) { b = q; break; } }
            double expect = (min + max) / 2.0, odds = expect * weightsReal[b] / Math.Max(1e-12, expect * weightsReal[b] + (count - expect) * weightsFalse[b]);
            made.Add(new HintSpot(0, best.X + off * Math.Cos(way), best.Y + off * Math.Sin(way), radius, odds, index) { Near = true });
        }
        int id = hints.Count == 0 ? 0 : hints.Max(h => h.Id);
        foreach (var h in made.OrderBy(h => h.X)) hints.Add(h with { Id = ++id });   // told apart by where they are, not by which was drawn first
    }

    /// <summary>The dark patches orbit sees round a new colony (Ivo, 2027-01-01): most are black sand, the others only dark rock, and one at least is real. They lie clear of the circles
    /// that may hold ice, and a stream of their own draws them, so nothing else on the map moves.</summary>
    void AddDark(DataSet d, NearIce near, ulong seed, List<DepositSpot> deps, List<HintSpot> hints)
    {
        double N(string k, string unit) => d.Number("deposits.dark_" + k, unit);
        var rng = new SplitMix64(seed + d.Get("rng_offsets.dark").UInt64());
        int count = d.Get("deposits.dark_count").Int32(); double share = N("real_share", "1"), from = N("distance_min", "m"), to = N("distance_max", "m"), reach = N("reach", "m"), clear = N("clear", "m"), core = N("radius", "m");
        static double Sq(double v) => v * v;
        double Gap(double x, double y) => near.Builds.Min(b => Math.Sqrt(Sq(Math.Max(0, Math.Max(b.X0 - x, x - b.X1))) + Sq(Math.Max(0, Math.Max(b.Y0 - y, y - b.Y1)))));
        var real = new bool[count];
        for (int k = 0; k < count; k++) real[k] = rng.Uniform(0, 1) < share;
        if (!real.Contains(true)) real[count - 1] = true;
        var spots = new List<(double X, double Y)>();
        for (int k = 0; k < count; k++)
        {
            (double X, double Y) best = default; double least = double.MaxValue;
            for (int t = 0; t < 400; t++)
            {
                double r = rng.Uniform(from, to), a = rng.Uniform(0, 2 * Math.PI), x = HubX + r * Math.Cos(a), y = HubY + r * Math.Sin(a), gap = Gap(x, y);
                double bad = Rough(x, y, NearPatchW, NearPatchD) + (gap > reach ? 100 + gap : 0) + (gap < clear ? 100 + clear - gap : 0);
                foreach (var h in hints) if (h.Near && Math.Sqrt(Sq(h.X - x) + Sq(h.Y - y)) is var ice && ice < h.RadiusM + core * 1.5 + 10) bad += 50 + h.RadiusM;
                foreach (var o in spots) if (Math.Sqrt(Sq(o.X - x) + Sq(o.Y - y)) is var other && other < 4 * core) bad += 50;
                if (bad < least) (best, least) = ((x, y), bad);
                if (least <= 0) break;
            }
            spots.Add(best);
            string type = real[k] ? BlackSand : DarkRock;
            var shape = new WaterDeposit(Map.Deposits.Count + 100 + k, _w.MapX(best.X), _w.MapY(best.Y), core * 1.5 + 1, type, 0, 0, 0) { ShapeSeed = rng.NextU64(), CoreM = core, Warp = 0.3 };   // not on the ice map: there is no water in it
            deps.Add(new DepositSpot(best.X, best.Y, shape.RadiusM, DarkGround, type, 0, 0, 0, shape));
        }
    }

    /// <summary>How bad a w x h m patch round a point is to stand on: the share of its cells in rocks, and how far its steepest one is past a gentle slope.</summary>
    double Rough(double x, double y, double w, double h)
    {
        int cells = 0, rocks = 0; double steep = 0;
        for (double oy = -h / 2; oy <= h / 2; oy += _w.CellM)
            for (double ox = -w / 2; ox <= w / 2; ox += _w.CellM)
            {
                int i = (int)Math.Floor(_w.MapX(x + ox) / _w.CellM), j = (int)Math.Floor(_w.MapY(y + oy) / _w.CellM);
                if (i < 0 || j < 0 || i >= _w.W || j >= _w.D) return 1000;
                int c = i + j * _w.W;
                cells++;
                if (_w.Kind[c] >= (byte)GroundKind.Boulder) rocks++;
                steep = Math.Max(steep, _w.Slope[c] / 4.0);
            }
        return 20.0 * rocks / Math.Max(1, cells) + Math.Max(0, steep - _w.Slopes.BuildMaxDeg / 2);
    }

    /// <summary>Is a hint done with: its deposit found, its circle surveyed on foot (the far ones; near the base boots go everywhere, so a circle there waits for the radar), or enough of it under a radar strip?</summary>
    public bool Settled(HintSpot h, ulong[] surveyed, ulong[] radar, ISet<int> foundDeposits, double doneShare, double radarDoneShare)
        => h.DepositIndex >= 0 && foundDeposits.Contains(h.DepositIndex) || !h.Near && HintSurveyed(surveyed, h) >= doneShare || radar.Length > 0 && HintSurveyed(radar, h) >= radarDoneShare;

    static double[] Norm(double[] v)
    {
        double s = v.Sum();
        return s > 0 ? v.Select(x => x / s).ToArray() : v;
    }

    // ---- the grids

    public int ExploredBits => ExCols * ExRows;
    public int SurveyedBits => SvCols * SvRows;

    /// <summary>The explored cell under a point (sim metres), or -1 off the map.</summary>
    public int ExploredCell(double x, double y) => CellOf(x, y, ExploredCellM, ExCols, ExRows);
    public int SurveyedCell(double x, double y) => CellOf(x, y, SurveyedCellM, SvCols, SvRows);

    int CellOf(double x, double y, double cell, int cols, int rows)
    {
        int i = (int)Math.Floor(_w.MapX(x) / cell), j = (int)Math.Floor(_w.MapY(y) / cell);
        return i < 0 || j < 0 || i >= cols || j >= rows ? -1 : i + j * cols;
    }

    /// <summary>A surveyed cell's centre (sim metres).</summary>
    public (double X, double Y) SurveyedCentre(int c) => (_w.SimX((c % SvCols + 0.5) * SurveyedCellM), _w.SimY((c / SvCols + 0.5) * SurveyedCellM));

    public static bool Has(ulong[] bits, int c) => c >= 0 && (bits[c >> 6] & (1UL << (c & 63))) != 0;

    /// <summary>Sets the bits of every cell whose centre lies within r of (x, y); calls onNew for each newly set one. Returns how many.</summary>
    public int Disc(ulong[] bits, bool surveyed, double x, double y, double r, Action<int>? onNew = null)
    {
        double cell = surveyed ? SurveyedCellM : ExploredCellM;
        int cols = surveyed ? SvCols : ExCols, rows = surveyed ? SvRows : ExRows;
        double mx = _w.MapX(x), my = _w.MapY(y);
        int i0 = Math.Max(0, (int)Math.Floor((mx - r) / cell)), i1 = Math.Min(cols - 1, (int)Math.Floor((mx + r) / cell));
        int j0 = Math.Max(0, (int)Math.Floor((my - r) / cell)), j1 = Math.Min(rows - 1, (int)Math.Floor((my + r) / cell));
        int n = 0;
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                double cx = (i + 0.5) * cell - mx, cy = (j + 0.5) * cell - my;
                if (cx * cx + cy * cy > r * r) continue;
                int c = i + j * cols;
                ulong bit = 1UL << (c & 63);
                if ((bits[c >> 6] & bit) != 0) continue;
                bits[c >> 6] |= bit; n++;
                onNew?.Invoke(c);
            }
        return n;
    }

    /// <summary>The deposit of a family (IcyRegolith, BuriedGlacier) whose shape holds the point (sim metres), the first by index; -1 if none.</summary>
    public int DepositAt(double x, double y, string family)
    {
        int c = SurveyedCell(x, y);
        if (c < 0) return -1;
        for (int k = 0; k < Deposits.Count; k++)
        {
            var d = Deposits[k];
            if (d.Family != family || (d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y) > d.RadiusM * d.RadiusM) continue;
            if (DepositInCell(k, c)) return k;
        }
        return -1;
    }

    double[] _across = Array.Empty<double>();
    /// <summary>How far across the line round deposit k is (m), as the map draws it: the mean of its two widths.</summary>
    public double AcrossM(int k)
    {
        if (_across.Length != Deposits.Count) _across = new double[Deposits.Count];
        if (_across[k] > 0) return _across[k];
        var at = DepositMap.Edges(Deposits[k].Shape).SelectMany(l => l).ToList();
        return _across[k] = at.Count == 0 ? 2 * Deposits[k].RadiusM : (at.Max(p => p.X) - at.Min(p => p.X) + at.Max(p => p.Y) - at.Min(p => p.Y)) / 2;
    }

    /// <summary>Whether deposit k shows in a surveyed cell (its shape reaches the cell's centre).</summary>
    public bool DepositInCell(int k, int c)
    {
        var dep = Deposits[k].Shape;
        double mx = (c % SvCols + 0.5) * SurveyedCellM, my = (c / SvCols + 0.5) * SurveyedCellM;
        return DepositMap.Shape(dep, mx, my) > 0.02;
    }

    /// <summary>The share of a hint's circle that is surveyed (cell centres inside it).</summary>
    public double HintSurveyed(ulong[] surveyed, HintSpot h)
    {
        double mx = _w.MapX(h.X), my = _w.MapY(h.Y), r = h.RadiusM, cell = SurveyedCellM;
        int i0 = Math.Max(0, (int)Math.Floor((mx - r) / cell)), i1 = Math.Min(SvCols - 1, (int)Math.Floor((mx + r) / cell));
        int j0 = Math.Max(0, (int)Math.Floor((my - r) / cell)), j1 = Math.Min(SvRows - 1, (int)Math.Floor((my + r) / cell));
        int all = 0, done = 0;
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                double cx = (i + 0.5) * cell - mx, cy = (j + 0.5) * cell - my;
                if (cx * cx + cy * cy > r * r) continue;
                all++;
                if (Has(surveyed, i + j * SvCols)) done++;
            }
        return all == 0 ? 0 : done / (double)all;
    }

    /// <summary>How far a vehicle at (vx, vy) has to reach for the nearest orbital hint not yet settled, its whole circle in it (m): SurveyLoop has a loop from
    /// that reach on. Infinity: none is left.</summary>
    public double OpenHintReach(ulong[] surveyed, ulong[] radar, ISet<int> foundDeposits, double vx, double vy, double doneShare, double radarDoneShare)
    {
        double best = double.PositiveInfinity;
        foreach (var h in Hints)
        {
            double reach = Math.Sqrt((h.X - vx) * (h.X - vx) + (h.Y - vy) * (h.Y - vy)) + h.RadiusM;
            if (reach >= best || Settled(h, surveyed, radar, foundDeposits, doneShare, radarDoneShare)) continue;
            best = reach;
        }
        return best;
    }

    /// <summary>The survey loop the Survey button, HALE-9's samples button and a vehicle that keeps surveying take for a vehicle at (vx, vy): three points round the nearest
    /// orbital hint not yet settled (its deposit found, doneShare of its circle surveyed on foot, or radarDoneShare under a radar strip),
    /// with its whole circle within reachM. Null when no hint is left in reach. A few sums a hint: on a button press, or every survey_look_h for a vehicle that keeps surveying.</summary>
    /// The first loop of all (no radar strip on the map yet) goes to the nearest hint with ice under it, and its last point lies on the ice: a new player's
    /// first survey never comes home with nothing (Ivo and Claude, 2026-12-25). After that the odds on the hints are honest.
    /// <param name="past">Pass over the nearest this many.</param>
    public List<(double X, double Y)>? SurveyLoop(ulong[] surveyed, ulong[] radar, ISet<int> foundDeposits, double vx, double vy, double reachM, double doneShare, double radarDoneShare, int past = 0)
    {
        HintSpot? best = null; double bd = double.MaxValue;
        bool first = Array.TrueForAll(radar, x => x == 0) && !Hints.Any(h => h.Near);   // the circles near the base are a real hunt: the nearest first, ice or no ice
        if (first && Hints.Where(h => h.DepositIndex >= 0 && Deposits[h.DepositIndex].Family == IcyRegolith && !foundDeposits.Contains(h.DepositIndex) && HintSurveyed(surveyed, h) < doneShare)
            .Select(h => (H: h, D: Math.Sqrt((h.X - vx) * (h.X - vx) + (h.Y - vy) * (h.Y - vy)))).Where(q => q.D + q.H.RadiusM <= reachM).OrderBy(q => q.D).Skip(past).Select(q => q.H).FirstOrDefault() is { } sure)
        {
            var ice = Deposits[sure.DepositIndex];
            var loop = Round(sure, vx, vy, false);
            loop[^1] = (ice.X, ice.Y);
            return loop;
        }
        foreach (var h in past == 0 ? Hints : (IEnumerable<HintSpot>)Hints.OrderBy(h => (h.X - vx) * (h.X - vx) + (h.Y - vy) * (h.Y - vy)))
        {
            double d = Math.Sqrt((h.X - vx) * (h.X - vx) + (h.Y - vy) * (h.Y - vy));
            if (d + h.RadiusM > reachM || d >= bd) continue;
            if (Settled(h, surveyed, radar, foundDeposits, doneShare, radarDoneShare)) continue;
            if (past-- > 0) continue;
            bd = d; best = h;
        }
        if (best is not { } hint) return null;
        return Round(hint, vx, vy, radar.Length > 0 && HintSurveyed(radar, hint) > 0);
    }

    /// <summary>The loop round one given hint, from (vx, vy).</summary>
    public List<(double X, double Y)>? LoopRound(int hintId, ulong[] radar, double vx, double vy)
        => Hints.FirstOrDefault(h => h.Id == hintId) is { } hint ? Round(hint, vx, vy, radar.Length > 0 && HintSurveyed(radar, hint) > 0) : null;

    static List<(double X, double Y)> Round(HintSpot hint, double vx, double vy, bool again)
    {
        var pts = new List<(double X, double Y)>(3);
        for (int k = 0; k < 3; k++)
        {
            // ground a strip already covers partly: a tighter loop the other way round, or it would drive the same tracks again
            double a = Math.Atan2(vy - hint.Y, vx - hint.X) + Math.PI * (0.5 + k * 0.5) * (again ? -1 : 1), r = again ? 0.35 : 0.6;
            pts.Add((hint.X + Math.Cos(a) * hint.RadiusM * r, hint.Y + Math.Sin(a) * hint.RadiusM * r));
        }
        return pts;
    }
}
