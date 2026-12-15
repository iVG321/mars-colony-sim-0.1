namespace MarsColony.Game.View;

/// One placeholder model (V1 Spec 1): a root node at the footprint's centre on the ground, and its materials split into
/// the <b>body</b> (the parts that tint with state) and the trim (legs, windows, posts), which keep their colours.
public sealed class Model
{
    private readonly List<(StandardMaterial3D Material, Color Base)> _body = new(), _trim = new();
    private readonly List<MeshInstance3D> _meshes = new();
    private readonly List<StandardMaterial3D> _vertexColoured = new();
    private readonly List<StandardMaterial3D> _windows = new();   // lit windows (look pass): they glow warm after dusk
    private readonly List<HullPart> _hull = new();   // world graphics 3: the parts on the shared hull material, their state in per-instance values
    private readonly Dictionary<StandardMaterial3D, (Color Colour, float Energy)> _ownGlow = new();   // a part's own faint glow (job 5), kept through Show
    private float _windowGlow = -1f;   // not set yet: the first Glow always applies
    private readonly List<Node3D> _roof = new();
    private readonly List<Node3D> _floor = new();   // the floor plate, the furniture and the cabin light: shown only with the roof off
    private float _alpha = 1f;
    private bool _cutaway;

    public Node3D Root { get; } = new();

    internal void Add(Mesh mesh, Color colour, Vector3 position, Vector3 rotationDeg = default, bool body = false, bool roof = false, bool window = false,
        (Color Colour, float Energy)? ownGlow = null, bool panel = true, float surface = -1f)
    {
        if (ViewStyle.WorldTextures && !window)
        {
            // world graphics 3: every part but the windows wears the shared hull material; panel: false is a matte part (regolith), surface marks glass
            var hullMesh = new MeshInstance3D { Mesh = mesh, Position = position, RotationDegrees = rotationDeg };
            var part = new HullPart(hullMesh, colour, body, ownGlow);
            part.Set(colour, ownGlow?.Colour ?? default, ownGlow?.Energy ?? 0f, _alpha);
            if (!panel) part.Surface(HullLook.Matte, seams: false);
            else if (surface >= 0) part.Surface(surface, seams: surface == HullLook.Metal);
            _hull.Add(part);
            _meshes.Add(hullMesh);
            if (roof) _roof.Add(hullMesh);
            Root.AddChild(hullMesh);
            return;
        }
        var material = new StandardMaterial3D { AlbedoColor = colour, Roughness = 0.85f };
        (body ? _body : _trim).Add((material, colour));
        if (ownGlow is var (glowColour, glowEnergy))
        {
            material.EmissionEnabled = true;
            material.Emission = glowColour;
            material.EmissionEnergyMultiplier = glowEnergy;
            _ownGlow[material] = (glowColour, glowEnergy);
        }
        if (window)
        {
            material.EmissionEnabled = true;
            material.Emission = ViewStyle.WindowGlow;
            material.EmissionEnergyMultiplier = 0f;
            _windows.Add(material);
        }
        var instance = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = position, RotationDegrees = rotationDeg };
        _meshes.Add(instance);
        if (roof) _roof.Add(instance);
        Root.AddChild(instance);
    }

    internal void AddRoof(Node3D node)
    {
        Root.AddChild(node);
        _roof.Add(node);
    }

    internal void AddCutShell(Mesh mesh, Color colour, Vector3 position)
    {
        var instance = new MeshInstance3D { Mesh = mesh, Position = position, Visible = _cutaway };
        var part = new HullPart(instance, colour, body: true);
        part.Set(colour, default, 0f, _alpha);
        _hull.Add(part);
        _meshes.Add(instance);
        _floor.Add(instance);
        Root.AddChild(instance);
    }

    internal void AddFloorNode(Node3D node)
    {
        node.Visible = _cutaway;
        Root.AddChild(node);
        _floor.Add(node);
    }

    internal void AddFloor(Mesh mesh, Color colour, Vector3 position)
    {
        var material = new StandardMaterial3D { AlbedoColor = colour, Roughness = 0.95f };
        _trim.Add((material, colour));
        var instance = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = position, Visible = false };
        _meshes.Add(instance);
        _floor.Add(instance);
        Root.AddChild(instance);
    }

    public void Cutaway(bool on)
    {
        if (on == _cutaway || _roof.Count == 0) return;
        _cutaway = on;
        foreach (var m in _roof) m.Visible = !on;
        foreach (var m in _floor) m.Visible = on;
    }

    public bool IsCutaway => _cutaway;

    private OmniLight3D? _cabin;

    public bool HasInterior => _roof.Count > 0 && _floor.Count > 0;

    // life inside (free build 2): the places colonists take, in the model's own frame.
    private readonly List<Transform3D> _bunks = new(), _chairs = new(), _stations = new();
    private Vector3 _floorCentre;
    private float _floorRingM = 1f;

    public float FloorY { get; private set; }

    internal void Interior(float floorY, Vector3 floorCentre, float ringM, bool cabinLight = true)
    {
        FloorY = floorY;
        _floorCentre = new Vector3(floorCentre.X, floorY, floorCentre.Z);
        _floorRingM = ringM;
        if (!cabinLight) return;   // an open-topped room (the kit models' cutaways) has no roof to take off, so no cabin light to show with it
        // the cabin light: warm, over the middle of the room, no shadows; it makes a cut-away room read at night
        var light = new OmniLight3D
        {
            LightColor = ViewStyle.CabinLight, LightEnergy = ViewStyle.CabinLightEnergy, OmniRange = ViewStyle.CabinLightRangeM, OmniAttenuation = ViewStyle.CabinLightAttenuation,
            ShadowEnabled = false, Position = new Vector3(0, floorY + 2.4f, 0), Visible = _cutaway,
        };
        _cabin = light;
        _floor.Add(light);
        Root.AddChild(light);
    }

    internal void AddBunk(Vector3 mattress, float yawDeg) => _bunks.Add(Facing(mattress, yawDeg));
    internal void AddChair(Vector3 seat, float yawDeg) => _chairs.Add(Facing(seat, yawDeg));
    internal void AddStation(Vector3 floor, float yawDeg) => _stations.Add(Facing(floor, yawDeg));

    private static Transform3D Facing(Vector3 at, float yawDeg) => new(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), at);

    public Transform3D Place(MarsColony.Core.Simulation.IndoorSpot spot, int index, bool lying = false)
    {
        var list = spot switch
        {
            MarsColony.Core.Simulation.IndoorSpot.Bunk => _bunks,
            MarsColony.Core.Simulation.IndoorSpot.Chair => _chairs,
            MarsColony.Core.Simulation.IndoorSpot.Station => _stations,
            _ => null,
        };
        if (list != null && index >= 0 && index < list.Count) return list[index];
        if (spot == MarsColony.Core.Simulation.IndoorSpot.Huddle)
        {
            // a chat huddle: three to a small circle, facing its middle; the circles sit off the floor's middle, away from the floor spots' first ring
            int circle = index / 3, member = index % 3;
            float ca = 2.2f + circle * 1.7f, cr = _floorRingM * 0.55f;
            var mid = _floorCentre + new Vector3(Mathf.Sin(ca) * cr, 0, Mathf.Cos(ca) * cr);
            float ma = member * Mathf.Tau / 3f + circle;
            const float HuddleM = 0.45f;
            var at = mid + new Vector3(Mathf.Sin(ma) * HuddleM, 0, Mathf.Cos(ma) * HuddleM);
            return Facing(at, Mathf.RadToDeg(ma) + 180f);
        }
        if (spot == MarsColony.Core.Simulation.IndoorSpot.Window)
        {
            // at a window: out by the wall, facing out
            float wa = 0.9f + index * 1.1f, wr = _floorRingM * 1.8f;
            return Facing(_floorCentre + new Vector3(Mathf.Sin(wa) * wr, 0, Mathf.Cos(wa) * wr), Mathf.RadToDeg(wa));
        }
        if (spot == MarsColony.Core.Simulation.IndoorSpot.Bunk || lying && spot == MarsColony.Core.Simulation.IndoorSpot.Floor)
        {
            // a sleeper with no bunk (a crowded base: the sim puts them on the floor, or a seat has no bunk drawn): a bedroll on the free floor, side by side in rows across the room, not a ring of
            // bodies radiating from the middle (asset pass 2: H1's "stretched pink colonists" were overflow sleepers lying in a star)
            int k = Math.Max(0, index - (list?.Count ?? 0)), row = k % 6, col = k / 6;
            float x = (col % 2 == 0 ? 1 : -1) * ((col + 1) / 2) * 1.5f;
            return Facing(_floorCentre + new Vector3(x, 0, (row - 2.5f) * 0.55f), 90f);
        }
        if (list != null) index += 7;   // a seat with no furniture stands clear of the floor spots' first ring
        float angle = 0.35f + index * Mathf.Tau / 5f;
        float r = _floorRingM * (1 + index / 5 * 0.6f);
        return Facing(_floorCentre + new Vector3(Mathf.Sin(angle) * r, 0, Mathf.Cos(angle) * r), Mathf.RadToDeg(angle));
    }

    internal void AddFurniture(IReadOnlyList<(Mesh Mesh, Transform3D At, Color Colour)> parts)
    {
        var material = new StandardMaterial3D { AlbedoColor = Colors.White, Roughness = 0.9f, VertexColorUseAsAlbedo = true };
        _trim.Add((material, Colors.White));
        _vertexColoured.Add(material);
        var instance = new MeshInstance3D { Mesh = MeshMerge.Build(parts), MaterialOverride = material, Visible = _cutaway };
        _meshes.Add(instance);
        _floor.Add(instance);
        Root.AddChild(instance);
    }

    // the kit models' meshes (Models.Kit.cs): they own no material.
    private readonly List<(MeshInstance3D Mesh, bool Body, bool Window, bool Lamp, HullPart? Hull)> _kit = new();
    private Color _kitAccent, _kitBody = Colors.White, _kitTrim = Colors.White, _kitEmission;
    private float _kitEnergy;
    private Color? _kitGhost;

    internal void AddKitMesh(Mesh mesh, Color accent, bool body, bool roof = false, bool floor = false, bool window = false, bool lamp = false)
    {
        _kitAccent = accent;
        var instance = new MeshInstance3D { Mesh = mesh, Visible = !floor };   // the floor layer shows only with the roof off (see Cutaway)
        // world graphics 3: the walls, the roof and their accents wear the shared hull material; the floor and furniture and the windows keep theirs
        _kit.Add((instance, body, window, lamp, ViewStyle.WorldTextures && !floor && !window && !lamp ? new HullPart(instance, Colors.White, body) : null));
        if (roof) _roof.Add(instance);
        if (floor) _floor.Add(instance);
        _meshes.Add(instance);
        Root.AddChild(instance);
        KitResolve();
    }

    public MeshInstance3D? KitBodyNode => _kit.Count > 0 ? _kit[0].Mesh : null;

    internal MeshInstance3D KitNode(int i) => _kit[i].Mesh;

    private void KitResolve()
    {
        foreach (var (mesh, body, window, lamp, hull) in _kit)
        {
            if (hull != null)
            {
                if (_kitGhost is { } hullGhost) hull.Ghost(KitMaterials.Ghost(hullGhost));
                else hull.Set(body ? _kitBody : _kitTrim, body ? _kitEmission : default, body ? _kitEnergy : 0f, _alpha);
                continue;
            }
            var material = _kitGhost is { } ghost ? KitMaterials.Ghost(ghost)
                : lamp ? KitMaterials.Lamp()   // beacons and floodlights (the colony base): lit by day and night, whatever the state
                : window ? KitMaterials.Window(_lights >= 0 ? _lights : _kitBody.V > 0.9f ? 2 : 0)   // night lighting pass: lit, a night light when idle, dark without power
                : KitMaterials.Get(_kitAccent, body ? _kitBody : _kitTrim, body ? _kitEmission : default, body ? _kitEnergy : 0f, _alpha);
            if (mesh.MaterialOverride != material) mesh.MaterialOverride = material;
        }
    }


    public void Show(Func<Color, Color> body, Func<Color, Color>? all = null, Color? emission = null, float emissionEnergy = 0)
    {
        all ??= c => c;
        foreach (var (m, c) in _body)
        {
            m.AlbedoColor = WithAlpha(all(body(c)));
            if (emission is { } e) { m.EmissionEnabled = true; m.Emission = e; m.EmissionEnergyMultiplier = emissionEnergy; }
            else if (_ownGlow.TryGetValue(m, out var own)) { m.EmissionEnabled = true; m.Emission = own.Colour; m.EmissionEnergyMultiplier = own.Energy; }
            else m.EmissionEnabled = false;
        }
        foreach (var (m, c) in _trim) m.AlbedoColor = WithAlpha(all(c));
        foreach (var h in _hull)
        {
            var (glow, energy) = h.Body && emission is { } he ? (he, emissionEnergy) : h.OwnGlow ?? (default, 0f);
            h.Set(h.Body ? all(body(h.Base)) : all(h.Base), glow, energy, _alpha);
        }
        if (_kit.Count > 0)
        {
            // the kit models: the state's colour is what it makes of white (the vertex colours multiply it), and it picks a shared material
            _kitBody = all(body(Colors.White));
            _kitTrim = all(Colors.White);
            (_kitEmission, _kitEnergy) = emission is { } ke ? (ke, emissionEnergy) : (default, 0f);
            KitResolve();
        }
    }

    public void Glow(float night)
    {
        if (Mathf.Abs(night - _windowGlow) < 0.01f) return;
        _windowGlow = night;
        ApplyLights();
    }

    private int _lights = -1;   // night lighting pass: 0 dark, 1 dim (idle), 2 lit; -1 not set (the structures: always lit)

    public void Lights(int level)
    {
        if (level == _lights) return;
        _lights = level;
        ApplyLights();
        if (_kit.Count > 0) KitResolve();
    }

    private static float LightShare(int level) => level switch { 0 => 0f, 1 => ViewStyle.IdleLightShare, _ => 1f };

    private void ApplyLights()
    {
        float night = Mathf.Max(_windowGlow, 0f), share = LightShare(_lights);
        foreach (var m in _windows) m.EmissionEnergyMultiplier = ViewStyle.WindowGlowEnergy * night * share;
        if (_lamp != null)
        {
            _lamp.Visible = night * share > 0.02f;
            _lamp.LightEnergy = ViewStyle.PorchLightEnergy * night * share;
        }
        if (_cabin != null) _cabin.LightEnergy = ViewStyle.CabinLightEnergy * (_lights == 0 ? ViewStyle.CabinDarkShare : share);
    }

    private OmniLight3D? _lamp;

    internal void AddLamp(Vector3 at, float rangeM)
    {
        _lamp = new OmniLight3D
        {
            LightColor = ViewStyle.PorchLight, LightEnergy = 0f, OmniRange = rangeM, OmniAttenuation = 1.2f,
            ShadowEnabled = false, Position = at, Visible = false,
        };
        Root.AddChild(_lamp);
    }

    public void Pulse(float energy)
    {
        foreach (var (m, _) in _body) m.EmissionEnergyMultiplier = energy;
        foreach (var h in _hull) if (h.Body) h.Pulse(energy);
        if (_kit.Count > 0 && _kitEnergy != energy) { _kitEnergy = energy; KitResolve(); }
    }

    public void Fade(float alpha)
    {
        if (alpha == _alpha) return;
        _alpha = alpha;
        foreach (var (m, _) in _body.Concat(_trim))
        {
            m.Transparency = alpha < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled;
            m.AlbedoColor = WithAlpha(m.AlbedoColor);
        }
        foreach (var h in _hull) h.Fade(alpha);
        foreach (var mesh in _meshes)
            mesh.CastShadow = alpha < 1 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
        if (_kit.Count > 0) KitResolve();
    }

    public void Ghost(Color colour)
    {
        foreach (var (m, _) in _body.Concat(_trim))
        {
            m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            m.NoDepthTest = true;
            m.AlbedoColor = colour;
            m.AlbedoTexture = null;   // the ghost is one flat colour, no hull panels
        }
        foreach (var m in _vertexColoured) m.VertexColorUseAsAlbedo = false; // the ghost is one flat colour
        foreach (var h in _hull) h.Ghost(KitMaterials.Ghost(colour));
        foreach (var mesh in _meshes) mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        if (_kit.Count > 0) { _kitGhost = colour; KitResolve(); }
    }

    private Color WithAlpha(Color c) => c with { A = _alpha };
}

/// The kit models' shared materials (review 2026-11-16: no material per building).
internal static class KitMaterials
{
    private readonly record struct Key(Color Accent, Color Tint, Color Emission, float Energy, float Alpha);

    private static readonly Dictionary<Key, StandardMaterial3D> Shared = new();
    private static readonly Dictionary<Color, StandardMaterial3D> Ghosts = new();

    private static float Q(float v, float step) => Mathf.Round(v / step) * step;
    private static Color Q(Color c) => new(Q(c.R, 1f / 64), Q(c.G, 1f / 64), Q(c.B, 1f / 64));

    public static StandardMaterial3D Get(Color accent, Color tint, Color emission, float energy, float alpha)
    {
        energy = Q(energy, 0.05f);
        var key = new Key(accent, Q(tint), energy > 0 ? Q(emission) : default, energy, Q(alpha, 0.05f));
        if (Shared.TryGetValue(key, out var m)) return m;
        m = new StandardMaterial3D
        {
            AlbedoColor = key.Tint with { A = key.Alpha }, Roughness = 0.85f, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
            Transparency = key.Alpha < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
        };
        if (energy > 0) { m.EmissionEnabled = true; m.Emission = key.Emission; m.EmissionEnergyMultiplier = energy; }
        Shared[key] = m;
        return m;
    }

    private static readonly StandardMaterial3D?[] _window = new StandardMaterial3D?[3];
    private static float _night = -1f;

    public static StandardMaterial3D Window(int level)
    {
        level = Math.Clamp(level, 0, 2);
        return _window[level] ??= new StandardMaterial3D
        {
            AlbedoColor = ViewStyle.KitWindowGlass, Roughness = 0.25f, EmissionEnabled = level > 0, Emission = ViewStyle.WindowGlow,
            EmissionEnergyMultiplier = WindowEnergy(level, Mathf.Max(_night, 0f)),
        };
    }

    private static float WindowEnergy(int level, float night) => ViewStyle.WindowGlowEnergy * night * (level == 2 ? 1f : level == 1 ? ViewStyle.IdleLightShare : 0f);

    public static void Night(float night)
    {
        if (Mathf.Abs(night - _night) < 0.01f) return;
        _night = night;
        for (int level = 1; level <= 2; level++)
            if (_window[level] is { } m) m.EmissionEnergyMultiplier = WindowEnergy(level, night);
    }

    private static StandardMaterial3D? _lamp;

    public static StandardMaterial3D Lamp() => _lamp ??= new StandardMaterial3D
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
    };

    private static StandardMaterial3D? _plants;

    public static StandardMaterial3D Plants() => _plants ??= new StandardMaterial3D
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f,
    };

    public static StandardMaterial3D Ghost(Color colour)
    {
        if (Ghosts.TryGetValue(colour, out var m)) return m;
        m = new StandardMaterial3D
        {
            AlbedoColor = colour, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = true,
        };
        Ghosts[colour] = m;
        return m;
    }

    public static int Count => Shared.Count + Ghosts.Count;
}

/// Builds the placeholder models (V1 Spec 2) from Godot primitives with flat colours, at true scale from the concept
/// sketches in <c>art/concepts/</c> (1 unit = 1 m).
public static partial class Models
{
    public static Model For(string idOrKind, float footprintW, float footprintD, int tier = 1)
    {
        var m = Look(idOrKind, footprintW, footprintD, Tiered(idOrKind) ? Math.Clamp(tier, 1, 3) : 1);
        if (KindLook.TierBand(idOrKind) is { Length: >= 3 } band) TierBand(m, footprintW, footprintD, new Color((float)band[0], (float)band[1], (float)band[2]));
        return m;
    }

    private static readonly Dictionary<(float, float), BoxMesh> TierBandMeshes = new();

    private static void TierBand(Model m, float w, float d, Color colour)
    {
        m.Root.Scale = new Vector3(1f, 1.2f, 1f);
        const float bar = 0.28f, tall = 0.12f;
        BoxMesh Bar(float sx, float sz) => TierBandMeshes.TryGetValue((sx, sz), out var mesh) ? mesh : TierBandMeshes[(sx, sz)] = new BoxMesh { Size = new Vector3(sx, tall, sz) };
        float y = tall / 2 / 1.2f;   // the root's height scale stretches the frame: set it back on the ground
        m.Add(Bar(w + bar, bar), colour, new Vector3(0, y, -d / 2));
        m.Add(Bar(w + bar, bar), colour, new Vector3(0, y, d / 2));
        m.Add(Bar(bar, d + bar), colour, new Vector3(-w / 2, y, 0));
        m.Add(Bar(bar, d + bar), colour, new Vector3(w / 2, y, 0));
    }

    private static Model Look(string idOrKind, float footprintW, float footprintD, int tier) => KindLook.Model(idOrKind) switch
    {
        "drum" => Lander(),
        "cylinder" => Habitat(ViewStyle.KindColour(idOrKind), tier),
        "solar_panel" or "solar_array" => SolarModel(idOrKind, footprintW, footprintD),   // the solar family (asset pass 5, Models.Solar.cs)
        "battery_cabinets" or "battery_hall" => BatteryModel(idOrKind, footprintW, footprintD),   // the battery family (asset pass 6, Models.Battery.cs)
        var look when look == "reactor_drum" || IsReactorPanel(idOrKind, footprintW, footprintD) => ReactorModel(idOrKind, footprintW, footprintD),   // the reactor family (asset pass 7, Models.Reactor.cs)
        _ when IsIndustry(idOrKind) => IndustryModel(idOrKind, footprintW, footprintD, tier),   // the industry chain (asset pass 11, Models.Industry.cs); before the air family, whose stack_skid look the smelter's data still names
        _ when IsAir(idOrKind) => AirModel(idOrKind, footprintW, footprintD),   // the air family (asset pass 8, Models.Air.cs)
        _ when IsFoodSkid(idOrKind) => FoodSkidModel(idOrKind, footprintW, footprintD),   // the algae tanks, protein plant and food works (asset pass 9, Models.Food.cs)
        _ when IsWater(idOrKind) => WaterModel(idOrKind, footprintW, footprintD, tier),   // the water chain (asset pass 10, Models.Water.cs)
        "pad" => RoverPad(footprintW, footprintD),
        "tank_skid" => Sabatier(footprintW, footprintD),
        _ when IsOutpost(idOrKind) => OutpostModel(idOrKind, footprintW, footprintD, tier),   // the wind turbine, radiation shelter and comms mast (asset pass 12, Models.Outpost.cs)
        var look when KitLooks.Contains(look) => KitModel(look, footprintW, footprintD, ViewStyle.HeightM(idOrKind), ViewStyle.KindColour(idOrKind), KindLook.Text(idOrKind, "roof"), tier),
        _ => Plain(footprintW, footprintD, ViewStyle.HeightM(idOrKind)),
    };

    public static MeshInstance3D BenchLight(float roofM) => new()
    {
        Mesh = new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.6f, Height = 0.06f },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = BenchGlow, EmissionEnabled = true, Emission = BenchGlow, EmissionEnergyMultiplier = 0f },
        Position = new Vector3(0, roofM + 0.03f, 0),
        Visible = false,
    };

    private static readonly Color BenchGlow = new(0.35f, 0.9f, 1f);

    private static Model Plain(float w, float d, float h)
    {
        var m = new Model();
        m.Add(new BoxMesh { Size = new Vector3(w, h, d) }, ViewStyle.Structure, new Vector3(0, h / 2, 0), body: true);
        return m;
    }

    private static Model Lander()
    {
        var s = ViewStyle.Lander;
        var m = new Model();
        // world graphics 2: a round drum (was an octagon), white panels, proud panel rings and the orange stripes laid on the curve
        const float corner = 4.6f, flats = corner;
        const float baseY = 2.0f, bandTopY = 2.8f, floorY = 2.85f, roofY = 9.0f;
        Mesh Drum(params (float R, float Y)[] profile) => Lathe(profile, 0f, 360f, 32);
        // the drum: the dark band at its foot (below the floor), then the white body and the domed top (roof parts)
        m.Add(Drum((0f, baseY), (corner, baseY), (corner, bandTopY)), s.Band, Vector3.Zero, body: true);
        m.Add(Drum((corner, bandTopY), (corner, roofY)), s.Body, Vector3.Zero, body: true, roof: true);
        m.Add(Drum((corner, roofY), (4.45f, 9.55f), (3.8f, 10.0f), (2.4f, 10.3f), (0f, 10.42f)), s.Body, Vector3.Zero, body: true, roof: true);
        foreach (float ringY in new[] { bandTopY + 0.05f, 4.9f, 7.0f, roofY - 0.05f })
            m.Add(Drum((corner + 0.06f, ringY - 0.1f), (corner + 0.06f, ringY + 0.1f)), s.Body.Darkened(0.3f), Vector3.Zero, body: true, roof: true);
        m.AddFloor(new CylinderMesh { TopRadius = 4.3f, BottomRadius = 4.3f, Height = 0.1f, RadialSegments = 32 }, s.Band, new Vector3(0, floorY, 0));
        // four legs at the corners: a strut from under the drum down and out to a hazard-striped pad, with a hydraulic strut to its mid-point
        foreach (float yawDeg in new[] { 45f, 135f, 225f, 315f })
        {
            var dir = Radial(yawDeg);
            Vector3 top = dir * 3.2f + Vector3.Up * 2.1f, pad = dir * 4.3f + Vector3.Up * 0.25f;
            Vector3 knee = dir * 2.5f + Vector3.Up * baseY, hinge = top + (pad - top) * 0.6f;
            m.Add(new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.2f, Height = top.DistanceTo(pad) }, s.Leg, (top + pad) / 2, TiltTo(top - pad));
            m.Add(new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.09f, Height = knee.DistanceTo(hinge) }, s.Strut, (knee + hinge) / 2, TiltTo(knee - hinge));
            m.Add(new CylinderMesh { TopRadius = 0.65f, BottomRadius = 0.65f, Height = 0.12f }, s.Pad, dir * 4.3f + Vector3.Up * 0.06f);
            foreach (float barDeg in new[] { yawDeg + 45f, yawDeg - 45f }) // two black bars across the pad make the hazard stripes
                m.Add(new BoxMesh { Size = new Vector3(1.2f, 0.13f, 0.12f) }, s.Black, dir * 4.3f + Vector3.Up * 0.13f, new Vector3(0, barDeg, 0));
        }
        // three grey engine bells hanging from the drum's foot
        foreach (float yawDeg in new[] { 0f, 120f, 240f })
            m.Add(new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.8f, Height = 0.8f }, s.Bell, Radial(yawDeg) * 1.6f + Vector3.Up * 1.6f);
        // the south flat: two orange stripes either side of the hatch, the hatch with a small window, the logo and the MARS-L1 label
        foreach (float deg in new[] { -16f, 16f })   // a stripe each side of the hatch, on the curve
            m.Add(Lathe(new (float R, float Y)[] { (corner + 0.05f, 2.8f), (corner + 0.05f, 8.0f) }, deg - 2.2f, deg + 2.2f, 2), s.Stripe, Vector3.Zero, roof: true);
        m.Add(RoundedPanel(1.5f, 2.2f, 0.14f, 0.3f, 12), s.Door, new Vector3(0, 3.2f, flats + 0.07f), roof: true);
        m.Add(new BoxMesh { Size = new Vector3(0.6f, 0.45f, 0.16f) }, s.Window, new Vector3(0, 3.9f, flats + 0.14f), roof: true, window: true);
        m.Add(new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.06f, RadialSegments = 3 }, s.Stripe,
              new Vector3(0, 8.85f, flats + 0.04f), new Vector3(90, 0, 0), roof: true);
        m.AddRoof(new Label3D { Text = "MARS-L1", FontSize = 48, PixelSize = 0.01f, Modulate = s.Black, Position = new Vector3(0, 8.3f, flats + 0.05f) });
        // the stair from the hatch sill down to the ground: a stringer, six treads and a yellow handrail on each side
        var sill = new Vector3(0, baseY + 0.1f, flats + 0.1f);
        var foot = new Vector3(0, 0f, flats + 1.7f);
        var run = foot - sill;
        float len = run.Length(), tiltDeg = Mathf.RadToDeg(Mathf.Atan2(-run.Y, run.Z));
        var up = new Vector3(0, Mathf.Cos(Mathf.DegToRad(tiltDeg)), Mathf.Sin(Mathf.DegToRad(tiltDeg)));
        var stairTilt = new Vector3(tiltDeg, 0, 0);
        m.Add(new BoxMesh { Size = new Vector3(1.1f, 0.08f, len) }, s.Leg, (sill + foot) / 2 - up * 0.02f, stairTilt);
        for (int i = 0; i < 6; i++)
            m.Add(new BoxMesh { Size = new Vector3(1.1f, 0.06f, 0.26f) }, s.Leg, sill.Lerp(foot, (i + 0.5f) / 6) + up * 0.05f, stairTilt);
        foreach (float x in new[] { -0.6f, 0.6f })
            m.Add(new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = len }, s.Pad, (sill + foot) / 2 + up * 0.9f + new Vector3(x, 0, 0), TiltTo(run));
        // a steel landing grate at the stair's foot: the stair lands on a platform, with three slats across it
        m.Add(new BoxMesh { Size = new Vector3(1.8f, 0.06f, 1.4f) }, s.Leg, new Vector3(0, 0.03f, flats + 1.9f));
        for (int i = 0; i < 3; i++)
            m.Add(new BoxMesh { Size = new Vector3(1.8f, 0.07f, 0.08f) }, s.Bell, new Vector3(0, 0.07f, flats + 1.4f + i * 0.4f));
        // boxy equipment pods and a vent to the west, tucked against the drum's wall (the pods were 1.5 m past the flat); two white gas tanks to the east
        m.Add(new BoxMesh { Size = new Vector3(1.8f, 2.4f, 2.2f) }, s.Leg, new Vector3(-4.6f, 1.2f, -1.2f));
        m.Add(new BoxMesh { Size = new Vector3(1.6f, 1.6f, 1.6f) }, s.Leg, new Vector3(-4.7f, 0.8f, 2.0f));
        m.Add(new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.18f, Height = 1.0f }, s.Leg, new Vector3(-4.6f, 2.9f, -1.2f));
        foreach (float z in new[] { -1.2f, 1.0f })
            m.Add(new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 2.6f, RadialSegments = 24 }, s.Tank, new Vector3(5.0f, 1.3f, z));
        // on top: a docking ring, a dish on a stem, two whip antennas and a sensor box
        m.Add(new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1.1f, Height = 0.3f, RadialSegments = 24 }, s.Leg, new Vector3(0, 10.55f, 0), roof: true);
        m.Add(new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = 1.0f }, s.Leg, new Vector3(1.6f, 10.9f, 0.8f), roof: true);
        m.Add(new CylinderMesh { TopRadius = 0.9f, BottomRadius = 0.2f, Height = 0.4f, RadialSegments = 24 }, s.Tank, new Vector3(1.6f, 11.6f, 0.8f), new Vector3(-35, 0, 0), roof: true);
        m.Add(new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 2.4f }, s.Leg, new Vector3(-1.0f, 11.6f, -0.8f), roof: true);
        m.Add(new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 2.4f }, s.Leg, new Vector3(-0.4f, 11.6f, -1.2f), roof: true);
        m.Add(new BoxMesh { Size = new Vector3(0.8f, 0.5f, 0.8f) }, s.Leg, new Vector3(-1.8f, 10.65f, 1.2f), roof: true);
        LanderInside(m, floorY + 0.05f);
        m.AddKitMesh(LanderReactorMesh(), s.Body, body: true);   // its reactor off the north flank (asset pass 7, Models.Reactor.cs)
        return m;
    }

    private static ArrayMesh RoundedPanel(float w, float h, float depth, float radius, int segments)
    {
        var outline = new List<Vector2>();   // counter-clockwise, from the bottom-right corner
        float hw = w / 2 - radius, hh = h / 2 - radius;
        Vector2[] centres = [new(hw, -hh), new(hw, hh), new(-hw, hh), new(-hw, -hh)];
        for (int c = 0; c < 4; c++)
            for (int k = 0; k <= segments; k++)
            {
                float a = Mathf.DegToRad(-90 + 90 * c + 90f * k / segments);
                outline.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var index = new List<int>();
        float zf = depth / 2, zb = -depth / 2;
        // the two faces: a fan from the centre (Godot's front faces wind clockwise, so each face's winding is set to match)
        void Cap(float z, Vector3 n, bool front)
        {
            int c = verts.Count;
            verts.Add(new Vector3(0, 0, z));
            normals.Add(n);
            foreach (var p in outline) { verts.Add(new Vector3(p.X, p.Y, z)); normals.Add(n); }
            for (int i = 0; i < outline.Count; i++)
            {
                int a = c + 1 + i, b = c + 1 + (i + 1) % outline.Count;
                if (front) index.AddRange([c, b, a]);
                else index.AddRange([c, a, b]);
            }
        }
        Cap(zf, Vector3.Back, front: true);   // Godot: Back is +z, the face the camera sees from the south
        Cap(zb, Vector3.Forward, front: false);
        // the sides: each outline edge, facing outwards
        for (int i = 0; i < outline.Count; i++)
        {
            var p0 = outline[i];
            var p1 = outline[(i + 1) % outline.Count];
            var e = (p1 - p0).Normalized();
            var n = new Vector3(e.Y, -e.X, 0);
            int v = verts.Count;
            verts.AddRange([new Vector3(p0.X, p0.Y, zf), new Vector3(p1.X, p1.Y, zf), new Vector3(p0.X, p0.Y, zb), new Vector3(p1.X, p1.Y, zb)]);
            normals.AddRange([n, n, n, n]);
            index.AddRange([v, v + 1, v + 2, v + 1, v + 3, v + 2]);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static Vector3 Radial(float yawDeg) => new(Mathf.Sin(Mathf.DegToRad(yawDeg)), 0, Mathf.Cos(Mathf.DegToRad(yawDeg)));

    private static ArrayMesh Lathe(IReadOnlyList<(float R, float Y)> profile, float fromDeg, float toDeg, int segments, bool flat = false)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<int>();
        var outward = new (float R, float Y)[profile.Count];
        for (int j = 0; j < profile.Count; j++)
        {
            // the outward normal in the (radius, height) plane: the profile's direction turned to its right
            var before = profile[Mathf.Max(j - 1, 0)];
            var after = profile[Mathf.Min(j + 1, profile.Count - 1)];
            float dr = after.R - before.R, dy = after.Y - before.Y, len = Mathf.Sqrt(dr * dr + dy * dy);
            outward[j] = len > 0 ? (dy / len, -dr / len) : (1f, 0f);
        }
        float Angle(int k) => fromDeg + (toDeg - fromDeg) * k / segments;
        Vector3 Point(int j, int k) => Radial(Angle(k)) * profile[j].R + Vector3.Up * profile[j].Y;
        if (flat)
        {
            for (int j = 0; j < profile.Count - 1; j++)
                for (int k = 0; k < segments; k++)
                {
                    var n = (Radial((Angle(k) + Angle(k + 1)) / 2) * ((outward[j].R + outward[j + 1].R) / 2)
                             + Vector3.Up * ((outward[j].Y + outward[j + 1].Y) / 2)).Normalized();
                    int b = verts.Count;
                    foreach (var p in new[] { Point(j, k), Point(j + 1, k), Point(j + 1, k + 1), Point(j, k + 1) })
                    {
                        verts.Add(p);
                        normals.Add(n);
                    }
                    indices.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                }
        }
        else
        {
            for (int j = 0; j < profile.Count; j++)
                for (int k = 0; k <= segments; k++)
                {
                    verts.Add(Point(j, k));
                    normals.Add(Radial(Angle(k)) * outward[j].R + Vector3.Up * outward[j].Y);
                }
            for (int j = 0; j < profile.Count - 1; j++)
                for (int k = 0; k < segments; k++)
                {
                    int bl = j * (segments + 1) + k, br = bl + 1, tl = bl + segments + 1, tr = tl + 1;
                    indices.AddRange(new[] { bl, tl, tr, bl, tr, br });
                }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static ArrayMesh CutHull(float length, float halfWidth, float highM)
    {
        const float wallM = 0.12f, bellyM = 0.3f;
        var parts = new List<(Mesh, Transform3D, Color)>();
        var along = Basis.FromEuler(new Vector3(0, 0, Mathf.Pi / 2));
        foreach (float side in new[] { -1f, 1f })
        {
            parts.Add((new BoxMesh { Size = new Vector3(length, highM, wallM) }, new Transform3D(Basis.Identity, new Vector3(0, highM / 2, side * halfWidth)), Colors.White));
            parts.Add((new CylinderMesh { TopRadius = bellyM, BottomRadius = bellyM, Height = length, RadialSegments = 12 }, new Transform3D(along, new Vector3(0, 0, side * halfWidth)), Colors.White));
            parts.Add((new BoxMesh { Size = new Vector3(wallM, highM, 2 * halfWidth) }, new Transform3D(Basis.Identity, new Vector3(side * length / 2, highM / 2, 0)), Colors.White));
        }
        return MeshMerge.Build(parts);
    }

    private static Model Sabatier(float w, float d)
    {
        var s = ViewStyle.Sabatier;
        var m = new Model();
        float x0 = -w / 2, x1 = w / 2;
        m.Add(new BoxMesh { Size = new Vector3(w, 0.18f, d) }, s.Skid, new Vector3(0, 0.2f, 0), body: true);
        foreach (float x in new[] { x0 + 0.15f, x1 - 0.15f })
            foreach (float z in new[] { -d / 2 + 0.15f, d / 2 - 0.15f })
                m.Add(new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.07f, Height = 0.12f }, s.Dark, new Vector3(x, 0.06f, z));
        m.Add(new BoxMesh { Size = new Vector3(0.7f, 0.65f, 0.75f) }, s.Machine, new Vector3(x0 + 0.45f, 0.62f, 0), body: true);
        m.Add(new BoxMesh { Size = new Vector3(0.12f, 0.55f, 0.65f) }, s.Dark, new Vector3(x0 + 0.06f, 0.62f, 0));
        m.Add(new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.32f, Height = 1.3f }, s.Vessel, new Vector3(x0 + 1.55f, 1.0f, -0.25f), new Vector3(0, 0, 90), body: true);
        m.Add(new BoxMesh { Size = new Vector3(0.7f, 0.6f, 0.55f) }, s.Machine, new Vector3(x0 + 1.6f, 0.6f, 0.5f), body: true);
        float[] zs = { -0.55f, 0f, 0.55f };
        Color[] bands = { s.Methane, s.Oxygen, s.Water };
        for (int i = 0; i < 3; i++)
        {
            var at = new Vector3(x1 - 0.4f, 1.0f, zs[i] * d / 2);
            m.Add(new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.22f, Height = 1.5f }, s.Tank, at, body: true);
            m.Add(new CylinderMesh { TopRadius = 0.225f, BottomRadius = 0.225f, Height = 0.25f }, bands[i], at + new Vector3(0, 0.3f, 0));
        }
        m.Add(new BoxMesh { Size = new Vector3(0.05f, 1.0f, 0.9f) }, s.Radiator, new Vector3(x0 + 0.5f, 1.65f, 0), new Vector3(0, 0, 35));
        return m;
    }

    private static Model RoverPad(float w, float d)
    {
        var s = ViewStyle.Rover;
        var m = new Model();
        m.Add(new BoxMesh { Size = new Vector3(w, 0.12f, d) }, s.Pad, new Vector3(0, 0.06f, 0), body: true);
        m.Add(new BoxMesh { Size = new Vector3(0.35f, 1.6f, 0.35f) }, s.Post, new Vector3(w / 2 - 0.3f, 0.8f, -d / 2 + 0.3f), body: true);
        m.Add(new BoxMesh { Size = new Vector3(0.2f, 0.12f, 0.2f) }, s.Light, new Vector3(w / 2 - 0.3f, 1.66f, -d / 2 + 0.3f));
        return m;
    }

    /// A vehicle kind's model (devices.json view.model and view.scale, vehicle refactor 2026-12-10): the art routine by name, scaled.
    public static Model Vehicle(string model, float scale)
    {
        var m = model switch
        {
            "digger" => Digger(),
            "hauler" => Hauler(),
            "survey" => SurveyRover(),
            "crew_rover" => CrewRover(),
            _ => Rover(),   // "rover", and any name with no routine yet: the crewed rover's body at the kind's scale
        };
        m.Root.Scale = new Vector3(scale, scale, scale);
        return m;
    }

    public static Model Rover()
    {
        var m = new Model();
        m.AddKitMesh(RoverBody(), ViewStyle.Rover.Accent, body: true);
        m.AddKitMesh(RoverLamps(), ViewStyle.Rover.Accent, body: false, lamp: true);
        return m;
    }

    // ---- life inside (free build 2): the rooms' furniture and the places the crew takes, seen only with the roof off ----------------------------

    private static void LanderInside(Model m, float floorY)
    {
        var c = ViewStyle.Inside;
        var parts = new List<(Mesh, Transform3D, Color)>();
        var table = new Vector3(0, floorY, -0.6f);
        RoundTable(parts, table, 0.65f);
        foreach (float deg in new[] { 45f, 135f, 225f, 315f })
        {
            float a = Mathf.DegToRad(deg);
            var seat = table + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 1.15f;
            Chair(parts, seat, deg + 180f);
            m.AddChair(seat, deg + 180f);
        }
        foreach (float x in new[] { -3.2f, 3.2f })
        {
            var foot = new Vector3(x, floorY, -0.6f);
            DoubleBunk(parts, foot, 0f);
            m.AddBunk(foot + new Vector3(0, BunkLowM, 0), 0f);
            m.AddBunk(foot + new Vector3(0, BunkHighM, 0), 0f);
        }
        // the flight console: a long desk with three screens, its back to the north wall
        parts.Add((new BoxMesh { Size = new Vector3(2.8f, 0.8f, 0.6f) }, At(0, floorY + 0.4f, -3.55f), c.Desk));
        foreach (float x in new[] { -0.9f, 0f, 0.9f })
            parts.Add((new BoxMesh { Size = new Vector3(0.75f, 0.5f, 0.05f) }, new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(-12)), new Vector3(x, floorY + 1.15f, -3.7f)), c.Screen));
        m.AddFurniture(parts);
        m.Interior(floorY, new Vector3(0, floorY, 2.2f), 0.9f);
    }

    private static void HabitatInside(Model m, float floorY)
    {
        var c = ViewStyle.Inside;
        var parts = new List<(Mesh, Transform3D, Color)>();
        foreach (float z in new[] { 1.55f, -1.55f })
        {
            var foot = new Vector3(4.3f, floorY, z);
            DoubleBunk(parts, foot, 90f);
            m.AddBunk(foot + new Vector3(0, BunkLowM, 0), 90f);
            m.AddBunk(foot + new Vector3(0, BunkHighM, 0), 90f);
        }
        parts.Add((new BoxMesh { Size = new Vector3(1.4f, 0.05f, 0.8f) }, At(0.2f, floorY + 0.74f, 0), c.Table));
        parts.Add((new BoxMesh { Size = new Vector3(0.12f, 0.7f, 0.12f) }, At(0.2f, floorY + 0.36f, 0), c.Frame));
        foreach (float z in new[] { 0.75f, -0.75f })
            foreach (float x in new[] { -0.2f, 0.6f })
            {
                float face = z > 0 ? 180f : 0f;
                var seat = new Vector3(x, floorY, z);
                Chair(parts, seat, face);
                m.AddChair(seat, face);
            }
        // the galley: a counter with a water dispenser on the north wall
        parts.Add((new BoxMesh { Size = new Vector3(2.0f, 0.9f, 0.6f) }, At(-2.3f, floorY + 0.45f, -1.75f), c.Desk));
        parts.Add((new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.15f, Height = 0.5f }, At(-1.6f, floorY + 1.15f, -1.8f), c.Screen.Darkened(0.3f)));
        // a work desk with a screen on the south wall
        parts.Add((new BoxMesh { Size = new Vector3(1.4f, 0.05f, 0.6f) }, At(-2.3f, floorY + 0.74f, 1.75f), c.Desk));
        parts.Add((new BoxMesh { Size = new Vector3(0.7f, 0.45f, 0.05f) }, At(-2.3f, floorY + 1.05f, 1.98f), c.Screen));
        m.AddFurniture(parts);
        m.Interior(floorY, new Vector3(-2.2f, floorY, 0), 0.7f);
    }

    private const float BunkLowM = 0.45f, BunkHighM = 1.45f;

    private static Transform3D At(float x, float y, float z) => new(Basis.Identity, new Vector3(x, y, z));

    private static void DoubleBunk(List<(Mesh, Transform3D, Color)> parts, Vector3 foot, float yawDeg)
    {
        var c = ViewStyle.Inside;
        var frame = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), foot);
        foreach (float level in new[] { BunkLowM, BunkHighM })
        {
            parts.Add((new BoxMesh { Size = new Vector3(0.92f, 0.08f, 2.0f) }, frame * At(0, level - 0.16f, 0), c.Frame));
            parts.Add((new BoxMesh { Size = new Vector3(0.84f, 0.12f, 1.92f) }, frame * At(0, level - 0.06f, 0), c.Mattress));
            parts.Add((new BoxMesh { Size = new Vector3(0.86f, 0.03f, 1.1f) }, frame * At(0, level + 0.005f, -0.35f), c.Blanket));
            parts.Add((new BoxMesh { Size = new Vector3(0.6f, 0.08f, 0.32f) }, frame * At(0, level + 0.04f, 0.74f), c.Pillow));
        }
        foreach (float x in new[] { -0.44f, 0.44f })
            foreach (float z in new[] { -0.98f, 0.98f })
                parts.Add((new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.035f, Height = BunkHighM + 0.25f, RadialSegments = 6 }, frame * At(x, (BunkHighM + 0.25f) / 2, z), c.Frame));
    }

    private static void Chair(List<(Mesh, Transform3D, Color)> parts, Vector3 seat, float yawDeg)
    {
        var c = ViewStyle.Inside;
        var frame = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), seat);
        parts.Add((new BoxMesh { Size = new Vector3(0.46f, 0.06f, 0.46f) }, frame * At(0, 0.44f, 0), c.Chair));
        parts.Add((new BoxMesh { Size = new Vector3(0.46f, 0.5f, 0.06f) }, frame * At(0, 0.72f, -0.22f), c.Chair));
        parts.Add((new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.06f, Height = 0.42f, RadialSegments = 8 }, frame * At(0, 0.21f, 0), c.Frame));
    }

    private static void Stool(List<(Mesh, Transform3D, Color)> parts, Vector3 seat)
    {
        var c = ViewStyle.Inside;
        parts.Add((new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.2f, Height = 0.06f, RadialSegments = 12 }, At(seat.X, seat.Y + 0.44f, seat.Z), c.Chair));
        parts.Add((new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.08f, Height = 0.42f, RadialSegments = 8 }, At(seat.X, seat.Y + 0.21f, seat.Z), c.Frame));
    }

    private static void RoundTable(List<(Mesh, Transform3D, Color)> parts, Vector3 at, float radiusM)
    {
        var c = ViewStyle.Inside;
        parts.Add((new CylinderMesh { TopRadius = radiusM, BottomRadius = radiusM, Height = 0.05f, RadialSegments = 24 }, At(at.X, at.Y + 0.74f, at.Z), c.Table));
        parts.Add((new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.25f, Height = 0.72f, RadialSegments = 12 }, At(at.X, at.Y + 0.36f, at.Z), c.Frame));
    }


    private static void ShellStrip(Model m, Color accent, float r, float axisY, float along, float length, bool alongX)
    {
        const float bandM = 0.55f, thickM = 0.08f, below = 0.12f;   // the band, and the sine of its angle below the axis
        var strip = accent.Darkened(0.3f);   // a shade under the accent, so it reads on the tinted shell
        float across = Mathf.Sqrt(1 - below * below) * (r + 0.02f), yAt = axisY - below * (r + 0.02f), tiltDeg = Mathf.RadToDeg(Mathf.Asin(below));
        foreach (float side in new[] { -1f, 1f })
        {
            if (alongX)
                m.Add(new BoxMesh { Size = new Vector3(length, bandM, thickM) }, strip, new Vector3(along, yAt, side * across), new Vector3(side * tiltDeg, 0, 0), roof: true);
            else
                m.Add(new BoxMesh { Size = new Vector3(thickM, bandM, length) }, strip, new Vector3(side * across, yAt, along), new Vector3(0, 0, -side * tiltDeg), roof: true);
        }
    }

    private static Vector3 TiltTo(Vector3 axis)
    {
        var q = new Quaternion(Vector3.Up, axis.Normalized());
        return new Basis(q).GetEuler() * (180f / Mathf.Pi);
    }
}
