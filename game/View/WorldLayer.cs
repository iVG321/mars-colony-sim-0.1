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
    ProceduralSkyMaterial _sky = null!;

    // a readable night (the old game's 0.07 / 0.09 read as black on this plain): a blue sky light, still clearly night
    const float NightSun = 0.3f, NightAmbient = 0.6f;

    /// <summary>0 by day, 1 at night: for lit windows.</summary>
    public float Night { get; private set; }
    /// <summary>How deep a dust storm is now: 0 clear.</summary>
    public float Storm => _dust;

    /// <summary>The map's ground (World layer, drawn by <see cref="TerrainLayer"/>): the sim's own heights, rocks and craters.</summary>
    public TerrainLayer Terrain { get; private set; } = null!;

    public void Build(MarsColony.World.WorldMap map, MarsColony.World.Land land, IEnumerable<Rect2> footprints)
    {
        Terrain = new TerrainLayer();
        AddChild(Terrain);
        Terrain.Build(map, land, footprints);
        _sky = new ProceduralSkyMaterial
        {
            SkyTopColor = ViewStyle.DaySkyZenith, SkyHorizonColor = ViewStyle.DaySkyHorizon,
            GroundBottomColor = ViewStyle.Ground.Darkened(0.5f), GroundHorizonColor = ViewStyle.DaySkyHorizon,
            SunAngleMax = 8f, SunCurve = 0.08f,
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = ViewStyle.DayAmbientEnergy,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = ViewStyle.TonemapWhite,
            SsaoEnabled = true, SsaoRadius = ViewStyle.SsaoRadiusM, SsaoIntensity = ViewStyle.SsaoIntensity,
            FogEnabled = true, FogLightColor = ViewStyle.DaySkyHorizon, FogDensity = 0.0012f, FogSkyAffect = 0.2f,
            GlowEnabled = true, GlowIntensity = 0.6f, GlowBloom = 0.05f,
        };
        _env = new WorldEnvironment { Environment = env };
        AddChild(_env);
        _sun = new DirectionalLight3D
        {
            ShadowEnabled = true, LightColor = ViewStyle.DaySun, LightEnergy = ViewStyle.DayLightEnergy,
            DirectionalShadowMaxDistance = 400f, LightAngularDistance = ViewStyle.SunAngularDeg, ShadowBlur = ViewStyle.ShadowBlur,
            ShadowOpacity = ViewStyle.ShadowOpacity,
        };
        AddChild(_sun);
    }

    /// <summary>Haze that scales with the camera's distance (the old view's rule): the focus always sits behind the same thin veil.</summary>
    public void Haze(float cameraDistanceM) => _env.Environment.FogDensity = ViewStyle.HazeAtFocusClear / Mathf.Max(20f, cameraDistanceM) * 0.5f * (1f + 6f * _dust);

    float _dust;   // a dust storm's depth now: 0 clear, 1 no sun at all (1 - the snapshot's insolation scalar); a look only

    /// <summary>The sun from the snapshot; colours by its height (a look only).</summary>
    public void Apply(ColonySnapshot s)
    {
        float el = (float)s.SunElevationDeg, az = Mathf.DegToRad((float)s.SunAzimuthDeg);
        float day = Mathf.SmoothStep(-6f, 8f, el);          // 0 night .. 1 day
        float low = 1f - Mathf.SmoothStep(5f, 30f, el);      // warm low sun
        Night = 1f - Mathf.SmoothStep(-4f, 6f, el);
        // the light: the sun by day; by night a faint blue sky light from high up so the base still reads
        float lightEl = Mathf.DegToRad(day > 0.02f ? Mathf.Max(el, ViewStyle.MinLightElevationDeg) : ViewStyle.NightLightElevationDeg);
        float lightAz = day > 0.02f ? az : Mathf.DegToRad(200f);
        var toSun = new Vector3(Mathf.Sin(lightAz) * Mathf.Cos(lightEl), Mathf.Sin(lightEl), -Mathf.Cos(lightAz) * Mathf.Cos(lightEl));
        _sun.LookAtFromPosition(toSun * 100f, Vector3.Zero, Mathf.Abs(toSun.Y) > 0.99f ? Vector3.Forward : Vector3.Up);
        _sun.LightColor = ViewStyle.NightLight.Lerp(ViewStyle.DaySun.Lerp(ViewStyle.LowSun, low * ViewStyle.LowSunFraction), day);
        _sun.LightEnergy = Mathf.Lerp(NightSun, ViewStyle.DayLightEnergy, day);
        // a dust storm: the beam fades into a brown glow, the sky and the haze go the colour of the dust
        float ins = 1f;
        foreach (var st in s.Storms) ins = Mathf.Min(ins, (float)st.Insolation);
        _dust = 1f - ins;
        Terrain.SetStorm(_dust);
        _sun.LightEnergy *= Mathf.Lerp(1f, 0.25f, _dust);
        _sun.LightColor = _sun.LightColor.Lerp(ViewStyle.StormHaze, 0.6f * _dust);
        var e = _env.Environment;
        e.AmbientLightEnergy = Mathf.Lerp(NightAmbient, ViewStyle.DayAmbientEnergy, day) + ViewStyle.DuskAmbientBoost * low * day;
        var horizon = new Color(0.1f, 0.09f, 0.14f).Lerp(ViewStyle.DuskSkyHorizon.Lerp(ViewStyle.DaySkyHorizon, 1 - low), day);
        var zenith = ViewStyle.NightSkyZenith.Lerp(ViewStyle.DuskSkyZenith.Lerp(ViewStyle.DaySkyZenith, 1 - low), day);
        horizon = horizon.Lerp(ViewStyle.StormHaze * Mathf.Lerp(0.15f, 0.8f, day), 0.85f * _dust);
        zenith = zenith.Lerp(ViewStyle.StormHaze * Mathf.Lerp(0.1f, 0.6f, day), 0.8f * _dust);
        _sky.SkyHorizonColor = horizon; _sky.SkyTopColor = zenith; _sky.GroundHorizonColor = horizon;
        _sky.GroundBottomColor = ViewStyle.Ground.Darkened(0.5f) * Mathf.Lerp(0.1f, 1f, day);
        e.FogLightColor = horizon;
    }

    /// <summary>The map's ground patches (shallow icy ground): a frosty pale sheet on the ground with a darker rim and a scatter of ice
    /// flecks, so the player sees where an ice drill may stand. Drawn once: the patches never change during a run.</summary>
    public void Ground(IReadOnlyList<MarsColony.Data.GroundPatch> patches)
    {
        if (patches.Count == 0) return;
        var sheet = new StandardMaterial3D { AlbedoColor = ViewStyle.IcyGround, Roughness = 0.75f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        var rim = new StandardMaterial3D { AlbedoColor = ViewStyle.IcyGroundRim, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var fleck = new StandardMaterial3D { AlbedoColor = ViewStyle.IcyFleck, Roughness = 0.35f };
        var rng = new RandomNumberGenerator { Seed = 21 };
        foreach (var g in patches)
        {
            float w = (float)g.W, d = (float)g.D, x = (float)g.X, z = -(float)g.Y;
            AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(w, d) }, MaterialOverride = sheet, Position = new Vector3(x, 0.025f, z),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            const float t = 0.35f;   // the rim: four thin strips just inside the edge
            foreach (var (sx, sz, ox, oz) in new[] { (w, t, 0f, d / 2 - t / 2), (w, t, 0f, -d / 2 + t / 2), (t, d, w / 2 - t / 2, 0f), (t, d, -w / 2 + t / 2, 0f) })
                AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(sx, sz) }, MaterialOverride = rim, Position = new Vector3(x + ox, 0.03f, z + oz),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            // ice flecks: low pale lumps, about one per 3 m2, merged into one mesh
            var parts = new List<(Mesh, Transform3D, Color)>();
            var lump = new SphereMesh { Radius = 0.5f, Height = 0.3f, RadialSegments = 6, Rings = 3 };
            int n = (int)(w * d / 3);
            for (int i = 0; i < n; i++)
            {
                float px = x + rng.RandfRange(-w / 2 + 0.6f, w / 2 - 0.6f), pz = z + rng.RandfRange(-d / 2 + 0.6f, d / 2 - 0.6f), r = rng.RandfRange(0.2f, 0.6f);
                parts.Add((lump, new Transform3D(Basis.FromScale(new Vector3(r, r * 0.4f, r * rng.RandfRange(0.6f, 1.2f))), new Vector3(px, 0.02f, pz)), ViewStyle.IcyFleck));
            }
            if (parts.Count > 0) AddChild(new MeshInstance3D { Mesh = MeshMerge.Build(parts), MaterialOverride = fleck, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }
}
