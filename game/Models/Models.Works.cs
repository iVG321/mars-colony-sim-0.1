using Godot;

namespace MarsColony.View.Models;

/// <summary>The start kit's outdoor machines after the painted pictures (free pass, 12-23): digger, smelter, polymer plant, brick press, water
/// recycler, ice drill, ice melter, tank farm, soil oven. White cases bolted into dark steel frames, on the beds they were shipped on, with pipes
/// that go somewhere and soil that lies in heaps. Each keeps the plan its placeholder had.</summary>
public static partial class Models
{
    static readonly Color WorksCopper = new(0.62f, 0.34f, 0.17f), WorksSoil = new(0.50f, 0.32f, 0.22f, HullLook.Soil), WorksSlag = new(0.11f, 0.10f, 0.105f, HullLook.Matte),
        WorksBlack = new(0.06f, 0.055f, 0.05f);

    private sealed partial class KitParts
    {
        /// <summary>The steel bed a machine was shipped on: beams on feet, cross members, a grating between. Returns its top.</summary>
        public float Bed(float w, float d)
        {
            const float top = 0.24f;
            var f = ViewStyle.HullFrame;
            var k = ViewStyle.Kit;
            foreach (float z in Sides)
            {
                Box(w - 0.1f, 0.12f, 0.12f, 0, top - 0.06f, z * (d / 2 - 0.12f), f);
                int feet = Math.Max(2, (int)(w / 2.2f) + 1);
                for (int i = 0; i < feet; i++)
                {
                    float x = (w - 0.4f) * (i / (feet - 1f) - 0.5f);
                    Box(0.26f, 0.04f, 0.26f, x, 0.02f, z * (d / 2 - 0.13f), f);
                    Box(0.10f, 0.10f, 0.10f, x, 0.08f, z * (d / 2 - 0.12f), k.Steel);
                }
            }
            int ties = Math.Max(2, (int)Mathf.Round(w / 0.8f) + 1);
            for (int i = 0; i < ties; i++) Box(0.10f, 0.10f, d - 0.3f, (w - 0.2f) * (i / (ties - 1f) - 0.5f), top - 0.06f, 0, f);
            Box(w - 0.2f, 0.02f, d - 0.34f, 0, top - 0.005f, 0, ViewStyle.AirLook.Skid.Darkened(0.25f));
            return top;
        }

        /// <summary>A square case in dark corner posts and rails, its foot at y.</summary>
        public void Case(float w, float h, float d, float x, float y, float z, Color sheet, float post = 0.07f)
        {
            var f = ViewStyle.HullFrame;
            Box(w - 0.03f, h - 0.03f, d - 0.03f, x, y + h / 2, z, sheet);
            foreach (float a in Sides)
                foreach (float b in Sides) Box(post, h, post, x + a * (w - post) / 2, y + h / 2, z + b * (d - post) / 2, f);
            foreach (float up in new[] { post / 2, h - post / 2 })
            {
                foreach (float b in Sides) Box(w - post, post, post * 0.96f, x, y + up, z + b * (d - post) / 2, f);
                foreach (float a in Sides) Box(post * 0.96f, post, d - post, x + a * (w - post) / 2, y + up, z, f);
            }
        }

        /// <summary>A beam from one place to another.</summary>
        public void Beam(Vector3 a, Vector3 b, float thick, Color c)
        {
            var dir = b - a;
            Mesh(new BoxMesh { Size = new Vector3(thick, dir.Length(), thick) }, new Transform3D(new Basis(new Quaternion(Vector3.Up, dir.Normalized())), (a + b) / 2), c);
        }

        /// <summary>A pipe through a few places, a ball in each bend, a flange at each end.</summary>
        public void Pipe(float r, Color c, params Vector3[] at)
        {
            void Piece(Vector3 a, Vector3 b, float wide, Color of)
            {
                var dir = b - a;
                Mesh(new CylinderMesh { TopRadius = wide, BottomRadius = wide, Height = dir.Length(), RadialSegments = 10, Rings = 1 },
                    new Transform3D(new Basis(new Quaternion(Vector3.Up, dir.Normalized())), (a + b) / 2), of);
            }
            for (int i = 0; i + 1 < at.Length; i++)
            {
                Piece(at[i], at[i + 1], r, c);
                if (i > 0) Ball(r * 1.12f, at[i].X, at[i].Y, at[i].Z, c);
            }
            Vector3 first = (at[1] - at[0]).Normalized(), last = (at[^1] - at[^2]).Normalized();
            Piece(at[0], at[0] + first * 0.04f, r * 1.6f, ViewStyle.HullFrame);
            Piece(at[^1] - last * 0.04f, at[^1], r * 1.6f, ViewStyle.HullFrame);
        }

        /// <summary>A standing tank: a dark foot ring, the shell, a domed crown, a stripe, straps and a valve.</summary>
        public void Tank(float r, float h, float x, float y, float z, Color shell, Color stripe)
        {
            var f = ViewStyle.HullFrame;
            Cyl(r * 1.06f, 0.10f, x, y + 0.05f, z, f, seg: 20);
            Cyl(r, h - 0.1f, x, y + 0.1f + (h - 0.1f) / 2, z, shell, seg: 20);
            Mesh(new SphereMesh { Radius = r, Height = r * 0.55f, IsHemisphere = true, RadialSegments = 20, Rings = 5 }, new Transform3D(Basis.Identity, new Vector3(x, y + h, z)), shell);
            Cyl(r * 1.02f, h * 0.10f, x, y + h * 0.74f, z, stripe, seg: 20);
            foreach (float up in new[] { 0.28f, 0.56f }) Cyl(r * 1.03f, 0.045f, x, y + h * up, z, f, seg: 20);
            Cyl(r * 0.2f, 0.10f, x, y + h + r * 0.55f, z, ViewStyle.Kit.Steel, seg: 10);
        }

        /// <summary>A row of dark louvres on a face looking south (or, turned, west).</summary>
        public void Louvres(float wide, int n, float x, float y, float z, bool west = false)
        {
            for (int i = 0; i < n; i++) Box(west ? 0.025f : wide, 0.03f, west ? wide : 0.025f, x, y + i * 0.07f, z, ViewStyle.Kit.Dark);
        }

        /// <summary>A pile as it falls: a low uneven cone, clods at its foot.</summary>
        public void Heap(float r, float h, float x, float y, float z, Color c)
        {
            const int rings = 5, seg = 18;
            float At(float a, float t) => 1 + 0.10f * Mathf.Sin(a * 3 + x * 5) + 0.06f * Mathf.Sin(a * 7 + z * 9 + t * 4);
            Vector3 On(int i, float a)
            {
                float t = i / (float)rings;
                return new Vector3(Mathf.Cos(a) * r * t * At(a, t), h * (0.55f * (1 - t) + 0.45f * (1 - t * t)) - (i == rings ? 0.03f : 0), Mathf.Sin(a) * r * t * At(a, t));
            }
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var index = new List<int>();
            for (int i = 0; i <= rings; i++)
                for (int s = 0; s <= seg; s++)
                {
                    float a = Mathf.Tau * s / seg;
                    verts.Add(On(i, a));
                    norms.Add(new Vector3(Mathf.Cos(a) * h * (i == 0 ? 0 : 1), r, Mathf.Sin(a) * h * (i == 0 ? 0 : 1)).Normalized());
                    if (i == rings || s == seg) continue;
                    int q = i * (seg + 1) + s, u = q + seg + 1;
                    index.AddRange([q, u, u + 1, q, u + 1, q + 1]);
                }
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Godot.Mesh.ArrayType.Max);
            arrays[(int)Godot.Mesh.ArrayType.Vertex] = verts.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Normal] = norms.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Index] = index.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
            Mesh(mesh, new Transform3D(Basis.Identity, new Vector3(x, y, z)), c);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.1f + x, far = r * (0.95f + 0.22f * (i % 3) / 2f), s = 0.05f + 0.035f * (i % 3);
                Box(s * 1.3f, s, s, x + Mathf.Cos(a) * far, y + s * 0.4f, z + Mathf.Sin(a) * far, c with { A = HullLook.Matte }, new Vector3(i * 20, i * 50, i * 35));
            }
        }

        /// <summary>An open steel bin with a thick rim, something heaped in it.</summary>
        public void Bin(float w, float h, float d, float x, float y, float z, Color sheet, Color load)
        {
            const float t = 0.05f;
            foreach (float s in Sides)
            {
                Box(w, h, t, x, y + h / 2, z + s * (d - t) / 2, sheet);
                Box(t, h, d - 2 * t, x + s * (w - t) / 2, y + h / 2, z, sheet);
                Box(w + 0.04f, 0.07f, t + 0.04f, x, y + h, z + s * (d - t) / 2, ViewStyle.HullFrame);
                Box(t + 0.04f, 0.07f, d, x + s * (w - t) / 2, y + h, z, ViewStyle.HullFrame);
            }
            Box(w - t, h * 0.75f, d - t, x, y + h * 0.375f, z, load);
            Heap(Mathf.Min(w, d) / 2 - t, h * 0.45f, x, y + h * 0.74f, z, load);
        }

        /// <summary>A funnel, mouth up, on four legs, its foot at y.</summary>
        public void Funnel(float r, float h, float legs, float x, float y, float z, Color sheet, Color load)
        {
            var f = ViewStyle.HullFrame;
            Cyl(r * 0.28f, h, x, y + legs + h / 2, z, sheet, topR: r, seg: 20);
            Cyl(r * 1.05f, 0.09f, x, y + legs + h, z, f, seg: 20);
            Cyl(r * 0.94f, 0.02f, x, y + legs + h + 0.045f, z, load, seg: 20);
            Cyl(r * 0.32f, 0.12f, x, y + legs, z, f, seg: 14);
            foreach (float a in Sides)
                foreach (float b in Sides) Beam(new Vector3(x + a * r * 0.82f, y, z + b * r * 0.82f), new Vector3(x + a * r * 0.62f, y + legs + h * 0.86f, z + b * r * 0.62f), 0.07f, f);
        }
    }

    /// <summary>The regolith digger: a winch house, a braced lattice mast, a lattice boom on its stay and the drag bucket hanging over the trench it cuts,
    /// the heap behind.</summary>
    private static void Digger(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        var crane = ViewStyle.Shop.Crane;
        float mx = -w / 2 + 0.85f, mz = -d / 2 + 0.85f, bx = w / 2 - 0.9f, bz = d / 2 - 0.9f;
        // the house: a white case on outriggers, its winch drum behind a guard, a window, louvres
        foreach (float a in Sides)
            foreach (float b in Sides)
            {
                p.Beam(new Vector3(mx, 0.22f, mz), new Vector3(mx + a * 0.78f, 0.10f, mz + b * 0.78f), 0.12f, f);
                p.Cyl(0.13f, 0.06f, mx + a * 0.78f, 0.03f, mz + b * 0.78f, k.Steel, seg: 12);
            }
        p.Case(1.0f, 0.95f, 1.0f, mx, 0.26f, mz, ViewStyle.HullWhite);
        p.Box(0.94f, 0.10f, 0.94f, mx, 1.10f, mz, p.Accent);
        p.Louvres(0.5f, 4, mx, 0.45f, mz + 0.50f);
        p.Box(0.30f, 0.22f, 0.03f, mx + 0.2f, 0.88f, mz + 0.49f, WorksBlack);
        p.Moving("drum", new Vector3(mx + 0.62f, 0.62f, mz), () =>
        {
            p.Cyl(0.17f, 0.5f, 0, 0, 0, k.Steel, new Vector3(90, 0, 0), seg: 14);
            foreach (float s in Sides)
            {
                p.Cyl(0.25f, 0.04f, 0, 0, s * 0.26f, f, new Vector3(90, 0, 0), seg: 18);
                for (int i = 0; i < 3; i++) p.Box(0.42f, 0.05f, 0.012f, 0, 0, s * 0.285f, k.Steel, new Vector3(0, 0, i * 60));
            }
        });
        // the mast: four posts and the lacing between
        const float foot = 1.24f, top = 3.5f, half = 0.17f;
        foreach (float a in Sides) foreach (float b in Sides) p.Box(0.055f, top - foot, 0.055f, mx + a * half, (top + foot) / 2, mz + b * half, f);
        const int lace = 5;
        for (int i = 0; i < lace; i++)
        {
            float y0 = foot + (top - foot) * i / lace, y1 = foot + (top - foot) * (i + 1) / lace, s = i % 2 == 0 ? 1 : -1;
            foreach (float b in Sides)
            {
                p.Beam(new Vector3(mx - s * half, y0, mz + b * half), new Vector3(mx + s * half, y1, mz + b * half), 0.03f, f);
                p.Beam(new Vector3(mx + b * half, y0, mz - s * half), new Vector3(mx + b * half, y1, mz + s * half), 0.03f, f);
            }
        }
        p.Box(0.46f, 0.10f, 0.46f, mx, top, mz, crane);
        // the boom out over the trench, swung and raised about its foot: three chords laced together, the sheave at its tip. Its frame lies along it
        Vector3 root = new(mx, 2.35f, mz), tip = new(bx, 3.05f, bz);
        float yaw = -Mathf.RadToDeg(Mathf.Atan2(bz - mz, bx - mx)), run = new Vector2(bx - mx, bz - mz).Length();
        p.Cyl(0.26f, 0.12f, mx, 2.29f, mz, crane, seg: 18);
        p.Moving("boom", root, () =>
        {
            var end = new Vector3(run, tip.Y - root.Y, 0);
            var side = new Vector3(0, 0, 0.13f); var up = side.Cross(end.Normalized()).Normalized() * 0.24f;
            if (up.Y < 0) up = -up;
            p.Box(0.24f, 0.16f, 0.42f, 0.1f, 0, 0, f);
            p.Beam(side, end, 0.06f, crane); p.Beam(-side, end, 0.06f, crane); p.Beam(up, end + up * 0.3f, 0.06f, crane);
            const int bays = 7;
            for (int i = 0; i < bays; i++)
            {
                float t = i / (float)bays, n = (i + 0.5f) / bays;
                Vector3 low = end * t, mid = end * n + up * (1 - 0.7f * n);
                foreach (float s in Sides) { p.Beam(low + side * s * (1 - t), mid, 0.028f, crane); p.Beam(end * ((i + 1f) / bays) + side * s * (1 - (i + 1f) / bays), mid, 0.028f, crane); }
            }
            p.Cyl(0.13f, 0.06f, end.X, end.Y, 0, f, new Vector3(90, 0, 0), seg: 14);
        }, yawDeg: yaw);
        var across = new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * Vector3.Back;
        foreach (float s in Sides) p.Rope(s < 0 ? "stay_l" : "stay_r", null, new Vector3(mx, top, mz) + across * s * 0.13f, "boom", tip + new Vector3(0, 0.07f, 0) + across * s * 0.05f, 0.009f, k.Steel);
        // the bucket hanging from it: an open steel scoop, its teeth towards the machine it is dragged to, soil in it
        const float by = 0.72f;
        p.Moving("bucket", new Vector3(bx, by, bz), () =>
        {
            p.Box(0.56f, 0.06f, 0.62f, 0, 0, 0, k.Steel);
            foreach (float s in Sides) p.Box(0.56f, 0.40f, 0.05f, 0, 0.19f, s * 0.31f, crane);
            p.Box(0.05f, 0.40f, 0.62f, 0.28f, 0.19f, 0, crane);
            for (int i = 0; i < 4; i++) p.Box(0.18f, 0.05f, 0.06f, -0.34f, 0, -0.24f + i * 0.16f, k.Steel);
            foreach (float s in Sides) p.Beam(new Vector3(-0.2f, 0.36f, s * 0.31f), new Vector3(0.05f, 0.62f, s * 0.05f), 0.03f, k.Dark);   // its bail
            p.Beam(new Vector3(0.05f, 0.62f, -0.07f), new Vector3(0.05f, 0.62f, 0.07f), 0.04f, k.Dark);
        }, on: "boom", yawDeg: yaw, hangs: tip);
        p.Moving("load", new Vector3(bx, by + 0.03f, bz), () => { p.Box(0.50f, 0.20f, 0.54f, 0, 0.11f, 0, WorksSoil); p.Heap(0.27f, 0.16f, 0, 0.20f, 0, WorksSoil); }, on: "bucket", yawDeg: yaw);
        p.Rope("hoist", "boom", tip, "bucket", new Vector3(bx, by + 0.62f, bz) + new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * new Vector3(0.05f, 0, 0), 0.010f, k.Dark);
        p.Rope("drag", null, new Vector3(mx + 0.45f, 0.62f, mz + 0.3f), "bucket", new Vector3(bx, by, bz) + new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * new Vector3(-0.3f, 0.1f, 0), 0.008f, k.Dark);
        // the trench under it, its spoil, and the heap it has made
        p.Cyl(0.78f, 0.03f, bx - 0.05f, 0.012f, bz, new Color(0.36f, 0.22f, 0.15f, HullLook.Soil), seg: 14);
        for (int i = 0; i < 5; i++) { float a = 0.5f + i * 0.85f; p.Heap(0.24f + 0.05f * (i % 2), 0.13f, bx - 0.05f + Mathf.Cos(a) * 0.76f, 0, bz - 0.1f - Mathf.Sin(a) * 0.70f, WorksSoil); }
        p.Heap(0.42f, 0.22f, bx - 1.05f, 0, bz + 0.35f, WorksSoil);
        p.Heap(1.05f, 0.95f, w / 2 - 1.15f, 0, -d / 2 + 1.2f, WorksSoil);
        p.Lamp(0.06f, mx, top + 0.11f, mz, WaterHeat);
    }

    /// <summary>The smelter: a banded furnace on its brick footing with a working platform and a ladder, a hood into the stack, molten metal in the tap
    /// spout, the hydrogen loop's bottles on a rack, bars cooling and slag tipped at the end.</summary>
    private static void Smelter(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        float deck = p.Bed(w, d), fx = -w / 2 + 1.6f, fz = -0.2f;
        for (int i = 0; i < 3; i++) p.Box(2.3f - i * 0.12f, 0.17f, 2.3f - i * 0.12f, fx, deck + 0.085f + i * 0.17f, fz, IndRefractory.Darkened(0.06f * i));
        float foot = deck + 0.51f;
        p.Cyl(0.98f, 0.55f, fx, foot + 0.275f, fz, k.Steel.Darkened(0.3f), topR: 0.90f, seg: 24);
        p.Cyl(0.90f, 1.05f, fx, foot + 1.07f, fz, ViewStyle.HullWhite, seg: 24);
        p.Cyl(0.90f, 0.42f, fx, foot + 1.80f, fz, k.Steel.Darkened(0.2f), topR: 0.42f, seg: 24);
        foreach (float y in new[] { 0.56f, 1.06f, 1.58f }) p.Cyl(0.945f, 0.10f, fx, foot + y, fz, f, seg: 24);
        p.Cyl(0.92f, 0.13f, fx, foot + 1.32f, fz, p.Accent, seg: 24);
        for (int i = 0; i < 8; i++) { float a = Mathf.Tau * (i + 0.5f) / 8; p.Box(0.08f, 1.05f, 0.10f, fx + Mathf.Cos(a) * 0.92f, foot + 1.07f, fz + Mathf.Sin(a) * 0.92f, f, new Vector3(0, 90 - Mathf.RadToDeg(a), 0)); }
        // the hood and the stack, a duct between
        p.Cyl(0.44f, 0.16f, fx, foot + 2.08f, fz, f, seg: 18);
        p.Pipe(0.17f, k.Steel, new Vector3(fx, foot + 2.1f, fz), new Vector3(fx, foot + 2.5f, fz), new Vector3(fx + 1.15f, foot + 2.5f, fz - 0.8f), new Vector3(fx + 1.15f, deck + 0.9f, fz - 0.8f));
        p.Case(0.7f, 0.95f, 0.7f, fx + 1.15f, deck, fz - 0.8f, k.Cabinet.Darkened(0.25f));   // the dust catcher
        p.Cyl(0.13f, 1.35f, fx + 0.45f, foot + 3.05f, fz - 0.32f, k.Dark, seg: 12);
        p.Cyl(0.19f, 0.10f, fx + 0.45f, foot + 3.55f, fz - 0.32f, f, seg: 12);
        p.Vent(fx + 0.45f, foot + 3.75f, fz - 0.32f, 0.16f);
        // the tap: a dark mouth, the glow in it, the runner down to a mould
        p.Box(0.62f, 0.50f, 0.22f, fx, foot + 0.24f, fz + 0.96f, f);
        p.Moving("mouth", new Vector3(fx, foot + 0.25f, fz + 1.07f), () => p.Box(0.34f, 0.24f, 0.04f, 0, 0, 0, IndHot), hot: true);
        foreach (float s in Sides) p.Box(0.05f, 0.12f, 0.62f, fx + s * 0.13f, foot - 0.06f, fz + 1.30f, f, new Vector3(20, 0, 0));
        p.Moving("runner", new Vector3(fx, foot - 0.08f, fz + 1.30f), () => p.Box(0.18f, 0.03f, 0.60f, 0, 0, 0, IndHot, new Vector3(20, 0, 0)), hot: true);
        p.Box(0.62f, 0.26f, 0.34f, fx, deck + 0.13f, fz + 1.68f, k.Dark);
        p.Moving("mould", new Vector3(fx, deck + 0.265f, fz + 1.68f), () => p.Box(0.46f, 0.02f, 0.20f, 0, 0, 0, IndHot), hot: true);
        // spy holes round its foot: the fire shows from every side
        p.Moving("holes", new Vector3(fx, foot + 0.30f, fz), () =>
        {
            for (int i = 0; i < 9; i++) { float a = Mathf.Tau * i / 9 + 0.35f; p.Box(0.17f, 0.10f, 0.05f, Mathf.Cos(a) * 0.955f, 0, Mathf.Sin(a) * 0.955f, IndHot, new Vector3(0, 90 - Mathf.RadToDeg(a), 0)); }
        }, hot: true);
        // the skip that charges it, up a steep rail at its back and over the lip of the hood
        Vector3 low = new(fx - 0.42f, deck + 0.22f, -d / 2 + 0.22f), high = new(fx - 0.42f, foot + 2.22f, fz - 0.62f);
        var climb = high - low;
        foreach (float s in Sides) p.Beam(low + new Vector3(s * 0.15f, -0.16f, 0) - climb * 0.04f, high + new Vector3(s * 0.15f, -0.10f, 0), 0.055f, f);
        for (int i = 0; i < 7; i++) p.Box(0.30f, 0.035f, 0.05f, low.X, low.Y - 0.15f + climb.Y * (i + 0.3f) / 7, low.Z + climb.Z * (i + 0.3f) / 7, k.Steel);
        foreach (float s in Sides) p.Beam(new Vector3(high.X + s * 0.15f, high.Y - 0.1f, high.Z), new Vector3(high.X + s * 0.15f, high.Y + 0.45f, high.Z + 0.14f), 0.05f, f);
        p.Cyl(0.09f, 0.34f, high.X, high.Y + 0.45f, high.Z + 0.14f, ViewStyle.Shop.Crane, new Vector3(0, 0, 90), seg: 12);
        p.Moving("skip", low, () =>
        {
            p.Box(0.34f, 0.05f, 0.36f, 0, -0.08f, 0, k.Steel);
            foreach (float s in Sides) { p.Box(0.04f, 0.30f, 0.36f, s * 0.16f, 0.06f, 0, ViewStyle.Shop.Crane); p.Box(0.34f, 0.30f, 0.04f, 0, 0.06f, s * 0.17f, ViewStyle.Shop.Crane); }
        });
        p.Moving("charge", low + new Vector3(0, 0.02f, 0), () => { p.Box(0.29f, 0.14f, 0.30f, 0, 0.03f, 0, WorksSoil); p.Heap(0.15f, 0.10f, 0, 0.10f, 0, WorksSoil); }, on: "skip");
        p.Rope("skip_rope", null, new Vector3(high.X, high.Y + 0.45f, high.Z + 0.05f), "skip", low + new Vector3(0, 0.12f, 0.17f), 0.010f, k.Dark);
        // the platform round its west side, with a ladder and a rail
        float py = foot + 1.0f;
        p.Box(0.52f, 0.06f, 1.9f, fx - 1.16f, py, fz, k.Steel.Darkened(0.2f));
        foreach (float z in new[] { -0.9f, 0f, 0.9f }) { p.Box(0.05f, 0.85f, 0.05f, fx - 1.39f, py + 0.42f, fz + z, p.Accent); p.Beam(new Vector3(fx - 1.38f, py, fz + z), new Vector3(fx - 0.96f, py - 0.55f, fz + z), 0.06f, f); }
        foreach (float y in new[] { 0.45f, 0.85f }) p.Box(0.04f, 0.04f, 1.85f, fx - 1.39f, py + y, fz, p.Accent);
        foreach (float x in Sides) p.Beam(new Vector3(fx - 1.16f + x * 0.17f, 0.05f, fz + 1.45f), new Vector3(fx - 1.16f + x * 0.17f, py + 0.6f, fz + 0.98f), 0.045f, f);
        for (int i = 0; i < 6; i++) { float t = (i + 0.7f) / 7f; p.Box(0.34f, 0.03f, 0.05f, fx - 1.16f, Mathf.Lerp(0.05f, py + 0.6f, t), Mathf.Lerp(fz + 1.45f, fz + 0.98f, t), k.Steel); }
        // the hydrogen loop: three long bottles racked along the back, a pipe into the furnace
        float rx = w / 2 - 1.35f, rz = -d / 2 + 0.55f;
        foreach (float x in Sides) p.Box(0.10f, 1.05f, 0.75f, rx + x * 0.7f, deck + 0.52f, rz, f);
        for (int i = 0; i < 3; i++)
        {
            float y = deck + (i < 2 ? 0.27f : 0.76f), z = rz + (i == 0 ? -0.2f : i == 1 ? 0.2f : 0);
            p.Cyl(0.19f, 1.7f, rx, y, z, ViewStyle.HullWhite, new Vector3(0, 0, 90), seg: 16);
            p.Cyl(0.195f, 0.12f, rx + 0.35f, y, z, ViewStyle.Shop.Bottles[0], new Vector3(0, 0, 90), seg: 16);
            foreach (float s in Sides) p.Ball(0.187f, rx + s * 0.85f, y, z, ViewStyle.HullWhite);
        }
        // bars cooling on a rack, slag tipped by the corner
        foreach (float x in Sides) p.Box(0.08f, 0.32f, 0.72f, rx + x * 0.5f, deck + 0.16f, 0.25f, f);
        for (int i = 0; i < 8; i++) p.Box(1.35f, 0.09f, 0.10f, rx, deck + 0.37f + (i / 5) * 0.10f, 0f + (i % 5) * 0.13f + (i / 5) * 0.06f, ViewStyle.Shop.MarsSteel.Lightened(0.03f * (i % 3)));
        p.Moving("bar", new Vector3(rx, deck + 0.52f, 0.06f), () => p.Box(1.35f, 0.09f, 0.10f, 0, 0, 0, IndHot), hot: true);
        p.Heap(0.62f, 0.55f, w / 2 - 0.85f, deck, d / 2 - 0.8f, WorksSlag);
    }

    /// <summary>The polymer plant: the electrolyser in its case, two tall reactor columns braced in a frame with a landing and a ladder, pipes between, the
    /// pellet hopper over a bagging stand, an oxygen tank.</summary>
    private static void PolymerPlant(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        float deck = p.Bed(w, d), ex = -w / 2 + 0.72f, ed = d * 0.55f;
        p.Case(1.0f, 1.25f, ed, ex, deck, 0, ViewStyle.HullWhite);
        p.Box(0.96f, 0.12f, ed - 0.04f, ex, deck + 1.0f, 0, p.Accent);
        p.Louvres(ed * 0.55f, 5, ex - 0.50f, deck + 0.3f, 0, west: true);
        p.Louvres(0.55f, 4, ex, deck + 0.35f, ed / 2);
        p.Box(0.6f, 0.10f, ed * 0.5f, ex, deck + 1.30f, 0, f);
        for (int i = 0; i < 6; i++) p.Box(0.52f, 0.16f, 0.03f, ex, deck + 1.40f, ed * 0.22f * (i / 2.5f - 1), k.Steel);
        // the reactor columns
        float cx = 0.35f, top = deck + 2.35f;
        var zs = new[] { -0.55f, 0.45f };
        foreach (float z in zs)
        {
            p.Tank(0.25f, 2.35f, cx, deck, z, ViewStyle.HullWhite, p.Accent);
            p.Pipe(0.045f, WorksCopper, new Vector3(ex + 0.48f, deck + 0.35f + (z > 0 ? 0.25f : 0), z * 0.7f), new Vector3(cx - 0.35f, deck + 0.35f + (z > 0 ? 0.25f : 0), z * 0.7f), new Vector3(cx - 0.2f, deck + 0.35f + (z > 0 ? 0.25f : 0), z));
        }
        p.Pipe(0.055f, k.Steel, new Vector3(cx, top + 0.14f, zs[0]), new Vector3(cx, top + 0.36f, zs[0]), new Vector3(cx, top + 0.36f, zs[1]), new Vector3(cx, top + 0.14f, zs[1]));
        // their frame, a landing two thirds up and the ladder
        foreach (float x in Sides) foreach (float z in new[] { zs[0] - 0.36f, zs[1] + 0.36f }) p.Box(0.07f, 2.1f, 0.07f, cx + x * 0.36f, deck + 1.05f, z, f);
        foreach (float y in new[] { 0.95f, 2.07f })
        {
            foreach (float x in Sides) p.Box(0.06f, 0.06f, 1.72f, cx + x * 0.36f, deck + y, -0.05f, f);
            foreach (float z in new[] { zs[0] - 0.36f, zs[1] + 0.36f }) p.Box(0.72f, 0.06f, 0.06f, cx, deck + y, z, f);
        }
        p.Beam(new Vector3(cx + 0.36f, deck + 0.05f, zs[0] - 0.36f), new Vector3(cx + 0.36f, deck + 0.95f, zs[1] + 0.36f), 0.04f, f);
        p.Beam(new Vector3(cx + 0.36f, deck + 0.95f, zs[1] + 0.36f), new Vector3(cx + 0.36f, deck + 2.07f, zs[0] - 0.36f), 0.04f, f);
        // the pellet hopper, a bag on its stand below, full bags by it
        float hx = w / 2 - 0.55f, hz = 0.55f;
        p.Funnel(0.42f, 0.62f, 0.75f, hx, deck, hz, ViewStyle.HullWhite, IndFilm);
        p.Pipe(0.06f, k.Steel, new Vector3(cx + 0.22f, deck + 1.75f, zs[1]), new Vector3(hx, deck + 1.75f, hz), new Vector3(hx, deck + 1.44f, hz));
        p.Box(0.34f, 0.42f, 0.30f, hx, deck + 0.23f, hz, IndFilm.Darkened(0.12f));
        for (int i = 0; i < 3; i++) p.Box(0.46f, 0.13f, 0.30f, hx, deck + 0.07f + i * 0.13f, -0.15f, IndFilm.Darkened(0.05f + 0.08f * (i % 2)), new Vector3(0, i * 9 - 8, 0));
        // the oxygen tank along the back
        p.Cyl(0.19f, 0.8f, hx - 0.1f, deck + 0.30f, -d / 2 + 0.45f, ViewStyle.HullWhite, new Vector3(0, 0, 90), seg: 16);
        foreach (float s in Sides) { p.Ball(0.187f, hx - 0.1f + s * 0.4f, deck + 0.30f, -d / 2 + 0.45f, ViewStyle.HullWhite); p.Box(0.07f, 0.16f, 0.38f, hx - 0.1f + s * 0.25f, deck + 0.08f, -d / 2 + 0.45f, f); }
        p.Cyl(0.195f, 0.10f, hx - 0.1f, deck + 0.30f, -d / 2 + 0.45f, ViewStyle.AirLook.OxygenBand, new Vector3(0, 0, 90), seg: 16);
    }

    /// <summary>The brick press: a hopper of soil over the mixer, a four-post press with its ram, the roller table out and bricks on a pallet.</summary>
    private static void Press(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        float deck = p.Bed(w, d), mx = -w / 2 + 0.95f, mz = -0.25f, bodyH = 1.0f;
        p.Case(1.45f, bodyH, d * 0.58f, mx, deck, mz, ViewStyle.HullWhite);
        p.Box(1.41f, 0.11f, d * 0.58f - 0.04f, mx, deck + 0.80f, mz, p.Accent);
        p.Louvres(0.6f, 4, mx - 0.2f, deck + 0.3f, mz + d * 0.29f);
        p.Funnel(0.62f, Mathf.Max(0.5f, h - bodyH - deck - 0.35f), 0.12f, mx - 0.05f, deck + bodyH, mz, k.Steel, WorksSoil);
        // the press: four posts, a heavy head, the ram, the die table
        float px = mx + 1.45f, head = Mathf.Max(2.0f, h - 0.35f);
        foreach (float a in Sides) foreach (float b in Sides) p.Cyl(0.055f, head - deck, px + a * 0.32f, (head + deck) / 2, mz + b * 0.42f, k.Steel, seg: 10);
        p.Box(0.86f, 0.30f, 1.06f, px, head, mz, ViewStyle.Shop.Crane);
        p.Cyl(0.20f, 0.34f, px, head + 0.30f, mz, f, seg: 16);
        p.Cyl(0.11f, 0.7f, px, head - 0.45f, mz, k.Steel.Lightened(0.2f), seg: 14);
        p.Box(0.52f, 0.16f, 0.72f, px, head - 0.82f, mz, f);
        p.Box(0.86f, 0.46f, 1.06f, px, deck + 0.23f, mz, k.Cabinet.Darkened(0.3f));
        p.Box(0.6f, 0.05f, 0.8f, px, deck + 0.48f, mz, k.Steel);
        for (int i = 0; i < 2; i++) p.Box(0.24f, 0.10f, 0.6f, px - 0.14f + i * 0.28f, deck + 0.55f, mz, k.Brick);
        p.Pipe(0.035f, k.Dark, new Vector3(mx + 0.6f, deck + bodyH, mz - 0.5f), new Vector3(mx + 0.6f, head + 0.3f, mz - 0.5f), new Vector3(px - 0.15f, head + 0.3f, mz));
        // the rollers out to the south and the bricks on their way
        float rz = d / 2 - 0.55f;
        foreach (float a in Sides) p.Box(0.05f, 0.09f, 0.95f, px + a * 0.31f, deck + 0.44f, rz, f);
        for (int i = 0; i < 6; i++) p.Cyl(0.035f, 0.6f, px, deck + 0.45f, rz - 0.4f + i * 0.16f, k.Steel, new Vector3(0, 0, 90), seg: 8);
        p.Box(0.24f, 0.10f, 0.42f, px - 0.12f, deck + 0.54f, rz, k.Brick.Lightened(0.06f));
        // a pallet of finished ones
        float qx = w / 2 - 0.55f, qz = -0.35f;
        for (int i = 0; i < 3; i++) p.Box(0.78f, 0.05f, 0.12f, qx, deck + 0.03f, qz - 0.4f + i * 0.4f, f);
        for (int y = 0; y < 5; y++)
            for (int i = 0; i < 6; i++)
                if (y < 4 || i < 3) p.Box(0.24f, 0.115f, 0.44f, qx - 0.26f + (i % 3) * 0.26f, deck + 0.115f + y * 0.125f, qz - 0.24f + (i / 3) * 0.48f, k.Brick.Lightened(0.03f * ((i * 7 + y * 5) % 4)));
    }

    /// <summary>The water recycler: a white case in its frame with a service door and gauges, the still and its coil on the roof, pipes down to a brine
    /// drum and a clean tank strapped to its side.</summary>
    private static void WaterRecyclerBox(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        float deck = p.Bed(w, d), bh = 1.3f, cw = w - 0.75f, cd = d - 0.45f, cx = -w / 2 + 0.15f + cw / 2, cz = 0;
        p.Case(cw, bh, cd, cx, deck, cz, ViewStyle.HullWhite);
        float south = cd / 2, top = deck + bh;
        // the front: a door panel, its handle, the category's stripe, a lit gauge, two dials
        p.Box(cw * 0.52f, bh * 0.74f, 0.025f, cx - cw * 0.18f, deck + bh * 0.5f, south, ViewStyle.HullWhite.Darkened(0.12f));
        p.Louvres(cw * 0.38f, 4, cx - cw * 0.18f, deck + 0.28f, south + 0.02f);
        p.Box(0.04f, 0.16f, 0.05f, cx + cw * 0.03f, deck + 0.78f, south + 0.03f, k.Dark);
        p.Box(cw - 0.16f, 0.09f, 0.02f, cx, deck + bh - 0.14f, south + 0.012f, p.Accent);
        p.Box(cw * 0.26f, 0.44f, 0.03f, cx + cw * 0.29f, deck + 0.78f, south, f);
        p.LampBox(cw * 0.18f, 0.10f, 0.02f, cx + cw * 0.29f, deck + 0.90f, south + 0.02f, WaterGauge);
        foreach (float s in Sides) p.Cyl(0.05f, 0.03f, cx + cw * 0.29f + s * 0.07f, deck + 0.69f, south + 0.02f, ViewStyle.HullWhite, new Vector3(90, 0, 0), seg: 14);
        // the roof: the still lying in its cradle, copper bands round it, a small fan
        p.Cyl(0.26f, 0.85f, cx, top + 0.34f, -0.2f, k.Steel, new Vector3(0, 0, 90), seg: 20);
        foreach (float s in Sides) { p.Cyl(0.27f, 0.05f, cx + s * 0.42f, top + 0.34f, -0.2f, f, new Vector3(0, 0, 90), seg: 20); p.Box(0.07f, 0.16f, 0.5f, cx + s * 0.28f, top + 0.07f, -0.2f, f); }
        for (int i = 0; i < 5; i++) p.Cyl(0.275f, 0.035f, cx - 0.22f + i * 0.11f, top + 0.34f, -0.2f, WorksCopper, new Vector3(0, 0, 90), seg: 20);
        p.Cyl(0.22f, 0.07f, cx - 0.2f, top + 0.035f, 0.42f, f, seg: 18);
        p.Cyl(0.18f, 0.02f, cx - 0.2f, top + 0.075f, 0.42f, WorksBlack, seg: 18);
        for (int i = 0; i < 3; i++) p.Box(0.36f, 0.015f, 0.03f, cx - 0.2f, top + 0.09f, 0.42f, k.Steel, new Vector3(0, i * 60, 0));
        // the clean tank and the brine drum on the east, piped up to the still
        float ex = w / 2 - 0.34f;
        p.Tank(0.24f, 1.15f, ex, deck, -0.42f, ViewStyle.HullWhite, WaterBlue);
        p.Cyl(0.22f, 0.58f, ex, deck + 0.29f, 0.45f, new Color(0.86f, 0.80f, 0.62f), seg: 18);
        foreach (float y in new[] { 0.03f, 0.29f, 0.56f }) p.Cyl(0.228f, 0.035f, ex, deck + y, 0.45f, f, seg: 18);
        p.Pipe(0.04f, WaterBlue, new Vector3(cx + 0.42f, top + 0.34f, -0.2f), new Vector3(ex, top + 0.34f, -0.2f), new Vector3(ex, top + 0.34f, -0.42f), new Vector3(ex, deck + 1.28f, -0.42f));
        p.Pipe(0.035f, k.Steel, new Vector3(cx + cw / 2 - 0.02f, deck + 0.9f, 0.45f), new Vector3(ex, deck + 0.9f, 0.45f), new Vector3(ex, deck + 0.58f, 0.45f));
    }

    /// <summary>The ice drill (3 x 3 m): a braced lattice mast with the drive head riding it, the auger down into its collar, the hose on its reel, a
    /// heated chute into the ice bin and dry tailings off the back.</summary>
    private static void IceDrill(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        float deck = p.Bed(w, d), wx = w * 0.17f, wz = -d * 0.12f, top = 3.8f, mx = wx + 0.38f;
        const float half = 0.15f;
        foreach (float a in Sides) foreach (float b in Sides) p.Box(0.055f, top - deck, 0.055f, mx + a * half, (top + deck) / 2, wz + b * half, f);
        const int lace = 8;
        for (int i = 0; i < lace; i++)
        {
            float y0 = deck + (top - deck) * i / lace, y1 = deck + (top - deck) * (i + 1) / lace, s = i % 2 == 0 ? 1 : -1;
            foreach (float b in Sides)
            {
                p.Beam(new Vector3(mx - s * half, y0, wz + b * half), new Vector3(mx + s * half, y1, wz + b * half), 0.028f, f);
                p.Beam(new Vector3(mx + b * half, y0, wz - s * half), new Vector3(mx + b * half, y1, wz + s * half), 0.028f, f);
            }
        }
        foreach (float b in Sides) p.Beam(new Vector3(mx, top - 1.2f, wz + b * half), new Vector3(mx + 0.1f, deck, wz + b * 1.0f), 0.06f, f);   // the back stays
        p.Box(0.85f, 0.12f, 0.42f, mx - 0.18f, top, wz, ViewStyle.Shop.Crane);
        p.Cyl(0.13f, 0.08f, wx, top - 0.02f, wz, f, new Vector3(90, 0, 0), seg: 14);
        // the drive head on its carriage, the string and its flights
        p.Case(0.40f, 0.52f, 0.40f, wx, top - 1.15f, wz, ViewStyle.HullWhite, 0.05f);
        p.Box(0.36f, 0.09f, 0.36f, wx, top - 0.72f, wz, p.Accent);
        p.Cyl(0.10f, 0.26f, wx, top - 0.50f, wz, k.Steel, seg: 12);
        p.Cyl(0.055f, top - 1.2f, wx, deck + (top - 1.2f) / 2, wz, k.Steel, seg: 10);
        for (int i = 0; i < 12; i++) p.Box(0.30f, 0.02f, 0.10f, wx, deck + 0.35f + i * 0.13f, wz, k.Steel.Darkened(0.15f), new Vector3(0, i * 40, 14));
        p.Cyl(0.30f, 0.16f, wx, deck + 0.08f, wz, f, seg: 20);
        p.Cyl(0.24f, 0.24f, wx, deck + 0.14f, wz, k.Steel, seg: 20);
        // the hose reel in its stand
        float rx = -w * 0.25f, ry = deck + 0.80f, rz = d * 0.10f;
        foreach (float s in Sides)
        {
            p.Cyl(0.70f, 0.04f, rx, ry, rz + s * 0.34f, WaterReel, new Vector3(90, 0, 0), seg: 28);
            p.Cyl(0.16f, 0.06f, rx, ry, rz + s * 0.36f, f, new Vector3(90, 0, 0), seg: 14);
            for (int i = 0; i < 3; i++) p.Box(1.30f, 0.07f, 0.02f, rx, ry, rz + s * 0.37f, f, new Vector3(0, 0, i * 60));
            foreach (float a in Sides) p.Beam(new Vector3(rx + a * 0.42f, deck, rz + s * 0.45f), new Vector3(rx, ry, rz + s * 0.45f), 0.07f, f);
        }
        for (int i = 0; i < 8; i++) p.Cyl(0.52f + 0.02f * (i % 2), 0.078f, rx, ry, rz - 0.29f + i * 0.083f, WaterTubing, new Vector3(90, 0, 0), seg: 24);
        p.Beam(new Vector3(rx + 0.1f, ry + 0.53f, rz), new Vector3(wx - 0.05f, top - 0.38f, wz), 0.05f, WaterTubing);
        // the heated chute into the bin
        float bx = w / 2 - 0.52f, bz = d / 2 - 0.45f;
        Vector3 hi = new(wx, deck + 0.85f, wz + 0.25f), lo = new(bx, deck + 0.70f, bz - 0.15f);
        p.Beam(hi, lo, 0.20f, k.Steel);
        p.Beam(hi + new Vector3(0, 0.10f, 0), lo + new Vector3(0, 0.10f, 0), 0.12f, WorksBlack);
        p.LampBox(0.10f, 0.03f, 0.35f, (hi.X + lo.X) / 2, (hi.Y + lo.Y) / 2 + 0.17f, (hi.Z + lo.Z) / 2, WaterHeat, new Vector3(0, Mathf.RadToDeg(Mathf.Atan2(lo.X - hi.X, lo.Z - hi.Z)), 0));
        p.Bin(0.85f, 0.52f, 0.72f, bx, deck, bz, ViewStyle.HullWhite, WaterIce);
        p.Box(0.86f, 0.09f, 0.73f, bx, deck + 0.36f, bz, p.Accent);
        // the power pack, and the tailings off the back corner
        p.Case(0.8f, 0.62f, 0.5f, -w * 0.25f, deck, -d / 2 + 0.5f, ViewStyle.HullWhite, 0.05f);
        p.Louvres(0.45f, 4, -w * 0.25f, deck + 0.18f, -d / 2 + 0.76f);
        p.Heap(0.72f, 0.42f, w * 0.5f - 0.35f, 0, -d / 2 + 0.05f, WorksSoil);
        p.Lamp(0.07f, mx, top + 0.12f, wz, WaterHeat);
    }

    /// <summary>The ice melter (3 x 2 m): a funnel of ice over the ribbed melt tank, its heater glowing at the foot, filters in a rack, the pump and
    /// the pipe out.</summary>
    private static void IceMelter(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        float deck = p.Bed(w, d), tx = -w / 2 + 0.95f;
        p.Cyl(0.74f, 0.16f, tx, deck + 0.08f, 0, f, seg: 24);
        p.Cyl(0.68f, 0.92f, tx, deck + 0.60f, 0, ViewStyle.HullWhite, seg: 24);
        for (int i = 0; i < 10; i++) { float a = Mathf.Tau * i / 10; p.Box(0.06f, 0.92f, 0.07f, tx + Mathf.Cos(a) * 0.69f, deck + 0.60f, Mathf.Sin(a) * 0.69f, f, new Vector3(0, 90 - Mathf.RadToDeg(a), 0)); }
        p.Cyl(0.70f, 0.12f, tx, deck + 0.82f, 0, p.Accent, seg: 24);
        p.Cyl(0.74f, 0.10f, tx, deck + 1.10f, 0, f, seg: 24);
        p.LampBox(0.42f, 0.12f, 0.04f, tx, deck + 0.28f, 0.72f, WaterHeat);
        p.Box(0.52f, 0.22f, 0.05f, tx, deck + 0.28f, 0.70f, f);
        // the funnel and the ice in it
        p.Cyl(0.24f, 0.45f, tx, deck + 1.37f, 0, k.Steel, topR: 0.58f, seg: 20);
        p.Cyl(0.61f, 0.07f, tx, deck + 1.60f, 0, f, seg: 20);
        p.Cyl(0.54f, 0.03f, tx, deck + 1.62f, 0, WaterIce, seg: 20);
        for (int i = 0; i < 7; i++) { float a = i * 2.4f, r = i == 0 ? 0 : 0.30f; p.Box(0.30f, 0.20f, 0.26f, tx + Mathf.Cos(a) * r, deck + (i == 0 ? 1.74f : 1.67f), Mathf.Sin(a) * r, WaterIce with { A = HullLook.Matte }, new Vector3((i * 37) % 30 - 15, i * 53, (i * 21) % 30 - 15)); }
        p.Cyl(0.05f, 0.75f, tx + 0.5f, deck + 1.45f, -0.42f, k.Steel, seg: 10);
        p.Cyl(0.08f, 0.05f, tx + 0.5f, deck + 1.84f, -0.42f, f, seg: 10);
        p.Vent(tx + 0.5f, deck + 1.95f, -0.42f, 0.08f);
        // the filters in their rack
        foreach (float x in new[] { 0.22f, 1.02f }) p.Box(0.06f, 1.25f, 0.42f, x, deck + 0.62f, -0.35f, f);
        foreach (float y in new[] { 0.10f, 1.22f }) p.Box(0.86f, 0.06f, 0.42f, 0.62f, deck + y, -0.35f, f);
        foreach (float x in new[] { 0.42f, 0.82f }) p.Tank(0.155f, 0.95f, x, deck + 0.12f, -0.35f, ViewStyle.HullWhite, WaterBlue);
        p.Pipe(0.05f, WaterBlue, new Vector3(tx + 0.66f, deck + 0.35f, 0.15f), new Vector3(0.42f, deck + 0.35f, 0.15f), new Vector3(0.42f, deck + 0.35f, -0.2f));
        // the pump, its panel and the way out
        p.Case(0.52f, 0.62f, 0.44f, w / 2 - 0.42f, deck, 0.45f, ViewStyle.HullWhite, 0.05f);
        p.LampBox(0.16f, 0.08f, 0.02f, w / 2 - 0.42f, deck + 0.46f, 0.68f, WaterGauge);
        p.Louvres(0.3f, 3, w / 2 - 0.42f, deck + 0.16f, 0.675f);
        p.Pipe(0.05f, WaterBlue, new Vector3(0.82f, deck + 0.35f, -0.2f), new Vector3(0.82f, deck + 0.35f, 0.45f), new Vector3(w / 2 - 0.66f, deck + 0.35f, 0.45f));
    }

    /// <summary>The water tank farm (3 x 2 m): a clean and a dirty tank strapped into a cradle, soil banked against their feet for warmth, the pump and
    /// a lit level gauge.</summary>
    private static void WaterTankFarm(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        // the bank: heaps run together round the feet
        foreach (var (x, z, r, y) in new[] { (-0.95f, 0.45f, 0.62f, 0.46f), (-0.35f, 0.52f, 0.52f, 0.40f), (0.35f, 0.42f, 0.55f, 0.38f), (-1.0f, -0.4f, 0.60f, 0.46f), (-0.2f, -0.5f, 0.56f, 0.44f), (0.7f, -0.5f, 0.56f, 0.42f) })
            p.Heap(r, y, x, 0, z, WorksSoil);
        void Vessel(float x, float z, float r, float high, Color stripe)
        {
            p.Tank(r, high, x, 0.12f, z, ViewStyle.HullWhite, stripe);
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.Tau * (i + 0.5f) / 4;
                p.Box(0.08f, high + 0.12f, 0.08f, x + Mathf.Cos(a) * (r + 0.05f), (high + 0.12f) / 2, z + Mathf.Sin(a) * (r + 0.05f), f, new Vector3(0, 45, 0));
            }
            p.Cyl(r * 0.45f, 0.05f, x, 0.12f + high + r * 0.52f, z, f, seg: 16);
        }
        Vessel(-0.62f, 0, 0.60f, 1.45f, WaterBlue);
        Vessel(0.62f, -0.12f, 0.42f, 1.15f, k.DirtyWater);
        p.Box(0.12f, 0.86f, 0.05f, -0.62f, 0.95f, 0.62f, f);   // the level gauge
        p.LampBox(0.05f, 0.74f, 0.02f, -0.62f, 0.95f, 0.65f, WaterGauge);
        p.Pipe(0.05f, WaterBlue, new Vector3(-0.62f, 1.92f, 0), new Vector3(-0.62f, 2.05f, 0), new Vector3(0.05f, 2.05f, 0), new Vector3(0.05f, 0.5f, 0.42f), new Vector3(0.9f, 0.5f, 0.55f));
        p.Case(0.62f, 0.62f, 0.44f, w / 2 - 0.42f, 0.10f, d / 2 - 0.36f, ViewStyle.HullWhite, 0.05f);   // the pump box
        p.Box(0.58f, 0.09f, 0.40f, w / 2 - 0.42f, 0.60f, d / 2 - 0.36f, p.Accent);
        p.Louvres(0.34f, 3, w / 2 - 0.42f, 0.26f, d / 2 - 0.135f);
        p.Box(0.8f, 0.10f, 0.56f, w / 2 - 0.42f, 0.05f, d / 2 - 0.34f, f);
    }

    /// <summary>The soil oven (4 x 3 m): a funnel the hauler tips into, the long kiln turning on its rollers in heat-stained bands, ice caught in a bin
    /// and a belt that carries the dry rock out to its heap.</summary>
    private static void SoilOven(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        float deck = p.Bed(w, d), hx = -w / 2 + 0.75f, ky = deck + 0.85f;
        p.Funnel(0.62f, 0.62f, 1.0f, hx, deck, 0, k.Steel, WorksSoil);
        p.Box(0.34f, 0.42f, 0.42f, hx, deck + 0.85f, 0, f);
        // the kiln
        float k0 = hx + 0.25f, k1 = w / 2 - 0.95f, len = k1 - k0, kx = (k0 + k1) / 2;
        p.Cyl(0.42f, len, kx, ky, 0, ViewStyle.HullWhite, new Vector3(0, 0, 90), seg: 24);
        foreach (float t in new[] { 0.10f, 0.90f }) p.Cyl(0.48f, 0.12f, k0 + len * t, ky, 0, f, new Vector3(0, 0, 90), seg: 24);
        p.Cyl(0.455f, 0.34f, kx, ky, 0, WorksCopper.Darkened(0.35f), new Vector3(0, 0, 90), seg: 24);
        foreach (float s in Sides) p.Cyl(0.465f, 0.05f, kx + s * 0.20f, ky, 0, f, new Vector3(0, 0, 90), seg: 24);
        p.Cyl(0.44f, 0.12f, kx + 0.42f, ky, 0, p.Accent, new Vector3(0, 0, 90), seg: 24);
        p.LampBox(0.26f, 0.03f, 0.22f, kx, ky + 0.455f, 0, WaterHeat);
        p.LampBox(0.26f, 0.14f, 0.03f, kx, ky - 0.02f, 0.455f, WaterHeat);
        foreach (float t in new[] { 0.10f, 0.90f })
        {
            p.Box(0.22f, 0.16f, 0.95f, k0 + len * t, deck + 0.08f, 0, f);
            foreach (float s in Sides) { p.Cyl(0.11f, 0.16f, k0 + len * t, ky - 0.42f, s * 0.32f, k.Steel, new Vector3(0, 0, 90), seg: 14); p.Beam(new Vector3(k0 + len * t, deck + 0.1f, s * 0.42f), new Vector3(k0 + len * t, ky - 0.42f, s * 0.32f), 0.10f, f); }
        }
        // the hood at its hot end, the steam over to a condenser and the ice bin below it
        p.Case(0.36f, 1.15f, 0.92f, k1 + 0.10f, deck + 0.25f, 0, ViewStyle.HullWhite, 0.06f);
        float cx = 0.45f, cz = -d / 2 + 0.42f;
        p.Pipe(0.09f, k.Steel, new Vector3(k1 + 0.1f, deck + 1.38f, 0), new Vector3(k1 + 0.1f, deck + 1.72f, 0), new Vector3(cx, deck + 1.72f, cz), new Vector3(cx, deck + 1.35f, cz));
        p.Cyl(0.27f, 0.62f, cx, deck + 1.05f, cz, ViewStyle.HullWhite, seg: 18);
        foreach (float y in new[] { 0.76f, 1.05f, 1.34f }) p.Cyl(0.285f, 0.05f, cx, deck + y, cz, f, seg: 18);
        foreach (float s in Sides) p.Box(0.06f, 1.0f, 0.06f, cx + s * 0.36f, deck + 0.5f, cz - 0.2f, f);
        p.Bin(0.80f, 0.42f, 0.56f, cx, deck, cz, k.Steel, WaterIce);
        p.Vent(k1 + 0.1f, deck + 1.9f, 0, 0.09f);
        // the belt out, climbing, and the heap under its end
        Vector3 a0 = new(k1 + 0.15f, deck + 0.18f, 0.5f), a1 = new(w / 2 - 0.35f, deck + 1.0f, d / 2 - 0.55f);
        foreach (float s in Sides) p.Beam(a0 + new Vector3(0, 0, s * 0.02f) + new Vector3(s * 0.14f, 0, 0), a1 + new Vector3(s * 0.14f, 0, 0), 0.06f, f);
        p.Beam(a0 + new Vector3(0, 0.03f, 0), a1 + new Vector3(0, 0.03f, 0), 0.22f, WorksBlack);
        p.Beam(new Vector3(a1.X, deck, a1.Z - 0.35f), a1 - new Vector3(0, 0.12f, 0.12f), 0.06f, f);
        p.Heap(0.55f, 0.62f, w / 2 - 0.45f, 0.02f, d / 2 - 0.22f, WorksSoil);
    }

    /// <summary>The slag bay: three walls of the press's own bricks between steel posts, the poured slag heaped against the back, a cooled ladle
    /// skull and loose lumps at the open side.</summary>
    private static void SlagHeap(KitParts p, float w, float d, float h)
    {
        var f = ViewStyle.HullFrame;
        const float t = 0.26f, course = 0.17f;
        const int courses = 4;
        void Wall(float len, float x, float z, bool alongX)
        {
            int n = (int)Mathf.Round(len / 0.55f);
            float brick = len / n;
            for (int y = 0; y < courses; y++)
                for (int i = 0; i < n; i++)
                {
                    float a = (i + 0.5f) * brick - len / 2 + (y % 2 == 0 ? 0 : brick * 0.18f) * (i == n - 1 ? 0 : 1), lay = 0.012f * ((i * 7 + y * 3) % 3 - 1);
                    var c = IndBrick.Darkened(0.05f * ((i * 5 + y * 3) % 4));
                    if (alongX) p.Box(brick - 0.03f, course - 0.02f, t, x + a, course * (y + 0.5f), z + lay, c); else p.Box(t, course - 0.02f, brick - 0.03f, x + lay, course * (y + 0.5f), z + a, c);
                }
        }
        float back = -d / 2 + t / 2, high = courses * course;
        Wall(w - 0.3f, 0, back, true);
        foreach (float s in Sides)
        {
            Wall(d - t - 0.3f, s * (w / 2 - t / 2), t / 2, false);
            foreach (float z in new[] { back, d / 2 - 0.15f }) p.Box(0.16f, high + 0.22f, 0.34f, s * (w / 2 - 0.12f), (high + 0.22f) / 2, z, f);
        }
        p.Box(w - 0.2f, 0.05f, t + 0.06f, 0, high + 0.02f, back, f);
        p.Box(0.9f, 0.24f, 0.03f, 0, high * 0.62f, back + t / 2 + 0.03f, p.Accent);
        float r = Mathf.Min(w, d) / 2 - 0.55f;
        p.Heap(r, r * 0.62f, 0, 0, -0.25f, WorksSlag);
        p.Heap(r * 0.5f, r * 0.30f, -w * 0.24f, 0, d * 0.20f, WorksSlag.Lightened(0.05f));
        p.Heap(r * 0.36f, r * 0.24f, w * 0.27f, 0, d * 0.12f, WorksSlag.Darkened(0.15f));
        for (int i = 0; i < 9; i++)   // lumps that broke off cold
        {
            float a = i * 2.4f, far = r * (0.75f + 0.05f * (i % 4)), size = 0.12f + 0.05f * (i % 3);
            p.Box(size * 1.5f, size, size * 1.2f, Mathf.Cos(a) * far, size * 0.4f + (Mathf.Sin(a) < 0 ? 0.14f : 0), Mathf.Max(-d / 2 + 0.6f, Mathf.Sin(a) * far + 0.2f), WorksSlag.Lightened(0.03f * (i % 3)), new Vector3(20 * i, 47 * i, 13 * i));
        }
        p.Cyl(0.34f, 0.30f, w * 0.20f, 0.16f, d / 2 - 0.62f, WorksSlag.Lightened(0.10f), new Vector3(12, 0, 8), topR: 0.24f, seg: 14);   // the skull out of a ladle
    }

    /// <summary>The storage yard: two racks of cases and spares, bricks on pallets, plate and bar on trestles, drums, all on rolled ground with a
    /// curb and a lamp.</summary>
    private static void StorageYard(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        var s = ViewStyle.Shop;
        foreach (float z in Sides) p.Box(w - 0.1f, 0.10f, 0.12f, 0, 0.05f, z * (d / 2 - 0.1f), f);
        foreach (float x in Sides) p.Box(0.12f, 0.10f, d - 0.1f, x * (w / 2 - 0.1f), 0.05f, 0, f);
        float rackW = w - 2.3f, rx = -w / 2 + 0.3f + rackW / 2;
        int bays = Math.Max(2, (int)Mathf.Round(rackW / 1.5f));
        float bay = rackW / bays;
        void Rack(float z, int seed)
        {
            for (int i = 0; i <= bays; i++)
            {
                float x = rx - rackW / 2 + i * bay;
                foreach (float dz in Sides) { p.Box(0.07f, 1.75f, 0.07f, x, 0.875f, z + dz * 0.4f, f); p.Box(0.18f, 0.03f, 0.18f, x, 0.015f, z + dz * 0.4f, f); }
                p.Beam(new Vector3(x, 0.35f, z - 0.4f), new Vector3(x, 1.55f, z + 0.4f), 0.035f, f);
            }
            foreach (float y in new[] { 0.32f, 1.06f })
                foreach (float dz in Sides) p.Box(rackW, 0.09f, 0.05f, rx, y, z + dz * 0.42f, s.Crane);
            for (int i = 0; i < bays; i++)
                for (int up = 0; up < 2; up++)
                {
                    float x = rx - rackW / 2 + (i + 0.5f) * bay, y = up == 0 ? 0.37f : 1.11f;
                    p.Box(bay - 0.1f, 0.03f, 0.84f, x, y - 0.01f, z, ViewStyle.AirLook.Skid.Darkened(0.2f));
                    switch ((i * 2 + up + seed) % 5)
                    {
                        case 0: p.Case(bay * 0.72f, 0.5f, 0.66f, x, y, z, k.Pale, 0.05f); break;
                        case 1: for (int j = 0; j < 2; j++) p.Case(bay * 0.36f, 0.4f, 0.6f, x + (j - 0.5f) * bay * 0.42f, y, z, j == 0 ? k.Cabinet : p.Accent.Lerp(k.Pale, 0.45f), 0.04f); break;
                        case 2: for (int j = 0; j < 5; j++) p.Cyl(0.075f, bay * 0.86f, x, y + 0.075f + (j / 3) * 0.13f, z - 0.17f + (j % 3) * 0.16f + (j / 3) * 0.08f, k.Steel, new Vector3(0, 0, 90), seg: 8); break;   // pipes
                        case 3: for (int j = 0; j < 2; j++) p.Cyl(0.24f, 0.5f, x + (j - 0.5f) * bay * 0.42f, y + 0.25f, z, j == 0 ? k.Pale : WorksCopper, seg: 14); break;
                        default: p.Cyl(0.32f, 0.42f, x, y + 0.32f, z, WorksCopper.Darkened(0.2f), new Vector3(90, 0, 0), seg: 16); foreach (float e in Sides) p.Cyl(0.37f, 0.04f, x, y + 0.36f, z + e * 0.23f, f, new Vector3(90, 0, 0), seg: 16); break;   // a cable drum
                    }
                }
        }
        Rack(-d / 2 + 0.72f, 0); Rack(0.15f, 3);
        float side = w / 2 - 0.95f;
        for (int stack = 0; stack < 2; stack++)   // bricks on pallets, one stack begun
        {
            float z = -d / 2 + 0.85f + stack * 1.35f;
            int high = stack == 0 ? 5 : 3;
            foreach (float a in new[] { -0.42f, 0, 0.42f }) p.Box(0.10f, 0.09f, 1.0f, side + a, 0.05f, z, f);
            for (int y = 0; y < high; y++)
                for (int i = 0; i < 6; i++)
                {
                    if (y == high - 1 && i > 3 - stack) continue;
                    bool turned = y % 2 == 1;
                    float a = (i % 3 - 1) * 0.34f, b = (i / 3 - 0.5f) * 0.5f;
                    p.Box(turned ? 0.48f : 0.32f, 0.13f, turned ? 0.32f : 0.48f, side + (turned ? b : a), 0.165f + y * 0.14f, z + (turned ? a : b), IndBrick.Darkened(0.05f * ((i + y * 2) % 4)));
                }
        }
        for (int i = 0; i < 5; i++) p.Cyl(0.25f, 0.72f, side - 0.32f + (i % 2) * 0.58f, 0.36f, d / 2 - 1.75f + (i / 2) * 0.58f, i is 1 or 4 ? p.Accent.Darkened(0.15f) : k.Pale.Darkened(0.05f * i), seg: 16);   // drums
        foreach (float x in new[] { rx - rackW * 0.36f, rx, rx + rackW * 0.36f }) p.Box(0.12f, 0.24f, 0.9f, x, 0.12f, d / 2 - 0.75f, f);   // trestles with plate and beams
        for (int i = 0; i < 4; i++) p.Box(rackW * (0.96f - 0.07f * i), 0.05f, 0.46f, rx + 0.04f * i, 0.27f + i * 0.055f, d / 2 - 0.95f, s.MarsSteel.Lightened(0.04f * i));
        for (int i = 0; i < 2; i++) foreach (float up in new[] { 0f, 0.14f }) p.Box(rackW * 0.92f, up == 0 ? 0.03f : 0.03f, 0.14f, rx, 0.26f + up, d / 2 - 0.55f + i * 0.17f, s.MarsSteel);
        for (int i = 0; i < 2; i++) p.Box(rackW * 0.92f, 0.13f, 0.03f, rx, 0.33f, d / 2 - 0.55f + i * 0.17f, s.MarsSteel);
        p.Cyl(0.035f, 2.6f, -w / 2 + 0.2f, 1.3f, d / 2 - 0.2f, f, seg: 8);
        p.Box(0.34f, 0.08f, 0.16f, -w / 2 + 0.32f, 2.6f, d / 2 - 0.2f, f);
        p.LampBox(0.28f, 0.03f, 0.12f, -w / 2 + 0.33f, 2.55f, d / 2 - 0.2f, ViewStyle.LampPool);
    }

    /// <summary>The dig site: a digging robot with a bucket drum on an arm at each end, in the shallow pit it has skimmed, its solar mat on a frame
    /// with the battery case, a mast, and two bins of dug soil where the hauler loads.</summary>
    private static void DigSite(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        // the pit: a dark scrape in cuts, the last ones deepest, a low bank thrown up round it
        float px = w * 0.20f, pz = -d * 0.18f, pr = w * 0.25f;
        p.Cyl(pr, 0.03f, px, 0.012f, pz, WaterSpoil.Darkened(0.25f), seg: 26);
        for (int i = 0; i < 5; i++) p.Box(0.34f, 0.012f, pr * 1.5f - 0.10f * Math.Abs(i - 2) * 3, px + (i - 2) * 0.44f, 0.034f, pz, WaterSpoil.Darkened(i % 2 == 0 ? 0.45f : 0.35f));
        for (int i = 0; i < 11; i++)
        {
            float a = 0.4f + i * 0.5f, r = 0.32f + 0.10f * (i % 3);
            p.Heap(r, r * 0.42f, px + Mathf.Cos(a) * (pr + 0.10f), 0, pz + Mathf.Sin(a) * (pr + 0.10f), i % 4 == 1 ? WorksSoil.Lerp(WaterIce, 0.22f) : WorksSoil);
        }
        // the robot
        float rx = px, rz = pz + 0.15f;
        p.Case(0.95f, 0.30f, 0.56f, rx, 0.36f, rz, k.Pale, 0.045f);
        p.Box(0.5f, 0.05f, 0.4f, rx - 0.12f, 0.685f, rz, new Color(0.10f, 0.14f, 0.28f, HullLook.Glass));
        foreach (float sx in Sides)
        {
            foreach (float sz in Sides)
            {
                p.Cyl(0.19f, 0.12f, rx + sx * 0.32f, 0.21f, rz + sz * 0.38f, k.Dark, new Vector3(90, 0, 0), seg: 14);
                p.Cyl(0.09f, 0.13f, rx + sx * 0.32f, 0.21f, rz + sz * 0.38f, k.Steel, new Vector3(90, 0, 0), seg: 10);
                p.Beam(new Vector3(rx + sx * 0.45f, 0.52f, rz + sz * 0.24f), new Vector3(rx + sx * 0.92f, 0.34f, rz + sz * 0.38f), 0.06f, ViewStyle.Shop.Crane);
            }
            p.Cyl(0.27f, 0.66f, rx + sx * 0.92f, 0.32f, rz, k.Steel, new Vector3(90, 0, 0), seg: 16);
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.Tau * i / 6 + 0.3f;
                p.Box(0.10f, 0.05f, 0.60f, rx + sx * 0.92f + Mathf.Cos(a) * 0.28f, 0.32f + Mathf.Sin(a) * 0.28f, rz, f, new Vector3(0, 0, Mathf.RadToDeg(a) + 35));   // the scoops
            }
        }
        p.Cyl(0.025f, 0.34f, rx + 0.32f, 0.82f, rz, f, seg: 8);
        p.Box(0.20f, 0.10f, 0.12f, rx + 0.34f, 1.0f, rz, k.Pale);
        p.Box(0.02f, 0.07f, 0.09f, rx + 0.45f, 1.0f, rz, k.Dark);
        // its solar mat on a leaning frame, the battery case, a cable between
        float mx = -w * 0.10f, mz = d * 0.30f, mw = w * 0.56f, md = d * 0.26f;
        var lean = new Vector3(18, 0, 0);
        p.Box(mw + 0.08f, 0.04f, md + 0.08f, mx, 0.50f, mz, f, lean);
        for (int i = 0; i < 4; i++) for (int j = 0; j < 2; j++)
            p.Mesh(new BoxMesh { Size = new Vector3(mw / 4 - 0.05f, 0.02f, md / 2 - 0.05f) }, new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(18)), new Vector3(mx, 0.50f, mz)) * new Transform3D(Basis.Identity, new Vector3((i - 1.5f) * mw / 4, 0.03f, (j - 0.5f) * md / 2)), new Color(0.09f, 0.13f, 0.29f, HullLook.Glass));
        foreach (float sx in Sides)
        {
            p.Beam(new Vector3(mx + sx * mw * 0.42f, 0, mz - md * 0.40f), new Vector3(mx + sx * mw * 0.42f, 0.62f, mz - md * 0.40f), 0.05f, f);
            p.Beam(new Vector3(mx + sx * mw * 0.42f, 0, mz + md * 0.40f), new Vector3(mx + sx * mw * 0.42f, 0.36f, mz + md * 0.40f), 0.05f, f);
        }
        p.Case(0.72f, 0.52f, 0.5f, w * 0.36f, 0.05f, d * 0.32f, k.Cabinet, 0.05f);
        p.Louvres(0.44f, 4, w * 0.36f, 0.2f, d * 0.32f + 0.26f);
        p.Pipe(0.03f, k.Dark, new Vector3(mx + mw / 2, 0.42f, mz), new Vector3(w * 0.27f, 0.05f, mz), new Vector3(w * 0.36f - 0.37f, 0.2f, d * 0.32f));
        // the mast
        float ax = -w * 0.43f, az = d * 0.08f;
        p.Cyl(0.035f, 2.5f, ax, 1.25f, az, f, seg: 8);
        foreach (float a in new[] { 0.3f, 2.4f, 4.5f }) p.Beam(new Vector3(ax, 1.3f, az), new Vector3(ax + Mathf.Cos(a) * 0.36f, 0, az + Mathf.Sin(a) * 0.36f), 0.03f, f);
        p.Cyl(0.05f, 0.09f, ax + 0.05f, 2.1f, az + 0.06f, k.Pale, new Vector3(60, 0, 0), topR: 0.24f, seg: 16);
        p.Lamp(0.06f, ax, 2.53f, az, WaterHeat);
        // the bins, one full, one with ice showing
        foreach (var (bz, load) in new[] { (-d * 0.32f, WorksSoil), (-d * 0.06f, WorksSoil.Lerp(WaterIce, 0.4f)) }) p.Bin(1.45f, 0.62f, 1.05f, -w * 0.30f, 0.04f, bz, k.Pale.Darkened(0.12f), load);
    }

    /// <summary>The pipeline's pump house: an insulated case on a steel bed, the pump and its motor beside it under a rain of pipework, and the
    /// lagged line going down into the ground.</summary>
    private static void PumpHouse(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        float deck = p.Bed(w - 0.1f, d - 0.1f), cw = Mathf.Min(1.55f, w * 0.52f), cd = Mathf.Min(1.5f, d - 0.7f), cx = -w / 2 + 0.25f + cw / 2, cz = -0.12f, top = deck + 1.35f;
        p.Case(cw, 1.35f, cd, cx, deck, cz, k.Pale);
        p.Box(cw + 0.12f, 0.06f, cd + 0.12f, cx, top + 0.03f, cz, f);
        p.Box(cw - 0.06f, 0.12f, cd + 0.012f, cx, deck + 1.05f, cz, p.Accent);
        p.Box(0.55f, 0.92f, 0.03f, cx - 0.2f, deck + 0.52f, cz + cd / 2 + 0.012f, k.Cabinet);   // the door and its handle
        p.Box(0.04f, 0.16f, 0.04f, cx + 0.02f, deck + 0.52f, cz + cd / 2 + 0.04f, f);
        p.Louvres(0.36f, 5, cx + 0.42f, deck + 0.34f, cz + cd / 2 + 0.012f);
        p.Cyl(0.26f, 0.16f, cx + 0.1f, top + 0.13f, cz, k.Steel, seg: 18);   // the roof fan
        p.Cyl(0.21f, 0.18f, cx + 0.1f, top + 0.13f, cz, k.Dark, seg: 18);
        // pump and motor on a plinth
        float mx = w / 2 - 0.62f;
        p.Box(0.62f, 0.12f, 1.25f, mx, deck + 0.06f, cz, f);
        p.Cyl(0.20f, 0.62f, mx, deck + 0.36f, cz - 0.25f, p.Accent.Darkened(0.1f), new Vector3(90, 0, 0), seg: 16);
        for (int i = 0; i < 5; i++) p.Cyl(0.225f, 0.025f, mx, deck + 0.36f, cz - 0.47f + i * 0.11f, f, new Vector3(90, 0, 0), seg: 16);
        p.Cyl(0.27f, 0.20f, mx, deck + 0.36f, cz + 0.24f, k.Steel, new Vector3(90, 0, 0), seg: 18);
        // the line: out of the case, through the pump, down into the ground with a wheel valve on it
        p.Pipe(0.075f, k.Pale.Darkened(0.1f), new Vector3(cx + cw / 2, deck + 0.95f, cz + 0.24f), new Vector3(mx, deck + 0.95f, cz + 0.24f), new Vector3(mx, deck + 0.6f, cz + 0.24f));
        p.Pipe(0.10f, k.Pale.Darkened(0.1f), new Vector3(mx, deck + 0.36f, cz + 0.33f), new Vector3(mx, deck + 0.36f, d / 2 - 0.14f), new Vector3(mx, 0, d / 2 - 0.14f));
        p.Cyl(0.13f, 0.035f, mx, deck + 1.13f, cz + 0.24f, WaterReel, seg: 14);
        p.Cyl(0.02f, 0.18f, mx, deck + 1.04f, cz + 0.24f, f, seg: 6);
        p.LampBox(0.16f, 0.05f, 0.05f, cx - 0.2f, deck + 1.18f, cz + cd / 2 + 0.05f, ViewStyle.LampPool);
    }
}
