using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>data/inside.json suitport_pad footing: what the platform before the suitports stands on.</summary>
public readonly record struct FootingRule(float LegM, float PlateM, float SinkM, float BraceFromM, float StepFromM, float StepRiseM, float StepRunM, float StepWideM,
    float SandM, float SandOutM, float SandPatchM, float SandShare, Vector2 SandSteepest, float MoundM, float MoundWideM, float Shade, float ShadeOutM, float ShadeHighM, float SeenM);

/// <summary>
/// What the platforms stand on (Ivo 12-25: "fix ... the floating platform"). The deck is level and the ground is not, so each gets its own footing, made once per layout for the
/// ground really under it: a leg to the soil at every corner and joint with a plate on it, braces where they are long, a step where one goes down far, sand the wind left against its sides
/// and round its feet, and the soft shade of a thing that stands on the ground. Close in only: from further off one sees the deck.
/// </summary>
public sealed partial class LockLayer
{
    /// <summary>The soil the plain's shader draws for whatever lies heaped on it (TerrainLayer.BankMaterial).</summary>
    public Material? Soil { get; set; }
    readonly Dictionary<string, (string Key, Node3D Node)> _footings = new(StringComparer.Ordinal);
    readonly ShaderMaterial _shade = new() { Shader = GD.Load<Shader>("res://art/shaders/contact_shade.gdshader"), RenderPriority = -1 };

    /// <summary>How high the deck lies there (scene metres), sloping down its step; the ground's height off it.</summary>
    public float PadTop(double x, double y, float ground)
    {
        if (!_cells.TryGetValue(Key((long)Math.Floor(x / CellM), (long)Math.Floor(y / CellM)), out var near)) return ground;
        foreach (int k in near)
        {
            var L = _locks[k];
            double dx = x - L.PadX, dy = y - L.PadY, a = Math.Abs(dx * L.PadAx + dy * L.PadAy), o = dx * L.PadNx + dy * L.PadNy, edge = PadDeepM / 2;
            if (a > L.Across || o < -edge || o > edge + L.PadRunM) continue;
            float top = L.PadZ + PadTopM;
            return o <= edge ? Mathf.Max(ground, top) : Mathf.Max(ground, Mathf.Lerp(top, ground, (float)((o - edge) / L.PadRunM)));
        }
        return ground;
    }

    void Foot(IReadOnlyList<(string Id, Transform3D At, float Wide)> pads)
    {
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (id, at, wide) in pads)
        {
            kept.Add(id);
            var key = new System.Text.StringBuilder();
            void Mark(float v) => key.Append((int)Mathf.Round(v * 100)).Append(' ');
            Mark(at.Origin.X); Mark(at.Origin.Y); Mark(at.Origin.Z); Mark(at.Basis.Z.X); Mark(wide);
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) Mark(Down(at, i * wide / 2, j * (float)PadDeepM / 2));
            if (_footings.TryGetValue(id, out var had)) { if (had.Key == key.ToString()) continue; had.Node.QueueFree(); }
            var node = Footing(at, wide); AddChild(node);
            _footings[id] = (key.ToString(), node);
        }
        foreach (string gone in _footings.Keys.Where(id => !kept.Contains(id)).ToArray()) { _footings[gone].Node.QueueFree(); _footings.Remove(gone); }
    }

    /// <summary>The ground under a place on the platform, from its own foot: below 0 where it falls away.</summary>
    static float Down(in Transform3D at, float x, float z) { var w = at * new Vector3(x, 0, z); return OnLand.At(w.X, -w.Z) - at.Origin.Y; }

    Node3D Footing(Transform3D at, float wide)
    {
        var q = Inside.Book.Footing; var steel = ViewStyle.Kit.Steel; var frame = ViewStyle.HullFrame;
        const float deep = (float)PadDeepM;
        var parts = new List<(Mesh, Transform3D, Color)>();
        void Box(Vector3 size, Transform3D where, Color c) => parts.Add((new BoxMesh { Size = size }, where, c));
        // a bar from one place to another
        void Bar(Vector3 a, Vector3 b, float thick, Color c)
        {
            var way = b - a; float len = way.Length(); if (len < 0.02f) return;
            var y = way / len; var x = Mathf.Abs(y.Y) > 0.9f ? Vector3.Right : Vector3.Up; x = (x - y * x.Dot(y)).Normalized();
            Box(new Vector3(thick, len, thick), new Transform3D(new Basis(x, y, x.Cross(y)), (a + b) / 2), c);
        }
        int bays = Math.Max(1, (int)Mathf.Round(wide / 1.5f));
        float zLeg = deep / 2 - q.LegM * 0.6f;
        var feet = new List<Vector2>();
        var legs = new Vector3[2, bays + 1];
        for (int i = 0; i <= bays; i++)
            for (int s = 0; s < 2; s++)
            {
                float x = (i / (float)bays - 0.5f) * (wide - q.LegM * 1.2f), z = s == 0 ? -zLeg : zLeg, g = Down(at, x, z);
                legs[s, i] = new Vector3(x, g, z);
                feet.Add(new Vector2(x, z));
                Box(new Vector3(q.LegM, PadTopM - g + q.SinkM - 0.012f, q.LegM), new Transform3D(Basis.Identity, new Vector3(x, (PadTopM - 0.012f + g - q.SinkM) / 2, z)), steel);
                // its plate lies as the ground does
                float e = q.PlateM / 2; var up = new Vector3(Down(at, x - e, z) - Down(at, x + e, z), 2 * e, Down(at, x, z - e) - Down(at, x, z + e)).Normalized();
                var lie = up.Y > 0.9999f ? Basis.Identity : new Basis(new Vector3(up.Z, 0, -up.X).Normalized(), Mathf.Acos(up.Y));
                Box(new Vector3(q.PlateM, 0.022f, q.PlateM), new Transform3D(lie, new Vector3(x, g + 0.016f, z)), frame);
                if (-g > 0.14f) Box(new Vector3(q.LegM * 1.5f, 0.04f, q.LegM * 1.5f), new Transform3D(Basis.Identity, new Vector3(x, g * 0.45f, z)), frame);   // the collar it is set to length with
            }
        void Brace(Vector3 a, Vector3 b)
        {
            if (Math.Min(-a.Y, -b.Y) < q.BraceFromM) return;
            Bar(a with { Y = a.Y * 0.82f }, b with { Y = -0.01f }, 0.026f, frame); Bar(b with { Y = b.Y * 0.82f }, a with { Y = -0.01f }, 0.026f, frame);
        }
        for (int s = 0; s < 2; s++) for (int i = 0; i < bays; i++) Brace(legs[s, i], legs[s, i + 1]);
        for (int i = 0; i <= bays; i++) Brace(legs[0, i], legs[1, i]);
        // steps down, where the ground is far below the lip
        float drop = PadTopM - Down(at, 0, deep / 2 + q.StepRunM), run = 0;
        if (drop > q.StepFromM)
        {
            int n = Math.Max(1, (int)Mathf.Ceil(drop / q.StepRiseM) - 1); float w = Math.Min(q.StepWideM, wide - 0.3f);
            run = q.StepRunM * (n + 0.5f);
            for (int k = 1; k <= n; k++)
            {
                float y = PadTopM - drop * k / (n + 1), z = deep / 2 + q.StepRunM * (k - 0.42f);
                Box(new Vector3(w, 0.03f, q.StepRunM * 0.86f), new Transform3D(Basis.Identity, new Vector3(0, y, z)), ViewStyle.Lock.Grate);
                Box(new Vector3(w, 0.034f, 0.035f), new Transform3D(Basis.Identity, new Vector3(0, y, z + q.StepRunM * 0.43f)), ViewStyle.Lock.Hazard);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (w / 2 + 0.02f), z = deep / 2 + run, g = Down(at, x, z);
                Bar(new Vector3(x, 0.02f, deep / 2), new Vector3(x, g - q.SinkM, z), 0.045f, frame);
                feet.Add(new Vector2(x, z));
            }
        }
        var node = new Node3D { Transform = at };
        void Show(Mesh mesh, Material look, bool shadow) => node.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = look, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = q.SeenM, VisibilityRangeEndMargin = 4 });
        Show(MeshMerge.Build(parts), _mat, true);
        Strew(node, at, wide, run);
        if (Soil == null) return node;

        // ---- the sand and the shade, on one net over the ground about it
        const float Net = 0.11f, Round = 0.75f;
        int nx = (int)Mathf.Ceil((wide + 2 * Round) / Net) + 1, nz = (int)Mathf.Ceil((deep + run + 2 * Round) / Net) + 1;
        float ox = -(nx - 1) * Net / 2, oz = -deep / 2 - Round;
        var ground = new float[nx * nz]; var sand = new float[nx * nz]; var dark = new float[nx * nz];
        ulong seed = (ulong)(long)Mathf.Round(at.Origin.X * 13) * 31 ^ (ulong)(long)Mathf.Round(at.Origin.Z * 13);
        float own = new SplitMix64(seed).Uniform(0, 500) is var u ? (float)u : 0;
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                float x = ox + i * Net, z = oz + j * Net, g = Down(at, x, z), h = -1;
                int k = j * nx + i;
                // how far outside the deck's edge, below 0 under it
                float ax = Mathf.Abs(x) - wide / 2, az = Mathf.Abs(z) - deep / 2, off = ax > 0 && az > 0 ? Mathf.Sqrt(ax * ax + az * az) : Math.Max(ax, az), gap = Math.Max(0, -g);
                float patch = Wavy(x / q.SandPatchM + own, z / q.SandPatchM), rough = Wavy(x / 0.17f + own, z / 0.17f + 40);
                float lies = Mathf.SmoothStep(1 - q.SandShare - 0.18f, 1 - q.SandShare + 0.18f, patch);
                float steep = new Vector2(Down(at, x + 0.2f, z) - Down(at, x - 0.2f, z), Down(at, x, z + 0.2f) - Down(at, x, z - 0.2f)).Length() / 0.4f, rests = 1 - Mathf.SmoothStep(q.SandSteepest.X, q.SandSteepest.Y, steep);
                // a drift along the edge: as high as its side where it is low, a tongue under it where it is high; away from it it thins out
                float high = Math.Min(q.SandM, gap + PadTopM * 0.8f) * lies * rests * (0.7f + 0.6f * rough), far = off > 0 ? off / q.SandOutM : -off / (q.SandOutM * 1.6f);
                h = Math.Max(h, high * Mathf.Exp(-far * far) - 0.012f);
                foreach (var f in feet)
                {
                    float d = ((new Vector2(x, z) - f).Length() - q.PlateM * 0.75f) / q.MoundWideM;
                    h = Math.Max(h, q.MoundM * rests * (0.5f + rough) * Mathf.Exp(-d * d) - 0.012f);
                }
                if (off < -0.05f) h = Math.Min(h, gap - 0.03f);   // never up through the grating
                ground[k] = g; sand[k] = h;
                // the shade: whole under a low deck, less under a high one, gone a hand past it; and round each foot
                float under = q.Shade * (1 - Mathf.SmoothStep(-0.25f, q.ShadeOutM, off)) * (1 - 0.65f * Mathf.SmoothStep(0.05f, q.ShadeHighM, gap));
                foreach (var f in feet) under = Math.Max(under, 0.8f * q.Shade * (1 - Mathf.SmoothStep(0.05f, 0.24f, (new Vector2(x, z) - f).Length())));
                dark[k] = under;
            }
        ArrayMesh? Sheet(Func<int, float> height, Func<int, bool> on, Func<int, Color> tone)
        {
            var v = new Vector3[nx * nz]; var n = new Vector3[nx * nz]; var c = new Color[nx * nz]; var uv = new Vector2[nx * nz]; var uv2 = new Vector2[nx * nz]; var idx = new List<int>();
            for (int k = 0; k < v.Length; k++) { v[k] = new Vector3(ox + k % nx * Net, height(k), oz + k / nx * Net); c[k] = tone(k); uv[k] = new Vector2(Math.Max(0, sand[k]), 0); uv2[k] = Vector2.Zero; }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int l = Math.Max(0, i - 1), r = Math.Min(nx - 1, i + 1), b = Math.Max(0, j - 1), f = Math.Min(nz - 1, j + 1);
                    n[j * nx + i] = new Vector3((v[j * nx + l].Y - v[j * nx + r].Y) / ((r - l) * Net), 1, (v[b * nx + i].Y - v[f * nx + i].Y) / ((f - b) * Net)).Normalized();
                    if (i + 1 == nx || j + 1 == nz) continue;
                    int p = j * nx + i, s = p + nx;
                    if (on(p) || on(p + 1) || on(s) || on(s + 1)) { idx.Add(p); idx.Add(p + 1); idx.Add(s); idx.Add(p + 1); idx.Add(s + 1); idx.Add(s); }
                }
            if (idx.Count == 0) return null;
            var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
            a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.Color] = c; a[(int)Mesh.ArrayType.TexUV] = uv; a[(int)Mesh.ArrayType.TexUV2] = uv2; a[(int)Mesh.ArrayType.Index] = idx.ToArray();
            var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
            return mesh;
        }
        if (Sheet(k => ground[k] + (sand[k] > 0 ? sand[k] : Math.Max(sand[k] * 4, -0.05f)), k => sand[k] > 0, _ => ViewStyle.Ground with { A = 1 }) is { } heaped) Show(heaped, Soil, true);
        if (Sheet(k => ground[k] + Math.Max(0, sand[k]) + 0.006f, k => dark[k] > 0.01f, k => new Color(1, 1, 1, dark[k])) is { } shaded) Show(shaded, _shade, false);
        return node;
    }

    /// <summary>Smooth noise, 0 to 1.</summary>
    static float Wavy(float x, float y)
    {
        int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
        float u = x - i, v = y - j;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        static float At(int a, int b) { unchecked { uint h = (uint)a * 374761393u + (uint)b * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFF) / 65535f; } }
        return Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), u), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), u), v);
    }
}
