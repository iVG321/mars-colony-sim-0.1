using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// Heaps on open ground (header pile: the slag by a smelter, or on a spot the player marked), each a cone as big as what lies on it, up to
/// its widest. One MultiMesh, rewritten only when a new snapshot comes.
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
    }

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
        foreach (var b in s.Buildings)
        {
            if (b.Work != null || !_data.Buildings.TryGetValue(b.Kind, out var def) || def.Pile is not { } pile) continue;
            double kg = 0;
            foreach (var st in b.Stores) if (st.Resource == pile.Resource) kg += st.Level;
            if (kg < ShowsKg) continue;
            // a cone's volume is pi r2 h / 3, and h = Slope r
            float r = (float)Math.Min(pile.MaxRadiusM, Math.Cbrt(kg / pile.DensityKgM3 * 3 / (Math.PI * Slope)));
            var (x, y) = b.Box.World(pile.X, pile.Y);
            var turn = new Basis(Vector3.Up, (float)(Math.Abs(b.X * 12.9898 + b.Y * 78.233) % Math.Tau));   // no two alike
            _at.Add(new Transform3D(turn.Scaled(new Vector3(r, r, r)), new Vector3((float)x, OnLand.At(x, y), (float)-y)));
        }
        if (_mm.InstanceCount < _at.Count) _mm.InstanceCount = _at.Count + 8;
        _mm.VisibleInstanceCount = _at.Count;
        for (int i = 0; i < _at.Count; i++) _mm.SetInstanceTransform(i, _at[i]);
    }
}
