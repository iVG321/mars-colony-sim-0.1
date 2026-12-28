using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// What lies on open ground: heaps (header pile: the slag by a smelter, or on a spot the player marked), each a cone as big as what lies on it, up to
/// its widest, and finished goods in stacks (header stacks: a marked storage yard), as many pieces as there are kilos for. A MultiMesh for the cones and
/// one for each kind of goods, rewritten only when a new snapshot comes.
/// </summary>
public sealed partial class HeapLayer : Node3D
{
    const float Slope = 0.7f;   // height over radius: loose crushed rock lies at about 35 degrees
    const float ShowsKg = 5;
    GameData _data = null!;
    readonly MultiMesh _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
    readonly List<Transform3D> _at = new();
    ColonySnapshot? _drawn;

    public void Setup(GameData data)
    {
        _data = data;
        _mm.Mesh = Cone();
        AddChild(new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = Look() });
        foreach (var item in data.Buildings.Values.SelectMany(b => b.Stacks).Select(k => k.Resource).Distinct(StringComparer.Ordinal)) _goods[item] = Pieces(Models.Models.Goods(item));
        _bearers = Pieces(new BoxMesh { Size = Vector3.One });
    }

    // ---- goods in stacks ----------------------------------------------------------------------------------------------

    const float BearerM = 0.07f;   // two laths under every stack keep it off the ground
    readonly Dictionary<string, (MultiMesh Mesh, List<Transform3D> At)> _goods = new(StringComparer.Ordinal);
    (MultiMesh Mesh, List<Transform3D> At) _bearers;

    (MultiMesh, List<Transform3D>) Pieces(Mesh mesh)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mesh is BoxMesh ? new StandardMaterial3D { AlbedoColor = new Color(0.20f, 0.19f, 0.18f), Roughness = 0.8f } : BuildingLayer.VertexMaterial() });
        return (mm, new());
    }

    /// <summary>A stack of so many kilos, round its own middle: every piece, and the laths under them.</summary>
    static void Stack(StackDef k, double kg, Action<Transform3D> piece, Action<Transform3D> bearer)
    {
        int n = Math.Min(k.Across * k.Deep * k.High, (int)Math.Ceiling(kg / k.PieceKg - 1e-6));
        var size = Models.Models.Goods(k.Resource).GetAabb().Size;
        float wide = (k.Across - 1) * (float)k.StepX + size.X, deep = (k.Deep - 1) * (float)k.StepY + size.Z;
        for (int i = 0; i < n; i++)
        {
            int cell = i % (k.Across * k.Deep), high = i / (k.Across * k.Deep);
            float off = 0.012f * ((i * 37) % 5 - 2);   // laid by hand
            piece(new Transform3D(Basis.Identity, new Vector3((cell % k.Across - (k.Across - 1) / 2f) * (float)k.StepX + off, BearerM + high * (float)k.StepZ, ((k.Deep - 1) / 2f - cell / k.Across) * (float)k.StepY)));
        }
        foreach (float side in new[] { -0.32f, 0.32f })
            bearer(new Transform3D(Basis.FromScale(new Vector3(0.09f, BearerM, deep)), new Vector3(side * wide, BearerM / 2, 0)));
    }

    /// <summary>A yard with something of everything on it, for its card picture.</summary>
    public static Node3D LoneStacks(IReadOnlyList<StackDef> stacks)
    {
        var node = new Node3D();
        foreach (var k in stacks)
        {
            var at = new Transform3D(Basis.Identity, new Vector3((float)k.X, 0, (float)-k.Y));
            Stack(k, k.PieceKg * k.Across * k.Deep * k.High * 0.6,
                x => node.AddChild(new MeshInstance3D { Mesh = Models.Models.Goods(k.Resource), MaterialOverride = BuildingLayer.VertexMaterial(), Transform = at * x }),
                x => node.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One }, MaterialOverride = Look(), Transform = at * x }));
        }
        return node;
    }

    void DrawStacks(BuildingSnap b, IReadOnlyList<StackDef> stacks)
    {
        var turn = new Basis(Vector3.Up, (float)Math.Atan2(-b.Box.S, b.Box.C));
        foreach (var k in stacks)
        {
            double kg = 0;
            foreach (var st in b.Stores) if (st.Resource == k.Resource) kg += st.Level;
            if (kg < 0.5) continue;
            var (x, y) = b.Box.World(k.X, k.Y);
            var at = new Transform3D(turn, new Vector3((float)x, OnLand.At(x, y), (float)-y));
            Stack(k, kg, p => _goods[k.Resource].At.Add(at * p), p => _bearers.At.Add(at * p));
        }
    }

    static void Show(MultiMesh mm, List<Transform3D> at)
    {
        if (mm.InstanceCount < at.Count) mm.InstanceCount = at.Count + 8;
        mm.VisibleInstanceCount = at.Count;
        for (int i = 0; i < at.Count; i++) mm.SetInstanceTransform(i, at[i]);
    }

    // ---- heaps --------------------------------------------------------------------------------------------------------

    static StandardMaterial3D Look() => new() { AlbedoColor = new Color(0.16f, 0.14f, 0.135f), Roughness = 0.62f };

    /// <summary>One heap of this radius, for a card picture.</summary>
    public static MeshInstance3D Lone(float radiusM) => new() { Mesh = Cone(), MaterialOverride = Look(), Scale = Vector3.One * radiusM };

    /// <summary>A rough cone of radius 1: rings of jittered points, flat shaded.</summary>
    static ArrayMesh Cone()
    {
        const int Around = 22, Up = 5;
        Vector3 At(int i, int k)
        {
            float t = k / (float)Up, a = Mathf.Tau * (i % Around) / Around;
            float jag = k == Up ? 0 : 0.09f * Mathf.Sin((i % Around) * 7.3f + k * 2.9f) + 0.05f * Mathf.Sin((i % Around) * 3.1f - k * 5.7f);
            float r = k == Up ? 0 : (1 - t) * (1 + jag);
            return new Vector3(Mathf.Cos(a) * r, Slope * (t - 0.12f * t * t * t) - 0.02f, Mathf.Sin(a) * r);
        }
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue);
        for (int k = 0; k < Up; k++)
            for (int i = 0; i < Around; i++)
            {
                Vector3 a = At(i, k), b = At(i + 1, k), c = At(i + 1, k + 1), d = At(i, k + 1);
                foreach (var v in new[] { a, b, c }) st.AddVertex(v);
                if (k < Up - 1) foreach (var v in new[] { a, c, d }) st.AddVertex(v);
            }
        st.GenerateNormals();
        return st.Commit();
    }

    public void Draw(ColonySnapshot s)
    {
        if (ReferenceEquals(s, _drawn)) return;
        _drawn = s;
        _at.Clear();
        foreach (var g in _goods.Values) g.At.Clear();
        _bearers.At.Clear();
        foreach (var b in s.Buildings)
        {
            if (b.Work != null || !_data.Buildings.TryGetValue(b.Kind, out var def)) continue;
            if (def.Stacks.Count > 0) DrawStacks(b, def.Stacks);
            if (def.Pile is not { } pile) continue;
            double kg = 0;
            foreach (var st in b.Stores) if (st.Resource == pile.Resource) kg += st.Level;
            if (kg < ShowsKg) continue;
            // a cone's volume is pi r2 h / 3, and h = Slope r
            float r = (float)Math.Min(pile.MaxRadiusM, Math.Cbrt(kg / pile.DensityKgM3 * 3 / (Math.PI * Slope)));
            var (x, y) = b.Box.World(pile.X, pile.Y);
            var turn = new Basis(Vector3.Up, (float)(Math.Abs(b.X * 12.9898 + b.Y * 78.233) % Math.Tau));   // no two alike
            _at.Add(new Transform3D(turn.Scaled(new Vector3(r, r, r)), new Vector3((float)x, OnLand.At(x, y), (float)-y)));
        }
        Show(_mm, _at);
        foreach (var g in _goods.Values) Show(g.Mesh, g.At);
        Show(_bearers.Mesh, _bearers.At);
    }
}
