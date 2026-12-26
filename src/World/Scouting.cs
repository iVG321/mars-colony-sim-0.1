using MarsColony.Data;

namespace MarsColony.World;

/// <summary>One orbital hint as the player sees it, in sim metres (x east, y north): a fuzzy circle and the honest odds
/// that ice lies under it. DepositIndex is the deposit under it (an index into <see cref="Scouting.Deposits"/>),
/// or -1 for a false hint; the view never shows it until the ground is surveyed.</summary>
public sealed record HintSpot(int Id, double X, double Y, double RadiusM, double Odds, int DepositIndex);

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

    internal Scouting(DataSet d, WorldMap w, Terrain terrain, double hubX, double hubY, ulong seed)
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
        Hints = hints;
    }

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
            if (reach >= best || h.DepositIndex >= 0 && foundDeposits.Contains(h.DepositIndex) || HintSurveyed(surveyed, h) >= doneShare || radar.Length > 0 && HintSurveyed(radar, h) >= radarDoneShare) continue;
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
        bool first = Array.TrueForAll(radar, x => x == 0);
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
            if (h.DepositIndex >= 0 && foundDeposits.Contains(h.DepositIndex)) continue;
            if (HintSurveyed(surveyed, h) >= doneShare) continue;
            if (radar.Length > 0 && HintSurveyed(radar, h) >= radarDoneShare) continue;
            if (past-- > 0) continue;
            bd = d; best = h;
        }
        if (best is not { } hint) return null;
        return Round(hint, vx, vy, radar.Length > 0 && HintSurveyed(radar, hint) > 0);
    }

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
