namespace MarsColony.Game.View;

/// The fog of the map (rover-explore-fog): one sheet over the whole 4 km map, 40 m up so it clears the hills, with one texel per fog cell of the
/// sim (50 m square). Its shader (art/shaders/fog.gdshader, shader pass 2) reads the cell under the ground each pixel shows, smooth and frayed.
public partial class FogView : Node3D
{
    private const float DarkestAlpha = 0.6f;   // the fog's opacity where nothing is discovered
    private const float FadeS = 1.0f;          // a cell clears over this long
    private const float SheetM = 40f;          // above the hills, so the sheet covers the unexplored ground everywhere
    private const float ApronM = ViewStyle.TerrainSkirtM + ViewStyle.TerrainRingM;

    private Image _image = null!;
    private ImageTexture _texture = null!;
    private float[] _shown = [];               // the opacity each cell shows now, fading toward its target
    private bool[] _moving = [];               // the cell is in _active: its opacity is still on the way to its target
    private readonly List<int> _active = [];   // the cells still fading (a discovery starts one; idle frames walk none)
    private Sim? _seen;                        // the sim and discovery count the cells were last checked against
    private int _seenVersion = -1;
    private int _cols, _rows;
    private bool _built;

    public void Build(Sim sim)
    {
        (_cols, _rows) = (sim.FogCols, sim.FogRows);
        _shown = new float[_cols * _rows];
        _moving = new bool[_cols * _rows];
        _active.Clear();
        _seen = null;
        _image = Image.CreateEmpty(_cols, _rows, false, Image.Format.Rgba8);
        for (int iy = 0; iy < _rows; iy++)
            for (int ix = 0; ix < _cols; ix++)
            {
                float a = sim.IsDiscovered(ix, iy) ? 0f : DarkestAlpha;
                _shown[iy * _cols + ix] = a;
                _image.SetPixel(ix, iy, new Color(0, 0, 0, a));
            }
        _texture = ImageTexture.CreateFromImage(_image);
        // the map's frame, as the terrain: its corner sits at minus the build zone's corner, so layout metres are the scene's
        Position = new Vector3(-(float)sim.World.ZoneXM, 0, -(float)sim.World.ZoneYM);
        float w = (float)sim.World.WidthM, d = (float)sim.World.DepthM;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) };
        material.SetShaderParameter(Names.Of("cells"), _texture);
        material.SetShaderParameter(Names.Of("origin"), new Vector2(Position.X, Position.Z));
        material.SetShaderParameter(Names.Of("map_size"), new Vector2(w, d));
        material.SetShaderParameter(Names.Of("darkest"), DarkestAlpha);
        var zone = sim.World;   // the plain's level: the ground at the build zone's middle, in map metres
        material.SetShaderParameter(Names.Of("ground_y"), (float)sim.Terrain.Height(zone.ZoneXM + zone.ZoneWidthM / 2, zone.ZoneYM + zone.ZoneDepthM / 2));
        AddApron(material, w, d);
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(w, d) },
            Position = new Vector3(w / 2, SheetM, d / 2),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        _built = true;
    }

    private const string ShaderPath = "res://art/shaders/fog.gdshader";
    private const float MaxUv = 0.9999f;

    private void AddApron(Material material, float w, float d)
    {
        const float cell = 100f;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var idx = new List<int>();
        int nx = (int)Math.Ceiling((w + 2 * ApronM) / cell), nz = (int)Math.Ceiling((d + 2 * ApronM) / cell);
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                float x0 = -ApronM + i * cell, z0 = -ApronM + j * cell;
                float cx = x0 + cell / 2, cz = z0 + cell / 2;
                if (cx > 0 && cx < w && cz > 0 && cz < d) continue;   // the map itself is the sheet's own job
                int v = verts.Count;
                foreach (var (x, z) in new[] { (x0, z0), (x0 + cell, z0), (x0 + cell, z0 + cell), (x0, z0 + cell) })
                {
                    verts.Add(new Vector3(x, SheetM, z));
                    uvs.Add(new Vector2(Math.Clamp(x / w, 0f, MaxUv), Math.Clamp(z / d, 0f, MaxUv)));   // just under 1: at 1 the repeating texture wraps to the far edge
                }
                idx.AddRange([v, v + 1, v + 2, v, v + 2, v + 3]);
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    public void Sync(Sim sim, double deltaS)
    {
        if (!_built) return;
        if (sim != _seen || sim.ExploredVersion != _seenVersion)
        {
            _seen = sim;
            _seenVersion = sim.ExploredVersion;
            for (int k = 0; k < _shown.Length; k++)
            {
                if (_moving[k] || _shown[k] == Target(sim, k)) continue;
                _moving[k] = true;
                _active.Add(k);
            }
        }
        if (_active.Count == 0) return;
        float step = (float)(DarkestAlpha * deltaS / FadeS);
        for (int j = _active.Count - 1; j >= 0; j--)
        {
            int k = _active[j];
            float target = Target(sim, k);
            float a = _shown[k];
            a = a < target ? Mathf.Min(target, a + step) : Mathf.Max(target, a - step);
            _shown[k] = a;
            _image.SetPixel(k % _cols, k / _cols, new Color(0, 0, 0, a));
            if (a != target) continue;
            _moving[k] = false;
            _active.RemoveAt(j);
        }
        _texture.Update(_image);
    }

    private float Target(Sim sim, int k) => sim.IsDiscovered(k % _cols, k / _cols) ? 0f : DarkestAlpha;
}
