using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// Scouting on the map (vehicles design step 2): the fog over unexplored ground, the ice tags (IceTags) of the orbital hints and the found
/// deposits with the outline each has on the ground, and the survey's ice map handed to the ground shader (a faint frost on found
/// deposits always; the full heatmap of mapped ground on the ice view, key V). Reads the snapshot's fog bits and the map's baked deposits;
/// redraws only when the fog version moves.
///
/// The fog sheet is the old game's FogView, ported: one texel per 50 m cell, 40 m up so it clears the hills, its shader (fog.gdshader)
/// reading the cell under the ground each pixel shows, smooth and frayed, and cells fading clear over a second.
/// </summary>
public sealed partial class ScoutLayer : Node3D
{
    const float DarkestAlpha = 0.6f;   // the fog's opacity where nothing is explored
    const float FadeS = 1.0f;          // a cell clears over this long
    const float SheetM = 40f;          // above the hills
    const string FogShaderPath = "res://art/shaders/fog.gdshader";

    WorldMap _map = null!;
    Scouting _sc = null!;
    TerrainLayer _terrain = null!;
    Image _fogImage = null!;
    ImageTexture _fogTexture = null!;
    float[] _shown = Array.Empty<float>();
    bool[] _moving = Array.Empty<bool>();
    readonly List<int> _active = new();
    ulong[] _explored = Array.Empty<ulong>();
    int _version = -1;

    // the ice map: one texel per surveyed cell; r water share (log ramp), g surveyed, b a found deposit
    Image _iceImage = null!;
    ImageTexture _iceTexture = null!;
    byte[] _icePixels = Array.Empty<byte>();
    ulong[] _iceSurveyed = Array.Empty<ulong>();
    int _foundShown = -1;
    bool _iceFull;

    // hints and finds: a tag each, and its place on the ground, made the first time it is shown
    readonly Dictionary<IceTags.Mark, HintSpot> _hints = new();
    readonly Dictionary<IceTags.Mark, int> _finds = new();
    readonly Dictionary<IceTags.Mark, MeshInstance3D> _ground = new();
    Node3D _marks = null!;
    bool _sending;
    public IceTags Tags { get; } = new();
    ulong[] _radar = System.Array.Empty<ulong>();   // the radar strips alone

    public bool IceView => _iceFull;

    public void Build(WorldMap map, TerrainLayer terrain, ColonySnapshot s)
    {
        _map = map; _sc = map.Scout; _terrain = terrain;
        // the map's corner in the scene, as the terrain: map metres (x east, y south) become local (mx, h, my)
        Position = new Vector3((float)map.X0, 0, -(float)map.Y1);
        BuildFog();
        BuildIce();
        _marks = new Node3D { Name = "Hints" };
        AddChild(_marks);
        if (s.Scout is { } fog) Apply(fog, 0);
    }

    // ---------------------------------------------------------------- fog

    void BuildFog()
    {
        int n = _sc.ExCols * _sc.ExRows;
        _shown = new float[n]; _moving = new bool[n]; _explored = new ulong[(n + 63) / 64];
        _fogImage = Image.CreateEmpty(_sc.ExCols, _sc.ExRows, false, Image.Format.Rgba8);
        _fogImage.Fill(new Color(0, 0, 0, DarkestAlpha));
        Array.Fill(_shown, DarkestAlpha);
        _fogTexture = ImageTexture.CreateFromImage(_fogImage);
        float w = (float)(_sc.ExCols * _sc.ExploredCellM), d = (float)(_sc.ExRows * _sc.ExploredCellM);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(FogShaderPath) };
        material.SetShaderParameter("cells", _fogTexture);
        material.SetShaderParameter("origin", new Vector2(Position.X, Position.Z));
        material.SetShaderParameter("map_size", new Vector2(w, d));
        material.SetShaderParameter("darkest", DarkestAlpha);
        material.SetShaderParameter("ground_y", 0f);
        // the sheet runs on over the land past the map (the shader reads the edge cells out there), or the edge would show as a
        // lighter square round the unexplored map
        float past = 2 * (ViewStyle.TerrainSkirtM + ViewStyle.TerrainFarM);
        AddChild(new MeshInstance3D
        {
            Name = "Fog",
            Mesh = new PlaneMesh { Size = new Vector2(w + past, d + past) },
            Position = new Vector3(w / 2, SheetM, d / 2),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    bool Explored(int k) => (_explored[k >> 6] & (1UL << (k & 63))) != 0;

    /// <summary>Every frame: a new fog version starts the cells it cleared fading; the fading cells step on.</summary>
    public void Apply(ScoutSnap fog, double deltaS)
    {
        if (fog.Version != _version && fog.Radar.Length == fog.Surveyed.Length)
        {
            // a vehicle's radar strip counts as mapped for the ice view and the hints (its finds say how sure they are)
            _radar = fog.Radar;
            var merged = (ulong[])fog.Surveyed.Clone();
            for (int w = 0; w < merged.Length; w++) merged[w] |= fog.Radar[w];
            fog = fog with { Surveyed = merged };
        }
        if (fog.Version != _version)
        {
            _version = fog.Version;
            _explored = fog.Explored;
            for (int k = 0; k < _shown.Length; k++)
            {
                if (_moving[k] || _shown[k] == Target(k)) continue;
                if (deltaS <= 0) { _shown[k] = Target(k); _fogImage.SetPixel(k % _sc.ExCols, k / _sc.ExCols, new Color(0, 0, 0, _shown[k])); continue; }
                _moving[k] = true; _active.Add(k);
            }
            if (deltaS <= 0) _fogTexture.Update(_fogImage);
            UpdateIce(fog);
            UpdateMarks(fog);
        }
        if (_active.Count == 0) return;
        float step = (float)(DarkestAlpha * deltaS / FadeS);
        for (int j = _active.Count - 1; j >= 0; j--)
        {
            int k = _active[j];
            float target = Target(k), a = _shown[k];
            a = a < target ? Mathf.Min(target, a + step) : Mathf.Max(target, a - step);
            _shown[k] = a;
            _fogImage.SetPixel(k % _sc.ExCols, k / _sc.ExCols, new Color(0, 0, 0, a));
            if (a != target) continue;
            _moving[k] = false; _active.RemoveAt(j);
        }
        _fogTexture.Update(_fogImage);
    }

    float Target(int k) => Explored(k) ? 0f : DarkestAlpha;

    // ---------------------------------------------------------------- ice map

    void BuildIce()
    {
        _icePixels = new byte[_sc.SvCols * _sc.SvRows * 4];
        _iceSurveyed = new ulong[(_sc.SurveyedBits + 63) / 64];
        _iceImage = Image.CreateFromData(_sc.SvCols, _sc.SvRows, false, Image.Format.Rgba8, _icePixels);
        _iceTexture = ImageTexture.CreateFromImage(_iceImage);
        foreach (var m in _terrain.Soils)
        {
            m.SetShaderParameter("ice_map", _iceTexture);
            m.SetShaderParameter("ice_origin", new Vector2((float)_map.X0, -(float)_map.Y1));
            m.SetShaderParameter("ice_size", new Vector2((float)(_sc.SvCols * _sc.SurveyedCellM), (float)(_sc.SvRows * _sc.SurveyedCellM)));
        }
        SetIceView(false);
    }

    public void SetIceView(bool full)
    {
        _iceFull = full;
        foreach (var m in _terrain.Soils) { m.SetShaderParameter("ice_on", 1f); m.SetShaderParameter("ice_full", full ? 1f : 0f); }
        if (_marks != null) ShowGround();
    }

    /// <summary>The newly surveyed cells get their water share (the map's own ice field and deposits); a new find marks its cells.</summary>
    void UpdateIce(ScoutSnap fog)
    {
        bool changed = false;
        var found = fog.Found.Where(f => !(f.Near && f.ByRadar) && !f.Sand).Select(f => f.Index).ToArray();   // near the base the ground shows its ice only once a core proved it
        bool newFind = found.Length != _foundShown;
        for (int w = 0; w < fog.Surveyed.Length; w++)
        {
            ulong fresh = fog.Surveyed[w] & ~_iceSurveyed[w];
            ulong all = fog.Surveyed[w];
            if (fresh == 0 && !newFind) continue;
            for (int bit = 0; bit < 64; bit++)
            {
                ulong mask = 1UL << bit;
                if ((all & mask) == 0) continue;
                int c = w * 64 + bit;
                if (c >= _sc.SurveyedBits) break;
                bool isNew = (fresh & mask) != 0;
                if (!isNew && !newFind) continue;
                int o = 4 * c;
                if (isNew)
                {
                    var (x, y) = _sc.SurveyedCentre(c);
                    double f = _sc.Map.At(_map.MapX(x), _map.MapY(y)).Fraction;
                    double t = Math.Clamp((Math.Log10(Math.Max(f, 1e-4)) + 2) / 1.95, 0, 1);   // 1% -> 0, 10% -> 0.51, 90% -> 0.98
                    _icePixels[o] = (byte)(t * 255);
                    _icePixels[o + 1] = 255;
                    _icePixels[o + 3] = 255;
                }
                byte dep = 0;
                foreach (int k in found) if (_sc.DepositInCell(k, c)) { dep = 255; break; }
                _icePixels[o + 2] = dep;
                changed = true;
            }
            _iceSurveyed[w] = all;
        }
        _foundShown = found.Length;
        if (!changed) return;
        _iceImage.SetData(_sc.SvCols, _sc.SvRows, false, Image.Format.Rgba8, _icePixels);
        _iceTexture.Update(_iceImage);
    }

    // ---------------------------------------------------------------- hints and finds

    /// <summary>hints.json survey_radar_done_share: a hint this far under a radar strip is settled.</summary>
    public double ScannedShare { get; init; } = 1;
    const double DryShare = 0.6;   // surveyed this far with nothing found: dry

    public GameData Data { get; init; } = null!;

    /// <summary>What the one great deposit is called, or null for any other.</summary>
    public string? RichName(int deposit) => _sc.Deposits[deposit].Type == DepositMap.IceSheet ? ConsoleLook.IceRichName : null;

    /// <summary>The tags anew: the finds, the great one first, then every hint nobody has settled yet. A dry one and one scanned with nothing found have none.</summary>
    double FromHub(double x, double y) => System.Math.Round(System.Math.Sqrt((x - _sc.HubX) * (x - _sc.HubX) + (y - _sc.HubY) * (y - _sc.HubY)) / 5) * 5;

    void UpdateMarks(ScoutSnap fog)
    {
        var found = fog.Found.Select(f => f.Index).ToHashSet();
        var had = _finds.ToDictionary(p => p.Value, p => p.Key);
        var maybe = _hints.ToDictionary(p => p.Value.Id, p => p.Key);
        Tags.Marks.Clear();
        Tags.Bores.Clear();
        foreach (var f in fog.Found) if (f.ByRadar) foreach (var b in f.Bores) Tags.Bores.Add((Local(b.X, b.Y, 0.2f) + Position, b.Worth));
        foreach (var f in fog.Found.OrderBy(f => RichName(f.Index) == null).ThenByDescending(f => f.WaterKg))
        {
            string? rich = RichName(f.Index);
            if (!had.TryGetValue(f.Index, out var m)) _finds[m = new IceTags.Mark { At = Local(f.X, f.Y, 0.3f) + Position, Rich = rich != null }] = f.Index;
            (m.Sure, m.Words) = (!f.ByRadar, Deck.IceFound(f, rich, Data) is var w && (f.Near || f.Sand) && f.ByRadar ? w with { Tag = w.Tag + Deck.IceWay(f, FromHub(f.X, f.Y)) } : w);
            (m.Sand, m.Maybe) = (f.Sand, f.Sand && f.ByRadar);
            if (f.Sand) Darken(f);
            Tags.Marks.Add(m);
        }
        foreach (var (m, k) in _finds.Where(p => !found.Contains(p.Value)).Select(p => (p.Key, p.Value)).ToList()) { _finds.Remove(m); if (_ground.Remove(m, out var gone)) gone.QueueFree(); }   // it was only dark rock
        foreach (var h in _sc.Hints)
        {
            double mapped = _sc.HintSurveyed(fog.Surveyed, h);
            bool settled = _sc.Settled(h, fog.Surveyed, _radar, found, DryShare, ScannedShare);
            maybe.TryGetValue(h.Id, out var m);
            if (settled)
            {
                if (m != null) { _hints.Remove(m); if (_ground.Remove(m, out var gone)) gone.QueueFree(); }
                continue;
            }
            if (m == null) _hints[m = new IceTags.Mark { At = Local(h.X, h.Y, 0.3f) + Position, Maybe = true }] = h;
            m.Words = Deck.IceMaybe(h.Odds, mapped) is var maybeSo && h.Near ? maybeSo with { Tag = $"{maybeSo.Tag} · {FromHub(h.X, h.Y):0} m" } : maybeSo;
            Tags.Marks.Add(m);
        }
        ShowGround();
    }

    /// <summary>A survey is being sent (the route tool is open): every spot still to be looked at shows its ground.</summary>
    public void Sending(bool on)
    {
        _sending = on;
        ShowGround();
    }

    // ---------------------------------------------------------------- picking one: "ice:K" a find (its deposit), "ice:hN" an orbital hint nobody has settled

    public const string Ice = "ice:";
    string IdOf(IceTags.Mark m) => _hints.TryGetValue(m, out var h) ? $"{Ice}h{h.Id}" : $"{Ice}{_finds[m]}";

    public IEnumerable<string> Ids => Tags.Marks.Select(IdOf);

    /// <summary>The spot somebody sent to (x, y) works on, while it is still to be proved: the nearest whose circle, or a sample's reach of whose middle, holds the point.</summary>
    public string? OpenNear(double x, double y, double reachM)
    {
        IceTags.Mark? best = null; double near = double.MaxValue;
        foreach (var m in Tags.Marks)
        {
            if (m.Sure) continue;
            var (cx, cy, r) = _hints.TryGetValue(m, out var h) ? (h.X, h.Y, h.RadiusM) : _sc.Deposits[_finds[m]] is var d ? (d.X, d.Y, d.Family == Scouting.ShallowIce ? Math.Max(d.RadiusM, reachM) : d.RadiusM) : default;
            double q = (cx - x) * (cx - x) + (cy - y) * (cy - y);
            if (q > r * r || q >= near) continue;
            (best, near) = (m, q);
        }
        return best == null ? null : IdOf(best);
    }

    /// <summary>How far the people at work on each spot have come: a bar over its tag.</summary>
    public void Working(IReadOnlyDictionary<string, (int Who, double Share)> at)
    {
        foreach (var m in Tags.Marks) m.Share = at.Count > 0 && at.TryGetValue(IdOf(m), out var w) ? (float)w.Share : -1;
    }

    /// <summary>The spot whose tag or dot is at a point of the screen, and whether it is the tag.</summary>
    public (string? Id, bool Plate) Under(Vector2 at) => Tags.Under(at) is ({ } m, var plate) ? (IdOf(m), plate) : (null, false);
    /// <summary>The tag or dot under the pointer.</summary>
    public string? HoveredId => Tags.Hovered is { } m ? IdOf(m) : null;

    /// <summary>What an id is now: a hint whose ice has been found since is that find.</summary>
    public string Now(string id, ScoutSnap fog)
        => HintOf(id) is { DepositIndex: >= 0 } h && fog.Found.Any(f => f.Index == h.DepositIndex) ? $"{Ice}{h.DepositIndex}" : id;

    HintSpot? HintOf(string id) => id.StartsWith(Ice + "h", StringComparison.Ordinal) && int.TryParse(id[(Ice.Length + 1)..], out int n) ? _sc.Hints.FirstOrDefault(h => h.Id == n) : null;

    /// <summary>The picked spot for its card. Null: there is none by this id.</summary>
    public IceSpot? Spot(string id, ScoutSnap fog)
    {
        if (HintOf(id) is { } h)
        {
            var m = _hints.FirstOrDefault(p => p.Value.Id == h.Id).Key;
            return new IceSpot(id, h.X, h.Y, h.RadiusM) { Hint = h.Id, Odds = h.Odds, Mapped = Math.Max(_sc.HintSurveyed(fog.Surveyed, h), _radar.Length > 0 ? _sc.HintSurveyed(_radar, h) : 0), Dry = m == null };
        }
        return int.TryParse(id[Ice.Length..], out int k) && fog.Found.FirstOrDefault(f => f.Index == k) is { } find ? new IceSpot(id, find.X, find.Y, find.RadiusM) { Find = find, Rich = RichName(k) } : null;
    }

    /// <summary>The picked one's tag stays lit and its ground stays shown. Null: none is.</summary>
    public void Pick(string? id)
        => Tags.Picked = id == null ? null : Tags.Marks.FirstOrDefault(m => IdOf(m) == id);

    public Vector3? At(string id, ScoutSnap fog) => Spot(id, fog) is { } p ? Local(p.X, p.Y, 0) + Position : null;

    readonly HashSet<int> _darkened = new();

    /// <summary>The dark patch itself: a soft stain on the ground, rock or sand, and it stays.</summary>
    void Darken(FoundDepositSnap f)
    {
        if (!_darkened.Add(f.Index)) return;
        var fade = new Gradient { Offsets = [0f, 0.45f, 0.75f, 1f], Colors = [new(1, 1, 1, 0.84f), new(1, 1, 1, 0.76f), new(1, 1, 1, 0.34f), new(1, 1, 1, 0)] };
        _marks.AddChild(new Decal
        {
            CullMask = TerrainLayer.StainLayer,
            Position = Local(f.X, f.Y, 0), Size = new Vector3((float)f.RadiusM * 2.5f, 40, (float)f.RadiusM * 2.2f), Rotation = new Vector3(0, f.Index * 1.3f, 0),
            TextureAlbedo = new GradientTexture2D { Gradient = fade, Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(0.5f, 0.5f), FillTo = new(1f, 0.5f) },
            Modulate = new Color(0.055f, 0.045f, 0.045f), UpperFade = 0.01f, LowerFade = 0.01f,
        });
    }

    void ShowGround()
    {
        foreach (var m in Tags.Marks)
        {
            bool on = ReferenceEquals(m, Tags.Hovered) || ReferenceEquals(m, Tags.Picked) || m.Maybe && (_sending || _iceFull);
            if (_ground.TryGetValue(m, out var g)) { if (g.Visible != on) g.Visible = on; }
            else if (on) _marks.AddChild(_ground[m] = Ground(m));
        }
    }

    MeshInstance3D Ground(IceTags.Mark m) => new()
    {
        Mesh = _hints.TryGetValue(m, out var h) ? Circle(h) : Outline(_sc.Deposits[_finds[m]]),
        MaterialOverride = InkOf(m.Maybe ? ConsoleLook.IceMaybeInk : ConsoleLook.IceInk),
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    static ShaderMaterial InkOf(Color ink)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/ice_ground.gdshader") };
        m.SetShaderParameter("ink", ink);
        return m;
    }

    /// <summary>A point of the map (sim metres) in this node's frame, lifted off the ground by up metres.</summary>
    Vector3 Local(double x, double y, float up) => new((float)_map.MapX(x), (float)_map.HeightAt(x, y) + up, (float)_map.MapY(y));

    const float LiftM = 0.5f;

    /// <summary>The ground of a spot nobody has looked at: the edge of its circle. No fill: the base can stand inside one, and a filled circle looks like haze.</summary>
    ArrayMesh Circle(HintSpot h)
    {
        int turns = Math.Max(72, (int)(2 * Math.PI * h.RadiusM / 4));   // a point every 4 m, so the line follows the ground
        var loop = Enumerable.Range(0, turns).Select(k => 2 * Math.PI * k / turns)
            .Select(a => new Vector2((float)_map.MapX(h.X + h.RadiusM * Math.Cos(a)), (float)_map.MapY(h.Y + h.RadiusM * Math.Sin(a)))).ToList();
        return Line(new() { loop });
    }

    /// <summary>A deposit's own outline on the ground. Its small holes and crumbs are left out.</summary>
    ArrayMesh Outline(DepositSpot d) => Line(Loops(d.Shape));

    /// <summary>Closed loops (map metres) as a thin bright line on the ground with a soft glow each side. Every point stands on the line itself and
    /// carries which way it goes from there; the shader takes it out by pixels, so the line is as thin close up as from far off.</summary>
    ArrayMesh Line(List<List<Vector2>> loops)
    {
        var verts = new List<Vector3>(); var ways = new List<Vector2>(); var tints = new List<Color>(); var order = new List<int>();
        // red: how far out, 1 the glow's edge, 0 the line's
        (float Side, float Glow, float A)[] across = { (-1, 1, 0), (-1, 0, 0.3f), (-1, 0, 0.95f), (1, 0, 0.95f), (1, 0, 0.3f), (1, 1, 0) };
        foreach (var loop in loops)
        {
            int first = verts.Count, n = loop.Count;
            for (int i = 0; i < n; i++)
            {
                var (p, q) = (loop[(i + n - 1) % n], loop[(i + 1) % n]);
                var way = new Vector2(p.Y - q.Y, q.X - p.X).Normalized();
                var at = Local(_map.SimX(loop[i].X), _map.SimY(loop[i].Y), LiftM);
                foreach (var (side, glow, alpha) in across) { verts.Add(at); ways.Add(way * side); tints.Add(new Color(glow, 0, 0, alpha)); }
                for (int k = 0; k + 1 < across.Length; k += k == 0 || k == 2 ? 2 : 1)
                {
                    int a = first + i * across.Length + k, b = first + (i + 1) % n * across.Length + k;
                    order.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
                }
            }
        }
        return Made(verts, ways, tints, order);
    }

    static ArrayMesh Made(List<Vector3> verts, List<Vector2> ways, List<Color> tints, List<int> order)
    {
        var mesh = new ArrayMesh();
        if (order.Count == 0) return mesh;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = ways.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = tints.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = order.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>The outer edges of a deposit (map metres), walked round its shape on a grid and rounded off: the biggest body and any at least a quarter as long.</summary>
    static List<List<Vector2>> Loops(WaterDeposit d)
    {
        const double at = 0.02;   // as Scouting.DepositInCell
        double step = Math.Max(1.5, d.RadiusM / 45);
        int n = (int)Math.Ceiling(2 * d.RadiusM / step) + 3;
        double x0 = d.X - d.RadiusM - step, y0 = d.Y - d.RadiusM - step;
        var v = new double[n, n];
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) v[i, j] = DepositMap.Shape(d, x0 + i * step, y0 + j * step) - at;
        // marching squares: every cut edge of the grid (told by its corner and direction) leads to the next, the ice always on the same hand
        var next = new Dictionary<(int, int, bool), (int, int, bool)>();
        for (int j = 0; j + 1 < n; j++)
            for (int i = 0; i + 1 < n; i++)
            {
                bool a = v[i, j] > 0, b = v[i + 1, j] > 0, c = v[i + 1, j + 1] > 0, e = v[i, j + 1] > 0;
                (int, int, bool) top = (i, j, true), right = (i + 1, j, false), bottom = (i, j + 1, true), left = (i, j, false);
                // each side: into the cell where the ice is on one hand, out where it is on the other
                var ins = new List<(int, int, bool)>(2); var outs = new List<(int, int, bool)>(2);
                if (a != b) (a ? outs : ins).Add(top);
                if (b != c) (b ? outs : ins).Add(right);
                if (c != e) (c ? outs : ins).Add(bottom);
                if (e != a) (e ? outs : ins).Add(left);
                for (int k = 0; k < Math.Min(ins.Count, outs.Count); k++) next[ins[k]] = outs[k];
            }
        Vector2 Cut((int I, int J, bool Along) g)
        {
            double p = v[g.I, g.J], q = g.Along ? v[g.I + 1, g.J] : v[g.I, g.J + 1], t = p / (p - q);
            return new Vector2((float)(x0 + (g.I + (g.Along ? t : 0)) * step), (float)(y0 + (g.J + (g.Along ? 0 : t)) * step));
        }
        var loops = new List<(List<Vector2> Points, float Area)>();
        while (next.Count > 0)
        {
            var start = next.Keys.First(); var g = start;
            var points = new List<Vector2>();
            while (next.Remove(g, out var to)) { points.Add(Cut(g)); g = to; }
            if (points.Count < 8) continue;
            for (int pass = 0; pass < 2; pass++)
                points = points.Select((p, i) => (points[(i + points.Count - 1) % points.Count] + 2 * p + points[(i + 1) % points.Count]) / 4).ToList();
            float area = 0;
            for (int i = 0; i < points.Count; i++) area += points[i].Cross(points[(i + 1) % points.Count]) / 2;
            loops.Add((points, area));
        }
        if (loops.Count == 0) return new();
        var big = loops.MaxBy(l => Math.Abs(l.Area));   // the biggest body turns the way the bodies turn; the holes turn the other way
        return loops.Where(l => l.Area * big.Area > 0 && l.Points.Count * 4 >= big.Points.Count).Select(l => l.Points).ToList();
    }
}
