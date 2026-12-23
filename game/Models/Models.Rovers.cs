namespace MarsColony.View.Models;

/// <summary>
/// The rovers, worked out from a vehicle's size and abilities (data/vehicles.json), so a new kind needs no model of its own: a frame hung on
/// rocker arms and springs, an open cab with a cage or a closed cabin, what stands on the deck behind it, a blade, a trailer. The look is the
/// painted one (docs/art-target/rover.png): bolted pale plate, dark running gear, orange where somebody has to find a handle. A rover is one
/// mesh and its lamps; the wheels are apart, because they turn (VehicleLayer).
/// </summary>
public static partial class Models
{
    /// <summary>What a rover is made from. x runs to the nose, y up, z to its right, the origin on the ground under its middle.</summary>
    public readonly record struct RoverForm(float LengthM, float WidthM, int Seats, bool Cabin, bool Blade, bool Radar, bool Trailer, float TowGapM, float TrailerM);

    public sealed class RoverModel
    {
        public required ArrayMesh Body, Lamps;
        public required float WheelR;
        public required List<Vector3> Wheels;      // their middles; the last TrailerWheels of them in the trailer's own frame
        public required List<(Vector3 Arm, Vector3 Spring)> Legs;   // what each of its own wheels hangs on: where the arm turns, where the spring's top is bolted
        public ArrayMesh? Trailer;                 // on its own, its origin on the ground under the eye it is towed by
        public Vector3 Eye;                        // where that eye is on the rover
        public int TrailerWheels;
        public required List<Vector3> Seats;       // where the feet of whoever sits there are, the driver's first
        public Vector3 Load;                       // the middle of the trailer's floor, in its frame
        public Vector2 LoadM;                      // and its size inside
    }

    static readonly Dictionary<RoverForm, RoverModel> s_rovers = new();
    static readonly Dictionary<(string, float), ArrayMesh> s_gear = new();
    public const float WheelWideM = 0.34f;

    static readonly Color RvPlate = new(0.80f, 0.78f, 0.73f), RvPlateDim = new(0.66f, 0.64f, 0.60f), RvFrame = new(0.19f, 0.19f, 0.20f), RvSteel = new(0.47f, 0.46f, 0.45f), RvOrange = new(0.84f, 0.37f, 0.09f),
        RvGlass = new(0.045f, 0.075f, 0.10f, HullLook.Glass), RvTyre = new(0.10f, 0.095f, 0.09f, HullLook.Matte), RvSeat = new(0.13f, 0.13f, 0.14f, HullLook.Matte), RvCan = new(0.35f, 0.37f, 0.27f), RvLamp = new(1f, 0.93f, 0.80f);

    /// <summary>One rover's parts in its own frame.</summary>
    sealed class Garage
    {
        public readonly List<(Mesh, Transform3D, Color)> Body = new(), Lamps = new();

        public void Box(float x, float y, float z, Vector3 at, Color c, float pitchUp = 0, float yaw = 0, float roll = 0) =>
            Body.Add((new BoxMesh { Size = new Vector3(x, y, z) }, new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(roll), Mathf.DegToRad(yaw), Mathf.DegToRad(pitchUp))), at), c));

        public void Rod(Vector3 a, Vector3 b, float r, Color c, int seg = 8, float endR = -1)
        {
            var d = b - a;
            var turn = d.Normalized().Dot(Vector3.Up) > 0.9999f ? Basis.Identity : new Basis(new Quaternion(Vector3.Up, d.Normalized()));
            Body.Add((new CylinderMesh { BottomRadius = r, TopRadius = endR < 0 ? r : endR, Height = d.Length(), RadialSegments = seg, Rings = 1 }, new Transform3D(turn, (a + b) / 2), c));
        }

        public void Bar(float r, Color c, params Vector3[] way) { for (int i = 0; i + 1 < way.Length; i++) Rod(way[i], way[i + 1], r, c); }

        /// <summary>A round lamp in its housing, shining along x (or the way given).</summary>
        public void Lamp(Vector3 at, float r, float yaw = 0)
        {
            var fwd = new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * Vector3.Right;
            Rod(at - fwd * 0.10f, at + fwd * 0.02f, r * 0.75f, RvFrame, 12, r * 1.15f);
            Lamps.Add((new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.02f, RadialSegments = 12, Rings = 1 }, new Transform3D(new Basis(new Quaternion(Vector3.Up, fwd)), at + fwd * 0.025f), RvLamp));
        }

        /// <summary>A plate-built body: an outline seen from the side (nose to the right, any order round), as wide as told at its foot and at its top.</summary>
        public void Hull(Vector2[] side, float footHalf, float topHalf, Color c)
        {
            float lo = side.Min(p => p.Y), hi = side.Max(p => p.Y);
            float Z(Vector2 p) => Mathf.Lerp(footHalf, topHalf, (p.Y - lo) / Mathf.Max(0.001f, hi - lo));
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var half = new List<Vector2>(); var idx = new List<int>();
            var middle = new Vector3(side.Average(p => p.X), (lo + hi) / 2, 0);
            void Face(Vector3[] ring, Vector2[]? on, Vector2 size)
            {
                var normal = (ring[1] - ring[0]).Cross(ring[2] - ring[0]).Normalized();
                bool turn = normal.Dot(ring[0] - middle) > 0;   // Godot's front faces wind clockwise, seen from outside
                if (!turn) normal = -normal;
                int b = v.Count;
                for (int i = 0; i < ring.Length; i++) { v.Add(ring[i]); n.Add(normal); uv.Add(on?[i] ?? default); half.Add(size); }
                for (int i = 1; i + 1 < ring.Length; i++) idx.AddRange(turn ? [b, b + i + 1, b + i] : [b, b + i, b + i + 1]);
            }
            for (int i = 0; i < side.Length; i++)
            {
                Vector2 p = side[i], q = side[(i + 1) % side.Length];
                float l = p.DistanceTo(q) / 2, w = (Z(p) + Z(q)) / 2;
                Face([new(p.X, p.Y, -Z(p)), new(p.X, p.Y, Z(p)), new(q.X, q.Y, Z(q)), new(q.X, q.Y, -Z(q))], [new(-w, -l), new(w, -l), new(w, l), new(-w, l)], new Vector2(w, l));
            }
            Face(side.Select(p => new Vector3(p.X, p.Y, Z(p))).ToArray(), null, default);
            Face(side.Select(p => new Vector3(p.X, p.Y, -Z(p))).ToArray(), null, default);
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = n.ToArray(); arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arrays[(int)Mesh.ArrayType.TexUV2] = half.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            Body.Add((mesh, Transform3D.Identity, c));
        }

        /// <summary>A pane in its frame on a leaning wall: the middle of its foot, the middle of its top, which way is along it, how wide.</summary>
        public void Pane(Vector3 foot, Vector3 top, Vector3 along, float wide, Color glass, float rim = 0.05f)
        {
            var up = top - foot; float high = up.Length(); up /= high;
            var outward = up.Cross(along).Normalized();
            if (outward.Dot(foot with { Y = 0 }) < 0) { along = -along; outward = -outward; }
            var at = new Transform3D(new Basis(along, up, outward * Mathf.Sign(along.Cross(up).Dot(outward))), (foot + top) / 2);
            if (rim > 0) Body.Add((new BoxMesh { Size = new Vector3(wide + 2 * rim, high + 2 * rim, 0.035f) }, at, RvFrame));
            Body.Add((new BoxMesh { Size = new Vector3(wide, high, 0.06f) }, at, glass));
        }
    }

    /// <summary>A wheel lying on its axle (along z), its middle at the origin: a wide tyre with shoulders and lugs, a dished rim, a bolted hub.</summary>
    static void Wheel(Garage g, float r)
    {
        float w = WheelWideM / 2, inner = r - 0.035f;
        Vector3 Z(float z) => new(0, 0, z);
        g.Rod(Z(-w * 0.6f), Z(w * 0.6f), inner, RvTyre, 24);
        foreach (float s in Sides)
        {
            g.Rod(Z(s * w * 0.6f), Z(s * w), inner, RvTyre, 24, inner * 0.86f);              // the shoulder
            g.Rod(Z(s * w * 0.99f), Z(s * (w + 0.012f)), inner * 0.68f, RvSteel, 20, inner * 0.64f);
            g.Rod(Z(s * w), Z(s * (w + 0.02f)), inner * 0.50f, RvFrame, 20);                  // the dish
            g.Rod(Z(s * w), Z(s * (w + 0.075f)), inner * 0.22f, RvOrange, 12, inner * 0.17f);  // the hub
            for (int k = 0; k < 6; k++)
            {
                float t = Mathf.Tau * k / 6;
                g.Box(inner * 0.36f, 0.05f, 0.025f, new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0) * inner * 0.42f + Z(s * (w + 0.022f)), RvSteel, pitchUp: Mathf.RadToDeg(t));
            }
        }
        const int lugs = 15;
        for (int k = 0; k < lugs * 2; k++)
        {
            float t = Mathf.Tau * k / (lugs * 2), side = k % 2 == 0 ? 1 : -1;
            var turn = new Basis(Vector3.Back, t) * new Basis(Vector3.Right, side * 0.38f);
            g.Body.Add((new BoxMesh { Size = new Vector3(0.07f, 0.06f, w * 1.05f) }, new Transform3D(turn, new Basis(Vector3.Back, t) * new Vector3(inner + 0.01f, 0, side * w * 0.48f)), RvTyre));
        }
    }

    /// <summary>A part of a rover's running gear, which moves on its own (VehicleLayer.Ride): "wheel"; "hub_right" and "hub_left" (the motor in
    /// the wheel and the guard over it, which steer but do not turn); "arm" and "spring", a metre high from the foot, to be laid between two places.</summary>
    public static ArrayMesh RoverGear(string part, float r)
    {
        if (s_gear.TryGetValue((part, r), out var done)) return done;
        var g = new Garage();
        if (part == "wheel") Wheel(g, r);
        else if (part == "arm") g.Rod(Vector3.Zero, Vector3.Up, 0.045f, RvSteel);
        else if (part == "spring")
        {
            g.Rod(Vector3.Zero, Vector3.Up, 0.028f, RvSteel);
            for (int k = 0; k < 6; k++) g.Rod(new Vector3(0, 0.36f + k * 0.095f, 0), new Vector3(0, 0.40f + k * 0.095f, 0), 0.06f, RvOrange, 10);
        }
        else
        {
            float s = part == "hub_right" ? 1 : -1, arm = -s * (WheelWideM / 2 + 0.10f), gr = r + 0.09f;
            g.Rod(new Vector3(0, 0, arm + s * 0.08f), new Vector3(0, 0, arm - s * 0.10f), 0.10f, RvFrame, 12);                       // the motor in the hub
            foreach (float t in new[] { -8f, 28f })                                                                                // the guard: two plates over the top and back
            {
                float a = Mathf.DegToRad(90 + t);
                g.Box(gr * 0.62f, 0.022f, WheelWideM - 0.02f, new Vector3(Mathf.Cos(a) * gr, Mathf.Sin(a) * gr, 0), RvPlateDim, pitchUp: t);
            }
            float back = -Mathf.Sin(Mathf.DegToRad(10)) * gr, top = Mathf.Cos(Mathf.DegToRad(10)) * gr - 0.02f;                       // on its stay
            g.Bar(0.022f, RvFrame, new Vector3(0, 0.06f, arm), new Vector3(back, top, arm), new Vector3(back, top, s * 0.10f));
        }
        return s_gear[(part, r)] = MeshMerge.Build(g.Body);
    }

    public static RoverModel Rover(RoverForm f)
    {
        if (s_rovers.TryGetValue(f, out var done)) return done;
        var g = new Garage();
        float L = f.LengthM, W = f.WidthM, r = Mathf.Clamp(W * 0.18f, 0.30f, 0.50f);
        float deck = r * 1.9f, half = W * 0.36f, gauge = W / 2 - WheelWideM / 2 + 0.04f;
        var wheels = new List<Vector3>(); var seats = new List<Vector3>(); var legs = new List<(Vector3, Vector3)>();
        // ---- the frame: two rails, cross members, a belly plate
        foreach (float s in Sides) g.Box(L * 0.90f, 0.14f, 0.10f, new Vector3(0, deck - 0.10f, s * half * 0.72f), RvFrame);
        for (int i = 0; i < 5; i++) g.Box(0.08f, 0.10f, half * 1.44f, new Vector3(L * (-0.42f + i * 0.21f), deck - 0.10f, 0), RvFrame);
        g.Box(L * 0.62f, 0.10f, half * 1.1f, new Vector3(0, deck - 0.20f, 0), RvSteel);
        // ---- the running gear: three wheels a side, each on an arm and a spring of its own (RoverGear); here only what they are bolted to
        foreach (float s in Sides)
        {
            float arm = s * (gauge - WheelWideM / 2 - 0.10f);
            var pivot = new Vector3(-L * 0.18f, deck - 0.06f, arm);
            foreach (float fx in new[] { -0.36f, 0f, 0.36f })
            {
                var c = new Vector3(L * fx, r, s * gauge);
                wheels.Add(c);
                var top = new Vector3(c.X - 0.12f, deck + 0.02f, arm * 0.86f);
                legs.Add((fx > 0 ? new Vector3(0.10f, deck - 0.06f, arm) : pivot, top));
                g.Box(0.12f, 0.06f, 0.10f, top + new Vector3(0, 0.02f, 0), RvFrame);
            }
            g.Rod(pivot with { Z = arm - s * 0.05f }, pivot with { Z = arm + s * 0.05f }, 0.08f, RvOrange, 12);
        }
        float floor = deck + 0.02f, nose = L * 0.47f, back;
        if (f.Cabin) back = Cabin(g, L, half, floor, nose);
        else if (f.Seats > 0) back = OpenCab(g, f, half, floor, nose, seats);
        else back = Robot(g, L, half, floor, nose);
        // ---- the nose: a bull bar, a winch, the lamps
        foreach (float s in Sides)
        {
            g.Bar(0.028f, RvFrame, new Vector3(nose - 0.05f, deck - 0.12f, s * half * 0.62f), new Vector3(nose + 0.17f, deck - 0.12f, s * half * 0.62f), new Vector3(nose + 0.17f, deck + 0.24f, s * half * 0.62f), new Vector3(nose - 0.02f, deck + 0.30f, s * half * 0.62f));
            g.Lamp(new Vector3(nose + 0.10f, deck + 0.10f, s * half * 0.80f), 0.075f);
            g.Lamp(new Vector3(nose + 0.12f, deck + 0.10f, s * half * 0.42f), 0.05f);
        }
        foreach (float y in new[] { -0.12f, 0.24f }) g.Rod(new Vector3(nose + 0.17f, deck + y, -half * 0.62f), new Vector3(nose + 0.17f, deck + y, half * 0.62f), 0.028f, RvFrame);
        g.Rod(new Vector3(nose + 0.08f, deck - 0.10f, -0.16f), new Vector3(nose + 0.08f, deck - 0.10f, 0.16f), 0.07f, RvSteel, 12);
        if (!f.Cabin) Deck(g, f, half, floor, back);
        // ---- the back: a bumper, its lamps, a ladder rung
        float tail = -L * 0.46f;
        g.Box(0.08f, 0.16f, half * 1.9f, new Vector3(tail, deck - 0.08f, 0), RvFrame);
        foreach (float s in Sides) g.Box(0.03f, 0.08f, 0.14f, new Vector3(tail - 0.05f, deck - 0.06f, s * half * 0.75f), new Color(0.62f, 0.05f, 0.04f));
        if (f.Radar)
        {   // the ground radar: a flat antenna slung low behind, on two arms (RIMFAX sits under Perseverance's rear)
            g.Box(0.42f, 0.09f, W * 0.62f, new Vector3(tail - 0.30f, deck - 0.34f, 0), RvPlate);
            g.Box(0.36f, 0.02f, W * 0.56f, new Vector3(tail - 0.30f, deck - 0.285f, 0), RvOrange);
            foreach (float s in Sides) g.Bar(0.025f, RvSteel, new Vector3(tail, deck - 0.05f, s * half * 0.5f), new Vector3(tail - 0.28f, deck - 0.05f, s * half * 0.5f), new Vector3(tail - 0.30f, deck - 0.30f, s * half * 0.5f));
        }
        if (f.Blade)
        {   // the blade: a curved mouldboard of three plates with a bright edge, on two arms with their rams
            float bx = nose + 0.50f;
            foreach (var (dx, y, lean) in new[] { (0.06f, 0.17f, -14f), (0f, 0.40f, 4f), (0.05f, 0.63f, 22f) }) g.Box(0.05f, 0.26f, W * 1.10f, new Vector3(bx + dx, y, 0), RvOrange, pitchUp: -lean);
            g.Box(0.06f, 0.07f, W * 1.10f, new Vector3(bx + 0.10f, 0.05f, 0), RvSteel);
            foreach (float z in new[] { -0.52f, -0.26f, 0f, 0.26f, 0.52f }) g.Box(0.10f, 0.62f, 0.04f, new Vector3(bx - 0.06f, 0.40f, z * W), RvFrame);
            foreach (float s in Sides)
            {
                g.Bar(0.05f, RvFrame, new Vector3(L * 0.22f, deck - 0.16f, s * half * 0.62f), new Vector3(bx - 0.06f, 0.26f, s * half * 0.62f));
                g.Bar(0.03f, RvSteel, new Vector3(nose - 0.05f, deck + 0.02f, s * half * 0.62f), new Vector3(bx - 0.08f, 0.60f, s * half * 0.62f));
            }
        }
        Vector3 load = default; Vector2 loadM = default;
        ArrayMesh? trailer = null; var eye = new Vector3(-L * 0.47f, deck - 0.10f, 0);
        if (f.Trailer)
        {
            var t = new Garage();
            (load, loadM) = Trailer(t, f, r, eye, wheels);
            trailer = MeshMerge.Build(t.Body);
            g.Rod(eye + new Vector3(0, -0.09f, 0), eye + new Vector3(0, 0.11f, 0), 0.035f, RvSteel, 12);   // the pin
        }
        return s_rovers[f] = new RoverModel { Body = MeshMerge.Build(g.Body), Lamps = MeshMerge.Build(g.Lamps), WheelR = r, Wheels = wheels, Legs = legs, Trailer = trailer, Eye = eye, TrailerWheels = f.Trailer ? 2 : 0, Seats = seats, Load = load, LoadM = loadM };
    }

    /// <summary>Seats in the open under a cage, a sloped nose and a panel to read. Returns where the deck behind begins.</summary>
    static float OpenCab(Garage g, RoverForm f, float half, float floor, float nose, List<Vector3> seats)
    {
        float L = f.LengthM, W = f.WidthM;
        int rows = f.Seats > 2 ? 2 : 1;
        float rowX = Mathf.Min(L * 0.20f, nose - 1.17f), back = rowX - (rows - 1) * L * 0.26f - 0.40f, front = nose - 0.02f;
        // the tub: a floor with treads, sills, the nose
        g.Box(front - back, 0.05f, half * 2, new Vector3((front + back) / 2, floor, 0), RvPlateDim);
        for (float x = back + 0.2f; x < front - 0.6f; x += 0.16f) g.Box(0.03f, 0.012f, half * 1.8f, new Vector3(x, floor + 0.03f, 0), RvSteel);
        foreach (float s in Sides)
        {
            g.Box(front - back - 0.2f, 0.20f, 0.05f, new Vector3((front + back) / 2, floor + 0.07f, s * half), RvPlate);
            g.Box(front - back - 0.5f, 0.05f, 0.012f, new Vector3((front + back) / 2, floor + 0.10f, s * (half + 0.03f)), RvOrange);
            g.Box(0.34f, 0.03f, 0.18f, new Vector3(rowX + 0.10f, floor - 0.16f, s * (half + 0.10f)), RvFrame);   // a step
        }
        g.Hull([new(front - 0.52f, floor), new(front, floor), new(front + 0.05f, floor + 0.18f), new(front - 0.12f, floor + 0.34f), new(front - 0.42f, floor + 0.50f), new(front - 0.52f, floor + 0.50f)], half * 0.98f, half * 0.86f, RvPlate);
        g.Box(0.20f, 0.02f, half * 0.8f, new Vector3(front - 0.26f, floor + 0.445f, 0), RvFrame, pitchUp: -28);        // a grille in it
        // the panel, its screens, the stick
        g.Box(0.10f, 0.26f, half * 1.5f, new Vector3(front - 0.54f, floor + 0.60f, 0), RvFrame, pitchUp: 24);
        foreach (float z in new[] { 0.44f, -0.30f }) g.Box(0.012f, 0.17f, half * 0.52f, new Vector3(front - 0.60f, floor + 0.61f, z * half), FitScreen with { R = 0.3f + 0.3f * (z > 0 ? 1 : 0) }, pitchUp: 24);
        g.Rod(new Vector3(front - 0.62f, floor + 0.30f, half * 0.10f), new Vector3(front - 0.74f, floor + 0.66f, half * 0.10f), 0.02f, RvSteel);
        g.Rod(new Vector3(front - 0.74f, floor + 0.66f, half * 0.10f - 0.09f), new Vector3(front - 0.74f, floor + 0.66f, half * 0.10f + 0.09f), 0.022f, RvOrange);
        for (int row = 0; row < rows; row++)
            foreach (float s in new[] { 1f, -1f })
            {
                if (seats.Count >= f.Seats) break;
                var at = new Vector3(rowX - row * L * 0.26f, floor + 0.03f, s * W * 0.18f);
                seats.Add(at + new Vector3(0.0f, 0, 0));
                foreach (float z in Sides) g.Bar(0.018f, RvSteel, at + new Vector3(0.20f, 0, z * 0.18f), at + new Vector3(0.18f, 0.40f, z * 0.18f), at + new Vector3(-0.22f, 0.40f, z * 0.18f), at + new Vector3(-0.22f, 0, z * 0.18f));
                g.Box(0.46f, 0.09f, 0.42f, at + new Vector3(-0.01f, 0.42f, 0), RvSeat);
                g.Box(0.08f, 0.46f, 0.40f, at + new Vector3(-0.42f, 0.70f, 0), RvSeat, pitchUp: 8);
                foreach (float z in Sides) { g.Rod(at + new Vector3(-0.24f, 0.40f, z * 0.19f), at + new Vector3(-0.48f, 1.10f, z * 0.19f), 0.02f, RvSteel); g.Box(0.02f, 0.44f, 0.05f, at + new Vector3(-0.375f, 0.72f, z * 0.10f), RvOrange, pitchUp: 8); }
                g.Box(0.09f, 0.16f, 0.26f, at + new Vector3(-0.47f, 1.06f, 0), RvSeat, pitchUp: 8);
            }
        // the cage: four hoops' worth of tube, a bracing cross behind, a bar of lamps and a camera on top
        float top = floor + 1.72f, a0 = back + 0.02f, a1 = rowX + 0.34f, a2 = front - 0.46f, z0 = half * 0.98f, z1 = half * 0.84f;
        const float tube = 0.032f;
        foreach (float s in Sides)
        {
            g.Bar(tube, RvOrange, new Vector3(a0 - 0.06f, floor, s * z0), new Vector3(a0, top - 0.14f, s * z1), new Vector3(a0 + 0.14f, top, s * z1), new Vector3(a1 - 0.10f, top, s * z1), new Vector3(a1, top - 0.10f, s * z1), new Vector3(a2, floor + 0.46f, s * z0 * 0.9f));
            g.Rod(new Vector3(a0 - 0.02f, floor + 0.62f, s * z0 * 0.95f), new Vector3(a0 + 0.62f, floor + 0.12f, s * z0), tube * 0.8f, RvOrange);
        }
        g.Rod(new Vector3(a0 + 0.14f, top, -z1), new Vector3(a0 + 0.14f, top, z1), tube, RvOrange);
        g.Rod(new Vector3(a1 - 0.10f, top, -z1), new Vector3(a1 - 0.10f, top, z1), tube, RvOrange);
        if (rows > 1) g.Rod(new Vector3((a0 + a1) / 2, top, -z1), new Vector3((a0 + a1) / 2, top, z1), tube, RvOrange);
        g.Rod(new Vector3(a0 - 0.02f, floor + 0.62f, -z0 * 0.95f), new Vector3(a0, top - 0.14f, z1), tube * 0.8f, RvOrange);
        g.Rod(new Vector3(a0 - 0.02f, floor + 0.62f, z0 * 0.95f), new Vector3(a0, top - 0.14f, -z1), tube * 0.8f, RvOrange);
        g.Box(0.10f, 0.07f, z1 * 1.5f, new Vector3(a1 - 0.06f, top + 0.06f, 0), RvFrame);
        foreach (float z in new[] { -0.6f, -0.2f, 0.2f, 0.6f }) g.Lamp(new Vector3(a1 + 0.02f, top + 0.06f, z * z1), 0.05f);
        g.Box(0.34f, 0.03f, z1 * 1.2f, new Vector3(a0 + 0.36f, top + 0.02f, 0), RvPlateDim);          // a bit of roof, the camera on it
        g.Rod(new Vector3(a0 + 0.36f, top + 0.03f, 0), new Vector3(a0 + 0.36f, top + 0.20f, 0), 0.025f, RvSteel);
        g.Box(0.16f, 0.11f, 0.20f, new Vector3(a0 + 0.38f, top + 0.26f, 0), RvPlate);
        g.Box(0.02f, 0.07f, 0.14f, new Vector3(a0 + 0.465f, top + 0.26f, 0), RvGlass);
        return back - 0.10f;
    }

    /// <summary>What rides on the deck behind an open cab: the battery with its fins, a solar lid, boxes, cans, tools, the dish and a whip.</summary>
    static void Deck(Garage g, RoverForm f, float half, float floor, float front)
    {
        float tail = -f.LengthM * 0.45f, len = front - tail, mid = (front + tail) / 2;
        if (len < 0.4f) return;
        g.Box(len, 0.05f, half * 2, new Vector3(mid, floor, 0), RvPlateDim);
        float bh = 0.34f, bw = half * 1.36f, bl = len * 0.94f;
        g.Hull([new(mid - bl / 2, floor), new(mid + bl / 2, floor), new(mid + bl / 2, floor + bh), new(mid - bl / 2, floor + bh)], bw / 2, bw / 2 * 0.95f, RvPlate);
        for (int i = 0; i < 7; i++) foreach (float s in Sides) g.Box(0.03f, bh * 0.66f, 0.05f, new Vector3(mid - bl * 0.36f + bl * 0.12f * i, floor + bh * 0.48f, s * (bw / 2)), RvFrame);
        // the lid: cells in a frame
        g.Box(bl * 0.98f, 0.035f, bw * 0.96f, new Vector3(mid, floor + bh + 0.02f, 0), RvSteel);
        int cells = Math.Max(1, (int)Mathf.Round(bl / 0.42f));
        for (int i = 0; i < cells; i++) foreach (float s in Sides)
            g.Box(bl * 0.94f / cells - 0.03f, 0.012f, bw * 0.44f, new Vector3(mid - bl * 0.47f + bl * 0.94f * (i + 0.5f) / cells, floor + bh + 0.043f, s * bw * 0.235f), new Color(0.05f, 0.08f, 0.20f, HullLook.Glass));
        float y = floor + bh + 0.05f;
        // a tool case with its latches, strapped down; cans in a rack; a shovel and a pick along the side
        g.Box(0.50f, 0.22f, 0.32f, new Vector3(tail + 0.36f, y + 0.11f, half * 0.38f), RvOrange);
        g.Box(0.52f, 0.03f, 0.34f, new Vector3(tail + 0.36f, y + 0.17f, half * 0.38f), RvFrame);
        foreach (float x in Sides) g.Box(0.05f, 0.24f, 0.345f, new Vector3(tail + 0.36f + x * 0.16f, y + 0.115f, half * 0.38f), RvSteel);
        g.Box(0.36f, 0.26f, 0.30f, new Vector3(tail + 0.30f, y + 0.13f, -half * 0.36f), RvPlate);
        g.Box(0.37f, 0.02f, 0.31f, new Vector3(tail + 0.30f, y + 0.19f, -half * 0.36f), RvFrame);
        for (int i = 0; i < Math.Min(3, (int)(len / 0.4f)); i++)
        {
            float x = front - 0.22f - i * 0.24f;
            g.Box(0.20f, 0.34f, 0.13f, new Vector3(x, floor + 0.22f, half * 0.86f), i == 1 ? RvOrange : RvCan);
            g.Rod(new Vector3(x + 0.05f, floor + 0.39f, half * 0.86f), new Vector3(x + 0.05f, floor + 0.43f, half * 0.86f), 0.025f, RvFrame);
        }
        g.Rod(new Vector3(front - 0.72f, floor + 0.30f, half * 0.95f), new Vector3(front, floor + 0.30f, half * 0.95f), 0.015f, RvSteel);
        g.Rod(new Vector3(tail + 0.1f, floor + 0.20f, -half * 0.86f), new Vector3(front - 0.16f, floor + 0.20f, -half * 0.86f), 0.018f, new Color(0.55f, 0.42f, 0.26f));
        g.Box(0.24f, 0.18f, 0.02f, new Vector3(front - 0.12f, floor + 0.20f, -half * 0.86f), RvSteel);
        // the dish that talks to the base, and a whip with a flag so it is seen behind a dune
        var foot = new Vector3(tail + 0.10f, floor + bh, 0);
        g.Rod(foot, foot + new Vector3(0, 0.62f, 0), 0.025f, RvSteel);
        var aim = new Vector3(-0.34f, 0.80f, 0.38f).Normalized();
        var c = foot + new Vector3(0, 0.66f, 0);
        g.Rod(c, c + aim * 0.10f, 0.05f, RvPlate, 18, 0.27f);
        g.Rod(c + aim * 0.08f, c + aim * 0.26f, 0.010f, RvFrame);
        var whip = new Vector3(tail + 0.06f, floor + 0.05f, -half * 0.86f);
        g.Rod(whip, whip + new Vector3(-0.10f, 1.9f, 0), 0.014f, RvFrame, 6, 0.006f);
        g.Box(0.24f, 0.15f, 0.012f, whip + new Vector3(-0.21f, 1.80f, 0), RvOrange);
        if (f.Radar)
        {
            var mast = new Vector3(front - 0.12f, floor + bh, -half * 0.40f);
            g.Rod(mast, mast + new Vector3(0, 0.95f, 0), 0.03f, RvFrame);
            g.Rod(mast + new Vector3(0, 0.95f, 0), mast + new Vector3(0, 1.12f, 0), 0.12f, RvPlate, 16);
            g.Rod(mast + new Vector3(0, 1.00f, 0), mast + new Vector3(0, 1.05f, 0), 0.125f, RvGlass, 16);
        }
    }

    /// <summary>A closed cabin: a bent plate hull with a raked windscreen, a door, a pack on its back to dock at, and a loaded roof.</summary>
    static float Cabin(Garage g, float L, float half, float floor, float nose)
    {
        float belt = floor + 0.78f, top = floor + 1.52f, tail = -L * 0.30f, w = half * 1.12f, wTop = w * 0.84f;
        g.Hull([new(tail, floor - 0.02f), new(nose - 0.10f, floor - 0.02f), new(nose + 0.02f, floor + 0.22f), new(nose - 0.02f, floor + 0.56f), new(nose - 0.22f, belt), new(tail, belt)], w * 0.94f, w, RvPlate);
        g.Hull([new(tail, belt), new(nose - 0.22f, belt), new(nose - 0.78f, top), new(tail + 0.16f, top), new(tail, top - 0.18f)], w, wTop, RvPlate);
        g.Box(nose - tail - 0.5f, 0.09f, 0.02f, new Vector3((nose + tail) / 2 - 0.1f, floor + 0.12f, w * 0.96f), RvOrange);
        g.Box(nose - tail - 0.5f, 0.09f, 0.02f, new Vector3((nose + tail) / 2 - 0.1f, floor + 0.12f, -w * 0.96f), RvOrange);
        // the windscreen in two panes, a lamp bar over it, wipers of a kind
        Vector3 a = new(nose - 0.25f, belt + 0.06f, 0), b = new(nose - 0.71f, top - 0.09f, 0);
        foreach (float s in Sides) g.Pane(a + new Vector3(0, 0, s * w * 0.43f), b + new Vector3(0, 0, s * w * 0.40f), Vector3.Back, w * 0.70f, RvGlass);
        foreach (float s in Sides)
        {
            Vector3 P(float x, float t) => new(x, Mathf.Lerp(belt, top, t), s * Mathf.Lerp(w, wTop, t));
            g.Pane(P(nose - 0.84f, 0.14f), P(nose - 0.95f, 0.80f), Vector3.Right, 0.46f, RvGlass);
            g.Pane(P(tail + 0.62f, 0.22f), P(tail + 0.62f, 0.74f), Vector3.Right, 0.50f, RvGlass);
            // the door: a rim, a handle, a grab rail, steps down to the ground
            float dx = (nose + tail) / 2 - 0.02f;
            g.Box(0.66f, 0.70f, 0.03f, new Vector3(dx, floor + 0.40f, s * w * 0.985f), RvPlateDim);
            g.Box(0.12f, 0.05f, 0.05f, new Vector3(dx + 0.22f, floor + 0.48f, s * (w + 0.01f)), RvOrange);
            g.Bar(0.018f, RvOrange, new Vector3(dx + 0.44f, floor + 0.20f, s * w), new Vector3(dx + 0.44f, floor + 0.20f, s * (w + 0.08f)), new Vector3(dx + 0.44f, belt + 0.02f, s * (w + 0.08f)), new Vector3(dx + 0.44f, belt + 0.02f, s * w));
            g.Box(0.46f, 0.03f, 0.18f, new Vector3(dx, floor - 0.20f, s * (w + 0.04f)), RvFrame);
            // bolted reinforcing ribs and a side box
            foreach (float x in new[] { tail + 0.12f, nose - 1.28f }) g.Box(0.07f, 0.80f, 0.04f, new Vector3(x, floor + 0.38f, s * w * 0.99f), RvPlateDim);
            g.Bar(0.02f, RvFrame, new Vector3(tail + 0.1f, top + 0.10f, s * wTop * 0.92f), new Vector3(nose - 1.0f, top + 0.10f, s * wTop * 0.92f));
            for (int i = 0; i < 4; i++) { float x = Mathf.Lerp(tail + 0.15f, nose - 1.05f, i / 3f); g.Rod(new Vector3(x, top - 0.01f, s * wTop * 0.92f), new Vector3(x, top + 0.10f, s * wTop * 0.92f), 0.016f, RvFrame); }
        }
        g.Box(0.12f, 0.08f, wTop * 1.6f, new Vector3(nose - 0.86f, top + 0.05f, 0), RvFrame);
        foreach (float z in new[] { -0.6f, -0.2f, 0.2f, 0.6f }) g.Lamp(new Vector3(nose - 0.78f, top + 0.06f, z * wTop), 0.055f);
        // on the roof: a hatch, an air unit, a strapped case, the camera and two whips
        g.Rod(new Vector3(nose - 1.50f, top, 0), new Vector3(nose - 1.50f, top + 0.07f, 0), 0.30f, RvPlateDim, 20);
        g.Rod(new Vector3(nose - 1.50f, top + 0.07f, 0), new Vector3(nose - 1.50f, top + 0.10f, 0), 0.22f, RvFrame, 20);
        g.Box(0.52f, 0.18f, wTop * 0.9f, new Vector3(tail + 0.56f, top + 0.09f, -wTop * 0.30f), RvPlateDim);
        for (int i = 0; i < 5; i++) g.Box(0.03f, 0.02f, wTop * 0.7f, new Vector3(tail + 0.38f + i * 0.09f, top + 0.19f, -wTop * 0.30f), RvFrame);
        g.Box(0.62f, 0.22f, 0.36f, new Vector3(tail + 0.56f, top + 0.12f, wTop * 0.55f), RvOrange);
        foreach (float x in Sides) g.Box(0.05f, 0.24f, 0.38f, new Vector3(tail + 0.56f + x * 0.18f, top + 0.12f, wTop * 0.55f), RvFrame);
        g.Rod(new Vector3(nose - 1.02f, top, -wTop * 0.6f), new Vector3(nose - 1.02f, top + 0.34f, -wTop * 0.6f), 0.025f, RvSteel);
        g.Box(0.15f, 0.12f, 0.20f, new Vector3(nose - 1.00f, top + 0.40f, -wTop * 0.6f), RvPlate);
        g.Box(0.02f, 0.08f, 0.14f, new Vector3(nose - 0.92f, top + 0.40f, -wTop * 0.6f), RvGlass);
        g.Rod(new Vector3(tail + 0.2f, top, wTop * 0.8f), new Vector3(tail + 0.12f, top + 1.25f, wTop * 0.8f), 0.014f, RvFrame, 6, 0.006f);
        g.Rod(new Vector3(tail + 0.2f, top, -wTop * 0.8f), new Vector3(tail + 0.14f, top + 0.85f, -wTop * 0.8f), 0.014f, RvFrame, 6, 0.006f);
        // behind it: the machine bay, the tanks, the port it docks with
        float end = -L * 0.45f, m = (tail + end) / 2, ml = tail - end;
        g.Hull([new(end, floor - 0.02f), new(tail, floor - 0.02f), new(tail, floor + 1.02f), new(end + 0.10f, floor + 0.94f), new(end, floor + 0.80f)], w * 0.80f, w * 0.74f, RvPlateDim);
        foreach (float s in Sides)
        {
            g.Rod(new Vector3(end + 0.06f, floor + 0.30f, s * w * 0.92f), new Vector3(tail - 0.04f, floor + 0.30f, s * w * 0.92f), 0.15f, RvPlate, 14);
            g.Rod(new Vector3(m - 0.03f, floor + 0.30f, s * w * 0.92f), new Vector3(m + 0.03f, floor + 0.30f, s * w * 0.92f), 0.157f, RvOrange, 14);
            for (int i = 0; i < 4; i++) g.Box(ml * 0.7f, 0.03f, 0.03f, new Vector3(m, floor + 0.58f + i * 0.09f, s * w * 0.78f), RvFrame);
        }
        g.Rod(new Vector3(end - 0.10f, floor + 0.44f, 0), new Vector3(end + 0.02f, floor + 0.44f, 0), 0.36f, RvFrame, 20);
        g.Rod(new Vector3(end - 0.13f, floor + 0.44f, 0), new Vector3(end - 0.09f, floor + 0.44f, 0), 0.28f, RvPlate, 20);
        return end;
    }

    /// <summary>Nobody aboard: a low armoured nose with two eyes, and a mast that looks round.</summary>
    static float Robot(Garage g, float L, float half, float floor, float nose)
    {
        float back = L * 0.06f, w = half * 1.05f;
        g.Hull([new(back, floor), new(nose - 0.06f, floor), new(nose + 0.04f, floor + 0.20f), new(nose - 0.24f, floor + 0.62f), new(back + 0.10f, floor + 0.70f), new(back, floor + 0.60f)], w, w * 0.80f, RvPlate);
        foreach (float s in Sides)
        {
            g.Box(nose - back - 0.5f, 0.07f, 0.02f, new Vector3((nose + back) / 2 - 0.1f, floor + 0.14f, s * w), RvOrange);
            for (int i = 0; i < 5; i++) g.Box(0.05f, 0.24f, 0.03f, new Vector3(back + 0.30f + i * 0.13f, floor + 0.40f, s * w * 0.91f), RvFrame);
            g.Lamp(new Vector3(nose - 0.02f, floor + 0.36f, s * w * 0.45f), 0.06f);
        }
        g.Box(0.03f, 0.12f, w * 1.2f, new Vector3(nose - 0.10f, floor + 0.38f, 0), RvGlass, pitchUp: 34);
        var mast = new Vector3(back + 0.40f, floor + 0.68f, 0);
        g.Rod(mast, mast + new Vector3(0, 0.72f, 0), 0.045f, RvSteel, 10, 0.035f);
        foreach (float s in Sides) g.Rod(mast + new Vector3(-0.28f, 0, s * 0.2f), mast + new Vector3(0, 0.45f, 0), 0.016f, RvFrame);
        g.Rod(mast + new Vector3(0, 0.72f, 0), mast + new Vector3(0, 0.90f, 0), 0.15f, RvPlate, 18);
        g.Rod(mast + new Vector3(0, 0.78f, 0), mast + new Vector3(0, 0.85f, 0), 0.155f, RvGlass, 18);
        g.Rod(mast + new Vector3(0, 0.90f, 0), mast + new Vector3(0, 0.95f, 0), 0.05f, RvOrange, 12);
        return back - 0.06f;
    }

    /// <summary>The tipping trailer on its tow bar: a ribbed tub with a tailgate, a ram under it, one axle.</summary>
    static (Vector3, Vector2) Trailer(Garage g, RoverForm f, float r, Vector3 pin, List<Vector3> wheels)
    {
        float tl = f.TrailerM, tw = f.WidthM * 0.86f, tx = -f.LengthM / 2 - f.TowGapM - tl / 2 - pin.X, y = r * 1.75f, wall = 0.56f;
        // the bar: an A of two tubes to one eye
        var eye = new Vector3(0, pin.Y, 0);
        foreach (float s in Sides) g.Rod(eye, new Vector3(tx + tl / 2 - 0.1f, y - 0.10f, s * tw * 0.30f), 0.04f, RvFrame);
        g.Rod(eye + new Vector3(0, -0.07f, 0), eye + new Vector3(0, 0.09f, 0), 0.06f, RvOrange, 12);
        foreach (float s in Sides) g.Box(tl * 0.94f, 0.12f, 0.09f, new Vector3(tx, y - 0.10f, s * tw * 0.30f), RvFrame);
        g.Box(tl, 0.06f, tw, new Vector3(tx, y, 0), RvPlateDim);
        g.Rod(new Vector3(tx + tl * 0.10f, r * 0.9f, 0), new Vector3(tx + tl * 0.34f, y - 0.03f, 0), 0.06f, RvSteel, 10);          // the ram
        g.Rod(new Vector3(tx, r, -f.WidthM / 2), new Vector3(tx, r, f.WidthM / 2), 0.06f, RvFrame, 10);
        foreach (float s in Sides)
        {
            wheels.Add(new Vector3(tx, r, s * (f.WidthM / 2 + 0.04f)));
            float z = s * (tw / 2 - 0.02f);
            g.Box(tl, wall, 0.04f, new Vector3(tx, y + wall / 2, z), RvPlate);
            g.Box(tl + 0.06f, 0.07f, 0.09f, new Vector3(tx, y + wall, z), RvFrame);
            for (int i = 0; i < 5; i++) g.Box(0.07f, wall - 0.04f, 0.05f, new Vector3(tx - tl * 0.44f + tl * 0.22f * i, y + wall / 2, z + s * 0.035f), RvPlateDim);
            g.Box(tl * 0.36f, 0.12f, 0.012f, new Vector3(tx, y + wall * 0.62f, z + s * 0.065f), RvOrange);
            g.Box(r * 1.7f, 0.03f, WheelWideM + 0.02f, new Vector3(tx, r * 2 + 0.07f, s * (f.WidthM / 2 + 0.05f)), RvPlateDim);
            foreach (float e in Sides) g.Box(0.36f, 0.03f, WheelWideM + 0.02f, new Vector3(tx + e * (r * 0.85f + 0.14f), r * 2 - 0.03f, s * (f.WidthM / 2 + 0.05f)), RvPlateDim, pitchUp: -e * 38);
        }
        g.Box(0.05f, wall + 0.10f, tw, new Vector3(tx + tl / 2 - 0.02f, y + wall / 2 + 0.05f, 0), RvPlate);
        g.Box(0.05f, wall - 0.03f, tw - 0.06f, new Vector3(tx - tl / 2 + 0.02f, y + wall / 2, 0), RvOrange);
        foreach (float z in new[] { -0.3f, 0f, 0.3f }) g.Box(0.05f, wall - 0.06f, 0.06f, new Vector3(tx - tl / 2 - 0.02f, y + wall / 2, z * tw), RvFrame);
        foreach (float s in Sides) g.Box(0.03f, 0.08f, 0.12f, new Vector3(tx - tl / 2 - 0.03f, y - 0.10f, s * tw * 0.38f), new Color(0.62f, 0.05f, 0.04f));
        return (new Vector3(tx, y + 0.03f, 0), new Vector2(tl - 0.10f, tw - 0.10f));
    }
}
