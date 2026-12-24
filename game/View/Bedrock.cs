using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// Where the plain's bedrock lies open (data/stones.json, bedrock): a few flat pale slabs the wind has swept, and an apron round each of the map's own rock knobs. A look only: the
/// ground is as high, as steep and as good to build on as it was. Drawn from the map's seed; ground.gdshader breaks it up with the haul road's own rock, the ground mesh carries how
/// far inside a slab each corner is. Map metres.
/// </summary>
public sealed class Bedrock
{
    readonly record struct Slab(float X, float Z, float Long, float Wide, float C, float S, ulong Own);
    const float CellM = 100;
    readonly Dictionary<(int, int), List<Slab>> _cells = new();
    readonly float _soft;

    public Bedrock(StoneRules rules, WorldMap map)
    {
        var q = rules.Bed; _soft = q.Soft;
        var rng = new SplitMix64(ViewStyle.PebbleSeed ^ (ulong)map.Seed ^ 0xBED);
        void Put(double x, double z, double size, double narrow, double turn, ulong own)
        {
            var s = new Slab((float)x, (float)z, (float)size, (float)(size * narrow), MathF.Cos((float)turn), MathF.Sin((float)turn), own);
            float reach = 1.6f * s.Long;
            for (int j = (int)MathF.Floor((s.Z - reach) / CellM); j <= (int)MathF.Floor((s.Z + reach) / CellM); j++)
                for (int i = (int)MathF.Floor((s.X - reach) / CellM); i <= (int)MathF.Floor((s.X + reach) / CellM); i++)
                    (_cells.TryGetValue((i, j), out var list) ? list : _cells[(i, j)] = new()).Add(s);
        }
        for (int left = (int)(q.PerKm2 * map.WidthM * map.DepthM / 1e6); left > 0; left--)
        {
            double x = rng.Uniform(0, map.WidthM), z = rng.Uniform(0, map.DepthM), u = rng.Uniform(0, 1), size = q.MinM + (q.MaxM - q.MinM) * u * u, narrow = rng.Uniform(q.NarrowFrom, q.NarrowTo), turn = rng.Uniform(0, Math.Tau);
            ulong own = rng.NextU64();
            double sx = map.SimX(x), sy = map.SimY(z);
            // on open, fairly level ground: a slab across a crater's rim or a scarp would look painted on
            bool open = map.KindAt(sx, sy) == GroundKind.Open;
            for (int k = 0; k < 8 && open; k++)
            {
                double ax = sx + 0.8 * size * Math.Cos(k * Math.Tau / 8), ay = sy + 0.8 * size * Math.Sin(k * Math.Tau / 8);
                open = map.KindAt(ax, ay) is GroundKind.Open or GroundKind.Boulder && map.SlopeDegAt(ax, ay) < q.SteepestDeg;
            }
            if (open) Put(x, z, size, narrow, turn, own);
        }
        foreach (var o in map.Terrain.Ground.Outcrops) Put(o.X, o.Y, o.RadiusM * q.Apron, 0.85, (o.Noise % 628) / 100.0, o.Noise);
    }

    /// <summary>How far inside a slab this place is: 0 off it, 0.5 its edge, 1 well inside.</summary>
    public float At(float x, float z)
    {
        if (!_cells.TryGetValue(((int)MathF.Floor(x / CellM), (int)MathF.Floor(z / CellM)), out var list)) return 0;
        float most = 0;
        foreach (var s in list)
        {
            float dx = x - s.X, dz = z - s.Z, u = (dx * s.C + dz * s.S) / s.Long, v = (dz * s.C - dx * s.S) / s.Wide, d = MathF.Sqrt(u * u + v * v);
            if (d > 1.6f) continue;
            float a = MathF.Atan2(v, u) + s.Own % 628 / 100f;
            d *= 1 + 0.16f * MathF.Sin(2 * a + 1) + 0.11f * MathF.Sin(3 * a + s.Own % 7) + 0.07f * MathF.Sin(5 * a + s.Own % 11);   // lobed, no two alike
            most = MathF.Max(most, Math.Clamp(0.5f + (1 - d) / _soft, 0, 1));
        }
        return most;
    }
}
