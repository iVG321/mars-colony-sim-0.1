using Godot;

namespace MarsColony.View.Models;

/// <summary>The model pass (12-23): the plainest buildings rebuilt after the painted pictures in docs/art-target. Warm white sheets in dark frames, orange
/// clips, hazard plates, pipes that go somewhere. Everything stands on the plan and the size its data gives it.</summary>
public static partial class Models
{
    /// The looks built here, by the name Models.For asks for.
    private static readonly Dictionary<string, Action<KitParts, float, float, float>> PaintedLooks = new(StringComparer.Ordinal)
    {
        ["kilopower"] = Kilopower,
    };

    // ---- the pieces the paintings share -----------------------------------------------------------------------------------------------------------

    /// <summary>A many-sided body from its outline (corner radius, height), one flat face to the south. Every face knows its own size, so the shader lays
    /// whole sheets on it and wears its edges. <paramref name="cloth"/>: thin leaves (an umbrella), seen from below too.</summary>
    private static ArrayMesh Prism(int sides, bool cloth, params (float R, float Y)[] outline)
    {
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var halves = new List<Vector2>(); var index = new List<int>();
        void Quad(Vector3[] at, Vector3 n, Vector2[] uv, Vector2 half)
        {
            int b = verts.Count;
            for (int i = 0; i < 4; i++) { verts.Add(at[i]); norms.Add(n); uvs.Add(uv[i]); halves.Add(half); }
            bool turn = (at[1] - at[0]).Cross(at[2] - at[0]).Dot(n) > 0 || (at[2] - at[0]).Cross(at[3] - at[0]).Dot(n) > 0;   // Godot's front faces wind clockwise
            index.AddRange(turn ? [b, b + 2, b + 1, b, b + 3, b + 2] : [b, b + 1, b + 2, b, b + 2, b + 3]);
        }
        float step = 360f / sides, chord = Mathf.Sin(Mathf.DegToRad(step / 2)), flat = Mathf.Cos(Mathf.DegToRad(step / 2));
        for (int j = 0; j + 1 < outline.Length; j++)
        {
            var (r0, y0) = outline[j]; var (r1, y1) = outline[j + 1];
            float run = Mathf.Sqrt((r1 - r0) * (r1 - r0) * flat * flat + (y1 - y0) * (y1 - y0));
            bool lid = Mathf.Abs(y1 - y0) < 0.01f;
            for (int k = 0; k < sides; k++)
            {
                Vector3 a = Radial(k * step - step / 2), b = Radial(k * step + step / 2), mid = Radial(k * step);
                Vector3[] at = [a * r0 + Vector3.Up * y0, b * r0 + Vector3.Up * y0, b * r1 + Vector3.Up * y1, a * r1 + Vector3.Up * y1];
                var n = (mid * (y1 - y0) - Vector3.Up * ((r1 - r0) * flat)).Normalized();
                float h0 = r0 * chord, h1 = r1 * chord, hw = Mathf.Max(h0, h1);
                Vector2[] uv = lid ? [new(r0, 0), new(r0, 0), new(r1, 0), new(r1, 0)] : [new(-h0, -run / 2), new(h0, -run / 2), new(h1, run / 2), new(-h1, run / 2)];
                var half = lid ? new Vector2(Mathf.Max(r0, r1), -1) : new Vector2(cloth ? 0.12f : hw, run / 2);
                Quad(at, n, uv, half);
                if (cloth) Quad([at[0] - n * 0.03f, at[1] - n * 0.03f, at[2] - n * 0.03f, at[3] - n * 0.03f], -n, uv, half);
            }
        }
        return Baked(verts, norms, uvs, halves, index);
    }

    private static ArrayMesh Baked(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Vector2> halves, List<int> index)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = norms.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = halves.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// The slanting bars of a hazard plate, cut off square at its edges, on its own +z face.
    private static ArrayMesh HazardBars(float w, float h, float bar)
    {
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var halves = new List<Vector2>(); var index = new List<int>();
        List<Vector2> Cut(List<Vector2> shape, float at, float side)   // keeps where side * (x + y - at) > 0
        {
            var kept = new List<Vector2>();
            for (int i = 0; i < shape.Count; i++)
            {
                Vector2 a = shape[i], b = shape[(i + 1) % shape.Count];
                float da = side * (a.X + a.Y - at), db = side * (b.X + b.Y - at);
                if (da >= 0) kept.Add(a);
                if (da * db < 0) kept.Add(a.Lerp(b, da / (da - db)));
            }
            return kept;
        }
        for (float from = -(w + h) / 2; from < (w + h) / 2; from += 2 * bar)
        {
            var shape = Cut(Cut([new(-w / 2, -h / 2), new(w / 2, -h / 2), new(w / 2, h / 2), new(-w / 2, h / 2)], from, 1), from + bar, -1);
            int b = verts.Count;
            foreach (var q in shape) { verts.Add(new Vector3(q.X, q.Y, 0)); norms.Add(Vector3.Back); uvs.Add(q); halves.Add(new Vector2(0.05f, 0.05f)); }
            for (int i = 1; i + 1 < shape.Count; i++) index.AddRange([b, b + i + 1, b + i]);
        }
        return Baked(verts, norms, uvs, halves, index);
    }

    private sealed partial class KitParts
    {
        /// <summary>A plate of orange and black bars, its middle at a place, looking the way it is turned.</summary>
        public void Hazard(float w, float h, Vector3 at, float yawDeg = 0, float leanDeg = 0)
        {
            var turn = Basis.FromEuler(new Vector3(Mathf.DegToRad(-leanDeg), Mathf.DegToRad(yawDeg), 0));
            Mesh(new BoxMesh { Size = new Vector3(w, h, 0.03f) }, new Transform3D(turn, at), WorksBlack);
            Mesh(HazardBars(w - 0.04f, h - 0.04f, Mathf.Min(w, h) * 0.32f), new Transform3D(turn, at + turn * new Vector3(0, 0, 0.018f)), ViewStyle.HullBand);
        }

        /// <summary>A box turned about the upright, for what stands round a drum.</summary>
        public void Turned(float sx, float sy, float sz, Vector3 at, float yawDeg, Color c, float leanDeg = 0) =>
            Mesh(new BoxMesh { Size = new Vector3(sx, sy, sz) }, new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(-leanDeg), Mathf.DegToRad(yawDeg), 0)), at), c);

        /// <summary>An umbrella radiator: flat leaves on spokes from a hub, its rim lower than its middle.</summary>
        public void Umbrella(float r, float drop, float y, int leaves)
        {
            const float inner = 0.34f;
            Color leaf = new(0.80f, 0.79f, 0.76f, 0.7f), steel = ViewStyle.Kit.Steel, f = ViewStyle.HullFrame;
            Mesh(Prism(leaves, true, (r, y - drop), (r * 0.52f, y - drop * 0.42f), (inner, y)), Transform3D.Identity, leaf);
            float step = 360f / leaves;
            for (int i = 0; i < leaves; i++)
            {
                Vector3 a = Radial(i * step - step / 2), b = Radial(i * step + step / 2);
                Vector3 hub = a * inner + Vector3.Up * y, bend = a * r * 0.52f + Vector3.Up * (y - drop * 0.42f), tip = a * r + Vector3.Up * (y - drop), next = b * r + Vector3.Up * (y - drop);
                Beam(hub, bend, 0.055f, f); Beam(bend, tip, 0.05f, f);
                Beam(tip, next, 0.06f, steel);
                Beam(bend, b * r * 0.52f + Vector3.Up * (y - drop * 0.42f), 0.025f, steel);
                Mesh(new BoxMesh { Size = new Vector3(0.12f, 0.09f, 0.12f) }, new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(i * step - step / 2)), tip), i % 3 == 0 ? ViewStyle.HullBand : f);
                if (i % 2 == 0) Beam(a * inner * 1.1f + Vector3.Up * (y - 0.55f), bend - Vector3.Up * 0.04f, 0.045f, steel);   // the stays under it
            }
            Cyl(inner * 1.15f, 0.16f, 0, y + 0.02f, 0, f, seg: 18);
            Cyl(inner * 0.8f, 0.14f, 0, y + 0.15f, 0, ViewStyle.HullWhite, seg: 18);
            Cyl(0.05f, 0.42f, 0, y + 0.36f, 0, steel, seg: 8);
        }
    }

    // ---- power ------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>The kilopower reactor (docs/art-target/kilopower.png): the core in a footed drum, heat pipes standing round it, the umbrella that sheds what the
    /// engines leave over (24 m² of it, the data's radiator), and at the pad's east edge its control cabinet and the cable out.</summary>
    private static void Kilopower(KitParts p, float w, float d, float h)
    {
        ReactorDrum(p, 1.75f, 3.6f);
        p.Umbrella(2.76f, 0.5f, 5.2f, 14);
        ReactorYard(p, w, d);
    }

    /// The drum: a foot on eight sides, four buttresses, the vessel, its heat pipes and the engine ring under the neck.
    private static void ReactorDrum(KitParts p, float foot, float top)
    {
        var k = ViewStyle.Kit;
        Color white = ViewStyle.HullWhite, f = ViewStyle.HullFrame, clip = ViewStyle.HullBand;
        float flat = foot * Mathf.Cos(Mathf.Pi / 8), body = foot * 0.62f, deck = 1.05f;
        p.Mesh(Prism(8, false, (foot + 0.12f, 0.02f), (foot + 0.12f, 0.16f), (foot, 0.16f)), Transform3D.Identity, f);
        p.Mesh(Prism(8, false, (foot, 0.16f), (foot, 0.82f), (foot * 0.86f, deck), (0, deck)), Transform3D.Identity, white);
        for (int i = 0; i < 4; i++)
        {
            // a hazard plate and a bolted hatch by turns on the straight sides, a buttress on the slanted ones
            float yaw = i * 90f; Vector3 out_ = Radial(yaw), side = Radial(yaw + 90);
            if (i % 2 == 0) p.Hazard(0.8f, 0.42f, out_ * (flat + 0.01f) + Vector3.Up * 0.5f, yaw);
            else
            {
                p.Turned(0.72f, 0.5f, 0.05f, out_ * (flat + 0.01f) + Vector3.Up * 0.5f, yaw, white.Darkened(0.08f));
                p.Turned(0.3f, 0.05f, 0.06f, out_ * (flat + 0.04f) + Vector3.Up * 0.62f, yaw, f);
            }
            foreach (float e in Sides) p.Turned(0.09f, 0.16f, 0.06f, out_ * (flat + 0.01f) + side * e * 0.56f + Vector3.Up * 0.66f, yaw, clip);
            float lean = yaw + 45; Vector3 at = Radial(lean);
            p.Turned(0.62f, 0.95f, 0.34f, at * (flat + 0.12f) + Vector3.Up * 0.5f, lean, white, leanDeg: 14);
            p.Turned(0.42f, 0.5f, 0.05f, at * (flat + 0.31f) + Vector3.Up * 0.52f, lean, f, leanDeg: 14);
            p.Turned(0.8f, 0.12f, 0.6f, at * (flat + 0.34f) + Vector3.Up * 0.06f, lean, f);
            // the heat pipes in fives, over each buttress, held off the vessel by two brackets
            const float gap = 0.15f;
            float ring = body + 0.30f; Vector3 along = Radial(lean + 90);
            for (int n = -2; n <= 2; n++)
            {
                Vector3 pipe = at * (ring - 0.02f * n * n) + along * n * gap;
                float tall = top - 0.12f * Mathf.Abs(n);
                p.Pipe(0.05f, n % 2 == 0 ? k.Steel : k.Steel.Darkened(0.22f), pipe + Vector3.Up * deck, pipe + Vector3.Up * tall, pipe - at * (ring - body + 0.05f) + Vector3.Up * tall);
            }
            foreach (float y in new[] { deck + 0.5f, top - 0.5f })
            {
                p.Turned(4 * gap + 0.16f, 0.09f, 0.16f, at * (ring - 0.02f) + Vector3.Up * y, lean, f);
                p.Turned(0.10f, 0.12f, 0.36f, at * (ring - 0.18f) + Vector3.Up * y, lean, f);
                p.Turned(0.08f, 0.12f, 0.05f, at * (ring + 0.08f) + Vector3.Up * y, lean, clip);
            }
        }
        p.Cyl(body, top - deck, 0, (top + deck) / 2, 0, white, seg: 28);
        foreach (float y in new[] { deck + 0.08f, deck + (top - deck) * 0.52f, top - 0.05f }) p.Cyl(body + 0.035f, 0.09f, 0, y, 0, f, seg: 28);
        // louvres on two sides, a hatch with its wheel and a dial on the others
        foreach (float yaw in new[] { 0f, 180f })
        {
            Vector3 o = Radial(yaw), a = Radial(yaw + 90);
            p.Turned(0.56f, 1.0f, 0.10f, o * (body + 0.01f) + Vector3.Up * (deck + 0.72f), yaw, f);
            for (int i = 0; i < 6; i++) p.Turned(0.04f, 0.88f, 0.05f, o * (body + 0.06f) + a * (i - 2.5f) * 0.085f + Vector3.Up * (deck + 0.72f), yaw, k.Steel);
            p.Turned(0.30f, 0.34f, 0.09f, o * body + Vector3.Up * (top - 0.42f), yaw, white.Darkened(0.12f));
            foreach (float e in Sides) p.Turned(0.07f, 0.18f, 0.06f, o * (body - 0.04f) + a * e * 0.34f + Vector3.Up * (top - 0.42f), yaw, clip);
        }
        foreach (float yaw in new[] { 90f, 270f })
        {
            Vector3 o = Radial(yaw);
            p.Mesh(new CylinderMesh { TopRadius = 0.27f, BottomRadius = 0.27f, Height = 0.12f, RadialSegments = 18, Rings = 1 }, new Transform3D(new Basis(new Quaternion(Vector3.Up, o)), o * body + Vector3.Up * (deck + 0.8f)), f);
            p.Mesh(new CylinderMesh { TopRadius = 0.21f, BottomRadius = 0.21f, Height = 0.16f, RadialSegments = 18, Rings = 1 }, new Transform3D(new Basis(new Quaternion(Vector3.Up, o)), o * body + Vector3.Up * (deck + 0.8f)), white);
        }
        // the shoulder, the ring of engines under the neck, and the mast
        p.Cyl(body, 0.26f, 0, top + 0.13f, 0, white, topR: body * 0.78f, seg: 28);
        p.Cyl(body * 0.80f, 0.08f, 0, top + 0.29f, 0, f, seg: 28);
        for (int i = 0; i < 8; i++)
        {
            Vector3 o = Radial(i * 45f);
            p.Cyl(0.13f, 0.44f, o.X * body * 0.58f, top + 0.53f, o.Z * body * 0.58f, i % 2 == 0 ? ViewStyle.ReactorLook.Foil : k.Steel, seg: 12);
            p.Cyl(0.15f, 0.06f, o.X * body * 0.58f, top + 0.76f, o.Z * body * 0.58f, f, seg: 12);
        }
        p.Cyl(body * 0.36f, 1.2f, 0, top + 0.85f, 0, k.Steel.Darkened(0.2f), seg: 18);
        p.Cyl(body * 0.50f, 0.10f, 0, top + 1.0f, 0, f, seg: 18);
    }

    /// The pad's edge: the control cabinet, the drum the cable came on, the cable to the east, and a striped post at each corner.
    private static void ReactorYard(KitParts p, float w, float d)
    {
        var s = ViewStyle.ReactorLook;
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite;
        float ex = w / 2 - 0.75f;
        p.Box(1.0f, 0.10f, 2.6f, ex, 0.05f, 0, f);
        p.Case(0.8f, 1.15f, 0.9f, ex, 0.10f, -0.7f, white);
        p.Louvres(0.4f, 4, ex, 0.95f, -0.24f);
        p.Hazard(0.44f, 0.2f, new Vector3(ex, 0.42f, -0.235f));
        p.Box(0.30f, 0.14f, 0.02f, ex, 0.72f, -0.24f, WorksBlack);
        p.Lamp(0.035f, ex + 0.2f, 1.0f, -0.22f, s.Lamp[2]);
        for (int i = 0; i < 4; i++) p.Box(0.6f, 0.7f, 0.025f, ex, 0.7f, -1.22f - i * 0.07f, ViewStyle.Kit.Steel);
        // the drum
        foreach (float side in Sides) p.Cyl(0.5f, 0.06f, ex, 0.62f, 0.68f + side * 0.27f, f, new Vector3(90, 0, 0), seg: 20);
        p.Cyl(0.36f, 0.5f, ex, 0.62f, 0.68f, s.HighVolt, new Vector3(90, 0, 0), seg: 20);
        p.Box(0.10f, 0.6f, 0.75f, ex - 0.2f, 0.35f, 0.68f, f);
        p.Pipe(0.055f, s.HighVolt, new Vector3(1.6f, 0.3f, -0.5f), new Vector3(2.3f, 0.09f, -0.5f), new Vector3(ex - 0.45f, 0.09f, -0.5f));
        p.Pipe(0.055f, s.HighVolt, new Vector3(ex, 0.16f, -0.2f), new Vector3(ex, 0.16f, 0.2f), new Vector3(w / 2, 0.09f, 0.2f));
        foreach (float x in Sides)
            foreach (float z in Sides)
            {
                float px = x * (w / 2 - 0.35f), pz = z * (d / 2 - 0.35f);
                p.Cyl(0.16f, 0.05f, px, 0.03f, pz, f, seg: 10);
                for (int i = 0; i < 4; i++) p.Cyl(0.055f, 0.19f, px, 0.14f + i * 0.19f, pz, i % 2 == 0 ? ViewStyle.HullBand : WorksBlack, seg: 8);
            }
    }
}
