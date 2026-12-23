using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// What moves in the air of a working base (free pass 12-22): the dust a rover's wheels throw, the gas a plant lets off while it runs, the
/// sparks where someone welds. All of it follows the sim (a plant that stops stops steaming) and is drawn only near where the camera looks. One
/// pool of MostPuffs puffs in one MultiMesh: the cost is the same for 4 colonists or 1000. It runs on the view's clock and stands still on pause.
/// </summary>
public sealed partial class FxLayer : Node3D
{
    enum What : byte { Dust, Vapour, Spark }

    struct Puff { public Vector3 At, Go; public float Age, Life, Size, Grow, Thick, Seed, Turn; public What Kind; }

    const int MostPuffs = 900, Stride = 20;
    const float NearM = 110, HideBeyondM = 190;

    readonly Puff[] _puffs = new Puff[MostPuffs];
    readonly float[] _buf = new float[MostPuffs * Stride];
    readonly MultiMesh _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh { Size = new Vector2(2, 2) } };
    MultiMeshInstance3D _node = null!;
    int _next;
    bool _any;
    readonly RandomNumberGenerator _rng = new() { Seed = 5 };
    readonly Dictionary<string, Vector3> _wheels = new(StringComparer.Ordinal);   // where each vehicle last threw dust
    double _ventDue, _sparkDue;

    public override void _Ready()
    {
        _mm.InstanceCount = MostPuffs;
        _mm.CustomAabb = new Aabb(new Vector3(-5000, -500, -5000), new Vector3(10000, 1500, 10000));
        _node = new MultiMeshInstance3D { Multimesh = _mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/puff.gdshader") } };
        AddChild(_node);
    }

    float R(float a, float b) => _rng.RandfRange(a, b);

    void Add(What kind, Vector3 at, Vector3 go, float life, float size, float grow, float thick)
    {
        _puffs[_next] = new Puff { Kind = kind, At = at, Go = go, Life = life, Size = size, Grow = grow, Thick = thick, Seed = R(0, 1), Turn = R(0, Mathf.Tau) };
        _next = (_next + 1) % MostPuffs;
        _any = true;
    }

    /// <summary>A lander's exhaust on the ground under it: dust driven out flat in a ring, harder the lower it is. strength: 0 to 1.</summary>
    public void Blast(Vector3 ground, float strength, double dt)
    {
        if (dt <= 0 || strength <= 0) return;
        _blastDue += Math.Min(dt, 0.1) * 110 * strength;
        for (; _blastDue >= 1; _blastDue--)
        {
            float turn = R(0, Mathf.Tau), from = R(1.5f, 5.5f), fast = R(9, 22) * (0.4f + 0.6f * strength);
            var way = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn));
            Add(What.Dust, ground + way * from + new Vector3(0, R(0.2f, 0.9f), 0), way * fast + new Vector3(0, R(0.3f, 2.2f), 0), R(2.2f, 4.5f), R(1.0f, 2.2f), R(1.6f, 3.4f), R(0.16f, 0.34f) * (0.5f + 0.5f * strength));
        }
    }
    double _blastDue;

    /// <param name="dt">View seconds since the last frame: 0 while the game is paused.</param>
    public void Draw(ColonySnapshot s, double t, double dt, BuildingLayer buildings, LockLayer locks, CrewLayer crew, Vector3 focus, float viewM)
    {
        bool near = viewM < HideBeyondM;
        _node.Visible = near && _any;
        if (!near) { _wheels.Clear(); return; }
        float reach = Mathf.Max(NearM, viewM * 1.6f), reach2 = reach * reach;
        if (dt > 0)
        {
            foreach (var v in s.Vehicles)
            {
                if (!v.Moving) { _wheels.Remove(v.Id); continue; }
                var xf = VehicleLayer.WorldOf(v, t);
                if (!_wheels.TryGetValue(v.Id, out var was) || was.DistanceSquaredTo(xf.Origin) > 900) { _wheels[v.Id] = xf.Origin; continue; }
                float went = was.DistanceTo(xf.Origin);
                if (went < 1.3f || xf.Origin.DistanceSquaredTo(focus) > reach2) { if (went >= 1.3f) _wheels[v.Id] = xf.Origin; continue; }
                int n = Math.Min(6, (int)(went / 1.3f));
                for (int k = 0; k < n; k++)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        // thin air: the fines fly up and fall back in low sheets, no billowing cloud
                        var at = was.Lerp(xf.Origin, (k + R(0, 1)) / n) + xf.Basis * new Vector3(-(float)v.LengthM * 0.42f, 0.15f, side * (float)v.WidthM * 0.42f);
                        Add(What.Dust, at, -xf.Basis.X * R(0.3f, 1.1f) + new Vector3(R(-0.25f, 0.25f), R(0.35f, 0.9f), R(-0.25f, 0.25f)), R(1.6f, 3.0f), R(0.25f, 0.45f), R(0.35f, 0.7f), R(0.20f, 0.34f));
                    }
                _wheels[v.Id] = xf.Origin;
            }
            _ventDue -= dt;
            if (_ventDue <= 0)
            {
                _ventDue = 0.16;
                foreach (var (at, bore, i) in buildings.Vents)
                {
                    if (i >= s.Buildings.Count || at.DistanceSquaredTo(focus) > reach2) continue;
                    var b = s.Buildings[i];
                    if (b.Off || b.WornOut || b.Work != null || b.PowerW <= 1) continue;
                    double run = b.Parts.Count == 0 ? b.Run : 0;   // any of its lines at work: a valve that stands shut does not stop the furnace's smoke
                    foreach (var line in b.Parts) run = Math.Max(run, line.Run);
                    if (run < 0.05) continue;
                    float hard = (float)Math.Clamp(run, 0.2, 1);
                    if (R(0, 1) > 0.4f + 0.6f * hard) continue;
                    // hot gas into 6 mbar: it leaves fast, spreads wide and is gone
                    Add(What.Vapour, at, new Vector3(R(0.15f, 0.5f), R(1.3f, 2.1f), R(-0.2f, 0.15f)), R(1.4f, 2.6f), 0.10f + bore * 0.9f, R(0.4f, 0.75f), 0.13f + 0.13f * hard);
                }
            }
            // what the machines throw up as they work (data/machines.json, fx)
            foreach (var (what, at, perS) in buildings.Sprays.Concat(locks.Sprays))
            {
                if (at.DistanceSquaredTo(focus) > reach2) continue;
                for (float due = perS * (float)Math.Min(dt, 0.1); due > 0; due--)
                {
                    if (due < 1 && R(0, 1) > due) break;
                    if (what == Machines.Spray.Dust) Add(What.Dust, at + new Vector3(R(-0.25f, 0.25f), R(-0.1f, 0.1f), R(-0.25f, 0.25f)), new Vector3(R(-0.4f, 0.4f), R(-0.5f, 0.3f), R(-0.4f, 0.4f)), R(1.4f, 2.8f), R(0.16f, 0.32f), R(0.25f, 0.5f), R(0.16f, 0.30f));
                    else if (what == Machines.Spray.Vapour) Add(What.Vapour, at, new Vector3(R(-0.3f, 0.3f), R(0.5f, 1.2f), R(-0.3f, 0.3f)), R(0.6f, 1.3f), R(0.08f, 0.16f), R(0.4f, 0.8f), R(0.14f, 0.26f));
                    else Add(What.Spark, at, new Vector3(R(-1.3f, 1.3f), R(0.4f, 2.2f), R(-1.3f, 1.3f)), R(0.35f, 0.9f), R(0.014f, 0.03f), 0, 1f);
                }
            }
            _sparkDue -= dt;
            if (_sparkDue <= 0)
            {
                _sparkDue = 0.07;
                int made = 0;
                for (int i = 0; i < s.Colonists.Count && i < crew.Drawn.Length && made < 24; i++)
                {
                    var c = s.Colonists[i];
                    if (c.Doing is not (CrewDoing.Building or CrewDoing.Repairing) || t < c.T1 || crew.Drawn[i].DistanceSquaredTo(focus) > reach2 * 0.4f) continue;
                    // a weld burns a few seconds, then they shift
                    if (Mathf.PosMod((float)(Time.GetTicksMsec() / 1000.0) + i * 2.7f, 6f) > 3.2f) continue;
                    var place = CrewLayer.Place(c, t, buildings.IndoorFloorY);
                    var at = place.Origin + place.Basis.Z.Normalized() * 0.55f + new Vector3(0, 1.0f, 0);
                    Add(What.Spark, at, Vector3.Zero, 0.09f, R(0.10f, 0.22f), 0, 1f);
                    for (int k = 0; k < 3; k++) Add(What.Spark, at, new Vector3(R(-1.2f, 1.2f), R(0.2f, 1.9f), R(-1.2f, 1.2f)), R(0.35f, 0.8f), R(0.016f, 0.03f), 0, 1f);
                    made += 4;
                }
            }
        }
        if (!_any) return;
        _any = false;
        float d = (float)Math.Min(dt, 0.1);
        for (int i = 0; i < MostPuffs; i++)
        {
            ref var p = ref _puffs[i];
            int o = i * Stride;
            if (p.Life <= 0 || p.Age >= p.Life) { _buf[o] = _buf[o + 5] = _buf[o + 10] = 0; _buf[o + 15] = 0; continue; }
            _any = true;
            p.Age += d;
            float f = Mathf.Min(1, p.Age / p.Life);
            p.At += p.Go * d;
            if (p.Kind == What.Spark) p.Go.Y -= 3.7f * d;                                   // Mars's own pull
            else if (p.Kind == What.Dust) { p.Go.Y -= 0.55f * d; p.Go *= 1 - 0.9f * d; }
            else p.Go *= 1 - 0.55f * d;
            float size = p.Size + p.Grow * p.Age;
            var c = p.Kind switch { What.Dust => ViewStyle.DustPuff, What.Vapour => ViewStyle.VapourPuff, _ => ViewStyle.WeldSpark };
            float thick = p.Kind == What.Spark ? 1 - f * f : p.Thick * Mathf.Min(1, f * 7) * (1 - f) * (1 - f * 0.4f);
            _buf[o] = size; _buf[o + 1] = 0; _buf[o + 2] = 0; _buf[o + 3] = p.At.X;
            _buf[o + 4] = 0; _buf[o + 5] = size; _buf[o + 6] = 0; _buf[o + 7] = p.At.Y;
            _buf[o + 8] = 0; _buf[o + 9] = 0; _buf[o + 10] = size; _buf[o + 11] = p.At.Z;
            _buf[o + 12] = c.R; _buf[o + 13] = c.G; _buf[o + 14] = c.B; _buf[o + 15] = thick;
            _buf[o + 16] = p.Kind == What.Spark ? 1 : 0; _buf[o + 17] = p.Seed; _buf[o + 18] = p.Turn + p.Age * 0.2f;
        }
        _mm.Buffer = _buf;
    }
}
