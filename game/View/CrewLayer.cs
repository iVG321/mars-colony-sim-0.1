using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The colonists, with the old game's crew figures: suited outside, in clothes inside, lying down asleep or dead.
/// Each frame places every colonist on their leg at the view's sim time (no stepping), written to one MultiMesh buffer
/// per figure part: the same cost for 4 or 1000.
/// </summary>
public sealed partial class CrewLayer : Node3D
{
    readonly List<(MultiMesh Mesh, bool Suit)> _parts = new();
    float[][] _bufs = Array.Empty<float[]>();
    int _count;

    /// <summary>Where each colonist was drawn this frame (their feet), and whether they are alive: for hover, picks and the box.</summary>
    public Vector3[] Drawn { get; private set; } = Array.Empty<Vector3>();
    public bool[] DrawnAlive { get; private set; } = Array.Empty<bool>();
    public bool[] DrawnOutside { get; private set; } = Array.Empty<bool>();

    public override void _Ready()
    {
        var mat = BuildingLayer.VertexMaterial();
        void Add(Mesh mesh, bool suit)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat });
            _parts.Add((mm, suit));
        }
        Add(Models.Models.CrewSuit, true);
        Add(Models.Models.CrewSuitTrim, true);
        Add(Models.Models.CrewVisor, true);
        Add(Models.Models.CrewClothesStanding, false);
        Add(Models.Models.CrewHead, false);
    }

    const double StepM = 0.75;

    /// <summary>Where colonist c is drawn at sim time t: position and facing.</summary>
    /// <summary>The map's ground height under a point outside (sim metres); 0 on the flat build zone. Set by the session.</summary>
    public static Func<double, double, float>? GroundAt;
    /// <summary>How tall a newborn is drawn beside a grown-up (people.json), and a sol's length (s). Set by the session.</summary>
    public static float ChildHeight = 1; public static double SolS = 88775;

    public static Transform3D Place(CrewMemberSnap c, double t, float indoorY)
    {
        t = WalkTime(c, t);
        var (x, y) = LockLayer.Current is { } locks ? locks.At(c, t) : c.At(t);   // off the airlock's shell (LockLayer)
        var (dx, dy) = c.Heading(t); // the stretch of the leg they are on: they turn at each corner
        float yaw = dx * dx + dy * dy > 1e-6 ? Mathf.Atan2((float)dx, (float)-dy) : (c.Index * 1.7f) % Mathf.Tau;
        // a figure faces +z in its own frame; the leg runs (dx, -dy) in the scene
        var basis = new Basis(Vector3.Up, yaw + Mathf.Pi);
        if (c.Child) basis = basis.Scaled(Vector3.One * (ChildHeight + (1 - ChildHeight) * (float)Math.Clamp((t / SolS - c.BornSol) / (c.GrownSol - c.BornSol), 0, 1)));
        float h = c.Outside ? (GroundAt?.Invoke(x, y) ?? 0f) : indoorY;
        double span = c.T1 - c.T0;
        if (span > 0 && t > c.T0 && t < c.T1 && c.Doing is not (CrewDoing.Dead or CrewDoing.Sleeping))
        {
            // a step every StepM along the leg: a bob and a sway, so a walk reads as a walk and not a slide
            double walked = c.Fraction(t) * CrewMemberSnap.Length(c.X0, c.Y0, c.X1, c.Y1, c.Via);
            float phase = (float)(walked / StepM * Math.PI);
            h += 0.06f * Mathf.Abs(Mathf.Sin(phase));
            basis = basis * new Basis(Vector3.Forward, 0.07f * Mathf.Sin(phase));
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

    public void Draw(IReadOnlyList<CrewMemberSnap> crew, double t, float indoorY)
    {
        int n = crew.Count;
        bool drawnBefore = n == _count;
        SeeWalks(crew, t, drawnBefore);
        if (n != _count)
        {
            _count = n;
            _bufs = new float[_parts.Count][];
            for (int p = 0; p < _parts.Count; p++) { _parts[p].Mesh.InstanceCount = n; _bufs[p] = new float[n * 12]; }
            Drawn = new Vector3[n]; DrawnAlive = new bool[n]; DrawnOutside = new bool[n];
        }
        var hidden = new Transform3D(Basis.FromScale(Vector3.Zero), new Vector3(0, -100, 0));
        for (int i = 0; i < n; i++)
        {
            var c = crew[i];
            var xf = Place(c, t, indoorY);
            bool inCycle = LockLayer.Current?.Hidden(c) == true || c.Doing == CrewDoing.Driving;   // in a running suitport cycle (in the suit or the vestibule) or aboard a vehicle: not drawn
            Drawn[i] = xf.Origin; DrawnAlive[i] = c.Alive; DrawnOutside[i] = c.Outside;
            for (int p = 0; p < _parts.Count; p++)
            {
                var use = !inCycle && _parts[p].Suit == c.Outside ? xf : hidden;
                var b = use.Basis;
                var buf = _bufs[p];
                int o = i * 12;
                buf[o + 0] = b.Column0.X; buf[o + 1] = b.Column1.X; buf[o + 2] = b.Column2.X; buf[o + 3] = use.Origin.X;
                buf[o + 4] = b.Column0.Y; buf[o + 5] = b.Column1.Y; buf[o + 6] = b.Column2.Y; buf[o + 7] = use.Origin.Y;
                buf[o + 8] = b.Column0.Z; buf[o + 9] = b.Column1.Z; buf[o + 10] = b.Column2.Z; buf[o + 11] = use.Origin.Z;
            }
        }
        for (int p = 0; p < _parts.Count; p++) _parts[p].Mesh.Buffer = _bufs[p];
    }
}
