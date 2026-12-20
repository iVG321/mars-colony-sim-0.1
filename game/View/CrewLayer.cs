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

    public static Transform3D Place(CrewMemberSnap c, double t, float indoorY)
    {
        var (x, y) = LockLayer.Current is { } locks ? locks.At(c, t) : c.At(t);   // off the airlock's shell (LockLayer)
        var (dx, dy) = c.Heading(t); // the stretch of the leg they are on: they turn at each corner
        float yaw = dx * dx + dy * dy > 1e-6 ? Mathf.Atan2((float)dx, (float)-dy) : (c.Index * 1.7f) % Mathf.Tau;
        // a figure faces +z in its own frame; the leg runs (dx, -dy) in the scene
        var basis = new Basis(Vector3.Up, yaw + Mathf.Pi);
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

    public void Draw(IReadOnlyList<CrewMemberSnap> crew, double t, float indoorY)
    {
        int n = crew.Count;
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
            bool inCycle = LockLayer.Current?.Hidden(c) == true;   // in a running suitport cycle: in the suit or the vestibule, not drawn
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
