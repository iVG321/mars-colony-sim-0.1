using System.Collections.Concurrent;
using MarsColony.Core.Rng;
using MarsColony.Core.World;

namespace MarsColony.Game.View;

/// The 4 × 4 km terrain (V2 Spec 5): 250 m chunks, each with three levels of detail chosen by distance (Godot's
/// visibility ranges), skirts so the seams between levels don't open, colour by feature from
/// <see cref="Terrain.SurfaceAt"/> and by slope in the shader, polygon cracks in patterned ground, and one boulder and
/// one pebble MultiMesh per chunk.
public partial class TerrainView : Node3D
{
    private sealed class Chunk
    {
        public int I, J;
        public Vector3 Centre;
        public MeshInstance3D? Lod0, Lod1, Lod2;
        public MultiMeshInstance3D? Pebbles;
        public bool Requested;
        public int Gen;   // terrain slice 3: bumped when a pad under the chunk changes, so an older build in flight is dropped
    }

    private sealed record MeshData(Vector3[] Vertices, Vector3[] Normals, Color[] Colours, Vector2[] Uv2, int[] Indices);
    private sealed record Lod0Result(Chunk Chunk, MeshData Mesh, (Transform3D, Color)[] Pebbles, int Gen);

    private Terrain _terrain = null!;
    private Chunk[] _chunks = [];
    private int _chunksX, _chunksY;
    private ShaderMaterial _material = null!;
    private StandardMaterial3D _rockMaterial = null!;
    private ShaderMaterial _skirtMaterial = null!, _ringMaterial = null!;
    private Mesh _pebbleMesh = null!;
    private List<Rect2> _keepClear = [];
    private readonly ConcurrentQueue<Lod0Result> _done = new();
    private int _inFlight;

    public bool Settled { get; private set; }

    public Func<double, double, bool>? OnTrack { get; set; }   // map metres; read on the chunk builders' threads (WearView.OnTrack)

    public void Build(Terrain terrain, List<Rect2> keepClear)
    {
        ulong startUsec = Time.GetTicksUsec();
        _terrain = terrain;
        _keepClear = keepClear;
        var w = terrain.World;
        Position = new Vector3(-(float)w.ZoneXM, 0, -(float)w.ZoneYM);
        _material = new ShaderMaterial { Shader = GD.Load<Shader>(GroundShaderPath) };
        _material.SetShaderParameter(Names.Of("rock_colour"), ViewStyle.TerrainRock);
        _material.SetShaderParameter(Names.Of("haze_colour"), ViewStyle.DaySkyHorizon);
        _material.SetShaderParameter(Names.Of("crack_colour"), ViewStyle.TerrainCrack);
        _rockMaterial = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f };   // the colours are sRGB (they drew pale before)
        _skirtMaterial = new ShaderMaterial { Shader = new Shader { Code = SkirtShader } };
        _skirtMaterial.SetShaderParameter(Names.Of("rock_colour"), ViewStyle.TerrainRock);
        _skirtMaterial.SetShaderParameter(Names.Of("haze_colour"), ViewStyle.DaySkyHorizon);
        _skirtMaterial.SetShaderParameter(Names.Of("crack_colour"), ViewStyle.TerrainCrack);
        Regolith(_material);
        Regolith(_skirtMaterial);
        _ringMaterial = new ShaderMaterial { Shader = new Shader { Code = RingShader } };
        _ringMaterial.SetShaderParameter(Names.Of("haze_colour"), ViewStyle.DaySkyHorizon);
        _pebbleMesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 6, Rings = 3 };   // a low lump (scaled flat per pebble); was a flat hexagon

        _chunksX = (int)Math.Ceiling(w.WidthM / ViewStyle.TerrainChunkM);
        _chunksY = (int)Math.Ceiling(w.DepthM / ViewStyle.TerrainChunkM);
        _chunks = new Chunk[_chunksX * _chunksY];
        var coarse = new MeshData[_chunks.Length * 2];
        Parallel.For(0, _chunks.Length, k =>
        {
            int i = k % _chunksX, j = k / _chunksX;
            coarse[2 * k] = ChunkMesh(i, j, ViewStyle.TerrainLodCells[1]);
            coarse[2 * k + 1] = ChunkMesh(i, j, ViewStyle.TerrainLodCells[2]);
        });
        float half = ViewStyle.TerrainChunkM / 2;
        for (int k = 0; k < _chunks.Length; k++)
        {
            int i = k % _chunksX, j = k / _chunksX;
            var c = _chunks[k] = new Chunk { I = i, J = j };
            c.Centre = new Vector3(i * ViewStyle.TerrainChunkM + half, (float)terrain.Height(i * ViewStyle.TerrainChunkM + half, j * ViewStyle.TerrainChunkM + half), j * ViewStyle.TerrainChunkM + half);
            c.Lod1 = AddMesh(c, coarse[2 * k], 0, ViewStyle.TerrainLodRangeM[1]);
            c.Lod2 = AddMesh(c, coarse[2 * k + 1], ViewStyle.TerrainLodRangeM[1], 0);
        }
        AddBoulders();
        AddSkirt();
        GD.Print($"Mars colony: terrain built in {(Time.GetTicksUsec() - startUsec) / 1000} ms ({_chunks.Length} chunks, {terrain.Features.Count} features)");
    }

    // terrain slice 2: the worn ground's two maps (WearView: the build zone at 2 m, the whole map at 4 m), read by the ground shader
    public void SetWear(Texture2D zone, Vector2 zoneSize, Texture2D map, Vector2 mapOrigin, Vector2 mapSize)
    {
        _material.SetShaderParameter(Names.Of("wear_zone"), zone);
        _material.SetShaderParameter(Names.Of("zone_size"), zoneSize);
        _material.SetShaderParameter(Names.Of("wear_map"), map);
        _material.SetShaderParameter(Names.Of("map_origin"), mapOrigin);
        _material.SetShaderParameter(Names.Of("map_size"), mapSize);
        _material.SetShaderParameter(Names.Of("wear_on"), 1f);
    }

    /// The ice map (2026-12-10): the survey's heatmap texture over the whole map, from IceMapView.
    public void SetIce(Texture2D map, Vector2 mapOrigin, Vector2 mapSize)
    {
        _material.SetShaderParameter(Names.Of("ice_map"), map);
        _material.SetShaderParameter(Names.Of("ice_origin"), mapOrigin);
        _material.SetShaderParameter(Names.Of("ice_size"), mapSize);
    }

    private float _iceOn = -1f, _iceFull = -1f;

    /// The faint frost of mapped deposits (always on) and the Ice overlay's full heatmap, 0 to 1 each.
    public void SetIceMode(float on, float full)
    {
        if (Mathf.Abs(on - _iceOn) < 0.002f && Mathf.Abs(full - _iceFull) < 0.002f) return;
        (_iceOn, _iceFull) = (on, full);
        _material.SetShaderParameter(Names.Of("ice_on"), on);
        _material.SetShaderParameter(Names.Of("ice_full"), full);
    }

    private float _frost = -1f, _storm = -1f;

    /// Shader pass 2, the weather on the ground: the morning frost's share and the dust storm's strength, 0 to 1 each (SiteView, from the outside
    /// air's temperature and the dust in the air). The skirt past the map takes them too.
    public void SetWeather(float frost, float storm)
    {
        if (Mathf.Abs(frost - _frost) < 0.002f && Mathf.Abs(storm - _storm) < 0.002f) return;
        (_frost, _storm) = (frost, storm);
        foreach (var m in new[] { _material, _skirtMaterial })
        {
            m.SetShaderParameter(Names.Of("frost"), frost);
            m.SetShaderParameter(Names.Of("storm"), storm);
        }
    }

    private static void Regolith(ShaderMaterial m)
    {
        m.SetShaderParameter(Names.Of("tex_dusty"), WorldLook.Dusty);
        m.SetShaderParameter(Names.Of("tex_gravel"), WorldLook.Gravel);
        m.SetShaderParameter(Names.Of("tex_rocky"), WorldLook.Rocky);
        m.SetShaderParameter(Names.Of("tex_sparse"), WorldLook.Sparse);
        m.SetShaderParameter(Names.Of("ground_ref"), new Vector3(ViewStyle.Ground.R, ViewStyle.Ground.G, ViewStyle.Ground.B));
        m.SetShaderParameter(Names.Of("tile_m"), ViewStyle.RegolithTileM);
        m.SetShaderParameter(Names.Of("tex_gain"), ViewStyle.RegolithGain);
        m.SetShaderParameter(Names.Of("tex_on"), ViewStyle.WorldTextures ? 1f : 0f);
        m.SetShaderParameter(Names.Of("frost_colour"), ViewStyle.TerrainFrost);
        m.SetShaderParameter(Names.Of("storm_dust"), ViewStyle.StormHaze);
        m.SetShaderParameter(Names.Of("storm_wind"), ViewStyle.StormWindMps);
    }

    public override void _Process(double delta)
    {
        if (_chunks.Length == 0 || GetViewport().GetCamera3D() is not { } camera) return;
        for (int built = 0; built < 2 && _done.TryDequeue(out var r); built++) Finish(r);
        if (ViewGround.Refresh() is { Count: > 0 } changed) Repave(changed);   // terrain slice 3: a pad was levelled or taken up

        var eye = ToLocal(camera.GlobalPosition);
        float near = ViewStyle.TerrainLodRangeM[0];
        var wanted = new List<(float D, Chunk C)>();
        foreach (var c in _chunks)
        {
            float d = eye.DistanceTo(c.Centre);
            if (d < near + ViewStyle.TerrainChunkM * 0.75f) { if (!c.Requested) wanted.Add((d, c)); }
            else if (d > 2 * near && c.Lod0 != null) Drop(c);
        }
        Settled = wanted.Count == 0 && _inFlight == 0 && _done.IsEmpty;
        foreach (var (_, c) in wanted.OrderBy(x => x.D))
        {
            if (_inFlight >= 4) break;
            c.Requested = true;
            BuildLod0(c);
        }
    }

    private void BuildLod0(Chunk c)
    {
        int gen = c.Gen;
        Interlocked.Increment(ref _inFlight);
        Task.Run(() =>
        {
            var result = new Lod0Result(c, ChunkMesh(c.I, c.J, ViewStyle.TerrainLodCells[0]), Pebbles(c), gen);
            _done.Enqueue(result);
            Interlocked.Decrement(ref _inFlight);
        });
    }

    /// Terrain slice 3: the chunks under changed pads (layout boxes) build their near level again, so the ground under a new building is levelled.
    private void Repave(List<(double X0, double Y0, double X1, double Y1)> boxes)
    {
        var w = _terrain.World;
        foreach (var c in _chunks)
        {
            double cx0 = c.I * (double)ViewStyle.TerrainChunkM - w.ZoneXM, cy0 = c.J * (double)ViewStyle.TerrainChunkM - w.ZoneYM;
            double cx1 = cx0 + ViewStyle.TerrainChunkM, cy1 = cy0 + ViewStyle.TerrainChunkM;
            if (!boxes.Any(b => b.X1 >= cx0 && b.X0 <= cx1 && b.Y1 >= cy0 && b.Y0 <= cy1)) continue;
            c.Gen++;
            if (c.Requested) BuildLod0(c);
        }
    }

    private void Finish(Lod0Result r)
    {
        var c = r.Chunk;
        if (!c.Requested || r.Gen != c.Gen) return; // dropped while it was being built, or a newer build of it is coming
        c.Lod0?.QueueFree();
        c.Pebbles?.QueueFree();
        c.Lod0 = AddMesh(c, r.Mesh, 0, ViewStyle.TerrainLodRangeM[0]);
        c.Lod1!.VisibilityRangeBegin = ViewStyle.TerrainLodRangeM[0];
        c.Pebbles = MultiMeshOf(_pebbleMesh, r.Pebbles, new Vector3(c.I * ViewStyle.TerrainChunkM, 0, c.J * ViewStyle.TerrainChunkM), ViewStyle.PebbleRangeM);
        AddChild(c.Pebbles);
    }

    private void Drop(Chunk c)
    {
        c.Lod0?.QueueFree();
        c.Pebbles?.QueueFree();
        c.Gen++;
        c.Lod0 = null;
        c.Pebbles = null;
        c.Requested = false;
        c.Lod1!.VisibilityRangeBegin = 0;
    }

    private MeshInstance3D AddMesh(Chunk c, MeshData m, float begin, float end)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = m.Vertices;
        arrays[(int)Mesh.ArrayType.Normal] = m.Normals;
        arrays[(int)Mesh.ArrayType.Color] = m.Colours;
        arrays[(int)Mesh.ArrayType.TexUV2] = m.Uv2;
        arrays[(int)Mesh.ArrayType.Index] = m.Indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var node = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = _material,
            Position = new Vector3(c.I * ViewStyle.TerrainChunkM, 0, c.J * ViewStyle.TerrainChunkM),
            // every level of a chunk has the same box, so its distance is the same and the ranges meet with no gap
            CustomAabb = new Aabb(new Vector3(0, -ViewStyle.TerrainBoxHalfHeightM, 0),
                new Vector3(ViewStyle.TerrainChunkM, 2 * ViewStyle.TerrainBoxHalfHeightM, ViewStyle.TerrainChunkM)),
            VisibilityRangeBegin = begin,
            VisibilityRangeEnd = end,
        };
        AddChild(node);
        return node;
    }

    private MeshData ChunkMesh(int ci, int cj, int cells)
    {
        float size = ViewStyle.TerrainChunkM, step = size / cells;
        double x0 = ci * (double)size, y0 = cj * (double)size;
        int n = cells + 1, nb = n + 2;
        var h = new float[nb * nb];
        for (int j = 0; j < nb; j++)
            for (int i = 0; i < nb; i++)
                h[j * nb + i] = ViewGround.AtWorld(x0 + (i - 1) * (double)step, y0 + (j - 1) * (double)step);   // slice 3: levelled under the pads
        float H(int i, int j) => h[(j + 1) * nb + i + 1];

        int skirtVerts = 4 * n;
        var verts = new Vector3[n * n + skirtVerts];
        var normals = new Vector3[verts.Length];
        var colours = new Color[verts.Length];
        var uv2 = new Vector2[verts.Length];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int v = j * n + i;
                verts[v] = new Vector3(i * step, H(i, j), j * step);
                normals[v] = new Vector3(H(i - 1, j) - H(i + 1, j), 2 * step, H(i, j - 1) - H(i, j + 1)).Normalized();
                var s = _terrain.SurfaceAt(x0 + i * (double)step, y0 + j * (double)step);
                colours[v] = SurfaceColour(s);
                uv2[v] = new Vector2((float)s.Patterned, (float)(s.PatternCellM > 0 ? s.PatternCellM : 10));
            }

        var idx = new List<int>(cells * cells * 6 + 4 * cells * 6);
        for (int j = 0; j < cells; j++)
            for (int i = 0; i < cells; i++)
            {
                int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                idx.AddRange([a, b, c, b, d, c]);
            }
        // skirts: each edge's vertices again, dropped by a few metres, joined to the edge
        float drop = 1 + step;
        int k = n * n;
        // the map's outer edges get no wall: the ground past them (AddSkirt) sits at the edge's height, and a wall would cast a shadow onto it
        var edges = new Func<int, int>[] { t => t, t => (n - 1) * n + t, t => t * n, t => t * n + n - 1 };
        bool[] outer = [cj == 0, cj == _chunksY - 1, ci == 0, ci == _chunksX - 1];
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
                uv2[k] = uv2[src];
            }
            if (outer[e]) continue;
            for (int t = 0; t < cells; t++)
            {
                int a = edge(t), b = edge(t + 1), c = start + t, d = start + t + 1;
                idx.AddRange([a, b, c, b, d, c]);
            }
        }
        return new MeshData(verts, normals, colours, uv2, idx.ToArray());
    }

    private static Color SurfaceColour(TerrainSurface s)
    {
        var c = ViewStyle.Ground;
        c = c.Lerp(ViewStyle.TerrainDune, (float)s.Dune);
        c = c.Lerp(ViewStyle.TerrainCraterFloor, (float)s.CraterFloor);
        c = c.Lerp(ViewStyle.TerrainRim, (float)s.CraterRim * 0.8f);
        c = c.Lerp(ViewStyle.TerrainRock, (float)s.Rock * 0.85f);
        // terrain slice 1: a fresh crater's ejecta is a shade lighter or darker than the plain; ripple patches are bright (the crests' relief
        // shades them in the light)
        if (s.Ejecta != 0) c = c.Lerp(s.Ejecta > 0 ? ViewStyle.TerrainEjectaLight : ViewStyle.TerrainEjectaDark, (float)Math.Abs(s.Ejecta) * 0.6f);
        c = c.Lerp(ViewStyle.TerrainRipple, (float)s.Ripple * 0.8f);
        return c; // Godot reads vertex colours as sRGB
    }

    private (Transform3D, Color)[] Pebbles(Chunk c)
    {
        var rng = new SplitMix64(ViewStyle.PebbleSeed + (ulong)(c.J * _chunksX + c.I));
        float size = ViewStyle.TerrainChunkM;
        double x0 = c.I * (double)size, y0 = c.J * (double)size;
        var list = new List<(Transform3D, Color)>(ViewStyle.PebblesPerChunk);
        for (int p = 0; p < ViewStyle.PebblesPerChunk; p++)
        {
            float x = (float)rng.Uniform(0, size), z = (float)rng.Uniform(0, size);
            float r = (float)rng.Uniform(ViewStyle.PebbleMinM, ViewStyle.PebbleMaxM);
            float stretch = (float)rng.Uniform(0.6, 1.0), yaw = (float)rng.Uniform(0, Mathf.Tau), shade = (float)rng.Uniform(0, 0.25);
            var world = new Vector2((float)(x0 + x), (float)(y0 + z));
            if (_keepClear.Any(a => a.Grow(r).HasPoint(world))) continue;
            if (OnTrack?.Invoke(world.X, world.Y) == true) continue;   // terrain slice 2: traffic pushed the small stones off its track
            float y = ViewGround.AtWorld(world.X, world.Y);
            var basis = new Basis(Vector3.Up, yaw).Scaled(new Vector3(r, r * 0.45f, r * stretch));
            list.Add((new Transform3D(basis, new Vector3(x, y + 0.1f * r, z)), ViewStyle.Pebble.Lightened(shade)));
        }
        return list.ToArray();
    }

    private void AddBoulders()
    {
        // a coarse faceted lump: at 5 x 3 segments the light picks out flat faces, more like a broken rock than a ball
        var mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 5, Rings = 3 };
        var byChunk = new Dictionary<int, List<(Transform3D, Color)>>();
        void Add(double x, double z, double diameterM, SplitMix64 rng, Color colour, float sink)
        {
            int ci = Math.Clamp((int)(x / ViewStyle.TerrainChunkM), 0, _chunksX - 1), cj = Math.Clamp((int)(z / ViewStyle.TerrainChunkM), 0, _chunksY - 1);
            float d = (float)diameterM;
            var basis = new Basis(Vector3.Up, (float)rng.Uniform(0, Mathf.Tau))
                .Rotated(Vector3.Right, (float)rng.Uniform(-0.3, 0.3))
                .Rotated(Vector3.Forward, (float)rng.Uniform(-0.25, 0.25))
                .Scaled(new Vector3(d, d * (float)rng.Uniform(0.45, 0.75), d * (float)rng.Uniform(0.7, 1.0)));
            float y = ViewGround.AtWorld(x, z);   // terrain slice 3: rocks sit on the drawn ground
            var local = new Vector3((float)x - ci * ViewStyle.TerrainChunkM, y + sink * d, (float)z - cj * ViewStyle.TerrainChunkM);
            if (!byChunk.TryGetValue(cj * _chunksX + ci, out var list)) byChunk[cj * _chunksX + ci] = list = [];
            list.Add((new Transform3D(basis, local), colour.Lightened((float)rng.Uniform(0, 0.2))));
        }
        var boulders = _terrain.Boulders;
        for (int b = 0; b < boulders.Count; b++)
            Add(boulders[b].X, boulders[b].Y, boulders[b].DiameterM, new SplitMix64(ViewStyle.PebbleSeed ^ (ulong)b), ViewStyle.Boulder, 0.1f);
        // terrain slice 1: the obstacle layer's boulders (the halos, blotches and talus the sim blocks), and rocks heaped on each outcrop
        var ground = _terrain.Ground;
        for (int b = 0; b < ground.Boulders.Count; b++)
        {
            var g = ground.Boulders[b];
            Add(g.X, g.Y, g.DiameterM, new SplitMix64(ViewStyle.PebbleSeed + 0x51ED27 * (ulong)(b + 1)), ViewStyle.Boulder, 0.05f);
        }
        for (int o = 0; o < ground.Outcrops.Count; o++)
        {
            var oc = ground.Outcrops[o];
            var rng = new SplitMix64(oc.Noise);
            int n = (int)(oc.RadiusM * oc.RadiusM * 0.12);
            for (int k = 0; k < n; k++)
            {
                double x = oc.X + rng.Uniform(-1, 1) * oc.RadiusM, z = oc.Y + rng.Uniform(-1, 1) * oc.RadiusM;
                if (ground.KindAt(x, z) != GroundKind.Outcrop) continue;
                Add(x, z, rng.Uniform(1.5, Math.Max(2, oc.HeightM * 1.4)), rng, ViewStyle.OutcropRock, -0.15f);
            }
        }
        // terrain slice 3: rocks strewn on the relief's rubble (talus under the scarps, rock fields): one to three per blocked 2 m cell, so
        // the ground the crew can't cross reads as a jumble of blocks, the way HiRISE shows talus aprons and boulder fields
        int rubble = 0;
        foreach (var (rx, ry) in ViewGround.RubbleWorld())
        {
            var rng = new SplitMix64(ViewStyle.PebbleSeed ^ ((ulong)(rx * 2) * 0x9E3779B1UL + (ulong)(ry * 2) * 0x85EBCA77UL));
            int n = 2 + (int)rng.Uniform(0, 2.5);
            for (int k = 0; k < n; k++)
            {
                // a heavy tail, as rock counts fall off with size (Golombek & Rapp 1997): mostly half-metre blocks, now and then a 2-3 m one
                double size = 0.35 + 2.6 * Math.Pow(rng.Uniform(0, 1), 3.2);
                var tint = ViewStyle.Boulder.Darkened((float)rng.Uniform(0, 0.25));
                Add(rx + rng.Uniform(-1.1, 1.1), ry + rng.Uniform(-1.1, 1.1), size, rng, tint, 0.12f);
            }
            rubble++;
        }
        GD.Print($"terrain: {rubble} rubble cells strewn with rocks");
        foreach (var (k, list) in byChunk)
        {
            var node = MultiMeshOf(mesh, list.ToArray(), new Vector3(k % _chunksX * ViewStyle.TerrainChunkM, 0, k / _chunksX * ViewStyle.TerrainChunkM), ViewStyle.BoulderRangeM);
            node.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            AddChild(node);
        }
    }

    /// The ground past each map edge, as one mesh of strips (vertex colour, UV.x = the haze fade).
    private sealed class GroundMesh
    {
        public readonly List<Vector3> Verts = [];
        public readonly List<Color> Colours = [];
        public readonly List<Vector2> Uvs = [];
        public readonly List<int> Idx = [];
    }

    private void AddSkirt()
    {
        float w = _chunksX * ViewStyle.TerrainChunkM, d = _chunksY * ViewStyle.TerrainChunkM;
        float s = ViewStyle.TerrainSkirtM, r = ViewStyle.TerrainRingM, f = ViewStyle.TerrainSkirtFade;
        var skirt = new GroundMesh();
        var ring = new GroundMesh();

        // each line: u metres out from the map's edge (0 at the edge), the haze linear out to the skirt's outer line
        float SkirtFade(float u) => f * u / s;
        float[] skirtDepths = [0, s];
        AddBand(skirt, (a, u) => new Vector2(a, -u), -s, w + s, 20, skirtDepths, SkirtFade);    // south
        AddBand(skirt, (a, u) => new Vector2(a, d + u), -s, w + s, 20, skirtDepths, SkirtFade); // north
        AddBand(skirt, (a, u) => new Vector2(-u, a), 0, d, 20, skirtDepths, SkirtFade);         // west
        AddBand(skirt, (a, u) => new Vector2(w + u, a), 0, d, 20, skirtDepths, SkirtFade);      // east

        // the ring: from the skirt's outer line out r further; the haze comes in only over its outer part
        int steps = (int)Math.Round(r / ViewStyle.TerrainRingCellM);
        var ringDepths = Enumerable.Range(0, steps + 1).Select(k => s + r * k / steps).ToArray();
        float RingFade(float u)
        {
            float t = Math.Clamp((u - s) / r, 0f, 1f);
            return f + (1 - f) * t * t * t;
        }
        float ringCell = ViewStyle.TerrainRingCellM;
        AddBand(ring, (a, u) => new Vector2(a, -u), -s - r, w + s + r, ringCell, ringDepths, RingFade);    // south
        AddBand(ring, (a, u) => new Vector2(a, d + u), -s - r, w + s + r, ringCell, ringDepths, RingFade); // north
        AddBand(ring, (a, u) => new Vector2(-u, a), -s, d + s, ringCell, ringDepths, RingFade);            // west, corner to corner
        AddBand(ring, (a, u) => new Vector2(w + u, a), -s, d + s, ringCell, ringDepths, RingFade);         // east, corner to corner

        FaceUp(skirt);
        FaceUp(ring);
        AddChild(GroundNode(skirt, _skirtMaterial));
        AddChild(GroundNode(ring, _ringMaterial));
    }

    private void AddBand(GroundMesh g, Func<float, float, Vector2> at, float a0, float a1, float stepM, float[] depths, Func<float, float> fade)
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
                var q = new Vector2(Math.Clamp(p.X, 0, _chunksX * ViewStyle.TerrainChunkM), Math.Clamp(p.Y, 0, _chunksY * ViewStyle.TerrainChunkM)); // the ground there is the map's edge, pushed out
                g.Verts.Add(new Vector3(p.X, (float)_terrain.Height(q.X, q.Y), p.Y));
                g.Colours.Add(SurfaceColour(_terrain.SurfaceAt(q.X, q.Y)));
                g.Uvs.Add(new Vector2(fade(u), 0));
            }
        }
        for (int i = 0; i < seg; i++)
            for (int j = 0; j < across - 1; j++)
            {
                int a = first + i * across + j, b = a + 1, c = a + across, e = c + 1; // a, c: along i; b, e: the next depth out
                g.Idx.AddRange([a, c, b, b, c, e]);
            }
    }

    private static void FaceUp(GroundMesh g)
    {
        for (int t = 0; t + 2 < g.Idx.Count; t += 3)
        {
            var p0 = g.Verts[g.Idx[t]];
            var n = (g.Verts[g.Idx[t + 1]] - p0).Cross(g.Verts[g.Idx[t + 2]] - p0);
            if (n.Y > 0) (g.Idx[t + 1], g.Idx[t + 2]) = (g.Idx[t + 2], g.Idx[t + 1]);
        }
    }

    private MeshInstance3D GroundNode(GroundMesh g, Material material)
    {
        var normals = new Vector3[g.Verts.Count];
        var uv2 = new Vector2[g.Verts.Count];
        Array.Fill(normals, Vector3.Up);
        Array.Fill(uv2, new Vector2(0, 10)); // no patterned ground out here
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

    private MultiMeshInstance3D MultiMeshOf(Mesh mesh, (Transform3D, Color)[] items, Vector3 position, float rangeM)
    {
        var multi = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            InstanceCount = items.Length,
        };
        for (int i = 0; i < items.Length; i++)
        {
            multi.SetInstanceTransform(i, items[i].Item1);
            multi.SetInstanceColor(i, items[i].Item2);
        }
        return new MultiMeshInstance3D
        {
            Multimesh = multi,
            MaterialOverride = _rockMaterial,
            Position = position,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = rangeM,
            VisibilityRangeEndMargin = 20,
        };
    }


    public const string GroundShaderPath = "res://art/shaders/ground.gdshader";   // terrain slice 2: the ground's shader file

    private static string SkirtShader => GD.Load<Shader>(GroundShaderPath).Code.Replace("render_mode cull_disabled;", "render_mode cull_disabled, shadows_disabled;");

    private const string RingShader = """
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
            haze_fade = UV.x;   // 0 at the skirt's edge, 1 at the ring's far edge (AddSkirt)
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
