namespace MarsColony.Game.View;

/// The Martian sky, sun and haze (V2 Spec 4), display only.
public partial class SkyView : Node3D
{
    private DirectionalLight3D _sun = null!;
    private Godot.Environment _env = null!;
    private ShaderMaterial _sky = null!;
    private float _day;
    private double _skyTimeS = double.NaN;
    private float _storm, _lit, _tauRatio = 1f;
    private Color _haze = ViewStyle.NightSkyHorizon;
    private float _cameraDistanceM = 450f;

    public float ShadowRangeM
    {
        set => _sun.DirectionalShadowMaxDistance = value;
    }

    public float Night { get; private set; }

    public float CameraDistanceM
    {
        set
        {
            _cameraDistanceM = value;
            UpdateHaze();
        }
    }

    public override void _Ready()
    {
        _sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-55, -35, 0), LightEnergy = 1.1f, ShadowEnabled = true, ShadowOpacity = ViewStyle.ShadowOpacity,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowSplit1 = ViewStyle.ShadowSplit1, DirectionalShadowSplit2 = ViewStyle.ShadowSplit2, DirectionalShadowSplit3 = ViewStyle.ShadowSplit3,
            LightAngularDistance = ViewStyle.SunAngularDeg, ShadowBlur = ViewStyle.ShadowBlur,   // soft shadows (look pass)
        };
        AddChild(_sun);
        _sky = new ShaderMaterial { Shader = new Shader { Code = SkyShader } };
        _sky.SetShaderParameter(Names.Of("day_horizon"), ViewStyle.DaySkyHorizon);
        _sky.SetShaderParameter(Names.Of("day_zenith"), ViewStyle.DaySkyZenith);
        _sky.SetShaderParameter(Names.Of("dusk_horizon"), ViewStyle.DuskSkyHorizon);
        _sky.SetShaderParameter(Names.Of("dusk_zenith"), ViewStyle.DuskSkyZenith);
        _sky.SetShaderParameter(Names.Of("storm_horizon"), ViewStyle.StormSkyHorizon);
        _sky.SetShaderParameter(Names.Of("storm_zenith"), ViewStyle.StormSkyZenith);
        _sky.SetShaderParameter(Names.Of("night_horizon"), ViewStyle.NightSkyHorizon);
        _sky.SetShaderParameter(Names.Of("night_zenith"), ViewStyle.NightSkyZenith);
        _sky.SetShaderParameter(Names.Of("glow_colour"), ViewStyle.SunsetGlow);
        _sky.SetShaderParameter(Names.Of("sun_colour"), ViewStyle.SunDisc);
        _sky.SetShaderParameter(Names.Of("moon_colour"), ViewStyle.MoonColour);
        _sky.SetShaderParameter(Names.Of("sun_radius"), Mathf.DegToRad(ViewStyle.SunDiscDeg / 2));
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky, RadianceSize = Sky.RadianceSizeEnum.Size32, ProcessMode = Sky.ProcessModeEnum.Realtime },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = ViewStyle.SkyFill,
            AmbientLightEnergy = 0.45f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Exponential,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapWhite = ViewStyle.TonemapWhite,
            SsaoEnabled = ViewStyle.SsaoOn,
            SsaoRadius = ViewStyle.SsaoRadiusM,
            SsaoIntensity = ViewStyle.SsaoIntensity,
        };
        AddChild(new WorldEnvironment { Environment = _env });
    }

    public void SetSky(double sunlightWm2, double sunElevationDeg, double sunAzimuthDeg, double latitudeDeg,
        double tau, double clearTau, double peakTau, double timeS)
    {
        float target = Mathf.Clamp((float)(sunlightWm2 / ViewStyle.FullDaylightWm2), 0f, 1f);
        double dtH = (timeS - _skyTimeS) / 3600;
        _day = double.IsNaN(_skyTimeS) || dtH < 0 || dtH > 6 * ViewStyle.TwilightH // first frame, restart or skip
            ? target : Mathf.Max(target, _day * (float)Math.Exp(-dtH / ViewStyle.TwilightH));
        _skyTimeS = timeS;
        float day = _day, lit = Mathf.Sqrt(day);
        float dusk = Mathf.SmoothStep(0f, ViewStyle.DuskBlend, lit); // 0 at night, 1 once the sun is up properly
        float low = 1f - Mathf.Clamp(day / ViewStyle.LowSunFraction, 0f, 1f); // 1 at dawn and dusk, 0 by mid-morning
        float storm = peakTau > clearTau ? Mathf.Clamp((float)((tau - clearTau) / (peakTau - clearTau)), 0f, 1f) : 0f;
        _storm = storm;
        _lit = lit;
        _tauRatio = (float)(tau / clearTau);

        // The light: from the sun, kept a few degrees up so the low sun still lights the ground, and swung overhead
        // as the night light takes over (its direction doesn't matter much: no shadows at night).
        var toSun = Direction(sunElevationDeg, sunAzimuthDeg);
        float sunUp = Mathf.SmoothStep(-1f, 0f, (float)sunElevationDeg); // 0 at night, 1 from sunrise on
        float swing = Mathf.Max(dusk, sunUp);
        // world graphics 2: the light comes from a lower visual sun than the real one (the target's long shadows): a floor plus a share of the
        // real elevation, capped, so a noon sun still throws a shadow longer than the module is tall
        float visualSun = Mathf.Min(ViewStyle.VisualSunFloorDeg + ViewStyle.VisualSunShare * (float)sunElevationDeg, ViewStyle.VisualSunMaxDeg);
        float lightElevation = Mathf.Lerp(ViewStyle.NightLightElevationDeg, Mathf.Max(visualSun, ViewStyle.MinLightElevationDeg), swing);
        var toLight = Direction(lightElevation, sunAzimuthDeg);
        _sun.Basis = Basis.LookingAt(-toLight, Mathf.Abs(toLight.Y) > 0.999f ? Vector3.Forward : Vector3.Up);
        _sun.LightColor = ViewStyle.NightLight.Lerp(ViewStyle.DaySun.Lerp(ViewStyle.LowSun, low).Lerp(ViewStyle.StormHaze, ViewStyle.StormSunTint * storm), dusk); // a brown light in dust
        _sun.LightEnergy = ViewStyle.NightLightEnergy + (ViewStyle.DayLightEnergy - ViewStyle.NightLightEnergy) * lit;
        _sun.ShadowEnabled = lit > 0.05f && !ViewStyle.ShadowsOff;
        _sun.ShadowOpacity = ViewStyle.ShadowOpacity * (1f - ViewStyle.StormShadowFade * storm); // dust makes the light diffuse
        // the fill: warm butterscotch by day, blue while the sun is low (the twilight sky round it), a dim blue-grey at night
        var dayFill = ViewStyle.SkyFill.Lerp(ViewStyle.DuskFill, low).Lerp(ViewStyle.StormHaze, storm * ViewStyle.StormAmbientTint);
        _env.AmbientLightColor = ViewStyle.NightLight.Lerp(dayFill, dusk);
        _env.AmbientLightEnergy = ViewStyle.NightAmbientEnergy + (ViewStyle.DayAmbientEnergy - ViewStyle.NightAmbientEnergy) * lit
            + ViewStyle.DuskAmbientBoost * low * dusk * (1f - storm);
        Night = 1f - lit;
        HullLook.Sky(lit, low, storm);   // world graphics 3: the hulls' one static reflection map follows the sky's light

        // The sun's disc fades with the dust along the line of sight (about τ / sin(elevation) of it)
        float airMass = 1f / Mathf.Max(Mathf.Sin(Mathf.DegToRad((float)sunElevationDeg)), 0.04f);
        float discVisible = sunElevationDeg > -1 ? Mathf.Exp(-(float)tau * airMass * ViewStyle.SunDiscExtinction) : 0f;
        _sky.SetShaderParameter(Names.Of("sun_dir"), toSun);
        _sky.SetShaderParameter(Names.Of("sun_visible"), discVisible);
        _sky.SetShaderParameter(Names.Of("lit"), lit);
        _sky.SetShaderParameter(Names.Of("low"), low);
        _sky.SetShaderParameter(Names.Of("storm"), storm);

        // Stars turn about the celestial pole (north, at the latitude's elevation) once a sidereal day
        float lat = Mathf.DegToRad((float)latitudeDeg);
        var pole = new Vector3(0, Mathf.Sin(lat), -Mathf.Cos(lat));
        double turn = Math.Tau * (timeS / ViewStyle.MarsSiderealDayS % 1.0);
        _sky.SetShaderParameter(Names.Of("star_turn"), new Basis(pole, (float)turn));

        // Phobos and Deimos: circular equatorial orbits seen from the site
        var (phobos, phobosRadius) = Moon(lat, ViewStyle.PhobosOrbitKm, ViewStyle.PhobosPeriodS, ViewStyle.PhobosDiameterKm, ViewStyle.PhobosPhaseRad, timeS);
        var (deimos, deimosRadius) = Moon(lat, ViewStyle.DeimosOrbitKm, ViewStyle.DeimosPeriodS, ViewStyle.DeimosDiameterKm, ViewStyle.DeimosPhaseRad, timeS);
        _sky.SetShaderParameter(Names.Of("phobos_dir"), phobos);
        _sky.SetShaderParameter(Names.Of("phobos_radius"), Mathf.Max(phobosRadius, Mathf.DegToRad(ViewStyle.MoonMinDeg)));
        _sky.SetShaderParameter(Names.Of("deimos_dir"), deimos);
        _sky.SetShaderParameter(Names.Of("deimos_radius"), Mathf.Max(deimosRadius, Mathf.DegToRad(ViewStyle.MoonMinDeg)));

        // The haze takes the horizon's colour, so the far ground melts into the sky
        var dayHorizon = ViewStyle.DaySkyHorizon.Lerp(ViewStyle.DuskSkyHorizon, low).Lerp(ViewStyle.StormSkyHorizon, storm);
        _haze = ViewStyle.NightSkyHorizon.Lerp(dayHorizon, lit);
        UpdateHaze();
    }

    private void UpdateHaze()
    {
        float atFocus = ViewStyle.HazeAtFocusClear * Mathf.Pow(Mathf.Max(_tauRatio, 1f), ViewStyle.HazeTauPower);
        _env.FogDensity = atFocus / Mathf.Max(_cameraDistanceM, 1f);
        _env.FogLightColor = _haze;
        _env.FogLightEnergy = 1f;
        _env.FogSkyAffect = ViewStyle.HazeSkyAffectStorm * _storm;
    }

    private static Vector3 Direction(double elevationDeg, double azimuthDeg)
    {
        float el = Mathf.DegToRad((float)elevationDeg), az = Mathf.DegToRad((float)azimuthDeg);
        return new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), -Mathf.Cos(el) * Mathf.Cos(az));
    }

    private static (Vector3 Direction, float RadiusRad) Moon(float latRad, double orbitKm, double periodS, double diameterKm, double phaseRad, double timeS)
    {
        double rate = Math.Tau / periodS - Math.Tau / ViewStyle.MarsSiderealDayS; // relative to the ground, eastwards
        double theta = phaseRad + rate * timeS;
        double r = ViewStyle.MarsRadiusKm;
        // Mars-fixed frame: x through the site's meridian on the equator, y east, z north
        double x = orbitKm * Math.Cos(theta) - r * Math.Cos(latRad), y = orbitKm * Math.Sin(theta), z = -r * Math.Sin(latRad);
        double up = x * Math.Cos(latRad) + z * Math.Sin(latRad), north = -x * Math.Sin(latRad) + z * Math.Cos(latRad), east = y;
        double dist = Math.Sqrt(x * x + y * y + z * z);
        var dir = new Vector3((float)(east / dist), (float)(up / dist), (float)(-north / dist));
        return (dir, (float)Math.Atan(diameterKm / 2 / dist));
    }

    private const string SkyShader = """
        shader_type sky;

        uniform vec3 day_horizon : source_color;
        uniform vec3 day_zenith : source_color;
        uniform vec3 dusk_horizon : source_color;
        uniform vec3 dusk_zenith : source_color;
        uniform vec3 storm_horizon : source_color;
        uniform vec3 storm_zenith : source_color;
        uniform vec3 night_horizon : source_color;
        uniform vec3 night_zenith : source_color;
        uniform vec3 glow_colour : source_color;
        uniform vec3 sun_colour : source_color;
        uniform vec3 moon_colour : source_color;
        uniform vec3 sun_dir = vec3(0.0, 1.0, 0.0);
        uniform float sun_radius = 0.003;
        uniform float sun_visible = 1.0;
        uniform float lit = 1.0;
        uniform float low = 0.0;
        uniform float storm = 0.0;
        uniform mat3 star_turn = mat3(1.0);
        uniform vec3 phobos_dir = vec3(0.0, -1.0, 0.0);
        uniform float phobos_radius = 0.002;
        uniform vec3 deimos_dir = vec3(0.0, -1.0, 0.0);
        uniform float deimos_radius = 0.0005;

        float hash(vec3 p) {
            p = fract(p * vec3(443.897, 441.423, 437.195));
            p += dot(p, p.yzx + 19.19);
            return fract((p.x + p.y) * p.z);
        }

        // A moon's disc, lit on the side facing the sun (a faint ashen light on the dark side)
        vec3 moon(vec3 d, vec3 dir, float radius, float px) {
            if (dir.y < -0.02) return vec3(0.0);
            float ang = acos(clamp(dot(d, dir), -1.0, 1.0));
            float edge = 1.0 - smoothstep(radius - px, radius + px, ang);
            if (edge <= 0.0) return vec3(0.0);
            vec3 off = (d - dir * dot(d, dir)) / max(radius, 1e-6);
            float rr = min(dot(off, off), 1.0);
            vec3 n = normalize(-dir * sqrt(1.0 - rr) + off);
            float light = max(dot(n, sun_dir), 0.0) * 0.9 + 0.06;
            return moon_colour * light * edge;
        }

        void sky() {
            vec3 d = EYEDIR;
            float h = clamp(d.y, 0.0, 1.0);
            float toward_horizon = pow(1.0 - h, 2.5);

            // Base sky: day (deepening towards dusk), dust, night
            vec3 day_sky = mix(mix(day_zenith, day_horizon, toward_horizon), mix(dusk_zenith, dusk_horizon, toward_horizon), low);
            day_sky = mix(day_sky, mix(storm_zenith, storm_horizon, pow(1.0 - h, 1.5)), storm);
            vec3 night_sky = mix(night_zenith, night_horizon, toward_horizon);
            vec3 col = mix(night_sky, day_sky, lit);

            if (!AT_CUBEMAP_PASS) {
            float cos_sun = dot(d, sun_dir);
            float ang = acos(clamp(cos_sun, -1.0, 1.0));
            float s = sun_dir.y;

            // Blue glow around the sun when it is near the horizon: the fine dust scatters blue light forwards
            float near_horizon = smoothstep(-0.28, -0.02, s) * (1.0 - smoothstep(0.10, 0.40, s));
            float glow = 0.85 * exp(-ang / 0.22) + 0.7 * exp(-ang / 0.06);
            col += glow_colour * glow * near_horizon * (1.0 - storm);
            // A soft, warm aureole in the day (wider and dimmer in dust)
            col += sun_colour * (0.35 * exp(-ang / 0.05) + 0.15 * exp(-ang / 0.3)) * sun_visible * lit * (1.0 - near_horizon * 0.6);

            // The sun's disc (about two-thirds of its size from Earth)
            float px = max(fwidth(ang), 1e-5);
            float disc = 1.0 - smoothstep(sun_radius - px, sun_radius + px, ang);
            col += sun_colour * disc * sun_visible * 8.0;

            // Night: stars, Phobos and Deimos, all hidden by daylight and dust; nothing below the horizon
            float dark = (1.0 - lit) * (1.0 - lit) * (1.0 - storm) * smoothstep(0.0, 0.015, d.y);
            if (dark > 0.001) {
                vec3 sd = star_turn * d * 260.0;
                vec3 cell = floor(sd);
                float r = hash(cell);
                if (r > 0.991) {
                    vec3 centre = cell + 0.5 + (vec3(hash(cell + 1.7), hash(cell + 3.1), hash(cell + 5.3)) - 0.5) * 0.6;
                    float dist = length(sd - centre);
                    float bright = pow((r - 0.991) / 0.009, 4.0) * 2.5 + 0.25;
                    float tint = hash(cell + 9.7);
                    vec3 star = mix(vec3(1.0, 0.85, 0.7), vec3(0.75, 0.85, 1.0), tint);
                    col += star * bright * (1.0 - smoothstep(0.1, 0.3, dist)) * dark;
                }
            }
            float moons = max(1.0 - lit * 0.8, 0.0) * (1.0 - storm) * smoothstep(-0.002, 0.004, d.y);
            col += (moon(d, phobos_dir, phobos_radius, px) + moon(d, deimos_dir, deimos_radius, px) * 1.4) * moons;
            }

            COLOR = col;
        }
        """;
}
