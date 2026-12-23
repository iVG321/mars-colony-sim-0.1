namespace MarsColony.View.Models;

/// <summary>What somebody can have in their hand (Models.HandTools); data/motions.json says when.</summary>
public enum Tool { None, Hammer, Drill, Spanner, Tablet, Mug, Brush }

/// <summary>
/// The crew's figures. Each is one mesh, so a person is one draw whatever they wear: which part a vertex belongs to rides along with it, and
/// crew.gdshader gives it its colour (the person's own, their skin, their hair) and moves it with the two joints it hangs on (View/Motions.cs).
/// Every shape is a stack of rings (Tube), rounded where the old figures were boxes. <c>detail: false</c> is the same person in few triangles:
/// for the far ones, and for every shadow.
/// </summary>
public static partial class Models
{
    private static readonly Color SuitWhite = new(0.90f, 0.89f, 0.86f), SuitGrey = new(0.50f, 0.51f, 0.53f), SuitDark = new(0.16f, 0.16f, 0.18f),
        SuitFabric = new(0.82f, 0.80f, 0.75f), SuitGlove = new(0.33f, 0.31f, 0.30f), SuitScreen = new(0.35f, 0.85f, 0.90f);
    private static readonly Color Shoe = new(0.15f, 0.14f, 0.14f), Sole = new(0.34f, 0.32f, 0.30f), Belt = new(0.13f, 0.12f, 0.12f), Shirt = new(0.62f, 0.62f, 0.60f), Buckle = new(0.62f, 0.60f, 0.55f);

    private static readonly Dictionary<(bool Suit, bool Detail), ArrayMesh> CrewMeshes = new();

    /// <summary>Somebody in a suit, or in what they wear indoors.</summary>
    public static ArrayMesh CrewFigure(bool suit, bool detail)
    {
        if (CrewMeshes.TryGetValue((suit, detail), out var mesh)) return mesh;
        var f = new Figure(suit, detail);
        if (suit) SuitFigure(f); else PersonFigure(f);
        HandTools(f);
        return CrewMeshes[(suit, detail)] = f.Build();
    }

    /// <summary>What a vertex is (crew.gdshader paints it): its own colour, the person's, skin, hair of one style, the visor, a lamp, the face.</summary>
    private enum Skin { Plain, Own, Bare, Hair, Visor, Lamp, Face }
    /// <summary>What it hangs on.</summary>
    private enum Limb { Trunk, Arm, Leg, Head }
    /// <summary>The joints a vertex can hang on, as Motions lays them in its picture.</summary>
    private enum Bone { Hips, Chest, Head, ArmL, ForeL, HandL, ArmR, ForeR, HandR, ThighL, ShinL, FootL, ThighR, ShinR, FootR }

    /// <summary>How high somebody's hips are on a seat (m): the joint of the thigh, on every chair (Chair).</summary>
    public const float SeatHipM = 0.53f;

    /// <summary>Where the figure's joints are as it is modelled (m), in the order of tools/motions/bake.py.</summary>
    public static Vector3[] CrewJoints(bool suit)
    {
        float hip = suit ? 0.90f : 0.84f, wide = suit ? 0.112f : 0.090f;
        Vector3[] arm = suit ? [new(0.245f, 1.355f, 0), new(0.300f, 1.07f, 0.026f), new(0.300f, 0.885f, 0.072f), new(0.292f, 0.72f, 0.095f)]
                             : [new(0.190f, 1.395f, 0), new(0.230f, 1.12f, 0.008f), new(0.238f, 0.915f, 0.046f), new(0.232f, 0.76f, 0.060f)];
        static Vector3 R(Vector3 v) => new(-v.X, v.Y, v.Z);
        return
        [
            new(0, hip, 0), new(0, suit ? 1.02f : 0.98f, 0), new(0, suit ? 1.10f : 1.14f, 0), new(0, suit ? 1.47f : 1.50f, 0),
            arm[0], arm[1], arm[2], R(arm[0]), R(arm[1]), R(arm[2]),
            new(wide, hip, 0), new(wide, 0.50f, 0), new(wide, 0.10f, 0), new(-wide, hip, 0), new(-wide, 0.50f, 0), new(-wide, 0.10f, 0), arm[3], R(arm[3]),
        ];
    }

    private readonly record struct Ring(float X, float Y, float Z, float Rx, float Rz, Color C, float W = 1);

    private sealed class Figure(bool suit, bool detail)
    {
        public readonly bool Suit = suit, Detail = detail;
        /// <summary>What is being modelled is this tool, in this hand (None: the figure itself).</summary>
        public Tool Held; public bool LeftHand;
        readonly Vector3[] _joints = CrewJoints(suit);
        readonly List<Vector3> _v = new(), _n = new();
        readonly List<byte> _paint = new();
        readonly List<Vector2> _uv = new(), _limb = new();
        readonly List<int> _i = new();

        int Add(Vector3 p, Color c, Skin skin, Limb limb, float weight, float style)
        {
            _v.Add(p); _n.Add(Vector3.Zero);
            _paint.Add((byte)(c.R * 255)); _paint.Add((byte)(c.G * 255)); _paint.Add((byte)(c.B * 255)); _paint.Add((byte)((int)skin * 32));
            var (one, other, share) = Hang(p, limb, weight);
            _uv.Add(new Vector2(Held == Tool.None ? style : -(float)Held, (float)limb)); _limb.Add(new Vector2((float)one, (float)other + 0.99f * share));
            return _v.Count - 1;
        }

        /// <summary>The two joints a vertex moves with, and how much of it goes with the second. weight: how firmly the top of a sleeve is on the arm.</summary>
        (Bone, Bone, float) Hang(Vector3 p, Limb limb, float weight)
        {
            if (Held != Tool.None) return (LeftHand ? Bone.HandL : Bone.HandR, 0, 0);
            static float Up(float y, float from, float to) => Mathf.SmoothStep(0, 1, Mathf.Clamp((y - from) / (to - from), 0, 1));
            int right = p.X < 0 ? 3 : 0;
            switch (limb)
            {
                case Limb.Head: return (Bone.Head, 0, 0);
                case Limb.Arm:
                    float elbow = _joints[5].Y, wrist = _joints[6].Y;
                    if (weight < 1) return (Bone.ArmL + right, Bone.Chest, 1 - weight);
                    return p.Y > (elbow + wrist) / 2 ? (Bone.ArmL + right, Bone.ForeL + right, 1 - Up(p.Y, elbow - 0.05f, elbow + 0.05f)) : (Bone.ForeL + right, Bone.HandL + right, 1 - Up(p.Y, wrist - 0.03f, wrist + 0.01f));
                case Limb.Leg:
                    if (p.Y < 0.3f) return (Bone.ShinL + right, Bone.FootL + right, 1 - Up(p.Y, 0.09f, 0.19f));
                    return p.Y > 0.72f ? (Bone.ThighL + right, Bone.Hips, 0.5f * Up(p.Y, 0.76f, 0.92f)) : (Bone.ThighL + right, Bone.ShinL + right, 1 - Up(p.Y, 0.44f, 0.56f));
                default:
                    if (!Suit && p.Y > 1.46f) return (Bone.Chest, Bone.Head, Up(p.Y, 1.46f, 1.56f));
                    if (Suit && p.Z < -0.13f) return (Bone.Chest, 0, 0);   // the pack is on the back, all of it
                    return (Bone.Hips, Bone.Chest, Suit ? Up(p.Y, 1.0f, 1.09f) : Up(p.Y, 0.95f, 1.20f));
            }
        }

        void Tri(int a, int b, int c, Vector3 middle)
        {
            var n = (_v[b] - _v[a]).Cross(_v[c] - _v[a]);
            if (n.LengthSquared() < 1e-14f) return;
            bool outward = n.Dot((_v[a] + _v[b] + _v[c]) / 3 - middle) > 0;
            if (!outward) n = -n;
            _n[a] += n; _n[b] += n; _n[c] += n;
            if (outward) _i.AddRange([a, c, b]); else _i.AddRange([a, b, c]);   // Godot's front faces wind clockwise
        }

        /// <summary>A stack of level rings, joined and closed at both ends. Square: 2 is round, more is boxier.</summary>
        public void Tube(Skin skin, Limb limb, int seg, float square, params Ring[] rings)
        {
            if (!Detail) seg = Math.Max(4, seg / 2);
            int from = _v.Count;
            foreach (var r in rings)
                for (int k = 0; k < seg; k++)
                {
                    float a = Mathf.Tau * (k + 0.5f) / seg, co = Mathf.Cos(a), si = Mathf.Sin(a), e = 2 / square;
                    Add(new Vector3(r.X + r.Rx * Mathf.Sign(co) * Mathf.Pow(Mathf.Abs(co), e), r.Y, r.Z + r.Rz * Mathf.Sign(si) * Mathf.Pow(Mathf.Abs(si), e)), r.C, skin, limb, r.W, 0);
                }
            for (int j = 0; j + 1 < rings.Length; j++)
            {
                var mid = (Centre(rings[j]) + Centre(rings[j + 1])) / 2;
                for (int k = 0; k < seg; k++)
                {
                    int a = from + j * seg + k, b = from + j * seg + (k + 1) % seg, c = a + seg, d = b + seg;
                    Tri(a, b, d, mid); Tri(a, d, c, mid);
                }
            }
            foreach (int end in new[] { 0, rings.Length - 1 })
            {
                var r = rings[end];
                var inside = Centre(rings[end == 0 ? Math.Min(1, rings.Length - 1) : end - 1]);
                int m = Add(Centre(r), r.C, skin, limb, r.W, 0);
                for (int k = 0; k < seg; k++) Tri(m, from + end * seg + k, from + end * seg + (k + 1) % seg, inside);
            }
        }

        static Vector3 Centre(Ring r) => new(r.X, r.Y, r.Z);

        /// <summary>A sheet lying over a stack of rings: per ring how far it stands off, and how far round it goes (degrees each way from the back,
        /// or from the front). Its edges tuck in under the skin. Hair, a visor.</summary>
        public void Sheet(Skin skin, Limb limb, bool front, int seg, float style, Color c, params (Ring On, float Off, float Deg)[] rows)
        {
            if (!Detail) seg = Math.Max(5, seg / 2);
            int from = _v.Count, across = seg + 1;
            foreach (var (r, off, deg) in rows)
                for (int k = 0; k <= seg; k++)
                {
                    float s = 2f * k / seg - 1, a = Mathf.DegToRad(deg) * s + (front ? Mathf.Pi / 2 : -Mathf.Pi / 2);
                    float o = deg >= 179 ? off * (1 - 0.6f * Mathf.Pow(Mathf.Abs(s), 3)) : Mathf.Lerp(off, -0.004f, Mathf.Pow(Mathf.Abs(s), 6));   // thinner over the brow
                    Add(new Vector3(r.X + (r.Rx + o) * Mathf.Cos(a), r.Y, r.Z + (r.Rz + o) * Mathf.Sin(a)), c, skin, limb, 1, style);
                }
            for (int j = 0; j + 1 < rows.Length; j++)
            {
                var mid = (Centre(rows[j].On) + Centre(rows[j + 1].On)) / 2;
                for (int k = 0; k < seg; k++)
                {
                    int a = from + j * across + k, b = a + 1, d = a + across, e = d + 1;
                    Tri(a, b, e, mid); Tri(a, e, d, mid);
                }
            }
        }

        public void Box(Skin skin, Limb limb, Vector3 at, Vector3 size, Color c, float leanDeg = 0)
        {
            var turn = new Basis(Vector3.Right, Mathf.DegToRad(leanDeg));
            for (int axis = 0; axis < 3; axis++)
                foreach (float s in new[] { -0.5f, 0.5f })
                {
                    Vector3 P(float u, float w) => at + turn * (size * (axis == 0 ? new Vector3(s, u, w) : axis == 1 ? new Vector3(u, s, w) : new Vector3(u, w, s)));
                    int a = Add(P(-0.5f, -0.5f), c, skin, limb, 1, 0), b = Add(P(0.5f, -0.5f), c, skin, limb, 1, 0), d = Add(P(0.5f, 0.5f), c, skin, limb, 1, 0), e = Add(P(-0.5f, 0.5f), c, skin, limb, 1, 0);
                    Tri(a, b, d, at); Tri(a, d, e, at);
                }
        }

        public ArrayMesh Build()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _n.Select(n => n.Normalized()).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = _limb.ToArray();
            arrays[(int)Mesh.ArrayType.Custom0] = _paint.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _i.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Mesh.ArrayFormat.FormatCustom0Shift));
            return mesh;
        }
    }

    private static readonly float[] Sides = [-1f, 1f];
    private static readonly Color White = Colors.White;
    private static Color Shade(float s) => new(s, s, s);

    // ---- in their hands --------------------------------------------------------------------------------------------------------------------------

    private static readonly Color ToolSteel = new(0.62f, 0.63f, 0.64f), ToolGrip = new(0.12f, 0.12f, 0.13f), ToolBody = new(0.86f, 0.55f, 0.10f), ToolGlass = new(0.30f, 0.62f, 0.72f), ToolWood = new(0.50f, 0.36f, 0.22f);

    /// <summary>Every tool is on the mesh, in the hand as it hangs: fingers down, the thumb forward. The shader folds away all but the one in use.
    /// A rod in the fist runs along z; what a gun or a drill points at is down.</summary>
    private static void HandTools(Figure f)
    {
        var j = CrewJoints(f.Suit);
        Vector3 right = j[9].Lerp(j[17], 0.55f), left = j[6].Lerp(j[16], 0.55f);
        void Part(Vector3 at, Vector3 size, Color c) => f.Box(Skin.Plain, Limb.Arm, (f.LeftHand ? left : right) + at, size, c);
        f.LeftHand = false;
        f.Held = Tool.Hammer;
        Part(new(0, 0, 0.14f), new(0.026f, 0.030f, 0.46f), ToolWood);
        Part(new(0, -0.02f, 0.37f), new(0.056f, 0.17f, 0.056f), ToolSteel);
        f.Held = Tool.Drill;
        Part(new(0, 0, 0.02f), new(0.040f, 0.05f, 0.16f), ToolGrip);
        Part(new(0, 0, -0.07f), new(0.075f, 0.085f, 0.06f), ToolGrip);   // the battery
        Part(new(0, -0.07f, 0.10f), new(0.075f, 0.23f, 0.085f), ToolBody);
        Part(new(0, -0.21f, 0.10f), new(0.045f, 0.06f, 0.045f), ToolGrip);
        Part(new(0, -0.32f, 0.10f), new(0.014f, 0.18f, 0.014f), ToolSteel);
        f.Held = Tool.Spanner;
        Part(new(0, 0, 0.09f), new(0.018f, 0.030f, 0.26f), ToolSteel);
        Part(new(0, 0, 0.23f), new(0.022f, 0.070f, 0.050f), ToolSteel);
        f.Held = Tool.Brush;
        Part(new(0, 0, 0.12f), new(0.024f, 0.024f, 0.34f), ToolGrip);
        Part(new(0, -0.025f, 0.31f), new(0.15f, 0.065f, 0.05f), ToolBody);
        f.Held = Tool.Mug;
        f.Tube(Skin.Plain, Limb.Arm, 8, 2, new Ring(right.X + 0.05f, right.Y - 0.02f, right.Z + 0.00f, 0.036f, 0.036f, ToolBody), new Ring(right.X + 0.05f, right.Y + 0.06f, right.Z + 0.00f, 0.036f, 0.036f, ToolBody));
        f.LeftHand = true;
        f.Held = Tool.Tablet;
        Part(new(-0.030f, -0.05f, 0.02f), new(0.016f, 0.25f, 0.18f), ToolGrip);
        Part(new(-0.040f, -0.05f, 0.02f), new(0.006f, 0.22f, 0.155f), ToolGlass);
        f.Held = Tool.None; f.LeftHand = false;
    }

    // ---- the EVA suit --------------------------------------------------------------------------------------------------------------------------

    private static void SuitFigure(Figure f)
    {
        foreach (float s in Sides)
        {
            float x = 0.112f * s;
            // the boot: a thick sole, the toe out in front, the shaft
            f.Tube(Skin.Plain, Limb.Leg, 10, 2.8f, new(x, 0, 0.035f, 0.066f, 0.150f, SuitDark), new(x, 0.045f, 0.035f, 0.070f, 0.155f, SuitDark));
            f.Tube(Skin.Plain, Limb.Leg, 10, 2.5f, new(x, 0.04f, 0.035f, 0.064f, 0.146f, SuitGrey), new(x, 0.085f, 0.030f, 0.064f, 0.138f, SuitGrey), new(x, 0.125f, 0.004f, 0.068f, 0.098f, SuitGrey), new(x, 0.21f, -0.002f, 0.078f, 0.088f, SuitGrey));
            f.Tube(Skin.Plain, Limb.Leg, 10, 2.2f,
                new(x, 0.19f, 0, 0.084f, 0.092f, SuitFabric), new(x, 0.24f, 0, 0.088f, 0.096f, SuitFabric), new(x, 0.38f, -0.004f, 0.088f, 0.097f, SuitFabric), new(x, 0.48f, 0, 0.080f, 0.090f, SuitFabric),
                new(x, 0.55f, 0.004f, 0.084f, 0.094f, SuitFabric), new(x, 0.70f, 0.002f, 0.098f, 0.108f, SuitFabric), new(x * 0.95f, 0.92f, 0, 0.100f, 0.118f, SuitFabric));
            f.Tube(Skin.Own, Limb.Leg, 10, 2.2f, new(x, 0.29f, -0.002f, 0.091f, 0.100f, White), new(x, 0.345f, -0.003f, 0.091f, 0.100f, White));   // shin band
            if (f.Detail) f.Box(Skin.Plain, Limb.Leg, new Vector3(x, 0.515f, 0.088f), new Vector3(0.10f, 0.12f, 0.03f), SuitGrey);               // knee pad
            // the arm hangs a little out from the shoulder bearing, the glove at the hip
            f.Tube(Skin.Plain, Limb.Arm, 9, 2, new(0.225f * s, 1.395f, 0, 0.086f, 0.092f, SuitGrey, 0.4f), new(0.245f * s, 1.355f, 0, 0.092f, 0.096f, SuitGrey, 0.8f), new(0.255f * s, 1.325f, 0, 0.086f, 0.090f, SuitGrey));
            f.Tube(Skin.Plain, Limb.Arm, 9, 2, new(0.250f * s, 1.35f, 0, 0.078f, 0.082f, SuitFabric), new(0.275f * s, 1.25f, 0.002f, 0.078f, 0.082f, SuitFabric), new(0.293f * s, 1.14f, 0.012f, 0.068f, 0.071f, SuitFabric),
                new(0.300f * s, 1.07f, 0.026f, 0.066f, 0.070f, SuitFabric), new(0.303f * s, 0.98f, 0.048f, 0.068f, 0.071f, SuitFabric), new(0.300f * s, 0.89f, 0.070f, 0.056f, 0.060f, SuitFabric));
            f.Tube(Skin.Own, Limb.Arm, 9, 2, new(0.266f * s, 1.29f, 0.001f, 0.082f, 0.086f, White), new(0.274f * s, 1.245f, 0.002f, 0.082f, 0.086f, White));
            f.Tube(Skin.Plain, Limb.Arm, 8, 2, new(0.300f * s, 0.90f, 0.068f, 0.061f, 0.064f, SuitGrey), new(0.299f * s, 0.868f, 0.076f, 0.061f, 0.064f, SuitGrey));   // the wrist lock
            f.Tube(Skin.Plain, Limb.Arm, 8, 2.4f, new(0.299f * s, 0.875f, 0.076f, 0.044f, 0.050f, SuitGlove), new(0.298f * s, 0.81f, 0.088f, 0.040f, 0.058f, SuitGlove), new(0.294f * s, 0.75f, 0.095f, 0.035f, 0.052f, SuitGlove), new(0.290f * s, 0.705f, 0.095f, 0.020f, 0.034f, SuitGlove));
            if (f.Detail) f.Tube(Skin.Plain, Limb.Arm, 5, 2, new(0.285f * s, 0.835f, 0.125f, 0.018f, 0.018f, SuitGlove), new(0.279f * s, 0.775f, 0.145f, 0.015f, 0.015f, SuitGlove));
            if (!f.Detail) continue;
            // a hose from the pack over the shoulder to the chest pack
            f.Tube(Skin.Plain, Limb.Trunk, 5, 2, new(0.105f * s, 1.455f, 0.02f, 0.020f, 0.024f, SuitDark), new(0.130f * s, 1.425f, 0.125f, 0.018f, 0.020f, SuitDark), new(0.128f * s, 1.33f, 0.176f, 0.017f, 0.017f, SuitDark), new(0.100f * s, 1.26f, 0.195f, 0.017f, 0.017f, SuitDark));
        }
        f.Tube(Skin.Plain, Limb.Trunk, 14, 2.5f, new(0, 0.82f, 0, 0.150f, 0.115f, SuitFabric), new(0, 0.90f, 0, 0.188f, 0.140f, SuitFabric), new(0, 1.03f, 0, 0.180f, 0.138f, SuitFabric));   // brief
        f.Tube(Skin.Plain, Limb.Trunk, 14, 2.5f, new(0, 1.015f, 0, 0.196f, 0.152f, SuitGrey), new(0, 1.06f, 0, 0.196f, 0.152f, SuitGrey));                                                       // waist bearing
        f.Tube(Skin.Plain, Limb.Trunk, 14, 2.8f, new(0, 1.05f, 0, 0.182f, 0.140f, SuitWhite), new(0, 1.14f, 0.004f, 0.200f, 0.156f, SuitWhite), new(0, 1.26f, 0.006f, 0.212f, 0.164f, SuitWhite),
            new(0, 1.36f, 0.002f, 0.212f, 0.156f, SuitWhite), new(0, 1.43f, 0, 0.176f, 0.140f, SuitWhite), new(0, 1.465f, 0, 0.130f, 0.125f, SuitWhite));                                       // hard upper torso
        // the chest pack: controls, a lit display
        f.Box(Skin.Plain, Limb.Trunk, new Vector3(0, 1.225f, 0.185f), new Vector3(0.21f, 0.13f, 0.07f), SuitGrey, -12);
        if (f.Detail)
        {
            f.Box(Skin.Plain, Limb.Trunk, new Vector3(-0.03f, 1.245f, 0.222f), new Vector3(0.10f, 0.05f, 0.012f), SuitScreen, -12);
            f.Box(Skin.Plain, Limb.Trunk, new Vector3(0.065f, 1.245f, 0.222f), new Vector3(0.03f, 0.03f, 0.02f), new Color(0.85f, 0.42f, 0.12f), -12);
            for (int i = -1; i <= 1; i++) f.Box(Skin.Plain, Limb.Trunk, new Vector3(0.055f * i, 1.195f, 0.215f), new Vector3(0.03f, 0.022f, 0.016f), SuitDark, -12);
        }
        // the life-support pack: a rounded case, the lid in the wearer's colour, a grille, two bottles at its foot
        f.Tube(Skin.Plain, Limb.Trunk, 14, 6, new(0, 0.93f, -0.265f, 0.190f, 0.085f, SuitWhite), new(0, 0.955f, -0.268f, 0.214f, 0.108f, SuitWhite), new(0, 1.44f, -0.268f, 0.214f, 0.112f, SuitWhite));
        f.Tube(Skin.Own, Limb.Trunk, 14, 6, new(0, 1.435f, -0.268f, 0.220f, 0.118f, White), new(0, 1.49f, -0.266f, 0.216f, 0.114f, White), new(0, 1.525f, -0.260f, 0.186f, 0.086f, White));
        if (f.Detail)
        {
            f.Tube(Skin.Plain, Limb.Trunk, 14, 6, new(0, 1.055f, -0.268f, 0.219f, 0.114f, SuitGrey), new(0, 1.09f, -0.268f, 0.219f, 0.114f, SuitGrey));
            f.Box(Skin.Plain, Limb.Trunk, new Vector3(0, 1.26f, -0.380f), new Vector3(0.24f, 0.20f, 0.012f), SuitGrey);
            for (int i = 0; i < 4; i++) f.Box(Skin.Plain, Limb.Trunk, new Vector3(0, 1.19f + i * 0.047f, -0.388f), new Vector3(0.20f, 0.018f, 0.010f), SuitDark);
            f.Box(Skin.Own, Limb.Trunk, new Vector3(0.155f, 1.26f, -0.381f), new Vector3(0.03f, 0.20f, 0.012f), White);
            foreach (float s in Sides) f.Tube(Skin.Plain, Limb.Trunk, 8, 2, new(0.10f * s, 0.90f, -0.275f, 0.040f, 0.040f, SuitGrey), new(0.10f * s, 0.915f, -0.275f, 0.062f, 0.062f, SuitGrey), new(0.10f * s, 1.02f, -0.275f, 0.062f, 0.062f, SuitGrey));
            f.Tube(Skin.Plain, Limb.Trunk, 4, 2, new(-0.185f, 1.50f, -0.30f, 0.008f, 0.008f, SuitDark), new(-0.185f, 1.80f, -0.32f, 0.004f, 0.004f, SuitDark));   // whip aerial
        }
        f.Tube(Skin.Plain, Limb.Trunk, 14, 2, new(0, 1.455f, 0, 0.148f, 0.150f, SuitGrey), new(0, 1.492f, 0, 0.150f, 0.152f, SuitGrey));   // neck ring
        Ring[] helmet =
        [
            new(0, 1.48f, 0, 0.132f, 0.136f, SuitWhite), new(0, 1.53f, 0, 0.158f, 0.162f, SuitWhite), new(0, 1.59f, 0, 0.168f, 0.173f, SuitWhite), new(0, 1.65f, 0, 0.166f, 0.170f, SuitWhite),
            new(0, 1.71f, -0.002f, 0.146f, 0.150f, SuitWhite), new(0, 1.755f, -0.004f, 0.104f, 0.108f, SuitWhite), new(0, 1.778f, -0.005f, 0.050f, 0.052f, SuitWhite),
        ];
        f.Tube(Skin.Plain, Limb.Head, 16, 2, helmet);
        Ring H(float y) => At(helmet, y);
        f.Sheet(Skin.Plain, Limb.Head, true, 12, 0, SuitDark, (H(1.500f), 0.005f, 55), (H(1.525f), 0.009f, 72), (H(1.60f), 0.011f, 80), (H(1.68f), 0.010f, 72), (H(1.715f), 0.007f, 52));   // the visor's frame
        f.Sheet(Skin.Visor, Limb.Head, true, 12, 0, White, (H(1.515f), 0.008f, 46), (H(1.545f), 0.018f, 61), (H(1.60f), 0.024f, 68), (H(1.66f), 0.020f, 62), (H(1.698f), 0.010f, 44));
        if (f.Detail) f.Sheet(Skin.Plain, Limb.Head, true, 10, 0, SuitWhite, (H(1.690f), 0.030f, 60), (H(1.712f), 0.034f, 66), (H(1.745f), 0.012f, 62));   // the brim over it
        foreach (float s in Sides)
        {
            f.Box(Skin.Plain, Limb.Head, new Vector3(0.160f * s, 1.683f, 0.028f), new Vector3(0.05f, 0.05f, 0.075f), SuitGrey);
            f.Box(Skin.Lamp, Limb.Head, new Vector3(0.160f * s, 1.683f, 0.067f), new Vector3(0.038f, 0.036f, 0.008f), White);
        }
    }

    /// <summary>The stack's ring at height y, between the two it lies between.</summary>
    private static Ring At(Ring[] rings, float y)
    {
        int j = 0;
        while (j + 2 < rings.Length && rings[j + 1].Y < y) j++;
        var (a, b) = (rings[j], rings[j + 1]);
        float t = Mathf.Clamp((y - a.Y) / (b.Y - a.Y), 0, 1);
        return new Ring(Mathf.Lerp(a.X, b.X, t), y, Mathf.Lerp(a.Z, b.Z, t), Mathf.Lerp(a.Rx, b.Rx, t), Mathf.Lerp(a.Rz, b.Rz, t), a.C);
    }

    // ---- indoors -------------------------------------------------------------------------------------------------------------------------------

    /// <summary>How many hair styles the mesh carries (Sheet's style 1 and up); a shader picks each person's and folds the others away. One more number than that is a shaved head.</summary>
    public const int HairStyles = 5;

    private static void PersonFigure(Figure f)
    {
        foreach (float s in Sides)
        {
            float x = 0.092f * s;
            f.Tube(Skin.Plain, Limb.Leg, 9, 2.4f, new(x, 0, 0.034f, 0.045f, 0.128f, Sole), new(x, 0.028f, 0.034f, 0.047f, 0.131f, Sole));
            f.Tube(Skin.Plain, Limb.Leg, 9, 2.3f, new(x, 0.025f, 0.034f, 0.044f, 0.126f, Shoe), new(x, 0.065f, 0.028f, 0.043f, 0.116f, Shoe), new(x, 0.100f, 0.002f, 0.044f, 0.080f, Shoe), new(x, 0.175f, -0.006f, 0.050f, 0.060f, Shoe));
            f.Tube(Skin.Own, Limb.Leg, 9, 2.1f, new(x, 0.135f, -0.006f, 0.060f, 0.068f, Shade(0.72f)), new(x, 0.175f, -0.006f, 0.062f, 0.070f, Shade(0.86f)), new(x, 0.34f, -0.012f, 0.060f, 0.070f, White), new(x, 0.47f, 0, 0.056f, 0.062f, White),
                new(x, 0.53f, 0.004f, 0.060f, 0.066f, White), new(x, 0.70f, 0.004f, 0.074f, 0.084f, White), new(0.084f * s, 0.86f, 0, 0.080f, 0.100f, Shade(0.8f)));
            f.Tube(Skin.Own, Limb.Arm, 8, 2, new(0.150f * s, 1.435f, -0.002f, 0.030f, 0.044f, White, 0.1f), new(0.184f * s, 1.405f, -0.002f, 0.052f, 0.060f, White, 0.7f), new(0.204f * s, 1.33f, 0, 0.055f, 0.060f, White), new(0.219f * s, 1.23f, 0, 0.049f, 0.053f, White),
                new(0.229f * s, 1.14f, 0.006f, 0.044f, 0.047f, White), new(0.234f * s, 1.05f, 0.022f, 0.044f, 0.047f, White), new(0.237f * s, 0.93f, 0.042f, 0.036f, 0.039f, Shade(0.9f)));
            f.Tube(Skin.Own, Limb.Arm, 8, 2, new(0.237f * s, 0.945f, 0.040f, 0.041f, 0.044f, Shade(0.7f)), new(0.238f * s, 0.905f, 0.046f, 0.040f, 0.043f, Shade(0.7f)));   // cuff
            f.Tube(Skin.Bare, Limb.Arm, 7, 2.3f, new(0.238f * s, 0.915f, 0.046f, 0.024f, 0.028f, White), new(0.238f * s, 0.875f, 0.052f, 0.022f, 0.036f, White), new(0.237f * s, 0.83f, 0.057f, 0.021f, 0.041f, White), new(0.234f * s, 0.785f, 0.060f, 0.018f, 0.035f, White), new(0.230f * s, 0.745f, 0.060f, 0.012f, 0.024f, White));
            if (f.Detail) f.Tube(Skin.Bare, Limb.Arm, 5, 2, new(0.228f * s, 0.865f, 0.083f, 0.012f, 0.013f, White), new(0.222f * s, 0.81f, 0.103f, 0.010f, 0.010f, White));
        }
        f.Tube(Skin.Own, Limb.Trunk, 14, 2.5f, new(0, 0.80f, 0, 0.112f, 0.086f, Shade(0.6f)), new(0, 0.86f, 0, 0.158f, 0.112f, Shade(0.85f)), new(0, 0.94f, 0, 0.156f, 0.113f, White), new(0, 1.01f, 0, 0.142f, 0.103f, Shade(0.85f)),
            new(0, 1.09f, 0.002f, 0.146f, 0.105f, White), new(0, 1.21f, 0.008f, 0.163f, 0.117f, White), new(0, 1.32f, 0.004f, 0.174f, 0.114f, White), new(0, 1.40f, -0.002f, 0.158f, 0.096f, White), new(0, 1.445f, -0.006f, 0.106f, 0.076f, White), new(0, 1.465f, -0.008f, 0.066f, 0.060f, Shade(0.7f)));
        f.Tube(Skin.Plain, Limb.Trunk, 14, 2.5f, new(0, 0.985f, 0, 0.152f, 0.112f, Belt), new(0, 1.020f, 0, 0.150f, 0.111f, Belt));
        f.Tube(Skin.Own, Limb.Trunk, 12, 2, new(0, 1.435f, -0.006f, 0.086f, 0.076f, Shade(0.75f)), new(0, 1.478f, -0.008f, 0.069f, 0.066f, Shade(0.75f)));   // collar
        f.Tube(Skin.Bare, Limb.Trunk, 10, 2, new(0, 1.43f, -0.008f, 0.050f, 0.050f, Shade(0.7f)), new(0, 1.50f, -0.004f, 0.047f, 0.050f, Shade(0.72f)), new(0, 1.555f, 0, 0.046f, 0.054f, Shade(0.62f)));
        if (f.Detail)
        {
            f.Box(Skin.Plain, Limb.Trunk, new Vector3(0, 1.002f, 0.111f), new Vector3(0.045f, 0.034f, 0.012f), Buckle);
            f.Box(Skin.Plain, Limb.Trunk, new Vector3(0.150f, 0.975f, 0.02f), new Vector3(0.035f, 0.10f, 0.085f), Belt);                                   // a pouch
            f.Box(Skin.Plain, Limb.Trunk, new Vector3(-0.152f, 0.985f, 0.01f), new Vector3(0.028f, 0.075f, 0.045f), Shirt);                                // the radio
            f.Tube(Skin.Plain, Limb.Trunk, 12, 2, new(0, 1.468f, -0.008f, 0.060f, 0.058f, Shirt), new(0, 1.49f, -0.008f, 0.055f, 0.055f, Shirt));          // the shirt in the collar
        }
        Ring[] head =
        [
            new(0, 1.522f, 0.034f, 0.026f, 0.036f, White), new(0, 1.535f, 0.024f, 0.045f, 0.062f, White), new(0, 1.560f, 0.012f, 0.060f, 0.083f, White), new(0, 1.595f, 0.004f, 0.070f, 0.094f, White), new(0, 1.635f, 0, 0.076f, 0.099f, White),
            new(0, 1.675f, -0.003f, 0.079f, 0.101f, White), new(0, 1.715f, -0.008f, 0.074f, 0.094f, White), new(0, 1.745f, -0.012f, 0.058f, 0.074f, White), new(0, 1.764f, -0.014f, 0.032f, 0.042f, White),
        ];
        f.Tube(Skin.Face, Limb.Head, 16, 2.1f, head);
        if (f.Detail)
        {
            f.Tube(Skin.Bare, Limb.Head, 5, 2, new(0, 1.608f, 0.100f, 0.012f, 0.012f, Shade(0.82f)), new(0, 1.618f, 0.104f, 0.015f, 0.016f, White), new(0, 1.640f, 0.101f, 0.009f, 0.011f, White), new(0, 1.664f, 0.094f, 0.006f, 0.007f, White));   // nose
            foreach (float s in Sides) f.Tube(Skin.Bare, Limb.Head, 5, 2, new(0.076f * s, 1.603f, 0, 0.006f, 0.010f, Shade(0.85f)), new(0.082f * s, 1.625f, -0.004f, 0.009f, 0.018f, White), new(0.083f * s, 1.650f, -0.006f, 0.008f, 0.019f, White), new(0.078f * s, 1.662f, -0.006f, 0.004f, 0.010f, White));
        }
        Ring H(float y) => At(head, y);
        var top = new Ring(0, 1.768f, -0.014f, 0.022f, 0.028f, White);
        void Hair(int style, params (Ring, float, float)[] rows) => f.Sheet(Skin.Hair, Limb.Head, false, 14, style, White, rows);
        // cropped, neat round the ears
        Hair(1, (H(1.585f), 0.002f, 50), (H(1.62f), 0.004f, 64), (H(1.655f), 0.006f, 84), (H(1.69f), 0.008f, 108), (H(1.712f), 0.009f, 138), (H(1.735f), 0.010f, 180), (H(1.752f), 0.011f, 180), (top with { Y = 1.776f }, 0.010f, 180), (top with { Y = 1.780f }, -0.020f, 180));
        if (!f.Detail) return;
        // swept back and full on top
        Hair(2, (H(1.575f), 0.003f, 52), (H(1.62f), 0.006f, 66), (H(1.655f), 0.009f, 84), (H(1.69f), 0.012f, 108), (H(1.712f), 0.014f, 140), (H(1.728f) with { Z = -0.006f }, 0.018f, 180), (H(1.752f) with { Z = -0.004f }, 0.026f, 180), (top with { Y = 1.788f, Z = -0.006f }, 0.026f, 180), (top with { Y = 1.796f }, -0.018f, 180));
        // to the jaw
        Hair(3, (H(1.56f) with { Y = 1.510f, Z = -0.010f }, 0.010f, 88), (H(1.57f), 0.018f, 92), (H(1.62f), 0.016f, 96), (H(1.67f), 0.013f, 104), (H(1.700f), 0.012f, 120), (H(1.722f), 0.012f, 150), (H(1.738f), 0.012f, 180), (H(1.755f), 0.013f, 180), (top with { Y = 1.779f }, 0.012f, 180), (top with { Y = 1.783f }, -0.020f, 180));
        // pulled into a knot
        Hair(4, (H(1.585f), 0.003f, 58), (H(1.62f), 0.005f, 72), (H(1.655f), 0.006f, 88), (H(1.69f), 0.007f, 110), (H(1.712f), 0.008f, 142), (H(1.735f), 0.008f, 180), (H(1.752f), 0.009f, 180), (top with { Y = 1.774f }, 0.008f, 180), (top with { Y = 1.778f }, -0.020f, 180));
        var knot = new Ring(0, 1.70f, -0.118f, 0, 0, White);
        Hair(4, (knot with { Y = 1.662f }, 0.012f, 180), (knot with { Y = 1.675f }, 0.034f, 180), (knot with { Y = 1.70f }, 0.042f, 180), (knot with { Y = 1.727f }, 0.034f, 180), (knot with { Y = 1.742f }, 0.010f, 180));
        // a round head of curls
        Hair(5, (H(1.575f), 0.018f, 82), (H(1.61f), 0.034f, 90), (H(1.65f), 0.046f, 98), (H(1.69f), 0.048f, 118), (H(1.715f), 0.046f, 150), (H(1.735f), 0.050f, 180), (H(1.752f), 0.054f, 180), (top with { Y = 1.80f }, 0.060f, 180), (top with { Y = 1.826f }, 0.022f, 180), (top with { Y = 1.830f }, -0.020f, 180));
    }
}
