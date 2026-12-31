using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.Runner;

/// <summary>
/// Where a headless player puts a site: a free dock port first for a kind that docks (a room on the base), else the first spot on rings
/// around the base (or its own kind) that passes the same clearance and ground rules the build menu's ghost uses (ColonyHost.CheckPlace). Rings in 2.5 m steps; on each
/// ring the spots run from the south round, so a solar tile lands beside the solar row. A tool of the runner, not a rule of the game.
/// </summary>
public static class Spots
{
    public static (double X, double Y, double Rot)? Find(GameData data, ColonySnapshot s, string kind, WorldMap? world = null)
    {
        const double littleS = 2 * 3600;   // levelling that is no bother
        if (!data.Buildings.TryGetValue(kind, out var def)) return null;
        if (def.Upgrades != null) return ColonyHost.SnapToUpgrade(data, s, kind, 0, 0, 1e9);
        // what stands on ice goes on the ice somebody has found, as near its middle as it fits
        if (def.SitsOn != null)
        {
            foreach (var g in s.Ground.Where(g => g.Kind == def.SitsOn))
                foreach (var (x, y) in Enumerable.Range(0, (int)(g.W / 2.5) + 1).SelectMany(i => Enumerable.Range(0, (int)(g.D / 2.5) + 1).Select(k => (X: Math.Round((g.X - g.W / 2 + i * 2.5) * 2) / 2, Y: Math.Round((g.Y - g.D / 2 + k * 2.5) * 2) / 2)))
                    .OrderBy(p => (p.X - g.X) * (p.X - g.X) + (p.Y - g.Y) * (p.Y - g.Y)))
                    if (ColonyHost.CheckPlace(data, s, kind, x, y, 0, world).Ok) return (x, y, 0);
            return null;
        }
        (double X, double Y, double Rot)? tight = null; int fewest = int.MaxValue;
        if (def.Docks.Count > 0)
            foreach (double rot in ColonyHost.HatchTurns(data, s, kind))
                foreach (var (x, y, _, _) in ColonyHost.FreeDocks(data, s, kind, rot))
                    if (ColonyHost.CheckPlace(data, s, kind, x, y, rot, world).Ok)
                    {
                        // every room keeps a wall to the outside, if there is a hatch that leaves it so
                        int shut = ColonyHost.BoxedIn(data, s, kind, x, y, rot).Count;
                        if (shut == 0) return (x, y, rot);
                        if (shut < fewest) (fewest, tight) = (shut, (x, y, rot));
                    }
        if (tight != null) return tight;
        // a panel carries on the rows that stand: the free spot nearest the first of them, so a field grows as a block, and away from the rooms,
        // which need the ground between
        var home = s.Buildings.FirstOrDefault(b => b.Indoor);
        double Off(double x, double y) => home == null ? 0 : Math.Sqrt((x - home.X) * (x - home.X) + (y - home.Y) * (y - home.Y));
        if (def.Clearance.Row != null && s.Buildings.FirstOrDefault(b => data.Buildings[b.Kind].Clearance.Row?.Group == def.Clearance.Row.Group) is { } first)
            foreach (var (x, y) in Placement.RowSpots(data, kind, first.RotDeg, s.Buildings.Select(b => new Footprint(b.Id, b.Kind, b.X, b.Y, b.RotDeg)))
                .OrderBy(p => (p.X - first.X) * (p.X - first.X) + (p.Y - first.Y) * (p.Y - first.Y)))
                if (Off(x, y) >= Off(first.X, first.Y) - 2 && ColonyHost.CheckPlace(data, s, kind, x, y, first.RotDeg, world) is { Ok: true, Level.WorkS: <= littleS }) return (x, y, first.RotDeg);
        // beside its own kind if one stands (a solar tile joins the row); else rings that keep well off the base, so the ring of dock
        // ports round the rooms stays free for the rooms to come
        // a kind that stands by another (a radiator panel by its plant): round that one
        var by = def.NearKind != null ? s.Buildings.FirstOrDefault(b => b.Kind == def.NearKind) : null;
        var same = by ?? s.Buildings.FirstOrDefault(b => b.Kind == kind);
        double cx = same?.X ?? home?.X ?? 0, cy = same?.Y ?? home?.Y ?? 0;
        // the ports a home could still dock at: a plant beside one would leave the next crew without a room
        var ports = def.Docks.Count > 0 ? new List<(double X, double Y, double R)>() : data.Hints.HomeKinds.Where(k => data.Buildings.TryGetValue(k, out var hd) && hd.Docks.Count > 0)
            .SelectMany(k => ColonyHost.HatchTurns(data, s, k).SelectMany(t => ColonyHost.FreeDocks(data, s, k, t).Select(p => (p.X, p.Y, t))).Where(p => ColonyHost.CheckPlace(data, s, k, p.X, p.Y, p.t, world).Ok)
                .Select(p => (p.X, p.Y, Math.Max(data.Buildings[k].FootprintW, data.Buildings[k].FootprintD) / 2 + Math.Max(def.FootprintW, def.FootprintD) / 2 + Math.Max(def.Clearance.Rooms, def.Clearance.Homes)))).Distinct().ToList();
        bool OnPort(double x, double y) => ports.Any(p => (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) < p.Item3 * p.Item3);
        // level ground first; if none is near, the spot with the least levelling seen
        (double X, double Y, double Rot)? least = null;
        double leastS = double.MaxValue;
        // a plant that keeps its distance from homes stands that much further out, so the next room still finds a port
        double from = 12.5 + Math.Max(2.5, Math.Max(Math.Min(20, def.Clearance.Homes), def.Clearance.Rooms));
        for (double r = same != null ? 2.5 : from; r <= from + 105; r += 2.5)
        {
            int n = Math.Max(8, (int)(2 * Math.PI * r / 2.5));
            for (int k = 0; k < n; k++)
            {
                double a = -Math.PI / 2 + 2 * Math.PI * k / n;
                double x = Math.Round((cx + r * Math.Cos(a)) * 2) / 2, y = Math.Round((cy + r * Math.Sin(a)) * 2) / 2;
                double rot = 0;
                if (OnPort(x, y)) continue;
                // turned as the ghost turns by itself: in line with a neighbour, else to face the base
                if (world != null && def.Digs == null && def.Docks.Count == 0 && ColonyHost.LineUp(data, s, kind, x, y, 0, world.Turns) is { } own) (x, y, rot) = own;
                var c = ColonyHost.CheckPlace(data, s, kind, x, y, rot, world);
                // a vehicle pad whose open end faces a building: turned about, as the ghost's words tell the player
                if (c.Problem is PlaceProblem.Yard) c = ColonyHost.CheckPlace(data, s, kind, x, y, rot = Placement.Turn360(rot + 180), world);
                if (!c.Ok) continue;
                if (c.Level.WorkS <= littleS) return (x, y, rot);
                if (c.Level.WorkS < leastS) (leastS, least) = (c.Level.WorkS, (x, y, rot));
            }
        }
        return least;
    }
}
