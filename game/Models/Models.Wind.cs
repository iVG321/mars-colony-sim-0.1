namespace MarsColony.View.Models;

/// <summary>
/// The wind turbines (Ivo 12-24: "the wind turbines model seems a bit optimized for Earth atmosphere. More spokes or even vertical axis spiral
/// turbines?"). The air here is a sixtieth as thick, so what catches it is broad and thin: the kit turbine is three wide sails wound round an
/// upright shaft, the ones built from Mars steel are six paddles on a lattice tower. Both sweep the area their generator part in data says.
/// </summary>
public static partial class Models
{
    private static readonly Color WindSail = new(0.93f, 0.93f, 0.91f), WindRib = new(0.62f, 0.63f, 0.63f);

    /// <summary>The variant carries the rotor: "r10h20" is a 10 m blade on a 20 m hub (from the kind's generator part in data).</summary>
    public static string TurbineVariant(double rotorM, double hubM) => FormattableString.Invariant($"r{rotorM:0.##}h{hubM:0.##}");

    private static (float R, float HubY) RotorOf(string? variant)
    {
        if (variant is { } v && v.StartsWith('r') && v.IndexOf('h') is int at and > 1)
            return (float.Parse(v[1..at], System.Globalization.CultureInfo.InvariantCulture), float.Parse(v[(at + 1)..], System.Globalization.CultureInfo.InvariantCulture));
        return (10f, 20f);
    }

    /// <summary>The kit turbine: three sails wound round an upright shaft, on a short guyed mast. It takes the wind from any side.</summary>
    private static void WindSpiral(KitParts p, float w, float d, float h)
    {
        var s = ViewStyle.AirLook;
        var (r, midY) = RotorOf(p.Variant);
        // as much air swept as a disc of the data's radius: this wide at the waist, drawn in by Waist at both ends, as tall as that takes
        const float Waist = 0.34f, TurnDeg = 165f;
        float wide = 0.68f * r, tall = Mathf.Pi * r * r / (2 * wide * (1 - Waist / 3)), foot = midY - tall / 2;
        // the mast: a tapered tube on its hinge plate (tilt-up), a collar for its guys, the generator drum it carries
        float girth = r / 10f, mast = foot - 0.55f * girth;
        p.Box(1.3f * girth, 0.14f, 1.3f * girth, 0, 0.07f, 0, s.Skid);
        foreach (float x in Sides) p.Box(0.12f, 0.5f, 0.5f, x * 0.42f * girth, 0.36f, 0, s.Dark);
        p.Cyl(0.36f * girth, mast - 0.2f, 0, 0.2f + (mast - 0.2f) / 2, 0, s.Shell, topR: 0.26f * girth, seg: 20);
        foreach (float y in new[] { 0.34f, 0.67f }) p.Cyl(0.345f * girth, 0.10f, 0, mast * y, 0, s.Dark, seg: 20);
        float collar = mast - 0.75f * girth;
        p.Cyl(0.36f * girth, 0.16f, 0, collar, 0, s.Dark, seg: 20);
        foreach (float ax in Sides)
            foreach (float az in Sides)
            {
                var pin = new Vector3(ax * (w / 2 - 0.3f), 0.16f, az * (d / 2 - 0.25f));
                p.Strut(new Vector3(ax * 0.24f * girth, collar, az * 0.24f * girth), pin, 0.028f, s.Dark);
                p.Box(0.44f, 0.16f, 0.44f, pin.X, 0.08f, pin.Z, s.Skid);
                p.Box(0.10f, 0.22f, 0.10f, pin.X, 0.22f, pin.Z, OutOrange);
            }
        p.Cyl(0.30f * girth, 0.25f * girth, 0, mast - 0.10f * girth, 0, s.Dark, topR: 0.62f * girth, seg: 24);
        p.Cyl(0.64f * girth, 0.42f * girth, 0, mast + 0.23f * girth, 0, s.Shell, seg: 28);
        p.Cyl(0.655f * girth, 0.07f * girth, 0, mast + 0.36f * girth, 0, OutOrange, seg: 28);
        for (int i = 0; i < 12; i++)   // the drum's cooling fins
        {
            float a = i * Mathf.Tau / 12;
            p.Box(0.035f, 0.24f * girth, 0.12f, Mathf.Sin(a) * 0.67f * girth, mast + 0.16f * girth, Mathf.Cos(a) * 0.67f * girth, s.Dark, new Vector3(0, Mathf.RadToDeg(a), 0));
        }
        // the rotor, turning about the shaft: y is measured from its middle
        float Out(float t) => wide * (1 - Waist * (2 * t - 1) * (2 * t - 1));   // a sail's distance from the shaft, t from foot to head
        const int Steps = 40;
        p.Moving("rotor", new Vector3(0, midY, 0), () =>
        {
            float shaft = 0.17f * girth;
            p.Cyl(shaft, tall + 0.5f * girth, 0, 0.05f * girth, 0, s.Shell, topR: shaft * 0.7f, seg: 14);
            p.Ball(shaft * 1.25f, 0, tall / 2 + 0.3f * girth, 0, OutOrange);
            for (int blade = 0; blade < 3; blade++)
            {
                float from = blade * Mathf.Tau / 3;
                float At(float t) => from + Mathf.DegToRad(TurnDeg) * (t - 0.5f);
                // one slice of the sail, level, wrapped round the circle it rides on: broad at the waist, drawn in to the ends
                Vector3[] Slice(float t, float broad, float thick)
                {
                    float o = Out(t), chord = 0.36f * r * (1 - 0.42f * (2 * t - 1) * (2 * t - 1)) * broad, a0 = At(t);
                    var ring = new Vector3[14];
                    for (int k = 0; k < ring.Length; k++)
                    {
                        float a = k * Mathf.Tau / ring.Length, along = Mathf.Cos(a) * chord / 2, off = Mathf.Sin(a) * thick * (0.6f + 0.4f * Mathf.Cos(a));
                        float b = a0 + along / o;
                        ring[k] = new Vector3(Mathf.Sin(b) * (o + off), (t - 0.5f) * tall, Mathf.Cos(b) * (o + off));
                    }
                    return ring;
                }
                Vector3[][] Run(float t0, float t1, int steps, float broad, float thick) => Enumerable.Range(0, steps + 1).Select(i => Slice(Mathf.Lerp(t0, t1, i / (float)steps), broad, thick)).ToArray();
                const float Skin = 0.10f;
                p.Mesh(Loft(Run(0.03f, 0.97f, Steps, 1, Skin * girth)), Transform3D.Identity, WindSail);
                p.Mesh(Loft(Run(0, 0.03f, 2, 1.01f, 0.13f * girth)), Transform3D.Identity, OutOrange);
                p.Mesh(Loft(Run(0.97f, 1, 2, 1.01f, 0.13f * girth)), Transform3D.Identity, OutOrange);
                for (int i = 1; i < 12; i++) { float t = i / 12f; p.Mesh(Loft(Run(t - 0.0018f, t + 0.0018f, 1, 1.012f, (Skin + 0.022f) * girth)), Transform3D.Identity, WindRib); }   // the ribs its skin is stretched over
                // three arms to the shaft, braced where the pull is worst
                foreach (float t in new[] { 0.14f, 0.5f, 0.86f })
                {
                    float a = At(t), y = (t - 0.5f) * tall, o = Out(t);
                    var way = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    p.Box(0.24f * girth, 0.07f * girth, o, way.X * o / 2, y, way.Z * o / 2, s.Shell, new Vector3(0, Mathf.RadToDeg(a), 0));
                    foreach (float up in Sides) p.Strut(new Vector3(0, y + up * 0.12f * tall * (t == 0.5f ? 1 : 0.7f), 0), way * (o * 0.62f) + new Vector3(0, y, 0), 0.03f * girth, s.Dark);
                }
            }
            foreach (float t in new[] { 0.14f, 0.5f, 0.86f }) p.Cyl(shaft * 1.7f, 0.34f * girth, 0, (t - 0.5f) * tall, 0, s.Dark, seg: 16);
        });
        Cabinet(p, w, 0.34f * girth);
    }

    /// <summary>The turbines built here: six broad paddles on a lattice tower of Mars steel, facing south (the default camera).</summary>
    private static void WindTurbine(KitParts p, float w, float d, float h)
    {
        var s = ViewStyle.AirLook;
        var steel = ViewStyle.HullFrame;
        var (r, hubY) = RotorOf(p.Variant);
        float n = r / 5f;   // the head grows with the rotor
        // the tower: four legs drawn in toward the top, a crossed bay at a time, each bay as tall as it is wide or a little more
        float top = hubY - 0.42f * n, footHalf = Mathf.Min(w, d) / 2 - 0.9f, topHalf = 0.17f * n, leg = 0.055f * n + 0.05f, rod = leg * 0.5f;
        float Half(float y) => Mathf.Lerp(footHalf, topHalf, Mathf.Pow(Mathf.Clamp((y - 0.5f) / (top - 0.5f), 0, 1), 0.72f));
        Vector3 Corner(int i, float y) => new Vector3(i is 0 or 3 ? -1 : 1, 0, i < 2 ? -1 : 1) * Half(y) + new Vector3(0, y, 0);
        for (int i = 0; i < 4; i++)
        {
            var at = Corner(i, 0.5f);
            p.Box(1.25f, 0.42f, 1.25f, at.X, 0.21f, at.Z, ViewStyle.Hab.Print);   // the footing of sintered brick, the shoe bolted to it
            p.Box(0.6f, 0.14f, 0.6f, at.X, 0.48f, at.Z, steel);
        }
        float lo = 0.5f;
        for (int bay = 0; lo < top - 0.01f && bay < 30; bay++)
        {
            float hi = Mathf.Min(top, lo + Mathf.Max(1.5f * n * 0.5f, 2.15f * Half(lo)));
            if (top - hi < 0.8f * n * 0.5f) hi = top;
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                p.Beam(Corner(i, lo), Corner(i, hi), leg, s.Shell);
                p.Beam(Corner(i, hi), Corner(j, hi), rod * 1.2f, s.Shell);
                p.Beam(Corner(i, lo), Corner(j, hi), rod, s.Shell);
                p.Beam(Corner(j, lo), Corner(i, hi), rod, s.Shell);
                var knot = Corner(i, hi);
                p.Box(leg * 1.7f, leg * 2.2f, leg * 1.7f, knot.X, knot.Y, knot.Z, steel);   // the plate the rods are bolted to
            }
            lo = hi;
        }
        // the cable down the middle, a ladder up the north face
        p.Cyl(0.06f, top, 0, top / 2, 0, s.Dark, seg: 8);
        for (int i = 0; i * 1.2f + 1.2f < top; i++)
        {
            float y0 = 0.4f + i * 1.2f, y1 = Mathf.Min(top, y0 + 1.2f);
            foreach (float x in Sides) p.Beam(new Vector3(x * 0.2f, y0, -Half(y0) - 0.06f), new Vector3(x * 0.2f, y1, -Half(y1) - 0.06f), 0.05f, steel);
            foreach (float f in new[] { 0.25f, 0.75f }) { float y = Mathf.Lerp(y0, y1, f); p.Box(0.4f, 0.035f, 0.035f, 0, y, -Half(y) - 0.06f, steel); }
        }
        // the head: a bearing, the gearless generator ring behind the hub, its housing with louvres, a wind vane and a beacon
        p.Cyl(0.24f * n, 0.16f * n, 0, top + 0.06f * n, 0, steel, seg: 24);
        p.Box(0.46f * n, 0.44f * n, 1.05f * n, 0, hubY, -0.20f * n, s.Shell);
        p.Box(0.38f * n, 0.05f * n, 0.92f * n, 0, hubY + 0.24f * n, -0.20f * n, ViewStyle.HullWhite);
        foreach (float x in Sides)
        {
            p.Box(0.02f * n, 0.06f * n, 0.94f * n, x * 0.232f * n, hubY - 0.12f * n, -0.20f * n, p.Accent);
            for (int i = 0; i < 5; i++) p.Box(0.02f * n, 0.16f * n, 0.035f * n, x * 0.232f * n, hubY + 0.05f * n, (-0.34f - i * 0.08f) * n, s.Dark);
        }
        p.Cyl(0.44f * n, 0.26f * n, 0, hubY, 0.38f * n, s.Shell, new Vector3(90, 0, 0), seg: 32);
        p.Cyl(0.452f * n, 0.05f * n, 0, hubY, 0.44f * n, OutOrange, new Vector3(90, 0, 0), seg: 32);
        p.Cyl(0.015f * n, 0.42f * n, 0.1f * n, hubY + 0.44f * n, -0.6f * n, steel, seg: 6);
        p.Box(0.012f * n, 0.09f * n, 0.22f * n, 0.1f * n, hubY + 0.62f * n, -0.66f * n, OutOrange);
        p.Lamp(0.045f * n, -0.1f * n, hubY + 0.31f * n, -0.5f * n, ViewStyle.Command.Beacon);
        // the rotor: six paddles, broadest a third of the way out and turned out of the wind toward the tips
        p.Moving("rotor", new Vector3(0, hubY, 0.70f * n), () =>
        {
            p.Cyl(0.30f * n, 0.30f * n, 0, 0, -0.02f * n, steel, new Vector3(90, 0, 0), seg: 24);
            p.Cyl(0.30f * n, 0.22f * n, 0, 0, 0.24f * n, WindSail, new Vector3(90, 0, 0), topR: 0.10f * n, seg: 24);
            for (int i = 0; i < 6; i++)
            {
                var turn = new Transform3D(new Basis(Vector3.Back, -i * Mathf.Tau / 6), Vector3.Zero);
                // one slice across the blade at a share t of its reach; the blade stands along y, the wind comes along z
                Vector3[] Slice(float t, float more)
                {
                    float grow = Mathf.SmoothStep(0.10f, 0.34f, t), chord = r * (0.06f + 0.155f * grow) * (1 - 0.52f * Mathf.Max(0, (t - 0.34f) / 0.66f)), thick = r * Mathf.Lerp(0.026f, 0.007f, Mathf.Sqrt(t)) + more;
                    if (t > 0.97f) chord *= 1 - 0.35f * (t - 0.97f) / 0.03f;
                    float twist = Mathf.DegToRad(Mathf.Lerp(34, 5, Mathf.Sqrt(t)));
                    var ring = new Vector3[14];
                    for (int k = 0; k < ring.Length; k++)
                    {
                        float a = k * Mathf.Tau / ring.Length, x = Mathf.Cos(a) * (chord / 2 + more) + chord * 0.10f, z = Mathf.Sin(a) * thick * (0.6f + 0.4f * Mathf.Cos(a));
                        ring[k] = new Vector3(x * Mathf.Cos(twist) - z * Mathf.Sin(twist), t * r, x * Mathf.Sin(twist) + z * Mathf.Cos(twist));
                    }
                    return ring;
                }
                Mesh Run(float t0, float t1, int steps, float more = 0) => Loft(Enumerable.Range(0, steps + 1).Select(q => Slice(Mathf.Lerp(t0, t1, q / (float)steps), more)).ToArray());
                p.Mesh(Run(0.10f, 0.90f, 20), turn, WindSail);
                p.Mesh(Run(0.90f, 1f, 5), turn, OutOrange);
                for (int q = 2; q < 9; q++) p.Mesh(Run(q / 10f - 0.0022f, q / 10f + 0.0022f, 1, 0.0016f * r), turn, WindRib);
                p.Mesh(new CylinderMesh { TopRadius = 0.075f * n, BottomRadius = 0.10f * n, Height = 0.12f * r, RadialSegments = 14, Rings = 1 }, turn * new Transform3D(Basis.Identity, new Vector3(0, 0.075f * r, 0)), steel);   // the root it is pitched by
            }
        });
        Cabinet(p, w, Half(0.6f) * 0.6f);
    }

    /// <summary>The converter cabinet at a turbine's foot, and the cable to it.</summary>
    private static void Cabinet(KitParts p, float w, float from)
    {
        var s = ViewStyle.AirLook;
        float cx = w / 2 - 0.75f, z = 0.25f;
        p.Strut(new Vector3(from * 0.5f, 0.25f, 0.1f), new Vector3(cx - 0.3f, 0.2f, z), 0.04f, s.Dark);
        p.Box(0.78f, 0.12f, 0.58f, cx, 0.06f, z, s.Skid);
        p.Box(0.7f, 1.0f, 0.5f, cx, 0.60f, z, ViewStyle.Kit.Pale);
        p.Box(0.74f, 0.06f, 0.54f, cx, 1.13f, z, p.Accent);
        for (int i = 0; i < 4; i++) p.Box(0.42f, 0.03f, 0.02f, cx, 0.75f + i * 0.08f, z + 0.255f, s.Dark);
    }

    /// <summary>A skin over closed rings of places, one after another, with both ends shut: blades and sails.</summary>
    private static ArrayMesh Loft(Vector3[][] rings)
    {
        int m = rings[0].Length;
        var tris = new List<int>();
        for (int j = 0; j + 1 < rings.Length; j++)
            for (int k = 0; k < m; k++)
            {
                int a = j * m + k, b = j * m + (k + 1) % m;
                tris.AddRange(new[] { a, b, a + m, b, b + m, a + m });
            }
        var verts = rings.SelectMany(q => q).ToList();
        var normals = new Vector3[verts.Count];
        double volume = 0;
        for (int i = 0; i < tris.Count; i += 3)
        {
            Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]], n = (b - a).Cross(c - a);
            foreach (int v in new[] { tris[i], tris[i + 1], tris[i + 2] }) normals[v] += n;
            volume += (a - verts[0]).Dot((b - verts[0]).Cross(c - verts[0]));
        }
        // outward, whichever way round the rings were given; Godot's front face runs clockwise
        float outward = volume >= 0 ? 1 : -1;
        var all = normals.Select(q => (q * outward).Normalized()).ToList();
        if (outward > 0) for (int i = 0; i < tris.Count; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
        foreach (var (ring, next) in new[] { (0, 1), (rings.Length - 1, rings.Length - 2) })
        {
            var mid = rings[ring].Aggregate(Vector3.Zero, (s, v) => s + v) / m;
            var way = (mid - rings[next].Aggregate(Vector3.Zero, (s, v) => s + v) / m).Normalized();
            int at = verts.Count;
            verts.Add(mid); all.Add(way);
            foreach (var v in rings[ring]) { verts.Add(v); all.Add(way); }
            for (int k = 0; k < m; k++)
            {
                int b = at + 1 + k, c = at + 1 + (k + 1) % m;
                bool turned = (verts[b] - mid).Cross(verts[c] - mid).Dot(way) > 0;
                tris.AddRange(turned ? new[] { at, c, b } : new[] { at, b, c });
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Normal] = all.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Index] = tris.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
