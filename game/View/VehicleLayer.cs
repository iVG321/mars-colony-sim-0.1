using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// Vehicles (vehicles step 3): one small procedural model per vehicle, built from what it can do (a battery deck, a seat, a radar mast when it
/// has a ground radar), never from its kind's name, so a vehicle added in data draws without code. Placed every frame on its planned leg
/// (VehicleSnap.PoseAt), on the ground's height. Also: the faint tracks every vehicle left, the picked vehicle's leg and dashed reach ring,
/// and the route being drawn with the path the planner found for it.
/// </summary>
public sealed partial class VehicleLayer : Node3D
{
    readonly Dictionary<string, (Node3D Body, Node3D Driver, Node3D? Load, Node3D? Tank)> _bodies = new(StringComparer.Ordinal);
    readonly MultiMesh _tracks = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new PlaneMesh { Size = new Vector2(0.38f, 4.2f) }, InstanceCount = 0 };
    readonly MeshInstance3D _leg = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _ring = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _draft = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _plan = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    // the headlights' light on the ground at night, a quad a moving vehicle (art/shaders/pool.gdshader)
    readonly MultiMesh _beams = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new PlaneMesh { Size = new Vector2(9f, 17f), SubdivideDepth = 7, CenterOffset = new Vector3(0, 0, -8.5f) } };
    readonly WorldTag _ringLabel = new() { Priority = 2 };
    int _tracksShown = -1;
    double _tracksAt;
    string? _legFor; DrivePath? _legPath; double[]? _legRoute;
    (string Id, double R, bool Batt, double X, double Y)? _ringShown;
    object? _draftShown, _planShown;

    static readonly Color LegColour = new(1f, 1f, 1f, 0.55f), BattRing = new(0.45f, 0.85f, 1f, 0.8f), DarkRing = new(1f, 0.72f, 0.25f, 0.85f);
    static readonly Color DraftColour = new(1f, 0.85f, 0.3f, 0.95f), PlanGood = new(0.55f, 1f, 0.6f, 0.8f), PlanBad = new(1f, 0.35f, 0.3f, 0.85f);

    public override void _Ready()
    {
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = _tracks, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/track.gdshader") },
        });
        AddChild(new MultiMeshInstance3D { Multimesh = _beams, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/pool.gdshader") } });
        AddChild(_leg); AddChild(_ring); AddChild(_draft); AddChild(_plan); AddChild(_ringLabel);
    }

    static float Ground(double x, double y) => OnLand.At(x, y);

    /// <summary>Where vehicle v stands at time t, in the world (Godot: sim y is -z; its nose along local +x).</summary>
    public static Transform3D WorldOf(VehicleSnap v, double t)
    {
        var p = v.PoseAt(t);
        var basis = new Basis(Vector3.Up, (float)p.H);
        // on a slope it leans with the ground under its wheels
        double c = Math.Cos(p.H), n = Math.Sin(p.H), l = v.LengthM * 0.36, w = v.WidthM * 0.5;
        float fore = Ground(p.X + c * l, p.Y + n * l), aft = Ground(p.X - c * l, p.Y - n * l), left = Ground(p.X - n * w, p.Y + c * w), right = Ground(p.X + n * w, p.Y - c * w);
        if (fore != aft || left != right)
            basis *= new Basis(Vector3.Back, Mathf.Atan2(fore - aft, (float)(2 * l))) * new Basis(Vector3.Right, Mathf.Atan2(left - right, (float)(2 * w)));
        return new Transform3D(basis, new Vector3((float)p.X, (fore + aft + left + right) / 4, (float)-p.Y));
    }

    /// <summary>The vehicle under a ground point (sim x, y) at time t, or null.</summary>
    const float TowGapM = 0.7f, TrailerM = 2.6f;

    public static VehicleSnap? At(ColonySnapshot s, double t, double x, double y)
    {
        foreach (var v in s.Vehicles)
        {
            var p = v.PoseAt(t);
            double dx = x - p.X, dy = y - p.Y;
            double along = dx * Math.Cos(p.H) + dy * Math.Sin(p.H), across = -dx * Math.Sin(p.H) + dy * Math.Cos(p.H);
            double back = v.CargoCapKg > 0 ? TowGapM + TrailerM : 0;   // the trailer is part of it
            if (along <= v.LengthM / 2 + 0.8 && along >= -(v.LengthM / 2 + back + 0.8) && Math.Abs(across) <= v.WidthM / 2 + 0.8) return v;
        }
        return null;
    }

    public void Draw(ColonySnapshot s, double t, string? picked, IReadOnlyList<(double X, double Y)>? draft, RouteCostSnap? cost)
    {
        foreach (var v in s.Vehicles)
        {
            if (!_bodies.TryGetValue(v.Id, out var b)) { b = Build(v); _bodies[v.Id] = b; }
            b.Body.Transform = WorldOf(v, t);
            b.Driver.Visible = v.Aboard && !s.Sites.Any(x => x.State == SiteState.Working && x.VehicleId == v.Id);
            for (int q = 1; q < v.Seats && !v.Cabin; q++) if (b.Body.GetNodeOrNull<Node3D>($"rider{q}") is { } r) r.Visible = b.Driver.Visible && q <= v.Riders.Length;
            if (b.Load != null)
            {
                // the load heaped in the trailer: grows with what it carries
                float f = v.CargoCapKg > 0 ? (float)Math.Clamp(v.CargoKg / v.CargoCapKg, 0, 1) : 0;
                bool water = v.CargoRes is "water_clean" or "water_dirty", crates = v.CargoRes != null && (v.CargoRes.StartsWith("kit:", StringComparison.Ordinal) || v.CargoRes == "spares");
                b.Load.Visible = f > 0.01f && !water && !crates;
                if (b.Tank != null)
                {
                    b.Tank.Visible = f > 0.01f && (water || crates);
                    ((Node3D)b.Tank.GetChild(0)).Visible = water; ((Node3D)b.Tank.GetChild(1)).Visible = crates;
                }
                b.Load.Scale = new Vector3(1, Math.Max(0.05f, f), 1);
            }
        }
        if (_beams.InstanceCount < s.Vehicles.Count) _beams.InstanceCount = s.Vehicles.Count;
        int beams = 0;
        foreach (var v in s.Vehicles)
        {
            if (!v.Moving && !v.Aboard) continue;
            var at = _bodies[v.Id].Body.Transform;
            var fwd = at.Basis.X.Normalized();
            var from = at.Origin + fwd * (float)(v.LengthM / 2); from.Y = Ground(from.X, -from.Z);
            var to = from + fwd * 16; to.Y = Ground(to.X, -to.Z);
            var back = (from - to).Normalized(); var side = Vector3.Up.Cross(back).Normalized();
            _beams.SetInstanceTransform(beams, new Transform3D(new Basis(side, back.Cross(side), back), from + new Vector3(0, 0.12f, 0)));
            _beams.SetInstanceColor(beams++, Models.ViewStyle.LampPool with { A = 1.6f });
        }
        _beams.VisibleInstanceCount = beams;
        DrawTracks(s);
        var sel = picked != null ? s.Vehicles.FirstOrDefault(v => v.Id == picked) : null;
        DrawLeg(sel);
        DrawRing(sel, draft != null);
        DrawDraft(sel, draft, cost);
    }

    // ---------------------------------------------------------------- the model

    /// <summary>A rover on its own, for its card picture.</summary>
    public Node3D Portrait(VehicleDef def)
    {
        var v = new VehicleSnap(def.Id, def.Id, def.Name, "", 0, 0, 0, "", 0, 0)
        {
            HasSeat = def.Seat != null, Seats = def.Seats, Blade = def.Blade != null, Cabin = def.HasCabin, Radar = def.Sensor("ground_radar")?.Get("strip_m", 0) ?? 0,
            LengthM = def.FootprintD, WidthM = def.FootprintW, CargoCapKg = def.Cargo?.Get("capacity_kg", 0) ?? 0,
        };
        var (root, driver, load, tank) = Build(v);
        driver.Visible = false;
        RemoveChild(root);
        return root;
    }

    /// <summary>A rover from its size and abilities: a chassis on six wheels, a battery deck, a seat with a roll bar, a radar mast if it has one.</summary>
    (Node3D, Node3D, Node3D?, Node3D?) Build(VehicleSnap v)
    {
        float L = (float)Math.Max(1.5, v.LengthM), W = (float)Math.Max(1.2, v.WidthM);
        var root = new Node3D { Name = v.Id };
        var chassis = new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.76f, 0.72f), Roughness = 0.7f };
        var dark = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.12f, 0.13f), Roughness = 0.9f };
        var panel = new StandardMaterial3D { AlbedoColor = new Color(0.10f, 0.16f, 0.32f), Roughness = 0.3f, Metallic = 0.4f };
        var accent = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.45f, 0.15f), Roughness = 0.6f };
        float wheelR = Math.Clamp(W * 0.18f, 0.28f, 0.45f);
        float deckY = wheelR * 1.6f;
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(L * 0.92f, 0.22f, W * 0.78f) }, Position = new Vector3(0, deckY, 0), MaterialOverride = chassis });
        // the battery deck under a solar skin, the back two thirds
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(L * 0.5f, 0.28f, W * 0.7f) }, Position = new Vector3(-L * 0.18f, deckY + 0.25f, 0), MaterialOverride = chassis });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(L * 0.48f, 0.03f, W * 0.66f) }, Position = new Vector3(-L * 0.18f, deckY + 0.41f, 0), MaterialOverride = panel });
        void Part(Mesh mesh, Vector3 at, StandardMaterial3D mat, Vector3 turn = default) =>
            root.AddChild(new MeshInstance3D { Mesh = mesh, Position = at, RotationDegrees = turn, MaterialOverride = mat });
        void Block(float x, float y, float z, Vector3 at, StandardMaterial3D mat, Vector3 turn = default) => Part(new BoxMesh { Size = new Vector3(x, y, z) }, at, mat, turn);
        void Rod(float radius, Vector3 from, Vector3 to, StandardMaterial3D mat)
        {
            var d = to - from;
            root.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = d.Length(), RadialSegments = 8 },
                Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, d.Normalized())), (from + to) / 2), MaterialOverride = mat,
            });
        }
        var metal = new StandardMaterial3D { AlbedoColor = new Color(0.46f, 0.45f, 0.44f), Roughness = 0.6f, Metallic = 0.3f };
        // six wheels (an axle at each end and the middle): a drum with cleats, a bare hub, hung on a rocker arm each side under a mudguard
        foreach (float side in new[] { -1f, 1f })
        {
            float wz = side * (W / 2 - 0.11f), hub = side * (W / 2 + 0.01f), arm = side * (W * 0.39f - 0.04f);
            foreach (float fx in new[] { -0.36f, 0f, 0.36f })
            {
                var c = new Vector3(L * fx, wheelR, wz);
                Part(new CylinderMesh { TopRadius = wheelR - 0.025f, BottomRadius = wheelR - 0.025f, Height = 0.24f, RadialSegments = 20 }, c, dark, new Vector3(90, 0, 0));
                Part(new CylinderMesh { TopRadius = wheelR * 0.5f, BottomRadius = wheelR * 0.58f, Height = 0.03f, RadialSegments = 12 }, c with { Z = hub }, metal, new Vector3(side * 90, 0, 0));
                for (int k = 0; k < 12; k++)
                {
                    float t = Mathf.Tau * k / 12;
                    Block(0.045f, 0.05f, 0.25f, c + new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0) * (wheelR - 0.02f), dark, new Vector3(0, 0, Mathf.RadToDeg(t)));
                }
                Block(wheelR * 1.5f, 0.03f, 0.3f, new Vector3(c.X, wheelR * 2 + 0.1f, wz), chassis);
            }
            Rod(0.045f, new Vector3(-L * 0.36f, wheelR, arm), new Vector3(-L * 0.18f, deckY - 0.02f, arm), metal);
            Rod(0.045f, new Vector3(-L * 0.18f, deckY - 0.02f, arm), new Vector3(0, wheelR, arm), metal);
            Rod(0.045f, new Vector3(0.1f, deckY - 0.04f, arm), new Vector3(L * 0.36f, wheelR, arm), metal);
        }
        // the seat at the front with a roll bar, a stripe along the side; with no seat, a lidar mast and a pair of eyes where the driver would be
        if (!v.HasSeat)
        {
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.5f, 0.35f, W * 0.6f) }, Position = new Vector3(L * 0.26f, deckY + 0.28f, 0), MaterialOverride = dark });
            root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.06f, Height = 0.9f }, Position = new Vector3(L * 0.2f, deckY + 0.85f, 0), MaterialOverride = chassis });
            root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.17f, BottomRadius = 0.17f, Height = 0.16f, RadialSegments = 16 }, Position = new Vector3(L * 0.2f, deckY + 1.38f, 0), MaterialOverride = accent });
            var eye = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.85f, 1f), EmissionEnabled = true, Emission = new Color(0.5f, 0.85f, 1f), EmissionEnergyMultiplier = 1.5f };
            foreach (float side in new[] { -1f, 1f })
                root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.09f, 0.22f) }, Position = new Vector3(L * 0.26f + 0.26f, deckY + 0.32f, side * W * 0.2f), MaterialOverride = eye });
        }
        else
        {
            // two seats, a console between the driver and the nose, and the roll cage over them
            foreach (float side in new[] { -1f, 1f })
            {
                Block(0.48f, 0.12f, 0.46f, new Vector3(L * 0.2f, deckY + 0.3f, side * W * 0.18f), dark);
                Block(0.1f, 0.62f, 0.44f, new Vector3(L * 0.2f - 0.26f, deckY + 0.6f, side * W * 0.18f), dark, new Vector3(0, 0, 8));
                Rod(0.035f, new Vector3(L * 0.07f, deckY + 0.1f, side * W * 0.36f), new Vector3(L * 0.08f, deckY + 1.6f, side * W * 0.31f), accent);
                Rod(0.03f, new Vector3(L * 0.08f, deckY + 1.6f, side * W * 0.31f), new Vector3(L * 0.33f, deckY + 1.5f, side * W * 0.31f), accent);
                Rod(0.03f, new Vector3(L * 0.33f, deckY + 1.5f, side * W * 0.31f), new Vector3(L * 0.42f, deckY + 0.1f, side * W * 0.35f), accent);
            }
            Rod(0.035f, new Vector3(L * 0.08f, deckY + 1.6f, -W * 0.31f), new Vector3(L * 0.08f, deckY + 1.6f, W * 0.31f), accent);
            Rod(0.03f, new Vector3(L * 0.33f, deckY + 1.5f, -W * 0.31f), new Vector3(L * 0.33f, deckY + 1.5f, W * 0.31f), accent);
            Block(0.16f, 0.34f, W * 0.6f, new Vector3(L * 0.39f, deckY + 0.28f, 0), chassis, new Vector3(0, 0, 14));
            Block(0.02f, 0.2f, 0.3f, new Vector3(L * 0.39f - 0.12f, deckY + 0.36f, W * 0.18f), panel, new Vector3(0, 0, 14));
        }
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(L * 0.9f, 0.06f, 0.02f) }, Position = new Vector3(0, deckY + 0.02f, W * 0.39f + 0.01f), MaterialOverride = accent });
        // the stripe on its other side, a tool case and a jerrican by the deck, and the dish that talks to the base
        Block(L * 0.9f, 0.06f, 0.02f, new Vector3(0, deckY + 0.02f, -W * 0.39f - 0.01f), accent);
        Block(0.55f, 0.24f, 0.3f, new Vector3(-L * 0.3f, deckY + 0.54f, W * 0.2f), metal);
        Block(0.2f, 0.36f, 0.28f, new Vector3(-L * 0.46f - 0.08f, deckY + 0.26f, W * 0.24f), accent);
        Rod(0.025f, new Vector3(-L * 0.4f, deckY + 0.4f, W * 0.05f), new Vector3(-L * 0.4f, deckY + 0.95f, W * 0.05f), metal);
        Part(new CylinderMesh { TopRadius = 0.24f, BottomRadius = 0.05f, Height = 0.1f, RadialSegments = 16 }, new Vector3(-L * 0.4f, deckY + 1.0f, W * 0.05f), chassis, new Vector3(38, 0, 20));
        // headlights, a pair low on the nose
        var lens = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.95f, 0.85f), EmissionEnabled = true, Emission = new Color(1f, 0.92f, 0.76f), EmissionEnergyMultiplier = 2.2f };
        foreach (float side in new[] { -1f, 1f })
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.11f, 0.2f) }, Position = new Vector3(L * 0.46f + 0.03f, deckY + 0.03f, side * W * 0.28f), MaterialOverride = lens });
        if (v.Radar > 0)
        {
            // a ground radar at the back, low over the ground, on a short mast (RIMFAX sits under Perseverance's rear)
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.35f, 0.12f, W * 0.5f) }, Position = new Vector3(-L * 0.5f, deckY - 0.12f, 0), MaterialOverride = accent });
            root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.04f, Height = 1.4f }, Position = new Vector3(-L * 0.38f, deckY + 0.9f, -W * 0.25f), MaterialOverride = dark });
            root.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.12f, Height = 0.24f }, Position = new Vector3(-L * 0.38f, deckY + 1.6f, -W * 0.25f), MaterialOverride = accent });
        }
        // the driver: a suited figure in the seat, shown while someone is aboard
        var driver = new Node3D();
        var suit = new StandardMaterial3D { AlbedoColor = new Color(0.93f, 0.92f, 0.88f), Roughness = 0.6f };
        driver.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 0.2f, Height = 0.8f }, Position = new Vector3(L * 0.2f, deckY + 0.85f, W * 0.18f), MaterialOverride = suit });
        driver.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.17f, Height = 0.34f }, Position = new Vector3(L * 0.2f, deckY + 1.35f, W * 0.18f), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.6f, 0.2f), Metallic = 0.7f, Roughness = 0.2f } });
        if (v.Blade)
        {
            // the blade across the nose on two arms
            var steel = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.53f, 0.50f), Roughness = 0.4f, Metallic = 0.5f };
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.12f, 0.7f, W * 1.12f) }, Position = new Vector3(L * 0.5f + 0.45f, 0.42f, 0), RotationDegrees = new Vector3(0, 0, 12), MaterialOverride = steel });
            foreach (float side in new[] { -1f, 1f })
                root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.0f, 0.1f, 0.12f) }, Position = new Vector3(L * 0.5f, 0.45f, side * W * 0.28f), MaterialOverride = accent });
        }
        if (v.Cabin)
        {
            // a closed cabin over the front two thirds: a pale hull with a dark window band
            var glass = new StandardMaterial3D { AlbedoColor = new Color(0.10f, 0.16f, 0.20f), Roughness = 0.1f, Metallic = 0.3f };
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(L * 0.72f, 1.5f, W * 0.8f) }, Position = new Vector3(L * 0.1f, deckY + 0.86f, 0), MaterialOverride = suit });
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(L * 0.5f, 0.5f, W * 0.83f) }, Position = new Vector3(L * 0.22f, deckY + 1.15f, 0), MaterialOverride = glass });
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.06f, 0.6f, W * 0.66f) }, Position = new Vector3(L * 0.46f + 0.02f, deckY + 1.12f, 0), MaterialOverride = glass });
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(L * 0.74f, 0.08f, W * 0.84f) }, Position = new Vector3(L * 0.1f, deckY + 1.64f, 0), MaterialOverride = accent });
        }
        // riders: as many suited figures behind the driver as are aboard
        for (int q = 1; q < v.Seats && !v.Cabin; q++)
        {
            var rider = new Node3D { Name = $"rider{q}", Visible = false, Position = new Vector3(q >= 2 ? -L * 0.26f : 0, 0, q % 2 == 1 ? -W * 0.36f : 0) };
            rider.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 0.2f, Height = 0.8f }, Position = new Vector3(L * 0.2f, deckY + 0.85f, W * 0.18f), MaterialOverride = suit });
            rider.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.17f, Height = 0.34f }, Position = new Vector3(L * 0.2f, deckY + 1.35f, W * 0.18f), MaterialOverride = accent });
            root.AddChild(rider);
        }
        root.AddChild(driver);
        Node3D? load = null, tank = null;
        if (v.CargoCapKg > 0)
        {
            // a cargo part: a two-wheel tipping trailer on a tow bar behind, its load a heap that grows with the cargo
            float tl = TrailerM, tw = W * 0.92f, tx = -L / 2 - TowGapM - tl / 2, tY = wheelR * 1.5f;
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.9f, 0.08f, 0.1f) }, Position = new Vector3(-L / 2 - 0.35f, deckY - 0.05f, 0), MaterialOverride = dark });
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(tl, 0.1f, tw) }, Position = new Vector3(tx, tY, 0), MaterialOverride = chassis });
            foreach (float side in new[] { -1f, 1f })
            {
                root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(tl, 0.5f, 0.06f) }, Position = new Vector3(tx, tY + 0.3f, side * (tw / 2 - 0.03f)), MaterialOverride = chassis });
                root.AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = wheelR, BottomRadius = wheelR, Height = 0.22f, RadialSegments = 14 },
                    Position = new Vector3(tx, wheelR, side * (tw / 2 + 0.12f)), RotationDegrees = new Vector3(90, 0, 0), MaterialOverride = dark,
                });
            }
            foreach (float end in new[] { -1f, 1f })
                root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.06f, 0.5f, tw) }, Position = new Vector3(tx + end * (tl / 2 - 0.03f), tY + 0.3f, 0), MaterialOverride = accent });
            load = new Node3D { Position = new Vector3(tx, tY + 0.05f, 0) };
            var soil = new StandardMaterial3D { AlbedoColor = new Color(0.46f, 0.34f, 0.27f), Roughness = 1f };
            load.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(tl - 0.2f, 0.45f, tw - 0.2f) }, Position = new Vector3(0, 0.22f, 0), MaterialOverride = soil });
            load.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.9f, Height = 0.35f, RadialSegments = 12 }, Position = new Vector3(0, 0.62f, 0), MaterialOverride = soil });
            load.Visible = false;
            root.AddChild(load);
            // or a white bladder tank for water, or strapped crates for a kit going out to a site
            tank = new Node3D { Position = new Vector3(tx, tY + 0.05f, 0), Visible = false };
            var bladder = new Node3D(); var boxes = new Node3D();
            var white = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.89f, 0.92f), Roughness = 0.5f };
            var blue = new StandardMaterial3D { AlbedoColor = new Color(0.26f, 0.52f, 0.86f), Roughness = 0.5f };
            bladder.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = tw * 0.36f, Height = tl - 0.25f }, Position = new Vector3(0, tw * 0.36f, 0), RotationDegrees = new Vector3(0, 0, 90), MaterialOverride = white });
            foreach (float at in new[] { -0.5f, 0.5f })
                bladder.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = tw * 0.37f, BottomRadius = tw * 0.37f, Height = 0.12f }, Position = new Vector3(at, tw * 0.36f, 0), RotationDegrees = new Vector3(0, 0, 90), MaterialOverride = blue });
            foreach (float at in new[] { -0.72f, 0.28f })
                boxes.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.9f, at < 0 ? 0.75f : 0.6f, tw * 0.75f) }, Position = new Vector3(at, 0.4f, 0), MaterialOverride = white });
            boxes.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.12f, 0.8f, tw * 0.77f) }, Position = new Vector3(-0.72f, 0.4f, 0), MaterialOverride = accent });
            tank.AddChild(bladder); tank.AddChild(boxes);
            root.AddChild(tank);
        }
        BuildingLayer.Weather(root);
        AddChild(root);
        return (root, driver, load, tank);
    }

    // ---------------------------------------------------------------- tracks

    void DrawTracks(ColonySnapshot s)
    {
        if (s.Tracks is not { } tr || tr.Version == _tracksShown) return;
        double wall = Time.GetTicksMsec() / 1000.0;
        if (wall - _tracksAt < 1.0 && _tracksShown >= 0) return;   // a new point every few metres: redrawn once a second at most
        _tracksAt = wall; _tracksShown = tr.Version;
        var p = tr.Points;
        int n = p.Length / 2;
        _tracks.InstanceCount = Math.Max(0, (n - 1) * 2);
        int k = 0;
        for (int i = 0; i + 1 < n; i++)
        {
            double x0 = p[2 * i], y0 = p[2 * i + 1], x1 = p[2 * i + 2], y1 = p[2 * i + 3];
            double dx = x1 - x0, dy = y1 - y0, len = Math.Sqrt(dx * dx + dy * dy);
            bool joined = len > 0.5 && len < 12;   // a jump (another vehicle's points, a new leg): no mark across it
            float h = (float)Math.Atan2(dy, dx);
            double mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
            for (int side = -1; side <= 1; side += 2)
            {
                double ox = -Math.Sin(h) * side * 0.9, oy = Math.Cos(h) * side * 0.9;
                float mid = Ground(mx + ox, my + oy), g0 = Ground(x0 + ox, y0 + oy), g1 = Ground(x1 + ox, y1 + oy);
                float pitch = joined ? Mathf.Atan2(g1 - g0, (float)len) : 0f;   // the mark lies along the slope, or it dives under it
                var basis = new Basis(Vector3.Up, h + Mathf.Pi / 2) * new Basis(Vector3.Right, -pitch) * Basis.FromScale(new Vector3(1, 1, joined ? (float)(len / 4.2) : 0f));
                _tracks.SetInstanceTransform(k++, new Transform3D(basis, new Vector3((float)(mx + ox), Mathf.Max(mid, (g0 + g1) / 2) + 0.05f, (float)-(my + oy))));
            }
        }
    }

    // ---------------------------------------------------------------- the picked vehicle: its leg and reach

    void DrawLeg(VehicleSnap? v)
    {
        var path = v is { Moving: true } ? v.Path : null;
        if (v?.Id == _legFor && ReferenceEquals(path, _legPath) && ReferenceEquals(v?.Route, _legRoute)) return;
        _legFor = v?.Id; _legPath = path; _legRoute = v?.Route;
        _leg.Mesh = path is { Count: > 1 } ? Ribbon(path.X, path.Y, 0.35f, LegColour, dashed: true) : null;
    }

    void DrawRing(VehicleSnap? v, bool drawing)
    {
        if (v == null || v.Moving && !drawing || Math.Min(v.ReachBatteryM, v.ReachDarkM) < 50) { _ring.Visible = false; _ringLabel.Visible = false; _ringShown = null; return; }
        bool batt = v.ReachBatteryM <= v.ReachDarkM;
        double r = Math.Min(v.ReachBatteryM, v.ReachDarkM);
        double cx = v.Docked ? v.HomeX : v.X, cy = v.Docked ? v.HomeY : v.Y;
        _ring.Visible = true; _ringLabel.Visible = true;
        var key = (v.Id, Math.Round(r / 25), batt, Math.Round(cx), Math.Round(cy));
        if (_ringShown != key)
        {
            _ringShown = key;
            int n = Math.Clamp((int)(r * 2 * Math.PI / 10), 48, 720);
            var xs = new double[n + 1]; var ys = new double[n + 1];
            for (int i = 0; i <= n; i++) { double a = 2 * Math.PI * i / n; xs[i] = cx + Math.Cos(a) * r; ys[i] = cy + Math.Sin(a) * r; }
            _ring.Mesh = Ribbon(xs, ys, 1.6f, batt ? BattRing : DarkRing, dashed: true, dash: 14);
        }
        _ringLabel.Text = batt ? $"one charge, out and back · {r / 1000:0.0} km" : $"back before dark · {r / 1000:0.0} km";
        _ringLabel.Modulate = batt ? BattRing : DarkRing;
        _ringLabel.Position = new Vector3((float)cx, Ground(cx, cy + r) + 6, (float)-(cy + r));
    }

    void DrawDraft(VehicleSnap? v, IReadOnlyList<(double X, double Y)>? draft, RouteCostSnap? cost)
    {
        if (!ReferenceEquals(draft, _draftShown))
        {
            _draftShown = draft;
            if (draft is { Count: > 0 } && v != null)
            {
                var xs = new double[draft.Count + 1]; var ys = new double[draft.Count + 1];
                xs[0] = v.X; ys[0] = v.Y;
                for (int i = 0; i < draft.Count; i++) { xs[i + 1] = draft[i].X; ys[i + 1] = draft[i].Y; }
                _draft.Mesh = Ribbon(xs, ys, 0.9f, DraftColour, dashed: false, posts: true);
            }
            else _draft.Mesh = null;
        }
        var path = draft is { Count: > 0 } ? cost?.Path : null;
        if (!ReferenceEquals(path, _planShown))
        {
            _planShown = path;
            bool good = cost is { BeforeDark: true, KeepsReserve: true, Through: true };
            _plan.Mesh = path is { Count: > 1 } ? Ribbon(path.X, path.Y, 0.45f, good ? PlanGood : PlanBad, dashed: true) : null;
        }
    }

    /// <summary>A flat strip along a polyline (sim metres) on the ground, width w; dashed: gaps every dash metres; posts: a small square at each corner.</summary>
    static ArrayMesh Ribbon(double[] xs, double[] ys, float w, Color colour, bool dashed, double dash = 4, bool posts = false)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetColor(colour);
        double run = 0;
        int n = Math.Min(xs.Length, ys.Length);
        for (int i = 0; i + 1 < n; i++)
        {
            double dx = xs[i + 1] - xs[i], dy = ys[i + 1] - ys[i], len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6) continue;
            double from = run; run += len;
            if (dashed && ((int)(from / dash)) % 2 == 1) continue;
            double nx = -dy / len * w / 2, ny = dx / len * w / 2;
            Vector3 P(double x, double y) => new((float)x, Ground(x, y) + 0.12f, (float)-y);
            var a = P(xs[i] + nx, ys[i] + ny); var b = P(xs[i] - nx, ys[i] - ny);
            var c = P(xs[i + 1] + nx, ys[i + 1] + ny); var d = P(xs[i + 1] - nx, ys[i + 1] - ny);
            st.AddVertex(a); st.AddVertex(c); st.AddVertex(b);
            st.AddVertex(b); st.AddVertex(c); st.AddVertex(d);
        }
        if (posts)
            for (int i = 1; i < n; i++)
            {
                float y0 = Ground(xs[i], ys[i]) + 0.15f, r = w * 1.6f;
                var c0 = new Vector3((float)xs[i], y0, (float)-ys[i]);
                st.AddVertex(c0 + new Vector3(-r, 0, -r)); st.AddVertex(c0 + new Vector3(r, 0, -r)); st.AddVertex(c0 + new Vector3(-r, 0, r));
                st.AddVertex(c0 + new Vector3(-r, 0, r)); st.AddVertex(c0 + new Vector3(r, 0, -r)); st.AddVertex(c0 + new Vector3(r, 0, r));
            }
        var mesh = st.Commit();
        if (mesh.GetSurfaceCount() > 0)
            mesh.SurfaceSetMaterial(0, new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled, NoDepthTest = false,
            });
        return mesh;
    }
}
