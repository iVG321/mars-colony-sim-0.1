using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// The colonists, with the old game's crew figures: suited outside, in clothes inside, lying down asleep or dead.
/// Each frame places every colonist on their leg at the view's sim time (no stepping), written to one MultiMesh buffer
/// per figure part: the same cost for 4 or 1000. Only who can be seen is written: a figure left out costs no triangles in any shadow either.
/// </summary>
public sealed partial class CrewLayer : Node3D
{
    enum Wear { Plain, Band, Coverall, Skin }   // whose colour a part takes

    readonly List<(MultiMesh Mesh, bool Suit, Wear Colour)> _parts = new();
    float[][] _bufs = Array.Empty<float[]>();
    Color[][] _own = Array.Empty<Color[]>();   // by part and colonist: their colours; alpha their own number, 0 to 1
    int[] _used = Array.Empty<int>();
    int _count;
    const int Stride = 20;   // a transform, a colour, the custom data (crew.gdshader)

    // the helmet lamps' light on the ground at night: a quad each, for the nearest few hundred people
    readonly MultiMesh _pools = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new PlaneMesh { Size = new Vector2(3.4f, 5.2f), CenterOffset = new Vector3(0, 0, -2.6f) } };
    MultiMeshInstance3D _poolNode = null!;
    const int MostPools = 400;

    /// <summary>The boot prints the walkers leave.</summary>
    public readonly PrintLayer Prints = new();

    /// <summary>Where each colonist was drawn this frame (their feet), and whether they are alive: for hover, picks and the box.</summary>
    public Vector3[] Drawn { get; private set; } = Array.Empty<Vector3>();
    public bool[] DrawnAlive { get; private set; } = Array.Empty<bool>();
    public bool[] DrawnOutside { get; private set; } = Array.Empty<bool>();

    public override void _Ready()
    {
        var shader = GD.Load<Shader>("res://art/shaders/crew.gdshader");
        void Add(Mesh mesh, bool suit, Wear colour, bool visor = false)
        {
            var mat = new ShaderMaterial { Shader = shader };
            mat.SetShaderParameter("hip", suit ? 0.9f : 0.82f);
            mat.SetShaderParameter("shoulder", suit ? 1.33f : 1.4f);
            mat.SetShaderParameter("arm_x", suit ? 0.23f : 0.19f);
            mat.SetShaderParameter("helmet", suit && !visor ? 1f : 0f);
            mat.SetShaderParameter("visor", visor ? 1f : 0f);
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh };
            AddChild(new MultiMeshInstance3D
            {
                Multimesh = mm, MaterialOverride = mat,
                CastShadow = visor || colour == Wear.Band ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,   // they lie on the suit: its shadow is theirs
            });
            _parts.Add((mm, suit, colour));
        }
        Add(Models.Models.CrewSuit, true, Wear.Plain);
        Add(Models.Models.CrewSuitTrim, true, Wear.Band);
        Add(Models.Models.CrewVisor, true, Wear.Plain, visor: true);
        Add(Models.Models.CrewClothesStanding, false, Wear.Coverall);
        Add(Models.Models.CrewHead, false, Wear.Skin);
        _poolNode = new MultiMeshInstance3D { Multimesh = _pools, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/pool.gdshader") } };
        AddChild(_poolNode);
        AddChild(Prints);
    }

    /// <summary>Hands busy where they stand.</summary>
    static bool AtWork(CrewDoing d) => d is CrewDoing.Chore or CrewDoing.Building or CrewDoing.Tending or CrewDoing.Repairing or CrewDoing.Cleaning or CrewDoing.Operating or CrewDoing.Patching or CrewDoing.Eating or CrewDoing.Washing;

    public const double StepM = 0.75;
    const double ElbowM = 0.36;

    /// <summary>How tall a newborn is drawn beside a grown-up (people.json), and a sol's length (s). Set by the session.</summary>
    public static float ChildHeight = 1; public static double SolS = 88775;
    /// <summary>Where colonist c is drawn at sim time t: position and facing. Their feet are on the ground as it stands (OnLand), or on the
    /// floor of the room, which stands on its own levelled ground.</summary>
    public static Transform3D Place(CrewMemberSnap c, double t, float indoorY)
    {
        t = WalkTime(c, t);
        var (x, y) = LockLayer.Current is { } locks ? locks.At(c, t) : c.At(t);   // off the airlock's shell (LockLayer)
        var (dx, dy) = c.Heading(t); // the stretch of the leg they are on: they turn at each corner
        float yaw = dx * dx + dy * dy > 1e-6 ? Mathf.Atan2((float)dx, (float)-dy) : (c.Index * 1.7f) % Mathf.Tau;
        // a figure faces +z in its own frame; the leg runs (dx, -dy) in the scene
        var basis = new Basis(Vector3.Up, yaw + Mathf.Pi);
        if (c.Child) basis = basis.Scaled(Vector3.One * (ChildHeight + (1 - ChildHeight) * (float)Math.Clamp((t / SolS - c.BornSol) / (c.GrownSol - c.BornSol), 0, 1)));
        float h = OnLand.At(x, y) + (c.Outside ? 0 : indoorY);
        double span = c.T1 - c.T0;
        if (!c.Outside && c.Doing is not (CrewDoing.Dead or CrewDoing.Sleeping))
        {
            // the sim gives a room a handful of spots, and people share them: each stands a little to their own side of one, so two never
            // stand inside each other. On the walk between they come back to the middle, for the doors
            double off = ElbowM;
            if (span > 0 && t > c.T0 && t < c.T1)
            {
                double length = CrewMemberSnap.Length(c.X0, c.Y0, c.X1, c.Y1, c.Via), walked = c.Fraction(t) * length;
                off *= 1 - Math.Clamp(Math.Min(walked, length - walked), 0, 1);
            }
            double side = c.Index * 2.39996;   // the golden angle: neighbours in the list stand well apart
            x += off * Math.Cos(side); y += off * Math.Sin(side);
        }
        if (span > 0 && t > c.T0 && t < c.T1 && c.Doing is not (CrewDoing.Dead or CrewDoing.Sleeping))
        {
            // a step every StepM along the leg: the hips drop as the legs part and rise as they pass (the legs are swung by crew.gdshader)
            double walked = c.Fraction(t) * CrewMemberSnap.Length(c.X0, c.Y0, c.X1, c.Y1, c.Via);
            float phase = (float)(walked / StepM * Math.PI);
            h -= 0.07f * Mathf.Sin(phase) * Mathf.Sin(phase);
            basis = basis * new Basis(Vector3.Forward, 0.045f * Mathf.Cos(phase));
        }
        if (c.Doing is CrewDoing.Sleeping or CrewDoing.Dead)
        {
            basis = basis * new Basis(Vector3.Right, -Mathf.Pi / 2);
            h += c.Doing == CrewDoing.Sleeping ? 0.55f : 0.12f;
        }
        return new Transform3D(basis, new Vector3((float)x, h, (float)-y));
    }

    // ---- catching up a walk the view learnt of late
    // The view draws up to a tick past the newest snapshot along each colonist's walk. A colonist who arrives inside that tick and sets off
    // again starts the new walk at their arrival time, but the snapshot that shows it lands only at the tick's end: drawn on the sim's clock
    // they would pop forward along it (up to a tick's walk, 3.6 m at 1x). Instead a walk seen late is played from its start, where they
    // stood, a little quicker than the sim's until it meets the sim's clock (by its end, at most 3x). Per colonist: two doubles and a flag.
    static double[] s_legT0 = Array.Empty<double>(), s_seenAt = Array.Empty<double>();
    static bool[] s_late = Array.Empty<bool>();
    const double MostCatchUp = 3;

    /// <summary>The time on colonist c's walk to draw them at for view time t: t itself, unless their walk was seen late (see above).</summary>
    public static double WalkTime(CrewMemberSnap c, double t)
    {
        int i = c.Index;
        if ((uint)i >= (uint)s_late.Length || !s_late[i] || s_legT0[i] != c.T0) return t;
        double span = c.T1 - c.T0, seen = s_seenAt[i];
        double end = Math.Max(c.T1, seen + span / MostCatchUp);
        if (t >= end) return t;
        return Math.Max(c.T0, c.T0 + (t - seen) / (end - seen) * span);
    }

    /// <summary>Once a frame, before drawing: a walk that started before the view's time and set off from where the colonist was drawn
    /// last frame is a walk seen late.</summary>
    void SeeWalks(IReadOnlyList<CrewMemberSnap> crew, double t, bool drawnBefore)
    {
        int n = crew.Count;
        if (s_late.Length < n)
        {
            int old = s_late.Length;
            Array.Resize(ref s_legT0, n); Array.Resize(ref s_seenAt, n); Array.Resize(ref s_late, n);
            for (int i = old; i < n; i++) s_legT0[i] = double.NaN;
        }
        for (int k = 0; k < n; k++)
        {
            var c = crew[k];
            int i = c.Index;
            if ((uint)i >= (uint)n || s_legT0[i] == c.T0) continue;
            s_legT0[i] = c.T0; s_late[i] = false;
            if (!drawnBefore || k >= Drawn.Length || c.T1 <= c.T0 || t <= c.T0 || c.Doing is CrewDoing.Dead or CrewDoing.Sleeping) continue;
            float dx = Drawn[k].X - (float)c.X0, dy = -Drawn[k].Z - (float)c.Y0;
            if (dx * dx + dy * dy > 0.25f) continue;   // not standing at its start last frame (an order cut, a lock): drawn as it is
            s_late[i] = true; s_seenAt[i] = t;
        }
    }

    /// <summary>How far along their walk they are at time t, in steps' phase (pi a step), and whether they are walking.</summary>
    static (float Phase, bool Walking) Gait(CrewMemberSnap c, double t)
    {
        t = WalkTime(c, t);
        if (c.T1 <= c.T0 || t <= c.T0 || t >= c.T1 || c.Doing is CrewDoing.Dead or CrewDoing.Sleeping) return (0, false);
        double walked = c.Fraction(t) * CrewMemberSnap.Length(c.X0, c.Y0, c.X1, c.Y1, c.Via);
        return ((float)(walked / StepM * Math.PI % (2 * Math.PI)), true);
    }

    static int Mix(int i) => (int)((uint)(i * 2654435761u) >> 8);   // so neighbours in the list do not run through the colours in order

    public void Draw(IReadOnlyList<CrewMemberSnap> crew, double t, float indoorY, Vector3 focus, float viewM, float night, bool roofsOff)
    {
        int n = crew.Count;
        bool drawnBefore = n == _count;
        SeeWalks(crew, t, drawnBefore);
        if (n != _count)
        {
            _count = n;
            _bufs = new float[_parts.Count][]; _own = new Color[_parts.Count][]; _used = new int[_parts.Count];
            for (int p = 0; p < _parts.Count; p++) { _parts[p].Mesh.InstanceCount = n; _bufs[p] = new float[n * Stride]; _own[p] = new Color[n]; }
            Drawn = new Vector3[n]; DrawnAlive = new bool[n]; DrawnOutside = new bool[n];
            for (int i = 0; i < n; i++)
                for (int p = 0; p < _parts.Count; p++)
                {
                    int m = Mix(crew[i].Index);
                    var c = _parts[p].Colour switch
                    {
                        Wear.Band => ViewStyle.SuitBand[m % ViewStyle.SuitBand.Length], Wear.Coverall => ViewStyle.Coverall[m % ViewStyle.Coverall.Length],
                        Wear.Skin => ViewStyle.Skin[m / 11 % ViewStyle.Skin.Length], _ => Colors.White,
                    };
                    _own[p][i] = c with { A = m % 997 / 997f };
                }
        }
        Array.Clear(_used);
        int pools = 0;
        float reach = Mathf.Max(60, viewM * 2);   // what the screen can show, about
        Prints.BeginFrame(focus, viewM);
        bool dark = night > 0.02f;
        if (dark && _pools.InstanceCount == 0) _pools.InstanceCount = MostPools;
        for (int i = 0; i < n; i++)
        {
            var c = crew[i];
            var xf = Place(c, t, indoorY);
            bool inCycle = LockLayer.Current?.Hidden(c) == true || c.Doing == CrewDoing.Driving;   // in a running suitport cycle (in the suit or the vestibule) or aboard a vehicle: not drawn
            Drawn[i] = xf.Origin; DrawnAlive[i] = c.Alive; DrawnOutside[i] = c.Outside;
            var (phase, walking) = Gait(c, t);
            float work = !walking && AtWork(c.Doing) ? 1 : 0, walk = walking ? 1 : 0;
            if (!walking && c.Doing == CrewDoing.Exercising) { walk = 1; phase = (float)(Time.GetTicksMsec() / 1000.0 * 7 % (2 * Math.PI)); }   // on the treadmill
            if (!inCycle && (c.Outside || roofsOff) && SeenMesh.Sees(xf.Origin, 1, 1.8f))
            {
                var b = xf.Basis;
                for (int p = 0; p < _parts.Count; p++)
                {
                    if (_parts[p].Suit != c.Outside) continue;
                    var buf = _bufs[p];
                    var own = _own[p][i];
                    int o = _used[p]++ * Stride;
                    buf[o + 0] = b.Column0.X; buf[o + 1] = b.Column1.X; buf[o + 2] = b.Column2.X; buf[o + 3] = xf.Origin.X;
                    buf[o + 4] = b.Column0.Y; buf[o + 5] = b.Column1.Y; buf[o + 6] = b.Column2.Y; buf[o + 7] = xf.Origin.Y;
                    buf[o + 8] = b.Column0.Z; buf[o + 9] = b.Column1.Z; buf[o + 10] = b.Column2.Z; buf[o + 11] = xf.Origin.Z;
                    buf[o + 12] = own.R; buf[o + 13] = own.G; buf[o + 14] = own.B; buf[o + 15] = 1;
                    buf[o + 16] = phase; buf[o + 17] = walk; buf[o + 18] = work; buf[o + 19] = own.A;
                }
            }
            if (!c.Outside || !c.Alive || inCycle) continue;
            if (walking) Prints.Walk(c, WalkTime(c, t));
            if (dark && pools < MostPools && xf.Origin.DistanceSquaredTo(focus) < reach * reach)
            {
                var fwd = xf.Basis.Z.Normalized(); fwd.Y = 0;
                var from = xf.Origin + fwd * 0.3f; from.Y = OnLand.At(from.X, -from.Z);
                var to = from + fwd * 5f; to.Y = OnLand.At(to.X, -to.Z);
                var back = (from - to).Normalized();   // the quad's -z runs away from the lamp
                var side = Vector3.Up.Cross(back).Normalized();
                _pools.SetInstanceTransform(pools, new Transform3D(new Basis(side, back.Cross(side), back), from + new Vector3(0, 0.06f, 0)));
                _pools.SetInstanceColor(pools++, ViewStyle.LampPool with { A = 0.9f });
            }
        }
        for (int p = 0; p < _parts.Count; p++) { _parts[p].Mesh.Buffer = _bufs[p]; _parts[p].Mesh.VisibleInstanceCount = _used[p]; }
        _pools.VisibleInstanceCount = pools;
        _poolNode.Visible = pools > 0;
        Prints.EndFrame();
    }
}
