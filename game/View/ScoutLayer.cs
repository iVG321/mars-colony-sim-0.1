using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// Scouting on the map (vehicles design step 2): the fog over unexplored ground, the orbital hints as fuzzy rings with their honest odds
/// ("ice? 65%"), the found deposits with what they hold, and the survey's ice map handed to the ground shader (a faint frost on found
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

    // hints and finds: a ring and a label each
    readonly List<(HintSpot Hint, MeshInstance3D Ring, Label3D Label, StandardMaterial3D Mat)> _hints = new();
    readonly Dictionary<int, Label3D> _finds = new();
    Node3D _marks = null!;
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
        foreach (var h in _sc.Hints) AddHint(h);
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
        AddChild(new MeshInstance3D
        {
            Name = "Fog",
            Mesh = new PlaneMesh { Size = new Vector2(w, d) },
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
        var m = _terrain.Material;
        m.SetShaderParameter("ice_map", _iceTexture);
        m.SetShaderParameter("ice_origin", new Vector2((float)_map.X0, -(float)_map.Y1));
        m.SetShaderParameter("ice_size", new Vector2((float)(_sc.SvCols * _sc.SurveyedCellM), (float)(_sc.SvRows * _sc.SurveyedCellM)));
        SetIceView(false);
    }

    public void SetIceView(bool full)
    {
        _iceFull = full;
        _terrain.Material.SetShaderParameter("ice_on", 1f);
        _terrain.Material.SetShaderParameter("ice_full", full ? 1f : 0f);
    }

    /// <summary>The newly surveyed cells get their water share (the map's own ice field and deposits); a new find marks its cells.</summary>
    void UpdateIce(ScoutSnap fog)
    {
        bool changed = false;
        var found = fog.Found.Select(f => f.Index).ToArray();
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

    static readonly Color HintColour = new(1.0f, 0.72f, 0.25f), FoundColour = new(0.55f, 0.9f, 1.0f), DryColour = new(0.6f, 0.6f, 0.6f);

    void AddHint(HintSpot h)
    {
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = HintColour with { A = 0.8f },
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, NoDepthTest = false,
        };
        var ring = new MeshInstance3D { Mesh = RingMesh(h.X, h.Y, h.RadiusM, 3f), MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _marks.AddChild(ring);
        var label = new Label3D
        {
            Text = Odds(h), FontSize = 32, PixelSize = 0.001f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true,
            FixedSize = true, Modulate = HintColour, OutlineSize = 8, OutlineModulate = new Color(0, 0, 0, 0.8f),
            Position = Local(h.X, h.Y, 6f),
        };
        _marks.AddChild(label);
        _hints.Add((h, ring, label, mat));
    }

    /// <summary>hints.json survey_radar_done_share: a hint this far under a radar strip is settled.</summary>
    public double ScannedShare { get; init; } = 1;

    static string Odds(HintSpot h) => $"ice? {h.Odds * 100:0}%";

    void UpdateMarks(ScoutSnap fog)
    {
        var found = fog.Found.ToDictionary(f => f.Index);
        foreach (var (h, ring, label, mat) in _hints)
        {
            double mapped = _sc.HintSurveyed(fog.Surveyed, h);
            if (h.DepositIndex >= 0 && found.ContainsKey(h.DepositIndex))
            {
                label.Visible = false;   // the find's own label says it
                label.Text = "ice found"; label.Modulate = FoundColour; mat.AlbedoColor = FoundColour with { A = 0.5f };
            }
            else if (mapped >= 0.6)
            {
                label.Text = $"dry ({mapped * 100:0}% mapped)"; label.Modulate = DryColour; mat.AlbedoColor = DryColour with { A = 0.45f };
            }
            else if (_radar.Length > 0 && _sc.HintSurveyed(_radar, h) >= ScannedShare)   // its survey loop is done (HALE-9 offers no more to it): the ring says so instead of still asking
            {
                label.Text = $"scanned: no ice under the strip\n{mapped * 100:0}% mapped"; label.Modulate = DryColour; mat.AlbedoColor = DryColour with { A = 0.45f };
            }
            else label.Text = mapped >= 0.02 ? $"{Odds(h)} · {mapped * 100:0}% mapped" : Odds(h);
        }
        foreach (var f in fog.Found)
        {
            string text = f.ByRadar
                ? $"{Capital(f.Family)}?\nradar: {f.Confidence * 100:0}% sure\n~{f.WaterKg / 1000:#,0} t water (a guess)\nsurvey on foot to be sure"
                : $"{Capital(f.Family)}\n{f.WaterFraction * 100:0}% ice, {f.DepthM:0.#} m down\n~{f.WaterKg / 1000:#,0} t water";
            if (_finds.TryGetValue(f.Index, out var had)) { had.Text = text; continue; }   // a radar find surveyed on foot: the sure words
            var label = new Label3D
            {
                Text = text,
                FontSize = 28, PixelSize = 0.001f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FixedSize = true,
                Modulate = FoundColour, OutlineSize = 8, OutlineModulate = new Color(0, 0, 0, 0.8f), Position = Local(f.X, f.Y, 10f),
            };
            _marks.AddChild(label);
            _finds[f.Index] = label;
            var mat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = FoundColour with { A = 0.7f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            _marks.AddChild(new MeshInstance3D { Mesh = RingMesh(f.X, f.Y, Math.Max(15, f.RadiusM * 0.6), 2f), MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>A point of the map (sim metres) in this node's frame, lifted off the ground by up metres.</summary>
    Vector3 Local(double x, double y, float up) => new((float)_map.MapX(x), (float)_map.HeightAt(x, y) + up, (float)_map.MapY(y));

    /// <summary>A flat band round a circle that follows the ground, in dashes (a fuzzy orbital circle, not a fence).</summary>
    ArrayMesh RingMesh(double x, double y, double r, float width)
    {
        var verts = new List<Vector3>();
        int n = Math.Max(48, (int)(2 * Math.PI * r / 6));
        for (int k = 0; k < n; k++)
        {
            if (k % 4 == 3) continue;   // dashes
            double a0 = 2 * Math.PI * k / n, a1 = 2 * Math.PI * (k + 1) / n;
            Vector3 P(double a, double rr) { double px = x + rr * Math.Cos(a), py = y + rr * Math.Sin(a); return Local(px, py, 0.4f); }
            var a = P(a0, r - width / 2); var b = P(a0, r + width / 2); var c = P(a1, r + width / 2); var d = P(a1, r - width / 2);
            verts.AddRange(new[] { a, b, c, a, c, d });
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
