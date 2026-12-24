namespace MarsColony.View.Models;

/// Bakes several primitive parts into one mesh with per-vertex colours, so a model with many small trim parts (posts,
/// frames, rails) costs one scene node instead of one per part.
public static class MeshMerge
{
    public static ArrayMesh Build(IReadOnlyList<(Mesh Mesh, Transform3D At, Color Colour)> parts, bool groundShade = false, IReadOnlyList<Vector4>? tags = null)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var colours = new List<Color>();
        var indices = new List<int>();
        var uvs = new List<Vector2>();
        var halves = new List<Vector2>();
        var custom = new List<float>();   // a part's tag on each of its vertices (CUSTOM0)
        int part = -1;
        foreach (var (mesh, at, colour) in parts)
        {
            part++;
            var (v, n, uv, half, idx) = Faces(mesh, new Vector3(at.Basis.Column0.Length(), at.Basis.Column1.Length(), at.Basis.Column2.Length()));
            uvs.AddRange(uv);
            halves.AddRange(half);
            int baseIndex = verts.Count;
            var normalBasis = at.Basis.Inverse().Transposed();
            if (tags != null) for (int i = 0; i < v.Length; i++) { var t = tags[part]; custom.Add(t.X); custom.Add(t.Y); custom.Add(t.Z); custom.Add(t.W); }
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
        merged[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        merged[(int)Mesh.ArrayType.TexUV2] = halves.ToArray();
        merged[(int)Mesh.ArrayType.Index] = indices.ToArray();
        if (tags != null) merged[(int)Mesh.ArrayType.Custom0] = custom.ToArray();
        var result = new ArrayMesh();
        result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, merged, flags: tags == null ? 0 : (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
        return result;
    }

    /// <summary>A part laid round a bend: what runs along x is wrapped onto a circle of radius r whose middle lies to the north (-z), so that the
    /// ends, and not the middle, stay on the x axis for a part as long as the arc from -half to half (rad).</summary>
    public static ArrayMesh Bent(Mesh mesh, Transform3D at, float r, float half)
    {
        // long straight parts get rings to bend at
        const float StepM = 0.5f;
        if (mesh is BoxMesh box)
        {
            int Cuts(int a) => Mathf.Abs(at.Basis[a].X) * box.Size[a] is var along && along > StepM ? (int)(along / StepM) : 0;
            if (Cuts(0) + Cuts(1) + Cuts(2) > 0) mesh = new BoxMesh { Size = box.Size, SubdivideWidth = Cuts(0), SubdivideHeight = Cuts(1), SubdivideDepth = Cuts(2) };
        }
        else if (mesh is CylinderMesh c && Mathf.Abs(at.Basis.Column1.X) * c.Height > StepM)
            mesh = new CylinderMesh { TopRadius = c.TopRadius, BottomRadius = c.BottomRadius, Height = c.Height, RadialSegments = c.RadialSegments, Rings = (int)(c.Height / StepM) };
        var (v, n, uv, hf, idx) = Faces(mesh, new Vector3(at.Basis.Column0.Length(), at.Basis.Column1.Length(), at.Basis.Column2.Length()));
        var normals = at.Basis.Inverse().Transposed();
        float middle = r * Mathf.Cos(half);
        var pos = new Vector3[v.Length]; var nor = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var p = at * v[i];
            float a = p.X / r, from = r + p.Z;
            pos[i] = new Vector3(from * Mathf.Sin(a), p.Y, from * Mathf.Cos(a) - middle);
            nor[i] = (normals * n[i]).Normalized().Rotated(Vector3.Up, a);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = pos; arrays[(int)Mesh.ArrayType.Normal] = nor; arrays[(int)Mesh.ArrayType.Index] = idx;
        arrays[(int)Mesh.ArrayType.TexUV] = uv; arrays[(int)Mesh.ArrayType.TexUV2] = hf;
        var result = new ArrayMesh();
        result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return result;
    }

    private static readonly Dictionary<Mesh, Mesh> EdgedMeshes = new();

    /// <summary>A plain box or cylinder remade with its edges known (Faces), for a part that is drawn on its own.</summary>
    public static Mesh Edged(Mesh mesh)
    {
        if (mesh is not (BoxMesh or CylinderMesh)) return mesh;
        if (EdgedMeshes.TryGetValue(mesh, out var done)) return done;
        var (v, n, uv, half, idx) = Faces(mesh, Vector3.One);
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.Normal] = n; arrays[(int)Mesh.ArrayType.Index] = idx;
        arrays[(int)Mesh.ArrayType.TexUV] = uv; arrays[(int)Mesh.ArrayType.TexUV2] = half;
        var result = new ArrayMesh();
        result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return EdgedMeshes[mesh] = result;
    }

    /// <summary>
    /// A primitive's triangles, with what parts.gdshader needs to work its edges (paint wears there, plates are bolted there): UV is the place on
    /// the face in metres from its middle (v up on a wall), UV2 the face's half size. A negative half size has no edge that way (round a
    /// cylinder); zero both ways says nothing is known. A box big enough to read as a cabinet or a hull gets real bevelled edges.
    /// </summary>
    private static (Vector3[] V, Vector3[] N, Vector2[] Uv, Vector2[] Half, int[] Idx) Faces(Mesh mesh, Vector3 scale)
    {
        if (mesh is BoxMesh box && box.SubdivideWidth + box.SubdivideHeight + box.SubdivideDepth == 0) return Box(box.Size, scale);
        var arrays = mesh.SurfaceGetArrays(0);
        var v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var n = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var idx = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        var uv = new Vector2[v.Length];
        var half = new Vector2[v.Length];
        if (mesh is ArrayMesh && arrays[(int)Mesh.ArrayType.TexUV2].VariantType == Variant.Type.PackedVector2Array)   // made with its faces known
            return (v, n, arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array(), arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array(), idx);
        if (mesh is CylinderMesh cyl)
        {
            var round = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            float r = Mathf.Max(cyl.TopRadius, cyl.BottomRadius), across = r * (scale.X + scale.Z) / 2, girth = Mathf.Pi * across;
            for (int i = 0; i < v.Length; i++)
            {
                bool cap = Mathf.Abs(n[i].Y) > 0.999f;
                float from = new Vector2(v[i].X * scale.X, v[i].Z * scale.Z).Length();
                float rim = (v[i].Y > 0 ? cyl.TopRadius : cyl.BottomRadius) * (scale.X + scale.Z) / 2;
                uv[i] = cap ? new Vector2(from, 0) : new Vector2((round[i].X * 2 - 1) * girth, v[i].Y * scale.Y);
                half[i] = cap ? new Vector2(rim, -1) : new Vector2(-girth, cyl.Height * scale.Y / 2);
            }
        }
        return (v, n, uv, half, idx);
    }

    private const float BevelFromM = 0.55f, BevelMostM = 0.11f, BevelShare = 0.11f;

    private static (Vector3[] V, Vector3[] N, Vector2[] Uv, Vector2[] Half, int[] Idx) Box(Vector3 size, Vector3 scale)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var half = new List<Vector2>(); var idx = new List<int>();
        var h = size * scale / 2;   // metres; back to the mesh's own units at the end
        float least = 2 * Mathf.Min(h.X, Mathf.Min(h.Y, h.Z));
        float bevel = least >= BevelFromM ? Mathf.Min(BevelMostM, least * BevelShare) : 0;
        void Face(Vector3 normal, params (Vector3 P, Vector2 Uv, Vector2 Half)[] ring)
        {
            int b = v.Count;
            foreach (var (p, u, hf) in ring) { v.Add(p / scale); n.Add(normal); uv.Add(u); half.Add(hf); }
            bool turn = (ring[1].P - ring[0].P).Cross(ring[2].P - ring[0].P).Dot(normal) > 0;   // Godot's front faces wind clockwise
            for (int i = 1; i + 1 < ring.Length; i++) idx.AddRange(turn ? [b, b + i + 1, b + i] : [b, b + i, b + i + 1]);
        }
        Vector3 Axis(int a, float s) => a == 0 ? new Vector3(s, 0, 0) : a == 1 ? new Vector3(0, s, 0) : new Vector3(0, 0, s);
        for (int a = 0; a < 3; a++)
        {
            int up = a == 1 ? 2 : 1, side = 3 - a - up;
            float hs = h[side] - bevel, hu = h[up] - bevel;
            foreach (float s in new[] { -1f, 1f })
            {
                (Vector3, Vector2, Vector2) P(float x, float y) => (Axis(a, s * h[a]) + Axis(side, x * hs) + Axis(up, y * hu), new Vector2(x * hs, y * hu), new Vector2(hs, hu));
                Face(Axis(a, s), P(-1, -1), P(1, -1), P(1, 1), P(-1, 1));
            }
            if (bevel <= 0) continue;
            // the four bevels along this axis
            foreach (float s in new[] { -1f, 1f })
                foreach (float t in new[] { -1f, 1f })
                {
                    float ha = h[a] - bevel;
                    var edge = new Vector2(0.001f, -1);
                    var one = Axis(side, s * h[side]) + Axis(up, t * hu);
                    var two = Axis(side, s * hs) + Axis(up, t * h[up]);
                    Face((Axis(side, s) + Axis(up, t)).Normalized(), (one - Axis(a, ha), default, edge), (one + Axis(a, ha), default, edge), (two + Axis(a, ha), default, edge), (two - Axis(a, ha), default, edge));
                }
        }
        if (bevel > 0)
            foreach (float x in new[] { -1f, 1f }) foreach (float y in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f })
            {
                var c = new Vector3(x * h.X, y * h.Y, z * h.Z);
                var edge = new Vector2(0.001f, -1);
                Face(new Vector3(x, y, z).Normalized(), (c - new Vector3(0, y, z) * bevel, default, edge), (c - new Vector3(x, 0, z) * bevel, default, edge), (c - new Vector3(x, y, 0) * bevel, default, edge));
            }
        return (v.ToArray(), n.ToArray(), uv.ToArray(), half.ToArray(), idx.ToArray());
    }

    private static Color Shade(Color c, float y)
    {
        float t = Mathf.SmoothStep(0f, ViewStyle.GroundShadeM, y);
        float k = Mathf.Lerp(ViewStyle.GroundShadeMin, 1f, t);
        return new Color(c.R * k, c.G * k, c.B * k, c.A);
    }
}
