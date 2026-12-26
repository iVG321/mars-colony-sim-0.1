using System.Diagnostics;
using System.Globalization;
using MarsColony.Data;

namespace MarsColony.World;

/// <summary>A box in sim metres (x east, y north): a site's buildings and ground patches.</summary>
public readonly record struct SiteBox(double X0, double Y0, double X1, double Y1);

/// <summary>
/// The map of one game (World layer): the old game's generators (<see cref="Terrain"/> with its <see cref="Ground"/> obstacles and its
/// <see cref="Relief"/>) drawn from the seed, then baked once onto a grid of <see cref="CellM"/> cells: the height, the ground kind and
/// the slope of every cell. Nothing changes after the bake and nothing is saved but the seed; the sim and the view read the arrays. The pads
/// the colony levels lie over it (<see cref="Land"/>).
///
/// Frames: the sim's metres (x east, y north, the first site's origin at 0,0) and the generators' map frame (x east, y south from the
/// map's north-west corner): <c>mx = x - <see cref="X0"/></c>, <c>my = <see cref="Y1"/> - y</c>. Cell (i, j) covers map metres
/// [i, i+1) x [j, j+1) times the cell: row j runs west to east, rows go north to south.
/// </summary>
public sealed class WorldMap
{
    /// <summary>A bit of the colony's seed, not of the draws: this colony stands on natural land (<see cref="StartLand"/>). Every new colony's
    /// seed carries it. Colonies saved before it have it clear, and keep the flat square start zone they were built on. Player seeds are
    /// drawn below it (Main.cs), so no old seed has it by chance.</summary>
    public const ulong NaturalStart = 1UL << 63;

    public ulong Seed { get; }
    public Terrain Terrain { get; }
    public WorldParams Params => Terrain.World;

    /// <summary>The map's west edge and north edge in sim metres.</summary>
    public double X0 { get; }
    public double Y1 { get; }
    public double WidthM => Params.WidthM;
    public double DepthM => Params.DepthM;

    public double CellM { get; }
    public int W { get; }
    public int D { get; }

    /// <summary>Per cell: height (m), ground kind (<see cref="GroundKind"/>), slope (quarter degrees, central differences).</summary>
    public float[] Height { get; }
    public byte[] Kind { get; }
    public byte[] Slope { get; }
    /// <summary>Per cell: the relief's rubble (talus and rock fields), which the view strews with rocks. Blocked like a boulder in Kind.</summary>
    public bool[] Rubble { get; }

    /// <summary>The flat build zone in sim metres: nothing generated on it, height 0. On natural land (<see cref="NaturalStart"/>) there is
    /// none: an empty box at the sites' middle.</summary>
    public SiteBox Flat { get; }

    public double WalkMaxDeg { get; }
    /// <summary>What slopes do to buildings and walkers (terrain.slopes).</summary>
    public SlopeRules Slopes { get; }
    /// <summary>How the building being placed turns by hand, and how it lines up with a neighbour (data/world.json turn_step, line_up_*).</summary>
    public TurnRules Turns { get; init; } = new(0, 0, 0, 0, 0);
    /// <summary>How people's ways bend (data/world.json walks).</summary>
    public WalkRules Walks { get; init; } = new(0, 0, 0, 0, 0, 0, 0, 0);
    public double BakeMs { get; private set; }
    /// <summary>The hidden deposits, the orbital hints and the fog grids' geometry (Scouting.cs).</summary>
    public Scouting Scout { get; private set; } = null!;

    /// <summary>Where the loose stones lie (StoneField.cs).</summary>
    public StoneField Stones { get; private set; } = null!;

    /// <summary>Bytes the baked arrays hold.</summary>
    public long Bytes => Height.LongLength * 4 + Kind.LongLength + Slope.LongLength + Rubble.LongLength;

    public static ulong DefaultSeed(DataSet d) => d.Get("world.default_seed").UInt64();

    WorldMap(ulong seed, Terrain terrain, double x0, double y1, double cell, int w, int d, float[] h, byte[] k, byte[] s, bool[] rubble, SiteBox flat,
        double walk, SlopeRules slopes, double ms)
    {
        (Seed, Terrain, X0, Y1, CellM, W, D, Height, Kind, Slope, Rubble, Flat) = (seed, terrain, x0, y1, cell, w, d, h, k, s, rubble, flat);
        (WalkMaxDeg, Slopes, BakeMs) = (walk, slopes, ms);
    }

    /// <summary>Draws and bakes the map for a colony's seed round its sites (each a box in sim metres; the first holds the base).
    /// things: the starting buildings and ground patches one by one, which the rocks near the base keep clear of. stones: data/stones.json, as text.
    /// near: this colony has to find its first ice (null: it was laid out beside the base).</summary>
    public static WorldMap Bake(DataSet d, ulong seed, IReadOnlyList<SiteBox> sites, IReadOnlyList<SiteBox> things, string stones, NearIce? near = null)
    {
        bool natural = (seed & NaturalStart) != 0;
        seed &= ~NaturalStart;
        var sw = Stopwatch.StartNew();
        if (sites.Count == 0) throw new DataException($"{d.File}: a map needs a site to sit round.");
        double margin = d.Number("world.flat_margin", "m"), edge = d.Number("world.edge_min", "m"), cell = d.Number("world.cell", "m");
        double fx0 = sites.Min(s => s.X0) - margin, fx1 = sites.Max(s => s.X1) + margin;
        double fy0 = sites.Min(s => s.Y0) - margin, fy1 = sites.Max(s => s.Y1) + margin;
        // the map: its data size, grown to keep edge_min of land round the flat zone, centred on the zone, a whole number of cells
        double wm = Math.Max(d.Number("world.width", "m"), fx1 - fx0 + 2 * edge), dm = Math.Max(d.Number("world.depth", "m"), fy1 - fy0 + 2 * edge);
        int w = (int)Math.Ceiling(wm / cell), dd = (int)Math.Ceiling(dm / cell);
        wm = w * cell; dm = dd * cell;
        double x0 = Math.Floor(((fx0 + fx1) / 2 - wm / 2) / cell) * cell, y1 = Math.Ceiling(((fy0 + fy1) / 2 + dm / 2) / cell) * cell;
        var world = new WorldParams(wm, dm, fx0 - x0, y1 - fy1, fx1 - fx0, fy1 - fy0);
        var tp = TerrainParams.FromData(d);
        var first = sites[0];
        var anchor = ((first.X0 + first.X1) / 2 - x0, y1 - (first.Y0 + first.Y1) / 2);
        var setup = new GroundSetup(GroundParams.FromData(d), seed + d.Get("rng_offsets.ground").UInt64(), anchor)
        {
            Relief = ReliefParams.FromData(d),
            ReliefSeed = seed + d.Get("rng_offsets.relief").UInt64(),
            Start = natural ? new StartLand(StartParams.From(d), seed + d.Get("rng_offsets.start").UInt64(), world, sites.Select(OnMap).ToArray(), things.Select(OnMap).ToArray(),
                d.Number("terrain.relief.scarps.clear", "m")) : null,
        };
        SiteBox OnMap(SiteBox s) => new(s.X0 - x0, y1 - s.Y1, s.X1 - x0, y1 - s.Y0);
        var terrain = new Terrain(world, tp, seed + d.Get("rng_offsets.terrain").UInt64(), setup);

        // heights and rubble (the old bake, parallel and per cell, so the threads never change a result)
        var (h, rubble) = terrain.Bake(w, dd, cell);
        var kind = terrain.Ground.Rasterize(w, dd, cell);
        if (!natural) PressFlat(terrain, h, rubble, kind, w, dd, cell);
        for (int c = 0; c < kind.Length; c++)
            if (rubble[c] && kind[c] < (byte)GroundKind.Boulder) kind[c] = (byte)GroundKind.Boulder;   // talus and rock fields block as boulders do
        var slope = new byte[w * dd];
        Parallel.For(0, dd, j =>
        {
            int ja = Math.Max(0, j - 1), jb = Math.Min(dd - 1, j + 1);
            for (int i = 0; i < w; i++)
            {
                int ia = Math.Max(0, i - 1), ib = Math.Min(w - 1, i + 1);
                double gx = (h[ib + j * w] - h[ia + j * w]) / ((ib - ia) * cell), gy = (h[i + jb * w] - h[i + ja * w]) / ((jb - ja) * cell);
                double deg = Math.Atan(Math.Sqrt(gx * gx + gy * gy)) * (180 / Math.PI);
                slope[i + j * w] = (byte)Math.Clamp(Math.Round(deg * 4), 0, 255);
            }
        });
        var map = new WorldMap(seed, terrain, x0, y1, cell, w, dd, h, kind, slope, rubble, natural ? new SiteBox((fx0 + fx1) / 2, (fy0 + fy1) / 2, (fx0 + fx1) / 2, (fy0 + fy1) / 2) : new SiteBox(fx0, fy0, fx1, fy1),
            d.Number("terrain.slopes.walk_max", "deg"), SlopeRules.From(d), 0) { Turns = TurnRules.From(d), Walks = WalkRules.From(d) };
        // the hidden deposits and orbital hints (step 2), from the same seed and the terrain just drawn
        map.Scout = new Scouting(d, map, terrain, (first.X0 + first.X1) / 2, (first.Y0 + first.Y1) / 2, seed, near);
        map.Stones = new StoneField(stones, map);
        map.BakeMs = sw.Elapsed.TotalMilliseconds;
        return map;
    }

    /// <summary>The flat start zone of the colonies before natural land: its ground pressed to height 0, the land round it fading in.</summary>
    static void PressFlat(Terrain terrain, float[] h, bool[] rubble, byte[] kind, int w, int dd, double cell)
    {
        var z = terrain.World; double margin = terrain.Params.ZoneMarginM;
        // the flat zone lies at the height of the land round it, so that land goes both up and down from it and the base does not sit in a
        // bowl or on a table: every height is counted from the mean along the zone's fading edge
        double edgeSum = 0; long edgeN = 0;
        for (int j = Math.Max(0, (int)((z.ZoneYM - margin) / cell)); j < Math.Min(dd, (int)((z.ZoneY1M + margin) / cell)); j++)
            for (int i = Math.Max(0, (int)((z.ZoneXM - margin) / cell)); i < Math.Min(w, (int)((z.ZoneX1M + margin) / cell)); i++)
                if (terrain.ZoneWeight((i + 0.5) * cell, (j + 0.5) * cell) is > 0.5 and < 1) { edgeSum += h[i + j * w]; edgeN++; }
        double level = edgeN > 0 ? edgeSum / edgeN : 0;
        Parallel.For(0, dd, j =>
        {
            for (int i = 0; i < w; i++)
            {
                int c = i + j * w;
                double zw = terrain.ZoneWeight((i + 0.5) * cell, (j + 0.5) * cell);
                h[c] = (float)((h[c] - level) * zw);
                if (zw < 1) rubble[c] = false;   // no rubble where the flat zone fades out
                if (zw <= 0) kind[c] = (byte)GroundKind.Open;
            }
        });
    }

    // ---- frames

    public double MapX(double x) => x - X0;
    public double MapY(double y) => Y1 - y;
    public double SimX(double mx) => mx + X0;
    public double SimY(double my) => Y1 - my;

    /// <summary>The cell holding a sim point, or -1 off the map.</summary>
    public int CellAt(double x, double y)
    {
        int i = (int)Math.Floor((x - X0) / CellM), j = (int)Math.Floor((Y1 - y) / CellM);
        return i < 0 || j < 0 || i >= W || j >= D ? -1 : i + j * W;
    }

    // ---- what is where (sim metres)

    /// <summary>The ground's height at a sim point (m), bilinear between cell centres; 0 off the map.</summary>
    public double HeightAt(double x, double y) => HeightAtMap(x - X0, Y1 - y);

    /// <summary>The same in map metres (the view's chunks work in them).</summary>
    public float HeightAtMap(double mx, double my)
    {
        double fx = Math.Clamp(mx / CellM - 0.5, 0, W - 1.001), fy = Math.Clamp(my / CellM - 0.5, 0, D - 1.001);
        int i = (int)fx, j = (int)fy, k = i + j * W;
        double tx = fx - i, ty = fy - j;
        double a = Height[k] + (Height[k + 1] - Height[k]) * tx, b = Height[k + W] + (Height[k + W + 1] - Height[k + W]) * tx;
        return (float)(a + (b - a) * ty);
    }

    public GroundKind KindAt(double x, double y) => CellAt(x, y) is var c and >= 0 ? (GroundKind)Kind[c] : GroundKind.Open;

    public double SlopeDegAt(double x, double y) => CellAt(x, y) is var c and >= 0 ? Slope[c] / 4.0 : 0;

    /// <summary>Inside the flat build zone.</summary>
    public bool OnFlat(double x, double y) => x >= Flat.X0 && x <= Flat.X1 && y >= Flat.Y0 && y <= Flat.Y1;

    /// <summary>A cell the crew cannot walk on: a boulder, rim, pit or outcrop, or steeper than terrain.slopes.walk_max.</summary>
    public bool WalkBlockedCell(int c) => Kind[c] >= (byte)GroundKind.Boulder || Slope[c] > WalkMaxDeg * 4;

    /// <summary>The same at a sim point (off the map: blocked, nobody walks off the edge).</summary>
    public bool WalkBlocked(double x, double y) => CellAt(x, y) is var c and >= 0 ? WalkBlockedCell(c) : true;

    // ---- rocks to clear (Land.PadFor): the generators' boulders by where they lie, indexed on first use

    const double RockBucketM = 32;
    Dictionary<(int, int), List<(double X, double Y, double D)>>? _rocks;

    /// <summary>The boulders whose middle lies in a box of sim metres grown by the biggest one's half: (x, y, diameter).</summary>
    public IEnumerable<(double X, double Y, double D)> RocksIn(double x0, double y0, double x1, double y1)
    {
        var rocks = LazyInitializer.EnsureInitialized(ref _rocks, () =>
        {
            var by = new Dictionary<(int, int), List<(double X, double Y, double D)>>();
            foreach (var b in Terrain.Ground.Boulders.Select(b => (b.X, b.Y, b.DiameterM)).Concat(Terrain.Boulders.Select(b => (b.X, b.Y, b.DiameterM))))
            {
                double x = SimX(b.X), y = SimY(b.Y);
                var key = ((int)Math.Floor(x / RockBucketM), (int)Math.Floor(y / RockBucketM));
                if (!by.TryGetValue(key, out var l)) by[key] = l = new();
                l.Add((x, y, b.DiameterM));
            }
            return by;
        });
        const double grow = 4;   // m: half the biggest boulder a crater throws
        for (int j = (int)Math.Floor((y0 - grow) / RockBucketM); j <= (int)Math.Floor((y1 + grow) / RockBucketM); j++)
            for (int i = (int)Math.Floor((x0 - grow) / RockBucketM); i <= (int)Math.Floor((x1 + grow) / RockBucketM); i++)
            {
                if (!rocks.TryGetValue((i, j), out var l)) continue;
                foreach (var r in l)
                    if (r.X + r.D / 2 > x0 && r.X - r.D / 2 < x1 && r.Y + r.D / 2 > y0 && r.Y - r.D / 2 < y1) yield return r;
            }
    }

    /// <summary>Rubble cells (talus, rock fields) under a building's shape (sim metres), not yet levelled.</summary>
    public int RubbleCells(TurnedBox box, Land land)
    {
        double x0 = box.X - box.Ex, y0 = box.Y - box.Ey, x1 = box.X + box.Ex, y1 = box.Y + box.Ey;
        int n = 0;
        int i0 = Math.Max(0, (int)Math.Floor((x0 - X0) / CellM)), i1 = Math.Min(W - 1, (int)Math.Floor((x1 - X0) / CellM));
        int j0 = Math.Max(0, (int)Math.Floor((Y1 - y1) / CellM)), j1 = Math.Min(D - 1, (int)Math.Floor((Y1 - y0) / CellM));
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
                if (Rubble[i + j * W] && (box.Square || box.Holds(X0 + (i + 0.5) * CellM, Y1 - (j + 0.5) * CellM)) && !land.Levelled(X0 + (i + 0.5) * CellM, Y1 - (j + 0.5) * CellM)) n++;
        return n;
    }

    /// <summary>Counts for the bench line: boulders, blocked cells (walk), steep cells.</summary>
    public (int Boulders, int Craters, double BlockedShare) Stats()
    {
        int blocked = 0;
        for (int c = 0; c < Kind.Length; c++) if (WalkBlockedCell(c)) blocked++;
        return (Terrain.Boulders.Count + Terrain.Ground.Boulders.Count, Terrain.Craters.Count + Terrain.Ground.Craters.Count, blocked / (double)Kind.Length);
    }
}
