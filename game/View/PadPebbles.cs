using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>data/inside.json suitport_pad pebbles: the small stones on the platform before the suitports and round its foot.</summary>
public readonly record struct PebbleRule(float OnAM, float RoundAM, float MinM, float MaxM, float Steep, float InM, float OutM, int Corners, float ReachM);

/// <summary>
/// A few pebbles boots kicked up onto the platform, and some more round its foot (Ivo 12-26): the plain's own chips (LooseStones) in their own skin. They lie along its edges and in its
/// corners, never where one walks. The plain's stones are swept from trodden ground, so these have a material of their own that knows nothing of wear.
/// </summary>
public sealed partial class LockLayer
{
    /// <summary>The plain's stones and soil (data/stones.json): the platform's dust and pebbles are the same.</summary>
    public StoneRules? Loose { get; init; }
    ShaderMaterial? _chip;
    // the lamps' light on the ground (BaseSheet): the platforms and their pebbles have it too, or they lie blue in lit dust at night
    readonly List<ShaderMaterial> _lit = new();
    (Texture2D Map, Rect2 Area)? _lamplight;

    public void Shine(Texture2D map, Rect2 area) { _lamplight = (map, area); foreach (var m in _lit) Shone(m); }
    void Light(ShaderMaterial m) { _lit.Add(m); Shone(m); }
    void Shone(ShaderMaterial m)
    {
        if (_lamplight is not { } l) return;
        m.SetShaderParameter("lamp_map", l.Map); m.SetShaderParameter("lamp_origin", l.Area.Position); m.SetShaderParameter("lamp_size", l.Area.Size);
    }

    readonly Mesh?[] _chips = new Mesh?[4];

    /// <summary>The pebbles of one platform, on its footing's node; run: how far its steps go out.</summary>
    void Strew(Node3D node, in Transform3D at, float wide, float run)
    {
        if (Loose is not { } book) return;
        var q = Inside.Book.Pebbles; var lie = book.Lie;
        if (_chip == null)
        {
            _chip = new ShaderMaterial { Shader = new Shader { Code = GD.Load<Shader>("res://art/shaders/stone.gdshader").Code.Replace("shader_type spatial;", "shader_type spatial;\n#define LAMPLIT") } };
            Light(_chip);
            foreach (var (name, value) in book.Skin.Concat(book.Seat)) _chip.SetShaderParameter(name, value);
            _chip.SetShaderParameter("pixels", new Vector2(book.GonePx, book.WholePx));
        }
        var rng = new SplitMix64(ViewStyle.PebbleSeed ^ (ulong)(long)Mathf.Round(at.Origin.X * 17) * 131 ^ (ulong)(long)Mathf.Round(at.Origin.Z * 17));
        float U(double a, double b) => (float)rng.Uniform(a, b);
        const float deep = (float)PadDeepM, rail = 0.05f;
        float hx = wide / 2, hz = deep / 2, whole = book.Colours.Sum(c => c.Share);
        var all = new List<(Transform3D At, Color Rgb, Color Own)>();
        // a chip of radius r at a place on the platform's level, the ground's or the deck's height and slope under it
        void One(float x, float z, float r, float high, float sx, float sz)
        {
            float tall = U(lie.LowM, lie.TallM), up = -U(lie.SunkFrom, lie.SunkTo) * tall * r, pick = U(0, whole);
            var turn = new Basis(Vector3.Up, U(0, Mathf.Tau)) * new Basis(Vector3.Right, U(-lie.Lean, lie.Lean));
            var leans = new Vector3(-sx, 1, -sz).Normalized();
            if (leans.Y < 0.9999f) turn = new Basis(new Vector3(leans.Z, 0, -leans.X).Normalized(), Mathf.Acos(leans.Y)) * turn;
            var rgb = book.Colours[^1].Rgb;
            foreach (var (share, c) in book.Colours) { if (pick < share) { rgb = c; break; } pick -= share; }
            var shape = turn * new Basis(new Vector3(r, 0, 0), new Vector3(0, tall * r, 0), new Vector3(U(-lie.Skew, lie.Skew) * r, 0, U(lie.NarrowM, lie.WideM) * r));
            all.Add((new Transform3D(shape, new Vector3(x, high + up, z)), rgb with { A = q.ReachM / 1000 }, new Color(sx, sz, up, U(0, 1))));
        }
        float Radius() => q.MinM + (q.MaxM - q.MinM) * Mathf.Pow(U(0, 1), q.Steep);
        // on it: along the two sides and the hull's edge, and at the lip only in its corners
        for (int left = (int)Mathf.Round(q.OnAM * wide); left > 0; left--)
        {
            float r = Radius(), off = rail + r + q.InM * Mathf.Pow(U(0, 1), 2), side = rng.Uniform(0, 1) < 0.5 ? -1 : 1, x, z;
            if (rng.Uniform(0, 1) < 0.4) { x = U(-hx + rail + r, hx - rail - r); z = -hz + off; }
            else { x = side * (hx - off); float t = U(0, 1); z = (rng.Uniform(0, 1) < 0.5 ? -1 : 1) * (hz - rail - r) * (1 - t * t); }   // most of them towards a corner
            One(x, z, r, PadTopM - 0.006f, 0, 0);
        }
        // round its foot, on the ground: close in thicker, none on the way off it
        for (int left = (int)Mathf.Round(q.RoundAM * 2 * (wide + deep)); left > 0; left--)
        {
            float r = Radius(), t = U(0, 1), off = r + 0.02f + q.OutM * t * t, along = U(0, 2 * (wide + deep)), x, z;
            if (along < 2 * wide) { x = along % wide - hx; z = (along < wide ? -1 : 1) * (hz + off); }
            else { x = (along < 2 * wide + deep ? -1 : 1) * (hx + off); z = (along - 2 * wide) % deep - hz; }
            if (z > hz && Mathf.Abs(x) < hx * (run > 0 ? 0.9f : 0.45f)) continue;
            const float e = 0.1f;
            One(x, z, r, Down(at, x, z), (Down(at, x + e, z) - Down(at, x - e, z)) / (2 * e), (Down(at, x, z + e) - Down(at, x, z - e)) / (2 * e));
        }
        if (all.Count == 0) return;
        int k = (int)rng.Uniform(0, _chips.Length);
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, InstanceCount = all.Count, Mesh = _chips[k] ??= Stones.Flake(ViewStyle.PebbleSeed + 700 + (ulong)k, q.Corners) };
        for (int i = 0; i < all.Count; i++) { multi.SetInstanceTransform(i, all[i].At); multi.SetInstanceColor(i, all[i].Rgb); multi.SetInstanceCustomData(i, all[i].Own); }
        node.AddChild(new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = _chip, VisibilityRangeEnd = q.ReachM });
    }
}
