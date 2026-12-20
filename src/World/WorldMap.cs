using System.Diagnostics;
using System.Globalization;
using MarsColony.Data;

namespace MarsColony.World;

/// <summary>A box in sim metres (x east, y north): a site's buildings and ground patches.</summary>
public readonly record struct SiteBox(double X0, double Y0, double X1, double Y1);

/// <summary>
/// The map of one game (World layer): the old game's generators (<see cref="Terrain"/> with its <see cref="Ground"/> obstacles and its
/// <see cref="Relief"/>) drawn from the seed, then baked once onto a grid of <see cref="CellM"/> cells: the height, the ground kind and
/// the slope of every cell. Nothing changes after the bake and nothing is saved but the seed; the sim and the view read the arrays.
///
/// Frames: the sim's metres (x east, y north, the first site's origin at 0,0) and the generators' map frame (x east, y south from the
/// map's north-west corner): <c>mx = x - <see cref="X0"/></c>, <c>my = <see cref="Y1"/> - y</c>. Cell (i, j) covers map metres
/// [i, i+1) x [j, j+1) times the cell: row j runs west to east, rows go north to south.
/// </summary>
public sealed class WorldMap
{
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

    /// <summary>The flat build zone in sim metres: nothing generated on it, height 0.</summary>
    public SiteBox Flat { get; }

    public double WalkMaxDeg { get; }
    public double RoverMaxDeg { get; }
    public double BuildMaxDeg { get; }
    /// <summary>The steepest ground a dig site may stand on out in the field (terrain.slopes.dig_max): no levelled pad, the robot works the slope.</summary>
    public double DigMaxDeg { get; }
    public double BakeMs { get; private set; }
    /// <summary>The hidden deposits, the orbital hints and the fog grids' geometry (Scouting.cs).</summary>
    public Scouting Scout { get; private set; } = null!;

    /// <summary>Bytes the baked arrays hold.</summary>
    public long Bytes => Height.LongLength * 4 + Kind.LongLength + Slope.LongLength + Rubble.LongLength;

    public static ulong DefaultSeed(DataSet d) => d.Get("world.default_seed").UInt64();

    WorldMap(ulong seed, Terrain terrain, double x0, double y1, double cell, int w, int d, float[] h, byte[] k, byte[] s, bool[] rubble, SiteBox flat,
        double walk, double rover, double build, double dig, double ms)
    {
        (Seed, Terrain, X0, Y1, CellM, W, D, Height, Kind, Slope, Rubble, Flat) = (seed, terrain, x0, y1, cell, w, d, h, k, s, rubble, flat);
        (WalkMaxDeg, RoverMaxDeg, BuildMaxDeg, DigMaxDeg, BakeMs) = (walk, rover, build, dig, ms);
    }

    /// <summary>Draws and bakes the map for a seed round the colony's sites (each a box in sim metres; the first holds the base).</summary>
    public static WorldMap Bake(DataSet d, ulong seed, IReadOnlyList<SiteBox> sites)
    {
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
        var gp = d.Has("terrain.ground.enabled") ? GroundParams.FromData(d) : GroundParams.Off;
        var first = sites[0];
        (double X, double Y) anchor = ((first.X0 + first.X1) / 2 - x0, y1 - (first.Y0 + first.Y1) / 2);
        var setup = new GroundSetup(gp, seed + d.Get("rng_offsets.ground").UInt64(), [], anchor, null)
        {
            Relief = ReliefParams.FromData(d),
            ReliefSeed = seed + d.Get("rng_offsets.relief").UInt64(),
        };
        var terrain = new Terrain(world, tp, seed + d.Get("rng_offsets.terrain").UInt64(), setup);

        // heights and rubble (the old bake, parallel and per cell, so the threads never change a result); then the flat zone pressed flat
        var (h, rubble) = terrain.Bake(w, dd, cell);
        var kind = terrain.Ground.Rasterize(w, dd, cell);
        Parallel.For(0, dd, j =>
        {
            for (int i = 0; i < w; i++)
            {
                int c = i + j * w;
                double mx = (i + 0.5) * cell, my = (j + 0.5) * cell;
                double zw = terrain.ZoneWeight(mx, my);
                h[c] = (float)(h[c] * zw);
                if (zw < 1) rubble[c] = false;   // no rubble where the flat zone fades out
                if (zw <= 0) { kind[c] = (byte)GroundKind.Open; continue; }
                if (rubble[c] && kind[c] < (byte)GroundKind.Boulder) kind[c] = (byte)GroundKind.Boulder;   // talus and rock fields block as boulders do
            }
        });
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
        var map = new WorldMap(seed, terrain, x0, y1, cell, w, dd, h, kind, slope, rubble, new SiteBox(fx0, fy0, fx1, fy1),
            d.Number("terrain.slopes.walk_max", "deg"), d.Number("terrain.slopes.rover_max", "deg"), d.Number("terrain.slopes.build_max", "deg"), d.Number("terrain.slopes.dig_max", "deg"), 0);
        // the hidden deposits and orbital hints (step 2), from the same seed and the terrain just drawn
        map.Scout = new Scouting(d, map, terrain, (first.X0 + first.X1) / 2, (first.Y0 + first.Y1) / 2, seed);
        map.BakeMs = sw.Elapsed.TotalMilliseconds;
        return map;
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

    /// <summary>Why a building's box (sim metres) can't stand here, or null. Step 1 of the vehicles design: building stays on the flat
    /// zone until levelled pads come (design step 4), so the words say so; on the flat zone nothing is generated, so nothing else can be in the way.</summary>
    public string? BuildProblem(double x0, double y0, double x1, double y1)
    {
        if (x0 >= Flat.X0 && x1 <= Flat.X1 && y0 >= Flat.Y0 && y1 <= Flat.Y1) return null;
        var worst = GroundKind.Open;
        double steep = 0;
        for (double y = y0 + CellM / 2; y < y1; y += CellM)
            for (double x = x0 + CellM / 2; x < x1; x += CellM)
            {
                var k = KindAt(x, y);
                if (k > worst) worst = k;
                steep = Math.Max(steep, SlopeDegAt(x, y));
            }
        if (worst >= GroundKind.Rock) return Ground.Reason(worst);
        if (steep > BuildMaxDeg) return string.Create(CultureInfo.InvariantCulture, $"too steep: the ground slopes {steep:0} deg");
        return "off the flat build ground: levelled pads come later";
    }

    /// <summary>Why a dig site's box (sim metres) can't stand here, or null: out in the field it needs no pad, only ground clear of rocks, rims
    /// and pits and no steeper than <see cref="DigMaxDeg"/> (vehicles design: a minimal rule for dig sites; levelled pads stay for step 4).</summary>
    public string? DigProblem(double x0, double y0, double x1, double y1)
    {
        if (x0 >= Flat.X0 && x1 <= Flat.X1 && y0 >= Flat.Y0 && y1 <= Flat.Y1) return null;
        var worst = GroundKind.Open;
        double steep = 0;
        for (double y = y0 + CellM / 2; y < y1; y += CellM)
            for (double x = x0 + CellM / 2; x < x1; x += CellM)
            {
                if (CellAt(x, y) < 0) return "off the map";
                var k = KindAt(x, y);
                if (k > worst) worst = k;
                steep = Math.Max(steep, SlopeDegAt(x, y));
            }
        if (worst >= GroundKind.Rock) return Ground.Reason(worst);
        if (steep > DigMaxDeg) return string.Create(CultureInfo.InvariantCulture, $"too steep to dig: the ground slopes {steep:0} deg (a dig site works up to {DigMaxDeg:0})");
        return null;
    }

    /// <summary>Counts for the bench line: boulders, blocked cells (walk), steep cells.</summary>
    public (int Boulders, int Craters, double BlockedShare) Stats()
    {
        int blocked = 0;
        for (int c = 0; c < Kind.Length; c++) if (WalkBlockedCell(c)) blocked++;
        return (Terrain.Boulders.Count + Terrain.Ground.Boulders.Count, Terrain.Craters.Count + Terrain.Ground.Craters.Count, blocked / (double)Kind.Length);
    }
}
