using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// The map's ground (World layer, vehicles design step 1): the old game's TerrainView, ported. 250 m chunks with four levels of detail
/// chosen by distance (Godot's visibility ranges; the near level built on a worker thread when the camera comes close), skirts so the seams
/// don't open, colour by feature (<see cref="Terrain.SurfaceAt"/>) and by slope in the ground shader, and boulders, outcrop rocks and the
/// relief's rubble as one MultiMesh per chunk. Heights are the sim's own baked grid (<see cref="WorldMap.HeightAtMap"/>), so a colonist
/// standing at a height in the sim stands on this ground. The map never changes during a run; the pads levelled on it do (World/Land.cs):
/// the chunks they touch are built again on a worker, finer than the rest, with the rocks cleared off them.
///
/// Frames: the chunks work in map metres (x east, y south from the map's north-west corner, as the generators); the node sits at the map's
/// corner in the scene (x = sim x, z = -sim y), so a chunk's local (mx, h, my) lands where the sim has it.
/// </summary>
public sealed partial class TerrainLayer : Node3D
{
    sealed class Chunk
    {
        public int I, J;
        public Vector3 Centre;
        public MeshInstance3D? Lod0;                       // the near level, only close to the camera
        public MeshInstance3D? Fine;                       // and with levelled ground on it, closer still
        public MeshInstance3D[] Further = Array.Empty<MeshInstance3D>();   // the coarser ones, always there
        public bool Requested, Stale, Shaping;
        public int Gen;
        public Rock[] Rocks = Array.Empty<Rock>();
        public MultiMeshInstance3D? RockNode, RubbleNode, BigNode;
        public readonly List<MultiMeshInstance3D> Seams = new();   // the dark seams round the rocks' feet: only near, further off they are in the picture of them all (FarStones)
        public bool Pads;
    }

    /// <summary>Rock: the triangles with open bedrock in them, drawn with a shader of their own.</summary>
    sealed record MeshData(Vector3[] Vertices, Vector3[] Normals, Color[] Colours, Vector2[] Uv, Vector2[] Uv2, int[] Indices, MeshData? Rock = null);
    /// <summary>A chunk's meshes from a worker: the near level when the camera is close, the others and the rocks when its ground changed.</summary>
    sealed record Built(Chunk Chunk, MeshData? Fine, MeshData? Near, MeshData[]? Further, Lies[]? Rocks, int Gen);
    /// <summary>A rock on the ground as it is now. Ground: its slope east and south, and how high the rock's middle stands above it (as the loose stones' own numbers).</summary>
    readonly record struct Lies(Transform3D At, Color Colour, bool Big, Color Ground);
    /// <summary>A rock: its place in its chunk, how far it stands off the ground, when it goes as its ground is levelled (0 to 1),
    /// and whether it is one of the great boulders, which take a finer shape.</summary>
    readonly record struct Rock(Transform3D At, Color Colour, float Up, float Goes, bool Big);

    WorldMap _map = null!;
    Land _land = null!;
    Terrain _terrain = null!;
    Chunk[] _chunks = Array.Empty<Chunk>();
    int _chunksX, _chunksY;
    ShaderMaterial _material = null!, _skirtMaterial = null!, _bankMaterial = null!, _bedMaterial = null!, _farMaterial = null!, _farOwnMaterial = null!, _ringMaterial = null!;
    StandardMaterial3D _rockMaterial = null!;
    ShaderMaterial _rockLook = null!, _rockSeam = null!;
    /// <summary>What lies loose on the ground: it leaves the ways wheels and boots wear (WearLayer and BaseSheet set their maps on these).</summary>
    public StoneRules StoneBook { get; private set; } = null!;
    public ShaderMaterial[] Loose { get; private set; } = Array.Empty<ShaderMaterial>();
    LooseStones _stones = null!;
    Bedrock _bed = null!;
    GroundSheets _sheets = null!;
    FarStones _farStones = null!;
    readonly Mesh[] _rubbleMeshes = new Mesh[4], _rockMeshes = new Mesh[4], _bigMeshes = new Mesh[4], _rubbleSeams = new Mesh[4], _rockSeams = new Mesh[4], _bigSeams = new Mesh[4];   // each chunk takes one of the four: turned, tilted and stretched, no two stones on it look alike
    List<Rect2> _keepClear = new();   // map metres: building footprints, no pebbles on them
    readonly ConcurrentQueue<Built> _done = new();
    int _inFlight;

    /// <summary>The ground alone is on this layer too: a stain on it (ScoutLayer) must not darken the soft shadows drawn over it a second time.</summary>
    public const uint StainLayer = 1 << 9;
    public const string GroundShaderPath = "res://art/shaders/ground.gdshader";

    /// <summary>The material the ground draws with (the fog and the ice map set their uniforms on it).</summary>
    public ShaderMaterial Material => _material;
    /// <summary>The same ground heaped up (Banks): its own shader, as the plain would pay for the banks' few lines on every pixel, with no bank about.</summary>
    public ShaderMaterial BankMaterial => _bankMaterial;
    /// <summary>The same ground where bedrock lies open: its own shader, drawn on the triangles that have some. In the plain's shader its lines cost every pixel of the plain close to a
    /// millisecond, with no rock about. The levels past the near one have theirs too (FAR): without what only shows close up, and with the land read from a sheet (GroundSheets).
    /// Soils is all of them: what the light, the weather and the overlays do to the plain they do to all of it.</summary>
    public ShaderMaterial[] Soils { get; private set; } = Array.Empty<ShaderMaterial>();

    public void Build(WorldMap map, Land land, IEnumerable<Rect2> footprintsSim)
    {
        ulong startUsec = Time.GetTicksUsec();
        _map = map;
        _land = land;
        _terrain = map.Terrain;
        // footprints from sim metres (x east, y north; Rect2 position = min corner) to map metres
        _keepClear = footprintsSim.Select(r => new Rect2((float)map.MapX(r.Position.X), (float)map.MapY(r.End.Y), r.Size)).ToList();
        Position = new Vector3((float)map.X0, 0, -(float)map.Y1);
        var rules = StoneBook = new StoneRules(MarsColony.Data.Loader.FindDataDir(ProjectSettings.GlobalizePath("res://")));
        _material = new ShaderMaterial { Shader = GD.Load<Shader>(GroundShaderPath) };
        _skirtMaterial = new ShaderMaterial { Shader = new Shader { Code = GD.Load<Shader>(GroundShaderPath).Code.Replace("render_mode cull_disabled;", "render_mode cull_disabled, shadows_disabled;") } };
        _bankMaterial = new ShaderMaterial { Shader = new Shader { Code = GD.Load<Shader>(GroundShaderPath).Code.Replace("render_mode cull_disabled;", "render_mode cull_disabled;\n#define BANK") } };
        _bedMaterial = new ShaderMaterial { Shader = new Shader { Code = GD.Load<Shader>(GroundShaderPath).Code.Replace("render_mode cull_disabled;", "render_mode cull_disabled;\n#define BEDROCK") } };
        _farMaterial = new ShaderMaterial { Shader = new Shader { Code = GD.Load<Shader>(GroundShaderPath).Code.Replace("render_mode cull_disabled;", "render_mode cull_disabled;\n#define FAR") } };
        _farOwnMaterial = new ShaderMaterial { Shader = new Shader { Code = GD.Load<Shader>(GroundShaderPath).Code.Replace("render_mode cull_disabled;", "render_mode cull_disabled;\n#define FAR\n#define OWN_CORNERS") } };
        Soils = [_material, _bedMaterial, _bankMaterial, _farMaterial, _farOwnMaterial];
        foreach (var m in Soils.Append(_skirtMaterial))
        {
            m.SetShaderParameter("rock_colour", ViewStyle.TerrainRock);
            m.SetShaderParameter("haze_colour", ViewStyle.DaySkyHorizon);
            m.SetShaderParameter("crack_colour", ViewStyle.TerrainCrack);
            Regolith(m, rules);
        }
        _ringMaterial = new ShaderMaterial { Shader = new Shader { Code = RingShader } };
        _ringMaterial.SetShaderParameter("haze_colour", ViewStyle.DaySkyHorizon);
        _rockMaterial = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f };
        _rockLook = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/pebble.gdshader") };
        foreach (var (name, value) in rules.Skin.Concat(rules.Seat)) _rockLook.SetShaderParameter(name, value);
        _rockSeam = new ShaderMaterial { Shader = new Shader { Code = GD.Load<Shader>("res://art/shaders/seam.gdshader").Code.Replace("shader_type spatial;", "shader_type spatial;\n#define BLOCK") }, RenderPriority = -1 };
        foreach (var (name, value) in rules.Seam) _rockSeam.SetShaderParameter(name, value);
        Soil = (Vector3)rules.Seat.First(s => s.Name == "seat_soil").Value; SeatNow = rules.Sits.Now; _seamSeen = rules.Bake.Seen.Y;
        AddChild(_stones = new LooseStones(rules, map, UnderStones));
        Loose = [_rockLook, _rockSeam, _stones.Stone, _stones.Slabs, _stones.Shade, _stones.Seam];
        void Shapes(Mesh[] of, Mesh[] seams, Func<int, ArrayMesh> make, int corners) { for (int i = 0; i < of.Length; i++) { var m = make(i); of[i] = m; seams[i] = Stones.Seam(m, rules.Sits.Wide, corners, _rockSeam); } }
        Shapes(_rubbleMeshes, _rubbleSeams, i => Stones.Make(ViewStyle.PebbleSeed + (ulong)i, 0.5f, 0, 3), 7);
        Shapes(_rockMeshes, _rockSeams, i => Stones.Make(ViewStyle.PebbleSeed ^ (ulong)(i + 1), 0.5f, 1, 7), 10);
        Shapes(_bigMeshes, _bigSeams, i => Stones.Make(ViewStyle.PebbleSeed ^ (ulong)(i + 11), 0.5f, 3, 14), 16);

        _bed = map.Stones.Bed;
        _ripplesEnd = rules.Ripples.BaseM;
        _chunksX = (int)Math.Ceiling(map.WidthM / ViewStyle.TerrainChunkM);
        _chunksY = (int)Math.Ceiling(map.DepthM / ViewStyle.TerrainChunkM);
        _chunks = new Chunk[_chunksX * _chunksY];
        _sheets = new GroundSheets(rules, map, _bed, new Vector2(Position.X, Position.Z), _chunksX, _chunksY);
        foreach (var m in Soils.Append(_skirtMaterial)) { _sheets.On(m); m.SetShaderParameter("storm_aloft", ViewStyle.StormAloft); }
        _farStones = new FarStones(rules, _stones, RocksFar, new Vector2(Position.X, Position.Z), _chunksX, _chunksY);
        foreach (var m in Soils) _farStones.On(m);
        var coarse = new MeshData[_chunks.Length][];
        Parallel.For(0, _chunks.Length, k => coarse[k] = Coarser(land, k % _chunksX, k / _chunksX));
        _sheets.Lay();
        Camp(land);
        float half = ViewStyle.TerrainChunkM / 2;
        for (int k = 0; k < _chunks.Length; k++)
        {
            int i = k % _chunksX, j = k / _chunksX;
            var c = _chunks[k] = new Chunk { I = i, J = j };
            c.Centre = new Vector3(i * ViewStyle.TerrainChunkM + half, map.HeightAtMap(i * ViewStyle.TerrainChunkM + half, j * ViewStyle.TerrainChunkM + half), j * ViewStyle.TerrainChunkM + half);
            c.Further = Further(land, c, coarse[k]);
            Ranges(c);
        }
        int rocks = AddBoulders();
        AddSkirt();
        _farStones.Begin(_keepClear.Count > 0 ? _keepClear.Aggregate(Vector2.Zero, (sum, r) => sum + r.GetCenter()) / _keepClear.Count : new Vector2((float)map.WidthM, (float)map.DepthM) / 2, UnderStones());
        GD.Print($"terrain: seed {map.Seed}, {_chunks.Length} chunks, {rocks} rocks, built in {(Time.GetTicksUsec() - startUsec) / 1000} ms (sim bake {map.BakeMs:0} ms)");
    }

    /// <summary>For --frame-times ground: the ground's parts, one off at a time.</summary>
    public void Knobs(FrameTimes t)
    {
        void Each(string name, Func<Chunk, GeometryInstance3D?> part, Action<GeometryInstance3D> off, Action<GeometryInstance3D> on)
        {
            void Do(Action<GeometryInstance3D> a) { foreach (var c in _chunks) if (part(c) is { } n) a(n); }
            t.Step(name, () => Do(off), () => Do(on));
        }
        void Meshes(string name, Action<GeometryInstance3D> off, Action<GeometryInstance3D> on)
        {
            void Do(Action<GeometryInstance3D> a) { foreach (var c in _chunks) foreach (var n in c.Further.Append(c.Lod0).Append(c.Fine)) if (n != null) a(n); }
            t.Step(name, () => Do(off), () => Do(on));
        }
        t.Hide("no ground", this);
        t.Step("no loose stones", () => _stones.Show(false, false), () => _stones.Show(true, true));
        t.Step("stones: no shadow", () => _stones.Show(true, false), () => _stones.Show(true, true));
        Each("no rocks", c => c.RockNode, n => n.Visible = false, n => n.Visible = true);
        Each("no rubble", c => c.RubbleNode, n => n.Visible = false, n => n.Visible = true);
        Each("rocks: no shadow", c => c.RockNode, n => n.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, n => n.CastShadow = GeometryInstance3D.ShadowCastingSetting.On);
        Meshes("no ground mesh", n => n.Visible = false, n => n.Visible = true);
        Meshes("ground: no shadow", n => n.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, n => n.CastShadow = GeometryInstance3D.ShadowCastingSetting.On);
        var plain = new StandardMaterial3D { AlbedoColor = ViewStyle.Ground, Roughness = 1 };
        Meshes("ground: plain colour", n => n.MaterialOverride = plain, n => n.MaterialOverride = null);
        Each("ground: middle level", c => c.Lod0, n => n.Visible = false, n => n.Visible = true);   // with the next line, the middle level alone
        foreach (var (name, uniform, off) in new[] { ("ground: no wheel tracks", "wear_on", (Variant)0f), ("ground: no footprints", "zone_size", new Vector2(1e-4f, 1e-4f)), ("ground: no yards", "base_size", new Vector2(1e-4f, 1e-4f)) })
        {
            Variant was = default;
            t.Step(name, () => { was = _material.GetShaderParameter(uniform); foreach (var m in Soils) m.SetShaderParameter(uniform, off); }, () => { foreach (var m in Soils) m.SetShaderParameter(uniform, was); });
        }
        t.Step("everything on, last");
    }

    /// <summary>For --frame-times fair: the ground's few suspects.</summary>
    public void FairKnobs(FrameTimes t)
    {
        void Near(Action<MeshInstance3D> a) { foreach (var c in _chunks) foreach (var n in new[] { c.Lod0, c.Fine }) if (n != null) a(n); }
        void Middle(Action<MeshInstance3D> a) { foreach (var c in _chunks) if (c.Lod0 != null) a(c.Further[0]); }
        var plain = new StandardMaterial3D { AlbedoColor = ViewStyle.Ground, Roughness = 1 };
        t.Step("middle level instead", () => { Near(n => n.Visible = false); Middle(n => n.VisibilityRangeBegin = 0); }, () => { Near(n => n.Visible = true); foreach (var c in _chunks) Ranges(c); });
        t.Step("plain colour", () => Near(n => n.MaterialOverride = plain), () => Near(n => n.MaterialOverride = null));
        t.Step("no loose stones", () => _stones.Show(false, false), () => _stones.Show(true, true));
        t.Step("stones: no shadow", () => _stones.Show(true, false), () => _stones.Show(true, true));
    }

    static void Regolith(ShaderMaterial m, StoneRules q)
    {
        m.SetShaderParameter("tex_grain", GD.Load<Texture2D>("res://art/world/ground_grain.png"));
        foreach (var (name, rgb) in q.Regolith) m.SetShaderParameter(name, rgb);
        foreach (var (name, value) in q.Ground) m.SetShaderParameter(name, value);
        m.SetShaderParameter("bed_slab_m", q.Bed.SlabM); m.SetShaderParameter("bed_whole", q.Bed.Whole); m.SetShaderParameter("bed_high_m", q.Bed.HighM); m.SetShaderParameter("bed_colour", q.Bed.Colour); m.SetShaderParameter("bed_sand", q.Bed.Sand); m.SetShaderParameter("bed_seen", q.Bed.Seen);
        m.SetShaderParameter("ground_ref", new Vector3(ViewStyle.Ground.R, ViewStyle.Ground.G, ViewStyle.Ground.B));
        m.SetShaderParameter("tex_gain", ViewStyle.RegolithGain);
        m.SetShaderParameter("tex_on", ViewStyle.WorldTextures ? 1f : 0f);
        m.SetShaderParameter("frost_colour", ViewStyle.TerrainFrost);
        m.SetShaderParameter("storm_dust", ViewStyle.StormHaze);
        m.SetShaderParameter("storm_wind", ViewStyle.StormWindMps);
        m.SetShaderParameter("murk_shade", ViewStyle.NightStormDustShade);
    }

    float _storm = -1f;
    Vector2 _blown;

    /// <summary>The dust storm on the ground (0 to 1, from the snapshot's insolation): streaks drift along the wind. A look only.</summary>
    public void SetStorm(float storm)
    {
        if (Mathf.Abs(storm - _storm) < 0.002f) return;
        _storm = storm;
        foreach (var m in Soils.Append(_skirtMaterial)) m.SetShaderParameter("storm", storm);
    }

    /// <summary>The storm blows on for this long (s): its streaks and plumes are where the wind has carried them, so they stand still while the game does and never jump when its speed changes.</summary>
    public void Blow(float seconds)
    {
        if (_storm <= 0.01f) { _blown = Vector2.Zero; return; }
        if (seconds <= 0) return;
        _blown += ViewStyle.StormWindMps * seconds;
        foreach (var m in Soils.Append(_skirtMaterial)) m.SetShaderParameter("storm_blown", _blown);
        RenderingServer.GlobalShaderParameterSet("dust_blown", _blown);
    }

    /// <summary>True when every chunk near the camera has its near level (screenshots wait for it).</summary>
    public bool Settled { get; private set; }
    /// <summary>All the camera sees is there, but for the far stones past CurtainFarM.</summary>
    public bool InView { get; private set; }
    /// <summary>Nobody sees the picture yet (Main's curtain): a frame puts up as much as it can, not one piece.</summary>
    public bool Covered { get; set; }

    public override void _ExitTree() => _farStones?.Dispose();

    public override void _Process(double delta)
    {
        if (_chunks.Length == 0 || GetViewport().GetCamera3D() is not { } camera) return;
        // one a frame: a near one takes the processor up to 5 ms
        bool worked;
        ulong began = Time.GetTicksUsec();
        do
        {
            worked = true;
            if (_fineNext.TryDequeue(out var f)) AddFine(f.C, f.Gen, f.Mesh);
            else if (_done.TryDequeue(out var r)) Finish(r);
            else worked = false;
        } while (worked && Covered && Time.GetTicksUsec() - began < GameSettings.CurtainWorkMs * 1000);
        foreach (var c in _chunks)
            if (c.Stale) { c.Stale = false; c.Shaping = true; c.Gen++; Start(c, near: c.Requested, ground: true); }
        var eye = ToLocal(camera.GlobalPosition);
        // a wide lens shows everything smaller, so each level hands over to the next that much nearer (the ranges are for the game's own lens)
        float lens = Math.Min(1, Mathf.Tan(Mathf.DegToRad(CameraRig.PresetFovDeg) / 2) / Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2));
        // from here on a pixel is too wide for a seam round a rock
        float seams = _seamSeen * GetViewport().GetVisibleRect().Size.Y / (2 * Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2));
        if (!Mathf.IsEqualApprox(lens, _lens) || !Mathf.IsEqualApprox(seams, _seamsEnd))
        {
            _lens = lens; _seamsEnd = seams;
            foreach (var c in _chunks) Ranges(c);
        }
        float near = ViewStyle.TerrainLodRangeM[0];
        var wanted = new List<(float D, Chunk C)>();
        foreach (var c in _chunks)
        {
            float d = eye.DistanceTo(c.Centre);
            if (d < near + ViewStyle.TerrainChunkM * 0.75f) { if (!c.Requested) wanted.Add((d, c)); }
            else if (d > 2 * near && c.Lod0 != null) Drop(c);
        }
        _stones.Follow(eye, _lens, spare: !worked, Covered);
        _sheets.Follow(delta);
        var ahead = -camera.GlobalBasis.Z;   // where the middle of the picture meets the plain
        var looks = eye + ahead * Math.Min(4000, ahead.Y < -0.05f ? eye.Y / -ahead.Y : 0);
        _farStones.Follow(delta, new Vector2(looks.X, looks.Z), UnderStones(), Covered);
        bool close = wanted.Count == 0 && _inFlight == 0 && _done.IsEmpty && _fineNext.Count == 0 && _stones.Settled;
        InView = close && _farStones.Come(new Vector2(eye.X, eye.Z), new Vector2(ahead.X, ahead.Z).Normalized(), GameSettings.CurtainFarM);
        Settled = close && _farStones.Left == 0;
        foreach (var (_, c) in wanted.OrderBy(x => x.D))
        {
            if (_inFlight >= 4) break;
            c.Requested = true;
            Start(c, near: true, ground: false);
        }
    }

    float _lens = 1;
    /// <summary>How far each part of a chunk is drawn. The metre squares of levelled ground stop sooner: far off they are smaller than a few pixels, which costs the card more than anything else in the picture.</summary>
    void Ranges(Chunk c)
    {
        float near = c.Lod0 == null ? 0 : ViewStyle.TerrainLodRangeM[0] * _lens, fine = c.Fine == null ? 0 : ViewStyle.TerrainPadRangeM * _lens;
        if (c.Fine != null) c.Fine.VisibilityRangeEnd = fine;
        if (c.Lod0 != null) (c.Lod0.VisibilityRangeBegin, c.Lod0.VisibilityRangeEnd) = (fine, near);
        for (int k = 0; k < c.Further.Length; k++)
        {
            c.Further[k].VisibilityRangeBegin = k == 0 ? near : ViewStyle.TerrainLodRangeM[k] * _lens;
            c.Further[k].VisibilityRangeEnd = k + 1 < c.Further.Length ? ViewStyle.TerrainLodRangeM[k + 1] * _lens : 0;
        }
        if (c.RockNode != null) c.RockNode.VisibilityRangeEnd = ViewStyle.BoulderRangeM;
        if (c.BigNode != null) c.BigNode.VisibilityRangeEnd = ViewStyle.BoulderRangeM;
        if (c.RubbleNode != null) c.RubbleNode.VisibilityRangeEnd = ViewStyle.BoulderRangeM * _lens;
        foreach (var s in c.Seams) s.VisibilityRangeEnd = _seamsEnd + 0.71f * ViewStyle.TerrainChunkM;   // measured to the chunk's middle
    }

    /// <summary>The ground was shaped again: the chunks the changed pads touch are built anew on it.</summary>
    public void Reshape(Land land, IReadOnlyList<MarsColony.Data.LevelPad> changed)
    {
        _land = land;
        Camp(land);
        const double reach = 14;   // how far a pad's bank can run (World/Land.cs)
        float size = ViewStyle.TerrainChunkM;
        foreach (var p in changed)
        {
            int i0 = (int)Math.Floor((_map.MapX(p.X0) - reach) / size), i1 = (int)Math.Floor((_map.MapX(p.X1) + reach) / size);
            int j0 = (int)Math.Floor((_map.MapY(p.Y1) - reach) / size), j1 = (int)Math.Floor((_map.MapY(p.Y0) + reach) / size);
            for (int j = Math.Max(0, j0); j <= Math.Min(_chunksY - 1, j1); j++)
                for (int i = Math.Max(0, i0); i <= Math.Min(_chunksX - 1, i1); i++)
                {
                    _chunks[j * _chunksX + i].Stale = true;
                    if (!_chunks[j * _chunksX + i].Pads) _stones.Changed(new Rect2(i * size, j * size, size, size));   // its near ground turns finer: all its stones sit anew
                }
            _stones.Changed(new Rect2((float)(_map.MapX(p.X0) - reach), (float)(_map.MapY(p.Y1) - reach), (float)(p.X1 - p.X0 + 2 * reach), (float)(p.Y1 - p.Y0 + 2 * reach)));
        }
    }

    void Camp(Land land) => _sheets.Camp(land.Pads.Select(p => new Rect2((float)_map.MapX(p.X0), (float)_map.MapY(p.Y1), (float)(p.X1 - p.X0), (float)(p.Y1 - p.Y0))), _ripplesEnd);

    bool HasPads(Land land, int ci, int cj)
    {
        double size = ViewStyle.TerrainChunkM, x0 = _map.SimX(ci * size) - 14, x1 = x0 + size + 28, y1 = _map.SimY(cj * size) + 14, y0 = y1 - size - 28;
        foreach (var p in land.Pads) if (p.X1 > x0 && p.X0 < x1 && p.Y1 > y0 && p.Y0 < y1) return true;
        return false;
    }

    /// <summary>The build menu is open on a building: the ground shows its contours, and what is too steep or rocky to build on (red).</summary>
    public void SetPlan(bool on)
    {
        if (on == _plan) return;
        _plan = on;
        foreach (var m in Soils) m.SetShaderParameter("plan_on", on ? 1f : 0f);
    }
    bool _plan;

    void Start(Chunk c, bool near, bool ground)
    {
        int gen = c.Gen;
        var land = _land;
        Interlocked.Increment(ref _inFlight);
        Task.Run(() =>
        {
            bool pads = HasPads(land, c.I, c.J);
            _done.Enqueue(new Built(c,
                near && pads ? ChunkMesh(land, c.I, c.J, ViewStyle.TerrainPadCells[0]) : null,
                near ? ChunkMesh(land, c.I, c.J, ViewStyle.TerrainLodCells[0]) : null,
                ground ? Coarser(land, c.I, c.J) : null,
                ground ? RocksOn(land, c) : null, gen));
            Interlocked.Decrement(ref _inFlight);
        });
    }

    void Finish(Built r)
    {
        var c = r.Chunk;
        if (r.Gen != c.Gen) return;
        if (r.Further != null)
        {
            foreach (var m in c.Further) m.QueueFree();
            c.Further = Further(_land, c, r.Further);
            SetRocks(c, r.Rocks!);
            c.Shaping = false;
            Ranges(c);
        }
        if (r.Near == null || !c.Requested) return;
        c.Lod0?.QueueFree();
        c.Lod0 = AddMesh(c, r.Near, near: true);
        c.Pads = r.Fine != null;
        if (r.Fine != null) _fineNext.Enqueue((c, r.Gen, r.Fine));   // the next frame's work; the one it had stays until then
        else { c.Fine?.QueueFree(); c.Fine = null; }
        Ranges(c);
    }

    readonly Queue<(Chunk C, int Gen, MeshData Mesh)> _fineNext = new();
    void AddFine(Chunk c, int gen, MeshData mesh)
    {
        if (gen != c.Gen || c.Lod0 == null) return;
        c.Fine?.QueueFree();
        c.Fine = AddMesh(c, mesh, near: true);
        Ranges(c);
    }

    MeshInstance3D[] Further(Land land, Chunk c, MeshData[] made) => [.. made.Select((m, k) => AddMesh(c, m, own: k == 0 && HasPads(land, c.I, c.J)))];

    void Drop(Chunk c)
    {
        c.Lod0?.QueueFree();
        c.Fine?.QueueFree();
        c.Gen++;
        if (c.Shaping) c.Stale = true;   // a rebuild on its way is dropped with the near level: it runs again
        c.Lod0 = c.Fine = null;
        c.Requested = false;
        Ranges(c);
    }

    /// <summary>A chunk's levels past the near one, from fine to coarse. With levelled ground on it the first is finer.</summary>
    MeshData[] Coarser(Land land, int i, int j)
    {
        var levels = ViewStyle.TerrainLodCells.Skip(1).ToArray();
        if (HasPads(land, i, j)) levels[0] = ViewStyle.TerrainPadCells[1];
        var made = Array.ConvertAll(levels, cells => ChunkMesh(land, i, j, cells, whole: true));
        _sheets.Take(i, j, levels[0], made[0].Normals, made[0].Colours, made[0].Uv);
        return made;
    }

    /// <summary>How far it is drawn is for Ranges to say.</summary>
    MeshInstance3D AddMesh(Chunk c, MeshData m, bool near = false, bool own = false)
    {
        var mesh = new ArrayMesh();
        Lay(mesh, m, near ? _material : own ? _farOwnMaterial : _farMaterial);
        if (m.Rock != null) Lay(mesh, m.Rock, _bedMaterial);
        var node = new MeshInstance3D
        {
            Layers = 1 | StainLayer,
            Mesh = mesh,
            Position = new Vector3(c.I * ViewStyle.TerrainChunkM, 0, c.J * ViewStyle.TerrainChunkM),
            CustomAabb = new Aabb(new Vector3(0, -ViewStyle.TerrainBoxHalfHeightM, 0),
                new Vector3(ViewStyle.TerrainChunkM, 2 * ViewStyle.TerrainBoxHalfHeightM, ViewStyle.TerrainChunkM)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        AddChild(node);
        return node;
    }

    /// <summary>whole: open bedrock stays in it (the levels further out read that from the sheet).</summary>
    MeshData ChunkMesh(Land land, int ci, int cj, int cells, bool whole = false)
    {
        float size = ViewStyle.TerrainChunkM, step = size / cells;
        double x0 = ci * (double)size, y0 = cj * (double)size;
        var lanes = OnLand.Lanes;
        int n = cells + 1, nb = n + 2;
        var h = new float[nb * nb];
        for (int j = 0; j < nb; j++)
            for (int i = 0; i < nb; i++)
                h[j * nb + i] = land.HeightAtMap(x0 + (i - 1) * (double)step, y0 + (j - 1) * (double)step);
        float H(int i, int j) => h[(j + 1) * nb + i + 1];

        bool OnLane(double x, double y)
        {
            foreach (var b in lanes)
            {
                double dx = x - b.X, dy = y - b.Y;
                if (Math.Abs(dx * b.C + dy * b.S) < b.Hx + _map.Slopes.ShoulderM && Math.Abs(dy * b.C - dx * b.S) < b.Hy + _map.Slopes.ShoulderM) return true;
            }
            return false;
        }

        var verts = new Vector3[n * n + 4 * n];
        var normals = new Vector3[verts.Length];
        var colours = new Color[verts.Length];
        var uv = new Vector2[verts.Length];   // x: how far inside open bedrock, below 0 (above 0 the haze past the map's edge, none here); y: how freshly graded the ground is
        var uv2 = new Vector2[verts.Length];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int v = j * n + i;
                verts[v] = new Vector3(i * step, H(i, j), j * step);
                normals[v] = new Vector3(H(i - 1, j) - H(i + 1, j), 2 * step, H(i, j - 1) - H(i, j + 1)).Normalized();
                double mx = x0 + i * (double)step, my = y0 + j * (double)step, sx = _map.SimX(mx), sy = _map.SimY(my);
                var s = _terrain.SurfaceAt(mx, my);
                float graded = (float)land.LevelledShare(sx, sy);
                // alpha: 0 where nothing can be built (the plan view's red), 1 elsewhere; the ground itself is never see-through
                bool no = graded == 0 && (_map.KindAt(sx, sy) > GroundKind.Boulder || _map.SlopeDegAt(sx, sy) > _map.Slopes.BuildMaxDeg);
                // ground that was level already is only swept, and shows less than a deep cut; on a rover's lane its tyres show instead (TyreMarks)
                float moved = Math.Abs(H(i, j) - _map.HeightAtMap(mx, my));
                float turned = graded > 0 || land.Pads.Count == 0 ? graded * Math.Min(1f, (OnLane(sx, sy) ? 0f : 0.3f) + 1.6f * moved) : Math.Min(0.45f, 1.5f * moved);   // the banks: loose soil
                colours[v] = SurfaceColour(s).Lerp(ViewStyle.TerrainLevelled, 0.7f * turned) with { A = no ? 0f : 1f };
                uv[v] = new Vector2(-_bed.At((float)mx, (float)my) * (1 - Math.Min(1, 2 * turned)), turned);
                uv2[v] = new Vector2((float)s.Patterned * (1 - graded), (float)(s.PatternCellM > 0 ? s.PatternCellM : 10));
            }
        var idx = new List<int>(cells * cells * 6 + 4 * cells * 6);
        for (int j = 0; j < cells; j++)
            for (int i = 0; i < cells; i++)
            {
                int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                idx.AddRange(new[] { a, b, c, b, d, c });
            }
        // skirts: each edge's vertices again, dropped a few metres, joined to the edge (the map's outer edges get none)
        float drop = 1 + step;
        int k = n * n;
        var edges = new Func<int, int>[] { t => t, t => (n - 1) * n + t, t => t * n, t => t * n + n - 1 };
        bool[] outer = { cj == 0, cj == _chunksY - 1, ci == 0, ci == _chunksX - 1 };
        for (int e = 0; e < edges.Length; e++)
        {
            var edge = edges[e];
            int start = k;
            for (int t = 0; t < n; t++, k++)
            {
                int src = edge(t);
                verts[k] = verts[src] - new Vector3(0, drop, 0);
                normals[k] = normals[src];
                colours[k] = colours[src];
                uv[k] = uv[src];
                uv2[k] = uv2[src];
            }
            if (outer[e]) continue;
            for (int t = 0; t < cells; t++)
            {
                int a = edge(t), b = edge(t + 1), c = start + t, d = start + t + 1;
                idx.AddRange(new[] { a, b, c, b, d, c });
            }
        }
        var made = new MeshData(verts, normals, colours, uv, uv2, idx.ToArray());
        return whole ? made : Parted(made);
    }

    static void Lay(ArrayMesh mesh, MeshData m, ShaderMaterial look)
    {
        if (m.Indices.Length == 0) return;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = m.Vertices;
        arrays[(int)Mesh.ArrayType.Normal] = m.Normals;
        arrays[(int)Mesh.ArrayType.Color] = m.Colours;
        arrays[(int)Mesh.ArrayType.TexUV] = m.Uv;
        arrays[(int)Mesh.ArrayType.TexUV2] = m.Uv2;
        arrays[(int)Mesh.ArrayType.Index] = m.Indices;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, look);
    }

    /// <summary>The triangles with open bedrock at a corner go to a mesh of their own (Rock), with only the corners they need.</summary>
    static MeshData Parted(MeshData m)
    {
        if (!Array.Exists(m.Uv, q => q.X < 0)) return m;
        var plain = new List<int>(m.Indices.Length); var rock = new List<int>(); var from = new List<int>();
        var to = new Dictionary<int, int>();
        for (int k = 0; k < m.Indices.Length; k += 3)
        {
            var three = m.Indices.AsSpan(k, 3);
            if (m.Uv[three[0]].X >= 0 && m.Uv[three[1]].X >= 0 && m.Uv[three[2]].X >= 0) { plain.AddRange(three); continue; }
            foreach (int v in three)
            {
                if (!to.TryGetValue(v, out int own)) { to[v] = own = from.Count; from.Add(v); }
                rock.Add(own);
            }
        }
        T[] Some<T>(T[] all) => from.ConvertAll(v => all[v]).ToArray();
        return m with { Indices = plain.ToArray(), Rock = new MeshData(Some(m.Vertices), Some(m.Normals), Some(m.Colours), Some(m.Uv), Some(m.Uv2), rock.ToArray()) };
    }

    static Color SurfaceColour(TerrainSurface s)
    {
        var c = ViewStyle.Ground;
        c = c.Lerp(ViewStyle.TerrainDune, (float)s.Dune);
        c = c.Lerp(ViewStyle.TerrainCraterFloor, (float)s.CraterFloor);
        c = c.Lerp(ViewStyle.TerrainRim, (float)s.CraterRim * 0.8f);
        c = c.Lerp(ViewStyle.TerrainRock, (float)s.Rock * 0.85f);
        if (s.Ejecta != 0) c = c.Lerp(s.Ejecta > 0 ? ViewStyle.TerrainEjectaLight : ViewStyle.TerrainEjectaDark, (float)Math.Abs(s.Ejecta) * 0.6f);
        c = c.Lerp(ViewStyle.TerrainRipple, (float)s.Ripple * 0.8f);
        return c;
    }

    /// <summary>The ground as the loose stones are laid on it now.</summary>
    LooseStones.Under UnderStones() => _under is { } u && u.Land == _land ? u : _under = new LooseStones.Under(_land, PadsOn(_land), _keepClear);
    LooseStones.Under? _under;
    Vector2 _ripplesEnd;
    Func<int, int, bool> PadsOn(Land land) => (i, j) => HasPads(land, i, j);

    /// <summary>The light from the sky (WorldLayer.Fill), linear: what is left in a stone's shadow. low: how low the sun stands (WorldLayer.LowSun).</summary>
    public void Fill(Vector3 fill, float low) => _stones.Fill(fill, low);
    /// <summary>The soil's own colour, linear: what the ground does to the light it throws back.</summary>
    public Vector3 Soil { get; private set; }
    /// <summary>How much the dark about the stones' feet shows by a high sun, by a low one, at night and in a storm.</summary>
    public Vector4 SeatNow { get; private set; }
    float _seamSeen, _seamsEnd;

    /// <summary>A chunk's rocks for the picture of the plain from high up, on FarStones' own thread: place, half its width, how narrow, how high its top stands, its way round.</summary>
    IEnumerable<(float X, float Z, float R, float Narrow, float High, float Yaw)> RocksFar(int k)
    {
        var c = _chunks[k];
        foreach (var r in c.Rocks)
        {
            var b = r.At.Basis; float wide = b.X.Length();
            yield return (c.I * ViewStyle.TerrainChunkM + r.At.Origin.X, c.J * ViewStyle.TerrainChunkM + r.At.Origin.Z, 0.45f * wide, Mathf.Clamp(b.Z.Length() / wide, 0.4f, 1), Math.Min(1, r.Up + 0.4f * b.Y.Length()), Mathf.Atan2(-b.X.Z, b.X.X));
        }
    }

    int AddBoulders()
    {
        var byChunk = new Dictionary<int, List<Rock>>();
        int count = 0;
        void Add(double x, double z, double diameterM, SplitMix64 rng, Color colour, float sink, bool block = false)
        {
            int ci = Math.Clamp((int)(x / ViewStyle.TerrainChunkM), 0, _chunksX - 1), cj = Math.Clamp((int)(z / ViewStyle.TerrainChunkM), 0, _chunksY - 1);
            float d = (float)diameterM;
            var basis = new Basis(Vector3.Up, (float)rng.Uniform(0, Mathf.Tau))
                .Rotated(Vector3.Right, (float)rng.Uniform(-0.3, 0.3))
                .Rotated(Vector3.Forward, (float)rng.Uniform(-0.25, 0.25))
                .Scaled(new Vector3(d, d * (float)rng.Uniform(0.45, 0.75), d * (float)rng.Uniform(0.7, 1.0)));
            var local = new Vector3((float)x - ci * ViewStyle.TerrainChunkM, 0, (float)z - cj * ViewStyle.TerrainChunkM);
            if (!byChunk.TryGetValue(cj * _chunksX + ci, out var list)) byChunk[cj * _chunksX + ci] = list = new();
            list.Add(new Rock(new Transform3D(basis, local), colour.Lightened((float)rng.Uniform(0, 0.2)), sink * d, count * 0.618f % 1f, !block && diameterM >= ViewStyle.BigRockM));
            count++;
        }
        // which there are, and where, is the map's (World/StoneField.cs)
        StoneField.Blocks(_map, (x, z, size, rng, kind, darker) => Add(x, z, size, rng,
            kind switch { StoneField.Block.Outcrop => ViewStyle.OutcropRock, StoneField.Block.Rubble => ViewStyle.Boulder.Darkened(darker), _ => ViewStyle.Boulder },
            kind switch { StoneField.Block.Terrain => 0.1f, StoneField.Block.Ground => 0.05f, StoneField.Block.Outcrop => -0.15f, _ => 0.12f }, block: kind == StoneField.Block.Rubble));
        foreach (var (k, list) in byChunk)
        {
            _chunks[k].Rocks = list.ToArray();
            SetRocks(_chunks[k], RocksOn(_land, _chunks[k]));
        }
        return count;
    }

    /// <summary>A chunk's rocks on the ground as it is now: they sink and rise with it, and go one by one as their spot is levelled.</summary>
    Lies[] RocksOn(Land land, Chunk c)
    {
        float x0 = c.I * ViewStyle.TerrainChunkM, z0 = c.J * ViewStyle.TerrainChunkM;
        var list = new List<Lies>(c.Rocks.Length);
        float High(double x, double y) => land.HeightAtMap(Math.Clamp(x, 0, _map.WidthM - 1), Math.Clamp(y, 0, _map.DepthM - 1));
        foreach (var r in c.Rocks)
        {
            double mx = x0 + r.At.Origin.X, my = z0 + r.At.Origin.Z;
            if (land.LevelledShare(_map.SimX(mx), _map.SimY(my)) > r.Goes) continue;
            float e = Math.Max(1, 0.6f * r.At.Basis.X.Length());
            list.Add(new(r.At with { Origin = r.At.Origin with { Y = land.HeightAtMap(mx, my) + r.Up } }, r.Colour, r.Big, new Color((High(mx + e, my) - High(mx - e, my)) / (2 * e), (High(mx, my + e) - High(mx, my - e)) / (2 * e), r.Up)));
        }
        return list.ToArray();
    }

    void SetRocks(Chunk c, Lies[] rocks)
    {
        foreach (var s in c.Seams) s.QueueFree();
        c.Seams.Clear();
        int shape = (c.I + 3 * c.J) % _rockMeshes.Length;
        c.RockNode?.QueueFree();
        c.RubbleNode?.QueueFree();
        c.BigNode?.QueueFree();
        c.RockNode = Set(rocks.Where(r => !r.Big && !Small(r)), _rockMeshes[shape], _rockSeams[shape]);
        c.RubbleNode = Set(rocks.Where(r => !r.Big && Small(r)), _rubbleMeshes[shape], _rubbleSeams[shape]);
        c.BigNode = Set(rocks.Where(r => r.Big), _bigMeshes[shape], _bigSeams[shape]);

        // most of the map's hundred thousand rocks are knee high: a pebble's shape does for them, and each is drawn for the shadows too
        static bool Small(Lies r) => r.At.Basis.X.Length() < ViewStyle.RubbleM;
        MultiMeshInstance3D? Set(IEnumerable<Lies> some, Mesh mesh, Mesh seam)
        {
            var items = some.ToArray();
            if (items.Length == 0) return null;
            var at = new Vector3(c.I * ViewStyle.TerrainChunkM, 0, c.J * ViewStyle.TerrainChunkM);
            var node = MultiMeshOf(mesh, items, at, ViewStyle.BoulderRangeM);
            node.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            AddChild(node);
            var round = MultiMeshOf(seam, items, at, _seamsEnd + 0.71f * ViewStyle.TerrainChunkM);
            round.MaterialOverride = _rockSeam;
            c.Seams.Add(round); AddChild(round);
            return node;
        }
    }

    sealed class GroundMesh
    {
        public readonly List<Vector3> Verts = new();
        public readonly List<Color> Colours = new();
        public readonly List<Vector2> Uvs = new();
        public readonly List<int> Idx = new();
    }

    /// <summary>The ground past each map edge: a skirt at the edge's height, then a wide ring fading into the haze.</summary>
    void AddSkirt()
    {
        float w = _chunksX * ViewStyle.TerrainChunkM, d = _chunksY * ViewStyle.TerrainChunkM;
        float s = ViewStyle.TerrainSkirtM, r = ViewStyle.TerrainRingM, f = ViewStyle.TerrainSkirtFade;
        var skirt = new GroundMesh();
        var ring = new GroundMesh();
        float SkirtFade(float u) => f * u / s;
        float[] skirtDepths = { 0, s };
        AddBand(skirt, (a, u) => new Vector2(a, -u), -s, w + s, 20, skirtDepths, SkirtFade);
        AddBand(skirt, (a, u) => new Vector2(a, d + u), -s, w + s, 20, skirtDepths, SkirtFade);
        AddBand(skirt, (a, u) => new Vector2(-u, a), 0, d, 20, skirtDepths, SkirtFade);
        AddBand(skirt, (a, u) => new Vector2(w + u, a), 0, d, 20, skirtDepths, SkirtFade);
        int steps = (int)Math.Round(r / ViewStyle.TerrainRingCellM);
        float far = ViewStyle.TerrainFarM;
        var ringDepths = Enumerable.Range(0, steps + 1).Select(k => s + r * k / steps).Concat(new[] { s + 2 * r, s + 4 * r, s + far }).ToArray();
        float RingFade(float u)
        {
            float t = Math.Clamp((u - s) / r, 0f, 1f);
            return f + (1 - f) * t * t * t;
        }
        float ringCell = ViewStyle.TerrainRingCellM;
        AddBand(ring, (a, u) => new Vector2(a, -u), -s - far, w + s + far, ringCell, ringDepths, RingFade);
        AddBand(ring, (a, u) => new Vector2(a, d + u), -s - far, w + s + far, ringCell, ringDepths, RingFade);
        AddBand(ring, (a, u) => new Vector2(-u, a), -s, d + s, ringCell, ringDepths, RingFade);
        AddBand(ring, (a, u) => new Vector2(w + u, a), -s, d + s, ringCell, ringDepths, RingFade);
        FaceUp(skirt);
        FaceUp(ring);
        AddChild(GroundNode(skirt, _skirtMaterial));
        AddChild(GroundNode(ring, _ringMaterial));
    }

    void AddBand(GroundMesh g, Func<float, float, Vector2> at, float a0, float a1, float stepM, float[] depths, Func<float, float> fade)
    {
        int seg = Math.Max(1, (int)Math.Ceiling((a1 - a0) / stepM));
        int across = depths.Length;
        int first = g.Verts.Count;
        for (int i = 0; i <= seg; i++)
        {
            float a = a0 + (a1 - a0) * i / seg;
            foreach (float u in depths)
            {
                var p = at(a, u);
                var q = new Vector2(Math.Clamp(p.X, 0, (float)_map.WidthM - 1), Math.Clamp(p.Y, 0, (float)_map.DepthM - 1));
                g.Verts.Add(new Vector3(p.X, _map.HeightAtMap(q.X, q.Y), p.Y));
                g.Colours.Add(SurfaceColour(_terrain.SurfaceAt(q.X, q.Y)));
                g.Uvs.Add(new Vector2(fade(u), 0));
            }
        }
        for (int i = 0; i < seg; i++)
            for (int j = 0; j < across - 1; j++)
            {
                int a = first + i * across + j, b = a + 1, c = a + across, e = c + 1;
                g.Idx.AddRange(new[] { a, c, b, b, c, e });
            }
    }

    static void FaceUp(GroundMesh g)
    {
        for (int t = 0; t + 2 < g.Idx.Count; t += 3)
        {
            var p0 = g.Verts[g.Idx[t]];
            var n = (g.Verts[g.Idx[t + 1]] - p0).Cross(g.Verts[g.Idx[t + 2]] - p0);
            if (n.Y > 0) (g.Idx[t + 1], g.Idx[t + 2]) = (g.Idx[t + 2], g.Idx[t + 1]);
        }
    }

    static MeshInstance3D GroundNode(GroundMesh g, Material material)
    {
        var normals = new Vector3[g.Verts.Count];
        var uv2 = new Vector2[g.Verts.Count];
        Array.Fill(normals, Vector3.Up);
        Array.Fill(uv2, new Vector2(0, 10));
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = g.Verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = g.Colours.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = g.Uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = uv2;
        arrays[(int)Mesh.ArrayType.Index] = g.Idx.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return new MeshInstance3D { Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    MultiMeshInstance3D MultiMeshOf(Mesh mesh, Lies[] items, Vector3 position, float rangeM)
    {
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = items.Length };
        for (int i = 0; i < items.Length; i++)
        {
            multi.SetInstanceTransform(i, items[i].At);
            multi.SetInstanceColor(i, items[i].Colour);
            multi.SetInstanceCustomData(i, items[i].Ground);
        }
        return new MultiMeshInstance3D
        {
            Multimesh = multi, MaterialOverride = _rockLook, Position = position,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = rangeM, VisibilityRangeEndMargin = 20,
        };
    }

    const string RingShader = """
        shader_type spatial;
        render_mode cull_disabled, shadows_disabled;

        uniform vec3 haze_colour : source_color;

        varying vec2 world_xz;
        varying float haze_fade;

        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            vec2 u = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
        }

        void vertex() {
            world_xz = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
            haze_fade = UV.x;
        }

        void fragment() {
            vec3 c = COLOR.rgb;
            c *= 0.9 + 0.2 * (0.6 * noise(world_xz * 0.012) + 0.4 * noise(world_xz * 0.05));
            c = mix(c, haze_colour, smoothstep(0.0, 1.0, haze_fade));
            ALBEDO = c;
            ROUGHNESS = 0.97;
            SPECULAR = 0.2;
        }
        """;
}
