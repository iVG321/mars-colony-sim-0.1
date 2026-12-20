using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// The map's ground (World layer, vehicles design step 1): the old game's TerrainView, ported. 250 m chunks with three levels of detail
/// chosen by distance (Godot's visibility ranges; the near level built on a worker thread when the camera comes close), skirts so the seams
/// don't open, colour by feature (<see cref="Terrain.SurfaceAt"/>) and by slope in the ground shader, and boulders, outcrop rocks and the
/// relief's rubble as one MultiMesh per chunk. Heights are the sim's own baked grid (<see cref="WorldMap.HeightAtMap"/>), so a colonist
/// standing at a height in the sim stands on this ground. Draws only: the map never changes during a run.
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
        public MeshInstance3D? Lod0, Lod1, Lod2;
        public MultiMeshInstance3D? Pebbles;
        public bool Requested;
        public int Gen;
    }

    sealed record MeshData(Vector3[] Vertices, Vector3[] Normals, Color[] Colours, Vector2[] Uv2, int[] Indices);
    sealed record Lod0Result(Chunk Chunk, MeshData Mesh, (Transform3D, Color)[] Pebbles, int Gen);

    WorldMap _map = null!;
    Terrain _terrain = null!;
    Chunk[] _chunks = Array.Empty<Chunk>();
    int _chunksX, _chunksY;
    ShaderMaterial _material = null!, _skirtMaterial = null!, _ringMaterial = null!;
    StandardMaterial3D _rockMaterial = null!;
    Mesh _pebbleMesh = null!;
    List<Rect2> _keepClear = new();   // map metres: building footprints, no pebbles on them
    readonly ConcurrentQueue<Lod0Result> _done = new();
    int _inFlight;

    public const string GroundShaderPath = "res://art/shaders/ground.gdshader";

    /// <summary>The material the ground draws with (the fog and the ice map set their uniforms on it).</summary>
    public ShaderMaterial Material => _material;

    public void Build(WorldMap map, IEnumerable<Rect2> footprintsSim)
    {
        ulong startUsec = Time.GetTicksUsec();
        _map = map;
        _terrain = map.Terrain;
        // footprints from sim metres (x east, y north; Rect2 position = min corner) to map metres
        _keepClear = footprintsSim.Select(r => new Rect2((float)map.MapX(r.Position.X), (float)map.MapY(r.End.Y), r.Size)).ToList();
        Position = new Vector3((float)map.X0, 0, -(float)map.Y1);
        _material = new ShaderMaterial { Shader = GD.Load<Shader>(GroundShaderPath) };
        _skirtMaterial = new ShaderMaterial { Shader = new Shader { Code = GD.Load<Shader>(GroundShaderPath).Code.Replace("render_mode cull_disabled;", "render_mode cull_disabled, shadows_disabled;") } };
        foreach (var m in new[] { _material, _skirtMaterial })
        {
            m.SetShaderParameter("rock_colour", ViewStyle.TerrainRock);
            m.SetShaderParameter("haze_colour", ViewStyle.DaySkyHorizon);
            m.SetShaderParameter("crack_colour", ViewStyle.TerrainCrack);
            Regolith(m);
        }
        _ringMaterial = new ShaderMaterial { Shader = new Shader { Code = RingShader } };
        _ringMaterial.SetShaderParameter("haze_colour", ViewStyle.DaySkyHorizon);
        _rockMaterial = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f };
        _pebbleMesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 6, Rings = 3 };

        _chunksX = (int)Math.Ceiling(map.WidthM / ViewStyle.TerrainChunkM);
        _chunksY = (int)Math.Ceiling(map.DepthM / ViewStyle.TerrainChunkM);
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
            c.Centre = new Vector3(i * ViewStyle.TerrainChunkM + half, map.HeightAtMap(i * ViewStyle.TerrainChunkM + half, j * ViewStyle.TerrainChunkM + half), j * ViewStyle.TerrainChunkM + half);
            c.Lod1 = AddMesh(c, coarse[2 * k], 0, ViewStyle.TerrainLodRangeM[1]);
            c.Lod2 = AddMesh(c, coarse[2 * k + 1], ViewStyle.TerrainLodRangeM[1], 0);
        }
        int rocks = AddBoulders();
        AddSkirt();
        GD.Print($"terrain: seed {map.Seed}, {_chunks.Length} chunks, {rocks} rocks, built in {(Time.GetTicksUsec() - startUsec) / 1000} ms (sim bake {map.BakeMs:0} ms)");
    }

    static void Regolith(ShaderMaterial m)
    {
        m.SetShaderParameter("tex_dusty", GD.Load<Texture2D>("res://art/world/ground_regolith_dusty_02.jpg"));
        m.SetShaderParameter("tex_gravel", GD.Load<Texture2D>("res://art/world/ground_regolith_gravel_01.jpg"));
        m.SetShaderParameter("tex_rocky", GD.Load<Texture2D>("res://art/world/ground_regolith_rocky_04.jpg"));
        m.SetShaderParameter("tex_sparse", GD.Load<Texture2D>("res://art/world/ground_regolith_sparse_03.jpg"));
        m.SetShaderParameter("ground_ref", new Vector3(ViewStyle.Ground.R, ViewStyle.Ground.G, ViewStyle.Ground.B));
        m.SetShaderParameter("tile_m", ViewStyle.RegolithTileM);
        m.SetShaderParameter("tex_gain", ViewStyle.RegolithGain);
        m.SetShaderParameter("tex_on", ViewStyle.WorldTextures ? 1f : 0f);
        m.SetShaderParameter("frost_colour", ViewStyle.TerrainFrost);
        m.SetShaderParameter("storm_dust", ViewStyle.StormHaze);
        m.SetShaderParameter("storm_wind", ViewStyle.StormWindMps);
    }

    float _storm = -1f;

    /// <summary>The dust storm on the ground (0 to 1, from the snapshot's insolation): streaks drift along the wind. A look only.</summary>
    public void SetStorm(float storm)
    {
        if (Mathf.Abs(storm - _storm) < 0.002f) return;
        _storm = storm;
        _material.SetShaderParameter("storm", storm);
        _skirtMaterial.SetShaderParameter("storm", storm);
    }

    /// <summary>True when every chunk near the camera has its near level (screenshots wait for it).</summary>
    public bool Settled { get; private set; }

    public override void _Process(double delta)
    {
        if (_chunks.Length == 0 || GetViewport().GetCamera3D() is not { } camera) return;
        for (int built = 0; built < 2 && _done.TryDequeue(out var r); built++) Finish(r);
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

    void BuildLod0(Chunk c)
    {
        int gen = c.Gen;
        Interlocked.Increment(ref _inFlight);
        Task.Run(() =>
        {
            _done.Enqueue(new Lod0Result(c, ChunkMesh(c.I, c.J, ViewStyle.TerrainLodCells[0]), Pebbles(c), gen));
            Interlocked.Decrement(ref _inFlight);
        });
    }

    void Finish(Lod0Result r)
    {
        var c = r.Chunk;
        if (!c.Requested || r.Gen != c.Gen) return;
        c.Lod0?.QueueFree();
        c.Pebbles?.QueueFree();
        c.Lod0 = AddMesh(c, r.Mesh, 0, ViewStyle.TerrainLodRangeM[0]);
        c.Lod1!.VisibilityRangeBegin = ViewStyle.TerrainLodRangeM[0];
        c.Pebbles = MultiMeshOf(_pebbleMesh, r.Pebbles, new Vector3(c.I * ViewStyle.TerrainChunkM, 0, c.J * ViewStyle.TerrainChunkM), ViewStyle.PebbleRangeM);
        AddChild(c.Pebbles);
    }

    void Drop(Chunk c)
    {
        c.Lod0?.QueueFree();
        c.Pebbles?.QueueFree();
        c.Gen++;
        c.Lod0 = null;
        c.Pebbles = null;
        c.Requested = false;
        c.Lod1!.VisibilityRangeBegin = 0;
    }

    MeshInstance3D AddMesh(Chunk c, MeshData m, float begin, float end)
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
            CustomAabb = new Aabb(new Vector3(0, -ViewStyle.TerrainBoxHalfHeightM, 0),
                new Vector3(ViewStyle.TerrainChunkM, 2 * ViewStyle.TerrainBoxHalfHeightM, ViewStyle.TerrainChunkM)),
            VisibilityRangeBegin = begin,
            VisibilityRangeEnd = end,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        AddChild(node);
        return node;
    }

    MeshData ChunkMesh(int ci, int cj, int cells)
    {
        float size = ViewStyle.TerrainChunkM, step = size / cells;
        double x0 = ci * (double)size, y0 = cj * (double)size;
        int n = cells + 1, nb = n + 2;
        var h = new float[nb * nb];
        for (int j = 0; j < nb; j++)
            for (int i = 0; i < nb; i++)
                h[j * nb + i] = _map.HeightAtMap(x0 + (i - 1) * (double)step, y0 + (j - 1) * (double)step);
        float H(int i, int j) => h[(j + 1) * nb + i + 1];

        var verts = new Vector3[n * n + 4 * n];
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
                uv2[k] = uv2[src];
            }
            if (outer[e]) continue;
            for (int t = 0; t < cells; t++)
            {
                int a = edge(t), b = edge(t + 1), c = start + t, d = start + t + 1;
                idx.AddRange(new[] { a, b, c, b, d, c });
            }
        }
        return new MeshData(verts, normals, colours, uv2, idx.ToArray());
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

    (Transform3D, Color)[] Pebbles(Chunk c)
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
            var at = new Vector2((float)(x0 + x), (float)(y0 + z));
            if (_keepClear.Any(a => a.Grow(r).HasPoint(at))) continue;
            float y = _map.HeightAtMap(at.X, at.Y);
            var basis = new Basis(Vector3.Up, yaw).Scaled(new Vector3(r, r * 0.45f, r * stretch));
            list.Add((new Transform3D(basis, new Vector3(x, y + 0.1f * r, z)), ViewStyle.Pebble.Lightened(shade)));
        }
        return list.ToArray();
    }

    int AddBoulders()
    {
        var mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 5, Rings = 3 };
        var byChunk = new Dictionary<int, List<(Transform3D, Color)>>();
        int count = 0;
        void Add(double x, double z, double diameterM, SplitMix64 rng, Color colour, float sink)
        {
            int ci = Math.Clamp((int)(x / ViewStyle.TerrainChunkM), 0, _chunksX - 1), cj = Math.Clamp((int)(z / ViewStyle.TerrainChunkM), 0, _chunksY - 1);
            float d = (float)diameterM;
            var basis = new Basis(Vector3.Up, (float)rng.Uniform(0, Mathf.Tau))
                .Rotated(Vector3.Right, (float)rng.Uniform(-0.3, 0.3))
                .Rotated(Vector3.Forward, (float)rng.Uniform(-0.25, 0.25))
                .Scaled(new Vector3(d, d * (float)rng.Uniform(0.45, 0.75), d * (float)rng.Uniform(0.7, 1.0)));
            float y = _map.HeightAtMap(x, z);
            var local = new Vector3((float)x - ci * ViewStyle.TerrainChunkM, y + sink * d, (float)z - cj * ViewStyle.TerrainChunkM);
            if (!byChunk.TryGetValue(cj * _chunksX + ci, out var list)) byChunk[cj * _chunksX + ci] = list = new();
            list.Add((new Transform3D(basis, local), colour.Lightened((float)rng.Uniform(0, 0.2))));
            count++;
        }
        var boulders = _terrain.Boulders;
        for (int b = 0; b < boulders.Count; b++)
            Add(boulders[b].X, boulders[b].Y, boulders[b].DiameterM, new SplitMix64(ViewStyle.PebbleSeed ^ (ulong)b), ViewStyle.Boulder, 0.1f);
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
        // the relief's rubble (talus under the scarps, rock fields): a jumble of blocks on each blocked cell, sizes with a heavy tail
        // (Golombek & Rapp 1997: mostly half-metre blocks, now and then a 2-3 m one)
        var rubble = _map.Rubble;
        double cell = _map.CellM;
        for (int c = 0; c < rubble.Length; c++)
        {
            if (!rubble[c]) continue;
            double rx = (c % _map.W + 0.5) * cell, ry = (c / _map.W + 0.5) * cell;
            var rng = new SplitMix64(ViewStyle.PebbleSeed ^ ((ulong)c * 0x9E3779B1UL));
            int n = 1 + (int)rng.Uniform(0, 2.5);
            for (int k = 0; k < n; k++)
            {
                double size = 0.35 + 2.6 * Math.Pow(rng.Uniform(0, 1), 3.2);
                Add(rx + rng.Uniform(-0.55, 0.55) * cell, ry + rng.Uniform(-0.55, 0.55) * cell, size, rng, ViewStyle.Boulder.Darkened((float)rng.Uniform(0, 0.25)), 0.12f);
            }
        }
        foreach (var (k, list) in byChunk)
        {
            var node = MultiMeshOf(mesh, list.ToArray(), new Vector3(k % _chunksX * ViewStyle.TerrainChunkM, 0, k / _chunksX * ViewStyle.TerrainChunkM), ViewStyle.BoulderRangeM);
            node.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            AddChild(node);
        }
        return count;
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
        var ringDepths = Enumerable.Range(0, steps + 1).Select(k => s + r * k / steps).ToArray();
        float RingFade(float u)
        {
            float t = Math.Clamp((u - s) / r, 0f, 1f);
            return f + (1 - f) * t * t * t;
        }
        float ringCell = ViewStyle.TerrainRingCellM;
        AddBand(ring, (a, u) => new Vector2(a, -u), -s - r, w + s + r, ringCell, ringDepths, RingFade);
        AddBand(ring, (a, u) => new Vector2(a, d + u), -s - r, w + s + r, ringCell, ringDepths, RingFade);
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

    MultiMeshInstance3D MultiMeshOf(Mesh mesh, (Transform3D, Color)[] items, Vector3 position, float rangeM)
    {
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = items.Length };
        for (int i = 0; i < items.Length; i++)
        {
            multi.SetInstanceTransform(i, items[i].Item1);
            multi.SetInstanceColor(i, items[i].Item2);
        }
        return new MultiMeshInstance3D
        {
            Multimesh = multi, MaterialOverride = _rockMaterial, Position = position,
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
