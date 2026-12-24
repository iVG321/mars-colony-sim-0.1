using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// Fresh boot prints (free pass 12-22; Ivo on the old game's: "it gave the colony soul"). Every walker outside leaves one a step, left and right,
/// where the foot came down. View only and capped: a ring of the last MostPrints, the oldest first to go. What lasts, the scuffed yard and the
/// paths, is the sim's foot map (WearLayer), which takes over as these fade. Nothing is stamped further than NearM from where the camera looks, and at most
/// PerFrame a frame, so a thousand walkers at 10x cost no more than a hundred.
/// </summary>
public sealed partial class PrintLayer : Node3D
{
    const int MostPrints = 6000, PerFrame = 240, MostStepsBehind = 12;
    const float NearM = 200, HideBeyondM = 130, HalfStanceM = 0.12f;

    readonly MultiMesh _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new PlaneMesh { Size = new Vector2(0.23f, 0.42f) } };
    MultiMeshInstance3D _node = null!;
    Vector3 _focus;
    int _next, _made, _thisFrame;
    readonly Dictionary<int, (double T0, int Steps, int Step)> _last = new();   // per walker: the walk, and the last step stamped on it

    public override void _Ready()
    {
        _mm.InstanceCount = MostPrints;
        _mm.VisibleInstanceCount = 0;
        _node = new MultiMeshInstance3D { Multimesh = _mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/print.gdshader"), RenderPriority = -1 } };
        AddChild(_node);
    }

    /// <summary>Colonist c on their walk at time t: a print for every step they have taken since the last frame.</summary>
    public void Walk(CrewMemberSnap c, double t)
    {
        double len = CrewMemberSnap.Length(c.X0, c.Y0, c.X1, c.Y1, c.Via);
        if (len <= 0) return;
        int steps = CrewLayer.Steps(c), step = (int)Math.Floor(c.Fraction(t) * steps);   // the last foot down, counted from where they set off
        if (step < 0) { _last[c.Index] = (c.T0, steps, -1); return; }
        int from = _last.TryGetValue(c.Index, out var was) && was.T0 == c.T0 && was.Steps == steps ? was.Step + 1 : step;
        if (from > step) return;
        _last[c.Index] = (c.T0, steps, step);
        from = Math.Max(from, step - MostStepsBehind);
        for (int k = from; k <= step && _thisFrame < PerFrame; k++)
        {
            double at = c.T0 + (double)k / steps * (c.T1 - c.T0);
            var (x, y) = CrewLayer.On(c, at);
            var (dx, dy) = c.Heading(at);
            double d = Math.Sqrt(dx * dx + dy * dy);
            if (d < 1e-6) continue;
            dx /= d; dy /= d;
            // the even steps land on the right foot (crew.gdshader)
            double side = k % 2 == 0 ? -HalfStanceM : HalfStanceM;
            x += -dy * side; y += dx * side;
            if (_focus.DistanceSquaredTo(new Vector3((float)x, _focus.Y, (float)-y)) > NearM * NearM) continue;
            Stamp(x, y, dx, dy);
        }
    }

    void Stamp(double x, double y, double dx, double dy)
    {
        float h = OnLand.At(x, y), hf = OnLand.At(x + dx * 0.3, y + dy * 0.3), hs = OnLand.At(x - dy * 0.3, y + dx * 0.3);
        var fwd = new Vector3((float)dx, (hf - h) / 0.3f, (float)-dy).Normalized();
        var left = new Vector3((float)-dy, (hs - h) / 0.3f, (float)-dx).Normalized();
        var up = left.Cross(fwd); if (up.Y < 0) up = -up;
        up = up.Normalized();
        var back = -fwd;   // a plane's -z is the top of its picture: the toe
        _mm.SetInstanceTransform(_next, new Transform3D(new Basis(up.Cross(back).Normalized(), up, back), new Vector3((float)x, h + 0.025f, (float)-y)));
        _mm.SetInstanceColor(_next, new Color(1, 1, 1, 1));
        // the ones next in line to go fade out first
        int fade = (_next + MostPrints / 20) % MostPrints;
        if (_made >= MostPrints) _mm.SetInstanceColor(fade, new Color(1, 1, 1, 0.4f));
        _next = (_next + 1) % MostPrints;
        _made = Math.Min(MostPrints, _made + 1);
        _thisFrame++;
    }

    /// <summary>Where the camera looks and how far off it stands: prints are stamped near there, and drawn while a boot is still a pixel.</summary>
    public void BeginFrame(Vector3 focus, float viewM)
    {
        _focus = focus; _thisFrame = 0;
        _node.Visible = _made > 0 && viewM < HideBeyondM;
    }

    public void EndFrame() => _mm.VisibleInstanceCount = _made;

    /// <summary>Another colony, or a jump in time: nobody walked here.</summary>
    public void Clear() { _made = _next = 0; _last.Clear(); }
}
