using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// How a rover rides (data/machines.json, "vehicles"; view only, the sim knows a place and a heading): every wheel stands on the ground under it
/// and over the small stones there, on an arm and a spring that give; the wheels turn by the way driven and steer into the bend; the body hangs on
/// those springs, so it squats as it pulls away, dips as it stops and leans out of a turn; a trailer is towed by its eye and cuts the corner, as
/// they do; and the wheels throw dust by how fast it really drives, less of it on a beaten track.
/// </summary>
public sealed partial class VehicleLayer
{
    /// <summary>The numbers of it (Machines.Book.Ride).</summary>
    public sealed class RideRule
    {
        public float MostTurnsS, WheelUpM, WheelDownM, StoneM, StoneEveryM, WheelS;
        public float SwayHz, SwayDamp, SquatDeg, SquatMostDeg, LeanDeg, LeanMostDeg, BoardM, SteerMostDeg, TowMostDeg;
        public float DustEveryM, DustFullMs, DustLeast;
        public float[] DustOnRoad = [];   // by the ground's stage: loose, prints, track, road
        public float DustUp, DustBack, DustSide, DustLifeS, DustSizeM, DustGrow, DustThick;
    }

    /// <summary>A puff of dust off a wheel: where, how it flies (view m/s), and how much of a full one it is.</summary>
    public readonly record struct Kick(Vector3 At, Vector3 Go, float Hard);

    /// <summary>What the wheels threw up in the last frame drawn.</summary>
    public List<Kick> Kicks { get; } = new();

    sealed class Ride
    {
        public Transform3D Ground, Body, Trailer;       // the ground's lean under it, the body on its springs, the trailer behind
        public double T; public float Rolled, Went, Pace, Bend, Yaw, TowYaw, TowPitch, TowRoll;
        public Vector3 Sway, Swing;                     // up (m), nose up, right side down (rad), and how fast each changes
        public float[] Wheels = [];                     // each wheel's height over where it hangs at rest (m)
        public bool Aboard, Known;
    }

    readonly Dictionary<string, Ride> _rides = new(StringComparer.Ordinal);
    readonly RandomNumberGenerator _dice = new() { Seed = 11 };

    /// <summary>The ground a wheel feels: the land and the stones on it, too small to be in the land's own shape.</summary>
    static float Underfoot(RideRule q, float x, float z)
    {
        static float Hash(int i, int j) { uint h = (uint)i * 374761393u + (uint)j * 668265263u; h = (h ^ h >> 13) * 1274126177u; return ((h ^ h >> 16) & 0xFFFF) / 65535f; }
        float u = x / q.StoneEveryM, w = z / q.StoneEveryM; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(w);
        float a = Mathf.SmoothStep(0, 1, u - i), b = Mathf.SmoothStep(0, 1, w - j);
        float n = Mathf.Lerp(Mathf.Lerp(Hash(i, j), Hash(i + 1, j), a), Mathf.Lerp(Hash(i, j + 1), Hash(i + 1, j + 1), a), b);
        return Ground(x, -z) + q.StoneM * n * n;
    }

    /// <param name="dt">View seconds since the last frame: 0 while the game is paused.</param>
    Ride RideOf(VehicleSnap v, Models.Models.RoverModel model, double t, float dt, RoadsSnap? roads)
    {
        var q = Machines.Book.Ride;
        if (!_rides.TryGetValue(v.Id, out var r)) _rides[v.Id] = r = new Ride();
        var g = WorldOf(v, t);
        var pose = v.PoseAt(t);
        float yaw = (float)pose.H;
        var gone = g.Origin - r.Ground.Origin;
        float step = gone.Dot(g.Basis.X), turned = Mathf.Wrap(yaw - r.Yaw, -Mathf.Pi, Mathf.Pi);
        if (!r.Known || gone.LengthSquared() > 2500)
        {   // new here, or the clock was moved on: it stands where it is, all at rest
            r.Known = true; r.Sway = r.Swing = Vector3.Zero; r.Pace = r.Bend = r.Went = 0; r.TowYaw = yaw; r.Aboard = v.Aboard; r.T = t;
            r.Wheels = new float[model.Wheels.Count];
            step = turned = 0; r.Yaw = yaw; r.Ground = g;
            dt = 10;
        }
        double simS = t - r.T;
        // ---- the wheels' turn and lock
        float most = q.MostTurnsS * Mathf.Tau * model.WheelR * Mathf.Max(dt, 0.0001f);
        r.Rolled = (r.Rolled + Mathf.Clamp(step, -most, most)) % (Mathf.Tau * model.WheelR);   // quicker than this it would seem to stand or run back
        float soon = 1 - Mathf.Exp(-dt / 0.15f);
        if (Mathf.Abs(step) > 0.002f) r.Bend = Mathf.Lerp(r.Bend, Mathf.Clamp(turned / step, -1, 1), soon);
        // ---- the body on its springs: pushed by pulling away and stopping, by a bend, by somebody climbing in
        float push = 0, lean = 0;
        if (dt is > 0 and < 5)
        {
            float pace = step / dt, was = r.Pace;
            r.Pace = Mathf.Lerp(r.Pace, pace, 1 - Mathf.Exp(-dt / 0.35f));
            push = Mathf.Clamp((r.Pace - was) / dt * q.SquatDeg, -q.SquatMostDeg, q.SquatMostDeg);
            lean = Mathf.Clamp(r.Pace * turned / dt * q.LeanDeg, -q.LeanMostDeg, q.LeanMostDeg);
        }
        if (v.Aboard != r.Aboard) { r.Swing.X -= q.BoardM * Mathf.Tau * q.SwayHz; r.Aboard = v.Aboard; }
        // ---- each wheel to the ground under it, seen from a body that lies with the ground
        float up = 0, nose = 0, side = 0;
        int own = model.TrailerWheels > 0 ? model.Wheels.Count - model.TrailerWheels : model.Wheels.Count;
        float follow = 1 - Mathf.Exp(-dt / q.WheelS);
        for (int i = 0; i < own; i++)
        {
            var w = model.Wheels[i];
            var at = g * w;
            float want = Underfoot(q, at.X, at.Z) + model.WheelR - at.Y;
            r.Wheels[i] = Mathf.Lerp(r.Wheels[i], want, follow);
            up += want / own; nose += want * w.X; side += want * w.Z;
        }
        float xx = model.Wheels.Take(own).Sum(w => w.X * w.X), zz = model.Wheels.Take(own).Sum(w => w.Z * w.Z);
        var rest = new Vector3(up, nose / xx + Mathf.DegToRad(push), -side / zz + Mathf.DegToRad(lean));
        if (dt >= 5) { r.Sway = rest; r.Swing = Vector3.Zero; }
        else
        {
            float k = Mathf.Tau * q.SwayHz;
            for (float left = Math.Min(dt, 0.1f); left > 0; left -= 0.012f)
            {
                float d = Math.Min(left, 0.012f);
                r.Swing += ((rest - r.Sway) * k * k - r.Swing * 2 * q.SwayDamp * k) * d;
                r.Sway += r.Swing * d;
            }
        }
        r.Body = g * new Transform3D(new Basis(Vector3.Back, r.Sway.Y) * new Basis(Vector3.Right, r.Sway.Z), new Vector3(0, r.Sway.X, 0));
        // ---- the trailer: its axle follows the eye it is towed by; pushed back, it is steered straight
        if (own < model.Wheels.Count)
        {
            var eye = r.Body * model.Eye;
            float arm = -model.Wheels[own].X;   // the axle behind the eye
            var from = r.Ground * (model.Eye with { Y = 0 });
            var to = g * (model.Eye with { Y = 0 });
            if (step >= 0)
            {
                var axle = from - new Vector3(Mathf.Cos(r.TowYaw), 0, -Mathf.Sin(r.TowYaw)) * arm;
                var pull = to - axle;
                if (step > 0.0005f) r.TowYaw = Mathf.Atan2(-pull.Z, pull.X);
            }
            float off = Mathf.Wrap(r.TowYaw - yaw, -Mathf.Pi, Mathf.Pi), far = Mathf.DegToRad(q.TowMostDeg);
            if (step < 0) off *= Mathf.Exp(step / arm);
            r.TowYaw = yaw + Mathf.Clamp(off, -far, far);
            var way = new Basis(Vector3.Up, r.TowYaw);
            float Under(int i) { var w = to + way * (model.Wheels[i] with { Y = 0 }); return Underfoot(q, w.X, w.Z); }
            float a = Under(own), b = Under(own + 1), gauge = Mathf.Abs(model.Wheels[own].Z - model.Wheels[own + 1].Z);
            bool firstRight = model.Wheels[own].Z > 0;
            float pitch = Mathf.Atan2(eye.Y - model.Eye.Y - (a + b) / 2, arm), roll = Mathf.Atan2(firstRight ? b - a : a - b, gauge);   // right side down is plus
            r.TowPitch = Mathf.Lerp(r.TowPitch, pitch, follow); r.TowRoll = Mathf.Lerp(r.TowRoll, roll, follow);
            var hang = way * new Basis(Vector3.Back, r.TowPitch) * new Basis(Vector3.Right, r.TowRoll);
            r.Trailer = new Transform3D(hang, eye - hang * new Vector3(0, model.Eye.Y, 0));
        }
        // ---- the dust: by the metre, by how fast it really goes, by what it drives on
        if (step != 0 && simS > 0 && dt is > 0 and < 5)
        {
            float real = (float)(Mathf.Abs(step) / simS), hard = Mathf.Clamp(real / q.DustFullMs, 0, 1);
            int stage = roads?.StageAt(pose.X, pose.Y) ?? 0;
            hard *= q.DustOnRoad.Length == 0 ? 1 : q.DustOnRoad[Math.Min(stage, q.DustOnRoad.Length - 1)];
            r.Went += Mathf.Abs(step);
            int n = Math.Min(4, (int)(r.Went / q.DustEveryM));
            if (n > 0) r.Went %= q.DustEveryM;
            if (hard > q.DustLeast)
                for (int k = 0; k < n; k++)
                    for (int i = 0; i < model.Wheels.Count; i++)
                    {
                        // the wheels in front throw it on those behind: a third of a puff, the last pair and the trailer's all of it
                        bool last = i >= own || model.Wheels[i].X * step < 0 && Mathf.Abs(model.Wheels[i].X) > 0.5f;
                        if (!last && _dice.Randf() > 0.33f) continue;
                        var on = i < own ? g * model.Wheels[i] : r.Trailer * model.Wheels[i];
                        var back = -g.Basis.X * Mathf.Sign(step);
                        on += back * (model.WheelR * 0.8f) - gone * (k + _dice.Randf()) / n;
                        on.Y = Ground(on.X, -on.Z) + 0.06f;
                        Kicks.Add(new Kick(on, back * q.DustBack * hard * _dice.RandfRange(0.4f, 1.3f) + g.Basis.Z * q.DustSide * _dice.RandfRange(-1, 1) + Vector3.Up * q.DustUp * hard * _dice.RandfRange(0.4f, 1.2f), hard));
                    }
        }
        r.T = t; r.Yaw = yaw; r.Ground = g;
        return r;
    }

    // ---- the running gear: one mesh a part and size, drawn once for all rovers
    readonly Dictionary<(string Part, float R), (MultiMesh Mesh, int Used)> _gear = new();

    void Put((string, float) part, Func<ArrayMesh> mesh, Transform3D at)
    {
        if (!_gear.TryGetValue(part, out var g))
        {
            g = (new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh(), InstanceCount = 16 }, 0);
            AddChild(new MultiMeshInstance3D { Multimesh = g.Mesh, MaterialOverride = BuildingLayer.RoverMaterial() });
        }
        if (g.Used >= g.Mesh.InstanceCount)
        {   // more of them: a new count forgets the places set so far
            var set = Enumerable.Range(0, g.Used).Select(g.Mesh.GetInstanceTransform).ToArray();
            g.Mesh.InstanceCount *= 2;
            for (int i = 0; i < set.Length; i++) g.Mesh.SetInstanceTransform(i, set[i]);
        }
        g.Mesh.SetInstanceTransform(g.Used, at);
        _gear[part] = (g.Mesh, g.Used + 1);
    }

    /// <summary>A rover's wheels, hubs, arms and springs where its ride has them.</summary>
    void DrawGear(Models.Models.RoverModel model, Ride r)
    {
        foreach (var (part, at) in Gear(model, r)) Put((part, model.WheelR), () => Models.Models.RoverGear(part, model.WheelR), at);
    }

    static IEnumerable<(string Part, Transform3D At)> Gear(Models.Models.RoverModel model, Ride r)
    {
        var q = Machines.Book.Ride;
        int own = model.Wheels.Count - model.TrailerWheels;
        var turn = new Basis(Vector3.Back, -r.Rolled / model.WheelR);
        for (int i = 0; i < model.Wheels.Count; i++)
        {
            if (i >= own) { yield return ("wheel", r.Trailer * new Transform3D(turn, model.Wheels[i])); continue; }
            var w = model.Wheels[i];
            // from the ground's frame into the body's, no further than its arm lets it
            var hub = r.Body.AffineInverse() * (r.Ground * (w + Vector3.Up * r.Wheels[i]));
            hub = new Vector3(w.X, Mathf.Clamp(hub.Y, w.Y - q.WheelDownM, w.Y + q.WheelUpM), w.Z);
            float most = Mathf.DegToRad(q.SteerMostDeg);
            var steer = new Basis(Vector3.Up, Mathf.Clamp(Mathf.Atan(w.X * r.Bend), -most, most));
            yield return ("wheel", r.Body * new Transform3D(steer * turn, hub));
            yield return (w.Z > 0 ? "hub_right" : "hub_left", r.Body * new Transform3D(steer, hub));
            var leg = model.Legs[i];
            var foot = hub with { Z = leg.Arm.Z };
            yield return ("arm", r.Body * Models.Hinge.Span(leg.Arm, foot));
            yield return ("spring", r.Body * Models.Hinge.Span(foot, leg.Spring));
        }
    }
}
