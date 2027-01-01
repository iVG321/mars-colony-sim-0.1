using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// What the base does to the ground it stands on (free pass 12-22), as one small texture the ground shader reads: the shade under and against the
/// buildings (they sit in the dust instead of floating on it), the yard scuffed about them, how far their lights reach at night, and the ice
/// fields' ragged shape. Drawn on a worker when the layout or a building's lights change; no lamp is a real light, so a base for 1000 has as
/// many lit windows as it likes for the price of one texture.
/// </summary>
public sealed class BaseSheet
{
    const float MarginM = 22, LightReachM = 11, YardM = 4.5f, IceEdgeM = 5;
    const int MostTexels = 1024;

    readonly TerrainLayer _terrain;
    readonly Func<string, float> _darkOf;
    int _layout = -1, _ground = -1;
    float[] _light = Array.Empty<float>();
    ImageTexture? _texture;
    Task<(Image Image, Rect2 Area)>? _job;
    double _at = double.NegativeInfinity;

    /// <param name="darkOf">How much of the shade and the scuffed yard a kind of building has: 1, less for a vehicle's pad, which is mostly open lane (TyreMarks).</param>
    public BaseSheet(TerrainLayer terrain, Func<string, float> darkOf) => (_terrain, _darkOf) = (terrain, darkOf);

    readonly record struct Block(float X, float Z, float Hx, float Hz, float Shade, float Light, float Yard, float C = 1, float S = 0)
    {
        public float Ex => C * Hx + Math.Abs(S) * Hz;
        public float Ez => Math.Abs(S) * Hx + C * Hz;
    }

    public void Apply(ColonySnapshot s, BuildingLayer buildings)
    {
        if (_job is { IsCompleted: true } done)
        {
            _job = null;
            var (image, area) = done.Result;
            if (_texture == null || _texture.GetWidth() != image.GetWidth() || _texture.GetHeight() != image.GetHeight()) _texture = ImageTexture.CreateFromImage(image); else _texture.Update(image);
            foreach (var m in _terrain.Loose.Concat(_terrain.Soils))
            {
                m.SetShaderParameter("base_map", _texture);
                m.SetShaderParameter("base_origin", area.Position);
                m.SetShaderParameter("base_size", area.Size);
            }
            LockLayer.Current?.Shine(_texture, area);
        }
        if (_job != null) return;
        double now = Time.GetTicksMsec() / 1000.0;
        if (s.LayoutVersion == _layout && s.Ground.Count == _ground && now - _at < 0.7) return;   // rooms light up and go dark as people come and go: once in a while is enough
        _at = now;
        var light = buildings.GroundLight(s);
        if (s.LayoutVersion == _layout && s.Ground.Count == _ground && light.AsSpan().SequenceEqual(_light)) return;
        _layout = s.LayoutVersion; _ground = s.Ground.Count; _light = light;
        var blocks = new Block[s.Buildings.Count];
        var lamps = new Block[blocks.Length];
        for (int i = 0; i < blocks.Length; i++)
        {
            var b = s.Buildings[i];
            bool stands = b.Work is not { Levelling: true };
            float h = buildings.HeightOfKind(b.Kind);
            // a pad lies on the ground, a panel stands on legs, a hull sits in the dust
            float dark = _darkOf(b.Kind), shade = !stands || h < 1.45f ? 0f : (b.Indoor ? 1f : 0.7f) * dark;
            blocks[i] = new Block((float)b.X, (float)-b.Y, (float)b.Box.Hx, (float)b.Box.Hy, shade, 0, stands ? dark : 0, (float)b.Box.C, (float)b.Box.S);
            // a lit hull shines all round; a yard lamp shines from where it stands, not from all of a long pad
            var lit = buildings.LampsOf(b) is { } l ? blocks[i] with { X = l.X, Z = l.Z, Hx = l.Hx, Hz = l.Hz, C = 1, S = 0 } : blocks[i];
            lamps[i] = lit with { Shade = 0, Light = light[i], Yard = 0 };
        }
        var ice = s.Ground.Where(g => g.Kind != "black_sand").Select(g => new Block((float)g.X, (float)-g.Y, (float)g.W / 2, (float)g.D / 2, 0, 0, 0)).ToArray();
        _job = Task.Run(() => Bake(blocks, lamps, ice));
    }

    static (Image, Rect2) Bake(Block[] blocks, Block[] lamps, Block[] ice)
    {
        float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
        foreach (var b in blocks.Concat(ice))
        {
            x0 = Math.Min(x0, b.X - b.Ex); x1 = Math.Max(x1, b.X + b.Ex); z0 = Math.Min(z0, b.Z - b.Ez); z1 = Math.Max(z1, b.Z + b.Ez);
        }
        if (x1 < x0) return (Image.CreateEmpty(1, 1, false, Image.Format.Rgba8), new Rect2(0, 0, 1e-4f, 1e-4f));
        x0 -= MarginM; z0 -= MarginM; x1 += MarginM; z1 += MarginM;
        float cell = Math.Max(0.4f, Math.Max(x1 - x0, z1 - z0) / MostTexels);
        int w = Math.Max(1, (int)Math.Ceiling((x1 - x0) / cell)), d = Math.Max(1, (int)Math.Ceiling((z1 - z0) / cell));
        var shade = new float[w * d]; var light = new float[w * d]; var yard = new float[w * d]; var field = new float[w * d];

        void Near(in Block b, float reach, Action<int, float> each)
        {
            int i0 = Math.Max(0, (int)((b.X - b.Ex - reach - x0) / cell)), i1 = Math.Min(w - 1, (int)((b.X + b.Ex + reach - x0) / cell));
            int j0 = Math.Max(0, (int)((b.Z - b.Ez - reach - z0) / cell)), j1 = Math.Min(d - 1, (int)((b.Z + b.Ez + reach - z0) / cell));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float ax = x0 + (i + 0.5f) * cell - b.X, az = z0 + (j + 0.5f) * cell - b.Z;
                    float qx = Math.Abs(ax * b.C + az * b.S) - b.Hx, qz = Math.Abs(az * b.C - ax * b.S) - b.Hz;   // in the building's own frame
                    float ox = Math.Max(qx, 0), oz = Math.Max(qz, 0);
                    each(i + j * w, MathF.Sqrt(ox * ox + oz * oz) + Math.Min(Math.Max(qx, qz), 0));   // metres from its edge, less than 0 under it
                }
        }
        foreach (var b in blocks)
        {
            if (b.Shade > 0) Near(b, 3, (at, m) => shade[at] = Math.Max(shade[at], b.Shade * (m < 0 ? 1 : MathF.Exp(-m / 0.7f))));
            if (b.Yard > 0) Near(b, YardM, (at, m) => yard[at] = Math.Max(yard[at], b.Yard * Mathf.SmoothStep(YardM, 0, m)));
        }
        foreach (var b in lamps)
            if (b.Light > 0) Near(b, LightReachM, (at, m) => { float f = Math.Clamp(1 - Math.Max(m, 0) / LightReachM, 0, 1); light[at] = 1 - (1 - light[at]) * (1 - 0.8f * b.Light * f * f * f); });
        foreach (var g in ice) Near(g, IceEdgeM, (at, m) => field[at] = Math.Max(field[at], Mathf.SmoothStep(IceEdgeM, -IceEdgeM, m)));
        var px = new byte[w * d * 4];
        for (int k = 0; k < w * d; k++)
        {
            px[4 * k] = (byte)(shade[k] * 255); px[4 * k + 1] = (byte)(light[k] * 255); px[4 * k + 2] = (byte)(yard[k] * 255); px[4 * k + 3] = (byte)(field[k] * 255);
        }
        return (Image.CreateFromData(w, d, false, Image.Format.Rgba8, px), new Rect2(x0, z0, w * cell, d * cell));
    }
}
