using Godot;
using MarsColony.View;

namespace MarsColony.View.Models;

/// <summary>The dishes to Earth (comms, 12-22): a guyed lattice mast with a 3 m dish on a two-axis mount, and a small telescope dome that
/// sends light. Both face south, to the default camera; the noon Earth stands there too, this far north.</summary>
public static partial class Models
{
    private static void CommsMast(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var s = ViewStyle.AirLook;
        const float foot = 0.55f, head = 0.32f, top = 8.6f;   // half widths of the lattice at its foot and head, and its height
        float At(float y) => Mathf.Lerp(foot, head, y / top);
        // the pad: a sintered slab, four feet
        p.Box(1.7f, 0.16f, 1.7f, 0, 0.08f, 0, k.Dark.Lightened(0.15f));
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                p.Cyl(0.14f, 0.12f, sx * foot, 0.22f, sz * foot, k.Steel, seg: 10);
                p.Strut(new Vector3(sx * foot, 0.2f, sz * foot), new Vector3(sx * head, top, sz * head), 0.055f, k.Pale);
                // the guys, down to anchors at the footprint's corners
                var anchor = new Vector3(sx * (w / 2 - 0.25f), 0.12f, sz * (d / 2 - 0.25f));
                p.Strut(new Vector3(sx * At(5.8f), 5.8f, sz * At(5.8f)), anchor, 0.018f, s.Dark);
                p.Box(0.34f, 0.2f, 0.34f, anchor.X, 0.1f, anchor.Z, k.Dark.Lightened(0.1f));
            }
        // the lattice: a ring and a crossed pair of struts on each face, every bay
        const int bays = 6;
        for (int i = 0; i < bays; i++)
        {
            float y0 = 0.25f + (top - 0.25f) * i / bays, y1 = 0.25f + (top - 0.25f) * (i + 1) / bays, a = At(y0), b = At(y1);
            for (int f = 0; f < 4; f++)
            {
                var turn = new Basis(Vector3.Up, Mathf.Pi / 2 * f);
                p.Strut(turn * new Vector3(-b, y1, b), turn * new Vector3(b, y1, b), 0.028f, k.Pale);
                p.Strut(turn * new Vector3(-a, y0, a), turn * new Vector3(b, y1, b), 0.022f, k.Steel);
                p.Strut(turn * new Vector3(a, y0, a), turn * new Vector3(-b, y1, b), 0.022f, k.Steel);
            }
        }
        // two orange bands, so nobody drives a rover into it
        foreach (float y in new[] { 1.65f, 7.25f })
            for (int f = 0; f < 4; f++)
            {
                var n = new Basis(Vector3.Up, Mathf.Pi / 2 * f) * new Vector3(0, 0, At(y) + 0.05f);
                p.Box(2 * At(y) + 0.1f, 0.3f, 0.03f, n.X, y, n.Z, OutOrange, new Vector3(0, 90f * f, 0));
            }
        // the platform, its drum and the yoke that turns the dish
        p.Box(1.15f, 0.08f, 1.15f, 0, top + 0.04f, 0, k.Dark.Lightened(0.1f));
        p.Cyl(0.3f, 0.42f, 0, top + 0.29f, 0, k.Steel, seg: 18);
        p.Cyl(0.33f, 0.07f, 0, top + 0.46f, 0, p.Accent, seg: 18);
        float axle = top + 1.15f;
        foreach (float sx in new[] { -1f, 1f }) p.Box(0.1f, 0.85f, 0.26f, sx * 0.36f, top + 0.88f, 0, k.Pale);
        p.Cyl(0.09f, 0.95f, 0, axle, 0, k.Steel, new Vector3(0, 0, 90), seg: 12);
        BigDish(p, new Vector3(0, axle, 0.1f), 1.5f, 38f, 14f);
        // the small stuff that makes it a radio site: two whips and a beacon beside the dish, never over it
        p.Strut(new Vector3(-0.5f, top, -0.45f), new Vector3(-0.5f, top + 2.7f, -0.45f), 0.018f, k.Pale);
        p.Strut(new Vector3(0.5f, top, -0.45f), new Vector3(0.5f, top + 2.1f, -0.45f), 0.018f, k.Pale);
        p.Lamp(0.1f, -0.5f, top + 2.76f, -0.45f, ViewStyle.Command.Beacon);
        // the amplifier cabinet at the foot, its cable up the mast, a cooling fin pack
        p.Box(0.62f, 1.05f, 0.5f, 1.2f, 0.53f, 0.35f, k.Pale);
        p.Box(0.64f, 0.07f, 0.52f, 1.2f, 1.09f, 0.35f, p.Accent);
        for (int i = 0; i < 5; i++) p.Box(0.03f, 0.7f, 0.16f, 0.98f + i * 0.11f, 0.55f, 0.68f, k.Dark);
        p.Strut(new Vector3(0.9f, 0.2f, 0.35f), new Vector3(foot, 0.35f, 0.1f), 0.035f, s.Dark);
        p.Strut(new Vector3(foot - 0.02f, 0.35f, 0.1f), new Vector3(head, top, 0.05f), 0.03f, s.Dark);
        // the ladder up the back
        for (float y = 0.5f; y < top - 0.2f; y += 0.42f) p.Box(0.34f, 0.03f, 0.03f, 0, y, -At(y) - 0.12f, k.Steel);
        foreach (float sx in new[] { -1f, 1f }) p.Strut(new Vector3(sx * 0.17f, 0.2f, -foot - 0.12f), new Vector3(sx * 0.17f, top, -head - 0.12f), 0.02f, k.Steel);
    }

    /// <summary>A dish worth the name: a true paraboloid with both faces, a rolled rim, ribs behind it, the electronics hub, and its feed on three legs.</summary>
    private static void BigDish(KitParts p, Vector3 pivot, float r, float elevationDeg, float yawDeg)
    {
        var k = ViewStyle.Kit;
        // the dish looks along local +z, then up by its elevation and round by its yaw
        var turn = Basis.FromEuler(new Vector3(-Mathf.DegToRad(elevationDeg), Mathf.DegToRad(yawDeg), 0));
        Vector3 W(Vector3 v) => pivot + turn * v;
        const float back = 0.42f;                       // the bowl's bottom, ahead of the axle
        float focus = r * 0.75f, deep = r * r / (4 * focus);
        float Sag(float q) => back + q * q / (4 * focus);
        var bowl = new Transform3D(turn, pivot);
        p.Mesh(Paraboloid(r, focus, back, 40, 7, front: true), bowl, new Color(0.94f, 0.94f, 0.92f));
        p.Mesh(Paraboloid(r, focus, back - 0.03f, 40, 7, front: false), bowl, k.Pale.Darkened(0.12f));
        const int n = 40;
        for (int i = 0; i < n; i++)
        {
            float a0 = Mathf.Tau * i / n, a1 = Mathf.Tau * (i + 1) / n, z = Sag(r) - 0.015f;
            p.Strut(W(new Vector3(r * Mathf.Cos(a0), r * Mathf.Sin(a0), z)), W(new Vector3(r * Mathf.Cos(a1), r * Mathf.Sin(a1), z)), 0.032f, k.Steel);
        }
        for (int i = 0; i < 8; i++)   // the ribs
        {
            float a = Mathf.Tau * i / 8, c = Mathf.Cos(a), q = Mathf.Sin(a);
            p.Strut(W(new Vector3(0.22f * c, 0.22f * q, back - 0.2f)), W(new Vector3(r * 0.86f * c, r * 0.86f * q, Sag(r * 0.86f) - 0.07f)), 0.028f, k.Steel);
        }
        var hub = W(new Vector3(0, 0, back - 0.2f));
        var deg = new Vector3(90f - elevationDeg, yawDeg, 0);   // a cylinder laid along the dish's axis
        p.Cyl(0.27f, 0.34f, hub.X, hub.Y, hub.Z, k.Dark.Lightened(0.12f), deg, seg: 16);
        var tip = new Vector3(0, 0, back + focus);
        for (int i = 0; i < 3; i++)   // the feed's legs
        {
            float a = Mathf.Tau * i / 3 + Mathf.Pi / 2, q = r * 0.8f;
            p.Strut(W(new Vector3(q * Mathf.Cos(a), q * Mathf.Sin(a), Sag(q))), W(tip + new Vector3(0.06f * Mathf.Cos(a), 0.06f * Mathf.Sin(a), 0)), 0.02f, k.Dark);
        }
        var feed = W(tip);
        p.Cyl(0.13f, 0.2f, feed.X, feed.Y, feed.Z, p.Accent, deg, topR: 0.09f, seg: 12);
    }

    /// <summary>A dish face about +z with its bottom at z0; front faces the focus.</summary>
    private static ArrayMesh Paraboloid(float r, float focus, float z0, int around, int rings, bool front)
    {
        var st = new SurfaceTool();
        st.Begin(Godot.Mesh.PrimitiveType.Triangles);
        for (int j = 0; j <= rings; j++)
            for (int i = 0; i <= around; i++)
            {
                float q = r * j / rings, a = Mathf.Tau * i / around, x = q * Mathf.Cos(a), y = q * Mathf.Sin(a);
                var n = new Vector3(-x / (2 * focus), -y / (2 * focus), 1).Normalized();
                st.SetNormal(front ? n : -n);
                st.SetUV(new Vector2(i / (float)around, j / (float)rings));
                st.AddVertex(new Vector3(x, y, z0 + q * q / (4 * focus)));
            }
        int row = around + 1;
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < around; i++)
            {
                int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                int[] tri = front ? [a, d, c, a, b, d] : [a, c, d, a, d, b];
                foreach (int v in tri) st.AddIndex(v);
            }
        return st.Commit();
    }

    private static void LaserLink(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var s = ViewStyle.AirLook;
        const float r = 1.75f, wall = 1.35f;
        // the ring wall on its slab, a door, and the rail the dome turns on
        p.Box(w - 0.5f, 0.14f, d - 0.5f, 0, 0.07f, 0, k.Dark.Lightened(0.15f));
        p.Cyl(r, wall, 0, 0.14f + wall / 2, 0, k.Pale, seg: 32);
        p.Cyl(r + 0.05f, 0.16f, 0, 0.3f, 0, k.Dark, seg: 32);
        p.Cyl(r + 0.08f, 0.12f, 0, 0.14f + wall, 0, k.Steel, seg: 32);
        p.Cyl(r + 0.03f, 0.1f, 0, wall - 0.12f, 0, p.Accent, seg: 32);
        p.Box(0.75f, 1.1f, 0.12f, -r * 0.71f, 0.7f, r * 0.71f, k.Dark, new Vector3(0, -45, 0));
        p.Box(0.6f, 0.95f, 0.14f, -r * 0.715f, 0.68f, r * 0.715f, k.Cabinet, new Vector3(0, -45, 0));
        // the dome, open in a slit from its rail to past the top, two shutter rails along it
        const float half = 0.52f;
        float y0 = 0.2f + wall;
        p.Mesh(SlitDome(r - 0.02f, half, 1.75f, 40, 14, out_: true), new Transform3D(Basis.Identity, new Vector3(0, y0, 0)), new Color(0.93f, 0.93f, 0.91f));
        p.Mesh(SlitDome(r - 0.08f, half, 1.75f, 40, 14, out_: false), new Transform3D(Basis.Identity, new Vector3(0, y0, 0)), k.Dark);
        foreach (float sx in new[] { -1f, 1f })
        {
            float inner = Mathf.Sqrt(r * r - half * half) + 0.02f;
            const int n = 14;
            for (int i = 0; i < n; i++)
            {
                float a0 = 1.75f * i / n, a1 = 1.75f * (i + 1) / n;
                p.Strut(new Vector3(sx * half, y0 + inner * Mathf.Sin(a0), inner * Mathf.Cos(a0)), new Vector3(sx * half, y0 + inner * Mathf.Sin(a1), inner * Mathf.Cos(a1)), 0.045f, k.Steel);
            }
        }
        // the telescope looking out of the slit
        const float up = 40f;
        var look = new Vector3(0, Mathf.Sin(Mathf.DegToRad(up)), Mathf.Cos(Mathf.DegToRad(up)));
        var c = new Vector3(0, y0 + 0.15f, 0);
        var deg = new Vector3(90f - up, 0, 0);
        Vector3 L(float along) => c + look * along;
        p.Cyl(0.2f, 1.0f, 0, y0 - 0.45f, 0, k.Steel, seg: 14);
        var tube = L(0.75f); p.Cyl(0.44f, 2.1f, tube.X, tube.Y, tube.Z, s.Shell, deg, seg: 24);
        var ring = L(1.8f); p.Cyl(0.48f, 0.12f, ring.X, ring.Y, ring.Z, OutOrange, deg, seg: 24);
        var glass = L(1.87f); p.Cyl(0.4f, 0.02f, glass.X, glass.Y, glass.Z, new Color(0.10f, 0.20f, 0.24f), deg, seg: 24);
        var eye = L(1.86f); p.Lamp(0.07f, eye.X, eye.Y, eye.Z, new Color(0.45f, 1f, 0.75f));   // the uplink beacon it steers by
        // the laser's cabinet and radiator fins behind the wall, and a cable
        p.Box(1.0f, 1.1f, 0.55f, 1.65f, 0.69f, 1.75f, k.Pale);
        p.Box(1.02f, 0.07f, 0.57f, 1.65f, 1.27f, 1.75f, p.Accent);
        for (int i = 0; i < 7; i++) p.Box(0.03f, 0.8f, 0.18f, 1.26f + i * 0.13f, 0.7f, 2.1f, k.Dark);
        p.Strut(new Vector3(1.4f, 0.22f, 1.5f), new Vector3(1.1f, 0.22f, 1.2f), 0.05f, s.Dark);
        p.Strut(new Vector3(-1.9f, 0.14f, -1.9f), new Vector3(-1.9f, 2.6f, -1.9f), 0.03f, k.Steel);   // its little weather post
        p.Lamp(0.08f, -1.9f, 2.65f, -1.9f, ViewStyle.Command.Beacon);
    }

    /// <summary>A half ball of radius r with a slot of half width `half` cut from the +z horizon up over the top as far as `over` radians.</summary>
    private static ArrayMesh SlitDome(float r, float half, float over, int around, int rings, bool out_)
    {
        var st = new SurfaceTool();
        st.Begin(Godot.Mesh.PrimitiveType.Triangles);
        // lay it out about the x axis: slices of x from -r to r, arcs from the front horizon over the top to the back
        var xs = new List<float>();
        for (int i = 0; i <= rings; i++) xs.Add(-r + (r - half) * (1 - Mathf.Cos(Mathf.Pi / 2 * i / rings)));   // finer near the pole
        xs[^1] = -half;
        var all = xs.Concat(new[] { half }).Concat(xs.AsEnumerable().Reverse().Skip(1).Select(x => -x)).ToList();
        int n = 0;
        for (int i = 0; i + 1 < all.Count; i++)
        {
            bool slot = Mathf.Abs(all[i] + all[i + 1]) < 1e-4f;
            for (int j = 0; j < around; j++)
            {
                float a0 = Mathf.Pi * j / around, a1 = Mathf.Pi * (j + 1) / around;
                if (slot && a1 <= over + 0.04f) continue;
                Vector3 V(float x, float a) { float q = Mathf.Sqrt(Mathf.Max(0, r * r - x * x)); return new Vector3(x, q * Mathf.Sin(a), q * Mathf.Cos(a)); }
                var quad = new[] { V(all[i], a0), V(all[i + 1], a0), V(all[i + 1], a1), V(all[i], a1) };
                foreach (var v in quad) { st.SetNormal(out_ ? v.Normalized() : -v.Normalized()); st.SetUV(new Vector2(v.X, v.Y)); st.AddVertex(v); }
                foreach (int t in out_ ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }) st.AddIndex(n + t);
                n += 4;
            }
        }
        return st.Commit();
    }
}
