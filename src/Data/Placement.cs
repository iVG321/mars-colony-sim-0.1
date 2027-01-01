namespace MarsColony.Data;

/// <summary>A building on the ground, for the placement rule: where it stands and what it is.</summary>
public readonly record struct Footprint(string Id, string Kind, double X, double Y, double Rot)
{
    /// <summary>The level it stands at (m): its pad's.</summary>
    public double Z { get; init; }
    /// <summary>The field building whose own grid it is wired to (its id), or null on the base's nets.</summary>
    public string? Field { get; init; }
}

public enum PlaceProblem { None, Overlap, Clearance, MustDock, OffGround, Unknown, Terrain, TooFar, NotOver, Yard, InYard, NoGround, LockDoor, NoDoor }

/// <summary>What the placement rule says: fine, or the first blocker and the gap it needs (m) against the gap there is.
/// TooFar: no building of BlockerKind within NeedM of it (a radiator panel away from its plant).
/// NotOver: an upgrade away from the building it improves (BlockerKind, on its spot; BlockerId when one is being upgraded there already).
/// Yard: a vehicle pad's mouth opens onto BlockerId, nearer than the room it needs to drive out (NeedM). InYard: it would stand there itself.
/// NoDoor: its wall would stand flat against BlockerId's with no door between them, or leave a crack nobody fits through (NeedM against GapM).
/// OffGround: BlockerKind names the ground kind (data/ground.json) it must stand on; NoGround: and none of it is on the map yet. Terrain: the map says no (the World layer's words in
/// BlockerKind: "on a crater rim", "too steep"); the sim and the host add that check after this one, Data cannot see the map.</summary>
public readonly record struct PlaceCheck(PlaceProblem Problem, string? BlockerId, string? BlockerKind, double NeedM, double GapM)
{
    public bool Ok => Problem == PlaceProblem.None;
    /// <summary>What the ground costs here (the World layer's answer, with the terrain check): its level and the crew's work to make it flat.</summary>
    public LevelWork Level { get; init; }
    /// <summary>The field building whose own grid it would join here (its id), or null (with the terrain check).</summary>
    public string? Field { get; init; }
    public static readonly PlaceCheck Fine = new(PlaceProblem.None, null, null, 0, 0);
}

/// <summary>Ground kept free round a building: its box, and how far off it along the box's own sides (m). Round: that far off its edge every way
/// (Dx alone); else a wider box, Dx and Dy.</summary>
public readonly record struct KeptShape(TurnedBox Box, double Dx, double Dy, bool Round)
{
    public bool Holds(double px, double py)
    {
        var (lx, ly) = Box.Local(px, py);
        double gx = Math.Max(0, Math.Abs(lx) - Box.Hx), gy = Math.Max(0, Math.Abs(ly) - Box.Hy);
        return Round ? gx * gx + gy * gy < Dx * Dx : gx < Dx && gy < Dy;
    }
}

/// <summary>Ground levelled for a building: its footprint (sim metres) and the height it stands at (m).</summary>
public readonly record struct LevelPad(double X0, double Y0, double X1, double Y1, double Z)
{
    /// <summary>The shape itself when the building stands at an angle; X0 to Y1 is then the upright box round it. Null: it is that box.</summary>
    public TurnedBox? Shape { get; init; }
    public static LevelPad Under(in TurnedBox b, double z) => new(b.X - b.Ex, b.Y - b.Ey, b.X + b.Ex, b.Y + b.Ey, z) { Shape = b.Square ? null : b };
    /// <summary>How much of the levelling is done, for a view that shows it happen (the sim counts a pad whole from the order).</summary>
    public double Share { get; init; } = 1;
}

/// <summary>The ground a building needs levelled: the height it will stand at (m), the soil to move (m3), the rocks to clear and the crew's
/// time for both (s). All 0 on the flat.</summary>
public readonly record struct LevelWork(double Z, double SoilM3, int Rocks, double WorkS);

/// <summary>
/// The clearance rule, read from the HEADER only (no per-kind code). Every kind has a clearance ring (Clearance: against anything,
/// against pressurised rooms, against homes, against its own kind); the gap two footprints need is the larger of their two rings. Two
/// exceptions: pressurised rooms keep no gap between them, only the ground before an airlock's outer door stays clear (DoorGround), and
/// buildings whose docks meet may touch there; panels of one row group turned the same way keep the row's own gaps (Clearance.Row). A pressurised kind must dock to
/// a pressurised building (its air joins theirs), unless it is the first room. Footprints never overlap.
/// Turns are clockwise in degrees, any angle; gaps are measured on the turned shape (TurnedBox), not on an upright box round it. x east,
/// y north, metres.
/// </summary>
public static class Placement
{
    const double Eps = 1e-6, DockTouch = 0.3, FaceToFace = -0.9999;   // hatches meet square on, within half a degree or so

    public static bool Turned(double rot) => ((int)Math.Round(rot / 90.0) & 1) == 1;

    /// <summary>A turn as it is kept: 0 up to 360, and square on when it is as good as square.</summary>
    public static double Turn360(double rot)
    {
        double q = Math.Round(rot / 90.0) * 90;
        if (Math.Abs(rot - q) < 0.01) rot = q;
        rot = (rot % 360 + 360) % 360;
        return rot >= 360 ? 0 : rot;
    }

    /// <summary>Half extents after the turn, along the map's axes: of the upright box round it.</summary>
    public static (double Hx, double Hy) Half(BuildingDef d, double rot) { var b = TurnedBox.Of(d, 0, 0, rot); return (b.Ex, b.Ey); }

    /// <summary>A point in the kind's own frame (before the turn), turned clockwise by rot, about the centre.</summary>
    public static (double X, double Y) Turn(double px, double py, double rot)
    {
        double r = rot * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
        if (Math.Abs(rot - Math.Round(rot / 90.0) * 90) < 1e-7) { c = Math.Round(c); s = Math.Round(s); }
        return (px * c + py * s, -px * s + py * c);
    }

    /// <summary>The dock points of a kind standing at (x, y), turned, with the outward direction of each.</summary>
    public static IEnumerable<(double X, double Y, double Nx, double Ny)> Docks(BuildingDef d, double x, double y, double rot)
    {
        foreach (var f in d.Docks)
        {
            var (ox, oy) = Turn(f.X, f.Y, rot);
            var (tx, ty) = Turn(f.Nx, f.Ny, rot);
            yield return (x + ox, y + oy, tx, ty);
        }
    }

    static bool Docked(BuildingDef a, double ax, double ay, double arot, BuildingDef b, double bx, double by, double brot) => Hatch(a, ax, ay, arot, b, bx, by, brot) != null;

    /// <summary>Where a hatch of one meets a hatch of the other, or null.</summary>
    public static (double X, double Y)? Hatch(BuildingDef a, double ax, double ay, double arot, BuildingDef b, double bx, double by, double brot)
    {
        foreach (var h in Hatches(a, ax, ay, arot, b, bx, by, brot)) return h;
        return null;
    }

    /// <summary>Every spot where a hatch of one meets a hatch of the other: there is a door at each.</summary>
    public static IEnumerable<(double X, double Y)> Hatches(BuildingDef a, double ax, double ay, double arot, BuildingDef b, double bx, double by, double brot)
    {
        if (a.Docks.Count == 0 || b.Docks.Count == 0) yield break;
        // rooms apart have none: that is most pairs of a big base, and a long room has a dozen hatches to try
        double reach = a.FootprintW + a.FootprintD + b.FootprintW + b.FootprintD;
        if (Math.Abs(ax - bx) > reach || Math.Abs(ay - by) > reach) yield break;
        foreach (var p in Docks(a, ax, ay, arot))
            foreach (var q in Docks(b, bx, by, brot))
                if (Math.Abs(p.X - q.X) < DockTouch && Math.Abs(p.Y - q.Y) < DockTouch && p.Nx * q.Nx + p.Ny * q.Ny < FaceToFace) yield return ((p.X + q.X) / 2, (p.Y + q.Y) / 2);
    }

    /// <summary>How near two rooms' walls may come without a door between them (m): room to walk through.</summary>
    const double RoomsApartM = 1.2;

    /// <summary>Two rooms that share no door: do their walls stand flat against each other, or so near that nobody fits between? Corner to corner is fine.</summary>
    static bool Wedged(in TurnedBox a, in TurnedBox b, double gap)
    {
        if (gap >= RoomsApartM - Eps) return false;
        var (lx, ly) = a.Local(b.X, b.Y);
        var (rx, ry) = a.Reach(b);
        double gx = Math.Abs(lx) - a.Hx - rx, gy = Math.Abs(ly) - a.Hy - ry;   // below 0: they lie beside each other along that side
        return gap > 0.05 || !(Math.Abs(gx) < 0.05 && Math.Abs(gy) < 0.05);
    }

    /// <summary>How far out from a wall it has to be free of other rooms to count as open to the outside (m): somebody with a load turns there.</summary>
    const double OpenM = 1.5;

    /// <summary>Has this room a piece of wall to the outside, a door spot long, with no other room before it?</summary>
    static bool OpenSide(GameData data, BuildingDef d, in Footprint at, List<(string Id, TurnedBox Box)> rooms)
    {
        var box = TurnedBox.Of(d, at.X, at.Y, at.Rot);
        for (int side = 0; side < 4; side++)
        {
            double along = side % 2 == 0 ? box.Hx : box.Hy, off = (side % 2 == 0 ? box.Hy : box.Hx) + OpenM;
            int steps = Math.Max(1, (int)Math.Round(2 * along / 3));
            for (int k = 0; k < steps; k++)
            {
                double t = -along + (k + 0.5) * 2 * along / steps, o = side < 2 ? off : -off;
                var (x, y) = side % 2 == 0 ? box.World(t, o) : box.World(o, t);
                bool free = true;
                foreach (var r in rooms) if (r.Id != at.Id && r.Box.Holds(x, y, 0.1)) { free = false; break; }
                if (free) return true;
            }
        }
        return false;
    }

    /// <summary>Has the room with this id no wall left to the outside?</summary>
    public static bool Enclosed(GameData data, string id, IReadOnlyList<Footprint> all)
    {
        if (all.FirstOrDefault(o => o.Id == id) is not { Kind: not null } me || !data.Buildings.TryGetValue(me.Kind, out var d)) return false;
        var rooms = new List<(string Id, TurnedBox Box)>();
        foreach (var o in all)
            if (Math.Abs(o.X - me.X) + Math.Abs(o.Y - me.Y) <= 120 && data.Buildings.TryGetValue(o.Kind, out var od) && od.Pressurised && od.Fit == null) rooms.Add((o.Id, TurnedBox.Of(od, o.X, o.Y, o.Rot)));
        return !OpenSide(data, d, me, rooms);
    }

    /// <summary>The rooms that would have no wall left to the outside with a room standing here: neighbours that have one now, and the new one itself (Id "").
    /// It may be built all the same; a passage is meant to lie between others and is left out.</summary>
    public static List<Footprint> BoxedIn(GameData data, string kind, double x, double y, double rot, IReadOnlyList<Footprint> others)
    {
        var shut = new List<Footprint>();
        if (data.OldRooms || !data.Buildings.TryGetValue(kind, out var d) || !d.Pressurised || d.Docks.Count == 0 || d.Upgrades != null) return shut;
        var rooms = new List<(string Id, TurnedBox Box)>();
        var beside = new List<Footprint>();
        var me = TurnedBox.Of(d, x, y, rot);
        foreach (var o in others)
        {
            if (Math.Abs(o.X - x) + Math.Abs(o.Y - y) > 120 || !data.Buildings.TryGetValue(o.Kind, out var od) || !od.Pressurised || od.Fit != null) continue;
            var it = TurnedBox.Of(od, o.X, o.Y, o.Rot);
            rooms.Add((o.Id, it));
            if (Encloses(od) && me.GapTo(it).Gap < 2 * OpenM) beside.Add(o);
        }
        var before = beside.Where(o => OpenSide(data, data.Buildings[o.Kind], o, rooms)).ToList();
        rooms.Add(("", me));
        foreach (var o in before) if (!OpenSide(data, data.Buildings[o.Kind], o, rooms)) shut.Add(o);
        var own = new Footprint("", kind, x, y, rot);
        if (Encloses(d) && !OpenSide(data, d, own, rooms)) shut.Add(own);
        return shut;

        static bool Encloses(BuildingDef r) => r.Docks.Count > 0 && r.Bend == null && r.BendOf == null;
    }

    /// <summary>The buildings a kind standing at (x, y, rot) docks to: their hatches meet, so their floors must be on one level.</summary>
    public static IEnumerable<Footprint> DockedTo(GameData data, string kind, double x, double y, double rot, IEnumerable<Footprint> others)
    {
        if (!data.Buildings.TryGetValue(kind, out var d) || d.Docks.Count == 0) yield break;
        double reach = Math.Max(d.FootprintW, d.FootprintD);
        foreach (var o in others)
            if (data.Buildings.TryGetValue(o.Kind, out var od) && od.Docks.Count > 0 && Math.Abs(o.X - x) + Math.Abs(o.Y - y) <= 2 * (reach + Math.Max(od.FootprintW, od.FootprintD))
                && Docked(d, x, y, rot, od, o.X, o.Y, o.Rot)) yield return o;
    }

    /// <summary>Does the footprint lie wholly inside one patch of its sits_on ground kind? (True for a kind that may stand anywhere.)</summary>
    public static bool OnGround(BuildingDef d, double x, double y, double rot, IReadOnlyList<GroundPatch>? ground)
        => d.SitsOn == null || GroundUnder(d, x, y, rot, ground) >= 0;

    /// <summary>The patch (index into ground) of its sits_on kind that a building at (x, y, rot) stands wholly inside, -1 if none.</summary>
    public static int GroundUnder(BuildingDef d, double x, double y, double rot, IReadOnlyList<GroundPatch>? ground)
    {
        if (d.SitsOn == null) return -1;
        return Under(d, d.SitsOn, x, y, rot, ground);
    }

    /// <summary>What goes up when this kind is set down here: a digger on ice somebody has proved takes the drill instead of the bucket (header kit_of).</summary>
    public static string ToolFor(GameData data, string kind, double x, double y, double rot, IReadOnlyList<GroundPatch>? ground)
    {
        if (ground != null && ground.Count > 0)
            foreach (var d in data.Buildings.Values)
                if (d.KitOf == kind && d.SitsOn != null && GroundUnder(d, x, y, rot, ground) >= 0) return d.Id;
        return kind;
    }

    /// <summary>The patch of this ground kind a building at (x, y, rot) stands on, -1 if none: wholly inside a rectangle, or with its middle inside a line (GroundPatch.Edge).</summary>
    public static int Under(BuildingDef d, string kind, double x, double y, double rot, IReadOnlyList<GroundPatch>? ground)
    {
        if (ground == null) return -1;
        var (hx, hy) = Half(d, rot);
        for (int i = 0; i < ground.Count; i++)
        {
            var g = ground[i];
            if (g.Edge != null) { if (g.Kind == kind && g.Inside(x, y)) return i; continue; }
            if (g.Kind == kind && x - hx >= g.X - g.W / 2 - Eps && x + hx <= g.X + g.W / 2 + Eps && y - hy >= g.Y - g.D / 2 - Eps && y + hy <= g.Y + g.D / 2 + Eps)
                return i;
        }
        return -1;
    }

    /// <summary>May a building of this kind stand at (x, y, rot) among the others, on this ground? The first blocker by the largest shortfall.
    /// A kind with sits_on off its ground is refused first after an overlap: no ring matters until it stands on the right ground.</summary>
    public static PlaceCheck Check(GameData data, string kind, double x, double y, double rot, IEnumerable<Footprint> others,
        IReadOnlyList<GroundPatch>? ground = null)
    {
        if (!data.Buildings.TryGetValue(kind, out var d)) return new PlaceCheck(PlaceProblem.Unknown, null, null, 0, 0);
        if (d.Upgrades != null)
        {
            // an upgrade stands exactly where the building it improves does: that one passed every rule already
            string? busy = null, under = null;
            foreach (var o in others)
            {
                if (Math.Abs(o.X - x) > 0.01 || Math.Abs(o.Y - y) > 0.01) continue;
                if (o.Kind == d.Upgrades && SameTurn(o.Rot, rot)) under = o.Id; else busy = o.Id;
            }
            return under != null && busy == null ? PlaceCheck.Fine : new PlaceCheck(PlaceProblem.NotOver, under != null ? busy : null, d.Upgrades, 0, 0);
        }
        var me = TurnedBox.Of(d, x, y, rot);
        bool onGround = OnGround(d, x, y, rot, ground);
        bool anyRoom = false, dockedToRoom = false, near = d.NearKind == null;
        PlaceCheck worst = PlaceCheck.Fine, yard = PlaceCheck.Fine;
        double worstShort = 0;
        foreach (var o in others)
        {
            if (!data.Buildings.TryGetValue(o.Kind, out var od)) continue;
            if (od.Pressurised) anyRoom = true;
            var it = TurnedBox.Of(od, o.X, o.Y, o.Rot);
            if (!near && o.Kind == d.NearKind && me.GapTo(it).Gap <= d.NearM + Eps) near = true;
            // a quick reject: far beyond the largest ring either could have
            double reach = me.Ex + it.Ex + me.Ey + it.Ey + Math.Max(Math.Max(Ring(d), Ring(od)), Math.Max(YardM(d), YardM(od)));
            if (Math.Abs(x - o.X) > reach || Math.Abs(y - o.Y) > reach) continue;
            var (gap, overlap) = me.GapTo(it);
            if (overlap) return new PlaceCheck(PlaceProblem.Overlap, o.Id, o.Kind, 0, 0);
            if (Docked(d, x, y, rot, od, o.X, o.Y, o.Rot))
            {
                if (d.Pressurised && od.Pressurised) dockedToRoom = true;
                continue;
            }
            // vehicles back out of a pad's mouth and turn there: neither may close the other's yard
            if (yard.Ok && InYard(d, x, y, rot, it)) yard = new PlaceCheck(PlaceProblem.Yard, o.Id, o.Kind, YardM(d), 0);
            if (yard.Ok && InYard(od, o.X, o.Y, o.Rot, me)) yard = new PlaceCheck(PlaceProblem.InYard, o.Id, o.Kind, YardM(od), 0);
            // the crew go out and come in by it: no room before an airlock's outer door
            if (yard.Ok && d.Pressurised && od.Pressurised && ((DoorGround(d, x, y, rot)?.GapTo(it).Overlap ?? false) || (DoorGround(od, o.X, o.Y, o.Rot)?.GapTo(me).Overlap ?? false)))
                yard = new PlaceCheck(PlaceProblem.LockDoor, o.Id, o.Kind, (LockDoor(d) ? d : od).Clearance.All, 0);
            if (yard.Ok && !data.OldRooms && d.Pressurised && od.Pressurised && Wedged(me, it, gap)) yard = new PlaceCheck(PlaceProblem.NoDoor, o.Id, o.Kind, RoomsApartM, gap);
            bool same = o.Kind == kind;
            double need = Clearance.Between(d, od, same);
            if (Row(d, rot, od, o.Rot) is { } row) (need, gap) = InRow(row, rot, x - o.X, y - o.Y, d, od, o.Rot);
            if (gap < need - Eps && need - gap > worstShort)
            {
                worstShort = need - gap;
                worst = new PlaceCheck(PlaceProblem.Clearance, o.Id, o.Kind, need, gap);
            }
        }
        if (!onGround && ground?.Any(g => g.Kind == d.SitsOn) != true) return new PlaceCheck(PlaceProblem.NoGround, null, d.SitsOn, 0, 0);
        if (!onGround) return new PlaceCheck(PlaceProblem.OffGround, null, d.SitsOn, 0, 0);
        // a room that is not docked is wrong first of all: say so before any ring (a ring away from a port is no help to the player)
        if (d.Pressurised && anyRoom && !dockedToRoom) return new PlaceCheck(PlaceProblem.MustDock, null, null, 0, 0);
        if (!near) return new PlaceCheck(PlaceProblem.TooFar, null, d.NearKind, d.NearM, 0);
        return worst.Ok ? yard : worst;
    }

    /// <summary>The clear ground a vehicle pad needs in front of its mouth (its special's yard_m), 0 for anything else.</summary>
    static double YardM(BuildingDef d) => d.Special is { Kind: "vehicle_dock" } sp ? sp.Num.GetValueOrDefault("yard_m") : 0;

    /// <summary>Does the footprint at (ox, oy) reach into the yard of a pad of kind d standing at (x, y, rot)? Its mouth is the south edge
    /// before the turn; the yard is as wide as the pad.</summary>
    static bool InYard(BuildingDef d, double x, double y, double rot, in TurnedBox o)
    {
        return YardOf(d, x, y, rot) is { } yard && yard.GapTo(o).Overlap;
    }

    /// <summary>The ground a pad of kind d standing at (x, y, rot) needs clear before its mouth; null for anything else.</summary>
    public static TurnedBox? YardOf(BuildingDef d, double x, double y, double rot)
    {
        double yard = YardM(d);
        if (yard <= 0) return null;
        var (cx, cy) = Turn(0, -(d.FootprintD + yard) / 2, rot);
        return TurnedBox.Of(x + cx, y + cy, d.FootprintW / 2, yard / 2, rot);
    }

    static bool LockDoor(BuildingDef d) => d.Special?.Kind == "airlock" && d.Docks.Count > 0;

    /// <summary>The ground before an airlock's outer door, across from the hatch it docks by, as deep as its ring; null for anything else.</summary>
    static TurnedBox? DoorGround(BuildingDef d, double x, double y, double rot)
    {
        if (!LockDoor(d)) return null;
        var p = d.Docks[0];
        double deep = d.Clearance.All / 2;
        bool alongX = Math.Abs(p.Nx) > Math.Abs(p.Ny);
        var (cx, cy) = Turn(-p.Nx * (d.FootprintW / 2 + deep), -p.Ny * (d.FootprintD / 2 + deep), rot);
        return TurnedBox.Of(x + cx, y + cy, alongX ? deep : d.FootprintW / 2, alongX ? d.FootprintD / 2 : deep, rot);
    }

    static bool SameTurn(double a, double b) => Math.Abs(Math.IEEERemainder(a - b, 360)) < 0.01;
    /// <summary>Do two turns differ by whole quarter turns: are their walls parallel?</summary>
    public static bool Parallel(double a, double b) => Math.Abs(Math.IEEERemainder(a - b, 90)) < 0.01;

    /// <summary>The building of the kind an upgrade improves nearest to (x, y), with nothing on its spot yet, within reach (m); null for none.</summary>
    public static Footprint? UpgradeSpot(GameData data, string kind, double x, double y, IReadOnlyList<Footprint> others, double reach)
    {
        if (!data.Buildings.TryGetValue(kind, out var d) || d.Upgrades == null) return null;
        Footprint? best = null; double bestD = reach;
        foreach (var o in others)
        {
            if (o.Kind != d.Upgrades) continue;
            double dist = Math.Sqrt((o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y));
            if (dist < bestD && Check(data, kind, o.X, o.Y, o.Rot, others).Ok) { bestD = dist; best = o; }
        }
        return best;
    }

    static double Ring(BuildingDef d) => d.Clearance.Largest;

    /// <summary>The gaps two panels keep as neighbours in rows: the wider of the two kinds', or null when they are no such pair.</summary>
    static RowGap? Row(BuildingDef a, double arot, BuildingDef b, double brot)
        => a.Clearance.Row is { } p && b.Clearance.Row is { } q && p.Group == q.Group
            && Parallel(arot, brot) && (Turned(arot - brot) == false || Math.Max(p.SideM, q.SideM) == Math.Max(p.EndM, q.EndM))
            ? new RowGap(p.Group, Math.Max(p.SideM, q.SideM), Math.Max(p.EndM, q.EndM)) : null;

    /// <summary>The gap a pair in rows needs and has, the way it is nearer to fitting: along the row, or across the path between rows, both
    /// measured in the row's own frame. (dx, dy): from one centre to the other.</summary>
    static (double Need, double Gap) InRow(RowGap row, double rot, double dx, double dy, BuildingDef d, BuildingDef od, double orot)
    {
        var (lx, ly) = Turn(dx, dy, -rot);
        bool across = Turned(orot - rot);
        double side = Math.Abs(lx) - (d.FootprintW + (across ? od.FootprintD : od.FootprintW)) / 2, end = Math.Abs(ly) - (d.FootprintD + (across ? od.FootprintW : od.FootprintD)) / 2;
        return row.SideM - side <= row.EndM - end ? (row.SideM, Math.Max(0, side)) : (row.EndM, Math.Max(0, end));
    }

    /// <summary>The ground a building of kind d, turned rot, must leave free beside o. What the view tints while placing: the ghost fits where its
    /// footprint covers none of it. (rot matters to a kind that stands in rows, and to no other.)</summary>
    public static KeptShape? KeptClear(GameData data, BuildingDef d, double rot, in Footprint o)
    {
        if (!data.Buildings.TryGetValue(o.Kind, out var od)) return null;
        var it = TurnedBox.Of(od, o.X, o.Y, o.Rot);
        if (Row(d, rot, od, o.Rot) is not { } row) return new KeptShape(it, Clearance.Between(d, od, o.Kind == d.Id) - Eps, 0, Round: true);
        return Turned(o.Rot) ? new KeptShape(it, row.EndM - Eps, row.SideM - Eps, Round: false) : new KeptShape(it, row.SideM - Eps, row.EndM - Eps, Round: false);
    }

    /// <summary>Does this one building stand in the way of the kind at (x, y), turned rot? What the view lights up while placing.</summary>
    public static bool InTheWay(GameData data, string kind, double x, double y, double rot, Footprint o)
    {
        if (!data.Buildings.TryGetValue(kind, out var d) || !data.Buildings.TryGetValue(o.Kind, out var od)) return false;
        double reach = Math.Max(Ring(d), Ring(od)) + Math.Max(d.FootprintW, d.FootprintD) + Math.Max(od.FootprintW, od.FootprintD);
        if (Math.Abs(o.X - x) > reach || Math.Abs(o.Y - y) > reach) return false;
        return Check(data, kind, x, y, rot, new[] { o }).BlockerId != null;
    }

    /// <summary>Every spot that carries on a row of panels: beside one that stands, or across the path from it, in line with it.</summary>
    public static IEnumerable<(double X, double Y)> RowSpots(GameData data, string kind, double rot, IEnumerable<Footprint> others)
    {
        if (!data.Buildings.TryGetValue(kind, out var d) || d.Clearance.Row == null) yield break;
        foreach (var o in others)
        {
            if (!data.Buildings.TryGetValue(o.Kind, out var od) || Row(d, rot, od, o.Rot) is not { } row) continue;
            double side = (d.FootprintW + od.FootprintW) / 2 + row.SideM, end = (d.FootprintD + od.FootprintD) / 2 + row.EndM;
            var (sx, sy) = Turn(side, 0, rot);
            var (ex, ey) = Turn(0, end, rot);
            yield return (o.X + sx, o.Y + sy); yield return (o.X - sx, o.Y - sy);
            yield return (o.X + ex, o.Y + ey); yield return (o.X - ex, o.Y - ey);
        }
    }

    /// <summary>The nearest free spot of a row within reach (m), or null.</summary>
    public static (double X, double Y)? SnapToRow(GameData data, string kind, double x, double y, double rot, IReadOnlyList<Footprint> others, double reach)
    {
        if (!data.Buildings.TryGetValue(kind, out var d) || d.Clearance.Row == null) return null;
        (double X, double Y)? best = null;
        double bestD = reach;
        List<Footprint>? near = null;   // the buildings that can have a say on any spot within reach: a big colony has a thousand that cannot
        foreach (var (cx, cy) in RowSpots(data, kind, rot, others))
        {
            double dist = Math.Sqrt((cx - x) * (cx - x) + (cy - y) * (cy - y));
            if (dist < bestD && Check(data, kind, cx, cy, rot, near ??= Within(data, d, x, y, others, reach)).Ok) { bestD = dist; best = (cx, cy); }
        }
        return best;
    }

    /// <summary>The buildings a check of kind d can find in its way anywhere within reach (m) of (x, y).</summary>
    static List<Footprint> Within(GameData data, BuildingDef d, double x, double y, IReadOnlyList<Footprint> others, double reach)
    {
        var near = new List<Footprint>();
        double own = reach + d.FootprintW + d.FootprintD + d.NearM;
        foreach (var o in others)
            if (data.Buildings.TryGetValue(o.Kind, out var od) && own + od.FootprintW + od.FootprintD + Math.Max(Math.Max(Ring(d), Ring(od)), Math.Max(YardM(d), YardM(od))) is var far
                && Math.Abs(o.X - x) <= far && Math.Abs(o.Y - y) <= far) near.Add(o);
        return near;
    }

    /// <summary>In line with the nearest neighbour within reach (m, edge to edge): its walls' direction, the quarter turn kept nearest to rot's,
    /// and the middle or a side slid level with the neighbour's when it is within slide (m) of that already. Null: nobody near. A help while
    /// placing, never a rule: any turn may stand.</summary>
    public static (double X, double Y, double Rot)? LineUp(GameData data, string kind, double x, double y, double rot, IReadOnlyList<Footprint> others, double reach, double slide)
    {
        if (!data.Buildings.TryGetValue(kind, out var d)) return null;
        var me = TurnedBox.Of(d, x, y, rot);
        TurnedBox near = default; double best = reach, turn = 0; bool any = false;
        foreach (var o in others)
        {
            if (!data.Buildings.TryGetValue(o.Kind, out var od) || od.Fit != null) continue;
            var it = TurnedBox.Of(od, o.X, o.Y, o.Rot);
            if (Math.Abs(o.X - x) > me.Ex + it.Ex + reach || Math.Abs(o.Y - y) > me.Ey + it.Ey + reach) continue;
            double gap = me.GapTo(it).Gap;
            if (gap >= best) continue;
            (near, best, turn, any) = (it, gap, o.Rot, true);
        }
        if (!any) return null;
        double rest = Math.IEEERemainder(turn, 90), lined = Turn360(Math.Round((rot - rest) / 90.0) * 90 + rest);
        me = TurnedBox.Of(d, x, y, lined);
        var (lx, ly) = near.Local(x, y);
        var (rx, ry) = near.Reach(me);
        // along the wall it stands beside, not away from it
        if (Math.Abs(lx) - near.Hx - rx > Math.Abs(ly) - near.Hy - ry) ly = Level(ly, near.Hy - ry, slide); else lx = Level(lx, near.Hx - rx, slide);
        (x, y) = near.World(lx, ly);
        return (x, y, lined);

        static double Level(double at, double side, double slide)
        {
            double to = at, best = slide;
            foreach (double t in stackalloc[] { 0, side, -side }) if (Math.Abs(at - t) < best) { best = Math.Abs(at - t); to = t; }
            return to;
        }
    }

    /// <summary>The turn that sets a building's walls square to the line from (x, y) to a middle, in steps, the quarter turn kept nearest to rot's.</summary>
    public static double Facing(double x, double y, double middleX, double middleY, double rot, double stepDeg)
    {
        double rest = Math.IEEERemainder(Math.Atan2(middleX - x, middleY - y) * 180 / Math.PI, 90);   // clockwise from north, as turns are
        if (stepDeg > 0) rest = Math.Round(rest / stepDeg) * stepDeg;
        return Turn360(Math.Round((rot - rest) / 90.0) * 90 + rest);
    }

    /// <summary>How a kind stands with its dock p on a hatch at (x, y) that looks (nx, ny): its centre and turn.</summary>
    public static (double X, double Y, double Rot) OnHatch(in DockPoint p, double x, double y, double nx, double ny)
    {
        double rot = Turn360((Math.Atan2(-nx, -ny) - Math.Atan2(p.Nx, p.Ny)) * 180 / Math.PI);
        var (px, py) = Turn(p.X, p.Y, rot);
        return (x - px, y - py, rot);
    }

    /// <summary>The turns a kind can take on another building's hatch: whatever way that hatch looks, one of the kind's own faces it. Those nearest
    /// to square on the map come first.</summary>
    public static IEnumerable<double> HatchTurns(GameData data, string kind, IEnumerable<Footprint> others)
    {
        var turns = new HashSet<double>();
        if (!data.Buildings.TryGetValue(kind, out var d)) return turns;
        var looks = new HashSet<double>();
        foreach (var o in others) if (data.Buildings.TryGetValue(o.Kind, out var od)) foreach (var q in od.Docks) looks.Add(Math.Round(Turn360(Looks(q) + o.Rot), 6));
        foreach (double look in looks) foreach (var p in d.Docks) turns.Add(Math.Round(Turn360(look + 180 - Looks(p)), 6) % 360);
        return turns.OrderBy(t => t % 90).ThenBy(t => t);

        static double Looks(in DockPoint p) => Math.Atan2(p.Nx, p.Ny) * 180 / Math.PI;   // clockwise from north, as turns are
    }

    /// <summary>Every spot where a building of this kind, turned rot, docks to a port of another building and passes the rule: its centre and
    /// the port it joins (world metres). What the ghost marks while a room is being placed.</summary>
    public static List<(double X, double Y, double PortX, double PortY)> FreeDocks(GameData data, string kind, double rot, IReadOnlyList<Footprint> others)
    {
        var list = new List<(double, double, double, double)>();
        foreach (var at in DockChecks(data, kind, rot, others)) if (at.Check.Ok) list.Add((at.X, at.Y, at.PortX, at.PortY));
        return list;
    }

    /// <summary>The same with the spots that fail and why: what the ghost marks grey. A hatch with a room on it already is left out.</summary>
    public static List<(double X, double Y, double PortX, double PortY, PlaceCheck Check)> DockChecks(GameData data, string kind, double rot, IReadOnlyList<Footprint> others)
    {
        var taken = new Dictionary<(int, int), int>();   // hatches by the half metre: two on one spot are joined
        foreach (var o in others)
            if (data.Buildings.TryGetValue(o.Kind, out var od) && od.Fit == null)
                foreach (var q in Docks(od, o.X, o.Y, o.Rot)) { var at = Spot(q.X, q.Y); taken[at] = taken.GetValueOrDefault(at) + 1; }
        var list = new List<(double, double, double, double, PlaceCheck)>();
        if (!data.Buildings.TryGetValue(kind, out var d) || d.Docks.Count == 0) return list;
        foreach (var o in others)
        {
            if (!data.Buildings.TryGetValue(o.Kind, out var od) || od.Docks.Count == 0) continue;
            List<Footprint>? near = null;   // what can have a say on any spot round this one: a big base has hundreds that cannot
            foreach (var at in DockSpots(data, kind, rot, new[] { o }))
                if (taken.GetValueOrDefault(Spot(at.PortX, at.PortY)) <= 1)
                    list.Add((at.X, at.Y, at.PortX, at.PortY, Check(data, kind, at.X, at.Y, rot, near ??= Within(data, d, o.X, o.Y, others, od.FootprintW + od.FootprintD + d.FootprintW + d.FootprintD))));
        }
        return list;
        static (int, int) Spot(double x, double y) => ((int)Math.Round(x * 2), (int)Math.Round(y * 2));
    }

    /// <summary>Every spot where one of the kind's docks meets one of another building's face to face, whatever else is in the way.</summary>
    static IEnumerable<(double X, double Y, double PortX, double PortY)> DockSpots(GameData data, string kind, double rot, IEnumerable<Footprint> others)
    {
        if (!data.Buildings.TryGetValue(kind, out var d) || d.Docks.Count == 0) yield break;
        foreach (var o in others)
        {
            if (!data.Buildings.TryGetValue(o.Kind, out var od) || od.Docks.Count == 0) continue;
            foreach (var q in Docks(od, o.X, o.Y, o.Rot))
                foreach (var p in Docks(d, 0, 0, rot))
                    if (p.Nx * q.Nx + p.Ny * q.Ny < FaceToFace) yield return (q.X - p.X, q.Y - p.Y, q.X, q.Y);
        }
    }

    /// <summary>The nearest spot within reach (m) where one of the kind's docks meets a free dock of another building, or null. Near is by the
    /// port or by the spot's centre, whichever is closer: a player points at the port, or where the room would stand.</summary>
    public static (double X, double Y)? SnapToDock(GameData data, string kind, double x, double y, double rot, IReadOnlyList<Footprint> others, double reach)
    {
        (double X, double Y)? best = null;
        double bestD = reach;
        foreach (var (cx, cy, qx, qy) in DockSpots(data, kind, rot, others.Where(o => !(Math.Abs(o.X - x) > reach + 40 || Math.Abs(o.Y - y) > reach + 40))))
        {
            double dist = Math.Min(Math.Sqrt((cx - x) * (cx - x) + (cy - y) * (cy - y)), Math.Sqrt((qx - x) * (qx - x) + (qy - y) * (qy - y)));
            if (dist < bestD && Check(data, kind, cx, cy, rot, others).Ok) { bestD = dist; best = (cx, cy); }
        }
        return best;
    }

    /// <summary>Every building against every other (a starting layout must pass its own rule). Sweeps along x, so a big layout stays cheap.
    /// Returns the first problem as words, or null.</summary>
    public static string? CheckLayout(GameData data, IReadOnlyList<Footprint> all, IReadOnlyList<GroundPatch>? ground = null)
    {
        double maxReach = 0;
        foreach (var f in all)
            if (data.Buildings.TryGetValue(f.Kind, out var d)) maxReach = Math.Max(maxReach, Math.Max(d.FootprintW, d.FootprintD) + Math.Max(Ring(d), d.NearM));
        var order = Enumerable.Range(0, all.Count).OrderBy(i => all[i].X).ToArray();
        var near = new List<Footprint>();
        for (int k = 0; k < order.Length; k++)
        {
            var f = all[order[k]];
            near.Clear();
            for (int j = k - 1; j >= 0 && f.X - all[order[j]].X <= 2 * maxReach; j--) near.Add(all[order[j]]);
            for (int j = k + 1; j < order.Length && all[order[j]].X - f.X <= 2 * maxReach; j++) near.Add(all[order[j]]);
            if (data.Buildings.TryGetValue(f.Kind, out var fd) && fd.Upgrades != null) continue;   // it stands where the one before it did
            var c = Check(data, f.Kind, f.X, f.Y, f.Rot, near, ground);
            // a pressurised building with no pressurised neighbour in reach is a first room: fine. A pad with a tight yard may stand from the
            // start (the scale copies): the yard is asked of what the player places
            if (!c.Ok && c.Problem is not (PlaceProblem.Yard or PlaceProblem.InYard)) return $"{f.Id} ({f.Kind}): {c.Problem}" + (c.BlockerId != null ? $" with {c.BlockerId}, needs {c.NeedM:0.##} m, has {c.GapM:0.##} m" : "");
        }
        return null;
    }
}
