namespace MarsColony.Data;

/// <summary>A building on the ground, for the placement rule: where it stands and what it is.</summary>
public readonly record struct Footprint(string Id, string Kind, double X, double Y, double Rot)
{
    /// <summary>The level it stands at (m): its pad's.</summary>
    public double Z { get; init; }
    /// <summary>The field building whose own grid it is wired to (its id), or null on the base's nets.</summary>
    public string? Field { get; init; }
}

public enum PlaceProblem { None, Overlap, Clearance, MustDock, OffGround, Unknown, Terrain, TooFar, NotOver, Yard, InYard }

/// <summary>What the placement rule says: fine, or the first blocker and the gap it needs (m) against the gap there is.
/// TooFar: no building of BlockerKind within NeedM of it (a radiator panel away from its plant).
/// NotOver: an upgrade away from the building it improves (BlockerKind, on its spot; BlockerId when one is being upgraded there already).
/// Yard: a vehicle pad's mouth opens onto BlockerId, nearer than the room it needs to drive out (NeedM). InYard: it would stand there itself.
/// OffGround: BlockerKind names the ground kind (data/ground.json) it must stand on. Terrain: the map says no (the World layer's words in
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

/// <summary>Ground levelled for a building: its footprint (sim metres) and the height it stands at (m).</summary>
public readonly record struct LevelPad(double X0, double Y0, double X1, double Y1, double Z)
{
    /// <summary>How much of the levelling is done, for a view that shows it happen (the sim counts a pad whole from the order).</summary>
    public double Share { get; init; } = 1;
}

/// <summary>The ground a building needs levelled: the height it will stand at (m), the soil to move (m3), the rocks to clear and the crew's
/// time for both (s). All 0 on the flat.</summary>
public readonly record struct LevelWork(double Z, double SoilM3, int Rocks, double WorkS);

/// <summary>
/// The clearance rule, read from the HEADER only (no per-kind code). Every kind has a clearance ring (Clearance: against anything,
/// against pressurised rooms, against homes, against its own kind); the gap two footprints need is the larger of their two rings. Two
/// exceptions: buildings whose docks meet may touch there, and that pair is exempt from the rings; panels of one row group turned the same
/// way keep the row's own gaps (Clearance.Row). A pressurised kind must dock to
/// a pressurised building (its air joins theirs), unless it is the first room. Footprints never overlap.
/// Turns are clockwise in degrees, multiples of 90; x east, y north, metres.
/// </summary>
public static class Placement
{
    const double Eps = 1e-6, DockTouch = 0.3;

    public static bool Turned(double rot) => ((int)Math.Round(rot / 90.0) & 1) == 1;

    /// <summary>Half extents after the turn.</summary>
    public static (double Hx, double Hy) Half(BuildingDef d, double rot)
        => Turned(rot) ? (d.FootprintD / 2, d.FootprintW / 2) : (d.FootprintW / 2, d.FootprintD / 2);

    /// <summary>A point in the kind's own frame (before the turn), turned clockwise by rot, about the centre.</summary>
    public static (double X, double Y) Turn(double px, double py, double rot)
    {
        double r = Math.Round(rot / 90.0) * Math.PI / 2;
        double c = Math.Round(Math.Cos(r)), s = Math.Round(Math.Sin(r));
        return (px * c + py * s, -px * s + py * c);
    }

    /// <summary>The dock points of a kind standing at (x, y), turned, with the outward direction of each.</summary>
    public static IEnumerable<(double X, double Y, double Nx, double Ny)> Docks(BuildingDef d, double x, double y, double rot)
    {
        foreach (char f in d.Docks)
        {
            var (px, py, nx, ny) = f switch
            {
                'n' => (0.0, d.FootprintD / 2, 0.0, 1.0),
                'e' => (d.FootprintW / 2, 0.0, 1.0, 0.0),
                's' => (0.0, -d.FootprintD / 2, 0.0, -1.0),
                _ => (-d.FootprintW / 2, 0.0, -1.0, 0.0),
            };
            var (ox, oy) = Turn(px, py, rot);
            var (tx, ty) = Turn(nx, ny, rot);
            yield return (x + ox, y + oy, tx, ty);
        }
    }

    /// <summary>The gap between two footprints (0 when they touch); negative overlap is reported as overlap.</summary>
    static (double Gap, bool Overlap) Gap(double x, double y, double hx, double hy, double ox, double oy, double ohx, double ohy)
    {
        double dx = Math.Abs(x - ox) - (hx + ohx), dy = Math.Abs(y - oy) - (hy + ohy);
        if (dx < -Eps && dy < -Eps) return (0, true);
        double gx = Math.Max(0, dx), gy = Math.Max(0, dy);
        return (Math.Sqrt(gx * gx + gy * gy), false);
    }

    static bool Docked(BuildingDef a, double ax, double ay, double arot, BuildingDef b, double bx, double by, double brot)
    {
        if (a.Docks.Count == 0 || b.Docks.Count == 0) return false;
        foreach (var p in Docks(a, ax, ay, arot))
            foreach (var q in Docks(b, bx, by, brot))
                if (Math.Abs(p.X - q.X) < DockTouch && Math.Abs(p.Y - q.Y) < DockTouch && p.Nx * q.Nx + p.Ny * q.Ny < -0.5) return true;
        return false;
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
        if (d.SitsOn == null || ground == null) return -1;
        var (hx, hy) = Half(d, rot);
        for (int i = 0; i < ground.Count; i++)
        {
            var g = ground[i];
            if (g.Kind == d.SitsOn && x - hx >= g.X - g.W / 2 - Eps && x + hx <= g.X + g.W / 2 + Eps && y - hy >= g.Y - g.D / 2 - Eps && y + hy <= g.Y + g.D / 2 + Eps)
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
        var (hx, hy) = Half(d, rot);
        bool onGround = OnGround(d, x, y, rot, ground);
        bool anyRoom = false, dockedToRoom = false, near = d.NearKind == null;
        PlaceCheck worst = PlaceCheck.Fine, yard = PlaceCheck.Fine;
        double worstShort = 0;
        foreach (var o in others)
        {
            if (!data.Buildings.TryGetValue(o.Kind, out var od)) continue;
            if (od.Pressurised) anyRoom = true;
            var (ohx, ohy) = Half(od, o.Rot);
            if (!near && o.Kind == d.NearKind && Gap(x, y, hx, hy, o.X, o.Y, ohx, ohy).Gap <= d.NearM + Eps) near = true;
            // a quick reject: far beyond the largest ring either could have
            double reach = hx + ohx + hy + ohy + Math.Max(Math.Max(Ring(d), Ring(od)), Math.Max(YardM(d), YardM(od)));
            if (Math.Abs(x - o.X) > reach || Math.Abs(y - o.Y) > reach) continue;
            var (gap, overlap) = Gap(x, y, hx, hy, o.X, o.Y, ohx, ohy);
            if (overlap) return new PlaceCheck(PlaceProblem.Overlap, o.Id, o.Kind, 0, 0);
            if (Docked(d, x, y, rot, od, o.X, o.Y, o.Rot))
            {
                if (d.Pressurised && od.Pressurised) dockedToRoom = true;
                continue;
            }
            // vehicles back out of a pad's mouth and turn there: neither may close the other's yard
            if (yard.Ok && InYard(d, x, y, rot, o.X, o.Y, ohx, ohy)) yard = new PlaceCheck(PlaceProblem.Yard, o.Id, o.Kind, YardM(d), 0);
            if (yard.Ok && InYard(od, o.X, o.Y, o.Rot, x, y, hx, hy)) yard = new PlaceCheck(PlaceProblem.InYard, o.Id, o.Kind, YardM(od), 0);
            bool same = o.Kind == kind;
            double need = Math.Max(d.Clearance.Against(od, same), od.Clearance.Against(d, same));
            if (Row(d, rot, od, o.Rot) is { } row) (need, gap) = InRow(row, Turned(rot), x - o.X, y - o.Y, hx + ohx, hy + ohy);
            if (gap < need - Eps && need - gap > worstShort)
            {
                worstShort = need - gap;
                worst = new PlaceCheck(PlaceProblem.Clearance, o.Id, o.Kind, need, gap);
            }
        }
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
    static bool InYard(BuildingDef d, double x, double y, double rot, double ox, double oy, double ohx, double ohy)
    {
        double yard = YardM(d);
        if (yard <= 0) return false;
        var (cx, cy) = Turn(0, -(d.FootprintD + yard) / 2, rot);
        var (hx, hy) = Turned(rot) ? (yard / 2, d.FootprintW / 2) : (d.FootprintW / 2, yard / 2);
        return Gap(x + cx, y + cy, hx, hy, ox, oy, ohx, ohy).Overlap;
    }

    /// <summary>The gap between two standing footprints, edge to edge (m).</summary>
    public static double GapBetween(double x, double y, double hx, double hy, double ox, double oy, double ohx, double ohy) => Gap(x, y, hx, hy, ox, oy, ohx, ohy).Gap;

    static bool SameTurn(double a, double b) => ((int)Math.Round((a - b) / 90.0) & 3) == 0;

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
            && (Turned(arot) == Turned(brot) || Math.Max(p.SideM, q.SideM) == Math.Max(p.EndM, q.EndM))
            ? new RowGap(p.Group, Math.Max(p.SideM, q.SideM), Math.Max(p.EndM, q.EndM)) : null;

    /// <summary>The gap a pair in rows needs and has, the way it is nearer to fitting: along the row, or across the path between rows.
    /// (sx, sy): the sum of their half extents.</summary>
    static (double Need, double Gap) InRow(RowGap row, bool turned, double dx, double dy, double sx, double sy)
    {
        double gx = Math.Abs(dx) - sx, gy = Math.Abs(dy) - sy;
        var (side, end) = turned ? (gy, gx) : (gx, gy);
        return row.SideM - side <= row.EndM - end ? (row.SideM, Math.Max(0, side)) : (row.EndM, Math.Max(0, end));
    }

    /// <summary>Is the point on ground a building of kind d, turned rot, must leave free beside o? What the view tints while placing: the ghost
    /// fits where its footprint covers none of it.</summary>
    public static bool KeptClear(GameData data, BuildingDef d, double rot, Footprint o, double px, double py)
    {
        if (!data.Buildings.TryGetValue(o.Kind, out var od)) return false;
        var (hx, hy) = Half(od, o.Rot);
        double gx = Math.Max(0, Math.Abs(px - o.X) - hx), gy = Math.Max(0, Math.Abs(py - o.Y) - hy);
        if (Row(d, rot, od, o.Rot) is { } row)
        {
            var (side, end) = Turned(rot) ? (gy, gx) : (gx, gy);
            return side < row.SideM - Eps && end < row.EndM - Eps;
        }
        bool same = o.Kind == d.Id;
        double need = Math.Max(d.Clearance.Against(od, same), od.Clearance.Against(d, same));
        return gx * gx + gy * gy < (need - Eps) * (need - Eps);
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
        (double X, double Y)? best = null;
        double bestD = reach;
        foreach (var (cx, cy) in RowSpots(data, kind, rot, others))
        {
            double dist = Math.Sqrt((cx - x) * (cx - x) + (cy - y) * (cy - y));
            if (dist < bestD && Check(data, kind, cx, cy, rot, others).Ok) { bestD = dist; best = (cx, cy); }
        }
        return best;
    }

    /// <summary>Every spot where a building of this kind, turned rot, docks to a port of another building and passes the rule: its centre and
    /// the port it joins (world metres). What the ghost marks while a room is being placed.</summary>
    public static List<(double X, double Y, double PortX, double PortY)> FreeDocks(GameData data, string kind, double rot, IReadOnlyList<Footprint> others)
    {
        var list = new List<(double, double, double, double)>();
        foreach (var at in DockSpots(data, kind, rot, others))
            if (Check(data, kind, at.X, at.Y, rot, others).Ok) list.Add(at);
        return list;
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
                    if (!(p.Nx * q.Nx + p.Ny * q.Ny > -0.5)) yield return (q.X - p.X, q.Y - p.Y, q.X, q.Y);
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
