using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// The tread the last trips left (data/marks.json "fresh"): a strip of pressed dust under every wheel, on the line it really took (the sim's track marks), the newest on top. It
/// dies away over a few sols and with distance, and hands over to the ground's own worn tone (WearLayer), which a pass is added to within the hour. One mesh a stretch of
/// a vehicle's way, laid on the ground on a worker, only near the camera; behind a moving vehicle a short tail follows its wheels.
/// </summary>
public sealed partial class TyreMarks : Node3D
{
    const float SlopeMost = 1.5f, ShadeMost = 2f;
    const int Treads = 2;   // chevron, block: a vehicle keeps to one

    readonly GameData _data;
    readonly WearRules _rules;
    readonly ShaderMaterial _look;
    /// <summary>How the tread is drawn; WearLayer gives it the worn ground's tiles.</summary>
    public ShaderMaterial Look => _look;

    /// <summary>A stretch of one vehicle's way: its marks (the first one ends the stretch before), and its mesh once somebody is near.</summary>
    sealed class Stretch { public int Veh; public List<TrackMark> At = new(); public Vector2 Lo, Hi; public MeshInstance3D? Node; public int Laid; public bool Wanted; public Land? On; }
    readonly List<Stretch> _all = new();
    readonly Dictionary<int, Stretch> _open = new();
    readonly Dictionary<int, MeshInstance3D> _tails = new();
    TrackMark[]? _seen;
    float _newest = float.MinValue;
    Task<List<(Stretch Of, int Count, Land On, Strips Strips)>>? _job;
    double _tailAt;

    sealed record Strips(Vector3[] At, Vector3[] Up, float[] Across, Vector2[] Uv, Vector2[] When, Color[] Ink, int[] Corners);

    public TyreMarks(WearRules rules, GameData data)
    {
        _data = data; _rules = rules;
        _look = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/tyre.gdshader"), RenderPriority = -1 };
        _look.SetShaderParameter("tread", ImageTexture.CreateFromImage(Press(_rules.Tread)));
        _look.SetShaderParameter("slope_most", SlopeMost); _look.SetShaderParameter("shade_most", ShadeMost);
        _look.SetShaderParameter("relief", _rules.Relief); _look.SetShaderParameter("darkest", _rules.Darkest); _look.SetShaderParameter("brightest", _rules.Brightest);
        _look.SetShaderParameter("broken_m", _rules.BrokenM); _look.SetShaderParameter("broken", _rules.Broken);
        _look.SetShaderParameter("hold_sols", _rules.HoldSols); _look.SetShaderParameter("gone_sols", _rules.GoneSols);
        _look.SetShaderParameter("packed_gone_sols", _rules.PackedGoneSols); _look.SetShaderParameter("packed_strength", _rules.PackedStrength);
        _look.SetShaderParameter("sharp_mpx", _rules.SharpMpx); _look.SetShaderParameter("gone_mpx", _rules.GoneMpx);
    }

    /// <summary>Is this a pad a vehicle parks on, with its lane?</summary>
    public static bool IsPad(GameData data, string kind) => data.Buildings.TryGetValue(kind, out var d) && d.Special is { Kind: "vehicle_dock" };

    /// <summary>How much of the dark ground under and round a building of this kind is drawn (BaseSheet).</summary>
    public float DarkOf(string kind) => IsPad(_data, kind) ? _rules.LaneDark : 1;

    /// <summary>True when every stretch near the camera lies on the ground (screenshots wait for it).</summary>
    public bool Settled { get; private set; }

    /// <param name="fill">The light from the sky, linear.</param>
    public void Draw(ColonySnapshot s, double now, Vector3 fill, Vector3 focus, float viewM)
    {
        float sol = (float)(now / s.SolS), dust = s.Worn?.Dust ?? 0;
        _look.SetShaderParameter("sky_fill", fill); _look.SetShaderParameter("now_sol", sol);
        _look.SetShaderParameter("storm_sol", (float)(s.Worn?.StormSol ?? -1)); _look.SetShaderParameter("dust", dust);
        if (_job is { IsCompleted: true } done)
        {
            _job = null;
            if (done.IsFaulted) GD.PrintErr($"tyre marks: {done.Exception?.InnerException}"); else foreach (var (of, count, on, m) in done.Result) Lay(of, count, on, m);
        }
        bool near = viewM < _rules.SeenM * 1.6f;
        Visible = near;
        if (s.Tracks is { } tr && !ReferenceEquals(tr.Marks, _seen)) Sort(tr.Marks, sol);
        if (OnLand.Now is not { } land) return;
        if (!near) { Settled = true; return; }
        // the stretches near what the camera looks at, the nearest first
        var here = new Vector2(focus.X, -focus.Z);
        var close = new List<(float D, Stretch S)>();
        foreach (var q in _all)
        {
            float d = new Vector2(Math.Max(0, Math.Max(q.Lo.X - here.X, here.X - q.Hi.X)), Math.Max(0, Math.Max(q.Lo.Y - here.Y, here.Y - q.Hi.Y))).Length();
            q.Wanted = false;
            if (d < _rules.SeenM && q.At.Count > 1 && q.At[^1].Sol > sol - _rules.GoneSols) close.Add((d, q));
        }
        if (close.Count > _rules.MostBatches) close = close.OrderBy(c => c.D).Take(_rules.MostBatches).ToList();
        foreach (var (_, q) in close) q.Wanted = true;
        foreach (var q in _all) if (!q.Wanted && q.Node != null) { q.Node.QueueFree(); q.Node = null; q.Laid = 0; q.On = null; }
        if (_job == null)
        {
            var due = close.Where(c => c.S.Laid != c.S.At.Count || !ReferenceEquals(c.S.On, land)).OrderBy(c => c.D).Take(12).Select(c => (c.S, Marks: c.S.At.ToArray())).ToList();
            Settled = due.Count == 0;
            if (due.Count > 0) _job = Task.Run(() => due.Select(d => (d.S, d.Marks.Length, land, Along(d.Marks, land))).ToList());
        }
        Tails(s, now, sol, land, here);
    }

    /// <summary>The marks the sim has kept since the last look, each put to its vehicle's own stretch.</summary>
    void Sort(TrackMark[] marks, float sol)
    {
        _seen = marks;
        if (marks.Length > 0 && marks[^1].Sol < _newest) Clear();   // another colony, or an older save of this one
        int first = marks.Length;
        while (first > 0 && marks[first - 1].Sol > _newest) first--;
        if (_all.Count == 0) first = 0;
        for (int k = first; k < marks.Length; k++)
        {
            var m = marks[k];
            if (_open.TryGetValue(m.Veh, out var q) && q.At.Count > 0)
            {
                var last = q.At[^1]; float dx = m.X - last.X, dy = m.Y - last.Y;
                bool joined = dx * dx + dy * dy < 144;
                if (joined && q.At.Count < _rules.MarksABatch) { Put(q, m); continue; }
                q = new Stretch { Veh = m.Veh }; _all.Add(q); _open[m.Veh] = q;
                if (joined) Put(q, last);
                Put(q, m);
            }
            else { q = new Stretch { Veh = m.Veh }; _all.Add(q); _open[m.Veh] = q; Put(q, m); }
        }
        if (marks.Length > 0) _newest = marks[^1].Sol;
        _all.RemoveAll(q => { if (q.At[^1].Sol > sol - _rules.GoneSols - 0.5f) return false; q.Node?.QueueFree(); if (_open.TryGetValue(q.Veh, out var o) && o == q) _open.Remove(q.Veh); return true; });
        static void Put(Stretch q, TrackMark m)
        {
            var p = new Vector2(m.X, m.Y);
            if (q.At.Count == 0) q.Lo = q.Hi = p; else { q.Lo = q.Lo.Min(p); q.Hi = q.Hi.Max(p); }
            q.At.Add(m);
        }
    }

    void Clear() { foreach (var q in _all) q.Node?.QueueFree(); _all.Clear(); _open.Clear(); _newest = float.MinValue; }

    void Lay(Stretch q, int count, Land on, Strips m)
    {
        if (!q.Wanted) return;
        if (q.Node == null) AddChild(q.Node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = _look });
        q.Laid = count; q.On = on;
        q.Node.Mesh = MeshOf(m);
        q.Node.SortingOffset = -(q.At[^1].Sol % 1000) * 50;   // drawn sooner the newer: the first to press a spot keeps it
    }

    static ArrayMesh? MeshOf(Strips m)
    {
        if (m.Corners.Length == 0) return null;
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = m.At; arrays[(int)Mesh.ArrayType.Normal] = m.Up; arrays[(int)Mesh.ArrayType.Tangent] = m.Across;
        arrays[(int)Mesh.ArrayType.TexUV] = m.Uv; arrays[(int)Mesh.ArrayType.TexUV2] = m.When; arrays[(int)Mesh.ArrayType.Color] = m.Ink; arrays[(int)Mesh.ArrayType.Index] = m.Corners;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>From a moving vehicle's last mark to its wheels, along the way it is driving.</summary>
    void Tails(ColonySnapshot s, double now, float sol, Land land, Vector2 here)
    {
        double wall = Time.GetTicksMsec() / 1000.0;
        if (wall - _tailAt < 0.08) return;
        _tailAt = wall;
        for (int v = 0; v < s.Vehicles.Count; v++)
        {
            var c = s.Vehicles[v];
            _tails.TryGetValue(v, out var node);
            var pose = c.PoseAt(now);
            var marks = new List<TrackMark>();
            if (c.Moving && c.Path is { Count: > 1 } path && new Vector2((float)pose.X, (float)pose.Y).DistanceTo(here) < _rules.SeenM && _open.TryGetValue(v, out var q) && q.At.Count > 0)
            {
                var last = q.At[^1];
                var (k, _) = path.At(now - c.PathStartS);
                // the front wheels are that far ahead of its middle, and have pressed the ground up to there
                double ahead = c.LengthM * 0.3 * (k + 1 < path.Count && (path.X[k + 1] - path.X[k]) * Math.Cos(pose.H) + (path.Y[k + 1] - path.Y[k]) * Math.Sin(pose.H) < 0 ? -1 : 1);
                marks.Add(new TrackMark { X = (float)(pose.X + ahead * Math.Cos(pose.H)), Y = (float)(pose.Y + ahead * Math.Sin(pose.H)), H = (float)pose.H, Sol = sol, WideM = (float)c.WidthM, Veh = v });
                marks.Add(new TrackMark { X = (float)pose.X, Y = (float)pose.Y, H = (float)pose.H, Sol = sol, WideM = (float)c.WidthM, Veh = v });
                bool met = false;
                for (; k >= 0 && marks.Count < 40 && !met; k -= 2)
                {
                    float dx = (float)path.X[k] - last.X, dy = (float)path.Y[k] - last.Y;
                    if (dx * dx + dy * dy < 4) { met = true; break; }
                    marks.Add(new TrackMark { X = (float)path.X[k], Y = (float)path.Y[k], H = (float)path.H[k], Sol = sol, WideM = (float)c.WidthM, Veh = v });
                }
                if (met) marks.Add(last);
                marks.Reverse();
            }
            if (marks.Count < 2) { if (node != null) node.Visible = false; continue; }
            if (node == null) { AddChild(_tails[v] = node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = _look, SortingOffset = -100000 }); }
            node.Visible = true; node.Mesh = MeshOf(Along(marks, land));
        }
    }

    // ---------------------------------------------------------------- the strips

    /// <summary>A stretch's two strips, the newest piece first, laid on the ground.</summary>
    Strips Along(IReadOnlyList<TrackMark> marks, Land land)
    {
        var q = _rules;
        var at = new List<Vector3>(); var up = new List<Vector3>(); var across = new List<float>(); var uv = new List<Vector2>(); var when = new List<Vector2>(); var ink = new List<Color>(); var corners = new List<int>();
        double wide = q.Tread.WideM, repeat = q.Tread.LongM;
        for (int k = marks.Count - 2; k >= 0; k--)
        {
            var a = marks[k]; var b = marks[k + 1];
            double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.05 || len > 12) continue;
            // a curve through both, along the way the wheels point: backwards when it backed
            double fa = Math.Cos(a.H) * dx + Math.Sin(a.H) * dy < 0 ? -1 : 1, fb = Math.Cos(b.H) * dx + Math.Sin(b.H) * dy < 0 ? -1 : 1;
            double ax = Math.Cos(a.H) * fa * len, ay = Math.Sin(a.H) * fa * len, bx = Math.Cos(b.H) * fb * len, by = Math.Sin(b.H) * fb * len;
            double half = b.WideM / 2 - 0.13;   // where the model's wheels stand (Models.Rovers: gauge)
            int n = Math.Max(1, (int)Math.Ceiling(len / q.PieceM)), tread = (b.Veh % Treads + Treads) % Treads;
            foreach (int side in new[] { -1, 1 })
            {
                int first = at.Count;
                for (int i = 0; i <= n; i++)
                {
                    double t = (double)i / n, t2 = t * t, t3 = t2 * t;
                    double x = a.X * (2 * t3 - 3 * t2 + 1) + ax * (t3 - 2 * t2 + t) + b.X * (3 * t2 - 2 * t3) + bx * (t3 - t2);
                    double y = a.Y * (2 * t3 - 3 * t2 + 1) + ay * (t3 - 2 * t2 + t) + b.Y * (3 * t2 - 2 * t3) + by * (t3 - t2);
                    double hx = a.X * (6 * t2 - 6 * t) + ax * (3 * t2 - 4 * t + 1) + b.X * (6 * t - 6 * t2) + bx * (3 * t2 - 2 * t);
                    double hy = a.Y * (6 * t2 - 6 * t) + ay * (3 * t2 - 4 * t + 1) + b.Y * (6 * t - 6 * t2) + by * (3 * t2 - 2 * t);
                    double hl = Math.Max(1e-6, Math.Sqrt(hx * hx + hy * hy)), sx = hy / hl, sy = -hx / hl;
                    x += sx * side * half; y += sy * side * half;
                    foreach (int edge in new[] { -1, 1 })
                    {
                        double ex = x + sx * edge * wide / 2, ey = y + sy * edge * wide / 2, h = land.HeightAt(ex, ey);
                        double gx = (land.HeightAt(ex + 0.4, ey) - land.HeightAt(ex - 0.4, ey)) / 0.8, gy = (land.HeightAt(ex, ey + 0.4) - land.HeightAt(ex, ey - 0.4)) / 0.8;
                        at.Add(new Vector3((float)ex, (float)(h + q.LiftM), (float)-ey));
                        up.Add(new Vector3((float)-gx, 1, (float)gy).Normalized());
                        across.Add((float)sx); across.Add(0); across.Add((float)-sy); across.Add(1);
                        // whole repeats a piece, or the tread would jump where two meet
                        uv.Add(new Vector2((tread + (edge + 1) / 2f) / Treads, (float)(t * Math.Max(1, Math.Round(len / repeat * q.Tread.Lugs)) / q.Tread.Lugs)));
                        when.Add(new Vector2(Mathf.Lerp(a.Sol, b.Sol, (float)t), (float)(side * half + edge * wide / 2)));   // and how far beside the middle of the way
                        ink.Add(new Color((b.Veh * 0.37f + side * 0.21f + 1) % 1, 0, 0, q.Strength));
                    }
                    if (i > 0) { int c = first + 2 * i; corners.AddRange(new[] { c - 2, c, c - 1, c - 1, c, c + 1 }); }
                }
            }
        }
        return new Strips(at.ToArray(), up.ToArray(), across.ToArray(), uv.ToArray(), when.ToArray(), ink.ToArray(), corners.ToArray());
    }

    // ---------------------------------------------------------------- the tread

    /// <summary>
    /// The treads pressed into dust, side by side, one repeat long: first as heights (the bed the tyre rolls flat, the pits its lugs leave, the crumbly ridge it
    /// pushes up on either side), then as the slopes of that and how deep each spot lies in shade.
    /// </summary>
    static Image Press(WearRules.TreadRule t)
    {
        int one = (int)Math.Round(t.WideM * t.PixelsAM), w = one * Treads, h = (int)Math.Round(t.LongM * t.PixelsAM);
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
        for (int k = 0; k < Treads; k++)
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
        for (int k = 0; k < Treads; k++)
            for (int j = 0; j < h; j++) for (int i = 0; i < one; i++) { double sum = 0; for (int d = -r; d <= r; d++) sum += High(k, i + d, j); row1[k * one + i + j * w] = sum / (2 * r + 1); }
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) { double sum = 0; for (int d = -r; d <= r; d++) sum += row1[i + ((j + d) % h + h) % h * w]; mean[i + j * w] = sum / (2 * r + 1); }
        static byte B(double v) => (byte)Math.Clamp((int)Math.Round(v * 255), 0, 255);
        for (int k = 0; k < Treads; k++)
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
