using MarsColony.Snapshot;
using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// Dust devils on the plains round the base on calm afternoons (moving day, 12-22: the old game's, its numbers in ViewStyle.DustDevil*).
/// A look only: nothing in the sim knows of them. Which ones a sol has comes from the map's seed and the sol, so a loaded game shows the
/// same ones. None while a storm has the sky. At most a handful of nodes, and only while one is up.
/// </summary>
public sealed partial class DustDevils : Node3D
{
    sealed record Devil(double StartS, double LifeS, double X, double Y, double Vx, double Vy, float HeightM, float WidthM, float Spin);

    static readonly StringName FadeName = "fade", SpinName = "spin";
    readonly List<MeshInstance3D> _pool = new();
    List<Devil> _today = new();
    long _sol = long.MinValue;
    ulong _seed;
    float _halfX, _halfY;
    double _clock;   // game seconds in a real one at 1x: a devil's life and pace are what the player sees
    ShaderMaterial _material = null!;

    public void Build(WorldMap map, double gameSPerRealS)
    {
        _clock = gameSPerRealS;
        _seed = map.Seed ^ ViewStyle.DustDevilSeed;
        _halfX = (float)map.WidthM / 2 - 50; _halfY = (float)map.DepthM / 2 - 50;
        _material = new ShaderMaterial { Shader = new Shader { Code = Funnel } };
        _material.SetShaderParameter("dust", ViewStyle.DustDevil);
    }

    /// <summary>Every frame, so they drift smoothly (a tick is a minute: up to 100 m). The ones up at time timeS; storm: how deep a dust storm is (0 clear), night: 0 by day.</summary>
    public void Show(double timeS, double solS, double localHour, float storm, float night)
    {
        int used = 0;
        if (storm < ViewStyle.DustDevilMaxStorm && night < 0.5f)
        {
            // the local day, so "afternoon" is the sun's and not the landing's
            double midnight = timeS - localHour / 24 * solS;
            long sol = (long)Math.Round(midnight / solS);
            if (sol != _sol) { _sol = sol; _today = Draw(sol, solS); }
            foreach (var d in _today)
            {
                double age = timeS - midnight - d.StartS;
                if (age < 0 || age > d.LifeS) continue;
                double drift = age - d.LifeS / 2;   // its track is centred on where it was drawn
                double x = d.X + d.Vx * drift, y = d.Y + d.Vy * drift;
                float fade = Mathf.Min(1f, (float)(Math.Min(age, d.LifeS - age) / (0.12 * d.LifeS)));
                var mesh = Get(used++);
                mesh.Visible = true;
                mesh.Position = new Vector3((float)x, OnLand.At(x, y), -(float)y);
                mesh.Scale = new Vector3(d.WidthM, d.HeightM, d.WidthM);
                mesh.SetInstanceShaderParameter(FadeName, fade * (1f - storm / ViewStyle.DustDevilMaxStorm));
                mesh.SetInstanceShaderParameter(SpinName, d.Spin);
            }
        }
        for (int i = used; i < _pool.Count; i++) _pool[i].Visible = false;
    }

    MeshInstance3D Get(int i)
    {
        while (_pool.Count <= i)
        {
            // a unit column standing on the ground; the shader tapers it into a funnel
            var m = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 1f, RadialSegments = 24, Rings = 8, CapTop = false, CapBottom = false },
                MaterialOverride = _material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new Vector3(-1f, -0.5f, -1f), new Vector3(2f, 2f, 2f)),   // the shader moves and widens the column
            };
            AddChild(m);
            _pool.Add(m);
        }
        return _pool[i];
    }

    List<Devil> Draw(long sol, double solS)
    {
        var list = new List<Devil>();
        var rng = new RandomNumberGenerator { Seed = unchecked(_seed + (ulong)sol * 0x9E3779B97F4A7C15UL) };
        double U(double a, double b) => a + (b - a) * rng.Randf();
        int n = rng.RandiRange(0, ViewStyle.DustDevilsPerSolMax);
        for (int i = 0; i < n; i++)
        {
            double start = U(ViewStyle.DustDevilFromSol, ViewStyle.DustDevilToSol) * solS, life = U(ViewStyle.DustDevilMinLifeS, ViewStyle.DustDevilMaxLifeS) * _clock;
            double bearing = U(0, Math.Tau), dist = U(ViewStyle.DustDevilMinDistM, ViewStyle.DustDevilMaxDistM);
            double x = Math.Clamp(Math.Cos(bearing) * dist, -_halfX, _halfX), y = Math.Clamp(Math.Sin(bearing) * dist, -_halfY, _halfY);
            double heading = U(0, Math.Tau), speed = U(ViewStyle.DustDevilMinSpeedMps, ViewStyle.DustDevilMaxSpeedMps) / _clock;
            float height = (float)U(ViewStyle.DustDevilMinHeightM, ViewStyle.DustDevilMaxHeightM), width = (float)U(0.06, 0.12) * height;
            list.Add(new Devil(start, life, x, y, Math.Cos(heading) * speed, Math.Sin(heading) * speed, height, width, rng.Randf() < 0.5f ? -1f : 1f));
        }
        return list;
    }

    const string Funnel = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;

        uniform vec3 dust : source_color;
        instance uniform float fade = 1.0;
        instance uniform float spin = 1.0;

        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
        }

        varying float v_height;
        void vertex() {
            v_height = VERTEX.y + 0.5; // 0 at the ground, 1 at the top
            VERTEX.y = v_height; // the base on the ground
            VERTEX.xz *= mix(0.12, 0.8, v_height * v_height); // narrow at the ground, flaring towards the top
            // a gentle sway, more at the top
            VERTEX.x += sin(TIME * 0.7 + v_height * 2.5) * 0.25 * v_height;
            VERTEX.z += cos(TIME * 0.6 + v_height * 2.0) * 0.25 * v_height;
        }

        void fragment() {
            vec2 p = vec2(UV.x * 6.0 + spin * TIME * 0.9 - v_height * 3.0, v_height * 5.0 - TIME * 0.6);
            float n = noise(p) * 0.65 + noise(p * 2.7) * 0.35;
            float facing = abs(dot(normalize(NORMAL), normalize(VIEW)));
            float column = smoothstep(0.0, 0.12, v_height) * (1.0 - smoothstep(0.25, 1.0, v_height));
            float a = (0.2 + 0.8 * n) * facing * facing * column * 0.7 * fade;
            ALBEDO = dust * (0.85 + 0.3 * n);
            ALPHA = clamp(a, 0.0, 1.0);
        }
        """;
}
