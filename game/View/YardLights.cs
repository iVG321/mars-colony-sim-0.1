using System.IO;
using System.Text.Json;
using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>data/lights.json, read once a colony.</summary>
public sealed class YardRules
{
    public sealed record Lamp(double HighM, float ShadeM, Color Colour, float Strength, float ReachM, float SoftM, float OnThings, float PointM, float Point);
    public sealed record MarkerRule(Lamp Lamp, double EveryM, double FirstM, double AsideM, double ClearM);
    public sealed record MastRule(Lamp Lamp, HashSet<string> At, bool Ships, double OneForM, double StandsOffM);

    public readonly double LongestM, FencedM, OnePlaceM, ShareTheWay;
    public readonly MarkerRule Marker;
    public readonly MastRule Mast;
    public readonly string Band;
    public readonly float OnFrom, OnS, OffS, Flicker;

    public YardRules(string dataDir, GameData data)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(dataDir, "lights.json")));
        static JsonElement Need(JsonElement of, string key) => of.TryGetProperty(key, out var v) ? v : throw new InvalidDataException($"lights.json: {key} is missing");
        static double D(JsonElement of, string key) => Need(of, key).GetDouble();
        static float F(JsonElement of, string key) => Need(of, key).GetSingle();
        static Lamp LampOf(JsonElement e) => new(D(e, "high_m"), F(e, "shade_m"), Need(e, "colour") is var c ? new Color(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle()) : default,
            F(e, "strength"), F(e, "reach_m"), F(e, "soft_m"), F(e, "on_things"), F(e, "point_m"), F(e, "point"));
        JsonElement routes = Need(doc.RootElement, "routes"), marker = Need(doc.RootElement, "marker"), mast = Need(doc.RootElement, "mast"), power = Need(doc.RootElement, "power");
        LongestM = D(routes, "longest_m"); FencedM = D(routes, "fenced_m"); OnePlaceM = D(routes, "one_place_m"); ShareTheWay = D(routes, "share_the_way");
        Marker = new(LampOf(marker), D(marker, "every_m"), D(marker, "first_m"), D(marker, "aside_m"), D(marker, "clear_m"));
        Mast = new(LampOf(mast), Need(mast, "at").EnumerateArray().Select(k => k.GetString()!).ToHashSet(StringComparer.Ordinal), Need(mast, "ships").GetBoolean(), D(mast, "one_for_m"), D(mast, "stands_off_m"));
        foreach (string kind in Mast.At) if (!data.Buildings.ContainsKey(kind)) throw new InvalidDataException($"lights.json: no building \"{kind}\"");
        Band = Need(power, "band").GetString()!;
        if (!data.Spine.Bands.Contains(Band)) throw new InvalidDataException($"lights.json: no band \"{Band}\" in spine.json");
        OnFrom = F(power, "on_from"); OnS = F(power, "on_s"); OffS = F(power, "off_s"); Flicker = F(power, "flicker");
    }
}

/// <summary>
/// The lights in the yard at night: lamp posts along the ways people walk and a flood mast at each depot (data/lights.json). They come with the
/// layout by themselves (YardPlan), on from dusk to dawn one after another from the airlock outward, and out the other way when the base's power
/// goes. None of it is a real light: each lamp is a box drawn over what it reaches, which turns up what is already in the picture there by how
/// near the lamp is (yard_light.gdshader), so ground, crates, rovers and whoever walks by are lit alike, and all lamps are one mesh drawn once.
/// </summary>
public sealed partial class YardLights : Node3D
{
    const float DeepM = 1.5f, TrackKeepM = 1.6f, CableKeepM = 0.6f, PipeKeepM = 1.2f;

    /// <summary>One kind of light, drawn: the post, the stouter one that only throws its shadow, what it lights and the glow round it.</summary>
    sealed class Kind
    {
        public required YardRules.Lamp Lamp;
        public required SeenMesh Post, Shade, Light, Point;
        public required MultiMeshInstance3D[] Lit;   // seen only while they burn
        public required ShaderMaterial[] Looks;
    }

    readonly GameData _data;
    readonly YardRules _rules;
    Kind _markers = null!, _masts = null!;
    (int Layout, int Ships, int Day, int Banks, MarsColony.World.Land? Land) _asked = (-1, -1, -1, -1, null);
    Task<List<YardPlan.Light>>? _job;
    List<YardPlan.Light> _lights = new();
    bool _powered = true;
    float _wave = -1;   // how far out from the airlock they are lit: 0 none, 1 all; under 0 until the first look

    public YardLights(string dataDir, GameData data) { _data = data; _rules = new YardRules(dataDir, data); }

    /// <summary>Where they stand.</summary>
    public IReadOnlyList<YardPlan.Light> Standing => _lights;

    /// <summary>How many of them burn now, as a share: 0 by day and in a blackout.</summary>
    public float Burning => Math.Max(0, _wave);

    public override void _Ready()
    {
        _markers = Make(_rules.Marker.Lamp, Post, 0);
        _masts = Make(_rules.Mast.Lamp, Tower, 1);
    }

    Kind Make(YardRules.Lamp lamp, Func<float, float, ArrayMesh> post, float flood)
    {
        float r = lamp.ReachM, high = (float)lamp.HighM, top = high + (flood > 0 ? 0.5f : 1.2f);
        var looks = new[] { "yard_post", "yard_light", "yard_point" }.Select(name => new ShaderMaterial { Shader = GD.Load<Shader>($"res://art/shaders/{name}.gdshader") }).ToArray();
        looks[1].RenderPriority = -20;   // over the finished ground and walls, before anything that is only seen through
        foreach (var m in looks)
        {
            m.SetShaderParameter("colour", new Vector3(lamp.Colour.R, lamp.Colour.G, lamp.Colour.B));
            m.SetShaderParameter("flicker", _rules.Flicker);
        }
        looks[1].SetShaderParameter("strength", lamp.Strength); looks[1].SetShaderParameter("reach", r); looks[1].SetShaderParameter("soft", lamp.SoftM);
        looks[1].SetShaderParameter("on_things", lamp.OnThings); looks[1].SetShaderParameter("high", high); looks[1].SetShaderParameter("flood", flood);
        looks[2].SetShaderParameter("size", lamp.PointM); looks[2].SetShaderParameter("bright", lamp.Point); looks[2].SetShaderParameter("high", high);
        looks[1].SetShaderParameter("dust_wind", ViewStyle.StormWindMps); looks[1].SetShaderParameter("dust_shade", ViewStyle.NightStormDustShade);
        looks[2].SetShaderParameter("halo", ViewStyle.NightStormHalo); looks[2].SetShaderParameter("halo_bright", ViewStyle.NightStormHaloBright);
        var lit = new List<MultiMeshInstance3D>();
        SeenMesh Many(Mesh mesh, Material look, GeometryInstance3D.ShadowCastingSetting shadow, bool burns = false)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh };
            var node = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = look, CastShadow = shadow };
            AddChild(node);
            if (burns) lit.Add(node);
            return new SeenMesh(mm, Transform3D.Identity);
        }
        var box = MeshMerge.Build(new List<(Mesh, Transform3D, Color)> { (new BoxMesh { Size = new Vector3(2 * r, top + DeepM, 2 * r) }, new Transform3D(Basis.Identity, new Vector3(0, (top - DeepM) / 2, 0)), Colors.White) });
        const GeometryInstance3D.ShadowCastingSetting none = GeometryInstance3D.ShadowCastingSetting.Off;
        // its far side throws the shadow, so the thin post inside it stands in the sun
        var stout = new StandardMaterial3D { CullMode = BaseMaterial3D.CullModeEnum.Front };
        return new Kind
        {
            Lamp = lamp, Post = Many(post(high, 0), looks[0], none), Shade = Many(post(high, lamp.ShadeM), stout, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly),
            Light = Many(box, looks[1], none, burns: true), Point = Many(new QuadMesh { Size = new Vector2(2, 2) }, looks[2], none, burns: true), Looks = looks, Lit = lit.ToArray(),
        };
    }

    // alpha 0 marks the glass that shines (yard_post.gdshader)
    static readonly Color Steel = new(0.42f, 0.41f, 0.40f), Dark = new(0.13f, 0.13f, 0.14f), Tape = new(0.95f, 0.42f, 0.08f), Glass = new(1, 1, 1, 0);

    static (Mesh, Transform3D, Color) Tube(float r, float y0, float y1, Color c, int sides = 8, float rTop = -1) =>
        (new CylinderMesh { BottomRadius = r, TopRadius = rTop < 0 ? r : rTop, Height = y1 - y0, RadialSegments = sides, Rings = 1 }, new Transform3D(Basis.Identity, new Vector3(0, (y0 + y1) / 2, 0)), c);
    static (Mesh, Transform3D, Color) Block(Vector3 size, Vector3 at, Color c, Basis? turn = null) => (new BoxMesh { Size = size }, new Transform3D(turn ?? Basis.Identity, at), c);

    /// <summary>A marker: a foot plate pinned to the ground, a thin pole with a band of reflecting tape, a ring of glass under a small hood. least: no part thinner than this (m from its middle).</summary>
    static ArrayMesh Post(float high, float least) => MeshMerge.Build(new List<(Mesh, Transform3D, Color)>
    {
        Tube(0.12f, 0, 0.025f, Dark, 12), Tube(0.045f, 0.03f, 0.10f, Dark, rTop: 0.03f),
        Tube(Mathf.Max(least, 0.022f), 0.05f, high - 0.07f, Steel, 6), Tube(0.027f, high * 0.60f, high * 0.60f + 0.10f, Tape, 6),
        Tube(0.05f, high - 0.09f, high - 0.07f, Dark), Tube(Mathf.Max(least, 0.045f), high - 0.07f, high + 0.03f, Glass), Tube(Mathf.Max(least, 0.075f), high + 0.03f, high + 0.06f, Dark, rTop: Mathf.Max(least, 0.05f)),
    });

    /// <summary>A mast: three legs on ballast feet, a tapering pole, a beam of four floods looking down along -z. A foot of the pole is where it stands.</summary>
    static ArrayMesh Tower(float high, float least)
    {
        float R(float r) => Mathf.Max(least, r);
        var parts = new List<(Mesh, Transform3D, Color)>
        {
            Tube(R(0.10f), 0, 1.3f, Dark), Tube(R(0.075f), 1.3f, high * 0.62f, Steel, rTop: R(0.06f)), Tube(R(0.05f), high * 0.62f, high + 0.12f, Steel, rTop: R(0.04f)),
            Tube(0.105f, 1.32f, 1.62f, Tape), Tube(0.09f, high * 0.62f - 0.05f, high * 0.62f + 0.05f, Dark),
            Block(new Vector3(0.34f, 0.5f, 0.2f), new Vector3(0, 0.95f, 0.18f), Dark),
            Block(new Vector3(1.9f, 2 * R(0.035f), 2 * R(0.045f)), new Vector3(0, high, 0), Steel),
        };
        for (int k = 0; k < 3; k++)
        {
            float a = Mathf.Tau * k / 3 + Mathf.Pi / 3;
            var foot = new Vector3(Mathf.Sin(a) * 0.95f, 0.06f, Mathf.Cos(a) * 0.95f); var neck = new Vector3(0, 1.25f, 0);
            var along = (foot - neck).Normalized(); var side = along.Cross(Vector3.Up).Normalized();
            parts.Add((new CylinderMesh { TopRadius = R(0.03f), BottomRadius = R(0.03f), Height = foot.DistanceTo(neck), RadialSegments = 6, Rings = 1 }, new Transform3D(new Basis(side, along, side.Cross(along)), (foot + neck) / 2), Steel));
            parts.Add(Block(new Vector3(0.42f, 0.12f, 0.42f), foot, Dark, new Basis(Vector3.Up, a)));
        }
        var tilt = new Basis(Vector3.Right, Mathf.DegToRad(-50));
        for (int k = 0; k < 4; k++)
        {
            var at = new Vector3((k - 1.5f) * 0.52f, high - 0.17f, -0.10f);
            parts.Add(Block(new Vector3(0.40f, 0.26f, 0.12f), at, Dark, tilt));
            parts.Add(Block(new Vector3(0.34f, 0.20f, 0.02f), at + tilt * new Vector3(0, 0, -0.07f), Glass, tilt));
        }
        return MeshMerge.Build(parts);
    }

    /// <summary>A new snapshot: is the layout another one, and does the base have power for them. Once a sol, by day, the poles in somebody's way move.</summary>
    public void Apply(ColonySnapshot s, LockLayer locks, PowerLines cables)
    {
        _powered = !s.PowerCutSince.ContainsKey(_rules.Band);
        var ships = _rules.Mast.Ships && s.Earth is { } e ? e.Ships.Where(h => h.State == ShipState.Down || h.CargoDown || h.ComingDown).ToArray() : Array.Empty<ShipSnap>();
        var now = (s.LayoutVersion, ships.Length, (int)Math.Floor(s.Sol), Banks.Boxes.Length, OnLand.Now);
        if (now == _asked || _job != null) return;
        _asked = now;

        var mine = s.Buildings.Where(b => !b.OwnGrid && b.FieldOf == null).ToList();
        var clear = new List<TurnedBox>();
        foreach (var b in s.Buildings) if (Placement.YardOf(_data.Buildings[b.Kind], b.X, b.Y, b.RotDeg) is { } yard) clear.Add(yard);
        clear.AddRange(Banks.Boxes);
        var off = new List<(double, double, double)>();
        foreach (var (x, y) in cables.Along) off.Add((x, y, CableKeepM));
        foreach (var b in mine.Where(b => b.PipeKm > 0))
            for (double len = Math.Sqrt((b.PipeX - b.X) * (b.PipeX - b.X) + (b.PipeY - b.Y) * (b.PipeY - b.Y)), t = 0; t < len; t += 1) off.Add((b.X + (b.PipeX - b.X) * t / len, b.Y + (b.PipeY - b.Y) * t / len, PipeKeepM));
        if (s.Tracks is { } tracks) for (int k = 0; k + 1 < tracks.Points.Length; k += 2) off.Add((tracks.Points[k], tracks.Points[k + 1], TrackKeepM));
        var ask = new YardPlan.Ask
        {
            Rules = _rules, Land = OnLand.Now, Feet = s.Feet, Clear = clear.ToArray(), KeepOff = off,
            Walls = s.Buildings.Select(b => b.Box).ToArray(),
            Doors = locks.Doors().ToArray(),
            Places = mine.Where(b => !b.Indoor && b.Work == null && _data.Buildings[b.Kind].Clearance.All < _rules.FencedM).Select(b => b.Box).ToArray(),
            Yards = mine.Where(b => b.Work == null && _rules.Mast.At.Contains(b.Kind)).Select(b => b.Box).ToArray(),
            Ships = ships.Select(h => (h.X, h.Y)).ToArray(),
        };
        _job = Task.Run(() => YardPlan.Make(ask));
    }

    /// <summary>Every frame. night: 0 by day, 1 at night, as the lamps of the buildings have it. dt: view seconds, 0 on pause.</summary>
    public void Draw(double dt, float night)
    {
        if (_job is { IsCompleted: true } done)
        {
            _job = null;
            if (done.IsFaulted) GD.PrintErr($"yard lights: {done.Exception?.InnerException?.Message}");
            else if (!done.Result.SequenceEqual(_lights) || _wave < 0) { _lights = done.Result; Stand(); }
        }
        bool on = _powered && night > _rules.OnFrom;
        float to = on ? 1 : 0, was = _wave;
        _wave = _wave < 0 ? to : Mathf.MoveToward(_wave, to, (float)dt / (on ? _rules.OnS : _rules.OffS));
        if (_wave != was) foreach (var set in new[] { _markers, _masts }) foreach (var m in set.Looks) m.SetShaderParameter("wave", _wave);
        foreach (var set in new[] { _markers, _masts }) { set.Post.See(); set.Shade.See(); if (_wave > 0) { set.Light.See(); set.Point.See(); } }
        if ((_wave > 0) != (was > 0) || was < 0) foreach (var set in new[] { _markers, _masts }) foreach (var m in set.Lit) m.Visible = _wave > 0;
    }

    void Stand()
    {
        foreach (var (set, mast) in new[] { (_markers, false), (_masts, true) })
        {
            var mine = _lights.Where(l => l.Mast == mast).ToList();
            set.Post.Resize(mine.Count); set.Shade.Resize(mine.Count); set.Light.Resize(mine.Count); set.Point.Resize(mine.Count);
            for (int k = 0; k < mine.Count; k++)
            {
                var l = mine[k];
                float seed = (float)(Math.Abs(l.X * 12.9898 + l.Y * 78.233) % 1), foot = OnLand.At(l.X, l.Y);
                var toward = new Vector3((float)(l.AimX - l.X), 0, (float)-(l.AimY - l.Y));
                float yaw = mast ? Mathf.Atan2(-toward.X, -toward.Z) : seed * Mathf.Tau;
                var at = new Vector3((float)l.X, foot, (float)-l.Y);
                var custom = new Color(l.Order, seed, -toward.X, -toward.Z);
                foreach (var post in new[] { set.Post, set.Shade }) Put(post, k, new Transform3D(new Basis(Vector3.Up, yaw), at), custom);
                Put(set.Light, k, new Transform3D(Basis.Identity, at + toward), custom);
                Put(set.Point, k, new Transform3D(Basis.Identity, at), custom);
            }
            set.Post.Changed(); set.Shade.Changed(); set.Light.Changed(); set.Point.Changed();
        }
    }

    static void Put(SeenMesh mesh, int k, Transform3D xf, Color custom)
    {
        var a = mesh.All; int o = k * 16; var b = xf.Basis;
        (a[o], a[o + 1], a[o + 2], a[o + 3]) = (b.Column0.X, b.Column1.X, b.Column2.X, xf.Origin.X);
        (a[o + 4], a[o + 5], a[o + 6], a[o + 7]) = (b.Column0.Y, b.Column1.Y, b.Column2.Y, xf.Origin.Y);
        (a[o + 8], a[o + 9], a[o + 10], a[o + 11]) = (b.Column0.Z, b.Column1.Z, b.Column2.Z, xf.Origin.Z);
        (a[o + 12], a[o + 13], a[o + 14], a[o + 15]) = (custom.R, custom.G, custom.B, custom.A);
    }
}
