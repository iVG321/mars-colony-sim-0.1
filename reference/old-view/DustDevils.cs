using MarsColony.Core.Rng;
using MarsColony.Core.World;

namespace MarsColony.Game.View;

/// Dust devils (V2 Spec 4): occasional cosmetic vortices on the plains around the base on calm afternoons.
public partial class DustDevils : Node3D
{
    private sealed record Devil(double StartS, double LifeS, double X, double Y, double VxMps, double VyMps, float HeightM, float WidthM, float Spin);

    private readonly List<MeshInstance3D> _pool = [];
    private readonly Dictionary<long, List<Devil>> _bySol = new();
    private Terrain _terrain = null!;
    private ulong _seed;
    private double _solS;
    private ShaderMaterial _material = null!;

    public void Build(Terrain terrain, ulong runSeed, double solS)
    {
        _terrain = terrain;
        _seed = runSeed ^ ViewStyle.DustDevilSeed;
        _solS = solS;
        var w = terrain.World;
        Position = new Vector3(-(float)w.ZoneXM, 0, -(float)w.ZoneYM); // map coordinates, like the terrain
        _material = new ShaderMaterial { Shader = new Shader { Code = DevilShader } };
        _material.SetShaderParameter(Names.Of("dust"), ViewStyle.DustDevil);
    }

    public void Show(double timeS, float storm, float lit)
    {
        int used = 0;
        if (storm < ViewStyle.DustDevilMaxStorm && lit > 0.3f)
        {
            long sol = (long)Math.Floor(timeS / _solS);
            foreach (var d in DevilsOf(sol))
            {
                double age = timeS - d.StartS;
                if (age < 0 || age > d.LifeS) continue;
                double drift = age - d.LifeS / 2; // the track is centred on where the devil was placed
                double x = d.X + d.VxMps * drift, y = d.Y + d.VyMps * drift;
                float fade = Mathf.Min(1f, (float)Math.Min(age, d.LifeS - age) / (float)(0.12 * d.LifeS));
                var mesh = Get(used++);
                mesh.Visible = true;
                mesh.Position = new Vector3((float)x, ViewGround.AtWorld(x, y), (float)y);
                mesh.Scale = new Vector3(d.WidthM, d.HeightM, d.WidthM);
                mesh.SetInstanceShaderParameter(Names.Of("fade"), fade * (1f - storm / ViewStyle.DustDevilMaxStorm));
                mesh.SetInstanceShaderParameter(Names.Of("spin"), d.Spin);
            }
        }
        for (int i = used; i < _pool.Count; i++) _pool[i].Visible = false;
    }

    private MeshInstance3D Get(int i)
    {
        while (_pool.Count <= i)
        {
            // a unit column 1 m tall standing on the ground; the shader tapers it into a funnel, scaled per devil
            var m = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 1f, RadialSegments = 24, Rings = 8, CapTop = false, CapBottom = false },
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new Vector3(-1f, -0.5f, -1f), new Vector3(2f, 2f, 2f)), // the shader moves and widens the column
            };
            AddChild(m);
            _pool.Add(m);
        }
        return _pool[i];
    }

    private List<Devil> DevilsOf(long sol)
    {
        if (_bySol.TryGetValue(sol, out var list)) return list;
        if (_bySol.Count > 8) _bySol.Clear();
        list = [];
        unchecked
        {
            var rng = new SplitMix64(_seed + (ulong)sol * 0x9E3779B97F4A7C15UL);
            int n = (int)rng.Uniform(0, ViewStyle.DustDevilsPerSolMax + 1);
            var w = _terrain.World;
            double cx = w.ZoneXM + w.ZoneWidthM / 2, cy = w.ZoneYM + w.ZoneDepthM / 2;
            for (int i = 0; i < n; i++)
            {
                double start = (sol + rng.Uniform(ViewStyle.DustDevilFromSol, ViewStyle.DustDevilToSol)) * _solS;
                double life = rng.Uniform(ViewStyle.DustDevilMinLifeS, ViewStyle.DustDevilMaxLifeS);
                double bearing = rng.Uniform(0, Math.Tau), dist = rng.Uniform(ViewStyle.DustDevilMinDistM, ViewStyle.DustDevilMaxDistM);
                double x = Math.Clamp(cx + Math.Cos(bearing) * dist, 50, w.WidthM - 50), y = Math.Clamp(cy + Math.Sin(bearing) * dist, 50, w.DepthM - 50);
                double heading = rng.Uniform(0, Math.Tau), speed = rng.Uniform(ViewStyle.DustDevilMinSpeedMps, ViewStyle.DustDevilMaxSpeedMps);
                float height = (float)rng.Uniform(ViewStyle.DustDevilMinHeightM, ViewStyle.DustDevilMaxHeightM);
                float width = (float)rng.Uniform(0.06, 0.12) * height;
                float spin = rng.Uniform(0, 1) < 0.5 ? -1f : 1f;
                list.Add(new Devil(start, life, x, y, Math.Cos(heading) * speed, Math.Sin(heading) * speed, height, width, spin));
            }
        }
        _bySol[sol] = list;
        return list;
    }

    private const string DevilShader = """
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
