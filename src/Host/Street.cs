using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.Host;

/// <summary>One piece of a street: the straight passage or its bent one (Kind), and where it stands.</summary>
public readonly record struct StreetPiece(string Kind, double X, double Y, double Rot);

/// <summary>One street as a drag would lay it: the passages in order, each docked to the one before, and why it stops where it does ("" at the drag's end).</summary>
public sealed record StreetPlan(IReadOnlyList<StreetPiece> Pieces, string Stop)
{
    public double Metres { get; init; }
}

/// <summary>
/// The street tool (old game's Street tool, 2026-12-09): a drag with a passage in hand lays a chain of them along the dragged path. It starts at
/// the free hatch nearest the drag's start and goes on hatch to hatch, so that the chain keeps to the path: straight on, round a curve with the
/// bent piece (30 degrees a time), or out of a side hatch where the path turns a sharp corner. A bend counts as a little way off the path
/// (world.json street_bend_cost), and so does a corner, so a line drawn by an unsteady hand stays straight. Every piece passes the rules of a single one
/// (Placement.Check, the ground); the player's orders are ordinary PlaceOrders, one a piece.
/// </summary>
public static class Street
{
    const int Most = 40, Ahead = 3;          // guards on the planner, not rules of the build: pieces in one drag, pieces it thinks ahead
    const double StartReachM = 10, EaseM = 15, StepM = 0.5;

    /// <summary>A kind as it goes onto a hatch: by which of its own docks, and the ones left to go on from (the one straight through first).</summary>
    sealed record Way(BuildingDef Def, DockPoint In, DockPoint[] Out, bool Bent);
    readonly record struct Hatch(double X, double Y, double Nx, double Ny);

    public static StreetPlan Plan(GameData data, ColonySnapshot s, WorldMap? world, string kind, IReadOnlyList<(double X, double Y)> drag)
    {
        var pieces = new List<StreetPiece>();
        if (!data.Buildings.TryGetValue(kind, out var def) || drag.Count == 0) return new StreetPlan(pieces, "nothing to lay");
        double len = def.FootprintW, bendCost = world?.Turns.BendM2 ?? 0;
        var stand = s.Buildings.Select(b => new Footprint(b.Id, b.Kind, b.X, b.Y, b.RotDeg) { Z = b.Z }).ToList();
        var ways = Ways(data, def);

        PlaceCheck Try(in StreetPiece p, out Footprint f)
        {
            f = new Footprint($"street-{pieces.Count}", p.Kind, p.X, p.Y, p.Rot);
            var c = Placement.Check(data, p.Kind, p.X, p.Y, p.Rot, stand, s.Ground);
            if (c.Ok && world != null) c = Sim.Colony.TerrainCheck(data, ColonyHost.LandOf(s, world), p.Kind, p.X, p.Y, p.Rot, stand);
            if (c.Ok) f = f with { Z = c.Level.Z };
            return c;
        }

        // the hatch it leaves from: the nearest one to the drag's start that a first piece fits on
        Hatch? from = null; double near = StartReachM;
        foreach (var o in stand)
            if (data.Buildings.TryGetValue(o.Kind, out var od) && od.Pressurised && od.Docks.Count > 0)
                foreach (var q in Placement.Docks(od, o.X, o.Y, o.Rot))
                {
                    double d = Math.Sqrt((q.X - drag[0].X) * (q.X - drag[0].X) + (q.Y - drag[0].Y) * (q.Y - drag[0].Y));
                    var h = new Hatch(q.X, q.Y, q.Nx, q.Ny);
                    if (d < near && ways.Any(w => Try(On(w, h), out _).Ok)) { near = d; from = h; }
                }
        if (from is not { } start) return new StreetPlan(pieces, "start the drag at a free hatch of a room");

        var path = Path(drag, start);
        var exits = new List<Hatch> { start };
        int at = 0, enough = (int)(len / 2 / StepM);
        string why = "";
        while (pieces.Count < Most && path.Count - 1 - at >= enough)
        {
            // every next piece there is, the ones that keep to the path best (this one and the two after it) first
            var next = new List<(double Cost, StreetPiece Piece, Way Way, int At, (double X, double Y) By, double Astray)>();
            foreach (var h in exits)
            {
                var (turned, by) = Corner(h, exits[0], at);
                foreach (var w in ways)
                {
                    var p = On(w, h);
                    var (cost, to, astray) = Off(w, p, at, by);
                    if (to - at < 1 / StepM) continue;   // it leads nowhere
                    next.Add((turned + cost + Rest(w, p, to, by, Ahead - 1), p, w, to, by, astray));
                }
            }
            string blocked = ""; bool laid = false;
            next.Sort((a, b) => a.Cost.CompareTo(b.Cost));
            foreach (var n in next)
            {
                if (blocked.Length > 0 && n.Astray > len * len) continue;   // round what is in the way, but never more than a piece off the line
                var c = Try(n.Piece, out var f);
                if (!c.Ok) { if (blocked.Length == 0) blocked = Words(c, data); continue; }
                stand.Add(f); pieces.Add(n.Piece);
                exits.Clear();
                foreach (var o in n.Way.Out) exits.Add(Leave(o, n.Piece));
                if (n.By != default) for (int i = at; i < path.Count; i++) path[i] = (path[i].X + n.By.X, path[i].Y + n.By.Y);
                at = n.At; laid = true;
                break;
            }
            if (laid) continue;
            if (blocked.Length > 0) why = "stops here: " + blocked;
            break;
        }
        return new StreetPlan(pieces, pieces.Count > 0 || why.Length > 0 ? why : "drag away from the hatch") { Metres = pieces.Count * len };

        // how far off the path a piece from there runs (m2: its middle and its far end), and how far along the path it gets
        (double Cost, int At, double Astray) Off(Way w, in StreetPiece p, int from, (double X, double Y) by)
        {
            var end = Leave(w.Out[0], p);
            var (mid, _) = Near(p.X - by.X, p.Y - by.Y, from);
            var (far, to) = Near(end.X - by.X, end.Y - by.Y, from);
            return (mid + far + (w.Bent ? bendCost : 0) + Math.Max(0, len - (to - from) * StepM), to, far);
        }

        // out of a side hatch: a corner can only be where there is a hatch, so from there on the line is taken to run through it
        (double Cost, (double X, double Y) By) Corner(in Hatch h, in Hatch through, int from)
        {
            if (h == through) return default;
            double off = (h.X - path[from].X) * h.Ny - (h.Y - path[from].Y) * h.Nx;   // sideways from the way it looks
            return (off * off + bendCost, (off * h.Ny, -off * h.Nx));
        }

        double Rest(Way w, in StreetPiece p, int from, (double X, double Y) by, int more)
        {
            if (more == 0 || path.Count - 1 - from < enough) return 0;
            double best = double.MaxValue;
            foreach (var o in w.Out)
            {
                var h = Leave(o, p);
                var (turned, side) = o == w.Out[0] ? (0, by) : Corner(h, default, from);
                foreach (var v in ways)
                {
                    var q = On(v, h);
                    var (cost, to, _) = Off(v, q, from, side);
                    if ((cost += turned) < best) best = Math.Min(best, cost + Rest(v, q, to, side, more - 1));
                }
            }
            return best;
        }

        (double M2, int At) Near(double x, double y, int from)
        {
            double best = double.MaxValue; int k = from;
            for (int i = from, to = Math.Min(path.Count - 1, from + (int)(2 * len / StepM)); i <= to; i++)
            {
                double dx = path[i].X - x, dy = path[i].Y - y, d2 = dx * dx + dy * dy;
                if (d2 < best) (best, k) = (d2, i);
            }
            return (best, k);
        }
    }

    static List<Way> Ways(GameData data, BuildingDef def)
    {
        var ways = new List<Way> { Through(def, def.Docks[0], false) };
        if (def.Bend != null && data.Buildings[def.Bend] is var bend) foreach (var p in bend.Docks) ways.Add(Through(bend, p, true));   // in by either end: a bend to the left or to the right
        return ways;

        static Way Through(BuildingDef d, DockPoint by, bool bent) => new(d, by, d.Docks.Where(q => q != by).OrderBy(q => q.Nx * by.Nx + q.Ny * by.Ny).ToArray(), bent);
    }

    static StreetPiece On(Way w, in Hatch h)
    {
        var (x, y, rot) = Placement.OnHatch(w.In, h.X, h.Y, h.Nx, h.Ny);
        return new(w.Def.Id, x, y, rot);
    }

    static Hatch Leave(in DockPoint o, in StreetPiece p)
    {
        var (x, y) = Placement.Turn(o.X, o.Y, p.Rot); var (nx, ny) = Placement.Turn(o.Nx, o.Ny, p.Rot);
        return new(p.X + x, p.Y + y, nx, ny);
    }

    /// <summary>The drag in even steps, eased onto the hatch it starts from: nobody begins a drag on the very spot.</summary>
    static List<(double X, double Y)> Path(IReadOnlyList<(double X, double Y)> drag, in Hatch from)
    {
        var path = new List<(double X, double Y)>();
        double gone = 0, next = StepM;
        path.Add(drag[0]);
        for (int i = 1; i < drag.Count; i++)
        {
            double l = Long(i);
            for (; l > 0 && next <= gone + l; next += StepM)
            {
                double t = (next - gone) / l;
                path.Add((drag[i - 1].X + (drag[i].X - drag[i - 1].X) * t, drag[i - 1].Y + (drag[i].Y - drag[i - 1].Y) * t));
            }
            gone += l;
        }
        double over = Math.Min(EaseM / StepM, path.Count - 1), dx = from.X - drag[0].X, dy = from.Y - drag[0].Y;
        for (int i = 0; i < over; i++) path[i] = (path[i].X + dx * (1 - i / over), path[i].Y + dy * (1 - i / over));
        return path;

        double Long(int i) => Math.Sqrt((drag[i].X - drag[i - 1].X) * (drag[i].X - drag[i - 1].X) + (drag[i].Y - drag[i - 1].Y) * (drag[i].Y - drag[i - 1].Y));
    }

    static string Words(PlaceCheck c, GameData data) => c.Problem switch
    {
        PlaceProblem.Terrain => c.BlockerKind ?? "rough ground",
        _ => c.BlockerKind is { } b && data.Buildings.TryGetValue(b, out var d) ? $"{d.Name} is in the way" : "no room",
    };
}
