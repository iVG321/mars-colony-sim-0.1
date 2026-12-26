using System.Threading.Tasks;
using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// What the ground shader looks up instead of working it out on every pixel (docs/journal/ground-every-zoom.md), baked once when a colony opens.
/// The patterns: every broad patch of dust, sand and tone (17 m and up) over the map and a strip past its edge, by the shader's own noise, so the plain looks as it did; and where the wind's ripples lie.
/// The land: the map's shape and colours every 4 m, as the second level's mesh has them. The levels further out are drawn with big triangles, a small one costs the card several times
/// over, and take their light and colours from here: craters stay crisp all the way out. Both have mipmaps, so nothing in them can shimmer.
/// </summary>
public sealed class GroundSheets
{
    const int Pixels = 2048;                 // about 2.3 m a pixel
    public const int LandCells = 64;         // land pixels along a chunk: the second level's corners

    readonly ImageTexture _soil = new(), _tone = new(), _lie = new(), _look = new(), _rise = new(), _camp = new();
    readonly Vector2 _corner;
    readonly float _size;
    readonly int _landW, _landH;
    readonly byte[] _lookData;               // the vertex colour, a: how far inside open bedrock
    readonly Half[] _riseData;               // how the ground rises to the east and to the south
    readonly Vector2 _landCorner;
    Task<(Image Look, Image Rise)>? _baking;
    bool _stale;
    double _sinceS;

    public GroundSheets(StoneRules q, WorldMap map, LooseStones stones, Bedrock bed, Vector2 corner, int chunksX, int chunksY)
    {
        (_landW, _landH) = (chunksX * LandCells, chunksY * LandCells);
        _lookData = new byte[_landW * _landH * 4];
        _riseData = new Half[_landW * _landH * 2];
        _landCorner = corner;
        float past = ViewStyle.TerrainSkirtM;
        _size = Math.Max(chunksX, chunksY) * ViewStyle.TerrainChunkM + 2 * past;
        _corner = corner - new Vector2(past, past);
        Patterns(q, map, stones, bed, corner);
    }

    /// <summary>Both of them for one of the ground's materials.</summary>
    public void On(ShaderMaterial m)
    {
        m.SetShaderParameter("sheet_soil", _soil); m.SetShaderParameter("sheet_tone", _tone); m.SetShaderParameter("sheet_lie", _lie);
        m.SetShaderParameter("sheet_camp", _camp); m.SetShaderParameter("sheet_corner", _corner); m.SetShaderParameter("sheet_m", _size);
        m.SetShaderParameter("land_look", _look); m.SetShaderParameter("land_rise", _rise);
        float step = ViewStyle.TerrainChunkM / LandCells;
        // a pixel's middle is a corner of the mesh
        m.SetShaderParameter("land_corner", _landCorner - new Vector2(step / 2, step / 2)); m.SetShaderParameter("land_m", new Vector2(_landW, _landH) * step);
    }

    // ---- the patterns --------------------------------------------------------------------------------------------------

    // the shader's own hash() and noise(), so its patterns stay where they were
    static float Fract(float v) => v - MathF.Floor(v);
    static float Hash(float x, float y)
    {
        float a = Fract(x * 0.1031f), b = Fract(y * 0.1031f), c = a, d = a * (b + 33.33f) + b * (c + 33.33f) + c * (a + 33.33f);
        return Fract((a + d + b + d) * (c + d));
    }
    static float Noise(float x, float y)
    {
        float i = MathF.Floor(x), j = MathF.Floor(y), u = x - i, v = y - j;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        return Mathf.Lerp(Mathf.Lerp(Hash(i, j), Hash(i + 1, j), u), Mathf.Lerp(Hash(i, j + 1), Hash(i + 1, j + 1), u), v);
    }
    static float N(float x, float y, float by, float at) => Noise(x * by + at, y * by + at);
    static float Step(float a, float b, float v) { v = Math.Clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }
    static byte B(float v) => (byte)(Math.Clamp(v, 0, 1) * 255 + 0.5f);

    void Patterns(StoneRules q, WorldMap map, LooseStones stones, Bedrock bed, Vector2 corner)
    {
        const int n = Pixels;
        float px = _size / n;
        var soil = new byte[n * n * 4]; var tone = new byte[n * n * 4]; var lie = new byte[n * n * 4];
        var wind = ViewStyle.StormWindMps.Normalized();
        var lee = Lee(q, map, wind, px);
        // the craters' floors, every 16 m
        const float coarse = 16;
        int fw = (int)(map.WidthM / coarse) + 2, fh = (int)(map.DepthM / coarse) + 2;
        var floor = new float[fw * fh];
        Parallel.For(0, fh, j => { for (int i = 0; i < fw; i++) floor[j * fw + i] = (float)map.Terrain.SurfaceAt(Math.Min(i * coarse, map.WidthM - 1), Math.Min(j * coarse, map.DepthM - 1)).CraterFloor; });
        float Floor(float mx, float mz)
        {
            float x = Math.Clamp(mx / coarse, 0, fw - 1.01f), z = Math.Clamp(mz / coarse, 0, fh - 1.01f); int i = (int)x, j = (int)z;
            return Mathf.Lerp(Mathf.Lerp(floor[j * fw + i], floor[j * fw + i + 1], x - i), Mathf.Lerp(floor[(j + 1) * fw + i], floor[(j + 1) * fw + i + 1], x - i), z - j);
        }
        Parallel.For(0, n, j =>
        {
            for (int i = 0; i < n; i++)
            {
                float x = _corner.X + (i + 0.5f) * px, z = _corner.Y + (j + 0.5f) * px, mx = x - corner.X, mz = z - corner.Y;
                // the same slow warp as ever, so nothing lines up across the map
                float wx = x + 45 * N(x, z, 0.004f, 3.1f) - 22.5f, wz = z + 45 * N(x, z, 0.004f, 7.7f) - 22.5f;
                int k = 4 * (j * n + i);
                float sand = Step(0.5f, 0.85f, N(wx, wz, 0.035f, 11));
                soil[k] = B(Step(0.55f, 0.8f, N(wx, wz, 0.028f, 41)));                                                     // gravel
                soil[k + 1] = B(Step(0.6f, 0.85f, N(wx, wz, 0.021f, 53)));                                                // rocky
                soil[k + 2] = B(Step(0.45f, 0.8f, N(wx, wz, 0.06f, 5)));                                                  // drifts of pale fine dust
                soil[k + 3] = B(sand);
                float broad = (0.88f + 0.24f * N(wx, wz, 0.0025f, 17)) * (0.88f + 0.24f * N(wx, wz, 0.012f, 23));      // brighter and darker dust, hundreds of metres across, and ~80 m
                tone[k] = B((broad - 0.7f) / 0.6f);
                tone[k + 1] = B(Noise(wx * 0.02f, wz * 0.02f));
                tone[k + 2] = B((0.55f * N(wx, wz, 0.0065f, 81) + 0.3f * N(wx, wz, 0.021f, 7)) / 0.85f);              // butterscotch dust, rust and dark sand
                float ax = x * wind.X + z * wind.Y + 160 * N(x, z, 0.0021f, 4), az = z * wind.X - x * wind.Y + 160 * N(x, z, 0.0021f, 9);
                tone[k + 3] = B(0.68f * Noise(ax * 0.0021f + 81, az * 0.0078f + 81) + 0.32f * Noise(ax * 0.0055f + 7, az * 0.019f + 7));   // from high up: several hundred metres along the wind
                // the wind's ripples: open clear ground, crater floors, thick sand and the lee of rocks; none among the stones or on open bedrock
                float thick = stones.Thickness(mx, mz), open = Step(q.Ripples.OpenFrom, q.Ripples.OpenTo, 0.7f * N(wx, wz, 1 / 95f, 3) + 0.3f * N(wx, wz, 1 / 31f, 19));
                float lies = Math.Max(Math.Max(open, q.Ripples.Floor * Step(0.2f, 0.7f, Floor(mx, mz))), Math.Max(q.Ripples.Sand * Step(0.25f, 0.8f, sand), q.Ripples.Lee * lee[j * n + i]));
                lie[k] = B(lies * (1 - Step(0.15f, 0.6f, thick)) * (1 - Step(0.05f, 0.3f, bed.At(mx, mz))));
                lie[k + 1] = B(thick);
                lie[k + 2] = B(N(wx, wz, 0.05f, 61));                                                                    // what frays a crater's rim
                lie[k + 3] = 255;
            }
        });
        Parallel.ForEach(new[] { (_soil, soil), (_tone, tone), (_lie, lie) }, t => { var im = Image.CreateFromData(n, n, false, Image.Format.Rgba8, t.Item2); im.GenerateMipmaps(); t.Item1.SetImage(im); });
    }

    /// <summary>Sand drops out of the wind behind a rock: a tail downwind of every one big enough.</summary>
    float[] Lee(StoneRules q, WorldMap map, Vector2 wind, float px)
    {
        const int n = Pixels;
        var lee = new float[n * n];
        float past = ViewStyle.TerrainSkirtM;
        void Tail(double rx, double rz, double across)
        {
            float d = (float)across;
            if (d < q.Ripples.LeeFromM) return;
            float len = q.Ripples.LeeLong * d, wide = 0.9f * d + 1.5f;
            var from = new Vector2((float)rx + past, (float)rz + past); var to = from + wind * len;
            int i0 = Math.Max(0, (int)((Math.Min(from.X, to.X) - wide) / px)), i1 = Math.Min(n - 1, (int)((Math.Max(from.X, to.X) + wide) / px) + 1);
            int j0 = Math.Max(0, (int)((Math.Min(from.Y, to.Y) - wide) / px)), j1 = Math.Min(n - 1, (int)((Math.Max(from.Y, to.Y) + wide) / px) + 1);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    var off = new Vector2((i + 0.5f) * px, (j + 0.5f) * px) - from;
                    float along = off.Dot(wind) / len, side = Math.Abs(off.Cross(wind)) / wide;
                    if (along < 0 || along > 1 || side > 1) continue;
                    lee[j * n + i] = Math.Max(lee[j * n + i], Step(0, 0.1f, along) * (1 - Step(0.4f, 1, along)) * (1 - side * side));
                }
        }
        foreach (var b in map.Terrain.Boulders) Tail(b.X, b.Y, b.DiameterM);
        foreach (var b in map.Terrain.Ground.Boulders) Tail(b.X, b.Y, b.DiameterM);
        return lee;
    }

    // ---- the land ------------------------------------------------------------------------------------------------------

    /// <summary>A chunk's piece of it, from its second level: cells squares a side, a whole number of them to a pixel. Any thread, each its own chunk.</summary>
    public void Take(int ci, int cj, int cells, Vector3[] normals, Color[] colours, Vector2[] uv)
    {
        int every = cells / LandCells;
        for (int j = 0; j < LandCells; j++)
            for (int i = 0; i < LandCells; i++)
            {
                int v = j * every * (cells + 1) + i * every, k = (cj * LandCells + j) * _landW + ci * LandCells + i;
                var n = normals[v]; var c = colours[v];
                _riseData[2 * k] = (Half)(-n.X / n.Y); _riseData[2 * k + 1] = (Half)(-n.Z / n.Y);
                _lookData[4 * k] = B(c.R); _lookData[4 * k + 1] = B(c.G); _lookData[4 * k + 2] = B(c.B); _lookData[4 * k + 3] = B(-uv[v].X);
            }
        _stale = true;
    }

    (Image, Image) Images()
    {
        var look = Image.CreateFromData(_landW, _landH, false, Image.Format.Rgba8, _lookData);
        var rise = Image.CreateFromData(_landW, _landH, false, Image.Format.Rgh, System.Runtime.InteropServices.MemoryMarshal.AsBytes(_riseData.AsSpan()).ToArray());
        look.GenerateMipmaps(); rise.GenerateMipmaps();
        return (look, rise);
    }

    public void Lay()
    {
        _stale = false;
        var (look, rise) = Images();
        _look.SetImage(look); _rise.SetImage(rise);
    }

    /// <summary>Where the base stands (its levelled pads, in map metres): the wind's ripples end short of it.</summary>
    public void Camp(IEnumerable<Rect2> pads, Vector2 ends)
    {
        const int n = 512;
        var data = new byte[n * n];
        float px = _size / n, past = ViewStyle.TerrainSkirtM;
        foreach (var r in pads)
        {
            var a = r.Position + new Vector2(past, past); var b = a + r.Size;
            int i0 = Math.Max(0, (int)((a.X - ends.Y) / px)), i1 = Math.Min(n - 1, (int)((b.X + ends.Y) / px)), j0 = Math.Max(0, (int)((a.Y - ends.Y) / px)), j1 = Math.Min(n - 1, (int)((b.Y + ends.Y) / px));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float x = (i + 0.5f) * px, y = (j + 0.5f) * px;
                    float off = new Vector2(Math.Max(0, Math.Max(a.X - x, x - b.X)), Math.Max(0, Math.Max(a.Y - y, y - b.Y))).Length();
                    data[j * n + i] = Math.Max(data[j * n + i], B(1 - Step(ends.X, ends.Y, off)));
                }
        }
        _camp.SetImage(Image.CreateFromData(n, n, false, Image.Format.R8, data));
    }

    /// <summary>Each frame: ground levelled since shows from afar a moment later (a worker makes the pictures, a second or more apart).</summary>
    public void Follow(double delta)
    {
        _sinceS += delta;
        if (_baking is { IsCompleted: true } done) { _baking = null; _look.Update(done.Result.Look); _rise.Update(done.Result.Rise); }
        if (!_stale || _baking != null || _sinceS < 1) return;
        _stale = false; _sinceS = 0;
        _baking = Task.Run(Images);
    }
}
