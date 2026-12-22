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
        foreach (var (a, b, c) in faces)
        {
            Vector3 va = verts[a], vb = verts[b], vc = verts[c];
            var n = (vb - va).Cross(vc - va).Normalized();
            if (n.Dot(va + vb + vc) < 0) { n = -n; (vb, vc) = (vc, vb); }
            if (n.Y < -0.6f) continue;   // the underside
            var shade = ViewStyle.StoneSide.Lerp(Colors.White, Mathf.SmoothStep(0.35f, 0.9f, n.Y)).Darkened((float)rng.Uniform(0, 0.12));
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
