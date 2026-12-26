using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// The ground (the map's terrain, <see cref="TerrainLayer"/>: flat where the colony stands), the sky and the sun. The sun
/// stands where the snapshot says (elevation and azimuth from the sim's solar law); the view only chooses colours.
/// </summary>
public sealed partial class WorldLayer : Node3D
{
    DirectionalLight3D _sun = null!;
    WorldEnvironment _env = null!;
    ShaderMaterial _sky = null!;

    // a readable night (the old game's 0.07 / 0.09 read as black on this plain): a blue sky light, still clearly night
    const float NightSun = 0.95f, NightAmbient = 1.05f;

    /// <summary>The site's latitude (laws.json), for where the stars turn and the moons pass.</summary>
    public float LatitudeDeg = 45f;

    /// <summary>0 by day, 1 at night: for lit windows.</summary>
    public float Night { get; private set; }
    /// <summary>The same for everything that shines (the shaders' night): up before the sun is down, and in the dark of a dust storm.</summary>
    public float Lamps { get; private set; }
    /// <summary>How deep a dust storm is now: 0 clear.</summary>
    public float Storm => _dust;

    /// <summary>The map's ground (World layer, drawn by <see cref="TerrainLayer"/>): the sim's own heights, rocks and craters.</summary>
    public TerrainLayer Terrain { get; private set; } = null!;

    public void Build(MarsColony.World.WorldMap map, MarsColony.World.Land land, IEnumerable<Rect2> footprints)
    {
        SkyWays();
        Terrain = new TerrainLayer();
        AddChild(Terrain);
        Terrain.Build(map, land, footprints);
        _sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/sky.gdshader") };
        foreach (var (name, colour) in new[] { ("day_horizon", ViewStyle.DaySkyHorizon), ("day_zenith", ViewStyle.DaySkyZenith), ("dusk_horizon", ViewStyle.DuskSkyHorizon),
            ("dusk_zenith", ViewStyle.DuskSkyZenith), ("storm_horizon", ViewStyle.StormSkyHorizon), ("storm_zenith", ViewStyle.StormSkyZenith), ("night_horizon", ViewStyle.NightSkyHorizon),
            ("night_zenith", ViewStyle.NightSkyZenith), ("glow_colour", ViewStyle.SunsetGlow), ("sun_colour", ViewStyle.SunDisc), ("moon_colour", ViewStyle.MoonColour) })
            _sky.SetShaderParameter(name, colour);
        _sky.SetShaderParameter("sun_radius", Mathf.DegToRad(ViewStyle.SunDiscDeg / 2));
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            // the sky is what glass and metal reflect: a small map, spread over frames as the light moves
            Sky = new Sky { SkyMaterial = _sky, RadianceSize = Sky.RadianceSizeEnum.Size64, ProcessMode = Sky.ProcessModeEnum.Incremental },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = ViewStyle.SkyFill, AmbientLightEnergy = ViewStyle.DayAmbientEnergy,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            // AgX rolls the bright dust off like film does, instead of clipping it to flat orange
            TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = ViewStyle.Exposure,
            AdjustmentEnabled = true, AdjustmentContrast = ViewStyle.GradeContrast, AdjustmentSaturation = ViewStyle.GradeSaturation,
            SsaoEnabled = true, SsaoRadius = ViewStyle.SsaoRadiusM, SsaoIntensity = ViewStyle.SsaoIntensity, SsaoLightAffect = 0.15f,
            FogEnabled = true, FogLightColor = ViewStyle.DaySkyHorizon, FogDensity = 0.0012f, FogSkyAffect = 0f,
            GlowEnabled = true, GlowIntensity = 0.5f, GlowBloom = 0.02f, GlowHdrThreshold = 1.1f,
        };
        _env = new WorldEnvironment { Environment = env };
        AddChild(_env);
        _sun = new DirectionalLight3D
        {
            ShadowEnabled = true, LightColor = ViewStyle.DaySun, LightEnergy = ViewStyle.DayLightEnergy,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, DirectionalShadowSplit1 = 0.08f, DirectionalShadowSplit2 = 0.2f, DirectionalShadowSplit3 = 0.45f,
            DirectionalShadowMaxDistance = 400f, DirectionalShadowBlendSplits = true, LightAngularDistance = ViewStyle.SunAngularDeg, ShadowBlur = ViewStyle.ShadowBlur,
            ShadowOpacity = ViewStyle.ShadowOpacity,
        };
        AddChild(_sun);
    }

    /// <summary>Haze that scales with the camera's distance (the old view's rule): the focus always sits behind the same thin veil.</summary>
    public void Haze(float cameraDistanceM) => _env.Environment.FogDensity = ViewStyle.HazeAtFocusClear / Mathf.Max(20f, cameraDistanceM) * 0.5f * (1f + 6f * _dust) * Mathf.Lerp(1f, ViewStyle.NoonHaze, _high);

    float _dust;   // a dust storm's depth now: 0 clear, 1 no sun at all (1 - the snapshot's insolation scalar); a look only
    float _high;   // a high sun in clear air: 0 at dawn, at dusk and in a storm, 1 through the middle of the day

    /// <summary>For --frame-times: what the light and the ground cost.</summary>
    public void Knobs(FrameTimes t)
    {
        var env = _env.Environment;
        t.Step("no shadows", () => _sun.ShadowEnabled = false, () => _sun.ShadowEnabled = true);
        t.Step("no corner shade", () => env.SsaoEnabled = false, () => env.SsaoEnabled = true);
        t.Step("no glow", () => env.GlowEnabled = false, () => env.GlowEnabled = true);
        t.Hide("no ground", Terrain);
    }

    /// <summary>The sun held in one place for the picture behind the start menu, whatever the time.</summary>
    public (float ElDeg, float AzDeg)? Posed;

    /// <summary>How far a metre of height throws its shadow now (m), at most eight.</summary>
    public float ShadowPerM => _sun.GlobalBasis.Z is var up && up.Y > 0.02f ? Mathf.Min(8, new Vector2(up.X, up.Z).Length() / up.Y) : 8;

    /// <summary>What the sky alone throws on the ground now, linear.</summary>
    public Vector3 Fill { get { var e = _env.Environment; var c = e.AmbientLightColor.SrgbToLinear() * e.AmbientLightEnergy; return new(c.R, c.G, c.B); } }

    /// <summary>The shadows reach as far as the camera sees and no further, so close in they stay sharp. From where not even the nearest ground in the picture is within their
    /// longest reach the sun has none at all: every pixel would look for one in vain, a millisecond a frame. The corner shade goes once it is a few pixels wide: for it
    /// the card draws the ground twice.</summary>
    public void ShadowReach(Camera3D eye, float eyeHighM, float cameraDistanceM)
    {
        _sun.DirectionalShadowMaxDistance = Mathf.Clamp(cameraDistanceM * 2.6f, 60f, ViewStyle.ShadowLongestM);
        float down = Mathf.Min(Mathf.Asin(Mathf.Clamp(eye.GlobalBasis.Z.Y, 0f, 1f)) + Mathf.DegToRad(eye.Fov) / 2, Mathf.Pi / 2);   // the steepest line of sight
        _sun.ShadowEnabled = eyeHighM / Mathf.Max(0.05f, Mathf.Sin(down)) < ViewStyle.ShadowLongestM;
        float corner = 1f - Mathf.SmoothStep(ViewStyle.SsaoFadeM.X, ViewStyle.SsaoFadeM.Y, cameraDistanceM);
        _env.Environment.SsaoEnabled = corner > 0f;
        _env.Environment.SsaoIntensity = ViewStyle.SsaoIntensity * corner;
    }

    /// <summary>1 by a sun on the horizon in clear air: 0 by night, at midday and in a storm.</summary>
    public float LowSun { get; private set; }

    static Vector3 Direction(float elevationDeg, float azimuthRad)
    {
        float el = Mathf.DegToRad(elevationDeg);
        return new Vector3(Mathf.Sin(azimuthRad) * Mathf.Cos(el), Mathf.Sin(el), -Mathf.Cos(azimuthRad) * Mathf.Cos(el));
    }

    /// <summary>The sun from the snapshot; colours by its height (a look only). The light comes from a lower sun than the real one (the old
    /// game's rule, for the art target's long shadows): a floor plus a share of the real height, and what a low sun loses on flat ground the
    /// light makes up for part of the way, as an eye or a camera would, so an evening is golden and not black.</summary>
    public void Apply(ColonySnapshot s)
    {
        Track(s);
        float el = Posed?.ElDeg ?? (float)s.SunElevationDeg;
        float day = Mathf.SmoothStep(-7f, 5f, el);           // 0 night .. 1 day
        float low = 1f - Mathf.SmoothStep(4f, 26f, el);      // warm low sun
        float deep = 1f - Mathf.SmoothStep(-1f, 9f, el);     // the last light: the sun on the horizon
        Night = 1f - Mathf.SmoothStep(-5f, 7f, el);
        float ins = 1f;
        foreach (var st in s.Storms) ins = Mathf.Min(ins, (float)st.Insolation);
        _dust = 1f - ins;
        _high = (1f - low) * (1f - Mathf.SmoothStep(0f, 0.5f, _dust));   // gone long before a storm is at its peak
        LowSun = low * day * (1f - _dust);
        var now = Terrain.SeatNow;   // by a high sun, a low one, at night, in a storm
        RenderingServer.GlobalShaderParameterSet("seat_now", Mathf.Lerp(Mathf.Lerp(now.Z, Mathf.Lerp(now.X, now.Y, low), day), now.W, _dust));
        Lamps = Mathf.Max(1f - Mathf.SmoothStep(-4f, 13f, el), 0.55f * Mathf.SmoothStep(0.25f, 0.7f, _dust));
        RenderingServer.GlobalShaderParameterSet("night", Lamps);   // the lamps: on before the sun is down, and in the dark of a dust storm
        Terrain.SetStorm(_dust);

        // the light: the sun by day; by night a faint blue sky light from high up so the base still reads (Turn points it)
        float sunEl = VisualSun(el);
        bool byDay = _byDay = day > 0.12f;
        // the beam: the same light on the plain at noon and at five in the afternoon, a little less when the sun sits on the horizon
        // (light skims flat ground when it comes in low, so the lamp burns stronger for it: the plain keeps its brightness, the walls turn gold)
        float skim = Mathf.Pow(Mathf.Sin(Mathf.DegToRad(ViewStyle.VisualSunMaxDeg)) / Mathf.Sin(Mathf.DegToRad(Mathf.Max(sunEl, 6f))), 0.6f);
        float beam = ViewStyle.DayLightEnergy * skim * Mathf.Lerp(1f, ViewStyle.LastLightBeam, deep);
        float swap = byDay ? Mathf.SmoothStep(0.12f, 0.6f, day) : 1f - Mathf.SmoothStep(0.02f, 0.12f, day);   // the sun fades out before the night light comes up elsewhere
        _sun.LightColor = byDay ? ViewStyle.DaySun.Lerp(ViewStyle.NoonSun, _high).Lerp(ViewStyle.LowSun, low).Lerp(ViewStyle.EmberSun, deep * 0.5f).Lerp(ViewStyle.StormHaze, 0.6f * _dust) : ViewStyle.NightLight;
        _sun.LightEnergy = (byDay ? beam : NightSun) * swap * Mathf.Lerp(1f, 0.25f, _dust);
        _sun.ShadowOpacity = ViewStyle.ShadowOpacity * (1f - ViewStyle.StormShadowFade * _dust);   // dust makes the light diffuse

        // the fill: the dusty sky by day, blue round a low sun (Mars's sunsets are), a clear dim blue at night
        var e = _env.Environment;
        var dayFill = ViewStyle.SkyFill.Lerp(ViewStyle.DuskFill, 0.9f * low).Lerp(ViewStyle.StormHaze, ViewStyle.StormAmbientTint * _dust);
        e.AmbientLightColor = ViewStyle.NightFill.Lerp(dayFill, day);
        e.AmbientLightEnergy = Mathf.Lerp(NightAmbient, ViewStyle.DayAmbientEnergy + ViewStyle.DuskAmbientBoost * low - ViewStyle.LastLightShade * deep, day);

        float airMass = 1f / Mathf.Max(Mathf.Sin(Mathf.DegToRad(Mathf.Max(el, 0f))), 0.04f);
        _sky.SetShaderParameter("sun_visible", el > -1 ? Mathf.Exp(-(0.3f + 3f * _dust) * airMass * 0.25f) : 0f);
        _sky.SetShaderParameter("lit", day);
        _sky.SetShaderParameter("low", low);
        _sky.SetShaderParameter("storm", _dust);

        // the haze takes the horizon's colour, so the far ground melts into the sky
        var dayHorizon = ViewStyle.DaySkyHorizon.Lerp(ViewStyle.DuskSkyHorizon, low).Lerp(ViewStyle.StormSkyHorizon, _dust);
        e.FogLightColor = ViewStyle.NightSkyHorizon.Lerp(dayHorizon, day);
        e.FogSkyAffect = ViewStyle.HazeSkyAffectStorm * _dust;
        Turn(s.TimeS);
    }

    static float VisualSun(float el) => Mathf.Min(ViewStyle.VisualSunFloorDeg + ViewStyle.VisualSunShare * Mathf.Max(el, -4f), ViewStyle.VisualSunMaxDeg);

    // where the sun stood in the newest snapshot, and how fast it goes (degrees a sim second, from the snapshot before)
    (double TimeS, double El, double Az) _sunAt = (double.NaN, 0, 0);
    double _elRate, _azRate;
    bool _byDay = true;
    const double RateWithinS = 3600;   // two snapshots further apart than this say nothing about its pace (a load, a skip)

    void Track(ColonySnapshot s)
    {
        double dt = s.TimeS - _sunAt.TimeS;
        if (dt == 0) return;
        bool near = dt > 0 && dt < RateWithinS;   // false for the first one too
        _elRate = near ? (s.SunElevationDeg - _sunAt.El) / dt : 0;
        _azRate = near ? Math.IEEERemainder(s.SunAzimuthDeg - _sunAt.Az, 360) / dt : 0;
        _sunAt = (s.TimeS, s.SunElevationDeg, s.SunAzimuthDeg);
    }

    /// <summary>Every frame: the light and the sky turned to where the sun is at this moment between two ticks, so long shadows glide and do
    /// not step. Only the light's own angle and the sky's directions, which its reflections leave out: nothing is baked again for it.</summary>
    public void Turn(double nowS)
    {
        double on = double.IsNaN(_sunAt.TimeS) ? 0 : nowS - _sunAt.TimeS;
        float el = Posed?.ElDeg ?? (float)(_sunAt.El + _elRate * on), az = Mathf.DegToRad(Posed?.AzDeg ?? (float)(_sunAt.Az + _azRate * on));
        var toLight = _byDay ? Direction(VisualSun(el), az) : Direction(ViewStyle.NightLightElevationDeg, Mathf.DegToRad(200f));
        _sun.LookAtFromPosition(toLight * 100f, Vector3.Zero, Vector3.Up);
        RenderingServer.GlobalShaderParameterSet("sky_sun", Direction(el, az));
        RenderingServer.GlobalShaderParameterSet("light_way", toLight);
        // what the ground throws back up: its own colour in the light that falls on it (the soil's, data/stones.json)
        var lamp = _sun.LightColor.SrgbToLinear() * (_sun.LightEnergy * toLight.Y);
        RenderingServer.GlobalShaderParameterSet("ground_throw", (Fill + new Vector3(lamp.R, lamp.G, lamp.B)) * Terrain.Soil);
        // the stars turn about the pole once a sidereal day; Phobos and Deimos on their real orbits
        float lat = Mathf.DegToRad(LatitudeDeg);
        var pole = new Vector3(0, Mathf.Sin(lat), -Mathf.Cos(lat));
        RenderingServer.GlobalShaderParameterSet("sky_stars", new Basis(pole, (float)(Math.Tau * (nowS / ViewStyle.MarsSiderealDayS % 1.0))));
        foreach (var (name, orbitKm, periodS, diameterKm, phase) in new[] { ("sky_phobos", ViewStyle.PhobosOrbitKm, ViewStyle.PhobosPeriodS, ViewStyle.PhobosDiameterKm, ViewStyle.PhobosPhaseRad),
            ("sky_deimos", ViewStyle.DeimosOrbitKm, ViewStyle.DeimosPeriodS, ViewStyle.DeimosDiameterKm, ViewStyle.DeimosPhaseRad) })
        {
            var (way, radius) = Moon(lat, orbitKm, periodS, diameterKm, phase, nowS);
            RenderingServer.GlobalShaderParameterSet(name, new Vector4(way.X, way.Y, way.Z, Mathf.Max(radius, Mathf.DegToRad(ViewStyle.MoonMinDeg))));
        }
    }

    static bool _skyWays;
    /// <summary>The sky's directions are the renderer's global numbers, not the sky material's own: a change to the material has its reflections
    /// drawn again, and these change every frame. Made once, before the shader that reads them.</summary>
    static void SkyWays()
    {
        if (_skyWays) return;
        _skyWays = true;
        RenderingServer.GlobalShaderParameterAdd("sky_sun", RenderingServer.GlobalShaderParameterType.Vec3, Vector3.Up);
        RenderingServer.GlobalShaderParameterAdd("light_way", RenderingServer.GlobalShaderParameterType.Vec3, Vector3.Up);     // to the scene's light, which stands higher than the real sun
        RenderingServer.GlobalShaderParameterAdd("ground_throw", RenderingServer.GlobalShaderParameterType.Vec3, Vector3.Zero);   // seat.gdshaderinc
        RenderingServer.GlobalShaderParameterAdd("seat_now", RenderingServer.GlobalShaderParameterType.Float, 1f);
        RenderingServer.GlobalShaderParameterAdd("sky_stars", RenderingServer.GlobalShaderParameterType.Mat3, Basis.Identity);
        RenderingServer.GlobalShaderParameterAdd("sky_phobos", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(0, -1, 0, 0.002f));
        RenderingServer.GlobalShaderParameterAdd("sky_deimos", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(0, -1, 0, 0.0005f));
    }

    /// <summary>A moon seen from the site: its direction and its radius on the sky (rad). Circular equatorial orbits (old SkyView).</summary>
    static (Vector3, float) Moon(float latRad, double orbitKm, double periodS, double diameterKm, double phaseRad, double timeS)
    {
        double theta = phaseRad + (Math.Tau / periodS - Math.Tau / ViewStyle.MarsSiderealDayS) * timeS, r = ViewStyle.MarsRadiusKm;
        double x = orbitKm * Math.Cos(theta) - r * Math.Cos(latRad), y = orbitKm * Math.Sin(theta), z = -r * Math.Sin(latRad);
        double up = x * Math.Cos(latRad) + z * Math.Sin(latRad), north = -x * Math.Sin(latRad) + z * Math.Cos(latRad), dist = Math.Sqrt(x * x + y * y + z * z);
        return (new Vector3((float)(y / dist), (float)(up / dist), (float)(-north / dist)), (float)Math.Atan(diameterKm / 2 / dist));
    }

    readonly MeshInstance3D _rims = new() { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        MaterialOverride = new StandardMaterial3D { AlbedoColor = ViewStyle.IcyGroundRim, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled } };
    IReadOnlyList<MarsColony.Data.GroundPatch> _patches = Array.Empty<MarsColony.Data.GroundPatch>();

    /// <summary>The ice fields' straight edges, for placing what must stand on one; the ground itself shows only the ice (BaseSheet).
    /// Laid over the ground as it lies when they come up.</summary>
    public bool FieldEdges
    {
        set
        {
            if (value && !_rims.Visible && _patches.Count > 0) _rims.Mesh = Rims();
            _rims.Visible = value;
        }
    }

    public void Ground(IReadOnlyList<MarsColony.Data.GroundPatch> patches)
    {
        // a find near the base turns into ground a drill can stand on while the game runs
        if (_rims.GetParent() == null) AddChild(_rims);
        if (ReferenceEquals(patches, _patches) || patches.Count == _patches.Count) return;
        _patches = patches;
        if (_rims.Visible) _rims.Mesh = Rims();
    }

    /// <summary>A thin strip just inside each field's edge, a piece a metre or so, each corner on the ground under it.</summary>
    ArrayMesh Rims()
    {
        const float t = 0.35f, up = 0.06f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 On(double x, double y) => new((float)x, OnLand.At(x, y) + up, -(float)y);
        foreach (var g in _patches)
        {
            double x0 = g.X - g.W / 2, x1 = g.X + g.W / 2, y0 = g.Y - g.D / 2, y1 = g.Y + g.D / 2;
            Strip(x0, y0, x1, y0, 0, t); Strip(x0, y1, x1, y1, 0, -t); Strip(x0, y0, x0, y1, t, 0); Strip(x1, y0, x1, y1, -t, 0);
        }
        return st.Commit();

        void Strip(double ax, double ay, double bx, double by, double inX, double inY)
        {
            int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(bx - ax) + Math.Abs(by - ay)));
            for (int k = 0; k < n; k++)
            {
                double px = ax + (bx - ax) * k / n, py = ay + (by - ay) * k / n, qx = ax + (bx - ax) * (k + 1) / n, qy = ay + (by - ay) * (k + 1) / n;
                Vector3 a = On(px, py), b = On(qx, qy), c = On(qx + inX, qy + inY), d = On(px + inX, py + inY);
                foreach (var v in new[] { a, b, c, a, c, d }) st.AddVertex(v);
            }
        }
    }
}
