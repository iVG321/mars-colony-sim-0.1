using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// The ground (the map's terrain, <see cref="TerrainLayer"/>: flat where the colony stands), the sky and the sun. The sun
/// stands where the snapshot says (elevation and azimuth from the sim's solar law); the view only chooses colours.
/// </summary>
public sealed partial class WorldLayer : Node3D
{
    DirectionalLight3D _sun = null!, _nightLight = null!;   // each fades as the other comes up; only one of them ever throws shadows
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
            ("night_zenith", ViewStyle.NightSkyZenith), ("night_storm_horizon", ViewStyle.NightStormHorizon), ("night_storm_zenith", ViewStyle.NightStormZenith), ("glow_colour", ViewStyle.SunsetGlow), ("sun_colour", ViewStyle.SunDisc), ("moon_colour", ViewStyle.MoonColour) })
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
            GlowEnabled = true, GlowIntensity = GlowClear, GlowBloom = 0.02f, GlowHdrThreshold = GlowFrom,
        };
        for (int k = 0; k < _glow.Length; k++) _glow[k] = env.GetGlowLevel(k);
        _env = new WorldEnvironment { Environment = env };
        AddChild(_env);
        _sun = new DirectionalLight3D
        {
            ShadowEnabled = true, LightColor = ViewStyle.DaySun, LightEnergy = ViewStyle.DayLightEnergy,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = 400f, DirectionalShadowFadeStart = ViewStyle.ShadowFadeFrom, DirectionalShadowBlendSplits = true, LightAngularDistance = ViewStyle.SunAngularDeg, ShadowBlur = ViewStyle.ShadowBlur,
            ShadowOpacity = ViewStyle.ShadowOpacity,
        };
        AddChild(_sun);
        _nightLight = (DirectionalLight3D)_sun.Duplicate();
        _nightLight.LightColor = ViewStyle.NightLight; _nightLight.ShadowEnabled = _nightLight.Visible = false;
        AddChild(_nightLight);
        _nightLight.LookAtFromPosition(NightWay * 100f, Vector3.Zero, Vector3.Up);
    }

    /// <summary>Haze that scales with the camera's distance (the old view's rule): the focus always sits behind the same thin veil.</summary>
    public void Haze(float cameraDistanceM)
    {
        var e = _env.Environment;
        e.FogDensity = ViewStyle.HazeAtFocusClear / Mathf.Max(20f, cameraDistanceM) * 0.5f * (1f + 6f * _dust) * Mathf.Lerp(1f, ViewStyle.NoonHaze, _high) * Mathf.Lerp(1f, ViewStyle.NightStormHaze, _murk);
        var c = e.FogLightColor.SrgbToLinear();
        RenderingServer.GlobalShaderParameterSet("veil", new Vector4(c.R, c.G, c.B, e.FogDensity));   // the lamps are drawn over the haze: they need to know what of the picture it is
    }

    float _dust;   // a dust storm's depth now: 0 clear, 1 no sun at all (1 - the snapshot's insolation scalar); a look only
    float _murk;   // a storm in the dark: its depth by night, 0 by day
    bool _reach = true;   // the ground in the picture is near enough for shadows
    float _high;   // a high sun in clear air: 0 at dawn, at dusk and in a storm, 1 through the middle of the day

    /// <summary>For --frame-times: what the light and the ground cost.</summary>
    public void Knobs(FrameTimes t)
    {
        var env = _env.Environment;
        t.Step("no shadows", () => { _sun.ShadowOpacity = _nightLight.ShadowOpacity = 0; _noShadows = true; }, () => { _noShadows = false; });
        t.Step("no corner shade", () => env.SsaoEnabled = false, () => env.SsaoEnabled = true);
        t.Step("no glow", () => env.GlowEnabled = false, () => env.GlowEnabled = true);
        t.Hide("no ground", Terrain);
    }

    /// <summary>The sun held in one place for the picture behind the start menu, whatever the time.</summary>
    public (float ElDeg, float AzDeg)? Posed;

    /// <summary>How far a metre of height throws its shadow now (m), at most eight.</summary>
    public float ShadowPerM => Key.GlobalBasis.Z is var up && up.Y > 0.02f ? Mathf.Min(8, new Vector2(up.X, up.Z).Length() / up.Y) : 8;

    /// <summary>What the sky alone throws on the ground now, linear.</summary>
    public Vector3 Fill { get { var e = _env.Environment; var c = e.AmbientLightColor.SrgbToLinear() * e.AmbientLightEnergy; return new(c.R, c.G, c.B); } }

    /// <summary>The shadows reach as far as the farthest ground in the picture and no further, so close in they stay sharp (a long shadow near the top of the screen used to fade as it was panned there). From where not even the nearest ground in the picture is within their
    /// longest reach the sun has none at all: every pixel would look for one in vain, a millisecond a frame. The corner shade goes once it is a few pixels wide: for it
    /// the card draws the ground twice.</summary>
    public void ShadowReach(Camera3D eye, float eyeHighM, float cameraDistanceM)
    {
        // the card measures it straight ahead, not along the line of sight: so all the ground along the picture's top edge is equally far
        float sin = Mathf.Clamp(eye.GlobalBasis.Z.Y, 0.05f, 1f), rise = sin - Mathf.Sqrt(1 - sin * sin) * Mathf.Tan(Mathf.DegToRad(eye.Fov) / 2), focus = eyeHighM / sin;
        float farthest = Mathf.Min(rise > 0.001f ? eyeHighM / rise : float.MaxValue, focus * ViewStyle.ShadowHorizonTimes);
        _sun.DirectionalShadowMaxDistance = _nightLight.DirectionalShadowMaxDistance = Mathf.Clamp(farthest * ViewStyle.ShadowPastView, 60f, ViewStyle.ShadowLongestM);
        float down = Mathf.Min(Mathf.Asin(Mathf.Clamp(eye.GlobalBasis.Z.Y, 0f, 1f)) + Mathf.DegToRad(eye.Fov) / 2, Mathf.Pi / 2);   // the steepest line of sight
        float nearest = eyeHighM / Mathf.Max(0.05f, Mathf.Sin(down)), most = _sun.DirectionalShadowMaxDistance;
        _reach = nearest < ViewStyle.ShadowLongestM;
        // the four maps share the ground in the picture, not the air before it: through the play view's long lens the first three lay in the air, and a thin pole's shadow in the last,
        // coarsest one shimmered as the sun went round
        float air = Mathf.Min(0.8f, 0.9f * nearest / most);   // a little nearer: what stands up from the ground
        // a flat view sees far: the first three maps stay with the ground close by, as sharp as they were, and the last takes all the rest
        float close = Mathf.Clamp(cameraDistanceM * ViewStyle.ShadowCloseBy / most, Mathf.Min(1, air + 0.05f), 1), flat = Mathf.SmoothStep(0.2f, 0.6f, 1 - close), end = Mathf.Lerp(1, close, flat);
        foreach (var light in new[] { _sun, _nightLight })
            (light.DirectionalShadowSplit1, light.DirectionalShadowSplit2, light.DirectionalShadowSplit3) =
                (Mathf.Lerp(air, end, ViewStyle.ShadowSplit1), Mathf.Lerp(air, end, Mathf.Lerp(ViewStyle.ShadowSplit2, ViewStyle.ShadowSplit2Far, flat)), Mathf.Lerp(air, end, Mathf.Lerp(ViewStyle.ShadowSplit3, ViewStyle.ShadowSplit3Far, flat)));
        Shadows();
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

    /// <summary>A new snapshot: where the sun and the storm are and how fast they go. The light itself is Turn's, every frame.</summary>
    public void Apply(ColonySnapshot s)
    {
        Track(s);
        Turn(s.TimeS);
    }

    /// <summary>The light that throws the shadows now: the sun till it is quite gone, then the night light.</summary>
    DirectionalLight3D Key => _sun.Visible ? _sun : _nightLight;
    bool _noShadows;
    static readonly Vector3 NightWay = Direction(ViewStyle.NightLightElevationDeg, Mathf.DegToRad(200f));

    void Shadows()
    {
        _sun.ShadowEnabled = _reach && !_noShadows && _sun.Visible;
        _nightLight.ShadowEnabled = _reach && !_noShadows && !_sun.Visible;
    }

    (float El, float Dust) _shone = (float.NaN, 0);

    /// <summary>The colours by the sun's height and the storm's depth (a look only), every frame they move. The light comes from a lower sun than
    /// the real one (the old game's rule, for the art target's long shadows): a floor plus a share of the real height, and what a low sun loses on
    /// flat ground the light makes up for part of the way, as an eye or a camera would, so an evening is golden and not black. At dusk the sun and
    /// the night light cross over, so the plain only ever gets darker; the night light throws no shadow till the sun's are gone, then they fade in.</summary>
    void Shine(float el, float dust)
    {
        if (Mathf.Abs(el - _shone.El) < 0.0005f && Mathf.Abs(dust - _shone.Dust) < 0.0002f) return;
        _shone = (el, dust);
        _dust = dust;
        float day = Mathf.SmoothStep(-7f, 5f, el);           // 0 night .. 1 day
        float low = 1f - Mathf.SmoothStep(4f, 26f, el);      // warm low sun
        float deep = 1f - Mathf.SmoothStep(-1f, 9f, el);     // the last light: the sun on the horizon
        Night = 1f - Mathf.SmoothStep(-5f, 7f, el);
        float dark = 1f - Mathf.Pow(1f - _dust, 1.5f);     // a storm's depth in the dark: a light haze has to count for more there, or the blue wins
        _murk = dark * (1f - day);
        _high = (1f - low) * (1f - Mathf.SmoothStep(0f, 0.5f, _dust));   // gone long before a storm is at its peak
        LowSun = low * day * (1f - _dust);
        var now = Terrain.SeatNow;   // by a high sun, a low one, at night, in a storm
        RenderingServer.GlobalShaderParameterSet("seat_now", Mathf.Lerp(Mathf.Lerp(now.Z, Mathf.Lerp(now.X, now.Y, low), day), now.W, _dust));
        Lamps = Mathf.Max(1f - Mathf.SmoothStep(-4f, 13f, el), 0.55f * Mathf.SmoothStep(0.25f, 0.7f, _dust));
        RenderingServer.GlobalShaderParameterSet("night", Lamps);   // the lamps: on before the sun is down, and in the dark of a dust storm
        RenderingServer.GlobalShaderParameterSet("murk", _murk);    // a storm in the dark: lamps have halos, blowing dust shines in their light
        Terrain.SetStorm(_dust);

        // the beam: the same light on the plain at noon and at five in the afternoon, a little less when the sun sits on the horizon
        // (light skims flat ground when it comes in low, so the lamp burns stronger for it: the plain keeps its brightness, the walls turn gold)
        float skim = Mathf.Pow(Mathf.Sin(Mathf.DegToRad(ViewStyle.VisualSunMaxDeg)) / Mathf.Sin(Mathf.DegToRad(Mathf.Max(VisualSun(el), 6f))), 0.6f);
        float beam = ViewStyle.DayLightEnergy * skim * Mathf.Lerp(1f, ViewStyle.LastLightBeam, deep), dim = Mathf.Lerp(1f, 0.25f, _dust);
        float sun = Mathf.SmoothStep(ViewStyle.SunGoneDeg, ViewStyle.SunFadesDeg, el);
        _sun.LightColor = ViewStyle.DaySun.Lerp(ViewStyle.NoonSun, _high).Lerp(ViewStyle.LowSun, low).Lerp(ViewStyle.EmberSun, deep * 0.5f).Lerp(ViewStyle.StormHaze, 0.6f * _dust);
        _sun.LightEnergy = beam * sun * dim;
        _sun.Visible = sun > 0f;
        // by night a faint blue sky light from high up so the base still reads, dull and brown through a storm
        float up = 1f - Mathf.SmoothStep(ViewStyle.SunGoneDeg, ViewStyle.NightLightFromDeg, el);
        _nightLight.LightColor = ViewStyle.NightLight.Lerp(ViewStyle.NightStormLight, dark);
        _nightLight.LightEnergy = NightSun * up * dim;
        _nightLight.Visible = up > 0f;
        // whose shadows, and how much of them: none at the moment they change over
        float shade = _sun.Visible ? sun : 1f - Mathf.SmoothStep(ViewStyle.SunGoneDeg - ViewStyle.NightShadowsInDeg, ViewStyle.SunGoneDeg, el);
        float full = ViewStyle.ShadowOpacity * (1f - ViewStyle.StormShadowFade * _dust);   // dust makes the light diffuse
        _sun.ShadowOpacity = full; _nightLight.ShadowOpacity = full * shade;
        RenderingServer.GlobalShaderParameterSet("shade_now", shade);
        Shadows();

        // the fill: the dusty sky by day, blue round a low sun (Mars's sunsets are), a clear dim blue at night, brown in a storm's dark
        var e = _env.Environment;
        var dayFill = ViewStyle.SkyFill.Lerp(ViewStyle.DuskFill, 0.9f * low).Lerp(ViewStyle.StormHaze, ViewStyle.StormAmbientTint * _dust);
        e.AmbientLightColor = ViewStyle.NightFill.Lerp(ViewStyle.NightStormFill, dark).Lerp(dayFill, day);
        e.AmbientLightEnergy = Mathf.Lerp(NightAmbient, ViewStyle.DayAmbientEnergy + ViewStyle.DuskAmbientBoost * low - ViewStyle.LastLightShade * deep, day);

        float airMass = 1f / Mathf.Max(Mathf.Sin(Mathf.DegToRad(Mathf.Max(el, 0f))), 0.04f);
        float seen = Mathf.SmoothStep(-1.5f, -0.5f, el) * Mathf.Exp(-(0.3f + 3f * _dust) * airMass * 0.25f);
        RenderingServer.GlobalShaderParameterSet("sky_now", new Vector4(day, low, _dust, seen));

        // the haze takes the horizon's colour, so the far ground melts into the sky
        var dayHorizon = ViewStyle.DaySkyHorizon.Lerp(ViewStyle.DuskSkyHorizon, low).Lerp(ViewStyle.StormSkyHorizon, _dust);
        e.FogLightColor = ViewStyle.NightSkyHorizon.Lerp(ViewStyle.NightStormHorizon, dark).Lerp(dayHorizon, day);
        e.FogSkyAffect = ViewStyle.HazeSkyAffectStorm * _dust;

        // dust in the dark scatters what shines: softer, wider halos round lamps and windows, with the light they have in clear air and no more
        float same = _glow.Sum() / ViewStyle.NightStormGlowLevels.Sum();
        for (int k = 0; k < _glow.Length; k++) e.SetGlowLevel(k, Mathf.Lerp(_glow[k], same * ViewStyle.NightStormGlowLevels[k], _murk));

        // the reflections are drawn again for each change of the sky's own numbers: once a few steps of the light, not every frame
        if (Mathf.Abs(day - _baked.X) + Mathf.Abs(low - _baked.Y) + Mathf.Abs(_dust - _baked.Z) < 0.01f) return;
        _baked = new(day, low, _dust);
        _sky.SetShaderParameter("baked", _baked);
    }

    const float GlowClear = 0.5f, GlowFrom = 1.1f;
    readonly float[] _glow = new float[7];
    Vector3 _baked = new(-9, 0, 0);

    static float VisualSun(float el) => Mathf.Min(ViewStyle.VisualSunFloorDeg + ViewStyle.VisualSunShare * Mathf.Max(el, -4f), ViewStyle.VisualSunMaxDeg);

    // where the sun stood in the newest snapshot, and how fast it goes (degrees a sim second, from the snapshot before)
    (double TimeS, double El, double Az, double Dust) _sunAt = (double.NaN, 0, 0, 0);
    double _elRate, _azRate, _dustRate;
    const double RateWithinS = 3600;   // two snapshots further apart than this say nothing about its pace (a load, a skip)

    void Track(ColonySnapshot s)
    {
        double dt = s.TimeS - _sunAt.TimeS, ins = 1;
        if (dt == 0) return;
        foreach (var st in s.Storms) ins = Math.Min(ins, st.Insolation);
        bool near = dt > 0 && dt < RateWithinS;   // false for the first one too
        _elRate = near ? (s.SunElevationDeg - _sunAt.El) / dt : 0;
        _azRate = near ? Math.IEEERemainder(s.SunAzimuthDeg - _sunAt.Az, 360) / dt : 0;
        _dustRate = near ? (1 - ins - _sunAt.Dust) / dt : 0;
        _sunAt = (s.TimeS, s.SunElevationDeg, s.SunAzimuthDeg, 1 - ins);
    }

    /// <summary>Every frame: the light, its colours and the sky as the sun and the storm are at this moment between two ticks, so long shadows glide
    /// and an evening falls without steps.</summary>
    public void Turn(double nowS)
    {
        double on = double.IsNaN(_sunAt.TimeS) ? 0 : nowS - _sunAt.TimeS;
        float el = Posed?.ElDeg ?? (float)(_sunAt.El + _elRate * on), az = Mathf.DegToRad(Posed?.AzDeg ?? (float)(_sunAt.Az + _azRate * on));
        Shine(el, (float)Math.Clamp(_sunAt.Dust + _dustRate * on, 0, 1));
        var toSun = Direction(VisualSun(el), az);
        _sun.LookAtFromPosition(toSun * 100f, Vector3.Zero, Vector3.Up);
        RenderingServer.GlobalShaderParameterSet("sky_sun", Direction(el, az));
        RenderingServer.GlobalShaderParameterSet("light_way", _sun.Visible ? toSun : NightWay);
        // what the ground throws back up: its own colour in the light that falls on it (the soil's, data/stones.json)
        Color a = _sun.LightColor.SrgbToLinear() * (_sun.LightEnergy * toSun.Y), b = _nightLight.LightColor.SrgbToLinear() * (_nightLight.LightEnergy * NightWay.Y);
        RenderingServer.GlobalShaderParameterSet("ground_throw", (Fill + new Vector3(a.R + b.R, a.G + b.G, a.B + b.B)) * Terrain.Soil);
        Color clear = ViewStyle.NightFill.SrgbToLinear() * NightAmbient, moon = ViewStyle.NightLight.SrgbToLinear() * (NightSun * NightWay.Y);
        RenderingServer.GlobalShaderParameterSet("ground_clear", new Vector3(clear.R + moon.R, clear.G + moon.G, clear.B + moon.B) * Terrain.Soil);   // the same on a clear night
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
        RenderingServer.GlobalShaderParameterAdd("shade_now", RenderingServer.GlobalShaderParameterType.Float, 1f);           // how much of its shadows there is: 0 as the sun's give way to the night light's
        RenderingServer.GlobalShaderParameterAdd("dust_blown", RenderingServer.GlobalShaderParameterType.Vec2, Vector2.Zero);
        RenderingServer.GlobalShaderParameterAdd("murk", RenderingServer.GlobalShaderParameterType.Float, 0f);
        RenderingServer.GlobalShaderParameterAdd("veil", RenderingServer.GlobalShaderParameterType.Vec4, Vector4.Zero);
        RenderingServer.GlobalShaderParameterAdd("ground_clear", RenderingServer.GlobalShaderParameterType.Vec3, Vector3.Zero);   // yard_light.gdshader
        RenderingServer.GlobalShaderParameterAdd("sky_now", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(1, 0, 0, 1));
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

    int _told = -1;
    public void Ground(IReadOnlyList<MarsColony.Data.GroundPatch> patches)
    {
        // a find near the base turns into ground a drill can stand on while the game runs
        if (_rims.GetParent() == null) AddChild(_rims);
        if (patches.Count == _told) return;
        _told = patches.Count;
        patches = patches.Where(p => p.Kind != "black_sand").ToList();   // white ground is ice; the sand has its own stain (ScoutLayer)
        if (patches.Count == _patches.Count) return;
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
