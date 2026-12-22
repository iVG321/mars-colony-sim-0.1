using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The known sites round the base (snapshot Sites): a wreck, a rock or an outcrop where each lies, a tag over it until it is brought home,
/// and the driver at work beside their rover. Built once a game; only tags and the worker change.
/// </summary>
public sealed partial class SiteLayer : Node3D
{
    readonly Dictionary<string, (WorldTag Tag, Node3D Worker)> _marks = new(StringComparer.Ordinal);
    static readonly Color Open = new(1f, 0.82f, 0.45f), Busy = new(0.6f, 1f, 0.65f), Done = new(0.65f, 0.65f, 0.65f);

    /// <summary>The site under a ground point (sim x, y), or null.</summary>
    public static ExpeditionSnap? At(ColonySnapshot s, double x, double y)
        => s.Sites.FirstOrDefault(p => (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) <= ReachM * ReachM);
    const double ReachM = 8;

    public static Vector3 WorldOf(ExpeditionSnap p) => new((float)p.X, OnLand.At(p.X, p.Y), (float)-p.Y);

    public void Draw(ColonySnapshot s, string? picked)
    {
        foreach (var p in s.Sites)
        {
            if (!_marks.TryGetValue(p.Id, out var m)) m = _marks[p.Id] = Build(p);
            string text = p.State switch
            {
                SiteState.Home => p.Id == picked ? p.Label : "",
                SiteState.Working => $"{p.Label}\n{p.DoneS / 3600:0.0} of {p.WorkS / 3600:0.#} h done",
                _ => p.DoneS > 0 && p.State == SiteState.Open ? $"{p.Label}\nhalf done" : p.Label,
            };
            m.Tag.Text = text;
            m.Tag.Visible = text.Length > 0;
            m.Tag.Modulate = p.State == SiteState.Home ? Done : p.State == SiteState.Open ? Open : Busy;
            m.Worker.Visible = p.State == SiteState.Working;
            if (m.Worker.Visible && s.Vehicles.FirstOrDefault(v => v.Id == p.VehicleId) is { } v)
            {
                // a few steps from the wreck, on the rover's side, facing it
                double dx = v.X - p.X, dy = v.Y - p.Y, l = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy));
                double wx = p.X + dx / l * 4.2, wy = p.Y + dy / l * 4.2;
                m.Worker.Transform = new Transform3D(new Basis(Vector3.Up, (float)Math.Atan2(-dy, -dx)), new Vector3((float)wx, OnLand.At(wx, wy), (float)-wy));
            }
        }
    }

    /// <summary>Tilted with the ground under it.</summary>
    public static Basis Lie(double x, double y)
    {
        const double r = 3.5;
        var e = new Vector3((float)(2 * r), OnLand.At(x + r, y) - OnLand.At(x - r, y), 0);
        var n = new Vector3(0, OnLand.At(x, y + r) - OnLand.At(x, y - r), (float)(-2 * r));
        var up = e.Cross(n).Normalized();
        if (up.Y < 0) up = -up;
        var side = e.Normalized();
        return new Basis(side, up, side.Cross(up));
    }

    /// <summary>One site's model under this node (its card picture is taken from it too).</summary>
    public static void Raise(Node3D body, string model)
    {
        switch (model)
        {
            case "sky_crane": SkyCrane(body); break;
            case "backshell": Backshell(body); break;
            case "heat_shield": HeatShield(body); break;
            case "meteorite": Meteorite(body); break;
            default: Outcrop(body); break;
        }
        BuildingLayer.Weather(body);
    }

    (WorldTag, Node3D) Build(ExpeditionSnap p)
    {
        var body = new Node3D { Name = p.Id, Transform = new Transform3D(Lie(p.X, p.Y), WorldOf(p)) };
        AddChild(body);
        Raise(body, p.Model);
        var tag = new WorldTag { Priority = 1, Position = WorldOf(p) + new Vector3(0, 5f, 0) };
        AddChild(tag);
        var worker = Worker();
        AddChild(worker);
        return (tag, worker);
    }

    // ---------------------------------------------------------------- the models (metres, y up)

    static StandardMaterial3D Mat(float r, float g, float b, float rough = 0.8f, float metal = 0) => new() { AlbedoColor = new Color(r, g, b), Roughness = rough, Metallic = metal };
    static readonly Color Foil = new(0.80f, 0.60f, 0.25f);

    static void Put(Node3D to, Mesh mesh, StandardMaterial3D mat, Vector3 at, Vector3 turnDeg = default)
        => to.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = at, RotationDegrees = turnDeg });

    static void Scorch(Node3D to, float r) => Put(to, new CylinderMesh { TopRadius = r, BottomRadius = r * 1.12f, Height = 0.36f, RadialSegments = 28 }, Mat(0.24f, 0.14f, 0.10f, 1f), new Vector3(0, -0.10f, 0));

    /// <summary>The descent stage nose down in its own small crater: a flat hexagon frame, two gold tanks, eight engine bells, broken struts.</summary>
    static void SkyCrane(Node3D b)
    {
        Scorch(b, 3.6f);
        var frame = new Node3D { Position = new Vector3(0, 0.9f, 0), RotationDegrees = new Vector3(24, 15, -11) };
        b.AddChild(frame);
        var grey = Mat(0.62f, 0.62f, 0.63f, 0.5f, 0.5f); var dark = Mat(0.13f, 0.12f, 0.12f); var gold = Mat(Foil.R, Foil.G, Foil.B, 0.35f, 0.6f);
        Put(frame, new CylinderMesh { TopRadius = 1.5f, BottomRadius = 1.6f, Height = 0.35f, RadialSegments = 6 }, grey, Vector3.Zero);
        foreach (float side in new[] { -0.7f, 0.7f }) Put(frame, new SphereMesh { Radius = 0.55f, Height = 1.1f }, gold, new Vector3(side, 0.45f, 0));
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.Pi / 4 + i * Mathf.Pi / 2;
            var arm = new Vector3(Mathf.Cos(a) * 1.75f, 0, Mathf.Sin(a) * 1.75f);
            Put(frame, new BoxMesh { Size = new Vector3(0.9f, 0.12f, 0.12f) }, grey, arm * 0.9f, new Vector3(0, -Mathf.RadToDeg(a), 0));
            Put(frame, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.24f, Height = 0.5f, RadialSegments = 12 }, dark, arm + new Vector3(0, -0.3f, 0));
        }
        foreach (var (x, z, t) in new[] { (3.1f, 1.2f, 30f), (-2.7f, 2.4f, -55f), (1.4f, -3.3f, 100f), (-3.4f, -1.5f, 10f) })
            Put(b, new BoxMesh { Size = new Vector3(1.1f, 0.08f, 0.16f) }, grey, new Vector3(x, 0.12f, z), new Vector3(6, t, 10));
    }

    /// <summary>The white cone on its side, cracked at the rim, and the striped parachute spread flat behind it on its lines.</summary>
    static void Backshell(Node3D b)
    {
        var white = Mat(0.86f, 0.85f, 0.82f, 0.6f); white.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        Put(b, new CylinderMesh { TopRadius = 0.75f, BottomRadius = 2.25f, Height = 1.7f, RadialSegments = 20, CapBottom = false }, white, new Vector3(0, 1.45f, 0), new Vector3(0, 20, 68));
        Put(b, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.62f, Height = 0.5f, RadialSegments = 14 }, Mat(0.35f, 0.34f, 0.33f), new Vector3(-1.0f, 1.85f, 0.35f), new Vector3(0, 20, 68));
        var orange = Mat(0.90f, 0.42f, 0.16f, 0.95f); var cloth = Mat(0.93f, 0.92f, 0.88f, 0.95f);
        for (int k = 0; k < 14; k++)
        {
            float a = k * Mathf.Tau / 14;
            Put(b, new PrismMesh { Size = new Vector3(1.75f, 3.7f, 0.10f) }, k % 2 == 0 ? orange : cloth,
                new Vector3(-8.5f + Mathf.Cos(a) * 1.85f, 0.14f + 0.05f * (k % 3), Mathf.Sin(a) * 1.85f), new Vector3(90, -Mathf.RadToDeg(a) - 90 + 180, 0));
        }
        for (int k = -2; k <= 2; k++) Put(b, new BoxMesh { Size = new Vector3(4.2f, 0.03f, 0.03f) }, cloth, new Vector3(-3.2f, 0.08f, k * 0.28f), new Vector3(0, k * 5, 0));
    }

    /// <summary>The shield in two big shards and some small ones: black outside, honeycomb inside.</summary>
    static void HeatShield(Node3D b)
    {
        Scorch(b, 3.2f);
        var black = Mat(0.17f, 0.12f, 0.10f, 0.95f); var comb = Mat(0.70f, 0.62f, 0.45f, 0.7f, 0.2f);
        foreach (var (x, z, t, lean, s) in new[] { (-0.9f, 0.2f, 0f, 38f, 1f), (1.7f, -0.8f, 145f, -28f, 0.72f) })
        {
            var n = new Node3D { Position = new Vector3(x, 0.75f * s, z), RotationDegrees = new Vector3(lean, t, 0), Scale = Vector3.One * s };
            b.AddChild(n);
            Put(n, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 2.2f, Height = 0.6f, RadialSegments = 18 }, black, Vector3.Zero, new Vector3(180, 0, 0));
            Put(n, new CylinderMesh { TopRadius = 2.1f, BottomRadius = 2.1f, Height = 0.06f, RadialSegments = 18 }, comb, new Vector3(0, 0.32f, 0));
        }
        for (int k = 0; k < 7; k++)
        {
            float a = k * 0.9f + 0.3f, r = 2.9f + (k * 7 % 5) * 0.35f;
            Put(b, new BoxMesh { Size = new Vector3(0.5f + 0.1f * (k % 3), 0.07f, 0.35f) }, k % 2 == 0 ? black : comb, new Vector3(Mathf.Cos(a) * r, 0.1f, Mathf.Sin(a) * r), new Vector3(8, k * 51, 5));
        }
    }

    /// <summary>A dark, pitted iron on the sand.</summary>
    static void Meteorite(Node3D b)
    {
        var iron = Mat(0.20f, 0.19f, 0.21f, 0.35f, 0.85f); var pit = Mat(0.09f, 0.08f, 0.09f, 0.7f, 0.4f);
        var n = new Node3D { Position = new Vector3(0, 0.55f, 0), Scale = new Vector3(1.35f, 0.8f, 1f), RotationDegrees = new Vector3(0, 25, 6) };
        b.AddChild(n);
        Put(n, new SphereMesh { Radius = 0.9f, Height = 1.7f, RadialSegments = 9, Rings = 5 }, iron, Vector3.Zero);
        Put(n, new SphereMesh { Radius = 0.6f, Height = 1.0f, RadialSegments = 8, Rings = 4 }, iron, new Vector3(0.6f, 0.25f, 0.25f));
        for (int k = 0; k < 9; k++)
        {
            float a = k * 2.4f, e = 0.25f + (k % 4) * 0.25f;
            Put(n, new SphereMesh { Radius = 0.16f, Height = 0.32f, RadialSegments = 8, Rings = 4 }, pit, new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e)) * 0.84f);
        }
    }

    /// <summary>A low scarp: thin layers, each set back from the one below, pale and rust by turns.</summary>
    static void Outcrop(Node3D b)
    {
        // thin beds, broken edges, dipping into the ground at the back; soft beds eroded in under hard ledges
        for (int k = 0; k < 11; k++)
        {
            bool hard = k % 2 == 0;
            var m = hard ? Mat(0.60f, 0.45f, 0.34f, 1f) : Mat(0.40f, 0.24f, 0.17f, 1f);
            float r = 4.6f - k * 0.27f - (hard ? 0 : 0.35f), h = hard ? 0.14f + 0.05f * (k % 3) : 0.12f;
            var bed = new Node3D { Position = new Vector3(0.22f * (k * 5 % 4) - 0.3f, 0.05f + k * 0.15f, -0.30f * k + 0.4f), RotationDegrees = new Vector3(-7, 0, 2), Scale = new Vector3(1, 1, 0.56f) };
            b.AddChild(bed);
            Put(bed, new CylinderMesh { TopRadius = r, BottomRadius = r * 1.03f, Height = h, RadialSegments = 7 + k * 3 % 4 }, m, Vector3.Zero, new Vector3(0, k * 47, 0));
        }
        foreach (var (x, z, r) in new[] { (3.6f, 2.9f, 0.5f), (-3.1f, 3.2f, 0.38f), (0.6f, 3.5f, 0.3f), (-4.7f, 0.9f, 0.55f) })
            Put(b, new BoxMesh { Size = new Vector3(r * 1.7f, r, r * 1.3f) }, Mat(0.52f, 0.35f, 0.26f, 1f), new Vector3(x, r * 0.35f, z), new Vector3(10, x * 40, 6));
    }

    /// <summary>A suited colonist, one arm out to the wreck, a tool case beside them.</summary>
    static Node3D Worker()
    {
        var n = new Node3D { Visible = false };
        var suit = Mat(0.93f, 0.92f, 0.88f, 0.6f);
        Put(n, new CapsuleMesh { Radius = 0.24f, Height = 1.35f }, suit, new Vector3(0, 0.75f, 0));
        Put(n, new SphereMesh { Radius = 0.2f, Height = 0.4f }, Mat(0.95f, 0.65f, 0.25f, 0.2f, 0.4f), new Vector3(0.02f, 1.5f, 0));
        Put(n, new BoxMesh { Size = new Vector3(0.26f, 0.6f, 0.42f) }, Mat(0.75f, 0.75f, 0.74f), new Vector3(-0.27f, 0.95f, 0));
        Put(n, new CapsuleMesh { Radius = 0.08f, Height = 0.7f }, suit, new Vector3(0.36f, 1.02f, 0.18f), new Vector3(0, 0, 70));
        Put(n, new BoxMesh { Size = new Vector3(0.5f, 0.28f, 0.3f) }, Mat(0.95f, 0.45f, 0.15f), new Vector3(0.2f, 0.14f, 0.8f));
        return n;
    }
}
