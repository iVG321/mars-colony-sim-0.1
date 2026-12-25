using System.Collections.Concurrent;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// The worn ground on the card (real tracks, 24 Dec): the ways the sim remembers (WornSnap) baked by WearBake into tiles of the ground where somebody went, and read by
/// art/shaders/ground.gdshader. Every such tile has a coarse picture (half a metre a pixel, with smaller ones), so wear shows from as far off as the base does; those near
/// the camera a fine one too. The fine picture's third size is the coarse one's first, so one hands over to the other without a step. Bare ground has no tile and costs
/// one read of a small map that says so. All on a worker, only tiles with something new in them, a few sent to the card a frame.
/// Round the base the trodden cells (FootSnap) stay as they were: the soft scuffing about where people work.
/// </summary>
public sealed class WearLayer
{
    readonly TerrainLayer _terrain;
    readonly WearRules _q;
    readonly WearBake _bake;
    readonly double _stepWheel, _stepBoot;
    readonly WorldMap _map;
    readonly int _across, _down;

    sealed class Tile { public int I, J, Far = -1, Near = -1, Boot = -1; public MultiMeshInstance3D? Prints; public Land? On; public int Key; public bool FarDue = true, NearDue = true; public List<int> Spots = new(); public double Off; public int Runs; }
    sealed record Ready(Tile Tile, byte[] Near, byte[] Boots, float[] Prints, byte[] Far, int Key);

    // the worker's own (one job at a time)
    readonly Dictionary<int, Tile> _tiles = new();
    WornSnap? _binned;
    // the view's
    readonly ConcurrentQueue<(List<Ready> Baked, int Left, List<Tile> Gone)> _done = new();
    readonly Queue<Ready> _send = new();
    Task? _job;
    int _left = 1;
    float _dust = -1;
    Vector2 _bakedAt = new(float.MaxValue, 0);
    Texture2DArray _farTiles = null!, _nearTiles = null!, _bootTiles = null!;
    readonly Node3D _prints = new() { Name = "WornPrints" };
    readonly PrintLayer _soles;
    readonly Mesh _sole = PrintLayer.NewSole();
    readonly Tile?[] _nearHeld, _bootHeld;
    readonly Stack<int> _farFree = new();
    readonly byte[] _where;
    ImageTexture _whereMap = null!;
    bool _whereNew;

    readonly ShaderMaterial _tread;

    /// <param name="tread">The last trips' tread (TyreMarks): it reads the same tiles, to keep off a packed road.</param>
    public WearLayer(TerrainLayer terrain, WorldMap map, WearRules rules, MarsColony.Data.GameData data, PrintLayer soles, ShaderMaterial tread)
    {
        _tread = tread;
        _soles = soles; soles.AddChild(_prints);
        _terrain = terrain; _map = map; _q = rules; _bake = new WearBake(rules);
        var vr = data.VehicleRules;
        _stepWheel = vr?.Need("look_wheel_m") ?? 2; _stepBoot = vr?.Need("look_boot_m") ?? 1;
        _across = (int)Math.Ceiling(map.WidthM / rules.TileM); _down = (int)Math.Ceiling(map.DepthM / rules.TileM);
        _where = new byte[_across * _down * 4];
        _nearHeld = new Tile?[rules.NearTiles]; _bootHeld = new Tile?[rules.BootTiles];
        Grow(64);
        _nearTiles = Blank(rules.Pixels + 8, rules.NearTiles); _bootTiles = Blank(rules.Pixels + 8, rules.BootTiles);
        _whereMap = ImageTexture.CreateFromImage(Image.CreateFromData(_across, _down, false, Image.Format.Rgba8, _where));
        var m = terrain.Material;
        m.SetShaderParameter("wear_near", _nearTiles); m.SetShaderParameter("wear_boots", _bootTiles);
        m.SetShaderParameter("boot_edge_m", WearBake.BootEdgeM); m.SetShaderParameter("boot_ragged_m", (float)rules.Boots.RaggedM); m.SetShaderParameter("wear_grain", rules.PressedGrain); m.SetShaderParameter("pressed_high_m", rules.PressedHighM);
        var st = rules.Boots.Stages; m.SetShaderParameter("boot_scuff", Enumerable.Range(0, 9).Select(k => (float)st[Math.Clamp(k - 1, 0, st.Length - 1)].Scuff).ToArray());
        foreach (var of in terrain.Loose.Append(m).Append(tread).Append(soles.Look))
        {
            of.SetShaderParameter("wear_where", _whereMap); of.SetShaderParameter("wear_origin", new Vector2((float)map.X0, (float)-map.Y1));
            of.SetShaderParameter("wear_tile_m", (float)rules.TileM); of.SetShaderParameter("wear_pixels", (float)rules.Pixels);
        }
        m.SetShaderParameter("wear_dark", WearBake.DarkMost); m.SetShaderParameter("wear_high_m", WearBake.HighM);
        m.SetShaderParameter("dust_colour", rules.DustColour); foreach (var of in terrain.Soils) of.SetShaderParameter("wear_soft_light", rules.SoftLight); m.SetShaderParameter("wear_relief", rules.WearRelief);
        m.SetShaderParameter("dust_grain", rules.DustGrain); m.SetShaderParameter("wear_crust", rules.Crust); m.SetShaderParameter("wear_crust_m", rules.CrustM); m.SetShaderParameter("path_crust_m", rules.PathCrustM); m.SetShaderParameter("path_crust_turn", Mathf.DegToRad(rules.PathCrustTurn)); m.SetShaderParameter("path_whole", rules.PathWhole); m.SetShaderParameter("path_patch_m", new Vector2((float)rules.Boots.RockLongM, (float)rules.Boots.RockWideM)); m.SetShaderParameter("crust_high_m", rules.CrustHighM);
        m.SetShaderParameter("crust_sand", rules.CrustSand);
    }

    static Texture2DArray Blank(int side, int layers)
    {
        var images = new Godot.Collections.Array<Image>();
        var one = Image.CreateEmpty(side, side, true, Image.Format.Rgba8);
        for (int k = 0; k < layers; k++) images.Add(one);
        var t = new Texture2DArray(); t.CreateFromImages(images); return t;
    }

    int _farRoom;
    readonly List<Tile?> _farHeld = new();
    /// <summary>Room for this many coarse tiles. The ones on the card are baked again, which a growing colony hardly ever asks for.</summary>
    void Grow(int room)
    {
        room = Math.Min(room, _q.MostTiles);
        _farTiles = Blank(_q.Pixels / 4 + 8, room);
        _farFree.Clear();
        for (int k = room - 1; k >= 0; k--) { while (_farHeld.Count <= k) _farHeld.Add(null); if (_farHeld[k] is { } t && _farBytes.TryGetValue(t, out var b)) _farTiles.UpdateLayer(FarImage(b), k); else _farFree.Push(k); }
        _farRoom = room;
        _terrain.Material.SetShaderParameter("wear_far", _farTiles); foreach (var of in _terrain.Loose) of.SetShaderParameter("wear_far", _farTiles); _tread.SetShaderParameter("wear_far", _farTiles); _soles.Look.SetShaderParameter("wear_far", _farTiles);
    }
    readonly Dictionary<Tile, byte[]> _farBytes = new();
    Image FarImage(byte[] b) { int s = _q.Pixels / 4 + 8; return Image.CreateFromData(s, s, true, Image.Format.Rgba8, b); }

    /// <summary>True when the ground shows all it should (screenshots wait for it).</summary>
    public bool Settled => _job == null && _left == 0 && _send.Count == 0 && _done.IsEmpty;

    /// <summary>Each frame: what a worker has ready goes to the card, and the next lot starts.</summary>
    public void Draw(WornSnap? s, Vector3 focus, float viewM)
    {
        if (s == null) { _left = 0; return; }
        _prints.Visible = viewM < PrintLayer.HideBeyondM;
        while (_done.TryDequeue(out var lot))
        {
            foreach (var t in lot.Gone) Free(t);
            foreach (var r in lot.Baked) _send.Enqueue(r);
            _left = lot.Left; _job = null;
        }
        for (int k = 0; k < _q.Uploads && _send.TryDequeue(out var r); k++) Send(r, focus);
        if (_whereNew && _send.Count == 0) { _whereMap.Update(Image.CreateFromData(_across, _down, false, Image.Format.Rgba8, _where)); _whereNew = false; }
        if (Math.Abs(s.Dust - _dust) > 0.002f) { _dust = s.Dust; foreach (var of in _terrain.Soils) of.SetShaderParameter("wear_dust", _dust); }
        if (_job != null || _send.Count > 0) return;
        var at = new Vector2((float)(focus.X - _map.X0), (float)(focus.Z + _map.Y1));
        bool near = viewM < _q.NearM, moved = (near || _crowded) && at.DistanceTo(_bakedAt) > _q.TileM;
        if (_left == 0 && !moved && ReferenceEquals(s, _binned) && (!near || ReferenceEquals(_land, OnLand.Now))) return;
        if (moved || near) _bakedAt = at;
        _left = Math.Max(1, _left);
        _land = OnLand.Now; var steps = near ? _soles.Copy() : Array.Empty<byte>();
        _job = Task.Run(() =>
        {
            try { _done.Enqueue(Bake(s, at, near, PrintLayer.Lying(steps, WearBake.RealM))); }
            catch (Exception e) { GD.PrintErr($"worn ground: {e}"); _done.Enqueue((new(), 0, new())); }
        });
    }

    Land? _land;   // the ground the last job laid prints on: levelled for a new building, they are laid again

    // ---- on the worker

    (List<Ready>, int, List<Tile>) Bake(WornSnap s, Vector2 at, bool near, Dictionary<(int, int), int> steps)
    {
        var gone = new List<Tile>();
        if (_crowded && at.DistanceTo(_binnedAt) > _q.NearM / 2 || !ReferenceEquals(s, _binned)) { Bin(s, at, gone); _binned = s; _binnedAt = at; }
        foreach (var t in _tiles.Values) t.Off = Off(t, at);
        // the fine pictures: the tiles nearest the camera that the card has room for
        var close = near ? _tiles.Values.Where(t => t.Off < _q.NearM * _q.NearM).OrderBy(t => t.Off).Take(_q.NearTiles).ToHashSet() : new HashSet<Tile>();
        foreach (var t in close) if (t.Boot >= 0 && !ReferenceEquals(t.On, _land)) t.NearDue = true;
        var due = _tiles.Values.Where(t => t.FarDue || t.NearDue && close.Contains(t)).OrderBy(t => t.Off).ToList();
        var baked = new List<Ready>();
        foreach (var t in due.Take(_q.Batch))
        {
            double x0 = _map.X0 + t.I * _q.TileM, y1 = _map.Y1 - t.J * _q.TileM; bool now = close.Contains(t);
            var (n, b, f) = _bake.Bake(x0, y1, t.Spots, s.Spots, _stepWheel, _stepBoot);
            var prints = now && b.Length > 0 ? _bake.Prints(x0, y1, t.Spots, s.Spots, _stepBoot, steps) : Array.Empty<float>(); t.On = _land;
            baked.Add(new Ready(t, now ? n : Array.Empty<byte>(), now ? b : Array.Empty<byte>(), prints, t.FarDue ? f : Array.Empty<byte>(), t.Key));
            t.FarDue = false; if (now) t.NearDue = false;
        }
        return (baked, Math.Max(0, due.Count - _q.Batch), gone);
    }

    double Off(Tile t, Vector2 at) { double dx = (t.I + 0.5) * _q.TileM - at.X, dy = (t.J + 0.5) * _q.TileM - at.Y; return dx * dx + dy * dy; }
    bool _crowded;
    Vector2 _binnedAt;

    /// <summary>Which spots lie in which tile, and which tiles have something new in them.</summary>
    void Bin(WornSnap s, Vector2 at0, List<Tile> gone)
    {
        foreach (var t in _tiles.Values) t.Spots.Clear();
        for (int k = 0; k < s.Spots.Length; k++)
        {
            ref readonly var q = ref s.Spots[k];
            double r = _bake.ReachM(q), x = q.X - _map.X0, y = _map.Y1 - q.Y;
            int i0 = Math.Max(0, (int)((x - r) / _q.TileM)), i1 = Math.Min(_across - 1, (int)((x + r) / _q.TileM)), j0 = Math.Max(0, (int)((y - r) / _q.TileM)), j1 = Math.Min(_down - 1, (int)((y + r) / _q.TileM));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    if (!_tiles.TryGetValue(i + j * _across, out var t))
                    {
                        _tiles[i + j * _across] = t = new Tile { I = i, J = j };
                    }
                    t.Spots.Add(k);
                }
        }
        // more of them than the card has layers: the least worn go bare, those near the camera last
        _crowded = _tiles.Count > _q.MostTiles;
        if (_crowded)
        {
            double reach = 2 * _q.NearM * _q.NearM;
            float Worth(Tile t) { float most = 0; foreach (int k in t.Spots) most = Math.Max(most, s.Spots[k].Passes); return most + (Off(t, at0) < reach ? 1e6f : 0); }
            foreach (var t in _tiles.Values.Select(t => (T: t, W: Worth(t))).OrderByDescending(t => t.W).Skip(_q.MostTiles).ToList()) t.T.Spots.Clear();
        }
        foreach (var (at, t) in _tiles.ToArray())
        {
            if (t.Spots.Count == 0) { _tiles.Remove(at); gone.Add(t); continue; }
            int key = 17;
            foreach (int k in t.Spots) key = key * 31 + _bake.KeyOf(s.Spots[k]);
            if (key == t.Key && !t.FarDue) continue;
            t.Runs = Runs(t, s);
            t.Key = key; t.FarDue = t.NearDue = true;
        }
    }

    /// <summary>Which way the paths in a tile run, for the patches of bedrock in them: the half turn in RunsParts parts.</summary>
    static int Runs(Tile t, WornSnap s)
    {
        double x = 0, y = 0;
        foreach (int k in t.Spots) if (s.Spots[k].WideM <= 0) { x += s.Spots[k].Passes * Math.Cos(2 * s.Spots[k].H); y += s.Spots[k].Passes * Math.Sin(2 * s.Spots[k].H); }
        return ((int)Math.Round(Math.Atan2(y, x) / (2 * Math.PI) * RunsParts) + RunsParts) % RunsParts;
    }
    const int RunsParts = 16;   // four bits, above the twelve of the coarse tile's number

    // ---- to the card

    void Send(Ready r, Vector3 focus)
    {
        var t = r.Tile;
        if (r.Far.Length > 0)
        {
            if (t.Far < 0)
            {
                if (_farFree.Count == 0) { if (_farRoom >= _q.MostTiles) return; Grow(_farRoom * 2); }
                t.Far = _farFree.Pop(); _farHeld[t.Far] = t;
            }
            _farBytes[t] = r.Far;
            _farTiles.UpdateLayer(FarImage(r.Far), t.Far);
        }
        if (r.Near.Length > 0)
        {
            if (t.Near < 0)
            {
                // a free place, else that of the tile furthest from here
                int at = Array.IndexOf(_nearHeld, null);
                if (at < 0) { double most = -1; for (int k = 0; k < _nearHeld.Length; k++) if (_nearHeld[k]!.Off > most) { most = _nearHeld[k]!.Off; at = k; } Unhold(_nearHeld[at]!); }
                t.Near = at; _nearHeld[at] = t;
            }
            int side = _q.Pixels + 8;
            _nearTiles.UpdateLayer(Image.CreateFromData(side, side, true, Image.Format.Rgba8, r.Near), t.Near);
            if (r.Boots.Length == 0) Barefoot(t);
            else
            {
                if (t.Boot < 0)
                {
                    int at = Array.IndexOf(_bootHeld, null);
                    if (at < 0) { double most = -1; for (int k = 0; k < _bootHeld.Length; k++) if (_bootHeld[k]!.Off > most) { most = _bootHeld[k]!.Off; at = k; } if (most > t.Off) { var off = _bootHeld[at]!; Barefoot(off); Say(off); } else at = -1; }
                    if (at >= 0) { t.Boot = at; _bootHeld[at] = t; }
                }
                if (t.Boot >= 0) { _bootTiles.UpdateLayer(Image.CreateFromData(side, side, true, Image.Format.Rgba8, r.Boots), t.Boot); Lay(t, r.Prints); }
            }
        }
        Say(t);
    }

    /// <summary>The single prints along this tile's paths.</summary>
    void Lay(Tile t, float[] buffer)
    {
        if (buffer.Length == 0) { t.Prints?.QueueFree(); t.Prints = null; return; }
        if (t.Prints == null) _prints.AddChild(t.Prints = new MultiMeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = _soles.Look });
        // a buffer set whole does not tell Godot where the copies are: the box is ours to give
        Vector3 lo = new(float.MaxValue, float.MaxValue, float.MaxValue), hi = -lo;
        for (int k = 0; k < buffer.Length; k += 16) { var at = new Vector3(buffer[k + 3], buffer[k + 7], buffer[k + 11]); lo = lo.Min(at); hi = hi.Max(at); }
        t.Prints.Multimesh = new MultiMesh { CustomAabb = new Aabb(lo, hi - lo).Grow(1), TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = _sole, InstanceCount = buffer.Length / 16, Buffer = buffer };
    }

    /// <summary>No room or no more paths: the tile's own picture still has them, only softer.</summary>
    void Barefoot(Tile t) { if (t.Boot >= 0) { _bootHeld[t.Boot] = null; t.Boot = -1; } t.Prints?.QueueFree(); t.Prints = null; }

    void Unhold(Tile t) { Barefoot(t); _nearHeld[t.Near] = null; t.Near = -1; t.NearDue = true; Say(t); }

    void Free(Tile t)
    {
        if (t.Near >= 0) Unhold(t);
        if (t.Far >= 0) { _farHeld[t.Far] = null; _farFree.Push(t.Far); t.Far = -1; }
        _farBytes.Remove(t);
        Say(t);
    }

    void Say(Tile t)
    {
        int at = 4 * (t.I + t.J * _across), f = t.Far + 1, n = t.Near + 1, b = t.Boot + 1;
        _where[at] = (byte)f; _where[at + 1] = (byte)(f >> 8 | t.Runs << 4); _where[at + 2] = (byte)n; _where[at + 3] = (byte)b;
        _whereNew = true;
    }

    // ---- the trodden cells round the base

    ImageTexture? _feet;
    int _feetShown = -1, _feetAsked = -1;
    Task<(FootSnap Of, Image Image)>? _feetJob;

    IEnumerable<ShaderMaterial> Zoned => _terrain.Loose.Append(_terrain.Material);

    /// <summary>The trodden ground round the base, when the sim has a new picture of it.</summary>
    public void Feet(FootSnap? f)
    {
        if (_feetJob is { IsCompleted: true } done)
        {
            _feetJob = null;
            var (of, image) = done.Result;
            _feetShown = of.Version;
            if (_feet == null || _feet.GetWidth() != image.GetWidth() || _feet.GetHeight() != image.GetHeight()) _feet = ImageTexture.CreateFromImage(image); else _feet.Update(image);
            foreach (var look in Zoned)
            {
                look.SetShaderParameter("wear_zone", _feet);
                look.SetShaderParameter("zone_origin", new Vector2((float)of.X0, (float)-of.Y1));
                look.SetShaderParameter("zone_size", new Vector2((float)(of.W * of.CellM), (float)(of.D * of.CellM)));
            }
        }
        if (f == null) { if (_feetShown != -1 && _feetJob == null) { _feetShown = _feetAsked = -1; foreach (var look in Zoned) look.SetShaderParameter("zone_size", new Vector2(1e-4f, 1e-4f)); } return; }
        if (f.Version == _feetAsked || _feetJob != null) return;
        _feetAsked = f.Version;
        _feetJob = Task.Run(() => (f, Pack(f)));
    }

    /// <summary>Blurred over a stride's width (people do not walk in one another's prints), and the most trodden cell nearby for the shader's early out.</summary>
    static Image Pack(FootSnap f)
    {
        int w = f.W, d = f.D;
        var wide = new float[w * d]; var top = new byte[w * d];
        for (int j = 0; j < d; j++)
            for (int i = 0; i < w; i++)
            {
                int at = i + j * w;
                byte a = i > 0 ? f.Level[at - 1] : (byte)0, b = f.Level[at], c = i < w - 1 ? f.Level[at + 1] : (byte)0;
                wide[at] = Math.Max(b * 0.8f, 0.26f * a + 0.5f * b + 0.26f * c); top[at] = Math.Max(a, Math.Max(b, c));
            }
        var px = new byte[w * d * 4];
        for (int j = 0; j < d; j++)
            for (int i = 0; i < w; i++)
            {
                int at = i + j * w;
                float a = j > 0 ? wide[at - w] : 0, b = wide[at], c = j < d - 1 ? wide[at + w] : 0;
                byte t = Math.Max(top[at], Math.Max(j > 0 ? top[at - w] : (byte)0, j < d - 1 ? top[at + w] : (byte)0));
                px[4 * at] = f.Level[at]; px[4 * at + 1] = t; px[4 * at + 2] = (byte)Math.Min(255, Math.Max(b * 0.9f, 0.26f * a + 0.5f * b + 0.26f * c)); px[4 * at + 3] = 255;
            }
        return Image.CreateFromData(w, d, false, Image.Format.Rgba8, px);
    }
}
