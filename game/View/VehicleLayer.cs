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
    readonly Dictionary<string, (Node3D Body, Node3D Driver, Node3D? Load, Node3D? Tank, Node3D? Trailer, Models.Models.RoverModel Model)> _bodies = new(StringComparer.Ordinal);
    readonly MultiMesh _tracks = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new PlaneMesh { Size = new Vector2(0.38f, 4.2f) }, InstanceCount = 0 };
    readonly MeshInstance3D _leg = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _ring = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _draft = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _plan = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _bandLine = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    // the headlights' light on the ground at night, a quad a moving vehicle (art/shaders/pool.gdshader)
    readonly MultiMesh _beams = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new PlaneMesh { Size = new Vector2(9f, 17f), SubdivideDepth = 7, CenterOffset = new Vector3(0, 0, -8.5f) } };
    readonly WorldTag _ringLabel = new() { Priority = 2 };
    int _tracksShown = -1;
    double _tracksAt;
    string? _legFor; object? _legShown;
    (string Id, DrivePath Path, bool Taken)? _sent;   // a route just sent: its way shows till the vehicle drives it
    (string Id, double R, bool Batt, double X, double Y)? _ringShown;
    object? _draftShown, _planShown, _bandShown, _groundShown;
    bool _bandStale;

    static readonly Color LegColour = new(1f, 1f, 1f, 0.55f), BattRing = new(0.45f, 0.85f, 1f, 0.8f), DarkRing = new(1f, 0.72f, 0.25f, 0.85f);
    static readonly Color DraftColour = new(1f, 0.85f, 0.3f, 0.95f), PlanGood = new(0.55f, 1f, 0.6f, 0.8f), PlanBad = new(1f, 0.35f, 0.3f, 0.85f);
    static readonly Color BandColour = new(1f, 0.85f, 0.3f, 0.6f), Shut = new(0.95f, 0.01f, 0.015f, 1f);

    public override void _Ready()
    {
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = _tracks, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/track.gdshader") },
        });
        AddChild(new MultiMeshInstance3D { Multimesh = _beams, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/pool.gdshader") } });
        AddChild(_leg); AddChild(_ring); AddChild(_draft); AddChild(_plan); AddChild(_bandLine); AddChild(_ringLabel);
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

    /// <param name="dt">View seconds since the last frame: 0 while the game is paused.</param>
    /// <param name="band">The line to the mouse while a route is drawn (x0, y0, x1, y1), a new array when it has moved; open: where the vehicle can drive.</param>
    public void Draw(ColonySnapshot s, double t, double dt, string? picked, IReadOnlyList<(double X, double Y)>? draft, RouteCostSnap? cost, double[]? band = null, Func<double, double, bool>? open = null)
    {
        Kicks.Clear();
        foreach (var part in _gear.Keys.ToArray()) _gear[part] = (_gear[part].Mesh, 0);
        foreach (var v in s.Vehicles)
        {
            if (!_bodies.TryGetValue(v.Id, out var b)) { b = Build(v); AddChild(b.Body); _bodies[v.Id] = b; }
            var ride = RideOf(v, b.Model, t, (float)dt, s.Roads);
            b.Body.Transform = ride.Body;
            if (b.Trailer != null) b.Trailer.Transform = ride.Body.AffineInverse() * ride.Trailer;
            DrawGear(b.Model, ride);
            b.Driver.Visible = v.Aboard && !s.Sites.Any(x => x.State == SiteState.Working && x.VehicleId == v.Id);
            for (int q = 1; q < v.Seats && !v.Cabin; q++) if (b.Body.GetNodeOrNull<Node3D>($"rider{q}") is { } r) { r.Visible = b.Driver.Visible && q <= v.Riders.Length; PoseRider(r, q); }
            PoseRider(b.Driver, 0);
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
            var at = _rides[v.Id].Ground;
            var fwd = at.Basis.X.Normalized();
            var from = at.Origin + fwd * (float)(v.LengthM / 2); from.Y = Ground(from.X, -from.Z);
            var to = from + fwd * 16; to.Y = Ground(to.X, -to.Z);
            var back = (from - to).Normalized(); var side = Vector3.Up.Cross(back).Normalized();
            _beams.SetInstanceTransform(beams, new Transform3D(new Basis(side, back.Cross(side), back), from + new Vector3(0, 0.12f, 0)));
            _beams.SetInstanceColor(beams++, Models.ViewStyle.LampPool with { A = 1.6f });
        }
        _beams.VisibleInstanceCount = beams;
        foreach (var g in _gear.Values) g.Mesh.VisibleInstanceCount = g.Used;
        DrawTracks(s);
        var sel = picked != null ? s.Vehicles.FirstOrDefault(v => v.Id == picked) : null;
        DrawLeg(sel);
        DrawRing(sel, draft != null);
        DrawDraft(sel, draft, cost, open);
        DrawBand(band, open);
    }

    // ---------------------------------------------------------------- the model

    /// <summary>A rover on its own, for its card picture.</summary>
    public Node3D Portrait(VehicleDef def)
    {
        var v = new VehicleSnap(def.Id, def.Id, def.Name, 0, 0, 0, "", 0, 0)
        {
            HasSeat = def.Seat != null, Seats = def.Seats, Blade = def.Blade != null, Cabin = def.HasCabin, Radar = def.Sensor("ground_radar")?.Get("strip_m", 0) ?? 0,
            LengthM = def.FootprintD, WidthM = def.FootprintW, CargoCapKg = def.Cargo?.Get("capacity_kg", 0) ?? 0,
        };
        var (root, _, _, _, _, model) = Build(v);
        var still = new Ride { Ground = Transform3D.Identity, Body = Transform3D.Identity, Trailer = new Transform3D(Basis.Identity, model.Eye with { Y = 0 }), Wheels = new float[model.Wheels.Count] };
        foreach (var (part, at) in Gear(model, still)) root.AddChild(new MeshInstance3D { Mesh = Models.Models.RoverGear(part, model.WheelR), Transform = at, MaterialOverride = BuildingLayer.RoverMaterial() });
        return root;
    }

    static Models.Models.RoverForm FormOf(VehicleSnap v) => new((float)Math.Max(1.5, v.LengthM), (float)Math.Max(1.2, v.WidthM), v.HasSeat ? Math.Max(1, v.Seats) : 0, v.Cabin, v.Blade, v.Radar > 0, v.CargoCapKg > 0, TowGapM, TrailerM);

    static StandardMaterial3D? s_lamps;

    /// <summary>What whoever sits in seat q does at this moment: the first one drives (Acting's clock stands still with the game).</summary>
    static Color Rides(int q) => CrewLayer.InClip(q == 0 ? Motions.Book.Drive : Motions.Book.Sit, Acting.Clock + q * 0.7f, 0.13f + 0.21f * q);
    static void PoseRider(Node3D who, int q) { if (who.Visible && who.GetChildCount() > 0 && who.GetChild(0) is MultiMeshInstance3D m) m.Multimesh.SetInstanceCustomData(0, Rides(q)); }

    /// <summary>A rover's nodes: its body and lamps (Models.Rover), whoever sits in it, and what lies in its trailer. The wheels are drawn apart.</summary>
    static (Node3D, Node3D, Node3D?, Node3D?, Node3D?, Models.Models.RoverModel) Build(VehicleSnap v)
    {
        var model = Models.Models.Rover(FormOf(v));
        var root = new Node3D { Name = v.Id };
        root.AddChild(new MeshInstance3D { Mesh = model.Body, MaterialOverride = BuildingLayer.RoverMaterial() });
        s_lamps ??= new StandardMaterial3D { AlbedoColor = new Color(1f, 0.95f, 0.85f), EmissionEnabled = true, Emission = new Color(1f, 0.92f, 0.76f), EmissionEnergyMultiplier = 2.2f };
        root.AddChild(new MeshInstance3D { Mesh = model.Lamps, MaterialOverride = s_lamps, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // the people aboard, in their suits, each in a seat: the driver first
        var driver = new Node3D { Visible = false };
        for (int q = 0; q < model.Seats.Count; q++)
        {
            var who = q == 0 ? driver : new Node3D { Name = $"rider{q}", Visible = false };
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = Models.Models.CrewFigure(suit: true, detail: true), InstanceCount = 1 };
            mm.SetInstanceTransform(0, new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), model.Seats[q]));
            mm.SetInstanceColor(0, Models.ViewStyle.SuitBand[(v.Id.Length + q * 3) % Models.ViewStyle.SuitBand.Length]);
            mm.SetInstanceCustomData(0, Rides(q));
            who.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = CrewLayer.Figure(suit: true, detail: true) });
            root.AddChild(who);
        }
        if (model.Seats.Count == 0) root.AddChild(driver);
        Node3D? load = null, tank = null, trailer = null;
        if (model.Trailer != null)
        {
            trailer = new Node3D { Position = model.Eye with { Y = 0 } };
            trailer.AddChild(new MeshInstance3D { Mesh = model.Trailer, MaterialOverride = BuildingLayer.RoverMaterial() });
            root.AddChild(trailer);
        }
        if (v.CargoCapKg > 0 && trailer != null)
        {
            float tl = model.LoadM.X, tw = model.LoadM.Y;
            var soil = new Color(0.46f, 0.30f, 0.20f, Models.HullLook.Soil);
            // a heap that grows with the cargo, uneven, with clods in it
            var heap = new List<(Mesh, Transform3D, Color)> { (new BoxMesh { Size = new Vector3(tl, 0.40f, tw) }, new Transform3D(Basis.Identity, new Vector3(0, 0.20f, 0)), soil) };
            void Cone(float x, float z, float r, float h) => heap.Add((new CylinderMesh { TopRadius = r * 0.12f, BottomRadius = r, Height = h, RadialSegments = 11, Rings = 1 }, new Transform3D(new Basis(Vector3.Up, x * 5), new Vector3(x, 0.38f + h / 2, z)), soil));
            Cone(-tl * 0.18f, 0.05f, tw * 0.52f, 0.42f); Cone(tl * 0.22f, -0.10f, tw * 0.46f, 0.32f); Cone(tl * 0.02f, tw * 0.18f, tw * 0.34f, 0.26f);
            for (int k = 0; k < 14; k++)
            {
                float x = Mathf.Sin(k * 2.4f) * tl * 0.40f, z = Mathf.Cos(k * 3.7f) * tw * 0.38f, d = 0.07f + 0.05f * (k % 3);
                heap.Add((new BoxMesh { Size = new Vector3(d, d * 0.8f, d * 1.1f) }, new Transform3D(Basis.FromEuler(new Vector3(k, k * 2, k * 3)), new Vector3(x, 0.43f, z)), soil));
            }
            load = new Node3D { Position = model.Load, Visible = false };
            load.AddChild(new MeshInstance3D { Mesh = Models.MeshMerge.Build(heap), MaterialOverride = BuildingLayer.RoverMaterial() });
            trailer.AddChild(load);
            // or a bladder for water in its straps, or crates for a kit going out to a site
            tank = new Node3D { Position = model.Load, Visible = false };
            var bladder = new List<(Mesh, Transform3D, Color)>();
            float br = Math.Min(tw * 0.44f, 0.75f);
            var along = new Basis(Vector3.Back, Mathf.Pi / 2);
            var white = new Color(0.80f, 0.83f, 0.85f, Models.HullLook.Matte); var strap = new Color(0.16f, 0.36f, 0.62f, Models.HullLook.Matte);
            bladder.Add((new CapsuleMesh { Radius = br, Height = tl - 0.06f, RadialSegments = 24, Rings = 6 }, new Transform3D(along, new Vector3(0, br * 0.92f, 0)), white));
            foreach (float at in new[] { -0.62f, 0f, 0.62f })
                bladder.Add((new CylinderMesh { TopRadius = br + 0.015f, BottomRadius = br + 0.015f, Height = 0.09f, RadialSegments = 24, Rings = 1 }, new Transform3D(along, new Vector3(at, br * 0.92f, 0)), strap));
            bladder.Add((new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.12f, Height = 0.12f, RadialSegments = 12, Rings = 1 }, new Transform3D(Basis.Identity, new Vector3(0.3f, br * 1.94f, 0)), strap));
            tank.AddChild(new MeshInstance3D { Mesh = Models.MeshMerge.Build(bladder), MaterialOverride = BuildingLayer.RoverMaterial() });
            var boxes = new Node3D();
            foreach (var (x, z, y, yaw) in new[] { (-0.72f, -0.5f, 0f, 2f), (-0.72f, 0.5f, 0f, -3f), (0.26f, -0.48f, 0f, -2f), (0.28f, 0.5f, 0f, 4f), (-0.68f, -0.46f, 0.76f, 6f) })
                boxes.AddChild(new MeshInstance3D { Mesh = Models.Models.Crate(), Position = new Vector3(x, y, z * tw / 2.1f), RotationDegrees = new Vector3(0, yaw, 0), MaterialOverride = BuildingLayer.RoverMaterial() });
            tank.AddChild(boxes);
            trailer.AddChild(tank);
        }
        return (root, driver, load, tank, trailer, model);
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

    /// <summary>A route was sent to vehicle id: its planned way, shown while it waits for its driver.</summary>
    public void Sent(string id, DrivePath? path) => _sent = path != null ? (id, path, false) : null;

    /// <summary>The way the picked vehicle drives, or the one it was sent on and waits to drive. A new mesh only when it is another way.</summary>
    void DrawLeg(VehicleSnap? v)
    {
        var path = v is { Moving: true } ? v.Path : null;
        if (_sent is { } sent && v?.Id == sent.Id)
        {
            bool waits = v.Trip == VehicleTrip.Survey && path == null;
            if (waits) _sent = sent with { Taken = true };
            else if (path != null || sent.Taken) _sent = null;
            if (_sent != null) path = sent.Path;
        }
        if (v?.Id == _legFor && ReferenceEquals(path, _legShown)) return;
        _legFor = v?.Id; _legShown = path;
        _leg.Mesh = path is { Count: > 1 } ? Ribbon(path.X, path.Y, 0.5f, LegColour, dashed: true) : null;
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

    void DrawDraft(VehicleSnap? v, IReadOnlyList<(double X, double Y)>? draft, RouteCostSnap? cost, Func<double, double, bool>? open)
    {
        if (!ReferenceEquals(draft, _draftShown) || !ReferenceEquals(open, _groundShown))
        {
            if (!ReferenceEquals(open, _groundShown)) _bandStale = true;
            _draftShown = draft; _groundShown = open;
            if (draft is { Count: > 0 } && v != null)
            {
                var xs = new double[draft.Count + 1]; var ys = new double[draft.Count + 1];
                xs[0] = v.X; ys[0] = v.Y;
                for (int i = 0; i < draft.Count; i++) { xs[i + 1] = draft[i].X; ys[i + 1] = draft[i].Y; }
                _draft.Mesh = Ribbon(xs, ys, 0.9f, DraftColour, dashed: false, posts: true, open: open);
            }
            else _draft.Mesh = null;
        }
        var path = draft is { Count: > 0 } ? cost?.Path : null;
        if (!ReferenceEquals(path, _planShown))
        {
            _planShown = path;
            bool good = cost is { BeforeDark: true, KeepsReserve: true, Through: true };
            _plan.Mesh = path is { Count: > 1 } ? Ribbon(path.X, path.Y, 0.6f, good ? PlanGood : PlanBad, dashed: true, lift: 0.2f) : null;
        }
    }

    /// <summary>The line to the mouse, red over ground the vehicle has to go round.</summary>
    void DrawBand(double[]? band, Func<double, double, bool>? open)
    {
        if (ReferenceEquals(band, _bandShown) && !_bandStale) return;
        _bandShown = band; _bandStale = false;
        _bandLine.Mesh = band != null ? Ribbon(new[] { band[0], band[2] }, new[] { band[1], band[3] }, 0.9f, BandColour, dashed: true, dash: 6, open: open) : null;
    }

    const double RibbonStepM = 4;   // half a cell of the driving grid: the land's shape and the red both show
    const double ShutWide = 1.8;    // the red stands out from the line it is part of
    const int RibbonMost = 4000;    // pieces of one line at most: a long one is drawn in longer pieces
    static ShaderMaterial? s_ribbon;

    /// <summary>A flat strip along a polyline (sim metres) laid on the ground, width w; dashed: gaps every dash metres; posts: a small square at
    /// each corner; open: red where this says the ground is shut.</summary>
    static ArrayMesh Ribbon(double[] xs, double[] ys, float w, Color colour, bool dashed, double dash = 4, bool posts = false, Func<double, double, bool>? open = null, float lift = 0.12f)
    {
        int n = Math.Min(xs.Length, ys.Length);
        double all = 0;
        for (int i = 0; i + 1 < n; i++) all += Math.Sqrt((xs[i + 1] - xs[i]) * (xs[i + 1] - xs[i]) + (ys[i + 1] - ys[i]) * (ys[i + 1] - ys[i]));
        double piece = Math.Max(RibbonStepM, all / RibbonMost);
        var at = new List<Vector3>(); var side = new List<Vector2>(); var ink = new List<Color>();
        // a corner: its middle point and its step sideways (the shader widens that step far away)
        void Corner(double x, double y, double sx, double sy, Color k) { at.Add(new((float)(x + sx), Ground(x + sx, y + sy) + lift, (float)-(y + sy))); side.Add(new((float)sx, (float)-sy)); ink.Add(k); }
        double run = 0;
        for (int i = 0; i + 1 < n; i++)
        {
            double dx = xs[i + 1] - xs[i], dy = ys[i + 1] - ys[i], len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6) continue;
            double ux = -dy / len * w / 2, uy = dx / len * w / 2;
            int cuts = Math.Max(1, (int)Math.Ceiling(len / piece));
            for (int c = 0; c < cuts; c++)
            {
                double f0 = c / (double)cuts, f1 = (c + 1) / (double)cuts, from = run + len * f0;
                bool shut = open != null && !open(xs[i] + dx * (f0 + f1) / 2, ys[i] + dy * (f0 + f1) / 2);
                if (dashed && !shut && (int)(from / dash) % 2 == 1) continue;
                double x0 = xs[i] + dx * f0, y0 = ys[i] + dy * f0, x1 = xs[i] + dx * f1, y1 = ys[i] + dy * f1;
                var k = shut ? Shut : colour;
                double nx = shut ? ux * ShutWide : ux, ny = shut ? uy * ShutWide : uy;
                Corner(x0, y0, nx, ny, k); Corner(x1, y1, nx, ny, k); Corner(x0, y0, -nx, -ny, k);
                Corner(x0, y0, -nx, -ny, k); Corner(x1, y1, nx, ny, k); Corner(x1, y1, -nx, -ny, k);
            }
            run += len;
        }
        if (posts)
            for (int i = 1; i < n; i++)
            {
                double r = w * 1.6;
                var k = open != null && !open(xs[i], ys[i]) ? Shut : colour;
                Corner(xs[i], ys[i], -r, r, k); Corner(xs[i], ys[i], r, r, k); Corner(xs[i], ys[i], -r, -r, k);
                Corner(xs[i], ys[i], -r, -r, k); Corner(xs[i], ys[i], r, r, k); Corner(xs[i], ys[i], r, -r, k);
            }
        var mesh = new ArrayMesh();
        if (at.Count == 0) return mesh;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at.ToArray(); arrays[(int)Mesh.ArrayType.Color] = ink.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = side.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, s_ribbon ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/groundline.gdshader") });
        return mesh;
    }
}
