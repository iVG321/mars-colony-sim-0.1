using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// The shapes of loose stones: a rough ball cut by flat planes, as a broken basalt block is, with hard edges and no underside (it lies in the
/// ground). The tops carry the plain's dust and the sides show the rock: the vertex colour darkens the sides of the colour each stone is given.
/// </summary>
static class Stones
{
    const float SharpCos = 0.97f;   // two faces that turn by less than 14 degrees are one

    /// <summary>
    /// A stone with what lies about its foot, as further surfaces of one mesh, so that they come and go together in one piece: its shadow (the same shape with its corners shared, for
    /// stone_shade.gdshader to press flat), and the seam (a ring round where it meets the ground: UV.x 1 at the stone, 0 at its outer edge; seam.gdshader).
    /// </summary>
    public static ArrayMesh Seated(ArrayMesh stone, float wide, int corners, Material skin, Material? shade, Material seam)
    {
        var points = (Vector3[])stone.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex];
        stone.SurfaceSetMaterial(0, skin);
        if (shade != null)
        {
            var once = new List<Vector3>(); var at = new Dictionary<Vector3, int>();
            var turns = points.Select(p => { if (!at.TryGetValue(p, out int k)) { at[p] = k = once.Count; once.Add(p); } return k; }).ToArray();
            Add(stone, once.ToArray(), null, turns, shade);
        }
        Ring(stone, points, wide, corners, seam);
        return stone;
    }

    /// <summary>The seam of a stone alone (the map's rocks have it as a node of its own: it stops nearer than they do).</summary>
    public static ArrayMesh Seam(ArrayMesh stone, float wide, int corners, Material seam) { var ring = new ArrayMesh(); Ring(ring, (Vector3[])stone.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex], wide, corners, seam); return ring; }

    static void Ring(ArrayMesh to, Vector3[] stone, float wide, int corners, Material seam)
    {
        // how far out it reaches each way, about where the ground is
        float high = stone.Max(p => p.Y), mean = 0; var reach = new float[corners];
        for (int k = 0; k < corners; k++)
        {
            float a = k * Mathf.Tau / corners; var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            foreach (var p in stone) if (p.Y < 0.45f * high) reach[k] = Math.Max(reach[k], p.Dot(way));
            mean += reach[k] / corners;
        }
        var points = new Vector3[2 * corners]; var uv = new Vector2[2 * corners]; var turns = new List<int>();
        for (int k = 0; k < corners; k++)
        {
            float a = k * Mathf.Tau / corners, r = 0.5f * (reach[k] + 0.5f * (reach[(k + 1) % corners] + reach[(k + corners - 1) % corners])); var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            points[2 * k] = way * (0.80f * r); points[2 * k + 1] = way * (r + wide * mean);
            uv[2 * k] = new(1, 0);
            int m = (k + 1) % corners;
            turns.AddRange([2 * k, 2 * k + 1, 2 * m + 1, 2 * k, 2 * m + 1, 2 * m]);
        }
        Add(to, points, uv, turns.ToArray(), seam);
    }

    static void Add(ArrayMesh to, Vector3[] points, Vector2[]? uv, int[] turns, Material look)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        if (uv != null) arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = turns;
        to.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        to.SurfaceSetMaterial(to.GetSurfaceCount() - 1, look);
    }

    /// <summary>A stone of about <paramref name="radius"/>, its own shape per seed: 0 splits for a pebble (about 15 triangles), 1 for a rock (about 65).</summary>
    public static ArrayMesh Make(ulong seed, float radius, int splits, int cuts)
    {
        var rng = new SplitMix64(seed);
        var (verts, faces) = Ball(splits);
        var planes = new (Vector3 N, float D)[cuts];
        for (int i = 0; i < cuts; i++) planes[i] = (Direction(rng), (float)rng.Uniform(0.55, 0.85));
        for (int i = 0; i < verts.Count; i++)
        {
            var v = verts[i] * (float)rng.Uniform(0.88, 1.12);
            foreach (var (n, d) in planes)
                if (v.Dot(n) is var over && over > d) v -= n * (over - d);
            verts[i] = v;
        }

        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var colours = new List<Color>();
        // how far each corner is off the sharp edges of its own face (1: that side is no edge), for the skin to chip them (rock_skin.gdshaderinc, boulder_skin)
        var rims = new List<Vector2>(); var rims2 = new List<Vector2>();
        static (int, int) Edge(int i, int j) => (Math.Min(i, j), Math.Max(i, j));
        var sides = faces.SelectMany(f =>
        {
            var n = (verts[f.Item2] - verts[f.Item1]).Cross(verts[f.Item3] - verts[f.Item1]).Normalized();
            if (n.Dot(verts[f.Item1] + verts[f.Item2] + verts[f.Item3]) < 0) n = -n;
            return new[] { (Edge(f.Item1, f.Item2), n), (Edge(f.Item2, f.Item3), n), (Edge(f.Item3, f.Item1), n) };
        }).ToLookup(e => e.Item1, e => e.n);
        float Off(int corner, int i, int j) => sides[Edge(i, j)].First().Dot(sides[Edge(i, j)].Last()) > SharpCos ? 1 : (verts[corner] - verts[i]).Cross((verts[j] - verts[i]).Normalized()).Length();
        var tones = new List<(Vector3 N, float Dark)>();   // all of one broken face has one tone
        float Tone(Vector3 n, float own) { foreach (var (other, dark) in tones) if (other.Dot(n) > SharpCos) return dark; tones.Add((n, own)); return own; }
        foreach (var (a, first, second) in faces)
        {
            int b = first, c = second;
            Vector3 va = verts[a], vb = verts[b], vc = verts[c];
            var n = (vb - va).Cross(vc - va).Normalized();
            if (n.Dot(va + vb + vc) < 0) { n = -n; (vb, vc) = (vc, vb); (b, c) = (c, b); }
            if (n.Y < -0.6f) continue;   // the underside
            float ha = Off(a, b, c), hb = Off(b, c, a), hc = Off(c, a, b);
            foreach (int k in new[] { 0, 2, 1 }) { rims.Add(new(k == 0 || ha == 1 ? ha : 0, k == 1 || hb == 1 ? hb : 0)); rims2.Add(new(k == 2 || hc == 1 ? hc : 0, 0)); }
            var shade = ViewStyle.StoneSide.Lerp(Colors.White, Mathf.SmoothStep(0.35f, 0.9f, n.Y)).Darkened(Tone(n, (float)rng.Uniform(0, 0.12)));
            foreach (var p in new[] { va, vc, vb })   // Godot's front faces wind clockwise
            {
                points.Add(p * radius);
                normals.Add(n);
                colours.Add(shade);
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colours.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = rims.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = rims2.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>
    /// A flake of broken bedrock, about radius 1 and 1 high before it is pressed flat: a ragged outline with corners bitten in and out, a top nearly level that drops away at one or two
    /// broken corners, no underside. Its edges are worn: each corner's light leans a little to its neighbours'. 3 triangles a corner.
    /// </summary>
    public static ArrayMesh Flake(ulong seed, int corners)
    {
        var rng = new SplitMix64(seed);
        var foot = new Vector3[corners]; var top = new Vector3[corners];
        float slant = (float)rng.Uniform(0, Mathf.Tau), steep = (float)rng.Uniform(0.05, 0.3);
        int low = (int)rng.Uniform(0, corners);
        for (int k = 0; k < corners; k++)
        {
            float a = (k + (float)rng.Uniform(-0.36, 0.36)) * Mathf.Tau / corners, r = (float)(corners > 4 && k % 2 == 1 ? rng.Uniform(0.55, 0.95) : rng.Uniform(0.8, 1.15));
            var p = new Vector3(r * Mathf.Cos(a), 0, r * Mathf.Sin(a));
            foot[k] = p * (float)rng.Uniform(1.0, 1.15) + Vector3.Down * 0.6f;
            var t = p * (float)rng.Uniform(0.5, 0.95);
            top[k] = t with { Y = 0.9f + steep * (t.X * Mathf.Cos(slant) + t.Z * Mathf.Sin(slant)) + (float)rng.Uniform(-0.12, 0.10) - (k == low ? (float)rng.Uniform(0.1, 0.4) : 0) };
        }
        var faces = new List<(Vector3 A, Vector3 B, Vector3 C, Vector3 N)>();
        var worn = new Dictionary<Vector3, Vector3>();
        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = (b - a).Cross(c - a).Normalized();
            if (n.Dot(a + b + c + Vector3.Up * 0.3f) < 0) { n = -n; (b, c) = (c, b); }
            faces.Add((a, b, c, n));
            foreach (var p in new[] { a, b, c }) worn[p] = worn.GetValueOrDefault(p) + n;
        }
        var middle = top.Aggregate(Vector3.Zero, (sum, t) => sum + t) / corners + new Vector3((float)rng.Uniform(-0.2, 0.2), (float)rng.Uniform(0.02, 0.14), (float)rng.Uniform(-0.2, 0.2));
        for (int k = 0; k < corners; k++)
        {
            int m = (k + 1) % corners;
            Face(foot[k], foot[m], top[k]); Face(top[k], foot[m], top[m]);
            Face(middle, top[k], top[m]);
        }
        var points = new List<Vector3>(); var normals = new List<Vector3>(); var colours = new List<Color>();
        foreach (var (a, b, c, n) in faces)
        {
            var shade = ViewStyle.StoneSide.Lerp(Colors.White, 0.45f + 0.55f * Mathf.SmoothStep(0.3f, 0.85f, n.Y)).Darkened((float)rng.Uniform(0, 0.06));
            foreach (var p in new[] { a, c, b }) { points.Add(p); normals.Add(n.Lerp(worn[p].Normalized(), 0.35f).Normalized()); colours.Add(shade); }   // Godot's front faces wind clockwise
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colours.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>A flat piece of a broken bed about radius 1, its top at 0 and its foot at -1: an uneven outline snapped off nearly straight.</summary>
    public static ArrayMesh Slab(ulong seed, int corners)
    {
        var rng = new SplitMix64(seed);
        var foot = new Vector3[corners]; var top = new Vector3[corners];
        for (int k = 0; k < corners; k++)
        {
            float a = (k + (float)rng.Uniform(-0.42, 0.42)) * Mathf.Tau / corners, r = (float)rng.Uniform(0.55, 1.15);
            var p = new Vector3(r * Mathf.Cos(a), 0, r * Mathf.Sin(a));
            top[k] = p * (float)rng.Uniform(0.90, 0.99) + Vector3.Down * (float)rng.Uniform(0, 0.025);
            foot[k] = p * (float)rng.Uniform(1.0, 1.12) + Vector3.Down;
        }
        return Flat(foot, top, rng);
    }

    static ArrayMesh Flat(Vector3[] foot, Vector3[] top, SplitMix64 rng)
    {
        var points = new List<Vector3>(); var normals = new List<Vector3>(); var colours = new List<Color>();
        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = (b - a).Cross(c - a).Normalized();
            if (n.Dot(a + b + c + Vector3.Up * 1.5f) < 0) { n = -n; (b, c) = (c, b); }
            var shade = ViewStyle.StoneSide.Lerp(Colors.White, 0.35f + 0.65f * Mathf.SmoothStep(0.3f, 0.85f, n.Y)).Darkened((float)rng.Uniform(0, 0.07));
            foreach (var p in new[] { a, c, b }) { points.Add(p); normals.Add(n); colours.Add(shade); }
        }
        for (int k = 0; k < foot.Length; k++)
        {
            int m = (k + 1) % foot.Length;
            Face(foot[k], foot[m], top[k]); Face(top[k], foot[m], top[m]);
            if (k > 0 && m > 0) Face(top[0], top[k], top[m]);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colours.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    static Vector3 Direction(SplitMix64 rng)
    {
        float y = (float)rng.Uniform(-0.3, 1), a = (float)rng.Uniform(0, Mathf.Tau), r = Mathf.Sqrt(1 - y * y);
        return new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
    }

    /// <summary>An icosahedron, each split making four triangles of one.</summary>
    static (List<Vector3>, List<(int, int, int)>) Ball(int splits)
    {
        float t = (1 + Mathf.Sqrt(5)) / 2;
        var verts = new[]
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
            new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        }.Select(v => v.Normalized()).ToList();
        var faces = new List<(int, int, int)>
        {
            (0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
            (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1),
        };
        for (int s = 0; s < splits; s++)
        {
            var middles = new Dictionary<(int, int), int>();
            int Middle(int a, int b)
            {
                var key = (Math.Min(a, b), Math.Max(a, b));
                if (middles.TryGetValue(key, out int m)) return m;
                verts.Add(((verts[a] + verts[b]) / 2).Normalized());
                return middles[key] = verts.Count - 1;
            }
            faces = faces.SelectMany(f =>
            {
                int ab = Middle(f.Item1, f.Item2), bc = Middle(f.Item2, f.Item3), ca = Middle(f.Item3, f.Item1);
                return new[] { (f.Item1, ab, ca), (f.Item2, bc, ab), (f.Item3, ca, bc), (ab, bc, ca) };
            }).ToList();
        }
        return (verts, faces);
    }
}
