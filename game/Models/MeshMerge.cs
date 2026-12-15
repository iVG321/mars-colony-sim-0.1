namespace MarsColony.View.Models;

/// Bakes several primitive parts into one mesh with per-vertex colours, so a model with many small trim parts (posts,
/// frames, rails) costs one scene node instead of one per part.
public static class MeshMerge
{
    public static ArrayMesh Build(IReadOnlyList<(Mesh Mesh, Transform3D At, Color Colour)> parts, bool groundShade = false)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var colours = new List<Color>();
        var indices = new List<int>();
        foreach (var (mesh, at, colour) in parts)
        {
            var arrays = mesh.SurfaceGetArrays(0);
            var v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var n = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var idx = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            int baseIndex = verts.Count;
            var normalBasis = at.Basis.Inverse().Transposed();
            for (int i = 0; i < v.Length; i++)
            {
                var p = at * v[i];
                verts.Add(p);
                normals.Add((normalBasis * n[i]).Normalized());
                colours.Add(groundShade ? Shade(colour, p.Y) : colour);
            }
            foreach (int i in idx) indices.Add(baseIndex + i);
        }
        var merged = new Godot.Collections.Array();
        merged.Resize((int)Mesh.ArrayType.Max);
        merged[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        merged[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        merged[(int)Mesh.ArrayType.Color] = colours.ToArray();
        merged[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var result = new ArrayMesh();
        result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, merged);
        return result;
    }

    private static Color Shade(Color c, float y)
    {
        float t = Mathf.SmoothStep(0f, ViewStyle.GroundShadeM, y);
        float k = Mathf.Lerp(ViewStyle.GroundShadeMin, 1f, t);
        return new Color(c.R * k, c.G * k, c.B * k, c.A);
    }
}
