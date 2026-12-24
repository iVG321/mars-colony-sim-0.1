using System.IO;
using System.Text.Json;
using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>data/marks.json, read once a colony.</summary>
public sealed class MarkRules
{
    public sealed record TreadRule(double TyreM, double RidgeM, double PitchM, int Lugs, double PixelsAM, double BedM, double LugM, double RidgeHighM, double CrumbsM, double Shade, double ShadeAtM, double Churned, double Pale)
    {
        public double WideM => TyreM + 2 * RidgeM;
        public double LongM => PitchM * Lugs;
    }
    public sealed record Way(int Tread, double HalfGaugeM, double AsideM, double StraightM, double RadiusM, double TurnRad, double OnM, double FadeM, float Strength);

    public static readonly string[] Treads = { "chevron", "block" };
    public readonly TreadRule Tread;
    public readonly Way[] Ways;
    public readonly float Relief, Darkest, Brightest, BrokenM, Broken, LaneDark, SeenM;
    public readonly double FreshShare, AllAfterM, KeepOffM, PieceM, LiftM, WanderM, ShiftM, BendShare;

    public MarkRules(string dataDir)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(dataDir, "marks.json")));
        static JsonElement Need(JsonElement of, string key) => of.TryGetProperty(key, out var v) ? v : throw new InvalidDataException($"marks.json: {key} is missing");
        static double D(JsonElement of, string key) => Need(of, key).GetDouble();
        static float F(JsonElement of, string key) => Need(of, key).GetSingle();
        JsonElement all = doc.RootElement, t = Need(all, "tread"), light = Need(all, "light"), worn = Need(all, "worn");
        Tread = new(D(t, "tyre_m"), D(t, "ridge_m"), D(t, "pitch_m"), Need(t, "lugs").GetInt32(), D(t, "pixels_a_m"), D(t, "bed_deep_m"), D(t, "lug_deep_m"), D(t, "ridge_high_m"), D(t, "crumbs_m"), D(t, "shade"), D(t, "shade_at_m"), D(t, "churned"), D(t, "pale"));
        Relief = F(light, "relief"); Darkest = F(light, "darkest"); Brightest = F(light, "brightest");
        FreshShare = D(worn, "fresh_share"); AllAfterM = D(worn, "all_after_km") * 1000; BrokenM = F(worn, "broken_m"); Broken = F(worn, "broken");
        LaneDark = F(all, "lane_dark"); KeepOffM = D(all, "keep_off_m"); SeenM = F(all, "seen_m"); PieceM = D(all, "piece_m"); LiftM = D(all, "lift_m"); WanderM = D(all, "wander_m"); ShiftM = D(all, "shift_m"); BendShare = D(all, "bend_share");
        Ways = Need(all, "ways").EnumerateArray().Select(w =>
        {
            string name = Need(w, "tread").GetString()!;
            int tread = Array.IndexOf(Treads, name);
            if (tread < 0) throw new InvalidDataException($"marks.json: no tread \"{name}\"");
            return new Way(tread, D(w, "half_gauge_m"), D(w, "aside_m"), D(w, "straight_m"), D(w, "radius_m"), D(w, "turn_deg") * Math.PI / 180, D(w, "on_m"), D(w, "fade_m"), F(w, "strength"));
        }).ToArray();
    }
}

/// <summary>
/// The tyre marks in front of the pads vehicles park on (data/marks.json): strips of pressed tread along the ways in and out, the newest on top,
/// thick in the lane and dying away where they swing out over the plain. What a vehicle leaves out there is VehicleLayer's track. One mesh a pad, laid on
/// the ground on a worker when the layout, the ground or the use of a pad changes; nothing per frame but the colour of the sky's light. More of
/// the ways show the further the vehicle that lives there has driven.
/// </summary>
public sealed partial class TyreMarks : Node3D
{
    const float SlopeMost = 1.5f, ShadeMost = 2f;

    readonly GameData _data;
    readonly MarkRules _rules;
    readonly ShaderMaterial _look;
    readonly Dictionary<string, MeshInstance3D> _pads = new(StringComparer.Ordinal);
    readonly Dictionary<string, Strips> _laid = new(StringComparer.Ordinal);   // what each pad's mesh was made from
    (int Layout, Land? Land, int Worn) _asked = (-1, null, -1);
    Task<List<(string Id, Strips Strips)>>? _job;

    sealed record Pad(string Id, double X, double Y, double RotDeg, double MouthM, int Ways);
    sealed record Strips(Vector3[] At, Vector3[] Up, float[] Across, Vector2[] Uv, Color[] Ink, int[] Corners);

    public TyreMarks(string dataDir, GameData data)
    {
        _data = data; _rules = new MarkRules(dataDir);
        _look = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/tyre.gdshader"), RenderPriority = -1 };   // before the wheels' fresh tracks, which only fill what is left
        _look.SetShaderParameter("tread", ImageTexture.CreateFromImage(Press(_rules.Tread)));
        _look.SetShaderParameter("slope_most", SlopeMost); _look.SetShaderParameter("shade_most", ShadeMost);
        _look.SetShaderParameter("relief", _rules.Relief); _look.SetShaderParameter("darkest", _rules.Darkest); _look.SetShaderParameter("brightest", _rules.Brightest);
        _look.SetShaderParameter("broken_m", _rules.BrokenM); _look.SetShaderParameter("broken", _rules.Broken);
    }

    /// <summary>Is this a pad a vehicle parks on, with its lane?</summary>
    public static bool IsPad(GameData data, string kind) => data.Buildings.TryGetValue(kind, out var d) && d.Special is { Kind: "vehicle_dock" };

    /// <summary>How much of the dark ground under and round a building of this kind is drawn (BaseSheet).</summary>
    public float DarkOf(string kind) => IsPad(_data, kind) ? _rules.LaneDark : 1;

    /// <param name="fill">The light from the sky, linear.</param>
    public void Draw(ColonySnapshot s, Vector3 fill)
    {
        _look.SetShaderParameter("sky_fill", fill);
        if (_job is { IsCompleted: true } done)
        {
            _job = null;
            if (done.IsFaulted) GD.PrintErr($"tyre marks: {done.Exception?.InnerException?.Message}"); else Lay(done.Result);
        }
        if (_job != null || OnLand.Now is not { } land) return;
        int worn = 0;
        foreach (var v in s.Vehicles) worn = worn * 31 + WaysOf(v.OdometerM);
        var now = (s.LayoutVersion, land, worn);
        if (now == _asked) return;
        _asked = now;
        var pads = new List<Pad>();
        foreach (var b in s.Buildings)
        {
            if (b.Work is { Down: false } || !IsPad(_data, b.Kind)) continue;
            var def = _data.Buildings[b.Kind];
            double driven = 0;
            foreach (var v in s.Vehicles) if (v.HomePad == b.Id) driven = Math.Max(driven, v.OdometerM);
            pads.Add(new Pad(b.Id, b.X, b.Y, b.RotDeg, def.FootprintD / 2 - def.Special!.Need("bay_m"), WaysOf(driven)));
        }
        var walls = s.Buildings.Select(b => (b.Id, b.Box)).ToArray();
        _job = Task.Run(() => pads.Select(p => (p.Id, Along(p, land, walls))).ToList());
    }

    int WaysOf(double drivenM) => (int)Math.Round(_rules.Ways.Length * Mathf.Lerp(_rules.FreshShare, 1, Math.Clamp(drivenM / _rules.AllAfterM, 0, 1)));

    void Lay(List<(string Id, Strips Strips)> all)
    {
        foreach (string gone in _pads.Keys.Except(all.Select(a => a.Id)).ToArray()) { _pads[gone].QueueFree(); _pads.Remove(gone); _laid.Remove(gone); }
        foreach (var (id, m) in all)
        {
            if (!_pads.TryGetValue(id, out var node))
            {
                AddChild(_pads[id] = node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = _look, VisibilityRangeEnd = _rules.SeenM });
            }
            // most changes to a colony are nowhere near this pad: its mesh stays, so a big yard of pads costs no hitch
            if (_laid.TryGetValue(id, out var had) && had.At.AsSpan().SequenceEqual(m.At) && had.Ink.AsSpan().SequenceEqual(m.Ink) && had.Up.AsSpan().SequenceEqual(m.Up)) continue;
            _laid[id] = m;
            if (m.At.Length == 0) { node.Mesh = null; continue; }
            var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = m.At; arrays[(int)Mesh.ArrayType.Normal] = m.Up; arrays[(int)Mesh.ArrayType.Tangent] = m.Across;
            arrays[(int)Mesh.ArrayType.TexUV] = m.Uv; arrays[(int)Mesh.ArrayType.Color] = m.Ink; arrays[(int)Mesh.ArrayType.Index] = m.Corners;
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            node.Mesh = mesh;
        }
    }

    // ---------------------------------------------------------------- the ways

    /// <summary>A pad's strips: every way's two wheels, laid on the ground.</summary>
    Strips Along(Pad pad, Land land, (string Id, TurnedBox Box)[] walls)
    {
        var q = _rules;
        var at = new List<Vector3>(); var up = new List<Vector3>(); var across = new List<float>(); var uv = new List<Vector2>(); var ink = new List<Color>(); var corners = new List<int>();
        // out of the mouth is the building's south before it is turned (RoutePlanner.DockOf); right of that is its west
        var (ox, oy) = Placement.Turn(0, -1, pad.RotDeg);
        var (rx, ry) = Placement.Turn(-1, 0, pad.RotDeg);
        var (mx, my) = Placement.Turn(0, pad.MouthM, pad.RotDeg);
        mx += pad.X; my += pad.Y;
        var dice = new Random((int)Math.Round(pad.X * 10) * 7919 + (int)Math.Round(pad.Y * 10) * 104729);
        double mirror = dice.Next(2) == 0 ? 1 : -1, reach = q.Ways.Max(w => w.StraightM + Math.Abs(w.TurnRad) * (1 + q.BendShare) * w.RadiusM + w.OnM) + 4;
        var near = walls.Where(w => w.Id != pad.Id && Math.Abs(w.Box.X - mx) < reach + w.Box.Hx + w.Box.Hy && Math.Abs(w.Box.Y - my) < reach + w.Box.Hx + w.Box.Hy).Select(w => w.Box).ToArray();
        var rocks = OnLand.RocksIn(mx - reach, my - reach, mx + reach, my + reach).ToArray();
        bool Shut(double x, double y)
        {
            foreach (var b in near)
            {
                double dx = x - b.X, dy = y - b.Y;
                if (Math.Abs(dx * b.C + dy * b.S) < b.Hx + q.KeepOffM && Math.Abs(dy * b.C - dx * b.S) < b.Hy + q.KeepOffM) return true;
            }
            foreach (var (x0, y0, r) in rocks) if ((x - x0) * (x - x0) + (y - y0) * (y - y0) < (r + q.KeepOffM) * (r + q.KeepOffM)) return true;
            return false;
        }
        double wide = q.Tread.WideM, repeat = q.Tread.LongM;
        for (int k = 0; k < q.Ways.Length; k++)
        {
            var w = q.Ways[k];
            double shift = (dice.NextDouble() * 2 - 1) * q.ShiftM, longer = dice.NextDouble() * 3, phase = dice.NextDouble() * Math.Tau, seed = dice.NextDouble(), roll = dice.NextDouble(), more = 1 + (dice.NextDouble() * 2 - 1) * q.BendShare;
            if (k >= pad.Ways) continue;
            double straight = w.StraightM + longer, turn = Math.Abs(w.TurnRad) * more, bend = turn * w.RadiusM, whole = straight + bend + w.OnM, way = Math.Sign(w.TurnRad) * mirror;
            int n = (int)Math.Ceiling(whole / q.PieceM);
            foreach (int side in new[] { -1, 1 })
            {
                int first = at.Count;
                double run = 0, px = 0, py = 0;
                for (int i = 0; i <= n; i++)
                {
                    // the middle of the vehicle: metres out, metres to the right, and its heading from straight out toward the left
                    double d = whole * i / n, a = Math.Clamp((d - straight) / w.RadiusM, 0, turn), on = Math.Max(0, d - straight - bend);
                    double head = a * way;
                    double fwd = Math.Min(d, straight) + w.RadiusM * Math.Sin(a) + on * Math.Cos(a);
                    double right = (w.AsideM + shift) * mirror + q.WanderM * Math.Sin(d * 0.33 + phase) - way * (w.RadiusM * (1 - Math.Cos(a)) + on * Math.Sin(a));
                    double hx = ox * Math.Cos(head) - rx * Math.Sin(head), hy = oy * Math.Cos(head) - ry * Math.Sin(head);   // the way it points
                    double sx = hy, sy = -hx;                                                                              // right of it
                    double x = mx + ox * fwd + rx * right + sx * side * w.HalfGaugeM, y = my + oy * fwd + ry * right + sy * side * w.HalfGaugeM;
                    if (i > 0) run += Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                    px = x; py = y;
                    float ink0 = Shut(x, y) ? 0 : w.Strength * (float)Math.Clamp((whole - d) / w.FadeM, 0, 1);
                    foreach (int edge in new[] { -1, 1 })
                    {
                        double ex = x + sx * edge * wide / 2, ey = y + sy * edge * wide / 2, h = land.HeightAt(ex, ey);
                        double gx = (land.HeightAt(ex + 0.4, ey) - land.HeightAt(ex - 0.4, ey)) / 0.8, gy = (land.HeightAt(ex, ey + 0.4) - land.HeightAt(ex, ey - 0.4)) / 0.8;
                        at.Add(new Vector3((float)ex, (float)(h + q.LiftM), (float)-ey));
                        up.Add(new Vector3((float)-gx, 1, (float)gy).Normalized());
                        across.Add((float)sx); across.Add(0); across.Add((float)-sy); across.Add(1);
                        uv.Add(new Vector2((w.Tread + (edge + 1) / 2f) / MarkRules.Treads.Length, (float)(run / repeat + roll)));
                        ink.Add(new Color((float)seed, 0, 0, ink0));
                    }
                    if (i > 0) { int b = first + 2 * i; corners.AddRange(new[] { b - 2, b, b - 1, b - 1, b, b + 1 }); }
                }
            }
        }
        return new Strips(at.ToArray(), up.ToArray(), across.ToArray(), uv.ToArray(), ink.ToArray(), corners.ToArray());
    }

    // ---------------------------------------------------------------- the tread

    /// <summary>
    /// The treads pressed into dust, side by side, one repeat long: first as heights (the bed the tyre rolls flat, the pits its lugs leave, the crumbly ridge it
    /// pushes up on either side), then as the slopes of that and how deep each spot lies in shade.
    /// </summary>
    static Image Press(MarkRules.TreadRule t)
    {
        int one = (int)Math.Round(t.WideM * t.PixelsAM), w = one * MarkRules.Treads.Length, h = (int)Math.Round(t.LongM * t.PixelsAM);
        double cellX = t.WideM / one, cellY = t.LongM / h, half = t.TyreM / 2;
        var high = new double[w * h]; var cover = new double[w * h];
        static double Soft(double a, double b, double v) { v = Math.Clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }
        static double Hash(int i, int j) { uint k = (uint)i * 374761393u + (uint)j * 668265263u; k = (k ^ k >> 13) * 1274126177u; return ((k ^ k >> 16) & 0xFFFF) / 65535.0; }
        // smooth noise that meets itself at the end of the repeat
        double Rough(double x, double y, double size, int salt)
        {
            int round = Math.Max(1, (int)Math.Round(t.LongM / size));
            double u = x / size, v = y / t.LongM * round; int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
            double a = Soft(0, 1, u - i), b = Soft(0, 1, v - j);
            double At(int di, int dj) => Hash(i + di + salt * 131, ((j + dj) % round + round) % round + salt * 17);
            return (At(0, 0) * (1 - a) + At(1, 0) * a) * (1 - b) + (At(0, 1) * (1 - a) + At(1, 1) * a) * b;
        }
        static double Wrap(double v) => v - Math.Floor(v);
        for (int k = 0; k < MarkRules.Treads.Length; k++)
            for (int j = 0; j < h; j++)
                for (int i = 0; i < one; i++)
                {
                    double x = (i + 0.5) * cellX - t.WideM / 2, y = (j + 0.5) * cellY, off = Math.Abs(x), u = off / half;
                    double wob = (Rough(x + 9, y, 0.05, 3 + k) - 0.5) * 0.024 + (Rough(x + 7, y, 0.22, 5 + k) - 0.5) * 0.03;                        // no edge in dust is quite straight
                    double bed = (1 - Soft(half - 0.045, half + 0.025, off + wob)) * (0.7 + 0.45 * Rough(x + 2, y, 0.19, 29 + k));
                    double lug;
                    if (k == 0)
                    {   // lugs in a chevron, the two sides half a step apart, the middle rolled smooth
                        double s = Wrap(y / t.PitchM + (x > 0 ? 0.5 : 0) + 0.55 * u + wob * 4);
                        lug = Soft(0.10, 0.20, s) * (1 - Soft(0.52, 0.64, s)) * Soft(0.10, 0.20, u) * (1 - Soft(0.90, 1.0, u));
                    }
                    else
                    {   // three rows of blocks
                        double c = (x / half + 1) * 1.5; int row = Math.Clamp((int)Math.Floor(c), 0, 2);
                        double s = Wrap(y / t.PitchM * 2 + (row == 1 ? 0.5 : 0) + wob * 5), a = c - row;
                        lug = Soft(0.08, 0.20, s) * (1 - Soft(0.62, 0.76, s)) * Soft(0.06, 0.18, a) * (1 - Soft(0.82, 0.94, a));
                    }
                    double full = 0.55 + 0.45 * Soft(0.25, 0.55, Rough(x, y, 0.13, 7 + k));             // some lugs bit less than others
                    double ridge = Math.Exp(-Math.Pow((off + wob - half - 0.045) / 0.032, 2)) * (0.25 + 1.1 * Rough(x, y, 0.07, 11 + k) * Rough(x + 3, y, 0.21, 13 + k) * 1.6);
                    double crumbs = (Rough(x + 5, y, 0.018, 17 + k) - 0.5) * (bed > 0.5 ? 0.35 : 1.3) * (1 - Soft(half + 0.06, t.WideM / 2, off));
                    int p = k * one + i + j * w;
                    high[p] = -t.BedM * bed - t.LugM * lug * full + t.RidgeHighM * ridge + t.CrumbsM * crumbs;
                    cover[p] = 1 - Soft(half + 0.045 + 0.05 * Rough(x, y, 0.09, 23 + k), t.WideM / 2 - 0.004, off);
                }
        double High(int k, int i, int j) => high[k * one + Math.Clamp(i, 0, one - 1) + (j % h + h) % h * w];
        var px = new byte[w * h * 4];
        int r = Math.Max(1, (int)Math.Round(0.03 / cellX));
        // the mean height about each spot, in two passes
        var row1 = new double[w * h]; var mean = new double[w * h];
        for (int k = 0; k < MarkRules.Treads.Length; k++)
            for (int j = 0; j < h; j++) for (int i = 0; i < one; i++) { double sum = 0; for (int d = -r; d <= r; d++) sum += High(k, i + d, j); row1[k * one + i + j * w] = sum / (2 * r + 1); }
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) { double sum = 0; for (int d = -r; d <= r; d++) sum += row1[i + ((j + d) % h + h) % h * w]; mean[i + j * w] = sum / (2 * r + 1); }
        static byte B(double v) => (byte)Math.Clamp((int)Math.Round(v * 255), 0, 255);
        for (int k = 0; k < MarkRules.Treads.Length; k++)
            for (int j = 0; j < h; j++)
                for (int i = 0; i < one; i++)
                {
                    int p = k * one + i + j * w;
                    double sx = (High(k, i + 1, j) - High(k, i - 1, j)) / (2 * cellX), sy = (High(k, i, j + 1) - High(k, i, j - 1)) / (2 * cellY);
                    double low = Math.Clamp((mean[p] - high[p]) / t.ShadeAtM, 0, 1), off = Math.Abs((i + 0.5) * cellX - t.WideM / 2);
                    double under = 1 - Soft(half - 0.03, half + 0.02, off);   // 1 where the tyre rolled, 0 beside it
                    double shade = (1 - t.Shade * low) * (1 + t.Pale * (1 - low) * under) * (1 - t.Churned * (1 - under));
                    px[4 * p] = B(0.5 + 0.5 * sx / SlopeMost); px[4 * p + 1] = B(0.5 + 0.5 * sy / SlopeMost); px[4 * p + 2] = B(shade / ShadeMost); px[4 * p + 3] = B(cover[p]);
                }
        var image = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
        image.GenerateMipmaps();
        return image;
    }
}
