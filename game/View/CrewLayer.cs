using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// The colonists: suited outside, in clothes inside, lying down asleep or dead. What their limbs do is Acting's (data/motions.json).
/// Each frame places every colonist on their leg at the view's sim time (no stepping), written to one MultiMesh buffer
/// per figure part: the same cost for 4 or 1000. Only who can be seen is written: a figure left out costs no triangles in any shadow either.
/// </summary>
public sealed partial class CrewLayer : Node3D
{
    enum Role { Near, Far, Shade }
    const float NearPx = 26;   // a person this tall on the screen or more is drawn in full (pixels)

    readonly List<(MultiMesh Mesh, bool Suit, Role Role)> _parts = new();
    float[][] _bufs = Array.Empty<float[]>();
    Color[][] _own = Array.Empty<Color[]>();   // by part and colonist: their colours; alpha their own number, 0 to 1
    int[] _used = Array.Empty<int>();
    int _count;
    const int Stride = 20;   // a transform, a colour, the custom data (crew.gdshader)

    // the helmet lamps' light on the ground at night: a quad each, for the nearest few hundred people
    readonly MultiMesh _pools = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new PlaneMesh { Size = new Vector2(3.4f, 5.2f), CenterOffset = new Vector3(0, 0, -2.6f) } };
    MultiMeshInstance3D _poolNode = null!;
    const int MostPools = 400;

    /// <summary>The blanket over whoever sleeps and the curtain before whoever washes.</summary>
    readonly CoverLayer _covers = new();
    // the suit somebody is working on, on its back on the bench before them: the figure that hangs on the suitports
    readonly MultiMesh _bench = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = Models.Models.CrewFigure(suit: true, detail: true) };
    int _benchN;
    void OnBench(Transform3D stand, int who)
    {
        if (_bench.InstanceCount == 0) { _bench.InstanceCount = 8; AddChild(new MultiMeshInstance3D { Multimesh = _bench, MaterialOverride = Figure(suit: true, detail: true), CustomAabb = new Aabb(Vector3.One * -5000, Vector3.One * 10000) }); }
        if (_benchN >= 8) return;
        // its length runs along the bench: up is the bench's x, its face the ceiling
        var lie = new Basis(new Vector3(0, 0, 1), new Vector3(1, 0, 0), Vector3.Up).Scaled(Vector3.One * 0.86f);
        _bench.SetInstanceTransform(_benchN, new Transform3D(stand.Basis * lie, stand * new Vector3(-0.78f, 1.06f, 0.66f)));
        _bench.SetInstanceCustomData(_benchN++, HangsEmpty(who * 0.618f % 1));
    }
    /// <summary>Where the hot water runs this frame (over their heads): FxLayer lets steam rise there.</summary>
    public readonly List<Vector3> Steam = new();

    /// <summary>The boot prints the walkers leave.</summary>
    public readonly PrintLayer Prints = new();

    /// <summary>Where each colonist was drawn this frame (their feet), and whether they are alive: for hover, picks and the box.</summary>
    public Vector3[] Drawn { get; private set; } = Array.Empty<Vector3>();
    public bool[] DrawnAlive { get; private set; } = Array.Empty<bool>();
    public bool[] DrawnOutside { get; private set; } = Array.Empty<bool>();

    public override void _Ready()
    {
        // each figure three times over: close to the camera in full, further off in few triangles, and that one again as the close one's shadow
        foreach (bool suit in new[] { true, false })
            foreach (var role in new[] { Role.Near, Role.Far, Role.Shade })
            {
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = Models.Models.CrewFigure(suit, detail: role == Role.Near) };
                AddChild(new MultiMeshInstance3D
                {
                    Multimesh = mm, MaterialOverride = Figure(suit, role == Role.Near),
                    CastShadow = role switch { Role.Near => GeometryInstance3D.ShadowCastingSetting.Off, Role.Far => GeometryInstance3D.ShadowCastingSetting.On, _ => GeometryInstance3D.ShadowCastingSetting.ShadowsOnly },
                });
                _parts.Add((mm, suit, role));
            }
        _poolNode = new MultiMeshInstance3D { Multimesh = _pools, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/pool.gdshader") } };
        AddChild(_poolNode);
        AddChild(Prints);
        AddChild(_covers);
    }

    /// <summary>What the shader wants of somebody who is in one clip and no other (a rider, a picture), and of a suit that hangs empty.</summary>
    public static Color InClip(Clip clip, float s, float own) => Acting.Row(clip, s) is var row ? new Color(row, row, 1, own) : default;
    const int UndressedAt = 32;   // over the room's light in the custom data: crew.gdshader draws them in what they wear under the overall
    public static Color HangsEmpty(float own) => new(-1 - Motions.Book.Hang.Row, 0, 0, own);

    /// <summary>The figure's material: a suit, or what they wear indoors.</summary>
    public static ShaderMaterial Figure(bool suit, bool detail)
    {
        static Vector3[] Rgb(Color[] all) => all.Select(c => new Vector3(c.R, c.G, c.B)).ToArray();
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/crew.gdshader") };
        mat.SetShaderParameter("suit", suit ? 1f : 0f);
        var warm = Inside.Book.Lamp.SrgbToLinear();
        mat.SetShaderParameter("room_warm", new Vector3(warm.R, warm.G, warm.B) * Inside.Book.Crew);
        mat.SetShaderParameter("room_dark", new Vector2(Inside.Book.Daylight, Inside.Book.Nightlight));
        mat.SetShaderParameter("far", detail ? 0f : 1f);
        mat.SetShaderParameter("poses", Motions.Book.Poses[suit ? 0 : 1]);
        mat.SetShaderParameter("skins", ViewStyle.Skin.Length);
        mat.SetShaderParameter("hairs", ViewStyle.Hair.Length);
        mat.SetShaderParameter("hair_styles", (float)Models.Models.HairStyles);
        mat.SetShaderParameter("skin_colour", Rgb(ViewStyle.Skin));
        mat.SetShaderParameter("hair_colour", Rgb(ViewStyle.Hair));
        return mat;
    }

    /// <summary>From motions.json's fast_from on they take the walks' long steps. Faster than those were made for, the legs draw one step for every 3, 5 or
    /// 9 taken, so they never blur. Odd, so each foot still lands on its own side.</summary>
    static int s_stride = 1;
    public static void SetSpeed(double times)
    {
        Acting.Fast = times >= Motions.Book.FastFrom;
        double more = Acting.Fast ? times / Motions.Book.FastFrom : times;
        s_stride = Math.Max(1, 2 * (int)Math.Round((more - 1) / 2) + 1);
    }

    /// <summary>How many steps the walk c is on takes: whole ones, so they set off and stop with their feet together.</summary>
    public static int Steps(CrewMemberSnap c, int stride = 1) =>
        Math.Max(1, (int)Math.Round(CrewMemberSnap.Length(c.X0, c.Y0, c.X1, c.Y1, c.Via) / (Style(c).StepM * stride)));
    static WalkStyle Style(CrewMemberSnap c) => Acting.Style(c.Outside, c.CarryKg > 0);

    /// <summary>How tall a newborn is drawn beside a grown-up (people.json), and a sol's length (s). Set by the session.</summary>
    public static float ChildHeight = 1; public static double SolS = 88775;
    /// <summary>Where colonist c is drawn at sim time t: position and facing. Their feet are on the ground as it stands (OnLand), or on the
    /// floor of the room, which stands on its own levelled ground.</summary>
    public static Transform3D Place(CrewMemberSnap c, double t, float indoorY)
    {
        if (LockLayer.Current?.Suited(c, t, out var suited, out _, out _, out _) == true) return suited;
        if (LockLayer.Current?.Within(c, t, out var within, out _, out _) == true) return within;
        if (Rooms.Of(c.Index) is { } place) return Settled(c, place, t);
        s_indoorY = indoorY;
        if (Stands.Of(c.Index, indoorY) is { } mine)
        {
            var slide = (uint)c.Index < (uint)s_slide.Length ? s_slide[c.Index] : Vector3.Zero;
            return new Transform3D(Grown(c, new Basis(Vector3.Up, YawOf(c)), t), mine.Feet + slide);
        }
        c = Own(c);
        t = WalkTime(c, t);
        var (x, y) = On(c, t);
        var (dx, dy) = c.Heading(t); // the stretch of the leg they are on: they turn at each corner
        float yaw = (uint)c.Index < (uint)s_yaw.Length && !float.IsNaN(s_yaw[c.Index]) ? s_yaw[c.Index]
            : dx * dx + dy * dy > 1e-6 ? Mathf.Atan2((float)dx, (float)-dy) : (c.Index * 1.7f) % Mathf.Tau;
        // a figure faces +z in its own frame (visor, hands, helmet lamps; the pack is behind), and the leg runs (dx, -dy) in the scene
        var basis = new Basis(Vector3.Up, yaw);
        basis = Grown(c, basis, t);
        float h = OnLand.At(x, y);
        h = !c.Outside ? h + indoorY : LockLayer.Current?.PadTop(x, y, h) ?? h;
        double span = c.T1 - c.T0;
        if (span > 0 && t > c.T0 && t < c.T1 && c.Doing is not (CrewDoing.Dead or CrewDoing.Sleeping))
        {
            // they push off as the legs pass, float with the legs apart and land on the other foot (the legs are the clip's)
            double steps = c.Fraction(t) * Steps(c, s_stride);
            h += Style(c).Step((float)(steps - Math.Floor(steps)), c.Outside).Rise;
        }
        if (c.Doing == CrewDoing.Sleeping)   // no bed of theirs to be seen; the dead lie as they fell (their clip)
        {
            basis = basis * new Basis(Vector3.Right, -Mathf.Pi / 2);
            h += 0.55f;
        }
        var at = new Vector3((float)x, h, (float)-y);
        if ((uint)c.Index < (uint)s_slide.Length) at += s_slide[c.Index];
        return new Transform3D(basis, at);
    }
    static float YawOf(CrewMemberSnap c) => (uint)c.Index < (uint)s_yaw.Length && !float.IsNaN(s_yaw[c.Index]) ? s_yaw[c.Index] : (c.Index * 1.7f) % Mathf.Tau;
    static float s_indoorY;

    // ---- a walk with a stretch of their own before it. Whoever stood somewhere else than the sim has them (Stands) sets off from there: round the wall or out by
    // the hatch, then the sim's own way. The whole of it in the sim's time, so they are where it says when it says
    static (double T0, double X, double Y, double[] Via)[] s_before = Array.Empty<(double, double, double, double[])>();
    static (CrewMemberSnap? Of, CrewMemberSnap? As)[] s_as = Array.Empty<(CrewMemberSnap?, CrewMemberSnap?)>();

    /// <summary>Colonist c as they are drawn: their walk from where they really stood.</summary>
    public static CrewMemberSnap Own(CrewMemberSnap c)
    {
        int i = c.Index;
        if ((uint)i >= (uint)s_before.Length || s_before[i].Via == null || s_before[i].T0 != c.T0) return c;
        ref var a = ref s_as[i];
        if (!ReferenceEquals(a.Of, c))
        {
            var b = s_before[i];
            a = (c, c with { X0 = b.X, Y0 = b.Y, Via = c.Via is { Length: > 0 } v ? b.Via.Concat(v).ToArray() : b.Via });
        }
        return a.As!;
    }

    static Basis Grown(CrewMemberSnap c, Basis basis, double t) =>
        c.Child ? basis.Scaled(Vector3.One * (ChildHeight + (1 - ChildHeight) * (float)Math.Clamp((t / SolS - c.BornSol) / (c.GrownSol - c.BornSol), 0, 1))) : basis;

    /// <summary>At their own place in the room: on the way over they are on their feet, then on the chair, in the bed, at the machine.</summary>
    static Transform3D Settled(CrewMemberSnap c, (IndoorSpot Spot, Transform3D At) place, double t)
    {
        var slide = (uint)c.Index < (uint)s_slide.Length ? s_slide[c.Index] : Vector3.Zero;
        if (slide.LengthSquared() > ThereM * ThereM || place.Spot != IndoorSpot.Bunk)
        {
            var foot = place.At.Origin;
            if (place.Spot == IndoorSpot.Bunk) foot.Y = OnLand.At(foot.X, -foot.Z) + 0.06f;
            return new Transform3D(Grown(c, new Basis(Vector3.Up, (uint)c.Index < (uint)s_yaw.Length && !float.IsNaN(s_yaw[c.Index]) ? s_yaw[c.Index] : place.At.Basis.GetEuler().Y), t), foot + slide);
        }
        // on their back, the head on the pillow
        var lie = Grown(c, place.At.Basis * new Basis(Vector3.Up, Mathf.Pi) * new Basis(Vector3.Right, -Mathf.Pi / 2), t);
        return new Transform3D(lie, place.At * new Vector3(0, 0.07f, -0.86f));
    }

    // Where they are drawn, less where they belong (scene metres): off a suitport's own ring, or between the sim's spot in a room and their
    // chair. They walk it off, on their own legs. How far they have gone on it (m)
    static Vector3[] s_slide = Array.Empty<Vector3>();
    float[] _strollM = Array.Empty<float>();
    bool[] _onRing = Array.Empty<bool>();
    const float StrollMps = 1.5f, ThereM = 0.04f, MostStrollM = 14;

    // ---- how they stand and turn, kept from frame to frame (by Index): the way they face, what their limbs do, and lying down and getting up
    static float[] s_yaw = Array.Empty<float>();
    const float TurnRadS = 9, LieS = 0.9f;
    readonly Acting _acting = new();
    (bool Lies, float Left, Transform3D From, Transform3D Last)[] _bed = Array.Empty<(bool, float, Transform3D, Transform3D)>();

    /// <summary>By place in the list: the clip they are in, and between their hands in the world (in the tool's hand, if they hold one). Only for
    /// who carries something or throws sparks.</summary>
    public Vector3[] Grip { get; private set; } = Array.Empty<Vector3>();
    public bool[] Sparks { get; private set; } = Array.Empty<bool>();

    /// <summary>What is kept per colonist, all of it one length: first thing in a frame. Newcomers (a landing, a birth) are added at the end, and
    /// everybody else keeps theirs.</summary>
    void Hold(int crew)
    {
        _acting.Hold(crew);
        if (_bed.Length == crew && s_yaw.Length == crew) return;
        int had = s_yaw.Length;
        Array.Resize(ref s_slide, crew); Array.Resize(ref s_yaw, crew);
        Array.Resize(ref s_before, crew); Array.Resize(ref s_as, crew); Array.Resize(ref _waits, crew); Array.Resize(ref _along, crew); Stands.Hold(crew);
        Array.Resize(ref _onRing, crew); Array.Resize(ref _strollM, crew); Array.Resize(ref _bed, crew);
        for (int i = had; i < crew; i++) s_yaw[i] = float.NaN;
    }

    /// <summary>Another colony: nothing of the last one's crew stays behind.</summary>
    public static void Clear()
    {
        s_slide = Array.Empty<Vector3>(); s_yaw = Array.Empty<float>();
        s_legT0 = Array.Empty<double>(); s_seenAt = Array.Empty<double>(); s_late = Array.Empty<bool>();
        s_before = Array.Empty<(double, double, double, double[])>(); s_as = Array.Empty<(CrewMemberSnap?, CrewMemberSnap?)>(); FeetNow = Array.Empty<Vector3>();
    }

    /// <summary>Once a frame, before drawing: walkers turn into their walk, and whoever has arrived keeps facing the way they came.</summary>
    void Turn(IReadOnlyList<CrewMemberSnap> crew, double t, float dt)
    {
        foreach (var raw in crew)
        {
            var c = Own(raw);
            if ((uint)c.Index >= (uint)s_yaw.Length) continue;
            ref float yaw = ref s_yaw[c.Index];
            if (!_onRing[c.Index] && !IsWalking(c, WalkTime(c, t)) && (Stands.Of(c.Index, s_indoorY)?.Yaw ?? LockLayer.Current?.Faces(c)) is { } looks)
            {
                if (s_slide[c.Index] is var off && off.LengthSquared() > ThereM * ThereM) looks = Mathf.Atan2(-off.X, -off.Z);
                if (float.IsNaN(yaw)) yaw = float.IsNaN(looks) ? (c.Index * 1.7f) % Mathf.Tau : looks;
                else if (!float.IsNaN(looks)) yaw = Mathf.RotateToward(yaw, looks, TurnRadS * dt);
                continue;
            }
            if (!_onRing[c.Index] && !IsWalking(c, WalkTime(c, t)) && s_slide[c.Index] is var slide && (Rooms.Of(c.Index) != null || slide.LengthSquared() > ThereM * ThereM))
            {
                // toward their place, then the way it looks
                float way = slide.LengthSquared() > ThereM * ThereM ? Mathf.Atan2(-slide.X, -slide.Z) : Rooms.Of(c.Index)!.Value.At.Basis.GetEuler().Y;
                yaw = float.IsNaN(yaw) ? way : Mathf.RotateToward(yaw, way, TurnRadS * dt);
                continue;
            }
            var (dx, dy) = c.Heading(WalkTime(c, t));
            if (dx * dx + dy * dy <= 1e-6) { if (float.IsNaN(yaw)) yaw = (c.Index * 1.7f) % Mathf.Tau; continue; }
            float to = Mathf.Atan2((float)dx, (float)-dy);
            yaw = float.IsNaN(yaw) ? to : Mathf.RotateToward(yaw, to, TurnRadS * dt);
        }
    }

    // ---- catching up a walk the view learnt of late
    // The view draws up to a tick past the newest snapshot along each colonist's walk. A colonist who arrives inside that tick and sets off
    // again starts the new walk at their arrival time, but the snapshot that shows it lands only at the tick's end: drawn on the sim's clock
    // they would pop forward along it (up to a tick's walk, 2.4 m). Instead a walk seen late is played from its start, where they
    // stood, a little quicker than the sim's until it meets the sim's clock (by its end, at most 3x). Per colonist: two doubles and a flag.
    static double[] s_legT0 = Array.Empty<double>(), s_seenAt = Array.Empty<double>();
    static bool[] s_late = Array.Empty<bool>();
    const double MostCatchUp = 3;

    /// <summary>The time on colonist c's walk to draw them at for view time t: t itself, unless their walk was seen late (see above).</summary>
    public static double WalkTime(CrewMemberSnap c, double t)
    {
        t = SeenTime(c, t);
        double span = c.T1 - c.T0;
        if (span <= 0 || t <= c.T0 || t >= c.T1) return t;
        // whoever sets off with others holds back by a length of their own
        double over = Math.Min(0.45 * span, Motions.Book.TogetherM / Stands.WalkMps);
        double behind = Math.Min(Motions.Book.BehindM / Stands.WalkMps, 0.4 * over) * (c.Index * 0.6180339887 % 1);
        return t - behind * Math.Clamp(Math.Min(t - c.T0, c.T1 - t) / over, 0, 1);
    }

    /// <summary>Where they are on the map at time t of their walk (WalkTime): off the airlock's shell (LockLayer), and inside on their own side of the way.</summary>
    public static (double X, double Y) On(CrewMemberSnap c, double t)
    {
        var (x, y) = OnWay(c, t);
        return c.Outside ? Banks.Aside(x, y) : (x, y);   // round the foot of a bank of soil, not through it
    }

    static (double X, double Y) OnWay(CrewMemberSnap c, double t)
    {
        var (x, y) = LockLayer.Current is { } locks ? locks.At(c, t) : c.At(t);
        double span = c.T1 - c.T0;
        if (c.Outside || span <= 0 || t <= c.T0 || t >= c.T1) return (x, y);   // outside every walk strays by itself (World/WalkLine.cs): feet, prints and wear on one line
        double bend = LaneBendM / Stands.WalkMps;   // they cut a corner over this much of the way, or they would hop from side to side of it
        var (ax, ay) = c.Heading(Math.Max(c.T0, t - bend)); var (bx, by) = c.Heading(Math.Min(c.T1, t + bend));
        double a = Math.Sqrt(ax * ax + ay * ay), b = Math.Sqrt(bx * bx + by * by);
        if (a < 1e-6 || b < 1e-6) return (x, y);
        double side = (c.Index * 0.7548776662 % 1 * 2 - 1) * Motions.Book.LaneM * Math.Clamp(Math.Min(t - c.T0, c.T1 - t) / (4 * bend), 0, 1);
        double dx = (ax / a + bx / b) / 2, dy = (ay / a + by / b) / 2;
        return (x - dy * side, y + dx * side);
    }
    const double LaneBendM = 0.6;

    static double SeenTime(CrewMemberSnap c, double t)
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
            if (dx * dx + dy * dy > 0.25f && !Stands.Holds(i)) continue;   // not standing at its start last frame (an order cut, a lock): drawn as it is
            s_late[i] = true; s_seenAt[i] = t;
        }
    }

    /// <summary>How far along their walk they are at time t, in steps' phase (pi a step), and whether they are walking.</summary>
    static (float Phase, bool Walking) Gait(CrewMemberSnap c, double t)
    {
        t = WalkTime(c, t);
        if (!IsWalking(c, t)) return (0, false);
        double steps = c.Fraction(t) * Steps(c, s_stride), whole = Math.Floor(steps);
        return ((float)((whole % 2 + Style(c).Step((float)(steps - whole), c.Outside).Clip) * Math.PI), true);
    }

    static Vector3 Apart(Vector3 from, Vector3 to, float most)
    {
        var d = from - to; d.Y = 0;
        return d.Length() > most ? Vector3.Zero : d;
    }

    /// <summary>Once a frame: who has got a place of their own or left one, and how far everybody is on the way over. viewS: how long has gone by
    /// at the game's speed (0 while it stands still).</summary>
    void Settle(IReadOnlyList<CrewMemberSnap> crew, double t, bool drawnBefore, float viewS, float indoorY)
    {
        for (int i = 0; i < crew.Count; i++)
        {
            var c = crew[i];
            if ((uint)c.Index >= (uint)s_slide.Length) continue;
            ref var slide = ref s_slide[c.Index];
            bool onLeg = c.T1 > c.T0 && WalkTime(c, t) < c.T1, seen = drawnBefore && i < _feet.Length;
            bool moved = Rooms.Settle(c, crew.Count, onLeg);
            bool placed = Rooms.Of(c.Index) != null;
            bool stood = Stands.Settle(c, onLeg, placed, seen ? _feet[i] : new Vector3((float)c.X1, 0, (float)-c.Y1), out var way);
            if (way != null && seen) s_before[c.Index] = (c.T0, _feet[i].X, -_feet[i].Z, way.ToArray());
            // in line at an airlock: a line that moves up walks, it does not jump
            var line = c.Alive && c.Doing == CrewDoing.WaitingLock && !placed && LockLayer.Current is { } locks && !locks.Hidden(c) ? locks.At(c, t) : (double.NaN, 0);
            if (!double.IsNaN(line.Item1) && line != _waits[c.Index]) moved = true;
            _waits[c.Index] = line;
            if (moved || stood)
            {
                slide = Vector3.Zero;
                if (seen) slide = Apart(_feet[i], Place(c, t, indoorY).Origin, MostStrollM);
            }
            float went = c.Alive ? Stands.Go(c.Index, StrollMps * viewS) : 0;
            _along[c.Index] = went > 0 || viewS <= 0 && _along[c.Index];
            _strollM[c.Index] += went;
            float off = slide.Length();
            if (off <= 0 || !c.Alive) continue;
            float step = Mathf.Min(off, StrollMps * viewS);
            slide *= off - step < ThereM / 2 ? 0 : (off - step) / off;
            _strollM[c.Index] += step;
        }
    }
    (double, double)[] _waits = Array.Empty<(double, double)>();
    bool[] _along = Array.Empty<bool>();   // on the way round a wall to their place there
    /// <summary>Where everybody's feet were drawn last (LockLayer: whoever steps back to a suitport starts from there).</summary>
    public static Vector3[] FeetNow = Array.Empty<Vector3>();
    Vector3[] _feet = Array.Empty<Vector3>();   // where they stood last frame (Drawn has a sleeper's heels)

    static bool IsWalking(CrewMemberSnap c, double t) => c.T1 > c.T0 && t > c.T0 && t < c.T1 && c.Doing is not (CrewDoing.Dead or CrewDoing.Sleeping);

    /// <summary>Colonist i's own colour, and in its alpha their own number (0 to 1).</summary>
    public static Color Colours(int i, bool suit)
    {
        int m = Mix(i);
        return (suit ? ViewStyle.SuitBand[m % ViewStyle.SuitBand.Length] : ViewStyle.Coverall[m % ViewStyle.Coverall.Length]) with { A = m % 997 / 997f };
    }
    static int Mix(int i) => (int)((uint)(i * 2654435761u) >> 8);   // so neighbours in the list do not run through the colours in order

    public void Draw(IReadOnlyList<CrewMemberSnap> crew, double t, float indoorY, Vector3 focus, float viewM, float night, Roofs roofs, double viewS)
    {
        int n = crew.Count;
        bool drawnBefore = n == _count;
        SeeWalks(crew, t, drawnBefore);
        Hold(crew.Count);
        Settle(crew, t, drawnBefore, (float)Math.Min(viewS, 1), indoorY);
        float dt = (float)Math.Min(0.1, GetProcessDeltaTime()), goes = viewS > 0 ? dt : 0;   // limbs move at one pace however fast the game runs
        Acting.Tick(goes);
        Turn(crew, t, dt);
        if (n != _count)
        {
            _count = n;
            _bufs = new float[_parts.Count][]; _own = new Color[_parts.Count][]; _used = new int[_parts.Count];
            for (int p = 0; p < _parts.Count; p++) { _parts[p].Mesh.InstanceCount = n; _bufs[p] = new float[n * Stride]; _own[p] = new Color[n]; }
            Drawn = new Vector3[n]; FeetNow = _feet = new Vector3[n]; DrawnAlive = new bool[n]; DrawnOutside = new bool[n]; Grip = new Vector3[n]; Sparks = new bool[n];
            for (int i = 0; i < n; i++)
                for (int p = 0; p < _parts.Count; p++)
                {
                    _own[p][i] = Colours(crew[i].Index, _parts[p].Suit);
                }
        }
        Array.Clear(_used);
        Steam.Clear();
        _covers.BeginFrame();
        int pools = 0;
        float reach = Mathf.Max(60, viewM * 2);   // what the screen can show, about
        Prints.BeginFrame(focus, viewM);
        // how far off a person is still tall enough on the screen to be drawn in full
        var eye = GetViewport().GetCamera3D();
        float px = eye == null ? 0 : GetViewport().GetVisibleRect().Size.Y * GetViewport().Scaling3DScale;
        float nearM = eye == null ? 0 : 1.8f * px / (2 * Mathf.Tan(Mathf.DegToRad(eye.Fov) / 2) * NearPx);
        var eyeAt = eye?.GlobalPosition ?? focus;
        bool dark = night > 0.02f;
        if (dark && _pools.InstanceCount == 0) _pools.InstanceCount = MostPools;
        for (int i = 0; i < n; i++)
        {
            var c = crew[i];
            bool onRing = false, strolls = false, within = false; float awake = 1, phase = 0; bool walking = false;
            Transform3D xf;
            if (LockLayer.Current is { } locks && locks.Suited(c, t, out xf, out phase, out walking, out awake))
            {
                onRing = true;
                if ((uint)c.Index < (uint)s_yaw.Length) s_yaw[c.Index] = Mathf.Atan2(xf.Basis.Z.X, xf.Basis.Z.Z);
            }
            else if (LockLayer.Current is { } inner && inner.Within(c, t, out xf, out phase, out walking))
            {
                within = true;   // in the lock, on the way to their suit or out of it
                if ((uint)c.Index < (uint)s_yaw.Length) s_yaw[c.Index] = Mathf.Atan2(xf.Basis.Z.X, xf.Basis.Z.Z);
                if ((uint)c.Index < (uint)s_slide.Length) s_slide[c.Index] = Vector3.Zero;
            }
            else
            {
                if ((uint)c.Index < (uint)s_slide.Length && _onRing[c.Index])
                {
                    s_slide[c.Index] = Vector3.Zero;
                    if (c.Outside && drawnBefore) s_slide[c.Index] = Apart(Drawn[i], Place(c, t, indoorY).Origin, 3);
                }
                xf = Place(c, t, indoorY);
                c = Own(c);
                (phase, walking) = Gait(c, t);
                if (!walking && (uint)c.Index < (uint)s_slide.Length && c.Alive && (_along[c.Index] || s_slide[c.Index].LengthSquared() > ThereM * ThereM)) (phase, walking) = ((float)(_strollM[c.Index] / Motions.Book.Stroll.StepM * Math.PI % (2 * Math.PI)), strolls = true);
            }
            if ((uint)c.Index < (uint)_onRing.Length) _onRing[c.Index] = onRing;
            bool outside = !within && (c.Outside || onRing), inCycle = !onRing && !within && (LockLayer.Current?.Hidden(c) == true || c.Doing == CrewDoing.Driving || Rooms.OtherDeck(c));   // aboard a vehicle, or on another deck: not drawn
            Drawn[i] = _feet[i] = xf.Origin; DrawnAlive[i] = c.Alive; DrawnOutside[i] = outside;
            if ((uint)c.Index >= (uint)_bed.Length) continue;
            _acting.Step(c, Acting.Holds(c, t), walking ? onRing ? Motions.Book.Careful : strolls && c.CarryKg <= 0 ? Motions.Book.Stroll : Acting.Style(outside, c.CarryKg > 0) : null, phase / Mathf.Tau, walking ? null : Rooms.Of(c.Index)?.Spot, goes, onRing ? Motions.Book.Stand : null);
            // into bed and out of it: they swing over, they do not flip
            ref var bed = ref _bed[c.Index];
            bool lies = xf.Basis.Y.Y < 0.5f;
            if (lies != bed.Lies) { bed.Left = drawnBefore && bed.Last.Origin.DistanceSquaredTo(xf.Origin) < 9 ? 1 : 0; bed.From = bed.Last; bed.Lies = lies; }
            if (bed.Left > 0)
            {
                bed.Left -= goes / LieS;
                if (bed.Left > 0) xf = bed.From.InterpolateWith(xf, Mathf.SmoothStep(0, 1, 1 - bed.Left));
            }
            bed.Last = xf;
            Sparks[i] = false;
            if (c.CarryKg > 0 || c.Doing is CrewDoing.Building or CrewDoing.Repairing or CrewDoing.Patching)
            {
                var (clip, grip) = _acting.Hands(c.Index, outside);
                Grip[i] = xf * grip; Sparks[i] = clip.Sparks && !walking;
            }
            if (!inCycle && (outside || roofs.Shows(xf.Origin)) && SeenMesh.Sees(xf.Origin, 1, 1.8f))
            {
                var b = xf.Basis;
                bool near = xf.Origin.DistanceSquaredTo(eyeAt) < nearM * nearM;
                bool light = false;   // out of the overall: asleep in their bed, or under the shower
                int room = BuildingLayer.RoomLight(c.AtId);
                if (!outside && c.Alive && !walking && Rooms.Of(c.Index) is { } mine)
                {
                    if (mine.Spot == IndoorSpot.Bench) { if (c.AtBench == 1) OnBench(mine.At, c.Index); }
                    else if (mine.Spot == IndoorSpot.Bunk && c.Doing is CrewDoing.Sleeping or CrewDoing.Resting)
                    {
                        light = lies;
                        // pulled up as they settle; the blanket starts at their feet and is as long as they are
                        if (lies && bed.Left < 0.5f) _covers.Blanket(new Transform3D(mine.At.Basis.Scaled(Vector3.One * b.Y.Length()), mine.At * new Vector3(0, 0, -0.86f)), 1 - 2 * Mathf.Max(0, bed.Left), _acting.Side(c.Index), c.Index, room);
                    }
                    else if (mine.Spot == IndoorSpot.Station && c.Doing == CrewDoing.Washing) { light = true; _covers.Curtain(mine.At, room); Steam.Add(mine.At * new Vector3(0, 1.75f, 0)); }
                }
                for (int p = 0; p < _parts.Count; p++)
                {
                    if (_parts[p].Suit != outside || _parts[p].Role == Role.Far == near) continue;
                    var buf = _bufs[p];
                    var own = _own[p][i];
                    int o = _used[p]++ * Stride;
                    buf[o + 0] = b.Column0.X; buf[o + 1] = b.Column1.X; buf[o + 2] = b.Column2.X; buf[o + 3] = xf.Origin.X;
                    buf[o + 4] = b.Column0.Y; buf[o + 5] = b.Column1.Y; buf[o + 6] = b.Column2.Y; buf[o + 7] = xf.Origin.Y;
                    buf[o + 8] = b.Column0.Z; buf[o + 9] = b.Column1.Z; buf[o + 10] = b.Column2.Z; buf[o + 11] = xf.Origin.Z;
                    buf[o + 12] = own.R; buf[o + 13] = own.G; buf[o + 14] = own.B; buf[o + 19] = outside ? own.A : own.A + room + (light ? UndressedAt : 0);
                    _acting.Write(c.Index, buf, o);
                    if (onRing && awake < 1) { buf[o + 16] = -1 - Motions.Book.Hang.Row; buf[o + 18] = awake; }   // the suit wakes
                }
            }
            if (!c.Outside || !c.Alive || inCycle || onRing) continue;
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
        _bench.VisibleInstanceCount = _benchN; _benchN = 0;
        _poolNode.Visible = pools > 0;
        Prints.EndFrame();
        _covers.EndFrame();
    }
}
