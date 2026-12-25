using System.IO;
using System.Text.Json;
using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// data/machines.json: what moves on which model, how, and what has to run for it. The model says which of its parts are loose and what they hang
/// on (Models.Hinge); this says how far each has turned or slid at a moment; BuildingLayer draws the ones in view. A loose part is one more mesh
/// for all machines of a kind, so a big colony costs a few numbers a machine and no more draws. View only.
/// </summary>
public sealed class Machines
{
    public static Machines Book { get; private set; } = null!;

    /// <summary>Reads the file once; every colony of this run uses the same.</summary>
    public static void Open(string dataDir) => Book ??= new Machines(Path.Combine(dataDir, "machines.json"));

    public enum Drive : byte { Converters, Wind, Use }
    public enum Spray : byte { Dust, Vapour, Sparks }

    /// <summary>One value over a cycle: keys at rising shares of it, eased from each to the next.</summary>
    public sealed class Keys(float[] at, float[] value)
    {
        public float this[float u]
        {
            get
            {
                int i = 0;
                while (i + 1 < at.Length && at[i + 1] <= u) i++;
                if (i + 1 >= at.Length || u <= at[i]) return value[i];
                float f = (u - at[i]) / (at[i + 1] - at[i]);
                return Mathf.Lerp(value[i], value[i + 1], f * f * (3 - 2 * f));
            }
        }
    }

    public sealed class PartRule
    {
        public Vector3 Turn;
        public Keys? X, Y, Z, Rx, Ry, Rz, Size, Glow;
    }

    public sealed record Fx(Spray What, string Part, Vector3 At, float From, float To, float PerS);

    /// <summary>Parts that run together.</summary>
    public sealed class Group
    {
        public Drive By;
        public string[] While = Array.Empty<string>();
        public float StartS, StopS, CycleS;
        public float MostTurn;   // the fastest of its parts, in turns for each of the group's
        public readonly Dictionary<string, PartRule> Parts = new(StringComparer.Ordinal);
        public readonly List<Fx> Sprays = new();
    }

    /// <summary>An airlock's trip out, as shares of its cycle (coming in is the same backwards): how far its room door stands open, how far a
    /// suitport's cover hangs over the port, and when the gap behind a suit is vented.</summary>
    public Keys RoomDoor = null!, PortCover = null!;
    /// <summary>A trip through a suitport, as shares of its cycle: stepping down from the ring going out; the turn and the steps back to it coming in. PortSpread:
    /// how much later than the first the last of those who start together may start.</summary>
    public (float From, float To) StepOut, TurnRound, StepBack, WalkIn, ClimbIn, Wake;
    public float PortSpread;
    public float CoverUpDeg, VentFrom, VentTo, VentPerS, BlinkS;

    /// <summary>How rovers ride and what their wheels throw up.</summary>
    public readonly VehicleLayer.RideRule Ride;

    readonly Dictionary<string, Group[]> _byModel = new(StringComparer.Ordinal);
    readonly float _standsBelow, _slowest, _tipMs, _mostTurnsS;

    public Group[]? Of(string? model) => model != null && _byModel.TryGetValue(model, out var g) ? g : null;

    /// <summary>For pictures (--machines run): everything runs, whatever the colony has power and hands for.</summary>
    public bool AllRun;

    /// <summary>How fast a group should go now: 0 standing, 1 full speed (a rotor: turns a second). sweptM: a rotor's radius.</summary>
    public float Speed(Group g, BuildingSnap b, float sweptM)
    {
        if (b.Work != null) return 0;
        if (AllRun) return g.By == Drive.Wind ? 0.5f : 1;
        if (b.Off || b.WornOut || b.ShutDown) return 0;
        switch (g.By)
        {
            case Drive.Use: return b.Using > 0 ? 1 : 0;
            case Drive.Wind:
                double w = 0;
                foreach (var f in b.Flows) if (f.Resource == "power" && f.PerS > 0) w += f.PerS;
                if (w < 1 || sweptM <= 0) return 0;
                return Mathf.Min(_mostTurnsS / g.MostTurn, _tipMs * Mathf.Pow((float)w / (Mathf.Pi * sweptM * sweptM), 1 / 3f) / (Mathf.Tau * sweptM));
            default:
                double run = 0;
                foreach (var p in b.Parts) if (g.While.Length == 0 || Array.IndexOf(g.While, p.Name) >= 0) run = Math.Max(run, p.Run);
                return run < _standsBelow ? 0 : Mathf.Max(_slowest, (float)Math.Min(1, run));
        }
    }

    /// <summary>One machine's own state: how fast each group goes and how far it has come (seconds at full speed, never set back).</summary>
    public sealed class Running
    {
        public readonly float[] Want, Speed;
        public readonly double[] Ran;
        public bool Posed;   // its parts stand where the numbers say

        /// <summary>One that stands at its first keys.</summary>
        public Running(Group[] groups) { Want = new float[groups.Length]; Speed = new float[groups.Length]; Ran = new double[groups.Length]; }

        public Running(Group[] groups, string id) : this(groups)
        {
            uint h = 2166136261; foreach (char c in id) h = (h ^ c) * 16777619;   // no two in step
            for (int i = 0; i < groups.Length; i++) { Speed[i] = -1; Ran[i] = h % 997 / 997.0 * Math.Max(1, groups[i].CycleS); }
        }

        /// <summary>Runs on by dt seconds; true if anything moved.</summary>
        public bool Step(Group[] groups, float dt)
        {
            bool moved = false;
            for (int i = 0; i < groups.Length; i++)
            {
                float was = Speed[i], want = Want[i];
                if (was < 0) { Speed[i] = want; moved = true; }   // first seen: as it is, no start-up
                else if (was != want)
                {
                    float full = groups[i].By == Drive.Wind ? 0.5f : 1;
                    Speed[i] = Mathf.MoveToward(was, want, dt * full / Mathf.Max(0.05f, want > was ? groups[i].StartS : groups[i].StopS));
                    moved |= Speed[i] != was;
                }
                if (Speed[i] > 0 && dt > 0) { Ran[i] += Speed[i] * dt; moved = true; }
            }
            return moved;
        }

        /// <summary>Where a group is in its cycle, 0 to 1.</summary>
        public float Share(Group[] groups, int g) => groups[g].CycleS > 0 ? (float)(Ran[g] / groups[g].CycleS % 1) : 0;
    }

    /// <summary>A loose part of a model with its rule: Group -1 has none and only follows what it hangs on.</summary>
    public readonly record struct Joint(Hinge Hinge, int Group, PartRule? Rule, int On, int To);

    /// <summary>The loose parts of a model, tied to their rules and to each other.</summary>
    public static Joint[] Tie(IReadOnlyList<Hinge> hinges, Group[] groups, string model)
    {
        int Named(string? name)
        {
            if (name == null) return -1;
            for (int i = 0; i < hinges.Count; i++) if (hinges[i].Name == name) return i;
            throw new InvalidDataException($"machines.json {model}: the model has no loose part '{name}'");
        }
        foreach (var g in groups) { foreach (var n in g.Parts.Keys) Named(n); foreach (var f in g.Sprays) Named(f.Part); }
        var joints = new Joint[hinges.Count];
        for (int i = 0; i < joints.Length; i++)
        {
            int g = Array.FindIndex(groups, q => q.Parts.ContainsKey(hinges[i].Name));
            joints[i] = new Joint(hinges[i], g, g < 0 ? null : groups[g].Parts[hinges[i].Name], Named(hinges[i].On), Named(hinges[i].ToOn));
        }
        return joints;
    }

    /// <summary>
    /// Where every loose part is now. moved[i] takes a place of the model at rest to where part i has carried it; drawn[i] is what its mesh is
    /// drawn with, in the model's frame; glow[i] how hot it is.
    /// </summary>
    public static void Pose(Joint[] joints, Group[] groups, Running run, Transform3D[] moved, Transform3D[] drawn, float[] glow)
    {
        for (int i = 0; i < joints.Length; i++)
        {
            var j = joints[i]; var h = j.Hinge;
            var on = j.On < 0 ? Transform3D.Identity : moved[j.On];
            float speed = j.Group < 0 ? 0 : run.Speed[j.Group], u = j.Group < 0 ? 0 : run.Share(groups, j.Group);
            glow[i] = j.Rule is { Glow: { } lit } ? lit[u] * Mathf.Min(1, speed) : Mathf.Min(1, speed);
            if (h.To is { } to)   // stretched from one place to another
            {
                drawn[i] = Hinge.Span(on * h.Pivot, j.To < 0 ? to : moved[j.To] * to);
                moved[i] = on;
                continue;
            }
            if (h.Hangs is { } from)   // it hangs plumb from there, whatever that leans
                on = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(-on.Basis.X.Z, on.Basis.X.X)), on * from) * new Transform3D(Basis.Identity, -from);
            var turn = Basis.Identity; var shift = Vector3.Zero; float size = 1;
            if (j.Rule is { } r)
            {
                turn = Basis.FromEuler(new Vector3(r.Rx?[u] ?? 0, r.Ry?[u] ?? 0, r.Rz?[u] ?? 0) * (Mathf.Pi / 180));
                if (r.Turn != Vector3.Zero) turn *= Basis.FromEuler(new Vector3(Round(r.Turn.X), Round(r.Turn.Y), Round(r.Turn.Z)));
                shift = new Vector3(r.X?[u] ?? 0, r.Y?[u] ?? 0, r.Z?[u] ?? 0);
                size = Mathf.Max(0.001f, r.Size?[u] ?? 1);
            }
            float Round(float perS) => (float)(run.Ran[j.Group] * perS % 1) * Mathf.Tau;
            var basis = on.Basis * h.Rest * turn;
            var at = on * h.Pivot + on.Basis * (h.Rest * shift);
            drawn[i] = new Transform3D(size == 1 ? basis : basis.Scaled(Vector3.One * size), at);
            var carried = basis * h.Rest.Transposed();
            moved[i] = new Transform3D(carried, at - carried * h.Pivot);
        }
    }

    // ---- the file

    Machines(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = doc.RootElement;
        float Value(string key) => root.TryGetProperty(key, out var e) ? e.GetProperty("value").GetSingle() : throw new InvalidDataException($"machines.json has no '{key}'");
        _standsBelow = Value("stands_below"); _slowest = Value("slowest"); _tipMs = Value("tip_m_s"); _mostTurnsS = Value("most_turns_s");
        var lk = root.GetProperty("airlock");
        RoomDoor = KeysOf(lk.GetProperty("room_door")) ?? throw new InvalidDataException("machines.json airlock: room_door needs keys at rising shares");
        (float, float) Span(string key) => (lk.GetProperty(key)[0].GetSingle(), lk.GetProperty(key)[1].GetSingle());
        StepOut = Span("step_out"); WalkIn = Span("walk_in"); ClimbIn = Span("climb_in"); Wake = Span("wake"); TurnRound = Span("turn_round"); StepBack = Span("step_back"); PortSpread = lk.GetProperty("spread").GetSingle();
        PortCover = KeysOf(lk.GetProperty("port_cover")) ?? throw new InvalidDataException("machines.json airlock: port_cover needs keys at rising shares");
        CoverUpDeg = Num(lk, "cover_up_deg", 165); VentFrom = Num(lk, "vent_from", 0.5f); VentTo = Num(lk, "vent_to", 0.6f); VentPerS = Num(lk, "vent_per_s", 20); BlinkS = Num(lk, "blink_s", 0.8f);
        var ve = root.GetProperty("vehicles");
        float Of(string key) => ve.TryGetProperty(key, out var e) ? e.GetSingle() : throw new InvalidDataException($"machines.json vehicles has no '{key}'");
        Ride = new VehicleLayer.RideRule
        {
            MostTurnsS = Of("most_turns_s"), WheelUpM = Of("wheel_up_m"), WheelDownM = Of("wheel_down_m"), StoneM = Of("stone_m"), StoneEveryM = Of("stone_every_m"), WheelS = Of("wheel_s"),
            SwayHz = Of("sway_hz"), SwayDamp = Of("sway_damping"), SquatDeg = Of("squat_deg"), SquatMostDeg = Of("squat_most_deg"), LeanDeg = Of("lean_deg"), LeanMostDeg = Of("lean_most_deg"),
            BoardM = Of("board_m"), SteerMostDeg = Of("steer_most_deg"), TowMostDeg = Of("tow_most_deg"),
            DustEveryM = Of("dust_every_m"), DustFullMs = Of("dust_full_m_s"), DustLeast = Of("dust_least"), DustOnRoad = ve.GetProperty("dust_by_ground").EnumerateArray().Select(e => e.GetSingle()).ToArray(),
            DustUp = Of("dust_up"), DustBack = Of("dust_back"), DustSide = Of("dust_side"), DustLifeS = Of("dust_life_s"), DustSizeM = Of("dust_size_m"), DustGrow = Of("dust_grow"), DustThick = Of("dust_thick"),
        };
        foreach (var m in root.GetProperty("machines").EnumerateObject()) _byModel[m.Name] = m.Value.EnumerateArray().Select(g => ReadGroup(m.Name, g)).ToArray();
    }

    /// <summary>Keys at rising shares; null if they are not.</summary>
    static Keys? KeysOf(JsonElement e)
    {
        var keys = e.EnumerateArray().Select(k => (At: k[0].GetSingle(), V: k[1].GetSingle())).ToArray();
        return keys.Length == 0 || keys.Zip(keys.Skip(1)).Any(q => q.First.At >= q.Second.At) ? null : new Keys(keys.Select(q => q.At).ToArray(), keys.Select(q => q.V).ToArray());
    }

    static float Num(JsonElement e, string key, float or) => e.TryGetProperty(key, out var v) ? v.GetSingle() : or;
    static Vector3 Vec(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

    static Group ReadGroup(string model, JsonElement e)
    {
        InvalidDataException Bad(string what) => new($"machines.json {model}: {what}");
        var g = new Group
        {
            By = e.TryGetProperty("by", out var by) ? by.GetString() switch { "wind" => Drive.Wind, "use" => Drive.Use, var w => throw Bad($"nothing runs by '{w}'") } : Drive.Converters,
            While = e.TryGetProperty("while", out var wh) ? wh.EnumerateArray().Select(x => x.GetString()!).ToArray() : Array.Empty<string>(),
            StartS = Num(e, "start_s", 1), StopS = Num(e, "stop_s", 1), CycleS = Num(e, "cycle_s", 0),
        };
        foreach (var p in e.GetProperty("parts").EnumerateObject())
        {
            var r = new PartRule();
            foreach (var c in p.Value.EnumerateObject())
            {
                if (c.Name == "turn") { r.Turn = Vec(c.Value); g.MostTurn = Mathf.Max(g.MostTurn, r.Turn.Length()); continue; }
                var k = KeysOf(c.Value) ?? throw Bad($"{p.Name}'s {c.Name} needs keys at rising shares");
                if (g.CycleS <= 0) throw Bad($"{p.Name} has keys but its group no cycle_s");
                switch (c.Name)
                {
                    case "x": r.X = k; break; case "y": r.Y = k; break; case "z": r.Z = k; break;
                    case "rx": r.Rx = k; break; case "ry": r.Ry = k; break; case "rz": r.Rz = k; break;
                    case "size": r.Size = k; break; case "glow": r.Glow = k; break;
                    default: throw Bad($"{p.Name} cannot move by '{c.Name}'");
                }
            }
            g.Parts[p.Name] = r;
        }
        if (e.TryGetProperty("fx", out var fx))
            foreach (var f in fx.EnumerateArray())
                g.Sprays.Add(new Fx(f.GetProperty("what").GetString() switch { "dust" => Spray.Dust, "vapour" => Spray.Vapour, "sparks" => Spray.Sparks, var w => throw Bad($"no such spray '{w}'") },
                    f.GetProperty("part").GetString()!, Vec(f.GetProperty("at")), Num(f, "from", 0), Num(f, "to", 1), Num(f, "per_s", 5)));
        return g;
    }
}
