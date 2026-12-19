using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// The ground (the regolith shader on a gently rolling plain, flat where the colony stands), the sky and the sun. The sun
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

    public void Build(Rect2 colonyXY)
    {
        BuildGround(colonyXY);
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

    void BuildGround(Rect2 colony)
    {
        // a 3 km plain (more for a big colony) of 30 m cells; flat over the colony and 60 m round it, low hills beyond
        var flat = colony.Grow(60f);
        float half = Mathf.Max(1500f, Mathf.Max(Mathf.Abs(flat.Position.X), Mathf.Abs(flat.End.X)) + 900f);
        float halfY = Mathf.Max(1500f, Mathf.Max(Mathf.Abs(flat.Position.Y), Mathf.Abs(flat.End.Y)) + 900f);
        float cx = flat.GetCenter().X, cy = flat.GetCenter().Y;
        const float cell = 30f;
        int nx = (int)(2 * half / cell), ny = (int)(2 * halfY / cell);
        var noise = new FastNoiseLite { Seed = 7, Frequency = 0.004f, FractalOctaves = 4 };
        var tint = new FastNoiseLite { Seed = 11, Frequency = 0.012f, FractalOctaves = 3 };
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 V(int i, int j, out Color c)
        {
            float x = cx - half + i * cell, y = cy - halfY + j * cell;
            float dx = Mathf.Max(0, Mathf.Max(flat.Position.X - x, x - flat.End.X));
            float dy = Mathf.Max(0, Mathf.Max(flat.Position.Y - y, y - flat.End.Y));
            float away = Mathf.Clamp(Mathf.Sqrt(dx * dx + dy * dy) / 400f, 0, 1);
            float h = noise.GetNoise2D(x, y) * 14f * away * away;
            float k = tint.GetNoise2D(x, y);
            c = k > 0 ? ViewStyle.Ground.Lerp(ViewStyle.TerrainRim, k * 0.6f) : ViewStyle.Ground.Lerp(ViewStyle.TerrainCraterFloor, -k * 0.7f);
            return new Vector3(x, h, -y);
        }
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                var a = V(i, j, out var ca); var b = V(i + 1, j, out var cb); var c = V(i + 1, j + 1, out var cc); var d = V(i, j + 1, out var cd);
                void P(Vector3 p, Color col) { st.SetColor(col); st.SetUV(Vector2.Zero); st.AddVertex(p); }
                P(a, ca); P(c, cc); P(b, cb);
                P(a, ca); P(d, cd); P(c, cc);
            }
        st.GenerateNormals();
        var mesh = st.Commit();
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/ground.gdshader") };
        mat.SetShaderParameter("rock_colour", ViewStyle.TerrainRock);
        mat.SetShaderParameter("haze_colour", ViewStyle.DaySkyHorizon);
        mat.SetShaderParameter("crack_colour", ViewStyle.TerrainCrack);
        mat.SetShaderParameter("tex_dusty", GD.Load<Texture2D>("res://art/world/ground_regolith_dusty_02.jpg"));
        mat.SetShaderParameter("tex_gravel", GD.Load<Texture2D>("res://art/world/ground_regolith_gravel_01.jpg"));
        mat.SetShaderParameter("tex_rocky", GD.Load<Texture2D>("res://art/world/ground_regolith_rocky_04.jpg"));
        mat.SetShaderParameter("tex_sparse", GD.Load<Texture2D>("res://art/world/ground_regolith_sparse_03.jpg"));
        mat.SetShaderParameter("ground_ref", new Vector3(ViewStyle.Ground.R, ViewStyle.Ground.G, ViewStyle.Ground.B));
        mat.SetShaderParameter("tile_m", ViewStyle.RegolithTileM);
        mat.SetShaderParameter("tex_gain", ViewStyle.RegolithGain);
        mat.SetShaderParameter("tex_on", 1f);
        mat.SetShaderParameter("frost_colour", ViewStyle.TerrainFrost);
        mat.SetShaderParameter("storm_dust", ViewStyle.StormHaze);
        AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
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
}
