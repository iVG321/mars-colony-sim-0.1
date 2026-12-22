using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.Host;

/// <summary>One street as a drag would lay it: the passages in order, each docked to the one before, and why it stops where it does ("" at the drag's end).</summary>
public sealed record StreetPlan(IReadOnlyList<(double X, double Y, double Rot)> Pieces, string Stop)
{
    public double Metres { get; init; }
}

/// <summary>
/// The street tool (old game's Street tool, 2026-12-09): a drag with a passage in hand lays a chain of them along the dragged path. It starts at
/// the free hatch nearest the drag's start, goes on hatch to hatch, and turns out of a passage's side hatch, so no corner piece is needed. Every
/// piece passes the rules of a single one (Placement.Check, the ground); the player's orders are ordinary PlaceOrders, one a piece.
/// </summary>
public static class Street
{
    const int Most = 40;          // a guard on the planner, not a rule of the build
    const double StartReachM = 10, NearM = 4;

    public static StreetPlan Plan(GameData data, ColonySnapshot s, WorldMap? world, string kind, IReadOnlyList<(double X, double Y)> path)
    {
        var none = new List<(double, double, double)>();
        if (!data.Buildings.TryGetValue(kind, out var def) || path.Count == 0) return new StreetPlan(none, "nothing to lay");
        double len = def.FootprintW, side = def.FootprintD / 2;
        var stand = s.Buildings.Select(b => new Footprint(b.Id, b.Kind, b.X, b.Y, b.RotDeg) { Z = b.Z }).ToList();
        var pieces = new List<(double X, double Y, double Rot)>();
        string why = "";

        // a piece leaving hatch (px, py) outwards along (nx, ny)
        (double X, double Y, double Rot) Piece(double px, double py, double nx, double ny) => (px + nx * len / 2, py + ny * len / 2, Math.Abs(nx) > 0.5 ? 0 : 90);
        PlaceCheck Try((double X, double Y, double Rot) p, out Footprint f)
        {
            f = new Footprint($"street-{pieces.Count}", kind, p.X, p.Y, p.Rot);
            var c = Placement.Check(data, kind, p.X, p.Y, p.Rot, stand, null, s.Ground);
            if (c.Ok && world != null) c = Sim.Colony.TerrainCheck(data, ColonyHost.LandOf(s, world), kind, p.X, p.Y, p.Rot, stand);
            if (c.Ok) f = f with { Z = c.Level.Z };
            return c;
        }
        static double Far(double ax, double ay, (double X, double Y) b) => Math.Sqrt((ax - b.X) * (ax - b.X) + (ay - b.Y) * (ay - b.Y));

        // the hatch it leaves from: the nearest one to the drag's start whose first piece fits
        (double X, double Y, double Nx, double Ny)? from = null; double near = StartReachM;
        foreach (var o in stand)
            if (data.Buildings.TryGetValue(o.Kind, out var od) && od.Pressurised && od.Docks.Count > 0)
                foreach (var q in Placement.Docks(od, o.X, o.Y, o.Rot))
                    if (Far(q.X, q.Y, path[0]) is var d && d < near && Try(Piece(q.X, q.Y, q.Nx, q.Ny), out _).Ok) { near = d; from = q; }
        if (from is not { } at) return new StreetPlan(pieces, "start the drag at a free hatch of a room");

        int k = 0;
        (double X, double Y)? mid = null;   // the last piece's middle: its side hatches
        while (pieces.Count < Most)
        {
            while (k < path.Count - 1 && Far(at.X, at.Y, path[k]) < NearM) k++;
            var goal = path[k];
            double now = Far(at.X, at.Y, goal);
            if (k == path.Count - 1 && now < len / 2) break;
            // on, or out of a side hatch of the last piece: whichever ends nearest the path
            var ways = new List<(double End, double X, double Y, double Nx, double Ny)> { (Far(at.X + at.Nx * len, at.Y + at.Ny * len, goal), at.X, at.Y, at.Nx, at.Ny) };
            if (mid is { } m)
                foreach (int turn in new[] { 1, -1 })
                {
                    double nx = -at.Ny * turn, ny = at.Nx * turn;
                    ways.Add((Far(m.X + nx * (side + len), m.Y + ny * (side + len), goal), m.X + nx * side, m.Y + ny * side, nx, ny));
                }
            bool laid = false;
            string blocked = "";
            foreach (var w in ways.OrderBy(w => w.End))
            {
                if (w.End >= now - 0.5) break;   // no nearer
                var p = Piece(w.X, w.Y, w.Nx, w.Ny);
                var c = Try(p, out var f);
                if (!c.Ok) { if (blocked.Length == 0) blocked = Words(c, data); continue; }
                stand.Add(f); pieces.Add(p);
                mid = (p.X, p.Y);
                at = (w.X + w.Nx * len, w.Y + w.Ny * len, w.Nx, w.Ny);
                laid = true;
                break;
            }
            if (laid) continue;
            if (blocked.Length > 0) { why = "stops here: " + blocked; break; }
            if (k == path.Count - 1) break;
            k++;
        }
        return new StreetPlan(pieces, pieces.Count > 0 ? why : why.Length > 0 ? why : "drag away from the hatch") { Metres = pieces.Count * len };
    }

    static string Words(PlaceCheck c, GameData data) => c.Problem switch
    {
        PlaceProblem.Terrain => c.BlockerKind ?? "rough ground",
        _ => c.BlockerKind is { } b && data.Buildings.TryGetValue(b, out var d) ? $"{d.Name} is in the way" : "no room",
    };
}
