namespace MarsColony.View.Models;

/// <summary>
/// What grows in the beds: potatoes in bushy rows of leaflets, and in a greenhouse every third pair of beds in wheat. One mesh for all the beds
/// of a building, one plain copy of it for further off; SoilLayer draws it, leaf.gdshader grows every plant from its own root and paints its leaves.
/// </summary>
public static partial class Models
{
    /// <summary>The beds of one kind, in its own space. Crop: from close by, and from further off. Soil: null where the roots hang in mist.</summary>
    public sealed record BedLook(ArrayMesh Crop, ArrayMesh CropFar, ArrayMesh? Soil, float Y);

    private static readonly Dictionary<string, BedLook> BedLooks = new(StringComparer.Ordinal);

    /// <summary>Does something grow in a building with this model?</summary>
    public static bool HasBeds(string model) => model is "grow_module" or "greenhouse" or "grow_bay" or "farm_hall";

    public static BedLook BedsOf(string model, float w, float d)
    {
        string key = $"{model}|{w}|{d}";
        if (BedLooks.TryGetValue(key, out var made)) return made;
        var beds = GreenBeds(GreenFormOf(model), w, d);
        bool racks = model == "grow_module";
        float foot = KitFloorM + 0.02f;
        ArrayMesh Grown(bool near)
        {
            var leaves = new Foliage(near);
            var rng = new RandomNumberGenerator { Seed = 7 };   // the same plants in both, so nothing jumps where one takes over from the other
            for (int i = 0; i < beds.Count; i++)
                if (!racks && i / 2 % 3 == 1) WheatBed(leaves, beds[i], rng);   // the beds come in pairs, either side of the aisle
                else PotatoBed(leaves, beds[i], rng, racks);
            return leaves.Build();
        }
        return BedLooks[key] = new BedLook(Grown(true), Grown(false), racks ? null : BedSoil(beds), foot);
    }

    // ---- the plants

    private static readonly Color PotatoOld = new(0.17f, 0.34f, 0.11f), PotatoLeaf = new(0.27f, 0.47f, 0.15f), PotatoYoung = new(0.46f, 0.62f, 0.23f), PotatoStem = new(0.38f, 0.48f, 0.22f),
        PotatoYellow = new(0.66f, 0.62f, 0.22f), Petal = new(0.90f, 0.87f, 0.93f), PetalLilac = new(0.72f, 0.60f, 0.82f), Pollen = new(0.95f, 0.72f, 0.15f),
        WheatBlade = new(0.42f, 0.55f, 0.20f), WheatDry = new(0.70f, 0.62f, 0.28f), WheatEar = new(0.90f, 0.76f, 0.42f);

    private static void PotatoBed(Foliage to, Bed b, RandomNumberGenerator rng, bool racks)
    {
        const float RowM = 0.30f;
        int n = Math.Max(1, (int)((b.L - 0.2f) / RowM));
        float apart = b.D * (racks ? 0.24f : 0.25f), age = racks ? rng.RandfRange(0.72f, 1f) : 1;   // a tray is planted a few weeks after the one before it
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < n; i++)
            {
                float x = b.X - b.L / 2 + 0.1f + (i + (row == 0 ? 0.35f : 0.65f)) * (b.L - 0.2f) / n + rng.RandfRange(-0.04f, 0.04f);
                float z = b.Z + (row == 0 ? -apart : apart) + rng.RandfRange(-0.03f, 0.03f);
                Potato(to, new Vector3(x, b.Y, z), age * rng.RandfRange(0.78f, 1.12f), rng);
            }
    }

    /// <summary>A potato plant: branches arching out of one root, each with a big leaflet at its end and a pair behind it, the young ones pale in the middle.</summary>
    private static void Potato(Foliage to, Vector3 root, float size, RandomNumberGenerator rng)
    {
        const int Branches = 10;
        float turn = rng.RandfRange(0, Mathf.Tau), shade = rng.RandfRange(0.86f, 1.12f);
        to.Plant(root, rng.Randf());
        for (int k = 0; k < Branches; k++)
        {
            float up = (float)k / (Branches - 1);   // 0 the oldest and lowest, 1 the crown
            float yaw = turn + k * 2.4f + rng.RandfRange(-0.25f, 0.25f), out_ = size * Mathf.Lerp(0.17f, 0.035f, up * up) * rng.RandfRange(0.85f, 1.15f), high = size * Mathf.Lerp(0.09f, 0.29f, up) * rng.RandfRange(0.9f, 1.1f);
            float leaf = size * Mathf.Lerp(0.150f, 0.095f, up) * rng.RandfRange(0.9f, 1.12f), lift = Mathf.Lerp(0.05f, 0.75f, up * up) + rng.RandfRange(-0.12f, 0.12f);
            var way = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
            var tip = root + way * out_ + Vector3.Up * high;
            var colour = up < 0.45f ? PotatoOld.Lerp(PotatoLeaf, up / 0.45f) : PotatoLeaf.Lerp(PotatoYoung, (up - 0.45f) / 0.55f);
            if (k == 0 && rng.Randf() < 0.22f) colour = PotatoYellow;   // the lowest leaf goes first
            colour = Shaded(colour, shade * rng.RandfRange(0.92f, 1.08f));
            if (to.Near) to.Stem(root, tip, 0.006f * size, Shaded(PotatoStem, shade));
            to.Leaf(tip, yaw, lift, leaf * (to.Near ? 1 : 1.5f), leaf * (to.Near ? 0.40f : 0.62f), 0.35f, colour);
            if (to.Near)
                foreach (float s in Sides)
                    to.Leaf(root.Lerp(tip, 0.80f) + Vector3.Up * 0.004f, yaw + s * rng.RandfRange(1.0f, 1.4f), lift * 0.8f, leaf * 0.80f, leaf * 0.32f, 0.35f, Shaded(colour, 0.94f));
        }
        float flowers = rng.Randf();
        var petal = rng.Randf() < 0.5f ? Petal : PetalLilac;
        if (flowers < 0.2f && size > 0.8f)
            for (int i = 0; i < 3; i++)
            {
                float a = turn + i * 2.1f;
                to.Flower(root + new Vector3(Mathf.Cos(a) * 0.045f, size * 0.29f + 0.055f + i * 0.012f, Mathf.Sin(a) * 0.045f), 0.024f, petal, Pollen);
            }
    }

    private static void WheatBed(Foliage to, Bed b, RandomNumberGenerator rng)
    {
        const int Rows = 5;
        int n = Math.Max(1, (int)((b.L - 0.12f) / 0.13f));
        for (int row = 0; row < Rows; row++)
            for (int i = 0; i < n; i++)
            {
                var root = new Vector3(b.X - b.L / 2 + 0.06f + (i + 0.5f) * (b.L - 0.12f) / n + rng.RandfRange(-0.03f, 0.03f), b.Y, b.Z + (row - (Rows - 1) / 2f) * (b.D - 0.16f) / (Rows - 1) + rng.RandfRange(-0.02f, 0.02f));
                Wheat(to, root, rng.RandfRange(0.85f, 1.1f), rng);
            }
    }

    /// <summary>A tuft of dwarf wheat: a few blades bending over, and its ears standing over them.</summary>
    private static void Wheat(Foliage to, Vector3 root, float size, RandomNumberGenerator rng)
    {
        float turn = rng.RandfRange(0, Mathf.Tau), shade = rng.RandfRange(0.88f, 1.12f);
        to.Plant(root, rng.Randf());
        int blades = to.Near ? 5 : 2;
        for (int k = 0; k < 5; k++)
        {
            float yaw = turn + k * 2.4f + rng.RandfRange(-0.3f, 0.3f), long_ = size * rng.RandfRange(0.26f, 0.36f), dry = rng.Randf() * 0.6f;
            if (k < blades) to.Blade(root, yaw, long_, to.Near ? 0.011f : 0.030f, Shaded(WheatBlade.Lerp(WheatDry, dry), shade));
        }
        for (int k = 0; k < 3; k++)
        {
            float yaw = turn + 1 + k * 2.1f, high = size * rng.RandfRange(0.36f, 0.44f), lean = rng.RandfRange(0.03f, 0.07f), tone = rng.RandfRange(0.9f, 1.1f);
            var foot = root + new Vector3(Mathf.Cos(yaw) * lean, high, Mathf.Sin(yaw) * lean);
            if (to.Near) to.Stem(root, foot, 0.0035f, Shaded(WheatDry, shade));
            if (to.Near || k < 2) to.Ear(foot, yaw, size * 0.095f, to.Near ? 0.013f : 0.020f, Shaded(WheatEar, tone));
        }
    }

    private static Color Shaded(Color c, float k) => new(Mathf.Min(1, c.R * k), Mathf.Min(1, c.G * k), Mathf.Min(1, c.B * k), c.A);

    // ---- the soil under them: its top, two ridges along the bed and the clods on them (white: SoilLayer colours it)

    private static ArrayMesh BedSoil(List<Bed> beds)
    {
        var parts = new List<(Mesh, Transform3D, Color)>();
        var rng = new RandomNumberGenerator { Seed = 11 };
        var clod = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 5, Rings = 1 };
        foreach (var b in beds)
        {
            parts.Add((new BoxMesh { Size = new Vector3(b.L - 0.045f, 0.05f, b.D - 0.045f) }, new Transform3D(Basis.Identity, new Vector3(b.X, b.Y + 0.01f, b.Z)), Colors.White));
            foreach (float s in Sides)
            {
                float z = b.Z + s * b.D * 0.25f;
                parts.Add((new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.12f, Height = b.L - 0.12f, RadialSegments = 8, Rings = 0 },
                    new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2).Scaled(new Vector3(1, 0.5f, 1)), new Vector3(b.X, b.Y + 0.02f, z)), Colors.White));
                int n = Math.Max(1, (int)((b.L - 0.2f) / 0.22f));
                for (int i = 0; i < n; i++)
                {
                    float r = rng.RandfRange(0.03f, 0.08f), shade = rng.RandfRange(0.7f, 1.2f);
                    parts.Add((clod, new Transform3D(new Basis(Vector3.Up, rng.RandfRange(0, 3)) * Basis.FromScale(new Vector3(r * 1.4f, r * 0.8f, r)),
                        new Vector3(b.X - b.L / 2 + 0.1f + (i + rng.Randf()) * (b.L - 0.2f) / n, b.Y + 0.065f, z + rng.RandfRange(-0.12f, 0.12f))), new Color(shade, shade, shade)));
                }
            }
        }
        return MeshMerge.Build(parts);
    }

    /// <summary>
    /// Leaves made straight into one mesh, one-sided (the shader shows both). UV is the place on a leaf (x across it, -1 to 1; y from its stalk to its
    /// tip, or below 0 for what has no veins), CUSTOM0 the root its plant grows from and a number of the plant's own.
    /// </summary>
    private sealed class Foliage(bool near)
    {
        public readonly bool Near = near;
        readonly List<Vector3> _at = new(), _out = new();
        readonly List<Color> _colour = new();
        readonly List<Vector2> _uv = new();
        readonly List<float> _root = new();
        readonly List<int> _tris = new();
        Vector3 _foot;
        float _own;

        public void Plant(Vector3 root, float own) { _foot = root; _own = own; }

        int Point(Vector3 p, Vector3 n, float u, float v, Color c)
        {
            _at.Add(p); _out.Add(n.Normalized()); _uv.Add(new Vector2(u, v)); _colour.Add(c);
            _root.Add(_foot.X); _root.Add(_foot.Y); _root.Add(_foot.Z); _root.Add(_own);
            return _at.Count - 1;
        }

        /// <summary>A leaf from its stalk's end, out along yaw: lift is how steeply it starts up, droop how far its tip hangs back down (share of its length).
        /// Its two halves are turned a little apart, so each catches the light its own way.</summary>
        public void Leaf(Vector3 from, float yaw, float lift, float length, float half, float droop, Color c)
        {
            var way = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw)); var side = new Vector3(-way.Z, 0, way.X);
            float flat_ = Mathf.Cos(lift), rise = Mathf.Sin(lift);
            Vector3 Spine(float t) => from + (way * (flat_ * t) + Vector3.Up * (rise * t - droop * t * t)) * length;
            Vector3 Up(float t) => (Vector3.Up * flat_ - way * (rise - 2 * droop * t)).Normalized();
            var pale = c.Lightened(0.06f);
            int foot = Point(Spine(0), Up(0), 0, 0, c), tip = Point(Spine(1), Up(1), 0, 1, pale);
            Span<int> l = stackalloc int[2], r = stackalloc int[2];
            int cuts = Near ? 2 : 1;
            for (int i = 0; i < cuts; i++)
            {
                float t = Near ? (i == 0 ? 0.30f : 0.68f) : 0.45f, wide = half * (i == 0 ? 1 : 0.74f);
                var fold = Vector3.Up * (wide * 0.30f);
                l[i] = Point(Spine(t) - side * wide + fold, Up(t) + side * 0.45f, -1, t, c);
                r[i] = Point(Spine(t) + side * wide + fold, Up(t) - side * 0.45f, 1, t, c);
            }
            _tris.AddRange([foot, l[0], r[0]]);
            if (cuts == 2) _tris.AddRange([l[0], l[1], r[1], l[0], r[1], r[0]]);
            _tris.AddRange([l[cuts - 1], tip, r[cuts - 1]]);
        }

        /// <summary>A grass blade: up from the root and over.</summary>
        public void Blade(Vector3 from, float yaw, float length, float half, Color c)
        {
            var way = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw)); var side = new Vector3(-way.Z, 0, way.X);
            var bend = from + way * (length * 0.22f) + Vector3.Up * (length * 0.80f);
            var n = Vector3.Up * 0.7f - way * 0.5f;
            int a = Point(from - side * half, n, 0, -1, c.Darkened(0.25f)), b = Point(from + side * half, n, 0, -1, c.Darkened(0.25f));
            int l = Point(bend - side * half, n, 0, -1, c), r = Point(bend + side * half, n, 0, -1, c), tip = Point(from + way * (length * 0.62f) + Vector3.Up * (length * 0.86f), Vector3.Up, 0, -1, c.Lightened(0.08f));
            _tris.AddRange([a, l, r, a, r, b, l, tip, r]);
        }

        /// <summary>A stalk: three-sided, no ends.</summary>
        public void Stem(Vector3 from, Vector3 to, float r, Color c)
        {
            int b = _at.Count;
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.Tau / 3; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Point(from + o * r, o, 0, -1, c.Darkened(0.2f)); Point(to + o * (r * 0.7f), o, 0, -1, c);
            }
            for (int i = 0; i < 3; i++) { int j = (i + 1) % 3; _tris.AddRange([b + 2 * i, b + 2 * i + 1, b + 2 * j + 1, b + 2 * i, b + 2 * j + 1, b + 2 * j]); }
        }

        /// <summary>An ear of wheat: a slim spindle, nodding the way it leans.</summary>
        public void Ear(Vector3 foot, float yaw, float length, float r, Color c)
        {
            var tip = foot + new Vector3(Mathf.Cos(yaw) * length * 0.35f, length, Mathf.Sin(yaw) * length * 0.35f);
            var mid = foot.Lerp(tip, 0.4f);
            int a = Point(foot, Vector3.Down, 0, -1, c.Darkened(0.2f)), z = Point(tip, Vector3.Up, 0, -1, c.Lightened(0.15f)), b = _at.Count;
            for (int i = 0; i < 3; i++) { float t = yaw + i * Mathf.Tau / 3; var o = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)); Point(mid + o * r, o + Vector3.Up * 0.3f, 0, -1, c); }
            for (int i = 0; i < 3; i++) { int j = b + (i + 1) % 3; _tris.AddRange([a, b + i, j, b + i, z, j]); }
        }

        /// <summary>A flower lying open: five petals round a yellow eye.</summary>
        public void Flower(Vector3 at, float r, Color petal, Color eye)
        {
            if (!Near) return;
            int mid = Point(at, Vector3.Up, 0, -1, eye);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.Tau / 5; var o = new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a)); var s = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.55f;
                _tris.AddRange([mid, Point(at + (o - s) * r, Vector3.Up, 0, -1, petal), Point(at + (o + s) * r, Vector3.Up, 0, -1, petal)]);
            }
        }

        public ArrayMesh Build()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _at.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = _out.ToArray(); arrays[(int)Mesh.ArrayType.Color] = _colour.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray(); arrays[(int)Mesh.ArrayType.Custom0] = _root.ToArray(); arrays[(int)Mesh.ArrayType.Index] = _tris.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
            return mesh;
        }
    }
}
