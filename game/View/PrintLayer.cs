using System.IO;
using System.Runtime.InteropServices;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// Fresh boot prints (free pass 12-22; Ivo on the old game's: "it gave the colony soul"). Every walker outside leaves one a step, left and right,
/// where the foot came down. View only and capped: a ring of the last MostPrints, the oldest first to go. What lasts, the scuffed yard and the
/// paths, is the sim's foot map (WearLayer), which takes over as these fade, within a few sols (Age). Nothing is stamped further than NearM from where the camera looks, and at most
/// PerFrame a frame, so a thousand walkers at 10x cost no more than a hundred. A save does not hold them: they are in a small file of the view's
/// own beside it, and without that file the ground is just clean.
/// </summary>
public sealed partial class PrintLayer : Node3D
{
    const int MostPrints = 6000, PerFrame = 240, MostStepsBehind = 12;
    const int FadeAhead = MostPrints / 20;
    const float FadingTo = 0.4f, DustStep = 0.02f;
    static readonly Vector2 SoleM = new(0.23f, 0.42f);
    const int LookedAtAFrame = 64;
    float _buried, _hold, _gone, _sol;
    int _look0;
    const float NearM = 200;
    public const float HideBeyondM = 130;
    const float HalfStanceM = 0.12f;

    readonly MultiMesh _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new PlaneMesh { Size = SoleM } };
    readonly ShaderMaterial _look = new() { Shader = GD.Load<Shader>("res://art/shaders/print.gdshader"), RenderPriority = -1 };
    MultiMeshInstance3D _node = null!;
    Vector3 _focus;
    int _next, _made, _thisFrame;
    /// <summary>One boot print: where (sim x, y) and which way the toe points (a unit vector), and the sol it was made. What the file holds.</summary>
    readonly record struct Print(float X, float Y, float Dx, float Dy, float Sol);
    readonly Print[] _all = new Print[MostPrints];   // the ring, as _mm holds it
    readonly float[] _shows = new float[MostPrints];  // how much of each a storm's dust has left to see
    float _dust = -1;
    readonly Dictionary<int, (double T0, int Steps, int Step)> _last = new();   // per walker: the walk, and the last step stamped on it

    public override void _Ready()
    {
        _mm.InstanceCount = MostPrints;
        _mm.VisibleInstanceCount = 0;
        _look.SetShaderParameter("size_m", SoleM);
        _node = new MultiMeshInstance3D { Multimesh = _mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = _look };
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
            Stamp(x, y, dx, dy, _sol);
        }
    }

    /// <summary>How a print is drawn: also the lasting ones' along the paths (WearLayer).</summary>
    public ShaderMaterial Look => _look;
    public static Mesh NewSole() => new PlaneMesh { Size = SoleM };

    /// <summary>A sole flat on the ground at (x, y), its toe towards (dx, dy), a unit vector.</summary>
    public static Transform3D Lie(double x, double y, double dx, double dy)
    {
        float h = OnLand.At(x, y), hf = OnLand.At(x + dx * 0.3, y + dy * 0.3), hs = OnLand.At(x - dy * 0.3, y + dx * 0.3);
        var fwd = new Vector3((float)dx, (hf - h) / 0.3f, (float)-dy).Normalized();
        var left = new Vector3((float)-dy, (hs - h) / 0.3f, (float)-dx).Normalized();
        var up = left.Cross(fwd); if (up.Y < 0) up = -up;
        up = up.Normalized();
        var back = -fwd;   // a plane's -z is the top of its picture: the toe
        return new Transform3D(new Basis(up.Cross(back).Normalized(), up, back), new Vector3((float)x, h + 0.025f, (float)-y));
    }

    void Stamp(double x, double y, double dx, double dy, float sol)
    {
        _mm.SetInstanceTransform(_next, Lie(x, y, dx, dy));
        _all[_next] = new Print((float)x, (float)y, (float)dx, (float)dy, sol);
        _shows[_next] = 1; Tint(_next, 1);
        // the ones next in line to go fade out first
        int fade = (_next + FadeAhead) % MostPrints;
        if (_made >= MostPrints) Tint(fade, FadingTo);
        _next = (_next + 1) % MostPrints;
        _made = Math.Min(MostPrints, _made + 1);
        _thisFrame++;
    }

    void Tint(int k, float most) => _mm.SetInstanceColor(k, new Color(1, 1, 1, Math.Min(Left(k), most)));

    /// <summary>What there is to see of step k: a storm buries it, and in a few sols the wind takes it.</summary>
    float Left(int k) => _shows[k] * (1 - Mathf.SmoothStep(_hold, _gone, _sol - _all[k].Sol));

    /// <summary>The colony's time now: the steps grow old, a few of them looked at every frame.</summary>
    public void Age(float sol)
    {
        _sol = sol;
        for (int n = Math.Min(LookedAtAFrame, _made); n > 0; n--)
        {
            _look0 = (_look0 + 1) % _made;
            if (sol - _all[_look0].Sol > _hold) Tint(_look0, _made >= MostPrints && (_look0 - _next + MostPrints) % MostPrints < FadeAhead ? FadingTo : 1);
        }
    }

    /// <summary>How deep a sole goes and how it is lit (data/marks.json), once a colony.</summary>
    public void Rules(WearRules r)
    {
        _buried = r.PrintBuried; _hold = r.PrintHoldSols; _gone = r.PrintGoneSols;
        _look.SetShaderParameter("deep_m", r.PrintDeepM); _look.SetShaderParameter("darkest", r.Darkest); _look.SetShaderParameter("brightest", r.Brightest);
        _look.SetShaderParameter("ring", MostPrints); _look.SetShaderParameter("crisp_n", r.PrintCrispN); _look.SetShaderParameter("worn_n", r.PrintWornN);
        _look.SetShaderParameter("sharp_mpx", r.PrintSharpMpx); _look.SetShaderParameter("gone_mpx", r.PrintGoneMpx); _look.SetShaderParameter("packed_strength", r.PrintPackedStrength);
    }

    /// <summary>The light from the sky (WorldLayer.Fill), linear.</summary>
    public void Fill(Vector3 fill) => _look.SetShaderParameter("sky_fill", fill);

    /// <summary>The dust on the ground now (WornSnap.Dust): what falls lies on the prints that are there, for good. Those made after it are in it, and fresh.</summary>
    public void DustFalls(float dust)
    {
        if (dust != _dust) _look.SetShaderParameter("wear_dust", dust);
        if (_dust >= 0 && dust > _dust && dust < _dust + DustStep) return;   // a little at a time: no need to go through them every frame
        if (_dust >= 0 && dust > _dust)
        {
            float left = (1 - dust) / Math.Max(0.01f, 1 - _dust);
            for (int k = 0; k < _made; k++) { _shows[k] *= left; Tint(k, 1); }
        }
        _dust = dust;
    }

    /// <summary>Where the camera looks and how far off it stands: prints are stamped near there, and drawn while a boot is still a pixel.</summary>
    public void BeginFrame(Vector3 focus, float viewM)
    {
        _focus = focus; _thisFrame = 0;
        _node.Visible = _made > 0 && viewM < HideBeyondM;
    }

    public void EndFrame()
    {
        _mm.VisibleInstanceCount = _made;
        if (_next != _toldNext) { _toldNext = _next; _look.SetShaderParameter("newest", _next - 1); }   // the shader knows a print's age by its place in the ring
    }
    int _toldNext = -1;

    /// <summary>How many of the steps in a Copy lie in each cell of this many metres.</summary>
    public static Dictionary<(int, int), int> Lying(byte[] copy, float cellM)
    {
        var n = new Dictionary<(int, int), int>();
        foreach (var p in MemoryMarshal.Cast<byte, Print>(copy)) { var at = ((int)MathF.Floor(p.X / cellM), (int)MathF.Floor(p.Y / cellM)); n[at] = n.GetValueOrDefault(at) + 1; }
        return n;
    }

    // ---- the file beside a save -------------------------------------------------------------------------------------

    static readonly byte[] Mark = "MCPRINT2"u8.ToArray();
    static readonly object Writing = new();
    static string FileOf(string save) => Path.ChangeExtension(save, ".prints");

    /// <summary>The prints on the ground now, the oldest first: a plain copy, for a thread that writes them.</summary>
    public byte[] Copy()
    {
        var old = new Print[_made];
        int first = _made < MostPrints ? 0 : _next, n = 0;
        for (int k = 0; k < _made; k++) { int at = (first + k) % MostPrints; if (Left(at) > _buried) old[n++] = _all[at]; }
        return MemoryMarshal.AsBytes(old.AsSpan(0, n)).ToArray();
    }

    /// <summary>Beside a save that has just been written, on any thread. It names the colony and the save's own moment, so it only ever goes
    /// with that one. A file that cannot be written loses the prints, never the save.</summary>
    public static void Write(string save, ulong seed, double sol, byte[] prints)
    {
        string file = FileOf(save), fresh = file + ".new";
        try
        {
            lock (Writing)
            {
                using (var w = new BinaryWriter(File.Create(fresh))) { w.Write(Mark); w.Write(seed); w.Write(sol); w.Write(prints.Length / Bytes); w.Write(prints); }
                File.Move(fresh, file, overwrite: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.Print("boot prints: not kept: " + e.Message); }
    }
    static readonly int Bytes = Marshal.SizeOf<Print>();
    const double SameSol = 1e-6;

    /// <summary>The prints that were there when this save was made. No file, a broken one or another save's: none.</summary>
    public void Read(string save, ulong seed, double sol)
    {
        try
        {
            string file = FileOf(save);
            if (!File.Exists(file)) return;
            using var r = new BinaryReader(File.OpenRead(file));
            if (!r.ReadBytes(Mark.Length).AsSpan().SequenceEqual(Mark) || r.ReadUInt64() != seed || !(Math.Abs(r.ReadDouble() - sol) < SameSol)) return;
            int n = r.ReadInt32();
            if (n < 0 || n > MostPrints) return;
            var raw = r.ReadBytes(n * Bytes);
            if (raw.Length != n * Bytes) return;
            var prints = MemoryMarshal.Cast<byte, Print>(raw);
            _sol = (float)sol;
            foreach (var p in prints) if (!(p.Sol <= _sol + 1 && Math.Abs(p.X) < FarM && Math.Abs(p.Y) < FarM && Math.Abs(p.Dx * p.Dx + p.Dy * p.Dy - 1) < 0.01f)) return;
            foreach (var p in prints) Stamp(p.X, p.Y, p.Dx, p.Dy, p.Sol);
            for (int k = 0; _made >= MostPrints && k < FadeAhead; k++) Tint((_next + k) % MostPrints, FadingTo);
            _mm.VisibleInstanceCount = _made;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.Print("boot prints: not read: " + e.Message); }
    }
    const float FarM = 1e5f;   // further out than any map: a broken file
}
