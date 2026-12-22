namespace MarsColony.View.Models;

/// The crew's figures (props pass, Ivo 2026-12-08: everything that isn't a building).
public static partial class Models
{
    private static readonly Color SuitWhite = new(0.93f, 0.93f, 0.91f), SuitGrey = new(0.62f, 0.63f, 0.65f), SuitDark = new(0.22f, 0.22f, 0.24f),
        SuitFabric = new(0.86f, 0.86f, 0.83f);

    private static ArrayMesh? _suit, _suitTrim, _suitVisor, _clothesStand, _clothesSit, _crewHead;

    public static ArrayMesh CrewSuit => _suit ??= Bake(SuitBody);

    public static ArrayMesh CrewSuitTrim => _suitTrim ??= Bake(SuitTrim);

    public static ArrayMesh CrewVisor => _suitVisor ??= Bake(p => p.Ball(1f, Vector3.Zero, Colors.White, squash: new Vector3(0.155f, 0.13f, 0.13f), rings: 4, segs: 10), at: new Vector3(0, 1.6f, 0.065f));

    public static ArrayMesh CrewClothesStanding => _clothesStand ??= Bake(ClothesStanding);

    public static ArrayMesh CrewClothesSeated => _clothesSit ??= Bake(ClothesSeated);

    public static ArrayMesh CrewHead => _crewHead ??= Bake(Head);

    private sealed class CrewParts
    {
        public readonly List<(Mesh, Transform3D, Color)> Parts = new();
        private static readonly Dictionary<(int, int), SphereMesh> Balls = new();
        private static readonly Dictionary<int, CylinderMesh> Cyls = new();

        public void Box(Vector3 size, Vector3 at, Color c, Vector3 rotDeg = default) =>
            Parts.Add((UnitBox, new Transform3D(Basis.FromEuler(rotDeg * (Mathf.Pi / 180f)) * Basis.FromScale(size), at), c));

        public void Cyl(float r, float h, Vector3 at, Color c, Vector3 rotDeg = default, int seg = 8, float rz = -1f)
        {
            if (!Cyls.TryGetValue(seg, out var mesh)) Cyls[seg] = mesh = new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 1f, RadialSegments = seg, Rings = 1 };
            Parts.Add((mesh, new Transform3D(Basis.FromEuler(rotDeg * (Mathf.Pi / 180f)) * Basis.FromScale(new Vector3(r, h, rz < 0 ? r : rz)), at), c));
        }

        public void Ball(float r, Vector3 at, Color c, Vector3? squash = null, int rings = 5, int segs = 10)
        {
            if (!Balls.TryGetValue((rings, segs), out var mesh)) Balls[(rings, segs)] = mesh = new SphereMesh { Radius = 1f, Height = 2f, Rings = rings, RadialSegments = segs };
            Parts.Add((mesh, new Transform3D(Basis.FromScale(squash ?? Vector3.One * r), at), c));
        }

        public void Limb(Vector3 a, Vector3 b, float r, Color c, int seg = 7)
        {
            if (!Cyls.TryGetValue(seg, out var mesh)) Cyls[seg] = mesh = new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 1f, RadialSegments = seg, Rings = 1 };
            var up = (b - a).Normalized();
            var basis = up.IsEqualApprox(Vector3.Up) ? Basis.Identity : new Basis(new Quaternion(Vector3.Up, up));
            Parts.Add((mesh, new Transform3D(basis * Basis.FromScale(new Vector3(r, a.DistanceTo(b), r)), (a + b) / 2), c));
        }
    }

    private static ArrayMesh Bake(Action<CrewParts> look, Vector3 at = default)
    {
        var p = new CrewParts();
        look(p);
        if (at != default)
            for (int i = 0; i < p.Parts.Count; i++) p.Parts[i] = (p.Parts[i].Item1, p.Parts[i].Item2.Translated(at), p.Parts[i].Item3);
        return MeshMerge.Build(p.Parts);
    }

    // ---- the EVA suit --------------------------------------------------------------------------------------------------------------------------

    private static void SuitBody(CrewParts p)
    {
        foreach (float s in new[] { -1f, 1f })
        {
            float x = 0.115f * s;
            p.Box(new Vector3(0.15f, 0.13f, 0.29f), new Vector3(x, 0.065f, 0.035f), SuitDark);              // boot
            p.Limb(new Vector3(x, 0.12f, 0), new Vector3(x, 0.5f, 0.01f), 0.088f, SuitFabric);              // lower leg
            p.Ball(0.095f, new Vector3(x, 0.5f, 0.02f), SuitGrey, rings: 3, segs: 7);                        // knee bearing
            p.Limb(new Vector3(x, 0.5f, 0.01f), new Vector3(x * 0.95f, 0.9f, 0), 0.1f, SuitFabric);         // thigh
            // the arm hangs a little out from the shoulder bearing, the glove at the hip
            var shoulder = new Vector3(0.27f * s, 1.33f, 0);
            var elbow = new Vector3(0.31f * s, 1.07f, 0.04f);
            var wrist = new Vector3(0.3f * s, 0.84f, 0.08f);
            p.Ball(0.1f, shoulder, SuitGrey, rings: 3, segs: 8);
            p.Limb(shoulder, elbow, 0.082f, SuitFabric);
            p.Limb(elbow, wrist, 0.072f, SuitFabric);
            p.Box(new Vector3(0.1f, 0.13f, 0.11f), wrist + new Vector3(0, -0.07f, 0.01f), SuitDark);         // glove
        }
        p.Box(new Vector3(0.36f, 0.2f, 0.26f), new Vector3(0, 0.95f, 0), SuitFabric);                        // brief
        p.Box(new Vector3(0.4f, 0.06f, 0.27f), new Vector3(0, 1.06f, 0), SuitGrey);                          // waist bearing
        p.Cyl(0.23f, 0.38f, new Vector3(0, 1.26f, 0), SuitWhite, seg: 10, rz: 0.16f);                       // hard upper torso
        p.Box(new Vector3(0.2f, 0.12f, 0.08f), new Vector3(0, 1.25f, 0.17f), SuitGrey, new Vector3(-15, 0, 0)); // the chest display
        p.Box(new Vector3(0.12f, 0.04f, 0.02f), new Vector3(0, 1.28f, 0.215f), SuitDark, new Vector3(-15, 0, 0));
        // the life-support pack on the back: its body, a grey frame, and the lid (team trim) on top
        p.Box(new Vector3(0.44f, 0.56f, 0.22f), new Vector3(0, 1.22f, -0.27f), SuitWhite);
        p.Box(new Vector3(0.46f, 0.05f, 0.24f), new Vector3(0, 0.95f, -0.27f), SuitGrey);
        p.Box(new Vector3(0.05f, 0.5f, 0.04f), new Vector3(0.2f, 1.22f, -0.39f), SuitGrey);
        p.Box(new Vector3(0.05f, 0.5f, 0.04f), new Vector3(-0.2f, 1.22f, -0.39f), SuitGrey);
        p.Cyl(0.15f, 0.06f, new Vector3(0, 1.47f, 0), SuitGrey, seg: 10);                                    // neck ring
        p.Ball(0.165f, new Vector3(0, 1.6f, 0), SuitWhite, rings: 5, segs: 12);                              // helmet shell
        p.Box(new Vector3(0.06f, 0.04f, 0.06f), new Vector3(0.14f, 1.68f, 0.02f), SuitDark);                // helmet lamps
        p.Box(new Vector3(0.06f, 0.04f, 0.06f), new Vector3(-0.14f, 1.68f, 0.02f), SuitDark);
    }

    private static void SuitTrim(CrewParts p)
    {
        var w = Colors.White;
        foreach (float s in new[] { -1f, 1f })
        {
            p.Cyl(0.105f, 0.08f, new Vector3(0.275f * s, 1.39f, 0), w, seg: 8);                              // shoulder cap
            p.Cyl(0.093f, 0.05f, new Vector3(0.115f * s, 0.32f, 0.005f), w, seg: 7);                         // shin band
            p.Cyl(0.087f, 0.05f, new Vector3(0.31f * s, 1.12f, 0.035f), w, new Vector3(0, 0, 10 * s), seg: 7); // elbow band
        }
        p.Box(new Vector3(0.45f, 0.06f, 0.23f), new Vector3(0, 1.52f, -0.27f), w);                           // the pack's lid
        p.Box(new Vector3(0.44f, 0.06f, 0.02f), new Vector3(0, 1.38f, -0.385f), w);                          // a stripe across the pack's back
    }

    // ---- indoors -------------------------------------------------------------------------------------------------------------------------------

    private static readonly Color ClothDark = new(0.35f, 0.35f, 0.37f), Shoe = new(0.18f, 0.18f, 0.2f), Hair = new(0.32f, 0.22f, 0.16f);

    private static void Torso(CrewParts p, float hipY, float lean = 0f)
    {
        var w = Colors.White;
        p.Box(new Vector3(0.32f, 0.16f, 0.2f), new Vector3(0, hipY + 0.06f, 0), w);                           // hips
        p.Box(new Vector3(0.34f, 0.05f, 0.21f), new Vector3(0, hipY + 0.15f, 0), ClothDark);                  // belt
        p.Box(new Vector3(0.36f, 0.46f, 0.21f), new Vector3(0, hipY + 0.4f, -lean), w, new Vector3(-lean * 60, 0, 0)); // chest
        p.Box(new Vector3(0.2f, 0.05f, 0.14f), new Vector3(0, hipY + 0.645f, -lean * 1.8f), ClothDark);       // collar
        foreach (float s in new[] { -1f, 1f })
        {
            var shoulder = new Vector3(0.21f * s, hipY + 0.58f, -lean * 1.5f);
            p.Limb(shoulder, new Vector3(0.24f * s, hipY + 0.32f, 0.03f), 0.055f, w);
            p.Limb(new Vector3(0.24f * s, hipY + 0.32f, 0.03f), new Vector3(0.23f * s, hipY + 0.1f, 0.1f), 0.048f, w);
            p.Box(new Vector3(0.07f, 0.08f, 0.07f), new Vector3(0.23f * s, hipY + 0.05f, 0.11f), ClothDark.Lightened(0.6f)); // hand
        }
    }

    private static void ClothesStanding(CrewParts p)
    {
        foreach (float s in new[] { -1f, 1f })
        {
            float x = 0.09f * s;
            p.Box(new Vector3(0.1f, 0.08f, 0.24f), new Vector3(x, 0.04f, 0.03f), Shoe);
            p.Limb(new Vector3(x, 0.08f, 0), new Vector3(x, 0.84f, 0), 0.068f, Colors.White);
        }
        Torso(p, 0.82f);
    }

    private static void ClothesSeated(CrewParts p)
    {
        foreach (float s in new[] { -1f, 1f })
        {
            float x = 0.09f * s;
            p.Box(new Vector3(0.1f, 0.08f, 0.24f), new Vector3(x, 0.04f, 0.42f), Shoe);
            p.Limb(new Vector3(x, 0.08f, 0.38f), new Vector3(x, 0.5f, 0.38f), 0.062f, Colors.White);   // shin
            p.Limb(new Vector3(x, 0.52f, 0.4f), new Vector3(x, 0.52f, -0.02f), 0.07f, Colors.White);    // thigh on the seat
        }
        Torso(p, 0.46f, lean: 0.02f);
    }

    private static void Head(CrewParts p)
    {
        const float up = 1.64f;   // on the collar of a standing figure: the shader swings by height, and the head shares its frame
        p.Ball(1f, new Vector3(0, up, 0), Colors.White, squash: new Vector3(0.1f, 0.12f, 0.11f), rings: 5, segs: 12);
        p.Ball(1f, new Vector3(0, up + 0.035f, -0.018f), Hair.Darkened(0.2f), squash: new Vector3(0.107f, 0.1f, 0.11f), rings: 5, segs: 12);   // hair cap
        p.Cyl(0.045f, 0.08f, new Vector3(0, up - 0.13f, 0), Colors.White, seg: 8);   // neck
    }
}
