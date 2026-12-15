namespace MarsColony.Game.View;

/// World graphics slice 3 (2026-12-04): the one shared hull material.
public static class HullLook
{
    public const float Metal = 1f, Glass = 0.5f, Matte = 0f;

    public static Color Glazed(Color c) => c with { A = Glass };
    public static Color Dull(Color c) => c with { A = Matte };

    private static Shader? _shader, _fadedShader;
    private static readonly Dictionary<Key, ShaderMaterial> Shared = new();
    private static Texture2D? _env;
    private static NoiseTexture2D? _grime;
    private static Vector3 _envLight = Vector3.One;

    private readonly record struct Key(Color Tint, Color Glow, float Alpha, float Surface, bool Seams);

    private static float Q(float v, float step) => Mathf.Round(v / step) * step;
    private static Color Q(Color c) => new(Q(c.R, 1f / 128), Q(c.G, 1f / 128), Q(c.B, 1f / 128));

    public static int Count => Shared.Count;

    public static ShaderMaterial Get(Color tintSrgb, Color glowSrgb, float energy, float alpha, float surface = -1f, bool seams = true)
    {
        energy = Q(energy, 0.02f);
        var glow = energy > 0 ? Q(glowSrgb) with { A = energy } : default;
        var key = new Key(Q(tintSrgb), glow, Q(alpha, 0.05f), surface, seams);
        if (Shared.TryGetValue(key, out var m)) return m;
        bool faded = key.Alpha < 1f;
        ref var shader = ref faded ? ref _fadedShader : ref _shader;
        shader ??= new Shader { Code = "shader_type spatial;\n" + (faded ? "#define FADED\n" : "") + Code };
        m = new ShaderMaterial { Shader = shader };
        m.SetShaderParameter(Names.Of("env_map"), Env);
        m.SetShaderParameter(Names.Of("grime_map"), Grime);
        m.SetShaderParameter(Names.Of("dust_colour"), ViewStyle.HullDust);
        m.SetShaderParameter(Names.Of("dust_amount"), ViewStyle.HullDustAmount);
        m.SetShaderParameter(Names.Of("grime_amount"), ViewStyle.HullGrime);
        m.SetShaderParameter(Names.Of("seam_period"), ViewStyle.HullSeamM);
        m.SetShaderParameter(Names.Of("env_light"), _envLight);
        var tint = key.Tint.SrgbToLinear();
        m.SetShaderParameter(Names.Of("tint"), new Color(tint.R, tint.G, tint.B, key.Alpha));
        var g = glow.A > 0 ? (glow with { A = 1 }).SrgbToLinear() * glow.A : Colors.Black;
        m.SetShaderParameter(Names.Of("glow"), new Color(g.R, g.G, g.B, 0));
        m.SetShaderParameter(Names.Of("surface"), surface);
        m.SetShaderParameter(Names.Of("seams"), seams ? 1f : 0f);
        Shared[key] = m;
        return m;
    }

    public static void Sky(float lit, float low, float storm)
    {
        var day = Colors.White.Lerp(ViewStyle.LowSun, 0.5f * low).Lerp(ViewStyle.StormHaze, 0.7f * storm);
        var c = (ViewStyle.NightLight * ViewStyle.HullEnvNight).Lerp(day * ViewStyle.HullEnvDay, lit);
        var light = new Vector3(c.R, c.G, c.B);
        if ((light - _envLight).LengthSquared() < 1e-4f) return;
        _envLight = light;
        foreach (var m in Shared.Values) m.SetShaderParameter(Names.Of("env_light"), light);
    }

    private static Texture2D Env => _env ??= BakeEnv();

    private static Texture2D BakeEnv()
    {
        const int W = 256, H = 128;
        var img = Image.CreateEmpty(W, H, false, Image.Format.Rgb8);
        var zenith = ViewStyle.DaySkyZenith;
        var horizon = ViewStyle.DaySkyHorizon.Lightened(0.25f);
        var hills = ViewStyle.Ground.Lerp(ViewStyle.DaySkyHorizon, 0.45f);
        var nearGround = ViewStyle.Ground.Lightened(0.18f);
        var farGround = ViewStyle.Ground.Lerp(ViewStyle.DaySkyHorizon, 0.3f);
        for (int x = 0; x < W; x++)
        {
            float az = (x + 0.5f) / W * Mathf.Tau;
            float hill = 0.018f + 0.022f * (0.5f + 0.5f * Mathf.Sin(az * 3f + 1.3f)) * (0.6f + 0.4f * Mathf.Sin(az * 7f + 0.4f)) + 0.008f * Mathf.Sin(az * 17f);
            for (int y = 0; y < H; y++)
            {
                float el = (0.5f - (y + 0.5f) / H) * Mathf.Pi;   // +pi/2 straight up
                Color c;
                if (el > hill) c = horizon.Lerp(zenith, Mathf.Pow(Mathf.Clamp((el - hill) / (Mathf.Pi / 2), 0f, 1f), 0.45f));
                else if (el > 0f) c = hills;
                else c = farGround.Lerp(nearGround, Mathf.Pow(-el / (Mathf.Pi / 2), 0.5f));
                img.SetPixel(x, y, c);
            }
        }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    private static NoiseTexture2D Grime => _grime ??= new NoiseTexture2D
    {
        Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true,
        Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.012f, FractalOctaves = 4, Seed = 7 },
    };

    private const string Code = """
        #ifdef FADED
        render_mode blend_mix, depth_draw_opaque, cull_back;
        #else
        render_mode cull_back;
        #endif

        uniform sampler2D env_map : source_color, filter_linear_mipmap, repeat_enable;
        uniform sampler2D grime_map : filter_linear_mipmap, repeat_enable;
        uniform vec3 env_light = vec3(1.0);
        uniform vec3 dust_colour : source_color = vec3(0.72, 0.52, 0.38);
        uniform float dust_amount = 0.6;
        uniform float grime_amount = 0.14;
        uniform vec3 seam_period = vec3(2.4, 1.3, 1.9);
        uniform float seam_width = 0.03;
        uniform float seam_strength = 0.6;
        uniform float hull_metallic = 0.3;

        uniform vec4 tint = vec4(1.0);     // linear colour of the state; a: the fade
        uniform vec4 glow = vec4(0.0);     // linear emission (highlight, alarm, a part's own glow), energy folded in
        uniform float surface = -1.0;      // < 0: the vertex alpha says; else 1 metal, 0.5 glass, 0 matte
        uniform float seams = 1.0;


        vec3 to_linear(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c)); }

        // one seam family: the distance to the nearest seam across this axis, and the groove's lean towards it
        float groove(float x, float period, float w, out float lean) {
            float f = fract(x / period + 0.5) - 0.5;
            float g = 1.0 - smoothstep(0.0, w, abs(f) * period);
            lean = sign(f) * g;
            return g;
        }

        void fragment() {
            float code = surface >= 0.0 ? surface : COLOR.a;
            float metal = step(0.75, code);
            float glass = step(0.25, code) * (1.0 - metal);
            float matte = 1.0 - metal - glass;
            vec3 base = to_linear(COLOR.rgb) * tint.rgb;
            // the part's own frame from the world (rotation and translation only, so the inverse is the transpose): no vertex() of our own, so the
            // depth and shadow passes keep Godot's shared default material
            vec3 v_world = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
            mat3 to_obj = transpose(mat3(MODEL_MATRIX));
            vec3 v_obj = to_obj * (v_world - MODEL_MATRIX[3].xyz);
            vec3 v_objn = to_obj * (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;

            // the seams, in the part's own frame: a narrow groove in the normal, faded out as a pixel grows past it (no shimmer far out)
            vec3 on = normalize(v_objn);
            vec3 fw = fwidth(v_obj);
            float px = max(max(fw.x, fw.y), fw.z);
            float w = max(seam_width, px * 1.5);
            float fade = seam_width / w * seams * metal;
            vec3 lean;
            vec3 g = vec3(groove(v_obj.x + 0.13, seam_period.x, w, lean.x),
                          groove(v_obj.y + 0.37, seam_period.y, w, lean.y),
                          groove(v_obj.z + 0.61, seam_period.z, w, lean.z));
            vec3 along = smoothstep(vec3(0.3), vec3(0.9), vec3(1.0) - abs(on));   // a seam across an axis shows only on faces that run along it
            vec3 bump = lean * along * fade * seam_strength;
            vec3 on2 = normalize(on - (bump - dot(bump, on) * on));
            float seam_dark = max(max(g.x * along.x, g.y * along.y), g.z * along.z) * fade;
            vec3 wn = normalize((MODEL_MATRIX * vec4(on2, 0.0)).xyz);
            vec3 wv = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz);

            // light grime: soft blotches (triplanar in the world) and faint streaks down the walls
            vec3 bw = pow(abs(wn), vec3(4.0));
            bw /= bw.x + bw.y + bw.z;
            float blot = texture(grime_map, v_world.zy * 0.11).r * bw.x + texture(grime_map, v_world.xz * 0.11).r * bw.y + texture(grime_map, v_world.xy * 0.11).r * bw.z;
            float streak = texture(grime_map, vec2((v_world.x + v_world.z) * 0.9, v_world.y * 0.04)).r;
            float dirt = smoothstep(0.4, 0.8, blot) * 0.65 + smoothstep(0.5, 0.85, streak) * 0.5 * (1.0 - bw.y);
            base *= 1.0 - grime_amount * dirt * (1.0 - matte) - 0.22 * seam_dark;
            base *= 1.0 + matte * (0.45 * (blot - 0.5) + 0.35 * (texture(grime_map, v_world.xz * 0.9).r - 0.5));   // regolith: lumpy, not plastic

            // dust on what faces up, in patches
            float patch = 0.6 * texture(grime_map, v_world.xz * 0.21 + vec2(0.5)).r + 0.4 * texture(grime_map, v_world.xz * 0.83 + vec2(0.3)).r;
            float dust = smoothstep(0.55, 0.95, wn.y) * smoothstep(0.38, 0.8, patch + 0.1 * wn.y) * dust_amount * (1.0 - matte) * (1.0 - glass);
            base = mix(base, dust_colour * mix(vec3(1.0), tint.rgb, 0.5), dust);

            float rough = mix(metal * 0.3 + glass * 0.06 + matte * 0.95, 0.95, dust);
            float metallic = metal * hull_metallic * (1.0 - dust);
            ALBEDO = base;
            ROUGHNESS = rough;
            METALLIC = metallic;
            SPECULAR = 0.5 + 0.25 * metal - 0.35 * glass - 0.3 * matte;
            CLEARCOAT = (metal * 0.55 + glass * 0.2) * (1.0 - dust);
            CLEARCOAT_ROUGHNESS = 0.08;
            NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

            // the sky and the plain in the one static map: a fresnel rim, blurred by the roughness, satin not chrome
            vec3 r = reflect(-wv, wn);
            float nv = clamp(dot(wn, wv), 0.0, 1.0);
            vec3 f0 = mix(vec3(metal * 0.05 + glass * 0.12 + matte * 0.02), base, metallic);
            vec3 fres = f0 + (vec3(1.0) - f0) * pow(1.0 - nv, 5.0);
            vec2 uv = vec2(atan(r.x, -r.z) / 6.2831853 + 0.5, acos(clamp(r.y, -1.0, 1.0)) / 3.14159265);
            vec3 env = textureLod(env_map, uv, rough * 6.0).rgb;
            env *= mix(vec3(1.0), vec3(0.3, 0.55, 1.25), glass);   // the cells' coating: a blue glint, or the butterscotch sky turns navy glass brown
            float gloss = (1.0 - rough) * (1.0 - rough);
            EMISSION = env * env_light * fres * gloss * (1.0 - 0.9 * matte) + glow.rgb;
        #ifdef FADED
            ALPHA = tint.a;
        #endif
        }
        """;
}

/// One mesh wearing the shared hull material (<see cref="HullLook"/>): its base colour and the per-instance values last sent, so a sync that changes
/// nothing sends nothing (the site view shows every building's state every sync).
internal sealed class HullPart(MeshInstance3D mesh, Color baseColour, bool body, (Color Colour, float Energy)? ownGlow = null)
{
    public readonly MeshInstance3D Mesh = mesh;
    public readonly Color Base = baseColour;   // sRGB; white for a vertex-coloured mesh
    public readonly bool Body = body;          // tints with the state (else only the overlay's darkening)
    public readonly (Color Colour, float Energy)? OwnGlow = ownGlow;
    private Color _tint = new(-1, -1, -1, -1), _glow = new(-1, -1, -1, -1);   // sRGB, as last set
    private float _energy = -1f, _alpha = -1f, _surface = -1f;
    private bool _seams = true, _ghost;

    public void Set(Color tintSrgb, Color glowSrgb, float energy, float alpha)
    {
        if (energy <= 0f) glowSrgb = Colors.Black;
        if (!_ghost && tintSrgb == _tint && glowSrgb == _glow && energy == _energy && alpha == _alpha) return;
        (_tint, _glow, _energy, _alpha, _ghost) = (tintSrgb, glowSrgb, energy, alpha, false);
        var m = HullLook.Get(tintSrgb, glowSrgb, energy, alpha, _surface, _seams);
        if (Mesh.MaterialOverride != m) Mesh.MaterialOverride = m;
    }

    public void Pulse(float energy) => Set(_tint, _glow, energy, _alpha);

    public void Fade(float alpha) => Set(_tint, _glow, _energy, alpha);

    public void Ghost(Material ghost)
    {
        Mesh.MaterialOverride = ghost;
        _ghost = true;
    }

    public void Surface(float code, bool seams = true)
    {
        (_surface, _seams) = (code, seams);
        _ghost = true;   // forces the next Set to pick the material again
        Set(_tint, _glow, _energy, _alpha);
    }
}
