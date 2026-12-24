using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// A place of their own for everybody who stands about: one each, clear of every hull, panel, table and other person. View only: the sim says which
/// building they are at and ends their walk beside it (a handful of spots, shared); from there they go on along its walls (Data/StandRing.cs)
/// to where there is room. Whoever builds stands where the work has got to, on a side the camera sees if one is open, and goes in by the hatch
/// for the last of it, once a room has its walls. A place is kept until they leave or do something else, so a crowd that stands still costs nothing.
/// </summary>
public static class Stands
{
    /// <summary>A building as those round it and in it see it. Made when the first of them gets there.</summary>
    sealed class Ground
    {
        public required BuildingSnap Of;
        public required StandRing Ring;
        public Transform3D World;
        public Model? Model;
        public bool Room;            // one can go in
        public bool[]? Unseen;       // by sample of the ring, a site only: behind something from where the camera looks as a rule
        public float[]? Further;     // by sample of the ring: how much further out than it they stand, where the model spills past its footprint
        public bool AlongX; public float Half;   // a site: the way the work goes along it
    }

    struct Stand
    {
        public Ground? At;           // null: a spot of the open floor or ground (Spot)
        public bool Has;
        public string Id; public CrewDoing Doing; public double X, Y; public int Layout; public float Front; public bool In;
        public double S, On;         // along the ring: where to, and where they are
        public Vector2[]? Way;       // in by the hatch: from the ring to their spot on the floor (map)
        public float Deep, Long;     // how far they are along it, and how long it is (m)
        public Vector3 Spot;
        public float Yaw;            // the way they look while they walk along (NaN: they stand)
    }

    static Stand[] s_all = Array.Empty<Stand>();
    static readonly Dictionary<string, Ground> s_grounds = new(StringComparer.Ordinal);
    static readonly Dictionary<string, BuildingSnap> s_buildings = new(StringComparer.Ordinal);
    static readonly Dictionary<string, (Model Model, Transform3D World)> s_models = new(StringComparer.Ordinal);
    static readonly Dictionary<string, float> s_front = new(StringComparer.Ordinal);   // per site: where the work is along it (m from its middle)
    static readonly Dictionary<string, float> s_built = new(StringComparer.Ordinal);
    static readonly Dictionary<string, FloorPlan> s_floors = new(StringComparer.Ordinal);
    static TurnedBox[] s_boxes = Array.Empty<TurnedBox>();
    static float[] s_highs = Array.Empty<float>();
    static GameData s_data = null!;
    static int s_layout;
    static readonly List<Vector2> s_taken = new();   // scratch: who stands near

    /// <summary>How fast they walk (m/s of sim time).</summary>
    public static double WalkMps { get; private set; } = 1;
    static float ApartM => (float)s_data.Crew.Need("stand_apart_m");
    const float WorkStepM = 1.2f;   // they follow the work a pace at a time, not by the inch
    const float RoomWallM = 0.6f;   // off the walls of a room
    const float MostOffM = 1.2f;    // a sim's spot further off a building's line than this is no spot at the building

    /// <summary>Another colony.</summary>
    public static void Clear()
    {
        s_all = Array.Empty<Stand>();
        s_grounds.Clear(); s_buildings.Clear(); s_models.Clear(); s_front.Clear(); s_built.Clear();
        s_boxes = Array.Empty<TurnedBox>();
    }

    /// <summary>On a layout change: what stands where. Who holds a place looks for a new one the next frame.</summary>
    public static void Build(ColonySnapshot s, GameData data, IEnumerable<(string Id, Model Model, Transform3D World)> models, Func<string, float> high)
    {
        s_data = data; s_layout++; WalkMps = data.Crew.Need("walk_speed_m_s");
        s_grounds.Clear(); s_buildings.Clear(); s_models.Clear();
        foreach (var b in s.Buildings) s_buildings[b.Id] = b;
        foreach (var (id, model, world) in models) s_models[id] = (model, world);
        s_boxes = s.Buildings.Select(b => b.Box).ToArray();
        s_highs = s.Buildings.Select(b => high(b.Kind)).ToArray();
        foreach (var id in s_front.Keys.Where(id => !s_buildings.TryGetValue(id, out var b) || b.Work == null).ToList()) { s_front.Remove(id); s_built.Remove(id); }
    }

    /// <summary>How far a site is (0 to 1): once along it for the frame, once more for the panels, as parts.gdshader draws it.</summary>
    public static void Work(string id, float built)
    {
        if (!s_buildings.TryGetValue(id, out var b)) return;
        float half = (float)Math.Max(b.Box.Hx, b.Box.Hy);
        float along = built <= 0 ? 0 : built < 0.5f ? built / 0.5f : Mathf.Min(1, (built - 0.5f) / 0.45f);
        s_front[id] = Mathf.Round((2 * along - 1) * half / WorkStepM) * WorkStepM;
        s_built[id] = built;
    }

    static Ground? GroundOf(string id)
    {
        if (s_grounds.TryGetValue(id, out var g)) return g;
        if (!s_buildings.TryGetValue(id, out var b)) return null;
        var def = s_data.Buildings[b.Kind];
        g = new Ground { Of = b, Ring = new StandRing(b.Box, s_boxes, s_data.Crew.Need("stand_out_m"), s_data.Crew.Need("stand_clear_m")), World = BuildingLayer.WorldOf(b), Room = def.Pressurised && def.Special == null };
        if (s_models.TryGetValue(id, out var m)) g.Model = m.Model;
        bool turned = Placement.Turned(b.RotDeg);
        double hx = turned ? b.Box.Hy : b.Box.Hx, hz = turned ? b.Box.Hx : b.Box.Hy;   // the model's own sides
        g.AlongX = hx >= hz; g.Half = (float)Math.Max(hx, hz);
        if (SpillOf(g) is var spill && spill.Any(m => m > StepRoomM)) g.Further = Further(g, spill);
        if (spill.All(m => m > StepRoomM)) g.Room = false;   // banked with soil all round: no hatch to go in by till it stands
        if (b.Work != null) g.Unseen = Unseen(g.Ring);
        return s_grounds[id] = g;
    }

    /// <summary>On past what spills over the footprint's edge, unless another building is there.</summary>
    static float[] Further(Ground g, float[] spill)
    {
        var ring = g.Ring;
        float line = (float)s_data.Crew.Need("stand_out_m");
        var further = new float[ring.Samples];
        var back = g.World.Basis.Inverse();
        for (int k = 0; k < further.Length; k++)
        {
            if (!ring.OpenAt(k)) continue;
            var (x, y, nx, ny) = ring.At(k * ring.Step);
            var n = back * new Vector3((float)nx, 0, (float)-ny);
            float m = Math.Max(n.X > 0 ? n.X * spill[0] : -n.X * spill[1], n.Z > 0 ? n.Z * spill[2] : -n.Z * spill[3]) + BootsM - line;
            if (m > 0 && !Array.Exists(s_boxes, b => b.Holds(x + nx * m, y + ny * m, BootsM))) further[k] = m;
        }
        return further;
    }

    /// <summary>How much further out than elsewhere they stand on a site's south side: its crates leave them that room (CrateLayer).</summary>
    public static float FurtherSouth(BuildingSnap b)
    {
        if (GroundOf(b.Id) is not { Further: { } further } g) return Banks.SouthOf(b);
        var (x, y) = g.Of.Box.World(0, -g.Of.Box.Hy);
        return Math.Max(further[g.Ring.Sample(g.Ring.Of(x, y))], Banks.SouthOf(b));
    }
    const float BootsM = 0.35f, StepRoomM = 0.45f;   // how near the foot of a wall they stand; what may stick out of one before it is in their way

    /// <summary>Which of the ring the camera does not see as it looks when a game starts (CameraRig): what is behind the building itself or a higher one.</summary>
    static bool[] Unseen(StandRing ring)
    {
        float yaw = Mathf.DegToRad(CameraRig.IsoYawDeg), rise = Mathf.Tan(Mathf.DegToRad(CameraRig.IsoPitchDeg));
        double cx = Mathf.Sin(yaw), cy = -Mathf.Cos(yaw);   // towards the camera, on the map
        const float Chest = 1.1f, Look = 0.8f;
        var unseen = new bool[ring.Samples];
        float most = s_highs.Max();
        var (mx, my, _, _) = ring.At(0);
        double reach = ring.Long / 2 + most / rise;
        var near = Enumerable.Range(0, s_boxes.Length).Where(k => Math.Abs(s_boxes[k].X - mx) < reach + s_boxes[k].Ex && Math.Abs(s_boxes[k].Y - my) < reach + s_boxes[k].Ey).ToArray();
        for (int k = 0; k < unseen.Length; k++)
        {
            var (x, y, _, _) = ring.At(k * ring.Step);
            for (float d = Look; Chest + d * rise < most && !unseen[k]; d += Look)
                foreach (int o in near)
                    if (Chest + d * rise < s_highs[o] && s_boxes[o].Holds(x + cx * d, y + cy * d)) { unseen[k] = true; break; }
        }
        return unseen;
    }

    /// <summary>What is kept per colonist: first thing in a frame.</summary>
    public static void Hold(int crew) { if (s_all.Length != crew) Array.Resize(ref s_all, crew); }

    public static bool Holds(int i) => (uint)i < (uint)s_all.Length && s_all[i].Has;

    /// <summary>Once a frame for colonist c: true when they have just got a place, or gone from one. onLeg: the sim has them on a walk. placed: a chair, a
    /// bed or a machine of the room is theirs (Rooms). feet: where they were drawn last. way: leaving, how they get from there to where their walk
    /// starts (map, x and y by turns), null for straight.</summary>
    public static bool Settle(CrewMemberSnap c, bool onLeg, bool placed, Vector3 feet, out List<double>? way)
    {
        way = null;
        ref var st = ref s_all[c.Index];
        bool stands = c.Alive && !onLeg && !placed && c.Doing is not (CrewDoing.Dead or CrewDoing.Sleeping or CrewDoing.Driving or CrewDoing.WaitingLock);
        if (!stands)
        {
            if (!st.Has) return false;
            if (onLeg && st.At is { } left) way = Back(in st, left, c.X0, c.Y0);
            st = default;
            return true;
        }
        bool builds = c.Outside && c.Doing == CrewDoing.Building;
        float front = builds ? s_front.GetValueOrDefault(c.AtId) : 0;
        bool inside = builds && s_built.GetValueOrDefault(c.AtId) >= Motions.Book.InsideFrom;
        if (st.Has && st.Layout == s_layout && st.Id == c.AtId && st.Doing == c.Doing && st.X == c.X1 && st.Y == c.Y1 && st.Front == front && st.In == inside) return false;
        var had = st;
        var g = c.Outside && !c.ToSpot && c.Doing != CrewDoing.Patching && c.AtId != null ? GroundOf(c.AtId) : null;
        if (g != null && (!g.Ring.Any || g.Ring.Off(c.X1, c.Y1) > MostOffM && !g.Of.Box.Grow(MostOffM).Holds(c.X1, c.Y1))) g = null;
        st = new Stand { Has = true, Id = c.AtId ?? "", Doing = c.Doing, X = c.X1, Y = c.Y1, Layout = s_layout, Front = front, In = inside, At = g, Yaw = float.NaN };
        Near(c.Index, g != null ? new Vector2((float)g.Of.X, (float)g.Of.Y) : new Vector2((float)c.X1, (float)c.Y1), g != null ? (float)(g.Of.Box.Ex + g.Of.Box.Ey) + 3 : 5);
        if (g == null)
        {
            st.Spot = Spare(c);
            return !(had.Has && had.At == null && had.Spot == st.Spot);
        }
        // from where they are on the line already, or where their walk ended
        bool same = had.Has && had.At != null && had.Id == st.Id;
        double from = same ? g.Ring.OpenNear(had.On) : g.Ring.OpenNear(g.Ring.Of(feet.X, -feet.Z));
        st.On = from;
        st.S = Pick(g, from, builds, front);
        if (same && had.Deep > 0) { (st.Way, st.Deep, st.Long) = (had.Way, had.Deep, had.Long); if (inside) { st.S = st.On; return false; } }
        if (inside && g.Room && st.Way == null) GoIn(ref st, g, from);
        return !same;
    }

    /// <summary>Where the others stand within r of a point.</summary>
    static void Near(int me, Vector2 at, float r)
    {
        s_taken.Clear();
        for (int i = 0; i < s_all.Length; i++)
        {
            if (i == me || !s_all[i].Has) continue;
            ref var o = ref s_all[i];
            Vector2 p;
            if (o.At == null) p = new Vector2(o.Spot.X, -o.Spot.Z);
            else if (o.Way is { } w) p = w[^1];
            else { var a = o.At.Ring.At(o.S); p = new Vector2((float)a.X, (float)a.Y); }
            if (p.DistanceSquaredTo(at) < r * r) s_taken.Add(p);
        }
    }

    static bool Free(double x, double y, float apart)
    {
        foreach (var p in s_taken) if ((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) < apart * apart * 0.99f) return false;
        return true;
    }

    /// <summary>The place on the ring: the nearest free one; for a builder where the work is, in sight.</summary>
    static double Pick(Ground g, double from, bool builds, float front)
    {
        var ring = g.Ring;
        double best = from, least = double.MaxValue;
        for (float apart = ApartM; least == double.MaxValue && apart > 0.3f; apart *= 0.75f)   // more people than the walls have room for: closer together
            foreach (int way in new[] { 1, -1 })
                for (int k = way > 0 ? 0 : 1; k < ring.Samples; k++)
                {
                    double s = from + way * k * ring.Step;
                    if (!ring.OpenAt(ring.Sample(from) + way * k)) break;   // no further this way
                    var (x, y, _, _) = ring.At(s);
                    double cost = k * ring.Step;
                    if (builds)
                    {
                        var local = g.World.AffineInverse() * new Vector3((float)x, g.World.Origin.Y, (float)-y);
                        cost = cost * 0.1 + Math.Abs(Mathf.Clamp(g.AlongX ? local.X : local.Z, -g.Half, g.Half) - front);
                        if (Math.Abs(g.AlongX ? local.X : local.Z) > g.Half) cost += WorkStepM;   // at its end they would work on the corner post
                        if (g.Unseen is { } un && un[ring.Sample(s)]) cost += Motions.Book.InSightM;
                    }
                    if (cost >= least || !Free(x, y, apart)) continue;
                    least = cost; best = s;
                }
        return best;
    }

    /// <summary>In by the nearest open hatch and to a free bit of floor.</summary>
    static void GoIn(ref Stand st, Ground g, double from)
    {
        var b = g.Of;
        double at = double.NaN, least = double.MaxValue; Vector2 hatch = default, inward = default;
        foreach (var d in Placement.Docks(s_data.Buildings[b.Kind], b.X, b.Y, b.RotDeg))
        {
            double s = g.Ring.Of(d.X, d.Y);
            if (!g.Ring.Open(s) || g.Ring.Way(from, s) is var way && (double.IsNaN(way) || Math.Abs(way) >= least)) continue;
            at = s; least = Math.Abs(way); hatch = new((float)d.X, (float)d.Y); inward = new((float)-d.Nx, (float)-d.Ny);
        }
        if (double.IsNaN(at)) return;   // every hatch has something on it: they finish it from outside
        var line = g.Ring.At(at);
        var just = hatch + inward * 1.0f;
        if (Floor(g, just) is not { } spot) return;
        st.S = at;
        st.Way = new[] { new Vector2((float)line.X, (float)line.Y), just, spot };
        st.Long = st.Way[0].DistanceTo(just) + just.DistanceTo(spot);
    }

    /// <summary>The free bit of a room's floor nearest a point (map), or null.</summary>
    static Vector2? Floor(Ground g, Vector2 near)
    {
        if (PlanOf(g) is not { } plan) return null;
        var back = g.World.AffineInverse();
        var from = back * new Vector3(near.X, g.World.Origin.Y, -near.Y);
        for (float apart = ApartM; apart > 0.3f; apart *= 0.75f)
        {
            Vector2? best = null; float least = float.MaxValue;
            foreach (var p in plan.Free)
            {
                float d = p.DistanceSquaredTo(new Vector2(from.X, from.Z));
                if (d >= least) continue;
                var w = g.World * new Vector3(p.X, 0, p.Y);
                if (!Free(w.X, -w.Z, apart)) continue;
                least = d; best = new Vector2(w.X, -w.Z);
            }
            if (best != null) return best;
        }
        return null;
    }

    /// <summary>With no wall to stand at: the free bit of floor or open ground nearest the sim's own spot.</summary>
    static Vector3 Spare(CrewMemberSnap c)
    {
        var at = new Vector2((float)c.X1, (float)c.Y1);
        var g = c.AtId == null ? null : GroundOf(c.AtId);
        if (!c.Outside)
        {
            if (g != null && Floor(g, at) is { } spot) return new Vector3(spot.X, 0, -spot.Y);
        }
        for (float apart = ApartM; apart > 0.3f; apart *= 0.75f)
            for (int ring = 0; ring < 5; ring++)
                for (int k = 0; k < Math.Max(1, ring * 6); k++)
                {
                    var p = at + (ring == 0 ? Vector2.Zero : Vector2.FromAngle(k * Mathf.Tau / (ring * 6) + c.Index) * ring * ApartM);
                    if (!Free(p.X, p.Y, apart)) continue;
                    if (ring > 0 && c.Outside ? Array.Exists(s_boxes, b => b.Holds(p.X, p.Y, 0.4)) : ring > 0 && g != null && !g.Of.Box.Grow(-RoomWallM).Holds(p.X, p.Y)) continue;
                    return new Vector3(p.X, 0, -p.Y);
                }
        return new Vector3(at.X, 0, -at.Y);
    }

    /// <summary>The way back from where they are to where the sim has them set off: out by the hatch, round the walls.</summary>
    static List<double>? Back(in Stand st, Ground g, double x, double y)
    {
        var way = new List<double>();
        if (st.Way is { } w && st.Deep > 0)
        {
            if (st.Deep > w[0].DistanceTo(w[1])) { way.Add(w[1].X); way.Add(w[1].Y); }
            way.Add(w[0].X); way.Add(w[0].Y);
        }
        double to = g.Ring.Of(x, y), by = g.Ring.Way(st.On, g.Ring.OpenNear(to));
        if (double.IsNaN(by)) return way.Count > 0 ? way : null;
        g.Ring.Corners(st.On, by, way);
        var end = g.Ring.At(to);
        if (Math.Abs(end.X - x) + Math.Abs(end.Y - y) > 0.05) { way.Add(end.X); way.Add(end.Y); }
        return way.Count > 0 || Math.Abs(by) > 0.05 ? way : null;
    }

    /// <summary>Once a frame: colonist i goes on along the wall to their place, or in. Returns how far they went (m).</summary>
    public static float Go(int i, float most)
    {
        if ((uint)i >= (uint)s_all.Length) return 0;
        ref var st = ref s_all[i];
        if (!st.Has || st.At is not { } g || most <= 0) return 0;
        bool goesIn = st.In && st.Way != null;
        if (st.Way is { } w && (goesIn ? st.Deep < st.Long && Math.Abs(st.On - st.S) < 1e-6 : st.Deep > 0))
        {
            float was = st.Deep;
            st.Deep = Mathf.MoveToward(st.Deep, goesIn ? st.Long : 0, most);
            var d = (st.Deep < w[0].DistanceTo(w[1]) ? w[1] - w[0] : w[2] - w[1]) * (goesIn ? 1 : -1);
            if (d.LengthSquared() > 1e-6f) st.Yaw = Mathf.Atan2(d.X, -d.Y);
            if (!goesIn && st.Deep <= 0) st.Way = null;
            return Math.Abs(st.Deep - was);
        }
        if (Math.Abs(st.On - st.S) < 1e-6) { st.Yaw = float.NaN; return 0; }
        double by = g.Ring.Way(st.On, st.S);
        if (double.IsNaN(by) || Math.Abs(by) < 1e-6) { st.On = st.S; st.Yaw = float.NaN; return 0; }
        double step = Math.Clamp(by, -most, most);
        if (Math.Abs(by) <= most) st.On = st.S; else st.On += step;
        var (_, _, nx, ny) = g.Ring.At(st.On);
        var along = new Vector2((float)-ny, (float)nx) * Math.Sign(by);   // the line runs with the building on its left
        st.Yaw = Mathf.Atan2(along.X, -along.Y);
        return (float)Math.Abs(step);
    }

    /// <summary>Colonist i's place now, if they have one: where their feet are, and the way they look (NaN: as they came).</summary>
    public static (Vector3 Feet, float Yaw)? Of(int i, float indoorY)
    {
        if ((uint)i >= (uint)s_all.Length || !s_all[i].Has) return null;
        ref var st = ref s_all[i];
        if (st.At is not { } g)
        {
            var p = st.Spot;
            bool room = s_buildings.TryGetValue(st.Id, out var b) && b.Indoor && b.Box.Holds(p.X, -p.Z);
            if (!room) { var (ax, ay) = Banks.Aside(p.X, -p.Z); p = new Vector3((float)ax, p.Y, (float)-ay); }
            return (new Vector3(p.X, OnLand.At(p.X, -p.Z) + (room ? indoorY : 0), p.Z), float.NaN);
        }
        if (st.Way is { } w && st.Deep > 0)
        {
            float first = w[0].DistanceTo(w[1]);
            var at = st.Deep < first ? w[0].Lerp(w[1], st.Deep / first) : w[1].Lerp(w[2], (st.Deep - first) / Mathf.Max(0.01f, st.Long - first));
            float ground = OnLand.At(at.X, at.Y), up = Mathf.Clamp(st.Deep / first, 0, 1);
            var look = w[2] - w[1];
            return (new Vector3(at.X, Mathf.Lerp(ground, g.World.Origin.Y + (g.Model?.FloorY ?? 0), up), -at.Y), float.IsNaN(st.Yaw) ? Mathf.Atan2(look.X, -look.Y) : st.Yaw);
        }
        var (x, y, nx, ny) = g.Ring.At(st.On);
        if (g.Further is { } f)
        {
            double at = st.On / g.Ring.Step, whole = Math.Floor(at);
            double m = Mathf.Lerp((double)f[g.Ring.Sample(whole * g.Ring.Step)], f[g.Ring.Sample((whole + 1) * g.Ring.Step)], at - whole);
            x += nx * m; y += ny * m;
        }
        (x, y) = Banks.Aside(x, y);
        return (new Vector3((float)x, OnLand.At(x, y), (float)-y), float.IsNaN(st.Yaw) ? Mathf.Atan2((float)-nx, (float)ny) : st.Yaw);
    }

    // ---- the floor of a room, less what stands on it

    sealed class FloorPlan { public Vector2[] Free = Array.Empty<Vector2>(); }

    /// <summary>How far a kind's model reaches past its footprint between the ankle and the head, to its own +x, -x, +z and -z (m): the foot of a bank of soil,
    /// a step. Off its own meshes, once per kind.</summary>
    static float[] SpillOf(Ground g)
    {
        if (g.Model is not { } model) return s_noSpill;
        if (s_spills.TryGetValue(g.Of.Kind, out var spill)) return spill;
        const float Ankle = 0.15f, Head = 1.8f;
        var def = s_data.Buildings[g.Of.Kind];
        float hx = (float)def.FootprintW / 2, hz = (float)def.FootprintD / 2;
        spill = new float[4];
        foreach (var part in model.Parts)
        {
            if (part.Moves != null) continue;
            for (int k = 0; k < part.Mesh.GetSurfaceCount(); k++)
                foreach (var v in part.Mesh.SurfaceGetArrays(k)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
                {
                    var at = part.At * v;
                    if (at.Y is < Ankle or > Head) continue;
                    spill[0] = Math.Max(spill[0], at.X - hx); spill[1] = Math.Max(spill[1], -at.X - hx);
                    spill[2] = Math.Max(spill[2], at.Z - hz); spill[3] = Math.Max(spill[3], -at.Z - hz);
                }
        }
        return s_spills[g.Of.Kind] = spill;
    }
    static readonly Dictionary<string, float[]> s_spills = new(StringComparer.Ordinal);
    static readonly float[] s_noSpill = new float[4];

    /// <summary>Where one can stand in a room (model frame, x and z): read off its own meshes, whatever they show between the knee and the chest is in the way,
    /// and so is a chair. Once per kind.</summary>
    static FloorPlan? PlanOf(Ground g)
    {
        if (g.Model is not { } model || !g.Of.Indoor && !g.Room) return null;
        string kind = g.Of.Kind;
        if (s_floors.TryGetValue(kind, out var plan)) return plan;
        const float Cell = 0.2f, Knee = 0.25f, Chest = 1.4f, Wide = 0.32f, Seat = 0.55f;
        var def = s_data.Buildings[kind];
        float hx = (float)def.FootprintW / 2, hz = (float)def.FootprintD / 2;
        int nx = Mathf.CeilToInt(2 * hx / Cell), nz = Mathf.CeilToInt(2 * hz / Cell);
        var full = new bool[nx * nz];
        foreach (var part in model.Parts)
        {
            if (part.InRoof || part.Moves != null || part.Layer is PartLayer.Roof or PartLayer.RoofTrim || part.Room != null && model.Parts.Any(p => p.OpenSite)) continue;   // the furniture on its own says it better than the room with its hull
            for (int k = 0; k < part.Mesh.GetSurfaceCount(); k++)
            {
                var arrays = part.Mesh.SurfaceGetArrays(k);
                var v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var idx = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                for (int t = 0, n = idx.Length > 0 ? idx.Length : v.Length; t + 2 < n; t += 3)
                {
                    Vector3 At(int j) => part.At * v[idx.Length > 0 ? idx[t + j] : t + j];
                    Vector3 a = At(0), b = At(1) - a, c = At(2) - a;
                    float lo = model.FloorY + Knee, hi = model.FloorY + Chest;
                    if (a.Y + Math.Max(0, Math.Max(b.Y, c.Y)) < lo || a.Y + Math.Min(0, Math.Min(b.Y, c.Y)) > hi) continue;
                    int m = Mathf.CeilToInt(Math.Max(b.Length(), Math.Max(c.Length(), (c - b).Length())) / (Cell * 0.7f)) + 1;
                    for (int p = 0; p <= m; p++)
                        for (int q = 0; q <= m - p; q++)
                        {
                            var at = a + b * p / m + c * q / m;
                            if (at.Y < lo || at.Y > hi) continue;
                            int x = (int)((at.X + hx) / Cell), z = (int)((at.Z + hz) / Cell);
                            if (x >= 0 && z >= 0 && x < nx && z < nz) full[x + z * nx] = true;
                        }
                }
            }
        }
        var free = new List<Vector2>();
        int r = Mathf.CeilToInt(Wide / Cell);
        for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                var at = new Vector2((x + 0.5f) * Cell - hx, (z + 0.5f) * Cell - hz);
                if (Math.Abs(at.X) > hx - RoomWallM || Math.Abs(at.Y) > hz - RoomWallM) continue;
                bool ok = true;
                for (int dz = -r; dz <= r && ok; dz++)
                    for (int dx = -r; dx <= r && ok; dx++)
                        ok = (dx * dx + dz * dz) * Cell * Cell > Wide * Wide || x + dx < 0 || z + dz < 0 || x + dx >= nx || z + dz >= nz || !full[x + dx + (z + dz) * nx];
                foreach (var p in model.Places) if (ok && p.Spot != IndoorSpot.Bunk) ok = new Vector2(p.At.X, p.At.Z).DistanceTo(at) > Seat;
                if (ok) free.Add(at);
            }
        return s_floors[kind] = new FloorPlan { Free = free.ToArray() };
    }
}
