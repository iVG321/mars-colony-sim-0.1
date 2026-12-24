using System.Globalization;
using MarsColony.Data;

namespace MarsColony.World;

/// <summary>Turning a building while it is placed: a step by hand (deg), how near a neighbour has to be to line up with it, and to slide level (m), and from
/// how far off the base's middle it faces that when it has no neighbour (m, 0: never).</summary>
public sealed record TurnRules(double StepDeg, double ReachM, double SlideM, double FaceM, double BendM2)
{
    public static TurnRules From(DataSet d) => new(d.Number("world.turn_step", "deg"), d.Number("world.line_up_reach", "m"), d.Number("world.line_up_slide", "m"), d.Number("world.face_reach", "m"), d.Number("world.street_bend_cost", "m2"));
}

/// <summary>What slopes do (data/world.json terrain.slopes and world.base_reach): the limits, and what levelling costs.</summary>
public sealed record SlopeRules(double BuildMaxDeg, double DigMaxDeg, double MaxReliefM, double LevelM3PerS, double RockM3PerS, double ClearMaxM, double RubbleRockM3,
    double BankTan, double ShoulderM, double TerraceStepM, double TerraceGapM, double HatchStepM, double WalkClimb, double WalkDescent, double BaseReachM)
{
    public static SlopeRules From(DataSet d)
    {
        double N(string key, string unit) => d.Number("terrain.slopes." + key, unit);
        return new SlopeRules(N("build_max", "deg"), N("dig_max", "deg"), N("pad_max_relief", "m"), N("level_rate", "m3/s"), N("rock_rate", "m3/s"), N("clear_max", "m"), N("rubble_rock", "m3"),
            Math.Tan(N("bank", "deg") * Math.PI / 180), N("shoulder", "m"), N("terrace_step", "m"), N("terrace_gap", "m"), N("hatch_step", "m"), N("walk_climb", "1"), N("walk_descent", "1"),
            d.Number("world.base_reach", "m"));
    }

    /// <summary>A walker's speed on a gradient (rise over run, + uphill) over their speed on the flat: Tobler's hiking function.</summary>
    public double WalkFactor(double grade)
    {
        double c = WalkDescent / 2;
        return Math.Exp(-WalkClimb * Math.Max(0, Math.Abs(grade + c) - c));
    }
}

/// <summary>
/// The ground as the colony has shaped it: the map (never changed) plus the pads levelled for its buildings. A pure function of the two, so
/// nothing of it is saved but each building's pad height; made again with the layout, never per tick. Under a pad and its shoulder the ground
/// is flat; past that it runs back to the land in a bank no steeper than loose soil stands (terrain.slopes.bank). Pads on the flat build zone
/// change nothing and are left out, so a colony that never leaves it pays nothing here.
/// </summary>
public sealed class Land
{
    const double BucketM = 16;
    /// <summary>How far from a pad its bank can still shape the ground (m): past it the clamp is wider than any relief a pad may have.</summary>
    const double ReachM = 14;

    public WorldMap Map { get; }
    public IReadOnlyList<LevelPad> Pads => _pads;
    readonly LevelPad[] _pads;
    readonly int[]?[] _near = Array.Empty<int[]?>();   // per 16 m square of the box round all pads: the pads that can shape it (every walk uphill asks, so no hashing)
    readonly int _bi, _bj, _bw, _bh;
    readonly double _shoulder, _bank;

    public Land(WorldMap map, IEnumerable<LevelPad> pads)
    {
        Map = map;
        (_shoulder, _bank) = (map.Slopes.ShoulderM, map.Slopes.BankTan);
        var f = map.Flat;
        _pads = pads.Where(p => p.Z != 0 || p.X0 < f.X0 || p.Y0 < f.Y0 || p.X1 > f.X1 || p.Y1 > f.Y1).ToArray();
        if (_pads.Length == 0) return;
        (_bi, _bj) = (_pads.Min(p => B(p.X0 - ReachM)), _pads.Min(p => B(p.Y0 - ReachM)));
        (_bw, _bh) = (_pads.Max(p => B(p.X1 + ReachM)) - _bi + 1, _pads.Max(p => B(p.Y1 + ReachM)) - _bj + 1);
        var lists = new List<int>?[_bw * _bh];
        for (int k = 0; k < _pads.Length; k++)
        {
            var p = _pads[k];
            for (int j = B(p.Y0 - ReachM); j <= B(p.Y1 + ReachM); j++)
                for (int i = B(p.X0 - ReachM); i <= B(p.X1 + ReachM); i++)
                {
                    (lists[i - _bi + (j - _bj) * _bw] ??= new()).Add(k);
                }
        }
        _near = Array.ConvertAll(lists, l => l?.ToArray());
    }

    static int B(double v) => (int)Math.Floor(v / BucketM);

    int[]? Near(double x, double y)
    {
        int i = B(x) - _bi, j = B(y) - _bj;
        return i < 0 || j < 0 || i >= _bw || j >= _bh ? null : _near[i + j * _bw];
    }

    static double Away(in LevelPad p, double x, double y)
    {
        if (p.Shape is { } b) return b.Away(x, y);
        double dx = Math.Max(0, Math.Max(p.X0 - x, x - p.X1)), dy = Math.Max(0, Math.Max(p.Y0 - y, y - p.Y1));
        return dx == 0 ? dy : dy == 0 ? dx : Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>The height of the ground at a sim point (m).</summary>
    public double HeightAt(double x, double y)
    {
        double h = Map.HeightAt(x, y);
        if (Near(x, y) is not { } near) return h;
        // the nearest pad has the last word: every other one first bends the land to its bank, then the nearest does
        int best = -1; double bestD = double.MaxValue;
        foreach (int k in near)
        {
            double d = Away(_pads[k], x, y);
            if (d <= bestD) { bestD = d; best = k; }   // over ground levelled for a building since gone, the one that stands has it
        }
        foreach (int k in near) if (k != best) h = Bank(_pads[k], Away(_pads[k], x, y), h);
        return Bank(_pads[best], bestD, h);
    }

    double Bank(in LevelPad p, double d, double h)
    {
        double give = Math.Max(0, d - _shoulder) * _bank, to = Math.Clamp(h, p.Z - give, p.Z + give);
        return p.Share >= 1 ? to : h + (to - h) * p.Share;
    }

    /// <summary>The same in map metres (the view's chunks work in them).</summary>
    public float HeightAtMap(double mx, double my) => _pads.Length == 0 ? Map.HeightAtMap(mx, my) : (float)HeightAt(Map.SimX(mx), Map.SimY(my));

    /// <summary>Levelled ground: under a pad or on its shoulder. Its rocks are gone and it is flat.</summary>
    public bool Levelled(double x, double y) => LevelledShare(x, y) > 0;

    /// <summary>The same with how far its levelling is: 0 untouched ground, 1 level.</summary>
    public double LevelledShare(double x, double y)
    {
        double share = 0;
        if (Near(x, y) is { } near)
            foreach (int k in near) if (_pads[k].Share > share && Away(_pads[k], x, y) <= _shoulder) share = _pads[k].Share;
        return share;
    }

    /// <summary>Ground the crew cannot walk on: the map's (<see cref="WorldMap.WalkBlocked"/>), but not where it was levelled.</summary>
    public bool WalkBlocked(double x, double y) => Map.WalkBlocked(x, y) && !Levelled(x, y);

    /// <summary>How much longer a straight walk takes than on the flat (1 on the flat): each few metres at Tobler's speed for its grade.</summary>
    public double WalkStretch(double x0, double y0, double x1, double y1)
    {
        double len = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        if (len < 1e-6 || Map.OnFlat(x0, y0) && Map.OnFlat(x1, y1)) return 1;   // the flat zone is a box: a line between two points on it stays on it
        int n = Math.Max(1, (int)Math.Ceiling(len / (2 * Map.CellM)));
        double run = len / n, sum = 0, h0 = HeightAt(x0, y0);
        for (int k = 1; k <= n; k++)
        {
            double f = k / (double)n, h = HeightAt(x0 + (x1 - x0) * f, y0 + (y1 - y0) * f);
            sum += 1 / Map.Slopes.WalkFactor((h - h0) / run);
            h0 = h;
        }
        return sum / n;
    }

    // ---- a new pad

    /// <summary>
    /// The pad a building's box needs here, or why it cannot have one. joinZ: the level of the room it docks to (hatches meet only on one
    /// level); null for a building that stands alone, which takes the mean height of its ground (what is cut fills the low side), or a
    /// neighbour's level when that is within a small step (rows of tiles make one terrace). Rocks up to clear_max are broken up and dragged
    /// off, at a cost; rims, pits, outcrops, bigger rocks and steep ground refuse.
    /// </summary>
    public (LevelWork Work, string? Why) PadFor(in TurnedBox box, double? joinZ, double maxDeg)
    {
        double x0 = box.X - box.Ex, y0 = box.Y - box.Ey, x1 = box.X + box.Ex, y1 = box.Y + box.Ey;
        var map = Map;
        var r = map.Slopes;
        var f = map.Flat;
        bool flat = x0 >= f.X0 && x1 <= f.X1 && y0 >= f.Y0 && y1 <= f.Y1;
        if (flat && (joinZ ?? 0) == 0 && _pads.Length == 0) return (default, null);
        if (map.CellAt(x0, y0) < 0 || map.CellAt(x1, y1) < 0) return (default, "off the map");
        // the ground under it, about a metre apart
        int nx = Math.Max(2, (int)Math.Ceiling(2 * box.Hx)), ny = Math.Max(2, (int)Math.Ceiling(2 * box.Hy));
        double lo = double.MaxValue, hi = double.MinValue, sum = 0, steep = 0;
        var h = new double[nx * ny];
        var worst = GroundKind.Open;
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                var (x, y) = box.World(((i + 0.5) / nx * 2 - 1) * box.Hx, ((j + 0.5) / ny * 2 - 1) * box.Hy);
                double v = h[i + j * nx] = HeightAt(x, y);
                sum += v; lo = Math.Min(lo, v); hi = Math.Max(hi, v);
                if (Levelled(x, y)) continue;
                steep = Math.Max(steep, map.SlopeDegAt(x, y));
                var k = map.KindAt(x, y);
                if (k > GroundKind.Boulder && k > worst) worst = k;
            }
        if (worst > GroundKind.Boulder) return (default, Ground.Reason(worst));
        if (steep > maxDeg) return (default, F($"too steep: the ground slopes {steep:0}°, levelling manages {maxDeg:0}°"));
        double z = joinZ ?? Terrace(box, x0, y0, x1, y1, sum / h.Length);
        if (joinZ == null && hi - lo > r.MaxReliefM)
            return (default, F($"too steep: {hi - lo:0.0} m between its high and low side, levelling manages {r.MaxReliefM:0.#} m"));
        if (joinZ != null && Math.Max(hi - z, z - lo) > r.MaxReliefM)
            return (default, hi - z > z - lo ? F($"too steep: the ground stands {hi - z:0.0} m over the floor it joins, levelling manages {r.MaxReliefM:0.#} m")
                                             : F($"too steep: the ground drops {z - lo:0.0} m under the floor it joins, levelling manages {r.MaxReliefM:0.#} m"));
        // the rocks on it and on its shoulder
        int rocks = 0; double rock = 0;
        if (!flat)
            foreach (var (bx, by, d) in map.RocksIn(x0 - r.ShoulderM, y0 - r.ShoulderM, x1 + r.ShoulderM, y1 + r.ShoulderM))
            {
                if (Levelled(bx, by) || !box.Holds(bx, by, r.ShoulderM + d / 2)) continue;
                bool under = box.Holds(bx, by, d / 2);
                if (d > r.ClearMaxM) { if (under) return (default, F($"on a {d:0.0} m boulder: the crew can clear them up to {r.ClearMaxM:0.#} m")); continue; }
                if (d < map.Terrain.Ground.Params.BoulderWalkM && !under) continue;
                rocks++; rock += RockM3(d);
            }
        if (!flat)
        {
            int cells = map.RubbleCells(box, this);
            rocks += cells; rock += cells * r.RubbleRockM3;
        }
        double cut = 0, fill = 0, cell = 4 * box.Hx * box.Hy / h.Length;
        foreach (double v in h) if (v > z) cut += (v - z) * cell; else fill += (z - v) * cell;
        double m3 = Math.Max(cut, fill);
        if (m3 < 0.05) m3 = 0;
        return (new LevelWork(z, m3, rocks, m3 / r.LevelM3PerS + rock / r.RockM3PerS), null);
    }

    /// <summary>A boulder's rock (m3): an ellipsoid as wide as it is long and 0.6 as high, a little of it in the ground.</summary>
    static double RockM3(double d) => Math.PI / 6 * 0.6 * d * d * d;

    double Terrace(in TurnedBox box, double x0, double y0, double x1, double y1, double mean)
    {
        var r = Map.Slopes;
        double best = double.MaxValue, z = mean;
        foreach (var p in _pads)
        {
            double gx = Math.Max(0, Math.Max(p.X0 - x1, x0 - p.X1)), gy = Math.Max(0, Math.Max(p.Y0 - y1, y0 - p.Y1));
            if (Math.Max(gx, gy) > r.TerraceGapM || (p.Shape != null || !box.Square) && box.GapTo(p.Shape ?? TurnedBox.Of((p.X0 + p.X1) / 2, (p.Y0 + p.Y1) / 2, (p.X1 - p.X0) / 2, (p.Y1 - p.Y0) / 2, 0)).Gap > r.TerraceGapM) continue;
            double step = Math.Abs(p.Z - mean);
            if (step <= r.TerraceStepM && step < best) { best = step; z = p.Z; }
        }
        // the edge of the flat zone is a terrace too
        var f = Map.Flat;
        bool byFlat = x1 >= f.X0 - r.TerraceGapM && x0 <= f.X1 + r.TerraceGapM && y1 >= f.Y0 - r.TerraceGapM && y0 <= f.Y1 + r.TerraceGapM;
        return byFlat && Math.Abs(mean) <= r.TerraceStepM && Math.Abs(mean) < best ? 0 : z;
    }

    static string F(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
