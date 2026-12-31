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
        ["surface_reactor"] = SurfaceReactor,
        ["reactor_radiator"] = RadiatorWall,
        ["radiator_field"] = RadiatorField,
        ["fission_plant"] = FissionPlant,
        ["battery_bank"] = BatteryBank,
        ["battery_hall"] = BatteryHall,       // Models.Outdoor.cs
        ["amine_scrubber"] = AmineScrubber,
        ["stack_skid"] = AtmosphereCabinet,   // Models.Outdoor.cs
        ["gas_tanks"] = GasRack,
        ["water_tank"] = WaterTankFarm,
        ["algae_tanks"] = AlgaeTubes,
        ["lander"] = LanderShip,
        ["drop_capsule"] = DropCapsuleLook,   // Models.Drop.cs
        ["drop_canopy"] = DropCanopyLook,
        ["drop_cloth"] = DropClothLook,
        ["cargo_pad"] = CargoPad,
        ["charging_pad"] = ChargingPad,
        ["water_works"] = WaterWorks,         // Models.Plants.cs
        ["air_plant"] = AirPlant,
        ["oxygen_works"] = OxygenWorks,
        ["gas_works"] = GasWorks,
        ["protein_plant"] = ProteinPlant,
        ["food_works"] = FoodWorks,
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
    /// engines leave over (25 m² of it, the data's radiator), and at the pad's east edge its control cabinet and the cable out.</summary>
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

    /// <summary>The 40 kW reactor, six kilopowers in one: the same drum grown, sunk behind a bank of soil that is open to the yard, two umbrellas on its mast.</summary>
    private static void SurfaceReactor(KitParts p, float w, float d, float h)
    {
        const float inner = 2.95f;
        float outer = Mathf.Min(w, d) / 2 - 0.05f;
        p.Mesh(Lathe([(outer, -0.05f), (outer - 0.42f, 0.72f), (outer - 0.62f, 0.90f), (inner + 0.12f, 0.74f), (inner, 0.0f)], 128f, 412f, 44), Transform3D.Identity, HullLook.Earthy(SoilCap));
        foreach (float yaw in new[] { 128f, 52f }) { Vector3 o = Radial(yaw) * (outer + inner) / 2; p.Heap(0.72f, 0.86f, o.X, 0, o.Z, HullLook.Earthy(SoilCap)); }
        ReactorDrum(p, 2.0f, 4.3f);
        p.Umbrella(3.75f, 0.65f, 5.95f, 16);
        p.Cyl(0.24f, 1.3f, 0, 6.6f, 0, ViewStyle.Kit.Steel, seg: 14);
        p.Umbrella(2.55f, 0.45f, 7.2f, 14);
        ReactorYard(p, w, d);
    }

    private sealed partial class KitParts
    {
        /// <summary>A long wall of heat pipes along x: framed bays between braced posts, the hot header on top, the cool return at the foot.</summary>
        public void PipeWall(float len, float tall, float midX, float z)
        {
            Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, leaf = new(0.74f, 0.73f, 0.70f, 0.7f), clip = ViewStyle.HullBand;
            const float foot = 0.5f;
            int bays = Math.Max(1, (int)Mathf.Round(len / 2.5f));
            float bay = len / bays, x0 = midX - len / 2, high = tall - foot - 0.25f;
            for (int i = 0; i <= bays; i++)
            {
                float x = x0 + i * bay;
                Box(0.10f, tall - 0.05f, 0.12f, x, tall / 2, z, f);
                Box(0.24f, 0.05f, 0.95f, x, 0.025f, z, f);
                foreach (float s in Sides) Beam(new Vector3(x, 1.25f, z), new Vector3(x, 0.05f, z + s * 0.42f), 0.055f, f);
                Box(0.14f, 0.16f, 0.16f, x, tall - 0.42f, z, i % 2 == 0 ? clip : f);
            }
            for (int i = 0; i < bays; i++)
            {
                float x = x0 + (i + 0.5f) * bay, wide = bay - 0.16f, y = foot + high / 2;
                Box(wide, high, 0.03f, x, y, z, leaf.Darkened((i * 3 % 4) * 0.04f));
                int n = (int)(wide / 0.2f);
                for (int k = 0; k <= n; k++) Box(0.05f, high, 0.09f, x - wide / 2 + wide * k / n, y, z, k % 2 == 0 ? steel : steel.Lightened(0.12f));
                foreach (float at in new[] { foot + high * 0.33f, foot + high * 0.67f }) Box(wide, 0.05f, 0.12f, x, at, z, f);
            }
            foreach (var (y, r, c) in new[] { (tall - 0.16f, 0.13f, ViewStyle.HullWhite), (foot - 0.08f, 0.085f, steel) })
            {
                Cyl(r, len + 0.1f, midX, y, z, c, new Vector3(0, 0, 90), seg: 14);
                for (int i = 0; i <= bays; i++) Cyl(r * 1.22f, 0.09f, x0 + i * bay, y, z, f, new Vector3(0, 0, 90), seg: 14);
            }
        }
    }

    /// <summary>One radiator wall: the pipe wall, a valve box at each end and the downcomers (it does not know on which side its reactor stands).</summary>
    private static void RadiatorWall(KitParts p, float w, float d, float h)
    {
        if (d > w) p.Turn = new Basis(Vector3.Up, Mathf.Pi / 2);
        float len = Mathf.Max(w, d) - 1.5f, tall = Mathf.Max(3.0f, h);
        p.PipeWall(len, tall, 0, 0);
        foreach (float s in Sides)
        {
            float x = s * (len / 2 + 0.42f);
            p.Case(0.5f, 1.05f, 0.7f, x, 0.06f, 0, ViewStyle.HullWhite);
            p.Hazard(0.34f, 0.18f, new Vector3(x, 0.34f, 0.365f));
            p.Cyl(0.16f, 0.04f, x, 0.78f, 0.38f, ViewStyle.HullBand, new Vector3(90, 0, 0), seg: 14);
            p.Cyl(0.05f, 0.08f, x, 0.78f, 0.38f, ViewStyle.HullFrame, new Vector3(90, 0, 0), seg: 8);
            p.Pipe(0.09f, ViewStyle.Kit.Steel, new Vector3(x, 1.1f, 0), new Vector3(x, tall - 0.16f, 0), new Vector3(s * len / 2, tall - 0.16f, 0));
        }
    }

    /// <summary>The colony's radiator field: three pipe walls off one pump house at the west end.</summary>
    private static void RadiatorField(KitParts p, float w, float d, float h)
    {
        float run = w - 3.6f, gap = (d - 1.2f) / 2, tall = Mathf.Max(3.0f, h), x = -w / 2 + 1.15f, main = x + 1.35f;
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite;
        for (int i = -1; i <= 1; i++)
        {
            p.PipeWall(run, tall, w / 2 - run / 2 - 0.2f, i * gap);
            p.Pipe(0.11f, steel, new Vector3(main, 0.42f, i * gap * 0.98f), new Vector3(w / 2 - run - 0.15f, 0.42f, i * gap));
        }
        p.Cyl(0.17f, d - 0.9f, main, 0.42f, 0, white, new Vector3(90, 0, 0), seg: 16);
        for (int i = 0; i < 6; i++) { float z = -d / 2 + 0.7f + i * (d - 1.4f) / 5; p.Cyl(0.21f, 0.10f, main, 0.42f, z, f, new Vector3(90, 0, 0), seg: 16); p.Box(0.16f, 0.3f, 0.16f, main, 0.14f, z, f); }
        // the pump house: a case with a roller door, louvres, fans on its roof, two pumps out in front on the main
        p.Box(2.0f, 0.12f, 4.4f, x, 0.06f, 0, f);
        p.Case(1.75f, 1.95f, 3.9f, x, 0.12f, 0, white, 0.10f);
        p.Box(0.95f, 1.45f, 0.05f, x, 0.92f, 1.96f, f);
        for (int i = 0; i < 9; i++) p.Box(0.84f, 0.12f, 0.07f, x, 0.32f + i * 0.145f, 1.96f, steel);
        p.Hazard(0.84f, 0.16f, new Vector3(x, 0.24f, 2.0f));
        p.Louvres(1.1f, 6, x - 0.88f, 1.1f, 0.8f, west: true); p.Louvres(1.1f, 6, x - 0.88f, 1.1f, -0.8f, west: true);
        foreach (float z in new[] { -1.15f, 0f, 1.15f })
        {
            p.Cyl(0.5f, 0.16f, x, 2.14f, z, f, seg: 22); p.Cyl(0.43f, 0.04f, x, 2.22f, z, WorksBlack, seg: 22);
            for (int i = 0; i < 3; i++) p.Turned(0.84f, 0.03f, 0.05f, new Vector3(x, 2.25f, z), i * 60, steel);
            p.Cyl(0.10f, 0.08f, x, 2.27f, z, ViewStyle.HullBand, seg: 10);
        }
        foreach (float z in new[] { -1.0f, 1.0f })
        {
            p.Cyl(0.26f, 0.62f, x + 1.05f, 0.62f, z, ViewStyle.HullBand, new Vector3(90, 0, 0), seg: 16);
            p.Cyl(0.30f, 0.12f, x + 1.05f, 0.62f, z - 0.36f, f, new Vector3(90, 0, 0), seg: 16);
        }
        p.Lamp(0.06f, x + 0.6f, 1.75f, 2.0f, ViewStyle.ReactorLook.Lamp[2]);
        p.LightMast(-w / 2 + 0.3f, d / 2 - 0.4f, 3.6f, x, 1);
    }

    // ---- ships ------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>The cargo lander, down where it set down: a ship, not a room the colony lives in, so it has no inside.</summary>
    public static Model Lander() => KitModel("lander", 0, 0, 0, ViewStyle.HullBand);

    /// <summary>The lander (docs/art-target/lander.png): a twelve-sided capsule on four splayed legs, three engine bells where ShipLayer lights its flames,
    /// tanks strapped to its flanks, windows under the shoulder, a hatch with its ladder to the south and the docking ring on top.</summary>
    private static void LanderShip(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        Color white = ViewStyle.HullWhite, f = ViewStyle.HullFrame, clip = ViewStyle.HullBand, steel = k.Steel;
        const int sides = 12;
        const float waist = 5.5f, brow = 8.0f;
        float flat = Mathf.Cos(Mathf.Pi / sides);
        // the engine deck, the hull and the dark bands it is bolted together at
        p.Mesh(Prism(sides, false, (2.2f, 1.9f), (3.4f, 2.1f), (3.8f, 2.7f)), Transform3D.Identity, f);
        p.Mesh(Prism(sides, false, (3.8f, 2.7f), (4.2f, 3.15f), (4.3f, waist), (3.8f, brow), (2.7f, 9.1f), (2.0f, 9.35f)), Transform3D.Identity, white);
        foreach (var (r, y) in new[] { (4.23f, 3.2f), (4.32f, waist), (3.83f, brow) })
            p.Mesh(Prism(sides, false, (r - 0.05f, y - 0.11f), (r + 0.05f, y - 0.07f), (r + 0.05f, y + 0.07f), (r - 0.05f, y + 0.11f)), Transform3D.Identity, f);
        for (int i = 0; i < sides; i++)   // a rib on every corner, a clip on every other one
        {
            Vector3 o = Radial((i + 0.5f) * 360f / sides);
            p.Beam(o * 4.24f + Vector3.Up * 3.2f, o * 4.32f + Vector3.Up * waist, 0.09f, white.Darkened(0.3f));
            p.Beam(o * 4.32f + Vector3.Up * waist, o * 3.82f + Vector3.Up * brow, 0.09f, white.Darkened(0.3f));
            if (i % 2 == 0) p.Turned(0.22f, 0.34f, 0.12f, o * 4.28f + Vector3.Up * 4.0f, (i + 0.5f) * 360f / sides, clip);
            else p.Turned(0.2f, 0.26f, 0.12f, o * 3.86f + Vector3.Up * 7.7f, (i + 0.5f) * 360f / sides, clip, leanDeg: 11);
        }
        foreach (float yaw in new[] { 0f, 120f, 240f })
        {
            Vector3 o = Radial(yaw) * 1.6f;
            p.Cyl(0.78f, 0.95f, o.X, 1.45f, o.Z, steel.Darkened(0.25f), topR: 0.34f, seg: 22);
            p.Cyl(0.81f, 0.07f, o.X, 0.99f, o.Z, f, seg: 22);
            p.Cyl(0.42f, 0.14f, o.X, 1.93f, o.Z, clip, seg: 18);
        }
        // the legs: a main strut with its damper, two braces to the deck, a flat foot
        foreach (float yaw in new[] { 45f, 135f, 225f, 315f })
        {
            Vector3 o = Radial(yaw), a = Radial(yaw + 90), hip = o * 3.95f + Vector3.Up * 3.5f, ankle = o * 5.5f + Vector3.Up * 0.42f, knee = hip.Lerp(ankle, 0.55f);
            void Rod(Vector3 from, Vector3 to, float r, Color c, int seg = 14) =>
                p.Mesh(new CylinderMesh { TopRadius = r, BottomRadius = r, Height = from.DistanceTo(to), RadialSegments = seg, Rings = 1 }, new Transform3D(new Basis(new Quaternion(Vector3.Up, (to - from).Normalized())), (from + to) / 2), c);
            Rod(hip, knee, 0.27f, white); Rod(knee, ankle, 0.16f, steel);
            Rod(knee.Lerp(hip, 0.05f), knee.Lerp(ankle, 0.08f), 0.32f, f); Rod(hip.Lerp(knee, 0.30f), hip.Lerp(knee, 0.38f), 0.29f, clip);
            foreach (float s in Sides) Rod(Radial(yaw + s * 34) * 3.3f + Vector3.Up * 2.2f, knee + a * s * 0.18f, 0.09f, f, 8);
            Rod(hip + o * 0.3f - Vector3.Up * 0.15f, knee + o * 0.32f, 0.07f, steel, 8);
            p.Turned(0.9f, 0.7f, 0.5f, hip - o * 0.05f, yaw, f);
            p.Turned(0.36f, 0.5f, 0.36f, ankle + Vector3.Up * 0.05f, yaw, f);
            p.Mesh(Prism(8, false, (0.95f, 0.0f), (0.95f, 0.10f), (0.5f, 0.28f), (0, 0.28f)), new Transform3D(Basis.Identity, ankle with { Y = 0 }), steel.Darkened(0.35f));
            // the small engines it turns with, over each leg
            p.Turned(0.55f, 0.55f, 0.34f, o * 4.02f + Vector3.Up * 6.9f, yaw, f, leanDeg: 11);
            foreach (float s in Sides) p.Mesh(new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.13f, Height = 0.26f, RadialSegments = 10, Rings = 1 },
                new Transform3D(new Basis(new Quaternion(Vector3.Up, -(o * 0.5f + a * s).Normalized())), o * 4.2f + a * s * 0.32f + Vector3.Up * 6.9f), steel);
        }
        // the flank tanks, two a side
        foreach (float yaw in new[] { 72f, 108f, 252f, 288f })
        {
            Vector3 o = Radial(yaw) * 4.72f;
            p.Cyl(0.52f, 2.5f, o.X, 4.75f, o.Z, white, seg: 20);
            foreach (float s in Sides)
                p.Mesh(new SphereMesh { Radius = 0.52f, Height = 0.36f, IsHemisphere = true, RadialSegments = 20, Rings = 5 }, new Transform3D(Basis.FromEuler(new Vector3(s > 0 ? 0 : Mathf.Pi, 0, 0)), o + Vector3.Up * (4.75f + s * 1.25f)), white);
            foreach (float y in new[] { 3.9f, 5.6f }) { p.Cyl(0.55f, 0.12f, o.X, y, o.Z, f, seg: 20); p.Turned(0.26f, 0.2f, 0.7f, Radial(yaw) * 4.35f + Vector3.Up * y, yaw, f); }
            p.Cyl(0.53f, 0.22f, o.X, 5.15f, o.Z, clip, seg: 20);
            p.Cyl(0.12f, 0.2f, o.X, 6.42f, o.Z, steel, seg: 10);
            p.Pipe(0.06f, steel, o + Vector3.Up * 3.2f, o + Vector3.Up * 2.75f, Radial(yaw) * 3.6f + Vector3.Up * 2.45f);
        }
        // the windows under the shoulder, each in its dark frame
        float lean = Mathf.RadToDeg(Mathf.Atan2(0.5f * flat, brow - waist));
        foreach (float yaw in new[] { -30f, 0f, 30f, 90f, 150f, 180f, 210f, 270f })
        {
            const float y = 6.85f;
            Vector3 at = Radial(yaw) * (Mathf.Lerp(4.3f, 3.8f, (y - waist) / (brow - waist)) * flat) + Vector3.Up * y;
            p.Turned(1.42f, 1.02f, 0.12f, at, yaw, f, lean);
            p.Windows.Add((new BoxMesh { Size = new Vector3(1.16f, 0.76f, 0.16f) }, new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(-lean), Mathf.DegToRad(yaw), 0)), at), ViewStyle.KitWindowGlass));
            p.Turned(0.05f, 0.76f, 0.18f, at, yaw, f, lean);
        }
        // panels, plates and grilles round the lower hull
        foreach (var (yaw, what) in new[] { (-30f, 0), (30f, 1), (60f, 2), (120f, 1), (150f, 0), (180f, 2), (210f, 1), (240f, 0), (300f, 2), (330f, 0) })
        {
            Vector3 at = Radial(yaw) * (4.26f * flat) + Vector3.Up * 4.3f;
            if (what == 0) p.Turned(1.15f, 1.15f, 0.06f, at, yaw, clip);
            else if (what == 1) p.Hazard(1.3f, 0.5f, at - Vector3.Up * 0.45f, yaw);
            else { p.Turned(1.3f, 1.1f, 0.06f, at, yaw, f); for (int i = 0; i < 6; i++) p.Turned(1.15f, 0.07f, 0.12f, at + Vector3.Up * (i - 2.5f) * 0.17f, yaw, steel); }
        }
        // the hatch to the south, its porthole and lamp, and the ladder down
        float front = 4.27f * flat;
        p.Box(1.7f, 2.15f, 0.12f, 0, 4.35f, front + 0.02f, f);
        p.Box(1.36f, 1.85f, 0.16f, 0, 4.35f, front + 0.05f, white.Darkened(0.05f));
        p.Cyl(0.36f, 0.10f, 0, 4.75f, front + 0.13f, f, new Vector3(90, 0, 0), seg: 20);
        p.Windows.Add((new CylinderMesh { TopRadius = 0.27f, BottomRadius = 0.27f, Height = 0.12f, RadialSegments = 20, Rings = 1 }, new Transform3D(Basis.FromEuler(new Vector3(Mathf.Pi / 2, 0, 0)), new Vector3(0, 4.75f, front + 0.15f)), ViewStyle.KitWindowGlass));
        p.Box(0.5f, 0.07f, 0.12f, 0, 4.05f, front + 0.17f, clip);
        p.LampBox(0.5f, 0.09f, 0.1f, 0, 5.6f, front + 0.22f, ViewStyle.Command.Flood);
        const float shelf = 3.2f;
        p.Box(1.9f, 0.10f, 0.95f, 0, shelf, front + 0.45f, f);
        foreach (float x in Sides)
        {
            p.Beam(new Vector3(x * 0.9f, shelf, front + 0.88f), new Vector3(x * 0.9f, shelf + 1.0f, front + 0.88f), 0.06f, clip);
            p.Beam(new Vector3(x * 0.9f, shelf + 1.0f, front + 0.88f), new Vector3(x * 0.9f, shelf + 1.0f, front + 0.05f), 0.06f, clip);
            p.Beam(new Vector3(x * 0.9f, shelf - 0.05f, front + 0.88f), new Vector3(x * 0.9f, shelf - 0.75f, front - 0.2f), 0.08f, f);
            p.Beam(new Vector3(x * 0.34f, shelf + 0.9f, front + 0.95f), new Vector3(x * 0.34f, 0.05f, front + 1.5f), 0.07f, steel);
        }
        for (int i = 0; i < 10; i++) { float t = i / 10f; p.Box(0.68f, 0.05f, 0.09f, 0, Mathf.Lerp(shelf, 0.3f, t), front + Mathf.Lerp(1.1f, 1.45f, t), steel); }
        p.Turned(1.3f, 0.06f, 0.7f, new Vector3(0, 0.05f, front + 1.6f), 0, f);
        // the top: the docking ring and its windows, the camera mast, a dish and two whips
        p.Cyl(2.05f, 0.34f, 0, 9.48f, 0, f, topR: 1.85f, seg: 28);
        for (int i = 0; i < 12; i++) p.Turned(0.42f, 0.05f, 0.5f, Radial(i * 30f) * 1.45f + Vector3.Up * 9.67f, i * 30f, i % 3 == 0 ? steel : WorksBlack);
        p.Cyl(1.1f, 0.22f, 0, 9.74f, 0, white, seg: 24);
        p.Cyl(0.75f, 0.14f, 0, 9.90f, 0, f, seg: 24);
        p.Cyl(0.30f, 0.12f, 0, 10.02f, 0, steel, seg: 14);
        Vector3 mast = Radial(-60) * 3.0f + Vector3.Up * 8.7f, dish = Radial(70) * 2.9f + Vector3.Up * 8.8f;
        p.Cyl(0.07f, 1.5f, mast.X, mast.Y + 0.75f, mast.Z, steel, seg: 8);
        p.Cyl(0.24f, 0.42f, mast.X, mast.Y + 1.6f, mast.Z, white, seg: 14);
        p.Cyl(0.26f, 0.10f, mast.X, mast.Y + 1.45f, mast.Z, f, seg: 14);
        p.Cyl(0.06f, 0.9f, dish.X, dish.Y + 0.45f, dish.Z, steel, seg: 8);
        p.Cyl(0.10f, 0.22f, dish.X, dish.Y + 1.0f, dish.Z + 0.08f, HullLook.Dull(white.Darkened(0.1f)), new Vector3(55, 0, 0), topR: 0.6f, seg: 20);
        foreach (var (yaw, tall) in new[] { (140f, 3.0f), (205f, 2.2f) }) { Vector3 at = Radial(yaw) * 2.8f; p.Cyl(0.035f, tall, at.X, 8.9f + tall / 2, at.Z, steel, seg: 6); }
        p.Lamp(0.10f, mast.X, mast.Y + 1.92f, mast.Z, ViewStyle.Command.Beacon);
    }

    // ---- pads -------------------------------------------------------------------------------------------------------------------------------------

    private static readonly Color MatSteel = new(0.56f, 0.55f, 0.53f, 0.8f), SinterSlab = new(0.66f, 0.58f, 0.51f, HullLook.Matte);

    private sealed partial class KitParts
    {
        /// <summary>A lamp on a mast: its foot, a control box with a green light, the head leaning over what it lights.</summary>
        public void LightMast(float x, float z, float tall, float toX, float toZ)
        {
            Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel;
            float yaw = Mathf.RadToDeg(Mathf.Atan2(toX - x, toZ - z)); Vector3 o = Radial(yaw);
            Cyl(0.20f, 0.08f, x, 0.04f, z, f, seg: 12);
            Cyl(0.055f, tall, x, tall / 2, z, steel, seg: 10);
            Cyl(0.075f, 0.12f, x, tall * 0.4f, z, ViewStyle.HullBand, seg: 10);
            Turned(0.26f, 0.36f, 0.16f, new Vector3(x, 0.85f, z) + o * 0.1f, yaw, ViewStyle.HullWhite);
            Turned(0.44f, 0.10f, 0.30f, new Vector3(x, tall, z) + o * 0.16f, yaw, f, -25);
            Lamps.Add((new BoxMesh { Size = new Vector3(0.36f, 0.05f, 0.22f) }, new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(25), Mathf.DegToRad(yaw), 0)), new Vector3(x, tall - 0.06f, z) + o * 0.18f), ViewStyle.Command.Flood));
        }

        /// <summary>A fat sheet-metal bend: up from a place, over in short rings, its dark mouth looking the way it is turned.</summary>
        public void Bend(float r, Vector3 foot, float up, float yawDeg, float overDeg, Color c)
        {
            const int rings = 5;
            Vector3 o = Radial(yawDeg), at = foot + Vector3.Up * up;
            void Ring(Vector3 a, Vector3 b, float wide, Color of) => Mesh(new CylinderMesh { TopRadius = wide, BottomRadius = wide, Height = a.DistanceTo(b) + 0.02f, RadialSegments = 22, Rings = 1 },
                new Transform3D(new Basis(new Quaternion(Vector3.Up, (b - a).Normalized())), (a + b) / 2), of);
            Ring(foot, at, r, c);
            Vector3 dir = Vector3.Up;
            for (int i = 1; i <= rings; i++)
            {
                float a = Mathf.DegToRad(overDeg * i / rings);
                dir = (Vector3.Up * Mathf.Cos(a) + o * Mathf.Sin(a)).Normalized();
                Ring(at - dir * r * 0.18f, at + dir * r * 0.55f, r, c);
                Ring(at - dir * 0.012f, at + dir * 0.012f, r * 1.05f, ViewStyle.HullFrame);
                at += dir * r * 0.5f;
            }
            Ring(at, at + dir * 0.07f, r * 1.12f, c.Darkened(0.12f));
            Ring(at + dir * 0.055f, at + dir * 0.078f, r * 0.93f, WorksBlack);
        }

        /// <summary>A short striped post.</summary>
        public void Bollard(float x, float z, float tall = 0.72f)
        {
            Cyl(0.14f, 0.05f, x, 0.025f, z, ViewStyle.HullFrame, seg: 10);
            for (int i = 0; i < 4; i++) Cyl(0.06f, tall / 4, x, tall * (i + 0.5f) / 4 + 0.03f, z, i % 2 == 0 ? ViewStyle.HullBand : WorksBlack, seg: 10);
        }
    }

    /// <summary>The cargo pad: steel planking locked together over the dust, a rail to lash loads to, a hoist at one corner and a lamp across from it. The
    /// crates on it are drawn by the view from what the pad holds.</summary>
    private static void CargoPad(KitParts p, float w, float d, float h)
    {
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, crane = ViewStyle.Shop.Crane;
        const float top = 0.08f;
        p.Box(w - 0.1f, 0.05f, d - 0.1f, 0, 0.025f, 0, WorksBlack);
        int rows = (int)Mathf.Round((d - 0.3f) / 0.44f);
        float pitch = (d - 0.3f) / rows;
        for (int r = 0; r < rows; r++)
        {
            // planks in a running bond, two raised ribs on each
            float z = -d / 2 + 0.15f + (r + 0.5f) * pitch, joint = (r % 3 - 1) * w * 0.22f, left = -w / 2 + 0.15f, right = w / 2 - 0.15f;
            foreach (var (a, b, n) in new[] { (left, joint, 0), (joint, right, 1) })
            {
                p.Box(b - a - 0.02f, 0.05f, pitch - 0.03f, (a + b) / 2, top - 0.03f, z, MatSteel.Darkened(((r * 5 + n * 3) % 4) * 0.05f));
                foreach (float s in Sides) p.Box(b - a - 0.14f, 0.012f, 0.05f, (a + b) / 2, top - 0.003f, z + s * pitch * 0.2f, MatSteel.Lightened(0.10f));
            }
        }
        // the edge: a low rail on feet along the back and the sides, open to the south where people walk on
        foreach (float s in Sides)
        {
            p.Box(w, 0.10f, 0.12f, 0, 0.05f, s * (d / 2 - 0.05f), f);
            p.Box(0.12f, 0.10f, d, s * (w / 2 - 0.05f), 0.05f, 0, f);
            p.Beam(new Vector3(s * (w / 2 - 0.05f), 0.34f, -d / 2 + 0.1f), new Vector3(s * (w / 2 - 0.05f), 0.34f, d / 2 - 1.2f), 0.05f, steel);
            for (int i = 0; i < 4; i++) p.Box(0.07f, 0.32f, 0.07f, s * (w / 2 - 0.05f), 0.18f, -d / 2 + 0.2f + i * (d - 1.5f) / 3, f);
            p.Bollard(s * (w / 2 - 0.05f), d / 2 - 0.05f);
            p.Mesh(HazardBars(1.0f, 0.22f, 0.13f), new Transform3D(Basis.FromEuler(new Vector3(-Mathf.Pi / 2, 0, 0)), new Vector3(s * (w / 2 - 0.75f), top + 0.012f, d / 2 - 0.28f)), ViewStyle.HullBand);
        }
        p.Beam(new Vector3(-w / 2, 0.34f, -d / 2 + 0.05f), new Vector3(w / 2, 0.34f, -d / 2 + 0.05f), 0.05f, steel);
        for (int i = 1; i < 4; i++) p.Box(0.07f, 0.32f, 0.07f, -w / 2 + i * w / 4, 0.18f, -d / 2 + 0.05f, f);
        // the hoist: a slewing post on its foot, a yellow jib with its tie, the trolley and a hook over the crates
        float x = -w / 2 + 0.05f, y = 3.1f, zc = -d / 2 - 0.1f;
        Vector3 along = new Vector3(w * 0.42f, 0, d * 0.34f).Normalized(), head = new(x, y, zc), tip = head + along * 3.1f;
        p.Cyl(0.42f, 0.10f, x, 0.05f, zc, f, seg: 16);
        for (int i = 0; i < 4; i++) { Vector3 o = Radial(i * 90 + 45); p.Turned(0.05f, 0.5f, 0.3f, new Vector3(x, 0.3f, zc) + o * 0.2f, i * 90 + 45, f); }
        p.Cyl(0.15f, y - 0.1f, x, y / 2, zc, ViewStyle.HullWhite, seg: 14);
        p.Cyl(0.18f, 0.30f, x, 1.1f, zc, ViewStyle.HullBand, seg: 14);
        p.Cyl(0.20f, 0.34f, x, y, zc, f, seg: 14);
        p.Cyl(0.08f, 0.75f, x, y + 0.45f, zc, f, seg: 10);
        p.Beam(head - along * 0.7f, tip, 0.17f, crane);
        p.Turned(0.42f, 0.34f, 0.5f, head - along * 0.75f, Mathf.RadToDeg(Mathf.Atan2(along.X, along.Z)), f);
        p.Beam(new Vector3(x, y + 0.8f, zc), tip + Vector3.Up * 0.08f - along * 0.3f, 0.04f, steel);
        p.Beam(new Vector3(x, y + 0.8f, zc), head - along * 0.75f + Vector3.Up * 0.1f, 0.04f, steel);
        Vector3 hang = head + along * 2.5f;
        p.Turned(0.26f, 0.20f, 0.34f, hang - Vector3.Up * 0.14f, Mathf.RadToDeg(Mathf.Atan2(along.X, along.Z)), f);
        p.Cyl(0.014f, 0.7f, hang.X, hang.Y - 0.55f, hang.Z, steel, seg: 5);
        p.Box(0.16f, 0.20f, 0.12f, hang.X, hang.Y - 0.95f, hang.Z, crane);
        p.Cyl(0.05f, 0.14f, hang.X, hang.Y - 1.1f, hang.Z, steel, topR: 0.02f, seg: 8);
        p.LightMast(w / 2 - 0.05f, -d / 2 - 0.1f, 3.4f, 0, 0);
    }

    /// <summary>A vehicle's charging pad. Its footprint is the bay and the straight lane in, where nothing may be built: the lane is bare ground between low
    /// markers (the wheels scuff it, BaseSheet), the bay at its far end (sim +y, model -z) is laid with sintered slabs, with stops for the wheels and the
    /// charger on the left.</summary>
    private static void ChargingPad(KitParts p, float w, float d, float h)
    {
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite;
        float bay = Math.Min(8f, d * 0.3f), back = -d / 2, front = back + bay, mid = back + bay / 2;
        for (float z = front + 2f; z < d / 2 - 0.5f; z += 4f)
            foreach (float s in Sides)
            {
                p.Cyl(0.11f, 0.04f, s * (w / 2 - 0.2f), 0.02f, z, f, seg: 8);
                p.Cyl(0.03f, 0.42f, s * (w / 2 - 0.2f), 0.21f, z, steel, seg: 6);
                p.Cyl(0.05f, 0.12f, s * (w / 2 - 0.2f), 0.44f, z, ViewStyle.HullBand, seg: 8);
            }
        // the slabs, each fired a shade of its own, a dark joint between
        p.Box(w - 0.1f, 0.05f, bay, 0, 0.025f, mid, WorksBlack.Lightened(0.05f));
        int across = 3, deep = Math.Max(2, (int)Mathf.Round(bay / 1.9f));
        for (int i = 0; i < across; i++)
            for (int j = 0; j < deep; j++)
            {
                float sw = (w - 0.2f) / across, sd = (bay - 0.1f) / deep;
                p.Box(sw - 0.05f, 0.05f, sd - 0.05f, (i - 1) * sw, 0.065f, back + 0.05f + (j + 0.5f) * sd, SinterSlab.Darkened(((i * 5 + j * 3) % 4) * 0.045f));
            }
        // two steel tracks where the wheels go, the stops at their end, a barred sill at the mouth
        foreach (float s in Sides)
        {
            p.Box(0.62f, 0.02f, bay - 0.9f, s * 1.0f, 0.098f, mid + 0.25f, MatSteel);
            for (int i = 0; i < 12; i++) p.Box(0.56f, 0.012f, 0.05f, s * 1.0f, 0.112f, back + 1.0f + i * (bay - 1.4f) / 11f, MatSteel.Lightened(0.12f));
            p.Box(0.9f, 0.24f, 0.26f, s * 1.0f, 0.20f, back + 0.42f, f);
            p.Hazard(0.86f, 0.17f, new Vector3(s * 1.0f, 0.21f, back + 0.56f));
            p.Box(0.12f, 0.14f, bay, s * (w / 2 - 0.02f), 0.07f, mid, f);
            p.Bollard(s * (w / 2 - 0.02f), front);
            p.Bollard(s * (w / 2 - 0.02f), back);
        }
        p.Mesh(HazardBars(w - 0.5f, 0.24f, 0.2f), new Transform3D(Basis.FromEuler(new Vector3(-Mathf.Pi / 2, 0, 0)), new Vector3(0, 0.096f, front - 0.2f)), ViewStyle.HullBand);
        // the charger: a white cabinet with its screen, the cooling fins behind, a boom that carries the orange lead over the bay
        float cx = -w / 2 - 0.45f, cz = mid - bay * 0.12f;
        p.Box(0.95f, 0.10f, 1.35f, cx, 0.05f, cz, f);
        p.Case(0.72f, 1.55f, 1.05f, cx, 0.10f, cz, white);
        p.Box(0.76f, 0.12f, 1.09f, cx, 1.28f, cz, ViewStyle.HullBand);
        p.Box(0.03f, 0.30f, 0.44f, cx + 0.37f, 0.98f, cz + 0.12f, new Color(0.10f, 0.16f, 0.20f, HullLook.Screen));
        p.Box(0.04f, 0.38f, 0.52f, cx + 0.355f, 0.98f, cz + 0.12f, f);
        for (int i = 0; i < 4; i++) p.Box(0.03f, 0.03f, 0.7f, cx + 0.365f, 0.32f + i * 0.08f, cz, WorksBlack);
        for (int i = 0; i < 5; i++) p.Box(0.24f, 0.9f, 0.03f, cx - 0.44f, 0.75f, cz - 0.36f + i * 0.18f, steel);
        p.Lamp(0.04f, cx + 0.38f, 1.5f, cz - 0.34f, ViewStyle.ReactorLook.Lamp[2]);
        p.Cyl(0.07f, 1.0f, cx, 2.1f, cz, steel, seg: 10);
        p.Cyl(0.11f, 0.14f, cx, 2.55f, cz, f, seg: 10);
        Vector3 arm = new(cx, 2.55f, cz), end = new(-w / 2 + 1.05f, 2.75f, cz + 0.5f);
        p.Beam(arm, end, 0.09f, ViewStyle.Shop.Crane);
        p.Beam(new Vector3(cx, 2.1f, cz), arm.Lerp(end, 0.45f), 0.05f, steel);
        p.Pipe(0.04f, ViewStyle.ReactorLook.HighVolt, new Vector3(cx + 0.2f, 1.62f, cz + 0.2f), arm + new Vector3(0.15f, 0.12f, 0.05f), end + Vector3.Up * 0.05f, end + new Vector3(0.10f, -0.55f, 0.05f), end + new Vector3(0.04f, -1.15f, 0.10f));
        p.Cyl(0.075f, 0.26f, end.X + 0.04f, end.Y - 1.25f, end.Z + 0.10f, WorksBlack, seg: 10);
        p.LightMast(w / 2 + 0.3f, back + 0.3f, 3.4f, 0, mid);
    }

    /// <summary>The fission plant: the vessel sunk in its hole with the spoil banked round it, a white head with its drum drives on top, four Brayton engines
    /// on cradles at the corners, the coolant mains out east and west to the radiator walls, and the yellow gantry that lowered it all.</summary>
    private static void FissionPlant(KitParts p, float w, float d, float h)
    {
        var s = ViewStyle.ReactorLook;
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, steel = ViewStyle.Kit.Steel, clip = ViewStyle.HullBand, crane = ViewStyle.Shop.Crane;
        // the yard: sintered slabs, a dark joint between
        p.Box(w - 0.2f, 0.05f, d - 0.2f, 0, 0.025f, 0, WorksBlack.Lightened(0.05f));
        const int tiles = 5;
        float tw = (w - 0.3f) / tiles, td = (d - 0.3f) / tiles;
        for (int i = 0; i < tiles; i++)
            for (int j = 0; j < tiles; j++) p.Box(tw - 0.06f, 0.05f, td - 0.06f, (i - (tiles - 1) / 2f) * tw, 0.06f, (j - (tiles - 1) / 2f) * td, SinterSlab.Darkened(((i * 5 + j * 3) % 4) * 0.045f));
        foreach (float x in Sides) foreach (float z in Sides) p.Bollard(x * (w / 2 - 0.3f), z * (d / 2 - 0.3f));
        // the bank of spoil, and the head in the middle of it
        const float inner = 2.15f, outer = 3.5f, bank = 0.95f, neck = 1.5f;
        p.Mesh(Lathe([(outer, 0.02f), (outer - 0.45f, bank * 0.72f), (outer - 0.75f, bank), (inner + 0.1f, bank * 0.9f), (inner, 0.05f)], 0f, 360f, 44), Transform3D.Identity, HullLook.Earthy(SoilCap));
        p.Mesh(Prism(12, false, (inner, 0.05f), (inner, 1.15f), (inner * 0.88f, 1.42f), (0, 1.42f)), Transform3D.Identity, white);
        p.Mesh(Prism(12, false, (inner + 0.05f, 0.98f), (inner + 0.05f, 1.10f), (inner - 0.05f, 1.10f)), Transform3D.Identity, f);
        p.Cyl(neck + 0.12f, 0.12f, 0, 1.47f, 0, f, seg: 28);
        for (int i = 0; i < 16; i++) { Vector3 o = Radial(i * 22.5f) * (neck - 0.02f); p.Cyl(0.07f, 0.12f, o.X, 1.58f, o.Z, steel, seg: 6); }
        p.Cyl(neck - 0.14f, 0.75f, 0, 1.9f, 0, white, seg: 28);
        p.Cyl(neck - 0.11f, 0.09f, 0, 2.05f, 0, clip, seg: 28);
        p.Cyl(neck - 0.14f, 0.36f, 0, 2.45f, 0, white, topR: 0.82f, seg: 28);
        p.Cyl(0.86f, 0.08f, 0, 2.65f, 0, f, seg: 24);
        for (int i = 0; i < 6; i++)
        {
            Vector3 o = Radial(i * 60f + 30f) * 0.56f;
            p.Cyl(0.13f, 0.55f, o.X, 2.94f, o.Z, i % 2 == 0 ? s.Foil : steel, seg: 12);
            p.Cyl(0.15f, 0.07f, o.X, 3.22f, o.Z, f, seg: 12);
        }
        p.Cyl(0.2f, 0.75f, 0, 3.0f, 0, white, seg: 14);
        p.Cyl(0.23f, 0.08f, 0, 3.4f, 0, f, seg: 14);
        for (int i = 0; i < 4; i++)
        {
            Vector3 o = Radial(i * 90f);
            p.Hazard(0.8f, 0.2f, o * (inner * Mathf.Cos(Mathf.Pi / 12) + 0.015f) + Vector3.Up * 0.8f, i * 90f);
            p.Turned(0.5f, 0.5f, 0.10f, o * (neck - 0.15f) + Vector3.Up * 1.82f, i * 90f, f);
            p.Turned(0.36f, 0.36f, 0.14f, o * (neck - 0.15f) + Vector3.Up * 1.82f, i * 90f, i % 2 == 0 ? white.Darkened(0.12f) : steel);
        }
        // the four engines: turbine, alternator and compressor in one drum, its hot duct from the head, its cool one to the main
        for (int i = 0; i < 4; i++)
        {
            float yaw = 45f + i * 90f;
            Vector3 o = Radial(yaw), a = Radial(yaw + 90), mid = o * 5.1f;
            Vector3 At(float along, float y, float out_ = 0) => mid + a * along + o * out_ + Vector3.Up * y;
            void Drum(float r, float from, float to, Color c, float? narrow = null) =>
                p.Mesh(new CylinderMesh { TopRadius = narrow ?? r, BottomRadius = r, Height = to - from, RadialSegments = 22, Rings = 1 }, new Transform3D(new Basis(new Quaternion(Vector3.Up, a)), At((from + to) / 2, 0.98f)), c);
            p.Turned(2.6f, 0.12f, 1.1f, At(0, 0.13f), yaw, f);
            foreach (float e in Sides) { p.Turned(0.22f, 0.5f, 1.0f, At(e * 0.72f, 0.42f), yaw, f); p.Turned(0.26f, 0.10f, 0.16f, At(e * 0.72f, 0.64f, 0.5f), yaw, clip); p.Turned(0.26f, 0.10f, 0.16f, At(e * 0.72f, 0.64f, -0.5f), yaw, clip); }
            Drum(0.52f, -1.0f, 0.55f, white);
            foreach (float at in new[] { -1.0f, -0.72f, 0.72f - 0.2f }) Drum(0.56f, at - 0.05f, at + 0.05f, f);
            Drum(0.5f, 0.57f, 0.95f, s.Foil, 0.34f); Drum(0.36f, 0.95f, 1.18f, steel); Drum(0.40f, 1.16f, 1.22f, f);
            Drum(0.46f, -1.22f, -1.05f, steel, 0.52f); Drum(0.2f, -1.36f, -1.22f, WorksBlack);
            Drum(0.545f, -0.16f, 0.06f, clip);
            p.Turned(0.6f, 0.34f, 0.5f, At(-0.3f, 1.55f), yaw, white.Darkened(0.06f)); p.Turned(0.64f, 0.06f, 0.54f, At(-0.3f, 1.73f), yaw, f);
            Vector3 hot = o * (neck - 0.2f) + Vector3.Up * 2.2f + a * 0.45f;
            p.Pipe(0.17f, white, hot, o * 3.2f + a * 0.65f + Vector3.Up * 2.2f, At(0.76f, 2.0f), At(0.76f, 1.3f));
            p.Pipe(0.11f, steel, At(-0.8f, 1.35f), At(-0.8f, 1.9f), o * 2.9f - a * 0.55f + Vector3.Up * 1.9f, o * (neck - 0.2f) - a * 0.4f + Vector3.Up * 1.9f);
        }
        // the coolant mains to the radiator walls, east and west: a hot and a cool one on stands, flanged, a valve on each
        foreach (float sx in Sides)
            foreach (float z in Sides)
            {
                float a = sx * (inner - 0.1f), b = sx * w / 2, zz = z * 0.42f; Color c = z > 0 ? white : steel;
                p.Cyl(0.16f, Mathf.Abs(b - a), (a + b) / 2, 1.22f, zz, c, new Vector3(0, 0, 90), seg: 16);
                for (float x = inner + 0.5f; x < w / 2; x += 1.15f)
                {
                    p.Cyl(0.21f, 0.10f, sx * x, 1.22f, zz, f, new Vector3(0, 0, 90), seg: 16);
                    if (x > outer - 0.6f) p.Box(0.12f, 1.1f, 0.12f, sx * x, 0.6f, zz, f);
                }
                p.Cyl(0.05f, 0.3f, sx * (w / 2 - 1.5f), 1.5f, zz, steel, seg: 8);
                p.Cyl(0.19f, 0.04f, sx * (w / 2 - 1.5f), 1.66f, zz, clip, seg: 14);
            }
        // the gantry: two legged ends clear of the mains, a double girder over the head, the trolley parked to one side with its hook
        float gx = w / 2 - 0.55f, high = h - 0.4f;
        foreach (float sx in Sides)
        {
            foreach (float z in Sides)
            {
                Vector3 foot = new(sx * gx, 0.12f, z * 1.75f), head = new(sx * gx, high - 0.2f, z * 0.62f);
                p.Beam(foot, head, 0.24f, crane);
                p.Box(0.42f, 0.18f, 0.62f, foot.X, 0.14f, foot.Z, f);
                for (int i = 0; i < 3; i++) p.Beam(foot.Lerp(head, 0.05f + i * 0.05f), foot.Lerp(head, 0.075f + i * 0.05f), 0.26f, WorksBlack);
            }
            p.Beam(new Vector3(sx * gx, high * 0.52f, -1.2f), new Vector3(sx * gx, high * 0.52f, 1.2f), 0.16f, crane);
            p.Box(0.30f, 0.34f, 1.7f, sx * gx, high - 0.1f, 0, crane);
        }
        foreach (float z in Sides) { p.Box(2 * gx + 0.7f, 0.42f, 0.18f, 0, high + 0.16f, z * 0.5f, crane); p.Box(2 * gx + 0.72f, 0.06f, 0.26f, 0, high + 0.39f, z * 0.5f, f); }
        p.Hazard(1.4f, 0.26f, new Vector3(0, high + 0.16f, 0.6f));
        const float hook = 3.0f;
        p.Box(0.95f, 0.34f, 1.35f, hook, high + 0.56f, 0, white); p.Box(0.99f, 0.08f, 1.39f, hook, high + 0.44f, 0, f);
        p.Cyl(0.22f, 0.7f, hook, high + 0.2f, 0, steel, new Vector3(90, 0, 0), seg: 14);
        foreach (float z in Sides) p.Beam(new Vector3(hook, high + 0.1f, z * 0.14f), new Vector3(hook, high - 1.0f, z * 0.1f), 0.03f, WorksBlack);
        p.Box(0.26f, 0.34f, 0.36f, hook, high - 1.1f, 0, clip); p.Box(0.08f, 0.3f, 0.10f, hook, high - 1.4f, 0, f);
        // south: the transformer with its fins and insulators, the control cabin beside it, the high-voltage lead out over the edge
        float tz = d / 2 - 0.95f;
        p.Box(4.6f, 0.12f, 1.5f, 0, 0.14f, tz, f);
        p.Case(1.5f, 1.35f, 1.0f, 1.15f, 0.2f, tz, white);
        p.Hazard(0.5f, 0.3f, new Vector3(1.15f, 0.62f, tz + 0.52f));
        for (int i = 0; i < 7; i++) p.Box(0.035f, 0.95f, 0.9f, 1.98f + i * 0.075f, 0.8f, tz, steel);
        for (int i = 0; i < 3; i++)
        {
            float x = 0.7f + i * 0.45f;
            for (int k = 0; k < 4; k++) p.Cyl(0.11f - k * 0.012f, 0.06f, x, 1.62f + k * 0.10f, tz, new Color(0.45f, 0.24f, 0.16f), seg: 12);
            p.Cyl(0.04f, 0.5f, x, 1.8f, tz, steel, seg: 8);
            p.Pipe(0.04f, s.HighVolt, new Vector3(x, 2.05f, tz), new Vector3(x, 1.95f, tz + 0.62f), new Vector3(x, 0.16f, tz + 0.72f), new Vector3(x, 0.12f, d / 2));
        }
        p.Case(1.7f, 1.7f, 1.15f, -1.15f, 0.2f, tz, white);
        p.Box(0.62f, 1.35f, 0.05f, -1.55f, 0.92f, tz + 0.59f, f); p.Box(0.5f, 1.22f, 0.07f, -1.55f, 0.9f, tz + 0.59f, white.Darkened(0.12f));
        p.Box(0.56f, 0.4f, 0.05f, -0.78f, 1.3f, tz + 0.59f, f);
        p.Mesh(new BoxMesh { Size = new Vector3(0.48f, 0.32f, 0.07f) }, new Transform3D(Basis.Identity, new Vector3(-0.78f, 1.3f, tz + 0.59f)), new Color(0.10f, 0.16f, 0.20f, HullLook.Screen));
        p.Louvres(0.5f, 4, -0.78f, 0.75f, tz + 0.59f);
        p.Box(1.8f, 0.10f, 1.25f, -1.15f, 1.96f, tz, f); p.Box(0.7f, 0.26f, 0.6f, -1.45f, 2.12f, tz, steel);
        p.Lamp(0.05f, -1.55f, 1.8f, tz + 0.64f, s.Lamp[2]);
        // north: the coolant gas in three bottles in a rack
        for (int i = -1; i <= 1; i++) p.Tank(0.42f, 1.55f, i * 1.0f, 0.10f, -d / 2 + 0.75f, i == 0 ? steel : white, clip);
        foreach (float y in new[] { 0.55f, 1.3f }) p.Box(3.2f, 0.09f, 0.09f, 0, y, -d / 2 + 1.22f, f);
        p.Pipe(0.06f, steel, new Vector3(-1.0f, 1.95f, -d / 2 + 0.75f), new Vector3(1.0f, 1.95f, -d / 2 + 0.75f));
        p.Pipe(0.06f, steel, new Vector3(0, 1.95f, -d / 2 + 0.75f), new Vector3(0, 1.95f, -3.0f), new Vector3(0, 1.3f, -inner + 0.1f));
        foreach (float x in Sides) p.LightMast(x * (w / 2 - 1.1f), -d / 2 + 0.45f, 4.2f, 0, 0);
    }

    // ---- buried homes ------------------------------------------------------------------------------------------------------------------------------

    /// A flat-sided block cut to an outline (x, y; seen from its +z side, no dents in it), its front face at z = 0 and its body behind.
    private static ArrayMesh Block(float deep, params Vector2[] outline)
    {
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var halves = new List<Vector2>(); var index = new List<int>();
        void Face(Vector3 n, Vector2 half, params (Vector3 P, Vector2 Uv)[] ring)
        {
            int b = verts.Count;
            foreach (var (at, uv) in ring) { verts.Add(at); norms.Add(n); uvs.Add(uv); halves.Add(half); }
            bool turn = (ring[1].P - ring[0].P).Cross(ring[2].P - ring[0].P).Dot(n) > 0;
            for (int i = 1; i + 1 < ring.Length; i++) index.AddRange(turn ? [b, b + i + 1, b + i] : [b, b + i, b + i + 1]);
        }
        Vector2 lo = outline[0], hi = outline[0];
        foreach (var q in outline) { lo = lo.Min(q); hi = hi.Max(q); }
        Vector2 mid = (lo + hi) / 2, size = (hi - lo) / 2;
        Face(Vector3.Back, size, outline.Select(q => (new Vector3(q.X, q.Y, 0), q - mid)).ToArray());
        Face(Vector3.Forward, size, outline.Select(q => (new Vector3(q.X, q.Y, -deep), q - mid)).ToArray());
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Length], run = b - a, m = (a + b) / 2 - mid;
            var n = new Vector2(run.Y, -run.X).Normalized();
            if (n.Dot(m) < 0) n = -n;
            float l = run.Length() / 2;
            Face(new Vector3(n.X, n.Y, 0), new Vector2(deep / 2, l), (new Vector3(a.X, a.Y, 0), new(deep / 2, -l)), (new Vector3(b.X, b.Y, 0), new(deep / 2, l)), (new Vector3(b.X, b.Y, -deep), new(-deep / 2, l)), (new Vector3(a.X, a.Y, -deep), new(-deep / 2, -l)));
        }
        return Baked(verts, norms, uvs, halves, index);
    }

    private sealed partial class KitParts
    {
        /// <summary>The way in through a bank of soil (docs/art-target/storm_bunker.png): a white many-sided mouth, a dark recess between hazard plates, the
        /// door with its wheel, a lamp over it, a step. Its own +z looks out.</summary>
        public void Portal(Vector3 foot, float yawDeg)
        {
            Color white = ViewStyle.HullWhite, f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel;
            var to = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), foot);
            void B(float sx, float sy, float sz, float x, float y, float z, Color c) => Mesh(new BoxMesh { Size = new Vector3(sx, sy, sz) }, to * new Transform3D(Basis.Identity, new Vector3(x, y, z)), c);
            void R(float r, float thick, float x, float y, float z, Color c, int seg = 20) => Mesh(new CylinderMesh { TopRadius = r, BottomRadius = r, Height = thick, RadialSegments = seg, Rings = 1 }, to * new Transform3D(Basis.FromEuler(new Vector3(Mathf.Pi / 2, 0, 0)), new Vector3(x, y, z)), c);
            Vector2[] Mouth(float grow) => [new(-1.75f - grow, 0), new(1.75f + grow, 0), new(1.62f + grow, 1.65f), new(0.95f + grow * 0.6f, 2.75f + grow), new(-0.95f - grow * 0.6f, 2.75f + grow), new(-1.62f - grow, 1.65f)];
            Mesh(Block(1.9f, Mouth(-0.12f)), to, white.Darkened(0.06f) with { A = 0.72f });
            Mesh(Block(0.5f, Mouth(0.06f)), to * new Transform3D(Basis.Identity, new Vector3(0, 0, 0.06f)), white with { A = 0.72f });
            Mesh(Block(0.06f, [new(-1.38f, 0), new(1.38f, 0), new(1.28f, 1.55f), new(0.78f, 2.42f), new(-0.78f, 2.42f), new(-1.28f, 1.55f)]), to * new Transform3D(Basis.Identity, new Vector3(0, 0, 0.09f)), f);
            // a lip round the mouth, so the recess reads as deep
            var lip = Mouth(-0.10f);
            for (int i = 1; i < lip.Length; i++) { Vector2 a = lip[i], b = lip[(i + 1) % lip.Length]; Beam(to * new Vector3(a.X, a.Y, 0.14f), to * new Vector3(b.X, b.Y, 0.14f), 0.24f, white); }
            foreach (float s in Sides)
            {
                Mesh(new BoxMesh { Size = new Vector3(0.36f, 1.35f, 0.04f) }, to * new Transform3D(Basis.Identity, new Vector3(s * 0.98f, 0.85f, 0.11f)), WorksBlack);
                Mesh(HazardBars(0.32f, 1.31f, 0.17f), to * new Transform3D(Basis.Identity, new Vector3(s * 0.98f, 0.85f, 0.135f)), ViewStyle.HullBand);
                B(0.12f, 0.24f, 0.10f, s * 0.68f, 1.45f, 0.18f, ViewStyle.HullBand);
            }
            B(1.42f, 2.06f, 0.10f, 0, 1.08f, 0.11f, steel.Darkened(0.25f));
            B(1.20f, 1.90f, 0.14f, 0, 1.02f, 0.13f, white.Darkened(0.03f));
            foreach (float y in new[] { 0.28f, 1.72f }) B(1.0f, 0.07f, 0.17f, 0, y, 0.13f, white.Darkened(0.2f));
            R(0.30f, 0.06f, 0, 1.02f, 0.21f, f); R(0.23f, 0.08f, 0, 1.02f, 0.21f, white.Darkened(0.15f)); R(0.07f, 0.14f, 0, 1.02f, 0.24f, f, 10);
            for (int i = 0; i < 3; i++) Mesh(new BoxMesh { Size = new Vector3(0.52f, 0.045f, 0.045f) }, to * new Transform3D(new Basis(Vector3.Back, i * Mathf.Pi / 3), new Vector3(0, 1.02f, 0.27f)), steel);
            B(0.8f, 0.16f, 0.22f, 0, 2.52f, 0.20f, f);
            Lamps.Add((new BoxMesh { Size = new Vector3(0.62f, 0.07f, 0.10f) }, new Transform3D(Turn, Vector3.Zero) * to * new Transform3D(Basis.Identity, new Vector3(0, 2.45f, 0.30f)), ViewStyle.Command.Flood));
            B(2.2f, 0.10f, 1.2f, 0, 0.05f, 0.75f, f);
            for (int i = 0; i < 5; i++) B(2.0f, 0.03f, 0.10f, 0, 0.105f, 0.35f + i * 0.2f, steel);
        }

        /// <summary>A radiator on two posts: heat pipes between a header and a foot rail.</summary>
        public void Radiator(Vector3 foot, float yawDeg, float wide, float tall)
        {
            var to = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), foot);
            void B(float sx, float sy, float sz, float x, float y, float z, Color c) => Mesh(new BoxMesh { Size = new Vector3(sx, sy, sz) }, to * new Transform3D(Basis.Identity, new Vector3(x, y, z)), c);
            const float up = 0.45f;
            B(wide - 0.1f, tall - 0.1f, 0.035f, 0, up + tall / 2, 0, new Color(0.84f, 0.83f, 0.80f, 0.7f));
            foreach (float s in Sides) B(0.08f, tall + up + 0.35f, 0.10f, s * wide / 2, (tall + up - 0.35f) / 2, 0, ViewStyle.HullFrame);
            foreach (float y in new[] { up, up + tall }) B(wide + 0.1f, 0.10f, 0.12f, 0, y, 0, ViewStyle.HullFrame);
            int ribs = Math.Max(3, (int)(wide / 0.24f));
            for (int i = 1; i < ribs; i++) B(0.035f, tall - 0.1f, 0.075f, -wide / 2 + wide * i / ribs, up + tall / 2, 0, ViewStyle.Kit.Steel);
            B(0.14f, 0.16f, 0.16f, wide / 2, up + tall, 0, ViewStyle.HullBand);
        }

        /// <summary>A vent stack with its cowl.</summary>
        public void Cowl(float x, float y, float z, float r, float tall)
        {
            Cyl(r * 1.35f, 0.16f, x, y + 0.02f, z, ViewStyle.HullFrame, seg: 14);
            Cyl(r, tall, x, y + tall / 2, z, ViewStyle.HullWhite, seg: 14);
            Cyl(r * 1.04f, 0.10f, x, y + tall * 0.62f, z, ViewStyle.HullBand, seg: 14);
            Cyl(r * 1.45f, r * 0.7f, x, y + tall + r * 0.55f, z, ViewStyle.HullFrame, topR: r * 0.5f, seg: 14);
        }

        /// <summary>A sun pipe's head: a ribbed glass dome on a white collar. It carries daylight down by day and shows the lit hall by night.</summary>
        public void SunPipe(float x, float y, float z, float r)
        {
            Mesh(Prism(10, false, (r * 1.45f, -0.3f), (r * 1.35f, 0.34f), (r * 1.1f, 0.50f), (0, 0.50f)), new Transform3D(Basis.Identity, new Vector3(x, y, z)), ViewStyle.HullWhite);
            Cyl(r * 1.08f, 0.10f, x, y + 0.53f, z, ViewStyle.HullFrame, seg: 20);
            Windows.Add((new SphereMesh { Radius = r, Height = r * 0.9f, IsHemisphere = true, RadialSegments = 20, Rings = 6 }, new Transform3D(Turn, Vector3.Zero) * new Transform3D(Basis.Identity, new Vector3(x, y + 0.55f, z)), ViewStyle.KitWindowGlass));
            for (int i = 0; i < 6; i++)
            {
                Vector3 o = Radial(i * 60f);
                Vector3 On(float t) => new Vector3(x, y + 0.56f, z) + o * r * 1.01f * Mathf.Cos(t) + Vector3.Up * r * 0.91f * Mathf.Sin(t);
                for (int k = 0; k < 3; k++) Beam(On(k * Mathf.Pi / 6), On((k + 1) * Mathf.Pi / 6), 0.05f, ViewStyle.HullFrame);
            }
            Cyl(r * 0.16f, 0.12f, x, y + 0.55f + r * 0.92f, z, ViewStyle.HullFrame, seg: 10);
        }
    }

    /// <summary>What shows of a buried home from outside: soil heaped higher than the cut edge of its deck, the way in, and what has to come up through the
    /// soil: vents, the radiators that shed its people's heat, sun pipes over the deep halls.</summary>
    private static void BuriedTop(KitParts p, float w, float d, int seats, float cover)
    {
        bool deep = cover >= 4, alongX = w >= d;
        float section = SectionM(cover), edge = deep ? section + 0.35f : 2.0f, cap = deep ? edge + 1.3f : 3.0f + Mathf.Min(0.6f, Mathf.Min(w, d) * 0.03f), toe = deep ? 2.0f : 1.3f;
        var flush = FlushOf(p.Variant);
        p.Roof.Add((SoilHeap(w, d, cap, edge, toe, flush), Transform3D.Identity, HullLook.Earthy(SoilCap)));
        float On(float x, float z) => SoilHigh(w, d, cap, edge, toe, x, z, flush);
        // clods and stones that rolled to the foot of the bank
        int stones = (int)(1.1f * (w + d));
        for (int i = 0; i < stones; i++)
        {
            float t = (i * 0.618f) % 1f * 2 * (w + d), off = toe * (0.55f + 0.75f * ((i * 0.377f) % 1f)), s = 0.10f + 0.20f * ((i * 0.731f) % 1f);
            var at = t < w ? new Vector2(t - w / 2, d / 2 + off) : t < w + d ? new Vector2(w / 2 + off, t - w - d / 2) : t < 2 * w + d ? new Vector2(t - w - d - w / 2, -d / 2 - off) : new Vector2(-w / 2 - off, t - 2 * w - d - d / 2);
            p.Stone(i, s * 0.8f, new Vector3(at.X, Mathf.Max(0, On(at.X, at.Y)), at.Y), HullLook.Dull(i % 3 == 0 ? new Color(0.44f, 0.34f, 0.28f) : new Color(0.52f, 0.37f, 0.28f)));
        }
        if (!deep)
        {
            // the vault and the storm bunker: the way in at one end, a look-out and a vent on the crown, radiators along one bank
            float end = -Mathf.Max(w, d) / 2 - 0.55f;
            p.Portal(alongX ? new Vector3(end, 0, 0) : new Vector3(0, 0, -end), alongX ? -90 : 0);
            Vector3 L(float a, float c) { var q = alongX ? new Vector3(a, 0, c) : new Vector3(c, 0, -a); return q with { Y = On(q.X, q.Z) }; }
            Vector3 eye = L(end + 2.6f, 0);
            p.Turned(0.95f, 0.5f, 0.9f, eye + Vector3.Up * 0.16f, 0, ViewStyle.HullWhite);
            p.Turned(0.66f, 0.42f, 0.62f, eye + Vector3.Up * 0.60f, 0, ViewStyle.HullWhite.Darkened(0.06f));
            p.Turned(0.70f, 0.14f, 0.66f, eye + Vector3.Up * 0.64f, 0, WorksBlack);
            p.Turned(0.74f, 0.07f, 0.70f, eye + Vector3.Up * 0.84f, 0, ViewStyle.HullFrame);
            float len = Mathf.Max(w, d);
            for (float a = end + 5.2f; a < len / 2 - 1.5f; a += 6f) { var v = L(a, 0.4f); p.Cowl(v.X, v.Y, v.Z, 0.20f, 1.0f); }
            // light wells: the glass that brings daylight down to the bunks
            for (int i = 0; i < 4 && seats > 0; i++) { var g = L(end + 5.2f + (len - 6.5f) * (i + 0.5f) / 4, Mathf.Min(w, d) * 0.20f); p.SunPipe(g.X, g.Y, g.Z, 0.5f); }
            int panels = seats == 0 ? 0 : Math.Clamp(seats / 6, 1, 5);
            for (int i = 0; i < panels; i++) { var r = L(-len / 2 + 5f + (len - 8f) * (i + 0.5f) / panels, -Mathf.Min(w, d) * 0.24f); p.Radiator(r, alongX ? 0 : 90, 2.6f, 1.0f); }
            return;
        }
        // the mined homes: the lift house, two ways in through the south bank clear of the docks, sun pipes in rows, radiators at the back
        float hx = -w * 0.30f, hz = -d * 0.27f, hy = On(hx, hz);
        var house = new Transform3D(Basis.Identity, new Vector3(hx, hy, hz));
        p.Mesh(Prism(8, false, (2.3f, -0.4f), (2.3f, 0.25f), (2.0f, 0.25f)), house, ViewStyle.HullFrame);
        p.Mesh(Prism(8, false, (2.0f, 0.2f), (2.0f, 1.9f), (1.6f, 2.35f), (0, 2.35f)), house, ViewStyle.HullWhite);
        p.Mesh(Prism(8, false, (2.0f, 1.42f), (2.05f, 1.44f), (2.05f, 1.62f), (2.0f, 1.64f)), house, p.Accent);
        p.Cyl(1.0f, 0.30f, hx, hy + 2.48f, hz, ViewStyle.HullFrame, seg: 18);
        p.Cyl(0.7f, 0.34f, hx, hy + 2.55f, hz, ViewStyle.Kit.Steel, seg: 18);
        p.Turned(1.05f, 1.6f, 0.10f, new Vector3(hx, hy + 1.0f, hz + 1.86f), 0, ViewStyle.HullFrame);
        p.Turned(0.85f, 1.45f, 0.14f, new Vector3(hx, hy + 0.95f, hz + 1.87f), 0, ViewStyle.HullWhite.Darkened(0.1f));
        foreach (float yaw in new[] { -45f, 45f })
        {
            Vector3 o = Radial(yaw) * 1.87f + new Vector3(hx, hy + 1.05f, hz);
            p.Turned(0.95f, 0.6f, 0.06f, o, yaw, ViewStyle.HullFrame);
            p.Windows.Add((new BoxMesh { Size = new Vector3(0.78f, 0.44f, 0.10f) }, new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), o), ViewStyle.KitWindowGlass));
        }
        p.Cyl(0.04f, 2.2f, hx + 0.5f, hy + 3.4f, hz - 0.3f, ViewStyle.Kit.Steel, seg: 6);
        p.Lamp(0.09f, hx + 0.5f, hy + 4.55f, hz - 0.3f, ViewStyle.Command.Beacon);
        foreach (float s in Sides) p.Portal(new Vector3(s * w * 0.27f, 0, d / 2 + 1.35f), 0);
        int cols = Math.Max(2, (int)Mathf.Round(w / 9f)), rows = Math.Max(2, (int)Mathf.Round(d / 11f));
        for (int i = 0; i < cols; i++)
            for (int j = 0; j < rows; j++)
            {
                float x = w * 0.72f * ((i + 0.5f) / cols - 0.5f), z = d * 0.56f * ((j + 0.5f) / rows - 0.35f);
                if (new Vector2(x - hx, z - hz).Length() < 4.2f) continue;
                p.SunPipe(x, On(x, z), z, (i + j) % 2 == 0 ? 1.15f : 0.85f);
            }
        int wings = Math.Clamp(seats / 14, 3, 9);
        for (int i = 0; i < wings; i++)
        {
            float x = Mathf.Lerp(-w * 0.12f, w * 0.42f, wings == 1 ? 0.5f : i / (wings - 1f)), z = -d * 0.36f;
            p.Radiator(new Vector3(x, On(x, z), z), 90, 3.0f, 1.3f);
        }
        for (int i = 0; i < 4; i++) { float x = -w * 0.36f + i * w * 0.24f, z = d * 0.40f; p.Cowl(x, On(x, z), z, 0.24f, 1.1f); }
    }

    // ---- tanks, air and stores -----------------------------------------------------------------------------------------------------------------------

    private static readonly SphereMesh TankBall = new() { Radius = 1f, Height = 2f, RadialSegments = 28, Rings = 14 };

    private sealed partial class KitParts
    {
        /// <summary>A ball of a tank in its steel cradle (docs/art-target/water_tank_farm.png): four legs braced to each other, bands round it, a hatch and valves on
        /// top. y is its middle.</summary>
        public void BallTank(float r, float x, float y, float z, float foot, Color stripe)
        {
            Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite;
            Mesh(TankBall, new Transform3D(Basis.FromScale(Vector3.One * r), new Vector3(x, y, z)), white);
            Cyl(r * 1.012f, r * 0.11f, x, y + r * 0.02f, z, stripe, seg: 28);
            foreach (float up in new[] { -0.075f, 0.115f }) Cyl(r * 1.02f, 0.025f, x, y + r * up, z, f, seg: 28);
            var tops = new Vector3[4]; var feet = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                Vector3 o = Radial(i * 90 + 45), c = new(x, 0, z);
                tops[i] = c + o * r * 1.0f + Vector3.Up * (y - r * 0.05f); feet[i] = c + o * r * 1.12f + Vector3.Up * foot;
                Beam(tops[i] + Vector3.Up * r * 0.12f, feet[i], 0.065f, f);
                Turned(0.18f, 0.04f, 0.18f, feet[i] + Vector3.Up * 0.02f, i * 90 + 45, steel);
                Turned(0.10f, 0.16f, 0.07f, tops[i] + Vector3.Up * r * 0.10f + o * 0.02f, i * 90 + 45, ViewStyle.HullBand);
            }
            for (int i = 0; i < 4; i++)
            {
                int n = (i + 1) % 4; float t = 0.45f;
                Beam(feet[i].Lerp(tops[i], t), feet[n].Lerp(tops[n], t), 0.04f, steel);
                Beam(feet[i].Lerp(tops[i], t), feet[n], 0.028f, steel);
                Beam(feet[n].Lerp(tops[n], t), feet[i], 0.028f, steel);
            }
            Cyl(r * 0.30f, 0.05f, x, y + r * 0.97f, z, f, seg: 18);
            Cyl(r * 0.24f, 0.10f, x, y + r * 1.02f, z, white, seg: 18);
            Cyl(r * 0.11f, 0.12f, x, y + r * 1.02f + 0.10f, z, f, seg: 12);
            for (int i = 0; i < 4; i++) { Vector3 o = Radial(i * 90) * r * 0.27f; Box(0.05f, 0.07f, 0.05f, x + o.X, y + r * 1.03f, z + o.Z, ViewStyle.HullBand); }
        }
    }

    /// <summary>The water tank farm (docs/art-target/water_tank_farm.png): four balls on one bed, the clean pair at the back and the dirty pair in front, joined over
    /// their tops, with a lit level gauge and the pump that serves them.</summary>
    private static void WaterTankFarm(KitParts p, float w, float d, float h)
    {
        Color f = ViewStyle.HullFrame, blue = WaterBlue, dirty = ViewStyle.Kit.DirtyWater, white = ViewStyle.HullWhite;
        float deck = p.Bed(w, d), r = d * 0.232f, x0 = -w / 2 + r * 1.12f, x1 = x0 + 2.22f * r, zf = d / 2 - r * 1.08f, mid = deck + r + 0.42f, top = mid + r * 1.02f + 0.16f;
        foreach (float x in new[] { x0, x1 }) { p.BallTank(r, x, mid, -zf, deck, blue); p.BallTank(r, x, mid, zf, deck, dirty); }
        // the lines over the tops, down to the pump at the east end
        float px = w / 2 - 0.38f;
        foreach (float s in Sides)
        {
            Color line = s < 0 ? blue : ViewStyle.Kit.Steel;
            float z = s * zf, over = top + 0.16f;
            p.Pipe(0.038f, line, new Vector3(x0, top, z), new Vector3(x0, over, z), new Vector3(px - 0.10f, over, z), new Vector3(px - 0.10f, deck + 0.75f, z * 0.45f));
            p.Pipe(0.038f, line, new Vector3(x1, top, z), new Vector3(x1, over, z));
            p.Cyl(0.07f, 0.03f, x1 + 0.28f, over + 0.07f, z, ViewStyle.HullBand, seg: 10);
            p.Pipe(0.045f, line, new Vector3(x0, mid - r, z), new Vector3(x0, deck + 0.12f, z), new Vector3(px - 0.28f, deck + 0.12f, z * 0.8f));
        }
        p.Case(0.56f, 0.86f, 0.95f, px, deck, 0, white, 0.05f);
        p.Louvres(0.34f, 3, px, deck + 0.16f, 0.485f);
        p.Box(0.05f, 0.95f, 0.14f, px + 0.27f, deck + 0.62f, 0.26f, f);
        p.LampBox(0.02f, 0.80f, 0.06f, px + 0.30f, deck + 0.62f, 0.26f, WaterGauge);
        p.Box(0.20f, 0.03f, 0.05f, px, deck + 0.62f, 0.49f, ViewStyle.HullBand);
        p.Cyl(0.13f, 0.30f, px, deck + 1.0f, -0.18f, blue, seg: 14);
        p.Cyl(0.15f, 0.05f, px, deck + 1.16f, -0.18f, f, seg: 14);
        p.Cyl(0.03f, 1.3f, px + 0.18f, deck + 1.3f, -0.36f, f, seg: 6);
        p.Lamp(0.04f, px + 0.18f, deck + 1.98f, -0.36f, ViewStyle.Command.Beacon);
    }

    /// <summary>The gas tank farm: pressure bottles racked two high in a frame, oxygen below in yellow, the buffer gas above in teal, every one with its valve on
    /// one manifold, and the regulator that feeds the base.</summary>
    private static void GasRack(KitParts p, float w, float d, float h)
    {
        var s = ViewStyle.AirLook;
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite;
        float deck = p.Bed(w, d), len = w - 1.45f, x0 = -w / 2 + 0.15f + len / 2, r = 0.30f, end = x0 + len / 2;
        int n = Math.Max(3, (int)((d - 0.3f) / 0.74f));
        float gap = (d - 0.35f) / n;
        for (int row = 0; row < 2; row++)
        {
            int count = n - row; float y = deck + 0.14f + r + row * 0.68f;
            for (int i = 0; i < count; i++)
            {
                float z = (i - (count - 1) / 2f) * gap;
                Color band = row == 0 ? s.OxygenBand : s.BufferBand;
                p.Cyl(r, len - 2 * r * 0.75f, x0, y, z, white, new Vector3(0, 0, 90), seg: 20);
                foreach (float e in Sides) p.Mesh(TankBall, new Transform3D(Basis.FromScale(new Vector3(r * 0.75f, r, r)), new Vector3(x0 + e * (len / 2 - r * 0.75f), y, z)), white);
                p.Cyl(r * 1.02f, 0.22f, x0 + len * 0.24f, y, z, band, new Vector3(0, 0, 90), seg: 20);
                p.Cyl(r * 1.02f, 0.06f, x0 + len * 0.24f - 0.22f, y, z, band, new Vector3(0, 0, 90), seg: 20);
                foreach (float e in new[] { -0.36f, 0.05f, 0.42f }) p.Cyl(r * 1.05f, 0.05f, x0 + len * e, y, z, f, new Vector3(0, 0, 90), seg: 20);
                p.Cyl(0.045f, 0.26f, end + 0.06f, y, z, steel, new Vector3(0, 0, 90), seg: 8);
                p.Cyl(0.08f, 0.025f, end + 0.09f, y + 0.12f, z, ViewStyle.HullBand, seg: 10);
                p.Cyl(0.018f, 0.14f, end + 0.09f, y + 0.05f, z, steel, seg: 6);
            }
            p.Cyl(0.055f, count * gap - gap * 0.5f, end + 0.2f, y, 0, row == 0 ? s.OxygenBand : s.BufferBand, new Vector3(90, 0, 0), seg: 10);
            // the shelf each row lies on
            foreach (float e in new[] { -0.36f, 0.05f, 0.42f }) p.Box(0.10f, 0.08f, d - 0.3f, x0 + len * e, y - r - 0.05f, 0, f);
        }
        float tall = 1.72f;
        foreach (float e in new[] { -0.36f, 0.42f })
        {
            foreach (float z in Sides) p.Box(0.09f, tall, 0.09f, x0 + len * e, deck + tall / 2, z * (d / 2 - 0.14f), f);
            p.Box(0.09f, 0.09f, d - 0.2f, x0 + len * e, deck + tall, 0, f);
        }
        foreach (float z in Sides) { p.Box(len * 0.78f, 0.08f, 0.08f, x0 + len * 0.03f, deck + tall, z * (d / 2 - 0.14f), f); p.Beam(new Vector3(x0 - len * 0.36f, deck + 0.1f, z * (d / 2 - 0.14f)), new Vector3(x0 + len * 0.42f, deck + tall - 0.1f, z * (d / 2 - 0.14f)), 0.035f, steel); }
        // the regulator at the east end: its cabinet, two dials, the feeds in and the line out
        float rx = w / 2 - 0.42f;
        p.Case(0.62f, 1.15f, 0.95f, rx, deck, 0, white, 0.05f);
        p.Hazard(0.4f, 0.17f, new Vector3(rx, deck + 0.24f, 0.49f));
        foreach (float e in Sides) { p.Cyl(0.10f, 0.05f, rx + e * 0.13f, deck + 0.78f, 0.48f, f, new Vector3(90, 0, 0), seg: 14); p.Cyl(0.08f, 0.06f, rx + e * 0.13f, deck + 0.78f, 0.485f, white, new Vector3(90, 0, 0), seg: 14); }
        p.Pipe(0.045f, s.OxygenBand, new Vector3(end + 0.2f, deck + 0.44f, 0.5f), new Vector3(rx - 0.1f, deck + 0.44f, 0.72f), new Vector3(rx, deck + 0.44f, 0.72f), new Vector3(rx, deck + 0.44f, 0.46f));
        p.Pipe(0.045f, s.BufferBand, new Vector3(end + 0.2f, deck + 1.12f, -0.2f), new Vector3(rx, deck + 1.32f, -0.2f), new Vector3(rx, deck + 1.14f, -0.2f));
        p.Lamp(0.035f, rx + 0.2f, deck + 1.0f, 0.49f, ViewStyle.ReactorLook.Lamp[2]);
        p.LightMast(-w / 2 + 0.1f, -d / 2 + 0.1f, 2.5f, 0, 0);
    }

    /// <summary>The battery bank: a white case on its bed with the front of it open on the cells, racked three by three between copper bars, each with its own light;
    /// a panel with the breaker beside them, cooling fins and a fan on the roof, the heavy orange leads at the west end.</summary>
    private static void BatteryBank(KitParts p, float w, float d, float h)
    {
        var b = ViewStyle.BatteryLook;
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite;
        float deck = p.Bed(w, d), cw = w - 0.72f, cd = d - 0.75f, high = 1.35f, cx = 0.12f, cz = -0.12f, face = cz + cd / 2, left = cx - cw / 2;
        p.Case(cw, high, cd, cx, deck, cz, white, 0.09f);
        // the open bay
        float bw = cw * 0.60f, bx = left + 0.13f + bw / 2, by = deck + 0.66f, bh = 1.02f;
        p.Box(bw + 0.08f, bh + 0.08f, 0.05f, bx, by, face, f);
        p.Box(bw, bh, 0.06f, bx, by, face + 0.002f, WorksBlack);
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                float x = bx + (i - 1) * bw / 3, y = by + (j - 1) * bh / 3, mw = bw / 3 - 0.07f, mh = bh / 3 - 0.08f;
                p.Box(mw, mh, 0.14f, x, y, face + 0.02f, b.Unit.Lightened(((i + j) % 2) * 0.10f));
                p.Box(mw - 0.05f, 0.03f, 0.15f, x, y - mh * 0.28f, face + 0.025f, f);
                foreach (float e in Sides) p.Box(0.05f, 0.05f, 0.05f, x + e * mw * 0.32f, y + mh * 0.30f, face + 0.10f, e < 0 ? b.HighVolt : b.Copper);
                p.LampBox(0.035f, 0.035f, 0.02f, x + mw * 0.05f, y + mh * 0.05f, face + 0.095f, ViewStyle.ReactorLook.Lamp[2]);
            }
        for (int j = 0; j < 3; j++) p.Box(bw - 0.1f, 0.022f, 0.022f, bx, by + (j - 1) * bh / 3 + (bh / 3 - 0.08f) * 0.30f, face + 0.135f, b.Copper);
        // the panel: a charge screen, the breaker and its plate
        float sx = left + cw - 0.13f - cw * 0.155f;
        p.Box(0.42f, 0.32f, 0.04f, sx, deck + 1.02f, face + 0.005f, f);
        p.Box(0.36f, 0.26f, 0.05f, sx, deck + 1.02f, face + 0.007f, new Color(0.24f, 0.16f, 0.20f, HullLook.Screen));
        p.Box(0.20f, 0.26f, 0.09f, sx, deck + 0.64f, face + 0.02f, b.Unit);
        p.Box(0.05f, 0.17f, 0.07f, sx, deck + 0.67f, face + 0.08f, new Color(0.80f, 0.10f, 0.08f));
        p.Hazard(0.42f, 0.20f, new Vector3(sx, deck + 0.28f, face + 0.012f));
        // the roof: fins between two rails, a fan at the east end
        float roof = deck + high, fw = cw - 0.95f;
        for (int i = 0; i < 13; i++) p.Box(0.028f, 0.24f, cd - 0.24f, left + 0.16f + fw * i / 12f, roof + 0.13f, cz, b.Fin.Lightened(0.10f));
        foreach (float e in Sides) p.Box(fw + 0.08f, 0.07f, 0.05f, left + 0.16f + fw / 2, roof + 0.05f, cz + e * (cd / 2 - 0.10f), steel);
        float fx = left + cw - 0.42f;
        p.Cyl(0.32f, 0.12f, fx, roof + 0.06f, cz, f, seg: 22); p.Cyl(0.27f, 0.03f, fx, roof + 0.12f, cz, WorksBlack, seg: 22);
        for (int i = 0; i < 3; i++) p.Turned(0.52f, 0.02f, 0.045f, new Vector3(fx, roof + 0.14f, cz), i * 60, steel);
        p.Cyl(0.07f, 0.05f, fx, roof + 0.15f, cz, ViewStyle.HullBand, seg: 10);
        // the leads: three heavy ones out of the west end into the ground box
        p.Box(0.30f, 0.34f, 0.8f, -w / 2 + 0.2f, deck + 0.17f, cz, b.Unit);
        p.Box(0.32f, 0.05f, 0.82f, -w / 2 + 0.2f, deck + 0.35f, cz, f);
        for (int i = -1; i <= 1; i++) p.Pipe(0.045f, b.HighVolt, new Vector3(left + 0.02f, deck + 0.98f, cz + i * 0.2f), new Vector3(-w / 2 + 0.2f, deck + 0.98f, cz + i * 0.2f), new Vector3(-w / 2 + 0.2f, deck + 0.38f, cz + i * 0.2f));
        // two crates of spare cells' tools on the bed's front edge
        p.Box(0.5f, 0.2f, 0.26f, w / 2 - 0.5f, deck + 0.1f, d / 2 - 0.24f, b.Unit.Darkened(0.3f)); p.Box(0.52f, 0.04f, 0.28f, w / 2 - 0.5f, deck + 0.2f, d / 2 - 0.24f, ViewStyle.HullBand);
    }

    /// <summary>The amine scrubber (docs/art-target/co2_scrubber.png): a tall white cabinet with a grille, two filter drawers and a fat bent duct on top, one amine bed
    /// standing beside it and the vent that lets the captured CO2 go.</summary>
    private static void AmineScrubber(KitParts p, float w, float d, float h)
    {
        var s = ViewStyle.AirLook;
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        float deck = p.Bed(w, d), cw = 1.12f, cd = 1.12f, high = 2.0f, cx = -w / 2 + 0.70f, cz = -0.12f, face = cz + cd / 2;
        p.Case(cw, high, cd, cx, deck, cz, white, 0.08f);
        p.Box(cw + 0.05f, 0.10f, cd + 0.05f, cx, deck + high + 0.02f, cz, white.Darkened(0.05f));
        // the front: the grille, the two drawers and their handles, a barred corner and a green light
        p.Box(0.78f, 0.80f, 0.04f, cx - 0.06f, deck + 1.40f, face, f);
        p.Box(0.70f, 0.72f, 0.05f, cx - 0.06f, deck + 1.40f, face + 0.002f, WorksBlack);
        for (int i = 0; i < 9; i++) p.Box(0.70f, 0.035f, 0.05f, cx - 0.06f, deck + 1.09f + i * 0.078f, face + 0.02f, steel, new Vector3(28, 0, 0));
        foreach (float y in new[] { 0.72f, 0.36f })
        {
            p.Box(0.74f, 0.30f, 0.06f, cx - 0.06f, deck + y, face + 0.005f, f);
            p.Box(0.67f, 0.24f, 0.09f, cx - 0.06f, deck + y, face + 0.01f, white.Darkened(0.08f));
            p.Box(0.36f, 0.055f, 0.06f, cx - 0.06f, deck + y + 0.02f, face + 0.08f, clip);
        }
        p.Hazard(0.13f, 0.62f, new Vector3(cx + 0.43f, deck + 0.54f, face + 0.012f));
        p.Lamp(0.045f, cx + 0.43f, deck + 1.72f, face + 0.03f, ViewStyle.ReactorLook.Lamp[2]);
        p.Louvres(0.6f, 6, cx - cw / 2 - 0.005f, deck + 1.15f, cz, west: true);
        // the duct: out of the roof, over, its open end looking east
        float top = deck + high + 0.05f;
        p.Cyl(0.36f, 0.10f, cx, top + 0.03f, cz, f, seg: 22);
        p.Bend(0.25f, new Vector3(cx, top, cz), 0.34f, 65, 100, steel);
        p.Cyl(0.27f, 0.06f, cx, top + 0.24f, cz, f, seg: 22);
        // the bed of amine beside it, its lines, and the vent
        float bx = w / 2 - 0.36f;
        p.Tank(0.27f, 1.15f, bx, deck, -0.32f, white, s.OxygenBand);
        p.Pipe(0.045f, steel, new Vector3(bx, deck + 1.36f, -0.32f), new Vector3(bx, deck + 1.52f, -0.32f), new Vector3(cx + cw / 2 - 0.02f, deck + 1.52f, -0.32f));
        p.Pipe(0.045f, clip, new Vector3(bx, deck + 0.14f, -0.05f), new Vector3(bx, deck + 0.14f, 0.12f), new Vector3(cx + cw / 2 - 0.02f, deck + 0.30f, 0.12f));
        p.Case(0.42f, 0.5f, 0.42f, bx, deck, 0.52f, s.Machine, 0.045f);
        p.Cyl(0.14f, 0.04f, bx, deck + 0.52f, 0.52f, f, seg: 16);
        float vx = w / 2 - 0.12f, vz = -d / 2 + 0.16f, vent = deck + 2.35f;
        p.Cyl(0.055f, vent - deck, vx, (vent + deck) / 2, vz, steel, seg: 10);
        p.Cyl(0.062f, 0.12f, vx, vent - 0.3f, vz, s.CoBand, seg: 10);
        p.Cyl(0.11f, 0.09f, vx, vent + 0.08f, vz, f, topR: 0.03f, seg: 12);
        p.Vent(vx, vent + 0.12f, vz, 0.05f);
    }

    /// <summary>The algae tanks: glass columns of green culture standing in a white frame, lit from inside while they run, air bubbled up from below; the harvest pump
    /// and its drum at one end.</summary>
    private static void AlgaeTubes(KitParts p, float w, float d, float h)
    {
        var s = ViewStyle.AirLook;
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite;
        float deck = p.Bed(w, d), x0 = -w / 2 + 1.12f, x1 = w / 2 - 0.12f, len = x1 - x0, mx = (x0 + x1) / 2, foot = deck + 0.34f, tall = 1.45f, r = 0.19f;
        foreach (float z in Sides)
        {
            float cz = z * (d / 2 - 0.62f);
            p.Case(len, 0.34f, 0.62f, mx, deck, cz, white, 0.05f);
            p.Case(len, 0.26f, 0.62f, mx, foot + tall, cz, white, 0.05f);
            p.Box(len + 0.02f, 0.07f, 0.64f, mx, foot + tall + 0.13f, cz, p.Accent);
            int n = Math.Max(3, (int)(len / 0.52f));
            for (int i = 0; i < n; i++)
            {
                float x = x0 + len * (i + 0.5f) / n;
                p.Lamps.Add((new CylinderMesh { TopRadius = r * 0.80f, BottomRadius = r * 0.80f, Height = tall, RadialSegments = 14, Rings = 1 }, new Transform3D(Basis.Identity, new Vector3(x, foot + tall / 2, cz)), new Color(0.10f, 0.46f, 0.16f)));
                foreach (float a in new[] { 45f, 135f, 225f, 315f }) { Vector3 o = Radial(a) * r; p.Cyl(0.016f, tall, x + o.X, foot + tall / 2, cz + o.Z, steel, seg: 5); }
                foreach (float t in new[] { 0.03f, 0.5f, 0.97f }) p.Cyl(r * 1.02f, 0.045f, x, foot + tall * t, cz, f, seg: 16);
            }
            foreach (float e in new[] { x0 + 0.03f, x1 - 0.03f }) p.Box(0.07f, tall, 0.07f, e, foot + tall / 2, cz + z * 0.26f, f);
            // the gas off the tops
            p.Cyl(0.055f, len - 0.2f, mx, foot + tall + 0.36f, cz, steel, new Vector3(0, 0, 90), seg: 10);
            for (int i = 0; i < n; i++) p.Cyl(0.03f, 0.14f, x0 + len * (i + 0.5f) / n, foot + tall + 0.30f, cz, steel, seg: 6);
        }
        // the walkway between the two rows and the lines that cross it
        for (int i = 0; i < 8; i++) p.Box(0.05f, 0.02f, d - 2.5f, x0 + len * (i + 0.5f) / 8, deck + 0.02f, 0, steel);
        p.Pipe(0.055f, steel, new Vector3(x0 + 0.05f, foot + tall + 0.36f, -(d / 2 - 0.62f)), new Vector3(x0 - 0.22f, foot + tall + 0.36f, -(d / 2 - 0.62f)), new Vector3(x0 - 0.22f, foot + tall + 0.36f, d / 2 - 0.62f), new Vector3(x0 + 0.05f, foot + tall + 0.36f, d / 2 - 0.62f));
        // the west end: the harvest drum, the pump, the oxygen vent
        float hx = -w / 2 + 0.48f;
        p.Tank(0.30f, 0.95f, hx, deck, -d / 2 + 0.62f, white, FoodCultureLit.Darkened(0.35f));
        p.Case(0.60f, 0.75f, 0.72f, hx, deck, d / 2 - 0.70f, white, 0.05f);
        p.Box(0.36f, 0.22f, 0.03f, hx, deck + 0.50f, d / 2 - 0.335f, new Color(0.52f, 0.16f, 0.20f, HullLook.Screen));
        p.Louvres(0.36f, 3, hx, deck + 0.16f, d / 2 - 0.335f);
        p.Pipe(0.045f, FoodCultureLit.Darkened(0.45f), new Vector3(hx, deck + 0.30f, -d / 2 + 0.92f), new Vector3(hx, deck + 0.30f, 0), new Vector3(hx, deck + 0.30f, d / 2 - 1.06f));
        p.Pipe(0.045f, FoodCultureLit.Darkened(0.45f), new Vector3(hx + 0.30f, deck + 0.18f, d / 2 - 0.62f), new Vector3(x0 + 0.02f, deck + 0.18f, d / 2 - 0.62f));
        float vent = foot + tall + 0.95f;
        p.Cyl(0.05f, vent - deck, x0 - 0.22f, (vent + deck) / 2, 0, steel, seg: 10);
        p.Cyl(0.056f, 0.12f, x0 - 0.22f, vent - 0.25f, 0, s.OxygenBand, seg: 10);
        p.Cyl(0.10f, 0.08f, x0 - 0.22f, vent + 0.07f, 0, f, topR: 0.03f, seg: 12);
        p.Vent(x0 - 0.22f, vent + 0.11f, 0, 0.05f);
        p.LightMast(w / 2 - 0.06f, -d / 2 + 0.06f, 3.0f, 0, 0);
    }

    // ---- the Earth-kit inflatable and the passages ------------------------------------------------------------------------------------------------

    /// <summary>The inflatable's shell: cloth bulging between webbing straps and hoops, a hard end cap with its hatch, and on the ground the ring it is pegged
    /// to, its air pack and its bottles.</summary>
    private static void InflatableShell(KitParts p, float r, float top)
    {
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand, steel = ViewStyle.Kit.Steel, cloth = ViewStyle.Hab.Fabric, web = ViewStyle.Hab.Strap;
        const int lobes = 3, straps = 16;
        float from = KitWallM, tall = top - from, cap = r * 0.46f, crown = top + 0.52f;
        p.Layer = KitParts.Layers.Roof;
        var line = new List<(float R, float Y)>();
        for (int i = 0; i < lobes; i++)
            for (int k = 0; k <= 6; k++)
                if (k > 0 || i == 0) line.Add((r - 0.04f + 0.17f * Mathf.Sin(Mathf.Pi * k / 6f), from + tall * (i + k / 6f) / lobes));
        for (int k = 1; k <= 6; k++) { float t = k / 6f * Mathf.Pi / 2; line.Add((cap + (r - 0.04f - cap) * Mathf.Cos(t), top + (crown - top) * Mathf.Sin(t))); }
        p.Mesh(Lathe(line, 0, 360, 48), Transform3D.Identity, cloth);
        // the webbing: up the side and over the shoulder to the cap; every fourth one is a cargo strap with its buckle
        for (int i = 0; i < straps; i++)
        {
            Vector3 o = Radial((i + 0.5f) * 360f / straps); bool cargo = i % 4 == 0;
            for (int k = 0; k + 1 < line.Count; k++)
            {
                Vector3 a = o * (line[k].R + 0.012f) + Vector3.Up * line[k].Y, b = o * (line[k + 1].R + 0.012f) + Vector3.Up * line[k + 1].Y, run = b - a, side = Vector3.Up.Cross(o), up = run.Normalized();
                p.Mesh(new BoxMesh { Size = new Vector3(cargo ? 0.20f : 0.10f, run.Length() + 0.03f, 0.035f) }, new Transform3D(new Basis(side, up, side.Cross(up)), (a + b) / 2), cargo ? clip : web);
            }
            if (cargo) p.Turned(0.28f, 0.20f, 0.07f, o * (r + 0.02f) + Vector3.Up * (from + tall / lobes), (i + 0.5f) * 360f / straps, f);
        }
        for (int i = 0; i <= lobes; i++) p.Cyl(r + 0.02f, i == 0 ? 0.14f : 0.09f, 0, from + tall * i / lobes, 0, i == 0 ? f : web.Darkened(0.25f), seg: 40);
        // the hard cap
        p.Mesh(Prism(12, false, (cap + 0.12f, crown - 0.10f), (cap + 0.12f, crown + 0.08f), (cap, crown + 0.16f), (0, crown + 0.16f)), Transform3D.Identity, white);
        p.Mesh(Prism(12, false, (cap + 0.15f, crown - 0.06f), (cap + 0.15f, crown + 0.03f), (cap + 0.05f, crown + 0.03f)), Transform3D.Identity, p.Accent);
        p.Cyl(0.72f, 0.10f, 0, crown + 0.18f, 0, f, seg: 24);
        p.Cyl(0.60f, 0.14f, 0, crown + 0.19f, 0, white.Darkened(0.08f), seg: 24);
        p.Cyl(0.26f, 0.06f, 0, crown + 0.28f, 0, steel, seg: 16);
        foreach (float yaw in new[] { 60f, 180f, 300f })
        {
            Vector3 o = Radial(yaw) * (cap - 0.42f);
            p.Turned(0.42f, 0.12f, 0.30f, o + Vector3.Up * (crown + 0.21f), yaw, yaw == 180f ? f : white.Darkened(0.12f));
        }
        // round ports in the upper two lobes, each in a bolted ring
        for (int i = 0; i < 8; i++)
        {
            float yaw = i * 45f, y = from + tall * (i % 2 == 0 ? 2.5f : 1.5f) / lobes; Vector3 o = Radial(yaw);
            var face = new Basis(new Quaternion(Vector3.Up, o));
            p.Mesh(new CylinderMesh { TopRadius = 0.38f, BottomRadius = 0.42f, Height = 0.16f, RadialSegments = 22, Rings = 1 }, new Transform3D(face, o * (r + 0.13f) + Vector3.Up * y), f);
            p.Mesh(new CylinderMesh { TopRadius = 0.31f, BottomRadius = 0.31f, Height = 0.18f, RadialSegments = 22, Rings = 1 }, new Transform3D(face, o * (r + 0.14f) + Vector3.Up * y), white);
            p.Windows.Add((new CylinderMesh { TopRadius = 0.23f, BottomRadius = 0.23f, Height = 0.20f, RadialSegments = 20, Rings = 1 }, new Transform3D(p.Turn, Vector3.Zero) * new Transform3D(face, o * (r + 0.145f) + Vector3.Up * y), ViewStyle.KitWindowGlass));
        }
        // the ground ring, pegged down under the straps
        p.Layer = KitParts.Layers.Body;
        p.Mesh(Prism(40, false, (r + 0.18f, 0), (r + 0.18f, 0.12f), (r - 0.02f, 0.12f)), Transform3D.Identity, f);   // a ring, not a plate: the floor lies inside it
        for (int i = 0; i < straps / 2; i++)
        {
            float yaw = (2 * i + 0.5f) * 360f / straps; Vector3 o = Radial(yaw);
            p.Turned(0.42f, 0.10f, 0.52f, o * (r + 0.36f) + Vector3.Up * 0.06f, yaw, steel);
            p.Turned(0.20f, 0.22f, 0.24f, o * (r + 0.26f) + Vector3.Up * 0.16f, yaw, clip);
            p.Cyl(0.05f, 0.22f, o.X * (r + 0.48f), 0.16f, o.Z * (r + 0.48f), f, seg: 8);
        }
        // two corners outside the drum: the air pack with its hose, and the bottles that blew it up
        float q = (r + 0.7f) * 0.79f;
        Vector3 pack = new(-q, 0, q);
        p.Turned(1.35f, 0.10f, 0.95f, pack + Vector3.Up * 0.05f, -45, f);
        p.Turned(1.2f, 0.95f, 0.8f, pack + Vector3.Up * 0.57f, -45, white);
        p.Turned(1.24f, 0.10f, 0.84f, pack + Vector3.Up * 1.07f, -45, f);
        p.Turned(1.22f, 0.09f, 0.82f, pack + Vector3.Up * 0.80f, -45, p.Accent);
        Vector3 fore = Radial(-45);
        for (int i = 0; i < 4; i++) p.Turned(0.55f, 0.035f, 0.05f, pack + fore * 0.41f + Radial(45) * 0.22f + Vector3.Up * (0.30f + i * 0.10f), -45, WorksBlack);
        p.Hazard(0.34f, 0.2f, pack + fore * 0.41f - Radial(45) * 0.32f + Vector3.Up * 0.42f, -45);
        p.Lamp(0.04f, pack.X + fore.X * 0.42f, 0.95f, pack.Z + fore.Z * 0.42f, ViewStyle.ReactorLook.Lamp[2]);
        p.Pipe(0.10f, steel, pack - fore * 0.2f + Vector3.Up * 1.1f, pack - fore * 0.25f + Vector3.Up * 1.35f, pack - fore * 0.95f + Vector3.Up * 0.75f);
        Vector3 rack = new(q, 0, -q), run2 = Radial(45);
        p.Turned(1.5f, 0.10f, 0.6f, rack + Vector3.Up * 0.05f, 135, f);
        for (int i = -1; i <= 1; i++)
        {
            Vector3 b = rack + run2 * i * 0.46f;
            p.Cyl(0.19f, 1.0f, b.X, 0.6f, b.Z, i == 0 ? clip : white, seg: 14);
            p.Ball(0.19f, b.X, 1.1f, b.Z, i == 0 ? clip : white, half: true);
            p.Cyl(0.06f, 0.14f, b.X, 1.33f, b.Z, steel, seg: 8);
        }
        p.Turned(1.5f, 0.08f, 0.45f, rack + Vector3.Up * 0.82f, 135, f);
    }

    /// <summary>The surface passage (after docs/art-target/pressure_shell.png): cloth bulging between hard hoops, a bolted flange at each end, orange straps,
    /// a port a side, the cable tray along its crown.</summary>
    private static void PassageTube(KitParts p, float length, float span, bool alongX)
    {
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand, steel = ViewStyle.Kit.Steel;
        if (!alongX) p.Turn = new Basis(Vector3.Up, Mathf.Pi / 2);
        float r = span / 2 - 0.27f, y = r + 0.02f, x0 = -length / 2;
        int bays = Math.Max(2, (int)Mathf.Round(length / 1.25f));
        float bay = length / bays;
        var line = new List<(float R, float Y)>();
        for (int i = 0; i < bays; i++)
            for (int k = 0; k <= 5; k++)
                if (k > 0 || i == 0) line.Add((r - 0.03f + 0.10f * Mathf.Sin(Mathf.Pi * k / 5f), x0 + bay * (i + k / 5f)));
        var lie = new Transform3D(new Basis(Vector3.Back, -Mathf.Pi / 2), new Vector3(0, y, 0));   // the lathe's upright laid along x
        p.Mesh(Lathe(line, 0, 360, 30), lie, ViewStyle.Hab.Fabric);
        var over = new Vector3(0, 0, 90);
        for (int i = 0; i <= bays; i++)
        {
            float x = x0 + bay * i; bool end = i == 0 || i == bays;
            if (end)
            {
                // the flange: a hard white collar, a dark joint, bolts round it
                float s = i == 0 ? 1 : -1;
                p.Cyl(r + 0.13f, 0.24f, x + s * 0.20f, y, 0, white, over, seg: 24);
                p.Cyl(r + 0.17f, 0.10f, x + s * 0.05f, y, 0, f, over, seg: 24);
                for (int b = 0; b < 10; b++) { float a = Mathf.Tau * (b + 0.5f) / 10; if (Mathf.Sin(a) > -0.6f) p.Box(0.16f, 0.09f, 0.09f, x + s * 0.33f, y + Mathf.Sin(a) * (r + 0.09f), Mathf.Cos(a) * (r + 0.09f), b % 5 == 1 ? clip : steel, new Vector3(-Mathf.RadToDeg(a), 0, 0)); }
            }
            else p.Cyl(r + 0.06f, 0.10f, x, y, 0, i == bays / 2 ? p.Accent : f, over, seg: 24);
        }
        // an orange strap round the outer bays, buckled on the south side
        foreach (float s in Sides)
        {
            float x = s * (length / 2 - bay * 0.62f);
            p.Cyl(r + 0.095f, 0.15f, x, y, 0, clip, over, seg: 30);
            foreach (float z in Sides) p.Box(0.24f, 0.22f, 0.07f, x, y + 0.12f, z * (r + 0.10f), f);
        }
        // the ports and the tray
        foreach (float s in Sides)
            for (int i = 1; i < bays - 1; i++)
            {
                float x = x0 + bay * (i + 0.5f);
                p.Cyl(0.27f, 0.10f, x, y + 0.24f, s * (r + 0.05f), f, new Vector3(90, 0, 0), seg: 18);
                p.Cyl(0.21f, 0.12f, x, y + 0.24f, s * (r + 0.055f), white, new Vector3(90, 0, 0), seg: 18);
                p.Windows.Add((new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.15f, Height = 0.14f, RadialSegments = 16, Rings = 1 }, new Transform3D(p.Turn, Vector3.Zero) * new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2), new Vector3(x, y + 0.24f, s * (r + 0.06f))), ViewStyle.KitWindowGlass));
            }
        p.Box(length - 0.7f, 0.06f, 0.30f, 0, y + r + 0.13f, 0, f);
        foreach (float z in Sides) p.Cyl(0.035f, length - 0.5f, 0, y + r + 0.19f, z * 0.07f, z > 0 ? WorksBlack : ViewStyle.ReactorLook.HighVolt, over, seg: 8);
    }

    /// <summary>The buried passage: soil heaped over a brick culvert, a brick arch showing at each end, a vent on the crown.</summary>
    private static void PassageBerm(KitParts p, float w, float d)
    {
        const float high = 2.5f, edge = 2.05f, toe = 1.15f;
        bool alongX = w >= d;
        float length = Mathf.Max(w, d), span = Mathf.Min(w, d);
        p.Mesh(SoilHeap(w, d, high, edge, toe), Transform3D.Identity, HullLook.Earthy(SoilCap));
        float On(float x, float z) => SoilHigh(w, d, high, edge, toe, x, z);
        for (int i = 0; i < 14; i++)
        {
            float t = (i * 0.618f) % 1f, s = 0.09f + 0.17f * ((i * 0.731f) % 1f), a = (t - 0.5f) * length, c = (i % 2 == 0 ? 1 : -1) * (span / 2 + toe * (0.5f + 0.7f * ((i * 0.377f) % 1f)));
            float x = alongX ? a : c, z = alongX ? c : a;
            p.Box(s * 1.3f, s, s * 1.1f, x, Mathf.Max(0, On(x, z)) + s * 0.25f, z, HullLook.Dull(i % 3 == 0 ? new Color(0.36f, 0.26f, 0.21f) : new Color(0.50f, 0.31f, 0.21f)), new Vector3(i * 37, i * 61, i * 23));
        }
        if (!alongX) p.Turn = new Basis(Vector3.Up, Mathf.Pi / 2);
        // the arches: voussoirs side by side, a lintel stone at the crown
        float ar = span / 2 + 0.12f, foot = 1.35f;
        foreach (float s in Sides)
        {
            float x = s * (length / 2 - 0.22f);
            for (int i = 0; i < 11; i++)
            {
                float a = Mathf.Pi * (i + 0.5f) / 11;
                p.Box(0.46f, i == 5 ? 0.50f : 0.40f, 2 * ar * Mathf.Sin(Mathf.Pi / 22) + 0.01f, x, foot + ar * Mathf.Sin(a), ar * Mathf.Cos(a), i == 5 ? ViewStyle.Kit.Brick.Lightened(0.25f) : ViewStyle.Kit.Brick.Darkened((i * 3 % 4) * 0.06f), new Vector3(90 - Mathf.RadToDeg(a), 0, 0));
            }
            foreach (float z in Sides)
                for (int i = 0; i < 4; i++) p.Box(0.46f, foot / 4 - 0.02f, 0.40f, x, foot * (i + 0.5f) / 4, z * ar, ViewStyle.Kit.Brick.Darkened((i * 3 % 4) * 0.06f));
        }
        foreach (float s in Sides) p.Box(0.05f, 0.16f, 0.34f, s * (length / 2 + 0.02f), foot + ar, 0, p.Accent);   // the category's plate on the keystone
        p.Cowl(0, high - 0.12f, 0, 0.17f, 0.62f);
    }
}
