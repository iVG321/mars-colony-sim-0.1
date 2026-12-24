namespace MarsColony.View;

/// <summary>What a board says. Metres: the distance on it, in whole metres (0: none).</summary>
public readonly record struct SignFace(SignKind Kind, int Metres = 0);
public enum SignKind { Reactor, Triangle, Electric }

/// <summary>
/// Every warning sign on the map in one draw: a board, and an atlas of the faces in use that is drawn once with the console's own lettering
/// and again only when a face it lacks turns up. The wear on the paint is the shader's (signs.gdshader).
/// </summary>
public sealed partial class SignBoards : MultiMeshInstance3D
{
    /// <summary>The board (m); a smaller one is the same board scaled.</summary>
    public const float W = 0.72f, H = 0.92f, Thick = 0.025f;
    const int PxW = 288, PxH = 368;

    readonly ShaderMaterial _paint = new() { Shader = GD.Load<Shader>("res://art/shaders/signs.gdshader") };
    readonly List<SignFace> _faces = new();

    public SignBoards()
    {
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = Board() };
        MaterialOverride = _paint;
    }

    /// <summary>The boards that stand now, their middle at each transform and their face to its +z.</summary>
    public void Set(IReadOnlyList<(Transform3D At, SignFace Face)> boards)
    {
        int had = _faces.Count;
        foreach (var (_, face) in boards) if (!_faces.Contains(face)) _faces.Add(face);
        if (_faces.Count != had) Paint();
        Multimesh.InstanceCount = boards.Count;
        for (int k = 0; k < boards.Count; k++)
        {
            Multimesh.SetInstanceTransform(k, boards[k].At);
            Multimesh.SetInstanceCustomData(k, new Color(_faces.IndexOf(boards[k].Face), k % 61, 0, 0));
        }
    }

    /// <summary>The faces side by side, drawn off screen once and kept as a plain picture with its smaller sizes, so far boards do not shimmer.</summary>
    async void Paint()
    {
        var faces = _faces.ToArray();
        var room = new SubViewport { Size = new Vector2I(PxW * faces.Length, PxH), Disable3D = true, Msaa2D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        room.AddChild(new Faces(faces));
        AddChild(room);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (!IsInstanceValid(this) || !IsInstanceValid(room)) return;
        var picture = room.GetTexture().GetImage();
        room.QueueFree();
        if (picture == null || picture.IsEmpty() || faces.Length != _faces.Count) return;   // no screen to draw on, or a newer atlas is on its way
        picture.GenerateMipmaps();
        _paint.SetShaderParameter("faces", ImageTexture.CreateFromImage(picture));
        _paint.SetShaderParameter("cells", (float)faces.Length);
        _paint.SetShaderParameter("painted", true);
    }

    /// <summary>A thin sheet: the face (red in the vertex colour) with the picture on it, the back and the four edges bare.</summary>
    static ArrayMesh Board()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float x = W / 2, y = H / 2, z = Thick / 2;
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool face)   // from its top left, clockwise as seen
        {
            st.SetNormal((c - a).Cross(b - a).Normalized());
            st.SetColor(face ? Colors.Red : Colors.Black);
            foreach (var (p, uv) in new[] { (a, new Vector2(0, 0)), (b, new Vector2(1, 0)), (c, new Vector2(1, 1)), (a, new Vector2(0, 0)), (c, new Vector2(1, 1)), (d, new Vector2(0, 1)) }) { st.SetUV(uv); st.AddVertex(p); }
        }
        Quad(new(-x, y, z), new(x, y, z), new(x, -y, z), new(-x, -y, z), true);
        Quad(new(x, y, -z), new(-x, y, -z), new(-x, -y, -z), new(x, -y, -z), false);
        Quad(new(-x, y, -z), new(x, y, -z), new(x, y, z), new(-x, y, z), false);
        Quad(new(-x, -y, z), new(x, -y, z), new(x, -y, -z), new(-x, -y, -z), false);
        Quad(new(x, y, z), new(x, y, -z), new(x, -y, -z), new(x, -y, z), false);
        Quad(new(-x, y, -z), new(-x, y, z), new(-x, -y, z), new(-x, -y, -z), false);
        return st.Commit();
    }

    sealed partial class Faces(SignFace[] faces) : Node2D
    {
        static readonly Color Yellow = new(0.95f, 0.70f, 0.07f), Black = new(0.07f, 0.06f, 0.06f);
        const float Rim = 13, Line = 9;

        public override void _Draw()
        {
            for (int i = 0; i < faces.Length; i++)
            {
                DrawSetTransform(new Vector2(i * PxW, 0));
                DrawRect(new Rect2(0, 0, PxW, PxH), Yellow);
                DrawRect(new Rect2(Rim, Rim, PxW - 2 * Rim, PxH - 2 * Rim), Black, false, Line);
                var f = faces[i];
                if (f.Kind == SignKind.Reactor)
                {
                    Trefoil(new Vector2(PxW / 2f, 120), 82);
                    Word("REACTOR", 246, 50);
                    Word("KEEP OUT", 292, 44);
                    Word($"{f.Metres} m", 338, 38);
                }
                else if (f.Kind == SignKind.Triangle)
                {
                    Triangle(new Vector2(PxW / 2f, 134), 108, Black);
                    Word("BEWARE", 280, 50);
                    Word("TRIANGLE", 330, 50);
                }
                else
                {
                    var at = new Vector2(PxW / 2f, 142);
                    Triangle(at, 122, Black);
                    Triangle(at, 94, Yellow);
                    // the bolt
                    DrawColoredPolygon([at + new Vector2(10, -58), at + new Vector2(-24, 10), at + new Vector2(-3, 6)], Black);
                    DrawColoredPolygon([at + new Vector2(10, -58), at + new Vector2(-3, 6), at + new Vector2(1, -8), at + new Vector2(14, -40)], Black);
                    DrawColoredPolygon([at + new Vector2(-6, -1), at + new Vector2(25, -10), at + new Vector2(-1, 46)], Black);
                    Word("HIGH", 280, 50);
                    Word("VOLTAGE", 330, 50);
                }
            }
        }

        /// <summary>The radiation trefoil in its standard shape: a disc, a gap of half its radius, three blades of 60 degrees out to five.</summary>
        void Trefoil(Vector2 c, float outer)
        {
            float r = outer / 5;
            DrawCircle(c, r, Black);
            for (int blade = 0; blade < 3; blade++)
            {
                const int Steps = 14;
                float from = Mathf.DegToRad(blade * 120 + 60);
                var p = new Vector2[2 * (Steps + 1)];
                for (int k = 0; k <= Steps; k++)
                {
                    var way = Vector2.FromAngle(from + Mathf.DegToRad(60f * k / Steps));
                    p[k] = c + way * outer; p[^(k + 1)] = c + way * r * 1.5f;
                }
                DrawColoredPolygon(p, Black);
            }
        }

        void Triangle(Vector2 c, float r, Color ink) => DrawColoredPolygon([c + new Vector2(0, -r), c + new Vector2(r * 0.866f, r * 0.5f), c + new Vector2(-r * 0.866f, r * 0.5f)], ink);

        void Word(string text, float baseline, int size)
        {
            size = MetalPaint.FitSize(MetalPaint.Bold, text, size, 12, PxW - 2 * (Rim + Line + 6));
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2((PxW - MetalPaint.Width(MetalPaint.Bold, text, size)) / 2, baseline), text, size, Black);
        }
    }
}
